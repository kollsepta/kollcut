using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;

partial class Studio {
 public class Preferences {
  public int PreviewMemory=1024,PreviewEdge=800,PreviewLimit=0;
  public bool CheckUpdates,SeptaRed;
  public bool SilverStrip,ClassicUnlocked; public int LogoId;
  public bool SeekSelection=true,RemoveLaugh=false;
  public int AnalysisMode=1;
  public bool SyncAudio=true,SyncMain=false,Snapping=true,SnapPlayhead=true,SnapCuts=true,SnapClips=true,Follow=true,Thumbnails=true,MuteImported=true,AutoSave=true,ConformMusic=true,CloseMusicGaps=false,Guides=true,CenterSnap=true,EdgeSnap=true;
  public int Visibility=0,SnapPixels=8,ImageSeconds=5,ImageSize=42,SaveMinutes=2;
  public string Device="Auto";
 }
 Preferences prefs=new Preferences();
 string prefFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Editor123.json");
 static readonly string[] devices={"Auto","AMD","NVIDIA","Intel","CPU"};
 Button preferences,redo;
 int sharedAudioHeight=42;
 int lastReviewMode,audioLanes=1;
 bool restoringEdits;
 Rail tabRail=new Rail(false);
 bool shiftRail;
 void Setup123(){
  try{if(File.Exists(prefFile))prefs=json.Deserialize<Preferences>(File.ReadAllText(prefFile))??new Preferences();}catch(Exception){prefs=new Preferences();}
  if(prefs.LogoId==1)prefs.ClassicUnlocked=true;
  if(!devices.Contains(prefs.Device))prefs.Device="Auto";
  LiveStream.CacheMB=Math.Max(64,Math.Min(4096,prefs.PreviewMemory));Engine.RenderChoice=prefs.Device;ApplyAnalysisPrefs();
  preferences=Btn("Settings",0,0,76,delegate{if(!busy)SettingsDialog();});
  redo=Btn("",0,0,33,delegate{History(true);});undo.Text="";
  ((ActionButton)redo).Glyph="\ue7a6";
  foreach(var b in new[]{undo,redo,preferences})((ActionButton)b).Menu=true;
  Controls.Add(tabRail);tabRail.Visible=false;
  tabRail.ValueChanged+=delegate{if(!shiftRail)ShiftTabs(tabRail.Value-tabOffset);};
  hints.SetToolTip(clip,"Play the selected Main section");
  hints.SetToolTip(threshold,"Audio below this level counts as quiet.");
  hints.SetToolTip(gap,"Shortest quiet stretch to shorten, in seconds.");
  hints.SetToolTip(pause,"Seconds of silence left between phrases after a cut.");
 }
 void HistoryButtons(){
  if(redo==null)return;
  undo.Enabled=engine!=null&&!busy&&undoLayers.Count>0;
  redo.Enabled=engine!=null&&!busy&&redoLayers.Count>0;
  hints.SetToolTip(undo,"Undo "+(undo.Enabled?undoLayers.Last().Label:"")+"  Ctrl+Z");
  hints.SetToolTip(redo,"Redo "+(redo.Enabled?redoLayers.Last().Label:"")+"  Ctrl+Y");
 }
 void SettingsDialog(){
  using(var box=Popup("Settings")){
   box.MinimumSize=Size.Empty;box.AutoScroll=true;box.ClientSize=new Size(660,Math.Min(555,Screen.FromControl(this).WorkingArea.Height-60));box.FormBorderStyle=FormBorderStyle.FixedDialog;box.MaximizeBox=false;
   var draft=json.Deserialize<Preferences>(json.Serialize(prefs));
   var fields=new List<Action>();var reset=new List<Action>();
   reset.Add(delegate{draft.PreviewEdge=800;draft.PreviewLimit=0;});
   Action<string,int,int,int> title=(text,x,y,w)=>box.Controls.Add(new Label{Text=text,ForeColor=mint,Left=x,Top=y,Width=w,Height=23});
   Action<string,string,int,int> toggle=(name,label,x,y)=>{
    var f=typeof(Preferences).GetField(name);
    var c=new CutOption{Left=x,Top=y,Width=305,Height=25,Text=label,Checked=(bool)f.GetValue(draft)};
    box.Controls.Add(c);fields.Add(()=>f.SetValue(draft,c.Checked));reset.Add(()=>c.Checked=(bool)f.GetValue(new Preferences()));
   };
   Action<string,string,int,int,int,int> number=(name,label,x,y,min,max)=>{
    var f=typeof(Preferences).GetField(name);
    box.Controls.Add(new Label{Left=x,Top=y+3,Text=label,Width=202});
    var n=new NumericUpDown{Left=x+207,Top=y,Width=77,Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,(int)f.GetValue(draft)))};
    box.Controls.Add(n);fields.Add(()=>f.SetValue(draft,(int)n.Value));reset.Add(()=>n.Value=(int)f.GetValue(new Preferences()));
   };
   title("Timeline and clip audio",20,15,290);title("Snapping and preview",338,15,290);
   var visibility=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList,Left=20,Top=41,Width=292};
   visibility.Items.AddRange(new[]{"Auto-hide after analysis","Auto-hide unless selected or pinned","Always show clip audio"});visibility.SelectedIndex=Math.Max(0,Math.Min(2,draft.Visibility));
   box.Controls.Add(visibility);fields.Add(()=>draft.Visibility=visibility.SelectedIndex);reset.Add(()=>visibility.SelectedIndex=0);
   toggle("SyncAudio","Resize all Clip audio rows together",20,70);
   toggle("SyncMain","Resize all Main audio rows together",20,98);
   toggle("MuteImported","Mute added videos by default",20,126);
   toggle("Follow","Scroll with playback",20,154);
   toggle("ConformMusic","Conform new music to Main cuts",20,182);
   toggle("CloseMusicGaps","Close gaps when deleting music",20,210);
   toggle("AutoSave","Save recovery copies automatically",20,238);
   number("SaveMinutes","Project backup interval (min)",20,270,1,60);
   toggle("Snapping","Snap while dragging on the timeline",332,42);
   toggle("SnapPlayhead","Snap clips to the playhead",332,70);
   toggle("SnapCuts","Snap to Main cuts",332,98);
   toggle("SnapClips","Snap to other clips",332,126);
   toggle("Thumbnails","Show clip thumbnails",332,154);
   toggle("CenterSnap","Snap to the center of the preview",332,182);
   toggle("EdgeSnap","Snap to project edges",332,210);
   toggle("Guides","Show preview alignment guides",332,238);
   number("SnapPixels","Snapping distance (pixels)",332,270,2,24);
   number("ImageSeconds","New image duration (seconds)",20,307,1,600);
   number("ImageSize","New clip size (%)",332,307,5,100);
   title("Share MP4    /    H.264 video and stereo AAC audio",20,357,602);
   var device=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList,Left=20,Top=383,Width=406};
   device.Items.AddRange(new[]{"Automatic   ·   Dedicated GPU, then CPU","AMD Radeon   ·   AMF","NVIDIA   ·   NVENC","Intel Arc   ·   Quick Sync","CPU   ·   Software encoding"});
   device.SelectedIndex=Math.Max(0,Array.IndexOf(devices,draft.Device));
   var detect=new ActionButton{Text="Detect GPU",Left=440,Top=380,Width=185,Height=32};
   var result=new Label{Left=20,Top=425,Width=605,Height=86,Text="Choose a device directly or detect a compatible dedicated GPU. If hardware encoding fails, KollCut uses the CPU for that export. Your selection stays saved.\n\nFor a large lossless archive, use File → Export lossless."};
   detect.Click+=async delegate{
    detect.Enabled=device.Enabled=false;result.Text="Checking dedicated GPUs with a short test encode…";
    var found=await Task.Run(()=>EncoderDevice.Detect("Auto"));
    if(box.IsDisposed)return;
    device.SelectedIndex=0;result.Text=found==null?"No supported dedicated GPU passed the test. Sharing will use the CPU.":"Recommended   ·   "+found.Name+"\n"+(found.Vendor=="AMD"?"AMD AMF":found.Vendor=="NVIDIA"?"NVIDIA NVENC":"Intel Quick Sync")+" H.264 passed. Choose Save to use automatic detection.";
    detect.Enabled=device.Enabled=true;
   };
   result.Height=44;
   result.Text="If GPU encoding fails, sharing switches to CPU. For lossless video use File → Export lossless.";
   number("PreviewMemory","Max preview cache (MB)",20,474,64,4096);
   title("Allocated as needed for playback",332,477,298);
   toggle("SeekSelection","Seek on selection during playback",20,507);
   toggle("RemoveLaugh","Remove laughter with vocal noises",332,507);
   var perf=AnalysisChoice(draft.AnalysisMode);
   perf.SetBounds(20,545,202,29);box.Controls.Add(perf);
   var hint=PerformanceHint(perf);hint.SetBounds(233,540,393,65);box.Controls.Add(hint);
   fields.Add(()=>draft.AnalysisMode=perf.SelectedIndex);reset.Add(()=>perf.SelectedIndex=1);
   box.Controls.Add(new Label{Text="Theme",Left=21,Top=607,Width=52,Height=23});
   var themeChoice=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList,Left=79,Top=604,Width=209};
   themeChoice.Items.AddRange(new[]{"KollCut Classic","Septa Red"});themeChoice.SelectedIndex=draft.SeptaRed?1:0;
   themeChoice.Items.Add("Silver Strip");if(draft.SilverStrip)themeChoice.SelectedIndex=2;
   box.Controls.Add(themeChoice);reset.Add(()=>themeChoice.SelectedIndex=0);
   var logoChoice=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList,Left=398,Top=604,Width=226};
   var ids=Enumerable.Range(0,LogoLibrary.Names.Length).Where(i=>LogoLibrary.Available(i,draft.ClassicUnlocked)).ToList();
   foreach(int id in ids)logoChoice.Items.Add(LogoLibrary.Names[id]);
   logoChoice.SelectedIndex=Math.Max(0,ids.IndexOf(draft.LogoId));
   box.Controls.Add(new Label{Text="Logo",Left=310,Top=607,Width=48,Height=23});
   box.Controls.Add(logoChoice);reset.Add(()=>logoChoice.SelectedIndex=0);
   var sampleLogo=new WavePanel();
   sampleLogo.SetBounds(360,600,32,32);
   sampleLogo.Paint+=(sender,args)=>{
    int id=ids[logoChoice.SelectedIndex];
    args.Graphics.DrawImage(LogoLibrary.Mark(id==0?(themeChoice.SelectedIndex==0?4:themeChoice.SelectedIndex+1):id,38),0,0,32,32);
   };
   box.Controls.Add(sampleLogo);
   logoChoice.SelectedIndexChanged+=delegate{sampleLogo.Invalidate();};
   themeChoice.SelectedIndexChanged+=delegate{sampleLogo.Invalidate();};
   var languageButton=new ActionButton{Text="Languages…",Left=185,Top=645,Width=165,Height=35};box.Controls.Add(languageButton);
   languageButton.Click+=delegate{LanguagePanel(box);};
   var defaults=new ActionButton{Text="Restore defaults",Left=20,Top=645,Width=151,Height=35};
   defaults.Click+=delegate{foreach(var action in reset)action();device.SelectedIndex=0;};
   var ok=new ActionButton{Text="Save",Left=512,Top=645,Width=113,Height=35,BackColor=mint,ForeColor=ink};
   var cancel=new ActionButton{Text="Cancel",Left=388,Top=645,Width=113,Height=35,DialogResult=DialogResult.Cancel};
   box.Controls.AddRange(new Control[]{device,detect,result,defaults,ok,cancel});
   box.CancelButton=cancel;box.SuspendLayout();
   var timeline=new List<Control>();var performance=new List<Control>();
   foreach(Control c in box.Controls){
    if(c.Top>=600){c.Top-=139;continue;}
    if(c.Top>=350){
     performance.Add(c);c.Top-=271;
     if(c==perf||c==hint)c.Top+=50;
     else if(c.Top>=200)c.Top+=22;
    }else{
     timeline.Add(c);c.Top+=72;
     if(c.Left>=332&&c.Left!=338)c.Left+=6;
     if(c is CheckBox)c.Width=286;
    }
   }
   var detail=new Label{Text="Analysis speed",ForeColor=mint};detail.SetBounds(20,293,254,22);
   var previewHint=new Label{Text="For playback quality and frame rate, open Project settings above the video preview.",ForeColor=dim};
   previewHint.SetBounds(20,394,602,38);
   performance.Add(detail);performance.Add(previewHint);
   var editTab=new ActionButton{Text="Timeline and snapping",Glyph="\u000a"};
   var speedTab=new ActionButton{Text="Performance and export",Glyph="\ue9e9"};
   editTab.SetBounds(12,15,179,37);speedTab.SetBounds(196,15,199,37);languageButton.SetBounds(400,15,126,37);
   var updates=new ActionButton{Text="Updates…"};updates.SetBounds(531,15,112,37);box.Controls.Add(updates);
   updates.Click+=delegate{if(detect.Enabled&&!busy)UpdateDialog(box,draft);};
   reset.Add(()=>draft.CheckUpdates=false);
   box.Controls.AddRange(new Control[]{editTab,speedTab,detail,previewHint});
   bool fastPage=false;
   Action<bool> show=fast=>{
    fastPage=fast;box.SuspendLayout();
    foreach(var c in timeline)c.Visible=!fast;
    foreach(var c in performance)c.Visible=fast;
    editTab.BackColor=fast?panel:mint;editTab.ForeColor=fast?Color.White:ink;
    speedTab.BackColor=fast?mint:panel;speedTab.ForeColor=fast?ink:Color.White;
    box.ResumeLayout();box.Invalidate(true);
   };
   editTab.Click+=delegate{show(false);};speedTab.Click+=delegate{show(true);};
   foreach(var c in timeline.Concat(performance))if(c is Label||c is CheckBox)c.BackColor=Surface.Tile;
   detect.OnTile=true;
   box.Paint+=(o,e)=>{
    var at=box.AutoScrollPosition;
    e.Graphics.TranslateTransform(at.X,at.Y);
    if(fastPage){
     DialogCard(e.Graphics,10,69,637,138);
     DialogCard(e.Graphics,10,214,637,232);
    }else{
     DialogCard(e.Graphics,10,69,313,377);
     DialogCard(e.Graphics,329,69,318,377);
    }
   };
   box.ResumeLayout();Theme(box);show(false);
   bool appearanceOnly=false;
   ok.Click+=delegate{
    if(!detect.Enabled)return;
    foreach(var field in fields)field();draft.Device=devices[device.SelectedIndex];
    appearanceOnly=json.Serialize(prefs)==json.Serialize(draft);
    draft.LogoId=ids[logoChoice.SelectedIndex];draft.SeptaRed=themeChoice.SelectedIndex==1;
    draft.SilverStrip=themeChoice.SelectedIndex==2;
    try{Directory.CreateDirectory(Path.GetDirectoryName(prefFile));WriteData(prefFile,json.Serialize(draft));}catch(Exception ex){MessageBox.Show(box,ex.Message);return;}
    box.DialogResult=DialogResult.OK;
   };
   if(box.ShowDialog(this)!=DialogResult.OK){
    if(pendingUpdate!=null){
     Close();
     if(!IsDisposed){pendingUpdate.Dispose();pendingUpdate=null;}
    }
    return;
   }
   if(appearanceOnly){
    prefs.LogoId=draft.LogoId;prefs.SilverStrip=draft.SilverStrip;
    prefs.SeptaRed=draft.SeptaRed;ApplyAppearance();status.Text="Preferences saved.";return;
   }
   Stop();prefs=draft;ApplyAppearance();LiveStream.CacheMB=Math.Max(64,Math.Min(4096,prefs.PreviewMemory));Engine.RenderChoice=prefs.Device;ApplyAnalysisPrefs();
   if(engine!=null)engine.ConformMusic=prefs.ConformMusic;
   if(prefs.SyncAudio)manualSizes.Clear();
   if(prefs.SyncMain)mainSizes.Clear();
   RefreshRows();Arrange();InvalidateEdits();status.Text="Preferences saved.";
  }
 }
 void PlaybackLabels(){
  foreach(var b in new[]{play,original,clip}){
   bool on=live!=null&&lastMode==(b==play?"edited":b==original?"original":"clip");
   string label=(on?"Pause":"Play")+(b==play?"":b==clip?" Clip":" Original");
   bool lit=on||live==null&&b==play;
   ((ActionButton)b).Glyph=on?"\ue769":"\ue768";b.Text=label;b.BackColor=lit?mint:panel;b.ForeColor=lit?ink:Color.White;b.Invalidate();
  }
 }
 // All tracks paint the same column after their contents. Moving a tall
 // sibling HWND left stale pixels over the video, waveform and song panels.
 int headColumn=-1;
 Control[] headLanes;
 Panel headGrip=new WavePanel{BackColor=Surface.Colors.Grip,Cursor=Cursors.Hand,Visible=false};
 bool headReady;
 void SetupHead(){
  Controls.Add(headGrip);
  headLanes=new Control[]{strip,audioRows,inserts,lowerBar,wave,songs};
  foreach(var lane in headLanes)lane.Paint+=delegate(object sender,PaintEventArgs e){
   var c=(Control)sender;
   if(headColumn>=0)e.Graphics.FillRectangle(Brushes.White,headColumn-1,0,2,c.Height);
  };
  headGrip.Paint+=delegate(object o,PaintEventArgs e){
   int x=headColumn-Gutter+8;
   using(var b=new SolidBrush(mint))e.Graphics.FillPolygon(b,new[]{new Point(x-8,0),new Point(x+8,0),new Point(x,6)});
  };
  foreach(var handle in new[]{headGrip}){
   handle.MouseDown+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)StartScrub(handle,new MouseEventArgs(e.Button,1,handle.Left+e.X-wave.Left,0,0),true);};
   HookScrub(handle);
   handle.MouseWheel+=delegate(object o,MouseEventArgs e){if(!busy&&engine!=null)ZoomBy(e.Delta>0?.5:2,handle.Left+e.X-wave.Left);};
  }
  screen.Paint+=delegate(object o,PaintEventArgs e){
   if(transforming==null||!prefs.Guides)return;
   using(var pen=new Pen(mint)){
    if(guideX>=0)e.Graphics.DrawLine(pen,guideX,0,guideX,screen.Height);
    if(guideY>=0)e.Graphics.DrawLine(pen,0,guideY,screen.Width,guideY);
   }
  };
  headReady=true;Arrange();
 }
 void PositionHead(){
  if(!headReady)return;
  bool show=engine!=null&&spanMs>0&&playhead>=0&&InView(playhead);
  int next=show?(int)Pixel(playhead):-1;
  int top=strip.Visible?strip.Top:inserts.Visible?inserts.Top:wave.Top;
  int old=headColumn;headColumn=next;
  var before=headGrip.Bounds;
  if(show)headGrip.SetBounds(wave.Left+Gutter-8,top-6,wave.Width-Gutter+16,6);
  headGrip.Visible=show;
  if(old==next&&before==headGrip.Bounds)return;
  foreach(var lane in headLanes){
   if(!lane.Visible)continue;
   if(old>=0)lane.Invalidate(new Rectangle(old-2,0,4,lane.Height));
   if(next>=0)lane.Invalidate(new Rectangle(next-2,0,4,lane.Height));
  }
  if(show)headGrip.Invalidate();
  // Flush pending lane paints together before processing the next scrub.
  if(scrub!=null||live!=null){
   foreach(var lane in headLanes)if(lane.Visible)lane.Update();
   headGrip.Update();
  }
 }
 void AddTrackMenu(){
  NewMenu();Option("Add visual track",delegate{AddVisual(null);});
  Option("Add clip audio track",delegate{
   if(audioLanes>=256)return;
   Remember("Add clip audio track");audioLanes++;RefreshRows();Arrange();rowStart=Math.Max(0,TrackCount-sounds.Length);Arrange();
   status.Text="Drag a waveform vertically onto the new audio track.";
  });
  popup.Show(addTrack,new Point(0,addTrack.Height));
 }
 int guideX=-1,guideY=-1;
 float Align(float first,float last,float a,float b,out int marker){
  marker=-1;if((ModifierKeys&Keys.Alt)!=0)return 0;
  float best=prefs.SnapPixels+.01f,shift=0;
  for(int k=0;k<3;k++){
   if(k==1?!prefs.CenterSnap:!prefs.EdgeSnap)continue;
   float target=a+(b-a)*k/2,change=target-(first+(last-first)*k/2);
   if(Math.Abs(change)<best){best=Math.Abs(change);shift=change;marker=(int)target;}
  }
  return shift;
 }
}
