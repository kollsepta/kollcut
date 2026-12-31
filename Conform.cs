using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// A join has two source boundaries. Seeking picks the right one, while
// measuring a waveform column ends on the left of the excluded interval.
class EditClock {
 readonly int[] starts,joins,removed;
 public EditClock(List<int[]> gaps){
  starts=new int[gaps.Count];joins=new int[gaps.Count];removed=new int[gaps.Count];
  int sum=0;
  for(int i=0;i<gaps.Count;i++){
   starts[i]=gaps[i][0];joins[i]=starts[i]-sum;
   sum+=gaps[i][1]-starts[i];removed[i]=sum;
  }
 }
 public int Display(int t){
  int i=Array.BinarySearch(starts,t);if(i<0)i=~i-1;
  return i<0?t:Math.Max(joins[i],t-removed[i]);
 }
 public int Source(int t,bool right=true){
  int i=Array.BinarySearch(joins,t);if(i<0)i=~i-1;else if(!right)i--;
  return t+(i<0?0:removed[i]);
 }
}
partial class Studio {
 Button compactButton,conformButton;
 bool compact;
 EditClock clockMap;
 int[] snapCuts=new int[0];
 IEnumerable<int> NearbyCuts(int t){
  int i=Array.BinarySearch(snapCuts,t);
  if(i<0)i=~i;
  if(i<snapCuts.Length)yield return snapCuts[i];
  if(i>0)yield return snapCuts[i-1];
 }
 List<int[]> skipTimes=new List<int[]>();
 int ViewTime(int t){return compact?clockMap.Display(t):sourceClock.Display(t);}
 int ViewLength{get{return Math.Max(1,ViewTime(ProjectEnd));}}
 int DisplayAt(int x){return startMs+(int)Math.Round(Math.Min(PlotWidth,Math.Max(0,x-Gutter))*(double)spanMs/(PlotWidth));}
 int EndAt(int x){return compact?clockMap.Source(DisplayAt(x),false):sourceClock.Source(DisplayAt(x),false);}
 int TimeAt(int x){return compact?clockMap.Source(DisplayAt(x)):sourceClock.Source(DisplayAt(x));}
 bool InView(int t){return ViewTime(t)>=startMs&&ViewTime(t)<=startMs+spanMs;}
 void SetCompact(bool enabled){
  if(engine==null||busy||sliding!=null)return;
  int full=ViewLength;
  bool fitAll=spanMs>=full;
  double ratio=(ViewTime(CurrentTime())-startMs)/(double)Math.Max(1,spanMs);
  if(enabled&&clockMap.Display(ProjectEnd)==0){status.Text="Restore a section to see the edited timeline.";return;}
  compact=enabled;marked=null;
  UpdateViewButton();if(picked!=null)LayerRange(picked);
  int span=fitAll?ViewLength:Math.Min(ViewLength,spanMs);
  SetView(fitAll?0:ViewTime(CurrentTime())-(int)Math.Round(ratio*span),span);
  InvalidateEdits();
  status.Text=compact?"Edited timeline    ·    Click to seek. Switch back to move clips or restore cuts.":"Source timeline    ·    All cuts visible.";
 }
 void UpdateViewButton(){
  if(addTrack!=null)addTrack.Enabled=!compact&&!busy&&HasExtras;
  compactButton.Text=compact?"Edited view":"Source view";
  compactButton.BackColor=compact?mint:panel;compactButton.ForeColor=compact?ink:Color.White;
 }
 void RefreshMap(){
  bool full=spanMs>=ViewLength;
  bool remap=engine.Deleted.Count>0||sourceClock.Display(ProjectEnd)!=ProjectEnd;
  sourceClock=new EditClock(engine.Deleted);
  RefreshCaptions();skipTimes=engine.SkipTimes();clockMap=new EditClock(skipTimes);musicMap=new MusicTiming(skipTimes,engine.Extras);songs.Invalidate();
  snapCuts=engine.Shared().SelectMany(r=>r).Concat(splits).Distinct().OrderBy(t=>t).ToArray();
  foreach(var p in placements)if(p.Conformed)p.Reflow(skipTimes);
  if(compact||remap){
   if(compact&&clockMap.Display(ProjectEnd)==0){compact=false;UpdateViewButton();full=true;}
   SetView(full?0:startMs,full?ViewLength:spanMs);
  }
  if(picked!=null&&picked.Conformed)LayerRange(picked);
  strip.Invalidate();audioRows.Invalidate();
 }
 void SetupViews(){
  compactButton=Btn("Source view",0,0,100,delegate{SetCompact(!compact);});
  hints.SetToolTip(compactButton,"Switch between the full timeline and the edited timeline with cuts closed.");
  conformButton=Btn("Conform",0,0,94,delegate{ToggleConform();});
  hints.SetToolTip(conformButton,"Keep the selected image, video or music playing continuously across Main cuts.");
 }

