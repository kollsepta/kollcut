using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio {
 CaptionStyle LibraryDialog(Form owner,CaptionStyle current){
  using(var box=Popup(current==null?"Custom vocabulary":"Subtitle style presets")){
   box.StartPosition=FormStartPosition.CenterParent;box.FormBorderStyle=FormBorderStyle.FixedDialog;
   box.MinimizeBox=box.MaximizeBox=false;box.ClientSize=new Size(508,364);
   var data=CaptionLibrary.Read();CaptionStyle chosen=null;
   var info=new Label{ForeColor=dim};info.SetBounds(18,16,472,56);box.Controls.Add(info);
   Func<string,int,int,Button> button=(name,x,w)=>{
    var b=new ActionButton{Text=name,BackColor=panel,ForeColor=Color.White};b.SetBounds(x,310,w,35);box.Controls.Add(b);return b;
   };
   var cancel=button("Close",18,89);cancel.Click+=delegate{box.Close();};
   var save=button(current==null?"Save vocabulary":"Save preset",198,142);
   if(current==null){
    info.Text="One name per line, or write a correction like  end field = Endfield.\\nUse up to six words on the left. Applies to future subtitle generation and transcription on this computer.".Replace("\\n",Environment.NewLine);
    var input=new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,MaxLength=50000,Text=data.Vocabulary};
    input.SetBounds(18,75,472,217);box.Controls.Add(input);save.Left=348;
    save.Click+=delegate{try{data.Vocabulary=input.Text;data.Save();box.Close();}catch(Exception e){info.Text=e.Message;}};
   }else{
    info.Text="Save the current font, colors, position and effects under a name. Select a saved style to apply it to the current speaker, track or custom cue.";
    var rows=new ListBox{BackColor=panel,ForeColor=Color.White,BorderStyle=BorderStyle.None};rows.SetBounds(18,74,472,178);box.Controls.Add(rows);
    var nameBox=new TextBox{MaxLength=60};nameBox.SetBounds(18,264,472,28);box.Controls.Add(nameBox);
    var use=button("Apply preset",348,142);var remove=button("Delete",114,76);
    Action refresh=delegate{rows.Items.Clear();rows.Items.AddRange(data.Presets.Keys.OrderBy(x=>x).ToArray());use.Enabled=remove.Enabled=false;};
    rows.SelectedIndexChanged+=delegate{use.Enabled=remove.Enabled=rows.SelectedIndex>=0;if(use.Enabled)nameBox.Text=(string)rows.SelectedItem;};
    refresh();
    use.Click+=delegate{var s=data.Presets[(string)rows.SelectedItem];if(!ValidStyle(s)){info.Text="This preset is invalid.";return;}chosen=s.Copy();box.Close();};
    save.Click+=delegate{
     string key=nameBox.Text.Trim();if(key==""){info.Text="Enter a name to save this preset.";return;}
     if(data.Presets.ContainsKey(key)&&MessageBox.Show(box,"Replace this preset?","Save preset",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
     try{data.Presets[key]=current.Copy();data.Save();refresh();rows.SelectedItem=key;info.Text="Preset saved on this computer.";}catch(Exception e){info.Text=e.Message;}
    };
    remove.Click+=delegate{try{data.Presets.Remove((string)rows.SelectedItem);data.Save();refresh();}catch(Exception e){info.Text=e.Message;}};
   }
   Theme(box);save.BackColor=mint;save.ForeColor=ink;box.ShowDialog(owner);return chosen;
  }
 }
 static CaptionCue SampleCue(string text,CaptionStyle s,bool reveal,int ms){
  string[] w=text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  int n=Math.Min(w.Length-1,ms/360);
  return new CaptionCue{Text=reveal?String.Join(" ",w.Take(n+1)):text,Style=s,Hot=s.Highlight?n:-1,Finish=Math.Max(1200,w.Length*360)};
 }
 static void PaintRun(Graphics g,RectangleF area,CaptionCue c,int time){
  if(c==null||c.Style==null)return;
  float fraction=Math.Max(0,1-(time-c.Origin)/(float)Engine.Entrance(c));
  var s=c.Style;float opacity=1;
  if(s.Motion==1)opacity=1-fraction;
  if(s.Motion==2){s=s.Copy();s.Size=Math.Max(1,(int)Math.Round(s.Size*(1-.24*fraction)));}
  if(s.Motion==3)area.Y+=45*area.Height/1080*fraction;
  PaintWords(g,area,s,c.Text,c.Hot,(int)(255*opacity));
 }
 void SaveSrt(Form owner,IEnumerable<CaptionTrack> tracks,Label note){
  try{
   var chosen=tracks.ToArray();
   if(chosen.Any(t=>t.Cues.Any(c=>c.A>=c.B||String.IsNullOrWhiteSpace(c.Text)))){note.Text="Check the cue text and times before exporting.";return;}
   var data=engine.Srt(chosen);
   if(data.Length==0){note.Text="No visible captions. Check the audio mute and Show on video settings.";return;}
   using(var save=new SaveFileDialog{Filter="SubRip subtitles (*.srt)|*.srt",DefaultExt="srt",FileName=Path.GetFileNameWithoutExtension(movie.Path)+(chosen.Length==1?".T"+(chosen[0].Track+1)+"."+Lingua.Name(chosen[0].Lang):"")+".srt"}){
    if(save.ShowDialog(owner)!=DialogResult.OK)return;
    File.WriteAllText(save.FileName,data,new UTF8Encoding(true));note.Text="SRT saved using edited playback times.";
   }
  }catch(Exception e){note.Text=e.Message;}
 }
}
