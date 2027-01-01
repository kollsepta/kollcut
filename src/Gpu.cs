using System;
using System.Diagnostics;
using System.IO;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
public partial class Engine {
 public static bool UseVulkan=!Compatibility.Portable;
 public string Backend="CPU";
 sealed class Worker:IDisposable {
  Process proc;
  public Worker(string model,string pcm,string language="en"){
   string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"engine\vulkan\Worker.exe");
   proc=Process.Start(new ProcessStartInfo(exe,Q(model)+" "+Q(pcm)+" "+language){
    StandardOutputEncoding=System.Text.Encoding.UTF8,WorkingDirectory=Path.GetDirectoryName(exe),RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true
   });
   proc.StandardError.ReadToEndAsync();
  }
  public Transcript Decode(int start,int length,Action<int> progress){
   proc.StandardInput.WriteLine(start+" "+length);proc.StandardInput.Flush();
   var timer=Stopwatch.StartNew();int pc=0;
   while(true){
    var read=proc.StandardOutput.ReadLineAsync();
    while(!read.Wait(100)){progress(pc);if(timer.Elapsed.TotalSeconds>180)throw new TimeoutException();}
    var line=read.Result;if(line==null)throw new IOException("Vulkan worker stopped");
    if(line.StartsWith("progress ")){int.TryParse(line.Substring(9),out pc);progress(pc);timer.Restart();continue;}
    var t=new JavaScriptSerializer().Deserialize<Transcript>(line);
    if(t==null||t.transcription==null)throw new IOException("Missing recognition result");return t;
   }
  }
  public void Dispose(){try{proc.StandardInput.Close();if(!proc.WaitForExit(200))proc.Kill();}catch(Exception){}finally{proc.Dispose();}}
 }
}
