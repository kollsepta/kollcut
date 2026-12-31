using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using P=System.IntPtr;
class Heard {public double conf{get;set;}public string word{get;set;}public double start{get;set;}public double end{get;set;}}
class HeardList {public Heard[] result{get;set;}}
partial class Sounds : IDisposable {
 [DllImport("libvosk")] static extern P vosk_model_new(byte[] path);
 [DllImport("libvosk")] static extern P vosk_recognizer_new(P model,float rate);
 [DllImport("libvosk")] static extern void vosk_set_log_level(int level);
 [DllImport("libvosk")] static extern void vosk_recognizer_set_words(P r,int value);
 [DllImport("libvosk")] static extern int vosk_recognizer_accept_waveform(P r,byte[] buf,int size);
 [DllImport("libvosk")] static extern P vosk_recognizer_result(P r);
 [DllImport("libvosk")] static extern P vosk_recognizer_final_result(P r);
 [DllImport("libvosk")] static extern void vosk_model_free(P m);
 [DllImport("libvosk")] static extern void vosk_recognizer_free(P r);
 static string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sound");
 public static List<Heard> Listen(string pcm,Action<long,long> report=null){
 var words=new List<Heard>();var js=new JavaScriptSerializer();vosk_set_log_level(-1);
 P model=vosk_model_new(System.Text.Encoding.UTF8.GetBytes(Path.Combine(root,"vosk-model-small-en-us-0.15")+"\0"));
 if(model==P.Zero)throw new IOException("English speech model missing.");
 P r=P.Zero;
 try{r=vosk_recognizer_new(model,16000);if(r==P.Zero)throw new Exception("Recognizer unavailable");
 vosk_recognizer_set_words(r,1);
 using(var stream=File.OpenRead(pcm)){byte[] b=new byte[8000];
 while(true){int n=stream.Read(b,0,b.Length);
 bool pending=n>0&&vosk_recognizer_accept_waveform(r,b,n)==0;
 if(report!=null)report(stream.Position,stream.Length);
 if(pending)continue;
 string json=Marshal.PtrToStringAnsi(n>0?vosk_recognizer_result(r):vosk_recognizer_final_result(r));
 var items=js.Deserialize<HeardList>(json).result;if(items!=null)words.AddRange(items);if(n==0)break;}
 }}finally{if(r!=P.Zero)vosk_recognizer_free(r);vosk_model_free(model);}return words;
 }
 // ONNX Runtime C ABI 1.22. Function slots follow the bundled onnxruntime_c_api.h.
 [DllImport("onnxruntime")] static extern P OrtGetApiBase();
 delegate P Api(int version);
 delegate P Env(int severity,string name,out P env);
 delegate P Init(out P p);
 delegate P Session(P env,[MarshalAs(UnmanagedType.LPWStr)]string f,P options,out P session);
 delegate P Setting(P options,int n);
 delegate P Mem(int allocator,int type,out P mem);
 delegate P Tensor(P mem,P data,long size,long[] shape,long dims,int type,out P value);
 delegate P Get(P p,out P data);
 delegate P Name(P session,long i,P allocator,out P name);
 delegate P Run(P session,P options,P[] names,P[] inputs,long count,P[] outputs,long n,[Out]P[] values);
 delegate P Message(P status);
 delegate void Release(P p);
 delegate P Free(P allocator,P data);
 P api,env,session,mem,opts,alloc,input,output;
 T Fn<T>(int slot){return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(api,slot*8),typeof(T));}
 void Check(P error){if(error==P.Zero)return;string msg=Marshal.PtrToStringAnsi(Fn<Message>(2)(error));Fn<Release>(93)(error);throw new Exception(msg);}
 public Sounds(){
 api=OrtGetApiBase();api=Fn<Api>(0)(22);
 if(api==P.Zero)throw new Exception("Requires ONNX Runtime 1.22");
 try{Check(Fn<Env>(3)(3,"KollCut",out env));Check(Fn<Init>(10)(out opts));Check(Fn<Setting>(24)(opts,Engine.SoundThreads));
 Check(Fn<Session>(7)(env,Path.Combine(root,"yamnet.onnx"),opts,out session));
 Check(Fn<Mem>(69)(1,0,out mem));Check(Fn<Init>(78)(out alloc));
 Check(Fn<Name>(36)(session,0,alloc,out input));Check(Fn<Name>(37)(session,0,alloc,out output));
 }catch{Dispose();throw;}
 }
 void Drop(int i,P p){if(p!=P.Zero)Fn<Release>(i)(p);}
 public void Dispose(){if(input!=P.Zero)Check(Fn<Free>(76)(alloc,input));if(output!=P.Zero)Check(Fn<Free>(76)(alloc,output));Drop(94,mem);Drop(95,session);Drop(100,opts);Drop(92,env);}
 public float[] Score(float[] x){
 var pin=GCHandle.Alloc(x,GCHandleType.Pinned);P t=P.Zero,shape=P.Zero;var y=new P[1];
 try{Check(Fn<Tensor>(49)(mem,pin.AddrOfPinnedObject(),4L*x.Length,new long[]{x.Length},1,1,out t));
 Check(Fn<Run>(9)(session,P.Zero,new[]{input},new[]{t},1,new[]{output},1,y));
 P data,n;Check(Fn<Get>(65)(y[0],out shape));Check(Fn<Get>(64)(shape,out n));
 if(n.ToInt64()%521!=0)throw new Exception("Unexpected YAMNet scores "+n);
 Check(Fn<Get>(51)(y[0],out data));float[] scores=new float[n.ToInt32()];Marshal.Copy(data,scores,0,scores.Length);return scores;
 }finally{Drop(99,shape);Drop(96,y[0]);Drop(96,t);pin.Free();}
 }
}
