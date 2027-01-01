using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

partial class Studio {
 int generation,playhead=-1;
 Process decoder;
 void SetPicture(Bitmap frame){
  holdTransform=false;var old=screen.Image;screen.Image=frame;if(old!=null)old.Dispose();screen.Invalidate();
 }
 void StopMonitor(){
  if(live!=null){live.Cancel();live=null;PlaybackLabels();}paused=false;
  pendingScrub=-1;generation++;var p=decoder;decoder=null;
  if(p!=null)try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
 }
 Timer stillDelay;
 int stillToken,stillTime;
 void ShowStill(int ms){
  if(movie==null||busy||IsDisposed)return;
  Stop();stillToken=generation;stillTime=ms;
  if(stillDelay==null){
   stillDelay=new Timer{Interval=95};
   stillDelay.Tick+=delegate{
    stillDelay.Stop();
    if(stillToken==generation&&!busy&&!IsDisposed&&movie!=null){EnsurePreview();FinalScrub(stillTime);}
   };
   Disposed+=delegate{stillDelay.Dispose();};
  }
  stillDelay.Stop();stillDelay.Start();
 }
 static bool Frame(Stream output,byte[] buffer){
  int pos=0,n;
  while(pos<buffer.Length&&(n=output.Read(buffer,pos,buffer.Length-pos))>0)pos+=n;
  return pos==buffer.Length;
 }
 LiveStream live;
 int resumeInside;
 bool paused,seekPlaying;
 string lastMode="original";
 int resumeAt,clipEnd,lastTick=-1;
 partial void FrameShown();
 void Present(byte[] data,int width,int height){
  if(width%4!=0||data.Length!=width*height*3)return;
  FrameShown();holdTransform=false;
  var bmp=screen.Image as Bitmap;
  bool allocate=bmp==null||bmp.Width!=width||bmp.Height!=height;
  if(allocate)bmp=new Bitmap(width,height,PixelFormat.Format24bppRgb);
  var bits=bmp.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,bmp.PixelFormat);
  try{Marshal.Copy(data,0,bits.Scan0,data.Length);}finally{bmp.UnlockBits(bits);}
  if(allocate)SetPicture(bmp);else screen.Invalidate();
 }
 int pendingScrub=-1;
 bool seekingFrame;
 void RequestScrub(int ms){
  if(movie==null||busy||IsDisposed)return;
  pendingScrub=ms;
  if(seekingFrame)return;
  seekingFrame=true;
  int token=generation;
  try{PumpScrub(token);}catch{seekingFrame=false;throw;}
 }
 async void PumpScrub(int token){
  try{
   while(pendingScrub>=0&&token==generation&&scrub!=null&&!IsDisposed&&!busy){
    int ms=pendingScrub;pendingScrub=-1;
    await StillFrame(movie.Path,ms);
   }
  }finally{
   seekingFrame=false;
   if(pendingScrub>=0&&scrub!=null&&movie!=null&&!busy&&!IsDisposed)RequestScrub(pendingScrub);
  }
 }
 void FinishScrub(){
  pendingScrub=-1;
  if(movie==null||busy||IsDisposed||live!=null)return;
  StopMonitor();EnsurePreview();FinalScrub(CurrentTime());
 }
 async void FinalScrub(int ms){await StillFrame(movie.Path,ms);}
 partial void DisplayedStill(int ms);
 async Task StillFrame(string file,int start){
  int token=generation;monitorLabel.Text="SOURCE";
  var frame=new LiveStream();
  if(movie!=null)frame.SetSize(movie,PreviewEdge);
  string scale=frame.FrameScale;
  string args="-nostdin -loglevel error -ss "+start+"ms -i \""+file+"\" -map 0:v:0 -an -frames:v 1 -vf \""+scale+"\" -pix_fmt bgr24 -f rawvideo pipe:1";
  if(engine!=null&&movie!=null){
   if(start<movie.Duration&&movie.Duration-start<500){
    // Audio can outlast video. Hold the final decoded picture through the tail.
    int earlier=Math.Max(0,start-1000);
    args="-nostdin -loglevel error -ss "+earlier+"ms -i \""+file+"\" -map 0:v:0 -an -frames:v 1 -vf \""+scale+",tpad=stop_mode=clone:stop_duration=2,trim=start="+(start-earlier)+"ms\" -pix_fmt bgr24 -f rawvideo pipe:1";
   }
   var layers=engine.VisibleLayers(start,start+1).OrderBy(p=>p==picked?1:0).ToList();
   if(ManualVideo||layers.Count!=0||engine.Transformed||start>=movie.Duration){
    string graph=engine.PreviewScene(PreviewEdge).Scene(layers,start,true)+scale+"[picture]";
    args="-nostdin -loglevel error -ss "+start+"ms -i \""+file+"\""+Engine.LayerInputs(layers,start)+" -filter_complex \""+graph+"\" -map [picture] -an -frames:v 1 -pix_fmt bgr24 -f rawvideo pipe:1";
    monitorLabel.Text="EDITED";
   }
  }
  var info=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),args){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
  };
  try{
   if(engine!=null&&args.Contains("ass=filename=clip-"))info.WorkingDirectory=engine.SceneDirectory;
   using(var p=Process.Start(info)){
    decoder=p;var output=p.StandardOutput.BaseStream;var data=new byte[frame.FrameBytes];
    if(await Task.Run(()=>Frame(output,data))&&token==generation&&!IsDisposed){Present(data,frame.FrameWidth,frame.FrameHeight);DisplayedStill(start);}
   }
  }catch(Exception ex){if(token==generation)status.Text=ex.Message;}
  finally{if(token==generation)decoder=null;}
 }
 void Listen(string mode){
  if(engine==null||busy)return;
  if(live!=null&&lastMode==mode){PausePlayback();return;}
  if(paused&&lastMode==mode&&resumeAt<clipEnd){PlayFrom(mode,resumeAt,clipEnd);return;}
  if(mode=="clip"){if(selection!=null)PlayFrom(mode,selection.A,selection.B);return;}

  if(live!=null)PausePlayback();
  int limit=mode=="edited"?ProjectEnd:engine.duration;
  PlayFrom(mode,resumeAt>=limit?0:resumeAt,limit);
 }
 void PausePlayback(){
  if(live==null||busy)return;
  int pos=Math.Max(0,live.Position);int at=live.SourceTime(pos);resumeInside=live.InsertionOffset(pos);
  Stop();MoveHead(at);resumeAt=at;paused=at<clipEnd;
  status.Text="Paused   "+Clock(at)+"    ·    Space resumes";
 }
 async void PlayFrom(string mode,int from,int end,bool keepOpen=false){
  if(sourceOnly&&mode!="clip"){
   end=Math.Min(end,reviewEnd);
   if(from>=end||from<reviewStart)from=reviewStart;
  }
  if(engine==null||busy||from>=end)return;
  if(!keepOpen&&picked!=null){PickSource(main,null);showHandles=false;}
  int offset=paused&&lastMode==mode&&mode=="edited"?resumeInside:0;
  Stop();int token=generation;
  lastMode=mode;clipEnd=end;resumeAt=from;
  monitorLabel.Text=mode=="edited"?"EDITED":"SOURCE";
  status.Text="Opening stream…   Pause cancels startup.";
  try{
   var session=engine.PlaybackPlan(path,mode,Math.Max(0,Lane),from,end,offset,PreviewEdge,PreviewLimit);
   session.PrepareVideo();live=session;PlaybackLabels();MoveHead(session.Start);
   var task=Task.Run(()=>session.Play());
   while(!task.IsCompleted&&token==generation){
    if(session.Position>=0){
     session.AdvanceVideo(engine);MoveHead(session.SourceTime(session.Position));
     resumeAt=playhead;
     if(prefs.Follow&&!InView(playhead))SetView(ViewTime(playhead)-spanMs/8,spanMs);
     var owner=session.VideoOwner;byte[] pic=System.Threading.Interlocked.Exchange(ref owner.Picture,null);
     if(pic!=null){Present(pic,owner.FrameWidth,owner.FrameHeight);owner.Recycle(pic);}
     if(session.Warning!=null||lastTick!=playhead/200){lastTick=playhead/200;status.Text=session.Warning??("Playing "+mode+"    "+Clock(playhead)+"     ·     Space pauses"+(session.Reduced?"     ·     Adaptive preview "+session.PreviewEdge+" px":"")+(session.Software?"     ·     CPU decode":""));}

    }
    await Task.Delay(session.FrameRate>30?10:session.FrameRate>20?15:22);
   }
   await task;
   if(token==generation){live=null;PlaybackLabels();resumeAt=sourceOnly?reviewStart:0;status.Text=session.Warning??"Playback finished.";}
  }catch(Exception ex){if(token==generation){Stop();status.Text="Playback stopped. "+ex.Message;}}
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(fading!=null){
   if(key==Keys.Escape){
    if(fadeRight)fading.FadeOut=fadeValue;else fading.FadeIn=fadeValue;
    FinishFade();
   }
   return true;
  }
  if(key==Keys.Escape&&groupStart!=null){FinishGroup(true);return true;}
  if((sourceOnly||inBundle)&&(key==(Keys.Control|Keys.S)||key==(Keys.Control|Keys.O)||key==(Keys.Control|Keys.N)||key==(Keys.Control|Keys.Shift|Keys.S)))return true;
  if(!busy&&sliding==null&&!dragging&&transforming==null){
   if(key==(Keys.Control|Keys.O)){OpenProject();return true;}
   if(key==(Keys.Control|Keys.N)){Blank();return true;}
   if(key==(Keys.Control|Keys.S)||key==(Keys.Control|Keys.Shift|Keys.S)){SaveProject((key&Keys.Shift)!=0);return true;}
   if(key==Keys.F1){Guide(true);return true;}
  }
  if(!busy&&engine!=null&&!(ActiveControl is TextBoxBase)&&!(ActiveControl is NumericUpDown)){
   if(GroupKey(key))return true;
   if(!dragging&&scrub==null&&picked==null&&selection!=null&&!compact&&deleteExtra==null&&deleteTab==null&&!selectMain&&selectedEvents.Count==0){
    if(key==Keys.M){LiveChange(ToggleMute);return true;}
    if(key==Keys.Delete){LiveChange(ToggleMainEvent);return true;}
   }
   if(key==(Keys.Control|Keys.Shift|Keys.Z)){History(true);return true;}
   if(key==(Keys.Control|Keys.Z)||key==(Keys.Control|Keys.Y)){History(key==(Keys.Control|Keys.Y));return true;}
   if(key==Keys.Escape){if(tabDrag!=null){EndTab(false);return true;}ClearMainSelection();SingleSelection();marked=cropTarget=null;strip.Invalidate();screen.Invalidate();return true;}
   if(key==Keys.S&&deleteExtra!=null&&deleteExtra.Music&&engine.Extras.Contains(deleteExtra)){SplitSong(deleteExtra,CurrentTime());return true;}
   if(!compact&&(key==Keys.S||key==Keys.R)&&!(ActiveControl is ComboBox)&&!dragging&&sliding==null&&!marking){
    if(key==Keys.S){
     if(emptySelection)return true;
     if(selectedEvents.Count>0||selectMain){SplitSelection();return true;}
     if(picked!=null){
      if(marked==picked&&markB>markA)EditRange(marked,markA,markB);
      else if(playhead>picked.At&&playhead<picked.End)EditRange(picked,playhead,playhead);
     }else if(!ManualVideo)SplitMain(CurrentTime());
    }else if(selection!=null&&selection.Use&&picked==null){
     int index=engine.cuts.IndexOf(selection);
     if(index>=0){LiveChange(()=>Decide(selection,false));status.Text="Restored selected segment.";}
    }
    return true;
   }
   if(key==Keys.Delete&&sliding==null&&!dragging&&!marking&&transforming==null&&live==null&&scrub==null){
    if(deleteExtra!=null&&DeleteMedia())return true;
    if(emptySelection)return true;
    if(selectedEvents.Count>1&&!selectMain&&!compact){DeleteSelectedOverlays();return true;}
    if(selectedEvents.Count>0&&selectMain){status.Text="Select the main track or overlays separately to delete.";return true;}
    if(DeleteMedia())return true;
    if(picked==null&&!compact&&selection!=null){
     ToggleMainEvent();return true;
    }
   }
   if(key==Keys.Delete&&marked!=null&&marked==picked&&markB>markA){EditRange(marked,markA,markB);return true;}
  }
  if(key==Keys.Space&&!busy&&engine!=null&&!(ActiveControl is NumericUpDown)&&!(ActiveControl is ComboBox)&&!(ActiveControl is TextBox)){
   if(live!=null)PausePlayback();
   else if(paused)PlayFrom(lastMode,resumeAt,clipEnd);
   else Listen("edited");
   return true;
  }
  return base.ProcessCmdKey(ref msg,key);
 }
}
