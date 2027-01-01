using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

sealed class HelpCenter:Form {
 internal static readonly string[] Topics={"Getting started","Keyboard shortcuts","Timeline names","Import diagnostics","About KollCut"};
 readonly string[] intros={"From your first recording to a finished video.","Click the timeline before using editing shortcuts.","What each row does and how to edit it.","Find the last completed step when a file fails to open.","Local video and audio editing for creators."};
 readonly EditorPalette colors=Surface.Colors;
 readonly List<string[]> entries=new List<string[]>();
 readonly List<ActionButton> links=new List<ActionButton>();
 readonly TextBox find=new TextBox{BorderStyle=BorderStyle.None,AccessibleName="Search all help topics"};
 readonly WavePanel paper=new WavePanel();
 readonly Rail bar=new Rail(true);
 readonly Label heading=new Label(),intro=new Label(),tip=new Label();
 readonly ActionButton close=new ActionButton{Text="Close",DialogResult=DialogResult.Cancel};
 readonly ActionButton log=new ActionButton{Text="View import log"};
 readonly Font titleFont=new Font("Segoe UI",16,FontStyle.Bold),bold=new Font("Segoe UI Semibold",10),small=new Font("Segoe UI Semibold",9);
 readonly List<Tuple<string[],Rectangle>> rows=new List<Tuple<string[],Rectangle>>();
 const TextFormatFlags Wrap=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.WordBreak;
 int page;
 void Add(int p,string group,string title,string body){entries.Add(new[]{p.ToString(),group,title,body});}
 void Content(string brand){
  Add(0,"01    Set up your project","Choose a format","Open Project settings above the preview. Match the source, or choose Vertical 9:16 for Shorts. Lower preview quality here if playback stutters. Export keeps your project settings.");
  Add(0,"01    Set up your project","Import media","Drag a recording into KollCut or use Import media. For a multitrack recording, listen to each track before choosing its role.");
  Add(0,"01    Set up your project","Pick audio tracks","Use Follow voice for your mic and Protect audio for the video you react to. Keep synced includes other audio. Exclude a duplicate mix to avoid hearing everything twice.");
  Add(0,"02    Choose a workflow","Quick Cut","Start with Automatic editing. Always cut applies all suggestions. Review when unsure leaves uncertain edits for you. Review all lets you approve every suggestion.");
  Add(0,"02    Choose a workflow","Advanced","Start with Manual editing to arrange clips yourself. Select a video and use Analyze for Main later, or Analyze Clip to edit that clip separately.");
  Add(0,"03    Check your cuts","Review suggestions","All edits shows every decision. Edit Review shows pending suggestions. Click a row to listen with Play Clip. Check the box to apply the edit or right-click a suggestion to keep the original.");
  Add(0,"03    Check your cuts","Listen back","Play skips red sections. Play Original lets you compare the recording. In Source view, select a red Main section and press Delete to restore it.");
  Add(0,"03    Visual effects","Hide a region","Select Main or a clip in Advanced. Open Visual effects → Blur and pixelate. Draw a box, set start and end in source seconds, then check every frame where the subject moves. Add more regions as needed.");
  Add(0,"03    Visual effects","Color and corners","Choose Color and corners to adjust one layer. Set a radius up to 50% of its short edge. Apply saves the whole change as one undo step.");
  Add(0,"03    Visual effects","Freeze and reverse","Choose a range on a clip or Main, then open Visual effects. Freeze captures a still. Reverse adds a replay with optional reversed sound. Original audio keeps playing under the new track.");
  Add(0,"03    Visual effects","Isolate subject","Select a short section of video. Isolate subject downloads a small model once and processes the frames locally. Move the transparent copy over a different background. Check edges and movement. Keep the generated files in the local KollCut Effects folder with your project.");
  Add(0,"04    Finish the video","Subtitles and music","Open Subtitles to generate and review text by track. Add music in the bottom lane. Right-click a clip to mute background music while it plays.");
  Add(0,"04    Finish the video","Languages","Enable languages in Settings → Languages. Choose the spoken language in Audio tracks. Auto detect uses Turbo. Translation is an optional local download.");
  Add(0,"04    Finish the video","Stack subtitles","Generate and correct the original first. Under Subtitles → Languages add a translation or import an SRT using original times. Drag language tabs to reorder them. The leftmost appears on top.");
  Add(0,"04    Finish the video","Save or export","Ctrl+S saves your editable project. Share MP4 creates a video with one stereo mix. Use the File menu for other export options.");
  Add(0,"04    Finish the video","Keep your originals","Project files refer to the recordings, images and music on disk. Keep those files in place so you can reopen the edit.");
  Add(1,"Playback and navigation","Space","Play the edit, pause playback or resume where you stopped.");
  Add(1,"Playback and navigation","Mouse wheel","Zoom around the pointer on the timeline.");
  Add(1,"Playback and navigation","Alt + drag","Temporarily ignore snapping while moving a clip or the playhead.");
  Add(1,"Playback and navigation","F1","Open this shortcut guide. Use Ctrl+F here to search all topics.");
  Add(1,"Cutting in Source view","S","Split at the playhead. Select several clips to split them together. On a marked clip range, S removes the range.");
  Add(1,"Cutting in Source view","Delete","On Main, skip the selected section or restore it if it is red. On a clip, remove that placement. On a source tab, remove that source and its placements.");
  Add(1,"Cutting in Source view","M","Mute or unmute the selected Main audio segment. The picture keeps playing.");
  Add(1,"Cutting in Source view","R","Restore the selected Main cut.");
  Add(1,"Cutting in Source view","Esc","Leave crop mode, clear a selection or cancel a fade drag.");
  Add(1,"Advanced clip editing","Ctrl + click","Add or remove individual events from a selection.");
  Add(1,"Advanced clip editing","Ctrl + A","Select all clips in Advanced Source view.");
  Add(1,"Advanced clip editing","Ctrl + C","Copy selected clips and their edits.");
  Add(1,"Advanced clip editing","Ctrl + V","Paste at the playhead, keeping the spacing between clips.");
  Add(1,"Advanced clip editing","Ctrl + D","Duplicate the selection immediately after its last clip.");
  Add(1,"Advanced clip editing","Shift + drag","Mark part of a clip or music event.");
  Add(1,"Advanced clip editing","Ctrl + drag edge","Stretch a video clip to slow it down or shorten it to speed it up.");
  Add(1,"Advanced clip editing","Alt + click","Cycle through overlapping clips on the same row.");
  Add(1,"History and projects","Ctrl + Z","Undo the last edit.");
  Add(1,"History and projects","Ctrl + Y","Redo an edit. Ctrl + Shift + Z also works.");
  Add(1,"History and projects","Ctrl + N","Start a new project.");
  Add(1,"History and projects","Ctrl + O","Open a saved project.");
  Add(1,"History and projects","Ctrl + S","Save the project.");
  Add(1,"History and projects","Ctrl + Shift + S","Save a separate copy under a new name.");
  Add(2,"Sources and layers","Source tab","An imported file. Right-click its tab to rename it. Move a tab to the right to bring that source closer to the front.");
  Add(2,"Sources and layers","Clip","One placement of a source on the upper tracks. Drag to move it. Drag the edges to trim it or the corner triangles to fade it.");
  Add(2,"Sources and layers","Clip audio","T1, T2 and so on are audio streams in the clip. Select a clip to reveal its sound. Right-click and choose Keep audio visible to pin the rows.");
  Add(2,"Sources and layers","Main","The analyzed recording below the clips. Main cuts can be restored. Deleting a regular clip removes its placement instead.");
  Add(2,"Reading the timeline","Playhead","The vertical line marks the current moment. Drag its handle to preview frames. Use S to split at that moment.");
  Add(2,"Reading the timeline","Red   /   Skip","The edit skips this time across Main tracks. Select it in Source view and press Delete to restore it.");
  Add(2,"Reading the timeline","Blue   /   Mute","One audio range is silent while the timeline continues.");
  Add(2,"Reading the timeline","Gold   /   Review","Check Edit Review for uncertain suggestions and decide which ones to apply.");
  Add(2,"Reading the timeline","Source or Edited","Source view includes skipped time. Edited view closes those gaps so you can see the finished timing.");
  Add(2,"Timing across cuts","Conform","A 5-second clip crosses a 2-second Main cut. Conform lets it span 7 seconds on the source timeline so the finished edit still shows all 5 seconds.");
  Add(2,"Timing across cuts","Insert","An inserted video plays between parts of Main. An overlay plays on top of Main at the same time.");
  Add(2,"Timing across cuts","Music","By default, music follows edited time and plays continuously over Main cuts. Select a song and press S to split it.");
  Add(2,"Organizing tracks","Resize rows","Drag a wide divider to resize a group. Drag the grip on a track header to adjust a row. Settings controls which row heights stay linked.");
  Add(3,"Check the recording","File will not open","Confirm the original file is still available and plays locally. Try Import media if drag-and-drop fails. Check behind other windows for a track selection dialog.");
  Add(3,"Check the recording","Supported imports","Video recordings can be MP4, MKV, MOV or WebM. Audio imports can be WAV or MP3. The video must have a readable video stream.");
  Add(3,"Check the recording","No voice detected","Open Audio tracks and listen to the mic track. Set it to Follow voice, then analyze again. Make sure speech recognition is enabled.");
  Add(3,"Read the import log","How to read it","Choose View import log below. Entries run from oldest to newest. Times are UTC. A probe reads file details. Project ready means the recording finished loading.");
  Add(3,"Read the import log","No entries","Standard mode logs import errors. Compatibility mode also logs progress. A sudden shutdown can leave no error entry.");
  Add(3,"Read the import log","Report a problem","Include the app version, operating system, file type and last successful step. Review copied lines for private details before sharing them.");
  Add(4,"This installation","Application",brand+"    ·    Beta 1.7.1");
  Add(4,"This installation","Runtime", (Environment.Is64BitProcess?"64-bit":"32-bit")+"    ·    "+(Compatibility.Portable?"Compatibility mode":"Standard mode"));
  Add(4,"This installation","Processing","Speech recognition, timeline editing and export run locally. Preview performance settings are saved on this computer.");
  Add(4,"Your work","Editable project","Use File to save or open a .kollcut project. Save a separate copy before experimenting with a major change.");
  Add(4,"Your work","Finished video","Share MP4 uses H.264 video and AAC audio. An exported video can be watched without KollCut.");
  Add(4,"Your work","Troubleshooting","For a failed import, open Import diagnostics in this window. For playback issues, try Draft quality and 15 fps in Project settings.");
 }
 public HelpCenter(int initial,string brand,Icon icon,Size desktop){
  Text=brand+"   /   Help";Icon=icon;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
  BackColor=colors.Base;ForeColor=Color.White;Font=new Font("Segoe UI",10);DoubleBuffered=true;KeyPreview=true;
  MinimumSize=new Size(740,466);ClientSize=new Size(Math.Min(956,desktop.Width-50),Math.Min(652,desktop.Height-74));
  Content(brand);
  var logo=new WavePanel{TabStop=false};logo.SetBounds(18,16,184,39);logo.Paint+=(s,e)=>{Surface.Mark(e.Graphics,0,0,38);TextRenderer.DrawText(e.Graphics,"KollCut Help",bold,new Point(44,9),colors.Accent);};Controls.Add(logo);
  for(int n=0;n<Topics.Length;n++){
   int index=n;
   var link=new ActionButton{Text=Topics[n],Font=bold,Name="Topic"+n};
   link.SetBounds(16,77+n*47,184,39);link.Click+=delegate{SelectTopic(index);};links.Add(link);Controls.Add(link);
  }
  var searchBox=new WavePanel{TabStop=false,BackColor=colors.Field,Name="SearchBox"};
  searchBox.SetBounds(16,336,184,34);searchBox.Paint+=(s,e)=>{using(var p=new Pen(colors.Dim,1.5f)){e.Graphics.DrawEllipse(p,10,9,10,10);e.Graphics.DrawLine(p,19,18,24,24);}};
  find.SetBounds(30,8,147,22);find.ForeColor=Color.White;find.BackColor=colors.Field;find.TextChanged+=delegate{RefreshPage();};
  searchBox.Controls.Add(find);Controls.Add(searchBox);
  tip.Text="Search help   ·   Ctrl + F";tip.ForeColor=colors.Dim;tip.Font=small;tip.SetBounds(19,376,185,24);
  heading.Font=titleFont;intro.ForeColor=colors.Dim;intro.AutoEllipsis=true;
  paper.BackColor=colors.Base;paper.AccessibleName="Help content";paper.Paint+=PaintRows;paper.MouseDown+=delegate{paper.Focus();};
  bar.ValueChanged+=delegate{paper.Invalidate();};bar.SmallChange=55;
  MouseWheel+=(s,e)=>{if(bar.Visible)bar.Value-=e.Delta*55/120;};
  close.BackColor=colors.Primary;close.ForeColor=colors.Base;CancelButton=close;
  log.Click+=delegate{ShowLog();};
  Controls.AddRange(new Control[]{heading,intro,tip,paper,bar,log,close});
  Resize+=delegate{LayoutPage();};LayoutPage();SelectTopic(initial);
  Disposed+=delegate{small.Dispose();bold.Dispose();titleFont.Dispose();Font.Dispose();};
 }
 void SelectTopic(int index){page=index;find.Clear();RefreshPage();}
 void RefreshPage(){
  bool searching=find.Text.Trim().Length>0;
  for(int i=0;i<links.Count;i++){
   bool selected=!searching&&page==i;
   links[i].BackColor=selected?colors.Primary:colors.Button;links[i].ForeColor=selected?colors.Base:Color.White;
  }
  heading.Text=searching?"Search results":Topics[page];intro.Text=intros[page];
  log.Visible=!searching&&page==3;bar.Value=0;MeasureRows();
 }
 void LayoutPage(){
  int w=ClientSize.Width-250,h=ClientSize.Height;
  heading.SetBounds(227,19,w,34);intro.SetBounds(229,58,w,25);
  paper.SetBounds(227,92,w-15,h-157);bar.SetBounds(ClientSize.Width-35,92,17,paper.Height);
  close.SetBounds(ClientSize.Width-146,h-49,121,33);log.SetBounds(227,h-49,156,33);
  MeasureRows();Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);using(var p=new Pen(colors.Edge))e.Graphics.DrawLine(p,211,18,211,ClientSize.Height-18);
 }
 void MeasureRows(){
  string q=find.Text.Trim();int pos=0;string prev="";rows.Clear();
  foreach(var entry in entries){
   int topic=int.Parse(entry[0]);string group=entry[1];
   if(q.Length==0){if(topic!=page)continue;}
   else{
    group=Topics[topic]+"   /   "+group;
    string hay=(group+" "+entry[2]+" "+entry[3]).Replace(" + ","+");
    string term=q.Replace(" + ","+");
    int at=hay.IndexOf(term,StringComparison.OrdinalIgnoreCase);
    if(at<0||term.Contains("+")&&at+term.Length<hay.Length&&char.IsLetter(hay[at+term.Length]))continue;
   }
   if(group!=prev){pos+=prev==""?0:14;rows.Add(Tuple.Create(new[]{group},new Rectangle(0,pos,paper.Width,31)));pos+=31;prev=group;}
   int height=Math.Max(42,TextRenderer.MeasureText(entry[3],Font,new Size(Math.Max(80,paper.Width-198),10000),Wrap).Height+21);
   rows.Add(Tuple.Create(entry,new Rectangle(0,pos,paper.Width,height)));pos+=height+3;
  }
  if(q.Length>0)intro.Text=rows.Count==0?"No matches. Try “music”, “split” or “Ctrl+S”.":rows.Count(r=>r.Item1.Length>1)+" matching entries    ·    Esc clears the search";
  bar.Maximum=Math.Max(0,pos-1);bar.LargeChange=paper.Height;bar.Visible=pos>paper.Height;bar.Value=bar.Value;paper.Invalidate();
 }
 void PaintRows(object sender,PaintEventArgs e){
  foreach(var row in rows){
   var line=row.Item1;var r=row.Item2;r.Y-=bar.Value;if(r.Bottom<0||r.Top>=paper.Height)continue;
   if(line.Length==1){TextRenderer.DrawText(e.Graphics,line[0],bold,r,colors.Accent,Wrap|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);continue;}
   Surface.Box(e.Graphics,r,colors.Tile,6,Color.Empty);
   var key=new Rectangle(13,r.Y,150,r.Height);
   if(line[0]=="1"){
    int width=Math.Min(149,Math.Max(32,TextRenderer.MeasureText(line[2],small).Width+14));
    var chip=new Rectangle(13,r.Y+(r.Height-26)/2,width,26);
    Surface.Box(e.Graphics,chip,colors.Button,5,colors.Border);
    TextRenderer.DrawText(e.Graphics,line[2],small,chip,Color.White,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
   }else TextRenderer.DrawText(e.Graphics,line[2],bold,key,Color.White,Wrap|TextFormatFlags.VerticalCenter);
   Rectangle body=new Rectangle(177,r.Top+10,r.Width-195,r.Height-19);
   TextRenderer.DrawText(e.Graphics,line[3],Font,body,Color.Gainsboro,Wrap|TextFormatFlags.VerticalCenter);
  }
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keys){
  if(keys==(Keys.Control|Keys.F)){find.Focus();find.SelectAll();return true;}
  if(keys==Keys.Escape&&find.TextLength>0){find.Clear();return true;}
  if(keys==Keys.PageDown||keys==Keys.PageUp){bar.Value+=(keys==Keys.PageDown?1:-1)*(paper.Height-35);return true;}
  if(!find.Focused&&(keys==Keys.Home||keys==Keys.End)){bar.Value=keys==Keys.Home?0:bar.Maximum;return true;}
  return base.ProcessCmdKey(ref msg,keys);
 }
 void ShowLog(){
  using(var f=new Form{Text="Import log   /   UTC",Icon=Icon,Font=Font,BackColor=colors.Base,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(ClientSize.Width-70,ClientSize.Height-90),MinimumSize=new Size(520,305),ShowInTaskbar=false,Padding=new Padding(16)}){
   var text=new TextBox{ReadOnly=true,Multiline=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BackColor=colors.Field,ForeColor=Color.White,BorderStyle=BorderStyle.None};
   var actions=new FlowLayoutPanel{Height=48,Dock=DockStyle.Bottom,Padding=new Padding(0,9,0,0)};
   var copy=new ActionButton{Text="Copy log",Width=140,Height=33};
   var back=new ActionButton{Text="Back",DialogResult=DialogResult.Cancel,Width=100,Height=33};
   try{if(File.Exists(Compatibility.LogPath))text.Text=File.ReadAllText(Compatibility.LogPath);}
   catch(IOException){text.Text="The log is busy. Close this window and try again.";}
   catch(UnauthorizedAccessException){text.Text="KollCut cannot read the log with the current permissions.";}
   copy.Enabled=text.TextLength>0;if(!copy.Enabled)text.Text="No import messages recorded yet.";
   copy.Click+=delegate{try{Clipboard.SetText(text.Text);copy.Text="Copied";}catch(System.Runtime.InteropServices.ExternalException){copy.Text="Try again";}};
   actions.Controls.AddRange(new Control[]{copy,back});f.Controls.Add(text);f.Controls.Add(actions);f.CancelButton=back;
   DarkScroll.Attach(text);Studio.DarkFrame(f);f.Shown+=delegate{text.SelectionStart=text.TextLength;text.ScrollToCaret();};f.ShowDialog(this);
  }
 }
}

