using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;

public class SpeechWord {
 public int A,B,Speaker;
 public string Text;
 public SpeechWord Copy(){return (SpeechWord)MemberwiseClone();}
}
public partial class Engine {
 public Dictionary<int,SpeechWord[]> Timings=new Dictionary<int,SpeechWord[]>();
 public string RecognitionWarning="";
 static readonly Regex Lexeme=new Regex(@"[\p{L}\d]+(?:['’\-][\p{L}\d]+)*[.,!?:;…]*",RegexOptions.Compiled);
 static string Spelling(string text){return Regex.Replace(text.Trim(),@"[.,!?:;…]+$","");}
 static bool Near(string a,string b){
  if(Math.Min(a.Length,b.Length)<4||Math.Abs(a.Length-b.Length)>1||a[0]!=b[0])return false;
  int i=0,j=0,cost=0;
  while(i<a.Length&&j<b.Length){
   if(a[i]==b[j]){i++;j++;continue;}
   if(++cost>1)return false;
   if(a.Length>=b.Length)i++;
   if(a.Length<=b.Length)j++;
  }
  return cost+(a.Length-i)+(b.Length-j)<=1;
 }
 // Only borrow spellings with acoustic support. Never fill gaps from a script.
 public static SpeechWord[] Spell(SpeechWord[] source,string script){
  source=ApplyVocabulary(source,CaptionLibrary.Read().Vocabulary);
  if(String.IsNullOrWhiteSpace(script))return source;
  var lex=Lexeme.Matches(script).Cast<Match>().Select(m=>Spelling(m.Value)).ToArray();
  var names=lex.Where(w=>w.Length>=3&&(Char.IsUpper(w[0])||w.Any(Char.IsDigit)||w.Any(Char.IsUpper))).Distinct().Take(600).ToArray();
  var byName=names.GroupBy(w=>Norm(w)).ToDictionary(g=>g.Key,g=>g.First());
  var context=new Dictionary<string,string>();
  for(int i=1;i<lex.Length-1;i++){
   string key=Norm(lex[i-1])+" "+Norm(lex[i+1]),prior;
   if(context.TryGetValue(key,out prior)&&prior!=lex[i])context[key]="";else context[key]=lex[i];
  }
  var result=new List<SpeechWord>();
  var punctuation=new Dictionary<string,string>();
  var tokens=Lexeme.Matches(script).Cast<Match>().Select(m=>m.Value).ToArray();
  for(int z=2;z<tokens.Length;z++){
   string key=Norm(tokens[z-2])+" "+Norm(tokens[z-1])+" "+Norm(tokens[z]);
   string suffix=tokens[z].Substring(lex[z].Length);
   if(punctuation.ContainsKey(key)&&punctuation[key]!=suffix)suffix="";
   punctuation[key]=suffix;
  }
  for(int i=0;i<source.Length;i++){
   var w=source[i].Copy();string n=Norm(w.Text),rep;
   if(i+1<source.Length&&source[i+1].A-w.B<260&&Spelling(w.Text)==w.Text&&byName.TryGetValue(n+Norm(source[i+1].Text),out rep)){
    var tail=source[++i];w.B=tail.B;w.Text=rep+tail.Text.Substring(Spelling(tail.Text).Length);
   }else{
    if(!byName.TryGetValue(n,out rep)){
     if(i>0&&i+1<source.Length&&context.TryGetValue(Norm(source[i-1].Text)+" "+Norm(source[i+1].Text),out rep)&&Near(n,Norm(rep))){}
     else rep=n.Length>=6?names.FirstOrDefault(x=>Near(n,Norm(x))):null;
    }
    if(!String.IsNullOrEmpty(rep))w.Text=rep+w.Text.Substring(Spelling(w.Text).Length);
   }
   if(result.Count>=2&&Spelling(w.Text)==w.Text&&punctuation.TryGetValue(Norm(result[result.Count-2].Text)+" "+Norm(result.Last().Text)+" "+Norm(w.Text),out rep))w.Text+=rep;
   result.Add(w);
  }
  return result.ToArray();
 }
 // Align the punctuation-aware transcript to the acoustic word boundaries.
 // Short windows bound the memory cost even for multi-hour recordings.
 static bool Expansion(string contraction,string first,string second){
  if(second=="will")return contraction==first+"ll";
  if(second=="have")return contraction==first+"ve";
  if(second=="are")return contraction==first+"re";
  if(second=="am")return contraction==first+"m";
  if(second=="is")return contraction==first+"s";
  if(second=="not")return contraction==first+"nt"||first=="will"&&contraction=="wont"||first=="can"&&contraction=="cant";
  return false;
 }
 static List<SpeechWord> Align(List<SpeechWord> raw,List<SpeechWord> text){
  int n=raw.Count,m=text.Count;
  if(m==0)return raw;
  if(n==0)return raw;
  if(n>1500||m>1500)return text;
  var a=raw.Select(w=>Norm(w.Text)).ToArray();var b=text.Select(w=>Norm(w.Text)).ToArray();
  var scores=new double[n+1,m+1];var moves=new byte[n+1,m+1];
  for(int i=1;i<=n;i++)scores[i,0]=-i;
  for(int j=1;j<=m;j++)scores[0,j]=-j*1.35;
  for(int i=1;i<=n;i++)for(int j=1;j<=m;j++){
   var u=raw[i-1];var v=text[j-1];
   double distance=Math.Abs((u.A+u.B-v.A-v.B)*.0005);
   bool exact=a[i-1]==b[j-1];
   double match=(exact?5:Near(a[i-1],b[j-1])?3:-.8)-Math.Min(12,distance*.19+Math.Max(0,distance-9));
   if(!exact&&((i<n&&a[i-1]==a[i])||(i>1&&a[i-1]==a[i-2])))match-=2;
   if(!exact&&i<n&&j<m&&a[i]==b[j])match+=.27;
   if(!exact&&i>1&&j>1&&a[i-2]==b[j-2])match+=.27;
   double best=scores[i-1,j-1]+match;byte move=0;
   if(scores[i-1,j]-1>best){best=scores[i-1,j]-1;move=1;}
   if(scores[i,j-1]-1.35>best){best=scores[i,j-1]-1.35;move=2;}
   if(j>1&&Expansion(a[i-1],b[j-2],b[j-1])&&scores[i-1,j-2]+5>best){best=scores[i-1,j-2]+5;move=3;}
   if(i>1&&Expansion(b[j-1],a[i-2],a[i-1])&&raw[i-1].A-raw[i-2].B<200&&scores[i-2,j-1]+5>best){best=scores[i-2,j-1]+5;move=4;}
   scores[i,j]=best;moves[i,j]=move;
  }
  var output=new List<SpeechWord>();int x=n,y=m;
  while(x>0||y>0){
   if(y==0||x>0&&moves[x,y]==1){output.Add(raw[--x]);continue;}
   if(x==0||moves[x,y]==2){var extra=text[--y];if(extra.B-extra.A<1200&&raw.Any(z=>z.A<extra.B+300&&z.B>extra.A-300))output.Add(extra);continue;}
   if(moves[x,y]==3){
    var combined=raw[--x].Copy();y-=2;var tail=text[y+1].Text;
    combined.Text+=tail.Substring(Spelling(tail).Length);output.Add(combined);continue;
   }
   if(moves[x,y]==4){
    x-=2;output.Add(new SpeechWord{Text=text[--y].Text,A=raw[x].A,B=raw[x+1].B});continue;
   }
   var word=raw[--x].Copy();var refined=text[--y];
   // A conjunction after a long, omitted restart should not replace its final word.
   if(x+1>=n||raw[x+1].A-word.B<420||!Regex.IsMatch(b[y],"^(and|or|but|because|so)$")||a[x]==b[y])word.Text=refined.Text;
   output.Add(word);
  }
  output.Reverse();
  // Whisper can hear an extra word where Vosk recorded only one long
  // acoustic interval. Keep the anchors in order and share local time.
  var extras=new HashSet<SpeechWord>(text);
  for(int i=0;i<output.Count;){
   if(!extras.Contains(output[i])){i++;continue;}
   int first=i;while(i<output.Count&&extras.Contains(output[i]))i++;
   var before=first==0?null:output[first-1];var after=i==output.Count?null:output[i];
   int left=before==null?output[first].A:before.B;
   int right=after==null?output[i-1].B:after.A;
   int count=i-first;
   if(right-left<count*65){
    if(before!=null)left-=Math.Min(count*100,(before.B-before.A)/3);
    if(after!=null)right+=Math.Min(count*100,(after.B-after.A)/3);
   }
   if(right-left<count*15)continue;
   if(before!=null)before.B=left;
   if(after!=null)after.A=right;
   if(right-left>1200*count){
    left=Math.Max(left,Math.Min(right-100*count,output[first].A));
    right=Math.Min(right,Math.Max(left+100*count,output[i-1].B));
   }
   for(int k=0;k<count;k++){
    output[first+k].A=left+(right-left)*k/count;
    output[first+k].B=left+(right-left)*(k+1)/count;
   }
  }
  return output;
 }
 public static bool FastEnglish;
 public static string ModelName{get{return FastEnglish?"Small English":"Large v3 Turbo";}}
 List<SpeechWord> DecodeEnglish(string pcm,List<Heard> heard,string language="en"){
  if(language!="en")return DecodeWithModel(pcm,heard,true,language);
  if(!FastEnglish){
   try{return DecodeWithModel(pcm,heard,true);}
   catch(OperationCanceledException){throw;}
   catch(Exception){RecognitionWarning="Large v3 Turbo unavailable. Using Small English.";}
  }
  return DecodeWithModel(pcm,heard,false);
 }
 List<SpeechWord> DecodeWithModel(string pcm,List<Heard> heard,bool turbo,string language="en"){ 
  string root=AppDomain.CurrentDomain.BaseDirectory,cli=Path.Combine(root,@"engine\Release\whisper-cli.exe");
  string model=Path.Combine(root,turbo?@"sound\large-v3-turbo.bin":@"sound\small.en.bin");
  var raw=heard.Select(w=>new SpeechWord{A=(int)Math.Round(w.start*1000),B=(int)Math.Round(w.end*1000),Text=w.word}).ToList();
  if(!File.Exists(cli)||!File.Exists(model)){if(turbo)throw new IOException("Missing Turbo model");RecognitionWarning="Using basic recognition. English model unavailable.";return raw;}
  var result=new List<SpeechWord>();int cursor=0;
  int length=(int)(new FileInfo(pcm).Length/32);
  Worker worker=null;
  try{
   if(UseVulkan)try{worker=new Worker(model,pcm,language);}catch(Exception){Backend="CPU fallback";}
   else Backend="CPU";
   Stage(turbo?"Whisper Large v3 Turbo":"Whisper Small English");
   for(int start=0;start<length;){
    int end=Math.Min(start+115000,length);
    if(end<length){
     int k=cursor;while(k<raw.Count&&raw[k].B<end-6000)k++;
     int widest=0,bound=end;
     while(k+1<raw.Count&&raw[k+1].A<end){int gap=raw[k+1].A-raw[k].B;if(gap>widest){widest=gap;bound=raw[k].B+gap/2;}k++;}
     if(bound>start)end=bound;
    }
    if(Job!=null)Job.Check();
    var chunk=new List<SpeechWord>();while(cursor<raw.Count&&raw[cursor].A<end)chunk.Add(raw[cursor++]);
    Transcript parsed=null;
    if(worker!=null){
     try{
      Backend="GPU · Vulkan";if(Job!=null)Job.Device=Backend;
      parsed=worker.Decode(start,end-start,pc=>Report(start+(end-start)*pc/100,length));
     }catch(OperationCanceledException){throw;}catch(Exception){
      worker.Dispose();worker=null;Backend="CPU fallback";
     }
    }
    if(Job!=null)Job.Device=Backend;
    if(parsed==null){
    string prefix=Path.Combine(dir,"english"),wav=prefix+".wav";
    int count=(end-start)*32;byte[] audio=new byte[count];
    using(var file=File.OpenRead(pcm)){file.Position=start*32L;file.Read(audio,0,count);}
    using(var writer=new BinaryWriter(File.Create(wav))){
     writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(count+36);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
     writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(16000);writer.Write(32000);writer.Write((short)2);writer.Write((short)16);
     writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(count);writer.Write(audio);
    }
    var info=new ProcessStartInfo(cli,"-m "+Q(model)+" -t "+SpeechThreads+" -l "+language+" -bs 3 -ml 1 -sow -oj -of english -f english.wav"){
     WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true
    };
    if(File.Exists(prefix+".json"))File.Delete(prefix+".json");
    using(var proc=Process.Start(info)){
     var err=proc.StandardError.ReadToEndAsync();var stdout=proc.StandardOutput.ReadToEndAsync();
     while(!proc.WaitForExit(100))if(Job!=null&&Job.Cancelled){try{proc.Kill();}catch(InvalidOperationException){}proc.WaitForExit();Job.Check();}
     err.Wait();stdout.Wait();if(Job!=null)Job.Check();if(proc.ExitCode!=0)throw new IOException("Speech decoder failed.");
    }
    parsed=new JavaScriptSerializer().Deserialize<Transcript>(File.ReadAllText(prefix+".json"));
    }
    var tokens=new List<SpeechWord>();
    foreach(var word in parsed.transcription){
     string value=word.text.Trim();
     if(value==""||value.StartsWith("[")||value.StartsWith("(")||Norm(value)=="")continue;
     int a=start+word.offsets["from"],b=Math.Min(end,start+word.offsets["to"]);
     if(b<=a)continue;
     tokens.Add(new SpeechWord{A=a,B=b,Text=value});
    }
    foreach(var w in language=="en"?Align(chunk,tokens):tokens){
     if(w.A>=end)continue;
     if(language=="en"){if(w.Text.StartsWith("i'"))w.Text="I"+w.Text.Substring(1);if(w.Text=="i")w.Text="I";if(result.Count==0&&w.Text.Length>0)w.Text=Char.ToUpperInvariant(w.Text[0])+w.Text.Substring(1);}var prev=result.LastOrDefault();
     if(prev!=null&&w.Text.EndsWith("%")&&w.A-prev.B<150){
      int digit;
      if(int.TryParse(w.Text.TrimEnd('%'),out digit)&&digit>=0&&digit<=20&&Norm(prev.Text)=="zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty".Split(' ')[digit]){
       prev.Text=w.Text;prev.B=w.B;continue;
      }
     }
     if(prev!=null&&prev.Text.EndsWith("%")&&Norm(w.Text)=="percent"&&w.A-prev.B<200){prev.B=Math.Max(prev.B,w.B);continue;}
     if(prev!=null&&w.A<prev.B){
      if(w.A<=prev.A||w.B<=prev.B)continue;
      prev.B=w.A;
     }
     if(w.B>w.A)result.Add(w);
    }
    Report(end,length);start=end;
   }
   return result;
  }catch(OperationCanceledException){throw;}
  catch(Exception e){if(turbo)throw;RecognitionWarning="Using basic recognition. "+e.Message;return raw;}
  finally{if(worker!=null)worker.Dispose();foreach(string ext in new[]{".wav",".json"})try{File.Delete(Path.Combine(dir,"english"+ext));}catch(IOException){}}
 }
 public SpeechWord[] RecognizeTrack(int i){
  string f=Path.Combine(dir,"caption.pcm");
  try{
   Stage("Preparing track "+(i+1),Video.Duration);
   Run("ffmpeg.exe","-v error -nostdin -y -i "+Q(Video.Path)+" -map 0:a:"+i+" -af aresample=16000:async=1:first_pts=0 -ar 16000 -ac 1 -f s16le caption.pcm");
   KeepAudio(f,32);Stage("Locating words");string language=Video.Language(i);var heard=language=="en"?Sounds.Listen(f,Report):new List<Heard>();
   return SourceWords(RefineOnsets(f,DecodeEnglish(f,heard,language).ToArray()));
  }finally{if(File.Exists(f))File.Delete(f);}
 }
}
