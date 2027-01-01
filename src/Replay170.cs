using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

internal enum ReplayKind { Freeze,Reverse,Subject }
public partial class Engine {
 const string Archive170=" -c:v ffv1 -level 3 -pix_fmt yuva420p -c:a pcm_s16le ";
 // Render in source coordinates, before placement. This preserves privacy edits
 // and clip captions and leaves the new layer independently movable.
 internal Asset Replay(Placement original,int offset,int length,ReplayKind kind,bool audio,string folder,string model){
  var p=original.Copy();p.At=0;p.Offset+=offset;p.Length=length;p.Conformed=false;p.Reflow(new List<int[]>());
  bool freeze=kind==ReplayKind.Freeze;
  int start=p.Item.Image?0:p.MediaAt(0);
  string source=Q(p.Item.File);
  Directory.CreateDirectory(folder);
  string path=Path.Combine(folder,Guid.NewGuid().ToString("N")+(freeze?".png":".mkv"));
  var name=(freeze?"Freeze":kind==ReplayKind.Reverse?"Reverse":"Subject")+" · "+p.Item.Name;
  try{
   string vf=p.LookFilter(start,0,freeze)+ClipSubtitleFilter(p,start);
   if(freeze){
    Stage("Capturing frame");
    Run("ffmpeg.exe","-v error -nostdin -n -ss "+start+"ms -i "+source+" -an -vf "+Q(vf+"format=rgba")+" -frames:v 1 "+Q(path));
    return new Asset(path,null,true){Name=name};
   }
   double fps=p.Item.Media.Fps;
   string rate=Number(fps);
   string graph="[0:v]"+vf+ReviewedFilter(p,0,true)+"settb=AVTB,setpts=(PTS-STARTPTS)/"+Number(p.Speed)+",fps="+rate+
    ",tpad=stop_mode=clone:stop_duration=1,trim=duration="+Sec(length)+"[v];";
   if(audio&&p.HasSound)graph+=LayerAudio(p,0,0,length,new List<int[]>(),0)+",aformat=channel_layouts=stereo[a]";
   else graph+="anullsrc=r=48000:cl=stereo,atrim=duration="+Sec(length)+"[a]";
   Stage("Preparing "+name,length);
   File.WriteAllText(Path.Combine(dir,"take.ffgraph"),graph,new UTF8Encoding(false));
   Run("ffmpeg.exe","-v error -nostdin -n"+LayerInputs(new List<Placement>{p},0)+" -filter_complex_script take.ffgraph -map [v] -map [a]"+Archive170+"take.mkv");
   if(kind==ReplayKind.Reverse)ReverseTake(path,length,fps,p.Item.Width,p.Item.Height);
   else CutoutTake(path,length,fps,p.Item.Width,p.Item.Height,model);
   var media=Movie.Read(path);
   if(media.Duration<1||media.Roles.Length!=1)throw new IOException("Could not verify generated clip.");
   media.Duration=length;
   return new Asset(path,media,false){Name=name};
  }catch{if(File.Exists(path))File.Delete(path);throw;}
 }
 void ReverseTake(string path,int length,double fps,int w,int h){
  // Bound FFmpeg's reverse frame buffer even on long high-resolution clips.
  int frames=Math.Max(1,(int)Math.Round(length*fps/1000));
  int chunk=(int)Math.Max(1,Math.Min(5*fps,192000000L/(4L*w*h)));
  var files=new List<string>();
  for(int right=frames;right>0;){
   int left=Math.Max(0,right-chunk);
   double a=left/fps,b=right==frames?length*.001:right/fps;
   string name="back"+files.Count+".mkv";
   Stage("Reversing section "+(files.Count+1)+" of "+((frames+chunk-1)/chunk),(int)((b-a)*1000));
   Run("ffmpeg.exe","-v error -nostdin -n -ss "+Number(a)+" -t "+Number(b-a)+" -i take.mkv -vf reverse -af areverse"+Archive170+name);
   files.Add("file "+name);right=left;
  }
  File.WriteAllLines(Path.Combine(dir,"parts.txt"),files,new UTF8Encoding(false));
  Stage("Joining reversed sections",length);
  Run("ffmpeg.exe","-v error -nostdin -n -f concat -safe 1 -i parts.txt -c copy "+Q(path));
 }
 void CutoutTake(string path,int length,double fps,int w,int h,string model){
  Stage("Isolating subject locally");
  var si=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),
   "-v error -nostdin -i take.mkv -an -vf scale=320:320 -fps_mode passthrough -pix_fmt rgb24 -f rawvideo pipe:1"){
    WorkingDirectory=dir,RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
  using(var net=new Subject170(model))
  using(var file=File.Create(Path.Combine(dir,"subject.gray")))
  using(var child=Process.Start(si)){
   var error=child.StandardError.ReadToEndAsync();
   var rgb=new byte[Subject170.N*3];var mask=new byte[Subject170.N];
   int count=0;var stream=child.StandardOutput.BaseStream;
   try{
    while(true){
     if(Job!=null)Job.Check();
     int n=0;
     while(n<rgb.Length){int read=stream.Read(rgb,n,rgb.Length-n);if(read==0)break;n+=read;}
     if(n==0)break;if(n!=rgb.Length)throw new IOException("Incomplete frame.");
     net.Predict(rgb,mask,count>0);file.Write(mask,0,mask.Length);
     count++;Report(count,Math.Max(1,(long)Math.Round(length*fps/1000)));
    }
    child.WaitForExit();if(child.ExitCode!=0||count==0)throw new IOException("Could not read frames. "+error.Result);
   }finally{if(!child.HasExited)try{child.Kill();}catch(InvalidOperationException){}}
  }
  Stage("Saving transparent clip",length);
  string graph="[1:v]scale="+w+":"+h+":flags=bicubic,gblur=sigma=0.8[m];[0:v]format=yuva420p,split[fg][copy];[copy]alphaextract[old];[old][m]blend=all_mode=multiply[alpha];[fg][alpha]alphamerge[v]";
  Run("ffmpeg.exe","-v error -nostdin -n -i take.mkv -f rawvideo -pixel_format gray -video_size 320x320 -framerate "+Number(fps)+" -i subject.gray -filter_complex "+Q(graph)+" -map [v] -map 0:a"+Archive170+Q(path));
 }
}
partial class Studio {
 // Extract Main from its edited clock so reversing cannot reveal discarded takes.
 internal static Placement EditedTake(Placement original,List<int[]> gaps,List<Cut> cuts,int from,int to){
  var take=original.Copy();
  take.Review=new SourceReview{Gaps=gaps.Select(g=>new[]{g[0],g[1]}).ToArray(),
   Decisions=cuts.ToArray(),Settings=original.Item.Media,End=original.Item.Media.Duration};
  var map=take.Review.Map;
  take.Offset=map.Display(from);take.Length=map.Display(to)-take.Offset;
  take.At=map.Source(take.Offset);take.Conformed=true;
  return take;
 }
 async void ReplayDialog(Placement p,ReplayKind kind){
  if(busy||p.Item.Image||p.VideoRemoved)return;
  Stop();
  bool mainLayer=p==engine.BaseFrame,freeze=kind==ReplayKind.Freeze,subject=kind==ReplayKind.Subject;
  int at=CurrentTime();
  int length=mainLayer?movie.Duration:p.Length;
  int start=Math.Max(0,Math.Min(length-1,p.Local(at))),end=length;
  if(!freeze){
   if(!mainLayer&&marked==p&&markB>markA){start=p.Local(markA);end=p.Local(markB);}
   else if(mainLayer&&selection!=null&&selection.Label=="Range"){start=selection.A;end=selection.B;}
   else if(mainLayer)end=Math.Min(length,start+5000);
   else start=0;
  }
  string title=freeze?"Freeze frame":subject?"Isolate subject":"Reverse clip";
  bool audio=false;
  if(length<1)return;
  using(var f=ToolBox(title,344)){
   var begin=ValueBox(f,mainLayer?"Start on Main (source seconds)":"Start within clip (seconds)",20,start*.001,0,(length-1)*.001,3);
   var span=ValueBox(f,freeze?"Hold for (seconds)":"Duration (seconds)",61,freeze?3:Math.Max(.05,(end-start)*.001),.04,freeze?3600:Math.Max(.04,length*.001),3);
   var sound=PutTool(f,new CheckBox{Text=subject?"Include audio in the new clip":"Include reversed audio",Visible=!freeze,Enabled=p.HasSound||mainLayer},22,104,448);
   HelpLine(f,freeze?"Adds a still above the video. The original picture and audio continue underneath. Trim or move the still like any other image.":
    subject?"Creates a movable transparent copy. Move it over another background to see the isolation. Works best on one prominent subject.":"Adds a reversed copy above the original. Original audio keeps playing. Choose reversed audio only if you want to hear both.",144,66);
   HelpLine(f,subject&&!File.Exists(Subject170.Model)?"Apply downloads the optional U²-Net model (about 5 MB) from GitHub. All frames stay on your computer.":"The new clip uses local storage. Main skips stay in place. Choose a short range to save processing time and disk space.",216,59);
   Action limit=()=>{if(!freeze)span.Maximum=Math.Max(.04m,length/1000m-begin.Value);};
   begin.ValueChanged+=delegate{limit();};limit();
   Action valid=()=>{
    var ok=(Button)f.AcceptButton;
    ok.Enabled=freeze||begin.Value+span.Value<=length/1000m&&span.Value*1000>=Math.Ceiling(1000m/(decimal)p.Item.Media.Fps);
   };
   begin.ValueChanged+=delegate{valid();};span.ValueChanged+=delegate{valid();};valid();
   if(!Accept(f))return;
   start=(int)(begin.Value*1000);end=start+(int)(span.Value*1000);audio=sound.Checked;
   if(!freeze&&(end>length||end-start<Math.Ceiling(1000/p.Item.Media.Fps))){status.Text="Choose a duration that fits inside the source.";return;}
  }
  int outputAt=p.At+start;
  if(p.TimingMap!=null)outputAt=p.TimingMap.Source(outputAt);
  var piece=p.Copy();
  if(mainLayer)piece.SetEnabled(movie.Tracks.Where(i=>movie.Roles[i]!=Role.Exclude&&!main.Mutes.Contains(i)&&piece.HasStream(i)));
  int lengthOut=end-start,sourceOffset=start;
  if(mainLayer&&!freeze){
   piece=EditedTake(piece,skipTimes,engine.cuts,start,end);
   lengthOut=piece.Length;sourceOffset=0;outputAt=piece.At;
   if(lengthOut<Math.Ceiling(1000/movie.Fps)){status.Text="Choose a range with at least one kept frame.";return;}
  }
  Asset result=null;
  using(var worker=new Engine{Video=movie,duration=movie.Duration}){
   busy=true;Enable();BeginJob(worker,title);
   try{
    if(subject&&!File.Exists(Subject170.Model)){job.NextStage("Downloading isolation model");await Subject170.Install(job);}
    job.Check();
    var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Effects");
    result=await Task.Run(()=>worker.Replay(piece,sourceOffset,lengthOut,kind,audio,folder,Subject170.Model));
    job.Check();
   }catch(OperationCanceledException){status.Text="Cancelled. Original footage kept.";return;}
   catch(Exception ex){Error(ex);return;}
   finally{EndJob(worker);busy=false;Enable();}
  }
  Remember(title);
  var layer=new Placement{At=outputAt,Item=result,Length=lengthOut,Sound=audio&&result.Media!=null?0:-1,
   Conformed=piece.Conformed,LaneIndex=visualCount++,Left=p.Left,Top=p.Top,Right=p.Right,Bottom=p.Bottom,
   Radius=p.Radius,Opacity=p.Opacity,Key=p.Key,KeyColor=p.KeyColor,Tolerance=p.Tolerance,Softness=p.Softness};
  layer.SetPose(p.AtTime(start));layer.Reflow(skipTimes);
  assets.Add(result);placements.Add(layer);FocusLayer(layer);Arrange();
  status.Text=title+" added on a new track. Move or trim the copy independently.";
 }
}
