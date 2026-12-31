using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
public partial class Placement {
 public bool DuckMusic;
 public int[] Gain=new int[0];
 public int GainAt(int i){return i>=0&&i<Gain.Length?Gain[i]:0;}
 public void SetGain(int i,int db){var a=(int[])Gain.Clone();if(i>=a.Length)Array.Resize(ref a,i+1);a[i]=db;Gain=a;}
}
public partial class Engine {
 public int VoiceGain;
 public int[] MusicGains=new int[0];public bool[] MusicMuted=new bool[0];
 public int RowGain(int i){return i>=0&&i<MusicGains.Length?MusicGains[i]:0;}
 public bool RowMuted(int i){return i>=0&&i<MusicMuted.Length&&MusicMuted[i];}
 public void RowMix(int i,int db,bool mute){
  Array.Resize(ref MusicGains,Math.Max(MusicGains.Length,i+1));Array.Resize(ref MusicMuted,Math.Max(MusicMuted.Length,i+1));
  MusicGains[i]=db;MusicMuted[i]=mute;
 }
 public int GainAt(int i){return BaseFrame==null?VoiceGain:BaseFrame.GainAt(i);}
 public List<int[]> MusicMask(bool lower=false){
  var mute=new List<int[]>();if(!Layers.Any(p=>lower?p.LowerMusic:p.DuckMusic)&&!Extras.Any(x=>lower?x.LowerMusic:x.DuckMusic))return mute;
  var map=new EditClock(SkipTimes());var adds=Extras.Where(c=>!c.Music).OrderBy(c=>c.At).ToList();
  int shift=0;
  foreach(var x in adds){int a=map.Display(x.At)+shift;if(lower?x.LowerMusic:x.DuckMusic)mute.Add(new[]{a,a+x.Length});shift+=x.Length;}
  foreach(var p in Layers.Where(p=>lower?p.LowerMusic:p.DuckMusic)){
   int a=map.Display(p.At),b=map.Display(p.End);shift=0;
   foreach(var x in adds){
    int at=map.Display(x.At);if(at>=b)break;
    if(at>a){mute.Add(new[]{a+shift,at+shift});a=at;}
    shift+=x.Length;
   }
   if(b>a)mute.Add(new[]{a+shift,b+shift});
  }
  return Union(mute);
 }
}
partial class Studio {
 Rectangle GainRect(int mid){return new Rectangle(Gutter-149,mid-11,56,22);}
 void GainButton(Graphics g,int y,int db){
  var r=GainRect(y);Surface.Box(g,r,ink,4,Surface.Edge);
  TextRenderer.DrawText(g,db+" dB",Font,r,db==0?dim:mint,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
 }
 Dictionary<string,Peaks> songPeaks=new Dictionary<string,Peaks>();
 async void FetchSong(string file){
  songPeaks[file]=null;
  try{
   var data=await Task.Run(delegate{
    var levels=new List<double>();
    using(var p=PipeReader("-i \""+file+"\" -map 0:a:0 -ac 1 -ar 4000 -f s16le pipe:1")){
     var stream=new BufferedStream(p.StandardOutput.BaseStream,65536);var bytes=new byte[80];
     while(Frame(stream,bytes)){
      int peak=0;for(int j=0;j<80;j+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(bytes,j)));
      levels.Add(Math.Sqrt(peak/32768.0));
     }
    }
    return new Peaks(levels);
   });
   if(!IsDisposed){songPeaks[file]=data;songs.Invalidate();}
  }catch(Exception){if(!IsDisposed)status.Text="Music waveform unavailable.";}
 }
 void DrawSong(Graphics g,Addition x,Rectangle r,List<int[]> quiet){
  Peaks data;if(!songPeaks.TryGetValue(x.File,out data)){FetchSong(x.File);return;}
  if(data==null)return;
  int mid=r.Top+r.Height/2;using(var pen=new Pen(Color.FromArgb(95,190,154,255))){
   for(int j=Math.Max((int)g.ClipBounds.Left,Math.Max(Gutter,r.Left));j<Math.Min((int)g.ClipBounds.Right,Math.Min(songs.Width,r.Right));j++){
    int start=SongTime(x,TimeAt(j)),end=SongTime(x,EndAt(j+1));
     if(start==end&&Continuous(x)&&!compact&&clockMap.Display(TimeAt(j)+1)==clockMap.Display(TimeAt(j)))continue;
     int t=start-x.At+x.Offset;
    int h=(int)((r.Height/2-1)*Math.Max(0,data.Max(Math.Max(0,t/10),Math.Max(t/10+1,(end-x.At+x.Offset)/10))));
    g.DrawLine(pen,j,mid-h,j,mid+h);
   }
  }
  using(var brush=new SolidBrush(Color.FromArgb(145,46,122,200)))
  foreach(var a in quiet){
   int l=Math.Max(r.Left,(int)Pixel(MusicSource(a[0],true))),b=Math.Min(r.Right,(int)Pixel(MusicSource(a[1],true)));
   if(b>l)g.FillRectangle(brush,l,r.Top,b-l,r.Height);
  }
 }
}
