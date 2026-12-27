using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;
using Microsoft.Win32;

internal class Pair {
 public Rectangle First,Second,Tray,Bar;
 public IntPtr BarHandle;
 public static Pair Detect(){
  var screens=Screen.AllScreens;
  var l=screens.FirstOrDefault(s=>s.DeviceName==@"\\.\DISPLAY2");
  var r=screens.FirstOrDefault(s=>s.DeviceName==@"\\.\DISPLAY1");
  if(l==null||r==null||!r.Primary||l.Primary||l.Bounds.Right!=r.Bounds.Left)return null;
  IntPtr bar=Win.FindWindow("Shell_TrayWnd",null);
  IntPtr t=Win.FindWindowEx(bar,IntPtr.Zero,"TrayNotifyWnd",null);
  if(bar==IntPtr.Zero||t==IntPtr.Zero)return null;
  Rectangle b=Win.Bounds(bar),tray=Win.Bounds(t);
  if(b.Width!=r.Bounds.Width||b.Left!=r.Bounds.Left||b.Bottom!=r.Bounds.Bottom||b.Height<30||b.Height>110||
    tray.Left<=r.Bounds.Left+350||tray.Right>r.Bounds.Right||tray.Width<50||tray.Top<b.Top-2||tray.Bottom>b.Bottom+2)return null;
  var ab=new Win.AB{cb=Marshal.SizeOf(typeof(Win.AB))};
  if((Win.SHAppBarMessage(4,ref ab).ToUInt64()&1)!=0)return null;
  IntPtr sec=IntPtr.Zero;
  while((sec=Win.FindWindowEx(IntPtr.Zero,sec,"Shell_SecondaryTrayWnd",null))!=IntPtr.Zero){
   if(Win.IsWindowVisible(sec)&&l.Bounds.IntersectsWith(Win.Bounds(sec)))return null;
  }
  return new Pair{First=l.Bounds,Second=r.Bounds,Tray=tray,Bar=b,BarHandle=bar};
 }
 public Rectangle Overlay {get{return Rectangle.FromLTRB(Bar.Left,Bar.Top,Tray.Left,Bar.Bottom);}}
 public Rectangle Appbar {get{return new Rectangle(First.Left,First.Bottom-Bar.Height,First.Width,Bar.Height);}}
 public bool Same(Pair other){return other!=null&&other.BarHandle==BarHandle&&other.Tray==Tray&&other.Bar==Bar&&other.First==First&&other.Second==Second;}
}
internal static class Settings {
 public static readonly string app=Application.ExecutablePath;
 public static readonly string startup=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"SpanBar.lnk");
 public static readonly string programs=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
 public static readonly string restore=Path.Combine(programs,"Restore Windows taskbar (SpanBar).lnk");
 public static readonly string normal=Path.Combine(programs,"SpanBar.lnk");
 public static readonly string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SpanBar");
 public static readonly string status=Path.Combine(dir,"state.txt");
 public static bool Enabled{get{return File.Exists(startup);}}
 public static void Link(string link,string args,bool create){
  if(!create&&!File.Exists(link))return;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  try{
   dynamic shortcut=shell.CreateShortcut(link);
   try{
    if(File.Exists(link)&&!String.Equals((string)shortcut.TargetPath,app,StringComparison.OrdinalIgnoreCase))throw new IOException("The existing shortcut belongs to a different installation.");
    if(create){shortcut.TargetPath=app;shortcut.Arguments=args;shortcut.WorkingDirectory=Path.GetDirectoryName(app);shortcut.Description=args=="--restore"?"Close SpanBar and return to the normal Windows taskbar":"Use display 1 alone, then extend from display 2 to display 1";shortcut.Save();}
    else File.Delete(link);
   }finally{Marshal.ReleaseComObject(shortcut);}
  }finally{Marshal.ReleaseComObject(shell);}
 }
 public static void Startup(bool yes){Link(startup,"--silent",yes);}
 public static void Install(){Link(normal,"",true);Link(restore,"--restore",true);Startup(true);}
 public static void Restore(){Startup(false);}
 public static void Save(string message){
  try{Directory.CreateDirectory(dir);File.WriteAllText(status,DateTime.UtcNow.ToString("s")+"Z "+message);}catch{}
 }
 public static bool Light(){
  return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))==1;
 }
}

