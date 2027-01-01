using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;

public class CaptionStyle {
 public string Face="Segoe UI";
 public int Size=76,Outline=5,Ink=-1,Edge=Color.Black.ToArgb(),X=50,Y=83;
 public bool Bold=true,Italic,Highlight;
 public int HighlightInk=Color.FromArgb(111,227,193).ToArgb(),Motion;
 public CaptionStyle Copy(){return (CaptionStyle)MemberwiseClone();}
}
public class CaptionCue {
 public string Link;
 public int? PositionX,PositionY;
 public CaptionStyle Positioned(CaptionStyle original){
  if(!PositionX.HasValue||!PositionY.HasValue)return original;
  var result=original.Copy();result.X=Math.Max(0,Math.Min(100,PositionX.Value));result.Y=Math.Max(0,Math.Min(100,PositionY.Value));return result;
 }
 public int A,B,Speaker;
 internal int Hot=-1,Origin,Finish;
 public string Text;
 public CaptionStyle Style;
 public SpeechWord[] Parts;
 public SpeechWord[] EstimatedParts(){
  var terms=Text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  if(Text.Contains("\n")||terms.Length<2||B-A<terms.Length)return null;
  int units=terms.Sum(t=>t.Length+1),position=0;
  return terms.Select(t=>{
   int start=A+(int)((B-A)*(long)position/units);position+=t.Length+1;
   return new SpeechWord{A=start,B=A+(int)((B-A)*(long)position/units),Text=t,Speaker=Speaker};
  }).ToArray();
 }
 public override string ToString(){return TimeSpan.FromMilliseconds(A).ToString(@"hh\:mm\:ss\.fff")+"     "+(Speaker>0?"S"+Speaker+"   ":"")+Text;}
}
public class CaptionTrack {
 public string Lang="en";
 public bool Additional,Stack,Linked;
 public int Track,Group=3;
 public bool Enabled=true,Reveal,Identify;
 public int Expected;
 public Dictionary<string,CaptionStyle> Voices=new Dictionary<string,CaptionStyle>();
 public CaptionStyle SpeakerStyle(int id){
  if(id<=0)return Style;
  string key=id.ToString();
  if(!Voices.ContainsKey(key)){
   var copy=Style.Copy();
   if(id>1)copy.Ink=new[]{-1,-1,0x70e2ff,0xffdb72,0xff93ad,0xbda6ff,0x86edbb}[Math.Min(id,6)]|unchecked((int)0xff000000);
   Voices[key]=copy;
  }
  return Voices[key];
 }
 public CaptionStyle Style=new CaptionStyle();
 public List<CaptionCue> Cues=new List<CaptionCue>();
}
public partial class Engine {
 public List<CaptionTrack> Captions=new List<CaptionTrack>();
 static bool BreakBefore(SpeechWord a,SpeechWord b){
  return a.Speaker!=b.Speaker||b.A-a.B>=330||Regex.IsMatch(a.Text,@"[.,!?;:…]$")||Regex.IsMatch(Norm(b.Text),"^(but|however|although|and|yet|unless|so|or|whereas|except|instead|though)$");
 }
 public static List<CaptionCue> GroupWords(SpeechWord[] words,int size,int limit){
  words=words.Where(w=>w!=null&&!String.IsNullOrWhiteSpace(w.Text)&&w.A<limit).OrderBy(w=>w.A).Select(w=>w.Copy()).ToArray();
  for(int n=0;n<words.Length;n++){
   var w=words[n];w.A=Math.Max(0,w.A);
   if(n>0&&w.A<=words[n-1].A)w.A=words[n-1].A+1;
   if(n>0)words[n-1].B=Math.Min(w.A,words[n-1].B);
   w.B=Math.Max(w.A+1,Math.Min(limit,w.B));
  }
  var result=new List<CaptionCue>();
  for(int i=0;i<words.Length;){
   int j=i+1;
   while(j<words.Length&&j-i<size&&!BreakBefore(words[j-1],words[j]))j++;
   if(j<words.Length&&j-i>1&&!BreakBefore(words[j-1],words[j])){
    // Leave room for a trailing clause instead of stranding its last word.
    if(j==i+size&&(j+1==words.Length||BreakBefore(words[j],words[j+1]))){
     if(Regex.IsMatch(Norm(words[i].Text),"^(but|and|so|yet|or)$"))j=i+1;
     else j--;
    }
    while(j>i+1&&Regex.IsMatch(Norm(words[j-1].Text),"^(the|a|an|in|of|to|for|on|my|your|its|at|with|from)$"))j--;
   }
   if(j<words.Length&&j-i>=2&&!BreakBefore(words[j-1],words[j])&&Regex.IsMatch(Norm(words[j-1].Text),"^(will|would|could|should|can|did|does|has|have|very|not)$"))j--;
   if(j-i>=3&&j<words.Length&&Norm(words[j].Text)=="because"&&words[j].A-words[j-1].B<400&&!BreakBefore(words[j-1],words[j]))j--;
   int end=words[j-1].B+120;
   if(j<words.Length)end=words[j].A-words[j-1].B<400?words[j].A:Math.Min(end,words[j].A);
   var parts=new SpeechWord[j-i];Array.Copy(words,i,parts,0,j-i);
   if(words[i].A<limit)result.Add(new CaptionCue{Speaker=words[i].Speaker,A=words[i].A,B=Math.Min(limit,end),Text=String.Join(" ",parts.Select(w=>w.Text)),Parts=parts});
   i=j;
  }
  return result;
 }
 // Build source-time runs once per edit. Cuts and local mutes also mask words inside a phrase.
 public IEnumerable<CaptionCue[]> VisibleCaptions(IEnumerable<CaptionTrack> tracks=null,bool plain=false){
  if(Video==null||tracks==null&&Captions.Count==0)return Enumerable.Empty<CaptionCue[]>();
  return CaptionRuns(Video,tracks??Captions,SkipTimes(),cuts,Muted,plain);
 }
 internal static IEnumerable<CaptionCue[]> CaptionRuns(Movie Video,IEnumerable<CaptionTrack> tracks,List<int[]> dropped,IEnumerable<Cut> cuts,ICollection<int> Muted,bool plain){
  foreach(var t in tracks){
   if(!t.Enabled||t.Track<0||t.Track>=Video.Roles.Length||Video.Roles[t.Track]==Role.Exclude||Muted.Contains(t.Track))continue;
   var gaps=Union(dropped.Select(g=>new[]{g[0],g[1]}).Concat(cuts.Where(c=>c.Use&&c.Mute&&c.Track==t.Track).Select(c=>new[]{c.A,c.B})));
   int k=0;
   var runs=new List<CaptionCue>();
   foreach(var c in t.Cues.OrderBy(c=>c.A)){
    var parts=c.Parts??((c.Style??t.SpeakerStyle(c.Speaker)).Highlight||t.Reveal?c.EstimatedParts():null);
    int a=Math.Max(0,c.A),end=Math.Min(Video.Duration,c.B);
    while(a<end){
     while(k<gaps.Count&&gaps[k][1]<=a)k++;
     if(k<gaps.Count&&gaps[k][0]<=a){a=gaps[k][1];continue;}
     int b=k<gaps.Count?Math.Min(end,gaps[k][0]):end;
     var style=c.Positioned(c.Style??t.SpeakerStyle(c.Speaker));
     if(parts==null){
      if(!String.IsNullOrWhiteSpace(c.Text))runs.Add(new CaptionCue{A=a,B=b,Text=c.Text,Style=style,Speaker=c.Speaker,Origin=a,Finish=b});
     }else{
      var words=parts.Where(w=>(w.A+w.B)/2>=a&&(w.A+w.B)/2<b).ToArray();
      bool each=!plain&&(t.Reveal||style.Highlight);
      for(int n=each?1:words.Length;n<=words.Length&&n>0;n++){
       int left=Math.Max(a,words[each?n-1:0].A),right=n==words.Length?b:words[n].A;
       if(right>left)runs.Add(new CaptionCue{A=left,B=right,Text=String.Join(" ",words.Take(!plain&&t.Reveal?n:words.Length).Select(w=>w.Text)),Style=style,Speaker=c.Speaker,Hot=each&&style.Highlight?n-1:-1,Origin=Math.Max(a,words[0].A),Finish=b});
      }
     }
     a=b;
    }
   }
   if(runs.Count>0)yield return runs.ToArray();
  }
 }
 static string Tint(int rgb){var c=Color.FromArgb(rgb);return "&H"+c.B.ToString("X2")+c.G.ToString("X2")+c.R.ToString("X2")+"&";}
 static string Stamp(int ms){return TimeSpan.FromMilliseconds((ms+9)/10*10).ToString(@"h\:mm\:ss\.ff");}
 internal bool BundleCaptions;
 bool WriteSubtitles(){
  return WriteCaptionFile("captions.ass",VisibleCaptions().ToList(),Video.CanvasW,Video.CanvasH);
 }
 internal string SceneDirectory{get{return dir;}}
 // Reviews are immutable. Reuse source-time scripts across seeks and placement changes.
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<SourceReview,Dictionary<string,string>> clipScripts=
  new System.Runtime.CompilerServices.ConditionalWeakTable<SourceReview,Dictionary<string,string>>();
 internal string ClipSubtitleFilter(Placement p,int sourceMs){
  var review=p.Review;
  if(BundleCaptions||review==null||review.SavedCaptions==null||review.SavedCaptions.Length==0||p.VideoRemoved)return "";
  var scripts=clipScripts.GetOrCreateValue(review);
  string key=String.Join("-",p.Tracks.Where(p.HasStream));
  string file;
  lock(scripts){
   if(!scripts.TryGetValue(key,out file)){
    file="clip-"+Guid.NewGuid().ToString("N")+".ass";
    if(!WriteCaptionFile(file,p.ClipCaptions().ToList(),p.Item.Width,p.Item.Height))file="";
    scripts.Add(key,file);
   }
  }
  if(file.Length==0)return "";
  // Inputs are seeked independently. Restore source PTS for ASS only, then
  // let the normal cut, speed, crop, transform and Conform filters run.
  return "settb=AVTB,setpts=PTS-STARTPTS+"+sourceMs+"*1000,ass=filename="+file+",setpts=PTS-STARTPTS,";
 }
 bool WriteCaptionFile(string file,List<CaptionCue[]> runs,int w,int h){
  if(runs.Count==0)return false;
  int width=(int)Math.Round(w*1080.0/h);
  using(var f=new StreamWriter(Path.Combine(dir,file),false,new UTF8Encoding(true))){
   f.WriteLine(@"[Script Info]
ScriptType: v4.00+
WrapStyle: 2
ScaledBorderAndShadow: yes
PlayResY: 1080
PlayResX: "+width+@"
[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Default,Segoe UI,76,&H00FFFFFF,&H00FFFFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,0,0,5,0,0,0,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");
   foreach(var lane in runs)foreach(var c in lane){
    var s=c.Style;
    string tag=@"{\an5"+MotionTags(c,width)+@"\fn"+Regex.Replace(s.Face,@"[{}\\\r\n]","")+@"\fs"+s.Size+@"\b"+(s.Bold?1:0)+@"\i"+(s.Italic?1:0)+@"\bord"+s.Outline+@"\1c"+Tint(s.Ink)+@"\3c"+Tint(s.Edge)+"}";
    f.WriteLine("Dialogue: 0,"+Stamp(c.A)+","+Stamp(c.B)+",Default,,0,0,0,,"+tag+AssWords(c));
   }
  }
  return true;
 }
}
