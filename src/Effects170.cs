using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Globalization;

// All rectangles are relative to the uncropped source. Time is in source ms.
public sealed class Region170 {
 public double X=.25,Y=.25,W=.5,H=.5;
 public int Start,End,Strength=45;
 public bool Pixel;
 public Region170 Copy(){return (Region170)MemberwiseClone();}
 public override string ToString(){return (Pixel?"Pixelate":"Blur")+"    "+(Start*.001).ToString("0.##")+" – "+(End*.001).ToString("0.##")+" s";}
}
public partial class Placement {
 public Region170[] Regions=new Region170[0];
 public int Brightness,Contrast,Saturation,Temperature,Gamma,Hue,Radius;
 internal bool HasLook{get{return Regions.Length!=0||Brightness!=0||Contrast!=0||Saturation!=0||Temperature!=0||Gamma!=0||Hue!=0||Radius!=0;}}
 internal void ValidateLook(){
  if(Regions==null)Regions=new Region170[0];
  if(new[]{Brightness,Contrast,Saturation,Temperature,Gamma}.Any(n=>n < -100||n>100)||Hue < -180||Hue>180||Radius<0||Radius>50||
   Regions.Length>32||Regions.Any(r=>r==null||r.Start<0||r.End<=r.Start||r.Strength<1||r.Strength>100||
   !(r.X>=0&&r.Y>=0&&r.W>0&&r.H>0&&r.X+r.W<=1.000001&&r.Y+r.H<=1.000001)))throw new IOException("Invalid visual effects.");
 }
 internal void SetLook(Placement p){
  Brightness=p.Brightness;Contrast=p.Contrast;Saturation=p.Saturation;Temperature=p.Temperature;Gamma=p.Gamma;Hue=p.Hue;Radius=p.Radius;
  Regions=p.Regions.Select(r=>r.Copy()).ToArray();
 }
 static string Dec(double n){return n.ToString("0.######",CultureInfo.InvariantCulture);}
 internal string LookFilter(int start,int id,bool still){
  if(!HasLook)return "";
  ValidateLook();
  var f=new StringBuilder();
  if(Brightness!=0||Contrast!=0||Saturation!=0||Gamma!=0)
   f.Append("eq=brightness="+Dec(Brightness*.005)+":contrast="+Dec(1+Contrast*.01)+":saturation="+Dec(1+Saturation*.01)+":gamma="+Dec(Math.Pow(2,Gamma*.01))+",");
  if(Hue!=0)f.Append("hue=h="+Hue+",");
  if(Temperature!=0)f.Append("colorbalance=rm="+Dec(Temperature*.005)+":bm="+Dec(-Temperature*.005)+",");
  int index=0;
  foreach(var r in Regions){
   if(!Item.Image&&(start>=r.End||still&&start<r.Start))continue;
   int w=Item.Width,h=Item.Height;
   int x=Math.Max(0,Math.Min(w-2,(int)(w*r.X)/2*2)),y=Math.Max(0,Math.Min(h-2,(int)(h*r.Y)/2*2));
   int cw=Math.Min(w-x,Math.Max(2,2*(int)Math.Ceiling((w*(r.X+r.W)-x)/2)));
   int ch=Math.Min(h-y,Math.Max(2,2*(int)Math.Ceiling((h*(r.Y+r.H)-y)/2)));
   int amount=Math.Max(2,Math.Min(Math.Min(cw,ch),2+(int)(r.Strength*Math.Min(w,h)/1200.0)));
   string label="region"+id+"_"+(index++);
   string effect=r.Pixel?"pixelize=w="+Math.Min(1024,amount)+":h="+Math.Min(1024,amount):"gblur=sigma="+Dec(Math.Min(128,amount*.65))+":steps=2";
   string enable=still||Item.Image?"":":enable='gte(t,"+Dec((r.Start-start)*.001)+")*lt(t,"+Dec((r.End-start)*.001)+")'";
   f.Append("split["+label+"base]["+label+"crop];["+label+"crop]crop="+cw+":"+ch+":"+x+":"+y+":exact=1,"+effect+"["+label+"fx];["+label+"base]["+label+"fx]overlay="+x+":"+y+":format=auto"+enable+",");
  }
  return f.ToString();
 }
 // A fixed-size layer needs just one rounded mask. Repeat its last frame
 // while multiplying each frame's own alpha (keys and transparent media).
 internal string PreviewCorners(int id){
  if(Radius==0)return "";
  string k="corner"+id;
  return "format=yuva420p,split=3["+k+"video]["+k+"alpha]["+k+"shape];"+
   "["+k+"shape]trim=end_frame=1,format=yuv420p,"+RoundFilter()+"alphaextract["+k+"mask];"+
   "["+k+"alpha]alphaextract["+k+"a];["+k+"a]["+k+"mask]blend=all_mode=multiply:repeatlast=1["+k+"out];"+
   "["+k+"video]["+k+"out]alphamerge,";
 }
 internal string RoundFilter(){
  if(Radius==0)return "";
  // Preserve source transparency including keyed footage. Radius is a percentage of the short edge.
  string d="min(W,H)*"+Dec(Radius*.01);
  return "format=yuva420p,geq=lum='p(X,Y)':a='st(0,"+d+");st(1,max(0,ld(0)-min(X+0.5,W-X-0.5)));st(2,max(0,ld(0)-min(Y+0.5,H-Y-0.5)));alpha(X,Y)*clip(ld(0)+0.5-hypot(ld(1),ld(2)),0,1)',";
 }
}

