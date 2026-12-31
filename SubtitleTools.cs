using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class CaptionLibrary {
 public string Vocabulary="";
 public Dictionary<string,CaptionStyle> Presets=new Dictionary<string,CaptionStyle>();
 internal static string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","SubtitleLibrary.json");
 public static CaptionLibrary Read(){
  try{
   var data=new JavaScriptSerializer().Deserialize<CaptionLibrary>(File.ReadAllText(FileName));
   if(data!=null&&data.Presets!=null)return data;
  }catch(Exception){}
  return new CaptionLibrary();
 }
 public void Save(){
  Directory.CreateDirectory(Path.GetDirectoryName(FileName));
  string temp=FileName+".tmp";
  File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this));
  if(File.Exists(FileName))File.Replace(temp,FileName,null);else File.Move(temp,FileName);
 }
}
partial class Engine {
 // Tighten only word onsets following a real quiet interval. Leave connected speech alone.
 static SpeechWord[] RefineOnsets(string pcm,SpeechWord[] words){
  var buffer=new byte[32*200];
  using(var audio=File.OpenRead(pcm)){
   for(int i=0;i<words.Length;i++){
    var w=words[i];int last=i==0?0:words[i-1].B;
    if(w.A-last<85||w.B-w.A<105)continue;
    int a=w.A-75;
    audio.Position=32L*a;
    int frames=audio.Read(buffer,0,buffer.Length)/160;
    if(frames<30)continue;
    var rms=new double[frames];double max=0;
    for(int f=0;f<frames;f++){
     double sum=0;for(int k=0;k<160;k+=2){double value=BitConverter.ToInt16(buffer,160*f+k);sum+=value*value;}
     rms[f]=Math.Sqrt(sum/80);max=Math.Max(max,rms[f]);
    }
    double noise=rms.Take(6).Average(),gate=Math.Max(30,Math.Max(noise*3,max*.055));
    if(max<gate*2)continue;
    for(int f=6;f<frames-2;f++)if(rms[f]>=gate&&rms[f+1]>=gate&&rms[f+2]>=gate){
     int proposed=a+5*f-5;
     if(Math.Abs(proposed-w.A)<=45&&proposed>=last&&w.B-proposed>=70)w.A=proposed;
     break;
    }
   }
  }
  return words;
 }
 public static SpeechWord[] ApplyVocabulary(SpeechWord[] source,string text){
  if(String.IsNullOrWhiteSpace(text))return source;
  var dict=new Dictionary<string,string>();
  foreach(string row in text.Split('\n')){
   var pair=row.Trim().Split('=');
   var key=Regex.Replace(pair[0].Trim(),@"\s+"," ").ToLowerInvariant();
   var value=pair.Last().Trim();
   if(key.Length>0&&value.Length>0&&pair.Length<=2)dict[key]=value;
  }
  var result=new List<SpeechWord>();
  for(int i=0;i<source.Length;i++){
   string key="",replace=null;int end=i;
   for(int j=i;j<source.Length&&j<i+6;j++){
    if(j>i&&(source[j].A-source[j-1].B>300||Spelling(source[j-1].Text)!=source[j-1].Text))break;
    key+=(j==i?"":" ")+Spelling(source[j].Text).ToLowerInvariant();
    string value;if(dict.TryGetValue(key,out value)){end=j;replace=value;}
   }
   if(replace==null){result.Add(source[i]);continue;}
   string last=source[end].Text;var pieces=Regex.Split(replace,@"\s+");
   for(int n=0;n<pieces.Length;n++){
    bool match=pieces.Length==end-i+1;
    var w=source[match?i+n:i].Copy();w.Text=pieces[n];
    if(!match){int len=source[end].B-source[i].A;w.A+=len*n/pieces.Length;w.B=source[i].A+len*(n+1)/pieces.Length;}
    if(n==pieces.Length-1)w.Text+=last.Substring(Spelling(last).Length);
    result.Add(w);
   }
   i=end;
  }
  return result.ToArray();
 }
 static string SafeAss(string t){
  return t.Replace("\\","\\\u200B").Replace("{",@"\{").Replace("}",@"\}").Replace("\r","").Replace("\n",@"\N");
 }
 static string AssWords(CaptionCue c){
  if(c.Hot<0)return SafeAss(c.Text);
  var parts=c.Text.Split(' ').Select(SafeAss).ToArray();
  if(c.Hot<parts.Length)parts[c.Hot]=@"{\1c"+Tint(c.Style.HighlightInk)+"}"+parts[c.Hot]+@"{\1c"+Tint(c.Style.Ink)+"}";
  return String.Join(" ",parts);
 }
 public static int Entrance(CaptionCue c){return Math.Max(1,Math.Min(170,(c.Finish-c.Origin)/2));}
 static string MotionTags(CaptionCue c,int width){
  int x=width*c.Style.X/100,y=1080*c.Style.Y/100;
  string pos=@"\pos("+x+","+y+")";
  int d=Entrance(c),passed=c.A-c.Origin,remaining=d-passed;
  if(remaining<=0)return pos;
  if(c.Style.Motion==1)return pos+@"\alpha&H"+(255*remaining/d).ToString("X2")+@"&\t(0,"+remaining+@",\alpha&H00&)";
  if(c.Style.Motion==2){
   int scale=100-24*remaining/d;
   return pos+@"\fscx"+scale+@"\fscy"+scale+@"\t(0,"+remaining+@",\fscx100\fscy100)";
  }
  if(c.Style.Motion==3)return @"\move("+x+","+(y+45*remaining/d)+","+x+","+y+",0,"+remaining+")";
  return pos;
 }
 static string SrtTime(int ms){
  return (ms/3600000).ToString("00")+TimeSpan.FromMilliseconds(ms).ToString(@"\:mm\:ss\,fff");
 }
 public string Srt(IEnumerable<CaptionTrack> tracks){
  var clock=new EditClock(SkipTimes());
  var inserts=Extras.Where(a=>!a.Music).GroupBy(a=>clock.Display(a.At)).OrderBy(g=>g.Key).Select(g=>new[]{g.Key,g.Sum(a=>a.Length)}).ToArray();
  var lines=new List<CaptionCue>();
  foreach(var lane in VisibleCaptions(tracks,true)){
   int idx=0,shift=0;
   foreach(var c in lane){
    int a=clock.Display(c.A),b=clock.Display(c.B);
    while(idx<inserts.Length&&inserts[idx][0]<=a)shift+=inserts[idx++][1];
    while(a<b){
     int stop=idx<inserts.Length?Math.Min(b,inserts[idx][0]):b;
     if(stop>a)lines.Add(new CaptionCue{A=a+shift,B=stop+shift,Text=(c.Speaker==0?"":"Speaker "+c.Speaker+" — ")+c.Text});
     if(stop<b)shift+=inserts[idx++][1];a=stop;
    }
   }
  }
  var sb=new StringBuilder();int n=0;
  foreach(var c in lines.OrderBy(c=>c.A).ThenBy(c=>c.B)){
   sb.AppendLine((++n).ToString()).AppendLine(SrtTime(c.A)+" --> "+SrtTime(c.B)).AppendLine(c.Text.Trim()).AppendLine();
  }
  return sb.ToString();
 }
}
