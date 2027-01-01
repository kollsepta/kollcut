using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

partial class Studio {
 sealed class ClipRow {
  public int Lane,Track;
  public Placement[] Items;
  public Placement Clip{get{return Items.FirstOrDefault();}}
 }
 ClipRow[] clipRows=new ClipRow[0];
 readonly Dictionary<int,int> manualSizes=new Dictionary<int,int>();
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<Asset,Dictionary<int,Peaks>> savedPeaks=new System.Runtime.CompilerServices.ConditionalWeakTable<Asset,Dictionary<int,Peaks>>();
 int lastRowScroll;
 int fromRow=-1,toRow=-1;
 int RowNumber(int y){return rowStart+RowAt(sounds,Math.Max(0,Math.Min(audioHeight-1,y)));}
 bool AudioExpanded(Placement p){return p.Item.Media!=null&&(prefs.Visibility==2||prefs.Visibility==0&&ManualVideo||p.PinAudio||p==rowClip);}
 bool RebuildClipRows(Placement nextClip){
  var rows=new List<ClipRow>();
  bool all=prefs.Visibility==2||prefs.Visibility==0&&ManualVideo;
  var candidates=placements.Where(p=>p.Item.Media!=null&&(all||p.VideoRemoved||p.PinAudio||p==nextClip)).ToLookup(p=>p.AudioLane);
  for(int lane=0;lane<audioLanes;lane++){
   int streams=candidates[lane].Select(p=>p.Item.Media.Roles.Length).DefaultIfEmpty(0).Max();
   if(streams==0&&audioLanes>1&&(nextClip!=null||all||!placements.Any(p=>p.AudioLane==lane&&p.Item.Media!=null)))streams=1;
   for(int i=0;i<streams;i++){
    var items=candidates[lane].Where(p=>p.HasStream(i)).ToArray();
    if(items.Length>0||!candidates[lane].Any())rows.Add(new ClipRow{Lane=lane,Track=i,Items=items});
   }
  }
  var next=rows.ToArray();
  if(next.Length==clipRows.Length&&next.Select((r,j)=>r.Lane==clipRows[j].Lane&&r.Track==clipRows[j].Track&&r.Items.SequenceEqual(clipRows[j].Items)).All(x=>x))return false;
  clipRows=next;
  return true;
 }
 void OrderClipRows(int from,int to,bool remember){
  if(from==to||from<0||to<0||from>=clipRows.Length||to>=clipRows.Length)return;
  int a=clipRows[from].Lane,b=clipRows[to].Lane;
  if(a==b)return;
  if(remember)Remember("Move Clip audio");
  if(audioSlide&&sliding!=null)sliding.AudioLane=b;
  else foreach(var p in placements){
   if(p.AudioLane==a)p.AudioLane=b;
   else if(p.AudioLane==b)p.AudioLane=a;
  }
  RefreshRows();audioRows.Invalidate();
 }
 void RowHover(int y){
  if(Environment.TickCount-lastRowScroll>170||Environment.TickCount<lastRowScroll){
   if(y<0&&rowStart>0){rowStart--;Arrange();}
   if(y>audioHeight&&rowStart+sounds.Length<TrackCount){rowStart++;Arrange();}
   lastRowScroll=Environment.TickCount;
  }
  int dest=RowNumber(y);
  if(dest!=toRow){toRow=dest;audioRows.Invalidate();}
 }
 void EndRowDrag(bool apply){
  int a=fromRow,b=toRow;fromRow=toRow=-1;
  if(apply&&!busy)OrderClipRows(a,b,true);
  audioRows.Invalidate();
 }
 void SetupRowDrag(){
  audioRows.MouseMove+=delegate(object o,MouseEventArgs e){
   if(moving!=null||scrub!=null)return;
   if(fromRow>=0){RowHover(e.Y);return;}
   if(HandleAt(audioRows,e.Location)==null&&e.X<Gutter-162)audioRows.Cursor=Cursors.SizeNS;
  };
  audioRows.MouseUp+=delegate{if(fromRow>=0&&!audioSlide){EndRowDrag(true);audioRows.Capture=false;}};
  audioRows.MouseCaptureChanged+=delegate{if(!audioRows.Capture&&fromRow>=0&&!audioSlide)EndRowDrag(false);};
 }
 void ResetClipRows(){
  manualSizes.Clear();clipRows=new ClipRow[0];fromRow=toRow=-1;rowStart=0;
 }
}
