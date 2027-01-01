using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
public class Rules160 {public string Dictionary="",Fillers="",Block="";}
public partial class Lingua {
 public static readonly string[] Codes="auto en pt zh es fr de it ja ko ru nl pl tr ar hi sv uk vi id".Split(' ');
 public static readonly string[] Names="Auto detect|English|Portuguese|Chinese|Spanish|French|German|Italian|Japanese|Korean|Russian|Dutch|Polish|Turkish|Arabic|Hindi|Swedish|Ukrainian|Vietnamese|Indonesian".Split('|');
 public static string Name(string code){return Names[Math.Max(0,Array.IndexOf(Codes,code))];}
 public string Preferred="en";
 public string DefaultCode(){return Preferred=="auto"||Codes.Contains(Preferred)&&Enabled.Contains(Preferred)?Preferred:Enabled.FirstOrDefault(c=>Codes.Contains(c))??"auto";}
 public string[] Enabled=new[]{"en","pt","zh"};
 public Dictionary<string,Rules160> Rules=new Dictionary<string,Rules160>();
 public Rules160 Get(string code){if(!Rules.ContainsKey(code))Rules[code]=new Rules160();return Rules[code];}
 public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Languages");
 public static string Config{get{return Path.Combine(Root,"languages.json");}}
 public static Lingua Load(){
  try{var d=new JavaScriptSerializer().Deserialize<Lingua>(File.ReadAllText(Config));if(d.Rules!=null&&d.Enabled!=null)return d;}catch(Exception){}
  return new Lingua();
 }
 public void Save(){
  Directory.CreateDirectory(Root);var tmp=Config+".tmp";File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this));
  if(File.Exists(Config))File.Replace(tmp,Config,null);else File.Move(tmp,Config);
 }
}
