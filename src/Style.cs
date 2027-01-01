using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class Surface {
 public static EditorPalette Colors=EditorPalette.Classic;
 public static Color Base{get{return Colors.Base;}}
 public static Color Tile{get{return Colors.Tile;}}
 public static Color Edge{get{return Colors.Edge;}}
 public static Color Accent{get{return Colors.Accent;}}
 public static void Box(Graphics g,Rectangle bounds,Color fill,int radius,Color stroke){
  int w=bounds.Width-1,h=bounds.Height-1,d=radius*2,x=bounds.X,y=bounds.Y;
  if(w<=d||h<=d)return;
  var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var path=new GraphicsPath())using(var brush=new SolidBrush(fill)){
   path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();
   g.FillPath(brush,path);if(stroke!=Color.Empty)using(var pen=new Pen(stroke))g.DrawPath(pen,path);
  }
  g.SmoothingMode=old;
 }
 public static void Mark(Graphics g,int x,int y,int size){
  var logo=LogoLibrary.Mark(LogoLibrary.Current,size<=38?38:128);
  if(logo!=null)g.DrawImage(logo,x,y,size,size);
 }
}
sealed class EditorDialog:Form {
 public EditorDialog(){DoubleBuffered=true;ResizeRedraw=true;}
}
class DarkChoice:ComboBox {
 public DarkChoice(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
 }
 protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnDropDownClosed(EventArgs e){base.OnDropDownClosed(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;var p=Surface.Colors;int x=Width-12,y=Height/2;
  var muted=Color.FromArgb((p.Dim.R+p.Tile.R)/2,(p.Dim.G+p.Tile.G)/2,(p.Dim.B+p.Tile.B)/2);
  var fg=Enabled?Color.White:muted;
  g.Clear(Enabled?p.Field:p.Tile);
  TextRenderer.DrawText(g,Text,Font,new Rectangle(7,0,Math.Max(1,Width-30),Height),fg,
   TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  using(var pen=new Pen(Enabled&&Focused?p.Accent:p.Border))g.DrawRectangle(pen,0,0,Width-1,Height-1);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var pen=new Pen(Enabled?p.Dim:muted,1.4f))g.DrawLines(pen,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});
 }
}
sealed class CutOption:CheckBox {
 public CutOption(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;var p=Surface.Colors;int y=(Height-14)/2;
  g.Clear(BackColor);
  Surface.Box(g,new Rectangle(1,y,14,14),Enabled?(Checked?p.Primary:p.Field):(Checked?p.Border:p.Tile),3,Enabled?p.Accent:p.Border);
  if(Checked)using(var pen=new Pen(p.Base,2))g.DrawLines(pen,new[]{new Point(4,y+7),new Point(7,y+10),new Point(12,y+4)});
  TextRenderer.DrawText(g,Text,Font,new Rectangle(20,0,Width-20,Height),Enabled?Color.White:Color.FromArgb(142,145,151),TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,Color.White,BackColor);
 }
}
class ActionButton:Button {
 internal static void DrawTool(Graphics g,int id,int x,int y,Color color){
  var state=g.Save();
  try{
   g.TranslateTransform(x,y);g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var p=new Pen(color,1.45f)){
    p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
    Action<int[]> path=a=>{var pts=new Point[a.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=new Point(a[2*i],a[2*i+1]);g.DrawLines(p,pts);};
    switch(id){
     case 1:g.DrawRectangle(p,3,2,10,12);g.DrawLine(p,8,5,8,11);g.DrawLine(p,5,8,11,8);break;
     case 2:path(new[]{1,13,1,3,6,3,8,5,14,5,14,7});path(new[]{1,13,4,7,15,7,12,13,1,13});break;
     case 3:g.DrawEllipse(p,2,2,12,12);g.DrawLine(p,8,7,8,11);g.DrawLine(p,8,5,8,5.2f);break;
     case 4:g.DrawRectangle(p,1,3,14,10);for(int j=4;j<=12;j+=4)g.DrawLine(p,j,6,j,7);g.DrawLine(p,5,10,11,10);break;
     case 5:path(new[]{2,5,2,2,14,2,14,5});g.DrawLine(p,8,2,8,14);g.DrawLine(p,5,14,11,14);break;
     case 6:g.DrawLine(p,2,4,14,4);g.DrawLine(p,6,2,10,2);path(new[]{4,4,5,14,11,14,12,4});break;
     case 7:path(new[]{1,8,6,13,15,3});break;
     case 8:g.DrawLine(p,4,1,4,12);g.DrawLine(p,1,4,12,4);g.DrawLine(p,12,4,12,15);g.DrawLine(p,4,12,15,12);break;
     case 9:g.DrawLine(p,8,2,8,11);path(new[]{4,7,8,11,12,7});path(new[]{2,10,2,14,14,14,14,10});break;
     case 10:for(int j=0;j<3;j++)g.DrawRectangle(p,2+(j%2)*4,2+5*j,9,2);break;
     case 11:g.DrawEllipse(p,2,2,12,12);g.DrawLine(p,8,4,8,8);g.DrawLine(p,8,8,11,10);break;
     case 12:g.DrawLine(p,3,3,13,13);g.DrawLine(p,3,13,13,3);break;
     case 13:g.DrawRectangle(p,5,5,9,9);path(new[]{2,11,2,2,11,2});break;
     case 14:g.DrawEllipse(p,2,2,9,9);g.DrawLine(p,10,10,15,15);break;
     case 15:for(int j=3;j<=13;j+=5)g.DrawEllipse(p,j-1,7,2,2);break;
     case 0xe9d9:for(int i=0;i<5;i++){int h=new[]{2,5,7,4,2}[i];g.DrawLine(p,2+i*3,8-h,2+i*3,8+h);}break;
     case 0xe722:path(new[]{5,5,11,8,5,11,5,5});g.DrawRectangle(p,1,2,14,12);break;
     case 0xe7a6:case 0xe7a7:
      if(id==0xe7a6){g.TranslateTransform(16,0);g.ScaleTransform(-1,1);}
      path(new[]{6,2,2,6,6,10});g.DrawLine(p,2,6,9,6);g.DrawBezier(p,9,6,14,6,15,10,14,14);break;
     case 0xe8e5:path(new[]{7,5,7,2,14,2,14,14,7,14,7,11});path(new[]{8,5,11,8,8,11});g.DrawLine(p,1,8,11,8);break;
     case 0xe9e9:for(int i=0;i<3;i++){int b=i==1?11:5,h=3+i*5;g.DrawLine(p,2,h,b-2,h);g.DrawLine(p,b+2,h,14,h);g.DrawEllipse(p,b-2,h-2,4,4);}break;
     case 0xe74e:g.DrawRectangle(p,2,2,12,12);g.DrawRectangle(p,5,2,6,4);g.DrawRectangle(p,5,10,6,4);break;
     case 0xe768:path(new[]{4,2,14,8,4,14,4,2});break;
     case 0xe769:p.Width=3;g.DrawLine(p,5,3,5,13);g.DrawLine(p,11,3,11,13);break;
     case 0xe8c6:g.DrawEllipse(p,2,10,4,4);g.DrawEllipse(p,10,10,4,4);g.DrawLine(p,5,10,13,2);g.DrawLine(p,11,10,3,2);break;
     case 0xe74f:path(new[]{2,6,5,6,8,3,8,13,5,10,2,10,2,6});g.DrawLine(p,11,6,15,10);g.DrawLine(p,15,6,11,10);break;
     case 0xe8bd:path(new[]{2,2,14,2,14,11,8,11,4,14,4,11,2,11,2,2});break;
     default:g.DrawRectangle(p,3,2,10,12);g.DrawLine(p,5,6,11,6);g.DrawLine(p,5,9,10,9);break;
    }
   }
  }finally{g.Restore(state);}
 }
 bool hover,pressed;
 public string Glyph="";
 public bool Menu,Swatch,OnTile;
 public ActionButton(){DoubleBuffered=true;Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint,true);}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=pressed=false;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;var colors=Surface.Colors;bool active=!Swatch&&BackColor==colors.Primary;
  Color bg=OnTile?colors.Tile:Parent.BackColor;
  g.Clear(bg);
  Color fill=Menu&&!hover?bg:!Enabled?colors.Tile:active?BackColor:colors.Button;
  if(Enabled&&hover)fill=pressed?ControlPaint.Dark(fill,.1f):active?colors.PrimaryHover:colors.Hover;
  Color border=Focused&&ShowFocusCues?Surface.Accent:active||Menu||!Enabled?Color.Empty:colors.Border;
  Surface.Box(g,ClientRectangle,fill,6,border);
  if(Swatch)Surface.Box(g,new Rectangle(8,8,16,16),BackColor,3,Color.Gray);
  Color fg=Enabled?ForeColor:Color.FromArgb(135,138,144);
  var flags=TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
  int off=Glyph==""?0:21;
  if(off>0){
   int width=TextRenderer.MeasureText(g,Text,Font,Size.Empty,flags).Width;
   DrawTool(g,Glyph[0],Math.Max(2,(Width-width-off)/2),(Height-16)/2,active?fg:Enabled?(hover?colors.Accent:Color.Gainsboro):fg);

  }
  TextRenderer.DrawText(g,Text,Font,new Rectangle(off,0,Width-off,Height),fg,flags);
 }
}
class ReviewList:CheckedListBox {
 public Action Scrolled;

