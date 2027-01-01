using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

public static class Subtitle160 {
 static int Time(string s){
  var a=s.Replace('.',',').Split(':',',');int m=int.Parse(a[1]),sec=int.Parse(a[2]);
  if(m>59||sec>59)throw new FormatException("Invalid SRT time.");
  return checked(int.Parse(a[0])*3600000+m*60000+sec*1000+int.Parse(a[3]));
 }
 public static List<CaptionCue> Read(string s,int duration){
  var list=new List<CaptionCue>();int last=0;
  foreach(string block in Regex.Split(s.Replace("\r","").Trim(),@"\n[ \t]*\n+")){
   var m=Regex.Match(block,@"^(?:\d+[ \t]*\n)?(\d+:\d\d:\d\d[.,]\d{3})\s*-->\s*(\d+:\d\d:\d\d[.,]\d{3})[^\n]*\n([\s\S]+)$");
   if(!m.Success)throw new FormatException("Invalid SRT block "+(list.Count+1));
   var c=new CaptionCue{A=Time(m.Groups[1].Value),B=Time(m.Groups[2].Value),Text=m.Groups[3].Value.Trim()};
   if(c.A<last||c.A>=c.B||c.B>duration||c.Text.Length==0)throw new FormatException("Check source times or overlap at cue "+(list.Count+1));
   list.Add(c);last=c.B;
  }
  return list;
 }
 public static void Mask(CaptionTrack t,string words){
  var parts=words.Split(',').Select(s=>s.Trim()).Where(s=>s.Length>0).Select(Regex.Escape).ToArray();
  if(parts.Length==0)return;
  var regex=new Regex(@"(?<![\p{L}\p{N}])(?:"+String.Join("|",parts)+@")(?![\p{L}\p{N}])",RegexOptions.IgnoreCase);
  foreach(var c in t.Cues){string s=regex.Replace(c.Text,m=>new string('*',m.Length));if(c.Text!=s){c.Text=s;c.Parts=null;}}
 }
 public static void Sync(List<CaptionTrack> lanes,CaptionTrack active,CaptionCue cue,int a,int b){
  if(String.IsNullOrEmpty(cue.Link))return;
  foreach(var t in lanes.Where(t=>t!=active&&t.Track==active.Track&&t.Linked&&active.Linked)){
   var c=t.Cues.FirstOrDefault(x=>x.Link==cue.Link);
   if(c!=null){c.A=a;c.B=b;c.Parts=null;}
  }
 }
 public static void Layout(List<CaptionTrack> lanes,int track){
  var stack=lanes.Where(t=>t.Track==track&&t.Stack&&t.Enabled&&t.Cues.Count>0).ToArray();
  if(stack.Length==0)return;
  var heights=stack.Select(t=>t.Cues.Max(c=>{
   var s=c.Style??t.SpeakerStyle(c.Speaker);
   return (int)Math.Ceiling((s.Size*(1+c.Text.Count(ch=>ch=='\n'))+s.Outline*2+14)/10.8);
  })).ToArray();
  int y=Math.Max(1,93-heights.Sum());
  if(heights.Sum()>96)throw new InvalidOperationException("The subtitle stack is too tall. Reduce font sizes or use custom positions.");
  for(int n=0;n<stack.Length;n++){
   var t=stack[n];int mid=y+heights[n]/2;
   t.Style.Y=mid;foreach(var s in t.Voices.Values)s.Y=mid;
   foreach(var c in t.Cues)if(c.Style!=null)c.Style.Y=mid;
   y+=heights[n];
  }
 }
}
partial class Studio {
 void StyleLanguages(ToolStrip menu){
  var drop=menu as ToolStripDropDownMenu;
  if(drop!=null&&!(drop is ContextMenuStrip)){
   drop.ShowImageMargin=false;drop.ShowCheckMargin=false;drop.Font=menuFont;
   FitMenu(drop);
  }
  menu.Renderer=new ClipMenuRenderer{TextOnly=true};menu.BackColor=Surface.Tile;menu.ForeColor=Color.White;
  foreach(ToolStripMenuItem item in menu.Items.OfType<ToolStripMenuItem>()){
   item.BackColor=Surface.Tile;item.ForeColor=Color.White;item.Padding=new Padding(8,5,8,5);
   if(item.HasDropDownItems)StyleLanguages(item.DropDown);
  }
 }
 async Task<CaptionTrack> AddLanguage(Form parent,CaptionTrack source,string target,bool import,int where){
  var lane=new CaptionTrack{Track=source.Track,Lang=target,Additional=true,Stack=where!=2,Linked=!import,Style=source.Style.Copy()};
  if(import){
   using(var file=new OpenFileDialog{Title="Import SRT using original recording times",Filter="SubRip (*.srt)|*.srt"}){
    if(file.ShowDialog(parent)!=DialogResult.OK)return null;
    lane.Cues=Subtitle160.Read(File.ReadAllText(file.FileName),movie.Duration);
   }
  }else{
   if(source.Cues.Count==0)throw new Exception("Generate or import captions first.");
   if(!Translator.Ready){LanguagePanel(parent);if(!Translator.Ready)return null;}
   using(var wait=Popup("Translate locally"))
   using(var token=new CancellationTokenSource()){
    wait.ClientSize=new Size(440,135);wait.FormBorderStyle=FormBorderStyle.FixedDialog;wait.ControlBox=false;
    var state=new Label{Left=20,Top=20,Width=400,Height=44,Text="Preparing translation…"};
    var cancel=new ActionButton{Text="Cancel",Left=292,Top=80,Width=125,Height=34};
    wait.Controls.AddRange(new Control[]{state,cancel});Theme(wait);
    cancel.Click+=delegate{token.Cancel();cancel.Enabled=false;};
    Exception failure=null;bool done=false;
    wait.FormClosing+=delegate(object o,FormClosingEventArgs e){if(!done){e.Cancel=true;token.Cancel();}};
    wait.Shown+=async delegate{
     try{var progress=new Progress<string>(s=>state.Text=s);
      lane.Cues=await Task.Run(()=>Translator.Translate(source.Cues,target,progress,token.Token));
     }catch(Exception e){failure=e;}finally{done=true;wait.Close();}
    };
    wait.ShowDialog(parent);
    if(token.IsCancellationRequested)return null;if(failure!=null)throw failure;
   }
   for(int i=0;i<source.Cues.Count;i++){
    var c=source.Cues[i];if(String.IsNullOrEmpty(c.Link))c.Link=Guid.NewGuid().ToString("N");lane.Cues[i].Link=c.Link;
   }
   source.Linked=true;
  }
  if(where!=2&&source.Cues.Count>0)source.Stack=true;
  if(where==2)lane.Style.Y=15;
  return await Task.FromResult(lane);
 }
 void StackPreset(Form parent,List<CaptionTrack> draft,int track,bool save){
  var stack=draft.Where(t=>t.Track==track&&t.Cues.Count>0).ToList();
  if(stack.Count==0)return;
  using(FileDialog f=save?(FileDialog)new SaveFileDialog():new OpenFileDialog()){
   f.Filter="KollCut subtitle layout|*.kclayout";f.DefaultExt="kclayout";
   if(f.ShowDialog(parent)!=DialogResult.OK)return;
   if(save){
    var layout=stack.Select(t=>new CaptionTrack{Lang=t.Lang,Additional=t.Additional,Style=t.Style,Stack=t.Stack,Reveal=t.Reveal,Voices=t.Voices}).ToList();
    File.WriteAllText(f.FileName,json.Serialize(layout));return;
   }
   var saved=json.Deserialize<List<CaptionTrack>>(File.ReadAllText(f.FileName));
   if(saved==null||saved.Any(t=>t==null||!ValidStyle(t.Style)||t.Voices==null||t.Voices.Values.Any(s=>!ValidStyle(s))))throw new Exception("Invalid layout.");
   foreach(var t in saved){
    var match=stack.FirstOrDefault(x=>x.Lang==t.Lang&&x.Additional==t.Additional);
    if(match==null)continue;stack.Remove(match);draft.Remove(match);draft.Add(match);
    match.Style=t.Style;match.Stack=t.Stack;match.Reveal=t.Reveal;match.Voices=t.Voices;
   }
  }
 }
}
