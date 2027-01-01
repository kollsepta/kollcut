using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class Studio {
 WavePanel audioRows=new WavePanel();
 int audioHeight,rowStart;
 Placement rowClip;
 Asset peakSource;
 Dictionary<int,Peaks> clipPeaks=new Dictionary<int,Peaks>();
 volatile int audioGeneration;
 int TrackCount{get{return clipRows.Length;}}
 readonly Dictionary<Asset,Peaks> summaries=new Dictionary<Asset,Peaks>();
 void DrawEmbedded(Graphics g,Placement p,Rectangle r,Rectangle clip){
  int track=p.DockedStream;
  Peaks data;if(track<0||r.Width<6||!savedPeaks.GetOrCreateValue(p.Item).TryGetValue(track,out data))return;
  int amplitude=Math.Max(3,Math.Min(26,(r.Height-22)/2)),mid=r.Bottom-amplitude-2;
  using(var pen=new Pen(Color.FromArgb(150,p==picked?ink:Color.White))){
   for(int x=Math.Max(clip.Left,Math.Max(Gutter,r.Left));x<Math.Min(clip.Right,Math.Min(r.Right,Gutter+PlotWidth));x++){
    int t=TimeAt(x),a=p.MediaAt(p.Elapsed(t))/10;
    if(p.Conformed&&!compact&&p.Elapsed(t+1)==p.Elapsed(t))continue;
    int h=Math.Max(1,(int)(amplitude*data.Max(a,Math.Max(a+1,p.MediaAt(p.Elapsed(EndAt(x+1)),false)/10))));
    g.DrawLine(pen,x,mid-h,x,mid+h);
   }
  }
 }
 void SetupRows(){
  strip.Controls.Add(audioRows);audioRows.BackColor=panel;audioRows.Visible=false;
  SetupRowDrag();audioRows.Paint+=DrawRows;
  audioRows.MouseWheel+=delegate(object o,MouseEventArgs e){
   rowStart=Math.Max(0,Math.Min(TrackCount-sounds.Length,rowStart-Math.Sign(e.Delta)));Arrange();audioRows.Invalidate();
  };
  audioRows.MouseDown+=delegate(object o,MouseEventArgs e){
   if(GrabRow(audioRows,e))return;
   if(StartScrub(audioRows,e,false))return;
   int index=RowNumber(e.Y);
   if(busy||index>=TrackCount||sounds.Length==0)return;
   if(e.Button==MouseButtons.Left&&Bin(Before(sounds,index-rowStart)+sounds[index-rowStart].Size/2).Contains(e.Location)){
    DeleteClipAudio(clipRows[index].Lane,clipRows[index].Track);return;
   }
   var candidates=clipRows[index].Items;
   var owner=e.X<Gutter?candidates.FirstOrDefault(p=>p==picked)??candidates.FirstOrDefault(p=>p.Contains(CurrentTime()))??candidates.FirstOrDefault():
    candidates.Where(p=>Block(p).Left<=e.X&&Block(p).Right>e.X&&p.End>startMs&&p.At<startMs+spanMs).OrderBy(p=>p==picked?1:0).LastOrDefault();
   if(owner==null){
    if(e.Button==MouseButtons.Left&&e.X>=Gutter){Stop();MoveHead(resumeAt=Math.Min(ProjectEnd-1,TimeAt(e.X)));ShowStill(resumeAt);}
    return;
   }
   int i=clipRows[index].Track;
   int mid=Before(sounds,index-rowStart)+sounds[index-rowStart].Size/2;
   if(e.Button==MouseButtons.Right){EventMenu(audioRows,e.Location,owner.Item,owner,TimeAt(e.X),i);return;}
   if(e.Button!=MouseButtons.Left)return;
   if(GainRect(mid).Contains(e.Location)){ClipPanel(owner,i);return;}
   if(TrackAction(mid).Contains(e.Location)){ToggleOverlay(i,owner);return;}
   if(e.X<Gutter-162){fromRow=toRow=index;audioRows.Capture=true;return;}
   if(e.X>=Gutter&&!compact&&e.X>=Block(owner).Left&&e.X<Block(owner).Right){
    LaneDown(audioRows,new MouseEventArgs(MouseButtons.Left,1,e.X,Block(owner).Top+12,0),owner);
    if(sliding!=null){edge=0;audioSlide=true;fromRow=toRow=index;}
   }
   else if(e.X>=Gutter){Stop();MoveHead(resumeAt=Math.Min(ProjectEnd-1,TimeAt(e.X)));ShowStill(resumeAt);}
  };
  hints.SetToolTip(audioRows,"Clip audio · Drag a waveform to move its video. Drag a name up or down to reorder. Right-click to keep audio visible. Click Mute or Unmute for this clip only. Scroll for additional tracks.");
  FormClosed+=delegate{audioGeneration++;if(popup!=null)popup.Dispose();menuFont.Dispose();ClearPreview();};
 }
 void ToggleOverlay(int i,Placement owner=null){
  owner=owner??rowClip;
  Stop();Remember();
  var tracks=owner.Tracks.ToList();
  if(!tracks.Remove(i))tracks.Add(i);
  owner.Sound=tracks.Count==0?-1:tracks[0];owner.Extra=tracks.Skip(1).ToArray();
  strip.Invalidate();audioRows.Invalidate();
 }
 void RefreshRows(){
  if(marked!=picked)marked=null;
  if(cropTarget!=picked&&(engine==null||active!=main||cropTarget!=engine.BaseFrame))cropTarget=null;
  var next=engine!=null&&movie!=null&&picked!=null&&picked.Item.Media!=null?picked:null;
  bool changed=RebuildClipRows(next);
  if(next==rowClip&&!changed)return;
  rowClip=next;
  if(next!=null){
   visualScroll=Math.Max(0,Math.Max(next.LaneIndex-Math.Max(0,upper.Length-1),Math.Min(visualScroll,next.LaneIndex)));
   peakSource=next.Item;clipPeaks=savedPeaks.GetOrCreateValue(next.Item);
  }
  Arrange();
  if(next!=null){
   int first=Array.FindIndex(clipRows,r=>r.Items.Contains(next));
   int last=Array.FindLastIndex(clipRows,r=>r.Items.Contains(next));
   if(first>=0&&(first<rowStart||last>=rowStart+sounds.Length)){rowStart=first;Arrange();}
  }
  if(changed)LoadPeaks(null,++audioGeneration);
  audioRows.Invalidate();
 }
 static Process PipeReader(string args,string folder=null){
  return Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),"-nostdin -loglevel error "+args){
   WorkingDirectory=folder??"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
  });
 }
 async void LoadPeaks(Asset item,int id){
  // Decode the chosen waveform first, then the expanded rows. Keep one
  // cache per source, with separate track choices on each placement.
  var requests=placements.Where(p=>!p.VideoRemoved&&p.DockedStream>=0)
   .OrderByDescending(p=>p==picked).Select(p=>new{Asset=p.Item,Track=p.DockedStream})
   .Concat(clipRows.SelectMany(r=>r.Items.Select(p=>new{Asset=p.Item,Track=r.Track}))).Distinct().ToArray();
  foreach(var request in requests){
   if(id!=audioGeneration||IsDisposed)return;
   await ReadPeaks(request.Asset,id,request.Track);
  }
 }
 async Task ReadPeaks(Asset item,int id,int track){
   var cache=savedPeaks.GetOrCreateValue(item);
   Peaks existing;
   if(cache.TryGetValue(track,out existing)){
    if(track==0)summaries[item]=existing;

    return;
   }
   try{
    var peaks=await Task.Run(delegate{
     var data=new List<double>();
     using(var proc=PipeReader("-i \""+item.File+"\" -map 0:a:"+track+" -ac 1 -ar 4000 -f s16le pipe:1")){
      var buf=new byte[80];var stream=new BufferedStream(proc.StandardOutput.BaseStream,65536);
      while(Frame(stream,buf)){
       if(id!=audioGeneration){proc.Kill();return null;}
       int high=0;for(int k=0;k<80;k+=2)high=Math.Max(high,Math.Abs((int)BitConverter.ToInt16(buf,k)));
       data.Add(Math.Sqrt(high/32768.0));
      }
     }
     return new Peaks(data);
    });
    if(id!=audioGeneration||IsDisposed)return;if(peaks==null)return;cache[track]=peaks;if(track==0)summaries[item]=peaks;strip.Invalidate();audioRows.Invalidate();
   }catch(Exception){if(id==audioGeneration)status.Text="Clip waveform unavailable for T"+(track+1);}
 }
 void DrawRows(object sender,PaintEventArgs e){
  if(TrackCount==0||spanMs<=0)return;
  var g=e.Graphics;
  rowStart=Math.Max(0,Math.Min(rowStart,TrackCount-sounds.Length));
  for(int j=0;j<sounds.Length;j++){
   int y=Before(sounds,j),size=sounds[j].Size,mid=y+size/2;
   int k=rowStart+j;if(k>=TrackCount)break;
   var row=clipRows[k];int i=row.Track;
   var owner=row.Items.FirstOrDefault(q=>q==picked)??row.Items.FirstOrDefault(q=>q.Contains(CurrentTime()))??row.Clip;
   if(k==toRow||owner!=null&&owner==picked)using(var fill=new SolidBrush(Color.FromArgb(k==toRow?68:22,mint)))g.FillRectangle(fill,0,y,audioRows.Width,size);
   var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
   g.DrawLine(Pens.Black,0,y,audioRows.Width,y);
   string label="Audio "+(row.Lane+1)+(owner==null?"":" · T"+(i+1))+(j==0&&rowStart>0?" ↑":"")+(j==sounds.Length-1&&rowStart+sounds.Length<TrackCount?" ↓":"");
   TextRenderer.DrawText(g,label,Font,new Rectangle(12,y,Gutter-162,size),dim,flags);
   Trash(g,mid);if(owner==null)continue;
   bool enabled=owner.Tracks.Contains(i);
   GainButton(g,mid,owner.GainAt(i));var btn=TrackAction(mid);
   Surface.Box(g,btn,ink,5,enabled?Surface.Edge:Color.FromArgb(106,108,113));
   TextRenderer.DrawText(g,enabled?"Mute":"Unmute",Font,btn,enabled?mint:dim,flags|TextFormatFlags.HorizontalCenter);
   foreach(var piece in row.Items.OrderBy(q=>q==picked?1:0)){
   var p=piece==sliding&&pendingMove!=null?pendingMove:piece;
   if(ViewTime(p.End)<=startMs||ViewTime(p.At)>=startMs+spanMs)continue;
   var rect=Block(p);var tint=p.Tracks.Contains(i)?Surface.Colors.Wave:dim;
   Surface.Box(g,new Rectangle(rect.X,y+3,rect.Width,size-6),Color.FromArgb(30,tint),3,Surface.Edge);
   Peaks peaks;
   var data=savedPeaks.GetOrCreateValue(p.Item);
   if(!data.TryGetValue(i,out peaks)||peaks==null){TextRenderer.DrawText(g,"Loading…",Font,new Point(rect.X+4,y+7),dim);continue;}
   using(var pen=new Pen(tint)){
    for(int x=Math.Max(rect.X,e.ClipRectangle.Left);x<e.ClipRectangle.Right&&x<rect.Right&&x<audioRows.Width;x++){
     int t=TimeAt(x),end=EndAt(x+1);
     if(!compact&&p.Conformed&&p.Elapsed(t)==p.Elapsed(t+1))continue;
     int a=p.MediaAt(p.Elapsed(t))/10;
     double peak=peaks.Max(a,Math.Max(a+1,p.MediaAt(p.Elapsed(end),false)/10));
     int h=Math.Max(0,(int)Math.Round((size/2-5)*peak));
     g.DrawLine(pen,x,mid-h,x,mid+h);
    }
   }
   if(rect.Width>80)TextRenderer.DrawText(g,(p.PinAudio?"● ":"")+p.Item.Name+(p.VideoRemoved?"   · Audio only":""),Font,new Rectangle(rect.X+5,y+3,rect.Width-10,17),Color.White,flags);
   }
  }
 }
}
