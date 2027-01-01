using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Web.Script.Serialization;

public class Cut {
 public Cut Fragment(int a,int b){var part=(Cut)MemberwiseClone();part.A=a;part.B=b;return part;}
 public bool Certain,Manual,Mute,Reviewed; public int Track=-1;
 public bool Use {get;set;}
 public int A,B;
 public string Label;
 public override string ToString(){return TimeSpan.FromMilliseconds(A).ToString(@"hh\:mm\:ss\.ff")+"    "+((B-A)/1000.0).ToString("0.00")+" s     "+Label;}
}
public class Word {public string text; public Dictionary<string,int> offsets;}
public class Transcript {public Word[] transcription;}
public partial class Engine : IDisposable {
 const int Rate=48000;
 string dir=Path.Combine(Path.GetTempPath(),"KollCut-"+Guid.NewGuid());
 string Raw {get{return Path.Combine(dir,"source.pcm");}}
 public List<Cut> cuts=new List<Cut>();
 internal List<byte> peakDb=new List<byte>();
 internal Dictionary<int,List<byte>> trackPeaks=new Dictionary<int,List<byte>>();
 public List<double> levels=new List<double>();
 public int duration; public string transcript="";
 public Engine(){Directory.CreateDirectory(dir);}
 public void Dispose(){try{Directory.Delete(dir,true);}catch(IOException){}}
 static string Q(string s){return "\""+s+"\"";}
 public void Analyze(string path,string script,int db,int limit,int pause,Action<string> progress,bool speech=true,bool always=true,int track=-1){
 if(LengthMs==0){LengthMs=ProbeTime(path);if(Job!=null){Job.Total=ManualLoad?2:speech?(NoSounds?7:8):3;Job.Duration=LengthMs;}}
 Stage("Decoding audio",LengthMs);
 Run("ffmpeg.exe","-v error -nostdin -i "+Q(path)+" -map 0:a:"+Math.Max(0,track)+(track<0?"":" -af aresample=48000:async=1:first_pts=0")+" -ar 48000 -ac 1 -f s16le source.pcm");
 if(!ManualLoad)KeepAudio(Raw,96);
 long size=new FileInfo(Raw).Length;
 if(size<960 || size>2000000000)throw new Exception("Choose a recording between 10 ms and 5 hours.");
 duration=(int)(size/96);
 Stage("Measuring waveform");
 using(var input=new BinaryReader(File.OpenRead(Raw))){
 var buf=new byte[960];int len;
 while((len=input.Read(buf,0,960))>0){double power=0,highest=0;
 for(int n=0;n<len-1;n+=2){double x=(short)(buf[n]|buf[n+1]<<8);power+=x*x;highest=Math.Max(highest,Math.Abs(x));}
 if(levels.Count%100==0)Report(input.BaseStream.Position,size);
 peakDb.Add((byte)Math.Min(120,Math.Round(-20*Math.Log10((highest+.001)/32768))));
 levels.Add(10*Math.Log10(1e-12+power/(len/2)/1073741824));}}
 if(ManualLoad)return;
 if(!NoSilence&&levels.Max()<db)throw new Exception("No speech above the threshold. Lower the dB setting.");
 var spokenFrames=new bool[levels.Count];
 if(speech){
 Stage("Preparing speech",duration);
 Run("ffmpeg.exe","-v error -f s16le -ar 48000 -ac 1 -i source.pcm -ar 16000 -f s16le speech.pcm");
 var pcm=Path.Combine(dir,"speech.pcm");
 string key=SpeechLanguage+"|"+path+"|"+File.GetLastWriteTimeUtc(path).Ticks+"|"+track+"|"+String.Join(",",Deleted.SelectMany(r=>r));
 AnalysisCache hit;
 if(!Cache.TryGetValue(key,out hit))Cache[key]=hit=new AnalysisCache();
 Stage("Timing words and classifying sounds");
 if(Job!=null)Job.Sound=NoSounds?-1:hit.Scores!=null?100:0;
 var scoreTask=AnalysisMode==0||NoSounds||hit.Scores!=null?null:System.Threading.Tasks.Task.Run(()=>Scores(pcm));
 SpeechWord[] refined;
 try{
  if(hit.Heard==null)hit.Heard=SpeechLanguage=="en"?Sounds.Listen(pcm,Report):new List<Heard>();
  if(!NoSounds&&hit.Scores==null&&AnalysisMode!=2){
   hit.Scores=scoreTask==null?Scores(pcm):scoreTask.GetAwaiter().GetResult();
   if(Job!=null)Job.Sound=-1;
  }
  if(hit.Model==ModelName+UseVulkan)Stage("Reusing recognized words");
  refined=Timings[Math.Max(0,track)]=hit.Model==ModelName+UseVulkan?hit.Words:RefineOnsets(pcm,DecodeEnglish(pcm,hit.Heard,SpeechLanguage).ToArray());
  if(RecognitionWarning==""){hit.Model=ModelName+UseVulkan;hit.Words=refined;}
 }finally{
  try{if(scoreTask!=null)hit.Scores=scoreTask.GetAwaiter().GetResult();}
  finally{if(Job!=null)Job.Sound=-1;}
 }
 var heard=SpeechLanguage=="en"?hit.Heard:refined.Select(w=>new Heard{word=w.Text,start=w.A/1000.0,end=w.B/1000.0,conf=1}).ToList();
 Stage("Matching retakes");
 var words=heard.Select(w=>new Word{text=w.word,offsets=new Dictionary<string,int>{{"from",(int)Math.Round(w.start*1000)},{"to",(int)Math.Round(w.end*1000)}}}).ToArray();
 var corrected=LocalSpell(refined,script,SpeechLanguage);
 if(!NoRetakes){
  MatchTakes(words,script);LanguageFillers(corrected);
  var acoustic=cuts;cuts=new List<Cut>();
  MatchTakes(corrected.Select(w=>new Word{text=w.Text,offsets=new Dictionary<string,int>{{"from",w.A},{"to",w.B}}}).ToArray(),script);
  foreach(var c in cuts)if(c.B-c.A>1200&&!acoustic.Any(a=>a.A<c.B&&a.B>c.A))acoustic.Add(c);
  cuts=acoustic;
 }
 if(!NoSounds)DetectSounds(hit.Scores,heard,script,db);
 foreach(var w in refined)for(int k=Math.Max(0,w.A/10-3);k<levels.Count&&k*10<w.B+40;k++)spokenFrames[k]=true;
 cuts.RemoveAll(c=>(c.Label=="Isolated sound"||c.Label=="Cough"||c.Label=="Breath"||c.Label=="Humming"||c.Label=="Throat clear"||c.Label=="Laughter")&&
   Enumerable.Range(c.A/10,Math.Max(0,Math.Min(levels.Count,(c.B+9)/10)-c.A/10)).Any(k=>spokenFrames[k]));
 File.Delete(pcm);
 transcript=String.Join(" ",corrected.Select(w=>w.Text));
 foreach(var w in heard)if(w.conf>=.8)for(int k=Math.Max(0,(int)(w.start*100));k<levels.Count&&k<w.end*100;k++)spokenFrames[k]=true;
 }
 Stage("Checking quiet gaps");int start=-1;
 for(int i=0;!NoSilence&&i<=levels.Count;i++){
 if(i%100==0)Report(i,levels.Count);
 if(i<levels.Count && !(spokenFrames[i]&&levels[i]>=db-12) && (levels[i]<db||i>0&&i+1<levels.Count&&levels[i]<db+8&&levels[i-1]<db&&levels[i+1]<db)){if(start<0)start=i;continue;}
 if(start<0)continue;
 int left=start*10,right=Math.Min(duration,i*10);start=-1;
 if(right-left<limit)continue;
 int a=left==0?0:left+pause*3/5,b=right==duration?duration:right-pause*2/5;
 if(b-a>=60&&!cuts.Any(c=>c.Use&&a>=c.A-40&&b<=c.B+40))cuts.Add(new Cut{A=a,B=b,Use=true,Label="Quiet gap"});
 }
 cuts.Sort((a,b)=>a.A.CompareTo(b.A));
 BridgeQuiet(spokenFrames,db,always);
 foreach(var c in cuts){c.Certain=c.Use;c.Use=always||c.Certain;}
 RestoreCoordinates(Math.Max(track,0));
 }
 static string Norm(string s){return Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{M}\p{Nd}]","");}
 int Quiet(int ms){int best=ms;double score=100;
 for(int j=Math.Max(0,ms/10-16);j<Math.Min(levels.Count,ms/10+6);j++){
 double v=levels[j]+Math.Abs(j*10-ms)*.13;if(v<score){best=j*10;score=v;}}
 return best;}
 public void MatchTakes(Word[] words,string script,bool shortCuts=false){
 var ws=words.Where(w=>Norm(w.text)!="").ToArray();var t=ws.Select(w=>Norm(w.text)).ToArray();
 string reftext=" "+String.Join(" ",Regex.Split(script.Replace("'","").Replace("’","").ToLowerInvariant(),"[^a-z0-9]+").Where(s=>s!=""))+" ";
 bool guided=reftext.Trim().Length>0;
 for(int i=0;i<t.Length-1;i++){
 if(i%50==0)Report(i,t.Length);
 int best=0,end=0;bool correction=false;
 for(int j=i+1;j<Math.Min(t.Length,i+100);j++){
 if(ws[j].offsets["from"]-ws[i].offsets["from"]>45000)break;
 if(t[i]!=t[j])continue;
 int n=0;while(i+n<j&&j+n<t.Length&&t[i+n]==t[j+n])n++;
 if(n==1&&Emphasis.IsMatch(t[i])||j==i+n&&Intentional(t,i,n))continue;
 int repairScore=Corrected(t,ws,i,j,n);
 if(repairScore>best&&(!guided||!reftext.Contains(" "+String.Join(" ",t.Skip(i).Take(j-i+repairScore))+" "))){
  best=repairScore;end=j;correction=true;continue;
 }
 bool restart=n==1&&t[i].Length>=3&&j==i+2&&ws[j-1].offsets.ContainsKey("to")&&ws[j].offsets["from"]-ws[j-1].offsets["to"]>500&&ws[j].offsets["from"]-ws[i].offsets["from"]<3000;
 if((n<2&&j!=i+1&&!restart)||j-i-n>Math.Min(6,n+1)||n<=best)continue;
 if(n>=2&&j-i>n){
 bool repair=t.Skip(i+n).Take(j-i-n).Any(z=>Filler(z)||z=="mean"||z=="sorry"||z=="rather"||z=="again");
 if(!repair&&(n<3||j-i-n>2))continue;
 }
 // Do not remove repetition that the author explicitly wrote.
 string both=" "+String.Join(" ",t.Skip(i).Take(j-i+n))+" ";
 if(guided&&reftext.Contains(both))continue;
 if(n>=2&&j-i==n&&ws[j].offsets["from"]-ws[i].offsets["from"]>30000)continue;
 best=n;end=j;correction=false;
 }
 if(best==0)continue;
 string phrase=" "+String.Join(" ",t.Skip(i).Take(best))+" ";
 bool unique=guided&&reftext.Contains(phrase)&&reftext.IndexOf(phrase,StringComparison.Ordinal)==reftext.LastIndexOf(phrase,StringComparison.Ordinal);
 int left=i,right=end;
 // A correction marker before the second phrase can replace its subject as well.
 if(!correction&&best>=3&&i>0&&end-i>best+1&&t.Skip(i+best).Take(end-i-best).Any(z=>z=="mean"||z=="sorry"||z=="rather")){
 if(Regex.IsMatch(t[i-1],"^(i|it|he|she|they|we|you|that|this)$")&&Regex.IsMatch(t[end-1],"^(i|it|he|she|they|we|you|that|this)$")){left--;right--;}
 }
 int a=Quiet(ws[left].offsets["from"]),b=Quiet(ws[right].offsets["from"]);
 int priorEnd;
 if(left>0&&ws[left-1].offsets.TryGetValue("to",out priorEnd))a=Math.Max(a,priorEnd);
 b=Math.Min(b,ws[right].offsets["from"]);
 if(i==0&&a<500)a=0;
 if(b<=a+60||b>=duration)continue;
 bool exact=end-i==best;
 bool scriptedTwice=guided&&reftext.Contains(phrase)&&!unique;
 bool auto=!correction&&exact&&!scriptedTwice&&b-a<30000&&best>=(shortCuts?1:unique?2:3);
 string tag=correction?"Possible correction":auto?"Retake":best==1?"Repeated word":"Review restart";
 cuts.Add(new Cut{A=a,B=b,Use=auto,Label=tag+"   ·   "+String.Join(" ",ws.Skip(left).Take(Math.Min(right-left,10)).Select(w=>w.text.Trim()))});
 i=end-1;
 }}
 static bool Filler(string word){return Regex.IsMatch(word,@"^(u+h+|u+m+|e+r+m+|h+m+|m+m+|a+h+|h+u+h+)$");}
 internal class AnalysisCache {
  public List<Heard> Heard;public SpeechWord[] Words;public string Model;
  public List<Tuple<int,string,float>> Scores;
 }
 internal Dictionary<string,AnalysisCache> Cache=new Dictionary<string,AnalysisCache>();
 List<Tuple<int,string,float>> Scores(string pcm){
 // Run overlapping 0.96 s frames, but constrain boundaries to actual sound activity.
 var events=new List<Tuple<int,string,float>>(); // audio classes from bundled labels.csv
 using(var model=new Sounds())using(var stream=File.OpenRead(pcm)){
 const int step=7680,frames=48;
 byte[] buf=new byte[2*(step*(frames-1)+15600)];
 for(long block=0;block<stream.Length;block+=2*step*frames)for(long pos=block;pos<stream.Length&&pos<block+2*step;pos+=step){
 stream.Position=pos;int read=stream.Read(buf,0,buf.Length);
 float[] x=new float[buf.Length/2];for(int k=0;k<read/2;k++)x[k]=BitConverter.ToInt16(buf,k*2)/32768f;
 var scores=model.Score(x);if(Job!=null){Job.Check();Job.Sound=(int)Math.Min(100,(block/2+(pos==block?step*frames/2:step*frames))*200/stream.Length);}
 for(int j=0;j<frames&&j*step*2<read&&j*521+520<scores.Length;j++){
 int o=j*521;int cls=scores[o+42]>scores[o+43]?42:43;
 if(scores[o+32]>scores[o+cls])cls=32;
 if(scores[o+36]>scores[o+cls])cls=36;
 float laugh=scores[o+13];
 for(int z=14;z<=18;z++)laugh=Math.Max(laugh,scores[o+z]);
 if(laugh>=.16f&&laugh>=scores[o+cls]*.65f){
  events.Add(Tuple.Create((int)(pos/32)+j*480,"Laughter",laugh));continue;
 }
 float value=scores[o+cls];if(value<(cls==36?.19f:.12f)||cls==36&&scores[o]>.4f)continue;
 events.Add(Tuple.Create((int)(pos/32)+j*480,cls==42?"Cough":cls==43?"Throat clear":cls==36?"Breath":"Humming",value));
 }}}
 events.Sort((x,y)=>x.Item1.CompareTo(y.Item1));
 return events;
 }
 void DetectSounds(List<Tuple<int,string,float>> events,List<Heard> words,string script,int db){
 foreach(var w in words){
 if(!Filler(w.word)||Regex.IsMatch(script,@"\b"+Regex.Escape(w.word)+@"\b",RegexOptions.IgnoreCase))continue;
 int a=Quiet((int)(w.start*1000)),b=Quiet((int)(w.end*1000));
 if(b>a+60&&b<=duration&&!cuts.Any(c=>c.A<b&&c.B>a))cuts.Add(new Cut{A=a,B=b,Label="Filler   ·   "+w.word});
 }
 int eventIndex=0;
 Stage("Checking isolated sounds");int start=-1,tail=0,wi=0;
 for(int k=0;k<=levels.Count;k++){
 if(k%100==0)Report(k,levels.Count);
 if(k<levels.Count&&levels[k]>=Math.Max(-55,db-8)){
 if(start<0)start=k;tail=k+1;continue;}
 if(start<0||(k<levels.Count&&k-tail<12))continue;
 int a=start*10,b=tail*10;start=-1;
 if(b-a<70||b-a>2600)continue;
 while(wi<words.Count&&words[wi].end*1000<=a+30)wi++;
 bool spoken=wi<words.Count&&words[wi].start*1000<b-30;
 while(eventIndex<events.Count&&events[eventIndex].Item1+960<=a+40)eventIndex++;
 Tuple<int,string,float> hit=null;bool laughing=false;
 for(int j=eventIndex;j<events.Count&&events[j].Item1<b-40;j++){
 var ev=events[j];if(ev.Item2=="Laughter")laughing=true;if(Math.Min(b,ev.Item1+960)-Math.Max(a,ev.Item1)>=Math.Min(160,(b-a)/2)&&(hit==null||ev.Item3>hit.Item3))hit=ev;
 }
 // A sound score describes a 960 ms window, not the exact burst. Never let
 // that score cut through recognized speech, even in Always cut mode.
 if(spoken)continue;
 if(!RemoveLaugh&&laughing)continue;
 // An isolated short onset can precede the recognizer's first aligned syllable.
 if(wi<words.Count){
  double gap=words[wi].start*1000-b;
  if(b-a<=350&&gap<=490||gap<=160&&b-a<650)continue;
  if(gap<620&&b-a<440&&(hit==null||hit.Item3<.8f))continue;
 }
 if(hit!=null&&hit.Item2=="Breath"&&(b-a<140||b-a>1600))continue;
 if(hit==null&&(words.Count==0||b-a>1100))continue;
 a=Math.Max(0,a-30);b=Math.Min(duration,b+40);
 if(wi>0)a=Math.Max(a,(int)Math.Ceiling(words[wi-1].end*1000));
 if(wi<words.Count)b=Math.Min(b,(int)Math.Floor(words[wi].start*1000));
 if(b-a<60)continue;
 if(cuts.Any(c=>c.A<b&&c.B>a))continue;
 cuts.Add(new Cut{A=a,B=b,Label=hit==null?"Isolated sound":hit.Item2,Use=hit!=null&&hit.Item3>.65f});
 }}
 public int Removed(){return Shared().Sum(x=>x[1]-x[0]);}
 public int Hit(int x,int width,int previous){
 if(duration<=0||width<=0)return -1;
 double scale=width/(double)duration;
 var hits=Enumerable.Range(0,cuts.Count).Where(i=>x>=Math.Floor(cuts[i].A*scale)&&x<=Math.Ceiling(cuts[i].B*scale)).ToList();
 if(hits.Count>0)return hits[(hits.IndexOf(previous)+1)%hits.Count];
 double nearest=4;int index=-1;
 for(int i=0;i<cuts.Count;i++){
 double distance=Math.Min(Math.Abs(x-cuts[i].A*scale),Math.Abs(x-cuts[i].B*scale));
 if(distance<nearest){nearest=distance;index=i;}}
 return index;
 }
 public void Render(string path,int first,int last,bool edited){
 var spans=new List<Tuple<int,int>>();int at=first;
 if(edited)foreach(var c in cuts.Concat(Deleted.Select(r=>new Cut{A=r[0],B=r[1],Use=true})).Where(c=>c.Use&&c.B>first&&c.A<last).OrderBy(c=>c.A)){
 if(at<c.A)spans.Add(Tuple.Create(at,c.A));at=Math.Max(at,c.B);}
 if(at<last)spans.Add(Tuple.Create(at,last));
 if(spans.Count==0)throw new Exception("No audio remains in this selection.");
 using(var src=File.OpenRead(Raw))
 using(var output=new BinaryWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write))){
 output.Write(Encoding.ASCII.GetBytes("RIFF....WAVEfmt "));output.Write(16);output.Write((short)1);output.Write((short)1);output.Write(Rate);output.Write(Rate*2);output.Write((short)2);output.Write((short)16);output.Write(Encoding.ASCII.GetBytes("data"));output.Write(0);
 Stage("Writing WAV");long done=0,bytesTotal=spans.Sum(v=>(long)(v.Item2-v.Item1)*96);
 byte[] buf=new byte[96000];int k=0;
 foreach(var span in spans){
 int length=(span.Item2-span.Item1)*96;src.Position=(long)span.Item1*96;
 for(int off=0;off<length;){
 int count=src.Read(buf,0,Math.Min(buf.Length,length-off));if(count<=0)throw new EndOfStreamException();
 for(int j=0;j<count;j+=2){
 int pos=off+j,edge=Math.Min(k>0||span.Item1>first?pos:480,k<spans.Count-1||span.Item2<last?length-pos-2:480);
 if(edge<480){short s=(short)((short)(buf[j]|buf[j+1]<<8)*edge/480);buf[j]=(byte)s;buf[j+1]=(byte)(s>>8);}}
 if(edited&&(VoiceGain!=0||VoiceFx!=null)){double baseGain=Math.Pow(10,VoiceGain/20.0),gain=baseGain;for(int j=0;j<count;j+=2){
 if(VoiceFx!=null&&j%480==0)gain=baseGain*VoiceFx.Factor(span.Item1+(off+j)/96,duration);
 int v=(int)Math.Max(-32768,Math.Min(32767,BitConverter.ToInt16(buf,j)*gain));buf[j]=(byte)v;buf[j+1]=(byte)(v>>8);}}
 if(edited&&Muted.Contains(0))Array.Clear(buf,0,count);
 output.Write(buf,0,count);off+=count;done+=count;Report(done,bytesTotal);}k++;}
 int bytes=(int)output.BaseStream.Length;output.Seek(4,SeekOrigin.Begin);output.Write(bytes-8);output.Seek(40,SeekOrigin.Begin);output.Write(bytes-44);
 }}
 public string Playback(string mode,Cut selection,int listenTrack=-1){
 if(Video!=null&&mode!="clip")return MoviePreview(true,mode=="original");
 if(listenTrack<0&&selection!=null)listenTrack=selection.Track;
 if(Video!=null&&listenTrack>=0&&listenTrack!=Primary){
 string name=Guid.NewGuid()+".wav";
 Run("ffmpeg.exe","-v error -nostdin -ss "+selection.A+"ms -i "+Q(Video.Path)+" -map 0:a:"+listenTrack+" -t "+(selection.B-selection.A)+"ms -ac 1 -ar 48000 "+name);
 return Path.Combine(dir,name);}
 if(mode!="clip"&&mode!="original"&&mode!="edited")throw new ArgumentException("Unknown playback mode");
 string f=Path.Combine(dir,mode+".wav");
 if(File.Exists(f))File.Delete(f);
 if(mode=="clip")Render(f,selection.A,selection.B,false);
 else Render(f,0,duration,mode=="edited");
 return f;
 }
}
