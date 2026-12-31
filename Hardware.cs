using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using P=System.IntPtr;

// Match the DXGI index used by FFmpeg to DXCore's hardware and integrated
// flags by LUID. Unknown or virtual devices are never automatic candidates.
internal class EncoderDevice {
 internal int Index;
 internal string Name,Vendor;
 internal bool Hardware,Integrated;
 internal long Memory;
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Desc {
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
  public uint Vendor,Device,Sub,Revision;
  public long Dedicated,System,Shared,Luid;
  public uint Flags;
 }
 [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid guid,out P factory);
 [DllImport("dxcore.dll")] static extern int DXCoreCreateAdapterFactory(ref Guid guid,out P factory);
 delegate int EnumAdapter(P f,uint index,out P a);
 delegate int GetDesc(P a,out Desc d);
 delegate int Match(P f,ref long luid,ref Guid iid,out P a);
 delegate int GetProperty(P a,int property,P bytes,out byte value);
 static T Method<T>(P instance,int slot) where T:class{
  return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*P.Size),typeof(T)) as T;
 }
 [DllImport("d3d12.dll")] static extern int D3D12CreateDevice(P adapter,int level,ref Guid iid,out P device);
 [StructLayout(LayoutKind.Sequential)] struct Architecture {public int Node,Tiled,UMA,Coherent;}
 delegate int CheckFeature(P device,int feature,ref Architecture data,int bytes);
 static bool Dedicated(P adapter){
  var iid=new Guid("189819f1-1db6-4b57-be54-1821339b85f7");
  P device;
  if(D3D12CreateDevice(adapter,0xb000,ref iid,out device)<0)return false;
  try{
   var arch=new Architecture();
   return Method<CheckFeature>(device,13)(device,1,ref arch,16)>=0&&arch.UMA==0;
  }finally{Marshal.Release(device);}
 }
 internal static List<EncoderDevice> Devices(){
  var list=new List<EncoderDevice>();
  P factory=P.Zero,core=P.Zero;
  try{
   var id=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
   var cid=new Guid("78ee5945-c36e-4b13-a669-005dd11c0f06");
   var aid=new Guid("f0db4c7f-fe5a-42a2-bd62-f2a6cf6fc83e");
   if(CreateDXGIFactory1(ref id,out factory)<0||DXCoreCreateAdapterFactory(ref cid,out core)<0)return list;
   for(uint i=0;i<64;i++){
    P a,c=P.Zero;
    if(Method<EnumAdapter>(factory,12)(factory,i,out a)<0)break;
    try{
     Desc d;if(Method<GetDesc>(a,10)(a,out d)<0||(d.Flags&3)!=0)continue;
     if(Method<Match>(core,4)(core,ref d.Luid,ref aid,out c)<0)continue;
     byte hardware,integrated;var prop=Method<GetProperty>(c,6);
     if(prop(c,11,new P(1),out hardware)<0||prop(c,12,new P(1),out integrated)<0)continue;
     list.Add(new EncoderDevice{Index=(int)i,Name=d.Name,Memory=d.Dedicated,Hardware=hardware!=0,Integrated=integrated!=0||!Dedicated(a),
      Vendor=d.Vendor==0x1002?"AMD":d.Vendor==0x10de?"NVIDIA":d.Vendor==0x8086?"Intel":""});
    }finally{if(c!=P.Zero)Marshal.Release(c);Marshal.Release(a);}
   }
  }catch(Exception ex){Debug.WriteLine(ex.Message);}
  finally{if(core!=P.Zero)Marshal.Release(core);if(factory!=P.Zero)Marshal.Release(factory);}
  return list;
 }
 internal string Init{get{return " -init_hw_device d3d11va=kc:"+Index+(Vendor=="Intel"?" -init_hw_device qsv=q@kc -filter_hw_device q":" -filter_hw_device kc")+" ";}}
 internal string Codec{get{return Vendor=="AMD"?"-c:v h264_amf -quality quality -rc cqp -qp_i 15 -qp_p 16 -qp_b 17":Vendor=="NVIDIA"?"-c:v h264_nvenc -preset p5 -rc constqp -qp 16":"-c:v h264_qsv -preset medium -global_quality 16";}}
 internal string Upload{get{return "format=nv12,hwupload"+(Vendor=="Intel"?"=extra_hw_frames=24":"");}}
 internal bool Test(){
  try{
   var start=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),"-nostdin -v error"+Init+"-f lavfi -i color=size=1280x720:rate=30 -vf "+Upload+" -frames:v 4 "+Codec+" -profile:v high -f null -"){UseShellExecute=false,CreateNoWindow=true};
   using(var p=Process.Start(start)){if(!p.WaitForExit(9000)){p.Kill();return false;}return p.ExitCode==0;}
  }catch(Exception){return false;}
 }
 internal static EncoderDevice Choose(IEnumerable<EncoderDevice> all,string choice,Func<EncoderDevice,bool> valid){
  return all.Where(d=>d.Hardware&&!d.Integrated&&(d.Vendor=="AMD"||d.Vendor=="NVIDIA"||d.Vendor=="Intel")&&(choice=="Auto"||choice==d.Vendor)).OrderByDescending(d=>d.Memory).FirstOrDefault(valid);
 }
 internal static EncoderDevice Detect(string choice){return Compatibility.Portable||choice=="CPU"?null:Choose(Devices(),choice,d=>d.Test());}
}
public partial class Engine {
 public static string RenderChoice="Auto";
 public string RenderDevice="";
 string UploadInput(string input,List<string> graph,EncoderDevice device){
  string hw=String.Join(";\n",graph).Replace("[v]",","+device.Upload+"[v]");
  File.WriteAllText(Path.Combine(dir,"gpu.ffgraph"),hw,new UTF8Encoding(false));
  return device.Init+input.Replace("-filter_complex_script edit.ffgraph","-filter_complex_script gpu.ffgraph");
 }
 void SharingExport(string dest,string input,string suffix,int expected,List<string> graph){
  string common=" -profile:v high -tag:v avc1 -c:a aac -profile:a aac_low -ac 2 -ar 48000 -b:a 256k -movflags +faststart";
  Stage("Checking export device");
  var device=EncoderDevice.Detect(RenderChoice);
  if(Job!=null)Job.Check();
  if(device!=null){
   RenderDevice=device.Name;Stage("Sharing MP4 · "+RenderDevice,expected);
   string attempt=dest+"."+Guid.NewGuid()+".part";
   try{
    Run("ffmpeg.exe","-v error -nostdin -n"+UploadInput(input,graph,device)+device.Codec+common+suffix+" "+Q(attempt));
    File.Move(attempt,dest);return;
   }catch(IOException){if(Job!=null)Job.Check();}
   finally{if(File.Exists(attempt))File.Delete(attempt);}
  }
  if(Job!=null)Job.Fallback=RenderChoice!="CPU";
  RenderDevice=RenderChoice=="CPU"?"CPU":"CPU fallback";
  Stage("Sharing MP4 · "+RenderDevice,expected);
  Run("ffmpeg.exe","-v error -nostdin -n"+input+"-c:v libx264 -preset veryfast -crf 16 -pix_fmt yuv420p"+common+suffix+" "+Q(dest));
 }
}
