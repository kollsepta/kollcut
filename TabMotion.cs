using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class Studio {
 readonly Timer tabTick=new Timer{Interval=16};
 readonly Dictionary<Asset,int> tabPixels=new Dictionary<Asset,int>();
 bool settling;
 int dropIndex=-1,tabGrip,dragX,edgeTicks;
 int SlotX(int index){return 23+(index-tabOffset)*TabWidth;}
 int TabGoal(int index){
  if(dropIndex<0)return SlotX(index);
  int from=assets.IndexOf(tabDrag);
  if(index>from&&index<=dropIndex)index--;
  else if(index<from&&index>=dropIndex)index++;
  return SlotX(index);
 }
 void MoveTab(int x){
  if(settling){settling=false;tabPixels.Clear();tabTick.Stop();}
  if(tabDrag==null||main==null||busy||assets.Count<2)return;
  if(dropIndex<0&&Math.Abs(x-tabStart)<5)return;
  dragX=x;
  int i=tabOffset+(int)Math.Round((x-tabGrip-23)/(double)TabWidth,MidpointRounding.AwayFromZero);
  dropIndex=Math.Max(ManualVideo?0:1,Math.Min(assets.Count-1,i));
  tabs.Cursor=Cursors.SizeWE;tabTick.Start();tabs.Invalidate();
 }
 void EndTab(bool commit){
  if(tabDrag==null)return;
  var item=tabDrag;int index=dropIndex;
  var previous=new Dictionary<Asset,int>(tabPixels);
  previous[item]=dragX-tabGrip;
  tabDrag=null;dropIndex=-1;edgeTicks=0;tabPixels.Clear();tabTick.Stop();
  tabs.Cursor=Cursors.Hand;tabs.Capture=false;
  if(commit&&!busy&&index>=(ManualVideo?0:1)&&index<assets.Count&&item!=null&&(ManualVideo||item!=main)&&assets.Contains(item)&&assets.IndexOf(item)!=index){
   Remember("Reorder sources");Reorder(item,index);deleteTab=null;
   foreach(var pair in previous)tabPixels[pair.Key]=pair.Value;
   settling=true;tabTick.Start();
  }
  tabs.Invalidate();
 }
 void SetupTabMotion(){
  tabs.MouseMove+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)MoveTab(e.X);};
  tabs.MouseUp+=delegate(object o,MouseEventArgs e){
   if(tabDrag==null)return;
   MoveTab(e.X);EndTab(e.Button==MouseButtons.Left);
  };
  tabs.MouseCaptureChanged+=delegate{if(!tabs.Capture&&tabDrag!=null)EndTab(false);};
  FormClosed+=delegate{tabTick.Dispose();};
  tabTick.Tick+=delegate{
   if(settling){
    if(tabDrag!=null||busy){settling=false;tabPixels.Clear();tabTick.Stop();return;}
    bool animate=false;
    for(int i=tabOffset;i<assets.Count&&i<tabOffset+TabCount;i++){
     int x;var item=assets[i];if(!tabPixels.TryGetValue(item,out x))continue;
     int d=SlotX(i)-x;
     if(Math.Abs(d)<2){tabPixels[item]=SlotX(i);continue;}
     tabPixels[item]=x+Math.Sign(d)*(int)Math.Ceiling(Math.Abs(d)*.48);animate=true;
    }
    tabs.Invalidate();if(!animate){settling=false;tabPixels.Clear();tabTick.Stop();}return;
   }
   if(tabDrag==null||!tabs.Capture||busy){EndTab(false);return;}
   int dir=dragX<20&&tabOffset>0?-1:dragX>=tabs.Width-20&&tabOffset+TabCount<assets.Count?1:0;
   if(dir!=0&&++edgeTicks>=12){edgeTicks=0;ShiftTabs(dir);MoveTab(dragX);}
   if(dir==0)edgeTicks=0;
   bool changed=false;
   for(int i=tabOffset;i<assets.Count&&i<tabOffset+TabCount;i++){
    var a=assets[i];if(a==tabDrag)continue;
    int x;if(!tabPixels.TryGetValue(a,out x))x=SlotX(i);
    int d=TabGoal(i)-x;if(d==0)continue;
    tabPixels[a]=x+Math.Sign(d)*Math.Max(1,(int)Math.Ceiling(Math.Abs(d)*.33));changed=true;
   }
   if(changed)tabs.Invalidate();else if(dir==0)tabTick.Stop();
  };
 }
 void PaintTab(Graphics g,Asset a,int x,bool floating){
  var r=new Rectangle(x,floating?0:1,TabWidth-5,tabs.Height-(floating?0:2));
  var fill=floating?Surface.Colors.Floating:a==active?Surface.Colors.Tab:panel;
  Surface.Box(g,r,fill,6,floating?Color.White:a==active?mint:Surface.Edge);
  r.Inflate(-5,0);
  if(a!=main||ManualVideo){
   for(int j=-1;j<=1;j++)for(int k=0;k<2;k++)g.FillRectangle(Brushes.DarkGray,r.X+k*4,r.Y+r.Height/2+j*4,2,2);
   r.X+=11;r.Width-=11;
  }
  Thumb(g,a,ref r);
  TextRenderer.DrawText(g,(a==main&&!ManualVideo?"MAIN  ·  ":"")+a.Name,Font,r,a==main&&!ManualVideo?mint:Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
 }
 void PaintTabRow(Graphics g){
  if(dropIndex>=0)Surface.Box(g,new Rectangle(SlotX(dropIndex),2,TabWidth-5,tabs.Height-4),Surface.Colors.Drop,5,mint);
  for(int i=tabOffset;i<assets.Count&&i<tabOffset+TabCount;i++){
   var a=assets[i];if(a==tabDrag&&dropIndex>=0)continue;
   int x;if(!tabPixels.TryGetValue(a,out x))x=SlotX(i);
   PaintTab(g,a,x,false);
  }
  if(dropIndex>=0&&tabDrag!=null){
   int left=SlotX(Math.Max(tabOffset,ManualVideo?0:1)),right=tabs.Width-23-TabWidth;
   PaintTab(g,tabDrag,Math.Max(left,Math.Min(right,dragX-tabGrip)),true);
  }
 }
}
