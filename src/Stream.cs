using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using P=System.IntPtr;

public partial class Engine {
 // Scale the scene before compositing layers. Never change source timing or export geometry.
 internal Engine PreviewScene(int edge){
  if(Video==null||Math.Max(Video.CanvasW,Video.CanvasH)<=edge)return this;
  var view=(Engine)MemberwiseClone();
  view.Video=Video.PreviewCanvas(edge/(double)Math.Max(Video.CanvasW,Video.CanvasH));
  view.previewScale=view.BaseFrame==null;
  return view;
 }
 internal LiveStream PlaybackPlan(string file,string mode,int track,int from,int end,int resume=0,int edge=800,int limit=0){
  edge=Math.Max(256,Math.Min(1920,edge));
  limit=Math.Max(0,Math.Min(60,limit));
  bool compose=mode=="edited"&&Video!=null&&(ManualLoad||Transformed||Extras.Any(x=>!x.Music)||
    Layers.Any(p=>p.At<end&&p.End>from&&!p.VideoRemoved));
  var view=compose?PreviewScene(edge):this;
  if(compose&&((!ManualLoad&&BaseFrame!=null&&BaseFrame.HasLook)||Layers.Any(p=>p.At<end&&p.End>from&&!p.VideoRemoved&&p.HasLook))){
   // Never set playback state on the editing or export engine, even at native size.
   if(view==this)view=(Engine)MemberwiseClone();
   view.previewEffects=true;
  }
  return view.Plan(file,mode,track,from,end,resume,edge,limit);
 }
 bool previewScale,previewEffects;
 public LiveStream Plan(string file,string mode,int track,int from,int end,int resume=0,int edge=0,int limit=0){
  bool clip=mode=="clip",edit=mode=="edited",video=Video!=null;
  List<int[]> drop=new List<int[]>(),gaps=new List<int[]>();
  if(edit){
   if(video){Timing(false,out drop,out gaps);foreach(var g in gaps){g[0]*=5;g[1]*=5;}}
   else gaps=Shared();
   foreach(var g in gaps)if(from>=g[0]&&from<g[1])from=g[1];
  }
  if(end<=from)throw new IOException("No playable audio remains here.");
  var session=new LiveStream{EffectsPlayback=previewEffects,SceneFolder=dir,Start=from,End=end,Source=file,Mode=mode,Track=track};
  session.Gaps=gaps.Where(g=>g[1]>from).ToArray();
  var tracks=!video?new[]{0}:clip?new[]{track}:Video.Tracks.Where(i=>Video.Roles[i]!=Role.Exclude).ToArray();
  if(edit&&video&&BaseFrame!=null&&tracks.Any(BaseFrame.HasStream))tracks=tracks.Where(BaseFrame.HasStream).ToArray();
  var lines=new List<string>();
  int step=video?5:1;
  int offset=from%step;
  var trim=session.Gaps.Select(g=>new[]{(g[0]-from+offset)/step,(g[1]-from+offset)/step}).ToList();
  session.AudioStart=from-offset;
  var events=edit&&video?TimelineLayers(from,end):new List<Placement>();
  var visuals=events.Where(p=>!p.VideoRemoved).ToList();
  var audible=events.Where(p=>p.HasSound).ToList();
  session.VideoInputs=LayerInputs(visuals,from);
  if(visuals.Any(p=>!p.Item.Image))session.AcceleratedInputs=LayerInputs(visuals,from,true);
  session.AudioInputs=LayerInputs(audible,session.AudioStart);
  var labels=tracks.Select(i=>"[t"+i+"]").ToList();
  for(int j=0;j<audible.Count;j++){
   var tag="[extra"+j+"]";labels.Add(tag);
   lines.Add(LayerAudio(audible[j],j+1,session.AudioStart,end,trim,offset)+tag);
  }
  int endCut=edit&&video?TailCut():-1;
  foreach(int i in tracks){
   string filter="[0:a:"+i+"]aresample=48000:async=1:first_pts=0"+TrimTail(endCut,session.AudioStart,end);
   if(edit&&video&&ManualLoad)filter="anullsrc=r=48000:cl=stereo,atrim=end_sample="+((long)(end-session.AudioStart)*48);
   else if(edit&&video&&end>Video.Duration){
    if(session.AudioStart>=Video.Duration)filter="anullsrc=r=48000:cl=stereo";
    filter+=",apad,atrim=end_sample="+((long)(end-session.AudioStart)*48);
   }
   if(edit&&video&&end<=Video.Duration)filter+=",atrim=end_sample="+((long)(end-session.AudioStart)*48);
   if(edit&&GainAt(i)!=0)filter+=",volume="+GainAt(i)+"dB";
   if(edit)filter+=AudioCurve.Filter(MainFx(i),session.AudioStart,duration);
   if(!clip&&Muted.Contains(i)||edit&&video&&BaseFrame!=null&&!BaseFrame.HasStream(i))filter+=",volume=0";
   if(edit){
    var mute=Union(cuts.Where(c=>c.Track==i&&c.Use&&c.Mute&&c.B>from).Select(c=>new[]{Math.Max(0,c.A-session.AudioStart),c.B-session.AudioStart}));
    if(mute.Count>0)filter+=",asetnsamples=n=48:p=0,volume=0:enable='"+Mask(mute)+"'";
    if(trim.Count>0)filter+=",asetnsamples=n="+(48*step)+":p=0,aselect='not("+Mask(trim)+")',asetpts=N/SR/TB";
   }
   if(offset>0)filter+=",atrim=start_sample="+(offset*48)+",asetpts=N/SR/TB";
   lines.Add(filter+(labels.Count==1?"[out]":"[t"+i+"]"));
  }
  if(edit&&video&&Extras.Count>0&&labels.Count>1)for(int j=0;j<labels.Count;j++){
   lines.Add(labels[j]+"aformat=sample_fmts=fltp:channel_layouts=stereo[match"+j+"]");labels[j]="[match"+j+"]";
  }
  if(labels.Count>1)lines.Add(String.Concat(labels)+"amix=inputs="+labels.Count+":duration=longest:normalize=0,alimiter=limit=0.98:level=0:latency=1[out]");
  session.AudioGraph=String.Join(";\n",lines);
  // Match the lossless export's intermediate sample format before device conversion.
  if(video)session.AudioGraph=session.AudioGraph.Replace("[out]",",aformat=sample_fmts=s32p[out]");
  if(video){
   if(edit&&(visuals.Any(p=>p.Motion.Length>1)||BaseFrame!=null&&BaseFrame.Motion.Length>1))
    session.FrameRate=Math.Min(60,Math.Max(20,(int)Math.Round(Video.Fps)));
   if(edge>0){
    session.PreviewEdge=edge;session.PreviewLimit=limit;
    session.SetSize(Video,edge);
    double fps=edit&&Video.OutputRate>0?Math.Min(Video.OutputRate,Video.Fps):Video.Fps;
    session.FrameRate=Math.Max(1,Math.Min(limit>0?limit:session.FrameRate,(int)Math.Round(fps)));
   }
   int first=(int)Math.Ceiling(from*Video.Fps/1000-1e-7);
   var remove=drop.Where(d=>d[1]>first).Select(d=>new[]{Math.Max(0,d[0]-first),d[1]-first}).ToList();
   session.VideoGraph=(edit?Scene(visuals,from):"[0:v:0]")+(remove.Count==0?"":"select='not("+Mask(remove)+")',setpts=round(N/"+Video.Fps.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"/TB),")+session.VideoTail;
  }
  if(edit&&video&&Extras.Count>0){
   int elapsed;var extras=Sequence(from,out elapsed,resume);
   var clips=extras.Where(x=>!x.Music).ToList();
   session.Inserts=clips;session.Extra=clips.Sum(c=>c.Length);
   if(clips.Count>0){
    session.VideoInputs+=ExtraInputs(clips);
    if(session.AcceleratedInputs!=null)session.AcceleratedInputs+=ExtraInputs(clips);
    string tail=session.VideoTail;
    session.VideoGraph=session.VideoGraph.Replace(tail,"null[preV];")+Assemble(clips,visuals.Count+1,true,"[preV]","[joinedV]","vid")+";[joinedV]"+tail;
   }
   if(extras.Count>0){
    session.AudioInputs+=ExtraInputs(extras);
    session.AudioGraph=session.AudioGraph.Replace(",aformat=sample_fmts=s32p[out]","[preA]")+";"+Assemble(extras,audible.Count+1,false,"[preA]","[preOut]","sum")+";[preOut]aformat=sample_fmts=s32p[out]";
   }
  }
  return session;
 }
}

