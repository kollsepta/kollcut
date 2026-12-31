using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;

partial class Studio {
 bool advanced;
 Button workspaceMode;
 int laneHeight=35,desiredHeight=76,projectEnd;
 bool ManualVideo{get{return engine!=null&&engine.ManualLoad&&movie!=null;}}
 int ProjectEnd{get{return engine==null?0:Math.Max(ManualVideo?1:engine.duration,projectEnd);}}
 Asset deleteTab;
 Addition deleteExtra;
 readonly Dictionary<Asset,Bitmap> thumbs=new Dictionary<Asset,Bitmap>();
 readonly System.Threading.SemaphoreSlim thumbSlots=new System.Threading.SemaphoreSlim(2);
 void SetupModes(){
  workspaceMode=Btn("Quick Cut  ▾",120,4,112,delegate{
   NewMenu();Option("Quick Cut",delegate{SetAdvanced(false);});Option("Advanced",delegate{SetAdvanced(true);});
   popup.Show(workspaceMode,new Point(0,workspaceMode.Height));
  });
  hints.SetToolTip(workspaceMode,"Switch between Quick Cut and Advanced. Edits are preserved.");
  FormClosed+=delegate{foreach(var b in thumbs.Values)if(b!=null)b.Dispose();};
 }
 void SetAdvanced(bool value){
  if(sliding!=null||transforming!=null||busy&&!ManualVideo)return;
  if(ManualVideo)value=true;
  advanced=value;deleteTab=null;deleteExtra=null;
  workspaceMode.Text=advanced?"Advanced  ▾":"Quick Cut  ▾";
  workspaceMode.BackColor=advanced?mint:panel;workspaceMode.ForeColor=advanced?ink:Color.White;
  if(!advanced&&main!=null)PickSource(main,null);
  Arrange();InvalidateEdits();strip.Invalidate();
  status.Text=advanced?"Drag the visual track border to resize. Right-click for more options.":"Quick Cut    ·    Import a recording to analyze. Review the cuts and add music.";
 }
 void RefreshLength(){
  if(engine==null)return;
  int old=ViewLength;
  int length=engine.ProjectEnd;
  if(length==projectEnd)return;
  bool full=spanMs>=old;
  projectEnd=length;
  if(playhead>=ProjectEnd)MoveHead(ProjectEnd-1);
  resumeAt=Math.Min(resumeAt,ProjectEnd-1);
  if(spanMs>0)SetView(full?0:startMs,full?ViewLength:spanMs);
 }
 void MediaChanged(){
  if(engine!=null&&engine.ProjectEnd!=projectEnd)UpdateSummary();
 }
 bool DeleteMedia(){
  if(deleteExtra!=null&&engine.Extras.Contains(deleteExtra)){
   var x=deleteExtra;ChangeExtra(delegate{engine.Extras.Remove(x);deleteExtra=null;
     if(x.Music&&prefs.CloseMusicGaps)foreach(var song in engine.Extras.Where(a=>a.Music&&a.MusicRow==x.MusicRow&&ConvertSong(a.At,a,x)>=x.At+x.Length)){
      int start=ConvertSong(song.At,song,x)-x.Length;song.At=ConvertSong(start,x,song);
     }
    });return true;
  }
  if(deleteTab!=null&&active==deleteTab&&deleteTab!=main&&assets.Contains(deleteTab)){
   var item=deleteTab;deleteTab=null;RemoveSource(item);return true;
  }
  if(picked!=null&&placements.Contains(picked)&&!(marked==picked&&markB>markA)){RemoveLayer();return true;}
  return false;
 }
 async void QueueThumb(Asset a){
  thumbs[a]=null;await thumbSlots.WaitAsync();
  try{
   if(IsDisposed||!assets.Contains(a))return;
   var bmp=await Task.Run(()=>ReadStill(a,0,144));
   if(bmp==null)return;
   if(IsDisposed){bmp.Dispose();return;}
   thumbs[a]=bmp;strip.Invalidate();tabs.Invalidate();
  }catch(Exception){/* Leave the filename visible if the first frame cannot decode. */}
  finally{thumbSlots.Release();}
 }
 void Thumb(Graphics g,Asset a,ref Rectangle r){
  if(!advanced||!a.Visual||r.Width<26)return;
  Bitmap b;if(!thumbs.TryGetValue(a,out b)){QueueThumb(a);return;}
  if(b==null)return;
  float scale=Math.Min((r.Height-4f)/b.Height,Math.Min(84,r.Width-4f)/b.Width);
  int width=Math.Max(1,(int)(b.Width*scale)),height=Math.Max(1,(int)(b.Height*scale));
  g.DrawImage(b,r.X,r.Y+(r.Height-height)/2,width,height);
  r.X+=width+5;r.Width=Math.Max(0,r.Width-width-5);
 }
}