internal class SpanContext:ApplicationContext {
 public Strip left=new Strip(2),right=new Strip(1);
 public Pair pair;
 public Layout layout;
 byte[] band;
 public List<Pin> pins=new List<Pin>();
 public List<TaskItem> tasks=new List<TaskItem>();
 public List<Slot> slots=new List<Slot>();
 bool light,menuShowing,closing,dirty=true,enabled;
 DateTime poll=DateTime.MinValue,weather=DateTime.MinValue,read=DateTime.MinValue,check=DateTime.MinValue,stat=DateTime.MinValue,zorder=DateTime.MinValue;
 IntPtr foreground;
 int errors=0;
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=175};
 readonly Preview peek=new Preview();
 readonly AppOrder saved=new AppOrder(Path.Combine(Settings.dir,"button-order.txt"));
 readonly ButtonDrag drag;
 readonly System.Windows.Forms.Timer locate=new System.Windows.Forms.Timer{Interval=25};
 bool querying;
 Point anchor;
 DateTime jumpUntil;
 int moved;
 EventWaitHandle stop,menu;
 static bool Equal(Rectangle a,Rectangle b){return a==b;}
 public SpanContext(EventWaitHandle stop,EventWaitHandle menu,bool install){
  this.stop=stop;this.menu=menu;this.enabled=install;
  left.ClickAction=right.ClickAction=Click;
  drag=new ButtonDrag(left,right,RenderOrder,SaveOrder);
  left.Drag=right.Drag=drag;
  left.PressAction=right.PressAction=delegate(Slot s,Point pt){
   if(!menuShowing&&!querying&&!closing){peek.Cancel();drag.Begin(s,pt,slots);}
  };
  peek.Click=Click;
  left.PointAction=right.PointAction=delegate(Strip bar,Hit hit){
   if(!menuShowing&&!querying&&!closing&&!drag.Pending)peek.PointAt(bar,hit);
  };
  locate.Tick+=delegate{try{PositionJump();}catch{locate.Stop();}};
  left.Arrange=right.Arrange=delegate{dirty=true;};
  left.FormClosing+=GuardClose;right.FormClosing+=GuardClose;
  timer.Tick+=delegate{Run();};timer.Start();
 }
 void GuardClose(object o,FormClosingEventArgs e){
  if(e.CloseReason==CloseReason.UserClosing&&!closing){e.Cancel=true;timer.Stop();left.BeginInvoke((Action)(()=>End(false)));}
 }
 void Run(){
  if(closing)return;
  try{
   if(stop.WaitOne(0)){End(false);return;}
   if(menu.WaitOne(0))poll=DateTime.MinValue;
   Tick();errors=0;
  }catch(Exception e){
   Settings.Save("Retry "+e.GetType().Name+" "+e.Message);
   if(++errors>=4)End(false);
  }
 }
 public void End(bool disable){
  if(closing)return;closing=true;
  if(disable)try{Settings.Restore();}catch(Exception e){MessageBox.Show(e.Message,"SpanBar");}
  timer.Stop();Off();
  drag.Dispose();peek.Dispose();locate.Dispose();
  left.Dispose();right.Dispose();
  foreach(var p in pins)if(p.Icon!=null)p.Icon.Dispose();
  foreach(var t in tasks)if(t.Icon!=null)t.Icon.Dispose();
  Settings.Save("Stopped. Native Windows taskbar exposed.");ExitThread();
 }
 void Off(){
  drag.Cancel();peek.Cancel();locate.Stop();
  Boards.Clear();left.Hide();right.Hide();left.Undock();pair=null;
 }
 public static List<Slot> Order(List<Pin> pins,List<TaskItem> tasks){
  var result=new List<Slot>();
  var used=new HashSet<TaskItem>();
  foreach(var p in pins){
   var t=tasks.FirstOrDefault(w=>w.Pin==p);
   if(t!=null)used.Add(t);
   result.Add(new Slot{Pin=p,Task=t});
  }
  foreach(var t in tasks)if(!used.Contains(t))result.Add(new Slot{Task=t,Pin=t.Pin});
  return result;
 }
 public static List<Hit>[] Place(Layout a,List<Slot> all,int height){
  var x=new List<Hit>();var y=new List<Hit>();
  var home=a.Single?y:x;
  home.Add(new Hit(new Rectangle(4,0,a.WeatherW,height),new Slot{Kind="Weather"}));
  home.Add(new Hit(new Rectangle(a.StartX,0,a.W,height),new Slot{Kind="Start"}));
  for(int i=0;i<a.Used;i++){
   int screen=!a.Single&&i<a.A?2:1;
   (screen==2?x:y).Add(new Hit(a.Cell(screen,i,height),all[i]));
  }
  if(a.Used<all.Count)y.Add(new Hit(a.Cell(1,a.Used,height),new Slot{Kind="More"}));
  return new[]{x,y};
 }
 void RenderOrder(List<Slot> values){
  if(pair==null||layout==null)return;
  slots=values;
  var both=Place(layout,values,pair.Bar.Height);
  left.Sync(both[0],light,foreground);right.Sync(both[1],light,foreground);
 }
 void SaveOrder(List<Slot> values){
  try{
   if(values==null)saved.Reset();else saved.Remember(values);
  }catch(Exception e){MessageBox.Show("Couldn't save the button order. "+e.Message,"SpanBar");}
  poll=stat=DateTime.MinValue;
 }
 void RefreshItems(DateTime now){
  List<Pin> previous=null;
  if(now>=read){
   read=now.AddSeconds(8);var data=Items.ReadBand();
   if(band==null||!data.SequenceEqual(band)){
    var newPins=Items.Pins(data);
    if(data.Length>6&&newPins.Count==0)throw new InvalidDataException("Unable to load Windows pins.");
    previous=pins;pins=newPins;band=data;
   }
   light=Settings.Light();
   Backdrop.Refresh(left,pair.First,pair.Bar.Height,light);
   Backdrop.Refresh(right,pair.Second,pair.Bar.Height,light);
  }
  var old=tasks;tasks=Items.Windows(old,pins);
  slots=saved.Apply(Order(pins,tasks));
  int height=pair.Bar.Height;
  var previousLayout=layout;
  layout=new Layout(pair.Appbar.Width,pair.Overlay.Width,height,slots.Count);
  if(previousLayout==null||previousLayout.Single!=layout.Single){
   peek.Cancel();stat=DateTime.MinValue;
  }
  if(left.Parts.Count+right.Parts.Count!=Math.Min(slots.Count,layout.A+layout.B)+2)stat=DateTime.MinValue;
  RenderOrder(slots);
  foreach(var t in old)if(!tasks.Contains(t)&&t.Icon!=null)t.Icon.Dispose();
  if(previous!=null)foreach(var p in previous)if(p.Icon!=null)p.Icon.Dispose();
 }
 public static bool Covers(IntPtr h,Rectangle monitor){
  if(h==IntPtr.Zero||!Win.IsWindowVisible(h)||Win.IsIconic(h)||Win.Cloak(h))return false;
  string cls=Win.Class(h);
  if(cls=="Progman"||cls=="WorkerW"||cls=="Shell_TrayWnd"||cls=="Windows.UI.Core.CoreWindow"||cls=="Shell_SecondaryTrayWnd"||cls=="MultitaskingViewFrame")return false;
  if(Win.IsZoomed(h)&&(Win.GetWindowLong(h,-16)&0x00c00000)!=0)return false;
  var b=Win.Bounds(h);
  return b.Contains(monitor);
 }
 void Reorder(Strip f,Rectangle r,bool hide,bool verify){
  if(hide){if(f.Visible)f.Hide();return;}
  if(!f.Visible||!Equal(f.Bounds,r)){f.Put(r);return;}
  if(verify&&!menuShowing){
   var top=Win.GetAncestor(Win.WindowFromPoint(new Point(r.Left+8,r.Top+r.Height/2)),2);
   if(top==pair.BarHandle)Win.SetWindowPos(f.Handle,new IntPtr(-1),0,0,0,0,0x213);
  }
 }
 void Tick(){
  var now=DateTime.UtcNow;
  if(now>=check||dirty){
   dirty=false;check=now.AddMilliseconds(700);
   var cur=Pair.Detect();
   if(cur==null){
    if(pair!=null)Off();
    if(now>=stat){Settings.Save("Waiting for display 2 beside primary display 1 with the normal bottom Windows tray.");stat=now.AddSeconds(10);}
    return;
   }
   if(!cur.Same(pair)){
    bool reposition=pair==null||cur.First!=pair.First||cur.Second!=pair.Second||cur.Bar.Height!=pair.Bar.Height||cur.BarHandle!=pair.BarHandle;
    if(reposition)drag.Cancel();
    if(reposition&&left.Registered)left.Undock();
    pair=cur;
    if(reposition)read=DateTime.MinValue;
    poll=DateTime.MinValue;stat=DateTime.MinValue;
   }
  }
  if(pair==null)return;
  var h=Win.GetForegroundWindow();
  Boards.Check(h,false);
  if(h!=foreground){
   foreground=h;left.Active=right.Active=h;
   left.Invalidate();right.Invalidate();
  }
  if(now>=weather){Home.Update();weather=now.AddSeconds(60);}
  if(now>=poll&&!menuShowing&&!drag.Pending){
   poll=now.AddMilliseconds(650);
   RefreshItems(now);
  }
  if(layout==null)return;
  if(layout.Single){
   if(left.Visible)left.Hide();
   if(left.Registered)left.Undock();
  }else if(!left.Registered&&!left.DockAt(pair.First,pair.Bar.Height)){
   Off();Settings.Save("Windows could not reserve space on display 2.");return;
  }
  Boards.Set(pair.First,pair.Second,pair.Bar.Height,layout.Single);
  bool verify=now>=zorder;if(verify)zorder=now.AddMilliseconds(160);
  if(!layout.Single)Reorder(left,pair.Appbar,Covers(h,pair.First),verify);
  Reorder(right,pair.Overlay,now<pauseUntil||Covers(h,pair.Second),verify);
  if(right.Visible)Tray.Ensure(right.Handle);
  if(enabled){Settings.Install();enabled=false;}
  if(now>=stat){
   stat=now.AddSeconds(10);
   var a=Win.GetAncestor(Win.WindowFromPoint(new Point(left.Left+5,left.Top+15)),2);
   var b=Win.GetAncestor(Win.WindowFromPoint(new Point(right.Left+5,right.Top+15)),2);
   var t=Win.GetAncestor(Win.WindowFromPoint(new Point(pair.Tray.Left+10,pair.Tray.Top+15)),2);
   var main=Screen.FromPoint(new Point(pair.Second.Left+10,pair.Second.Top+20));
   var other=Screen.FromPoint(new Point(pair.First.Left+10,pair.First.Top+20));
   Settings.Save(String.Format("Pins={0} Windows={1} Buttons={2} Left={3}/{4} Right={5}/{6} Overflow={7} StartAt={8} Weather={9} Autostart={10} Registered={11} CoversLeft={12} CoversRight={13} TrayNative={14} LeftVisible={15} RightVisible={16} LeftBar={17} RightBar={18} Tray={19} LeftWork={20} RightWork={21}",
    pins.Count,tasks.Count,slots.Count,left.Parts.Count(i=>i.S.Kind==null),layout.A,right.Parts.Count(i=>i.S.Kind==null),layout.B,slots.Count-layout.Used,layout.StartX,Home.Degrees.Length!=0,Settings.Enabled,left.Registered,a==left.Handle,b==right.Handle,t==pair.BarHandle,left.Visible,right.Visible,left.Visible?left.Bounds:Rectangle.Empty,right.Bounds,pair.Tray,other.WorkingArea,main.WorkingArea)+" HomeDisplay="+(layout.Single?1:2)+" Panel="+Boards.Report+" Wallpaper="+(left.Wall!=null)+","+(right.Wall!=null)+" TrayOnly="+Tray.Applied(pair)+" Live="+peek.LiveCount+" Labels="+peek.LabelCount+" TitleOnly="+peek.FallbackCount+" Menu="+Jump.Result+" SavedOrder="+saved.Count);
  }
 }
 void Launch(Slot s){
  try{s.Pin.Launch();}catch(Exception e){MessageBox.Show(e.Message,"SpanBar");}
 }
 void Click(Slot s,MouseButtons b){
  peek.Cancel();locate.Stop();
  if(menuShowing||querying)return;
  if(b==MouseButtons.Right){
   if(s==null)Menu(null,false);
   else if(s.Kind=="More")Menu(null,true);
   else NativeMenu(s);
   return;
  }
  if(s==null)return;
  if(b==MouseButtons.Middle){if(s.Pin!=null)Launch(s);return;}
  if(b!=MouseButtons.Left)return;
  if(s.Kind=="More"){Menu(null,true);return;}
  if(s.Kind!=null){Boards.Prepare();Home.Toggle(s.Kind);return;}
  if(s.Task!=null&&Win.IsWindow(s.Task.H)){
   IntPtr handle=s.Task.H;
   if(Win.GetForegroundWindow()==handle&&!Win.IsIconic(handle)&&(Win.GetWindowLong(handle,-16)&0x20000)!=0)Win.ShowWindowAsync(handle,6);
   else Win.Activate(handle);
  }else if(s.Pin!=null)Launch(s);
  poll=DateTime.MinValue;
 }
 void NativeMenu(Slot s){
  querying=true;anchor=Cursor.Position;moved=0;
  ThreadPool.QueueUserWorkItem(delegate{
   bool success=Jump.Query(s,true)>0;
   try{left.BeginInvoke((Action)delegate{
    querying=false;
    if(closing||pair==null)return;
    if(!success){
     if(s.Task==null||tasks.Contains(s.Task))Menu(s,false);
     return;
    }
    read=DateTime.MinValue;
    if(s.Kind==null){
     jumpUntil=DateTime.UtcNow.AddMilliseconds(850);
     locate.Start();PositionJump();
    }
   });}catch{}
  });
 }
 void PositionJump(){
  if(DateTime.UtcNow>jumpUntil||moved>=3||pair==null){locate.Stop();return;}
  var h=Win.GetForegroundWindow();
  if(Win.Class(h)!="Windows.UI.Core.CoreWindow"||Win.Cloak(h)||!Win.IsWindowVisible(h))return;
  if(!String.Equals(Path.GetFileName(Win.AppInfo(Win.ProcessID(h))[0]),"ShellExperienceHost.exe",StringComparison.OrdinalIgnoreCase))return;
  var b=Win.Bounds(h);if(b.Width<170||b.Width>760||b.Height<55)return;
  var r=pair.First.Contains(anchor)?pair.First:pair.Second;
  int x=Math.Max(r.Left,Math.Min(r.Right-b.Width,anchor.X-b.Width/2));
  int y=Math.Max(r.Top,r.Bottom-pair.Bar.Height-b.Height);
  if(x==b.Left&&y==b.Top){locate.Stop();return;}
  moved++;
  Win.SetWindowPos(h,IntPtr.Zero,x,y,0,0,0x4215);
 }
 static string Clean(string label){
  return (label.Length>58?label.Substring(0,55)+"…":label).Replace("&","&&");
 }
 void Menu(Slot s,bool more){
  if(menuShowing||closing)return;
  var cm=new ContextMenuStrip{ShowImageMargin=true,Font=SystemFonts.MenuFont};
  cm.RenderMode=ToolStripRenderMode.System;
  if(more&&layout!=null){
   foreach(var item in slots.Skip(layout.Used)){
    var entry=item;
    cm.Items.Add(Clean(entry.Label),entry.Icon,delegate{if(entry.Task!=null)Win.Activate(entry.Task.H);else if(entry.Pin!=null)Launch(entry);});
   }
  }else if(s!=null&&s.Kind==null){
   if(s.Task!=null){
    cm.Items.Add(Clean(s.Task.Title),null,delegate{Win.Activate(s.Task.H);});
    if(!Win.IsIconic(s.Task.H))cm.Items.Add("Minimize",null,delegate{Win.ShowWindowAsync(s.Task.H,6);});
   }
   if(s.Pin!=null)cm.Items.Add("Open "+Clean(s.Pin.Name),null,delegate{Launch(s);});
   if(s.Task!=null)cm.Items.Add("Close window",null,delegate{Win.PostMessage(s.Task.H,0x10,IntPtr.Zero,IntPtr.Zero);});
  }else if(s!=null){
   if(s.Kind=="Start"){
    cm.Items.Add("Task Manager",null,delegate{Process.Start("taskmgr.exe");});
    cm.Items.Add("Settings",null,delegate{Process.Start("ms-settings:");});
    cm.Items.Add("File Explorer",null,delegate{Process.Start("explorer.exe");});
   }else cm.Items.Add("Widgets",null,delegate{Home.Toggle("Weather");});
  }else{
  cm.Items.Add("Task Manager",null,delegate{Process.Start("taskmgr.exe");});
  cm.Items.Add("Taskbar settings",null,delegate{Process.Start("ms-settings:taskbar");});
  cm.Items.Add(new ToolStripSeparator());
  var header=new ToolStripMenuItem(layout.Single?"SpanBar   ·   Display 1":"SpanBar   ·   2 → 1");
  header.Enabled=false;cm.Items.Add(header);
  var startup=new ToolStripMenuItem("Start when I sign in"){Checked=Settings.Enabled};
  startup.Click+=delegate{try{Settings.Startup(!Settings.Enabled);}catch(Exception e){MessageBox.Show(e.Message,"SpanBar");}};
  cm.Items.Add(startup);
  var reset=new ToolStripMenuItem("Reset app order"){Enabled=saved.Count!=0};
  reset.Click+=delegate{SaveOrder(null);};
  cm.Items.Add(reset);
  cm.Items.Add("Show Windows taskbar for 15 seconds",null,delegate{
   left.BeginInvoke((Action)delegate{pauseUntil=DateTime.UtcNow.AddSeconds(15);right.Hide();});
  });
  cm.Items.Add("Restore Windows taskbar and exit",null,delegate{left.BeginInvoke((Action)delegate{End(true);});});
  }
  cm.Closed+=delegate{menuShowing=false;left.BeginInvoke((Action)delegate{cm.Dispose();});};
  menuShowing=true;
  cm.Show(Cursor.Position,ToolStripDropDownDirection.AboveRight);
 }
 DateTime pauseUntil=DateTime.MinValue;
}