// WaveOut owns each pinned buffer until WHDR_DONE or waveOutReset.
class AudioQueue:IDisposable {
 [StructLayout(LayoutKind.Sequential,Pack=2)]struct Format {public ushort tag,channels;public uint rate,bytes;public ushort align,bits,extra;}
 [StructLayout(LayoutKind.Sequential)]struct Header {public P data;public uint length,recorded;public P user;public uint flags,loops;public P next,reserved;}
 [StructLayout(LayoutKind.Sequential)]struct Clock {public uint type,value,pad;}
 [DllImport("winmm.dll")]static extern int waveOutOpen(out P device,uint id,ref Format format,P cb,P arg,int flags);
 [DllImport("winmm.dll")]static extern int waveOutPrepareHeader(P device,P header,int size);
 [DllImport("winmm.dll")]static extern int waveOutUnprepareHeader(P device,P header,int size);
 [DllImport("winmm.dll")]static extern int waveOutWrite(P device,P header,int size);
 [DllImport("winmm.dll")]static extern int waveOutGetPosition(P device,ref Clock clock,int size);
 [DllImport("winmm.dll")]static extern int waveOutReset(P device);
 [DllImport("winmm.dll")]static extern int waveOutClose(P device);
 readonly int size=Marshal.SizeOf(typeof(Header));
 readonly int flags=Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
 readonly P[] slots=new P[10];int index;
 P device;
 public AudioQueue(){
  var f=new Format{tag=1,channels=2,rate=48000,bytes=192000,align=4,bits=16};
  if(waveOutOpen(out device,uint.MaxValue,ref f,P.Zero,P.Zero,0)!=0)throw new IOException("Select an available Windows audio device.");
 }
 public int Position(){
  var c=new Clock{type=2};if(waveOutGetPosition(device,ref c,12)!=0)throw new IOException("Audio clock unavailable.");
  return (int)(c.type==2?c.value/48:c.type==4?c.value/192:c.value);
 }
 bool Done(P p){return p==P.Zero||(Marshal.ReadInt32(p,flags)&1)!=0;}
 public bool Drained{get{return slots.All(Done);}}
 public bool Ready{get{return Done(slots[index]);}}
 public void Write(byte[] data,int length){
  P p=slots[index];
  if(p==P.Zero){
   slots[index]=p=Marshal.AllocHGlobal(size+data.Length);
   Marshal.StructureToPtr(new Header{data=P.Add(p,size),length=(uint)data.Length},p,false);
   if(waveOutPrepareHeader(device,p,size)!=0)throw new IOException("Cannot initialize playback.");
  }
  Marshal.Copy(data,0,P.Add(p,size),length);
  Marshal.WriteInt32(p,P.Size,length);
  if(waveOutWrite(device,p,size)!=0)throw new IOException("Audio playback interrupted.");
  index=(index+1)%slots.Length;
 }
 public void Dispose(){
  waveOutReset(device);
  foreach(P p in slots)if(p!=P.Zero&&waveOutUnprepareHeader(device,p,size)==0)Marshal.FreeHGlobal(p);
  waveOutClose(device);
 }
}

