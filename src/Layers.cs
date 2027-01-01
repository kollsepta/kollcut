using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

partial class Studio {
 int anchorMs,oldAt,oldLength,oldOffset,edge;
 Placement sliding;
 RectangleF initial;
 PointF down;
 int corner;
 Placement transforming;
 bool showHandles;
 readonly Color[] swatches={Color.FromArgb(98,200,179),Color.FromArgb(176,157,251),Color.FromArgb(243,182,117),Color.FromArgb(130,192,244)};
 Placement NewPlacement(Asset a,int at){
  var p=new Placement{At=at,Item=a,Length=a.Image?prefs.ImageSeconds*1000:a.Media.Duration};
  p.Fit(movie,prefs.ImageSize/100.0);return p;
 }
 void PlaceAt(int ms,bool save=true){
  if(engine==null||movie==null||active==null||active==main&&(!ManualVideo||inBundle)||!active.Visual||busy)return;
  if(save)Remember("Place clip");var p=NewPlacement(active,Math.Max(0,Math.Min(ms,ProjectEnd)));
  if(!prefs.MuteImported&&active.Media!=null&&active.Media.Roles.Length>0)p.Sound=0;
  if(ManualVideo&&active==main){p.Fit(movie,1);p.Sound=engine.Primary;}
  if(visualCount==0){visualCount=1;Arrange();}
  placements.Add(p);picked=p;FocusLayer(p);
  status.Text="Drag the block to move it. Drag preview corners to resize.";
 }
 void LayerRange(Placement p){
  range.Text=Clock(ViewTime(p.At))+" – "+Clock(ViewTime(p.End))+"   ·   "+DurationLabel(p.Length);
 }
 void FocusLayer(Placement p,bool keepHead=false){
  if(movie==null||engine==null||busy)return;
  ClearMainSelection();SingleSelection();Stop();deleteTab=null;deleteExtra=null;MediaChanged();picked=p;active=p.Item;
  showHandles=true;RevealTab();
  if(p.At>=ProjectEnd){status.Text="Beyond the main video. Drag the marker at the right edge to move it.";MoveHead(ProjectEnd-1);}
  else if(!keepHead&&!p.Contains(CurrentTime()))MoveHead(p.At);
  resumeAt=CurrentTime();
  if(!keepHead&&!InView(resumeAt))SetView(ViewTime(resumeAt)-spanMs/3,spanMs);
  LayerRange(p);
  SourceTools();strip.Invalidate();screen.Invalidate();ShowStill(resumeAt);
 }
 void RemoveLayer(){
  if(picked==null||busy)return;
  if(ManualVideo&&picked.Item==main){SingleSelection();EditRange(picked,picked.At,picked.End);return;}
  SingleSelection();Remember();Stop();placements.Remove(picked);MediaChanged();picked=null;showHandles=false;
  SourceTools();strip.Invalidate();screen.Invalidate();ShowStill(CurrentTime());
  status.Text="Placement removed. Right-click its tab to reuse the source.";
 }
 int visualCount=1,visualH,visualScroll,tabStart,dragLane;
 Asset tabDrag;
 bool audioSlide;
 void Reorder(Asset a,int index){
  if(a==main&&!ManualVideo||!assets.Contains(a))return;
  assets.Remove(a);assets.Insert(Math.Max(ManualVideo?0:1,Math.Min(assets.Count,index)),a);
  RevealTab();strip.Invalidate();ShowStill(CurrentTime());
 }
 void SetLane(Placement p,int lane){
  bool up=lane>p.LaneIndex;
  p.LaneIndex=lane;
  Reorder(p.Item,up?assets.Count-1:ManualVideo?0:1);
 }
 Button addTrack;
 Rectangle DeleteButton(int lane){
  return Bin(VisualY(lane)+VisualSize(lane)/2);
 }
 void DeleteVisual(int lane){
  if(busy||compact||!HasExtras||lane<0||lane>=visualCount||sliding!=null)return;
  var targets=placements.Where(p=>!p.VideoRemoved&&p.LaneIndex==lane).ToArray();
  int count=targets.Length;
  if(!ConfirmChoice("Delete track?","Delete video track "+(lane+1)+"?\n\nThis removes "+count+" visual "+(count==1?"event":"events")+". Linked audio stays on the timeline. Source files and tabs stay available."))return;
  SingleSelection();Stop();Remember();
  bool removed=targets.Contains(picked);
  foreach(var p in targets){
   if(p.AudioPresent)p.VideoRemoved=true;
   else placements.Remove(p);
  }
  foreach(var p in placements)if(!p.VideoRemoved&&p.LaneIndex>lane)p.LaneIndex--;
  for(int k=lane;k<visualCount-1;k++){
   int h;if(visualSizes.TryGetValue(k+1,out h))visualSizes[k]=h;else visualSizes.Remove(k);
  }
  visualSizes.Remove(visualCount-1);
  visualCount--;
  deleteTab=null;deleteExtra=null;marked=cropTarget=null;
  if(removed){picked=null;active=main;showHandles=false;}
  MediaChanged();SourceTools();Arrange();ShowStill(CurrentTime());screen.Invalidate();
  status.Text=targets.Any(p=>p.VideoRemoved)?"Video track removed. Right-click remaining audio to restore media.":"Video track removed. Ctrl+Z to undo.";
 }
 void AddVisual(Placement p){
  if(busy||compact||!HasExtras||sliding!=null)return;
  Remember();visualCount++;
  if(p!=null)SetLane(p,visualCount-1);
  visualScroll=visualCount-1;Arrange();strip.Invalidate();
 }
 Rectangle Block(Placement p){
  int w=strip.Width;
  int a=Math.Max(Gutter,Math.Min(w-10,(int)Math.Round(Pixel(p.At)))),b=Math.Min(w-1,(int)Math.Round(Pixel(p.End)));
  return new Rectangle(a,3+VisualY(p.LaneIndex),Math.Max(10,b-a),VisualSize(p.LaneIndex)-6);
 }
 bool OnLane(Placement p){if(p.VideoRemoved||p.LaneIndex<visualScroll||p.LaneIndex>=visualScroll+upper.Length)return false;if(compact)return ViewTime(p.End)>startMs&&ViewTime(p.At)<startMs+spanMs&&ViewTime(p.End)>ViewTime(p.At);return p.End>startMs&&(p.At<startMs+spanMs||sliding!=null&&(p==sliding||p==pendingMove)||startMs+spanMs==ProjectEnd&&p.At>=ProjectEnd);}
 Rectangle TrackBadge(Placement p,Rectangle r){
  if(AudioExpanded(p)||p.VideoRemoved||p.Item.Media==null||p.Item.Media.Roles.Length<2||p.DockedStream<0||r.Width<41)return Rectangle.Empty;
  int width=r.Width>=72?50:26;
  return new Rectangle(r.Right-width-7,r.Top+3,width,18);
 }
 Placement BadgeAt(Point pt){
  if(pt.X<Gutter||engine==null||busy||spanMs<=0)return null;
  var top=picked!=null&&OnLane(picked)&&Block(picked).Contains(pt)?picked:
   placements.LastOrDefault(p=>OnLane(p)&&Block(p).Contains(pt));
  return top!=null&&TrackBadge(top,Block(top)).Contains(pt)?top:null;
 }
 void CycleDock(Placement p){
  int current=p.DockedStream,n=p.Item.Media.Roles.Length;
  for(int step=1;step<n;step++){
   int next=(current+step)%n;if(!p.HasStream(next))continue;
   Remember("Switch clip waveform");p.DockedTrack=next;
   if(!savedPeaks.GetOrCreateValue(p.Item).ContainsKey(next))LoadPeaks(null,++audioGeneration);
   strip.Invalidate(Block(p));
   status.Text="Waveform T"+(next+1)+"   ·   "+p.Item.Media.Names[next]+"   ·   Playback unchanged";return;
  }
  status.Text="Only one audio track remains. Right-click the clip to restore media.";
 }
 void DrawStrip(object sender,PaintEventArgs e){
  if(engine==null||movie==null||spanMs==0)return;
  var g=e.Graphics;var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
  for(int n=0;n<upper.Length;n++){
   int y=VisualY(visualScroll+upper.Length-1-n);
   g.DrawLine(Pens.Black,0,y,strip.Width,y);
   int lane=LaneAt(y);
   TextRenderer.DrawText(g,"Clips "+(lane+1),Font,new Rectangle(12,y,Gutter-103,VisualSize(lane)),dim,flags);
   Trash(g,VisualY(lane)+VisualSize(lane)/2);
  }
  g.DrawLine(Pens.Black,Gutter-2,0,Gutter-2,strip.Height);
  if(placements.Count==0)TextRenderer.DrawText(g,"Import a video or image to place it at the playhead",Font,new Rectangle(Gutter+9,0,strip.Width-Gutter-9,strip.Height),dim,flags);
  foreach(var original in placements.OrderBy(l=>l==picked?1:0)){
   var p=original==sliding&&pendingMove!=null?pendingMove:original;
   if(!OnLane(p))continue;
   var r=Block(p);int tintId=Math.Max(0,assets.IndexOf(p.Item))%swatches.Length;var tint=tintId==0?Surface.Colors.Clip:swatches[tintId];
   bool selected=original==picked||selectedEvents.Contains(original);
   if(!r.IntersectsWith(e.ClipRectangle))continue;
   Surface.Box(g,r,selected?tint:Color.FromArgb(60,tint),3,selected?Color.White:tint);
   if(p.Conformed&&!compact){
    int first=TimeAt(e.ClipRectangle.Left)-1,last=TimeAt(e.ClipRectangle.Right)+1;
    int lo=0,hi=p.Holds.Length;
    while(lo<hi){int mid=(lo+hi)/2;if(p.Holds[mid][1]<=first)lo=mid+1;else hi=mid;}
    for(int k=lo;k<p.Holds.Length;k++){
     var gap=p.Holds[k];if(gap[0]>=last)break;
     int a=Math.Max(r.Left,(int)Pixel(gap[0])),b=Math.Min(r.Right,(int)Pixel(gap[1]));
     if(b>a)g.FillRectangle(Brushes.DimGray,a,r.Top+1,b-a,r.Height-2);
    }
   }
   if(selectedEvents.Contains(original))using(var outline=new Pen(mint,2))g.DrawRectangle(outline,r.X+1,r.Y+1,r.Width-3,r.Height-3);
   bool expanded=AudioExpanded(original);
   var badge=expanded?Rectangle.Empty:TrackBadge(p,r);
   if(!expanded)DrawEmbedded(g,p,r,e.ClipRectangle);
   if(r.Width>34){
    var inner=r;inner.Inflate(-7,0);
    if(!badge.IsEmpty){
     inner.Width=Math.Max(0,badge.Left-inner.Left-4);inner.Height=21;
     Surface.Box(g,badge,ink,4,tint);
     string number="T"+(p.DockedStream+1)+(badge.Width>=50?" / "+p.Item.Media.Roles.Length:"");
     TextRenderer.DrawText(g,number,Font,badge,mint,flags|TextFormatFlags.HorizontalCenter);
    }
    if(prefs.Thumbnails&&inner.Width>35)Thumb(g,p.Item,ref inner);
    if(inner.Width>10)TextRenderer.DrawText(g,(p.Speed!=1?p.Speed.ToString("0.##")+"×  ":"")+(p.Motion.Length>0?"◆  ":"")+(p.DuckMusic?"♪×  ":"")+(p.Review!=null?"✂  ":"")+(p.Conformed?"↔  ":"")+p.Item.Name+(p.HasSound?"   ♪":p.RemovedAudio.Length>0&&!p.AudioPresent?"   · Video only":""),Font,inner,selected?ink:Color.White,flags);
    using(var pen=new Pen(selected?ink:tint))foreach(int x in new[]{r.Left+4,r.Right-5})g.DrawLine(pen,x,r.Top+7,x,r.Bottom-8);
   }
   DrawFades(g,p,r);
  }
  if(marked==picked&&marked!=null&&markB>markA){
   using(var b=new SolidBrush(Color.FromArgb(140,Color.DarkRed)))g.FillRectangle(b,(float)Pixel(markA),Block(marked).Top,(float)(Pixel(markB)-Pixel(markA)),29);
  }
  if(Runway>0){using(var b=new SolidBrush(Color.FromArgb(65,110,155,150)))g.FillRectangle(b,Gutter+PlotWidth,0,Runway,strip.Height);}

 }
 int snapHead,snapAt=-1;
 void SnapGuide(object sender,PaintEventArgs e){
  if(snapAt<0||spanMs<=0)return;
  var c=(Control)sender;
  int x=Math.Min(c.Width-1,(int)Math.Round(Pixel(snapAt)));
  using(var pen=new Pen(Color.Gold,2))e.Graphics.DrawLine(pen,x,0,x,c.Height);
 }
 void SetSnap(int t){
  if(t==snapAt)return;
  foreach(int pos in new[]{snapAt,t}){
   if(pos<0)continue;
   int x=(int)Pixel(pos);
   wave.Invalidate(new Rectangle(x-3,0,7,wave.Height));
   audioRows.Invalidate(new Rectangle(x-3,0,7,audioRows.Height));
  }
  snapAt=t;strip.Invalidate();
 }
 // Compare source milliseconds in screen space. Keep the playhead fixed as a
 // candidate even though the monitor follows the moving edge during the drag.
 int Magnet(Placement p,int delta,bool bypass){
  int target=-1,adjust=0;
  if(prefs.Snapping&&!bypass&&!p.SnapDisabled){
   int min=Math.Min(100,oldLength);
   int low=edge==0?-oldAt:edge<0?(p.Item.Image?-oldAt:Math.Max(-oldAt,-oldOffset)):min-oldLength;
   int high=edge==0?ProjectEnd-1-oldAt:edge<0?oldLength-min:(p.Item.Image?ProjectEnd-oldAt:p.Available-oldOffset)-oldLength;
   var targets=MediaEdges().Concat(placements.Where(q=>prefs.SnapClips&&q!=p&&!q.SnapDisabled).SelectMany(q=>new[]{q.At,q.End})).Concat(new[]{prefs.SnapPlayhead?snapHead:-1,0,ProjectEnd});
   if(edge<=0&&prefs.SnapCuts)targets=targets.Concat(NearbyCuts(oldAt+delta));
   if(edge>=0&&prefs.SnapCuts)targets=targets.Concat(NearbyCuts(oldAt+oldLength+delta));
   double best=prefs.SnapPixels+.00001;
   foreach(int t in targets){
    if(t<startMs||t>startMs+spanMs)continue;
    for(int i=0;i<2;i++){
     if((i==0&&edge>0)||(i==1&&edge<0))continue;
     int d=t-oldAt-(i==0?0:oldLength);
     if(d<low||d>high)continue;
     double dist=Math.Abs((double)d-delta)*PlotWidth/spanMs;
     if(dist<best){best=dist;target=t;adjust=d-delta;}
    }
   }
  }
  SetSnap(target);return delta+adjust;
 }
 void LaneDown(object sender,MouseEventArgs e){LaneDown(sender,e,null);}
 void LaneDown(object sender,MouseEventArgs e,Placement owner){
  if(busy||engine==null)return;
  if(sender==strip&&e.Button==MouseButtons.Left&&!CtrlPick&&sliding==null&&scrub==null){
   if(BeginFade(e.Location))return;
   var badge=BadgeAt(e.Location);if(badge!=null){CycleDock(badge);return;}
  }
  if(!CtrlPick)ClearMainSelection();
  if(sender==strip&&GrabRow(strip,e))return;
  if(sender==strip&&StartScrub(strip,e,false))return;
  if(e.X<Gutter){
   int lane=LaneAt(e.Y);
   if(sender==strip&&e.Button==MouseButtons.Left&&e.Clicks==1&&DeleteButton(lane).Contains(e.Location))DeleteVisual(lane);
   return;
  }
  stretchMs=0;dragStart=startMs;deleteTab=null;deleteExtra=null;
  if(compact){
   if(e.Button==MouseButtons.Left){Stop();MoveHead(resumeAt=Math.Min(ProjectEnd-1,TimeAt(e.X)));ShowStill(resumeAt);}
   return;
  }
  var hits=owner!=null?new List<Placement>{owner}:placements.Where(p=>OnLane(p)&&Block(p).Contains(e.Location)).Reverse().ToList();
  var edgeHit=hits.Contains(picked)?picked:hits.FirstOrDefault();
  speedDrag=CtrlPick&&sender==strip&&edgeHit!=null&&!edgeHit.Item.Image&&Block(edgeHit).Width>=25&&(e.X-Block(edgeHit).Left<7||Block(edgeHit).Right-e.X<7);
  if(CtrlPick&&e.Button==MouseButtons.Left&&!speedDrag){
   var candidate=sender==audioRows?owner??rowClip:hits.FirstOrDefault(q=>q!=picked&&!selectedEvents.Contains(q))??hits.FirstOrDefault();
   if(candidate!=null)ToggleEvent(candidate);
   return;
  }
  if(hits.Count==0){
   if(e.Button!=MouseButtons.Left)return;
   PickSource(main,null);Stop();resumeAt=Math.Min(ProjectEnd-1,TimeAt(e.X));MoveHead(resumeAt);showHandles=false;strip.Invalidate();ShowStill(resumeAt);return;
  }
  if(e.Button==MouseButtons.Right){
   var targetLayer=hits.Contains(picked)?picked:hits[0];
   EventMenu(strip,e.Location,targetLayer.Item,targetLayer,TimeAt(e.X));return;
  }
  if(e.Button!=MouseButtons.Left)return;
  pressX=e.X;
  var hitLayer=hits.Contains(picked)?picked:hits[0];var rect=Block(hitLayer);
  marked=null;
  if((ModifierKeys&Keys.Alt)!=0&&hits.Count>1){FocusLayer(hits[(hits.IndexOf(picked)+1)%hits.Count],true);return;}
  if((ModifierKeys&Keys.Shift)!=0){
   Stop();PickSource(hitLayer.Item,hitLayer);marked=hitLayer;marking=true;
   anchorMs=markA=markB=Math.Max(hitLayer.At,Math.Min(hitLayer.End,TimeAt(e.X)));strip.Capture=true;return;
  }
  audioSlide=sender==audioRows;dragLane=hitLayer.LaneIndex;
  originalExtension=hitLayer.Extension;snapHead=playhead;anchorMs=TimeAt(e.X);oldAt=hitLayer.At;oldLength=hitLayer.Length;oldOffset=hitLayer.Offset;
  if(oldAt>=ProjectEnd)oldAt=ProjectEnd-1;
  edge=rect.Width<25?0:e.X-rect.Left<7&&hitLayer.At>=startMs?-1:rect.Right-e.X<7&&(hitLayer.End<=startMs+spanMs||startMs+spanMs==ProjectEnd)?1:0;
  speedDrag=speedDrag&&edge!=0;speedOrigin=speedDrag?hitLayer.Copy():null;
  if(edge==1&&!hitLayer.Conformed&&!speedDrag)oldLength=Math.Min(oldLength,ProjectEnd-oldAt);
  Stop();
  if(selectedEvents.Count>1&&selectedEvents.Contains(hitLayer)&&edge==0&&!selectMain)groupStart=SelectedClips().ToDictionary(p=>p,p=>p.Copy());
  else SingleSelection();
  picked=sliding=hitLayer;active=hitLayer.Item;showHandles=true;RevealTab();SourceTools();
  strip.Capture=true;strip.Invalidate();screen.Invalidate();
 }
 void LaneMove(object sender,MouseEventArgs e){
  if(busy||engine==null||scrub!=null)return;
  if(fading!=null){DragFade(e.X);return;}
  if(sender==strip&&sliding==null&&!marking&&!CtrlPick&&FadeAt(e.Location)!=null){strip.Cursor=Cursors.SizeWE;return;}
  if(moving==strip)return;
  if(sliding==null&&e.X<Gutter){strip.Cursor=!compact&&DeleteButton(LaneAt(e.Y)).Contains(e.Location)?Cursors.Hand:Cursors.Default;return;}
  if(sliding==null&&!marking&&BadgeAt(e.Location)!=null){strip.Cursor=Cursors.Hand;return;}
  if(sliding==null&&HeadHit(e.X)){strip.Cursor=Cursors.Hand;return;}
  if(marking&&marked!=null){
   int t=Math.Max(marked.At,Math.Min(marked.End,TimeAt(e.X)));
   markA=Math.Min(anchorMs,t);markB=Math.Max(anchorMs,t);strip.Invalidate();
   range.Text="Overlay   "+Clock(markA)+" – "+Clock(markB)+"    Del to remove";return;
  }
  if(compact){strip.Cursor=Cursors.Cross;return;}
  if(sliding==null){
   var hit=placements.LastOrDefault(q=>OnLane(q)&&Block(q).Contains(e.Location));
   if(hit==null){strip.Cursor=Cursors.Cross;return;}
   var r=Block(hit);strip.Cursor=r.Width>24&&(e.X-r.Left<7||r.Right-e.X<7)?Cursors.SizeWE:Cursors.SizeAll;return;
  }
  if(audioSlide&&fromRow>=0)RowHover(e.Y-audioRows.Top);
  if(!slideChanged&&Math.Abs(e.X-pressX)<3&&(audioSlide||edge!=0||LaneAt(e.Y)==dragLane))return;
  int delta=TimeAt(e.X)-anchorMs;
  if(edge>=0&&Runway>0&&e.X>Gutter+PlotWidth){
   stretchX=e.X;stretchY=e.Y;stretch.Start();
   delta+=(int)Math.Min(int.MaxValue/4,Math.Round((e.X-Gutter-PlotWidth)*(double)spanMs/PlotWidth));
  }else stretch.Stop();
  if(groupStart!=null){MoveGroup(delta,audioSlide?dragLane:LaneAt(e.Y));return;}
  if(!slideChanged){
   if(delta==0&&(audioSlide||edge!=0||LaneAt(e.Y)==dragLane))return;
   if(sliding.Conformed&&edge==0){
    // Leave the actual edit intact. Only the lane and peaks see the drag ghost.
    pendingMove=sliding.Copy();pendingMove.Conformed=false;pendingMove.Reflow(skipTimes);
   }else Remember("Move or trim "+sliding.Item.Name);
   slideChanged=true;
  }
  if(!speedDrag)delta=Magnet(sliding,delta,stretch.Enabled||(ModifierKeys&Keys.Alt)!=0);
  var p=pendingMove??sliding;int min=Math.Min(100,oldLength);
  if(speedDrag&&speedOrigin!=null){
   int change=p.Conformed?clockMap.Display(Math.Max(0,(edge<0?oldAt:speedOrigin.End)+delta))-clockMap.Display(edge<0?oldAt:speedOrigin.End):delta;
   int size=Math.Max(1,oldLength+edge*change);
   if(edge<0)size=Math.Min(size,oldLength+(p.Conformed?clockMap.Display(oldAt):oldAt));
   p.SpeedFrom(speedOrigin,speedOrigin.Speed*oldLength/size,speedOrigin.PitchShift);
   if(edge<0)p.At=Math.Max(0,p.Conformed?clockMap.Source(Math.Max(0,clockMap.Display(oldAt)+oldLength-p.Length)):oldAt+oldLength-p.Length);
   p.Reflow(skipTimes);
  }else if(p.Conformed&&edge!=0){
   if(edge<0){
    int start=Math.Max(0,oldAt+delta);
    int change=Math.Max(p.Item.Image?-clockMap.Display(oldAt):-oldOffset,Math.Min(oldLength-min,clockMap.Display(start)-clockMap.Display(oldAt)));
    p.At=clockMap.Source(clockMap.Display(oldAt)+change);
    if(!p.Item.Image)p.Offset=oldOffset+change;p.Length=oldLength-change;
   }else{
    int end=oldAt+oldLength+originalExtension+delta;
    int length=clockMap.Display(end)-clockMap.Display(oldAt);
    p.Length=Math.Max(min,p.Item.Image?length:Math.Min(p.Available-oldOffset,length));
   }
   p.Reflow(skipTimes);
  }else if(edge==0)p.At=Math.Max(0,Math.Min(int.MaxValue/2,oldAt+delta));
  else if(edge<0){
   int shift=Math.Min(oldLength-min,Math.Max(p.Item.Image?-oldAt:Math.Max(-oldAt,-oldOffset),delta));
   p.At=oldAt+shift;p.Length=oldLength-shift;if(!p.Item.Image)p.Offset=oldOffset+shift;
  }else{
   int max=p.Item.Image?Math.Max(ProjectEnd-p.At,oldLength+Math.Max(0,delta)):p.Available-p.Offset;
   p.Length=Math.Max(min,Math.Min(max,oldLength+delta));
  }
  if(!audioSlide&&edge==0)p.LaneIndex=LaneAt(e.Y);
  LayerRange(p);if(speedDrag)range.Text=p.Speed.ToString("0.##")+"×   ·   "+DurationLabel(p.Length);else if(stretch.Enabled)range.Text="End   "+Clock(p.End);
  strip.Invalidate();audioRows.Invalidate();
  if(audioRows.Visible){strip.Update();audioRows.Update();}
 }
 Placement pendingMove;
 int originalExtension;
 bool slideChanged;
 void FinishSlide(){
  if(fading!=null){FinishFade();return;}
  if(groupStart!=null){FinishGroup(false);return;}
  int nextAudioLane=-1;
  if(audioSlide&&fromRow>=0){
   if(pendingMove!=null&&toRow>=0&&toRow<clipRows.Length)nextAudioLane=clipRows[toRow].Lane;
   else if(fromRow!=toRow){OrderClipRows(fromRow,toRow,!slideChanged);slideChanged=true;}
   EndRowDrag(false);
  }
  if(sliding!=null&&!slideChanged&&edge==0)MoveHead(resumeAt=Math.Min(ProjectEnd-1,anchorMs));
  stretch.Stop();
  if(stretchMs>0){startMs=dragStart;wave.Invalidate();strip.Invalidate();audioRows.Invalidate();}
  stretchMs=0;SetSnap(-1);marking=slideChanged=false;
  if(sliding==null)return;
  speedDrag=false;speedOrigin=null;
  var item=sliding;sliding=null;strip.Capture=false;
  var ghost=pendingMove;pendingMove=null;audioSlide=false;
  int lane=(ghost??item).LaneIndex;item.LaneIndex=dragLane;
  if(ghost!=null&&ghost.At!=item.At){
   if(!ConfirmRecut()){
    LayerRange(item);
    strip.Invalidate();audioRows.Invalidate();screen.Invalidate();status.Text="Move cancelled. Original timing kept.";return;
   }
   Remember();item.At=ghost.At;item.Reflow(skipTimes);
  }
  if(nextAudioLane>=0&&nextAudioLane!=item.AudioLane){
   if(ghost.At==oldAt)Remember("Move Clip audio");
   item.AudioLane=nextAudioLane;RefreshRows();
  }
  if(lane!=dragLane){
   if(ghost!=null&&ghost.At==oldAt)Remember();
   SetLane(item,lane);Arrange();strip.Invalidate();
  }
  audioRows.Invalidate();FocusLayer(item,true);
 }
 RectangleF Canvas(){
  float unit=Math.Min((float)screen.Width/movie.CanvasW,(float)screen.Height/movie.CanvasH),w=movie.CanvasW*unit,h=movie.CanvasH*unit;
  return new RectangleF((screen.Width-w)/2,(screen.Height-h)/2,w,h);
 }
 RectangleF RawBounds(Placement p){
  var r=Canvas();
  var q=p==transforming||p.Motion.Length==0?new Pose{X=p.X,Y=p.Y,W=p.W,H=p.H}:p.AtTime(p.Local(CurrentTime()));
  return new RectangleF(r.X+(float)q.X*r.Width,r.Y+(float)q.Y*r.Height,(float)q.W*r.Width,(float)q.H*r.Height);
 }
 RectangleF BoundsOf(Placement p){
  var r=RawBounds(p);
  return RectangleF.FromLTRB(r.Left+(float)p.Left*r.Width,r.Top+(float)p.Top*r.Height,r.Right-(float)p.Right*r.Width,r.Bottom-(float)p.Bottom*r.Height);
 }
 Placement SelectedVisual(){
  if(busy||movie==null||engine==null||live!=null)return null;
  if(picked!=null&&!picked.VideoRemoved&&picked.Contains(CurrentTime()))return picked;
  return active==main&&!ManualVideo?engine.BaseFrame:null;
 }
 PointF[] Corners(RectangleF r){
  return new[]{new PointF(r.Left,r.Top),new PointF(r.Right,r.Top),new PointF(r.Right,r.Bottom),new PointF(r.Left,r.Bottom)};
 }
 PointF[] Handles(Placement p,RectangleF r){
  var c=Corners(r);if(cropTarget!=p)return c;
  float x=r.Left+r.Width/2,y=r.Top+r.Height/2;
  return c.Concat(new[]{new PointF(r.Left,y),new PointF(r.Right,y),new PointF(x,r.Top),new PointF(x,r.Bottom)}).ToArray();
 }
 int Grip(Placement p,Point cursor){
  if(p==null)return -1;
  var a=Handles(p,BoundsOf(p));
  for(int n=0;n<a.Length;n++)if(Math.Abs(cursor.X-a[n].X)<=10&&Math.Abs(cursor.Y-a[n].Y)<=10)return n;
  return -1;
 }
 void DrawHandles(object sender,PaintEventArgs e){
  PaintPreview(e.Graphics);
  if(movie!=null&&screen.Width>2&&screen.Height>2){
   // The matte is drawn on the control only, outside the project canvas.
   var frame=Rectangle.Round(Canvas());
   var state=e.Graphics.Save();e.Graphics.ExcludeClip(frame);
   using(var matte=new SolidBrush(Surface.Tile))e.Graphics.FillRectangle(matte,screen.ClientRectangle);
   e.Graphics.Restore(state);
   using(var line=new Pen(Color.FromArgb(97,100,106)))e.Graphics.DrawRectangle(line,frame.X,frame.Y,frame.Width-1,frame.Height-1);
  }
  DrawSubtitles(e.Graphics);
  var p=SelectedVisual();if(p==null||!showHandles)return;
  var r=BoundsOf(p);var g=e.Graphics;
  using(var pen=new Pen(cropTarget==p?Color.Gold:mint,2))g.DrawRectangle(pen,r.X,r.Y,r.Width,r.Height);
  foreach(var c in Handles(p,r)){
   g.FillRectangle(Brushes.Black,c.X-6,c.Y-6,12,12);
   g.FillRectangle(Brushes.White,c.X-4,c.Y-4,8,8);
  }
 }
 void CanvasDown(object sender,MouseEventArgs e){
  if(sourceOnly)return;
  deleteTab=null;deleteExtra=null;
  if(e.Button==MouseButtons.Right&&!busy&&movie!=null&&engine!=null&&engine.BaseFrame!=null){
   if(live!=null)PausePlayback();
   var hit=picked!=null&&!picked.VideoRemoved&&picked.Contains(CurrentTime())&&BoundsOf(picked).Contains(e.Location)?picked:
    engine.VisibleLayers(CurrentTime(),CurrentTime()+1).LastOrDefault(q=>BoundsOf(q).Contains(e.Location))??(ManualVideo?null:engine.BaseFrame);
   if(hit==null)return;
   if(SelectedVisual()!=hit)PickSource(hit.Item,hit==engine.BaseFrame?null:hit);
   showHandles=true;screen.Invalidate();EventMenu(screen,e.Location,hit.Item,hit,CurrentTime());return;
  }
  if(e.Button!=MouseButtons.Left||movie==null||engine==null||busy)return;
  if(live!=null)Stop();
  var p=SelectedVisual();corner=showHandles?Grip(p,e.Location):-1;
  if(corner<0){
   if(p==null||p==engine.BaseFrame||!BoundsOf(p).Contains(e.Location))p=engine.VisibleLayers(CurrentTime(),CurrentTime()+1).LastOrDefault(c=>BoundsOf(c).Contains(e.Location))??(ManualVideo?null:engine.BaseFrame);
   if(p==null||!BoundsOf(p).Contains(e.Location))return;
  }
  Stop();PickSource(p.Item,p==engine.BaseFrame?null:p);showHandles=true;
  if(p.Motion.Length>0)p.SetPose(p.AtTime(p.Local(CurrentTime())));
  transforming=p;EnsurePreview();
  initial=BoundsOf(p);down=e.Location;screen.Capture=true;screen.Invalidate();
 }
 void CanvasMove(object sender,MouseEventArgs e){
  if(busy||engine==null||movie==null)return;
  var p=transforming;
  if(p==null){
   int grip=showHandles?Grip(SelectedVisual(),e.Location):-1;
   screen.Cursor=grip<0?Cursors.SizeAll:grip>=6?Cursors.SizeNS:grip>=4?Cursors.SizeWE:grip%2==0?Cursors.SizeNWSE:Cursors.SizeNESW;return;
  }
  var oldBounds=BoundsOf(p);
  if(!transformChanged){if(e.X==down.X&&e.Y==down.Y)return;Remember();transformChanged=true;}
  var area=Canvas();
  if(corner<0){
   p.X=(initial.X+e.X-down.X-area.X)/area.Width-p.Left*p.W;
   p.Y=(initial.Y+e.Y-down.Y-area.Y)/area.Height-p.Top*p.H;
   var bb=BoundsOf(p);p.X+=Align(bb.Left,bb.Right,area.Left,area.Right,out guideX)/area.Width;
   p.Y+=Align(bb.Top,bb.Bottom,area.Top,area.Bottom,out guideY)/area.Height;
   if(prefs.Guides)screen.Invalidate();
  }else if(cropTarget==p){
   var raw=RawBounds(p);
   double x=(e.X-raw.X)/raw.Width,y=(e.Y-raw.Y)/raw.Height;
   if(corner==0||corner==3||corner==4)p.Left=Math.Max(0,Math.Min(1-p.Right-.01,x));
   else if(corner==1||corner==2||corner==5)p.Right=Math.Max(0,Math.Min(1-p.Left-.01,1-x));
   if(corner<=1||corner==6)p.Top=Math.Max(0,Math.Min(1-p.Bottom-.01,y));
   else if(corner==2||corner==3||corner==7)p.Bottom=Math.Max(0,Math.Min(1-p.Top-.01,1-y));
  }else{
   var fixedCorner=Corners(initial)[(corner+2)%4];
   bool left=corner==0||corner==3,top=corner<=1;
   double dx=(e.X-down.X)*(left?-1:1),dy=(e.Y-down.Y)*(top?-1:1);
   double fw=1-p.Left-p.Right,fh=1-p.Top-p.Bottom;
   double max=10*Math.Min(area.Width*fw/initial.Width,area.Height*fh/initial.Height);
   double factor=Math.Min(max,Math.Max(18/Math.Max(initial.Width,initial.Height),1+(dx*initial.Width+dy*initial.Height)/(initial.Width*initial.Width+initial.Height*initial.Height)));
   p.W=initial.Width*factor/area.Width/fw;p.H=initial.Height*factor/area.Height/fh;
   p.X=(fixedCorner.X-area.Left)/area.Width-(left?1-p.Right:p.Left)*p.W;
   p.Y=(fixedCorner.Y-area.Top)/area.Height-(top?1-p.Bottom:p.Top)*p.H;
  }
  p.Clamp();var damage=Rectangle.Ceiling(RectangleF.Union(oldBounds,BoundsOf(p)));damage.Inflate(12,12);screen.Invalidate(damage);
 }
 bool transformChanged;
 void FinishTransform(){
  guideX=guideY=-1;screen.Invalidate();
  if(transforming==null)return;
  if(transformChanged&&transforming.Motion.Length>0)transforming.CapturePose(transforming.Local(CurrentTime()));
  holdTransform=transformChanged;transformChanged=false;
  ReleaseBackdrop();transforming=null;screen.Capture=false;ShowStill(CurrentTime());screen.Invalidate();
 }
 void SetupLayers(){
  strip.Paint+=DrawStrip;strip.Paint+=SnapGuide;wave.Paint+=SnapGuide;audioRows.Paint+=SnapGuide;strip.MouseDown+=LaneDown;strip.MouseMove+=LaneMove;
  strip.MouseUp+=delegate{FinishSlide();};strip.MouseCaptureChanged+=delegate{if(!strip.Capture)FinishSlide();};
  strip.MouseWheel+=delegate(object o,MouseEventArgs e){if(e.X<Gutter&&visualCount>1){visualScroll+=Math.Sign(e.Delta);Arrange();return;}if(!busy&&engine!=null&&sliding==null)ZoomBy(e.Delta>0?.5:2,e.X);};
  screen.Ready=DragReady;screen.Fast=g=>DrawHandles(screen,new PaintEventArgs(g,screen.ClientRectangle));
  screen.Paint+=DrawHandles;screen.MouseDown+=CanvasDown;screen.MouseMove+=CanvasMove;
  screen.MouseUp+=delegate{FinishTransform();};screen.MouseCaptureChanged+=delegate{if(!screen.Capture)FinishTransform();};
  hints.SetToolTip(strip,"Drag a top triangle to fade. Drag the side to trim. Ctrl-drag the side for speed. Shift-drag to mark a range. Alt bypasses snapping. Click T1 / 6 to cycle waveforms.");
  hints.SetToolTip(screen,"Drag to reposition. Use a corner to resize. Right-click for Crop, then drag a side or corner.");
 }
}
