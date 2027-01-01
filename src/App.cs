using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using System.Threading.Tasks;
using System.Media;
using System.Collections.Generic;

sealed class BufferedCaption:Label {
 public BufferedCaption(){DoubleBuffered=true;ResizeRedraw=true;}
}
public partial class Studio : Form {
#if DEV_BUILD
 const string EditorName="KollCut.Dev";
#else
 const string EditorName="KollCut";
#endif

 TextBox script=new TextBox(); CheckedListBox list=new ReviewList();
 Label source,status,summary; Panel wave=new WavePanel();
 NumericUpDown threshold,gap,pause;
 CheckBox overrideCuts=new CutOption{Text="Override my cuts"};
 CheckBox speech=new CheckBox{Checked=true,Text="Detect retakes, fillers and vocal noises"};
 ComboBox mode=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};
 Button clip,export,play,original,load,txt,analyze;
 string path; Engine engine; SoundPlayer player;bool busy,changingMode;
 T Put<T>(T c,int x,int y,int w,int h) where T:Control{c.SetBounds(x,y,w,h);Controls.Add(c);return c;}
 Label Caption(string text,int x,int y,int w,int size,Color color){return Put(new BufferedCaption{Text=text,ForeColor=color,AutoEllipsis=true,Font=new Font("Segoe UI",size,FontStyle.Bold)},x,y,w,size+21);}
 Button Btn(string name,int x,int y,int w,EventHandler click,bool primary=false){
 var b=Put(new ActionButton{Text=name,BackColor=primary?mint:panel,ForeColor=primary?ink:Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand},x,y,w,38);b.FlatAppearance.BorderSize=0;b.Click+=click;return b;}
 NumericUpDown Setting(string title,int x,int min,int max,int value){
 titles.Add(Caption(title,0,0,126,9,dim));NumericUpDown field=min<0?new NumericUpDown():new Seconds();field.Maximum=max;field.Minimum=min;field.Value=value;field.Increment=min<0?1:50;return Put(field,x,482,114,30);}
 public Studio(){
 Text=EditorName+" Beta 1.7.1";StartPosition=FormStartPosition.CenterScreen;
 Font=new Font("Segoe UI",9);BackColor=ink;ForeColor=Color.White;DoubleBuffered=true;
 AutoScaleMode=AutoScaleMode.None;MinimumSize=new Size(1020,700);
 var rect=Screen.PrimaryScreen.WorkingArea;ClientSize=new Size(Math.Min(1390,rect.Width-60),Math.Min(880,rect.Height-85));
 load=Btn("Import media",28,80,130,delegate{ImportFiles();});
 source=Caption("Drop a recording, video or image here",172,89,668,10,Color.White);
 txt=Btn("Import script (optional)",0,0,100,delegate{ScriptDialog();});
 script.Multiline=true;script.ScrollBars=ScrollBars.Vertical;script.MaxLength=2000000;script.BackColor=panel;script.ForeColor=Color.White;script.BorderStyle=BorderStyle.None;
 Put(overrideCuts,0,0,136,24);
 hints.SetToolTip(overrideCuts,"For the next analysis only, start over with fresh cuts. Trimmed footage stays trimmed.");
 Put(speech,28,385,390,30);Put(mode,133,416,281,28);mode.Items.AddRange(new string[]{"Always cut","Review when unsure","Review all"});mode.SelectedIndex=0;speech.CheckedChanged+=delegate{SettingsChanged();};mode.SelectedIndexChanged+=delegate{
 int before=lastReviewMode;lastReviewMode=mode.SelectedIndex;
 if(engine==null||busy||restoringEdits)return;
 Remember("Change review mode");undoLayers.Last().Review=before;
 Stop();foreach(var c in engine.cuts)if(!c.Manual&&!c.Reviewed)c.Use=mode.SelectedIndex==0||mode.SelectedIndex==1&&c.Certain;
 Rebuild();UpdateSummary();status.Text="Mode applied to automatic cuts. Uncheck any section to keep it.";
 };
 threshold=Setting("Quiet below (dB)",28,-80,-15,-40);gap=Setting("Min silence (s)",160,300,5000,600);pause=Setting("Keep pause (s)",292,200,1500,300);
 analyze=Btn("Analyze for Main",28,535,122,Analyze,true);
 clipScan=Btn("Analyze Clip",156,535,110,delegate{var p=AnalysisTarget();if(p!=null)EditSource(p,true);});
 SetupMovie();SetupTimeline();
 list.BackColor=panel;list.ForeColor=Color.White;list.BorderStyle=BorderStyle.None;list.IntegralHeight=false;list.CheckOnClick=false;list.HorizontalScrollbar=true;
 Put(list,448,425,544,94);list.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){
  if(changingMode||syncing||engine==null||e.NewValue==e.CurrentValue)return;
  var c=(Cut)list.Items[e.Index];
  LiveChange(delegate{Remember("Change review decision");c.Reviewed=true;c.Use=e.NewValue==CheckState.Checked;UpdateSummary();UpdateTools();ReviewCount();},true);
  if(onlyPending&&IsHandleCreated)BeginInvoke(new Action(delegate{if(!IsDisposed&&onlyPending)Rebuild();}));
 };list.SelectedIndexChanged+=delegate{if(!syncing&&list.SelectedItem!=null){var selected=(Cut)list.SelectedItem;if(picked!=null)PickSource(main,null);deleteExtra=null;deleteTab=null;SingleSelection();SelectSpan(selected,true);}};
 clip=Btn("Play Clip",448,529,110,delegate{Listen("clip");});
 original=Btn("Play Original",566,529,144,delegate{Listen("original");});
 play=Btn("Play",718,529,144,delegate{Listen("edited");},true);
 stopButton=Btn("Pause",870,529,122,delegate{PausePlayback();});
 check=Btn("Check transcription",850,17,142,delegate{if(engine!=null)ShowText();});
 summary=Caption("",448,599,382,10,mint);export=Btn("Export WAV",850,590,142,Save,true);
 status=Caption("Import a recording or drop a file here.",28,654,969,10,dim);
 SetupJobs();SetupModes();SetupDesk();Setup123();BuildWorkspace();SetupSources();SetupHead();StartReviewBuffer();ApplyAppearance();TrashTips();SetupMeters();WatchSelection(this);
 AllowDrop=true;DragEnter+=delegate(object s,DragEventArgs e){if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
 DragDrop+=delegate(object sender,DragEventArgs e){DropFiles(e);};
 FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy){e.Cancel=true;status.Text="Please let processing finish before closing.";return;}if(guardClose&&!CanLeave()){e.Cancel=true;return;}CloseSources();Reset();};
 script.TextChanged+=delegate{SettingsChanged();};foreach(var control in new[]{threshold,gap,pause})control.ValueChanged+=delegate{SettingsChanged();};Reset();}
 string Choose(string filter){using(var d=new OpenFileDialog{Filter=filter})return d.ShowDialog()==DialogResult.OK?d.FileName:null;}
 void SetAudio(string f){Register(new Asset(f,null,false));}
 void SettingsChanged(){if(busy)return;Enable();if(path!=null)status.Text="Changes apply on next analysis.";}
 void Stop(){StopMonitor();if(player!=null){player.Stop();player.Dispose();player=null;}}
 void Reset(){playhead=-1;PositionHead();Stop();SetPicture(null);if(engine!=null)engine.Dispose();engine=null;ClearTimeline();list.Items.Clear();ReviewCount();summary.Text="";wave.Invalidate();Enable();if(path!=null)status.Text="Analyze to update suggestions.";}
 void Enable(){if(projectSettings!=null)projectSettings.Enabled=!busy;if(subtitleButton!=null)subtitleButton.Enabled=(!ManualVideo||inBundle)&&!busy&&engine!=null&&movie!=null;check.Enabled=!ManualVideo&&!busy&&engine!=null;mode.Enabled=!busy;speech.Enabled=load.Enabled=txt.Enabled=script.Enabled=threshold.Enabled=gap.Enabled=pause.Enabled=list.Enabled=!busy;
 SourceTools();export.Enabled=!busy&&engine!=null&&(!ManualVideo||placements.Count>0);original.Enabled=play.Enabled=export.Enabled;UpdateTools();wave.Invalidate();SourceLayout();}
 static string DurationLabel(int ms){
  if(ms<60000)return (Math.Floor(ms/100.0)/10).ToString("0.#")+"s";
  int sec=ms/1000;
  return (sec>=3600?(sec/3600)+":"+((sec/60)%60).ToString("00"):(sec/60).ToString())+":"+(sec%60).ToString("00");
 }
 void UpdateSummary(){
  InvalidateEdits();if(engine==null)return;
  MainRows();RefreshMap();RefreshLength();
  if(sourceOnly){
   int length=reviewEnd-reviewStart;
   int retained=clockMap.Display(reviewEnd)-clockMap.Display(reviewStart);
   summary.Text="Clip "+DurationLabel(length)+"    →    Edited "+DurationLabel(retained)+Environment.NewLine+
    DurationLabel(length-retained)+" removed    ·    "+engine.cuts.Count(c=>c.Use&&!c.Mute)+" cuts    ·    "+engine.cuts.Count(c=>c.Use&&c.Mute)+" muted";
   return;
  }
  int n=Math.Min(engine.duration,engine.RemovedTime());
   if(inBundle){summary.Text="Clip length   "+DurationLabel(ProjectEnd)+"     ·     "+placements.Count+" events"+Environment.NewLine+"Use Subtitles to caption the clip mix.";return;}
  if(ManualVideo){summary.Text="Manual edit   ·   "+DurationLabel(ProjectEnd+engine.ExtraTime)+Environment.NewLine+"Select a video to analyze its remaining footage.";return;}
  int count=engine.Deleted.Count+engine.cuts.Count(c=>c.Use&&!c.Mute);
  string estimate=movie!=null?"≈":"";
  summary.Text="Original "+DurationLabel(engine.duration)+"    →    Edited "+estimate+DurationLabel(ProjectEnd-n+engine.ExtraTime)+Environment.NewLine+
   estimate+DurationLabel(n)+" removed   ·   "+count+(count==1?" cut":" cuts")+"   ·   "+engine.cuts.Count(c=>c.Use&&c.Mute)+" muted";
 }
 async void Analyze(object sender,EventArgs e){EnsureEditorContext();
 bool manual=sender as string=="manual";if(sender!=analyze&&!manual&&!noSilence&&pause.Value>=gap.Value){status.Text="Keep must be shorter than the minimum gap.";return;}
 var candidate=active;
 if(candidate==null||!candidate.CanAnalyze||busy)return;
 if(!manual&&engine!=null&&movie!=null&&candidate.Media!=null&&(candidate!=main||ManualVideo)){
  var placement=AnalysisTarget();
  if(placement!=null&&(candidate!=main||placement.Review!=null||placements.Any(p=>p.Item==candidate&&p.Review!=null))){
   PromoteClip(placement,sender==analyze);return;
  }
  if(candidate!=main){status.Text="Select a video placement to analyze for Main.";return;}
 }
 var parts=ManualVideo&&!manual&&candidate.Media!=null?placements.Where(p=>p.Item==candidate).OrderBy(p=>p.At).ToArray():null;
 if(parts==null&&main!=null&&candidate!=main&&!ConfirmReplacement(candidate))return;
 var scan=new ScanChoice{Mode=mode.SelectedIndex,Speed=Engine.AnalysisMode,Laugh=Engine.RemoveLaugh,Replace=overrideCuts.Checked};
 var media=candidate.Media;
 int oldSpeed=Engine.AnalysisMode;bool oldLaugh=Engine.RemoveLaugh,oldFast=Engine.FastEnglish;
 if(!manual&&!sourceOnly&&sender==analyze){
  if(media!=null)media=media.SaveSettings();
  if(!AnalysisSetup(media,scan))return;
 }
 bool replaceCuts=!manual&&scan.Replace;
 if(!manual)overrideCuts.Checked=false;
 Compatibility.Record(manual?"manual loading":"analysis starting");Stop();busy=true;if(scan.Apply!=null)scan.Apply(this);Enable();var draft=new Engine{ManualLoad=manual,NoSilence=noSilence,NoSounds=noSounds,NoRetakes=noRetakes};if(main==candidate&&engine!=null)draft.Cache=engine.Cache;BeginJob(draft,manual?"Loading waveforms":"Analysis");bool detect=!manual&&speech.Checked,shortCuts=scan.Mode==0;string text=script.Text;int db=(int)threshold.Value,min=(int)gap.Value,keep=(int)pause.Value;
 try{
 if(parts!=null&&parts.Any(p=>p.Speed!=1))throw new InvalidOperationException("Restore speed to 1× before analyzing for Main.");
 if(parts!=null)draft.Deleted=Omitted(parts,candidate.Media.Duration);
 else if(main==candidate&&engine!=null)draft.Deleted=engine.Deleted;
 Action<string> progress=msg=>{};EnsureEditorContext();await Task.Run(()=>{if(candidate.Media==null){draft.SpeechLanguage=Lingua.Load().DefaultCode();draft.Analyze(candidate.File,text,db,min,keep,progress,detect,shortCuts);}else if(manual){draft.Video=candidate.Media;draft.duration=candidate.Media.Duration;}else draft.AnalyzeMovie(media,text,db,min,keep,progress,detect,shortCuts);});
 job.Check();bool same=engine!=null&&main==candidate;int head=same?CurrentTime():0;var savedSplits=splits.ToArray();
 if(scan.Mode==2)foreach(var c in draft.cuts)c.Use=false;
 if(same){
 draft.VoiceGain=engine.VoiceGain;draft.VoiceFx=engine.VoiceFx;draft.Captions=engine.Captions;
 foreach(var kv in engine.Timings)if(!draft.Timings.ContainsKey(kv.Key))draft.Timings[kv.Key]=kv.Value;
 foreach(var kv in engine.Words)if(!draft.Words.ContainsKey(kv.Key))draft.Words[kv.Key]=kv.Value;
 if(!replaceCuts)PreserveDecisions(engine,draft);}
 draft.SplitAcrossDeletions();
 if(parts!=null){
  var map=new EditClock(draft.Deleted);
  head=map.Source(map.Display(candidate.Media.Duration)>0?Math.Min(CurrentTime(),map.Display(candidate.Media.Duration)-1):0);
  savedSplits=parts.Skip(1).Select(p=>p.Offset).ToArray();
  foreach(var p in placements.Where(p=>p.Item!=candidate)){
   int start=map.Source(p.At);
   if(map.Source(p.End,false)-start>p.Length)p.Conformed=true;
   p.At=start;
  }
  candidate.Mutes.Clear();
  foreach(int i in candidate.Media.Tracks)if(!parts[0].Tracks.Contains(i))candidate.Mutes.Add(i);
 }
 var clipHistory=sourceOnly&&same?undoLayers.ToList():null;
 State beforeScan=clipHistory!=null?Snapshot():null;
 if(media!=candidate.Media){
  for(int i=0;i<media.Roles.Length;i++)if(media.Roles[i]!=candidate.Media.Roles[i]){candidate.Mutes.Remove(i);candidate.Resumed.Remove(i);}
  candidate.Media=media;mode.SelectedIndex=scan.Mode;
 }
 UseMain(candidate,draft);
 if(clipHistory!=null){
  beforeScan.Label="Reanalyze clip";undoLayers.AddRange(clipHistory);undoLayers.Add(beforeScan);
  if(undoLayers.Count>80)undoLayers.RemoveAt(0);
 }
 if(parts!=null){
  var frame=parts[0].Copy();frame.At=frame.Offset=0;frame.Length=draft.duration;draft.BaseFrame=frame;
 }
 if(same||parts!=null){if(!replaceCuts||parts!=null)splits.UnionWith(savedSplits);MoveHead(resumeAt=head);}
 Compatibility.Record("project ready");UpdateSummary();status.Text=manual?"Manual editing · Analyze when ready":draft.RecognitionWarning!=""?draft.RecognitionWarning:"Analysis complete   ·   100%     Click to seek or drag to select. Space plays or pauses.";}
 catch(OperationCanceledException){draft.Dispose();status.Text="Analysis cancelled.";}
 catch(Exception ex){if(engine!=draft)draft.Dispose();Error(ex);}finally{if(engine!=draft){if(scan.Rollback!=null)scan.Rollback();Engine.FastEnglish=oldFast;Engine.AnalysisMode=oldSpeed;Engine.RemoveLaugh=oldLaugh;}if(!IsDisposed&&!Disposing){EndJob(draft);busy=false;Enable();if(engine!=null)ShowStill(Math.Max(0,playhead));}}}
 void Error(Exception ex){Compatibility.Record("processing error",ex);status.Text="Processing stopped.";
 if(Opacity==0){Console.Error.WriteLine(ex);return;}
 MessageBox.Show(this,ex.GetBaseException().Message,"KollCut");
}
 void Save(object sender,EventArgs e){ExportMedia(movie!=null&&movie.Share);}
 async void ExportMedia(bool share){
 if(busy||engine==null)return;
 var output=movie==null?null:ExportSettings(share);
 if(movie!=null){if(output==null)return;share=output.Share;}
 using(var d=new SaveFileDialog{Filter=movie==null?"Wave audio|*.wav":"MP4 video|*.mp4",InitialDirectory=Path.GetDirectoryName(path),FileName=Path.GetFileNameWithoutExtension(path)+(share?" - Share":" - Edited")+(movie==null?".wav":".mp4"),OverwritePrompt=false}){
 if(d.ShowDialog()!=DialogResult.OK)return;string dest=d.FileName;
 if(File.Exists(dest)){status.Text="Choose a new filename. Existing files are protected.";return;}
 DismissExportNotice();busy=true;Enable();Stop();BeginJob(engine,"Export");bool completedExport=false;string temp=dest+"."+Guid.NewGuid()+".part";
 try{await Task.Run(()=>{try{if(movie==null)engine.Render(temp,0,engine.duration,true);else engine.MovieExport(temp,share:share,output:output);job.Check();File.Move(temp,dest);}finally{if(File.Exists(temp))File.Delete(temp);}});status.Text="100%   Saved "+(engine.RenderDevice!=""?engine.RenderDevice+"   ":job.Fallback?"using CPU fallback   ":"")+dest;completedExport=true;}
 catch(OperationCanceledException){status.Text="Export cancelled. No output saved.";}
 catch(Exception ex){Error(ex);}finally{EndJob(engine);busy=false;Enable();}
 if(completedExport)ExportNotice(dest);}}
 [STAThread]static void Main(string[] args){
  Compatibility.Record("startup");
  AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs ev){Compatibility.Record("fatal",ev.ExceptionObject as Exception);};
  Application.EnableVisualStyles();var studio=new Studio();studio.guardClose=true;
  if(!File.Exists(Lingua.Config))studio.Shown+=delegate{studio.BeginInvoke(new Action(()=>studio.LanguagePanel(studio)));};
  studio.StartProject(args);studio.StartUpdateCheck();Application.Run(studio);studio.FinishUpdate();
 }
}



