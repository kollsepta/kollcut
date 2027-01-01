using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Globalization;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

public class Asset {
 public TitleCard Title;
 internal Studio.Session Bundle;
 public string File,Name;
 public Movie Media;
 public int Width,Height;
 public bool Image;
 public HashSet<int> Mutes=new HashSet<int>(),Resumed=new HashSet<int>();
 public bool CanAnalyze{get{return !Image&&(Media==null||Media.Roles.Length>0);}}
 public bool Visual{get{return Image||Media!=null;}}
 internal Asset AtResolution(int w,int h){
  var copy=(Asset)MemberwiseClone();copy.Width=w;copy.Height=h;return copy;
 }
 public Asset(string file,Movie media,bool image){
  File=file;Media=media;Image=image;
  string stem=Path.GetFileNameWithoutExtension(file).Trim();
  Name=Regex.Split(stem,@"[\s_]+").FirstOrDefault(t=>t.Length>0)??"Source";
  if(media!=null){Width=media.Width;Height=media.Height;}
  if(image)using(var bmp=System.Drawing.Image.FromFile(file)){Width=bmp.Width;Height=bmp.Height;}
 }
}
public partial class Placement {
 [System.Web.Script.Serialization.ScriptIgnore] public Asset Item;
 public int LaneIndex,AudioLane,DockedTrack;
 internal int DockedStream{
  get{
   if(HasStream(DockedTrack))return DockedTrack;
   if(Item.Media!=null)for(int i=0;i<Item.Media.Roles.Length;i++)if(HasStream(i))return i;
   return -1;
  }
 }
 // The surviving media keeps this event's edit map, including trims made after removal.
 public bool VideoRemoved;
 public int[] RestoreEnabled=new int[0];
 internal bool AudioPresent{get{return Item.Media!=null&&Item.Media.Tracks.Any(HasStream);}}
 internal void RemoveAudio(int[] streams){
  var enabled=Tracks.ToArray();
  RestoreEnabled=(RestoreEnabled??new int[0]).Union(enabled.Intersect(streams)).ToArray();
  RemovedAudio=RemovedAudio.Union(streams).ToArray();
  SetEnabled(enabled.Except(streams));
 }
 internal void SetEnabled(IEnumerable<int> tracks){
  var ids=tracks.Where(HasStream).Distinct().ToArray();
  Sound=ids.DefaultIfEmpty(-1).First();Extra=ids.Skip(1).ToArray();
 }
 public bool PinAudio;
 public int[] AudioOrder=new int[0];
 public bool SnapDisabled;
 public string Group=Guid.NewGuid().ToString();
 public int At,Length,Offset,Sound=-1;
 public int[] Extra=new int[0];
 public IEnumerable<int> Tracks{get{return new[]{Sound}.Concat(Extra).Where(i=>i>=0).Distinct();}}
 public Placement Copy(){return (Placement)MemberwiseClone();}
 public double Left,Top,Right,Bottom;
 public double X,Y,W=1,H=1;
 public int End{get{return At+Length+Extension;}}
 [System.Web.Script.Serialization.ScriptIgnore] public bool HasSound{get{return Sound>=0&&Item.Media!=null&&Sound<Item.Media.Roles.Length;}}
 public bool Contains(int time){return time>=At&&time<End;}
 public void Fit(Movie m,double fraction){
  double ratio=Item.Width*(double)m.CanvasH/(Item.Height*(double)m.CanvasW);
  W=fraction*Math.Min(1,ratio);H=fraction*Math.Min(1,1/ratio);X=(1-W)/2;Y=(1-H)/2;
 }
 public void Clamp(){
  W=Math.Max(.002,Math.Min(10,W));H=Math.Max(.002,Math.Min(10,H));
 }
}
public partial class Engine {
 public int ProjectEnd{get{return Layers.Aggregate(Video==null?duration:ManualLoad?0:Video.Duration,(n,p)=>Math.Max(n,p.End));}}
 public List<Asset> StackOrder;
 public List<Placement> Layers=new List<Placement>();
 public Placement BaseFrame;
 public bool Transformed{get{return BaseFrame!=null&&(Video.CanvasW!=Video.Width||Video.CanvasH!=Video.Height||BaseFrame.Styled||BaseFrame.W!=1||BaseFrame.H!=1||BaseFrame.X!=0||BaseFrame.Y!=0||BaseFrame.Left+BaseFrame.Right+BaseFrame.Top+BaseFrame.Bottom>0);}}
 public List<Placement> VisibleLayers(int start,int end){
  return TimelineLayers(start,end).Where(p=>!p.VideoRemoved).ToList();
 }
 public List<Placement> TimelineLayers(int start,int end){
  return Layers.Where(p=>p.At<end&&p.End>start).OrderBy(p=>StackOrder==null?0:StackOrder.IndexOf(p.Item)).ToList();
 }
 static string Sec(int ms){return (ms/1000.0).ToString("0.###",CultureInfo.InvariantCulture);}
 public static string LayerInputs(List<Placement> layers,int start,bool hardware=false){
  var args=new StringBuilder();
  foreach(var p in layers){
   if(hardware&&!p.Item.Image)args.Append(" -hwaccel d3d11va");
   int skip=p.Elapsed(start);
   if(!p.Item.Image)args.Append(" -ss "+p.MediaAt(skip)+"ms -t "+p.RawLength(skip)+"ms");
   args.Append(" -i "+Q(p.Item.File));
  }
  return args.ToString();
 }
 static int Even(double n){return Math.Max(2,2*(int)Math.Round(n/2));}
 static string Geometry(Placement p,int w,int h,bool background,out int x,out int y){
  double l=Math.Max(p.Left,-p.X/p.W),t=Math.Max(p.Top,-p.Y/p.H);
  double r=Math.Min(1-p.Right,(1-p.X)/p.W),b=Math.Min(1-p.Bottom,(1-p.Y)/p.H);
  x=0;y=0;
  if(r<=l||b<=t){
   if(background)return "scale="+w+":"+h+",drawbox=color=black:t=fill,";
   x=w;return "scale=2:2,";
  }
  int iw=p.Item.Width,ih=p.Item.Height;
  int sx=Math.Min(iw-1,(int)Math.Round(l*iw)),sy=Math.Min(ih-1,(int)Math.Round(t*ih));
  int sw=Math.Max(1,(int)Math.Round(r*iw)-sx),sh=Math.Max(1,(int)Math.Round(b*ih)-sy);
  int dw=Math.Min(w,Even((r-l)*p.W*w)),dh=Math.Min(h,Even((b-t)*p.H*h));
  x=Math.Max(0,Math.Min(w-dw,(int)Math.Round((p.X+l*p.W)*w)));
  y=Math.Max(0,Math.Min(h-dh,(int)Math.Round((p.Y+t*p.H)*h)));
  string crop=sw==iw&&sh==ih?"":"crop="+sw+":"+sh+":"+sx+":"+sy+":exact=1,";
  return crop+"scale="+dw+":"+dh+","+(background?"pad="+w+":"+h+":"+x+":"+y+":black,":"")+"setsar=1,";
 }
 // Normalize the decoded source before expensive filters during playback.
 // Geometry and region rectangles must both see the reduced pixel dimensions.
 Placement PreviewInput(Placement p,StringBuilder graph){
  if(!previewEffects||p==null||!p.HasLook||p.Item.Image)return p;
  int w=p.Item.Width,h=p.Item.Height;
  double width=p.Motion.Length==0?p.W:p.Motion.Max(k=>k.W);
  double height=p.Motion.Length==0?p.H:p.Motion.Max(k=>k.H);
  double scale=Math.Max(width*Video.CanvasW/w,height*Video.CanvasH/h);
  if(scale>=1)return p;
  int dw=Even(w*scale),dh=Even(h*scale);
  graph.Append("scale="+dw+":"+dh+":flags=fast_bilinear,setsar=1,");
  var copy=p.Copy();copy.Item=p.Item.AtResolution(dw,dh);
  return copy;
 }
 // Compose in source time. Shared frame removal happens only after compositing.
 public string Scene(List<Placement> layers,int from,bool still=false,bool transparent=false){
  int w=Video.CanvasW,h=Video.CanvasH;
  var graph=new StringBuilder("[0:v:0]");
  int x,y;
  int end=ProjectEnd;
  if(ManualLoad||from>=Video.Duration){
   graph.Clear();graph.Append("color=black"+(transparent?"@0":"")+":s="+w+"x"+h+":r="+Video.Fps.ToString("R",CultureInfo.InvariantCulture)+":d="+Sec(Math.Max(1,end-from))+(transparent?",format=yuva420p,":","));
  }else if(end>Video.Duration)graph.Append("tpad=stop_mode=add:color=black:stop_duration="+Sec(end-Video.Duration)+",trim=duration="+Sec(end-from)+",");
  var basis=BaseFrame;
  if(!ManualLoad&&from<Video.Duration&&basis!=null){
   basis=PreviewInput(basis,graph);
   graph.Append(basis.LookFilter(from,0,still));
  }
  if(!ManualLoad&&from<Video.Duration&&Transformed){
   if(basis.Styled){
    string bx,by;
    graph.Append(VisualFilter(basis,from,still,out bx,out by,0)+"setpts=PTS-STARTPTS[subject];color=black:s="+w+"x"+h+":r="+Number(Video.Fps)+":d="+Sec(end-from)+"[matte];[matte][subject]overlay=x='"+bx+"':y='"+by+"',");
   }else graph.Append(Geometry(BaseFrame,w,h,true,out x,out y));
  }
  if(previewScale&&!ManualLoad&&from<Video.Duration)graph.Append("scale="+w+":"+h+",setsar=1,");
  int last=layers.FindLastIndex(p=>!p.VideoRemoved);
  if(last<0)return graph.ToString();
  int baseIndex=0;
  graph.Append("setpts=PTS-STARTPTS[base0];");
  for(int j=0;j<=last;j++){
   if(layers[j].VideoRemoved)continue;
   var p=layers[j];int input=j+1,delay=Math.Max(0,p.At-from);
   string lx,ly;
   graph.Append("["+input+":v:0]");
   var reduced=PreviewInput(p,graph);
   string style=VisualFilter(reduced,from,still,out lx,out ly,input);
   graph.Append(reduced.LookFilter(p.MediaAt(p.Elapsed(from)),input,still)+ClipSubtitleFilter(p,p.MediaAt(p.Elapsed(from)))+ReviewedFilter(p,from,true)+style+"setpts='PTS-STARTPTS+"+(still?"0":p.DelayExpression(from,delay))+"/TB'[layer"+j+"];");
   graph.Append("[base"+baseIndex+"][layer"+j+"]overlay=x='"+lx+"':y='"+ly+"':eof_action=repeat:enable='gte(t,"+Sec(delay)+")*lt(t,"+Sec(p.End-from)+")'");
   if(j<last)graph.Append("[base"+(++baseIndex)+"];");else graph.Append(",");
  }
  // Framesync can extend the last main frame to the end of a delayed
  // overlay. Bound the composite before applying the shared cuts.
  graph.Append("trim=duration="+Sec(Math.Max(1,end-from))+",");
  return graph.ToString();
 }
 static string ReviewedFilter(Placement p,int from,bool video){
  if(p.Review==null)return "";
  int start=p.MediaAt(p.Elapsed(from)),end=p.MediaAt(p.Length,false);
  double rate=p.Item.Media.Fps;
  var gaps=p.Review.Gaps.Where(g=>g[0]<end&&g[1]>start).Select(g=>new[]{Math.Max(0,g[0]-start),Math.Min(end,g[1])-start}).ToList();
  if(gaps.Count==0)return "";
  if(!video)return ",asetnsamples=n=48:p=0,aselect='not("+Mask(gaps)+")',asetpts=N/SR/TB";
  foreach(var g in gaps)for(int k=0;k<2;k++)g[k]=(int)Math.Round(g[k]*rate/1000);
  return "select='not("+Mask(gaps)+")',setpts=N/("+rate.ToString("R",CultureInfo.InvariantCulture)+"*TB),";
 }
 public string LayerAudio(Placement p,int index,int from,int end,List<int[]> gaps,int offset){
  var tracks=p.Tracks.ToArray();
  string inputs=String.Concat(tracks.Select(i=>"["+index+":a:"+i+"]"));
  if(p.Review!=null||tracks.Any(i=>p.GainAt(i)!=0||AudioCurve.Get(p.Curves,i)!=null)){
   int begin=p.MediaAt(p.Elapsed(from));
   Func<int,string> mute=i=>{
    if(p.Review==null)return "";
    var masks=Union(p.Review.Decisions.Where(c=>c.Use&&c.Mute&&c.Track==i&&c.B>begin).Select(c=>new[]{Math.Max(0,c.A-begin),c.B-begin}));
    return masks.Count==0?"":",aresample=48000,asetnsamples=n=48:p=0,volume=0:enable=\'"+Mask(masks)+"\'";
   };
   inputs=String.Concat(tracks.Select(i=>"["+index+":a:"+i+"]volume="+p.GainAt(i)+"dB"+mute(i)+AudioCurve.Filter(AudioCurve.Get(p.Curves,i),p.Elapsed(from),p.Length)+"[gain"+index+"t"+i+"];"))+String.Concat(tracks.Select(i=>"[gain"+index+"t"+i+"]"));
  }
  if(tracks.Length>1)inputs+="amix=inputs="+tracks.Length+":duration=longest:normalize=0,";
  int delay=Math.Max(0,p.At-from);
  if(p.Conformed){
   // The main mix has already closed these gaps. Insert the continuous
   // source audio at its delay on that same shortened clock.
   int originalDelay=delay;
   foreach(var gap in gaps)delay-=Math.Max(0,Math.Min(originalDelay,gap[1]*5)-gap[0]*5);
  }
  int remaining=Math.Max(0,p.Length-p.Elapsed(from));
  string bound=AudioBoundary(remaining,p.Offset+p.Length<p.Available&&p.End==ProjectEnd);
  string chain=inputs+"aresample=48000:async=1:first_pts=0"+ReviewedFilter(p,from,false)+Tempo(p)+bound+",asetpts=PTS-STARTPTS,adelay="+Math.Max(0,delay)+":all=1,apad,atrim=end_sample="+((long)(end-from)*48);
  if(!p.Conformed&&gaps.Count>0)chain+=",asetnsamples=n=240:p=0,aselect='not("+Mask(gaps)+")',asetpts=N/SR/TB";
  if(p.Conformed&&gaps.Count>0){
   int length=end-from-gaps.Sum(g=>Math.Max(0,Math.Min(end-from,g[1]*5)-g[0]*5));
   chain+=",atrim=end_sample="+((long)Math.Max(1,length)*48);
  }
  if(offset>0)chain+=",atrim=start_sample="+(offset*48)+",asetpts=N/SR/TB";
  return chain;
 }
}