 public void PaintCopy(Graphics g,Rectangle bounds,int i){
  OnDrawItem(new DrawItemEventArgs(g,Font,bounds,i,i==SelectedIndex?DrawItemState.Selected:DrawItemState.None));
 }
 protected override CreateParams CreateParams{
  get{var p=base.CreateParams;p.ClassStyle&=~3;return p;}
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x201||m.Msg==0x203){
   int packed=m.LParam.ToInt32();var pt=new Point((short)packed,(short)(packed>>16));
   int i=IndexFromPoint(pt);
    if(i<0){var editor=FindForm() as Studio;if(editor!=null)editor.ClearMainSelection();}
   if(i>=0&&m.Msg==0x201){
    Focus();var r=GetItemRectangle(i);
    SelectedIndex=i;
    if(new Rectangle(r.X+4,r.Y+(r.Height-14)/2,14,14).Contains(pt))
     SetItemChecked(i,!GetItemChecked(i));
   }
   return;
  }
  base.WndProc(ref m);
  if(Scrolled!=null&&(m.Msg==0x115||m.Msg==0x20a||m.Msg==0x100||m.Msg==0x197||m.Msg==0x18e||m.Msg==0xb||m.Msg==0x186))Scrolled();
 }
 protected override void OnDrawItem(DrawItemEventArgs e){
  if(e.Index<0||e.Index>=Items.Count)return;
  var c=(Cut)Items[e.Index];var g=e.Graphics;var rect=e.Bounds;
  if(Parent!=null)rect.Width=Math.Min(rect.Width,Parent.ClientSize.Width);
  bool enabled=GetItemChecked(e.Index),selected=(e.State&DrawItemState.Selected)!=0;
  Color color=!enabled?Color.Goldenrod:c.Mute?Color.FromArgb(134,180,255):Color.FromArgb(250,142,146);
  using(var bg=new SolidBrush(selected?Surface.Colors.Review:BackColor))g.FillRectangle(bg,rect);
  int y=rect.Top+rect.Height/2;
  Surface.Box(g,new Rectangle(4,y-7,14,14),enabled?color:BackColor,3,color);
  if(enabled)using(var p=new Pen(Surface.Base,1.6f))g.DrawLines(p,new[]{new Point(7,y),new Point(10,y+3),new Point(15,y-4)});
  var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
  TextRenderer.DrawText(g,TimeSpan.FromMilliseconds(c.A).ToString(@"hh\:mm\:ss\.ff"),Font,new Rectangle(23,rect.Top,85,rect.Height),Color.Silver,flags);
  TextRenderer.DrawText(g,c.Label,Font,new Rectangle(110,rect.Top,rect.Width-169,rect.Height),enabled?Color.White:Color.Silver,flags);
  TextRenderer.DrawText(g,((c.B-c.A)/1000.0).ToString("0.00")+"s",Font,new Rectangle(rect.Width-56,rect.Top,53,rect.Height),color,flags|TextFormatFlags.Right);
 }
}
partial class Studio {
 void Polish(){

  SetupLogo();
  foreach(var pair in new[]{load,txt,check,tracksButton})((ActionButton)pair).Menu=true;
  Button[] items={load,txt,check,tracksButton,export,clip,original,play,stopButton,cutButton,muteButton,undo,analyze};
  int[] symbols={0xe8e5,0xe8a5,0xe8bd,0xe9e9,0xe74e,0xe768,0xe768,0xe768,0xe769,0xe8c6,0xe74f,0xe7a7,0xe9d9};
  for(int i=0;i<items.Length;i++)((ActionButton)items[i]).Glyph=char.ConvertFromUtf32(symbols[i]);
  foreach(var button in new[]{allEdits,editReview,analyze,clipScan,original,clip,play})((ActionButton)button).OnTile=true;
  ((ActionButton)clipScan).Glyph="\ue722";
  ((ActionButton)subtitleButton).Glyph="\ue8bd";
  clipScan.Font=new Font("Segoe UI Semibold",9);
  foreach(var b in new[]{play,analyze,export})b.Font=new Font("Segoe UI Semibold",9);
  foreach(var l in new[]{heading,review,summary,monitorLabel,source})l.BackColor=Surface.Tile;
  foreach(var l in titles)l.BackColor=Surface.Tile;
  speech.BackColor=Surface.Tile;list.BackColor=Surface.Tile;
  foreach(var n in new[]{threshold,gap,pause}){
   n.BorderStyle=BorderStyle.None;n.BackColor=Surface.Colors.Number;n.Font=new Font("Segoe UI",10);
   n.Controls[0].Paint+=delegate(object sender,PaintEventArgs e){
    var r=((Control)sender).ClientRectangle;e.Graphics.Clear(Surface.Edge);
    using(var pen=new Pen(Color.Silver,1.3f)){
     int x=r.Width/2;foreach(int i in new[]{-1,1}){
      int y=r.Height/2+5*i;e.Graphics.DrawLines(pen,new[]{new Point(x-3,y-i),new Point(x,y+i),new Point(x+3,y-i)});
     }
    }
   };
  }
  ResizeRedraw=true;
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);if(brand==null)return;
  var g=e.Graphics;int y=ClientSize.Height-layoutDepth;
  Surface.Mark(g,6,1,38);
  Surface.Box(g,new Rectangle(7,40,side-14,sourceOnly?87:48),Surface.Tile,9,Surface.Edge);
  Surface.Box(g,new Rectangle(7,sourceOnly?133:94,side-14,y-(sourceOnly?140:101)),Surface.Tile,9,Surface.Edge);
  Surface.Box(g,new Rectangle(side+9,40,ClientSize.Width-side-16,y-47),Surface.Tile,9,Surface.Edge);

 }
}