partial class Studio {
 static void DialogCard(Graphics g,int x,int y,int w,int h){
  Surface.Box(g,new Rectangle(x,y,w,h),Surface.Tile,9,Surface.Edge);
 }
 // Background sections leave the existing controls, tab order and event owners intact.
 void PolishDialog(Form form){
  string name=form.Text;
  if(name=="Settings"||form is MotionEditor)return;
  var sections=new List<Rectangle>();
  Action<int,int,int,int> card=(x,y,w,h)=>sections.Add(new Rectangle(x,y,w,h));
  int width=form.ClientSize.Width,height=form.ClientSize.Height;
  if(name=="Subtitles"){
   card(8,48,478,561);card(488,48,478,561);
  }else if(name=="Track volume"||name=="Music volume and ducking"){
   card(8,5,488,145);card(8,155,488,224);
  }else if(name=="Project settings"){
   card(10,6,480,294);card(10,307,480,182);
  }else if(name=="Start editing"||name=="Analyze for Main"||name=="Analyze Clip"||name=="Detection settings"){
   card(10,6,480,230);card(10,241,480,69);card(10,315,480,88);
  }else if(name.Contains("Audio tracks")){
   card(10,6,width-20,141);card(10,151,width-20,211);card(10,366,width-20,height-432);
  }else if(name=="Edit insert"||name=="Edit music"){
   card(8,7,width-16,184);
  }else if(form.FormBorderStyle==FormBorderStyle.FixedDialog&&height>95){
   card(9,7,width-18,height-74);
  }
  if(sections.Count==0)return;
  foreach(Control c in form.Controls){
   if(!sections.Any(r=>r.Contains(c.Left+c.Width/2,c.Top+c.Height/2)))continue;
   if(c is Label)c.BackColor=Color.Transparent;
   if(c is CheckBox||c is RadioButton){
    var frame=sections.First(r=>r.Contains(c.Left+c.Width/2,c.Top+c.Height/2));
    c.Height=Math.Min(c.Height,frame.Bottom-c.Top-2);c.BackColor=Surface.Tile;
   }
   if(c is ActionButton)((ActionButton)c).OnTile=true;
   if(c is Label&&c.Font.Size<=10&&c.Text.Length>2&&c.Text.Any(char.IsLetter)&&c.Text==c.Text.ToUpperInvariant())c.ForeColor=Surface.Accent;
  }
  form.Paint+=(o,e)=>{foreach(var r in sections)DialogCard(e.Graphics,r.X,r.Y,r.Width,r.Height);};
 }
}
