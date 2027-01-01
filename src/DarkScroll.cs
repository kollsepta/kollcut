using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Keep the native edit/list keyboard, selection and wheel handling. An existing
// KollCut rail covers only the non-client scrollbar, even on docked controls.
sealed class DarkScroll:NativeWindow {
 [StructLayout(LayoutKind.Sequential)] struct Info { public int size,mask,min,max,page,pos,track; }
 [DllImport("user32.dll")] static extern bool GetScrollInfo(IntPtr h,int bar,ref Info info);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h,string name,string list);
 readonly Control field;
 readonly Rail rail=new Rail(true){AccessibleName="Scroll vertically",TabStop=false,Visible=false};
 bool syncing,queued;
 public static void Attach(Control c){
  var text=c as TextBox;
  if((text!=null&&text.Multiline&&(text.ScrollBars&ScrollBars.Vertical)!=0)||c is CheckedListBox||c.GetType()==typeof(ListBox))
   new DarkScroll(c);
  else if(c is ScrollableControl&&((ScrollableControl)c).AutoScroll||c is ComboBox){
   c.HandleCreated+=delegate{NativeTheme(c);};if(c.IsHandleCreated)NativeTheme(c);
  }
 }
 static void NativeTheme(Control c){
  if(Compatibility.Portable)return;
  try{SetWindowTheme(c.Handle,"DarkMode_Explorer",null);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
 }
 DarkScroll(Control c){
  field=c;
  c.HandleCreated+=delegate{Bind();};
  c.VisibleChanged+=delegate{Queue();};c.LocationChanged+=delegate{Queue();};
  c.Disposed+=delegate{rail.Dispose();};
  rail.ValueChanged+=delegate{
   if(syncing||!field.IsHandleCreated)return;
   var list=field as ListBox;
   if(list!=null){if(list.Items.Count>0)list.TopIndex=rail.Value;}
   else{
    int first=SendMessage(Handle,0xce,IntPtr.Zero,IntPtr.Zero).ToInt32();
    SendMessage(Handle,0xb6,IntPtr.Zero,new IntPtr(rail.Value-first));
   }
   Queue();
  };
  if(c.IsHandleCreated)Bind();
 }
 void Bind(){AssignHandle(field.Handle);Queue();}
 void Queue(){
  if(queued||field.IsDisposed||!field.IsHandleCreated)return;
  queued=true;field.BeginInvoke(new Action(Sync));
 }
 void Sync(){
  queued=false;
  if(field.IsDisposed||rail.IsDisposed||!field.IsHandleCreated||field.Parent==null)return;
  var info=new Info{size=Marshal.SizeOf(typeof(Info)),mask=7};
  int border=field.PointToScreen(Point.Empty).X-field.Parent.PointToScreen(field.Location).X;
  int width=field.Width-field.ClientSize.Width-2*border;
  if(!field.Visible||width<6||!GetScrollInfo(Handle,1,ref info)){rail.Visible=false;return;}
  syncing=true;
  try{
   if(rail.Parent!=field.Parent)field.Parent.Controls.Add(rail);
   rail.SetBounds(field.Right-border-width,field.Top+border,width,field.ClientSize.Height);
   rail.Maximum=Math.Max(0,info.max);rail.LargeChange=Math.Max(1,info.page);rail.SmallChange=3;
   rail.Enabled=info.page>0&&info.max>=info.page;rail.Value=info.pos;rail.Visible=true;rail.BringToFront();
  }finally{syncing=false;}
 }
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  switch(m.Msg){
   case 5:case 12:case 15:case 0x115:case 0x20a:case 0x100:case 0x197:case 0x186:case 0xb6:Queue();break;
  }
 }
}
