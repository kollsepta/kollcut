using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Studio {
 Placement[] copied=new Placement[0];
 Dictionary<Placement,Placement> groupStart;
 Placement[] SelectedClips(){
  return placements.Where(p=>selectedEvents.Count>0?selectedEvents.Contains(p):p==picked).ToArray();
 }
 void PickGroup(Placement[] group,Placement lead){
  if(group.Length==0)return;
  PickSource(lead.Item,lead);
  if(group.Length>1)selectedEvents.UnionWith(group);
  MediaChanged();RefreshRows();Arrange();strip.Invalidate();audioRows.Invalidate();ShowStill(CurrentTime());
  range.Text=group.Length+" selected   ·   "+Clock(CurrentTime());
 }
 void PasteClips(bool duplicate){
  var src=duplicate?SelectedClips():copied;
  if(src.Length==0||src.Any(p=>!assets.Contains(p.Item))){status.Text="Copy a clip from this project first.";return;}
  int start=src.Min(p=>p.At),dest=duplicate?src.Max(p=>p.End):CurrentTime();
  if((long)dest+src.Max(p=>p.End)-start>int.MaxValue/2)return;
  Stop();Remember(duplicate?"Duplicate clips":"Paste clips");
  var groups=new Dictionary<string,string>();
  var results=new List<Placement>();
  foreach(var old in src){
   var p=old.Copy();p.At+=dest-start;p.Reflow(skipTimes);
   string key=p.Group??Guid.NewGuid().ToString();
   if(!groups.ContainsKey(key))groups[key]=Guid.NewGuid().ToString();
   p.Group=groups[key];if(!p.VideoRemoved)visualCount=Math.Max(visualCount,p.LaneIndex+1);audioLanes=Math.Max(audioLanes,p.AudioLane+1);
   placements.Add(p);results.Add(p);
  }
  PickGroup(results.ToArray(),results.Last());if(!InView(dest))SetView(ViewTime(dest)-spanMs/5,spanMs);
  status.Text=results.Count+" clips added. Ctrl+Z undoes them together.";
 }
 bool GroupKey(Keys key){
  if(sourceOnly||!advanced||compact||busy||sliding!=null||dragging||moving!=null||transforming!=null||dragExtra!=null||scrub!=null||tabDrag!=null)return false;
  if(key==(Keys.Control|Keys.A)&&placements.Count>0){Stop();PickGroup(placements.ToArray(),placements.Last());return true;}
  if(key==(Keys.Control|Keys.C)){
   var group=SelectedClips();if(group.Length>0){copied=group.Select(p=>p.Copy()).ToArray();status.Text=copied.Length+" clips copied. Ctrl+V pastes at the playhead.";}
   return true;
  }
  if(key==(Keys.Control|Keys.V)||key==(Keys.Control|Keys.D)){PasteClips(key==(Keys.Control|Keys.D));return true;}
  return false;
 }
 IEnumerable<int> MediaEdges(){
  if(!prefs.SnapClips||engine==null||musicMap==null)yield break;
  foreach(var song in engine.Extras){
   if(!song.Music){yield return song.At;continue;}
   yield return musicMap.Source(song.At,Continuous(song));
   yield return musicMap.Source(song.At+song.Length,Continuous(song),false);
  }
 }
 void MoveGroup(int delta,int lane){
  int min=groupStart.Values.Min(p=>p.At),max=groupStart.Values.Max(p=>p.End);
  delta=Math.Max(-min,Math.Min(int.MaxValue/2-max,delta));
  int shift=audioSlide||visualCount==0?0:Math.Max(-groupStart.Values.Min(p=>p.LaneIndex),Math.Min(visualCount-1-groupStart.Values.Max(p=>p.LaneIndex),lane-dragLane));
  int target=-1,correction=0;
  if(prefs.Snapping&&!sliding.SnapDisabled&&(ModifierKeys&Keys.Alt)==0){
   var targets=placements.Where(p=>prefs.SnapClips&&!groupStart.ContainsKey(p)&&!p.SnapDisabled).SelectMany(p=>new[]{p.At,p.End}).Concat(MediaEdges()).Concat(new[]{0,engine.duration,prefs.SnapPlayhead?snapHead:-1}).Where(t=>t>=0).OrderBy(t=>t).ToArray();
   double best=prefs.SnapPixels+.001;
   foreach(var p in groupStart.Values.Where(p=>!p.SnapDisabled))foreach(int t in new[]{p.At+delta,p.End+delta}){
    int i=Array.BinarySearch(targets,t);if(i<0)i=~i;
    foreach(int candidate in targets.Skip(Math.Max(0,i-1)).Take(2).Concat(NearbyCuts(t).Where(n=>prefs.SnapCuts))){
     int d=candidate-t;double dist=Math.Abs((double)d)*PlotWidth/spanMs;
     if(dist<best&&min+delta+d>=0){best=dist;correction=d;target=candidate;}
    }
   }
  }
  SetSnap(target);
  foreach(var pair in groupStart){
   pair.Key.At=pair.Value.At+delta+correction;pair.Key.LaneIndex=pair.Value.LaneIndex+shift;pair.Key.Reflow(skipTimes);
  }
  slideChanged=true;strip.Invalidate();audioRows.Invalidate();
  range.Text=groupStart.Count+" clips   ·   "+Clock(sliding.At);
 }
 void FinishGroup(bool cancel){
  var group=groupStart;groupStart=null;var lead=sliding;sliding=null;
  int delta=lead.At-group[lead].At,shift=lead.LaneIndex-group[lead].LaneIndex;
  foreach(var pair in group){pair.Key.At=pair.Value.At;pair.Key.LaneIndex=pair.Value.LaneIndex;pair.Key.Reflow(skipTimes);}
  bool changed=slideChanged;slideChanged=false;
  stretch.Stop();if(stretchMs>0){startMs=dragStart;wave.Invalidate();}stretchMs=0;SetSnap(-1);audioSlide=false;EndRowDrag(false);strip.Capture=false;
  if(!changed&&!cancel){FocusLayer(lead,true);return;}
  if(!cancel&&(delta!=0||shift!=0)&&(delta==0||!group.Keys.Any(p=>p.Conformed)||ConfirmRecut())){
   Remember("Move selected clips");
   foreach(var p in group.Keys){p.At+=delta;p.LaneIndex+=shift;p.Reflow(skipTimes);}
   if(shift!=0){
    var moved=assets.Where(a=>(a!=main||ManualVideo)&&group.Keys.Any(p=>p.Item==a)).ToList();
    assets.RemoveAll(a=>moved.Contains(a));assets.InsertRange(shift>0?assets.Count:ManualVideo?0:1,moved);
   }
  }
  PickGroup(group.Keys.ToArray(),lead);
 }
 void RemoveStream(Placement p,int n){
  if(!placements.Contains(p)||!p.HasStream(n))return;
  RemovePart(p,false,new[]{n});
 }
 void RemovePart(Placement p,bool video,int[] streams=null){
  if(busy||!placements.Contains(p)||!p.AudioPresent||video&&p.VideoRemoved)return;
  var ids=streams??p.Item.Media.Tracks.Where(p.HasStream).ToArray();
  if(!video&&p.VideoRemoved&&!p.Item.Media.Tracks.Where(p.HasStream).Except(ids).Any()){
   picked=p;active=p.Item;RemoveLayer();return;
  }
  Stop();Remember(video?"Delete video only":"Delete audio only");
  if(video)p.VideoRemoved=true;else p.RemoveAudio(ids);
  marked=cropTarget=null;FocusLayer(p,true);Arrange();
  status.Text="Right-click the remaining clip and choose Restore media to bring back missing parts.";
 }
 void RestoreStreams(Placement p){
  if(busy||!placements.Contains(p)||!p.VideoRemoved&&p.RemovedAudio.Length==0)return;
  Stop();Remember("Restore media");
  if(p.VideoRemoved){
   if(p.LaneIndex>=visualCount)p.LaneIndex=visualCount++;
   p.VideoRemoved=false;
  }
  var enabled=p.Tracks.Concat(p.RestoreEnabled??new int[0]).ToArray();
  p.RemovedAudio=new int[0];p.RestoreEnabled=new int[0];p.SetEnabled(enabled);
  marked=cropTarget=null;FocusLayer(p,true);Arrange();
  status.Text="Media restored with the current cuts and timing.";
 }
}
