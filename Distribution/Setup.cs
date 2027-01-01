using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Linq;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
class Setup:Form{
 static readonly string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Runtime");
 static readonly string app=Path.Combine(root,"KollCut Beta 1.7.1.exe");
 static readonly string done=Path.Combine(root,".installed-171");
 static string[][] manifest;
 Label label=new Label{Left=22,Top=55,Width=465,Height=70};
 ProgressBar bar=new ProgressBar{Left=22,Top=126,Width=456,Height=10};
 Button go=new Button{Text="Download and open",Left=290,Top=160,Width=188,Height=35};
 Button stop=new Button{Text="Cancel",Left=22,Top=160,Width=105,Height=35};
 volatile bool running,cancel;
 readonly Lingua settings=Lingua.Load();
 readonly CheckedListBox languages=new CheckedListBox{Left=22,Top=188,Width=456,Height=164,CheckOnClick=true,MultiColumn=true,ColumnWidth=144,BackColor=Color.FromArgb(42,44,47),ForeColor=Color.White,BorderStyle=BorderStyle.None};
 public Setup(){
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  Text="KollCut   /   First launch";StartPosition=FormStartPosition.CenterScreen;
  ClientSize=new Size(500,215);BackColor=Color.FromArgb(32,34,37);ForeColor=Color.White;
  FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;Font=new Font("Segoe UI",10);
  go.BackColor=Color.Turquoise;go.ForeColor=Color.Black;stop.BackColor=Color.FromArgb(55,57,60);
  Controls.AddRange(new Control[]{new Label{Text="KollCut    /    Beta 1.7.1",Left=22,Top=15,Width=440,Height=32,Font=new Font("Segoe UI",14,FontStyle.Bold)},label,bar,go,stop});
  label.Text="Download about 1.5 GB of media tools and speech models from their publishers. Allow 3 GB of free space. Languages share a single multilingual model. Editing runs locally.";
  ClientSize=new Size(500,418);go.Top=stop.Top=366;
  Controls.Add(new Label{Left=22,Top=148,Width=456,Height=39,Text="Speech and subtitles   ·   Check all the languages you use. Change these later in Settings → Languages."});
  foreach(string key in Lingua.Codes.Skip(1))languages.Items.Add(Lingua.Name(key),settings.Enabled.Contains(key));
  Controls.Add(languages);
  go.Click+=Start;stop.Click+=delegate{Close();};
  FormClosing+=delegate(object s,FormClosingEventArgs e){if(running){cancel=true;e.Cancel=true;label.Text="Stopping setup...";}};
 }
 static bool Matches(string path,string hash){
  if(!File.Exists(path))return false;
  using(var sha=SHA256.Create())using(var file=File.OpenRead(path))
   return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")==hash;
 }
 void Check(){if(cancel)throw new OperationCanceledException();}
 void Report(string text,int percent){
  BeginInvoke((Action)delegate{if(!cancel){label.Text=text;bar.Value=Math.Min(100,percent);}});
 }
 void Download(string url,string dest,string title,int i,int count){
  var req=(HttpWebRequest)WebRequest.Create(url);req.UserAgent="KollCut-Setup/1.7.1";req.Timeout=30000;req.ReadWriteTimeout=30000;
  using(var res=req.GetResponse()){
   if(res.ResponseUri.Scheme!="https")throw new IOException("HTTPS required.");
   using(var input=res.GetResponseStream())using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write)){
    var buf=new byte[131072];int n;long next=0;
    while((n=input.Read(buf,0,buf.Length))>0){
     Check();output.Write(buf,0,n);
     if(output.Length>=next){
      next=output.Length+1048576;
      Report(title+"\n"+output.Length/1048576+" MB downloaded", (int)(100*(i+(res.ContentLength>0?(double)output.Length/res.ContentLength:0))/count));
     }
    }
   }
  }
 }
 void Install(){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var groups=manifest.Where(x=>x[0]=="@").ToArray();
  for(int i=0;i<groups.Length;i++){
   Check();var g=groups[i];string title=(i+1)+" / "+groups.Length+"     "+g[1];
   Report(title+"\nChecking files...",100*i/groups.Length);
   var items=manifest.SkipWhile(x=>x!=g).Skip(1).TakeWhile(x=>x[0]!="@").Where(x=>!Matches(Path.Combine(root,x[1]),x[2])).ToArray();
   if(items.Length==0)continue;
   string tmp=Path.Combine(root,Guid.NewGuid()+".part");
   try{
    Download(g[2],tmp,title,i,groups.Length);
    Check();if(!Matches(tmp,g[3]))throw new IOException("Publisher download did not match the expected checksum.");
    using(var zip=items[0][0]=="-"?null:ZipFile.OpenRead(tmp)){
     foreach(var item in items){
      Check();string target=Path.Combine(root,item[1]);
      Directory.CreateDirectory(Path.GetDirectoryName(target));
      string part=tmp+".file";
      try{
       if(zip==null)File.Move(tmp,part);else zip.GetEntry(item[0]).ExtractToFile(part);
       if(!Matches(part,item[2]))throw new IOException("File verification failed.");
       if(File.Exists(target))File.Replace(part,target,null);else File.Move(part,target);
      }finally{File.Delete(part);}
     }
    }
   }catch(OperationCanceledException){throw;}
   catch(Exception e){throw new IOException(g[1]+" — "+e.Message);}
   finally{File.Delete(tmp);}
  }
  File.WriteAllText(done,"171");
 }
 static void Launch(){Process.Start(new ProcessStartInfo(app){WorkingDirectory=root,UseShellExecute=false});}
 async void Start(object sender,EventArgs args){
  if(languages.CheckedIndices.Count==0){label.Text="Select at least one language.";return;}
  settings.Enabled=languages.CheckedIndices.Cast<int>().Select(i=>Lingua.Codes[i+1]).ToArray();
  settings.Preferred=settings.DefaultCode();
  running=true;languages.Enabled=go.Enabled=false;
  try{await Task.Run((Action)Install);settings.Save();running=false;Launch();Close();}
  catch(OperationCanceledException){running=false;Close();}
  catch(Exception e){running=false;cancel=false;label.Text=e.Message;go.Text="Retry";languages.Enabled=go.Enabled=true;}
 }
 [STAThread]static void Main(string[] args){
  Application.EnableVisualStyles();
  try{
   if(!Environment.Is64BitOperatingSystem||!File.Exists(app))throw new IOException("Extract the entire ZIP into a writable folder on 64-bit Windows first.");
   using(var r=new StreamReader(typeof(Setup).Assembly.GetManifestResourceStream("files")))
    manifest=r.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Split('|')).ToArray();
   if(File.Exists(done)&&manifest.All(x=>x[0]=="@"||File.Exists(Path.Combine(root,x[1])))){Launch();return;}
   Application.Run(new Setup());
  }catch(Exception e){MessageBox.Show(e.Message,"KollCut setup");}
 }
}
