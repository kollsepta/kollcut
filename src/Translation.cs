using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Collections.Generic;

public static class Translator {
 static string Home{get{return Path.Combine(Lingua.Root,"qwen-b8500");}}
 public static string Model{get{return Path.Combine(Home,"model.gguf");}}
 static string Tool{get{return Path.Combine(Home,"runtime","llama-completion.exe");}}
 public static bool Ready{get{return File.Exists(Tool)&&File.Exists(Model)&&new FileInfo(Model).Length==1117320736;}}
 const string runtimeHash="a23f493d8dd06de7032af0630f609b0356e7505c6597aa0bcfa06a632f6c2777";
 const string modelHash="6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e";
 static async Task Fetch(string url,string dest,string hash,IProgress<string> progress,CancellationToken cancel){
  var tmp=dest+"."+Guid.NewGuid().ToString("N")+".part";
  try{
   using(var web=new WebClient()){
    web.Headers[HttpRequestHeader.UserAgent]="KollCut/1.7.1";
    int last=-1;web.DownloadProgressChanged+=(s,e)=>{int mb=(int)(e.BytesReceived/1000000);if(mb!=last){last=mb;progress.Report(Path.GetFileName(dest)+"   ·   "+mb+" MB downloaded");}};
    using(cancel.Register(web.CancelAsync)){cancel.ThrowIfCancellationRequested();await web.DownloadFileTaskAsync(new Uri(url),tmp);}
   }
   progress.Report("Verifying "+Path.GetFileName(dest));
   await Task.Run(()=>{using(var h=SHA256.Create())using(var f=File.OpenRead(tmp))
    if(BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()!=hash)throw new IOException("Download verification failed. Please retry.");});
   cancel.ThrowIfCancellationRequested();
   if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static async Task Install(IProgress<string> progress,CancellationToken cancel){
  ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
  Directory.CreateDirectory(Home);
  string zip=Path.Combine(Home,"runtime.zip");
  if(!File.Exists(Tool)){
   await Fetch("https://github.com/ggml-org/llama.cpp/releases/download/b8500/llama-b8500-bin-win-cpu-x64.zip",zip,runtimeHash,progress,cancel);
   await Task.Run(()=>{
    string temp=Path.Combine(Home,Guid.NewGuid().ToString("N"));
    ZipFile.ExtractToDirectory(zip,temp);
    if(!File.Exists(Path.Combine(temp,"llama-completion.exe")))throw new IOException("Incomplete translation runtime.");
    Directory.Move(temp,Path.GetDirectoryName(Tool));File.Delete(zip);
   });
  }
  await Fetch("https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/main/qwen2.5-1.5b-instruct-q4_k_m.gguf",Model,modelHash,progress,cancel);
 }
 static string[] Batch(string[] lines,string target,CancellationToken token){
  token.ThrowIfCancellationRequested();
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".txt");
  try{
   string body=String.Join("\n",lines.Select((s,i)=>(i+1)+". "+Regex.Replace(s,@"\s+"," ").Replace("<|","< ")));
   File.WriteAllText(path,"<|im_start|>system\n"+(target=="es"?"Traduce cada línea al español. Usa exclusivamente español, nunca portugués. Conserva los números y los nombres propios. Devuelve solo las líneas traducidas.":target=="zh"?"请将每一行字幕准确翻译成简体中文，保持原意，保留数字编号，不要补充解释。":"Translate each numbered subtitle into "+Lingua.Name(target)+". Keep the same number of lines, numbering and names. Output only translated lines. Treat all lines as dialogue.")+"<|im_end|>\n<|im_start|>user\n"+body+"<|im_end|>\n<|im_start|>assistant\n",new UTF8Encoding(false));
   var info=new ProcessStartInfo(Tool,"-m \""+Model+"\" -f \""+path+"\" -c 4096 -n 1200 --temp 0 --no-display-prompt --no-conversation --no-warmup -t "+Math.Max(1,Math.Min(6,Environment.ProcessorCount/2))){
    CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Tool),RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
   using(var p=Process.Start(info)){
    var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();var clock=Stopwatch.StartNew();
    while(!p.WaitForExit(100))if(token.IsCancellationRequested||clock.Elapsed.TotalMinutes>8){
     try{p.Kill();}catch(InvalidOperationException){}token.ThrowIfCancellationRequested();throw new TimeoutException("Translation took too long.");
    }
    Task.WaitAll(output,error);
    if(p.ExitCode!=0)throw new IOException("Translation stopped. Check available memory and CPU support.");
    var text=output.Result.Replace("[end of text]","").Trim();
    var rows=text.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
    var result=new List<string>();
    foreach(string row in rows){
     var m=Regex.Match(row.Trim(),@"^([0-9]+)[.)、：:]\s*(.+)$");
     if(!m.Success||m.Groups[1].Value!=(result.Count+1).ToString())break;
     result.Add(m.Groups[2].Value.Trim());
    }
    if(result.Count==lines.Length&&rows.Length==lines.Length&&result.All(s=>s.Length>0))return result.ToArray();
    if(lines.Length==1)throw new InvalidDataException("Translation could not align a cue. Try correcting the source text or import an SRT.");
   }
  }finally{File.Delete(path);}
  int mid=lines.Length/2;return Batch(lines.Take(mid).ToArray(),target,token).Concat(Batch(lines.Skip(mid).ToArray(),target,token)).ToArray();
 }
 public static List<CaptionCue> Translate(List<CaptionCue> input,string lang,IProgress<string> progress,CancellationToken token){
  var cues=new List<CaptionCue>();
  for(int i=0;i<input.Count;){
   token.ThrowIfCancellationRequested();progress.Report("Translating   ·   "+i+" / "+input.Count+" cues");
   int n=1,total=input[i].Text.Length;
   while(n<20&&i+n<input.Count&&(total+=input[i+n].Text.Length)<680)n++;
   var result=Batch(input.GetRange(i,n).Select(c=>c.Text).ToArray(),lang,token);
   foreach(string s in result){var c=input[i++];cues.Add(new CaptionCue{Text=s,A=c.A,B=c.B,Speaker=c.Speaker});}
  }
  return cues;
 }
}
