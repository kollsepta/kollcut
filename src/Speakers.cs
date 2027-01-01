using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using P=System.IntPtr;

partial class Sounds {
 [DllImport("libvosk")] static extern P vosk_spk_model_new(byte[] path);
 [DllImport("libvosk")] static extern void vosk_spk_model_free(P spk);
 [DllImport("libvosk")] static extern P vosk_recognizer_new_spk(P m,float rate,P spk);
 [DllImport("libvosk")] static extern void vosk_recognizer_reset(P recognizer);
 class Result {public double[] spk{get;set;}}
 class Turn {public int Start,End;public double[] Vector;}
 static double[] Unit(double[] v){
  double n=Math.Sqrt(v.Sum(x=>x*x));if(n<1e-8)return null;
  for(int i=0;i<v.Length;i++)v[i]/=n;return v;
 }
 static double Similar(double[] a,double[] b){
  double dot=0;for(int i=0;i<a.Length;i++)dot+=a[i]*b[i];return dot;
 }
 static int[] Cluster(double[][] vectors,int requested){
  var labels=new int[vectors.Length];var centers=new List<double[]>();
  if(requested==0){
   // Require corroboration before a short hesitation can become a new speaker.
   // Limit candidate voices to keep memory and processing linear on long recordings.
   var sumsByVoice=new List<double[]>();var seeds=new List<double[]>();var support=new List<int>();
   foreach(var v in vectors){
    double best=.53;int nearest=-1;
    for(int k=0;k<seeds.Count;k++){double score=Similar(v,seeds[k]);if(score>best){best=score;nearest=k;}}
    if(nearest<0){
     if(seeds.Count<32){seeds.Add(v);sumsByVoice.Add(v.ToArray());support.Add(1);}
     continue;
    }
    support[nearest]++;
    for(int j=0;j<v.Length;j++)sumsByVoice[nearest][j]+=v[j];
    seeds[nearest]=Unit(sumsByVoice[nearest].ToArray());
   }
   foreach(int k in Enumerable.Range(0,seeds.Count).OrderByDescending(i=>support[i])){
    if(centers.Count==6||support[k]<2)break;
    if(centers.All(v=>Similar(v,seeds[k])<.54))centers.Add(seeds[k]);
   }
   if(centers.Count<2)return Enumerable.Repeat(1,vectors.Length).ToArray();
   requested=centers.Count;
  }else centers.Add(vectors[0]);
  while(centers.Count<requested){
   double least=.9999;double[] next=null;
   foreach(var v in vectors){
    double best=centers.Max(c=>Similar(c,v));
    if(best<least){least=best;next=v;}
   }
   if(next==null)break;centers.Add(next);
  }
  for(int pass=0;pass<12;pass++){
   bool changed=false;var sums=centers.Select(c=>new double[c.Length]).ToArray();
   for(int n=0;n<vectors.Length;n++){
    int best=0;double score=-2;
    for(int k=0;k<centers.Count;k++){double s=Similar(vectors[n],centers[k]);if(s>score){best=k;score=s;}}
    if(labels[n]!=best)changed=true;labels[n]=best;
    for(int j=0;j<vectors[n].Length;j++)sums[best][j]+=vectors[n][j];
   }
   if(!changed)break;
   for(int k=0;k<centers.Count;k++)centers[k]=Unit(sums[k])??centers[k];
  }
  var order=labels.Distinct().ToList();return labels.Select(i=>order.IndexOf(i)+1).ToArray();
 }
 public static void Voices(string file,SpeechWord[] words,int count,Action<long,long> report){
  if(words.Length==0)return;
  var turns=new List<Turn>();var json=new JavaScriptSerializer();vosk_set_log_level(-1);
  P model=P.Zero,spk=P.Zero,r=P.Zero;
  try{
   model=vosk_model_new(System.Text.Encoding.UTF8.GetBytes(Path.Combine(root,"vosk-model-small-en-us-0.15")+"\0"));
   spk=vosk_spk_model_new(System.Text.Encoding.UTF8.GetBytes(Path.Combine(root,"vosk-model-spk-0.4")+"\0"));
   if(model==P.Zero||spk==P.Zero)throw new IOException("Missing offline speaker model.");
   r=vosk_recognizer_new_spk(model,16000,spk);
   if(r==P.Zero)throw new IOException("Could not start voice recognition.");
   using(var stream=File.OpenRead(file)){
    var buf=new byte[32*5000];
    for(int i=0;i<words.Length;){
     report(i,words.Length);
     int j=i+1;
     while(j<words.Length&&words[j].A-words[i].A<3300){
      int gap=words[j].A-words[j-1].B;
      if(gap>380||gap>165&&words[j-1].B-words[i].A>1150||
       words[j-1].B-words[i].A>850&&".!?".Contains(words[j-1].Text.LastOrDefault()))break;
      j++;
     }
     var turn=new Turn{Start=i,End=j};turns.Add(turn);
     int a=Math.Max(0,words[i].A-45),b=words[j-1].B+55;
     stream.Position=32L*a;int size=stream.Read(buf,0,Math.Min(buf.Length,32*Math.Min(5000,b-a)));
     if(size>=32*420){
      vosk_recognizer_accept_waveform(r,buf,size);
      var vector=json.Deserialize<Result>(Marshal.PtrToStringAnsi(vosk_recognizer_final_result(r))).spk;
      if(vector!=null)turn.Vector=Unit(vector);
      vosk_recognizer_reset(r);
     }
     i=j;
    }
   }
  }finally{if(r!=P.Zero)vosk_recognizer_free(r);if(spk!=P.Zero)vosk_spk_model_free(spk);if(model!=P.Zero)vosk_model_free(model);}
  var features=turns.Where(t=>t.Vector!=null).Select(t=>t.Vector).ToArray();
  if(features.Length==0)throw new InvalidOperationException("Too little clear speech to separate speakers. Generate without speaker detection.");
  var ids=Cluster(features,count);int idx=0;
  foreach(var t in turns){
   int id=t.Vector==null?ids[Math.Max(0,idx-1)]:ids[idx++];
   for(int n=t.Start;n<t.End;n++)words[n].Speaker=id;
  }
 }
}
partial class Engine {
 public List<CaptionCue> GenerateCues(int track,SpeechWord[] timing,string script,int count,bool speakers,int expected){
  var words=LocalSpell(timing,script,Video.Language(track)).Select(w=>w.Copy()).ToArray();
  if(speakers&&words.Length>0){
   string file=Path.Combine(dir,"voices.pcm");
   try{
    Stage("Preparing voices",Video.Duration);
    Run("ffmpeg.exe","-v error -nostdin -y -i "+Q(Video.Path)+" -map 0:a:"+track+" -af aresample=16000:async=1:first_pts=0 -ar 16000 -ac 1 -f s16le voices.pcm");
    Stage("Separating speakers");Sounds.Voices(file,words,expected,Report);
   }finally{if(File.Exists(file))File.Delete(file);}
  }
  Stage("Grouping words");return GroupWords(words,count,Video.Duration);
 }
}
