using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

public class MediaJob {
 public volatile bool Cancelled,Fallback;
 public volatile int Percent=-1;
 public volatile string Device="CPU";
 public volatile string Speed="—",Fps="—";
 public volatile int StageNumber,Sound=-1,Total,Duration;
 public volatile string Previous="";
 public long OutputBytes;
 public void NextStage(string name){
  if(StageNumber>0)Previous=Name;Name=name;Percent=-1;Speed=Fps="—";System.Threading.Interlocked.Exchange(ref OutputBytes,0);StageNumber++;
 }
 public volatile string Name="Starting…";
 public void Check(){if(Cancelled)throw new OperationCanceledException();}
}
public partial class Engine {
 public MediaJob Job;
 int LengthMs,stageDuration;
 string TrackPrefix="";
 void Stage(string text,int ms=0){
  stageDuration=ms;if(Job!=null)Job.Device="CPU";if(Job==null)return;Job.Check();Job.NextStage(TrackPrefix+text);
 }
 void Report(long value,long total){
  if(Job==null)return;Job.Check();if(total>0)Job.Percent=(int)Math.Min(99,100L*value/total);
 }
 static int ProbeTime(string path){
  var si=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),"-hide_banner -nostdin -i "+Q(path)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
  using(var p=Process.Start(si)){
   var m=Regex.Match(p.StandardError.ReadToEnd(),@"Duration: (\d+):(\d+):(\d+)\.(\d\d)");
   if(!m.Success)return 0;
   return int.Parse(m.Groups[1].Value)*3600000+int.Parse(m.Groups[2].Value)*60000+int.Parse(m.Groups[3].Value)*1000+int.Parse(m.Groups[4].Value)*10;
  }
 }
 void Run(string file,string args){
  if(Job!=null)Job.Check();
  var si=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file),"-nostats -progress pipe:1 "+args){
   WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true
  };
  using(var p=Process.Start(si)){
   var error=p.StandardError.ReadToEndAsync();
   var clock=Stopwatch.StartNew();
   var reader=Task.Run(()=>{string line;long frames=0;
    while((line=p.StandardOutput.ReadLine())!=null){
     if(Job==null)continue;
     long size;
     if(line.StartsWith("speed="))Job.Speed=line.Substring(6).Trim();
     if(line.StartsWith("frame="))long.TryParse(line.Substring(6),out frames);
     if(line.StartsWith("fps=")){
      Job.Fps=line.Substring(4).Trim();
      if(Job.Fps=="0.00"||Job.Fps=="0")Job.Fps=frames>0?(frames/Math.Max(.01,clock.Elapsed.TotalSeconds)).ToString("0.#"):"—";
     }
     if(line.StartsWith("total_size=")&&long.TryParse(line.Substring(11),out size))System.Threading.Interlocked.Exchange(ref Job.OutputBytes,size);
     long us;if(Job!=null&&!Job.Cancelled&&stageDuration>0&&line.StartsWith("out_time_us=")&&long.TryParse(line.Substring(12),out us))
      Job.Percent=(int)Math.Max(0,Math.Min(99,us/(10L*stageDuration)));
    }
   });
   while(!p.WaitForExit(80))if(Job!=null&&Job.Cancelled){try{p.Kill();}catch(InvalidOperationException){}p.WaitForExit();break;}
   reader.Wait();string message=error.Result;
   if(Job!=null)Job.Check();
   if(p.ExitCode!=0)throw new IOException(file+" failed. "+message.Substring(Math.Max(0,message.Length-400)));
  }
 }
}
partial class Studio {
 MediaJob job;
 Timer ticker=new Timer{Interval=100};
 Panel meter=new WavePanel();
 Button cancelJob;
 Form progressBox;
 Label detail,overall,stage,percent,elapsed,estimate,stats;
 Stopwatch jobWatch=new Stopwatch(),phase=new Stopwatch();
 int currentStage;
 void SetupJobs(){
  progressBox=new EditorDialog{Text="KollCut",BackColor=Surface.Tile,ForeColor=Color.White,Font=Font,ClientSize=new Size(510,310),ShowInTaskbar=false,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
  Func<int,int,int,int,Label> label=(x,y,width,size)=>{
   var l=new Label{AutoEllipsis=true,Font=new Font("Segoe UI",size),ForeColor=dim};
   l.SetBounds(x,y,width,32);progressBox.Controls.Add(l);return l;
  };
  stage=label(22,18,390,13);stage.ForeColor=Color.White;
  percent=label(410,18,76,13);percent.ForeColor=mint;percent.TextAlign=ContentAlignment.TopRight;
  elapsed=label(22,84,190,10);estimate=label(210,84,282,10);estimate.TextAlign=ContentAlignment.TopRight;
  stats=label(22,122,470,10);
  detail=label(22,160,470,10);overall=label(22,198,470,10);overall.ForeColor=mint;
  meter.SetBounds(25,60,460,10);progressBox.Controls.Add(meter);
  cancelJob=new ActionButton{Text="Cancel",BackColor=panel,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
  cancelJob.SetBounds(368,248,118,38);progressBox.Controls.Add(cancelJob);
  DarkFrame(progressBox);progressBox.Icon=Icon;
  cancelJob.Click+=delegate{if(job!=null){job.Cancelled=true;cancelJob.Enabled=false;}};
  progressBox.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(job!=null){e.Cancel=true;cancelJob.PerformClick();}};
  meter.Paint+=delegate(object sender,PaintEventArgs e){
   if(job==null)return;
   int pc=job.Percent,w=meter.Width;
   e.Graphics.Clear(Surface.Edge);
   using(var fill=new SolidBrush(mint)){
    if(pc>=0)e.Graphics.FillRectangle(fill,0,0,w*pc/100,meter.Height);
    else e.Graphics.FillRectangle(fill,(Environment.TickCount&int.MaxValue)/5%(w+60)-60,0,60,meter.Height);
   }
  };
  ticker.Tick+=delegate{RefreshProgress();};
  FormClosed+=delegate{ticker.Dispose();progressBox.Dispose();};
 }
 void RefreshProgress(){
  if(job==null)return;
  if(currentStage!=job.StageNumber){currentStage=job.StageNumber;phase.Restart();}
  int pc=job.Percent;
  stage.Text=job.Cancelled?"Cancelling…":job.Name;
  percent.Text=pc<0?"":pc+"%";
  elapsed.Text="Elapsed   "+jobWatch.Elapsed.ToString(@"hh\:mm\:ss");
  bool render=progressBox.Text.Contains("Export")||progressBox.Text.Contains("Building editable clip")||progressBox.Text.Contains("Reverse clip")||progressBox.Text.Contains("Freeze frame")||progressBox.Text.Contains("Isolate subject");
  string eta=pc>=2&&pc<99&&phase.Elapsed.TotalSeconds>=2?
   TimeSpan.FromSeconds(phase.Elapsed.TotalSeconds*(100-pc)/pc).ToString(@"hh\:mm\:ss"):"—";
  estimate.Text=(render?"Est. remaining   ":"Est. left in stage   ")+eta;
  long bytes=System.Threading.Interlocked.Read(ref job.OutputBytes);
  stats.Text=job.Name=="Isolating subject locally"?"Local subject isolation    ·    U²-Net    ·    CPU":render&&movie!=null?String.Format("{0} FPS     ·     {1} speed     ·     {2:0.0} MB written",job.Fps,job.Speed,bytes/1000000.0):
   render?"Writing uncompressed audio":job.Device+"   ·   "+Engine.ModelName+"   ·   "+AnalysisLabels[Engine.AnalysisMode];
  detail.Text=job.Sound>=0?"Sound classifier    "+job.Sound+"%     ·     Current stage    "+Math.Max(0,pc)+"%":job.Previous==""?"":"Completed    "+job.Previous;
  double factor=job.Duration*.001*Math.Max(0,pc)/100/Math.Max(.01,phase.Elapsed.TotalSeconds);
  string speed=pc>0&&phase.Elapsed.TotalSeconds>=1&&(stage.Text.Contains("Whisper")||stage.Text.Contains("Timing words"))?"     ·     "+factor.ToString("0.0")+"× real time":"";
  overall.Text=render?(job.Fallback?"CPU fallback":"Encoding output"):job.Total<=0?"Preparing media":"Estimated overall    "+Math.Min(99,(100*(job.StageNumber-1)+Math.Max(0,pc))/job.Total)+"%    ·    "+job.StageNumber+" / "+job.Total+" stages"+speed;
  meter.Invalidate();
 }
 void BeginJob(Engine e,string title){
  job=e.Job=new MediaJob();cancelJob.Enabled=true;
  currentStage=-1;jobWatch.Restart();progressBox.Text="KollCut   /   "+title;
  RefreshProgress();ticker.Start();status.Text=title+"…";
  progressBox.StartPosition=FormStartPosition.Manual;
  progressBox.Location=new Point(Left+(Width-progressBox.Width)/2,Top+(Height-progressBox.Height)/2);
  progressBox.Opacity=Opacity==0?0:1;progressBox.Show(this);
 }
 void EndJob(Engine e){
  ticker.Stop();e.Job=null;job=null;progressBox.Hide();jobWatch.Stop();
 }
}
