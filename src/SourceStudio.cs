using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;

// Published reviews are immutable. Reopening clones all mutable UI data.
public sealed class SourceReview {
 public int[][] Hidden=new int[0][];
 public CaptionTrack[] SavedCaptions;
 public SpeechWord[][] SavedTimes;
 public Cut[] Decisions;
 public int[][] Gaps;
 public int[] Marks,Muted,Levels;
 public AudioCurve[] Curves;
 public bool Fast;
 public string Transcript;
 public string[] Words;
 public int Start,End,Db,Gap,Keep,Mode;
 public bool Speech,NoSilence,NoSounds,NoRetakes;
 public Movie Settings;
 // Cached in media time. Moving or retiming a placement never changes the review.
 internal Dictionary<int,CaptionCue[][]> Runs;
 internal EditClock map;
 internal EditClock Map {get{return map??(map=new EditClock(Gaps.ToList()));}}
}
public partial class Placement {
 public SourceReview Review;
 public int[] RemovedAudio=new int[0];
 internal IEnumerable<CaptionCue[]> ClipCaptions(){
  var r=Review;
  if(r==null||r.SavedCaptions==null||r.SavedCaptions.Length==0||VideoRemoved)yield break;
  if(r.Runs==null)r.Runs=r.SavedCaptions.GroupBy(t=>t.Track).ToDictionary(g=>g.Key,
   g=>Engine.CaptionRuns(r.Settings,g,r.Gaps.ToList(),r.Decisions,r.Muted,false).ToArray());
  foreach(int i in Tracks){
   CaptionCue[][] lanes;
   if(HasStream(i)&&r.Runs.TryGetValue(i,out lanes))foreach(var lane in lanes)yield return lane;
  }
 }
 internal int Available {get{return PlayMs(Review==null?Item.Media.Duration:Review.Map.Display(Review.End));}}
 internal int MediaAt(int elapsed,bool right=true){
  int value=SourceMs(Offset+elapsed);
  return Review==null?value:Review.Map.Source(value,right);
 }
 internal int RawLength(int elapsed){return Math.Max(1,MediaAt(Length,false)-MediaAt(elapsed));}
 internal bool HasStream(int n){return Item.Media!=null&&n>=0&&n<Item.Media.Roles.Length&&!RemovedAudio.Contains(n);}
}
partial class Studio {
 bool sourceOnly;
 Label clipHint;
 Button applySource,leaveSource;
 SourceReview priorReview;
 int[] sourceGains;
 AudioCurve[] sourceCurves;
 SourceReview completed;
 int reviewStart,reviewEnd;
 void SourceLayout(){
  if(inBundle){BundleLayout();return;}
  if(!sourceOnly)return;
  if(main!=null)source.Text="Clip   ·   "+main.Name+"    /    "+System.IO.Path.GetFileName(main.File);
  workspaceMode.Visible=fileMenu.Visible=load.Visible=export.Visible=preferences.Visible=songs.Visible=false;
  subtitleButton.Visible=true;subtitleButton.Enabled=!busy&&engine!=null&&movie!=null&&movie.Roles.Length>0;
  overrideCuts.Visible=heading.Visible=analyze.Visible=clipScan.Visible=speech.Visible=mode.Visible=threshold.Visible=gap.Visible=pause.Visible=false;
  foreach(var label in titles)label.Visible=false;
  helpMenu.Visible=tracksButton.Visible=check.Visible=false;
  brand.Text="CLIP REVIEW";brand.SetBounds(46,7,155,28);
  undo.SetBounds(204,3,32,30);redo.SetBounds(240,3,32,30);
  status.SetBounds(288,7,ClientSize.Width-303,26);
  monitorLabel.Text="CLIP";
  applySource.SetBounds(17,52,side-138,38);
  leaveSource.SetBounds(side-114,52,97,38);
  clipHint.SetBounds(18,96,side-36,24);
  review.Text="Review clip cuts";review.SetBounds(15,141,side-30,28);
  int listTop=review.Bottom+6;
  PlaceReview(15,listTop,side-30,ClientSize.Height-layoutDepth-listTop-54);
  applySource.Enabled=!busy&&engine!=null;leaveSource.Enabled=!busy;
 }
 void EditSource(Placement p,bool analyzeAgain=false){
  if(busy||sourceOnly||!placements.Contains(p)||p.Item==main&&!ManualVideo||!p.Item.CanAnalyze||p.Item.Media==null)return;
  Stop();
  bool previousModel=Engine.FastEnglish,previousLaugh=Engine.RemoveLaugh;int previousSpeed=Engine.AnalysisMode;
  var scan=new ScanChoice{Clip=true};
  var selected=(p.Review==null?p.Item.Media:p.Review.Settings).SaveSettings();
  if((analyzeAgain||p.Review==null)&&!AnalysisSetup(selected,scan))return;
  try{using(var child=new Studio()){
   Engine.AnalysisMode=previousSpeed;Engine.RemoveLaugh=previousLaugh;
   child.PrepareSource(p,this,scan.Apply==null?null:scan,selected);
   if(child.ShowDialog(this)!=DialogResult.OK||child.completed==null)return;
   CommitReview(p,child.completed);
  }}finally{Engine.FastEnglish=previousModel;Engine.AnalysisMode=previousSpeed;Engine.RemoveLaugh=previousLaugh;}
 }
 void PrepareSource(Placement p,Studio parent,ScanChoice scan=null,Movie selected=null){
  var old=priorReview=p.Review;bool reset=scan!=null||parent.overrideCuts.Checked;parent.overrideCuts.Checked=false;sourceGains=p.Gain.ToArray();sourceCurves=p.Curves;
  if(old!=null&&!reset)Engine.FastEnglish=old.Fast;
  var media=selected??(old==null?p.Item.Media:old.Settings).SaveSettings();
  var item=new Asset(p.Item.File,media,false){Name=p.Item.Name};
  reviewStart=old==null?p.MediaAt(0):(p.Offset==0?old.Start:p.MediaAt(0));
  reviewEnd=old==null?p.MediaAt(p.Length,false):(p.Offset+p.Length==p.Available?old.End:p.MediaAt(p.Length,false));
  reviewEnd=Math.Min(media.Duration,reviewEnd);
  if(reset)old=null;
  speech.Checked=old==null?parent.speech.Checked:old.Speech;
  threshold.Value=old==null?parent.threshold.Value:old.Db;gap.Value=old==null?parent.gap.Value:old.Gap;
  pause.Value=old==null?parent.pause.Value:old.Keep;mode.SelectedIndex=old==null?parent.mode.SelectedIndex:old.Mode;
  noSilence=old==null?parent.noSilence:old.NoSilence;noRetakes=old==null?parent.noRetakes:old.NoRetakes;noSounds=old==null?parent.noSounds:old.NoSounds;
  if(scan!=null){scan.Apply(this);keepClipChoices=!scan.Replace;}
  if(priorReview!=null)item.Mutes.UnionWith(priorReview.Muted);
  item.Mutes.UnionWith(p.RemovedAudio);
  clipHint=Caption("Checked sections will be skipped in this clip.",0,0,320,9,dim);clipHint.BackColor=Surface.Tile;
  applySource=Btn("Apply clip edits and return",0,0,140,delegate{AcceptSource();},true);
  leaveSource=Btn("Cancel",0,0,98,delegate{if(!busy)DialogResult=DialogResult.Cancel;});
  ((ActionButton)applySource).OnTile=((ActionButton)leaveSource).OnTile=true;
  var tab=(ActionButton)subtitleButton;
  tab.Menu=false;tab.OnTile=true;tab.Glyph="";tab.BackColor=panel;tab.ForeColor=Color.White;
  sourceOnly=true;AllowDrop=false;StartPosition=FormStartPosition.CenterParent;
  ClientSize=new Size(Math.Min(parent.ClientSize.Width,1180),Math.Min(parent.ClientSize.Height,790));Text="Clip review   ·   "+p.Item.Name;
  assets.Add(item);active=item;BindMedia(item);SetAdvanced(false);Arrange();
  Shown+=delegate{BeginInvoke(new Action(()=>LoadSource(item,old)));};
 }
 bool keepClipChoices;
 async void LoadSource(Asset item,SourceReview old){
  busy=true;Enable();var draft=new Engine{NoSilence=noSilence,NoRetakes=noRetakes,NoSounds=noSounds,ManualLoad=old!=null};
  draft.Deleted=ClipOmissions(priorReview,reviewStart,reviewEnd,item.Media.Duration);
  int db=(int)threshold.Value,min=(int)gap.Value,keep=(int)pause.Value;
  bool detect=old==null&&speech.Checked,always=mode.SelectedIndex==0;
  BeginJob(draft,old==null?"Analyzing clip":"Opening clip edits");
  try{
   bool quiet=false;
   try{await Task.Run(()=>draft.AnalyzeMovie(item.Media,"",db,min,keep,delegate{},detect,always));}
   catch(Exception failure){
    if(old!=null||!failure.Message.StartsWith("No speech above"))throw;
    quiet=true;
   }
   if(quiet){
    job.Check();EndJob(draft);var omitted=draft.Deleted;draft.Dispose();
    draft=new Engine{ManualLoad=true,Deleted=omitted};BeginJob(draft,"Loading quiet clip");
    await Task.Run(()=>draft.AnalyzeMovie(item.Media,"",db,min,keep,delegate{},false,always));
    draft.RecognitionWarning="Quiet track. Select sections to skip manually.";
   }
   job.Check();draft.ManualLoad=false;
   if(old!=null)draft.cuts=old.Decisions.Where(c=>c.B>reviewStart&&c.A<reviewEnd).Select(c=>c.Fragment(Math.Max(c.A,reviewStart),Math.Min(c.B,reviewEnd))).ToList();
   else if(mode.SelectedIndex==2)foreach(var c in draft.cuts)c.Use=false;
   if(old!=null){
    draft.transcript=old.Transcript??"";
    if(old.Words!=null)foreach(int i in item.Media.Tracks)if(i<old.Words.Length&&old.Words[i]!=null)draft.Words[i]=old.Words[i];
   }
   if(priorReview!=null){
    if(priorReview.SavedCaptions!=null)
     draft.Captions=json.Deserialize<List<CaptionTrack>>(json.Serialize(priorReview.SavedCaptions));
    if(old!=null&&old.SavedTimes!=null)foreach(int i in item.Media.Tracks)
     if(i<old.SavedTimes.Length&&old.SavedTimes[i]!=null)draft.Timings[i]=old.SavedTimes[i].Select(w=>w.Copy()).ToArray();
   }
   if(keepClipChoices&&priorReview!=null)PreserveDecisions(priorReview.Decisions.Where(c=>c.B>reviewStart&&c.A<reviewEnd).Select(c=>c.Fragment(Math.Max(c.A,reviewStart),Math.Min(c.B,reviewEnd))),draft);
   draft.SplitAcrossDeletions();UseMain(item,draft);engine.BaseFrame.Gain=sourceGains;engine.BaseFrame.Curves=sourceCurves;
   if((old!=null||keepClipChoices)&&priorReview!=null)splits.UnionWith(priorReview.Marks.Where(n=>n>reviewStart&&n<reviewEnd));
   UpdateSplits();UpdateSummary();MoveHead(resumeAt=reviewStart);
   status.Text=draft.RecognitionWarning!=""?draft.RecognitionWarning:"Review this clip, then apply or cancel.";
  }catch(OperationCanceledException){DialogResult=DialogResult.Cancel;}
  catch(Exception ex){Error(ex);DialogResult=DialogResult.Cancel;}
  finally{EndJob(draft);if(engine!=draft)draft.Dispose();busy=false;Enable();if(engine!=null)ShowStill(CurrentTime());}
 }
 void AcceptSource(){
  if(busy||engine==null)return;
  var gaps=engine.SkipTimes().Select(r=>new[]{Math.Max(reviewStart,r[0]),Math.Min(reviewEnd,r[1])}).Where(r=>r[0]<r[1]).ToList();
  if(reviewStart>0)gaps.Insert(0,new[]{0,reviewStart});
  var merged=new List<int[]>();
  foreach(var g in gaps){if(merged.Count>0&&merged.Last()[1]>=g[0])merged.Last()[1]=g[1];else merged.Add(g);}
  if(new EditClock(merged).Display(reviewEnd)<Math.Max(1,Math.Floor(1000/movie.Fps))){status.Text="Restore at least one frame before applying.";return;}
  completed=SnapshotReview(reviewStart,reviewEnd,merged);
  DialogResult=DialogResult.OK;
 }
 SourceReview SnapshotReview(int reviewStart,int reviewEnd,List<int[]> merged){
  return new SourceReview{Hidden=engine.Deleted.ToArray(),SavedTimes=movie.Tracks.Select(i=>engine.Timings.ContainsKey(i)?engine.Timings[i]:null).ToArray(),SavedCaptions=engine.Captions.ToArray(),Words=movie.Tracks.Select(i=>engine.Words.ContainsKey(i)?engine.Words[i]:null).ToArray(),Fast=Engine.FastEnglish,Transcript=engine.transcript,Levels=engine.BaseFrame.Gain.ToArray(),Curves=engine.BaseFrame.Curves,Start=reviewStart,End=reviewEnd,Decisions=engine.cuts.ToArray(),Gaps=merged.ToArray(),Marks=splits.ToArray(),Muted=main.Mutes.ToArray(),Settings=movie.SaveSettings(),Mode=mode.SelectedIndex,Db=(int)threshold.Value,Gap=(int)gap.Value,Keep=(int)pause.Value,Speech=speech.Checked,NoSilence=noSilence,NoSounds=noSounds,NoRetakes=noRetakes};
 }
 void ExtractRange(int start,int end){
  if(busy||engine==null||movie==null)return;
  start=Math.Max(0,start);end=Math.Min(movie.Duration,end);
  var gaps=new List<int[]>();if(start>0)gaps.Add(new[]{0,start});
  foreach(var g in engine.SkipTimes()){
   int a=Math.Max(start,g[0]),b=Math.Min(end,g[1]);if(a>=b)continue;
   if(gaps.Count>0&&gaps.Last()[1]>=a)gaps.Last()[1]=Math.Max(gaps.Last()[1],b);
   else gaps.Add(new[]{a,b});
  }
  if(end<=start||new EditClock(gaps).Display(end)<Math.Max(1,1000/movie.Fps)){status.Text="Select at least one kept frame on Main.";return;}
  var data=SnapshotReview(start,end,gaps);
  data.Decisions=data.Decisions.Where(c=>c.B>start&&c.A<end).Select(c=>c.Fragment(Math.Max(start,c.A),Math.Min(end,c.B))).ToArray();
  data.Marks=data.Marks.Where(n=>n>start&&n<end).ToArray();
  data=json.Deserialize<SourceReview>(json.Serialize(data));
  var asset=new Asset(main.File,movie.SaveSettings(),false){Name=main.Name+" clip"};
  var p=NewPlacement(asset,start);p.Review=data;p.Length=p.Available;p.Gain=data.Levels.ToArray();p.Curves=data.Curves;
  if(!prefs.MuteImported)p.SetEnabled(movie.Tracks.Where(i=>movie.Roles[i]!=Role.Exclude&&!main.Mutes.Contains(i)));
  Stop();Remember("Create clip");assets.Add(asset);placements.Add(p);visualCount=Math.Max(1,visualCount);
  FocusLayer(p);Arrange();status.Text="Clip created. Choose Edit source to review its cuts.";
 }
 void CommitReview(Placement p,SourceReview reviewData){
  Remember("Edit source");int head=CurrentTime();
  p.Gain=reviewData.Levels.ToArray();p.Curves=reviewData.Curves??p.Curves;p.Review=reviewData;p.Offset=0;p.Length=p.Available;p.Reflow(skipTimes);
  var tracks=p.Tracks.Where(n=>!reviewData.Muted.Contains(n)).ToArray();
  p.Sound=tracks.DefaultIfEmpty(-1).First();p.Extra=tracks.Skip(1).ToArray();
  UpdateSummary();MoveHead(resumeAt=Math.Min(head,ProjectEnd-1));ClearPreview();FocusLayer(p,true);
  status.Text="Source edits applied to this clip. Right-click → Edit source to review them.";
 }
}
