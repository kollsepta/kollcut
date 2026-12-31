using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

// Effects are replaced atomically. History snapshots may safely share previous curves.
public sealed class AudioCurve {
 public int FadeIn,FadeOut;
 public bool AutoDuck;
 public int[][] Keys=new int[0][];
 public static AudioCurve Get(AudioCurve[] rows,int id){return rows!=null&&id>=0&&id<rows.Length?rows[id]:null;}
 public static AudioCurve[] Set(AudioCurve[] rows,int id,AudioCurve value){
  var result=(rows??new AudioCurve[0]).ToArray();
  if(id>=result.Length)Array.Resize(ref result,id+1);result[id]=value;return result;
 }
 public double Factor(int at,int length){
  double factor=1;
  if(FadeIn>0)factor*=Math.Max(0,Math.Min(1,at/(double)FadeIn));
  if(FadeOut>0)factor*=Math.Max(0,Math.Min(1,(length-at)/(double)FadeOut));
  if(Keys.Length==0)return factor;
  double db=Keys[0][1];
  for(int n=1;n<Keys.Length&&Keys[n-1][0]<at;n++){
   var l=Keys[n-1];var r=Keys[n];
   db=l[1]+(r[1]-l[1])*Math.Min(1,(at-l[0])/(double)(r[0]-l[0]));
  }
  return factor*Math.Pow(10,db/20);
 }
 public static string Filter(AudioCurve curve,int start,int length){
  if(curve==null)return "";
  var expr=new List<string>();string t="(t*1000+"+start+")";
  if(curve.FadeIn>0)expr.Add("clip("+t+"/"+curve.FadeIn+",0,1)");
  if(curve.FadeOut>0)expr.Add("clip(("+length+"-"+t+")/"+curve.FadeOut+",0,1)");
  var k=curve.Keys;
  if(k.Length>0){
   var db=new List<string>{k[0][1].ToString()};
   for(int j=1;j<k.Length;j++)db.Add("("+ (k[j][1]-k[j-1][1])+")*clip(("+t+"-"+k[j-1][0]+")/"+(k[j][0]-k[j-1][0])+",0,1)");
   expr.Add("pow(10,("+String.Join("+",db)+")/20)");
  }
  return expr.Count==0?"":",asetnsamples=n=240:p=0,volume='"+String.Join("*",expr)+"':eval=frame";
 }
}
public partial class Placement {
 public AudioCurve[] Curves=new AudioCurve[0];
 public bool LowerMusic;
}
public partial class Engine {
 public AudioCurve VoiceFx;
 public AudioCurve[] SongFx=new AudioCurve[0];
 public AudioCurve MainFx(int i){return BaseFrame==null?VoiceFx:AudioCurve.Get(BaseFrame.Curves,i);}
 public void SetMainFx(int i,AudioCurve fx){
  if(BaseFrame==null)VoiceFx=fx;else BaseFrame.Curves=AudioCurve.Set(BaseFrame.Curves,i,fx);
 }
 public static string LowerFilter(List<int[]> spans){
  return spans==null||spans.Count==0?"":",asetnsamples=n=48:p=0,volume=-12dB:enable='"+Mask(spans)+"'";
 }
}
partial class Studio {
 static double PeakDb(string file,int track){
  var args="-nostdin -hide_banner -nostats -i \""+file+"\" -map 0:a:"+track+" -vn -af volumedetect -f null -";
  using(var p=Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),args){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true})){
   string output=p.StandardError.ReadToEnd();p.WaitForExit();
   var match=Regex.Match(output,@"max_volume:\s*(-?[\d.]+)\s*dB");
   if(p.ExitCode!=0||!match.Success)throw new IOException("Unable to measure source audio.");
   return double.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
  }
 }
 void MixPanel(int db,AudioCurve fx,int at,int length,string[] files,int track,bool music,Action<int,AudioCurve> commit){
  Stop();fx=fx??new AudioCurve();length=Math.Max(1,length);
  using(var box=Popup(music?"Music volume and ducking":"Track volume")){
   box.MinimumSize=Size.Empty;box.ClientSize=new Size(504,438);box.FormBorderStyle=FormBorderStyle.FixedDialog;box.MaximizeBox=false;
   Action<Control,int,int,int,int> add=(c,x,y,w,h)=>{c.SetBounds(x,y,w,h);box.Controls.Add(c);};
   Action<string,int,int,int> label=(s,x,y,w)=>add(new Label{Text=s,ForeColor=dim,TextAlign=ContentAlignment.MiddleLeft},x,y,w,24);
   Func<string,int,int,int,Button> button=(s,x,y,w)=>{var b=new ActionButton{Text=s,ForeColor=Color.White,BackColor=panel};add(b,x,y,w,31);return b;};
   Func<int,int,int,int,int,NumericUpDown> number=(x,y,min,max,v)=>{
    var c=new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,v))};add(c,x,y,100,26);return c;};
   label("Volume (dB)",18,12,120);label("Fade in (s)",175,12,120);label("Fade out (s)",334,12,120);
   var gain=number(18,39,-60,36,db);
   Func<int,int,int,NumericUpDown> seconds=(x,y,n)=>{
    var c=number(x,y,0,Math.Max(1,(length+999)/1000),0);c.DecimalPlaces=3;c.Increment=.1m;c.Maximum=length/1000m;c.Value=Math.Max(0,Math.Min(length,n))/1000m;return c;};
   var fadeIn=seconds(175,39,fx.FadeIn);var fadeOut=seconds(334,39,fx.FadeOut);
   var normalize=button("Normalize to −1 dB",18,78,162);
   var auto=new CutOption{Text="Auto duck under foreground audio",Checked=fx.AutoDuck,Visible=music};add(auto,192,79,302,30);
   var note=new Label{Text=music?"Fades apply to each song. Points use time within each song.":"Fades and points use time within this recording or clip.",ForeColor=mint};add(note,18,119,470,40);
   label("VOLUME KEYFRAMES",18,165,184);label("Time (s)",232,165,100);label("Change (dB)",358,165,115);
   var points=new SortedDictionary<int,int>();foreach(var k in fx.Keys)points[k[0]]=k[1];
   var rows=new ListBox{BackColor=panel,ForeColor=Color.White,BorderStyle=BorderStyle.None,IntegralHeight=false};add(rows,18,195,198,149);
   var time=seconds(232,195,at);var amount=number(358,195,-60,12,0);
   var put=button("Add or update",232,235,137);var remove=button("Remove",375,235,108);
   label("Volume changes gradually between points.",18,350,460);
   var reset=button("Reset",18,389,93);var cancel=button("Cancel",251,389,100);var apply=button("Apply",360,389,123);
   apply.DialogResult=DialogResult.OK;cancel.DialogResult=DialogResult.Cancel;box.CancelButton=cancel;
   Action fill=delegate{rows.Items.Clear();foreach(var k in points)rows.Items.Add((k.Key*.001).ToString("0.000")+" s      "+k.Value+" dB");};
   fill();
   rows.SelectedIndexChanged+=delegate{if(rows.SelectedIndex>=0){var k=points.ElementAt(rows.SelectedIndex);time.Value=Math.Min(time.Maximum,k.Key/1000m);amount.Value=k.Value;}};
   put.Click+=delegate{points[(int)(time.Value*1000)]=(int)amount.Value;fill();};
   remove.Click+=delegate{if(rows.SelectedIndex>=0){points.Remove(points.Keys.ElementAt(rows.SelectedIndex));fill();}};
   reset.Click+=delegate{points.Clear();fill();gain.Value=fadeIn.Value=fadeOut.Value=0;auto.Checked=false;};
   normalize.Enabled=files.Length>0;
   normalize.Click+=async delegate{
    normalize.Enabled=apply.Enabled=false;note.Text="Measuring peak volume on the original audio…";
    try{
     double peak=await Task.Run(()=>files.Distinct().Max(f=>PeakDb(f,track)));
     if(box.IsDisposed||!box.Visible)return;
     if(peak < -75){note.Text="Source is too quiet to normalize safely.";return;}
     gain.Value=(decimal)Math.Min(36,Math.Floor(-1-peak));note.Text="Source peak "+peak.ToString("0.0")+" dB. Gain adjusted before fades and mixing.";
    }catch(Exception ex){if(!box.IsDisposed)note.Text=ex.Message;}
    finally{if(!box.IsDisposed)normalize.Enabled=apply.Enabled=true;}
   };
   Theme(box);apply.BackColor=mint;apply.ForeColor=ink;
   if(box.ShowDialog(this)!=DialogResult.OK)return;
   var value=new AudioCurve{FadeIn=(int)(fadeIn.Value*1000),FadeOut=(int)(fadeOut.Value*1000),AutoDuck=auto.Checked,Keys=points.Select(k=>new[]{k.Key,k.Value}).ToArray()};
   Remember("Edit volume and fades");commit((int)gain.Value,value);InvalidateEdits();audioRows.Invalidate();songs.Invalidate();strip.Invalidate();
  }
 }
 void MainPanel(int id){
  MixPanel(engine.GainAt(id),engine.MainFx(id),CurrentTime(),engine.duration,new[]{path},id,false,delegate(int db,AudioCurve fx){
   if(engine.BaseFrame==null)engine.VoiceGain=db;else engine.BaseFrame.SetGain(id,db);
   engine.SetMainFx(id,fx);
  });
 }
 void ClipPanel(Placement p,int i){
  MixPanel(p.GainAt(i),AudioCurve.Get(p.Curves,i),p.Elapsed(CurrentTime()),p.Length,new[]{p.Item.File},i,false,delegate(int db,AudioCurve fx){
   p.SetGain(i,db);p.Curves=AudioCurve.Set(p.Curves,i,fx);
  });
 }
 void SongPanel(int row){
  var items=engine.Extras.Where(x=>x.Music&&x.MusicRow==row).ToArray();
  var here=items.FirstOrDefault(x=>SongTime(x,CurrentTime())>=x.At&&SongTime(x,CurrentTime())<x.At+x.Length);
  MixPanel(engine.RowGain(row),AudioCurve.Get(engine.SongFx,row),here==null?0:SongTime(here,CurrentTime())-here.At,
   items.Select(x=>x.Length).DefaultIfEmpty(ProjectEnd).Max(),items.Select(x=>x.File).ToArray(),0,true,delegate(int db,AudioCurve fx){
    engine.RowMix(row,db,engine.RowMuted(row));engine.SongFx=AudioCurve.Set(engine.SongFx,row,fx);
   });
 }
 void SetupMeters(){
  wave.Paint+=MeterPaint;audioRows.Paint+=MeterPaint;songs.Paint+=MeterPaint;
 }
 void MeterPaint(object sender,PaintEventArgs e){
  if(engine==null||busy||e.ClipRectangle.Left>=112)return;
  int time=CurrentTime();
  if(sender==wave&&!ManualVideo){
   for(int r=0;r<lower.Length;r++){
    int j=laneScroll.Value+r;if(movie!=null&&j>=included.Count)continue;
    int id=movie==null?0:included[j];var curve=engine.MainFx(id);
    double db=-120;List<byte> samples=engine.peakDb;
    if(movie!=null)engine.trackPeaks.TryGetValue(id,out samples);
    if(!engine.Muted.Contains(id)&&(movie==null||movie.Roles[id]!=Role.Exclude)&&
       !engine.cuts.Any(c=>c.Use&&c.Mute&&c.Track==id&&c.A<=time&&c.B>time)){
     if(samples!=null){
      int a=sourceClock.Display(time)/10;
      for(int k=Math.Max(0,a-4);k<samples.Count&&k<=a;k++)db=Math.Max(db,-(int)samples[k]);
     }else if(engine.Lanes.ContainsKey(id)){
      var l=engine.Lanes[id];for(int k=Math.Max(0,time/10-4);k<=time/10&&k<l.Count;k++)db=Math.Max(db,l[k]);
     }
    }
    Meter(e.Graphics,MainTop(r)+MainSize(r),db+engine.GainAt(id)+CurveLevel(curve,time,engine.duration));
   }
  }else if(sender==audioRows){
   for(int r=0;r<sounds.Length&&r+rowStart<clipRows.Length;r++){
    var row=clipRows[r+rowStart];double db=-120;
    foreach(var p in row.Items.Where(x=>x.Contains(time)&&x.Tracks.Contains(row.Track))){
     Peaks peaks;
     if(!savedPeaks.GetOrCreateValue(p.Item).TryGetValue(row.Track,out peaks)||peaks==null)continue;
     int local=p.Elapsed(time),ms=p.MediaAt(local);
     db=Math.Max(db,SampleLevel(peaks,ms)+p.GainAt(row.Track)+CurveLevel(AudioCurve.Get(p.Curves,row.Track),local,p.Length));
    }
    Meter(e.Graphics,Before(sounds,r+1),db);
   }
  }else if(sender==songs&&HasExtras&&musicMap!=null){
   for(int r=0;r<SongRows;r++){
    int id=songScroll+r;double db=-120;
    if(!engine.RowMuted(id))foreach(var item in engine.Extras.Where(x=>x.Music&&!x.Muted&&x.MusicRow==id)){
     int local=SongTime(item,time)-item.At;Peaks peaks;
     if(local<0||local>=item.Length||!songPeaks.TryGetValue(item.File,out peaks)||peaks==null)continue;
     db=Math.Max(db,SampleLevel(peaks,item.Offset+local)+item.Db+engine.RowGain(id)+CurveLevel(AudioCurve.Get(engine.SongFx,id),local,item.Length));
    }
    Meter(e.Graphics,SongTop(r+1),db);
   }
  }
 }
 static double SampleLevel(Peaks data,int ms){
  return 40*Math.Log10(Math.Max(.001,data.Max(Math.Max(0,ms/10-4),ms/10+1)));
 }
 static double CurveLevel(AudioCurve c,int ms,int len){return c==null?0:20*Math.Log10(Math.Max(.000001,c.Factor(ms,len)));}
 static void Meter(Graphics g,int y,double db){
  g.FillRectangle(Brushes.Black,12,y-5,92,3);
  int width=(int)Math.Min(92,Math.Max(0,(db+60)*92/60));
  g.FillRectangle(db>=0?Brushes.Red:db>=-6?Brushes.Gold:Brushes.MediumAquamarine,12,y-5,width,3);
  if(db>=0)g.FillRectangle(Brushes.Red,105,y-10,5,8);
 }
}
