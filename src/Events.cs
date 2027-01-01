using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class Studio {
 sealed class ClipMenuRenderer:ToolStripSystemRenderer {
  public bool TextOnly;
  static int Symbol(string text){
   string t=text.ToLowerInvariant();
   if(t.StartsWith("✓"))return 7;
   if(t.StartsWith("show more"))return 15;
   if(t.StartsWith("new "))return 1;
   if(t.StartsWith("open "))return 2;
   if(t.StartsWith("save"))return 0xe74e;
   if(t.StartsWith("exit"))return 12;
   if(t.StartsWith("about"))return 3;
   if(t.Contains("diagnostics"))return 14;
   if(t.StartsWith("keyboard"))return 4;
   if(t.StartsWith("timeline")||t.Contains("track"))return 10;
   if(t.Contains("settings")||t.Contains("effects")||t.Contains("opacity"))return 0xe9e9;
   if(t.StartsWith("add text"))return 5;
   if(t.StartsWith("import")||t.StartsWith("insert"))return 0xe8e5;
   if(t.StartsWith("export")||t.StartsWith("share"))return 9;
   if(t.StartsWith("delete")||t.StartsWith("remove"))return 6;
   if(t.StartsWith("reset")||t.StartsWith("restore")||t.StartsWith("undo"))return 0xe7a7;
   if(t.Contains("split")||t.Contains("cut here"))return 0xe8c6;
   if(t.StartsWith("duplicate"))return 13;
   if(t.Contains("crop")||t.Contains("fit to")||t.Contains("fill project"))return 8;
   if(t.StartsWith("mute"))return 0xe74f;
   if(t.Contains("speed")||t.Contains("keyframe"))return 11;
   if(t.Contains("analyze")||t.Contains("music")||t.Contains("whisper"))return 0xe9d9;
   if(t.Contains("subtitle")||t.Contains("transcription"))return 0xe8bd;
   return 0xe722;
  }
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Surface.Tile);}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
   using(var p=new Pen(Surface.Colors.Border))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
  }
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   if(e.Item.Selected&&e.Item.Enabled)Surface.Box(e.Graphics,new Rectangle(3,1,Math.Min(e.Item.Width,e.ToolStrip.ClientSize.Width)-6,e.Item.Height-2),Surface.Colors.Menu,5,Color.Empty);
   if(!TextOnly)ActionButton.DrawTool(e.Graphics,Symbol(e.Item.Text),12,(e.Item.Height-16)/2,e.Item.Enabled?Surface.Accent:Surface.Colors.Dim);
  }
  protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){
   int x=e.Item.Owner.ClientSize.Width-16,y=e.Item.Height/2;
   using(var pen=new Pen(Surface.Accent,1.5f))e.Graphics.DrawLines(pen,new[]{new Point(x-3,y-4),new Point(x+1,y),new Point(x-3,y+4)});
  }
  protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
   using(var pen=new Pen(Surface.Colors.Border))e.Graphics.DrawLine(pen,10,e.Item.Height/2,Math.Min(e.Item.Width,e.ToolStrip.ClientSize.Width)-10,e.Item.Height/2);
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
   var menuItem=e.Item as ToolStripMenuItem;
   string shortcut=menuItem==null?"":menuItem.ShortcutKeyDisplayString;
   bool hint=!String.IsNullOrEmpty(shortcut)&&e.Text==shortcut;
   int inset=TextOnly?13:37;
   var r=new Rectangle(inset,0,Math.Max(1,Math.Min(e.Item.Width,e.ToolStrip.ClientSize.Width)-inset-17),e.Item.Height);
   var flags=TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
   if(hint)flags|=TextFormatFlags.Right;
   else if(!String.IsNullOrEmpty(shortcut))r.Width-=TextRenderer.MeasureText(shortcut,e.TextFont).Width+10;
   string text=e.Text.Replace("&&","&");if(text.StartsWith("✓"))text=text.Substring(1).TrimStart();
   TextRenderer.DrawText(e.Graphics,text,e.TextFont,r,e.Item.Enabled&&!hint?Color.White:Surface.Colors.Dim,flags);
  }
 }
 readonly Font menuFont=new Font("Segoe UI Semibold",10);
 ContextMenuStrip popup;
 Placement marked,cropTarget;
 int markA,markB;
 bool marking;
 class State {
  public string Label,SourceText;
  public Dictionary<int,string> SourceWords;
  public int[] Selection;
  public bool IncludeMain;
  public Cut[] Cuts;
  public bool[] Decisions,Reviewed;
  public List<CaptionTrack> Captions;
  public int Review,AudioLanes;
  public int[][] Muted,Resumed;
  public Movie[] Settings;
  public int MusicSelection;
  public List<int[]> Deleted;
  public AudioCurve VoiceFx;public AudioCurve[] SongFx;
  public int VoiceGain;
  public int[] MusicGains;public bool[] MusicMuted;
  public Addition[] Extras;
  public Asset[] Sources;
  public string[] Names;
  public Placement[] Items;
  public Placement Frame;
  public int Selected,VisualCount;
  public int[] Splits;
  public Dictionary<int,int> Heights;
 }
 List<State> undoLayers=new List<State>(),redoLayers=new List<State>();
 State Snapshot(){
  return new State{VoiceFx=engine.VoiceFx,SongFx=engine.SongFx,SourceWords=sourceOnly?new Dictionary<int,string>(engine.Words):null,SourceText=sourceOnly?engine.transcript:null,Selection=selectedEvents.Select(p=>placements.IndexOf(p)).Where(n=>n>=0).ToArray(),IncludeMain=selectMain,Review=mode.SelectedIndex,AudioLanes=audioLanes,MusicSelection=engine.Extras.IndexOf(deleteExtra),
   Cuts=engine.cuts.ToArray(),Reviewed=engine.cuts.Select(c=>c.Reviewed).ToArray(),Decisions=engine.cuts.Select(c=>c.Use).ToArray(),Captions=engine.Captions,
   Muted=assets.Select(a=>a.Mutes.ToArray()).ToArray(),Resumed=assets.Select(a=>a.Resumed.ToArray()).ToArray(),
   Settings=assets.Select(a=>a.Media==null?null:a.Media.SaveSettings()).ToArray(),Deleted=engine.Deleted,MusicGains=engine.MusicGains.ToArray(),MusicMuted=engine.MusicMuted.ToArray(),VoiceGain=engine.VoiceGain,Heights=new Dictionary<int,int>(visualSizes),Splits=splits.ToArray(),VisualCount=visualCount,Extras=engine.Extras.Select(x=>x.Copy()).ToArray(),Sources=assets.ToArray(),Names=assets.Select(a=>a.Name).ToArray(),
   Items=placements.Select(p=>p.Copy()).ToArray(),Selected=placements.IndexOf(picked),
   Frame=engine==null||engine.BaseFrame==null?null:engine.BaseFrame.Copy()};
 }
 void Remember(string label="Timeline edit"){
  if(main==null||engine==null||restoringEdits)return;
  var state=Snapshot();state.Label=label;undoLayers.Add(state);if(undoLayers.Count>80)undoLayers.RemoveAt(0);redoLayers.Clear();HistoryButtons();
 }
 void History(bool redo){
  var src=redo?redoLayers:undoLayers;
  if(src.Count==0||busy||sliding!=null||transforming!=null||dragExtra!=null||moving!=null||tabDrag!=null||marking||dragging)return;
  if(live!=null&&!liveChanging){LiveChange(()=>History(redo),true);return;}
  Stop();var back=Snapshot();back.Label=src.Last().Label;(redo?undoLayers:redoLayers).Add(back);
  var s=src.Last();src.RemoveAt(src.Count-1);
  ClearMainSelection();restoringEdits=true;
  try{mode.SelectedIndex=s.Review;}finally{restoringEdits=false;}
  engine.cuts=s.Cuts.ToList();for(int k=0;k<s.Cuts.Length;k++){s.Cuts[k].Use=s.Decisions[k];s.Cuts[k].Reviewed=s.Reviewed[k];}
  if(sourceOnly){
   engine.transcript=s.SourceText;engine.Words.Clear();foreach(var pair in s.SourceWords)engine.Words[pair.Key]=pair.Value;
  }
  engine.VoiceFx=s.VoiceFx;engine.SongFx=s.SongFx;engine.Captions=s.Captions;audioLanes=s.AudioLanes;Rebuild();
  bool changed=engine.Deleted!=s.Deleted;engine.Deleted=s.Deleted;
  if(!splits.SetEquals(s.Splits)){splits.Clear();splits.UnionWith(s.Splits);UpdateSplits();}
  visualSizes.Clear();foreach(var pair in s.Heights)visualSizes[pair.Key]=pair.Value;
  visualCount=s.VisualCount;engine.MusicGains=s.MusicGains;engine.MusicMuted=s.MusicMuted;engine.VoiceGain=s.VoiceGain;engine.Extras=s.Extras.ToList();
  assets.Clear();assets.AddRange(s.Sources);
  for(int i=0;i<assets.Count;i++){
   var asset=assets[i];asset.Name=s.Names[i];asset.Mutes.Clear();asset.Mutes.UnionWith(s.Muted[i]);asset.Resumed.Clear();asset.Resumed.UnionWith(s.Resumed[i]);
   if(asset.Media!=null)asset.Media.RestoreSettings(s.Settings[i]);
  }
  placements.Clear();placements.AddRange(s.Items);foreach(var item in placements)if(item.Conformed)item.Reflow(skipTimes);engine.BaseFrame=s.Frame;
  UpdateSummary();if(changed){ClearMainSelection();MoveHead(resumeAt=Math.Min(engine.duration-1,sourceClock.Source(sourceClock.Display(CurrentTime()))));}Arrange();marked=cropTarget=null;
  var p=s.Selected<0?null:placements[s.Selected];
  source.Text=(ManualVideo?"":"Main   ·   ")+main.Name+"   /   "+System.IO.Path.GetFileName(main.File);
  PickSource(p==null?main:p.Item,p);selectedEvents.UnionWith(s.Selection.Select(i=>placements[i]));selectMain=s.IncludeMain;
  if(p!=null)LayerRange(p);deleteExtra=s.MusicSelection<0?null:engine.Extras[s.MusicSelection];RefreshConform();if(!liveChanging)ShowStill(CurrentTime());HistoryButtons();status.Text=(redo?"Redid ":"Undid ")+s.Label;
 }
 void RemoveSource(Asset a){
  if(a==main||busy)return;
  Remember("Remove source");Stop();placements.RemoveAll(p=>p.Item==a);assets.Remove(a);MediaChanged();
  marked=cropTarget=null;
  var next=main??assets.FirstOrDefault(b=>b.CanAnalyze);
  if(next==null){
   path=null;movie=null;included.Clear();target.Items.Clear();SetPicture(null);source.Text="Import audio or video";
  }else if(main==null)BindMedia(next);
  PickSource(next??assets.FirstOrDefault(),null);ShowStill(CurrentTime());
  status.Text="Source and its placements removed from this project.";
 }
 void EditRange(Placement p,int a,int b){
  int from=Math.Max(a,p.At),to=Math.Min(b,p.End);
  if(ManualVideo&&p.Item==main&&p.Speed==1){
   if(from>p.At&&from<p.End)from=Math.Max(p.At,Math.Min(p.End,p.At+engine.Boundary(p.Offset+from-p.At)-p.Offset));
   if(to>p.At&&to<p.End)to=Math.Max(p.At,Math.Min(p.End,p.At+engine.Boundary(p.Offset+to-p.At)-p.Offset));
  }
  if(from>to||!placements.Contains(p)||busy)return;
  int left=p.Elapsed(from),right=p.Elapsed(to);
  if(from<to&&left==right)return;
  Stop();Remember();int index=placements.IndexOf(p);
  // Only close gaps in the contiguous sequence created by splits of this placement.
  int boundary=p.End;
  foreach(var next in placements.Where(q=>q!=p&&q.Group==p.Group&&q.At>=p.End).OrderBy(q=>q.At)){
   if(next.At!=boundary)break;
   boundary=next.End;
   if(next.Conformed){next.At=clockMap.Source(clockMap.Display(next.At)-(right-left));next.Reflow(skipTimes);}
   else next.At-=to-from;
  }
  placements.RemoveAt(index);marked=cropTarget=null;
  Placement selected=null;
  if(left>0){
   selected=p.Copy();selected.Length=left;selected.SlicePose(p,0,left);selected.Reflow(skipTimes);placements.Insert(index++,selected);
  }
  if(right<p.Length){
   selected=p.Copy();selected.At=from;selected.Length=p.Length-right;selected.SlicePose(p,right,p.Length);selected.Reflow(skipTimes);
   if(!p.Item.Image)selected.Offset+=right;
   placements.Insert(index,selected);
  }
  MediaChanged();PickSource(p.Item,selected);ShowStill(CurrentTime());
  status.Text=from==to?"Clip split":"Range removed from overlay. Audio follows the edit.";
 }
 void Option(string label,Action callback){
  int shortcut=label.IndexOf("     Ctrl+",StringComparison.Ordinal);
  var entry=new ToolStripMenuItem(shortcut<0?label:label.Substring(0,shortcut));
  if(shortcut>=0)entry.ShortcutKeyDisplayString=label.Substring(shortcut).Trim();
  popup.Items.Add(entry);
  entry.Padding=new Padding(10,6,12,6);
  entry.Click+=delegate{
   if(IsDisposed||Disposing)return;
   BeginInvoke(new Action(delegate{
    if(busy||IsDisposed||Disposing)return;
    try{callback();}catch(Exception ex){status.Text="Could not complete the edit. "+ex.Message;}
   }));
  };
 }
 ContextMenuStrip StyledMenu(){
  var menu=new ContextMenuStrip{Font=menuFont,Renderer=new ClipMenuRenderer(),BackColor=Surface.Tile,ForeColor=Color.White,ShowImageMargin=false};
  FitMenu(menu);return menu;
 }
 void FitMenu(ToolStripDropDown menu){
  menu.Opening+=delegate{
   int width=210;
   foreach(var command in menu.Items.OfType<ToolStripMenuItem>()){
    int hint=String.IsNullOrEmpty(command.ShortcutKeyDisplayString)?0:TextRenderer.MeasureText(command.ShortcutKeyDisplayString,menuFont).Width+20;
    width=Math.Max(width,TextRenderer.MeasureText(command.Text,menuFont).Width+hint+64);
   }
   menu.MinimumSize=new Size(Math.Min(width,Screen.FromControl(this).WorkingArea.Width-24),0);
  };
 }
 void NewMenu(){
  if(popup!=null)popup.Dispose();
  popup=StyledMenu();
 }
 sealed class MoreActions:ToolStripMenuItem {
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);if(Enabled&&HasDropDownItems&&!DropDown.Visible)ShowDropDown();}
 }
 void ShowActions(Control owner,Point at){
  var commands=popup.Items.Cast<ToolStripItem>().Where(i=>!(i is ToolStripSeparator)).ToArray();
  popup.Items.Clear();
  foreach(var i in commands.Take(4))popup.Items.Add(i);
  if(commands.Length>4){
   popup.Items.Add(new ToolStripSeparator());
   var more=new MoreActions{Text="Show more",Padding=new Padding(10,6,12,6)};
   popup.Items.Add(more);
   var menu=more.DropDown;menu.BackColor=Surface.Tile;menu.ForeColor=Color.White;menu.Font=menuFont;menu.Renderer=new ClipMenuRenderer();
   ((ToolStripDropDownMenu)menu).ShowImageMargin=false;FitMenu(menu);
   foreach(var i in commands.Skip(4))menu.Items.Add(i);
  }
  if(commands.Length>0)popup.Show(owner,at);
 }
 void MainEventMenu(Point point){
  if(movie==null||included.Count==0||engine==null||busy||point.X<Gutter||point.Y>=MainArea||RowHeight<=0)return;
  int row=RowAt(lower,point.Y);
  int track=included[laneScroll.Value+row];
  int t=Math.Min(engine.duration-1,TimeAt(point.X));
  if(movie.Roles[track]==Role.Exclude){status.Text="Unmute the excluded track before editing individual events.";return;}
  if(picked!=null)PickSource(main,null);
  target.SelectedIndex=included.IndexOf(track);
  var hit=engine.cuts.FirstOrDefault(c=>c.Use&&c.Mute&&c.Track==track&&c.A<=t&&t<c.B);
  if((hit==null||selection!=null&&selection.Label=="Range")&&selection!=null&&selection.A<=t&&t<selection.B&&
     (selection.Label=="Range"||engine.cuts.Contains(selection)&&(!selection.Mute||selection.Track==track)))hit=selection;
  if(hit==null)hit=engine.cuts.FirstOrDefault(c=>!c.Mute&&c.A<=t&&t<c.B);
  if(hit==null){
   int a=0,b=engine.duration;
   foreach(var c in engine.cuts.Where(c=>!c.Mute||c.Track==track)){
    if(c.B<=t)a=Math.Max(a,c.B);
    if(c.A>t)b=Math.Min(b,c.A);
   }
   BoundEvent(t,ref a,ref b);
   hit=new Cut{A=a,B=b,Label="Kept"};
  }
  SelectSpan(hit,false);NewMenu();
  int where=hit.Use&&!hit.Mute?hit.A:t;
  var segment=hit;
  if(!sourceOnly&&!ManualVideo&&!inBundle&&main.Media!=null)Option("Create clip",delegate{ExtractRange(segment.A,segment.B);});
  if(hit.Mute&&hit.Use){
   Option(hit.Manual?"Undo event mute":"Unmute this event",delegate{
    int index=engine.cuts.IndexOf(segment);
    if(index>=0)LiveChange(delegate{Decide(segment,false);});
   });
  }else{
   bool skipped=engine.Shared().Any(r=>r[0]<segment.B&&r[1]>segment.A);
   Option("Mute this event    T"+(track+1)+(skipped?"   ·   Keep video":""),delegate{
    LiveChange(ToggleMute);
   });
  }
  if(!compact&&hit.Use&&!hit.Mute)Option("Restore this section",delegate{LiveChange(ToggleMainEvent);});
  if(advanced&&!sourceOnly&&!inBundle)Option("Insert video here…",delegate{AddExtra(false,where);});
  if(!sourceOnly)Option("Start music here…",delegate{AddExtra(true,t);});
  if(!compact){
   int near=splits.FirstOrDefault(x=>Math.Abs(Pixel(x)-point.X)<=5);
   if(near>0)Option("Remove split",delegate{Remember("Remove split");splits.Remove(near);UpdateSplits();});
   else Option("Split here",delegate{SplitMain(t);});
  }
  ShowActions(wave,point);
 }
 void RefreshVisual(Placement p){
  if(p.Motion.Length>0)p.CapturePose(p.Local(CurrentTime()));
  if(p==engine.BaseFrame){Stop();showHandles=true;ShowStill(CurrentTime());screen.Invalidate();}
  else FocusLayer(p);
 }
 void EventMenu(Control owner,Point where,Asset a,Placement p,int time,int stream=-1){
  NewMenu();
  if(sourceOnly&&owner==screen||inBundle&&a==main)return;
  if(p!=null&&!p.VideoRemoved&&owner!=tabs&&owner!=audioRows){
   Option("Visual effects…",delegate{LookDialog(p,true);});
   if(a.Title!=null)Option("Edit text…",delegate{TextDialog(p);});
  }
  if(owner==screen&&p!=null){
   Option("Fit to project",delegate{Remember();p.Left=p.Top=p.Right=p.Bottom=0;p.Fit(movie,1);RefreshVisual(p);});
   Option("Fill project",delegate{Remember();p.Left=p.Top=p.Right=p.Bottom=0;p.Fit(movie,1);p.Fit(movie,1/Math.Min(p.W,p.H));RefreshVisual(p);});
   Option("Center",delegate{Remember();p.X=(1-p.W*(1+p.Left-p.Right))/2;p.Y=(1-p.H*(1+p.Top-p.Bottom))/2;RefreshVisual(p);});
   Option(cropTarget==p?"Finish crop":"Crop",delegate{cropTarget=cropTarget==p?null:p;screen.Invalidate();});
   Option("Reset crop",delegate{Remember();p.Left=p.Top=p.Right=p.Bottom=0;cropTarget=null;RefreshVisual(p);});
   Option("Reset size and position",delegate{Remember();p.Fit(movie,p==engine.BaseFrame?1:.42);RefreshVisual(p);});
   ShowActions(owner,where);return;
  }
  if(owner==tabs){
   Option("Rename source",delegate{PickSource(a,p);RenameSource();});
   if((a!=main||ManualVideo)&&!(inBundle&&a==main)){
    if(movie!=null&&engine!=null&&a.Visual)Option("Place at playhead",delegate{active=a;PlaceAt(CurrentTime());});
    if(!inBundle&&a!=main&&a.CanAnalyze&&a.Media!=null)Option("Analyze for Main…",delegate{PickSource(a,null);Analyze(analyze,EventArgs.Empty);});
    if(a!=main)Option("Remove source and its clips",delegate{RemoveSource(a);});
   }
   ShowActions(owner,where);return;
  }
  if(p!=null){
   BundleActions(p);
   if(!a.Image){
    Option("Speed and pitch…",delegate{RateDialog(p);});
    if(p.Speed!=1)Option("Restore speed to 1×",delegate{ChangeSpeed(p,1,false);});
   }
   if((a!=main||ManualVideo)&&a.Media!=null&&a.CanAnalyze)Option(p.Review==null?"Analyze Clip…":"Edit source…",delegate{EditSource(p);});
   if(p.VideoRemoved||p.RemovedAudio.Length>0)Option("Restore media",delegate{RestoreStreams(p);});
   if(stream>=0&&p.Item.Media.Tracks.Count(p.HasStream)>1)Option("Delete only audio T"+(stream+1),delegate{RemoveStream(p,stream);});
   Option((p.DuckMusic?"✓  ":"")+"Mute music during this clip",delegate{ChangeExtra(delegate{p.DuckMusic=!p.DuckMusic;p.LowerMusic=false;});});
   Option((p.LowerMusic?"✓  ":"")+"Lower music during clip (−12 dB)",delegate{ChangeExtra(delegate{p.LowerMusic=!p.LowerMusic;p.DuckMusic=false;});});
   if(!p.VideoRemoved&&p.AudioPresent)Option((p.PinAudio?"✓  ":"")+"Keep audio visible",delegate{
    if(!placements.Contains(p))return;
    Remember();p.PinAudio=!p.PinAudio;RefreshRows();Arrange();strip.Invalidate();
    status.Text=ManualVideo&&prefs.Visibility==0?"Manual editing shows all clip audio. This preference applies after analysis.":p.PinAudio?"Clip audio pinned.":"Clip audio will collapse when deselected.";
   });
   if(!p.VideoRemoved&&p.AudioPresent){
    Option("Delete video only",delegate{RemovePart(p,true);});
    Option("Delete audio only",delegate{RemovePart(p,false);});
   }
   Option("Duplicate clip",delegate{
    Remember("Duplicate clip");var copy=p.Copy();copy.Group=Guid.NewGuid().ToString();copy.At=p.End;copy.Reflow(skipTimes);placements.Add(copy);FocusLayer(copy);
   });
   Option("Remove clip",delegate{active=a;picked=p;RemoveLayer();});
   if(marked==p&&markB>markA)Option("Delete selected range    Del",delegate{EditRange(p,markA,markB);});
   if(time>p.At&&time<p.End)Option("Split here",delegate{EditRange(p,time,time);});
   Option(p.SnapDisabled?"Enable snapping":"Don't snap clip",delegate{
    Remember();p.SnapDisabled=!p.SnapDisabled;
    status.Text=p.SnapDisabled?"Snapping off for this placement.":"Snapping on for this placement.";
   });
   if(owner!=audioRows)Option(cropTarget==p?"Finish crop":"Crop in preview",delegate{FocusLayer(p);cropTarget=cropTarget==p?null:p;screen.Invalidate();});
   if(owner!=audioRows)Option("Reset size, position and crop",delegate{Remember();p.Left=p.Top=p.Right=p.Bottom=0;p.Fit(movie,.42);cropTarget=null;FocusLayer(p);});
   var others=placements.Where(q=>owner!=audioRows&&!q.VideoRemoved&&q!=p&&q.LaneIndex==p.LaneIndex&&q.Contains(time));
   foreach(var hit in others){
    var item=hit;
    Option("Select "+item.Item.Name.Replace("&","&&")+"   "+Clock(item.At)+"   #"+(placements.IndexOf(item)+1),delegate{FocusLayer(item,true);});
   }
  }
  ShowActions(owner,where);
 }
}

