using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using System.Threading.Tasks;
using System.Media;
using System.Collections.Generic;
using System.Diagnostics;
partial class Studio {
 Movie movie;
 static readonly string[] RenderFormats=new[]{"Lossless archive   ·   HEVC + ALAC, very large files, slower on CPU","High quality   ·   H.264 + AAC, smaller file, CPU","AMD H.264   ·   Fast, compressed, keeps separate audio tracks","AMD HEVC   ·   Very high quality, large file, limited player support","Share MP4   ·   Smaller H.264 file for sharing, fast on GPU, stereo sound"};
 static int RenderIndex(Movie m){return m.Share?4:m.AmdHevc?3:m.Lossless?0:m.Amd?2:1;}
 static void SetRenderFormat(Movie m,int index){
  m.Share=index==4;m.Lossless=m.Share||index==0;m.Amd=index==2;m.AmdHevc=index==3;
 }
 Movie ExportSettings(bool share){
  var output=movie.SaveSettings();
  using(var box=Popup("Render settings")){
   box.MinimumSize=Size.Empty;box.ClientSize=new Size(650,174);box.FormBorderStyle=FormBorderStyle.FixedDialog;
   var info=new Label{Text="MP4    ·    "+movie.CanvasW+" × "+movie.CanvasH+"    ·    "+(movie.OutputRate>0?movie.OutputRate:movie.Fps).ToString("0.###")+" fps",Left=20,Top=16,Width=610,Height=25};
   var format=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList,Left=20,Top=46,Width=610,AccessibleName="Render format"};
   format.Items.AddRange(RenderFormats);format.SelectedIndex=share?4:movie.Share?0:RenderIndex(movie);
   var next=new ActionButton{Text="Choose file…",Left=489,Top=118,Width=141,Height=36,DialogResult=DialogResult.OK,BackColor=mint,ForeColor=ink};
   var cancel=new ActionButton{Text="Cancel",Left=370,Top=118,Width=110,Height=36,DialogResult=DialogResult.Cancel};
   var mix=new CheckBox{Text="Include stereo mix",Left=20,Top=84,Width=310,Checked=movie.Mix};
   Action sync=()=>{mix.Enabled=format.SelectedIndex!=4;mix.Text=mix.Enabled?"Include stereo mix":"Share MP4 includes stereo sound";};
   format.SelectedIndexChanged+=delegate{sync();};sync();
   box.Controls.AddRange(new Control[]{info,format,mix,next,cancel});box.AcceptButton=next;box.CancelButton=cancel;Theme(box);
   if(box.ShowDialog(this)!=DialogResult.OK)return null;
   SetRenderFormat(output,format.SelectedIndex);output.Mix=mix.Checked;
   return output;
  }
 }
 Button tracksButton,muteButton;
 ComboBox target=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};
 List<int> included=new List<int>();

 void SetupMovie(){
  tracksButton=Btn("Audio tracks",850,80,142,delegate{if(active!=null)Configure(active.Media); });

  target.SelectedIndexChanged+=delegate{RevealLane();wave.Invalidate();};

  muteButton=Btn("Mute range",300,590,114,delegate{
   if(selection==null||target.SelectedIndex<0)return;
   if(selection.B-selection.A<10){status.Text="Choose at least 10 ms for a mute.";return;}
   int i=included[target.SelectedIndex];
   InsertManual(new[]{new Cut{Track=i,A=selection.A,B=selection.B,Use=true,Manual=true,Mute=true,Label="Mute T"+(i+1)+"   ·   Manual range"}});
   status.Text="Only track "+(i+1)+" is muted in this range. Video is kept. Undo removes the mute.";
  });

 }
 void MovieControls(){
  bool v=movie!=null,ready=v&&!busy&&engine!=null;
  tracksButton.Enabled=!busy&&active!=null&&active.Media!=null&&active.Media.Roles.Length>0;muteButton.Visible=false;
  target.Enabled=ready;
  muteButton.Enabled=ready&&selection!=null&&target.SelectedIndex>=0&&movie.Roles[Lane]!=Role.Exclude;
  export.Text=v?(movie.Share?"Share MP4":"Export MP4"):"Export WAV";
 }
 class ScanChoice {
  public int Mode,Speed;
  public bool Replace,Laugh,Clip;
  public Action<Studio> Apply;
  public Action Rollback;
 }
 bool AnalysisSetup(Movie m,ScanChoice scan){
  if(m!=null&&m.Roles.Length>0&&!Configure(m,scan))return false;
  FirstImport(null,true,scan);
  return scan.Apply!=null;
 }
 bool Configure(Movie m,ScanChoice scan=null){
  if(m==null)return false;
  using(var box=new EditorDialog{Text="KollCut    /    Audio tracks",BackColor=ink,ForeColor=Color.White,Font=Font,ClientSize=new Size(810,623),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false})
  using(var temp=new Engine()){
   Action<Control,int,int,int,int> add=(c,x,y,w,h)=>{c.SetBounds(x,y,w,h);box.Controls.Add(c);};
   add(new Label{Text="Which tracks should KollCut follow?",Font=new Font("Segoe UI",15,FontStyle.Bold),ForeColor=mint},22,15,755,36);
   add(new Label{Text="Follow voice    Detect mistakes on this track. Other followed voices protect their audio.\nProtect audio    Keep video running while the source plays. Mute mistakes on the voice track.\nKeep synced    Include the audio without detecting mistakes or protecting pauses.\nExclude    Leave out unused tracks or duplicate OBS mixes."},24,59,764,94);
   var rows=new Panel{AutoScroll=true,BackColor=Surface.Tile};add(rows,24,155,762,205);
   var choices=new List<ComboBox>();var languages=new List<ComboBox>();
   var offset=new NumericUpDown{Minimum=0,Maximum=Math.Max(0,m.Duration/1000-1)};
   SoundPlayer sample=null;
   var stop=new ActionButton{Text="Stop",FlatStyle=FlatStyle.Flat};
   stop.Click+=delegate{if(sample!=null)sample.Stop();};
   add(new Label{Text="Listen from (s)"},24,379,113,26);add(offset,139,375,85,27);add(stop,236,373,80,30);
   add(new Label{Text="Protect above (dB)"},332,379,138,26);
   var db=new NumericUpDown{Minimum=-85,Maximum=-15,Value=m.Db};add(db,472,375,68,28);
   add(new Label{Text="Protect gaps (s)"},550,379,126,24);
   var hold=new NumericUpDown{Minimum=.4m,Maximum=10,DecimalPlaces=2,Increment=.1m,Value=m.Hold/1000m};add(hold,680,375,87,28);
   hints.SetToolTip(hold,"Keep pauses this short between sounds on a protected track.");
   foreach(int t in m.Tracks){
    int i=t;
    var role=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};role.Items.AddRange(new[]{"Follow voice","Protect audio","Keep synced","Exclude"});role.SelectedIndex=(int)m.Roles[i];choices.Add(role);
    var btn=new ActionButton{Text="Listen",OnTile=true,FlatStyle=FlatStyle.Flat};
    btn.Click+=delegate{if(sample!=null){sample.Stop();sample.Dispose();}try{sample=new SoundPlayer(temp.Sample(m,i,(int)offset.Value));sample.Play();}catch(Exception ex){Error(ex);}};
    var name=new Label{Text="T"+(i+1)+"    "+m.Names[i],AutoEllipsis=true};
    int stride=Math.Min(48,204/Math.Max(1,m.Roles.Length)),y=i*stride;
    name.SetBounds(10,y+(stride-22)/2,228,23);var language=Lingua.Choice(m.Language(i));language.SetBounds(243,y+(stride-26)/2,181,26);rows.Controls.Add(language);languages.Add(language);hints.SetToolTip(language,"Spoken language for recognition and subtitles. Auto uses multilingual Turbo.");btn.SetBounds(436,y+2,87,stride-4);role.SetBounds(540,y+(stride-26)/2,180,26);
    rows.Controls.AddRange(new Control[]{name,btn,role});
   }
   var mix=new CutOption{Checked=m.Mix,Text="Add a default mix alongside individual tracks (avoid including an existing mix twice)"};
   add(mix,24,415,760,28);
   var format=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};
   format.Items.AddRange(RenderFormats);format.SelectedIndex=RenderIndex(m);
   add(format,24,453,761,32);
   add(new Label{ForeColor=dim,Text="Use separate mic and source tracks. Silence is treated as a pause, even if the picture is moving.\nExcluded tracks can be unmuted. Detection settings apply on the next analysis."},24,496,770,50);
   var ok=new ActionButton{Text="Apply tracks",BackColor=mint,ForeColor=ink,FlatStyle=FlatStyle.Flat};
   var cancel=new ActionButton{Text="Cancel",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
   add(cancel,484,562,128,40);add(ok,625,562,160,40);box.CancelButton=cancel;box.AcceptButton=ok;
   ok.Click+=delegate{
    if(!choices.Any(c=>c.SelectedIndex==0)){MessageBox.Show(box,"Choose at least one Follow voice track.");return;}
    box.DialogResult=DialogResult.OK;
   };
   if(scan!=null){
    box.Text=(scan.Clip?"Analyze Clip":"Analyze for Main")+"    /    Audio tracks";
    ok.Text="Next";
    foreach(Control c in box.Controls)if(c.Top>=415&&c.Top<560)c.Visible=false;
    add(new Label{Text="Next, choose speech recognition, silence and review options.",ForeColor=dim},24,425,755,35);
    cancel.Top=ok.Top=470;box.ClientSize=new Size(810,530);
   }
   Theme(box);
   var result=ImportDialog(box);if(sample!=null){sample.Stop();sample.Dispose();}if(result!=DialogResult.OK)return false;
   var spoken=languages.Select(Lingua.Code).ToArray();if(scan!=null){m.Languages=spoken;m.Roles=choices.Select(c=>(Role)c.SelectedIndex).ToArray();m.Db=(int)db.Value;m.Hold=(int)(hold.Value*1000);return true;}
   if(assets.Any(a=>a.Media==m))Remember("Change audio tracks");
   var previous=m.Roles;
   if(engine!=null&&m==movie)foreach(int i in m.Tracks)if(m.Language(i)!=spoken[i]){engine.Timings.Remove(i);engine.Words.Remove(i);}
   m.Languages=spoken;
   m.Roles=choices.Select(c=>(Role)c.SelectedIndex).ToArray();m.Mix=mix.Checked;m.Db=(int)db.Value;m.Hold=(int)(hold.Value*1000);SetRenderFormat(m,format.SelectedIndex);
   var item=assets.Find(a=>a.Media==m);
   if(item==null)Register(new Asset(m.Path,m,false));
   else{
    for(int i=0;i<previous.Length;i++)if(previous[i]!=m.Roles[i]){item.Mutes.Remove(i);item.Resumed.Remove(i);}
    if(item==main||main==null){Stop();BindMedia(item);InvalidateEdits();}
    Enable();status.Text="Track settings applied. Reanalyze for new detection rules.";
   }
  }
  return true;
 }
}
