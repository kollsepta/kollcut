using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;

partial class Studio {
 public class SavedSource {
  public TitleCard Title;
  public Session Bundle;
  public string File,Name;
  public Movie Media;
  public bool Image;
  public int[] Mutes,Resumed;
  public long Stamp;
 }
 public class Session {
  public bool LocalClipCaptions;
  public int DirectStart;
  public CaptionTrack[] Captions;public SpeechWord[][] Timing;
  public int[] MusicGains;public bool[] MusicMuted;
  public Addition[] Extras;
  public SavedSource[] Files;
  public Placement[] Items;
  public int[] Owners,Splits;
  public Placement Base;
  public Cut[] Cuts;
  public AudioCurve VoiceFx;public AudioCurve[] SongFx;
  public int VisualCount,VoiceGain,AudioLanes;
  public int Main,Head,Db,Gap,Keep,Mode;
  public bool ManualEditing;
  public int[][] Deleted;
  public bool Detect,NoSilence,NoSounds,NoRetakes;
  public bool? Advanced,Compact;
  public int RowsWanted;
  public bool? AutoRows;
  public string Script,Transcript;
  public string[] Words;
 }
 string recoveryFile,lastSave;
 DateTime nextBackup;
 bool backupDue;
 JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=64000000};
 void Checkpoint(){
  if(!prefs.AutoSave||engine==null||busy||sliding!=null||transforming!=null||dragging||live!=null||moving!=null||dragExtra!=null)return;
  string data=ProjectData();if(data!=lastSave){WriteData(recoveryFile,data);lastSave=data;backupDue=true;}
  if(backupDue&&DateTime.UtcNow>=nextBackup){
   WriteData(Path.ChangeExtension(recoveryFile,"autosave.kollcut"),data);
   backupDue=false;nextBackup=DateTime.UtcNow.AddMinutes(Math.Max(1,prefs.SaveMinutes));
  }
 }
 string ProjectData(){
  var s=new Session{LocalClipCaptions=!engine.BundleCaptions,VoiceFx=engine.VoiceFx,SongFx=engine.SongFx,AudioLanes=audioLanes,ManualEditing=engine.ManualLoad,Deleted=engine.Deleted.ToArray(),MusicGains=engine.MusicGains.ToArray(),MusicMuted=engine.MusicMuted.ToArray(),VoiceGain=engine.VoiceGain,Advanced=advanced,Compact=compact,AutoRows=autoRows,RowsWanted=rowsWanted,Splits=splits.ToArray(),VisualCount=visualCount,Extras=engine.Extras.ToArray(),
   Files=assets.Select(a=>new SavedSource{Title=a.Title,Bundle=a.Bundle,File=a.File,Name=a.Name,Media=a.Media,Image=a.Image,
    Mutes=a.Mutes.ToArray(),Resumed=a.Resumed.ToArray(),Stamp=File.GetLastWriteTimeUtc(a.File).Ticks}).ToArray(),
   Main=assets.IndexOf(main),Items=placements.ToArray(),Owners=placements.Select(p=>assets.IndexOf(p.Item)).ToArray(),
   Head=CurrentTime(),Base=engine.BaseFrame,Cuts=engine.cuts.ToArray(),Script=script.Text,
   NoSilence=noSilence,NoSounds=noSounds,NoRetakes=noRetakes,Detect=speech.Checked,Mode=mode.SelectedIndex,Db=(int)threshold.Value,Gap=(int)gap.Value,Keep=(int)pause.Value,
   Captions=engine.Captions.ToArray(),Timing=(movie==null?new[]{0}:movie.Tracks).Select(i=>engine.Timings.ContainsKey(i)?engine.Timings[i]:null).ToArray(),
   Transcript=engine.transcript,Words=movie==null?null:movie.Tracks.Select(i=>engine.Words.ContainsKey(i)?engine.Words[i]:null).ToArray()
  };
  return json.Serialize(s);
 }
 void WriteData(string file,string data){
  string tmp=file+"."+Guid.NewGuid()+".tmp";
  try{File.WriteAllText(tmp,data);if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);}
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static void ValidateCaptions(CaptionTrack[] tracks,Movie media){
  if(tracks!=null&&tracks.Length>0){
   if(media==null||tracks.Any(t=>t==null||t.Track<0||t.Track>=media.Roles.Length||t.Group<1||t.Group>6||t.Cues==null||!ValidStyle(t.Style)||t.Voices==null||t.Voices.Values.Any(v=>!ValidStyle(v))||t.Expected<0||t.Expected>6))throw new IOException("Invalid subtitle track.");
   foreach(var t in tracks){
    int last=0;
    foreach(var c in t.Cues){
     if(c==null||c.Speaker<0||c.Speaker>6||c.A<last||c.A>=c.B||c.B>media.Duration||c.Text==null||c.Style!=null&&!ValidStyle(c.Style)||c.Parts!=null&&c.Parts.Any(w=>w==null||w.Text==null))throw new IOException("Invalid subtitle timing or style.");
     last=c.B;
    }
   }
  }
 }
 static bool ValidStyle(CaptionStyle s){
  return s!=null&&!String.IsNullOrWhiteSpace(s.Face)&&s.Size>=8&&s.Size<=300&&s.Outline>=0&&s.Outline<=30&&s.X>=0&&s.X<=100&&s.Y>=0&&s.Y<=100;
 }
 async Task Recover(string selected=null){
  string project=selected??recoveryFile;
  if(new FileInfo(project).Length>128000000)throw new IOException("Project file is too large.");
  await OpenSession(json.Deserialize<Session>(File.ReadAllText(project)));
 }
 async Task OpenSession(Session s){
  if(s==null||s.Files==null||s.Main<0||s.Main>=s.Files.Length||s.Cuts==null||s.Items==null||s.Owners==null||s.Items.Length!=s.Owners.Length)
   throw new IOException("This file is missing required KollCut project data.");
  if(s.Db<threshold.Minimum||s.Db>threshold.Maximum||s.Gap<gap.Minimum||s.Gap>gap.Maximum||s.Keep<pause.Minimum||s.Keep>pause.Maximum||s.Mode<0||s.Mode>=mode.Items.Count)
   throw new IOException("Invalid project settings.");
  foreach(var media in s.Files)if(media.Media!=null)media.Media.ValidateFormat();
  if(s.Base!=null)s.Base.ValidateStyle();foreach(var clip in s.Items)clip.ValidateStyle();
  await RestoreBundles(s);
  var sources=s.Files.Select(f=>{
   if(!File.Exists(f.File)||File.GetLastWriteTimeUtc(f.File).Ticks!=f.Stamp)throw new IOException("Missing or modified media. "+f.File);
   if(f.Media!=null)f.Media.Path=f.File;
   return new Asset(f.File,f.Media,f.Image){Title=f.Title,Bundle=f.Bundle,Name=f.Name,Mutes=new HashSet<int>(f.Mutes),Resumed=new HashSet<int>(f.Resumed)};
  }).ToArray();
  foreach(var x in s.Extras??new Addition[0])if(!File.Exists(x.File))throw new IOException("Missing media. "+x.File);
  var a=sources[s.Main];
  for(int n=0;n<s.Items.Length;n++){
   var piece=s.Items[n];piece.Item=sources[s.Owners[n]];
   if(piece.RemovedAudio==null)piece.RemovedAudio=new int[0];
   var edit=piece.Review;if(edit==null)continue;
   if(piece.Item.Media==null||edit.Settings==null||edit.Settings.Roles==null||edit.Settings.Roles.Length!=piece.Item.Media.Roles.Length||
      edit.Gaps==null||edit.Marks==null||edit.Muted==null||edit.Decisions==null||edit.Decisions.Any(c=>c==null)||
      edit.Start<0||edit.End>piece.Item.Media.Duration||edit.End<=edit.Start||edit.Mode<0||edit.Mode>=mode.Items.Count||
      edit.Db<threshold.Minimum||edit.Db>threshold.Maximum||edit.Gap<gap.Minimum||edit.Gap>gap.Maximum||edit.Keep<pause.Minimum||edit.Keep>pause.Maximum)
    throw new IOException("Invalid clip review settings.");
   int last=-1;
   foreach(var cut in edit.Gaps){
    if(cut==null||cut.Length!=2||cut[0]<=last||cut[1]<=cut[0]||cut[1]>edit.End)throw new IOException("Invalid source cut.");
    last=cut[1];
   }
   ValidateCaptions(edit.SavedCaptions,edit.Settings);
   edit.Settings.Path=piece.Item.File;
   if(piece.Offset<0||piece.Length<1||(long)piece.Offset+piece.Length>piece.Available)throw new IOException("Invalid edited clip duration.");
  }
  if(s.Base!=null)s.Base.Item=a;
  ValidateCaptions(s.Captions,a.Media);
  if(!a.CanAnalyze||s.Items.Any(p=>p.LaneIndex<0||(!p.VideoRemoved&&p.LaneIndex>=s.VisualCount)||p.VideoRemoved&&!p.AudioPresent))throw new IOException("Invalid main source or visual track.");
  var draft=new Engine{ManualLoad=true};busy=true;Enable();BeginJob(draft,"Recovering timeline");
  try{
   await Task.Run(delegate{
    if(a.Media==null)draft.Analyze(a.File,"",-100,600,300,delegate{},false);
    else if(s.ManualEditing){draft.Video=a.Media;draft.duration=a.Media.Duration;}
    else draft.AnalyzeMovie(a.Media,"",-100,600,300,delegate{},false,true);
   });
   job.Check();draft.ManualLoad=s.ManualEditing;
   if(s.Deleted!=null)foreach(var r in s.Deleted){
    if(r==null||r.Length!=2||r[0]<0||r[1]<=r[0]||r[1]>draft.duration||draft.Deleted.Count>0&&r[0]<=draft.Deleted.Last()[1])throw new IOException("Invalid deleted interval.");
    draft.Deleted.Add(r);
   }
   draft.VoiceFx=s.VoiceFx;draft.SongFx=s.SongFx??new AudioCurve[0];draft.MusicGains=s.MusicGains??new int[0];draft.MusicMuted=s.MusicMuted??new bool[0];draft.VoiceGain=s.VoiceGain;draft.cuts=s.Cuts.ToList();
   foreach(var edit in draft.cuts)if(!edit.Manual&&edit.Use!=(s.Mode==0||s.Mode==1&&edit.Certain))edit.Reviewed=true;
   draft.transcript=s.Transcript;
   if(s.Captions!=null)draft.Captions=s.Captions.ToList();
   if(s.Timing!=null)for(int n=0;n<s.Timing.Length;n++)if(s.Timing[n]!=null)draft.Timings[n]=s.Timing[n];
   if(s.Words!=null)for(int n=0;n<s.Words.Length;n++)if(s.Words[n]!=null)draft.Words[n]=s.Words[n];
   main=null;placements.Clear();assets.Clear();assets.AddRange(sources);
   noSilence=s.NoSilence;noSounds=s.NoSounds;noRetakes=s.NoRetakes;script.Text=s.Script;threshold.Value=s.Db;gap.Value=s.Gap;pause.Value=s.Keep;mode.SelectedIndex=s.Mode;speech.Checked=s.Detect;
   draft.BundleCaptions=inBundle&&!s.LocalClipCaptions;
   draft.Extras=(s.Extras??new Addition[0]).ToList();UseMain(a,draft,true);audioLanes=Math.Max(1,Math.Min(256,s.AudioLanes));foreach(var piece in s.Items)piece.AudioLane=Math.Max(0,Math.Min(audioLanes-1,piece.AudioLane));splits.UnionWith((s.Splits??new int[0]).Where(t=>t>0&&t<draft.duration));visualCount=Math.Max(s.Items.Any(p=>!p.VideoRemoved)?1:0,s.VisualCount);placements.Clear();placements.AddRange(s.Items);assets.Clear();assets.AddRange(sources);LoadPeaks(null,audioGeneration);engine.BaseFrame=s.Base;Arrange();
   autoRows=s.AutoRows??true;
   rowsWanted=autoRows?Movie.MaxTracks:s.RowsWanted>=1&&s.RowsWanted<=Movie.MaxTracks?s.RowsWanted:Movie.MaxTracks;Arrange();
   UpdateSummary();MoveHead(resumeAt=Math.Max(0,Math.Min(s.Head,ProjectEnd-1)));status.Text="Timeline recovered.";
  }finally{EndJob(draft);if(engine!=draft)draft.Dispose();busy=false;Enable();ShowStill(CurrentTime());}
  SetAdvanced(s.Advanced??(placements.Count>0||HasInserts||assets.Count>1));
  if(s.Compact==true)SetCompact(true);
  SetView(0,ViewLength);ClearMainSelection();ShowStill(CurrentTime());
 }
 public void EnableRecovery(bool explicitProject=false){
  var gate=new Mutex(false,@"Local\KollCutBeta141Recovery");
  try{if(!gate.WaitOne(0)){gate.Dispose();return;}}catch(AbandonedMutexException){}
  var timer=new System.Windows.Forms.Timer{Interval=5000};
  bool clear=false;
  Shown+=async delegate{
   try{
    string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut");
    Directory.CreateDirectory(dir);recoveryFile=Path.Combine(dir,"RecoveryBeta141.json");
    if(explicitProject&&File.Exists(recoveryFile))return;
    if(File.Exists(recoveryFile)&&MessageBox.Show(this,"KollCut closed unexpectedly. Restore the last timeline? Choosing No discards the recovery copy.","KollCut recovery",MessageBoxButtons.YesNo)==DialogResult.Yes)await Recover();
    clear=true;timer.Start();
   }catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,ex.Message+" Recovery is disabled for this session.","KollCut recovery");}
  };
  timer.Tick+=delegate{try{Checkpoint();}catch(Exception){status.Text="Could not save the recovery copy.";timer.Stop();}};
  FormClosed+=delegate{
   timer.Dispose();
   try{if(clear&&File.Exists(recoveryFile))File.Delete(recoveryFile);}catch(IOException){}catch(UnauthorizedAccessException){}
   gate.ReleaseMutex();gate.Dispose();
  };
 }
}
