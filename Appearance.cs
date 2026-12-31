using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

sealed class EditorPalette {
 public readonly Color Base,Tile,Edge,Panel,Primary,Accent,Dim,Button,Hover,PrimaryHover,
  Border,Field,Number,Rail,Grip,Divider,Selection,Menu,Review,Tab,Floating,Drop,Header,Chosen,Wave,Clip;
 public readonly bool Red;
 public static readonly EditorPalette Silver=new EditorPalette();
 static Color Hex(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
 EditorPalette(){
  Base=Hex(0x242526);Tile=Hex(0x303133);Edge=Hex(0x515355);Panel=Hex(0x383a3c);
  Primary=Hex(0x62baff);Accent=Hex(0x80ccff);Dim=Hex(0xc9cdd1);
  Button=Hex(0x424446);Hover=Hex(0x505961);PrimaryHover=Hex(0x91d4ff);
  Border=Hex(0x626568);Field=Hex(0x202224);Number=Hex(0x292b2d);
  Rail=Hex(0x1e2022);Grip=Hex(0x191b1d);Divider=Hex(0x55585a);
  Selection=Hex(0x395d7b);Menu=Hex(0x265b8a);Review=Hex(0x354e65);
  Tab=Hex(0x274968);Floating=Hex(0x336997);Drop=Hex(0x223c51);
  Header=Hex(0x333537);Chosen=Hex(0x404d59);Wave=Hex(0x98d4fa);Clip=Hex(0x76b7e5);
 }
 public EditorPalette(bool red){
  Red=red;
  Base=Pick(0x1b1c1e,0x0d0d10);
  Tile=Pick(0x26272a,0x19191e);
  Edge=Pick(0x3e4044,0x413b42);
  Panel=Pick(0x2f2f31,0x212126);
  Primary=Pick(0x68e3c0,0xff5264);
  Accent=Pick(0x6fe3c1,0xff6070);
  Dim=Pick(0xbcbdc1,0xd5cdd1);
  Button=Pick(0x323438,0x2c292f);
  Hover=Pick(0x43464b,0x50313a);
  PrimaryHover=Pick(0x8df0d3,0xff7883);
  Border=Pick(0x47494e,0x53454d);
  Field=Pick(0x38383b,0x302d33);
  Number=Pick(0x333539,0x302e34);
  Rail=Pick(0x252527,0x16161a);
  Grip=Pick(0x1d1e20,0x101014);
  Divider=Pick(0x3f3f41,0x42343a);
  Selection=Pick(0x375952,0x782436);
  Menu=Pick(0x2a5d55,0x862539);
  Review=Pick(0x384c4b,0x5b2531);
  Tab=Pick(0x294841,0x5c1f2c);
  Floating=Pick(0x34685c,0x90263a);
  Drop=Pick(0x1c302c,0x42161f);
  Header=Pick(0x28282a,0x19181d);
  Chosen=Pick(0x3f4043,0x49252e);
  Wave=Pick(0x68e3c0,0xfff4e9);
  Clip=Pick(0x62c8b3,0xff6674);
 }
 Color Pick(int classic,int red){return Color.FromArgb((Red?red:classic)|unchecked((int)0xff000000));}
 public Color[] Controls{get{return new[]{Base,Tile,Edge,Panel,Primary,Accent,Dim,Button,Field,Number,Rail,Grip,Divider};}}
 public static readonly EditorPalette Classic=new EditorPalette(false),Septa=new EditorPalette(true);
}
partial class Studio {
 Color ink{get{return Surface.Base;}}
 Color panel{get{return Surface.Colors.Panel;}}
 Color mint{get{return Surface.Colors.Primary;}}
 Color dim{get{return Surface.Colors.Dim;}}
 static void Recolor(Control c,Dictionary<Color,Color> changes){
  if(c==null||c.IsDisposed)return;
  var button=c as ActionButton;
  if(button!=null&&button.Swatch)return;
  Color next;
  if(changes.TryGetValue(c.BackColor,out next))c.BackColor=next;
  if(changes.TryGetValue(c.ForeColor,out next))c.ForeColor=next;
  foreach(Control child in c.Controls)Recolor(child,changes);
 }
 void ApplyAppearance(){
  ApplyLogo();
  var palette=prefs.SeptaRed?EditorPalette.Septa:EditorPalette.Classic;
  if(prefs.SilverStrip)palette=EditorPalette.Silver;
  var previous=Surface.Colors;
  if(previous==palette)return;
  Surface.Colors=palette;
  var from=previous.Controls;var to=palette.Controls;
  var changes=new Dictionary<Color,Color>();
  for(int i=0;i<from.Length;i++)changes[from[i]]=to[i];
  foreach(Form window in Application.OpenForms){
   var editor=window as Studio;
   if(editor!=null&&editor!=this)editor.RefreshAppearance(changes);
  }
  RefreshAppearance(changes);
 }
 void RefreshAppearance(Dictionary<Color,Color> changes){
  DarkFrame(this);Recolor(this,changes);Recolor(progressBox,changes);
  InvalidateEdits();Invalidate(true);
 }
}
