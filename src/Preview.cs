using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

class PreviewBox: System.Windows.Forms.PictureBox {
 public Func<bool> Ready;
 public Action<Graphics> Fast;
 protected override void OnPaint(System.Windows.Forms.PaintEventArgs e){
  if(Ready!=null&&Ready())Fast(e.Graphics);else base.OnPaint(e);
 }
}
partial class Studio {
 Dictionary<Placement,Bitmap> stills=new Dictionary<Placement,Bitmap>();
 bool holdTransform;
 int previewGeneration,previewAt=-1;
 Placement[] previewItems=new Placement[0];
 int[] previewTimes=new int[0];
 Bitmap dragBackdrop;
 void ReleaseBackdrop(){if(dragBackdrop!=null){dragBackdrop.Dispose();dragBackdrop=null;}}
 void ClearPreview(){
  ReleaseBackdrop();
  previewGeneration++;previewAt=-1;
  foreach(var frame in stills.Values)frame.Dispose();
  stills.Clear();
 }
 static Bitmap ReadStill(Asset item,int time,int maxSize=1280,Placement style=null,int local=0,Engine owner=null){
  string captions=owner==null||style==null?"":owner.ClipSubtitleFilter(style,time);
  string look=style==null?"":style.LookFilter(time,0,true);
  string effects=style==null?"":style.RoundFilter();
  if(style!=null&&style.Styled){
   Func<double,string> number=n=>n.ToString("0.########",System.Globalization.CultureInfo.InvariantCulture);
   if(style.Key)effects+="format=rgba,colorkey=0x"+(style.KeyColor&0xffffff).ToString("X6")+":"+number(style.Tolerance*.01)+":"+number(style.Softness*.01)+",";
   double alpha=style.Opacity*.01;
   if(style.FadeIn>0)alpha*=Math.Min(1,local/(double)style.FadeIn);
   if(style.FadeOut>0)alpha*=Math.Min(1,(style.Length-local)/(double)style.FadeOut);
   if(alpha<1)effects+="format=rgba,colorchannelmixer=aa="+number(alpha)+",";
  }
  double factor=Math.Min(1,(double)maxSize/Math.Max(item.Width,item.Height));
  int w=Math.Max(1,(int)(item.Width*factor)),h=Math.Max(1,(int)(item.Height*factor));
  var bytes=new byte[w*h*4];
  using(var proc=PipeReader((item.Image?"":"-ss "+time+"ms ")+"-i \""+item.File+"\" -map 0:v:0 -an -frames:v 1 -vf \""+look+captions+effects+"scale="+w+":"+h+"\" -pix_fmt bgra -f rawvideo pipe:1",captions.Length==0?null:owner.SceneDirectory)){
   if(!Frame(proc.StandardOutput.BaseStream,bytes))return null;
  }
  var image=new Bitmap(w,h,PixelFormat.Format32bppArgb);
  var bits=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,image.PixelFormat);
  Marshal.Copy(bytes,0,bits.Scan0,bytes.Length);image.UnlockBits(bits);
  using(image)return image.Clone(new Rectangle(0,0,w,h),PixelFormat.Format32bppPArgb);
 }
 async void EnsurePreview(){
  if(engine==null||engine.BaseFrame==null||live!=null||busy)return;
  int t=CurrentTime();
  var items=(ManualVideo||t>=movie.Duration?new Placement[0]:new[]{engine.BaseFrame}).Concat(engine.VisibleLayers(t,t+1).OrderBy(p=>p==picked?1:0)).ToArray();
  if(items.Length==1&&items[0]==engine.BaseFrame&&transforming==null&&!holdTransform&&!showHandles){ClearPreview();return;}
  var times=items.Select(p=>p.Item.Image?0:p.MediaAt(p.Elapsed(t))).ToArray();
  if(previewAt==t&&items.SequenceEqual(previewItems)&&times.SequenceEqual(previewTimes))return;
  // Reordering a layer at the same playhead does not change decoded pixels.
  if(previewAt==t&&items.Length==stills.Count&&items.All(p=>stills.ContainsKey(p))&&
     items.Select((p,n)=>previewTimes[Array.IndexOf(previewItems,p)]==times[n]).All(ok=>ok)){
   ReleaseBackdrop();previewItems=items;previewTimes=times;return;
  }
  ClearPreview();int id=previewGeneration;previewAt=t;previewItems=items;previewTimes=times;
  try{
   for(int i=0;i<items.Length;i++){
    var asset=items[i].Item;int ms=times[i];
    var owner=engine;var style=items[i].Copy();int local=style.Local(t);
    var bmp=await Task.Run(()=>ReadStill(asset,ms,1280,style,local,owner));
    if(bmp==null){if(id==previewGeneration)ClearPreview();return;}
    if(id!=previewGeneration||IsDisposed){bmp.Dispose();return;}
    stills.Add(items[i],bmp);
   }
   screen.Invalidate();
  }catch(Exception){if(id==previewGeneration)ClearPreview();}
 }
 bool DragReady(){return transforming!=null&&live==null&&previewAt==CurrentTime()&&previewItems.Length==stills.Count&&stills.ContainsKey(transforming);}
 void LayerPixel(Graphics g,Placement p){
  var saved=g.Save();g.SetClip(BoundsOf(p),CombineMode.Intersect);
  g.DrawImage(stills[p],RawBounds(p));g.Restore(saved);
 }
 void PaintPreview(Graphics g){
  if((transforming==null&&!holdTransform)||live!=null||previewAt!=CurrentTime()||previewItems.Length!=stills.Count)return;
  var state=g.Save();
  int index=transforming==null?-1:Array.IndexOf(previewItems,transforming);
  if(index>0){
   if(dragBackdrop==null||dragBackdrop.Size!=screen.Size){
    ReleaseBackdrop();dragBackdrop=new Bitmap(screen.Width,screen.Height,PixelFormat.Format32bppPArgb);
    using(var bg=Graphics.FromImage(dragBackdrop)){
     bg.Clear(Color.Black);bg.SetClip(Canvas());
     for(int i=0;i<index;i++)LayerPixel(bg,previewItems[i]);
    }
   }
   g.DrawImageUnscaled(dragBackdrop,0,0);
  }else g.FillRectangle(Brushes.Black,g.ClipBounds);
  g.SetClip(Canvas(),CombineMode.Intersect);
  if(index>=0){g.InterpolationMode=InterpolationMode.Low;g.CompositingQuality=CompositingQuality.HighSpeed;}
  for(int i=Math.Max(0,index);i<previewItems.Length;i++)LayerPixel(g,previewItems[i]);
  g.Restore(state);
 }
}
