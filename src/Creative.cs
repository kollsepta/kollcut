using System;
using System.Linq;
using System.Drawing;
using System.Globalization;
using System.Collections.Generic;
using System.Windows.Forms;

public partial class Movie {
 internal Movie PreviewCanvas(double ratio){
  var m=(Movie)MemberwiseClone();
  m.OutputWidth=Math.Max(2,2*(int)Math.Round(CanvasW*ratio/2));
  m.OutputHeight=Math.Max(2,2*(int)Math.Round(CanvasH*ratio/2));
  return m;
 }
 public int OutputWidth,OutputHeight;
 public double OutputRate;
 internal int CanvasW{get{return OutputWidth>0?OutputWidth:Width;}}
 internal int CanvasH{get{return OutputHeight>0?OutputHeight:Height;}}
 internal bool CustomFormat{get{return CanvasW!=Width||CanvasH!=Height||OutputRate>0;}}
 internal void ValidateFormat(){
  if((OutputWidth!=0||OutputHeight!=0)&&(OutputWidth<64||OutputWidth>7680||OutputHeight<64||OutputHeight>7680||OutputWidth%2!=0||OutputHeight%2!=0)||
    OutputRate!=0&&(!(OutputRate>=1)||OutputRate>120))throw new System.IO.IOException("Unsupported canvas size or frame rate.");
 }
}
public class Pose {
 public int Time;
 public double X,Y,W,H;
}
public partial class Placement {
 internal void SlicePose(Placement old,int first,int end){
  if(first>0)FadeIn=0;
  if(end<old.Length)FadeOut=0;
  if(old.Motion.Length==0)return;
  Motion=new[]{first}.Concat(old.Motion.Select(n=>n.Time).Where(t=>t>first&&t<end)).Concat(new[]{end}).Distinct()
   .Select(t=>{var p=old.AtTime(t);return new Pose{Time=t-first,X=p.X,Y=p.Y,W=p.W,H=p.H};}).ToArray();
 }
 public Pose[] Motion=new Pose[0];
 public int Opacity=100,FadeIn,FadeOut,KeyColor=0x00ff00,Tolerance=22,Softness=8;
 public bool Key,PitchShift;
 public double Speed=1;
 internal bool Styled{get{return HasLook||Opacity!=100||Key||FadeIn>0||FadeOut>0||Motion.Length!=0;}}
 internal int PlayMs(int raw){return (int)Math.Round(raw/Speed);}
 internal int SourceMs(int time){return (int)Math.Round(time*Speed);}
 internal int Local(int at){return Math.Min(Length,Elapsed(at));}
 internal Pose AtTime(int time){
  if(Motion.Length==0)return new Pose{Time=time,X=X,Y=Y,W=W,H=H};
  var a=Motion[0];var b=Motion[Motion.Length-1];
  if(time<=a.Time)return a;if(time>=b.Time)return b;
  foreach(var n in Motion){if(n.Time>=time){b=n;break;}a=n;}
  double f=(time-a.Time)/(double)(b.Time-a.Time);
  return new Pose{Time=time,X=a.X+(b.X-a.X)*f,Y=a.Y+(b.Y-a.Y)*f,W=a.W+(b.W-a.W)*f,H=a.H+(b.H-a.H)*f};
 }
 internal void CapturePose(int time){
  if(Motion.Length>=120&&!Motion.Any(n=>n.Time==time))return;
  Motion=Motion.Where(n=>n.Time!=time).Concat(new[]{new Pose{Time=time,X=X,Y=Y,W=W,H=H}}).OrderBy(n=>n.Time).ToArray();
 }
 internal void SetPose(Pose pose){X=pose.X;Y=pose.Y;W=pose.W;H=pose.H;}
 internal void SpeedFrom(Placement old,double rate,bool pitch){
  Speed=Math.Min(4,Math.Max(.25,rate));PitchShift=pitch;
  int start=old.SourceMs(old.Offset),end=old.SourceMs(old.Offset+old.Length);
  Offset=PlayMs(start);Length=Math.Max(1,PlayMs(end)-Offset);
  Func<int,int> adjust=t=>(int)Math.Round(t*old.Speed/Speed);
  FadeIn=adjust(old.FadeIn);FadeOut=adjust(old.FadeOut);
  Motion=old.Motion.Select(k=>new Pose{Time=adjust(k.Time),X=k.X,Y=k.Y,W=k.W,H=k.H}).GroupBy(k=>k.Time).Select(g=>g.Last()).ToArray();
 }
 internal void ValidateStyle(){
  ValidateLook();
  if(Motion==null)Motion=new Pose[0];
  if(!(Speed>=.25&&Speed<=4)||Opacity<0||Opacity>100||Tolerance<1||Tolerance>100||Softness<0||Softness>100||FadeIn<0||FadeOut<0||Motion.Length>128||
   Motion.Any(k=>k==null||k.Time<0||!(k.W>0&&k.W<=10&&k.H>0&&k.H<=10&&Math.Abs(k.X)<1000&&Math.Abs(k.Y)<1000))||
   Motion.Zip(Motion.Skip(1),(a,b)=>a.Time>=b.Time).Any(x=>x))throw new System.IO.IOException("Invalid clip effect settings.");
 }
}
public partial class Engine {
 static string Number(double n){return n.ToString("0.########",CultureInfo.InvariantCulture);}
 static string Tempo(Placement p){
  if(p.Speed==1)return "";
  if(p.PitchShift)return ",asetrate="+Math.Round(48000*p.Speed)+",aresample=48000";
  double n=p.Speed;string f="";
  if(n<.5){f=",atempo=0.5";n*=2;}else if(n>2){f=",atempo=2";n/=2;}
  return f+",atempo="+Number(n);
 }
 static string Curve(Pose[] keys,Func<Pose,double> read,string time){
  // Sum clipped ramps so FFmpeg's expression parser stays shallow.
  string result=Number(read(keys[0]));
  for(int n=1;n<keys.Length;n++){
   var a=keys[n-1];var b=keys[n];double delta=read(b)-read(a);
   if(Math.Abs(delta)<.00001)continue;
   result+="+("+Number(delta)+")*clip((("+time+")-"+Sec(a.Time)+")/"+Sec(b.Time-a.Time)+",0,1)";
  }
  return result;
 }
 // Animate the cropped image inside a fixed, padded rectangle. This keeps
 // fractional movement in the resampler instead of rounding overlay x/y to
 // even pixels. 'on' counts the image's own frames before cuts are inserted.
 string MovingStill(Placement p,int local,out string x,out string y){
  int w=Video.CanvasW,h=Video.CanvasH;
  double fw=1-p.Left-p.Right,fh=1-p.Top-p.Bottom;
  Func<Pose,double> left=k=>w*(k.X+p.Left*k.W),top=k=>h*(k.Y+p.Top*k.H);
  Func<Pose,double> width=k=>w*fw*k.W,height=k=>h*fh*k.H;
  int ox=2*(int)Math.Floor(p.Motion.Min(left)/2)-4,oy=2*(int)Math.Floor(p.Motion.Min(top)/2)-4;
  int rw=Even(p.Motion.Max(k=>left(k)+width(k))-ox+6);
  int rh=Even(p.Motion.Max(k=>top(k)+height(k))-oy+6);
  x=ox.ToString();y=oy.ToString();
  // Avoid allocating an unbounded offscreen surface for very large zooms.
  if((long)rw*rh>2400000||rw>4096||rh>4096)return null;
  int iw=p.Item.Width,ih=p.Item.Height;
  int sw=Even(p.Motion.Max(width)),sh=Even(p.Motion.Max(height));
  string time="on/"+Number(Video.Fps)+"+"+Sec(local);
  string l=Curve(p.Motion,k=>left(k)-ox-2*width(k)/sw,time);
  string r=Curve(p.Motion,k=>left(k)-ox+(rw-2)*width(k)/sw,time);
  string a=Curve(p.Motion,k=>top(k)-oy-2*height(k)/sh,time);
  string b=Curve(p.Motion,k=>top(k)-oy+(rh-2)*height(k)/sh,time);
  string f="format=yuva444p,";
  if(fw<1||fh<1)f+="crop="+Math.Max(1,(int)(iw*fw))+":"+Math.Max(1,(int)(ih*fh))+":"+(int)(iw*p.Left)+":"+(int)(ih*p.Top)+":exact=1,";
  if(p.Opacity<100)f+="format=rgba,colorchannelmixer=aa="+Number(p.Opacity*.01)+",format=yuva444p,";
  return f+"scale="+sw+":"+sh+",setsar=1,pad="+rw+":"+rh+":2:2:color=black@0,"+RepeatImage(p.Length-local)+
   "perspective=sense=destination:eval=frame:x0='"+l+"':y0='"+a+"':x1='"+r+"':y1='"+a+"':x2='"+l+"':y2='"+b+"':x3='"+r+"':y3='"+b+"',";
 }
 string RepeatImage(int remaining){
  return "loop=loop=-1:size=1:start=0,settb=AVTB,setpts=round(N/("+Number(Video.Fps)+"*TB)),trim=duration="+Sec(Math.Max(1,remaining))+",";
 }
 string VisualFilter(Placement p,int from,bool still,out string x,out string y,int inputId){
  int w=Video.CanvasW,h=Video.CanvasH,local=p.Local(from);
  string f=p.Speed==1?"":"settb=AVTB,setpts=(PTS-STARTPTS)/"+Number(p.Speed)+",";
  if(p.Key)f+="format=rgba,colorkey=0x"+(p.KeyColor&0xffffff).ToString("X6")+":"+Number(p.Tolerance*.01)+":"+Number(p.Softness*.01)+",";
  x=y=null;
  string motion=p.Item.Image&&!still&&p.Motion.Length>1?MovingStill(p,local,out x,out y):null;
  if(motion==null&&p.Item.Image&&!still&&(p.Motion.Length>1||p.FadeIn>0||p.FadeOut>0))f+=RepeatImage(p.Length-local);
  if(motion!=null)f+=motion;
  else if(p.Motion.Length==0||still){
   var tmp=p.Copy();tmp.SetPose(p.AtTime(local));int ix,iy;
   f+=Geometry(tmp,w,h,false,out ix,out iy);x=ix.ToString();y=iy.ToString();
  }else{
   int iw=p.Item.Width,ih=p.Item.Height;
   double fw=1-p.Left-p.Right,fh=1-p.Top-p.Bottom;
   if(fw<1||fh<1)f+="crop="+Math.Max(1,(int)(iw*fw))+":"+Math.Max(1,(int)(ih*fh))+":"+(int)(iw*p.Left)+":"+(int)(ih*p.Top)+":exact=1,";
   string time="t+"+Sec(local);
   string width=Curve(p.Motion,k=>w*fw*k.W,time),height=Curve(p.Motion,k=>h*fh*k.H,time);
   if(p.Opacity<100)f+="format=rgba,colorchannelmixer=aa="+Number(p.Opacity*.01)+",";
   f+="format=yuva420p,scale=w='2*clip(round(("+width+")/2),1,4096)':h='2*clip(round(("+height+")/2),1,4096)':eval=frame,setsar=1,";
   string clock="t+"+Sec(local)+"-"+Sec(Math.Max(0,p.At-from));
   if(p.Holds.Length>0)foreach(var gap in p.Holds.Where(g=>g[1]>from))
    clock+="-clip(t-"+Sec(Math.Max(0,gap[0]-from))+",0,"+Sec(gap[1]-Math.Max(from,gap[0]))+")";
   x=Curve(p.Motion,k=>w*(k.X+p.Left*k.W),clock);
   y=Curve(p.Motion,k=>h*(k.Y+p.Top*k.H),clock);
  }
  f+=previewEffects&&!still&&p.Motion.Length==0?p.PreviewCorners(inputId):p.RoundFilter();
  double alpha=p.Opacity*.01;
  if(still){
   if(p.FadeIn>0)alpha*=Math.Min(1,local/(double)p.FadeIn);
   if(p.FadeOut>0)alpha*=Math.Min(1,(p.Length-local)/(double)p.FadeOut);
  }
  if(alpha<1&&(still||p.Motion.Length==0))f+="format=rgba,colorchannelmixer=aa="+Number(alpha)+",";
  f+="format=yuva420p,";
  if(!still&&(p.FadeIn>0||p.FadeOut>0)){
   f+="settb=AVTB,setpts=PTS-STARTPTS+"+Sec(local)+"/TB,";
   if(p.FadeIn>0)f+="fade=t=in:alpha=1:d="+Sec(p.FadeIn)+",";
   if(p.FadeOut>0)f+="fade=t=out:alpha=1:st="+Sec(Math.Max(0,p.Length-p.FadeOut))+":d="+Sec(Math.Min(p.Length,p.FadeOut))+",";
  }
  return f;
 }
}