 void ToggleConform(){
  if(deleteExtra!=null&&deleteExtra.Music){ToggleSong(deleteExtra);return;}
  if(busy||picked==null||!picked.Item.Visual||sliding!=null)return;
  Stop();Remember("Conform overlay");picked.Conformed=!picked.Conformed;
  picked.Reflow(skipTimes);ClearPreview();FocusLayer(picked);audioRows.Invalidate();strip.Invalidate();
  status.Text=picked.Conformed?"Conformed    ·    Overlay pauses across shared cuts.":"Original overlay timing restored.";
 }
 bool ConfirmRecut(){return ConfirmChoice("Recut section?","Recut section?\n\nYes fits the original clip to the cuts here. No returns it to its previous position.");}
 bool ConfirmChoice(string title,string message){
  using(var box=new Form{Text=title,Font=Font,BackColor=ink,ForeColor=Color.White,ClientSize=new Size(410,150),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   var info=new Label{Text=message,AutoSize=false};
   info.SetBounds(18,14,375,76);
   var no=new ActionButton{Text="No",DialogResult=DialogResult.No};no.SetBounds(188,100,95,34);
   var yes=new ActionButton{Text="Yes",DialogResult=DialogResult.Yes,BackColor=mint,ForeColor=ink};yes.SetBounds(294,100,95,34);
   box.Controls.AddRange(new Control[]{info,no,yes});box.AcceptButton=no;box.CancelButton=no;Theme(box);
   return box.ShowDialog(this)==DialogResult.Yes;
  }
 }
}
public partial class Placement {
 public bool Conformed;
 // Derived data is rebuilt on recovery and after edits. Never rewrite the source.
 internal int Extension;
 internal int[][] Holds=new int[0][];
 internal EditClock TimingMap;
 public void Reflow(List<int[]> gaps){
  Extension=0;TimingMap=null;
  var holds=new List<int[]>();
  if(Conformed)foreach(var g in gaps){
   if(g[0]>=End)break;
   int a=Math.Max(At,g[0]);
   if(g[1]<=a)continue;
   holds.Add(new[]{a,g[1]});Extension+=g[1]-a;
  }
  Holds=holds.ToArray();if(Holds.Length>0)TimingMap=new EditClock(holds);
 }
 public int Elapsed(int source){
  return Math.Max(0,(TimingMap==null?source:TimingMap.Display(source))-At);
 }
 // Map the overlay's continuous timestamps onto the source clock before
 // the main select filter. A balanced expression avoids one decoder per cut.
 static string Step(List<int[]> shifts,int a,int b){
  if(a==b)return (a==0?0:shifts[a-1][1]).ToString();
  int m=(a+b)/2;
  return "if(lt((PTS-STARTPTS)*TB*1000+0.001,"+shifts[m][0]+"),"+Step(shifts,a,m)+","+Step(shifts,m+1,b)+")";
 }
 public string DelayExpression(int from,int delay){
  var shifts=new List<int[]>();int extra=0;
  foreach(var gap in Holds){
   int start=Math.Max(from,gap[0]);
   if(start>=gap[1])continue;
   int threshold=start-Math.Max(At,from)-extra;
   extra+=gap[1]-start;shifts.Add(new[]{threshold,extra});
  }
  return "("+delay+"+"+Step(shifts,0,shifts.Count)+")/1000";
 }
}
