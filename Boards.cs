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
 static Rectangle target,source;
 static int height;
 static IntPtr last;
 static DateTime until;
 static int attempts;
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
  var id=TypeOf(Win.ProcessID(h));
  if(id!="SearchHost"&&id!="StartMenuExperienceHost"){until=DateTime.MinValue;return;}
  IntPtr w=IntPtr.Zero;
  for(int i=0;i<48;i++){
   w=Win.FindWindowEx(IntPtr.Zero,w,"Windows.UI.Core.CoreWindow",null);
   if(w==IntPtr.Zero)break;
   Place(w,false);
  }
 }
 static void Place(IntPtr h,bool widget,bool prepare=false){
  if(!prepare&&(!Win.IsWindowVisible(h)||Win.Cloak(h)))return;
  var r=Win.Bounds(h);
  if(r.Width<160||r.Height<120||!source.Contains(r.Left+r.Width/2,r.Top+r.Height/2))return;
  string name=TypeOf(Win.ProcessID(h));
  if(widget?(name!="WidgetBoard"&&name!="Widgets"):(name!="StartMenuExperienceHost"&&name!="SearchHost"))return;
  if(r.Width>target.Width+16||r.Height>target.Height+16)return;
  int x=widget?target.Left+Math.Max(-8,Math.Min(0,r.Left-source.Left)):target.Left+(target.Width-r.Width)/2;
  int y=widget?target.Top+Math.Max(-8,Math.Min(0,r.Top-source.Top)):Math.Max(target.Top,target.Bottom-height-r.Height);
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
