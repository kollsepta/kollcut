using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Studio {
 readonly string[] types={".mp4",".mkv",".mov",".webm",".mp3",".wav",".png",".jpg",".jpeg",".bmp",".gif"};
 List<Asset> assets=new List<Asset>();
 Asset main,active;
 Placement picked;
 List<Placement> placements=new List<Placement>();
 WavePanel tabs=new WavePanel(),strip=new WavePanel();
 int tabOffset;
 ToolTip hints=new ToolTip();
 void CloseSources(){Stop();}
 bool ConfirmReplacement(Asset candidate){
  using(var box=new Form{Text="Replace current project?",ClientSize=new Size(500,220),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent,BackColor=ink,ForeColor=Color.White,Font=Font}){
   var title=new Label{Text="Analyze "+candidate.Name+" as the new main source?",AutoEllipsis=true,Font=new Font("Segoe UI",13,FontStyle.Bold)};
   title.SetBounds(18,18,462,34);
   var info=new Label{Text="Analyzing a new project will overwrite the previous one. After analysis succeeds, KollCut will remove the old main tab and its cuts. Other overlays keep their timestamps. Your original files stay on disk.",Font=new Font("Segoe UI",10)};
   info.SetBounds(20,62,460,92);
   var no=new ActionButton{Text="Cancel",DialogResult=DialogResult.Cancel};
   var yes=new ActionButton{Text="Analyze and replace",BackColor=mint,ForeColor=ink,DialogResult=DialogResult.Yes};
   no.SetBounds(181,166,110,36);yes.SetBounds(300,166,180,36);
   box.Controls.AddRange(new Control[]{title,info,no,yes});box.AcceptButton=no;box.CancelButton=no;Theme(box);
   return box.ShowDialog(this)==DialogResult.Yes;
  }
 }
 void ImportFiles(){
  if(busy||importing)return;
  try{
   string[] files;
   using(var dlg=new OpenFileDialog{AutoUpgradeEnabled=!Compatibility.Portable,Multiselect=true,RestoreDirectory=true,Filter="Video, audio and images|"+String.Join(";",types.Select(t=>"*"+t))}){
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    files=dlg.FileNames;
   }
   ImportBatch(files,false);
  }catch(Exception ex){ImportFailure(ex);}
 }
 void ChooseMedia(string file){
  if(busy)return;
  try{
   string ext=Path.GetExtension(file).ToLowerInvariant();
   if(ext==".mp3"||ext==".wav"){SetAudio(file);return;}
   if(new[]{".mp4",".mkv",".mov",".webm"}.Contains(ext)){
    Compatibility.Record("probe");var m=Movie.Read(file);m.Languages=Enumerable.Repeat(Lingua.Load().DefaultCode(),m.Roles.Length).ToArray();Compatibility.Record("probe complete");
    if(m.DetectedTracks>Movie.MaxTracks&&!ConfirmChoice("Choose audio tracks","This file has "+m.DetectedTracks+" audio tracks. Import the first six? The remaining tracks will be left out of the project."))return;
    if(main==null&&m.Roles.Length>0)Configure(m);
    else Register(new Asset(file,m,false));
   }else Register(new Asset(file,null,true));
  }catch(Exception ex){ImportFailure(ex);}
 }
 void Register(Asset item){
  if(!advanced&&item.Visual&&(engine!=null||item.Image))SetAdvanced(true);
  if(engine!=null)Remember("Import "+item.Name);
  assets.Add(item);
  if(engine==null&&item.CanAnalyze)BindMedia(item);
  PickSource(item,null);
  if(engine!=null&&movie!=null&&item.Visual)PlaceAt(CurrentTime(),false);
  else status.Text=item.CanAnalyze?"Choose Audio tracks or Analyze to make this the main source.":"Analyze a video to place this source.";
 }
 void BindMedia(Asset item){
  path=item.File;movie=item.Media;
  included=movie==null?new List<int>():movie.Tracks.ToList();
  laneScroll.Value=0;target.Items.Clear();
  foreach(int i in included)target.Items.Add("Track "+(i+1));
  if(movie!=null)target.SelectedIndex=included.FindIndex(i=>movie.Roles[i]==Role.Follow);
  source.Text=(item==main&&!ManualVideo?"Main  ·  ":"")+item.Name+"    /    "+Path.GetFileName(path)+(movie==null?"":"    ·    "+(movie.Share?"Share MP4 · H.264":movie.AmdHevc?"AMD HEVC":movie.Lossless?"Lossless":movie.Amd?"AMD H.264":"H.264"));
  if(engine==null){Stop();SetPicture(null);ShowStill(0);}
 }
 int CurrentTime(){return Math.Max(0,Math.Min(playhead,engine==null?0:ProjectEnd-1));}
 void UseMain(Asset item,Engine draft,bool restoring=false,bool swapping=false){
  compact=false;UpdateViewButton();
  undoLayers.Clear();redoLayers.Clear();marked=null;cropTarget=null;
  var old=engine;var previous=main;
  if(previous!=null&&previous!=item&&!ManualVideo&&!swapping)assets.Remove(previous);
  placements.RemoveAll(c=>c.Item==item);
  int savedLanes=audioLanes;ClearTimeline();if(previous!=null)audioLanes=savedLanes;selection=null;syncing=true;
  try{list.Items.Clear();}finally{syncing=false;}
  if((swapping||previous==item||ManualVideo)&&old!=null){draft.Extras=old.Extras;draft.MusicGains=old.MusicGains;draft.MusicMuted=old.MusicMuted;draft.SongFx=old.SongFx;}
  assets.Remove(item);assets.Insert(0,item);draft.StackOrder=assets;
  if(previous!=item){visualCount=Math.Max(1,placements.Select(q=>q.LaneIndex+1).DefaultIfEmpty(1).Max());visualScroll=0;expanded=null;}
  if(!swapping&&!sourceOnly&&previous!=item){projectFile=null;savedData=null;Text=EditorName+" Beta 1.7.1";}
  projectEnd=0;deleteTab=null;deleteExtra=null;main=active=item;engine=draft;engine.ConformMusic=prefs.ConformMusic;
  foreach(var song in engine.Extras.Where(x=>x.Music&&!x.Continuous.HasValue))song.Continuous=engine.ConformMusic;playhead=resumeAt=0;SetPicture(null);
  if(!restoring&&(previous!=item||old==null||old.ManualLoad)){autoRows=true;rowsWanted=Movie.MaxTracks;}
  BindMedia(item);engine.Muted=main.Mutes;
  if(movie!=null){
   engine.Layers=placements;
   engine.BaseFrame=previous==main&&old!=null?old.BaseFrame:new Placement{Item=item,Length=draft.duration};
   if(!restoring&&previous==null)foreach(var a in assets.Where(a=>a!=item&&a.Visual))placements.Add(NewPlacement(a,0));
  }
  picked=null;showHandles=false;onlyPending=false;
  if(ManualVideo&&!restoring){
   var tracks=included.Where(i=>movie.Roles[i]!=Role.Exclude&&!item.Mutes.Contains(i)).ToArray();
   picked=new Placement{Item=item,Length=movie.Duration,Sound=tracks.DefaultIfEmpty(-1).First(),Extra=tracks.Skip(1).ToArray()};
   placements.Add(picked);SetAdvanced(true);
  }
  if(movie!=null&&nextCanvas!=null){
   if(!restoring&&previous==null)ResizeCanvas(nextCanvas.Width,nextCanvas.Height,nextCanvas.Rate);
   nextCanvas=null;
  }
  Rebuild();SetView(0,draft.duration);
  ClearMainSelection();
  RefreshMap();MoveHead(0);resumeAt=0;
  if(old!=null)old.Dispose();
  RevealTab();Arrange();strip.Invalidate();
 }
 void PickSource(Asset item,Placement choice){
  ClearMainSelection();SingleSelection();
  deleteTab=null;deleteExtra=null;active=item;picked=choice;showHandles=choice!=null||item==main;
  if(engine==null&&item.CanAnalyze&&path!=item.File)BindMedia(item);
  RevealTab();Enable();screen.Invalidate();strip.Invalidate();
 }
 void SourceTools(){
  var targetClip=AnalysisTarget();
  clipScan.Enabled=!busy&&targetClip!=null;
  overrideCuts.Enabled=!busy&&(targetClip!=null?targetClip.Review!=null:engine!=null&&active==main&&!ManualVideo);
  if(!overrideCuts.Enabled&&!busy)overrideCuts.Checked=false;
  analyze.Enabled=!busy&&active!=null&&active.CanAnalyze&&(!ManualVideo||targetClip!=null)&&(engine==null||active==main||active.Media==null||movie==null||targetClip!=null);
  if(ManualVideo)play.Enabled=export.Enabled=!busy&&placements.Count>0;
  compactButton.Enabled=!ManualVideo&&!busy&&engine!=null;
  RefreshConform();
  RefreshRows();
  tabs.Enabled=strip.Enabled=!busy;
  if(addTrack!=null)addTrack.Enabled=!busy&&!compact&&HasExtras;
  if(!Disposing&&!IsDisposed&&lastTarget!=(targetClip!=null)){lastTarget=targetClip!=null;hints.SetToolTip(analyze,targetClip==null?"Analyze the main recording":"Make this video Main and keep the previous Main as a clip with its edits.");}

  tabs.Invalidate();
 }
 bool? lastTarget; void SetupSources(){hints.SetToolTip(clipScan,"Review only this clip. The main recording stays in place.");
  Controls.AddRange(new Control[]{tabs,strip});FormClosed+=delegate{hints.Dispose();};
  tabs.BackColor=ink;strip.BackColor=panel;tabs.Cursor=Cursors.Hand;
  addTrack=Btn("+ Add track ▾",0,0,100,delegate{AddTrackMenu();});
  visualTools=Btn("Visual effects ▾",0,0,114,delegate{VisualMenu();});
  hints.SetToolTip(visualTools,"Select Main or a clip for blur, pixelation, color, corners, keyframes and other visual tools.");
  hints.SetToolTip(addTrack,"Add a visual track or a Clip audio track.");
  SetupViews();SetupRows();SetupLanes();
  hints.SetToolTip(tabs,"Drag to reorder. Rightmost sources appear in front. Esc cancels.");
  tabs.Paint+=DrawTabs;
  tabs.MouseWheel+=delegate(object o,MouseEventArgs e){ShiftTabs(-Math.Sign(e.Delta));};
  tabs.MouseDown+=delegate(object o,MouseEventArgs e){
   if(busy)return;
   if(e.X<23){ShiftTabs(-1);return;}if(e.X>=tabs.Width-23){ShiftTabs(1);return;}
   int i=tabOffset+(e.X-23)/TabWidth;
   if(i>=assets.Count||i>=tabOffset+TabCount)return;
   var a=assets[i];var hit=placements.LastOrDefault(c=>c.Item==a&&c.Contains(CurrentTime()))??placements.LastOrDefault(c=>c.Item==a);
   if(e.Button==MouseButtons.Right){EventMenu(tabs,e.Location,a,hit,CurrentTime());return;}
   if(e.Button!=MouseButtons.Left)return;
   tabDrag=a==main&&!ManualVideo?null:a;tabStart=e.X;tabGrip=e.X-SlotX(i);
   if(tabDrag!=null)tabs.Capture=true;
   PickSource(a,main==a&&!ManualVideo||movie==null?null:hit);
   if(picked!=null)FocusLayer(picked);else if(engine!=null)ShowStill(CurrentTime());
   deleteTab=a;

  };
  SetupTabMotion();SetupLayers();SourceTools();Arrange();
 }
 int TabCount{get{return Math.Max(1,(tabs.Width-46)/121);}}
 int TabWidth{get{return Math.Max(1,Math.Min(185,(tabs.Width-46)/Math.Max(1,Math.Min(TabCount,assets.Count))));}}
 void ShiftTabs(int amount){tabOffset=Math.Max(0,Math.Min(Math.Max(0,assets.Count-TabCount),tabOffset+amount));tabs.Invalidate();
  shiftRail=true;tabRail.Maximum=Math.Max(0,assets.Count-1);tabRail.LargeChange=TabCount;tabRail.Value=tabOffset;tabRail.Visible=advanced&&assets.Count>TabCount;shiftRail=false;}
 void RevealTab(){int i=assets.IndexOf(active);tabOffset=Math.Max(i-TabCount+1,Math.Min(i,tabOffset));ShiftTabs(0);}
 void DrawTabs(object sender,PaintEventArgs e){
  var g=e.Graphics;
  if(assets.Count==0){TextRenderer.DrawText(g,"Import media to add sources",Font,tabs.ClientRectangle,dim,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);return;}
  if(tabOffset>0)TextRenderer.DrawText(g,"‹",Font,new Point(5,6),mint);
  if(assets.Count>tabOffset+TabCount)TextRenderer.DrawText(g,"›",Font,new Point(tabs.Width-18,6),mint);
  PaintTabRow(g);
 }
 void RenameSource(){
  if(active==null||busy)return;
  using(var f=new Form{Text="Rename source",Font=Font,BackColor=ink,ForeColor=Color.White,ClientSize=new Size(400,136),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   var entry=new TextBox{Text=active.Name,MaxLength=80};entry.SetBounds(18,22,364,27);
   var ok=new ActionButton{Text="Rename",BackColor=mint,ForeColor=ink,DialogResult=DialogResult.OK};ok.SetBounds(267,77,115,35);
   var cancel=new ActionButton{Text="Cancel",DialogResult=DialogResult.Cancel};cancel.SetBounds(148,77,110,35);
   f.Controls.AddRange(new Control[]{entry,ok,cancel});f.AcceptButton=ok;f.CancelButton=cancel;Theme(f);entry.SelectAll();
   if(f.ShowDialog(this)==DialogResult.OK&&entry.Text.Trim()!=""){
    Remember();active.Name=entry.Text.Trim();if(active==main||main==null&&active.File==path)source.Text=(active==main&&!ManualVideo?"Main   ·   ":"")+active.Name+"   /   "+Path.GetFileName(active.File);
    tabs.Invalidate();strip.Invalidate();SourceTools();
   }
  }
 }
 void ToggleTrack(int i){
  var owner=main??assets.Find(a=>a.Media==movie);
  if(owner==null)return;
  Stop();Remember("Toggle Main audio");
  if(movie!=null&&movie.Roles[i]==Role.Exclude){
   movie.Roles[i]=Role.Sync;owner.Resumed.Add(i);owner.Mutes.Remove(i);
  }else if(owner.Resumed.Remove(i)){
   movie.Roles[i]=Role.Exclude;
  }else if(!owner.Mutes.Add(i))owner.Mutes.Remove(i);
  RefreshCaptions();screen.Invalidate();
  bool off=owner.Mutes.Contains(i)||movie!=null&&movie.Roles[i]==Role.Exclude;
  status.Text="Track "+(i+1)+(off?" muted":" unmuted")+"   ·   Detection unchanged";
  InvalidateEdits();UpdateTools();
 }
 void LayoutSources(int w,int y){
  if(tabs.Parent==null)return;
  tabs.Visible=advanced;conformButton.Visible=advanced;
  int ty=y+(advanced?45:26),tx=AfterTrackButtons;compactButton.SetBounds(tx,ty,106,29);conformButton.SetBounds(tx+112,ty,106,29);
  addTrack.Visible=advanced&&HasExtras;addTrack.Enabled=!busy&&!compact&&HasExtras;
  addTrack.SetBounds(tx+224,ty,106,29);
  visualTools.Visible=advanced&&HasExtras;
  visualTools.SetBounds(tx+336,ty,114,29);
  tabs.SetBounds(12,y+9,w-24,30);tabRail.SetBounds(12,y+38,w-24,7);ShiftTabs(0);
  audioRows.SetBounds(0,AudioTop,wave.Width,audioHeight);audioRows.Visible=advanced&&audioHeight>0;
  strip.SetBounds(12,y+80,wave.Width,SumRows(upper)+audioHeight);strip.Visible=advanced&&movie!=null&&engine!=null&&(visualCount>0||audioHeight>0);
  strip.Invalidate();
 }
}



