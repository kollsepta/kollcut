using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;

internal static class Updates {
 internal const string Current="1.7.1";
 internal const string Page="https://github.com/kollsepta/kollcut/releases";
 const string Api="https://api.github.com/repos/kollsepta/kollcut/releases?per_page=30";
 // Provision only the public verification key at release time. Never trust a key from the feed.
 static readonly string PublicKey="";
#if PUBLIC_BUILD && !DEV_BUILD
 internal static readonly bool PublicChannel=true;
#else
 internal static readonly bool PublicChannel=false;
#endif
 internal static bool CanInstall{get{return PublicChannel&&!Compatibility.Portable&&PublicKey.Length>0;}}
 internal class Release {
  public string tag_name{get;set;}
  public string body{get;set;}
  public bool draft{get;set;}
  public Version Number{get{
   var match=Regex.Match(tag_name??"",@"^(?:kollcut[-_ ]?)?(?:beta[-_ ]?)?v?(\d{1,6}\.\d{1,6}\.\d{1,6})(?:[-_ ]?beta)?\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
   return match.Success?new Version(match.Groups[1].Value):null;
  }}
  public bool Newer{get{return Number!=null&&Number>new Version(Current);}}
 }
 internal static Release Parse(string json){
  var entries=new JavaScriptSerializer().Deserialize<Release[]>(json);
  var best=entries.Where(r=>r!=null&&!r.draft&&r.Number!=null).OrderByDescending(r=>r.Number).FirstOrDefault();
  if(best==null)throw new IOException("No compatible release was found. Check the releases page.");
  return best;
 }
 // Only fixed repository paths and HTTPS GitHub asset redirects are allowed.
 static void Fetch(string url,Stream dest,long limit,CancellationToken cancel,IProgress<int> progress=null){
  if((int)ServicePointManager.SecurityProtocol!=0)ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
  for(int hop=0;hop<4;hop++){
   cancel.ThrowIfCancellationRequested();
   var uri=new Uri(url);
   if(uri.Scheme!="https"||!uri.IsDefaultPort||!(uri.Host=="api.github.com"||uri.Host=="github.com"||uri.Host=="release-assets.githubusercontent.com"||uri.Host=="objects.githubusercontent.com"))
    throw new IOException("Unexpected download location.");
   var request=(HttpWebRequest)WebRequest.Create(uri);
   request.UserAgent="KollCut/"+Current;request.AllowAutoRedirect=false;
   request.Timeout=20000;request.ReadWriteTimeout=30000;
   using(cancel.Register(request.Abort))
   using(var response=(HttpWebResponse)request.GetResponse()){
    if((int)response.StatusCode>=300&&(int)response.StatusCode<400){
     url=new Uri(uri,response.Headers["Location"]).AbsoluteUri;continue;
    }
    if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new IOException("Unexpected release file.");
    using(var input=response.GetResponseStream())Copy(input,dest,limit,cancel,progress);
    return;
   }
  }
  throw new IOException("Too many redirects.");
 }
 internal static void Copy(Stream input,Stream output,long limit,CancellationToken cancel,IProgress<int> progress){
  var buffer=new byte[65536];long bytes=0;int last=-1;
  for(;;){
   cancel.ThrowIfCancellationRequested();
   int n=input.Read(buffer,0,buffer.Length);if(n==0)break;
   bytes+=n;if(bytes>limit)throw new IOException("Download exceeds its allowed size.");
   output.Write(buffer,0,n);
   int percent=(int)(100*bytes/limit);
   if(progress!=null&&percent!=last){last=percent;progress.Report(percent);}
  }
  cancel.ThrowIfCancellationRequested();
 }
 static byte[] Read(string url,int limit,CancellationToken cancel){
  using(var data=new MemoryStream()){Fetch(url,data,limit,cancel);return data.ToArray();}
 }
 internal static Release Check(CancellationToken cancel){
  return Parse(Encoding.UTF8.GetString(Read(Api,2*1024*1024,cancel)));
 }
 internal class Manifest {
  public string version{get;set;}
  public string file{get;set;}
  public long size{get;set;}
  public string sha256{get;set;}
  public string product{get;set;}
 }
 internal static Manifest Verify(byte[] data,byte[] signature,string key,Release expected){
  if(String.IsNullOrEmpty(key)||!expected.Newer)throw new InvalidDataException("Update trust is unavailable or the release is outdated.");
  using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){
   rsa.PersistKeyInCsp=false;rsa.FromXmlString(key);
   if(rsa.KeySize<3072||!rsa.VerifyData(data,"SHA256",signature))throw new InvalidDataException("Update signature verification failed.");
  }
  var m=new JavaScriptSerializer().Deserialize<Manifest>(new UTF8Encoding(false,true).GetString(data));
  if(m==null||m.product!="KollCut-Windows-x64"||m.version!=expected.Number.ToString()||m.file!="KollCut-Setup.exe"||
    m.size<=0||m.size>2147483648L||!Regex.IsMatch(m.sha256??"",@"^[0-9a-fA-F]{64}\z"))
   throw new InvalidDataException("The update does not match this release.");
  return m;
 }
 internal static void ValidateInstaller(Stream file,Manifest m){
  file.Position=0;
  using(var sha=SHA256.Create()){
   if(file.Length!=m.size||!String.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-",""),m.sha256,StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("Installer verification failed.");
  }
 }
 internal sealed class Package:IDisposable {
  readonly string path;
  bool started;
  FileStream locked;
  internal Package(string filename,Manifest m){
   path=filename;
   locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
   try{ValidateInstaller(locked,m);}catch{Dispose();throw;}
  }
  public void Dispose(){
   if(locked!=null){locked.Dispose();locked=null;}
   if(started)return;
   try{File.Delete(path);Directory.Delete(Path.GetDirectoryName(path));}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  internal void Launch(){
   if(!CanInstall||locked==null)throw new InvalidOperationException("Installation is disabled.");
   using(var setup=Process.Start(new ProcessStartInfo(path,"/KollCutUpdate /RestartKollCut"){
    UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)})){
    if(setup==null)throw new IOException("Installer did not start.");
    started=true;locked.Dispose();locked=null;
    // Setup waits for this process to exit and handles restart and cleanup.
   }
  }
 }
 internal static Package Download(Release r,CancellationToken cancel,IProgress<int> progress){
  if(!CanInstall||!r.Newer)throw new InvalidOperationException("Installation is disabled.");
  string root=Page+"/download/"+Uri.EscapeDataString(r.tag_name)+"/";
  var m=Verify(Read(root+"update.json",8192,cancel),Read(root+"update.sig",1024,cancel),PublicKey,r);
  string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Updates",Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  string file=Path.Combine(dir,m.file);
  try{
   using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))Fetch(root+m.file,output,m.size,cancel,progress);
   cancel.ThrowIfCancellationRequested();
   return new Package(file,m);
  }catch{try{File.Delete(file);Directory.Delete(dir);}catch(IOException){}catch(UnauthorizedAccessException){}throw;}
 }
}
