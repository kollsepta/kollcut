using System;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Linq;

internal static class Compatibility {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
 [DllImport("kernel32.dll",ExactSpelling=true,CharSet=CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr mod,string name);
 internal static readonly bool Portable=Detect();
 static bool Detect(){
  if(Type.GetType("Mono.Runtime")!=null||Environment.GetEnvironmentVariable("KOLLCUT_COMPAT")=="1"||
     File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"compatibility.txt")))return true;
  try{return GetProcAddress(GetModuleHandle("ntdll.dll"),"wine_get_version")!=IntPtr.Zero;}catch{return true;}
 }
 static readonly object gate=new object();
 internal static string LogPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Import.log");
 internal static void Record(string step,Exception error=null){
  if(!Portable&&error==null)return;
  try{lock(gate){
   Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
   string line=DateTime.UtcNow.ToString("s")+" 1.5.11 "+(Portable?"compat ":"standard ")+step;
   if(error!=null){
    error=error.GetBaseException();line+=" "+error.GetType().Name+" "+error.HResult.ToString("X8");
    var frames=new StackTrace(error,false).GetFrames();
    if(frames!=null)foreach(var frame in frames.Take(12)){
     var method=frame.GetMethod();if(method!=null&&method.DeclaringType!=null)line+=" > "+method.DeclaringType.Name+"."+method.Name;
    }
   }
   if(File.Exists(LogPath)&&new FileInfo(LogPath).Length>131072)File.WriteAllText(LogPath,"");
   File.AppendAllText(LogPath,line+Environment.NewLine);
  }}catch(IOException){}catch(UnauthorizedAccessException){}
 }
}
partial class Studio {
 // Closing a nested dialog can remove the UI synchronization context.
 // Restore it on the owning thread before starting asynchronous media work.
 void EnsureEditorContext(){
  if(!IsDisposed&&IsHandleCreated&&!InvokeRequired&&!(System.Threading.SynchronizationContext.Current is WindowsFormsSynchronizationContext))
   System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
 }
 bool importing;
 void ImportFailure(Exception ex){
  Compatibility.Record("import error",ex);
  if(!IsDisposed)MessageBox.Show(this,"Could not import this media. "+ex.GetBaseException().Message+"\n\nDiagnostic log: "+Compatibility.LogPath,"KollCut");
 }
 void DropFiles(DragEventArgs e){
  if(busy||importing||e.Data==null)return;
  try{
   var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
   if(paths==null||paths.Length==0)return;
   // Return to the host before opening another modal loop.
   var copy=(string[])paths.Clone();
   BeginInvoke((Action)(()=>ImportBatch(copy,true)));
  }catch(Exception ex){ImportFailure(ex);}
 }
 void ImportBatch(string[] files,bool dropped){
  if(IsDisposed||Disposing||busy||importing||files==null||files.Length==0)return;
  importing=true;
  try{
   Compatibility.Record(dropped?"drop":"picker");
   var project=files.FirstOrDefault(IsProject);
   if(project!=null){if(!inBundle)OpenProject(project);return;}
   int at=CurrentTime();var previous=active;Stop();
   foreach(string file in files){
    if(string.IsNullOrEmpty(file))continue;
    var ext=Path.GetExtension(file).ToLowerInvariant();
    if(ext==".txt"){script.Text=File.ReadAllText(file);continue;}
    if(!types.Contains(ext))continue;
    if(engine!=null)playhead=resumeAt=at;
    ChooseMedia(file);
   }
   FirstImport(previous);
   Compatibility.Record("dialogs complete");
  }catch(Exception ex){ImportFailure(ex);}
  finally{importing=false;}
 }
}