public class LiveStream {
 public int FrameRate=20;
 internal string Mode;
 internal bool EffectsPlayback,Reduced;
 // Avoid letting multiple filter graphs occupy every core while prefetching.
 internal string FilterOptions{get{return EffectsPlayback?"-filter_complex_threads 4 ":"";}}
 int behindSince=-1;
 internal int CatchUpEdge(int now,int lag){
  // Decoder progress alone does not mean we are keeping pace with audio.
  // Ignore brief startup jitter. Step down only for this playback session.
  if(!EffectsPlayback||lag<250||PreviewEdge<=448||nextVideo!=null){
   behindSince=-1;return 0;
  }
  if(behindSince<0)behindSince=now;
  if(now-behindSince<400)return 0;
  behindSince=-1;
  return PreviewEdge>960?960:PreviewEdge>640?640:448;
 }
 internal int Track;
 internal static int CacheMB=1024;
 int lastDecoded=-1;
 readonly Stopwatch stalled=new Stopwatch();
 bool retried;
 internal int PreviewEdge=800,PreviewLimit,FrameWidth=800,FrameHeight=450;
 internal int FrameBytes{get{return FrameWidth*FrameHeight*3;}}
 internal void SetSize(Movie m,int edge){
  double factor=Math.Min(1,edge/(double)Math.Max(m.CanvasW,m.CanvasH));
  FrameWidth=Math.Max(4,4*(int)Math.Round(m.CanvasW*factor/4));
  FrameHeight=Math.Max(2,2*(int)Math.Round(m.CanvasH*factor/2));
 }
 internal string FrameScale{get{
  string size=FrameWidth+":"+FrameHeight;
  return "scale="+size+":force_original_aspect_ratio=decrease:force_divisible_by=2,pad="+size+":(ow-iw)/2:(oh-ih)/2,setsar=1";
 }}
 internal string VideoTail{get{return "fps="+FrameRate+":eof_action=pass,"+FrameScale+"[out]";}}
 volatile int decodedThrough=-1;
 volatile bool videoEnded;
 public const string Scale="scale=800:450:force_original_aspect_ratio=decrease,pad=800:450:(ow-iw)/2:(oh-ih)/2";
 string HardwareInputs{get{return AcceleratedInputs??VideoInputs;}}
 internal string AcceleratedInputs;
 public string SceneFolder,Source,AudioGraph,VideoGraph,AudioInputs,VideoInputs;
 public int Start,End,AudioStart;
 public int[][] Gaps;
 public volatile bool Cancelled,VideoReady,Software;
 public volatile int Position=-1;
 public byte[] Picture;
 byte[] spare;
 public void Recycle(byte[] pixels){if(buffered){free.Enqueue(pixels);return;}Interlocked.Exchange(ref spare,pixels);}
 public string Warning;
 readonly List<Process> children=new List<Process>();
 volatile LiveStream playingVideo,nextVideo;
 int nextGap;
 volatile int nextAt;
 public LiveStream VideoOwner{get{return playingVideo??this;}}
 public void AdvanceVideo(Engine engine){
  if(Cancelled||VideoGraph==null||Gaps==null)return;
  int now=Position;
  if(playingVideo!=null)playingVideo.Position=now-nextAt;
  if(nextVideo!=null&&now>=prefetchAt){
   if(playingVideo!=null)playingVideo.Cancel();
   playingVideo=nextVideo;nextVideo=null;nextAt=prefetchAt;
   playingVideo.Position=now-nextAt;
   retried=false;behindSince=-1;stalled.Reset();
  }
  if(playingVideo!=null){
   var owner=playingVideo;
   owner.Publish(owner.Position);Software=owner.Software;
   if(owner.decodedThrough!=lastDecoded||owner.Position-owner.decodedThrough<100){
    lastDecoded=owner.decodedThrough;stalled.Reset();
   }else if(!stalled.IsRunning)stalled.Start();
   // Recover a stalled GPU decoder at the audible timestamp without
   // replaying the opening of a long project or disturbing the audio mix.
   bool failed=!retried&&(stalled.ElapsedMilliseconds>1600||owner.videoEnded&&owner.Warning!=null);
   int lower=CatchUpEdge(now,owner.Position-owner.decodedThrough);
   if(failed||lower>0){
    int at=SourceTime(now);
    if(at<End-(failed?100:650)){
     try{
      int edge=lower>0?lower:PreviewEdge;
      var part=engine.PlaybackPlan(Source,Mode,Track,at,End,InsertionOffset(now),edge,PreviewLimit);
      if(failed)retried=true;
      if(lower>0){Reduced=true;PreviewEdge=lower;}
      part.buffered=true;part.Software=failed||owner.Software;owner.Cancel();nextAt=now;playingVideo=part;
      lastDecoded=-1;behindSince=-1;
      if(Cancelled){part.Cancel();return;}
      stalled.Reset();Task.Run((Action)part.Video);
     }catch(IOException ex){Warning=ex.Message;}
    }
   }else if(retried&&owner.Warning!=null)Warning=owner.Warning;
  }
  if(nextVideo!=null)return;
  while(nextGap<Gaps.Length){
   var gap=Gaps[nextGap];
   if(gap[1]-gap[0]<1800||gap[1]>=End){nextGap++;continue;}
   if(jumpMap==null)jumpMap=new EditClock(Gaps.ToList());
   int at=jumpMap.Display(gap[1])-Start;
   if(Inserts!=null)foreach(var x in Inserts)if(x.At<jumpMap.Display(gap[1])-Start)at+=x.Length;
   if(now+950<at)return;
   nextGap++;
   try{
    var part=engine.PlaybackPlan(Source,"edited",0,gap[1],End,0,PreviewEdge,PreviewLimit);
    if(playingVideo==null)return;
    part.buffered=true;nextVideo=part;prefetchAt=at;
   if(Cancelled){part.Cancel();return;}
    Task.Run((Action)part.Video);
   }catch(IOException){continue;}
   break;
  }
 }
 EditClock jumpMap;
 int prefetchAt;
 public void Cancel(){
  Cancelled=true;
  var current=playingVideo;var waiting=nextVideo;
  if(current!=null)current.Cancel();
  if(waiting!=null)waiting.Cancel();
  Task.Run(()=>{lock(children)foreach(var p in children)try{if(!p.HasExited)p.Kill();}catch(Exception){}});
 }
 public int Extra;
 public List<Addition> Inserts;
 public int InsertionOffset(int elapsed){
  if(Inserts==null)return 0;
  int passed=0;
  foreach(var x in Inserts){
   if(elapsed<x.At+passed)break;
   if(elapsed<x.At+passed+x.Length)return elapsed-x.At-Inserts.Where(y=>y.At<x.At).Sum(y=>y.Length);
   passed+=x.Length;
  }
  return 0;
 }
 public int SourceTime(int elapsed){
  if(Inserts!=null)foreach(var x in Inserts){
   if(elapsed<x.At)break;
   elapsed=Math.Max(x.At,elapsed-x.Length);
  }
  int t=Start+Math.Max(0,elapsed);
  foreach(var g in Gaps){if(t<g[0])break;t+=g[1]-g[0];}
  return Math.Min(t,End);
 }
 static int Read(Stream s,byte[] buf){
  int n=0,r;while(n<buf.Length&&(r=s.Read(buf,n,buf.Length-n))>0)n+=r;
  return n;
 }
 void Pipe(bool video,bool gpu,Action<Stream> consume){
  string filter=Path.Combine(Path.GetTempPath(),"KollCut-"+Guid.NewGuid()+".ffgraph");
  try{
   File.WriteAllText(filter,video?VideoGraph:AudioGraph,new UTF8Encoding(false));
   string args="-nostdin -v error "+(video?FilterOptions:"")+(gpu?"-hwaccel d3d11va ":"")+"-ss "+(video?Start:AudioStart)+"ms -i \""+Source+"\""+(video?(gpu?HardwareInputs:VideoInputs):AudioInputs)+" -filter_complex_script \""+filter+"\" -map [out] -t "+(End-Start+Extra)+"ms "+
    (video?"-pix_fmt bgr24 -f rawvideo":"-ac 2 -ar 48000 -f s16le")+" pipe:1";
   var si=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   if(video&&VideoGraph.Contains("ass=filename=clip-"))si.WorkingDirectory=SceneFolder;
   using(var p=new Process{StartInfo=si}){
    lock(children){if(Cancelled)return;p.Start();children.Add(p);}
    try{
     var errors=p.StandardError.ReadToEndAsync();
     consume(p.StandardOutput.BaseStream);
     if(Cancelled)return;
     p.WaitForExit();if(p.ExitCode!=0){string err=errors.Result;throw new IOException(err.Substring(Math.Max(0,err.Length-190)));}
    }finally{
     lock(children){children.Remove(p);try{if(!p.HasExited)p.Kill();}catch(Exception){}}
    }
   }
  }finally{try{File.Delete(filter);}catch(IOException){}}
 }
 // Reserve space for both the active decoder and the next cut. Read ahead
 // only two seconds, even when the configured ceiling is much larger.
 bool buffered;
 readonly System.Collections.Concurrent.ConcurrentQueue<Tuple<int,byte[]>> pending=new System.Collections.Concurrent.ConcurrentQueue<Tuple<int,byte[]>>();
 readonly System.Collections.Concurrent.ConcurrentQueue<byte[]> free=new System.Collections.Concurrent.ConcurrentQueue<byte[]>();
 void Publish(int now){
  lock(pending){
   Tuple<int,byte[]> frame;
   while(pending.TryPeek(out frame)&&frame.Item1<=Math.Max(0,now)+7&&pending.TryDequeue(out frame)){
    var previous=Interlocked.Exchange(ref Picture,frame.Item2);
    if(previous!=null)free.Enqueue(previous);
    decodedThrough=frame.Item1;VideoReady=true;
   }
  }
 }
 void Video(){
  int capacity=Math.Min(FrameRate*2,Math.Max(1,(int)((long)CacheMB*1024*1024/(2*FrameBytes))-5));
  int count=0;
  Action<Stream> frames=stream=>{
   var buffer=new byte[FrameBytes];
   while(!Cancelled&&Read(stream,buffer)==buffer.Length){
    int due=(int)((count++*1000L+FrameRate/2)/FrameRate);
    if(buffered){
     while(!Cancelled&&pending.Count>=capacity)Thread.Sleep(4);
     if(Cancelled)return;
     pending.Enqueue(Tuple.Create(due,buffer));
     if(count==1)Publish(0);
     if(!free.TryDequeue(out buffer))buffer=new byte[FrameBytes];
    }else{
     while(!Cancelled&&due>Math.Max(0,Position)+7)Thread.Sleep(3);
     if(Cancelled)return;
     var old=Interlocked.Exchange(ref Picture,buffer);
     decodedThrough=due;VideoReady=true;
     buffer=old??Interlocked.Exchange(ref spare,null)??new byte[buffer.Length];
    }
   }
  };
  try{if(!Software&&!Compatibility.Portable)try{Pipe(true,true,frames);}catch(IOException){if(count>0)throw;}
   if(count==0&&!Cancelled){Software=true;Pipe(true,false,frames);}
  }catch(Exception ex){if(!Cancelled)Warning="Video preview unavailable. "+ex.Message;}
  finally{VideoReady=true;videoEnded=true;}
 }
 public void PrepareVideo(){
  if(VideoGraph!=null)
   playingVideo=new LiveStream{EffectsPlayback=EffectsPlayback,buffered=true,SceneFolder=SceneFolder,AcceleratedInputs=AcceleratedInputs,Source=Source,Start=Start,End=End,Extra=Extra,FrameRate=FrameRate,FrameWidth=FrameWidth,FrameHeight=FrameHeight,VideoInputs=VideoInputs,VideoGraph=VideoGraph};
 }
 public void Play(){
  var video=VideoGraph==null?null:Task.Run((Action)VideoOwner.Video);
  try{
   Pipe(false,false,stream=>{
    var buf=new byte[7680];int bytes=Read(stream,buf);
    if(Cancelled)return;
    if(bytes==0)throw new IOException("No playable audio at this position.");
    for(int i=0;video!=null&&!VideoOwner.VideoReady&&!Cancelled&&i<300;i++)Thread.Sleep(5);
    if(Cancelled)return;
    using(var output=new AudioQueue()){
     
     do{
      // The audio device is the clock. Never starve it waiting for video.
      while(!Cancelled&&!output.Ready){Position=output.Position();Thread.Sleep(3);}
      if(Cancelled)return;
      output.Write(buf,bytes);Position=output.Position();
     }while(!Cancelled&&(bytes=Read(stream,buf))>0);
     while(!Cancelled&&!output.Drained){Position=output.Position();Thread.Sleep(5);}
     Position=output.Position();
    }
   });
  }finally{Cancel();if(video!=null)video.Wait(1000);}
 }
}
