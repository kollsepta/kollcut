using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;

static class LogoLibrary {
 public static readonly string[] Names={"Match theme","KollCut Classic","Septa Red","Silver Strip","Film Eater","Developer"};
 static readonly string[] Keys={"","Septa","Red","Silver","Fox","Dev"};
 public static bool Available(int id,bool unlocked){
  if(id==1)return unlocked; if(id==4)return true;
#if DEV_BUILD
  if(id==5)return true;
#endif
  return id>=0&&id<=3;
 }
 public static int Resolve(Studio.Preferences p){
  if(p.LogoId>0&&Available(p.LogoId,p.ClassicUnlocked))return p.LogoId;
  return p.SilverStrip?3:p.SeptaRed?2:4;
 }
 static readonly Dictionary<int,Icon> icons=new Dictionary<int,Icon>();
 static readonly Dictionary<int,Bitmap> marks=new Dictionary<int,Bitmap>();
 static Stream Open(int id){return typeof(Studio).Assembly.GetManifestResourceStream(Keys[id]+".ico");}
 public static Icon Get(int id){
  if(!icons.ContainsKey(id))using(var stream=Open(id))icons[id]=new Icon(stream,32,32);
  return icons[id];
 }
 public static Bitmap Mark(int id,int size){
  int key=id*1000+size;
  // Framework Icon.ToBitmap misreads PNG-compressed ICO frames as DIBs.
  if(!marks.ContainsKey(key))using(var reader=new BinaryReader(Open(id))){
   reader.BaseStream.Position=4;
   int count=reader.ReadUInt16();
   for(int i=0;i<count;i++){
    reader.BaseStream.Position=6+16*i;
    if(reader.ReadByte()!=size)continue;
    reader.BaseStream.Position+=7;
    int length=reader.ReadInt32(),offset=reader.ReadInt32();
    reader.BaseStream.Position=offset;
    using(var png=new MemoryStream(reader.ReadBytes(length)))using(var image=new Bitmap(png))marks[key]=new Bitmap(image);
    break;
   }
  }
  return marks[key];
 }
 public static int Current=4;
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
 static extern void SHChangeNotify(int change,uint flags,[MarshalAs(UnmanagedType.LPWStr)]string item,IntPtr other);
 public static void Shortcut(int id,string name){
  if(Compatibility.Portable)return;
  string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
  string[] paths={Path.Combine(desktop,"KollCut",name+".lnk"),Path.Combine(desktop,name+".lnk")};
  foreach(string path in paths){
   if(!File.Exists(path))continue;
   dynamic shell=null,link=null;
   try{
    shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    link=shell.CreateShortcut(path);
    if(!String.Equals((string)link.TargetPath,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))continue;
    string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Icons");
    string file=Path.Combine(dir,Keys[id]+"-1511.ico");
    Directory.CreateDirectory(dir);
    if(!File.Exists(file)){
     string temp=file+Guid.NewGuid().ToString("N");
     try{
      using(var stream=Open(id))using(var dst=File.Create(temp))stream.CopyTo(dst);
      File.Move(temp,file);
     }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    string location=file+",0";
    if(String.Equals((string)link.IconLocation,location,StringComparison.OrdinalIgnoreCase))continue;
    link.IconLocation=location;link.Save();
    SHChangeNotify(0x2000,5,path,IntPtr.Zero);
   }catch(Exception ex){Compatibility.Record("shortcut icon",ex);}
   finally{if(link!=null)Marshal.ReleaseComObject(link);if(shell!=null)Marshal.ReleaseComObject(shell);}
  }
 }
}
partial class Studio {
 int logoHits,lastHit;
 void SetupLogo(){
  Shown+=delegate{if(!sourceOnly&&guardClose)LogoLibrary.Shortcut(LogoLibrary.Current,EditorName);};
  MouseDown+=delegate(object sender,MouseEventArgs e){
   if(sourceOnly||busy||e.Button!=MouseButtons.Left||!new Rectangle(4,0,38,39).Contains(e.Location)){logoHits=0;return;}
   int now=Environment.TickCount;
   if(unchecked((uint)(now-lastHit))>1100)logoHits=0;
   lastHit=now;
   if(++logoHits<5)return;
   logoHits=0;
   bool old=prefs.ClassicUnlocked;int oldId=prefs.LogoId;
   prefs.ClassicUnlocked=true;prefs.LogoId=1;
   try{Directory.CreateDirectory(Path.GetDirectoryName(prefFile));WriteData(prefFile,json.Serialize(prefs));}
   catch(Exception ex){prefs.ClassicUnlocked=old;prefs.LogoId=oldId;status.Text=ex.Message;return;}
   ApplyLogo();status.Text=old?"Classic selected.":"Classic unlocked! Find it in Settings under Logo.";
  };
 }
 void ApplyLogo(){
  int id=LogoLibrary.Resolve(prefs);
  LogoLibrary.Current=id;
  Icon=LogoLibrary.Get(id);
  if(progressBox!=null&&!progressBox.IsDisposed)progressBox.Icon=Icon;
  Invalidate(new Rectangle(0,0,44,40));screen.Invalidate();
  if(Visible&&!sourceOnly&&guardClose)LogoLibrary.Shortcut(id,EditorName);
 }
}