// A value slider, distinct from the scroll rails. Click anywhere or use arrow keys.
sealed class EffectSlider:Rail {
 public EffectSlider():base(false){TabStop=true;Cursor=Cursors.Hand;SetStyle(ControlStyles.Selectable,true);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Surface.Tile);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  int cy=Height/2,x=8+(int)Math.Round((Width-16)*Value/(double)Math.Max(1,Maximum));
  using(var track=new Pen(Surface.Colors.Border,4))g.DrawLine(track,8,cy,Width-8,cy);
  if(!Enabled)return;
  using(var accent=new Pen(Surface.Accent,4))g.DrawLine(accent,8,cy,x,cy);
  using(var b=new SolidBrush(Focused?Color.White:Surface.Accent))g.FillEllipse(b,x-6,cy-6,12,12);
 }
 void Seek(int x){Value=(int)Math.Round(Math.Min(1,Math.Max(0,(x-8)/(double)Math.Max(1,Width-16)))*Maximum);}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Capture=true;Seek(e.X);}}
 protected override void OnMouseMove(MouseEventArgs e){if(Capture&&e.Button==MouseButtons.Left)Seek(e.X);}
 protected override void OnMouseUp(MouseEventArgs e){Capture=false;}
 protected override bool ProcessCmdKey(ref Message m,Keys key){
  if(key==Keys.Left||key==Keys.Right){Value+=key==Keys.Left?-SmallChange:SmallChange;return true;}
  return base.ProcessCmdKey(ref m,key);
 }
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
}
partial class Studio {
 void LookDialog(Placement target,bool regions){
  Stop();
  var draft=target.Copy();draft.SetLook(target);
  var list=draft.Regions.ToList();
  bool image=target.Item.Image;
  int duration=image?Math.Max(1,target.Length):target.Item.Media.Duration;
  int first=image?0:Math.Min(duration-1,target.MediaAt(0));
  int last=image?duration:Math.Min(duration,target.MediaAt(target.Length,false));
  int position=image?0:Math.Min(last-1,target.MediaAt(target.Local(CurrentTime())));
  int begin=position,finish=Math.Min(last,begin+3000);
  if(target==engine.BaseFrame&&selection!=null&&selection.Label=="Range"){begin=selection.A;finish=selection.B;}
  if(marked==target&&markB>markA){begin=target.MediaAt(target.Local(markA));finish=target.MediaAt(target.Local(markB),false);}
  using(var f=Popup("Visual effects   /   "+target.Item.Name))
  using(var timer=new Timer{Interval=120}){
   f.MinimumSize=Size.Empty;f.ClientSize=new Size(930,562);f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=false;
   var view=PutTool(f,new WavePanel{BackColor=Color.Black},18,60,546,350);
   var seek=PutTool(f,new EffectSlider(){Maximum=duration-1,Value=position,SmallChange=100,Visible=!image},18,418,546,19);
   var clockLabel=PutTool(f,new Label{ForeColor=mint},18,20,545,29);
   var note=PutTool(f,new Label{ForeColor=dim},18,449,546,78);
   var colors=PutTool(f,new ActionButton{Text="Color and corners"},584,16,159,34);
   var areas=PutTool(f,new ActionButton{Text="Blur and pixelate"},749,16,163,34);
   var colorPane=PutTool(f,new Panel(),584,63,328,425);
   var regionPane=PutTool(f,new Panel(),584,63,328,425);
   colorPane.BackColor=regionPane.BackColor=Surface.Tile;
   var apply=PutTool(f,new ActionButton{Text="Apply",BackColor=mint,ForeColor=ink,DialogResult=DialogResult.OK},776,506,136,37);
   var cancel=PutTool(f,new ActionButton{Text="Cancel",DialogResult=DialogResult.Cancel},643,506,122,37);
   f.CancelButton=cancel;
   Bitmap bitmap=null;bool closed=false,loading=false,sync=false;
   int version=0;Region170 selected=null;
   Func<Rectangle> frame=()=>{
    double scale=Math.Min(view.Width/(double)target.Item.Width,view.Height/(double)target.Item.Height);
    int w=Math.Max(1,(int)(target.Item.Width*scale)),h=Math.Max(1,(int)(target.Item.Height*scale));
    return new Rectangle((view.Width-w)/2,(view.Height-h)/2,w,h);
   };
   Func<Region170,Rectangle> rect=r=>{
    var a=frame();
    return new Rectangle(a.Left+(int)(r.X*a.Width),a.Top+(int)(r.Y*a.Height),(int)(r.W*a.Width),(int)(r.H*a.Height));
   };
   Action refresh=()=>{
    if(closed)return;
    version++;timer.Stop();timer.Start();view.Invalidate();
    clockLabel.Text=image?"Source image":"Source time    "+Clock(seek.Value)+"    /    "+Clock(duration);
    note.Text=regions?"Drag to draw. Drag inside the box to move it or use its lower right corner to resize. Check coverage through the full range.":"Source preview   ·   Drag the controls to adjust the picture. The project keeps its original footage.";
   };
   timer.Tick+=async delegate{
    if(loading||closed)return;
    timer.Stop();int id=version,ms=seek.Value;loading=true;
    draft.Regions=list.ToArray();var snapshot=draft.Copy();snapshot.SetLook(draft);
    try{
     var next=await Task.Run(()=>ReadStill(snapshot.Item,ms,800,snapshot,0));
     if(closed||version!=id){if(next!=null)next.Dispose();return;}
     if(bitmap!=null)bitmap.Dispose();bitmap=next;
     if(next==null)note.Text="Preview unavailable at this frame. Try another time.";
     view.Invalidate();
    }catch(Exception e){if(!closed)note.Text=e.Message;}finally{loading=false;}
   };
   seek.ValueChanged+=delegate{refresh();};
   view.Paint+=(o,e)=>{
    var a=frame();if(bitmap!=null)e.Graphics.DrawImage(bitmap,a);
    if(!regions||selected==null)return;
    var box=rect(selected);
    using(var pen=new Pen(image||seek.Value>=selected.Start&&seek.Value<selected.End?mint:Color.Gray,2))e.Graphics.DrawRectangle(pen,box);
    e.Graphics.FillRectangle(Brushes.White,box.Right-5,box.Bottom-5,10,10);
   };
   var resets=new List<Action>();
   int row=0;
   Action<string,int,int,int,Action<int>> slider=(name,value,min,max,set)=>{
    int y=row++*53;
    var label=new Label{Left=0,Top=y,Width=320,Height=21};
    var bar=new EffectSlider(){Left=0,Top=y+20,Width=323,Height=23,Maximum=max-min,Value=value-min,AccessibleName=name};
    colorPane.Controls.AddRange(new Control[]{label,bar});
    Action update=()=>{int n=bar.Value+min;label.Text=name+"     "+n+(name=="Hue"?"°":"%");set(n);refresh();};
    bar.ValueChanged+=delegate{update();};update();resets.Add(()=>bar.Value=-min);
   };
   slider("Brightness",draft.Brightness,-100,100,v=>draft.Brightness=v);
   slider("Contrast",draft.Contrast,-100,100,v=>draft.Contrast=v);
   slider("Saturation",draft.Saturation,-100,100,v=>draft.Saturation=v);
   slider("Temperature",draft.Temperature,-100,100,v=>draft.Temperature=v);
   slider("Gamma",draft.Gamma,-100,100,v=>draft.Gamma=v);
   slider("Hue",draft.Hue,-180,180,v=>draft.Hue=v);
   slider("Corner radius",draft.Radius,0,50,v=>draft.Radius=v);
   var reset=new ActionButton{Text="Reset color and corners",Top=377,Width=324,Height=34};
   colorPane.Controls.Add(reset);reset.Click+=delegate{foreach(var action in resets)action();};
   var picker=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList,Width=324,Top=3};
   var add=new ActionButton{Text="+  Add region",Top=45,Width=156,Height=33};
   var remove=new ActionButton{Text="Remove",Left=164,Top=45,Width=160,Height=33};
   var kind=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList,Top=103,Width=324};
   kind.Items.AddRange(new[]{"Blur","Pixelate"});
   var amount=new EffectSlider(){Top=174,Width=324,Height=24,Maximum=99};
   var strength=new Label{Top=149,Width=324};
   var rangeLabel=new Label{Top=224,Width=324,Text=image?"Applies for the whole image":"Start (seconds)                   End (seconds)"};
   Func<int,NumericUpDown> seconds=x=>new NumericUpDown{Left=x,Top=252,Width=156,DecimalPlaces=3,Increment=.1m,Maximum=duration/1000m,Visible=!image};
   var start=seconds(0);var end=seconds(168);
   var jump=new ActionButton{Text="Go to start",Top=295,Width=324,Height=32,Visible=!image};
   regionPane.Controls.AddRange(new Control[]{picker,add,remove,kind,amount,strength,rangeLabel,start,end,jump});
   Action show=()=>{
    sync=true;
    foreach(var c in new Control[]{kind,amount,start,end,jump,remove})c.Enabled=selected!=null;
    if(selected!=null){
     kind.SelectedIndex=selected.Pixel?1:0;amount.Value=selected.Strength-1;
     start.Value=Math.Min(start.Maximum,selected.Start/1000m);end.Value=Math.Min(end.Maximum,selected.End/1000m);
     if(!image&&(seek.Value<selected.Start||seek.Value>=selected.End))seek.Value=selected.Start;
    }
    strength.Text=selected==null?"Add a region to begin.":"Strength    "+selected.Strength+"%";
    sync=false;refresh();
   };
   Action rebuild=()=>{
    sync=true;picker.Items.Clear();picker.Items.AddRange(list.ToArray());picker.SelectedItem=selected;add.Enabled=list.Count<32;sync=false;show();
   };
   Action create=()=>{
    if(list.Count>=32)return;
    int a=image?0:Math.Max(0,Math.Min(duration-1,seek.Value));
    selected=new Region170{Start=a,End=image?duration:Math.Min(duration,Math.Max(a+1,a==begin?finish:Math.Min(last,a+3000)))};
    list.Add(selected);rebuild();
   };
   picker.SelectedIndexChanged+=delegate{if(!sync){selected=picker.SelectedItem as Region170;show();}};
   add.Click+=delegate{create();};remove.Click+=delegate{list.Remove(selected);selected=list.LastOrDefault();rebuild();};
   jump.Click+=delegate{if(selected!=null)seek.Value=selected.Start;};
   amount.ValueChanged+=delegate{if(!sync&&selected!=null){selected.Strength=amount.Value+1;strength.Text="Strength    "+selected.Strength+"%";refresh();}};
   EventHandler revise=delegate{
    if(sync||selected==null)return;
    selected.Pixel=kind.SelectedIndex==1;
    selected.Start=Math.Min(duration-1,(int)(start.Value*1000));selected.End=Math.Max(selected.Start+1,(int)(end.Value*1000));rebuild();
   };
   kind.SelectedIndexChanged+=revise;start.ValueChanged+=revise;end.ValueChanged+=revise;
   int drag=0;Point down=Point.Empty;Region170 old=null;
   view.MouseDown+=(o,e)=>{
    if(!regions||e.Button!=MouseButtons.Left||!frame().Contains(e.Location))return;
    if(selected==null)create();
    var box=rect(selected);down=e.Location;old=selected.Copy();view.Capture=true;
    drag=Math.Abs(box.Right-e.X)<10&&Math.Abs(box.Bottom-e.Y)<10?3:box.Contains(e.Location)?2:1;
   };
   view.MouseMove+=(o,e)=>{
    if(drag==0||!view.Capture)return;
    var a=frame();double dx=(e.X-down.X)/(double)a.Width,dy=(e.Y-down.Y)/(double)a.Height;
    if(drag==2){
     selected.X=Math.Max(0,Math.Min(1-old.W,old.X+dx));selected.Y=Math.Max(0,Math.Min(1-old.H,old.Y+dy));
    }else{
     double x=drag==3?old.X:(down.X-a.X)/(double)a.Width,y=drag==3?old.Y:(down.Y-a.Y)/(double)a.Height;
     double u=Math.Max(0,Math.Min(1,(e.X-a.X)/(double)a.Width)),v=Math.Max(0,Math.Min(1,(e.Y-a.Y)/(double)a.Height));
     selected.X=Math.Min(.98,Math.Min(x,u));selected.Y=Math.Min(.98,Math.Min(y,v));
     selected.W=Math.Max(.02,Math.Abs(x-u));selected.H=Math.Max(.02,Math.Abs(y-v));
    }
    refresh();
   };
   view.MouseUp+=delegate{drag=0;view.Capture=false;};
   view.MouseCaptureChanged+=delegate{if(!view.Capture)drag=0;};
   Action<bool> page=on=>{
    regions=regionPane.Visible=on;colorPane.Visible=!on;
    areas.BackColor=on?mint:panel;areas.ForeColor=on?ink:Color.White;
    colors.BackColor=on?panel:mint;colors.ForeColor=on?Color.White:ink;
    view.Cursor=on?Cursors.Cross:Cursors.Default;refresh();
   };
   colors.Click+=delegate{page(false);};areas.Click+=delegate{page(true);};
   Theme(f);
   if(regions&&list.Count==0){seek.Value=begin;create();}
   else{selected=list.FirstOrDefault(r=>r.Start<=position&&r.End>position)??list.FirstOrDefault();rebuild();}
   page(regions);
   bool ok=f.ShowDialog(this)==DialogResult.OK;closed=true;timer.Stop();if(bitmap!=null)bitmap.Dispose();
   if(!ok)return;
   draft.Regions=list.ToArray();draft.ValidateLook();Remember("Visual effects");target.SetLook(draft);UpdateEffect();
  }
 }
}
