using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio {
 WavePanel songs=new WavePanel(),inserts=new WavePanel();
 Addition dragExtra,dragPreview,expanded;
 int extraX,songEdge;
 void SplitSong(Addition item,int source){
  if(item==null||!item.Music||!engine.Extras.Contains(item))return;
  int split=SongTime(item,source)-item.At;
  if(split<1||split>=item.Length){status.Text="Place the playhead inside the selected music clip.";return;}
  ChangeExtra(delegate{
   var right=item.Copy();right.At+=split;right.Offset+=split;right.Length-=split;item.Length=split;
   engine.Extras.Add(right);deleteExtra=right;
  });
 }
 int SnapSong(Addition item,int at,int length){
  if(!prefs.Snapping||(ModifierKeys&Keys.Alt)!=0)return at;
  var points=engine.Extras.Where(z=>z.Music&&z!=item).SelectMany(z=>new[]{ConvertSong(z.At,z,item),ConvertSong(z.At+z.Length,z,item)}).Concat(new[]{0,SongTime(item,ProjectEnd)});
  if(prefs.SnapPlayhead)points=points.Concat(new[]{SongTime(item,CurrentTime())});
  if(prefs.SnapClips)points=points.Concat(placements.SelectMany(p=>new[]{SongTime(item,p.At),SongTime(item,p.End)}));
  if(prefs.SnapCuts)points=points.Concat(NearbyCuts(musicMap.Source(at,Continuous(item))).Concat(NearbyCuts(musicMap.Source(at+length,Continuous(item)))).Select(t=>SongTime(item,t)));
  int best=(int)(prefs.SnapPixels*(double)spanMs/PlotWidth)+1,answer=at;
  foreach(int t in points){
   int d=Math.Abs(t-at);if(d<best){best=d;answer=t;}
   d=Math.Abs(t-at-length);if(d<best){best=d;answer=t-length;}
  }
  return answer;
 }
 bool songRange;int songPoint;
 void MusicRange(Addition song,int first,int last){
  int a=Math.Max(song.At,Math.Min(first,last)),b=Math.Min(song.At+song.Length,Math.Max(first,last));
  if(b-a<20)return;
  ChangeExtra(delegate{
   if(a>song.At){var left=song.Copy();left.Length=a-song.At;engine.Extras.Add(left);}
   if(b<song.At+song.Length){var right=song.Copy();right.Length-=b-song.At;right.Offset+=b-song.At;right.At=b;engine.Extras.Add(right);}
   song.Offset+=a-song.At;song.At=a;song.Length=b-a;song.Muted=!song.Muted;
  });
 }
 int songScroll;
 readonly Dictionary<int,int> songHeights=new Dictionary<int,int>();
 int SongHeight(int row){int n;return songHeights.TryGetValue(row,out n)?n:musicHeight;}
 int SongTop(int n){
  int count=SongRows;if(n<0)return -128;if(n>count)return songs.Height+1;
  int free=Math.Max(0,songs.Height-28*count);
  int sum=0,before=0;for(int j=0;j<count;j++){sum+=SongHeight(songScroll+j)-27;if(j<n)before=sum;}
  return 28*n+free*before/Math.Max(1,sum);
 }
 int SongIndex(int y){for(int i=1;i<SongRows;i++)if(y<SongTop(i))return songScroll+i-1;return songScroll+SongRows-1;}
 int SongCount{get{return HasExtras?1+engine.Extras.Where(x=>x.Music).Select(x=>x.MusicRow).DefaultIfEmpty(0).Max():1;}}
 int SongRows{get{return Math.Max(1,Math.Min(SongCount,songs.Height/28));}}
 int musicHeight=34,resizeY,initialMusic;
 bool sizingSong;
 bool HasExtras{get{return !sourceOnly&&engine!=null&&movie!=null;}}
 bool HasInserts{get{return HasExtras&&engine.Extras.Any(x=>!x.Music);}}
 int FinalTime(int source){return SongTime(null,source);}
 int MusicSource(int pos,bool final=false){return musicMap.Source(pos,final||engine.ConformMusic);}
 void SetupLanes(){
  Controls.AddRange(new Control[]{songs,inserts});
  foreach(var lane in new[]{songs,inserts}){
   lane.BackColor=panel;lane.Cursor=Cursors.Hand;
   lane.Paint+=PaintExtra;lane.MouseDown+=ExtraDown;
   lane.MouseMove+=delegate(object sender,MouseEventArgs e){
    if(dragExtra==null||!lane.Capture||busy||Math.Abs(e.X-extraX)<4&&dragPreview==null)return;
    if(songRange){songPoint=e.X;lane.Invalidate();return;}
    var x=dragExtra;dragPreview=x.Copy();
    int from=TimeAt(extraX),to=TimeAt(e.X);
    int delta=x.Music?SongTime(x,to)-SongTime(x,from):to-from;
    int pos=Math.Max(0,Math.Min((x.Music?SongTime(x,ProjectEnd):ProjectEnd)-1,x.At+delta));
    if(x.Music&&songEdge!=0){
     if(songEdge<0){
      int shift=Math.Min(x.Length-1,Math.Max(-Math.Min(x.At,x.Offset),SnapSong(x,x.At+delta,0)-x.At));
      dragPreview.At+=shift;dragPreview.Offset+=shift;dragPreview.Length-=shift;
     }else dragPreview.Length=Math.Max(1,Math.Min(x.Duration-x.Offset,SnapSong(x,x.At+x.Length+delta,0)-x.At));
     lane.Invalidate();return;
    }
    if(x.Music)pos=Math.Max(0,Math.Min(SongTime(x,ProjectEnd)-1,SnapSong(x,pos,x.Length)));
    if(!x.Music&&(ModifierKeys&Keys.Alt)==0){
     int snap=NearbyCuts(pos).Concat(new[]{CurrentTime()}).OrderBy(t=>Math.Abs(t-pos)).First();
     if(snap<ProjectEnd&&Math.Abs(Pixel(pos)-Pixel(snap))<=8)pos=snap;
    }
    dragPreview.At=pos;range.Text=Clock(pos);lane.Invalidate();
   };
   lane.MouseUp+=delegate{
    if(dragExtra==null)return;
    var x=dragExtra;var ghost=dragPreview;dragExtra=dragPreview=null;lane.Capture=false;
    if(songRange){songRange=false;MusicRange(x,SongTime(x,TimeAt(extraX)),SongTime(x,TimeAt(songPoint)));return;}
    if(ghost!=null){if(ghost.At!=x.At||ghost.Length!=x.Length)ChangeExtra(delegate{x.At=ghost.At;x.Offset=ghost.Offset;x.Length=ghost.Length;});}
    else if(x.Music){MoveHead(resumeAt=Math.Min(ProjectEnd-1,TimeAt(extraX)));ShowStill(resumeAt);songs.Invalidate();}
    else{SeekLane(Math.Min(ProjectEnd-1,TimeAt(extraX)));inserts.Invalidate();}
   };
   lane.MouseCaptureChanged+=delegate{if(!lane.Capture&&dragExtra!=null){dragExtra=dragPreview=null;songRange=false;lane.Invalidate();}};
   lane.MouseWheel+=delegate(object o,MouseEventArgs e){if(lane==songs&&e.X<Gutter&&SongCount>SongRows){songScroll=Math.Max(0,Math.Min(SongCount-SongRows,songScroll-Math.Sign(e.Delta)));songs.Invalidate();return;}if(!busy&&HasExtras)ZoomBy(e.Delta>0?.5:2,e.X);};
  }
  songs.MouseMove+=delegate(object o,MouseEventArgs e){
   bool trim=HasExtras&&engine.Extras.Where(x=>x.Music).Select(ExtraRect).Any(r=>r.Contains(e.Location)&&(e.X-r.Left<7||r.Right-e.X<7));
   songs.Cursor=e.Y<5||sizingSong?Cursors.SizeNS:trim?Cursors.SizeWE:Cursors.Hand;
   if(sizingSong){songHeights.Clear();musicHeight=Math.Max(30,Math.Min(110,initialMusic+resizeY-Cursor.Position.Y));Arrange();}
  };
  songs.MouseUp+=delegate{sizingSong=false;songs.Capture=false;};
  songs.MouseCaptureChanged+=delegate{if(!songs.Capture)sizingSong=false;};
  hints.SetToolTip(songs,"Select a song and use Conform to keep it continuous across cuts. Shift-drag to mute or restore a range. Drag edges to trim. Right-click to edit. S splits at the playhead. Drag the top edge to resize.");
  hints.SetToolTip(inserts,"Click to seek. Drag an insert to move it. Right-click to edit.");
  hints.SetToolTip(wave,"Drag to select. Right-click to insert a video, cut or mute. Scroll to zoom at the pointer.");
  strip.Invalidated+=delegate(object sender,InvalidateEventArgs e){
   if(songs.IsDisposed||!HasExtras)return;
   if(e.InvalidRect.Width<=6){
    songs.Invalidate(new Rectangle(e.InvalidRect.X,0,e.InvalidRect.Width,songs.Height));
    if(inserts.Visible)inserts.Invalidate(new Rectangle(e.InvalidRect.X,0,e.InvalidRect.Width,inserts.Height));
   }else{songs.Invalidate();inserts.Invalidate();}
  };
 }
 Rectangle ExtraRect(Addition x){
  int left=(int)Pixel(x.Music?musicMap.Source(x.At,Continuous(x)):x.At);
  int right=x.Music?(int)Pixel(musicMap.Source(x.At+x.Length,Continuous(x),false)):left+124;
  int row=x.MusicRow-songScroll;int height=x.Music?SongTop(row+1)-SongTop(row):32;
  if(x.Music&&(row<0||row>=SongRows))return Rectangle.Empty;
  return new Rectangle(left,4+(x.Music?SongTop(row):0),Math.Max(9,right-left),height-7);
 }
 void PaintExtra(object sender,PaintEventArgs e){
  if(!HasExtras||spanMs<=0||clockMap==null)return;
  bool music=sender==songs;var lane=(WavePanel)sender;var g=e.Graphics;
  var tint=music?Color.FromArgb(188,163,251):Color.FromArgb(249,194,108);
  var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
  int count=music?SongRows:1,h=music?lane.Height/count:32;
  for(int n=0;n<count;n++){
   int top=music?SongTop(n):0;if(music)h=SongTop(n+1)-top;
   TextRenderer.DrawText(g,music?"+  Music "+(songScroll+n+1):"+  Insert video",Font,new Rectangle(10,top,Gutter-14,h),tint,flags);
   if(!music||engine.Extras.Any(x=>x.Music))Trash(g,top+h/2);
   if(music){
    int id=songScroll+n;GainButton(g,top+h/2,engine.RowGain(id));var btn=TrackAction(top+h/2);
    Surface.Box(g,btn,ink,5,Surface.Edge);
    TextRenderer.DrawText(g,engine.RowMuted(id)?"Unmute":"Mute",Font,btn,tint,flags|TextFormatFlags.HorizontalCenter);
   }
   g.DrawLine(Pens.Black,0,top,lane.Width,top);
  }
  g.DrawLine(Pens.Black,0,0,lane.Width,0);
  if(!music&&expanded!=null&&engine.Extras.Contains(expanded)){
   var x=expanded;
   using(var fill=new SolidBrush(Color.FromArgb(52,48,40)))g.FillRectangle(fill,0,32,lane.Width,35);
   TextRenderer.DrawText(g,"▶  Play       Trim & volume",Font,new Rectangle(10,32,Gutter-12,32),tint,flags);
   TextRenderer.DrawText(g,(x.Name??Path.GetFileName(x.File))+"      "+Clock(x.Offset)+" – "+Clock(x.Offset+x.Length)+"     ·     "+(x.Muted?"Muted":x.Db+" dB"),Font,new Rectangle(Gutter,32,lane.Width-Gutter-100,32),Color.White,flags);
   TextRenderer.DrawText(g,"Remove",Font,new Rectangle(lane.Width-83,32,80,32),Color.LightPink,flags);
  }
  var state=g.Save();g.SetClip(new Rectangle(Gutter,0,lane.Width-Gutter,lane.Height),System.Drawing.Drawing2D.CombineMode.Intersect);
  if(music&&!engine.Extras.Any(x=>x.Music))TextRenderer.DrawText(g,"Add background music",Font,new Rectangle(Gutter+8,0,lane.Width-Gutter-10,lane.Height),dim,flags);
  var quiet=music?engine.MusicMask():null;
  foreach(var sourceItem in engine.Extras.Where(q=>q.Music==music)){
   var x=sourceItem==dragExtra&&dragPreview!=null?dragPreview:sourceItem;
   var r=ExtraRect(x);if(r.Top>=lane.Height||r.Bottom<0||r.Right<Gutter||r.Left>=lane.Width)continue;
   var c=sourceItem==deleteExtra?mint:x.Muted?dim:tint;
   Surface.Box(g,r,Color.FromArgb(47,c),4,c);
   if(music){
    DrawSong(g,x,r,quiet);
    if(x.Muted||engine.RowMuted(x.MusicRow))using(var blue=new SolidBrush(Color.FromArgb(110,44,125,223)))g.FillRectangle(blue,r);
    if(songRange&&x==dragExtra)g.FillRectangle(Brushes.SteelBlue,Rectangle.Intersect(r,new Rectangle(Math.Min(extraX,songPoint),r.Top,Math.Abs(extraX-songPoint),r.Height)));
   }
   g.DrawLine(Pens.White,r.Left+1,r.Top,r.Left+1,r.Bottom);
   var inner=Rectangle.Intersect(r,new Rectangle(Gutter,0,lane.Width-Gutter,lane.Height));inner.Inflate(-6,0);
   if(inner.Width>12)TextRenderer.DrawText(g,(x.Muted?"Muted":music?(Continuous(x)?"↔  ":"")+x.Db+" dB":"▶ "+DurationLabel(x.Length))+"   "+(x.Name??Path.GetFileNameWithoutExtension(x.File))+(music?(Continuous(x)?"   ·   Conformed":"   ·   Follows skips"):""),Font,inner,c,flags|TextFormatFlags.PreserveGraphicsClipping);
  }

  g.Restore(state);
 }
 void ExtraDown(object sender,MouseEventArgs e){
  if(!HasExtras||busy)return;
  bool music=sender==songs;
  if(e.X>=Gutter&&StartScrub((Control)sender,e,false))return;
  deleteTab=null;deleteExtra=null;RefreshConform();
  if(music&&e.Y<5&&e.Button==MouseButtons.Left){resizeY=Cursor.Position.Y;initialMusic=musicHeight;sizingSong=songs.Capture=true;return;}
  if(!music&&e.Y>=32&&expanded!=null&&engine.Extras.Contains(expanded)){
   var x=expanded;
   if(e.X<80)PlayFrom("edited",x.At,ProjectEnd);
   else if(e.X>=inserts.Width-90)ChangeExtra(delegate{engine.Extras.Remove(x);expanded=null;});
   else EditExtra(x);
   return;
  }
  if(!music&&e.Button==MouseButtons.Left&&Bin(16).Contains(e.Location)){DeleteExtraRow(false,0);return;}
  int time=e.X<Gutter?(music?0:CurrentTime()):Math.Min(ProjectEnd-1,TimeAt(e.X));
  var hits=engine.Extras.Where(x=>x.Music==music&&e.X>=Gutter&&ExtraRect(x).Contains(e.Location)).Reverse().ToList();
  int row=music?SongIndex(e.Y):0;
  if(music&&e.X<Gutter&&e.Button==MouseButtons.Left){
   int mid=(SongTop(row-songScroll)+SongTop(row-songScroll+1))/2;
   if(Bin(mid).Contains(e.Location)&&engine.Extras.Any(x=>x.Music)){DeleteExtraRow(true,row);return;}
   if(GainRect(mid).Contains(e.Location)){SongPanel(row);return;}
   if(TrackAction(mid).Contains(e.Location)){ChangeExtra(delegate{engine.RowMix(row,engine.RowGain(row),!engine.RowMuted(row));});return;}
  }
  if(music&&e.X<Gutter&&engine.Extras.Any(x=>x.Music)){
   int after=NextSongTime(row);
   NewMenu();Option("Add at playhead",delegate{AddExtra(true,CurrentTime(),-1,row);});
   if(after<FinalTime(ProjectEnd))Option("Append after last song",delegate{AddExtra(true,0,after,row);});
   Option("Add separate music track…",delegate{AddExtra(true,CurrentTime(),-1,SongCount);});

   popup.Show(songs,e.Location);return;
  }
  if(e.X>=Gutter){if(picked!=null)PickSource(main,null);SingleSelection();ClearMainSelection();marked=null;}
  if(e.Button==MouseButtons.Left){
   if(hits.Count>0){
    if(music)Stop();inserts.Invalidate();
    deleteExtra=dragExtra=hits[0];RefreshConform();extraX=songPoint=e.X;songRange=music&&(ModifierKeys&Keys.Shift)!=0;
    var bounds=ExtraRect(dragExtra);
    songEdge=music&&bounds.Width>16?(e.X-bounds.Left<7?-1:bounds.Right-e.X<7?1:0):0;
    ((Control)sender).Capture=true;songs.Invalidate();
   }else if(music&&e.X>=Gutter){Stop();MoveHead(resumeAt=time);ShowStill(time);songs.Invalidate();}
   else if(!music&&e.X>=Gutter){SeekLane(time);inserts.Invalidate();}
   else if(music||e.X<122)AddExtra(music,time,-1,row);
   return;
  }
  NewMenu();
  var item=hits.FirstOrDefault();
  if(item==null)Option(music?"Add music here…":"Insert video here…",delegate{AddExtra(music,time,-1,row);});
  else{
   deleteExtra=item;RefreshConform();songs.Invalidate();
   if(!music&&item.Bundle!=null)Option("Edit insert…",async delegate{await EditBundle(null,item);});
   Option(music?"Edit music…":item.Bundle==null?"Edit insert…":"Trim and volume…",delegate{EditExtra(item);});
   if(music&&!ManualVideo)Option(Continuous(item)?"Unconform music from Main":"Conform music to Main",delegate{ToggleSong(item);});
   if(!music)Option((item.DuckMusic?"✓  ":"")+"Mute music during this clip",delegate{ChangeExtra(delegate{item.DuckMusic=!item.DuckMusic;item.LowerMusic=false;});});
   if(!music)Option((item.LowerMusic?"✓  ":"")+"Lower music during clip (−12 dB)",delegate{ChangeExtra(delegate{item.LowerMusic=!item.LowerMusic;item.DuckMusic=false;});});
   if(!item.Silent)Option(item.Muted?"Unmute segment":"Mute segment",delegate{ChangeExtra(delegate{item.Muted=!item.Muted;});});
   if(music&&item.At+item.Length<SongTime(item,ProjectEnd)){
    Option("Repeat once",delegate{ChangeExtra(delegate{var copy=item.Copy();copy.At+=item.Length;engine.Extras.Add(copy);});});
   }
   Option(music?"Remove music segment":"Remove insert",delegate{deleteExtra=item;DeleteMedia();});
   if(music){
    int split=SongTime(item,time)-item.At;
    if(split>0&&split<item.Length)Option("Split music here",delegate{SplitSong(item,time);});
    if(item.At+item.Length<SongTime(item,ProjectEnd))Option("Add next song…",delegate{AddExtra(true,0,ConvertSong(item.At+item.Length,item,null),item.MusicRow);});
   }
  }
  ShowActions((Control)sender,e.Location);
 }
 void ChangeExtra(Action action){
  Stop();Remember();action();RefreshConform();if(!engine.Extras.Contains(expanded))expanded=null;UpdateSummary();Arrange();strip.Invalidate();
  status.Text="Timeline updated    ·    Ctrl+Z to undo";
 }
 void AddExtra(bool music,int time,int exact=-1,int musicRow=0){
  if(inBundle&&!music)return;
  if(!HasExtras||busy)return;
  Stop();
  string file=Choose(music?"Music|*.mp3;*.wav;*.flac;*.m4a;*.ogg":"Video|*.mp4;*.mov;*.mkv;*.webm");
  if(file==null)return;
  try{
   var m=music?null:Movie.Read(file);
   int length=music?Engine.MediaLength(file):m.Duration;
   if(length<50)throw new IOException("Unable to read media duration.");
   var x=new Addition{MusicRow=musicRow,Continuous=music&&engine.ConformMusic,Music=music,File=file,Duration=length,Length=length,At=exact>=0?exact:music?FinalTime(time):time,Silent=!music&&m.Roles.Length==0,Db=music?-18:0};
   ChangeExtra(delegate{engine.Extras.Add(x);});if(music){songScroll=Math.Max(0,musicRow-SongRows+1);songs.Invalidate();}
  }catch(Exception ex){Error(ex);}
 }
 void EditExtra(Addition x){
  Stop();
  using(var box=new Form{Text=x.Music?"Edit music":"Edit insert",ClientSize=new Size(466,258),BackColor=ink,ForeColor=Color.White,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   var name=new Label{Text=Path.GetFileName(x.File),ForeColor=mint,AutoEllipsis=true};name.SetBounds(18,16,430,23);box.Controls.Add(name);
   var fields=new List<NumericUpDown>();
   int row=0;
   foreach(string title in new[]{x.Music?(Continuous(x)?"Start in final video (s)":"Start before cuts (s)"):"Insert at source time (s)","Trim start (s)","Trim end (s)","Volume (dB)"}){
    var label=new Label{Text=title};label.SetBounds(18,49+row*36,224,26);
    var n=new NumericUpDown{Minimum=row==3?-60:0,Maximum=row==3?12:2147483,DecimalPlaces=row==3?0:3,Increment=row==3?1:.1m,Value=new[]{x.At/1000m,x.Offset/1000m,(x.Offset+x.Length)/1000m,x.Db}[row]};
    n.SetBounds(265,45+row*36,180,28);fields.Add(n);box.Controls.AddRange(new Control[]{label,n});row++;
   }
   var no=new ActionButton{Text="Cancel",DialogResult=DialogResult.Cancel};no.SetBounds(240,205,96,34);
   var yes=new ActionButton{Text="Apply",BackColor=mint,ForeColor=ink};yes.SetBounds(346,205,100,34);
   var mute=new CutOption{Text=x.Silent?"No audio":"Mute",Checked=x.Muted,Enabled=!x.Silent};mute.SetBounds(18,207,150,30);
   box.Controls.AddRange(new Control[]{mute,no,yes});box.AcceptButton=yes;box.CancelButton=no;Theme(box);
   yes.Click+=delegate{
    int at=(int)(fields[0].Value*1000),a=(int)(fields[1].Value*1000),b=(int)(fields[2].Value*1000);
    if(x.Bundle!=null&&(a<x.Bundle.DirectStart||b>x.Bundle.DirectStart+BundleLength(x.Bundle))){MessageBox.Show(box,"Keep the trim inside the inserted clip. Open Edit insert to change the layers.");return;}
    if(b-a<50||b>x.Duration||at>=(x.Music?SongTime(x,ProjectEnd):ProjectEnd)){
     MessageBox.Show(box,"Choose a start within the timeline and a trim range of at least 0.05 seconds within the file.");return;
    }
    ChangeExtra(delegate{x.At=at;x.Offset=a;x.Length=b-a;x.Db=(int)fields[3].Value;x.Muted=mute.Checked;});
    box.DialogResult=DialogResult.OK;
   };
   box.ShowDialog(this);
  }
 }
}
