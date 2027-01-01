using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Studio {
 Updates.Package pendingUpdate;
 Updates.Release latestRelease;
 void StartUpdateCheck(){
  if(!prefs.CheckUpdates||!guardClose||sourceOnly||inBundle)return;
  var token=new CancellationTokenSource();
  FormClosed+=delegate{token.Cancel();};
  Shown+=async delegate{
   try{
    var release=await Task.Run(()=>Updates.Check(token.Token));
    if(IsDisposed||token.IsCancellationRequested||!release.Newer)return;
    latestRelease=release;
    preferences.Text="Settings •";
    hints.SetToolTip(preferences,"Settings  ·  Beta "+release.Number+" is available");
    if(!busy&&engine==null)status.Text="Beta "+release.Number+" is available in Settings → Updates.";
   }catch(Exception){/* Optional background checks never interrupt an edit. */}
  };
 }
 bool ReadyForUpdate(){
  if(!Updates.CanInstall||busy||job!=null||sourceOnly||inBundle||!guardClose)return false;
  Stop();
  if(engine==null||savedData==ProjectData())return true;
  return MessageBox.Show(this,"Save your project before installing? Cancelling keeps the editor open.","KollCut update",
   MessageBoxButtons.OKCancel,MessageBoxIcon.Question)==DialogResult.OK&&SaveProject(false);
 }
 void UpdateDialog(Form settings,Preferences draft,Func<CancellationToken,Updates.Release> lookup=null){
  if(lookup==null)lookup=Updates.Check;
  using(var f=Popup("Settings   /   Updates")){
   f.ClientSize=new Size(604,415);f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=false;
   var version=new Label{Text=EditorName+"    ·    Beta "+Updates.Current,ForeColor=mint,Font=heading.Font};
   var state=new Label{Text="Check GitHub Releases for a newer version."};
   var notes=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.FixedSingle};
   var startup=new CheckBox{Text="Check GitHub on startup   ·   Save in Settings to apply",Checked=draft.CheckUpdates};
   var check=new ActionButton{Text="Check for updates",BackColor=mint,ForeColor=ink};
   var manual=new ActionButton{Text="Open releases"};
   var back=new ActionButton{Text="Back"};
   var trust=new Label{ForeColor=dim,Text=!Updates.PublicChannel?"Dev can check releases. Public installers cannot replace this build.":
    Updates.CanInstall?"Only verified updates can be installed. Setup will reopen KollCut.":"Installation is disabled on this build. Use the releases page."};
   Action<Control,int,int,int,int> add=(c,x,y,w,h)=>{c.SetBounds(x,y,w,h);f.Controls.Add(c);};
   add(version,20,16,560,31);add(state,20,54,560,43);add(notes,20,100,564,157);
   add(trust,20,267,564,40);add(startup,20,307,564,30);
   add(manual,20,358,146,37);add(back,267,358,103,37);add(check,380,358,204,37);
   Theme(f);
   CancellationTokenSource work=null;
   Updates.Release offer=null;
   Action<Updates.Release> display=r=>{
    offer=r.Newer&&Updates.CanInstall?r:null;
    state.Text=r.Newer?"Beta "+r.Number+" is available.":"You’re up to date. Latest public version    ·    "+r.Number;
    notes.Text=String.IsNullOrWhiteSpace(r.body)?"No release notes supplied.":r.body.Replace("\r\n","\n").Replace("\n","\r\n");
    check.Text=offer==null?"Check for updates":"Download and install";
   };
   if(latestRelease!=null)display(latestRelease);
   manual.Click+=delegate{try{Process.Start(new ProcessStartInfo(Updates.Page){UseShellExecute=true});}catch{state.Text=Updates.Page;}};
   back.Click+=delegate{if(work!=null)work.Cancel();else f.Close();};
   f.FormClosing+=delegate(object sender,FormClosingEventArgs e){
    if(work!=null){e.Cancel=true;work.Cancel();return;}
    draft.CheckUpdates=startup.Checked;
   };
   check.Click+=async delegate{
    if(work!=null||busy||job!=null)return;
    var selected=offer;
    if(selected!=null&&MessageBox.Show(f,"Download Beta "+selected.Number+" and install it after verification? You’ll be prompted to save changes before KollCut closes.",
      "Install update",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
    work=new CancellationTokenSource();var token=work.Token;
    check.Enabled=manual.Enabled=startup.Enabled=false;back.Text="Cancel";
    Updates.Package package=null;
    try{
     if(selected==null){
      state.Text="Checking GitHub Releases…";
      var found=await Task.Run(()=>lookup(token));token.ThrowIfCancellationRequested();
      latestRelease=found;display(found);
     }else{
      state.Text="Verifying the signed release…";
      var progress=new Progress<int>(n=>{if(work!=null&&!token.IsCancellationRequested&&!f.IsDisposed)state.Text=n==100?"Verifying installer…":"Downloading    ·    "+n+"%";});
      package=await Task.Run(()=>Updates.Download(selected,token,progress));
      token.ThrowIfCancellationRequested();
      back.Enabled=false;
      if(!ReadyForUpdate()){state.Text="Installation cancelled. Your project is still open.";return;}
      pendingUpdate=package;package=null;
     }
    }catch(Exception ex){
     state.Text=token.IsCancellationRequested?"Cancelled.":ex.Message+"  Try again or open releases.";
    }finally{
     if(package!=null)package.Dispose();
     work.Dispose();work=null;check.Enabled=manual.Enabled=startup.Enabled=back.Enabled=true;back.Text="Back";
    }
    if(pendingUpdate!=null)f.DialogResult=DialogResult.OK;
   };
   if(f.ShowDialog(settings)==DialogResult.OK&&pendingUpdate!=null)settings.DialogResult=DialogResult.Cancel;
  }
 }
 void FinishUpdate(){
  using(var package=pendingUpdate){
   if(package==null)return;
   try{package.Launch();}
   catch(Exception ex){MessageBox.Show(ex.Message+Environment.NewLine+Updates.Page,"KollCut update");}
  }
 }
}
