using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

public class TitleCard {
 public string Text,Face="Segoe UI";
 public int Ink=-1,Size=96;
 public bool Bold=true;
 public string Make(){
  if(String.IsNullOrWhiteSpace(Text)||Text.Length>500||Size<16||Size>250)throw new IOException("Check the text and font size.");
  string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Titles");
  Directory.CreateDirectory(root);
  string file=Path.Combine(root,Guid.NewGuid().ToString("N")+".png");
  using(var font=new Font(Face,Size,Bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var shape=new GraphicsPath()){
   shape.AddString(Text,font.FontFamily,(int)font.Style,Size,PointF.Empty,StringFormat.GenericTypographic);
   var r=shape.GetBounds();
   if(r.Width>7200||r.Height>4096||r.IsEmpty)throw new IOException("Use shorter lines or a smaller font.");
   using(var b=new Bitmap((int)Math.Ceiling(r.Width)+24,(int)Math.Ceiling(r.Height)+24))
   using(var g=Graphics.FromImage(b))using(var brush=new SolidBrush(Color.FromArgb(Ink))){
    g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(12-r.X,12-r.Y);g.FillPath(brush,shape);
    b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
   }
  }
  return file;
 }
}
partial class Studio {
 bool speedDrag;
 Placement speedOrigin;
 Form ToolBox(string title,int h){
  Stop();var f=Popup(title);f.MinimumSize=Size.Empty;f.ClientSize=new Size(500,h);
  f.MaximizeBox=false;f.FormBorderStyle=FormBorderStyle.FixedDialog;
  var ok=new ActionButton{Text="Apply",BackColor=mint,ForeColor=ink,DialogResult=DialogResult.OK};
  var cancel=new ActionButton{Text="Cancel",DialogResult=DialogResult.Cancel};
  PutTool(f,ok,352,h-56,126,36);PutTool(f,cancel,222,h-56,118,36);
  f.CancelButton=cancel;f.AcceptButton=ok;
  return f;
 }
 T PutTool<T>(Form f,T c,int x,int y,int w,int h=29) where T:Control{
  c.SetBounds(x,y,w,h);f.Controls.Add(c);return c;
 }
 void HelpLine(Form f,string t,int y,int h=34){
  PutTool(f,new Label{Text=t,ForeColor=dim},22,y,456,h);
 }
 NumericUpDown ValueBox(Form f,string name,int y,double v,double low,double high,int digits=0){
  PutTool(f,new Label{Text=name},22,y+4,265);
  return PutTool(f,new NumericUpDown{Minimum=(decimal)low,Maximum=(decimal)high,DecimalPlaces=digits,Increment=digits==0?1:.05m,Value=(decimal)Math.Max(low,Math.Min(high,v))},304,y,174);
 }
 Button ColorPick(Form f,string label,int y,int value){
  var b=PutTool(f,new ActionButton{Text=label,Swatch=true,BackColor=Color.FromArgb(value|unchecked((int)0xff000000))},303,y,175,31);
  b.Click+=delegate{using(var dialog=new ColorDialog{FullOpen=true,Color=b.BackColor})if(dialog.ShowDialog(f)==DialogResult.OK)b.BackColor=dialog.Color;};
  return b;
 }
 bool Accept(Form f){
  var swatches=f.Controls.OfType<ActionButton>().Where(b=>b.Swatch).ToDictionary(b=>b,b=>b.BackColor);
  Theme(f);foreach(var kv in swatches){kv.Key.BackColor=kv.Value;kv.Key.ForeColor=Color.White;}
  return f.ShowDialog(this)==DialogResult.OK;
 }
 void TextDialog(Placement p){
  if(engine==null||busy||movie==null)return;
  var s=p==null?new TitleCard():p.Item.Title;
  using(var f=ToolBox("Text overlay",373)){
   var text=PutTool(f,new TextBox{Multiline=true,MaxLength=500,AcceptsReturn=true,Text=s.Text??"",ScrollBars=ScrollBars.Vertical},22,20,456,111);
   var face=PutTool(f,new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList},22,149,265);
   face.Items.AddRange(FontFamily.Families.Select(z=>z.Name).ToArray());face.SelectedItem=s.Face;
   ColorPick(f,"Text color",147,s.Ink);
   var size=ValueBox(f,"Font size (pixels)",192,s.Size,16,250);
   var bold=PutTool(f,new CutOption{Checked=s.Bold,Text="Bold"},22,231,230);
   HelpLine(f,"Drag the text in the preview. Trim its edges on the timeline.",269);
   if(!Accept(f)||String.IsNullOrWhiteSpace(text.Text))return;
   var spec=new TitleCard{Text=text.Text,Face=face.Text,Size=(int)size.Value,Bold=bold.Checked,Ink=f.Controls.OfType<ActionButton>().First(b=>b.Swatch).BackColor.ToArgb()};
   try{
    string name=spec.Text.Split('\n')[0].Trim();
    var item=new Asset(spec.Make(),null,true){Title=spec,Name=name.Length>32?name.Substring(0,32)+"…":name};
    if(p==null){Register(item);return;}
    Remember("Edit text");var old=p.Item;int index=assets.IndexOf(old);
    if(placements.Count(q=>q.Item==old)==1)assets[index]=item;else assets.Insert(index+1,item);
    p.Item=item;p.H=p.W*item.Height*movie.CanvasW/(double)item.Width/movie.CanvasH;p.Clamp();
    ClearPreview();FocusLayer(p);
   }catch(Exception ex){Error(ex);}
  }
 }
 void ChangeSpeed(Placement p,double n,bool pitch){
  if(!placements.Contains(p)||p.Item.Image)return;
  Stop();Remember("Clip speed");p.SpeedFrom(p.Copy(),n,pitch);p.Reflow(skipTimes);
  ClearPreview();FocusLayer(p);UpdateSummary();Arrange();audioRows.Invalidate();
 }
 void RateDialog(Placement p){
  using(var f=ToolBox("Clip speed",248)){
   var speed=ValueBox(f,"Playback speed (%)",22,p.Speed*100,25,400,2);
   var pitch=PutTool(f,new CutOption{Text="Preserve voice pitch",Checked=!p.PitchShift},22,66,325);
   HelpLine(f,"100% is normal. Ctrl-drag a video edge to stretch it. Other events stay in place.",115,60);
   if(Accept(f))ChangeSpeed(p,(double)speed.Value/100,!pitch.Checked);
  }
 }
 public class CanvasTemplate{
  public string Name;public int Width,Height;public double Rate;
  public override string ToString(){return Name;}
 }
 void ApplyCanvas(int w,int h,double rate){
  Stop();Remember("Project format");
  ResizeCanvas(w,h,rate);
  ClearPreview();ShowStill(CurrentTime());screen.Invalidate();status.Text="Project   "+movie.CanvasW+" × "+movie.CanvasH+"   ·   "+(rate==0?movie.Fps:rate).ToString("0.###")+" fps";
 }
 void ResizeCanvas(int w,int h,double rate){
  int oldW=movie.CanvasW,oldH=movie.CanvasH;
  movie.OutputWidth=w;movie.OutputHeight=h;movie.OutputRate=rate;
  double ratio=movie.CanvasH*(double)oldW/(movie.CanvasW*(double)oldH);
  foreach(var p in placements.Concat(new[]{engine.BaseFrame}).Where(p=>p!=null)){
   if(Math.Abs(ratio-1)<.000001)continue;
   Action<Pose> adjust=k=>{
    if(k.H<=0||k.W<=0)return;
    double before=k.W/k.H,after=before*ratio;
    double fit=Math.Min(10,Math.Max(k.W,k.H));
    double width=fit*Math.Min(1,after),height=fit*Math.Min(1,1/after);
    k.X+=(k.W-width)/2;k.Y+=(k.H-height)/2;k.W=width;k.H=height;
   };
   var basis=new Pose{X=p.X,Y=p.Y,W=p.W,H=p.H};adjust(basis);p.SetPose(basis);
   p.Motion=p.Motion.Select(n=>{var k=new Pose{Time=n.Time,X=n.X,Y=n.Y,W=n.W,H=n.H};adjust(k);return k;}).ToArray();
  }
 }
 static readonly int[] previewEdges={448,640,800,960,1280,1920};
 static readonly int[] previewRates={0,10,12,15,20,24,25,30,50,60};
 int PreviewEdge{get{return previewEdges.Contains(prefs.PreviewEdge)?prefs.PreviewEdge:800;}}
 int PreviewLimit{get{return previewRates.Contains(prefs.PreviewLimit)?prefs.PreviewLimit:0;}}
 CanvasTemplate nextCanvas;
 Button projectSettings;
 void FormatDialog(){
  if(busy||sourceOnly||inBundle)return;
  var media=engine==null?null:movie;
  using(var f=ToolBox("Project settings",582)){
   var pending=media==null?nextCanvas:null;
   int w=media!=null?media.CanvasW:pending!=null?pending.Width:0;
   int h=media!=null?media.CanvasH:pending!=null?pending.Height:0;
   double rate=media!=null?media.OutputRate:pending!=null?pending.Rate:0;
   string file=Path.Combine(Path.GetDirectoryName(prefFile),"Canvas150.json");
   var presets=new List<CanvasTemplate>{new CanvasTemplate{Name="Match source resolution"}};
   foreach(int[] wh in new[]{new[]{1280,720},new[]{1920,1080},new[]{2560,1440},new[]{3840,2160},new[]{720,1280},new[]{1080,1920},new[]{1440,2560},new[]{2160,3840},new[]{1080,1080},new[]{1080,1350}}){
    string shape=wh[0]==wh[1]?"Square  1:1":wh[0]>wh[1]?"Horizontal  16:9":wh[1]==1350?"Portrait  4:5":"Vertical  9:16";
    presets.Add(new CanvasTemplate{Name=shape+"     ·     "+wh[0]+" × "+wh[1],Width=wh[0],Height=wh[1]});
   }
   int builtins=presets.Count;
   if(File.Exists(file))try{
    var saved=json.Deserialize<CanvasTemplate[]>(File.ReadAllText(file));
    foreach(var t in saved)if(t!=null&&!String.IsNullOrWhiteSpace(t.Name)&&t.Width>=64&&t.Width<=7680&&t.Height>=64&&t.Height<=7680&&t.Rate>=0&&t.Rate<=120)presets.Add(t);
   }catch(Exception){status.Text="Could not read saved templates.";}
   int custom=presets.Count;
   presets.Add(new CanvasTemplate{Name="Custom resolution"});
   Action<string,int,int,int> label=(text,x,y,size)=>PutTool(f,new Label{Text=text,ForeColor=dim},x,y,size,20);
   Func<string,int,int,int,DarkChoice> choice=(id,x,y,size)=>PutTool(f,new DarkChoice{Name=id,AccessibleName=id,DropDownStyle=ComboBoxStyle.DropDownList,MaxDropDownItems=12,IntegralHeight=false,DropDownHeight=282},x,y,size);
   PutTool(f,new Label{Text="Project and export",Font=new Font("Segoe UI",12,FontStyle.Bold),ForeColor=mint},22,14,450);
   HelpLine(f,media==null?"Applies to the next video you import.":"Source    "+media.Width+" × "+media.Height+"    ·    "+media.Fps.ToString("0.###")+" fps",46,21);
   label("Resolution and orientation",22,80,265);label("Frame rate (fps)",320,80,158);
   var pick=choice("Resolution",22,101,284);pick.Items.AddRange(presets.ToArray());
   var fps=choice("Frame rate",320,101,158);
   double[] rates={0,23.976,24,25,29.97,30,48,50,59.94,60,120};
   foreach(double r in rates)fps.Items.Add(r==0?"Match source":r.ToString("0.###"));
   fps.Items.Add("Custom");
   label("Width (px)",22,144,105);label("Height (px)",180,144,126);
   Func<string,int,int,NumericUpDown> number=(id,x,size)=>PutTool(f,new NumericUpDown{AccessibleName=id,Name=id,Minimum=64,Maximum=7680,Increment=2},x,166,size);
   var width=number("Width",22,118);var height=number("Height",180,126);
   var swap=PutTool(f,new ActionButton{Text="↔",AccessibleName="Swap width and height"},144,163,32,28);
   label("Custom fps",320,144,158);
   var exact=number("Custom fps",320,158);exact.Minimum=1;exact.Maximum=120;exact.DecimalPlaces=3;exact.Increment=1;
   fps.SelectedIndexChanged+=delegate{exact.Enabled=fps.SelectedIndex==rates.Length;if(!exact.Enabled&&fps.SelectedIndex>=0)exact.Value=(decimal)Math.Max(1,rates[fps.SelectedIndex]==0?(media==null?30:Math.Min(120,media.Fps)):rates[fps.SelectedIndex]);};
   Action<double> setRate=r=>{int i=Array.IndexOf(rates,r);fps.SelectedIndex=i<0?rates.Length:i;if(i<0)exact.Value=(decimal)Math.Max(1,Math.Min(120,r));};
   bool updating=false;
   Action<int,int> sizeFields=(x,y)=>{updating=true;width.Value=Math.Min(7680,Math.Max(64,x));height.Value=Math.Min(7680,Math.Max(64,y));updating=false;};
   Func<int,int,int> presetIndex=(x,y)=>{int i=presets.FindIndex(t=>t.Width==x&&t.Height==y);return i<0?custom:i;};
   pick.SelectedIndexChanged+=delegate{
    int i=pick.SelectedIndex;if(i<0)return;
    var t=presets[i];
    if(i==0)sizeFields(media==null?1920:media.Width,media==null?1080:media.Height);
    else if(i!=custom)sizeFields(t.Width,t.Height);
    if(i>=builtins&&i!=custom)setRate(t.Rate);
   };
   width.ValueChanged+=delegate{if(!updating)pick.SelectedIndex=custom;};
   height.ValueChanged+=delegate{if(!updating)pick.SelectedIndex=custom;};
   swap.Click+=delegate{int a=(int)width.Value,b=(int)height.Value;sizeFields(b,a);pick.SelectedIndex=presetIndex(b,a);};
   if(w>0)sizeFields(w,h);
   pick.SelectedIndex=w==0||media!=null&&w==media.Width&&h==media.Height?0:presetIndex(w,h);
   setRate(rate);
   HelpLine(f,"Clips keep their proportions. Right-click the preview and choose Fill project to crop to the frame.",204,38);
   label("Save as a reusable template (optional)",22,249,450);
   var name=PutTool(f,new TextBox{MaxLength=64,AccessibleName="Template name"},22,271,456);
   PutTool(f,new Label{Text="Playback on this computer",ForeColor=mint,Font=new Font("Segoe UI",12,FontStyle.Bold)},22,316,450);
   HelpLine(f,"Lower either setting for smoother editing. Export quality stays the same.",349,36);
   label("Preview quality",22,390,233);label("Preview frame rate",273,390,205);
   var quality=choice("Preview quality",22,412,237);var speed=choice("Preview fps",273,412,205);
   quality.Items.AddRange(new[]{"Draft   ·   448 px","Low   ·   640 px","Balanced   ·   800 px","Medium   ·   960 px","High   ·   1280 px","Full HD   ·   1920 px"});
   quality.SelectedIndex=Array.IndexOf(previewEdges,PreviewEdge);
   foreach(int n in previewRates)speed.Items.Add(n==0?"Auto":"Up to "+n+" fps");
   speed.SelectedIndex=Array.IndexOf(previewRates,PreviewLimit);
   HelpLine(f,"Quality limits the longest side. Auto uses up to 20 fps for ordinary clips and up to 60 fps for keyframe motion.",453,39);
   var error=PutTool(f,new Label{ForeColor=Color.Gold},22,493,458,30);
   f.FormClosing+=delegate(object o,FormClosingEventArgs e){
    if(f.DialogResult!=DialogResult.OK)return;
    if((pick.SelectedIndex!=0||name.Text.Trim()!="")&&(width.Value%2!=0||height.Value%2!=0)){error.Text="Width and height must both be even numbers.";e.Cancel=true;}
    else if(pick.SelectedIndex==0&&media==null&&name.Text.Trim()!=""){error.Text="Choose a resolution before saving a template.";e.Cancel=true;}
   };
   if(!Accept(f))return;
   w=pick.SelectedIndex==0?0:(int)width.Value;h=pick.SelectedIndex==0?0:(int)height.Value;
   rate=fps.SelectedIndex==rates.Length?(double)exact.Value:rates[fps.SelectedIndex];
   int edge=previewEdges[quality.SelectedIndex],limit=previewRates[speed.SelectedIndex];
   bool changed=PreviewEdge!=edge||PreviewLimit!=limit;
   prefs.PreviewEdge=edge;prefs.PreviewLimit=limit;
   if(media==null){
    nextCanvas=new CanvasTemplate{Width=w,Height=h,Rate=rate};
    status.Text="Project settings ready for the next video.";
   }else if(media.CanvasW!=(w==0?media.Width:w)||media.CanvasH!=(h==0?media.Height:h)||rate!=media.OutputRate)ApplyCanvas(w,h,rate);
   else if(changed){ShowStill(CurrentTime());status.Text="Preview settings updated.";}
   try{
    if(changed){Directory.CreateDirectory(Path.GetDirectoryName(prefFile));WriteData(prefFile,json.Serialize(prefs));}
    if(name.Text.Trim()!=""){
     var t=new CanvasTemplate{Name=name.Text.Trim(),Width=(int)width.Value,Height=(int)height.Value,Rate=rate};
     Directory.CreateDirectory(Path.GetDirectoryName(file));WriteData(file,json.Serialize(presets.Skip(builtins).Take(custom-builtins).Where(z=>z.Name!=t.Name).Concat(new[]{t}).ToArray()));
    }
   }catch(Exception ex){MessageBox.Show(this,"Project settings applied. Could not save preferences or templates. "+ex.Message,EditorName);}
  }
 }
}
