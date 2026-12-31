using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

public partial class Engine {
 public bool ManualLoad,NoSilence,NoSounds,NoRetakes;
}
partial class Studio {
 bool noSilence,noSounds,noRetakes;
 class Seconds:NumericUpDown {
  protected override void UpdateEditText(){Text=(Value/1000m).ToString("0.00#");}
  protected override void ValidateEditText(){UserEdit=false;decimal d;if(decimal.TryParse(Text,out d))Value=Math.Max(Minimum,Math.Min(Maximum,Math.Round(d*1000)));UserEdit=false;UpdateEditText();}
 }
 Action CaptureDetection(){
  bool voice=speech.Checked,quiet=noSilence,noise=noSounds,takes=noRetakes;
  decimal db=threshold.Value,min=gap.Value,keep=pause.Value;
  int reviewMode=mode.SelectedIndex;
  return delegate{
   speech.Checked=voice;noSilence=quiet;noSounds=noise;noRetakes=takes;
   threshold.Value=db;gap.Value=min;pause.Value=keep;mode.SelectedIndex=reviewMode;
  };
 }
 void FirstImport(Asset previous,bool settings=false,ScanChoice scan=null){
  if(!settings&&(engine!=null||active==null||active==previous||!active.CanAnalyze))return;
  using(var box=Popup("Start editing")){
   box.MinimumSize=Size.Empty;box.ClientSize=new Size(500,550);box.FormBorderStyle=FormBorderStyle.FixedDialog;box.MaximizeBox=false;
   Action<Control,int,int,int> add=(c,x,y,w)=>{c.SetBounds(x,y,w,c is Label&&(y==79||y==321)?21:32);box.Controls.Add(c);};
   var auto=new RadioButton{Text="Automatic editing",Checked=true};var manual=new RadioButton{Text="Manual editing"};
   add(auto,22,12,215);add(manual,254,12,216);
   var info=new Label{ForeColor=dim};add(info,22,46,465);
   add(new Label{Text="Cut decisions",ForeColor=dim},22,79,218);
   add(new Label{Text="Speech model",ForeColor=dim},254,79,218);
   var behavior=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};behavior.Items.AddRange(mode.Items.Cast<object>().ToArray());behavior.SelectedIndex=mode.SelectedIndex;
   var model=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};model.Items.AddRange(new[]{"Large v3 Turbo","Small English"});model.SelectedIndex=Engine.FastEnglish?1:0;
   add(behavior,22,101,218);add(model,254,101,218);
   var silent=new CutOption{Text="Remove quiet gaps",Checked=!noSilence};
   var words=new CutOption{Text="Recognize speech",Checked=speech.Checked};
   var takes=new CutOption{Text="Repeated takes",Checked=!noRetakes};
   var noises=new CutOption{Text="Fillers and vocal noises",Checked=!noSounds};
   add(silent,22,142,215);add(words,254,142,215);add(takes,254,176,215);add(noises,254,210,215);
   var fields=new NumericUpDown[3];int i=0;
   foreach(var f in new[]{threshold,gap,pause}){
    var n=new NumericUpDown{DecimalPlaces=i==0?0:3,Increment=i==0?1:.05m};decimal scale=i==0?1:1000;n.Minimum=f.Minimum/scale;n.Maximum=f.Maximum/scale;n.Value=f.Value/scale;
    fields[i]=n;add(new Label{Text=new[]{"Quiet below (dB)","Shortest gap (s)","Pause to keep (s)"}[i],ForeColor=dim},22+i*154,248,150);add(n,22+i*154,280,140);i++;
   }
   add(new Label{Text="Analysis speed",ForeColor=dim},22,321,190);
   var perf=AnalysisChoice(Engine.AnalysisMode);add(perf,22,344,190);
   var perfHint=PerformanceHint(perf);add(perfHint,220,344,258);perfHint.Height=62;
   var laugh=new CutOption{Text="Remove laughter",Checked=Engine.RemoveLaugh};add(laugh,22,176,210);
   var remember=new CutOption{Text="Remember these defaults"};add(remember,22,414,300);
   var pathPref=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Import12.json");
   try{if(!settings&&File.Exists(pathPref)){
    var p=json.Deserialize<int[]>(File.ReadAllText(pathPref));if(p!=null){manual.Checked=p[0]==1;behavior.SelectedIndex=p[1];model.SelectedIndex=p[2];silent.Checked=p[3]>0;words.Checked=p[4]>0;takes.Checked=p[5]>0;noises.Checked=p[6]>0;fields[0].Value=p[7];fields[1].Value=p[8]/1000m;fields[2].Value=p[9]/1000m;remember.Checked=true;}
   }}catch(Exception){info.Text="Using session defaults.";}
   var ok=new ActionButton{BackColor=mint,ForeColor=ink};var cancel=new ActionButton{Text="Cancel",DialogResult=DialogResult.Cancel};
   add(cancel,204,487,114);add(ok,330,487,142);box.CancelButton=cancel;
   string title=scan==null?"Detection settings":scan.Clip?"Analyze Clip":"Analyze for Main";
   var replace=new CutOption{Text="Override my cuts",Visible=scan!=null};
   box.AcceptButton=ok;
   add(replace,22,414,205);
   if(settings){
    auto.Visible=manual.Visible=false;box.Text=title;
    add(new Label{Text=title,ForeColor=mint,Font=new Font("Segoe UI",13,FontStyle.Bold)},22,14,450);
    if(scan!=null)remember.Visible=false;
   }
   Action refresh=delegate{
    info.Text=scan!=null?(replace.Checked?"Replace earlier decisions with a fresh analysis.":"Keep manual cuts and reviewed decisions. Refresh automatic cuts."):settings?"Choose settings for the next analysis.":auto.Checked?"Choose what to detect before the first analysis.":"Load waveforms only. Choose Analyze later to suggest cuts.";
    ok.Text=settings?(scan==null?"Apply settings":title):manual.Checked?"Start editing":"Analyze";
    bool on=!manual.Checked;
    silent.Enabled=words.Enabled=behavior.Enabled=perf.Enabled=on;
    foreach(var field in fields)field.Enabled=on&&silent.Checked;
    takes.Enabled=noises.Enabled=model.Enabled=on&&words.Checked;laugh.Enabled=noises.Checked&&words.Checked&&on;
   };
   replace.CheckedChanged+=delegate{refresh();};silent.CheckedChanged+=delegate{refresh();};
   noises.CheckedChanged+=delegate{refresh();};manual.CheckedChanged+=delegate{refresh();};words.CheckedChanged+=delegate{refresh();};refresh();
   if(sourceOnly)remember.Visible=false;
   ok.Click+=delegate{if(!manual.Checked&&silent.Checked&&fields[2].Value>=fields[1].Value){info.Text="Keep less than the shortest gap.";return;}box.DialogResult=DialogResult.OK;};
   Theme(box);
   if(ImportDialog(box)!=DialogResult.OK){
    if(settings)return;
    assets.Remove(active);active=previous;path=null;movie=null;Stop();SetPicture(null);if(previous!=null&&previous.CanAnalyze)BindMedia(previous);else source.Text="Import a recording";Enable();Arrange();tabs.Invalidate();return;
   }
   if(scan!=null){
    scan.Rollback=CaptureDetection();
    scan.Mode=behavior.SelectedIndex;scan.Speed=perf.SelectedIndex;scan.Laugh=laugh.Checked;scan.Replace=replace.Checked;
    bool fast=model.SelectedIndex==1,recognize=words.Checked,quiet=silent.Checked,noise=noises.Checked,repeat=takes.Checked;
    decimal db=fields[0].Value,min=fields[1].Value*1000,keep=fields[2].Value*1000;
    scan.Apply=target=>{
     Engine.AnalysisMode=scan.Speed;Engine.RemoveLaugh=scan.Laugh;Engine.FastEnglish=fast;
     target.speech.Checked=recognize;target.noSilence=!quiet;target.noSounds=!noise;target.noRetakes=!repeat;
     target.threshold.Value=db;target.gap.Value=min;target.pause.Value=keep;
     target.mode.SelectedIndex=scan.Mode;
    };
    return;
   }
   Engine.AnalysisMode=perf.SelectedIndex;Engine.RemoveLaugh=laugh.Checked;
   mode.SelectedIndex=behavior.SelectedIndex;Engine.FastEnglish=model.SelectedIndex==1;speech.Checked=words.Checked;noSilence=!silent.Checked;noSounds=!noises.Checked;noRetakes=!takes.Checked;
   threshold.Value=fields[0].Value;gap.Value=fields[1].Value*1000;pause.Value=fields[2].Value*1000;
   try{if(remember.Checked){Directory.CreateDirectory(Path.GetDirectoryName(pathPref));prefs.AnalysisMode=perf.SelectedIndex;prefs.RemoveLaugh=laugh.Checked;WriteData(prefFile,json.Serialize(prefs));WriteData(pathPref,json.Serialize(new[]{manual.Checked?1:0,mode.SelectedIndex,model.SelectedIndex,noSilence?0:1,words.Checked?1:0,noRetakes?0:1,noSounds?0:1,(int)threshold.Value,(int)gap.Value,(int)pause.Value}));}
    else if(!settings&&File.Exists(pathPref))WriteData(pathPref,"null");
   }catch(IOException){status.Text="Preferences unavailable.";}catch(UnauthorizedAccessException){}
   if(settings)return;
   Analyze(manual.Checked?(object)"manual":null,EventArgs.Empty);
  }
 }
}
