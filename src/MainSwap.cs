using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;

partial class Studio {
 Button clipScan;
 Placement AnalysisTarget(){
  if(sourceOnly||engine==null||movie==null||active==null||active.Media==null||!active.CanAnalyze||active==main&&!ManualVideo)return null;
  if(picked!=null&&picked.Item==active&&placements.Contains(picked))return picked;
  var matches=placements.Where(p=>p.Item==active).Take(2).ToArray();
  return matches.Length==1?matches[0]:null;
 }
 static List<int[]> ClipOmissions(SourceReview data,int start,int end,int duration){
  var result=new List<int[]>();
  if(start>0)result.Add(new[]{0,start});
  if(data!=null&&data.Hidden!=null)foreach(var g in data.Hidden){
   int a=Math.Max(start,g[0]),b=Math.Min(end,g[1]);
   if(a>=b)continue;
   if(result.Count>0&&result.Last()[1]>=a)result.Last()[1]=Math.Max(result.Last()[1],b);
   else result.Add(new[]{a,b});
  }
  if(end<duration){
   if(result.Count>0&&result.Last()[1]==end)result.Last()[1]=duration;
   else result.Add(new[]{end,duration});
  }
  return result;
 }
 Placement OutgoingMain(Placement slot){
  var p=engine.BaseFrame.Copy();
  p.X=slot.X;p.Y=slot.Y;p.W=slot.W;p.H=slot.H;
  p.At=slot.At;p.Offset=0;p.LaneIndex=slot.LaneIndex;p.AudioLane=slot.AudioLane;
  p.Conformed=slot.Conformed;p.Reflow(new List<int[]>());
  var enabled=movie.Tracks.Where(i=>movie.Roles[i]!=Role.Exclude&&!main.Mutes.Contains(i)&&p.HasStream(i)).ToArray();
  p.Sound=enabled.DefaultIfEmpty(-1).First();p.Extra=enabled.Skip(1).ToArray();
  p.Review=new SourceReview{
   Start=0,End=movie.Duration,Settings=movie.SaveSettings(),Muted=main.Mutes.ToArray(),Levels=p.Gain.ToArray(),
   Gaps=engine.SkipTimes().Where(g=>g[0]<movie.Duration).Select(g=>new[]{g[0],Math.Min(g[1],movie.Duration)}).ToArray(),
   Decisions=engine.cuts.Select(c=>c.Fragment(c.A,c.B)).ToArray(),Hidden=engine.Deleted.ToArray(),Marks=splits.ToArray(),
   Transcript=engine.transcript,Words=movie.Tracks.Select(i=>engine.Words.ContainsKey(i)?engine.Words[i]:null).ToArray(),
   SavedCaptions=engine.Captions.ToArray(),SavedTimes=movie.Tracks.Select(i=>engine.Timings.ContainsKey(i)?engine.Timings[i]:null).ToArray(),
   Db=(int)threshold.Value,Gap=(int)gap.Value,Keep=(int)pause.Value,Mode=mode.SelectedIndex,Speech=speech.Checked,
   NoSounds=noSounds,NoSilence=noSilence,NoRetakes=noRetakes,Fast=Engine.FastEnglish};
  p.Length=p.Available;
  return p;
 }
 async void PromoteClip(Placement slot,bool chooseTracks=false){
  if(slot.Speed!=1){status.Text="Restore the clip to 1× before analyzing it for Main.";return;}
  var outgoing=ManualVideo?null:OutgoingMain(slot);
  if(outgoing!=null&&outgoing.Length<=0){status.Text="Restore a frame of Main before switching.";return;}
  var item=slot.Item;var data=slot.Review;
  var media=(data==null?item.Media:data.Settings).SaveSettings();
  int start=data!=null&&slot.Offset==0?data.Start:slot.MediaAt(0);
  int end=Math.Min(media.Duration,data!=null&&slot.Offset+slot.Length==slot.Available?data.End:slot.MediaAt(slot.Length,false));
  if(end<=start)return;
  int oldSpeed=Engine.AnalysisMode;bool oldLaugh=Engine.RemoveLaugh,oldFast=Engine.FastEnglish;
  var scan=new ScanChoice{Mode=mode.SelectedIndex,Speed=oldSpeed,Laugh=oldLaugh,Replace=overrideCuts.Checked};
  if(chooseTracks&&!AnalysisSetup(media,scan))return;
  var stored=data;if(scan.Replace||chooseTracks)data=null;overrideCuts.Checked=false;
  if(scan.Apply!=null){busy=true;scan.Apply(this);}
  var draft=new Engine{ManualLoad=data!=null,NoSilence=noSilence,NoSounds=noSounds,NoRetakes=noRetakes,
   Deleted=ClipOmissions(stored,start,end,media.Duration)};
  int db=(int)threshold.Value,min=(int)gap.Value,keep=(int)pause.Value;
  bool detect=data==null&&speech.Checked,always=scan.Mode==0;
  string text=script.Text;
  Stop();busy=true;Enable();BeginJob(draft,data==null?"Analyzing for Main":"Restoring clip edits");
  try{
   bool quiet=false;
   try{await Task.Run(()=>draft.AnalyzeMovie(media,text,db,min,keep,delegate{},detect,always));}
   catch(Exception ex){
    if(data!=null||!ex.Message.StartsWith("No speech above"))throw;
    quiet=true;
   }
   if(quiet){
    job.Check();EndJob(draft);var omitted=draft.Deleted;draft.Dispose();
    draft=new Engine{ManualLoad=true,Deleted=omitted};BeginJob(draft,"Loading quiet video");
    await Task.Run(()=>draft.AnalyzeMovie(media,"",db,min,keep,delegate{},false,always));
   }
   job.Check();draft.ManualLoad=false;
   if(data!=null){
    draft.cuts=data.Decisions.Where(c=>c.B>start&&c.A<end).Select(c=>c.Fragment(Math.Max(start,c.A),Math.Min(end,c.B))).ToList();
    draft.transcript=data.Transcript??"";
    if(data.SavedCaptions!=null)draft.Captions=data.SavedCaptions.ToList();
    foreach(int i in media.Tracks){
     if(data.Words!=null&&i<data.Words.Length&&data.Words[i]!=null)draft.Words[i]=data.Words[i];
     if(data.SavedTimes!=null&&i<data.SavedTimes.Length&&data.SavedTimes[i]!=null)draft.Timings[i]=data.SavedTimes[i];
    }
   }else if(scan.Mode==2)foreach(var c in draft.cuts)c.Use=false;
   if(stored!=null&&chooseTracks){
    if(!scan.Replace)PreserveDecisions(stored.Decisions.Where(c=>c.B>start&&c.A<end).Select(c=>c.Fragment(Math.Max(c.A,start),Math.Min(c.B,end))),draft);
    if(stored.SavedCaptions!=null)draft.Captions=stored.SavedCaptions.ToList();
   }
   draft.SplitAcrossDeletions();
   // Only commit once decoding has succeeded. Other copies keep their own tab.
   int index=assets.IndexOf(item);
   if(placements.Any(p=>p!=slot&&p.Item==item)){
    item=new Asset(item.File,media,false){Name=item.Name};assets.Add(item);
   }
   item.Media=media;item.Mutes.Clear();
   foreach(int i in media.Tracks)if(!slot.HasStream(i)||stored!=null&&stored.Muted.Contains(i))item.Mutes.Add(i);
   int pos=placements.IndexOf(slot);placements.RemoveAt(pos);
   if(outgoing!=null){
    placements.Insert(pos,outgoing);
    assets.Remove(main);assets.Insert(Math.Min(index,assets.Count),main);
   }
   media.OutputWidth=movie.OutputWidth;media.OutputHeight=movie.OutputHeight;media.OutputRate=movie.OutputRate;
   var frame=slot.Copy();frame.VideoRemoved=false;frame.Item=item;frame.At=frame.Offset=0;frame.Length=media.Duration;
   frame.Review=null;frame.Conformed=false;frame.Reflow(new List<int[]>());
   if(outgoing==null)frame.Fit(media,1);
   else{
    var layout=engine.BaseFrame;
    frame.X=layout.X;frame.Y=layout.Y;frame.W=layout.W;frame.H=layout.H;
   }
   var newClock=new EditClock(draft.Deleted);
   foreach(var layer in placements){
    int at=newClock.Source(sourceClock.Display(layer.At));
    if(newClock.Source(sourceClock.Display(layer.At)+layer.Length,false)>at+layer.Length)layer.Conformed=true;
    layer.At=at;
   }
   mode.SelectedIndex=data!=null?data.Mode:scan.Mode;
   UseMain(item,draft,false,true);draft.BaseFrame=frame;
   if(stored!=null&&!scan.Replace)splits.UnionWith(stored.Marks.Where(n=>n>start&&n<end));
   UpdateSplits();UpdateSummary();SetView(0,ViewLength);MoveHead(resumeAt=start);
   LoadPeaks(null,audioGeneration);ClearPreview();Arrange();
   status.Text=outgoing==null?"Selected clip is now Main.":"Main switched. Previous edits are available in Analyze Clip.";
  }catch(OperationCanceledException){status.Text="Switch cancelled. Main unchanged.";}
  catch(Exception ex){Error(ex);}
  finally{EndJob(draft);if(engine!=draft){draft.Dispose();if(scan.Rollback!=null)scan.Rollback();Engine.FastEnglish=oldFast;Engine.AnalysisMode=oldSpeed;Engine.RemoveLaugh=oldLaugh;}busy=false;Enable();ShowStill(CurrentTime());}
 }
}
