using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 Rectangle TrackAction(int middle){return new Rectangle(Gutter-91,middle-12,60,24);}
 Panel lowerBar=new WavePanel();
 class TrackSize {
  public int Size,Min,Key;
  public Control Panel;
  public TrackSize(Control c,int k,int size,int min){Panel=c;Key=k;Size=size;Min=min;}
 }
 readonly Dictionary<int,int> mainSizes=new Dictionary<int,int>(),visualSizes=new Dictionary<int,int>();
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<Asset,Dictionary<int,int>> audioSizes=new System.Runtime.CompilerServices.ConditionalWeakTable<Asset,Dictionary<int,int>>();
 Dictionary<int,int> Sizes(Control c){
  return c==wave?mainSizes:c==strip?visualSizes:ManualVideo||rowClip==null||audioLanes>1||clipRows.Any(r=>r.Items.Length>1||r.Clip!=rowClip)?manualSizes:audioSizes.GetOrCreateValue(rowClip.Item);
 }
 TrackSize SizeFor(Control c,int id,int fallback,int min){
  if(c==audioRows&&prefs.SyncAudio)return new TrackSize(c,id,sharedAudioHeight,min);
  int value;return new TrackSize(c,id,Sizes(c).TryGetValue(id,out value)?Math.Max(min,value):fallback,min);
 }
 TrackSize[] lower=new TrackSize[0],upper=new TrackSize[0],sounds=new TrackSize[0];
 int SumRows(TrackSize[] items){int n=0;foreach(var r in items)n+=r.Size;return n;}
 int Before(TrackSize[] items,int index){int n=0;for(int i=0;i<index&&i<items.Length;i++)n+=items[i].Size;return n;}
 int RowAt(TrackSize[] items,int y){
  for(int i=0;i<items.Length;i++)if((y-=items[i].Size)<0)return i;
  return Math.Max(0,items.Length-1);
 }
 int MainTop(int i){return lower.Length==Rows?Before(lower,i):RowHeight*i;}
 int MainSize(int i){return lower.Length==Rows?lower[i].Size:RowHeight;}
 int MainArea{get{return Math.Max(0,wave.Height-20);}}
 int VisualSize(int lane){int n=lane-visualScroll;return n>=0&&n<upper.Length?upper[n].Size:laneHeight;}
 int VisualBase(int lane){return SumRows(upper)-Before(upper,lane-visualScroll+1);}
 int AudioTop{get{
  // Hold the audio panel and the lane hit test at their original coordinates until drop.
  if(ManualVideo||rowClip==null||rowClip.VideoRemoved||audioLanes>1||clipRows.Any(r=>r.Items.Length>1||r.Clip!=rowClip))return SumRows(upper);
  int lane=rowClip.LaneIndex;
  if(groupStart!=null&&groupStart.ContainsKey(rowClip))lane=groupStart[rowClip].LaneIndex;
  else if(sliding==rowClip&&!audioSlide)lane=dragLane;
  return VisualBase(lane)+VisualSize(lane);}}
 int VisualY(int lane){int y=VisualBase(lane);return y>=AudioTop?y+audioHeight:y;}
 int LaneAt(int y){
  if(y>=AudioTop+audioHeight)y-=audioHeight;else if(y>=AudioTop)y=AudioTop-1;
  return visualScroll+RowAt(upper,SumRows(upper)-1-y);
 }
 int spaceLeft;
 // Keep a shared vertical budget for the main tracks and any expanded clip audio.
 int soundBudget=-1;
 static int ReduceRows(TrackSize[] items,int excess){
  while(excess>0){
   var can=items.Where(r=>r.Size>r.Min).ToArray();if(can.Length==0)break;
   int part=Math.Max(1,excess/can.Length);
   foreach(var r in can){int take=Math.Min(excess,Math.Min(part,r.Size-r.Min));r.Size-=take;excess-=take;}
  }
  return excess;
 }
 int ArrangeTracks(int h,int insert,int music){
  bool pro=advanced&&HasExtras;
  int fixedHeight=(pro?130:120)+insert+music;
  int budget=Math.Max(0,h-(pro?278:300)-fixedHeight);
  int mainDefault=pro?32:Math.Max(26,(depth-fixedHeight)/Rows);
  lower=Enumerable.Range(0,Rows).Select(i=>SizeFor(wave,laneScroll.Value+i,mainDefault,26)).ToArray();
  // Reserve the largest clip's stream count even when collapsed. This keeps
  // the divider and monitor stationary when the clip opens or closes.
  int reserveRows=pro?Math.Max(TrackCount,reservedClipRows):0;
  int room=Math.Max(35,budget-(ManualVideo?0:Rows*26));
  int count=pro?Math.Min(visualCount,Math.Max(1,(room-Math.Max(1,reserveRows)*26)/35)):0;
  int clipMin=reserveRows*35<=room-count*35?35:26;
  visualScroll=Math.Max(0,Math.Min(visualCount-count,visualScroll));
  upper=Enumerable.Range(visualScroll,count).Select(i=>SizeFor(strip,i,desiredHeight,35)).ToArray();
  if(ManualVideo&&pro){
   int reserve=TrackCount==0?0:Math.Min(TrackCount*42,Math.Max(clipMin,budget-count*35));
   ReduceRows(upper,SumRows(upper)+reserve-budget);
   int roomForAudio=Math.Max(35,budget-SumRows(upper));
   int visible=Math.Min(TrackCount,roomForAudio/clipMin);
   rowStart=Math.Max(0,Math.Min(TrackCount-visible,rowStart));
   sounds=Enumerable.Range(rowStart,visible).Select(i=>SizeFor(audioRows,i,42,clipMin)).ToArray();
   ReduceRows(sounds,SumRows(sounds)-roomForAudio);
   spaceLeft=Math.Max(0,roomForAudio-SumRows(sounds));
   laneHeight=count==0?35:upper[0].Size;visualH=count==0?0:SumRows(upper)-laneHeight;
   audioHeight=SumRows(sounds);
   return fixedHeight+SumRows(upper)+audioHeight;
  }
  int available=budget;
  if(pro){
   int capacity=Math.Max(0,budget-count*35-Rows*26);
   int minimum=Rows*26+Math.Min(capacity,Math.Max(clipMin,reserveRows*clipMin));
   int preferred=Math.Max(minimum,soundBudget<0?SumRows(lower)+Math.Max(84,reserveRows*42):soundBudget);
   int pool=Math.Min(preferred,Math.Max(minimum,budget-count*35));
   ReduceRows(upper,SumRows(upper)+pool-budget);
   available=pool;
  }
  int n=pro?Math.Min(TrackCount,Math.Max(0,(available-Rows*26)/clipMin)):0;
  rowStart=Math.Max(0,Math.Min(rowStart,TrackCount-n));
  sounds=Enumerable.Range(rowStart,n).Select(i=>SizeFor(audioRows,i,42,clipMin)).ToArray();
  int excess=SumRows(sounds)+SumRows(lower)-available;
  if(excess>0)ReduceRows(sounds,ReduceRows(lower,excess));
  else if(pro)for(int i=0;i<lower.Length;i++)lower[i].Size+=(-excess)/Rows+(i<(-excess)%Rows?1:0);
  spaceLeft=Math.Max(0,budget-SumRows(upper)-SumRows(sounds)-SumRows(lower));
  laneHeight=count==0?35:upper[0].Size;visualH=count==0?0:SumRows(upper)-laneHeight;
  audioHeight=SumRows(sounds);
  return fixedHeight+SumRows(upper)+audioHeight+SumRows(lower);
 }
 int dragOrigin;
 TrackSize sizingRow;
 void SizeRows(IEnumerable<TrackSize> group,int delta){
  var rows=group.ToArray();if(rows.Length==0)return;
  if(spaceLeft==0)foreach(var row in upper.Concat(lower).Concat(sounds))Sizes(row.Panel)[row.Key]=row.Size;
  delta=Math.Min(spaceLeft,delta);
  var candidates=rows.Where(r=>delta>0||r.Size>r.Min).ToList();
  while(delta!=0&&candidates.Count>0){
   int per=Math.Sign(delta)*Math.Max(1,Math.Abs(delta)/candidates.Count);
   foreach(var r in candidates){
    int step=delta>0?Math.Min(per,delta):Math.Max(r.Min-r.Size,Math.Max(per,delta));
    r.Size+=step;delta-=step;if(delta==0)break;
   }
   candidates.RemoveAll(r=>r.Size==r.Min);
  }
  if(advanced&&HasExtras){
   if(prefs.SyncAudio&&sounds.Length>0&&rows.Any(r=>r.Panel==audioRows))sharedAudioHeight=sounds[0].Size;
   soundBudget=SumRows(lower)+SumRows(sounds);
   foreach(var row in upper.Concat(lower).Concat(sounds))Sizes(row.Panel)[row.Key]=row.Size;
  }else foreach(var row in rows)Sizes(row.Panel)[row.Key]=row.Size;
  dirty=true;Arrange();
 }
 TrackSize HandleAt(Control c,Point p){
  if(c==wave&&ManualVideo)return null;
  if(p.X<0||p.X>=Gutter-88||p.Y<0||engine==null)return null;
  var items=c==strip?upper:c==wave?lower:sounds;
  for(int i=0;i<items.Length;i++){
   int y=c==strip?VisualY(items[i].Key):Before(items,i);
   if(p.Y>=y&&p.Y<y+8)return items[i];
  }
  return null;
 }
 bool GrabRow(Control c,MouseEventArgs e){
  if(e.Button!=MouseButtons.Left||busy)return false;
  sizingRow=HandleAt(c,e.Location);if(sizingRow==null)return false;
  dragOrigin=PointToClient(c.PointToScreen(e.Location)).Y;
  pendingPoint=new Point(0,dragOrigin);moving=c==wave?wave:c==strip?strip:audioRows;c.Capture=true;return true;
 }
 void RowGrips(Control c){
  c.MouseMove+=delegate(object o,MouseEventArgs e){
   if(moving==c){pendingPoint=PointToClient(c.PointToScreen(e.Location));layoutTick.Start();}
   if(moving==c||HandleAt(c,e.Location)!=null)c.Cursor=Cursors.SizeNS;
  };
  c.MouseUp+=delegate{if(moving==c)FinishDivider();};
  c.MouseCaptureChanged+=delegate{if(moving==c&&!c.Capture)FinishDivider();};
  c.Paint+=delegate(object o,PaintEventArgs e){
   if(c==wave&&ManualVideo||engine==null||e.ClipRectangle.Left>Gutter)return;
   var items=c==strip?upper:c==wave?lower:sounds;
   for(int i=0;i<items.Length;i++){
    int y=(c==strip?VisualY(items[i].Key):Before(items,i))+3;
    e.Graphics.DrawLine(Pens.SlateGray,14,y,48,y);e.Graphics.DrawLine(Pens.SlateGray,14,y+2,48,y+2);
   }
  };
 }
}
