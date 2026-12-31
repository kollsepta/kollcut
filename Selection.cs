using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 internal void ClearMainSelection(){
  mainClicked=false;
  if(selection==null&&list.SelectedIndex<0)return;
  selection=null;
  bool prior=syncing;syncing=true;
  try{list.ClearSelected();}finally{syncing=prior;}
  range.Text="No selection";wave.Invalidate();
  cutButton.Enabled=muteButton.Enabled=clip.Enabled=false;
 }
 void WatchSelection(Control parent){
  // Selection actions need their target until their click handler runs.
  if(parent==wave||parent==list||parent==reviewRail||parent==cutButton||parent==muteButton||parent==clip||parent==conformButton||parent==undo)return;
  parent.MouseDown+=delegate(object o,MouseEventArgs e){
   if(parent!=tabs)deleteTab=null;
   if(parent!=songs&&parent!=inserts&&parent!=headGrip&&deleteExtra!=null){deleteExtra=null;RefreshConform();songs.Invalidate();}
   if(CtrlPick&&parent==strip&&e.X>=Gutter)return;
   ClearMainSelection();
  };
  foreach(Control child in parent.Controls)WatchSelection(child);
 }
 readonly HashSet<Placement> selectedEvents=new HashSet<Placement>();
 bool selectMain,mainClicked,emptySelection;
 int pressX;
 void SingleSelection(){
  if(selectMain||selectedEvents.Count>0){strip.Invalidate();wave.Invalidate();}
  selectedEvents.Clear();selectMain=mainClicked=emptySelection=false;
 }
 bool CtrlPick{get{return (ModifierKeys&Keys.Control)!=0;}}
 void ToggleEvent(Placement item){
  if(busy||compact||engine==null||sliding!=null)return;
  Stop();marked=cropTarget=null;deleteTab=null;deleteExtra=null;
  if(picked!=null&&placements.Contains(picked))selectedEvents.Add(picked);
  if(mainClicked){selectMain=true;mainClicked=false;}
  ClearMainSelection();
  if(item==null)selectMain=!selectMain;
  else if(!selectedEvents.Remove(item)){selectedEvents.Add(item);picked=item;}
  if(!selectedEvents.Contains(picked))picked=placements.LastOrDefault(p=>selectedEvents.Contains(p));
  active=picked==null?main:picked.Item;
  showHandles=picked!=null;RevealTab();SourceTools();
  strip.Invalidate();wave.Invalidate();screen.Invalidate();ShowStill(CurrentTime());
  int count=selectedEvents.Count+(selectMain?1:0);
  emptySelection=count==0;
  range.Text=count+" selected   ·   "+Clock(CurrentTime());
  status.Text=count>0?"Drag to move together. S splits at the playhead. Ctrl+D duplicates.":"Selection cleared.";
 }
 void DeleteSelectedOverlays(){
  Stop();Remember();
  placements.RemoveAll(p=>selectedEvents.Contains(p));
  marked=cropTarget=null;PickSource(main,null);showHandles=false;
  MediaChanged();ShowStill(CurrentTime());status.Text="Selected overlays removed. Ctrl+Z to restore them.";
 }
 void SplitSelection(){
  int t=CurrentTime();
  bool mainPart=selectMain&&t>0&&t<engine.duration&&!splits.Contains(t)&&!engine.Shared().Any(r=>r[0]<t&&t<r[1]);
  var targets=placements.Where(p=>selectedEvents.Contains(p)&&t>p.At&&t<p.End&&p.Elapsed(t)>0&&p.Elapsed(t)<p.Length).ToArray();
  if(!mainPart&&targets.Length==0){status.Text="Move the playhead inside a selected event.";return;}
  Stop();Remember();
  if(mainPart){splits.Add(t);UpdateSplits();}
  var rightSides=new List<Placement>();
  foreach(var p in targets){
   int offset=p.Elapsed(t);
   var right=p.Copy();right.At=t;right.Length-=offset;
   if(!p.Item.Image)right.Offset+=offset;
   var original=p.Copy();
   p.Length=offset;p.SlicePose(original,0,offset);right.SlicePose(original,offset,original.Length);
   p.Reflow(skipTimes);right.Reflow(skipTimes);
   placements.Insert(placements.IndexOf(p)+1,right);rightSides.Add(right);
  }
  var next=rightSides.LastOrDefault();
  PickSource(next==null?main:next.Item,next);
  if(rightSides.Count>1||mainPart&&next!=null){
   selectedEvents.UnionWith(rightSides);selectMain=mainPart;
  }
  MediaChanged();MoveHead(resumeAt=t);ShowStill(t);strip.Invalidate();wave.Invalidate();
  range.Text=rightSides.Count+" overlay pieces selected   ·   "+Clock(t);
  status.Text="Split "+(targets.Length+(mainPart?1:0))+" at "+Clock(t)+"   ·   Ctrl+Z to undo together";
 }
 int SnapTime(int x,bool bypass){
  int raw=Math.Min(ProjectEnd-1,TimeAt(x)),target=-1;
  double best=prefs.SnapPixels+.0001;
  if(prefs.Snapping&&!bypass){
   foreach(int t in MediaEdges().Concat(NearbyCuts(raw).Where(t=>prefs.SnapCuts)).Concat(placements.Where(p=>prefs.SnapClips&&!p.SnapDisabled).SelectMany(p=>new[]{p.At,p.End})).Concat(new[]{0,engine.duration})){
    if(t<0||t>=ProjectEnd||!InView(t))continue;
    double d=Math.Abs(Pixel(t)-x);
    if(d<best){best=d;target=t;}
   }
  }
  SetSnap(target);return target<0?raw:target;
 }
}
