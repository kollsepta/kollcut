using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Studio {
 void MotionDialog(Placement target){
  if(busy||engine==null||target.Length<=0)return;
  Stop();
  using(var editor=new MotionEditor(this,target)){
   Theme(editor);
   if(editor.ShowDialog(this)!=DialogResult.OK)return;
   if(editor.Changed){
    Remember("Edit keyframes");target.Motion=editor.Draft.Motion;
    target.SetPose(editor.Draft.AtTime(editor.LocalTime));
   }
   MoveHead(resumeAt=editor.Time);showHandles=true;UpdateEffect();
  }
 }
 sealed class MotionEditor:Form {
  readonly Studio desk;
  readonly Placement target;
  internal readonly Placement Draft;
  readonly WavePanel view=new WavePanel(),rail=new WavePanel();
  readonly Label info=new Label(),stamp=new Label();
  readonly ActionButton add,remove,back,next,undo,clear;
  readonly Stack<Placement> history=new Stack<Placement>();
  readonly Timer refresh=new Timer{Interval=80};
  readonly int first,span;
  readonly EditClock map;
  int grip;
  volatile int version;
  bool dragging,changed,loading;
  volatile bool closed;
  Point start;
  RectangleF original;
  Bitmap background,subject;
  internal int Time;
  internal int LocalTime{get{return Draft.Local(Time);}}
  internal bool Changed{get{return history.Count!=0;}}
  ActionButton ButtonAt(string label,int x,int width,Action run){
   var b=new ActionButton{Text=label};b.SetBounds(x,12,width,32);
   b.Click+=delegate{run();};Controls.Add(b);return b;
  }
  internal MotionEditor(Studio s,Placement p){
   desk=s;target=p;Draft=p.Copy();Font=s.Font;BackColor=Surface.Base;ForeColor=Color.White;
   AutoScaleMode=AutoScaleMode.None;Text="Keyframes   /   "+p.Item.Name;StartPosition=FormStartPosition.CenterParent;
   MinimumSize=new Size(780,480);ClientSize=new Size(Math.Min(1110,s.ClientSize.Width-56),Math.Min(745,s.ClientSize.Height-52));
   map=s.clockMap??new EditClock(new List<int[]>());
   if(map.Display(p.End)<=map.Display(p.At))map=new EditClock(new List<int[]>());
   first=map.Display(p.At);span=Math.Max(1,map.Display(p.End)-first);
   back=ButtonAt("◀ Previous",14,91,()=>Jump(false));
   next=ButtonAt("Next ▶",111,78,()=>Jump(true));
   add=ButtonAt("+ Keyframe",201,108,AddKey);
   remove=ButtonAt("Remove",315,86,RemoveKey);
   undo=ButtonAt("Undo",413,74,UndoKey);
   clear=ButtonAt("Clear all",493,82,ClearKeys);
   stamp.TextAlign=ContentAlignment.MiddleRight;stamp.ForeColor=Surface.Accent;
   view.BackColor=Surface.Tile;rail.BackColor=Surface.Tile;rail.Cursor=Cursors.Hand;
   info.ForeColor=s.dim;info.TextAlign=ContentAlignment.MiddleLeft;
   var apply=ButtonAt("Apply",0,96,()=>DialogResult=DialogResult.OK);
   apply.BackColor=s.mint;apply.ForeColor=s.ink;
   var cancel=ButtonAt("Cancel",0,88,()=>DialogResult=DialogResult.Cancel);
   CancelButton=cancel;KeyPreview=true;
   Controls.AddRange(new Control[]{view,rail,stamp,info});
   Action layout=delegate{
    int w=ClientSize.Width,h=ClientSize.Height;
    stamp.SetBounds(580,12,w-596,32);view.SetBounds(14,55,w-28,h-171);
    rail.SetBounds(14,h-110,w-28,48);info.SetBounds(17,h-57,w-236,52);
    apply.Location=new Point(w-110,h-47);cancel.Location=new Point(w-206,h-47);
   };layout();Resize+=delegate{layout();};
   view.Paint+=Draw;view.MouseDown+=StartDrag;view.MouseMove+=Drag;
   view.MouseUp+=delegate{Finish();};view.MouseCaptureChanged+=delegate{if(!view.Capture)Finish();};
   rail.Paint+=DrawRail;
   rail.MouseDown+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left){rail.Capture=true;Scrub(e.X);}};
   rail.MouseMove+=delegate(object o,MouseEventArgs e){if(rail.Capture&&e.Button==MouseButtons.Left)Scrub(e.X);};
   rail.MouseUp+=delegate{rail.Capture=false;};
   refresh.Tick+=delegate{refresh.Stop();LoadPicture();};
   Shown+=delegate{Seek(p.Contains(s.CurrentTime())?s.CurrentTime():p.At);};
  }
  protected override bool ProcessCmdKey(ref Message msg,Keys key){
   if(dragging)return true;
   if(key==(Keys.Control|Keys.Z))UndoKey();
   else if(key==Keys.Delete)RemoveKey();
   else if(key==Keys.Left||key==Keys.Right){
    int step=(int)Math.Max(1,Math.Round(1000/Math.Max(1,desk.movie.Fps)));
    Seek(map.Source(map.Display(Time)+(key==Keys.Left?-step:step)));
   }else return base.ProcessCmdKey(ref msg,key);
   return true;
  }
  protected override void Dispose(bool disposing){
   if(disposing&&!closed){closed=true;refresh.Dispose();Release();}
   base.Dispose(disposing);
  }
  void Release(){
   if(background!=null)background.Dispose();background=null;
   if(subject!=null)subject.Dispose();subject=null;
  }
  int Source(int local){return Draft.TimingMap==null?Draft.At+local:Draft.TimingMap.Source(Draft.At+local);}
  int Pos(int t){return 16+(int)Math.Round((map.Display(t)-first)*(rail.Width-32.0)/span);}
  void Scrub(int x){
   var near=Draft.Motion.OrderBy(k=>Math.Abs(x-Pos(Source(k.Time)))).FirstOrDefault();
   if(near!=null&&Math.Abs(x-Pos(Source(near.Time)))<=7){Seek(Source(near.Time),true);return;}
   int offset=(int)Math.Round((x-16.0)*span/(rail.Width-32));
   Seek(map.Source(first+Math.Min(span-1,Math.Max(0,offset))));
  }
  void Seek(int t,bool exact=false){
   Time=exact?t:map.Source(Math.Min(first+span-1,Math.Max(first,map.Display(t))));
   Time=Math.Max(Draft.At,Math.Min(Draft.End-1,Time));
   version++;refresh.Stop();refresh.Start();UpdateTools();
  }
  void Jump(bool forward){
   var k=forward?Draft.Motion.FirstOrDefault(q=>q.Time>LocalTime):Draft.Motion.LastOrDefault(q=>q.Time<LocalTime);
   if(k!=null)Seek(Source(k.Time),true);
  }
  void UpdateTools(){
   int t=LocalTime;bool here=Draft.Motion.Any(k=>k.Time==t);
   back.Enabled=Draft.Motion.Any(k=>k.Time<t);next.Enabled=Draft.Motion.Any(k=>k.Time>t);
   add.Enabled=!here&&Draft.Motion.Length<120;remove.Enabled=here;undo.Enabled=Changed;clear.Enabled=Draft.Motion.Length>0;
   stamp.Text=Draft.Motion.Length+" ◆    "+Clock(map.Display(Time)-first);
   info.Text=Draft.Motion.Length>=120?"Keyframe limit reached. Move an existing key or remove one.":"Drag to move or resize and record a keyframe. Click a diamond to edit it.";
   rail.Invalidate();view.Invalidate();
  }
  void AddKey(){
   if(!add.Enabled)return;history.Push(Draft.Copy());Draft.SetPose(Draft.AtTime(LocalTime));Draft.CapturePose(LocalTime);UpdateTools();
  }
  void RemoveKey(){
   if(!remove.Enabled)return;history.Push(Draft.Copy());Draft.SetPose(Draft.AtTime(LocalTime));
   Draft.Motion=Draft.Motion.Where(k=>k.Time!=LocalTime).ToArray();UpdateTools();
  }
  void ClearKeys(){
   if(!clear.Enabled)return;history.Push(Draft.Copy());Draft.SetPose(Draft.AtTime(LocalTime));Draft.Motion=new Pose[0];UpdateTools();
  }
  void UndoKey(){
   if(!Changed)return;var old=history.Pop();Draft.Motion=old.Motion;Draft.SetPose(new Pose{X=old.X,Y=old.Y,W=old.W,H=old.H});UpdateTools();
  }
  void DrawRail(object o,PaintEventArgs e){
   var g=e.Graphics;int x=Pos(Time);
   g.DrawLine(Pens.Gray,16,24,rail.Width-16,24);
   for(int i=0;i<=10;i++){int a=16+(rail.Width-32)*i/10;g.DrawLine(Pens.Gray,a,17,a,31);}
   using(var b=new SolidBrush(Surface.Accent)){
    g.FillRectangle(b,x-1,3,2,42);
    foreach(var k in Draft.Motion){
     int a=Pos(Source(k.Time));
     g.FillPolygon(k.Time==LocalTime?Brushes.Gold:b,new[]{new Point(a,15),new Point(a+8,24),new Point(a,33),new Point(a-8,24)});
    }
   }
  }
  RectangleF Area(){
   float scale=Math.Min((view.Width-40f)/desk.movie.CanvasW,(view.Height-40f)/desk.movie.CanvasH);
   float w=desk.movie.CanvasW*scale,h=desk.movie.CanvasH*scale;
   return new RectangleF((view.Width-w)/2,(view.Height-h)/2,w,h);
  }
  static RectangleF BoundsFor(RectangleF r,Placement p,Pose key){
   return new RectangleF(r.X+(float)(key.X+p.Left*key.W)*r.Width,r.Y+(float)(key.Y+p.Top*key.H)*r.Height,
    (float)(key.W*(1-p.Left-p.Right))*r.Width,(float)(key.H*(1-p.Top-p.Bottom))*r.Height);
  }
  RectangleF Box(){return BoundsFor(Area(),Draft,Draft.AtTime(LocalTime));}
  static void Layer(Graphics g,Bitmap b,RectangleF dest,Placement p){
   if(b==null)return;
   g.DrawImage(b,dest,new RectangleF((float)p.Left*b.Width,(float)p.Top*b.Height,(float)(1-p.Left-p.Right)*b.Width,(float)(1-p.Top-p.Bottom)*b.Height),GraphicsUnit.Pixel);
  }
  // Snapshot before background work. Mouse moves only redraw the two cached bitmaps.
  async void LoadPicture(){
   if(closed||loading)return;
   loading=true;int id=version,t=Time;
   Bitmap bg=null,fg=null;
   try{
    var all=desk.engine.VisibleLayers(t,t+1);
    if(!desk.ManualVideo&&t<desk.movie.Duration)all.Insert(0,desk.engine.BaseFrame);
    var layers=all.Where(q=>q!=target).Select(q=>q.Copy()).ToList();
    var focus=Draft.Copy();var area=Area();
    int w=Math.Max(1,(int)area.Width),h=Math.Max(1,(int)area.Height);
    await Task.Run(delegate{
     fg=ReadStill(focus.Item,focus.MediaAt(focus.Local(t)),1280,focus,focus.Local(t),desk.engine);
     bg=new Bitmap(w,h);
     using(var g=Graphics.FromImage(bg)){
      g.Clear(Color.Black);
      foreach(var p in layers){
       if(closed||id!=version)return;
       int at=p.Local(t);
       using(var img=ReadStill(p.Item,p.MediaAt(at),1280,p,at,desk.engine))Layer(g,img,BoundsFor(new RectangleF(0,0,w,h),p,p.AtTime(at)),p);
      }
     }
    });
    if(closed||id!=version)return;
    Release();subject=fg;background=bg;fg=bg=null;
    if(subject==null)info.Text="Frame unavailable. Move the playhead to try again.";
    view.Invalidate();
   }catch(Exception ex){if(!closed)info.Text="Preview unavailable. "+ex.Message;}
   finally{
    if(bg!=null)bg.Dispose();if(fg!=null)fg.Dispose();loading=false;
    if(!closed&&id!=version){refresh.Stop();refresh.Start();}
   }
  }
  void Draw(object o,PaintEventArgs e){
   var g=e.Graphics;var area=Area();var box=Box();
   g.FillRectangle(Brushes.Black,area);
   if(background!=null)g.DrawImage(background,area);
   var state=g.Save();g.SetClip(area,CombineMode.Intersect);
   Layer(g,subject,box,Draft);g.Restore(state);
   g.DrawRectangle(Pens.Gray,area.X,area.Y,area.Width,area.Height);
   using(var pen=new Pen(Surface.Accent,2))g.DrawRectangle(pen,box.X,box.Y,box.Width,box.Height);
   foreach(var pt in desk.Corners(box))g.FillRectangle(Brushes.White,pt.X-5,pt.Y-5,10,10);
  }
  int Hit(Point pt){
   var box=Box();var points=desk.Corners(box);
   for(int i=0;i<4;i++)if(Math.Abs(points[i].X-pt.X)<10&&Math.Abs(points[i].Y-pt.Y)<10)return i;
   return box.Contains(pt)?-1:-2;
  }
  void StartDrag(object o,MouseEventArgs e){
   if(e.Button!=MouseButtons.Left||subject==null||!add.Enabled&&!remove.Enabled)return;
   grip=Hit(e.Location);if(grip==-2)return;
   start=e.Location;original=Box();dragging=true;changed=false;view.Capture=true;
  }
  void Drag(object o,MouseEventArgs e){
   if(!dragging){
    int h=Hit(e.Location);view.Cursor=h==-2?Cursors.Default:h==-1?Cursors.SizeAll:h%2==0?Cursors.SizeNWSE:Cursors.SizeNESW;return;
   }
   if(!changed){
    if(start==e.Location)return;
    changed=true;history.Push(Draft.Copy());
    if(Draft.Motion.Length==0&&LocalTime>0)Draft.CapturePose(0);
   }
   var area=Area();var r=original;
   float x=e.X-start.X,y=e.Y-start.Y;
   if(grip<0){r.X+=x;r.Y+=y;}
   else{
    bool left=grip==0||grip==3,top=grip<=1;
    float scale=Math.Max(14/Math.Max(r.Width,r.Height),1+((left?-x:x)*r.Width+(top?-y:y)*r.Height)/(r.Width*r.Width+r.Height*r.Height));
    scale=Math.Min(scale,(float)(10*Math.Min(area.Width*(1-Draft.Left-Draft.Right)/r.Width,area.Height*(1-Draft.Top-Draft.Bottom)/r.Height)));
    if(left)r.X+=r.Width*(1-scale);if(top)r.Y+=r.Height*(1-scale);
    r.Width*=scale;r.Height*=scale;
   }
   Draft.W=r.Width/area.Width/(1-Draft.Left-Draft.Right);Draft.H=r.Height/area.Height/(1-Draft.Top-Draft.Bottom);Draft.Clamp();
   Draft.X=(r.X-area.Left)/area.Width-Draft.Left*Draft.W;Draft.Y=(r.Y-area.Top)/area.Height-Draft.Top*Draft.H;
   Draft.CapturePose(LocalTime);view.Invalidate();rail.Invalidate();
  }
  void Finish(){if(!dragging)return;dragging=false;view.Capture=false;UpdateTools();}
 }
}
