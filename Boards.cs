using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal static class Boards {
 delegate void StatusEvent(IntPtr hook,uint ev,IntPtr h,int obj,int child,uint thread,uint time);
 [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr dll,StatusEvent call,uint pid,uint tid,uint flags);
 [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
 static StatusEvent handler=Observe;
 static List<IntPtr> hooks=new List<IntPtr>();
 // Start can reposition itself after the Windows key opens it. Watch just
 // these shell processes for that second move, leaving all key input to Windows.
 static readonly Dictionary<string,KeyValuePair<uint,IntPtr>> panels=new Dictionary<string,KeyValuePair<uint,IntPtr>>();
 const uint LocationChanged=0x800B;
 static void Track(string name,uint pid){
  KeyValuePair<uint,IntPtr> old;
  if(panels.TryGetValue(name,out old)){
   if(old.Key==pid)return;
   UnhookWinEvent(old.Value);panels.Remove(name);
  }
  IntPtr hook=SetWinEventHook(LocationChanged,LocationChanged,IntPtr.Zero,handler,pid,0,2);
  if(hook!=IntPtr.Zero)panels[name]=new KeyValuePair<uint,IntPtr>(pid,hook);
 }
 static Rectangle target,source;
 static int height;
 static IntPtr last;
 static DateTime until;
 static int attempts;
 // During keyboard activation the shell can move a still-cloaked window,
 // then make it visible a frame later. Check again during that short gap.
 static readonly Timer opening=new Timer{Interval=25};
 static IntPtr openingMenu;
 static int frames;
 static Boards(){
  opening.Tick+=delegate{
   if(--frames<=0||target.IsEmpty||!Win.IsWindow(openingMenu))opening.Stop();
   if(!opening.Enabled)return;
   try{Check(openingMenu,false);}catch{opening.Stop();}
  };
 }
 public static string Report="Ready";
 static string start="pending",search="pending",widgets="pending";
 static readonly Dictionary<IntPtr,Rectangle> originals=new Dictionary<IntPtr,Rectangle>();
 static readonly Dictionary<IntPtr,uint> owners=new Dictionary<IntPtr,uint>();
 static bool primary;
 public static void Set(Rectangle left,Rectangle right,int bar,bool onPrimary){
  var next=onPrimary?right:left;
  var other=onPrimary?left:right;
  if(target==next&&source==other&&height==bar&&primary==onPrimary&&hooks.Count>0)return;
  primary=onPrimary;target=next;source=other;height=bar;
  opening.Stop();openingMenu=IntPtr.Zero;
  last=IntPtr.Zero;attempts=0;until=DateTime.MinValue;
  start=search=widgets="pending";Report="Ready";
  if(primary){originals.Clear();owners.Clear();}
  if(hooks.Count==0)
   foreach(uint ev in new uint[]{3,0x8018,0x8002})hooks.Add(SetWinEventHook(ev,ev,IntPtr.Zero,handler,0,0,2));
  Prepare();
 }
 // Align the existing shell surfaces before their first animation. No windows are opened here.
 public static void Prepare(){
  if(target.IsEmpty)return;
  foreach(var cls in new[]{"Windows.UI.Core.CoreWindow","WindowsDashboard"}){
   IntPtr w=IntPtr.Zero;
   for(int i=0;i<48;i++){
    w=Win.FindWindowEx(IntPtr.Zero,w,cls,null);
    if(w==IntPtr.Zero)break;
    Place(w,cls=="WindowsDashboard",true);
   }
  }
 }
 public static void Clear(){
  opening.Stop();openingMenu=IntPtr.Zero;
  foreach(var panel in panels.Values)UnhookWinEvent(panel.Value);
  panels.Clear();
  foreach(var hook in hooks)if(hook!=IntPtr.Zero)UnhookWinEvent(hook);
  hooks.Clear();target=Rectangle.Empty;last=IntPtr.Zero;
  if(Screen.AllScreens.Any(s=>s.Bounds==source)){
   foreach(var entry in originals){
    IntPtr h=entry.Key;
    if(Win.IsWindow(h)&&owners[h]==Win.ProcessID(h)&&TypeOf(owners[h])!="")
     Win.SetWindowPos(h,IntPtr.Zero,entry.Value.X,entry.Value.Y,0,0,0x4215);
   }
  }
  originals.Clear();owners.Clear();
 }
 static void Observe(IntPtr hook,uint ev,IntPtr h,int obj,int child,uint thread,uint time){
  try{
   if(obj!=0||child!=0||h==IntPtr.Zero)return;
   if(Win.Class(h)=="Windows.UI.Core.CoreWindow"){
    string id=TypeOf(Win.ProcessID(h));
    if(id!="StartMenuExperienceHost"&&id!="SearchHost")return;
    if(ev!=LocationChanged||openingMenu!=h||!opening.Enabled){
     openingMenu=h;frames=10;opening.Start();
    }
    Check(h,ev!=LocationChanged);
    return;
   }
   if(ev==3||ev==0x8018||Win.Class(h)=="WindowsDashboard")Check(h,true);
  }catch{}
 }
 public static void Check(IntPtr h,bool fresh){
  if(target.IsEmpty||h==IntPtr.Zero)return;
  var now=DateTime.UtcNow;
  if(h!=last||fresh){last=h;until=now.AddSeconds(2);attempts=0;}
  if(now>until||attempts>=5)return;
  var c=Win.Class(h);
  bool widget=c=="WindowsDashboard";
  if(!widget&&c!="Windows.UI.Core.CoreWindow"){until=DateTime.MinValue;return;}
  if(widget){Place(h,true);return;}
  var pid=Win.ProcessID(h);
  var id=TypeOf(pid);
  if(id!="SearchHost"&&id!="StartMenuExperienceHost"){until=DateTime.MinValue;return;}
  Track(id,pid);
  IntPtr w=IntPtr.Zero;
  for(int i=0;i<48;i++){
   w=Win.FindWindowEx(IntPtr.Zero,w,"Windows.UI.Core.CoreWindow",null);
   if(w==IntPtr.Zero)break;
   Place(w,false);
  }
 }
 internal static Point MenuOrigin(Rectangle screen,int bar,Size size){
  return new Point(screen.Left+(screen.Width-size.Width)/2,Math.Max(screen.Top,screen.Bottom-bar-size.Height));
 }
 static void Place(IntPtr h,bool widget,bool prepare=false){
  if(!prepare&&(!Win.IsWindowVisible(h)||Win.Cloak(h)))return;
  var r=Win.Bounds(h);
  if(r.Width<160||r.Height<120)return;
  var centre=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
  if(!prepare&&target.Contains(centre))return;
  uint pid=Win.ProcessID(h);
  string name=TypeOf(pid);
  if(widget?(name!="WidgetBoard"&&name!="Widgets"):(name!="StartMenuExperienceHost"&&name!="SearchHost"))return;
  if(!widget)Track(name,pid);
  if(target.Contains(centre)||((widget||prepare)&&!source.Contains(centre)))return;
  if(r.Width>target.Width+16||r.Height>target.Height+16)return;
  Point menu=MenuOrigin(target,height,r.Size);
  int x=widget?target.Left+Math.Max(-8,Math.Min(0,r.Left-source.Left)):menu.X;
  int y=widget?target.Top+Math.Max(-8,Math.Min(0,r.Top-source.Top)):menu.Y;
  if(!prepare)attempts++;
  if(!primary&&(!originals.ContainsKey(h)||owners[h]!=Win.ProcessID(h))){
   originals[h]=r;owners[h]=Win.ProcessID(h);
  }
  bool ok=Win.SetWindowPos(h,IntPtr.Zero,x,y,0,0,0x4215);
  string value=x+","+y+(ok?"":"-err"+Marshal.GetLastWin32Error())+(prepare?"-prepared":"-shown");
  if(widget)widgets=value;else if(name=="SearchHost")search=value;else start=value;
  Report="Start="+start+" Search="+search+" Widgets="+widgets;
 }
 static readonly HashSet<string> Names=new HashSet<string>(new[]{"StartMenuExperienceHost","WidgetBoard","Widgets","SearchHost"},StringComparer.OrdinalIgnoreCase);
 public static string TypeOf(uint pid){
  try{
   using(var p=Process.GetProcessById((int)pid)){
    string n=p.ProcessName;if(Names.Contains(n))return n;
   }
  }catch{}
  return "";
 }
 public static string Inspect(){
  var lines=new StringBuilder();
  var wanted=new Dictionary<uint,string>();
  foreach(string n in Names)foreach(var p in Process.GetProcessesByName(n))using(p)wanted[(uint)p.Id]=n;
  IntPtr front=Win.GetForegroundWindow();
  lines.AppendLine("Front "+Win.Class(front)+" "+TypeOf(Win.ProcessID(front))+" "+Win.Bounds(front));
  IntPtr h=IntPtr.Zero;
  var seen=new HashSet<IntPtr>();
  while((h=Win.FindWindowEx(IntPtr.Zero,h,null,null))!=IntPtr.Zero&&seen.Add(h)){
   string name;
   if(wanted.TryGetValue(Win.ProcessID(h),out name)){
    var b=Win.Bounds(h);
    if(b.Width<150||b.Height<100)continue;
    lines.AppendLine(String.Format("{0} {1} {2} {3} vis={4} cloaked={5} active={6} style={7:X} ext={8:X}",name,h,Win.Class(h),b,Win.IsWindowVisible(h),Win.Cloak(h),Win.GetForegroundWindow()==h,Win.GetWindowLong(h,-16),Win.GetWindowLong(h,-20)));
   }
  }
  return lines.ToString();
 }
}
