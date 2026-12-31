using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;

public partial class Engine {
 // Immutable intervals in original source milliseconds, independent of review edits.
 public List<int[]> Deleted=new List<int[]>();
 public int Boundary(int ms){
  ms=Math.Max(0,Math.Min(duration,ms));
  if(Video==null||ms==duration)return ms;
  double fps=Video.Fps;
  return Math.Min(duration,(int)Math.Round(Math.Round(ms*fps/1000)/fps*1000));
 }
 public List<int[]> WithDeletion(int start,int end){
  return Union(Deleted.Select(x=>new[]{x[0],x[1]}).Concat(new[]{new[]{Boundary(start),Boundary(end)}}));
 }
 public List<int[]> Combined(List<int[]> automatic){
  if(Deleted.Count==0)return automatic;
  return Union(automatic.Concat(Deleted.Select(r=>new[]{r[0],r[1]})));
 }
 // Compact only the decoder's temporary PCM. All editing and playback references
 // continue to point to the untouched source file.
 void KeepAudio(string path,int bytesPerMs){
  if(Deleted.Count==0)return;
  using(var f=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
   long read=0,write=0,length=f.Length;
   byte[] buffer=new byte[262144];
   foreach(var gap in Deleted.Concat(new[]{new[]{int.MaxValue,int.MaxValue}})){
    long end=Math.Min(length,(long)gap[0]*bytesPerMs);
    if(write==read)write=end;
    else while(read<end){
     if(Job!=null)Job.Check();
     f.Position=read;int n=f.Read(buffer,0,(int)Math.Min(end-read,buffer.Length));
     if(n==0)throw new EndOfStreamException();
     f.Position=write;f.Write(buffer,0,n);write+=n;read+=n;
    }
    read=Math.Min(length,(long)gap[1]*bytesPerMs);
   }
   f.SetLength(write);
  }
 }
 SpeechWord[] SourceWords(SpeechWord[] words){
  if(Deleted.Count==0)return words;
  var clock=new EditClock(Deleted);
  return words.Select(w=>new SpeechWord{Text=w.Text,A=clock.Source(w.A),B=clock.Source(w.B,false)}).Where(w=>w.B>w.A).ToArray();
 }
 void RestoreCoordinates(int track){
  if(Deleted.Count==0)return;
  var clock=new EditClock(Deleted);
  foreach(var c in cuts){c.A=clock.Source(c.A);c.B=clock.Source(c.B,false);}
  if(Timings.ContainsKey(track))Timings[track]=SourceWords(Timings[track]);
  duration=LengthMs;
  var full=Enumerable.Repeat(-120.0,(duration+9)/10).ToList();
  for(int i=0;i<levels.Count;i++){
   int src=clock.Source(i*10)/10;
   if(src<full.Count)full[src]=levels[i];
  }
  levels=full;
 }
 public void SplitAcrossDeletions(){
  if(Deleted.Count==0)return;
  var result=new List<Cut>();
  foreach(var c in cuts){
   int a=c.A;
   foreach(var span in Deleted){
    if(span[0]>=c.B)break;
    if(span[1]<=a)continue;
    if(a<span[0])result.Add(c.Fragment(a,span[0]));
    a=Math.Max(a,span[1]);
   }
   if(a<c.B)result.Add(a==c.A?c:c.Fragment(a,c.B));
  }
  cuts=result;
 }
}
partial class Studio {
 EditClock sourceClock=new EditClock(new List<int[]>());
 List<int[]> Omitted(Placement[] parts,int duration){
  if(parts.Length==0)throw new InvalidOperationException("Place a clip on the timeline before analyzing it.");
  var gaps=new List<int[]>();int end=0;
  foreach(var p in parts){
   if(p.Offset<end)throw new InvalidOperationException("Analyze needs the retained pieces in source order without repeated footage. Your edit is unchanged.");
   if(p.Offset>end)gaps.Add(new[]{end,p.Offset});
   end=p.Offset+p.Length;
  }
  if(end<duration)gaps.Add(new[]{end,duration});
  return gaps;
 }
 void DeleteMainPiece(){
  if(selection==null||busy||compact)return;
  int a=engine.Boundary(selection.A),b=engine.Boundary(selection.B);
  if(sourceClock.Display(b)<=sourceClock.Display(a)){status.Text="Select at least one frame.";return;}
  var next=engine.WithDeletion(a,b);
  Stop();Remember();ClearMainSelection();engine.Deleted=next;
  int end=0;
  foreach(var r in next)if(r[0]<=a&&r[1]>=b){a=r[0];end=r[1];break;}
  splits.RemoveWhere(t=>t>=a&&t<=end);
  UpdateSummary();UpdateTools();
  int seek=end<engine.duration?end:Math.Max(0,a-(movie==null?1:(int)Math.Ceiling(1000/movie.Fps)));
  MoveHead(resumeAt=seek);ShowStill(seek);
  status.Text="Deleted and closed the gap. Ctrl+Z to undo.";
 }
}
