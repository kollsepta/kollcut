using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public partial class Movie {
 public string[] Languages;
 public string Language(int i){return Languages!=null&&i>=0&&i<Languages.Length&&Lingua.Codes.Contains(Languages[i])?Languages[i]:"en";}
}
public partial class Engine {
 public string SpeechLanguage="en";
 public static SpeechWord[] LocalSpell(SpeechWord[] w,string script,string lang){
  var rules=Lingua.Load().Get(lang);
  return ApplyVocabulary(lang=="en"?Spell(w,script):w,rules.Dictionary);
 }
 void LanguageFillers(SpeechWord[] words){
  var set=new HashSet<string>((Lingua.Load().Get(SpeechLanguage).Fillers??"").Split(',').Select(Norm));
  set.Remove("");if(set.Count==0)return;
  foreach(var w in words)if(set.Contains(Norm(w.Text))&&w.B>w.A&&!cuts.Any(c=>c.A<w.B&&c.B>w.A))
   cuts.Add(new Cut{A=w.A,B=w.B,Label="Filler   ·   "+w.Text});
 }
}
public partial class Lingua {
 public static ComboBox Choice(string lang){
  var c=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};var enabled=Load().Enabled;
  foreach(string code in Codes.Where(x=>enabled.Contains(x)||x==lang||x=="auto"))c.Items.Add(Name(code));
  c.SelectedItem=Name(lang);return c;
 }
 public static string Code(ComboBox c){return Codes[Math.Max(0,Array.IndexOf(Names,c.Text))];}
}
partial class Studio {
 void LanguagePanel(Form owner){
  var data=Lingua.Load();
  using(var box=Popup("Settings    /    Languages")){
   box.ClientSize=new Size(722,518);box.FormBorderStyle=FormBorderStyle.FixedDialog;box.MaximizeBox=false;
   Action<Control,int,int,int,int> add=(c,x,y,w,h)=>{c.SetBounds(x,y,w,h);box.Controls.Add(c);};
   Action<string,int,int,int,int> label=(s,x,y,w,h)=>add(new Label{Text=s,ForeColor=dim},x,y,w,h);
   label("Choose languages for Audio tracks. All share Whisper Large v3 Turbo. Auto detects speech per chunk. Small English works only for English.",20,16,672,46);
   var list=new CheckedListBox{CheckOnClick=true,BackColor=panel,ForeColor=Color.White,BorderStyle=BorderStyle.None,IntegralHeight=false};
   add(list,20,68,209,281);
   foreach(string key in Lingua.Codes.Skip(1))list.Items.Add(Lingua.Name(key),data.Enabled.Contains(key));
   var dict=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical};var fillers=new TextBox();var block=new TextBox();
   label("Vocabulary   ·   One correction per line, e.g. end field=Endfield",248,68,453,42);add(dict,248,110,452,95);
   label("Filler words to flag   ·   Separate with commas",248,215,452,25);add(fillers,248,240,452,27);
   label("Words to mask in subtitles   ·   Separate with commas",248,279,452,25);add(block,248,304,452,27);
   Rules160 current=null;
   Action commit=()=>{if(current!=null){current.Dictionary=dict.Text;current.Fillers=fillers.Text;current.Block=block.Text;}};
   list.SelectedIndexChanged+=delegate{if(list.SelectedIndex<0)return;commit();current=data.Get(Lingua.Codes[list.SelectedIndex+1]);dict.Text=current.Dictionary;fillers.Text=current.Fillers;block.Text=current.Block;};
   list.SelectedIndex=0;
   var info=new Label{ForeColor=mint};add(info,20,362,680,42);
   var get=new ActionButton();add(get,20,405,304,36);
   Action refresh=()=>{get.Text=Translator.Ready?"Remove translation model":"Download translation   ·   1.16 GB";info.Text=Translator.Ready?"Offline translation ready   ·   Qwen2.5 1.5B + llama.cpp (CPU)":"Optional offline translation   ·   Qwen2.5 1.5B from Hugging Face and llama.cpp from GitHub. Allow 2 GB of disk space. No audio or text is uploaded.";};refresh();
   var preferred=new DarkChoice{DropDownStyle=ComboBoxStyle.DropDownList};
   preferred.Items.AddRange(Lingua.Names);preferred.SelectedItem=Lingua.Name(data.DefaultCode());
   label("Default speech",20,469,135,25);add(preferred,155,465,228,28);
   var save=new ActionButton{Text="Save",BackColor=mint,ForeColor=ink};add(save,576,461,124,36);
   var cancel=new ActionButton{Text="Cancel",DialogResult=DialogResult.Cancel};add(cancel,445,461,120,36);
   System.Threading.CancellationTokenSource task=null;
   get.Click+=async delegate{
    if(task!=null){task.Cancel();return;}
    if(Translator.Ready){
     if(MessageBox.Show(box,"Remove the downloaded translation model? Existing captions will stay.","Translation",MessageBoxButtons.YesNo)==DialogResult.Yes)
      try{File.Delete(Translator.Model);refresh();}catch(Exception e){info.Text=e.Message;}
     return;
    }
    task=new System.Threading.CancellationTokenSource();save.Enabled=cancel.Enabled=false;get.Text="Cancel download";
    string failure=null;
    try{await Translator.Install(new Progress<string>(s=>info.Text=s),task.Token);}
    catch(OperationCanceledException){failure="Download cancelled.";}catch(Exception e){failure=e.Message;}
    finally{task.Dispose();task=null;save.Enabled=cancel.Enabled=true;refresh();if(failure!=null)info.Text=failure;}
   };
   box.FormClosing+=delegate(object o,FormClosingEventArgs e){if(task!=null){task.Cancel();e.Cancel=true;}};
   save.Click+=delegate{commit();data.Enabled=list.CheckedIndices.Cast<int>().Select(i=>Lingua.Codes[i+1]).ToArray();
    if(data.Enabled.Length==0){info.Text="Choose at least one language.";return;}
    data.Preferred=Lingua.Code(preferred);
    if(data.Preferred!="auto"&&!data.Enabled.Contains(data.Preferred)){info.Text="Check the default language in the list or choose Auto detect.";return;}
    try{data.Save();box.DialogResult=DialogResult.OK;}catch(Exception e){info.Text=e.Message;}
   };
   Theme(box);box.ShowDialog(owner);
  }
 }
}

