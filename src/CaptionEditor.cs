using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

sealed class CueList162:ListBox{
 public Action Scrolled;
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(Scrolled!=null&&(m.Msg==0x115||m.Msg==0x20a||m.Msg==0x100||m.Msg==0x197||m.Msg==0x186))Scrolled();
 }
}
partial class Studio {
 Button subtitleButton;
 CaptionCue[][] visibleCues=new CaptionCue[0][];
 void RefreshCaptions(){
  visibleCues=engine==null?new CaptionCue[0][]:engine.VisibleCaptions().ToArray();
  screen.Invalidate();
 }
 static void PaintWords(Graphics g,RectangleF area,CaptionStyle s,string text,int hot=-1,int alpha=255){
  if(area.Height<=0||String.IsNullOrWhiteSpace(text))return;
  var state=g.Save();
  try{
   g.SetClip(area,CombineMode.Intersect);g.SmoothingMode=SmoothingMode.AntiAlias;
   float scale=area.Height/1080f;
   var style=(s.Bold?FontStyle.Bold:FontStyle.Regular)|(s.Italic?FontStyle.Italic:FontStyle.Regular);
   using(var font=new Font(s.Face,Math.Max(1,s.Size),style,GraphicsUnit.Pixel))
   using(var family=font.FontFamily)
   using(var path=new GraphicsPath()){
    float em=scale*s.Size*family.GetEmHeight(style)/family.GetLineSpacing(style);
    using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
     path.AddString(text,family,(int)style,em,new PointF(area.Left+area.Width*s.X/100,area.Top+area.Height*s.Y/100),format);
    if(s.Outline>0)using(var line=new Pen(Color.FromArgb(alpha,Color.FromArgb(s.Edge)),2*s.Outline*scale){LineJoin=LineJoin.Round})g.DrawPath(line,path);
    using(var fill=new SolidBrush(Color.FromArgb(alpha,Color.FromArgb(s.Ink))))g.FillPath(fill,path);
    if(hot>=0){
     var tokens=text.Split(' ');
     if(hot<tokens.Length&&tokens[hot].Length>0){
      int first=tokens.Take(hot).Sum(x=>x.Length+1);
      using(var scaled=new Font(family,em,style,GraphicsUnit.Pixel))
      using(var measure=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
       measure.SetMeasurableCharacterRanges(new[]{new CharacterRange(first,tokens[hot].Length)});
       var target=new RectangleF(area.X+area.Width*s.X/100-area.Width,area.Y+area.Height*s.Y/100-area.Height,2*area.Width,2*area.Height);
       using(var region=g.MeasureCharacterRanges(text,scaled,target,measure)[0])
       using(var brush=new SolidBrush(Color.FromArgb(alpha,Color.FromArgb(s.HighlightInk)))){
        g.SetClip(region,CombineMode.Intersect);g.FillPath(brush,path);
       }
      }
     }
    }
   }
  }catch(ArgumentException){}finally{g.Restore(state);}
 }
 void DrawSubtitles(Graphics g){
  if(movie==null||engine==null||live!=null&&(lastMode!="edited"||live.InsertionOffset(live.Position)>0))return;
  int time=CurrentTime();
  PaintLanes(g,visibleCues,time);
 }
 void PaintLanes(Graphics g,IEnumerable<CaptionCue[]> lanes,int time){
  foreach(var lane in lanes){
   int l=0,h=lane.Length;
   while(l<h){int m=(h+l)/2;if(lane[m].A<=time)l=m+1;else h=m;}
   if(l>0&&lane[l-1].B>time)PaintRun(g,Canvas(),lane[l-1],time);
  }
 }
 void EditSubtitles(){
  if(busy||engine==null||movie==null)return;
  if(inBundle)movie.Duration=engine.duration=engine.ProjectEnd;
  if(live!=null)PausePlayback();
  var draft=json.Deserialize<List<CaptionTrack>>(json.Serialize(engine.Captions));
  using(var box=Popup("Subtitles"))
  using(var animation=new Timer{Interval=45})
  using(var tick=new Timer{Interval=150})
  using(var delay=new Timer{Interval=140}){
   box.FormBorderStyle=FormBorderStyle.FixedDialog;box.MaximizeBox=false;box.MinimizeBox=false;
   box.ClientSize=new Size(976,624);box.AutoScaleMode=AutoScaleMode.None;
   Action<Control,int,int,int,int> add=(c,x,y,w,h)=>{c.SetBounds(x,y,w,h);box.Controls.Add(c);};
   Action<string,int,int,int> label=(name,x,y,w)=>add(new Label{Text=name,ForeColor=dim,TextAlign=ContentAlignment.MiddleLeft},x,y,w,23);
   Func<string,int,int,int,Button> button=(name,x,y,w)=>{var b=new ActionButton{Text=name,BackColor=panel,ForeColor=Color.White};add(b,x,y,w,32);return b;};
   Func<int,int,int,ComboBox> combo=(x,y,w)=>{var c=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};add(c,x,y,w,28);return c;};
   Func<string,int,int,int,CheckBox> checkBox=(name,x,y,w)=>{var c=new CutOption{Text=name};add(c,x,y,w,26);return c;};
   Func<int,int,int,int,int,NumericUpDown> number=(x,y,w,min,max)=>{var c=new NumericUpDown{Minimum=min,Maximum=max,BorderStyle=BorderStyle.FixedSingle};add(c,x,y,w,26);return c;};
   label("TRACK AND LANGUAGE",18,10,208);var track=combo(18,36,212);

   label("WORDS PER CUE",240,10,126);var group=combo(240,36,122);
   group.Items.AddRange(new[]{"1 word","Up to 2","Up to 3","Up to 4","Up to 5","Up to 6"});
   var generate=button("Generate",374,32,102);
   var enabled=checkBox("Show on video",18,71,140);
   var reveal=checkBox("Reveal words",160,71,140);
   var dictionary=button("Vocabulary…",326,69,150);
   var identify=checkBox("Detect speakers",18,107,151);
   var expected=combo(171,108,136);expected.Items.AddRange(new[]{"Auto","2 speakers","3 speakers","4 speakers","5 speakers","6 speakers"});
   var speaker=combo(319,108,157);speaker.Items.Add("Track style");for(int k=1;k<=6;k++)speaker.Items.Add("Speaker "+k);
   var hints140=new ToolTip();box.Disposed+=delegate{hints140.Dispose();};
   hints140.SetToolTip(identify,"Group voices locally on this track when you generate subtitles. Leave off for a single speaker.");
   hints140.SetToolTip(speaker,"Assign the selected cue to a speaker and edit that speaker’s style.");
   hints140.SetToolTip(expected,"Choose how many voices are on this track, or let KollCut estimate.");
   var rows=new CueList162{BackColor=panel,ForeColor=Color.White,BorderStyle=BorderStyle.None,IntegralHeight=false,Font=new Font("Segoe UI",10)};
   var viewport=new Panel{BackColor=panel};add(viewport,18,144,442,246);
   viewport.Controls.Add(rows);rows.SetBounds(0,0,442+SystemInformation.VerticalScrollBarWidth+3,246);
   var rail=new Rail(true){AccessibleName="Scroll captions"};add(rail,460,144,18,246);
   bool scrolling=false;
   Action scroll=delegate{
    if(scrolling||!rows.IsHandleCreated||rows.IsDisposed)return;
    scrolling=true;
    try{
     rail.Maximum=Math.Max(0,rows.Items.Count-1);rail.LargeChange=Math.Max(1,rows.ClientSize.Height/Math.Max(1,rows.ItemHeight));
     rail.Visible=rows.Items.Count>rail.LargeChange;rail.Value=Math.Max(0,rows.TopIndex);
    }finally{scrolling=false;}
   };
   rows.Scrolled=scroll;rail.ValueChanged+=delegate{if(!scrolling&&rows.Items.Count>0)rows.TopIndex=rail.Value;};
   box.Shown+=delegate{scroll();};
   var plus=button("+ Add cue",18,400,104);var remove=button("Remove",130,400,91);
   label("Start (s)",232,394,95);label("End (s)",360,394,90);
   var start=number(232,418,112,0,18001);var end=number(360,418,116,0,18001);
   start.DecimalPlaces=end.DecimalPlaces=3;start.Increment=end.Increment=.01m;
   label("CAPTION TEXT",18,450,160);
   var solo=checkBox("Move only this sentence",255,447,222);
   hints140.SetToolTip(solo,"Drag in the preview to position only the selected caption. Uncheck to return it to the track position.");
   var words=new TextBox{Multiline=true,MaxLength=500,Font=new Font("Segoe UI",12),BorderStyle=BorderStyle.FixedSingle,ScrollBars=ScrollBars.None};
   add(words,18,476,458,82);
   label("PREVIEW    /    Drag to position",496,10,276);
   var preview=new WavePanel{BackColor=Color.Black,Cursor=Cursors.SizeAll};add(preview,496,38,462,209);
   var individual=checkBox("Custom style for this cue",496,308,232);
   var highlight=checkBox("Highlight word",496,259,135);
   var hotColor=button("Highlight color",633,255,149);
   var motion=combo(792,258,166);motion.Items.AddRange(new[]{"No animation","Fade in","Pop in","Rise in"});
   var presets=button("Style presets…",805,528,153);
   var scope=new Label{ForeColor=dim,TextAlign=ContentAlignment.MiddleLeft};add(scope,496,528,304,32);
   var reset=button("Center bottom",818,306,140);
   label("FONT",496,348,205);label("SIZE",802,348,70);label("OUTLINE",884,348,78);
   var face=combo(496,374,294);
   foreach(var f in FontFamily.Families)using(f){if(f.IsStyleAvailable(FontStyle.Regular))face.Items.Add(f.Name);}
   var size=number(802,374,72,8,300);var edge=number(884,374,74,0,30);
   var bold=checkBox("Bold",496,419,73);var italic=checkBox("Italic",575,419,74);
   var color=button("Text color",652,414,136);var border=button("Outline color",798,414,160);
   label("Horizontal %",496,461,100);label("Vertical %",654,461,97);
   var px=number(496,488,140,0,100);var py=number(654,488,140,0,100);
   var srt=button("Export SRT ▾",553,575,142);
   var note=new Label{ForeColor=mint,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};add(note,18,568,523,46);
   var cancel=button("Cancel",706,575,104);var apply=button("Apply subtitles",820,575,138);
   
   CaptionTrack lane=null;CaptionCue cue=null;bool sync=false,working=false;
   Bitmap frame=null;int revision=0;var asset=main;int at=CurrentTime();
   Func<CaptionStyle> style=()=>cue!=null&&cue.Style!=null?cue.Style:lane.SpeakerStyle(cue==null?0:cue.Speaker);
   var sample=System.Diagnostics.Stopwatch.StartNew();
   animation.Tick+=delegate{if(!working&&lane!=null&&(style().Highlight||style().Motion!=0||lane.Reveal))preview.Invalidate();};animation.Start();
   Func<RectangleF> area=()=>{
    float ratio=Math.Min(preview.Width/(float)movie.CanvasW,preview.Height/(float)movie.CanvasH);
    float w=movie.CanvasW*ratio,h=movie.CanvasH*ratio;
    return new RectangleF((preview.Width-w)/2,(preview.Height-h)/2,w,h);
   };
   preview.Paint+=delegate(object o,PaintEventArgs e){
    if(lane==null)return;var r=area();
    if(frame!=null)e.Graphics.DrawImage(frame,r);
    string wordSample=cue==null?"Your subtitles":words.Text;
    int pos=(int)(sample.ElapsedMilliseconds%Math.Max(1700,wordSample.Split(' ').Length*360+500));
    if(cue!=null)foreach(var other in draft.Where(t=>t!=lane&&t.Enabled&&t.Track==lane.Track)){
     int lo=0,hi=other.Cues.Count;
     while(lo<hi){int mid=(lo+hi)/2;if(other.Cues[mid].A<=cue.A)lo=mid+1;else hi=mid;}
     var hit=lo>0&&other.Cues[lo-1].B>cue.A?other.Cues[lo-1]:null;
     if(hit!=null)PaintRun(e.Graphics,r,SampleCue(hit.Text,hit.Positioned(hit.Style??other.SpeakerStyle(hit.Speaker)),other.Reveal,pos),pos);
    }
    PaintRun(e.Graphics,r,SampleCue(wordSample,cue==null?style():cue.Positioned(style()),lane.Reveal,pos),pos);
   };
   delay.Tick+=async delegate{
    delay.Stop();int id=revision;int ms=cue==null?at:cue.A;
    try{
     var current=engine;
     var next=await Task.Run(()=>inBundle?BundleStill(current,ms):ReadStill(asset,ms,640));
     if(id!=revision||box.IsDisposed||!box.Visible){if(next!=null)next.Dispose();return;}
     if(frame!=null)frame.Dispose();frame=next;preview.Invalidate();
    }catch(Exception){if(id==revision&&!box.IsDisposed)note.Text="Frame unavailable. You can still edit the caption.";}
   };
   Action showStyle=delegate{
    sync=true;var s=cue==null?style():cue.Positioned(style());solo.Enabled=cue!=null;solo.Checked=cue!=null&&cue.PositionX.HasValue&&cue.PositionY.HasValue;
    face.SelectedItem=s.Face;size.Value=s.Size;edge.Value=s.Outline;
    bold.Checked=s.Bold;italic.Checked=s.Italic;px.Value=s.X;py.Value=s.Y;
    individual.Checked=cue!=null&&cue.Style!=null;
    speaker.Enabled=cue!=null;speaker.SelectedIndex=cue==null?0:cue.Speaker;
    scope.Text="Editing  ·  "+(individual.Checked?"This cue":cue!=null&&cue.Speaker>0?"Speaker "+cue.Speaker:"Track "+(lane.Track+1));
    highlight.Checked=s.Highlight;hotColor.BackColor=Color.FromArgb(s.HighlightInk);motion.SelectedIndex=Math.Max(0,Math.Min(3,s.Motion));sample.Restart();
    color.BackColor=Color.FromArgb(s.Ink);border.BackColor=Color.FromArgb(s.Edge);
    foreach(var b in new[]{color,border,hotColor}){((ActionButton)b).Swatch=true;b.ForeColor=Color.White;}
    sync=false;preview.Invalidate();
   };
   Action select=delegate{
    sync=true;cue=rows.SelectedItem as CaptionCue;
    individual.Enabled=remove.Enabled=words.Enabled=start.Enabled=end.Enabled=cue!=null;
    words.Text=cue==null?"":cue.Text;start.Value=cue==null?0:cue.A/1000m;end.Value=cue==null?0:cue.B/1000m;
    showStyle();revision++;delay.Stop();delay.Start();
   };
   Action<int> fill=index=>{
    sync=true;rows.BeginUpdate();rows.Items.Clear();rows.Items.AddRange(lane.Cues.ToArray());
    rows.SelectedIndex=Math.Min(index,rows.Items.Count-1);rows.EndUpdate();sync=false;scroll();select();
    note.Text=lane.Cues.Count==0?"Choose words per cue and Generate, or add a cue at the playhead.":lane.Cues.Count+(lane.Cues.Count==1?" cue":" cues")+"   ·   Source time. Cuts and muted audio are hidden in the edited video.";
    if(engine.Muted.Contains(lane.Track)||movie.Roles[lane.Track]==Role.Exclude)note.Text="This track is muted. Unmute it to show its subtitles in the video.";
   };
   var options=button("Languages ▾",790,3,168);
   var lanes=new List<CaptionTrack>();
   var strip160=new FlowLayoutPanel{AutoScroll=false,WrapContents=false,BackColor=ink};
   int tabStart=0;
   foreach(Control c in box.Controls)c.Top+=45;
   box.ClientSize=new Size(976,Math.Min(674,Screen.FromControl(this).WorkingArea.Height-48));box.AutoScroll=true;
   add(strip160,14,7,640,34);options.SetBounds(791,7,170,32);
   var prevTab=button("‹",656,7,32);var nextTab=button("›",692,7,32);
   var trash=button("",742,7,38);trash.AccessibleName="Delete subtitles";
   hints140.SetToolTip(trash,"Delete the selected subtitle track");
   ((ActionButton)trash).Glyph="\u0006";
   Theme(box);apply.BackColor=generate.BackColor=mint;apply.ForeColor=generate.ForeColor=ink;
   Action<CaptionTrack> rebuild=null;
   Action tabs=delegate{
    strip160.SuspendLayout();
    while(strip160.Controls.Count>0)strip160.Controls[0].Dispose();
    var visibleTabs=draft.Where(t=>t.Track==lane.Track).ToList();
    tabStart=Math.Max(0,Math.Min(tabStart,visibleTabs.Count-4));
    prevTab.Visible=nextTab.Visible=visibleTabs.Count>4;prevTab.Enabled=tabStart>0;nextTab.Enabled=tabStart+4<visibleTabs.Count;
    trash.Enabled=lane.Additional||lane.Cues.Count>0;
    foreach(var row in visibleTabs.Skip(tabStart).Take(4)){
     var targetLane=row;
     var chip=new ActionButton{Text=Lingua.Name(row.Lang)+(row.Additional?"":"  ·  Original"),Width=155,Height=32,Margin=new Padding(1,0,4,0),BackColor=row==lane?mint:panel,ForeColor=row==lane?ink:Color.White,Cursor=Cursors.Hand,Tag=row};
     strip160.Controls.Add(chip);hints140.SetToolTip(chip,"Drag to reorder the stack. The leftmost language appears on top.");
     chip.MouseUp+=delegate(object sender,MouseEventArgs ev){
      if(ev.Button!=MouseButtons.Left)return;
      var pt=strip160.PointToClient(chip.PointToScreen(ev.Location));
      var hit=strip160.GetChildAtPoint(pt);if(hit==null)return;
      var dest=hit.Tag as CaptionTrack;if(dest==null)return;
      box.BeginInvoke(new Action(delegate{
       if(box.IsDisposed||working||!draft.Contains(targetLane)||!draft.Contains(dest))return;
       if(dest!=targetLane){
        int to=draft.IndexOf(dest);draft.Remove(targetLane);draft.Insert(to,targetLane);
        dest.Stack=targetLane.Stack=true;
        try{Subtitle160.Layout(draft,targetLane.Track);}catch(Exception ex){note.Text=ex.Message;}
        rebuild(targetLane);
       }else track.SelectedIndex=lanes.IndexOf(targetLane);
      }));
     };
    }
    strip160.ResumeLayout();
   };
   prevTab.Click+=delegate{tabStart--;tabs();};nextTab.Click+=delegate{tabStart++;tabs();};
   rebuild=chosen=>{
    lanes.Clear();track.Items.Clear();
    foreach(var item in draft){
     lanes.Add(item);track.Items.Add("T"+(item.Track+1)+"   "+Lingua.Name(item.Lang)+(item.Additional?"   ·   Added":"   ·   Original"));
    }
    track.SelectedIndex=lanes.IndexOf(chosen);
   };
   Action layout=delegate{
    try{Subtitle160.Layout(draft,lane.Track);preview.Invalidate();}
    catch(Exception ex){note.Text=ex.Message;}
   };
   trash.Click+=delegate{
    if(working||lane==null)return;
    if(MessageBox.Show(box,"Delete all "+Lingua.Name(lane.Lang)+" subtitles in this tab? Other languages and audio will stay.","Delete subtitles",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    var activeLane=lane;
    if(activeLane.Additional)draft.Remove(activeLane);else activeLane.Cues.Clear();
    var next=draft.First(t=>t.Track==activeLane.Track&&!t.Additional);
    rebuild(next);layout();showStyle();
   };
   options.Click+=delegate{
    var menu=StyledMenu();
    var translate=new ToolStripMenuItem("Add translation"){Enabled=lane.Cues.Count>0};
    var load=new ToolStripMenuItem("Import SRT (source times)");
    foreach(var entry in new[]{translate,load}){
     menu.Items.Add(entry);
     foreach(var code in Lingua.Load().Enabled.Where(x=>Lingua.Codes.Contains(x)&&x!="auto")){
      string language=code;bool importing=entry==load;
      var item=new ToolStripMenuItem(Lingua.Name(language));entry.DropDownItems.Add(item);
      for(int k=0;k<3;k++){
       int where=k;
       item.DropDownItems.Add(new[]{"Stack above","Stack below","Custom position"}[k],null,async delegate{
        try{
         var original=draft.FirstOrDefault(t=>t.Track==lane.Track&&!t.Additional&&t.Cues.Count>0);
         var basis=importing||original==null?lane:original;
         var newLane=await AddLanguage(box,basis,language,importing,where);if(newLane==null)return;
         draft.Insert(draft.IndexOf(lane)+(where==0?0:1),newLane);
         rebuild(newLane);layout();showStyle();
         note.Text=importing?"Imported using original recording times.":"Review the translation before applying. Cue times are linked.";
        }catch(Exception ex){MessageBox.Show(box,ex.Message,"Subtitles");}
       });
      }
     }
    }
    var order=new ToolStripMenuItem("Layout presets");menu.Items.Add(order);
    foreach(bool saving in new[]{true,false}){
     bool write=saving;
     order.DropDownItems.Add(write?"Save layout preset…":"Load layout preset…",null,delegate{
      try{StackPreset(box,draft,lane.Track,write);rebuild(lane);layout();showStyle();}catch(Exception ex){note.Text=ex.Message;}
     });
    }
    menu.Items.Add("Mask words from language settings",null,delegate{
     Subtitle160.Mask(lane,Lingua.Load().Get(lane.Lang).Block);fill(rows.SelectedIndex);
    });
    menu.Items.Add("Language settings…",null,delegate{LanguagePanel(box);});
    StyleLanguages(menu);
    menu.Closed+=delegate{box.BeginInvoke(new Action(menu.Dispose));};menu.Show(options,0,options.Height);
   };
   track.SelectedIndexChanged+=delegate{
    int i=track.SelectedIndex;if(i<0||i>=lanes.Count)return;lane=lanes[i];generate.Enabled=!lane.Additional;
    int tabIndex=draft.Where(t=>t.Track==lane.Track).ToList().IndexOf(lane);
    if(tabIndex<tabStart||tabIndex>=tabStart+4)tabStart=Math.Max(0,tabIndex-3);
    tabs();
    identify.Checked=lane.Identify;expected.SelectedIndex=Math.Max(0,lane.Expected-1);expected.Enabled=identify.Checked;
    enabled.Checked=lane.Enabled;reveal.Checked=lane.Reveal;group.SelectedIndex=lane.Group-1;
    fill(Math.Max(0,lane.Cues.FindIndex(x=>x.B>at)));
   };
   identify.CheckedChanged+=delegate{lane.Identify=identify.Checked;expected.Enabled=identify.Checked;};
   expected.SelectedIndexChanged+=delegate{lane.Expected=expected.SelectedIndex==0?0:expected.SelectedIndex+1;};
   speaker.SelectedIndexChanged+=delegate{
    if(sync||cue==null||speaker.SelectedIndex<0)return;
    cue.Speaker=speaker.SelectedIndex;int index=rows.SelectedIndex;sync=true;rows.Items[index]=cue;rows.SelectedIndex=index;showStyle();
   };
   dictionary.Click+=delegate{LibraryDialog(box,null);note.Text="Choose Generate to use vocabulary changes.";};
   presets.Click+=delegate{
    var chosen=LibraryDialog(box,style());if(chosen==null)return;
    if(cue!=null&&cue.Style!=null)cue.Style=chosen;
    else if(cue!=null&&cue.Speaker>0)lane.Voices[cue.Speaker.ToString()]=chosen;
    else lane.Style=chosen;
    showStyle();
   };
   srt.Click+=delegate{
    var menu=StyledMenu();
    menu.Items.Add("Selected language",null,delegate{SaveSrt(box,new[]{lane},note);});
    menu.Items.Add("All visible tracks",null,delegate{SaveSrt(box,draft,note);});
    foreach(ToolStripItem command in menu.Items)command.Padding=new Padding(10,6,12,6);
    menu.Closed+=delegate{box.BeginInvoke(new Action(menu.Dispose));};menu.Show(srt,0,srt.Height);
   };
   rows.SelectedIndexChanged+=delegate{if(!sync)select();};
   reveal.CheckedChanged+=delegate{lane.Reveal=reveal.Checked;};enabled.CheckedChanged+=delegate{lane.Enabled=enabled.Checked;layout();};
   individual.CheckedChanged+=delegate{if(!sync&&cue!=null){cue.Style=individual.Checked?lane.SpeakerStyle(cue.Speaker).Copy():null;showStyle();}};
   solo.CheckedChanged+=delegate{
    if(sync||cue==null)return;
    cue.PositionX=solo.Checked?(int?)px.Value:null;cue.PositionY=solo.Checked?(int?)py.Value:null;
    showStyle();
   };
   EventHandler update=delegate(object o,EventArgs args){
    if(sync||lane==null)return;var s=style();
    if(o==py||o==px){
     if(solo.Checked&&cue!=null){cue.PositionX=(int)px.Value;cue.PositionY=(int)py.Value;}
     else{lane.Stack=false;s.X=(int)px.Value;s.Y=(int)py.Value;}
     preview.Invalidate();return;
    }
    s.Face=face.SelectedItem as string??"Segoe UI";s.Size=(int)size.Value;s.Outline=(int)edge.Value;
    s.Highlight=highlight.Checked;s.Motion=motion.SelectedIndex;sample.Restart();
    s.Bold=bold.Checked;s.Italic=italic.Checked;if(lane.Stack)layout();preview.Invalidate();
   };
   highlight.CheckedChanged+=update;motion.SelectedIndexChanged+=update;
   face.SelectedIndexChanged+=update;size.ValueChanged+=update;edge.ValueChanged+=update;bold.CheckedChanged+=update;italic.CheckedChanged+=update;px.ValueChanged+=update;py.ValueChanged+=update;
   reset.Click+=delegate{px.Value=50;py.Value=83;};
   MouseEventHandler place=delegate(object o,MouseEventArgs e){
    if(e.Button!=MouseButtons.Left)return;var r=area();
    px.Value=Math.Min(100,Math.Max(0,(int)Math.Round((e.X-r.X)*100/r.Width)));
    py.Value=Math.Min(100,Math.Max(0,(int)Math.Round((e.Y-r.Y)*100/r.Height)));
   };
   preview.MouseDown+=place;preview.MouseMove+=place;
   EventHandler tint=delegate(object o,EventArgs e){
    using(var d=new ColorDialog{FullOpen=true,Color=((Button)o).BackColor}){
     if(d.ShowDialog(box)!=DialogResult.OK)return;
     if(o==hotColor)style().HighlightInk=d.Color.ToArgb();else if(o==color)style().Ink=d.Color.ToArgb();else style().Edge=d.Color.ToArgb();showStyle();
    }
   };
   hotColor.Click+=tint;color.Click+=tint;border.Click+=tint;
   EventHandler edit=delegate(object o,EventArgs e){
    if(sync||cue==null)return;
    if(o==words){
     cue.Text=words.Text;var pieces=words.Text.Split(new[]{' ','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
     if(cue.Parts!=null&&pieces.Length==cue.Parts.Length&&!words.Text.Contains("\n"))for(int i=0;i<pieces.Length;i++)cue.Parts[i].Text=pieces[i];
     else cue.Parts=null;
    }
    else{cue.A=(int)(start.Value*1000);cue.B=(int)(end.Value*1000);Subtitle160.Sync(draft,lane,cue,cue.A,cue.B);cue.Parts=null;revision++;delay.Stop();delay.Start();}
    sync=true;int index=rows.SelectedIndex;rows.Items[index]=cue;rows.SelectedIndex=index;sync=false;preview.Invalidate();
   };
   start.ValueChanged+=edit;end.ValueChanged+=edit;words.TextChanged+=edit;
   remove.Click+=delegate{int index=rows.SelectedIndex;lane.Cues.Remove(cue);trash.Enabled=lane.Additional||lane.Cues.Count>0;fill(index);};
   plus.Click+=delegate{
    int a=at;
    foreach(var c in lane.Cues.OrderBy(x=>x.A))if(c.A<=a&&c.B>a)a=c.B;
    int b=lane.Cues.Where(c=>c.A>a).Select(c=>c.A).DefaultIfEmpty(movie.Duration).Min();
    if(b<=a){note.Text="No space here. Shorten an existing cue first.";return;}
    var item=new CaptionCue{A=a,B=Math.Min(a+1600,b),Text="New caption"};lane.Cues.Add(item);trash.Enabled=true;
    lane.Cues.Sort((x,y)=>x.A.CompareTo(y.A));fill(lane.Cues.IndexOf(item));words.Focus();words.SelectAll();
   };
   tick.Tick+=delegate{var j=engine.Job;if(j!=null)note.Text=j.Name+(j.Percent<0?"…":"   "+j.Percent+"%");};
   generate.Click+=async delegate{
    if(working||lane.Additional||lane.Cues.Count>0&&MessageBox.Show(box,"Replace this track’s captions and individual styling?","Regenerate subtitles",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    int i=lane.Track;var task=engine.Job=new MediaJob();working=true;
    var blocked=box.Controls.Cast<Control>().Where(c=>c.Enabled&&c!=cancel&&c!=note).ToList();
    foreach(var c in blocked)c.Enabled=false;
    tick.Start();engine.RecognitionWarning="";
    try{
     SpeechWord[] timing;string scriptText=script.Text;int count=group.SelectedIndex+1;
     if(inBundle)timing=null;
     else if(!engine.Timings.TryGetValue(i,out timing)){
      timing=await Task.Run(()=>engine.RecognizeTrack(i));task.Check();
      engine.Timings[i]=timing;engine.Words[i]=String.Join(" ",Engine.LocalSpell(timing,scriptText,movie.Language(i)).Select(x=>x.Text));
     }
     task.NextStage("Grouping words");
     var cues=await Task.Run(()=>inBundle?engine.CaptionMix(scriptText,count,lane.Identify,lane.Expected):engine.GenerateCues(i,timing,scriptText,count,lane.Identify,lane.Expected));
     task.Check();lane.Lang=movie.Language(i);lane.Group=count;lane.Cues=cues;enabled.Checked=true;rebuild(lane);layout();
     fill(Math.Max(0,cues.FindIndex(x=>x.B>at)));
     if(lane.Identify)note.Text=cues.Select(c=>c.Speaker).Distinct().Count()+" speaker groups. Use the speaker menu to correct a cue.";
     if(cues.Count==0)note.Text="No speech found on this track.";
     if(engine.RecognitionWarning!="")note.Text=engine.RecognitionWarning;
    }catch(OperationCanceledException){note.Text="Generation cancelled.";}
    catch(Exception ex){note.Text=ex.Message;}
    finally{
     tick.Stop();working=false;engine.Job=null;
     foreach(var c in blocked)c.Enabled=true;select();
    }
   };
   cancel.Click+=delegate{if(working)engine.Job.Cancelled=true;else box.Close();};
   box.FormClosing+=delegate(object o,FormClosingEventArgs e){if(working){engine.Job.Cancelled=true;e.Cancel=true;}};
   apply.Click+=delegate{
    foreach(var t in draft){
     t.Cues.Sort((x,y)=>x.A.CompareTo(y.A));int last=0;
     foreach(var c in t.Cues){
      if(c.A<last||c.A>=c.B||c.B>movie.Duration||String.IsNullOrWhiteSpace(c.Text)){
       track.SelectedIndex=lanes.IndexOf(t);fill(t.Cues.IndexOf(c));note.Text="Check the text and times. Cues on one track must fit without overlapping.";return;
      }
      last=c.B;
     }
    }
    try{foreach(int i in movie.Tracks)Subtitle160.Layout(draft,i);}catch(Exception ex){note.Text=ex.Message;return;}
    box.DialogResult=DialogResult.OK;
   };
   foreach(int i in movie.Tracks)if(!draft.Any(t=>t.Track==i&&!t.Additional))draft.Add(new CaptionTrack{Track=i,Lang=movie.Language(i),Style=new CaptionStyle{Y=Math.Max(10,83-12*i)}});
   if(draft.Count==0)return;
   rebuild(draft.FirstOrDefault(t=>!t.Additional&&movie.Roles[t.Track]==Role.Follow)??draft[0]);
   if(box.ShowDialog(this)==DialogResult.OK){
    Remember("Edit subtitles");engine.Captions=draft.Where(t=>t.Cues.Count>0).ToList();RefreshCaptions();
    status.Text="Subtitles applied   ·   "+engine.Captions.Sum(t=>t.Cues.Count)+" cues";
   }
   revision++;delay.Stop();if(frame!=null)frame.Dispose();
  }
 }
}
