using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio {
 Button fileMenu,helpMenu;
 bool guardClose;
 string projectFile,savedData;
 bool SaveProject(bool choose){
  if(engine==null||busy)return false;
  Stop();
  try{
   string file=projectFile;
   if(choose||file==null)using(var d=new SaveFileDialog{Filter="KollCut project|*.kollcut",DefaultExt="kollcut",FileName=Path.GetFileNameWithoutExtension(path)+".kollcut"}){
    if(d.ShowDialog(this)!=DialogResult.OK)return false;file=d.FileName;
   }
   if(!file.EndsWith(".kollcut",StringComparison.OrdinalIgnoreCase))throw new IOException("Please use the .kollcut extension.");
   string data=ProjectData();WriteData(file,data);projectFile=file;savedData=data;
   Text=EditorName+" Beta 1.5.11   ·   "+Path.GetFileName(file);status.Text="Project saved.";return true;
  }catch(Exception ex){Error(ex);return false;}
 }
 bool CanLeave(){
  if(engine==null)return true;
  try{if(savedData==ProjectData())return true;}catch(Exception){}
  var answer=MessageBox.Show(this,"Save your project before closing it?","KollCut",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
  return answer==DialogResult.No||answer==DialogResult.Yes&&SaveProject(false);
 }
 void Blank(){
  if(!CanLeave())return;
  nextCanvas=null;Reset();assets.Clear();placements.Clear();main=active=null;path=null;movie=null;projectFile=savedData=null;
  picked=null;included.Clear();target.Items.Clear();script.Clear();source.Text="Import a recording";Text=EditorName+" Beta 1.5.11";
  compact=false;UpdateViewButton();Enable();Arrange();SetAdvanced(false);
 }
 static bool IsProject(string file){return file.EndsWith(".kollcut",StringComparison.OrdinalIgnoreCase);}
 void StartProject(string[] args,bool checkpoints=true){
  string file=args.FirstOrDefault(IsProject);
  if(checkpoints)EnableRecovery(file!=null);
  if(file!=null)Shown+=delegate{OpenProject(file);};
 }
 void OpenProject(){OpenProject(Choose("KollCut project|*.kollcut"));}
 async void OpenProject(string file){
  if(file==null||busy||!CanLeave())return;
  Stop();
  try{
   file=Path.GetFullPath(file);await Recover(file);projectFile=String.Equals(file,Path.ChangeExtension(recoveryFile,"autosave.kollcut"),StringComparison.OrdinalIgnoreCase)?null:file;savedData=ProjectData();Text=EditorName+" Beta 1.5.11   ·   "+Path.GetFileName(file);
   status.Text="Project opened.";
  }catch(OperationCanceledException){}catch(Exception ex){Error(ex);}
 }
 int Runway{get{return advanced&&!compact&&engine!=null&&startMs+spanMs>=ViewLength?38:0;}}
 int PlotWidth{get{return Math.Max(1,wave.Width-Gutter-Runway);}}
 Control scrub;
 bool resumeScrub;
 Timer stretch=new Timer{Interval=40};
 int stretchMs,stretchX,stretchY,dragStart;
 bool StartScrub(Control c,MouseEventArgs e,bool anywhere){
  if(e.Button!=MouseButtons.Left||e.X<Gutter||engine==null||busy||spanMs<=0||(ModifierKeys&Keys.Shift)!=0)return false;
  if(!anywhere&&(CtrlPick||c!=headGrip&&!HeadHit(e.X)))return false;
  ClearMainSelection();resumeScrub=live!=null;Stop();scrub=c;c.Cursor=Cursors.Hand;c.Capture=true;if(anywhere)ScrubAt(e.X,false);return true;
 }
 void ScrubAt(int x,bool magnet=true){
  int t=SnapTime(x,!magnet||(ModifierKeys&Keys.Alt)!=0);
  if(playhead==t)return;
  MoveHead(resumeAt=t);range.Text=Clock(ViewTime(resumeAt));
  RequestScrub(resumeAt);
 }
 void HookScrub(Control c){
  c.MouseMove+=delegate(object o,MouseEventArgs e){if(scrub==c)ScrubAt(c==headGrip?c.Left+e.X-wave.Left:e.X);else if(c!=strip)c.Cursor=c==headGrip||HeadHit(e.X)||c==wave&&e.Y>=MainArea&&e.X>=Gutter?Cursors.Hand:c==wave?Cursors.Cross:Cursors.Default;};
  c.MouseUp+=delegate{
   if(scrub!=c)return;
   scrub=null;SetSnap(-1);c.Capture=false;
   if(!resumeScrub)FinishScrub();
   else PlayFrom(lastMode=="original"?"original":"edited",resumeAt,ProjectEnd,true);
  };
  c.MouseCaptureChanged+=delegate{if(!c.Capture&&scrub==c){scrub=null;SetSnap(-1);FinishScrub();}};
 }
 void SetupScrub(){
  HookScrub(wave);HookScrub(strip);HookScrub(audioRows);HookScrub(songs);HookScrub(inserts);
  stretch.Tick+=delegate{
   if(sliding==null||!strip.Capture||Runway==0||stretchX<Gutter+PlotWidth||busy){stretch.Stop();return;}
   int pixels=Math.Max(1,Math.Min(10,(stretchX-Gutter-PlotWidth+7)/6));
   int step=Math.Max(1,(int)Math.Min(500,Math.Round(pixels*(double)spanMs/PlotWidth)));
   if((long)startMs+spanMs+step>int.MaxValue/2){stretch.Stop();return;}
   if(edge==1&&!sliding.Item.Image&&sliding.Offset+sliding.Length>=sliding.Available){stretch.Stop();return;}
   stretchMs+=step;startMs=dragStart+stretchMs;wave.Invalidate();
   LaneMove(strip,new MouseEventArgs(MouseButtons.Left,1,stretchX,stretchY,0));
  };
  FormClosed+=delegate{stretch.Dispose();};
 }
 void SetupDesk(){
  fileMenu=Btn("File",0,0,55,delegate{
   if(busy)return;NewMenu();
   Option("Project settings…",FormatDialog);
   Option("New project     Ctrl+N",Blank);Option("Open project…     Ctrl+O",OpenProject);
   string backup=Path.ChangeExtension(recoveryFile,"autosave.kollcut");
   if(File.Exists(backup))Option("Open automatic backup…",delegate{OpenProject(backup);});
   if(engine!=null){
    Option("Save project     Ctrl+S",delegate{SaveProject(false);});
    Option("Save as…     Ctrl+Shift+S",delegate{SaveProject(true);});
   }
   popup.Items.Add(new ToolStripSeparator());
   Option("Import media…",ImportFiles);Option("Import script…",ScriptDialog);
   if(engine!=null&&movie!=null){Option("Add text…",delegate{TextDialog(null);});}
   popup.Items.Add(new ToolStripSeparator());
   Option("Whisper   ·   "+Engine.ModelName+"   ›",delegate{
    NewMenu();
    Option("Large v3 Turbo   ·   Higher detail",delegate{Engine.FastEnglish=false;status.Text="Next transcription uses Large v3 Turbo.";});
    Option("Small English   ·   Faster",delegate{Engine.FastEnglish=true;status.Text="Next transcription uses Small English.";});
    Option(Engine.UseVulkan?"✓  Vulkan acceleration":"Enable Vulkan acceleration",delegate{Engine.UseVulkan=!Engine.UseVulkan;});
    popup.Show(fileMenu,new Point(0,30));
   });
   Option("Detection settings…",delegate{FirstImport(null,true);});
   if(engine!=null){
    Option("Check transcription",ShowText);if(movie!=null)Option("Subtitles…",EditSubtitles);
    popup.Items.Add(new ToolStripSeparator());
    if(movie!=null)Option("Share MP4    H.264 + AAC",delegate{ExportMedia(true);});
    Option(movie!=null?(movie.Share?"Export lossless archive":"Export MP4 with track settings"):"Export WAV",delegate{ExportMedia(false);});
   }
   popup.Items.Add(new ToolStripSeparator());Option("Exit",Close);popup.Show(fileMenu,new Point(0,30));
  });
  helpMenu=Btn("Help",0,0,55,delegate{
   NewMenu();
   for(int i=0;i<HelpCenter.Topics.Length;i++){
    int page=i;
    if(i==3)popup.Items.Add(new ToolStripSeparator());
    Option(HelpCenter.Topics[i],delegate{ShowHelpPage(page);});
    if(i==1)((ToolStripMenuItem)popup.Items[popup.Items.Count-1]).ShortcutKeyDisplayString="F1";
   }
   popup.Show(helpMenu,new Point(0,30));
  });
  ((ActionButton)fileMenu).Menu=((ActionButton)helpMenu).Menu=true;
  hints.SetToolTip(export,"Share MP4 uses H.264 video and stereo AAC. Use File for the lossless archive or separate audio tracks.");
 }
 void Guide(bool keys){ShowHelpPage(keys?1:0);}
 void ShowHelpPage(int page){
  using(var box=new HelpCenter(page,EditorName,Icon,Screen.FromControl(this).WorkingArea.Size)){
   DarkFrame(box);
   try{box.ShowDialog(this);}finally{EnsureEditorContext();}
  }
 }
}
