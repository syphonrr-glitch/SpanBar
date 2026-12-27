using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Drawing.Imaging;
using Microsoft.Win32;
using System.Windows.Forms;

internal sealed class Pin {
 public string Name="",App="",PathName="",Target="";
 public byte[] Data;
 public Bitmap Icon;
 public void Launch(){
  var data=GCHandle.Alloc(Data,GCHandleType.Pinned);
  try{
   var e=new Win.Exec{size=Marshal.SizeOf(typeof(Win.Exec)),mask=0x00000004 | 0x00000100,show=1,list=data.AddrOfPinnedObject()};
   if(!Win.ShellExecuteEx(ref e))throw new InvalidOperationException("Windows couldn't open this shortcut. Open it from Start or pin it again.");
  }finally{data.Free();}
 }
}
internal sealed class TaskItem {
 public IntPtr H;
 public uint Pid;
 public string Title="",App="",Exe="",Class="",Package="";
 public Bitmap Icon;
 public Pin Pin;
}
internal static class Items {
 static readonly uint self=(uint)Process.GetCurrentProcess().Id;
 public static Bitmap Extract(IntPtr pidl,string path){
  Guid iid=typeof(Win.Images).GUID;Win.Images f=null;IntPtr hb=IntPtr.Zero;
  try{
   if(pidl!=IntPtr.Zero){if(Win.SHCreateItemFromIDList(pidl,ref iid,out f)!=0)return null;}
   else if(String.IsNullOrWhiteSpace(path)||Win.SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out f)!=0)return null;
   if(f.GetImage(new Size(32,32),5,out hb)!=0||hb==IntPtr.Zero)return null;
   using(var b=Bitmap.FromHbitmap(hb)){
    var r=new Rectangle(0,0,b.Width,b.Height);
    var px=b.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
    try{
     var copy=new Bitmap(b.Width,b.Height,px.Stride,PixelFormat.Format32bppPArgb,px.Scan0);
     using(copy){
      var separate=new Bitmap(b.Width,b.Height,PixelFormat.Format32bppPArgb);
      using(var dst=Graphics.FromImage(separate)){dst.DrawImageUnscaled(copy,0,0);}
      return separate;
     }
    }finally{b.UnlockBits(px);}
   }
  }catch{return null;}finally{if(hb!=IntPtr.Zero)Win.DeleteObject(hb);if(f!=null)Marshal.ReleaseComObject(f);}
 }
 public static bool HasPixels(Bitmap icon){
  if(icon==null)return false;
  for(int x=1;x<icon.Width;x+=3)for(int y=1;y<icon.Height;y+=3)if(icon.GetPixel(x,y).A>25)return true;
  return false;
 }
 public static Bitmap AppIcon(IntPtr h,string exe,string pkg){
  Bitmap b=null;
  if(pkg.Contains("!"))b=Extract(IntPtr.Zero,@"shell:AppsFolder\"+pkg);
  if(HasPixels(b))return b;if(b!=null)b.Dispose();
  try{
   IntPtr a=IntPtr.Zero;
   foreach(int size in new[]{1,2,0}){
    Win.SendMessageTimeout(h,0x7f,new IntPtr(size),IntPtr.Zero,2,55,out a);
    if(a!=IntPtr.Zero)break;
   }
   if(a==IntPtr.Zero)a=Win.GetClassLong(h,-14);
   if(a==IntPtr.Zero)a=Win.GetClassLong(h,-34);
   if(a!=IntPtr.Zero){using(Icon icon=Icon.FromHandle(a))return icon.ToBitmap();}
  }catch{}
  return Extract(IntPtr.Zero,exe);
 }
 public static byte[] ReadBand(){
  return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband","Favorites",null) as byte[]??new byte[0];
 }
 public static List<Pin> Pins(byte[] data){
  var pins=new List<Pin>();dynamic shell=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   for(int i=0;i+6<data.Length;){
    int len=BitConverter.ToInt32(data,i+1);i+=5;
    if(len<4||len>data.Length-i)break;
    int pos=0;
    while(pos<len-2){int size=BitConverter.ToUInt16(data,i+pos);if(size<2||size>len-2-pos)break;pos+=size;}
    if(pos!=len-2||BitConverter.ToUInt16(data,i+pos)!=0)break;
    var pin=new Pin();pin.Data=new byte[len];Buffer.BlockCopy(data,i,pin.Data,0,len);i+=len;
    var g=GCHandle.Alloc(pin.Data,GCHandleType.Pinned);
    try{
     var p=g.AddrOfPinnedObject();
     pin.Name=Win.PidlName(p,0);pin.PathName=Win.PidlName(p,0x80028000);
     pin.App=Win.AppId(IntPtr.Zero,p);
     if(pin.PathName.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) && File.Exists(pin.PathName)){
      dynamic shortcut=shell.CreateShortcut(pin.PathName);
      try{pin.Target=(string)shortcut.TargetPath??"";}finally{Marshal.ReleaseComObject(shortcut);}
     }
     if(String.IsNullOrEmpty(pin.Name))continue;
     if(pin.Name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))pin.Name=pin.Name.Substring(0,pin.Name.Length-4);
     pin.Icon=Extract(p,"");
     if(!HasPixels(pin.Icon)){if(pin.Icon!=null)pin.Icon.Dispose();pin.Icon=Extract(IntPtr.Zero,pin.Target);}
     pins.Add(pin);
    }catch{}finally{g.Free();}
   }
  }finally{if(shell!=null)Marshal.ReleaseComObject(shell);}
  return pins;
 }
 static bool Eq(string a,string b){return !String.IsNullOrEmpty(a)&&String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 public static Pin Match(TaskItem t,List<Pin> pins){
  var p=pins.FirstOrDefault(a=>Eq(a.App,t.App)||Eq(a.App,t.Package));
  if(p!=null)return p;
  if(t.Class=="CabinetWClass"||t.Class=="ExploreWClass")return pins.FirstOrDefault(a=>a.App=="Microsoft.Windows.Explorer"||Eq(a.Name,"File Explorer"));
  string file=Path.GetFileName(t.Exe).ToLowerInvariant();
  if(file=="steamwebhelper.exe")return pins.FirstOrDefault(a=>Eq(a.Name,"Steam"));
  if(file=="steamlink.exe")return pins.FirstOrDefault(a=>Eq(a.Name,"Steam Link"));
  if(file=="chrome.exe" && !t.App.StartsWith("Chrome._crx_"))return pins.FirstOrDefault(a=>Eq(a.Name,"Google Chrome"));
  if(file=="explorer.exe"||file=="applicationframehost.exe")return null;
  p=pins.FirstOrDefault(a=>Eq(a.Target,t.Exe)&&!a.App.Contains("_crx_"));
  if(p!=null)return p;
  return pins.FirstOrDefault(a=>Eq(a.Name,t.Title)||Eq(a.Name,Path.GetFileNameWithoutExtension(t.Exe)));
 }
 public static List<TaskItem> Windows(List<TaskItem> previous,List<Pin> pins){
  var map=previous.ToDictionary(t=>t.H);
  var open=new List<TaskItem>();
  Win.EnumWindows(delegate(IntPtr h,IntPtr _){
   try{
    if(!Win.IsWindowVisible(h))return true;
    var pid=Win.ProcessID(h);if(pid==self)return true;
    int style=Win.GetWindowLong(h,-20);
    if((style&0x40000)==0 && ((style&0x08000080)!=0||Win.GetWindow(h,4)!=IntPtr.Zero))return true;
    if(Win.Cloak(h))return true;
    string title=Win.Title(h);if(String.IsNullOrWhiteSpace(title))return true;
    string cls=Win.Class(h);
    switch(cls){
     case "Windows.UI.Core.CoreWindow":case "ApplicationFrameInputSinkWindow":case "Progman":case "WorkerW":
     case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":case "Shell_InputSwitchTopLevelWindow":
     case "MultitaskingViewFrame":case "Windows.UI.Composition.DesktopWindowContentBridge":case "XamlExplorerHostIslandWindow":
     case "ForegroundStaging":case "Shell_Dialog":case "SysShadow":case "IME":return true;
    }
    if(Win.Bounds(h).Width<=0)return true;
    TaskItem t;
    if(!map.TryGetValue(h,out t)||t.Pid!=pid){
     var info=Win.AppInfo(pid);
     t=new TaskItem{H=h,Pid=pid,Exe=info[0],Package=info[1],Title=title,Class=cls,App=Win.AppId(h,IntPtr.Zero)};
     if(t.Exe.EndsWith(@"\NVIDIA Overlay.exe",StringComparison.OrdinalIgnoreCase)&&!Win.IsIconic(h) && (style&8)!=0)return true;
     t.Icon=AppIcon(h,t.Exe,t.Package);
    }
    t.Title=title;t.Pin=Match(t,pins);open.Add(t);
   }catch{}
   return true;
  },IntPtr.Zero);
  var found=new HashSet<IntPtr>(open.Select(t=>t.H));
  var old=previous.Where(t=>found.Contains(t.H)&&open.Contains(t)).ToList();
  old.AddRange(open.Where(t=>!old.Contains(t)).Reverse());return old;
 }
}
