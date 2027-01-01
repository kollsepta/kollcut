using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 Button visualTools;
 void VisualMenu(){
  if(!HasExtras||busy)return;
  if(live!=null)PausePlayback();
  var p=picked!=null&&placements.Contains(picked)&&!picked.VideoRemoved?picked:
   active==main&&!ManualVideo?engine.BaseFrame:null;
  NewMenu();
  if(p==null){
   popup.Items.Add("Select a visual clip first").Enabled=false;
  }else{
   var name=p.Item.Name;
   popup.Items.Add(name.Length>35?name.Substring(0,34)+"…":name).Enabled=false;
   popup.Items.Add(new ToolStripSeparator());
   Option("Blur and pixelate…",delegate{LookDialog(p,true);});
   Option("Color and corners…",delegate{LookDialog(p,false);});
   popup.Items.Add(new ToolStripSeparator());
   Option("Keyframes  ·  Position and size…",delegate{MotionDialog(p);});
   if(!p.Item.Image){
    popup.Items.Add(new ToolStripSeparator());
    Option("Freeze frame…",delegate{ReplayDialog(p,ReplayKind.Freeze);});
    Option("Reverse clip…",delegate{ReplayDialog(p,ReplayKind.Reverse);});
    Option("Isolate subject…",delegate{ReplayDialog(p,ReplayKind.Subject);});
   }
   popup.Items.Add(new ToolStripSeparator());
   Option("Chroma key…",delegate{KeyDialog(p);});
   Option("Opacity…",delegate{OpacityDialog(p);});
   if(p.Item.Title!=null)Option("Edit text…",delegate{TextDialog(p);});
  }
  popup.Show(visualTools,new Point(0,visualTools.Height));
 }
 void UpdateEffect(){
  ClearPreview();ShowStill(CurrentTime());screen.Invalidate();strip.Invalidate();
 }
 void OpacityDialog(Placement p){
  using(var f=ToolBox("Opacity",177)){
   var percent=ValueBox(f,"Opacity (%)",22,p.Opacity,0,100);
   HelpLine(f,"0% hides the picture. 100% keeps it fully visible.",68);
   if(!Accept(f)||(int)percent.Value==p.Opacity)return;
   Remember("Opacity");p.Opacity=(int)percent.Value;UpdateEffect();
  }
 }
 // Capture the next click even outside KollCut. Read just that pixel and
 // release capture on cancellation or when another window takes focus.
 static Color ScreenPixel(Point at){
  using(var pixel=new Bitmap(1,1)){
   using(var g=Graphics.FromImage(pixel))g.CopyFromScreen(at,Point.Empty,pixel.Size);
   return pixel.GetPixel(0,0);
  }
 }
 void SampleColor(Form f,Button color,CheckBox enabled,Label result,Func<Point,Color> sample){
  var old=f.Opacity;var cursor=f.Cursor;var cancel=f.CancelButton;
  MouseEventHandler click=null;KeyEventHandler escape=null;EventHandler lost=null;
  Action finish=delegate{
   f.MouseDown-=click;f.KeyDown-=escape;f.MouseCaptureChanged-=lost;f.Deactivate-=lost;
   f.Capture=false;f.Opacity=old;f.Cursor=cursor;f.CancelButton=cancel;
  };
  lost=delegate{finish();};
  escape=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;finish();}};
  click=delegate(object s,MouseEventArgs e){
   try{
    if(e.Button!=MouseButtons.Left)return;
    color.BackColor=sample(Cursor.Position);enabled.Checked=true;
   }catch(Exception){result.Text="Could not read that pixel. Try another location.";}
   finally{finish();}
  };
  f.KeyPreview=true;f.CancelButton=null;f.Cursor=Cursors.Cross;f.Opacity=0;
  f.MouseDown+=click;f.KeyDown+=escape;f.MouseCaptureChanged+=lost;f.Deactivate+=lost;
  f.Capture=true;if(!f.Capture)finish();
 }
 void KeyDialog(Placement p){
  if(!p.Contains(CurrentTime())){MoveHead(resumeAt=p.At);ShowStill(p.At);}
  using(var f=ToolBox("Chroma key",314)){
   var enabled=PutTool(f,new CutOption{Text="Remove this color",Checked=p.Key},22,18,255);
   var color=ColorPick(f,"Key color",16,p.KeyColor);
   var pick=PutTool(f,new ActionButton{Text="Pick from screen"},22,61,174,32);
   var result=PutTool(f,new Label{Text="Click any pixel. Esc cancels.",ForeColor=dim},211,69,267);
   color.BackColorChanged+=delegate{result.Text="#"+(color.BackColor.ToArgb()&0xffffff).ToString("X6");};
   var distance=ValueBox(f,"Color tolerance (%)",116,p.Tolerance,1,100);
   var soft=ValueBox(f,"Edge softness (%)",156,p.Softness,0,100);
   HelpLine(f,"Increase tolerance to remove more shades of the chosen color.",202,44);
   pick.Click+=delegate{f.BeginInvoke(new Action(()=>SampleColor(f,color,enabled,result,ScreenPixel)));};
   color.Click+=delegate{enabled.Checked=true;};
   if(!Accept(f))return;
   Remember("Chroma key");p.Key=enabled.Checked;p.KeyColor=color.BackColor.ToArgb()&0xffffff;
   p.Tolerance=(int)distance.Value;p.Softness=(int)soft.Value;UpdateEffect();
  }
 }
 Placement fading;
 bool fadeRight;
 int fadeOrigin,fadeValue;
 int FadeX(Placement p,bool right){
  int t=p.At+(right?Math.Max(0,p.Length-p.FadeOut):Math.Min(p.Length,p.FadeIn));
  return (int)Math.Round(Pixel(p.TimingMap==null?t:p.TimingMap.Source(t,!right)));
 }
 int TriangleX(Placement p,bool right){
  int l=FadeX(p,false),r=FadeX(p,true);
  int mid=l+(r-l)/2;
  if(right)return Math.Min((int)Math.Round(Pixel(p.End))-6,Math.Max(mid+6,r-6));
  return Math.Max((int)Math.Round(Pixel(p.At))+6,Math.Min(mid-6,l+6));
 }
 void DrawFades(Graphics g,Placement p,Rectangle r){
  if(r.Width<24||r.Height<12)return;
  var save=g.Save();g.SetClip(r,System.Drawing.Drawing2D.CombineMode.Intersect);
  for(int n=0;n<2;n++){
   bool right=n==1;
   int edgeX=right?r.Right-1:r.Left,x=FadeX(p,right),cx=TriangleX(p,right);
   if((right?p.FadeOut:p.FadeIn)>0){
    var shape=new[]{new Point(edgeX,r.Top),new Point(x,r.Top),new Point(edgeX,r.Bottom-1)};
    using(var b=new SolidBrush(Color.FromArgb(95,0,0,0)))g.FillPolygon(b,shape);
    g.DrawLine(Pens.White,shape[1],shape[2]);
   }
   int d=right?-5:5;
   var tri=new[]{new Point(cx-d,r.Top+1),new Point(cx+d,r.Top+1),new Point(cx-d,r.Top+11)};
   g.FillPolygon(fading==p&&fadeRight==right?Brushes.Gold:Brushes.White,tri);g.DrawPolygon(Pens.Black,tri);
  }
  g.Restore(save);
 }
 Placement FadeAt(Point pt){
  if(spanMs<=0||pt.X<Gutter||compact||engine==null)return null;
  var p=picked!=null&&OnLane(picked)&&Block(picked).Contains(pt)?picked:placements.LastOrDefault(q=>OnLane(q)&&Block(q).Contains(pt));
  if(p==null)return null;
  var r=Block(p);
  if(r.Width<24||r.Height<12||pt.Y>r.Top+Math.Min(10,r.Height/2-1))return null;
  return Math.Min(Math.Abs(pt.X-TriangleX(p,false)),Math.Abs(pt.X-TriangleX(p,true)))<=6?p:null;
 }
 bool BeginFade(Point pt){
  var p=FadeAt(pt);if(p==null)return false;
  Stop();ClearMainSelection();SingleSelection();marked=null;deleteTab=null;deleteExtra=null;
  fading=p;picked=p;active=p.Item;
  fadeRight=Math.Abs(pt.X-TriangleX(p,true))<Math.Abs(pt.X-TriangleX(p,false));
  fadeOrigin=pt.X;fadeValue=fadeRight?p.FadeOut:p.FadeIn;
  strip.Capture=true;strip.Cursor=Cursors.SizeWE;strip.Invalidate();return true;
 }
 void DragFade(int x){
  var p=fading;
  int origin=p.At+(fadeRight?p.Length-fadeValue:fadeValue);
  if(p.TimingMap!=null)origin=p.TimingMap.Source(origin,!fadeRight);
  int delta=p.Local(TimeAt((int)Math.Round(Pixel(origin))+x-fadeOrigin))-(fadeRight?p.Length-fadeValue:fadeValue);
  int length=Math.Max(0,Math.Min(p.Length-(fadeRight?p.FadeIn:p.FadeOut),fadeValue+(fadeRight?-delta:delta)));
  if(x<=Pixel(p.At)+1)length=fadeRight?Math.Max(0,p.Length-p.FadeIn):0;
  if(x>=Pixel(p.End)-1)length=fadeRight?0:Math.Max(0,p.Length-p.FadeOut);
  if(length==(fadeRight?p.FadeOut:p.FadeIn))return;
  if(fadeRight)p.FadeOut=length;else p.FadeIn=length;
  range.Text=(fadeRight?"Fade out   ":"Fade in   ")+(length/1000.0).ToString("0.000")+" s";
  strip.Invalidate(Block(p));
 }
 void FinishFade(){
  var p=fading;fading=null;
  int value=fadeRight?p.FadeOut:p.FadeIn;
  if(value!=fadeValue){
   if(fadeRight)p.FadeOut=fadeValue;else p.FadeIn=fadeValue;
   Remember(fadeRight?"Fade out":"Fade in");
   if(fadeRight)p.FadeOut=value;else p.FadeIn=value;
  }
  strip.Capture=false;strip.Cursor=Cursors.Default;
  ClearPreview();FocusLayer(p,true);strip.Invalidate();
 }
}
