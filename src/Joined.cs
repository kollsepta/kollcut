using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

public partial class Engine {
 // Generate against the edited mix, never the unrelated recording used for the canvas.
 internal List<CaptionCue> CaptionMix(string script,int count,bool identify,int expected){
  string file=Path.Combine(dir,Guid.NewGuid()+".wav");
  try{
   MovieExport(file,audio:true);
   using(var local=new Engine{Job=Job,Video=Video.SaveSettings(),duration=ProjectEnd}){
    local.Video.Path=file;local.Video.Duration=ProjectEnd;
    var words=local.RecognizeTrack(0);RecognitionWarning=local.RecognitionWarning;
    return local.GenerateCues(0,words,script,count,identify,expected);
   }
  }finally{if(File.Exists(file))File.Delete(file);}
 }
}

partial class Studio {
 bool inBundle;
 Session acceptedBundle;
 Button applyBundle,leaveBundle;
 static int BundleLength(Session data){return data.Items.Max(x=>x.At+x.Length);}
 static SavedSource SaveAsset(Asset a){
  return new SavedSource{Title=a.Title,File=a.File,Media=a.Media,Image=a.Image,Name=a.Name,Bundle=a.Bundle,
   Stamp=File.GetLastWriteTimeUtc(a.File).Ticks,Mutes=a.Mutes.ToArray(),Resumed=a.Resumed.ToArray()};
 }
 // Store the editable project alongside its rendered representation. No edits to
 // a nested project can mutate the source event, its siblings or undo history.
 Session MakeBundle(Placement[] selected){
  var sources=assets.Where(a=>selected.Any(p=>p.Item==a)).ToList();
  int first=selected.Min(x=>x.At);
  var items=selected.Select(x=>x.Copy()).ToArray();
  bool conform=selected.All(p=>p.Conformed);
  foreach(var p in items){
   p.At=conform?clockMap.Display(p.At)-clockMap.Display(first):p.At-first;
   p.Conformed=false;p.Reflow(new List<int[]>());
  }
  int length=items.Max(x=>x.End);
  var basis=sources.FirstOrDefault(a=>a.Media!=null)??main;
  var canvas=new Movie{Path=basis.File,Width=movie.CanvasW,Height=movie.CanvasH,Fps=movie.Fps,Duration=length,
    Roles=new[]{Role.Follow},Names=new[]{"Clip mix"}};
  var anchor=new SavedSource{File=basis.File,Media=canvas,Name="Canvas",Stamp=File.GetLastWriteTimeUtc(basis.File).Ticks,Mutes=new int[0],Resumed=new int[0]};
  var captions=new List<CaptionTrack>();
  foreach(var p in items){
   if(p.Review==null||p.Review.SavedCaptions==null)continue;
   foreach(var lane in p.Review.SavedCaptions.Where(t=>t.Enabled&&p.Tracks.Contains(t.Track))){
    var copy=json.Deserialize<CaptionTrack>(json.Serialize(lane));copy.Track=0;
    Func<int,int> map=ms=>p.At+Math.Max(0,Math.Min(p.Length,p.PlayMs(p.Review.Map.Display(ms))-p.Offset));
    foreach(var c in copy.Cues){
     c.A=map(c.A);c.B=map(c.B);
     if(c.Parts!=null){
      foreach(var w in c.Parts){w.A=map(w.A);w.B=map(w.B);}
      c.Parts=c.Parts.Where(w=>w.B>w.A).ToArray();
     }
    }
    copy.Cues.RemoveAll(c=>c.A>=c.B);
    if(copy.Cues.Count>0)captions.Add(copy);
   }
  }
  var data=new Session{Files=new[]{anchor}.Concat(sources.Select(SaveAsset)).ToArray(),Main=0,Base=new Placement{Length=length},
   Items=items,Owners=selected.Select(p=>1+sources.IndexOf(p.Item)).ToArray(),Advanced=true,ManualEditing=true,AutoRows=true,
   VisualCount=1+items.Max(p=>p.LaneIndex),AudioLanes=1+items.Max(p=>p.AudioLane),Cuts=new Cut[0],Captions=captions.ToArray(),
   Db=(int)threshold.Value,Gap=(int)gap.Value,Keep=(int)pause.Value,Mode=mode.SelectedIndex,Detect=speech.Checked,Script=script.Text};
  return json.Deserialize<Session>(json.Serialize(data));
 }
 static string BundleFolder{
  get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KollCut","Joined");}
 }
 async Task<Asset> BuildBundle(Session data,string name){
  if(data.Items.Length==0)throw new IOException("There are no clips left to apply.");
  var record=data.Files[data.Main];int length=BundleLength(data);
  if(length<40)throw new IOException("The edit is shorter than one playable frame.");
  record.Media.Path=record.File;record.Media.Duration=length;data.Base.Length=length;
  if(!data.ManualEditing||data.Extras!=null&&data.Extras.Any(x=>!x.Music))throw new IOException("Invalid clip workspace.");
  foreach(var file in data.Files)if(file.Media!=null)file.Media.Path=file.File;
  var input=data.Files.Select(f=>{
   if(!File.Exists(f.File)||File.GetLastWriteTimeUtc(f.File).Ticks!=f.Stamp)throw new IOException("Missing or modified source: "+f.File);
   return new Asset(f.File,f.Media,f.Image){Name=f.Name};
  }).ToList();
  var pieces=data.Items.Select(p=>p.Copy()).ToList();
  for(int n=0;n<pieces.Count;n++){pieces[n].Item=input[data.Owners[n]];pieces[n].Reflow(new List<int[]>());}
  Directory.CreateDirectory(BundleFolder);
  string dest=Path.Combine(BundleFolder,Guid.NewGuid().ToString("N")+".mkv");
  using(var render=new Engine{Video=record.Media,ManualLoad=true,duration=length,StackOrder=input,Layers=pieces,
   Captions=(data.Captions??new CaptionTrack[0]).ToList(),Extras=(data.Extras??new Addition[0]).ToList(),
   SongFx=data.SongFx??new AudioCurve[0],MusicMuted=data.MusicMuted??new bool[0],MusicGains=data.MusicGains??new int[0]}){
   Stop();busy=true;Enable();BeginJob(render,"Building editable clip");
   try{
    await Task.Run(()=>render.MovieExport(dest,compound:true));job.Check();
    var media=Movie.Read(dest);media.Duration=length;
    if(media.Roles.Length!=1)throw new IOException("Could not verify the joined audio mix.");
    return new Asset(dest,media,false){Name=name,Bundle=data};
   }catch{if(File.Exists(dest))File.Delete(dest);throw;}
   finally{EndJob(render);busy=false;Enable();}
  }
 }
 static Bitmap BundleStill(Engine e,int ms){
  var layers=e.VisibleLayers(ms,ms+1);
  string graph=e.Scene(layers,ms,true)+"scale=640:-2[picture]";
  using(var proc=PipeReader("-i \""+e.Video.Path+"\""+Engine.LayerInputs(layers,ms)+" -filter_complex \""+graph+"\" -map [picture] -an -frames:v 1 -vcodec png -f image2pipe pipe:1"))
  using(var file=new MemoryStream()){
   proc.StandardOutput.BaseStream.CopyTo(file);file.Position=0;
   using(var bmp=new Bitmap(file))return new Bitmap(bmp);
  }
 }
 async Task RestoreBundles(Session project){
  foreach(var f in project.Files)if(f.Title!=null&&!File.Exists(f.File)){f.File=f.Title.Make();f.Stamp=File.GetLastWriteTimeUtc(f.File).Ticks;}
  // Rebuild missing internal renders only. Never write into a source or a saved path.
  var restored=new Dictionary<string,Asset>(StringComparer.OrdinalIgnoreCase);
  foreach(var source in project.Files.Where(f=>f.Bundle!=null&&!File.Exists(f.File))){
   Asset result;
   if(!restored.TryGetValue(source.File,out result)){
    await RestoreBundles(source.Bundle);
    result=await BuildBundle(source.Bundle,source.Name);restored[source.File]=result;
   }
   source.File=result.File;source.Stamp=File.GetLastWriteTimeUtc(result.File).Ticks;
  }
  foreach(var x in project.Extras??new Addition[0]){
   if(x.Bundle==null||File.Exists(x.File))continue;
   Asset result;
   if(!restored.TryGetValue(x.File,out result)){
    await RestoreBundles(x.Bundle);result=await BuildBundle(x.Bundle,x.Name);restored[x.File]=result;
   }
   x.File=result.File;
  }
 }
 void BundleLayout(){
  if(applyBundle==null)return;
  workspaceMode.Visible=fileMenu.Visible=tracksButton.Visible=preferences.Visible=export.Visible=original.Visible=false;
  analyze.Visible=clipScan.Visible=overrideCuts.Visible=speech.Visible=mode.Visible=threshold.Visible=gap.Visible=pause.Visible=false;
  foreach(var label in titles)label.Visible=false;
  heading.Text="Clip editor";heading.SetBounds(18,50,side-36,30);
  review.Text="Edit the layers below. Changes apply to this event only.";review.SetBounds(18,85,side-36,54);
  applyBundle.SetBounds(18,144,side-152,38);leaveBundle.SetBounds(side-126,144,108,38);
  applyBundle.Enabled=!busy&&engine!=null&&placements.Count>0;leaveBundle.Enabled=!busy;
  undo.SetBounds(132,3,32,30);redo.SetBounds(167,3,32,30);load.SetBounds(210,3,125,30);
  subtitleButton.SetBounds(345,3,112,30);helpMenu.SetBounds(463,3,60,30);
  source.Text="Editing layers   /   "+Text;monitorLabel.Text="CLIP";
  reviewPort.Visible=reviewRail.Visible=list.Visible=false;steadyList.Visible=false;
 }
 void PrepareBundle(Session data,string name){
  inBundle=true;Text="KollCut   /   Edit "+name;StartPosition=FormStartPosition.CenterParent;
  applyBundle=Btn("Apply and return",18,144,200,delegate{
   if(busy||engine==null||placements.Count==0)return;
   try{
    Stop();var session=json.Deserialize<Session>(ProjectData());int end=BundleLength(session);
    foreach(var lane in session.Captions){lane.Cues.RemoveAll(c=>c.A>=end);foreach(var c in lane.Cues)c.B=Math.Min(end,c.B);}
    acceptedBundle=session;DialogResult=DialogResult.OK;
   }catch(Exception ex){Error(ex);}
  },true);
  leaveBundle=Btn("Cancel",240,144,106,delegate{DialogResult=DialogResult.Cancel;});
  Shown+=async delegate{
   try{await OpenSession(json.Deserialize<Session>(json.Serialize(data)));Arrange();}
   catch(Exception ex){Error(ex);DialogResult=DialogResult.Cancel;}
  };
  BundleLayout();
 }
 Session ReviseBundle(Session data,string name){
  Stop();
  using(var child=new Studio()){
   if(Opacity==0){child.Opacity=0;child.ShowInTaskbar=false;}
   child.ClientSize=ClientSize;child.PrepareBundle(data,name);
   return child.ShowDialog(this)==DialogResult.OK?child.acceptedBundle:null;
  }
 }

