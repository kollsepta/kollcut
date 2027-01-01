using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio {
 WavePanel finishedNotice;
 void DismissExportNotice(){
  if(finishedNotice==null)return;
  finishedNotice.Dispose();finishedNotice=null;
 }
 void ExportNotice(string file){
  if(IsDisposed||Disposing)return;
  DismissExportNotice();
  // A child panel stays with the editor even when another application is in front.
  var card=finishedNotice=new WavePanel{BackColor=Surface.Tile,TabStop=false,BorderStyle=BorderStyle.FixedSingle};
  card.SetBounds(ClientSize.Width-365,78,342,122);
  card.Anchor=AnchorStyles.Top|AnchorStyles.Right;
  var title=new BufferedCaption{Text="Render finished",ForeColor=mint,Font=summary.Font};
  var name=new BufferedCaption{Text=System.IO.Path.GetFileName(file),AutoEllipsis=true,ForeColor=Color.White,UseMnemonic=false};
  title.SetBounds(14,11,308,23);name.SetBounds(14,38,308,24);
  var folder=new ActionButton{Text="Show folder",ForeColor=Color.White,BackColor=panel};
  var ok=new ActionButton{Text="OK",BackColor=mint,ForeColor=ink};
  folder.SetBounds(108,74,128,32);ok.SetBounds(244,74,80,32);
  ok.Click+=delegate{DismissExportNotice();};
  folder.Click+=delegate{
   try{
    string dir=System.IO.Path.GetDirectoryName(file);
    if(!System.IO.Directory.Exists(dir))throw new System.IO.DirectoryNotFoundException("The export folder is unavailable.");
    using(var proc=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true})){}
    DismissExportNotice();
   }catch(Exception){name.Text="Could not open folder. "+System.IO.Path.GetDirectoryName(file);}
  };
  card.Controls.AddRange(new Control[]{title,name,folder,ok});
  Controls.Add(card);card.BringToFront();
 }
 static readonly string[] AnalysisLabels={"Eco","Balanced","Performance *"};
 DarkChoice AnalysisChoice(int current){
  var box=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};
  box.Items.AddRange(AnalysisLabels);box.SelectedIndex=Math.Min(2,Math.Max(0,current));
  return box;
 }
 Label PerformanceHint(ComboBox selector){
  var hint=new Label{ForeColor=dim};
  Action update=delegate{hint.Text=new[]{"Eco runs sound and speech checks separately with fewer CPU threads. This can take longer.","Balanced overlaps voice and sound detection with moderate CPU use.","* Uses more CPU threads and overlaps recognition where possible. Other apps may slow down."}[selector.SelectedIndex];};
  selector.SelectedIndexChanged+=delegate{update();};update();return hint;
 }
 void ApplyAnalysisPrefs(){
  Engine.AnalysisMode=Math.Max(0,Math.Min(2,prefs.AnalysisMode));
  Engine.RemoveLaugh=prefs.RemoveLaugh;
 }
 static void PreserveDecisions(Engine old,Engine fresh){
  PreserveDecisions(old.cuts,fresh);
 }
 static void PreserveDecisions(IEnumerable<Cut> previous,Engine fresh){
  var keep=previous.Where(c=>c.Manual||c.Reviewed).OrderBy(c=>c.A).ToList();
  if(keep.Count==0)return;
  var result=new List<Cut>(keep);int index=0;
  foreach(var c in fresh.cuts.OrderBy(x=>x.A)){
   while(index<keep.Count&&keep[index].B<=c.A)index++;
   int pos=c.A;
   for(int j=index;j<keep.Count&&keep[j].A<c.B;j++){
    var k=keep[j];
    if(k.Mute&&c.Mute&&k.Track!=c.Track)continue;
    if(k.A>pos)result.Add(c.Fragment(pos,k.A));
    pos=Math.Max(pos,k.B);
   }
   if(pos<c.B)result.Add(c.Fragment(pos,c.B));
  }
  fresh.cuts=result.OrderBy(c=>c.A).ToList();
 }
 bool liveChanging;
 void LiveChange(Action action,bool history=false){
  if(live==null||liveChanging){action();return;}
  string kind=lastMode;
  int at=CurrentTime(),end=clipEnd;
  int inside=live.InsertionOffset(Math.Max(0,live.Position));
  bool past=!history&&selection!=null&&selection.B<at&&engine.Extras.Count==0&&!placements.Any(x=>x.Conformed);
  var session=live;
  liveChanging=true;
  try{action();}finally{liveChanging=false;}
  if(live==session&&(kind!="edited"||past))return;
  int limit=kind=="edited"?ProjectEnd:kind=="original"?engine.duration:end;
  if(kind=="edited")foreach(var r in skipTimes)if(r[0]<=at&&at<r[1])at=r[1];
  if(at>=limit){Stop();MoveHead(resumeAt=limit);status.Text="Playback finished.";return;}
  paused=true;resumeInside=inside;
  PlayFrom(kind,at,limit,true);
 }
 void SeekLane(int t){
  if(live!=null){
   if(!prefs.SeekSelection)return;
   PlayFrom(lastMode=="edited"?"edited":"original",t,lastMode=="edited"?ProjectEnd:engine.duration,true);
  }else{Stop();MoveHead(resumeAt=t);ShowStill(t);}
 }
 Button allEdits,editReview;
 bool onlyPending;
 bool Pending(Cut c){
  return !c.Manual&&!c.Reviewed&&!c.Use&&(mode.SelectedIndex==2||mode.SelectedIndex==1&&!c.Certain);
 }
 void ReviewTabs(){
  allEdits=Btn("All edits",0,0,96,delegate{SwitchReview(false);});
  editReview=Btn("Edit Review",0,0,164,delegate{SwitchReview(true);});
  hints.SetToolTip(editReview,"Check to apply a suggestion. Right-click a suggestion to keep the original.");
  list.MouseDown+=delegate(object sender,MouseEventArgs e){
   if(busy||engine==null||e.Button!=MouseButtons.Right)return;
   int i=list.IndexFromPoint(e.Location);if(i<0)return;
   var c=(Cut)list.Items[i];if(!Pending(c))return;
   NewMenu();
   Option("Apply suggestion",delegate{LiveChange(()=>Decide(c,true),true);});
   Option("Keep original",delegate{LiveChange(()=>Decide(c,false),true);});
   ShowActions(list,e.Location);
  };
  ReviewCount();
 }
 void LayoutReview(){
  review.Visible=inBundle;
  allEdits.Visible=editReview.Visible=!inBundle;
  if(inBundle)return;
  var r=review.Bounds;
  if(sourceOnly){
   int gap=6,outer=(r.Width-gap*2-18)/3;
   allEdits.SetBounds(r.Left,r.Top,outer,r.Height);
   subtitleButton.SetBounds(r.Right-outer,r.Top,outer,r.Height);
   editReview.SetBounds(allEdits.Right+gap,r.Top,subtitleButton.Left-allEdits.Right-2*gap,r.Height);
   return;
  }
  int half=(r.Width-6)/2;allEdits.SetBounds(r.X,r.Y,half,r.Height);editReview.SetBounds(r.X+half+6,r.Y,r.Width-half-6,r.Height);
 }
 void ReviewCount(){
  if(allEdits==null)return;
  int n=engine==null?0:engine.cuts.Count(Pending);
  editReview.Text="Edit Review ("+n+")";
  foreach(var b in new[]{allEdits,editReview}){
   bool on=(b==editReview)==onlyPending;
   b.BackColor=on?mint:panel;b.ForeColor=on?ink:Color.White;
  }
 }
 void SwitchReview(bool pending){
  if(busy)return;
  onlyPending=pending;ClearMainSelection();Rebuild();
  status.Text=pending?"Check to apply. Right-click to keep the original.":"Showing all edits.";
 }
 void Decide(Cut c,bool use){
  if(engine==null||!engine.cuts.Contains(c)||busy)return;
  Remember("Change Main decision");c.Use=use;c.Reviewed=true;
  Rebuild();UpdateSummary();UpdateTools();
 }
 void ToggleMute(){
  if(movie==null||Lane<0||selection==null||picked!=null||ManualVideo||compact)return;
  int i=Lane,a=selection.A,b=selection.B;
  if(movie.Roles[i]==Role.Exclude){status.Text="Unmute the excluded track first.";return;}
  if(b<=a)return;
  var prior=engine.cuts.FirstOrDefault(c=>c.Track==i&&c.Mute&&c.Use&&c.A<=a&&c.B>=b);
  if(prior!=null&&prior.A==a&&prior.B==b){
   Decide(prior,false);selection=prior;status.Text="Audio restored.";return;
  }
  Remember(prior!=null?"Restore Main audio":"Mute Main audio");
  var next=new List<Cut>();
  foreach(var c in engine.cuts){
   if(!c.Mute||c.Track!=i||c.A>=b||c.B<=a){next.Add(c);continue;}
   if(c.A<a)next.Add(c.Fragment(c.A,a));
   if(c.B>b)next.Add(c.Fragment(b,c.B));
  }
  var part=new Cut{Track=i,A=a,B=b,Use=prior==null,Manual=true,Mute=true,Label="Mute T"+(i+1)+"   ·   Event"};
  next.Add(part);engine.cuts=next.OrderBy(c=>c.A).ToList();
  Rebuild();SelectSpan(part,false);UpdateSummary();
  status.Text=part.Use?"Audio muted. M restores it.":"Audio restored.";
 }
}
public partial class Engine {
 // Word timing and the second transcript complement one another. Keep the
 // acoustic anchors for stutters that the language model silently rewrites.
 static readonly System.Text.RegularExpressions.Regex Emphasis=new System.Text.RegularExpressions.Regex(
  @"^(?:[0-9]+|zero|one|two|three|four|five|six|seven|eight|nine|ten|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred|wait|stop|no|yes|yeah|yep|bye|ok|okay|very|so|really|please|wow|go|hey|right|oh|ha|haha|hehe|again|well|more|much|now|never|way|hold|look|easy|great|good|sure|there|that|had)$");
 static bool Intentional(string[] text,int i,int count){
  if(count==1)return Emphasis.IsMatch(text[i]);
  if(count<=3&&text.Skip(i).Take(count).All(x=>Emphasis.IsMatch(x)))return true;
  return count==2&&(text[i]=="hold"&&text[i+1]=="on"||text[i]=="come"&&text[i+1]=="on"||text[i]=="oh"&&text[i+1]=="my");
 }
 // Only look beyond a mismatched word if the two attempts share substantial
 // context and there is a correction cue or a pause before the restart.
 static int Corrected(string[] t,Word[] w,int i,int j,int prefix){
  int len=j-i;
  if(len<5||len>70||prefix<2||prefix==len)return 0;
  int stop=j;
  while(stop>i+prefix&&(Filler(t[stop-1])||t[stop-1]=="sorry"||t[stop-1]=="rather"||t[stop-1]=="actually"))stop--;
  if(stop>=i+prefix+2&&t[stop-2]=="i"&&t[stop-1]=="mean")stop-=2;
  bool cue=stop!=j;
  int prev;
  bool pause=w[j-1].offsets.TryGetValue("to",out prev)&&w[j].offsets["from"]-prev>=380;
  if(!cue&&!pause)return 0;
  int best=prefix;
  for(int shift=-2;shift<=2;shift++){
   int shared=prefix;
   for(int k=prefix;k<stop-i&&j+k+shift<t.Length;k++)
    if(k+shift>=prefix&&t[i+k]==t[j+k+shift])shared++;
   best=Math.Max(best,shared);
  }
  return best>=4&&best*100>=(stop-i)*(cue?60:80)&&j+best<=t.Length?best:0;
 }
 void BridgeQuiet(bool[] spoken,int db,bool always=false){
  Cut prev=null;
  foreach(var c in cuts){
   if(prev!=null&&c.A>prev.B&&c.A-prev.B<=240&&(always||prev.Use==c.Use)){
    bool safe=true;
    for(int k=prev.B/10;k<levels.Count&&k*10<c.A;k++)
     if(spoken[k]||levels[k]>=db){safe=false;break;}
    if(safe){if(prev.Use&&!c.Use)c.A=prev.B;else prev.B=c.A;}
   }
   if(prev==null||prev.B<c.B)prev=c;
  }
 }
 public static int AnalysisMode=1;
 public static bool RemoveLaugh;
 internal static int SpeechThreads{
  get{
   int n=Environment.ProcessorCount;
   return Math.Max(1,AnalysisMode==0?Math.Min(3,n/4):AnalysisMode==2?Math.Min(16,n-1):Math.Min(8,n/2));
  }
 }
 internal static int SoundThreads{get{return AnalysisMode==0?1:AnalysisMode==2?Math.Min(6,Math.Max(2,Environment.ProcessorCount/2)):3;}}
}
