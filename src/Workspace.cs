using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

class Rail:Panel {
 public event EventHandler ValueChanged;
 public int Maximum=1,LargeChange=1,SmallChange=1;
 int current,grab;
 bool vertical;
 public Rail(bool axis){vertical=axis;DoubleBuffered=true;BackColor=Surface.Colors.Rail;Cursor=Cursors.Hand;}
 int Limit{get{return Math.Max(0,Maximum-LargeChange+1);}}
 int Length{get{return vertical?Height:Width;}}
 int Thumb{get{return Math.Min(Length,Math.Max(25,(int)((double)Length*LargeChange/(Maximum+1))));}}
 int Origin{get{return (int)((double)Value*(Length-Thumb)/Math.Max(1,Limit));}}
 public int Value{get{return current;}set{int n=Math.Max(0,Math.Min(Limit,value));if(current!=n){current=n;if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}Invalidate();}}
 protected override void OnPaint(PaintEventArgs e){
  if(!Enabled)return;
  var r=vertical?new Rectangle(5,Origin,7,Thumb):new Rectangle(Origin,5,Thumb,6);
  e.Graphics.FillRectangle(Brushes.Gray,r);
 }
 protected override void OnMouseDown(MouseEventArgs e){
  int pt=vertical?e.Y:e.X;
  grab=pt>=Origin&&pt<Origin+Thumb?pt-Origin:Thumb/2;Capture=true;OnMouseMove(e);
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(Capture&&e.Button==MouseButtons.Left)Value=(int)Math.Round(((vertical?e.Y:e.X)-grab)*(double)Limit/Math.Max(1,Length-Thumb));
 }
 protected override void OnMouseWheel(MouseEventArgs e){Value-=Math.Sign(e.Delta)*SmallChange;}
}
partial class Studio {
 Button check,stopButton;
 Label brand,heading,review,legend,layoutLabel;
 List<Label> titles=new List<Label>();
 List<Button> sizes=new List<Button>();
 int layoutDepth;
 int rowsWanted=Movie.MaxTracks,side=390,depth=346;
 bool autoRows=true;
 int reservedClipRows;
 int MainButtons{get{return ManualVideo||movie==null?0:Math.Min(Movie.MaxTracks,included.Count);}}
 int AfterTrackButtons{get{return 78+35*MainButtons;}}
 Panel vertical=new Panel(),horizontal=new Panel();
 PreviewBox screen=new PreviewBox{BackColor=Surface.Tile,SizeMode=PictureBoxSizeMode.Zoom};
 Label monitorLabel;
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
 internal static void DarkFrame(Form form){
  if(Compatibility.Portable)return;
  form.HandleCreated-=FrameReady;form.HandleCreated+=FrameReady;
  
  if(form.IsHandleCreated)FrameReady(form,EventArgs.Empty);
 }
 static void FrameReady(object sender,EventArgs args){
  var form=(Form)sender;if(!form.IsHandleCreated)return;
  try{
   int n=1;if(DwmSetWindowAttribute(form.Handle,20,ref n,4)!=0)DwmSetWindowAttribute(form.Handle,19,ref n,4);
   int caption=ColorTranslator.ToWin32(Surface.Base),text=0xffffff;
   DwmSetWindowAttribute(form.Handle,35,ref caption,4);DwmSetWindowAttribute(form.Handle,36,ref text,4);
  }catch{}
 }
 Button donate;
 void Theme(Control parent){
  if(parent is Form){
   var form=(Form)parent;DarkFrame(form);
   if(form!=this){form.Icon=Icon;form.ShowInTaskbar=false;PolishDialog(form);}
  }
  foreach(Control c in parent.Controls){
   if(c!=list)DarkScroll.Attach(c);
   if(c is ListBox&&!(c is CheckedListBox)&&!Compatibility.Portable){
    var items=(ListBox)c;items.IntegralHeight=false;items.DrawMode=DrawMode.OwnerDrawFixed;items.ItemHeight=Math.Max(26,items.Font.Height+9);
    items.DrawItem+=delegate(object sender,DrawItemEventArgs e){
     if(e.Index<0||e.Index>=items.Items.Count)return;
     var rect=e.Bounds;bool selected=(e.State&DrawItemState.Selected)!=0;
     using(var fill=new SolidBrush(selected?Surface.Colors.Selection:items.BackColor))e.Graphics.FillRectangle(fill,rect);
     if(selected)using(var mark=new SolidBrush(Surface.Accent))e.Graphics.FillRectangle(mark,rect.Left,rect.Top,3,rect.Height);
     rect.Inflate(-7,0);
     TextRenderer.DrawText(e.Graphics,items.GetItemText(items.Items[e.Index]),items.Font,rect,selected?Color.White:Surface.Colors.Dim,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    };
   }
   if(c is ComboBox||c is NumericUpDown||c is TextBox){
    c.BackColor=Surface.Colors.Field;c.ForeColor=Color.White;
    var num=c as NumericUpDown;
    if(num!=null&&parent!=this){
     num.BackColor=Surface.Colors.Number;num.BorderStyle=BorderStyle.FixedSingle;
     num.Controls[0].Paint+=delegate(object sender,PaintEventArgs paint){
      var a=((Control)sender).ClientRectangle;paint.Graphics.Clear(Surface.Colors.Button);
      using(var pen=new Pen(num.Enabled?Surface.Accent:Surface.Colors.Dim,1.4f)){
       int x=a.Width/2;foreach(int sign in new[]{-1,1}){
        int y=a.Height/2+sign*4;paint.Graphics.DrawLines(pen,new[]{new Point(x-3,y-sign),new Point(x,y+sign),new Point(x+3,y-sign)});
       }
      }
     };
    }
    var field=c as TextBox;if(field!=null&&field.BorderStyle!=BorderStyle.None)field.BorderStyle=BorderStyle.FixedSingle;
    var cb=c as ComboBox;
    if(cb!=null){
     if(Compatibility.Portable){cb.DrawMode=DrawMode.Normal;continue;}cb.FlatStyle=FlatStyle.Standard;cb.DrawMode=DrawMode.OwnerDrawFixed;cb.ItemHeight=20;
     cb.DrawItem+=delegate(object sender,DrawItemEventArgs e){
      if(e.Index<0||e.Index>=cb.Items.Count)return;
      using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?Surface.Colors.Selection:Surface.Colors.Field))e.Graphics.FillRectangle(brush,e.Bounds);
      TextRenderer.DrawText(e.Graphics,cb.Items[e.Index].ToString(),cb.Font,e.Bounds,Color.White,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
     };
    }
   }
   if(c is Button){var b=(Button)c;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
    if(c.BackColor!=mint){c.BackColor=Surface.Colors.Button;c.ForeColor=Color.White;}
   }
   if(c is Panel)Theme(c);
  }
 }
 Panel guide=new Panel();
 readonly Timer layoutTick=new Timer{Interval=16};
 Point pendingPoint;
 Panel moving;
 void CommitDivider(){
  layoutTick.Stop();
  if(moving==null)return;
  BufferLayout(true);
  int delta=dragOrigin-pendingPoint.Y;
  if(moving!=vertical&&delta==0)return;
  dragOrigin=pendingPoint.Y;
  if(moving==vertical){side=pendingPoint.X;Arrange();}
  else if(sizingRow!=null){var row=sizingRow;
   var group=row.Panel==strip?upper:row.Panel==wave?lower:sounds;
   row=group.FirstOrDefault(r=>r.Key==row.Key);if(row==null)return;
   if(row.Panel==audioRows&&prefs.SyncAudio||row.Panel==wave&&prefs.SyncMain){
    int step=Math.Max(row.Min-row.Size,Math.Min(delta,spaceLeft/Math.Max(1,group.Length)));
    int value=row.Size+step;
    for(int i=0;i<(row.Panel==wave?included.Count:TrackCount);i++)Sizes(row.Panel)[i]=value;
    if(row.Panel==audioRows){sharedAudioHeight=value;foreach(var r in sounds)r.Size=value;}
    else foreach(var r in lower)r.Size=value;
    soundBudget=SumRows(sounds)+SumRows(lower);dirty=true;Arrange();
   }else SizeRows(new[]{row},delta);}
  else if(moving==lowerBar)SizeRows(lower,delta);
  else if(advanced&&HasExtras)SizeRows(upper.Concat(sounds),delta);
  else{mainSizes.Clear();depth=ClientSize.Height-pendingPoint.Y;Arrange();}
 }
 // Composite only during live layout. Keep normal video playback independent.
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetWindowFlags(IntPtr window,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetWindowFlags(IntPtr window,int index,int flags);
 bool layoutBuffered;
 void BufferLayout(bool enable){
  if(layoutBuffered==enable||!IsHandleCreated||IsDisposed)return;
  const int composite=0x02000000;
  int flags=GetWindowFlags(Handle,-20);
  SetWindowFlags(Handle,-20,enable?flags|composite:flags&~composite);
  layoutBuffered=enable;
  if(enable&&list.Visible){
   steadyList.Bounds=reviewPort.Bounds;steadyList.Visible=true;steadyList.BringToFront();steadyList.Update();list.Visible=false;
  }else if(!enable&&steadyList.Visible){list.Visible=true;list.Update();steadyList.Visible=false;}
  if(!enable){Invalidate(true);Update();}
 }
 void FinishDivider(){
  if(moving==null)return;
  guide.Visible=false;CommitDivider();moving=null;sizingRow=null;BufferLayout(false);
 }
 readonly Panel reviewPort=new Panel();
 readonly Rail reviewRail=new Rail(true);
 bool scrollSync;
 void PlaceReview(int x,int y,int width,int height){
  // Clip the system scrollbar outside the viewport. Keep native list accessibility and keyboard navigation.
  int h=Math.Max(1,height);
  reviewPort.SetBounds(x,y,width-18,h);
  list.SetBounds(0,0,width-18+SystemInformation.VerticalScrollBarWidth,h);
  reviewRail.SetBounds(x+width-17,y,17,h);
 }
 void SyncReviewRail(){
  if(scrollSync||IsDisposed||Disposing||!list.IsHandleCreated||list.IsDisposed)return;
  scrollSync=true;
  try{
   int count=list.Items.Count,rows=Math.Max(1,list.Height/Math.Max(1,list.ItemHeight));
   reviewRail.Visible=!inBundle&&count>rows;
   reviewRail.Maximum=Math.Max(0,count-1);reviewRail.LargeChange=rows;reviewRail.SmallChange=3;
   reviewRail.Value=count>0?list.TopIndex:0;
  }finally{scrollSync=false;}
 }
 void BuildWorkspace(){
  subtitleButton=Btn("Subtitles",635,3,111,delegate{EditSubtitles();});((ActionButton)subtitleButton).Menu=true;
  brand=Caption(EditorName,0,0,94,EditorName.Length>7?10:12,mint);
  Controls.Add(reviewPort);Controls.Add(reviewRail);reviewPort.Controls.Add(list);
  reviewPort.BackColor=Surface.Tile;
  reviewRail.AccessibleName="Scroll edits";
  reviewRail.ValueChanged+=delegate{if(!scrollSync&&list.Items.Count>0)list.TopIndex=reviewRail.Value;};
  ((ReviewList)list).Scrolled=SyncReviewRail;
  hints.SetToolTip(analyze,"Choose audio tracks and detection settings for the main timeline.");
  hints.SetToolTip(clipScan,"Analyze the selected clip separately and review its cuts before applying.");
  heading=Caption("Voice detection",0,0,200,12,Color.White);
  ReviewTabs();review=Caption("Review edits",0,0,200,10,Color.White);
  legend=Caption("Red   Cut all      /      Blue   Mute range      /      Gold   Review",0,0,400,9,dim);
  layoutLabel=Caption("Tracks",0,0,80,10,Color.White);
  projectSettings=Btn("Project settings",0,0,124,delegate{FormatDialog();});
  ((ActionButton)projectSettings).OnTile=true;
  hints.SetToolTip(projectSettings,"Resolution, orientation, frame rate and preview performance");
  monitorLabel=Caption("SOURCE",0,0,120,9,dim);
  for(int n=1;n<=Movie.MaxTracks;n++){
   int count=n;
   sizes.Add(Btn(n.ToString(),0,0,30,delegate{soundBudget=-1;autoRows=!autoRows&&rowsWanted==count;rowsWanted=autoRows?Movie.MaxTracks:count;laneScroll.Value=0;UpdateTools();RevealLane();Arrange();InvalidateEdits();audioRows.Invalidate();}));
  }
  Controls.AddRange(new Control[]{screen,vertical,horizontal,lowerBar});
  vertical.Cursor=Cursors.VSplit;horizontal.Cursor=lowerBar.Cursor=Cursors.HSplit;
  foreach(var c in new[]{wave,strip,audioRows})RowGrips(c);
  hints.SetToolTip(lowerBar,"Drag to resize all main tracks. Drag the grip above a track name to resize only that track.");
  hints.SetToolTip(horizontal,"Drag to resize the upper tracks in Advanced mode.");
  Controls.Add(guide);guide.Visible=false;guide.BackColor=mint;
  layoutTick.Tick+=delegate{CommitDivider();};
  FormClosed+=delegate{layoutTick.Dispose();};
  ResizeBegin+=delegate{BufferLayout(true);};
  ResizeEnd+=delegate{Arrange();BufferLayout(false);};
  foreach(Panel p in new[]{vertical,horizontal,lowerBar}){
   p.BackColor=Surface.Colors.Divider;
   p.MouseEnter+=delegate{p.BackColor=mint;};p.MouseLeave+=delegate{p.BackColor=Surface.Colors.Divider;};
   p.MouseDown+=delegate(object o,MouseEventArgs e){
    if(e.Button!=MouseButtons.Left)return;
    pendingPoint=p.PointToScreen(e.Location);pendingPoint=PointToClient(pendingPoint);
    dragOrigin=pendingPoint.Y;moving=p;p.Capture=true;
   };
   p.MouseMove+=delegate(object o,MouseEventArgs e){
    if(moving!=p||!p.Capture||e.Button!=MouseButtons.Left)return;
    pendingPoint=PointToClient(p.PointToScreen(e.Location));layoutTick.Start();
   };
   p.MouseUp+=delegate{FinishDivider();};
   p.MouseCaptureChanged+=delegate{if(moving==p&&!p.Capture)FinishDivider();};
  }
  screen.Paint+=delegate(object o,PaintEventArgs e){
   if(screen.Image==null){
    var area=screen.ClientRectangle;int size=Math.Min(128,Math.Max(0,area.Height-50));if(size>=24)Surface.Mark(e.Graphics,(area.Width-size)/2,(area.Height-size)/2-14,size);
    area.Offset(0,size/2+6);TextRenderer.DrawText(e.Graphics,movie==null?(path==null?"Drop audio or video here":"Audio only"):"Video monitor",Font,area,Color.Silver,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter); }
  };
  donate=Btn("Donate",0,0,73,delegate{
   try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://ko-fi.com/kollsepta"){UseShellExecute=true});}
   catch(Exception){MessageBox.Show(this,"Visit https://ko-fi.com/kollsepta","Support KollCut");}
  });
  hints.SetToolTip(donate,"Support KollCut on Ko-fi");
  Theme(this);
  foreach(var b in new[]{load,txt,check,tracksButton})b.BackColor=ink;
  list.Font=new Font("Segoe UI",9);list.HorizontalScrollbar=false;
  var tip=new ToolTip();
  foreach(var size in sizes)tip.SetToolTip(size,"Choose visible Main tracks. Click the same number again for automatic sizing.");
  tip.SetToolTip(layoutLabel,"Red = shared cut   ·   Blue = muted range   ·   Gold = review");
  status.Font=new Font("Segoe UI",9);range.Font=new Font("Segoe UI",9);
  status.TextChanged+=delegate{tip.SetToolTip(status,status.Text);};
  range.TextChanged+=delegate{tip.SetToolTip(range,range.Text);};
  int last=-1;
  list.MouseMove+=delegate(object sender,MouseEventArgs e){
   int i=list.IndexFromPoint(e.Location);if(i==last)return;last=i;tip.SetToolTip(list,i<0?"":list.Items[i].ToString());
  };
  Polish();
  Resize+=delegate{Arrange();};Arrange();
 }
 void Arrange(){
  if(WindowState==FormWindowState.Minimized)return;
  int w=ClientSize.Width,h=ClientSize.Height;
  side=Math.Max(370,Math.Min(w-515,side));depth=Math.Max(278,Math.Min(h-378,depth));
  int insertH=advanced&&HasInserts?(expanded!=null&&engine.Extras.Contains(expanded)?66:32):0;
  int musicH=HasExtras?Math.Max(30,Math.Min(Enumerable.Range(0,SongCount).Sum(k=>SongHeight(k)),h-320-158-Rows*26-insertH-(advanced?35:0))):0;
  // Size the pool from the media even when collapsed, so selecting a clip never moves the monitor.
  reservedClipRows=0;
  if(advanced&&HasExtras)foreach(var p in placements){
   if(p.Item.Media!=null)reservedClipRows=Math.Max(reservedClipRows,p.Item.Media.Roles.Length);
   if(reservedClipRows>=Movie.MaxTracks)break;
  }
  int rowSpace=h-278-130-insertH-musicH-(visualCount>0?35:0);
  int limit=advanced&&HasExtras&&!ManualVideo?Math.Max(1,Math.Min(Movie.MaxTracks,(rowSpace-26)/26)):Movie.MaxTracks;
  int capacity=autoRows&&advanced&&HasExtras&&!ManualVideo?Math.Max(1,Math.Min(limit,rowSpace/26-reservedClipRows)):limit;
  if(mainCapacity!=capacity){
   mainCapacity=capacity;laneScroll.Visible=HasScroll;
   laneScroll.Maximum=Math.Max(0,included.Count-1);laneScroll.LargeChange=Rows;
   laneScroll.Value=HasScroll?Math.Min(laneScroll.Value,included.Count-Rows):0;
  }
  int actualDepth=ArrangeTracks(h,insertH,musicH);
  if(ManualVideo)actualDepth=120+SumRows(upper)+audioHeight+insertH+musicH;
  layoutDepth=actualDepth;
  int x=side,y=h-actualDepth,r=x+15,b=w-r-12;
  SuspendLayout();
  brand.SetBounds(42,7,94,26);workspaceMode.SetBounds(136,4,96,29);
  fileMenu.SetBounds(234,3,48,30);helpMenu.SetBounds(283,3,48,30);preferences.SetBounds(334,3,72,30);undo.SetBounds(410,3,32,30);redo.SetBounds(445,3,32,30);
  load.SetBounds(485,3,125,30);tracksButton.SetBounds(612,3,124,30);subtitleButton.SetBounds(738,3,103,30);
  txt.Visible=check.Visible=false;export.SetBounds(w-136,4,124,29);donate.Visible=!sourceOnly;donate.SetBounds(w-215,4,73,29);if(w<1060){load.SetBounds(479,3,116,30);tracksButton.SetBounds(597,3,110,30);subtitleButton.SetBounds(709,3,100,30);export.SetBounds(w-112,4,100,29);donate.Left=w-190;}
  vertical.SetBounds(x,39,4,y-42);horizontal.SetBounds(0,y,w,8);
  heading.Visible=speech.Visible=overrideCuts.Visible=mode.Visible=threshold.Visible=gap.Visible=pause.Visible=false;
  foreach(var label in titles)label.Visible=false;
  int half=(x-36)/2;
  analyze.SetBounds(15,48,half,32);clipScan.SetBounds(21+half,48,x-36-half,32);
  review.SetBounds(15,102,x-30,27);
  if(!sourceOnly)PlaceReview(15,134,x-30,y-188);
  summary.SetBounds(15,y-47,x-30,43);
  monitorLabel.SetBounds(r,47,83,22);source.SetBounds(r+85,44,b-85,24);
  screen.SetBounds(r,73,b,y-124);
  int left=r+(b-408)/2;
  play.SetBounds(left,y-43,112,33);original.SetBounds(left+118,y-43,148,33);clip.SetBounds(left+272,y-43,136,33);stopButton.Visible=false;
  int toolY=y+(advanced?45:26);
  layoutLabel.Text=ManualVideo?"Clips":"Tracks";layoutLabel.SetBounds(14,toolY,56,29);layoutLabel.TextAlign=ContentAlignment.MiddleLeft;
  for(int i=0;i<sizes.Count;i++){var btn=sizes[i];btn.Visible=i<MainButtons;btn.Enabled=btn.Visible&&i<limit;btn.SetBounds(76+35*i,toolY,30,29);btn.BackColor=Rows==i+1?mint:panel;btn.ForeColor=Rows==i+1?ink:Color.White;}
  cutButton.SetBounds(AfterTrackButtons+(advanced?(HasExtras?456:336):112),toolY,115,29);muteButton.Visible=false;
  if(cutButton.Right>w-166)cutButton.Width=Math.Max(78,w-166-cutButton.Left);
  int cutoff=cutButton.Right+8;int zoomLeft=Math.Max(cutoff,w-332);zoom.SetBounds(zoomLeft,toolY,Math.Max(0,w-168-zoomLeft),29);zoomOut.SetBounds(w-162,toolY,40,29);zoomIn.SetBounds(w-118,toolY,40,29);fit.SetBounds(w-74,toolY,62,29);
  scroll.Visible=scroll.Enabled;
  int top=advanced&&HasExtras?80+SumRows(upper)+audioHeight:80;
  inserts.Visible=advanced&&HasInserts;songs.Visible=HasExtras;
  inserts.SetBounds(12,y+top,w-24-(HasScroll?18:0),insertH);top+=insertH;
  wave.Visible=true;lowerBar.Visible=advanced&&HasExtras&&!ManualVideo;
  if(lowerBar.Visible){lowerBar.SetBounds(12,y+top,w-24-(HasScroll?18:0),8);top+=8;}
  songs.SetBounds(12,h-20-musicH,w-24-(HasScroll?18:0),musicH);
  songScroll=Math.Max(0,Math.Min(songScroll,SongCount-SongRows));
  int wh=actualDepth-top-20-musicH;wave.SetBounds(12,y+top,w-24-(HasScroll?18:0),wh);
  laneScroll.SetBounds(w-29,y+top,17,wh-20);scroll.SetBounds(Gutter+12,h-19,wave.Width-Gutter,16);
  range.SetBounds(cutoff,toolY,Math.Max(0,zoomLeft-cutoff-4),29);range.TextAlign=ContentAlignment.MiddleLeft;zoom.TextAlign=ContentAlignment.MiddleRight;
  LayoutSources(w,y);
  legend.Visible=false;
  if(w<1200&&!sourceOnly){
   int messageWidth=Math.Min(240,b/2);
   source.Width=b-92-messageWidth;
   status.SetBounds(r+b-messageWidth,45,messageWidth,22);status.BackColor=Surface.Tile;
  }else{status.SetBounds(848,9,Math.Max(0,w-1070),22);status.BackColor=ink;}
  if(engine!=null&&spanMs>0)UpdateZoomLabel();
  projectSettings.Visible=!sourceOnly&&!inBundle;
  if(!sourceOnly&&!inBundle){
   projectSettings.SetBounds(r+b-124,43,124,27);
   source.Width=Math.Max(0,source.Width-131);
   if(w<1120)status.Left-=131;
  }
  SourceLayout();LayoutReview();SyncReviewRail();if(layoutBuffered)steadyList.Bounds=reviewPort.Bounds;PositionHead();if(headReady&&Controls.GetChildIndex(headGrip)!=0)headGrip.BringToFront();
  ResumeLayout(false);
  Invalidate();
  wave.Invalidate();audioRows.Invalidate();screen.Invalidate();
 }
 Form Popup(string title){
  return new EditorDialog{Text=title,StartPosition=FormStartPosition.CenterParent,BackColor=ink,ForeColor=Color.White,Font=Font,Size=new Size(780,530),MinimumSize=new Size(580,340)};
 }
 void ScriptDialog(){
  using(var box=Popup("Optional script")){
   var body=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=2000000,Text=script.Text,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",11)};
   var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=46};
   var open=new ActionButton{Text="Import TXT",Width=120,Height=32};
   var use=new ActionButton{Text="Apply script",Width=120,Height=32,BackColor=mint,ForeColor=ink,DialogResult=DialogResult.OK};
   open.Click+=delegate{var f=Choose("Text|*.txt");if(f!=null)body.Text=File.ReadAllText(f);};
   bar.Controls.AddRange(new Control[]{open,use,new Label{ForeColor=dim,Text="Paste your script below or load a text file.",Width=284,Padding=new Padding(3,8,0,0),Height=36}});
   var hint=new Label{Dock=DockStyle.Bottom,Height=38,TextAlign=ContentAlignment.MiddleLeft,ForeColor=dim,Text="Use the script to help with names and terminology on your next analysis."};
   box.Controls.Add(hint);
   box.Padding=new Padding(14);box.Controls.Add(body);box.Controls.Add(bar);body.BringToFront();Theme(box);
   if(box.ShowDialog(this)==DialogResult.OK&&script.Text!=body.Text){script.Text=body.Text;txt.Text=script.Text.Length>0?"Edit script":"Import script (optional)";}
  }
 }
 void ShowText(){
  using(var box=Popup("Check transcription")){
   var pick=new ListBox{Dock=DockStyle.Left,Width=210,BackColor=panel,ForeColor=Color.White,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",11)};
   var body=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",11)};
   var run=new ActionButton{Text="Transcribe selected track",Dock=DockStyle.Bottom,Height=36};
   bool working=false;
   Action display=delegate{
    int i=pick.SelectedIndex;string value;
    if(movie==null)value=engine.transcript;
    else if(!engine.Words.TryGetValue(i,out value))value=null;
    run.Visible=movie!=null;run.Text=(value==null?"Transcribe":"Re-transcribe")+" selected track   ·   "+Engine.ModelName;
    body.Text=value==null?"This track has not been transcribed. You can transcribe it here without changing your edits.":value.Length==0?"No speech recognized.":value;
   };
   if(movie==null)pick.Items.Add("Audio 1");else foreach(int i in movie.Tracks)pick.Items.Add("T"+(i+1)+"   "+movie.Names[i]);
   pick.SelectedIndexChanged+=delegate{display();};pick.SelectedIndex=Math.Max(0,Lane);
   box.FormClosing+=delegate(object o,FormClosingEventArgs e){e.Cancel=working;if(working&&engine.Job!=null)engine.Job.Cancelled=true;};
   run.Click+=async delegate{
    if(working){engine.Job.Cancelled=true;return;}
    working=true;pick.Enabled=false;int i=pick.SelectedIndex;string reference=script.Text;
    run.Text="Cancel transcription";body.Text="Transcribing…";var task=engine.Job=new MediaJob();engine.RecognitionWarning="";
    try{
     var words=await Task.Run(()=>engine.RecognizeTrack(i));task.Check();
     var value=String.Join(" ",Engine.LocalSpell(words,reference,movie.Language(i)).Select(w=>w.Text));
     engine.Timings[i]=words;engine.Words[i]=value;display();
     status.Text=engine.RecognitionWarning!=""?engine.RecognitionWarning:"Transcript updated. Generate subtitles again to use the new words.";
    }catch(OperationCanceledException){display();}
    catch(Exception ex){display();MessageBox.Show(box,ex.Message,"Transcription");}
    finally{working=false;engine.Job=null;pick.Enabled=true;}
   };
   var header=new Label{Height=38,Dock=DockStyle.Top,Text="Audio tracks",ForeColor=mint,Font=new Font("Segoe UI",11,FontStyle.Bold)};
   var inset=new Panel{Dock=DockStyle.Left,Width=12};
   box.Padding=new Padding(16);box.Controls.Add(body);box.Controls.Add(run);box.Controls.Add(inset);box.Controls.Add(pick);box.Controls.Add(header);
   pick.SelectedIndexChanged+=delegate{header.Text="Transcript    /    "+pick.GetItemText(pick.SelectedItem);};
   header.Text="Transcript    /    "+pick.GetItemText(pick.SelectedItem);header.AutoEllipsis=true;
   Theme(box);run.BackColor=mint;run.ForeColor=ink;box.ShowDialog(this);
  }
 }
}

