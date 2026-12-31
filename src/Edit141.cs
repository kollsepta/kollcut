using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio {
 void ReplaceRange(){
  int a=Math.Max(0,selection.A),b=Math.Min(engine.duration,selection.B);
  if(a>=b||sourceClock.Display(b)<=sourceClock.Display(a))return;
  if(!liveChanging)Stop();Remember("Override Main range");
  var next=new List<Cut>();
  foreach(var c in engine.cuts){
   if(c.B<=a||c.A>=b){next.Add(c);continue;}
   if(c.A<a)next.Add(c.Fragment(c.A,a));
   if(c.B>b)next.Add(c.Fragment(b,c.B));
  }
  splits.RemoveWhere(t=>t>a&&t<b);
  if(a>0)splits.Add(a);if(b<engine.duration)splits.Add(b);
  var rangeCut=new Cut{A=a,B=b,Label="Manual range",Use=true,Manual=true};
  next.Add(rangeCut);engine.cuts=next.OrderBy(c=>c.A).ToList();
  Rebuild();SelectSpan(rangeCut,false);UpdateSummary();
  status.Text="Range skipped. Delete restores this range. Undo restores earlier boundaries.";
 }
 DialogResult ImportDialog(Form box){
  box.StartPosition=FormStartPosition.CenterParent;
  if(Compatibility.Portable){Compatibility.Record("opening "+box.Text);try{return box.ShowDialog(this);}finally{EnsureEditorContext();}}if(engine==null&&Visible){
   if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
   Activate();
   box.Shown+=delegate{
    var area=Screen.FromControl(this).WorkingArea;
    box.Location=new Point(area.Left+Math.Max(0,(area.Width-box.Width)/2),area.Top+Math.Max(0,(area.Height-box.Height)/2));
    box.TopMost=true;box.BringToFront();box.Activate();
    box.BeginInvoke(new Action(delegate{if(!box.IsDisposed){box.TopMost=false;box.Activate();}}));
   };
  }
  try{return box.ShowDialog(this);}finally{EnsureEditorContext();if(Visible&&!IsDisposed)Activate();}
 }
 readonly WavePanel steadyList=new WavePanel{Visible=false};
 void StartReviewBuffer(){
  steadyList.BackColor=list.BackColor;Controls.Add(steadyList);
  steadyList.Paint+=delegate(object sender,PaintEventArgs e){
   int top=Math.Max(0,list.TopIndex),h=Math.Max(1,list.ItemHeight);
   for(int i=top;i<list.Items.Count&&(i-top)*h<steadyList.Height;i++)
    ((ReviewList)list).PaintCopy(e.Graphics,new Rectangle(0,(i-top)*h,steadyList.Width,h),i);
  };
 }
 static Rectangle Bin(int middle){return new Rectangle(237,middle-11,23,22);}
 static void Trash(Graphics g,int middle){
  var r=Bin(middle);
  using(var pen=new Pen(Color.FromArgb(202,204,209),1.3f)){
   int x=r.Left+6,y=middle-6;
   g.DrawLine(pen,x-1,y+1,x+11,y+1);g.DrawLine(pen,x+3,y-1,x+7,y-1);
   g.DrawRectangle(pen,x+1,y+3,8,9);
   g.DrawLine(pen,x+4,y+5,x+4,y+10);g.DrawLine(pen,x+6,y+5,x+6,y+10);
  }
 }
 void TrashTips(){
  foreach(var ctrl in new Control[]{strip,audioRows,wave,songs,inserts}){
   ctrl.MouseMove+=delegate(object o,MouseEventArgs e){
    int mid=-100;
    if(engine!=null&&!ctrl.Capture&&e.X>=237&&e.X<260){
     if(ctrl==strip&&upper.Length>0){int n=LaneAt(e.Y);mid=VisualY(n)+VisualSize(n)/2;}
     if(ctrl==audioRows&&sounds.Length>0){int n=RowAt(sounds,e.Y);mid=Before(sounds,n)+sounds[n].Size/2;}
     if(ctrl==wave&&lower.Length>0&&movie!=null&&!sourceOnly&&included.Count>0){int n=RowAt(lower,e.Y);mid=MainTop(n)+MainSize(n)/2;}
     if(ctrl==songs&&engine.Extras.Any(x=>x.Music)){int n=SongIndex(e.Y)-songScroll;mid=(SongTop(n)+SongTop(n+1))/2;}
     if(ctrl==inserts)mid=16;
    }
    bool over=Bin(mid).Contains(e.Location);
    if(over)ctrl.Cursor=Cursors.Hand;
    if(over!=(hints.GetToolTip(ctrl)=="Delete track"))hints.SetToolTip(ctrl,over?"Delete track":"");
   };
  }
 }
 void DeleteClipAudio(int lane,int stream){
  if(busy||engine==null)return;
  var items=placements.Where(p=>p.AudioLane==lane&&p.HasStream(stream)).ToArray();
  if(items.Length>0&&!ConfirmChoice("Delete track?","Remove audio T"+(stream+1)+" from "+items.Length+" clip(s) in this lane? Video and other streams stay in place."))return;
  Stop();Remember("Delete clip audio track");
  foreach(var p in items){
   p.RemoveAudio(new[]{stream});
   if(p.VideoRemoved&&!p.AudioPresent){
    placements.Remove(p);selectedEvents.Remove(p);
    if(picked==p){picked=marked=cropTarget=null;showHandles=false;}
   }
  }
  if(audioLanes>1&&!placements.Any(p=>p.AudioLane==lane&&p.Item.Media!=null&&p.Item.Media.Tracks.Any(p.HasStream))){
   audioLanes--;
   foreach(var p in placements)if(p.AudioLane>lane)p.AudioLane--;else if(p.AudioLane==lane)p.AudioLane=Math.Min(lane,audioLanes-1);
  }
  SourceTools();Arrange();UpdateSummary();ShowStill(CurrentTime());
 }
 void DeleteExtraRow(bool music,int row){
  if(busy||engine==null||!engine.Extras.Any(x=>x.Music==music))return;
  int count=engine.Extras.Count(x=>x.Music==music&&(!music||x.MusicRow==row));
  if(count>0&&!ConfirmChoice("Delete track?","Remove all "+count+" events on this "+(music?"music":"insert")+" track?"))return;
  ChangeExtra(delegate{
   engine.Extras.RemoveAll(x=>x.Music==music&&(!music||x.MusicRow==row));
   if(music){
    foreach(var x in engine.Extras.Where(x=>x.Music&&x.MusicRow>row))x.MusicRow--;
    engine.MusicGains=engine.MusicGains.Where((x,i)=>i!=row).ToArray();
    engine.MusicMuted=engine.MusicMuted.Where((x,i)=>i!=row).ToArray();
    engine.SongFx=engine.SongFx.Where((x,i)=>i!=row).ToArray();
   }
   deleteExtra=null;
  });
 }
 void MainRows(){
  if(movie==null||engine==null||engine.BaseFrame==null||sourceOnly)return;
  var visible=movie.Tracks.Where(i=>engine.BaseFrame.HasStream(i)).ToList();
  if(included.SequenceEqual(visible))return;
  laneScroll.Value=0;target.Items.Clear();included=visible;
  foreach(int i in visible)target.Items.Add("Track "+(i+1));
  target.SelectedIndex=visible.Count==0?-1:0;dirty=true;
 }
 void DeleteMainAudio(int id){
  if(busy||sourceOnly||movie==null||engine==null||engine.BaseFrame==null)return;
  if(!ConfirmChoice("Delete track?","Remove Main audio T"+(id+1)+" from this timeline? Video and all other audio tracks stay in place."))return;
  Stop();Remember("Delete Main audio");
  engine.BaseFrame.RemovedAudio=engine.BaseFrame.RemovedAudio.Concat(new[]{id}).ToArray();main.Mutes.Add(id);
  ClearMainSelection();MainRows();UpdateSummary();Arrange();
 }
}