 void ShowBundleResult(string message){
  marked=cropTarget=null;SingleSelection();ClearPreview();MediaChanged();UpdateSummary();RefreshRows();Arrange();
  SetView(startMs,Math.Min(spanMs,ViewLength));ShowStill(CurrentTime());strip.Invalidate();inserts.Invalidate();status.Text=message;
 }
 bool CanReference(Placement p){
  var m=p.Item.Media;
  if(p.Styled||p.Speed!=1||m==null||p.Item.Bundle!=null||p.VideoRemoved||p.Review!=null||!p.AudioPresent||
     p.Tracks.Any(t=>t!=0)||p.GainAt(0)!=0||AudioCurve.Get(p.Curves,0)!=null||
     p.Left+p.Right+p.Top+p.Bottom!=0||p.Offset<0||p.Offset+p.Length>m.Duration)return false;
  var fit=p.Copy();fit.Fit(movie,1);
  return p.X==fit.X&&p.Y==fit.Y&&p.W==fit.W&&p.H==fit.H;
 }
 async Task JoinOrInsert(Placement[] selected,bool insert){
  if(busy||engine==null||selected.Length==0||selected.Any(p=>!placements.Contains(p))||insert&&(ManualVideo||inBundle))return;
  int at=insert?Math.Min(movie.Duration,CurrentTime()):selected.Min(p=>p.At);
  try{
   var lead=selected[0];
   bool reuse=!lead.Styled&&lead.Speed==1&&insert&&selected.Length==1&&lead.Item.Bundle!=null&&lead.Review==null&&!lead.VideoRemoved&&lead.AudioPresent&&
    lead.X==0&&lead.Y==0&&lead.W==1&&lead.H==1&&lead.Left+lead.Top+lead.Right+lead.Bottom==0&&lead.GainAt(0)==0&&AudioCurve.Get(lead.Curves,0)==null;
   bool direct=insert&&selected.Length==1&&CanReference(lead);
   // A standard fit with only the first audio stream maps directly to
   // the existing insert format. Keep the trimmed editor with the event.
   var result=direct||reuse?lead.Item:await BuildBundle(MakeBundle(selected),selected.Length==1?lead.Item.Name:"Joined "+selected.Length+" clips");
   if(selected.Any(p=>!placements.Contains(p)))return;
   Stop();Remember(insert?"Insert into Main":"Join clips");
   int index=placements.IndexOf(lead);
   placements.RemoveAll(p=>selected.Contains(p));SingleSelection();deleteTab=null;deleteExtra=null;
   bool mute=selected.Any(p=>p.DuckMusic),lower=!mute&&selected.Any(p=>p.LowerMusic);
   if(insert){
    var x=new Addition{File=result.File,Name=result.Name,Bundle=result.Bundle,At=at,Duration=result.Media.Duration,
      Offset=reuse?lead.Offset:0,Length=reuse?lead.Length:result.Media.Duration,Muted=reuse&&!lead.HasSound,DuckMusic=mute,LowerMusic=lower};
    if(direct){
     x.Bundle=MakeBundle(selected);x.Offset=lead.Offset;x.Length=lead.Length;
     x.Muted=!lead.HasSound;x.Bundle.DirectStart=lead.Offset;
    }
    engine.Extras.Add(x);PickSource(main,null);expanded=null;deleteExtra=x;RefreshConform();
    ShowBundleResult("Inserted at "+Clock(at)+". Right-click the insert to edit its layers.");
   }else{
    int order=selected.Max(p=>assets.IndexOf(p.Item));assets.Insert(order+1,result);
    var joined=new Placement{At=at,Item=result,Length=result.Media.Duration,Sound=0,LaneIndex=selected.Max(p=>p.LaneIndex),
     AudioLane=lead.AudioLane,DuckMusic=mute,LowerMusic=lower,Conformed=selected.All(p=>p.Conformed)};
    joined.Reflow(skipTimes);visualCount=Math.Max(visualCount,joined.LaneIndex+1);
    placements.Insert(Math.Min(index,placements.Count),joined);FocusLayer(joined,true);
    ShowBundleResult("Joined. Right-click the clip to edit its layers.");
   }
  }catch(OperationCanceledException){status.Text="Cancelled. Original clips kept.";}catch(Exception ex){Error(ex);}
 }
 async Task EditBundle(Placement clip,Addition insert){
  if(busy)return;
  bool isInsert=insert!=null;
  try{
   var data=isInsert?insert.Bundle:clip.Item.Bundle;
   string name=isInsert?insert.Name:clip.Item.Name;
   var next=ReviseBundle(data,name);if(next==null)return;
   int end=BundleLength(next);
   int innerOffset=isInsert?insert.Offset-data.DirectStart:0;
   if(isInsert?innerOffset<0||innerOffset>=end:clip.Review==null?clip.Offset>=clip.PlayMs(end):clip.Review.End>end)
    throw new IOException("This edit ends before the outer trim or reviewed range. Extend it or adjust the outer edit first.");
   var result=await BuildBundle(next,name);
   Stop();Remember(isInsert?"Edit insert":"Edit joined clip");
   if(isInsert){
    int previous=BundleLength(data);
    insert.Offset=innerOffset;next.DirectStart=0;
    insert.Length=innerOffset+insert.Length==previous?end-innerOffset:Math.Min(insert.Length,end-innerOffset);
    insert.Duration=end;insert.File=result.File;insert.Bundle=result.Bundle;expanded=null;deleteExtra=insert;
   }else{
    if(clip.Review==null)clip.Length=clip.Offset+clip.Length==clip.PlayMs(clip.Item.Media.Duration)?clip.PlayMs(end)-clip.Offset:Math.Min(clip.Length,clip.PlayMs(end)-clip.Offset);
    int pos=assets.IndexOf(clip.Item);
    if(clip.Item!=main&&placements.Count(p=>p.Item==clip.Item)==1)assets[pos]=result;else assets.Insert(pos+1,result);
    clip.Item=result;rowClip=null;clip.Reflow(skipTimes);FocusLayer(clip,true);LoadPeaks(null,++audioGeneration);
   }
   ShowBundleResult("Changes applied. Ctrl+Z restores the previous version.");
  }catch(OperationCanceledException){status.Text="Cancelled. Previous version kept.";}catch(Exception ex){Error(ex);}
 }
 void BundleActions(Placement p){
  if(sourceOnly||!placements.Contains(p))return;
  var group=selectedEvents.Contains(p)&&selectedEvents.Count>1?SelectedClips():new[]{p};
  if(group.Length>1)Option("Join clips",async delegate{await JoinOrInsert(group,false);});
  if(group.Length==1&&p.Item.Bundle!=null)Option("Edit joined clip…",async delegate{await EditBundle(p,null);});
  if(!inBundle&&!ManualVideo)Option("Insert into Main at playhead",async delegate{await JoinOrInsert(group,true);});
 }
}
