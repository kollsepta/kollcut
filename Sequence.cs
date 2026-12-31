using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

public class Addition { // Inserts can retain their editable timeline.
 public string Name;
 public Studio.Session Bundle;
 public string File;
 public int MusicRow;
 public bool? Continuous;
 [System.Web.Script.Serialization.ScriptIgnore] public List<int[]> Omit;
 [System.Web.Script.Serialization.ScriptIgnore] public int InputLength;
 public int At,Offset,Length,Duration,Db;
 public bool Music,Muted,Silent,DuckMusic,LowerMusic;
 internal int FxAt,FxLength;
 internal List<int[]> Soft;
 [System.Web.Script.Serialization.ScriptIgnore] public List<int[]> Silence;
 public Addition Copy(){return (Addition)MemberwiseClone();}
}
public partial class Engine {
 public bool ConformMusic=true;
 public List<Addition> Extras=new List<Addition>();
 public int ExtraTime{get{return Extras.Where(x=>!x.Music).Sum(x=>x.Length);}}
 public static int MediaLength(string path){return ProbeTime(path);}
 public static string ExtraInputs(IEnumerable<Addition> items){
  return String.Concat(items.Select(x=>" -ss "+x.Offset+"ms -t "+(x.InputLength>0?x.InputLength:x.Length)+"ms -i "+Q(x.File)));
 }
 // All splice positions are relative to the retained footage. Music runs
 // on the final clock, after the inserts and shared skips.
 // Unconformed audio skips samples in a single filter. Opening the file once
 // per Main cut would exceed Windows command-line limits on longer edits.
 IEnumerable<Addition> MusicPieces(int start){
  MusicTiming map=null;
  foreach(var song in Extras.Where(q=>q.Music&&!q.Muted&&!RowMuted(q.MusicRow))){
   if(song.Continuous??ConformMusic){yield return song;continue;}
   if(map==null)map=new MusicTiming(SkipTimes(),Extras);
   int a=Math.Max(song.At,map.Cuts.Source(start)),end=song.At+song.Length;
   if(a>=end)continue;
   var c=song.Copy();c.At=map.Cuts.Display(a);c.Length=map.Cuts.Display(end)-c.At;
   if(c.Length<=0)continue;
   c.InputLength=end-a;c.Offset+=a-song.At;
   c.Omit=map.Gaps.Where(g=>g[0]<end&&g[1]>a).Select(g=>new[]{Math.Max(a,g[0])-a,Math.Min(end,g[1])-a}).ToList();
   yield return c;
  }
 }
 public List<Addition> Sequence(int from,out int elapsed,int resume=0){
  var result=new List<Addition>();elapsed=0;
  if(Extras.Count==0)return result;
  var map=new EditClock(SkipTimes());
  elapsed=map.Display(from);
  foreach(var x in Extras.Where(q=>!q.Music).OrderBy(q=>q.At)){
   int pos=map.Display(x.At)-map.Display(from);
   if(pos<0){elapsed+=x.Length;continue;}
   var c=x.Copy();c.At=pos;
   if(pos==0&&resume>0){
    int skip=Math.Min(resume,c.Length);c.Offset+=skip;c.Length-=skip;elapsed+=skip;resume-=skip;
   }
   if(c.Length>0)result.Add(c);
  }
  var quiet=MusicMask();var lower=MusicMask(true);
  foreach(var x in MusicPieces(elapsed)){
   var c=x.Copy();c.Db+=RowGain(x.MusicRow);int skip=Math.Max(0,elapsed-x.At);
   if(skip>=x.Length)continue;
   c.FxAt=skip;c.FxLength=c.Length;c.Offset+=skip;c.Length-=skip;c.At=Math.Max(0,x.At-elapsed);
   int begin=elapsed+c.At;
   c.Soft=lower.Where(r=>r[1]>begin&&r[0]<begin+c.Length).Select(r=>new[]{Math.Max(0,r[0]-begin),Math.Min(c.Length,r[1]-begin)}).ToList();
   c.Silence=quiet.Where(r=>r[1]>begin&&r[0]<begin+c.Length).Select(r=>new[]{Math.Max(0,r[0]-begin),Math.Min(c.Length,r[1]-begin)}).ToList();result.Add(c);
  }
  return result;
 }
 public string Assemble(List<Addition> items,int first,bool picture,string src,string dst,string id,bool stem=false){
  var clips=items.Where(x=>!x.Music).ToList();
  string a=picture?"":"a",rate=Video.Fps.ToString("R",CultureInfo.InvariantCulture);
  string norm=picture?"fps="+rate+",scale="+Video.CanvasW+":"+Video.CanvasH+":force_original_aspect_ratio=decrease,pad="+Video.CanvasW+":"+Video.CanvasH+":(ow-iw)/2:(oh-ih)/2,setsar=1,format=yuv420p,settb=AVTB":"aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo";
  var lines=new List<string>();
  string current=src;
  if(clips.Count>0){
   var parts=new List<string>();var labels=new StringBuilder();int last=0;
   for(int i=0;i<=clips.Count;i++){
    string label="["+id+"p"+i+"]";labels.Append(label);
    string cut=a+"trim=start="+Sec(last)+(i==clips.Count?"":":end="+Sec(clips[i].At));
    lines.Add(label+cut+","+a+"setpts=PTS-STARTPTS["+id+"s"+i+"]");
    parts.Add("["+id+"s"+i+"]");
    if(i==clips.Count)break;
    var c=clips[i];last=c.At;
    string input="["+(first+i)+(picture?":v:0]":":a:0]");
    string filter=picture?input+norm+",tpad=stop_mode=clone:stop_duration="+Sec(c.Length):
      stem||c.Muted||c.Silent?"anullsrc=r=48000:cl=stereo":input+norm+",volume="+c.Db+"dB,apad";
    string tag="["+id+"c"+i+"]";
    lines.Add(filter+","+a+"trim=duration="+Sec(c.Length)+","+a+"setpts=PTS-STARTPTS"+tag);
    parts.Add(tag);
   }
   lines.Insert(0,current+norm+","+a+"split="+(clips.Count+1)+labels);
   current="["+id+"joined]";
   lines.Add(String.Concat(parts)+"concat=n="+parts.Count+(picture?":v=1:a=0":":v=0:a=1")+current);
  }
  if(!picture&&!stem&&items.Count>clips.Count){
   var keyed=items.Skip(clips.Count).Where(x=>AudioCurve.Get(SongFx,x.MusicRow)!=null&&SongFx[x.MusicRow].AutoDuck).ToArray();
   if(keyed.Length>0){
    lines.Add(current+"asplit="+(1+keyed.Length)+"["+id+"dry]"+String.Concat(keyed.Select((x,k)=>"["+id+"key"+k+"]")));
    current="["+id+"dry]";
   }
   var labels=new List<string>{current};
   for(int i=clips.Count;i<items.Count;i++){
    var c=items[i];string tag="["+id+"song"+i+"]";
    int key=Array.IndexOf(keyed,c);string output=key<0?tag:"["+id+"bed"+i+"]";
    string jump=c.Omit==null||c.Omit.Count==0?"":",asetnsamples=n=48:p=0,aselect=\'not("+Mask(c.Omit)+")\',asetpts=N/SR/TB";
    lines.Add("["+(first+i)+":a:0]"+norm+jump+",asetpts=PTS-STARTPTS,volume="+c.Db+"dB"+AudioCurve.Filter(AudioCurve.Get(SongFx,c.MusicRow),c.FxAt,c.FxLength)+LowerFilter(c.Soft)+(c.Silence==null||c.Silence.Count==0?"":",asetnsamples=n=48:p=0,volume=0:enable='"+Mask(c.Silence)+"'")+",adelay="+c.At+":all=1"+output);
    if(key>=0)lines.Add(output+"["+id+"key"+key+"]sidechaincompress=threshold=0.035:ratio=6:attack=18:release=350"+tag);
    labels.Add(tag);
   }
   lines.Add(String.Concat(labels)+"amix=inputs="+labels.Count+":duration=first:normalize=0,alimiter=limit=0.98:level=0:latency=1"+dst);
  }else lines.Add(current+(picture?"setpts=round(N/"+rate+"/TB)":"anull")+dst);
  return String.Join(";",lines);
 }
}
