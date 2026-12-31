using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

class WavePanel:Panel {
 public WavePanel(){DoubleBuffered=true;ResizeRedraw=true;SetStyle(ControlStyles.Selectable,true);TabStop=true;}
}
partial class Studio {
 Cut selection;
 bool syncing,dragging;
 int startMs,spanMs,anchor;
 Rail scroll=new Rail(false);
 Button zoomIn,zoomOut,fit,cutButton,undo;
 Label range,zoom;
 
 static string Clock(int ms){return TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss\.fff");}
 // Peak blocks retain exact maxima while bounding the work per pixel at wide zooms.
 class Peaks {
  readonly List<double> samples;
  readonly List<double[]> blocks=new List<double[]>();
  public Peaks(List<double> data){
   samples=data;int n=data.Count;
   while(n>=16){
    var next=new double[n/16];
    for(int i=0;i<next.Length;i++){
     double high=-100;
     for(int k=16*i;k<16*i+16;k++)high=Math.Max(high,blocks.Count==0?data[k]:blocks[blocks.Count-1][k]);
     next[i]=high;
    }
    blocks.Add(next);n=next.Length;
   }
  }
  public double Max(int a,int b){
   b=Math.Min(b,samples.Count);double high=-100;int level=-1;
   while(a<b){
    while(a<b&&(a%16!=0||b-a<16))high=Math.Max(high,level<0?samples[a++]:blocks[level][a++]);
    while(a<b&&b%16!=0)high=Math.Max(high,level<0?samples[--b]:blocks[level][--b]);
    if(a==b)break;
    a/=16;b/=16;level++;
   }
   return high;
  }
 }
 Dictionary<List<double>,Peaks> peakCache=new Dictionary<List<double>,Peaks>();
 Bitmap backdrop;
 int cachedStart,cachedSpan,cachedRows,cachedFirst,cachedTrack;
 bool dirty=true;
 void DropBackdrop(){if(backdrop!=null)backdrop.Dispose();backdrop=null;dirty=true;}
 void InvalidateEdits(){dirty=true;wave.Invalidate();}
 void MoveHead(int ms){
  playhead=ms;PositionHead();
  if(engine!=null)foreach(var row in new[]{wave,audioRows,songs})if(row.Visible)row.Invalidate(new Rectangle(10,0,102,row.Height));
 }
 void SetupTimeline(){
  wave.Disposed+=delegate{DropBackdrop();};
  zoom=Caption("1×",605,148,175,10,dim);
  zoomOut=Btn("−",794,137,52,delegate{ZoomBy(2,-1);});
  zoomIn=Btn("+",852,137,52,delegate{ZoomBy(.5,-1);});
  fit=Btn("Fit",910,137,82,delegate{SetView(0,ViewLength);});
  wave.BackColor=panel;Put(wave,448,185,544,153);wave.Paint+=PaintWave;wave.Cursor=Cursors.Cross;
  Put(laneScroll,975,185,17,133);laneScroll.Visible=false;laneScroll.ValueChanged+=delegate{if(engine!=null&&lower.Length>0)Arrange();wave.Invalidate();};
  Put(scroll,448,338,544,17);
  scroll.ValueChanged+=delegate{startMs=scroll.Value;PositionHead();wave.Invalidate();strip.Invalidate();audioRows.Invalidate();};
  range=Caption("No selection",448,369,293,9,mint);
  cutButton=Btn("Cut selection",742,360,137,delegate{LiveChange(AddCut);});
  undo=Btn("Undo cut",885,360,107,delegate{UndoCut();});
  SetupScrub();wave.MouseDown+=WaveDown;
  wave.MouseMove+=delegate(object s,MouseEventArgs e){if(dragging&&e.Button==MouseButtons.Left)DragRange(e.X);};
  wave.MouseUp+=delegate(object s,MouseEventArgs e){
   bool wasDrag=dragging;if(wasDrag)DragRange(e.X);dragging=false;wave.Capture=false;
   if(!wasDrag||selection==null||busy||engine==null)return;
   bool rangeDrag=Math.Abs(e.X-anchor)>=2;
   if(seekPlaying&&live!=null&&!prefs.SeekSelection){wave.Invalidate();return;}
   if(rangeDrag)resumeAt=selection.A;
   else if(seekPlaying)resumeAt=Math.Min(ProjectEnd-1,TimeAt(anchor));
   MoveHead(resumeAt);strip.Invalidate();
   if(seekPlaying)PlayFrom(lastMode=="edited"?"edited":"original",resumeAt,lastMode=="edited"?ProjectEnd:engine.duration);
   else ShowStill(resumeAt);
   wave.Invalidate();
  };
  wave.MouseCaptureChanged+=delegate{if(!wave.Capture)dragging=false;};
  wave.MouseWheel+=delegate(object s,MouseEventArgs e){if(!busy&&engine!=null&&!dragging)ZoomBy(e.Delta>0?.5:2,e.X);};
 }
 void ClearTimeline(){
  copied=new Placement[0];
  sourceClock=new EditClock(new List<int[]>());SingleSelection();soundBudget=-1;splits.Clear();mainSizes.Clear();visualSizes.Clear();DropBackdrop();peakCache.Clear();audioGeneration++;peakSource=null;clipPeaks=new Dictionary<int,Peaks>();summaries.Clear();rowClip=null;ResetClipRows();
  resumeAt=0;lastMode="original";dragging=false;selection=null;audioLanes=1;startMs=spanMs=0;
  scroll.Value=0;zoom.Text="1×";range.Text="No selection";
 }
 void UpdateTools(){
  MovieControls();if(compact)muteButton.Enabled=false;
  laneScroll.Visible=HasScroll;
  if(HasScroll){laneScroll.Maximum=included.Count-1;laneScroll.LargeChange=Rows;laneScroll.SmallChange=1;laneScroll.Value=Math.Min(laneScroll.Value,included.Count-Rows);}else laneScroll.Value=0;
  if(wave.Width!=ClientSize.Width-24-(HasScroll?18:0))Arrange();
  bool ok=!busy&&engine!=null;
  zoomIn.Enabled=ok&&spanMs>250;zoomOut.Enabled=fit.Enabled=scroll.Enabled=ok&&spanMs<ViewLength;
  scroll.Visible=scroll.Enabled;
  clip.Enabled=ok&&selection!=null;
  cutButton.Enabled=!compact&&clip.Enabled&&(selection.Label=="Range"||!engine.cuts.Any(c=>c.Use&&!c.Mute&&c.A<=selection.A&&c.B>=selection.B));
  HistoryButtons();
 }
 void SetView(int start,int span){
  if(span==ViewLength)RevealLane();
  spanMs=Math.Min(ViewLength,Math.Max(250,span));
  scroll.Maximum=ViewLength-1;scroll.Invalidate();scroll.LargeChange=spanMs;scroll.SmallChange=Math.Max(1,spanMs/12);
  startMs=Math.Max(0,Math.Min(ViewLength-spanMs,start));scroll.Value=startMs;PositionHead();
  UpdateZoomLabel();
  UpdateTools();wave.Invalidate();strip.Invalidate();audioRows.Invalidate();
 }
 Rail laneScroll=new Rail(true);
 bool HasScroll{get{return !ManualVideo&&movie!=null&&included.Count>Rows;}}
 int mainCapacity=Movie.MaxTracks;
 int Rows{get{return movie==null?1:Math.Max(1,Math.Min(mainCapacity,Math.Min(rowsWanted,included.Count)));}}
 int RowHeight{get{return (wave.Height-20)/Rows;}}
 int Gutter{get{return 265;}}
 int Lane{get{return movie==null||target.SelectedIndex<0?-1:included[target.SelectedIndex];}}
 void RevealLane(){
  int n=target.SelectedIndex;
  if(!laneScroll.Visible||n<0)return;
  int v=Math.Max(n-Rows+1,Math.Min(n,laneScroll.Value));
  laneScroll.Value=Math.Min(laneScroll.Maximum,v);
 }
 double Pixel(int ms){return Gutter+(ViewTime(ms)-startMs)*(double)PlotWidth/spanMs;}
 void ZoomBy(double factor,int x){
  int span=Math.Min(ViewLength,Math.Max(250,(int)Math.Round(spanMs*factor)));
  int pivot=picked!=null&&showHandles?CurrentTime():selection==null?-1:(selection.A+selection.B)/2;
  pivot=ViewTime(pivot);
  if(x>=0)SetView(DisplayAt(x)-(int)Math.Round(span*(double)Math.Max(0,x-Gutter)/PlotWidth),span);
  else SetView((pivot>=startMs&&pivot<startMs+spanMs?pivot:startMs+spanMs/2)-span/2,span);
 }
 void SelectSpan(Cut c,bool reveal){
  if(engine==null||syncing)return;
  if(reveal&&movie!=null&&c.Track>=0)target.SelectedIndex=included.IndexOf(c.Track);
  selection=c;strip.Invalidate();if(!dragging&&!busy&&!liveChanging&&(reveal||live==null)){SeekLane(c.A);}syncing=true;
  try{
   int index=list.Items.IndexOf(c);
   if(index!=list.SelectedIndex){list.SelectedIndex=index;if(index>=0)list.TopIndex=Math.Max(0,index-2);}
  }finally{syncing=false;}
  if(reveal&&spanMs>0&&(!InView(c.A)||!InView(c.B)))SetView((ViewTime(c.A)+ViewTime(c.B)-spanMs)/2,Math.Max(spanMs,ViewTime(c.B)-ViewTime(c.A)));
  range.Text=Clock(ViewTime(c.A))+" – "+Clock(ViewTime(c.B))+"   ·   "+((ViewTime(c.B)-ViewTime(c.A))/1000.0).ToString("0.###")+" s";
  UpdateTools();wave.Invalidate();
 }
 void WaveDown(object sender,MouseEventArgs e){
  if(movie!=null&&included.Count==0&&!ManualVideo){StartScrub(wave,e,true);return;}
  if(ManualVideo){StartScrub(wave,e,true);return;}
  if(e.X<Gutter||e.Y>=MainArea||compact||engine!=null&&TimeAt(e.X)>=engine.duration)ClearMainSelection();
  if(GrabRow(wave,e))return;
  if(StartScrub(wave,e,e.Y>=MainArea))return;
  deleteTab=null;deleteExtra=null;
  if(e.Button==MouseButtons.Right){MainEventMenu(e.Location);return;}
  if(busy||e.Button!=MouseButtons.Left)return;
  if(engine==null||spanMs==0){
   if(movie!=null&&e.Y<MainArea&&TrackAction(MainTop(RowAt(lower,e.Y))+MainSize(RowAt(lower,e.Y))/2).Contains(e.Location)&&e.Clicks==1)
    ToggleTrack(included[laneScroll.Value+RowAt(lower,e.Y)]);
   return;
  }
  if(CtrlPick&&!compact&&e.X>=Gutter&&e.Y<MainArea&&TimeAt(e.X)<engine.duration){ToggleEvent(null);return;}
  int row=Math.Min(Rows-1,RowAt(lower,e.Y));
  if(movie!=null){
   if(e.Y>=MainArea)return;
   target.SelectedIndex=laneScroll.Value+row;
   wave.Invalidate();
  }
  if(e.X<Gutter){
   int i=Math.Max(0,Lane);
   if(movie!=null&&!sourceOnly&&Bin(MainTop(row)+MainSize(row)/2).Contains(e.Location)){DeleteMainAudio(i);return;}
   if(GainRect(MainTop(row)+MainSize(row)/2).Contains(e.Location)){
    MainPanel(i);return;
   }
   if(TrackAction(MainTop(row)+MainSize(row)/2).Contains(e.Location)&&e.Clicks==1){
    ToggleTrack(i);
   }
   return;
  }
  if(compact||TimeAt(e.X)>=engine.duration){
   bool playing=live!=null;Stop();int pos=Math.Min(ProjectEnd-1,TimeAt(e.X));
   MoveHead(resumeAt=pos);if(playing)PlayFrom("edited",pos,ProjectEnd);else ShowStill(pos);return;
  }
  if(picked!=null)PickSource(main,null);
  SingleSelection();mainClicked=true;
  seekPlaying=live!=null;
  if(!seekPlaying)Stop();
  wave.Focus();anchor=e.X;dragging=e.Clicks==1;wave.Capture=dragging;
  int t=Math.Min(ProjectEnd-1,TimeAt(e.X));if(!seekPlaying)MoveHead(resumeAt=t);
  var hits=engine.cuts.Where(c=>(!c.Mute||c.Track==Lane)&&(c.Use||e.Y-MainTop(row)<8)&&Pixel(c.A)<e.X+1&&Pixel(c.B)>e.X).ToList();
  if(hits.Count>0){
   if(hits.Any(c=>c.Mute&&c.Manual&&c.Use))hits.RemoveAll(c=>!c.Mute);
   else if(hits.Any(c=>!c.Mute&&c.Use))hits.RemoveAll(c=>c.Mute);
   int old=hits.IndexOf(selection);
   SelectSpan(hits[e.Clicks>1&&old>=0?old:(old+1)%hits.Count],false);
  }else{
   int a=0,b=engine.duration;
   foreach(var c in engine.cuts.Where(c=>c.Use&&(!c.Mute||c.Track==Lane))){
    if(c.B<=t)a=Math.Max(a,c.B);
    if(c.A>t)b=Math.Min(b,c.A);
   }
   BoundEvent(t,ref a,ref b);
   SelectSpan(new Cut{A=a,B=b,Label="Kept"},false);
  }
  status.Text=selection.Label+"   •   Play Clip to listen, or drag to select a range.";
  if(e.Clicks>1)Listen("clip");
 }
 void DragRange(int x){
  if(Math.Abs(x-anchor)<2||busy||engine==null)return;
  int a=TimeAt(Math.Min(anchor,x)),b=Math.Min(engine.duration,EndAt(Math.Max(anchor,x)));
  if(b>a){SelectSpan(new Cut{A=a,B=b,Label="Range"},false);status.Text="Play Clip to check the range. Cut selection adds it to the edit.";}
 }
 void AddCut(){
  if(!cutButton.Enabled)return;
  if(engine.ManualLoad){DeleteMainPiece();return;}
  if(selection.Label=="Range"){ReplaceRange();return;}
  if(!liveChanging)Stop();
  var c=new Cut{A=selection.A,B=selection.B,Label="Manual cut",Manual=true,Use=true};
  if(engine.cuts.Any(x=>x.Mute&&x.Use&&x.A<c.B&&x.B>c.A)){ReplaceRange();return;}
  InsertManual(new[]{c});
  status.Text="Section skipped. Press Delete to restore.";
 }
 void UpdateZoomLabel(){
  if(spanMs<=0)return;
  string factor=(ViewLength/(double)spanMs).ToString("0.#")+"×";
  zoom.Text=zoom.Width<135?factor:factor+"   ·   "+(spanMs/1000.0).ToString("0.##")+" s visible";
 }
 void Rebuild(){
  syncing=changingMode=true;list.BeginUpdate();
  try{
   int top=Math.Max(0,list.TopIndex);list.Items.Clear();
   if(engine!=null)foreach(var c in engine.cuts)if(!onlyPending||Pending(c))list.Items.Add(c,c.Use);
   if(selection!=null)list.SelectedIndex=list.Items.IndexOf(selection);
   if(list.Items.Count>0)list.TopIndex=Math.Min(top,list.Items.Count-1);
   ReviewCount();
  }
  finally{list.EndUpdate();syncing=changingMode=false;SyncReviewRail();}
 }
 void InsertManual(Cut[] parts){
  if(parts.Length==0)return;if(!liveChanging)Stop();Remember(parts[0].Mute?"Mute Main audio":"Skip Main section");engine.cuts.AddRange(parts);engine.cuts.Sort((a,b)=>a.A.CompareTo(b.A));
  Rebuild();SelectSpan(parts[0],false);UpdateSummary();
 }
 void UndoCut(){History(false);}
 void PaintWave(object sender,PaintEventArgs e){
  if(movie!=null&&included.Count==0&&!ManualVideo){TextRenderer.DrawText(e.Graphics,"Main video   ·   Audio removed",Font,wave.ClientRectangle,dim,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);return;}
  if(ManualVideo){
   if(spanMs>0)using(var font=new Font("Segoe UI",8)){
    for(int j=0;j<=8;j++){
     int x=Gutter+j*PlotWidth/8;string stamp=Clock(DisplayAt(x));
     float width=e.Graphics.MeasureString(stamp,font).Width;
     e.Graphics.DrawString(stamp,font,Brushes.LightGray,Math.Max(Gutter,Math.Min(wave.Width-width,x-width/2)),2);
    }
   }
   return;
  }
  if(engine==null||spanMs==0){
   if(movie!=null){
    for(int row=0;row<Rows;row++){
     int id=included[laneScroll.Value+row];
     TextRenderer.DrawText(e.Graphics,"T"+(id+1)+"   "+movie.Names[id],Font,new Rectangle(12,MainTop(row),Gutter-162,MainSize(row)),dim,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
     var button=TrackAction(MainTop(row)+MainSize(row)/2);
     bool off=movie.Roles[id]==Role.Exclude||assets.Any(a=>a.Media==movie&&a.Mutes.Contains(id));
     Surface.Box(e.Graphics,button,off?Color.FromArgb(147,62,76):Surface.Edge,5,Color.Empty);
     TextRenderer.DrawText(e.Graphics,off?"Unmute":"Mute",Font,button,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
     e.Graphics.DrawLine(Pens.Black,0,MainTop(row+1)-1,wave.Width,MainTop(row+1)-1);
    }
   }
   TextRenderer.DrawText(e.Graphics,path==null?"Import a recording to see the timeline":busy?"Analyzing…":"Analyze to build the timeline",Font,wave.ClientRectangle,dim,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   return;
  }
  var g=e.Graphics;int w=wave.Width,h=RowHeight;
  if(backdrop==null||backdrop.Size!=wave.Size){
   DropBackdrop();backdrop=new Bitmap(w,wave.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  }
  if(dirty||cachedStart!=startMs||cachedSpan!=spanMs||cachedRows!=Rows||cachedFirst!=laneScroll.Value||cachedTrack!=Lane){
   using(var layer=Graphics.FromImage(backdrop)){layer.Clear(panel);BuildBackdrop(layer,w,h);}
   dirty=false;cachedStart=startMs;cachedSpan=spanMs;cachedRows=Rows;cachedFirst=laneScroll.Value;cachedTrack=Lane;
  }
  var rect=Rectangle.Intersect(wave.ClientRectangle,e.ClipRectangle);
  if(rect.IsEmpty)return;
  g.DrawImage(backdrop,rect,rect,GraphicsUnit.Pixel);
  if(selection!=null&&ViewTime(selection.B)>startMs&&ViewTime(selection.A)<startMs+spanMs&&ViewTime(selection.A)<ViewTime(selection.B)){
   int a=Math.Max(Gutter,(int)Pixel(selection.A)),b=Math.Min(w,(int)Math.Ceiling(Pixel(selection.B)));
   using(var focus=new SolidBrush(Color.FromArgb(44,255,255,255)))
   for(int row=0;row<Rows;row++){
    h=MainSize(row);g.FillRectangle(focus,a,MainTop(row),Math.Max(1,b-a),h-1);
    if(movie==null||laneScroll.Value+row==target.SelectedIndex)g.DrawRectangle(Pens.White,a,MainTop(row),Math.Max(1,b-a-1),h-2);
   }
  }
  if(selectMain)using(var pen=new Pen(mint,2))g.DrawRectangle(pen,Gutter+1,1,Math.Max(1,PlotWidth-3),Math.Max(1,MainArea-3));

 }
 void BuildBackdrop(Graphics g,int w,int h){
  var shared=engine.Shared();
  using(var red=new SolidBrush(Color.FromArgb(175,223,88,103)))
  using(var blue=new SolidBrush(Color.FromArgb(185,55,110,239)))
  using(var font=new Font("Segoe UI",8)){
   for(int row=0;row<Rows;row++){
    h=MainSize(row);int y=MainTop(row),track=movie==null?-1:included[laneScroll.Value+row];
    var data=movie==null?engine.levels:engine.Lanes[track];
    bool chosen=track==Lane;
    int id=Math.Max(0,track);
    bool excluded=movie!=null&&movie.Roles[id]==Role.Exclude,muted=engine.Muted.Contains(id);
    Color color=new[]{Surface.Colors.Wave,Color.FromArgb(240,198,103),Color.FromArgb(113,181,255),Color.FromArgb(232,137,171)}[id%4];
    if(excluded||muted)color=Color.Gray;
    using(var header=new SolidBrush(chosen?Surface.Colors.Chosen:Surface.Colors.Header))
    using(var stripe=new SolidBrush(color))
    {
     g.FillRectangle(header,0,y,Gutter-3,h-1);g.FillRectangle(stripe,0,y,4,h-1);
     string name=movie==null?System.IO.Path.GetFileName(path):(sourceOnly?"Clip T":"Main T")+(id+1)+"   "+movie.Names[id];
     int mid=y+h/2;
     var flags=TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix;
     TextRenderer.DrawText(g,name,Font,new Rectangle(12,mid-(h>39?17:10),Gutter-162,20),color,flags);
     if(h>39)TextRenderer.DrawText(g,movie==null?"Voice":movie.Roles[id].ToString(),font,new Rectangle(12,mid+2,Gutter-162,17),dim,flags);
     if(movie!=null&&!sourceOnly)Trash(g,mid);GainButton(g,mid,engine.GainAt(id));var area=TrackAction(mid);
     Surface.Box(g,area,muted||excluded?Color.FromArgb(95,49,56):ink,5,muted||excluded?Color.FromArgb(181,90,104):Surface.Edge);
     TextRenderer.DrawText(g,excluded||muted?"Unmute":"Mute",font,area,Color.White,flags|TextFormatFlags.HorizontalCenter);
     g.DrawLine(Pens.Black,Gutter,y+h-1,w,y+h-1);
    }
    Peaks index;if(!peakCache.TryGetValue(data,out index))peakCache[data]=index=new Peaks(data);
    using(var pen=new Pen(color)){
     for(int x=Gutter;x<w-Runway;x++){
      if(movie!=null&&TimeAt(x)>=movie.Duration)break;
      double peak=index.Max(TimeAt(x)/10,EndAt(x+1)/10+1);
      int amp=Math.Max(1,(int)((h/2-2)*Math.Pow(10,peak/42)));
      g.DrawLine(pen,x,y+h/2-amp,x,y+h/2+amp);
     }
    }
    Action<int,int,Brush,int> mark=(from,to,brush,height)=>{
     if(ViewTime(to)<=startMs||ViewTime(from)>=startMs+spanMs||ViewTime(to)<=ViewTime(from))return;
     int a=Math.Max(Gutter,(int)Pixel(from)),b=Math.Min(w,(int)Math.Ceiling(Pixel(to)));
     g.FillRectangle(brush,a,y,Math.Max(1,b-a),height);
    };
    if(!compact)foreach(var r in shared)mark(r[0],r[1],red,h-1);
    foreach(var c in engine.cuts.Where(v=>!v.Mute||v.Track==track)){
     if(!c.Use)mark(c.A,c.B,Pending(c)?Brushes.Goldenrod:Brushes.DarkKhaki,7);
     else if(c.Mute)mark(c.A,c.B,blue,h-1);
    }
   }
   foreach(int t in splits.Concat(engine.Deleted.Select(r=>r[0])))if(InView(t)){int x=(int)Pixel(t);g.DrawLine(Pens.Black,x-1,0,x-1,MainArea);g.DrawLine(Pens.Gold,x,0,x,MainArea);g.DrawLine(Pens.Gold,x-3,1,x+3,1);}
   for(int j=0;j<=8;j++){int x=Gutter+j*PlotWidth/8;string label=Clock(DisplayAt(x));
    float size=g.MeasureString(label,font).Width;
    g.DrawString(label,font,Brushes.LightGray,Math.Max(Gutter,Math.Min(w-size,x-size/2)),MainArea+2);}
  }
 }
}
