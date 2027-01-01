using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Net;
using System.Threading.Tasks;
using P=System.IntPtr;

// ONNX Runtime C API v22, x64, CPU provider. The input/output names and sizes
// below belong only to the pinned U2NetP model. No user-supplied models are run.
internal sealed class Subject170:IDisposable {
 internal const int Side=320,N=Side*Side;
 internal const string Url="https://github.com/danielgatis/rembg/releases/download/v0.0.0/u2netp.onnx";
 const string Digest="309C8469258DDA742793DCE0EBEA8E6DD393174F89934733ECC8B14C76F4DDD8";
 internal static string Model{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Models","u2netp.onnx");}}
 internal static byte[] Verified(string path){
  if(new FileInfo(path).Length>6000000)throw new IOException("Unexpected isolation model size.");
  var bytes=File.ReadAllBytes(path);
  using(var sha=SHA256.Create())if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=Digest)
   throw new IOException("The isolation model failed verification. Remove the damaged model and try again.");
  return bytes;
 }
 internal static async Task Install(MediaJob job){
  Directory.CreateDirectory(Path.GetDirectoryName(Model));
  string temp=Model+"."+Guid.NewGuid()+".part";
  try{
   if((int)ServicePointManager.SecurityProtocol!=0)ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   using(var web=new WebClient()){
    web.Headers[HttpRequestHeader.UserAgent]="KollCut/1.7.1";
    web.DownloadProgressChanged+=(s,e)=>{job.Percent=e.ProgressPercentage;if(job.Cancelled||e.BytesReceived>6000000)web.CancelAsync();};
    var task=web.DownloadFileTaskAsync(new Uri(Url),temp);
    while(!task.IsCompleted){if(job.Cancelled)web.CancelAsync();await Task.WhenAny(task,Task.Delay(100));}
    await task;
   }
   job.Check();Verified(temp);File.Move(temp,Model);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 [DllImport("onnxruntime.dll",ExactSpelling=true)] static extern P OrtGetApiBase();
 delegate P GetApi(uint version);
 delegate P Env(int severity,string log,out P ptr);
 delegate P Create(out P ptr);
 delegate P Setting(P options,int n);
 delegate P Session(P env,byte[] model,P size,P options,out P ptr);
 delegate P Memory(int kind,int type,out P ptr);
 delegate P Tensor(P mem,P data,P bytes,long[] shape,P rank,int type,out P result);
 delegate P Infer(P session,P options,ref P inputName,ref P input,P count,ref P outputName,P outputs,ref P output);
 delegate P Message(P ptr);
 delegate void Release(P ptr);
 T Fn<T>(int offset) where T:class{return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(api,offset*P.Size),typeof(T)) as T;}
 P api,env,options,session,mem,input,output,source,dest,x,y;
 readonly float[] rgb=new float[3*N],mask=new float[N];
 readonly Infer infer;
 void Check(P status){
  if(status==P.Zero)return;
  string msg=Marshal.PtrToStringAnsi(Fn<Message>(2)(status));Fn<Release>(93)(status);throw new IOException(msg);
 }
 internal Subject170(string path){
  var model=Verified(path);
  api=((GetApi)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(OrtGetApiBase()),typeof(GetApi)))(22);
  if(api==P.Zero)throw new IOException("Subject isolation needs ONNX Runtime 1.22 or later.");
  try{
   Check(Fn<Env>(3)(3,"KollCut",out env));
   Check(Fn<Message>(6)(env)); // DisableTelemetryEvents
   Check(Fn<Create>(10)(out options));
   Check(Fn<Setting>(24)(options,Math.Max(1,Math.Min(6,Environment.ProcessorCount/2))));
   Check(Fn<Session>(8)(env,model,(P)model.Length,options,out session));
   Check(Fn<Memory>(69)(1,0,out mem));
   source=Marshal.AllocHGlobal(12*N);dest=Marshal.AllocHGlobal(4*N);
   Check(Fn<Tensor>(49)(mem,source,(P)(12*N),new long[]{1,3,Side,Side},(P)4,1,out input));
   Check(Fn<Tensor>(49)(mem,dest,(P)(4*N),new long[]{1,1,Side,Side},(P)4,1,out output));
   x=Marshal.StringToHGlobalAnsi("input.1");y=Marshal.StringToHGlobalAnsi("1959");infer=Fn<Infer>(9);
  }catch{Dispose();throw;}
 }
 internal void Predict(byte[] pixels,byte[] alpha,bool smooth){
  if(pixels.Length!=N*3||alpha.Length!=N)throw new ArgumentException("Unexpected mask size.");
  for(int i=0;i<N;i++){
   rgb[i]=(pixels[3*i]/255f-.485f)/.229f;
   rgb[N+i]=(pixels[3*i+1]/255f-.456f)/.224f;
   rgb[2*N+i]=(pixels[3*i+2]/255f-.406f)/.225f;
  }
  Marshal.Copy(rgb,0,source,rgb.Length);
  Check(infer(session,P.Zero,ref x,ref input,(P)1,ref y,(P)1,ref output));
  Marshal.Copy(dest,mask,0,N);
  for(int i=0;i<N;i++){
   float n=Math.Min(255,Math.Max(0,(mask[i]-.07f)*296.5f));
   if(smooth&&Math.Abs(n-alpha[i])<60)n=n*.65f+alpha[i]*.35f;
   alpha[i]=(byte)(n+.5f);
  }
 }
 void Drop(ref P p,int index){if(p!=P.Zero){Fn<Release>(index)(p);p=P.Zero;}}
 static void Free(ref P p){if(p!=P.Zero){Marshal.FreeHGlobal(p);p=P.Zero;}}
 public void Dispose(){
  Drop(ref input,96);Drop(ref output,96);Drop(ref mem,94);Drop(ref session,95);Drop(ref options,100);Drop(ref env,92);
  Free(ref source);Free(ref dest);Free(ref x);Free(ref y);
 }
}
