using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 readonly SortedSet<int> splits=new SortedSet<int>();
 void BoundEvent(int t, ref int a,ref int b){
  if(t<a||t>=b)return;
  foreach(var r in engine.Deleted){if(r[1]<=t)a=Math.Max(a,r[1]);else if(r[0]>t){b=Math.Min(b,r[0]);break;}}
  var left=splits.GetViewBetween(a,t);
  var right=splits.GetViewBetween(t+1,b);
  if(left.Count>0)a=left.Max;
  if(right.Count>0)b=right.Min;
 }
 void UpdateSplits(){
  snapCuts=engine.Shared().SelectMany(r=>r).Concat(splits).Distinct().OrderBy(x=>x).ToArray();
  if(selection!=null&&!engine.cuts.Contains(selection)){selection=null;UpdateTools();}
  InvalidateEdits();
 }
 void ToggleMainEvent(){
  if(selection==null||picked!=null||compact)return;
  if(engine.ManualLoad){DeleteMainPiece();return;}
  if(selection.Label=="Range"){ReplaceRange();return;}
  int i=engine.cuts.IndexOf(selection);
  if(i>=0&&!selection.Mute){
   bool skip=!selection.Use;
   Decide(selection,skip);
   status.Text=skip?"Section skipped. Press Delete to restore.":"Section restored. Press Delete to skip.";
   return;
  }
  if(selection.Mute){
   bool red=engine.Shared().Any(r=>r[0]<=selection.A&&r[1]>=selection.B);
   if(red){
    var same=engine.cuts.FirstOrDefault(c=>c.Use&&!c.Mute&&c.A==selection.A&&c.B==selection.B);
    if(same!=null){selection=same;Decide(same,false);return;}
   }
   ReplaceRange();return;
  }
  if(!cutButton.Enabled)return;
  // Reuse a restored manual event after the user reselects its exact bounds.
  if(i<0){
   var previous=engine.cuts.FirstOrDefault(c=>c.Manual&&!c.Mute&&!c.Use&&c.A==selection.A&&c.B==selection.B);
   if(previous!=null){SelectSpan(previous,false);ToggleMainEvent();return;}
  }
  AddCut();
 }
 void SplitMain(int t){
  if(t<=0||t>=engine.duration||splits.Contains(t)||engine.Shared().Any(r=>r[0]<t&&t<r[1])){
   status.Text="Place the playhead inside a kept event to split it.";return;
  }
  Remember("Split Main");splits.Add(t);UpdateSplits();
  if(live==null){MoveHead(resumeAt=t);ShowStill(t);}status.Text="Split at "+Clock(ViewTime(t))+(engine.ManualLoad?"   ·   Select a piece and press Delete.":"   ·   Select a section and press Delete to skip it.");
 }
 bool HeadHit(int x){
  return engine!=null&&!busy&&spanMs>0&&x>=Gutter&&InView(playhead)&&Math.Abs((int)Pixel(playhead)-x)<=6&&(ModifierKeys&Keys.Shift)==0;
 }
}
