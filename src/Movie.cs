using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

public enum Role { Follow,Protect,Sync,Exclude }
public partial class Movie {
 public const int MaxTracks=6;
 public int DetectedTracks;
 public int Width,Height;
 public string Path; public double Fps; public int Duration;
 public string[] Names;public Role[] Roles;
 public int Db=-55, Hold=1200;
 public bool Share=true;
 public Movie SaveSettings(){var m=(Movie)MemberwiseClone();m.Roles=Roles.ToArray();m.Languages=Languages==null?null:Languages.ToArray();return m;}
 public void RestoreSettings(Movie m){
  OutputWidth=m.OutputWidth;OutputHeight=m.OutputHeight;OutputRate=m.OutputRate;
  Languages=m.Languages==null?null:m.Languages.ToArray();Roles=m.Roles.ToArray();Mix=m.Mix;Db=m.Db;Hold=m.Hold;Share=m.Share;Lossless=m.Lossless;Amd=m.Amd;AmdHevc=m.AmdHevc;
 }
 public bool Amd,AmdHevc,CanCopy;
 public bool Lossless=true, Mix=true;
 public IEnumerable<int> Tracks {get{return Enumerable.Range(0,Roles.Length);}}
 public static string Describe(int i,Role r){return "Track "+(i+1)+"   "+r;}
 public static Movie Read(string file){
  var si=new ProcessStartInfo(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),"-nostdin -hide_banner -i \""+file+"\"");
  si.UseShellExecute=false;si.CreateNoWindow=true;si.RedirectStandardError=true;
  string info;using(var p=Process.Start(si)){info=p.StandardError.ReadToEnd();p.WaitForExit();}
  var rate=Regex.Match(info,@"Video: [^\r\n]*?([\d.]+) fps");
  var time=Regex.Match(info,@"Duration: (\d+):(\d+):(\d+)\.(\d\d)");
  var streams=Regex.Matches(info,@"Stream #0:\d+[^:\r\n]*: Audio: ([^\r\n]+)");
  var size=Regex.Match(info,@"Video: [^\r\n]*?\b(\d{2,5})x(\d{2,5})\b");
  if(!rate.Success||!time.Success||!size.Success)throw new IOException("Could not read the video dimensions, duration or frame rate.");
  double fps=double.Parse(rate.Groups[1].Value,CultureInfo.InvariantCulture);
  foreach(var n in new[]{24,30,60,120})if(Math.Abs(fps-n*1000.0/1001)<.006)fps=n*1000.0/1001;
  if(fps<1||fps>240)throw new IOException("Unsupported frame rate.");
  int ms=int.Parse(time.Groups[1].Value)*3600000+int.Parse(time.Groups[2].Value)*60000+int.Parse(time.Groups[3].Value)*1000+int.Parse(time.Groups[4].Value)*10;
  var names=streams.Cast<Match>().Take(MaxTracks).Select(m=>m.Groups[1].Value.Replace("(LC)","").Replace("fltp, ","")).ToArray();
  for(int i=0;i<names.Length;i++){
   var m=streams[i];int end=info.IndexOf("Stream #",m.Index+m.Length,StringComparison.Ordinal);
   var tag=Regex.Match(info.Substring(m.Index,(end<0?info.Length:end)-m.Index),@"(?im)^\s*(?:title|handler_name)\s*:\s*([^\r\n]+)");
   if(tag.Success&&tag.Groups[1].Value.Trim()!="SoundHandler")names[i]=tag.Groups[1].Value.Trim();
   else names[i]="Audio "+(i+1);
  }
  return new Movie{DetectedTracks=streams.Count,Path=file,Width=int.Parse(size.Groups[1].Value),Height=int.Parse(size.Groups[2].Value),CanCopy=System.IO.Path.GetExtension(file).Equals(".mp4",StringComparison.OrdinalIgnoreCase)&&Regex.IsMatch(info,@"Video: (h264|hevc) ")&&info.Contains("start: 0.000000"),Fps=fps,Duration=ms,Names=names,Roles=names.Select((x,i)=>i==0?Role.Follow:Role.Exclude).ToArray()};
 }
}
public partial class Engine {
 public Movie Video;
 public HashSet<int> Muted=new HashSet<int>();
 public Dictionary<int,string> Words=new Dictionary<int,string>();
 public string Transcribe(int i){
  var words=Timings[i]=RecognizeTrack(i);return String.Join(" ",words.Select(w=>w.Text));
 }
 public string PreviewSound(string preview){
  string name=Guid.NewGuid()+".wav";
  Run("ffmpeg.exe","-v error -nostdin -i "+Q(preview)+" -map 0:a:0 -ac 2 -ar 48000 "+name);
  return Path.Combine(dir,name);
 }
 Dictionary<int,bool[]> active=new Dictionary<int,bool[]>();
 public int Primary {get{return Video.Tracks.First(i=>Video.Roles[i]==Role.Follow);}}
 public string Sample(Movie movie,int i,int sec){
  var name="listen"+Guid.NewGuid()+".wav";
  Run("ffmpeg.exe","-v error -nostdin -ss "+sec+" -i "+Q(movie.Path)+" -map 0:a:"+i+" -t 10 -ar 48000 -ac 2 "+name);
  return Path.Combine(dir,name);
 }
 public Dictionary<int,List<double>> Lanes=new Dictionary<int,List<double>>();
 void Activity(int i){
  Stage("Decoding waveform",Video.Duration);
  string name="active"+i+".raw";
  Run("ffmpeg.exe","-v error -nostdin -i "+Q(Video.Path)+" -map 0:a:"+i+" -af aresample=8000:async=1:first_pts=0 -ac 2 -f s16le "+name);
  Stage("Mapping waveform");
  var samples=new List<double>();
  if(Video.Roles[i]!=Role.Follow)Lanes[i]=samples;
  var flags=new bool[duration/10+1];var buffer=new byte[320];
  double level=32768*Math.Pow(10,Video.Db/20.0);int last=-1,frames=0;
  using(var f=File.OpenRead(Path.Combine(dir,name))){
   int len;while(frames<flags.Length&&(len=f.Read(buffer,0,320))>0){
    if(frames%100==0)Report(f.Position,f.Length);
    int j=frames++;double peak=0;
    for(int k=0;k<len-1;k+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(buffer,k)));
    if(Video.Roles[i]!=Role.Follow)samples.Add(20*Math.Log10(1e-6+peak/32768));
    if(peak<level||Video.Roles[i]==Role.Sync||Video.Roles[i]==Role.Exclude)continue;
    int a=last>=0&&(j-last)*10<=Video.Hold?last:Math.Max(0,j-16);
    for(int k=a;k<=Math.Min(flags.Length-1,j+16);k++)flags[k]=true;
    last=j;
   }
  }
  File.Delete(Path.Combine(dir,name));
  // Do not assume missing source audio proves a pause.
  if(frames+30<flags.Length)for(int j=frames;j<flags.Length;j++)flags[j]=true;
  if(Video.Roles[i]!=Role.Sync&&Video.Roles[i]!=Role.Exclude)active[i]=flags;
 }
 public void AnalyzeMovie(Movie movie,string script,int db,int limit,int pause,Action<string> progress,bool speech,bool always){
  Video=movie;
  if(Job!=null){
   int countFollow=movie.Roles.Count(r=>r==Role.Follow);
   Job.Total=countFollow*(ManualLoad?2:speech?(NoSounds?7:8):3)+2*(movie.Roles.Length-(countFollow==1?1:0))+1;
   Job.Duration=movie.Duration;
  }
  var proposals=new List<Cut>();var texts=new List<string>();
  foreach(int i in movie.Tracks.Where(j=>movie.Roles[j]==Role.Follow)){
   var part=i==Primary?this:new Engine();
   try{
    part.Deleted=Deleted;part.Cache=Cache;part.ManualLoad=ManualLoad;part.NoSilence=NoSilence;part.NoSounds=NoSounds;part.NoRetakes=NoRetakes;
    part.TrackPrefix="T"+(i+1)+"   ";part.LengthMs=movie.Duration;
    part.Job=Job;part.SpeechLanguage=movie.Language(i);
    part.Analyze(movie.Path,script,db,limit,pause,progress,speech,always,i);
    Lanes[i]=part.levels;trackPeaks[i]=part.peakDb;
    foreach(var c in part.cuts){c.Track=i;proposals.Add(c);}
    if(speech){Words[i]=part.transcript;Timings[i]=part.Timings[i];if(part.RecognitionWarning!="")RecognitionWarning=part.RecognitionWarning;}
    texts.Add("Track "+(i+1)+Environment.NewLine+part.transcript);
   }finally{if(part!=this)part.Dispose();}
  }
  duration=Math.Max(duration,movie.Duration);transcript=String.Join(Environment.NewLine+Environment.NewLine,texts.ToArray());
  cuts.Clear();
  foreach(int i in movie.Tracks.Where(j=>movie.Roles[j]!=Role.Follow||texts.Count>1)){
   TrackPrefix="T"+(i+1)+"   ";Activity(i);
  }
  TrackPrefix="";Stage("Aligning cuts");int count=0;
  foreach(var c in proposals){cuts.AddRange(Split(c));Report(++count,proposals.Count);}
  cuts.Sort((a,b)=>a.A.CompareTo(b.A));
 }
 public IEnumerable<Cut> Split(Cut c){
  if(Video==null){yield return c;yield break;}
  int track=c.Track<0?Primary:c.Track;
  var guards=active.Where(pair=>pair.Key!=track).Select(pair=>pair.Value).ToArray();
  int first=c.A;
  while(first<c.B){
   int frame=first/10;
   bool locked=guards.Any(g=>frame>=g.Length||g[frame]);
   int end=c.B;
   if(guards.Length>0)for(int k=frame+1;k*10<c.B;k++){
    if(guards.Any(g=>k>=g.Length||g[k])!=locked){end=k*10;break;}
   }
   if(!locked||c.Label!="Quiet gap"){
    bool mute=locked||(end-first)*Video.Fps<2000;
    yield return new Cut{A=first,B=end,Use=c.Use,Certain=c.Certain,Manual=c.Manual,Track=track,Mute=mute,
     Label=(mute?"Mute T"+(track+1):"Cut all")+"   ·   "+c.Label};
   }
   first=end;
  }
 }
 static List<int[]> Union(IEnumerable<int[]> spans){
  var result=new List<int[]>();
  foreach(var x in spans.OrderBy(v=>v[0])){
   if(x[0]>=x[1])continue;
   if(result.Count>0&&result.Last()[1]>=x[0])result.Last()[1]=Math.Max(result.Last()[1],x[1]);
   else result.Add(x);
  }
  return result;
 }
 // Balanced tree avoids long linear FFmpeg expressions for long voiceovers.
 static string Inside(List<int[]> s,int a,int b){
  if(b<=a)return "0";
  if(b==a+1)return "between(n,"+s[a][0]+","+(s[a][1]-1)+")";
  int mid=(a+b)/2;
  return "if(lt(n,"+s[mid][0]+"),"+Inside(s,a,mid)+","+Inside(s,mid,b)+")";
 }
 static string Mask(List<int[]> s){return Inside(s,0,s.Count);}
 public List<int[]> Shared(){
  var force=Union(cuts.Where(c=>c.Use&&c.Mute&&c.Manual).Select(c=>new[]{c.A,c.B}));
  var ranges=Union(cuts.Where(c=>c.Use&&!c.Mute).Select(c=>new[]{c.A,c.B}));
  if(force.Count==0)return Combined(ranges);
  var keptCuts=new List<int[]>();int j=0;
  foreach(var r in ranges){
   int pos=r[0];
   while(j<force.Count&&force[j][1]<=pos)j++;
   for(int k=j;k<force.Count&&force[k][0]<r[1];k++){
    if(pos<force[k][0])keptCuts.Add(new[]{pos,force[k][0]});
    pos=Math.Max(pos,force[k][1]);
   }
   if(pos<r[1])keptCuts.Add(new[]{pos,r[1]});
  }
  return Combined(keptCuts);
 }
 List<int[]> DroppedFrames(){
  double fps=Video.Fps;
  return Union(Shared().Select(c=>new[]{(int)Math.Ceiling((c[0]-(Deleted.Count>0?.5:0))*fps/1000),(int)Math.Floor((c[1]+(Deleted.Count>0?.5:0))*fps/1000)}).Where(r=>r[1]>r[0]));
 }
 public List<int[]> SkipTimes(){
  if(Video==null)return Shared();
  return DroppedFrames().Select(d=>new[]{(int)Math.Round(d[0]*1000.0/Video.Fps),(int)Math.Round(d[1]*1000.0/Video.Fps)}).ToList();
 }
 public int RemovedTime(){
  if(Video==null)return Removed();
  return (int)Math.Round(DroppedFrames().Sum(d=>d[1]-d[0])*1000.0/Video.Fps);
 }
 // Limit decoded samples before mixing. A final partial video frame and
 // codec padding must never let a fragment of discarded speech through.
 static string AudioBoundary(int ms,bool soften){
  long samples=Math.Max(0L,48L*ms);
  string limit=",atrim=end_sample="+samples;
  if(!soften||samples<2)return limit;
  long fade=Math.Min(192,samples);
  return limit+",afade=t=out:ss="+(samples-fade)+":ns="+fade;
 }
 int TailCut(){
  if(ManualLoad||Video==null)return -1;
  var last=Shared().LastOrDefault();
  return last!=null&&last[1]>=Math.Min(Video.Duration,duration)?last[0]:-1;
 }
 string TrimTail(int tail,int from,int end){
  if(tail<0||end<=tail)return "";
  return AudioBoundary(Math.Max(0,tail-from),true);
 }
 int Timing(bool original,out List<int[]> drop,out List<int[]> gaps){
  double fps=Video.Fps;drop=original?new List<int[]>():DroppedFrames();
  if(Removed()>=duration&&!original)throw new Exception("No audio remains. Restore a section before exporting.");
  // Snap video cuts inward. Round cumulative audio removal to a 5 ms block so drift stays bounded.
  int total=0,blocks=0;gaps=new List<int[]>();
  foreach(var d in drop){
   int first=(int)Math.Round(d[0]*200/fps);total+=d[1]-d[0];
   int next=(int)Math.Round(total*200/fps);
   gaps.Add(new[]{first,first+next-blocks});blocks=next;
  }
  return total;
 }
 public void MovieExport(string dest,bool preview=false,bool audio=false,bool original=false,bool share=false,bool compound=false,Movie output=null){
  RenderDevice="";var m=output??Video;double fps=m.Fps;
  var edits=cuts.Where(c=>c.Use&&!original).ToList();
  List<int[]> drop,gaps;int total=Timing(original,out drop,out gaps);
  var graph=new List<string>();var maps=new StringBuilder();bool mix=share||m.Mix||preview||audio;
  bool stems=!compound&&!share&&!preview&&!audio;
  var tracks=m.Tracks.Where(i=>m.Roles[i]!=Role.Exclude).ToList();
  if(!original&&BaseFrame!=null&&tracks.Any(BaseFrame.HasStream))tracks.RemoveAll(i=>!BaseFrame.HasStream(i));
  int tail=original?-1:TailCut();
  int project=original?m.Duration:ProjectEnd;
  var overlays=original?new List<Placement>():TimelineLayers(0,project).Where(p=>!p.VideoRemoved||p.HasSound).ToList();
  if(audio)overlays.RemoveAll(p=>!p.HasSound);
  int soundCount=overlays.Count(p=>p.HasSound);
  int elapsed;
  var extras=original?new List<Addition>():Sequence(0,out elapsed);
  bool splice=extras.Any(c=>!c.Music);
  bool combine=extras.Count>0||soundCount>0||mix&&tracks.Count>1;
  bool captioned=!original&&!audio&&WriteSubtitles();
  bool copy=!m.CustomFormat&&!ManualLoad&&!captioned&&!share&&!splice&&!Transformed&&overlays.Count==0&&m.CanCopy&&m.Lossless&&!preview&&!audio&&drop.Count==0;
  if(copy)maps.Append(" -map 0:v:0");
  else if(!audio){
   string vf=drop.Count==0?"null":"select='not("+Mask(drop)+")',setpts=round(N/"+fps.ToString("R",CultureInfo.InvariantCulture)+"/TB)";
   if(captioned)vf="ass=filename=captions.ass"+(compound?":alpha=1":"")+","+vf;
   graph.Add((original?"[0:v:0]":Scene(overlays,0,false,compound))+vf+(share?",pad=ceil(iw/2)*2:ceil(ih/2)*2":"")+(preview?",scale=-2:540":"")+"[v]");
   maps.Append(" -map [v]");
  }
  if(combine)maps.Append(" -map [mix] -metadata:s:a:0 handler_name=KollCut_Mix");
  int stream=combine?1:0;
  foreach(int i in tracks){
   string chain="[0:a:"+i+"]aresample=48000:async=1:first_pts=0"+TrimTail(tail,0,project);
   {
    if(ManualLoad&&!original)chain="anullsrc=r=48000:cl=stereo,atrim=end_sample="+((long)project*48);
    else if(project>m.Duration)chain+=",apad,atrim=end_sample="+((long)project*48);
    else if(!original)chain+=",atrim=end_sample="+((long)project*48);
    if(!original&&GainAt(i)!=0)chain+=",volume="+GainAt(i)+"dB";
    if(!original)chain+=AudioCurve.Filter(MainFx(i),0,duration);
    if(Muted.Contains(i)||!original&&BaseFrame!=null&&!BaseFrame.HasStream(i))chain+=",volume=0";
    var mute=Union(edits.Where(c=>c.Track==i&&c.Mute).Select(c=>new[]{c.A,c.B}));
    if(mute.Count>0)chain+=",asetnsamples=n=48:p=0,volume=0:enable='"+Mask(mute)+"'";
   }
   if(gaps.Count>0)chain+=",asetnsamples=n=240:p=0,aselect='not("+Mask(gaps)+")',asetpts=N/SR/TB";
   if(combine)chain+=(stems?",asplit=2[a"+i+"]":"")+"[m"+i+"]";
   else chain+="[a"+i+"]";
   if(stems||!combine)maps.Append(" -map [a"+i+"] -metadata:s:a:"+(stream++)+" handler_name=Track_"+(i+1)+"_"+m.Roles[i]);
   graph.Add(chain);
  }
  if(combine){
   var labels=tracks.Select(i=>"[m"+i+"]").ToList();
   for(int k=0;k<overlays.Count;k++){
    var p=overlays[k];if(!p.HasSound)continue;
    string tag="[extra"+k+"]";labels.Add(tag);
    graph.Add(LayerAudio(p,k+1,0,project,gaps,0)+(stems?",asplit=2[stem"+k+"]":"")+tag);
    if(stems)maps.Append(" -map [stem"+k+"] -metadata:s:a:"+(stream++)+" handler_name=Overlay_"+(k+1));
   }
   if(extras.Count>0)for(int j=0;j<labels.Count;j++){
    graph.Add(labels[j]+"aformat=sample_fmts=fltp:channel_layouts=stereo[match"+j+"]");labels[j]="[match"+j+"]";
   }
   graph.Add(String.Concat(labels)+"amix=inputs="+labels.Count+":duration=longest:normalize=0,alimiter=limit=0.98:level=0:latency=1[mix]");
  }
  if(extras.Count>0){
   int first=overlays.Count+1;
   if(splice&&!audio){
    graph[0]=graph[0].Replace("[v]","[sourceV]");
    // Concat can emit a frame exactly at the exclusive end of the project.
    int endMs=project+ExtraTime-(int)Math.Round(total*1000.0/fps);
    graph.Add(Assemble(extras,first,true,"[sourceV]","[spliced]","vid")+";[spliced]trim=end="+Sec(endMs)+"[v]");
   }
   int mixLine=graph.FindIndex(line=>line.EndsWith("[mix]"));
   graph[mixLine]=graph[mixLine].Replace("[mix]","[sourceMix]");
   graph.Add(Assemble(extras,first,false,"[sourceMix]","[mix]","sum"));
   if(stems&&splice){
    var names=tracks.Select(i=>"a"+i).Concat(Enumerable.Range(0,overlays.Count).Where(i=>overlays[i].HasSound).Select(i=>"stem"+i));
    foreach(string name in names){
     string label="["+name+"]",renamed="[raw"+name+"]";
     int idx=graph.FindIndex(line=>line.Contains(label));
     graph[idx]=graph[idx].Replace(label,renamed);
     graph.Add(Assemble(extras,first,false,renamed,label,name,true));
    }
   }
  }
  bool convertRate=!audio&&!original&&m.OutputRate>0&&!compound;
  if(convertRate){
   int v=graph.FindIndex(line=>line.EndsWith("[v]"));
   graph[v]=graph[v].Substring(0,graph[v].Length-3)+",fps="+m.OutputRate.ToString("0.###",CultureInfo.InvariantCulture)+"[v]";
  }
  File.WriteAllText(Path.Combine(dir,"edit.ffgraph"),String.Join(";\n",graph),new UTF8Encoding(false));
  string suffix=" -movie_timescale 90000 -fps_mode passthrough -f mp4";
  // setpts can leave the last frame with a zero duration after a cut.
  // 120 kHz represents common integer and 1000/1001 OBS rates exactly.
  if(!audio&&!convertRate&&!copy&&drop.Count>0&&Math.Abs(120000/fps-Math.Round(120000/fps))<0.0001)
   suffix=" -video_track_timescale 120000 -bsf:v setts=pts=PTS:dts=DTS:duration=round(1/(TB*"+fps.ToString("R",CultureInfo.InvariantCulture)+"))"+suffix;
  string lossless="-c:v libx265 -preset ultrafast -x265-params lossless=1:log-level=error:rc-lookahead=0:min-cu-size=32:ctu=32:merange=8:rd=1:frame-threads="+Math.Max(1,Math.Min(5,Environment.ProcessorCount/2))+" -tag:v hvc1 -bf 0 -use_editlist 0 -c:a alac";
  string codec=audio?"-ac 2 -c:a pcm_s16le -f wav":(preview||(!m.Lossless&&!m.AmdHevc)?
    "-c:v libx264 -preset veryfast -crf "+(preview?"23":"15")+" -pix_fmt yuv420p -c:a aac -b:a 256k":lossless)+suffix;
  string input=" -i "+Q(m.Path)+LayerInputs(overlays,0)+ExtraInputs(extras)+" -filter_complex_script edit.ffgraph "+maps+" ";
  int expected=Math.Max(1,project+(original?0:ExtraTime)-(int)Math.Round(total*1000.0/fps));
  if(compound){
   Stage("Building editable clip",expected);
   Run("ffmpeg.exe","-v error -nostdin -n"+input+" -t "+expected+"ms -c:v ffv1 -level 3 -g 1 -pix_fmt yuva420p -c:a pcm_s16le -ac 2 -f matroska "+Q(dest));
   return;
  }
  if(share){SharingExport(dest,input,suffix,expected,graph);return;}
  if(!preview&&!audio&&(copy||m.AmdHevc||m.Amd&&!m.Lossless)){
   string fast=copy?"-c:v copy -c:a alac":m.AmdHevc?
    "-c:v hevc_amf -quality quality -rc cqp -qp_i 0 -qp_p 0 -tag:v hvc1 -bf 0 -use_editlist 0 -c:a alac":
    "-c:v h264_amf -quality quality -rc cqp -qp_i 15 -qp_p 16 -qp_b 17 -c:a aac -b:a 256k";
   Stage(copy?"Copying video · processing audio":m.AmdHevc?"Exporting MP4 · AMD HEVC":"Exporting MP4 · AMD H.264",expected);
   try{
    string sourceInput=input;
    if(!copy){
     var device=EncoderDevice.Detect("AMD");
     if(device==null)throw new IOException("No dedicated AMD encoder is available.");
     sourceInput=UploadInput(input,graph,device);RenderDevice=device.Name;
     Stage((m.AmdHevc?"HEVC · ":"H.264 · ")+RenderDevice,expected);
    }
    Run("ffmpeg.exe","-v error -nostdin -n"+sourceInput+fast+suffix+" "+Q(dest));
    return;
   }catch(IOException){
    if(!dest.EndsWith(".part")||Job==null||Job.Cancelled)throw;
    if(File.Exists(dest))File.Delete(dest);
    Job.Fallback=true;RenderDevice="CPU fallback";
   }
  }
  Stage(Job!=null&&Job.Fallback?"Retrying MP4 · CPU":"Exporting MP4 · CPU",expected);
  Run("ffmpeg.exe","-v error -nostdin -n"+input+codec+" "+Q(dest));
 }
 public string MoviePreview(bool audio,bool original){
  var f=Path.Combine(dir,Guid.NewGuid()+(audio?".wav":".mp4"));
  MovieExport(f,true,audio,original);return f;
 }
}
