using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The native taskbar normally has one full rectangular region. Limit drawing
// to the notification area only while SpanBar is visibly covering the rest.
// A separate lifetime guard releases that restriction if the main app exits.
internal sealed class Tray {
 [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
 [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr h,IntPtr r);
 [DllImport("user32.dll",SetLastError=true)]static extern int SetWindowRgn(IntPtr h,IntPtr r,bool draw);
 [DllImport("gdi32.dll")]static extern int GetRgnBox(IntPtr r,out Win.R rect);
 [DllImport("user32.dll")]static extern bool IsHungAppWindow(IntPtr h);
 static Rectangle Read(IntPtr window){
  IntPtr r=CreateRectRgn(0,0,0,0);
  if(r==IntPtr.Zero)return Rectangle.Empty;
  try{
   if(GetWindowRgn(window,r)!=2)return Rectangle.Empty;
   Win.R box;return GetRgnBox(r,out box)==2?box.Rect:Rectangle.Empty;
  }finally{Win.DeleteObject(r);}
 }
 static bool Put(IntPtr window,Rectangle box){
  if(box.IsEmpty)return false;
  IntPtr r=CreateRectRgn(box.Left,box.Top,box.Right,box.Bottom);
  if(r==IntPtr.Zero)return false;
  if(SetWindowRgn(window,r,true)!=0)return true;
  Win.DeleteObject(r);return false;
 }
 IntPtr shell,cover;
 Rectangle original,changed;
 uint owner;
 bool IsOurRegion(){
  return shell!=IntPtr.Zero&&Win.IsWindow(shell)&&Win.ProcessID(shell)==owner&&
   Win.Class(shell)=="Shell_TrayWnd"&&!changed.IsEmpty&&Read(shell)==changed;
 }
 void Release(){
  if(IsOurRegion()){
   if(Win.Bounds(shell).Size==original.Size)Put(shell,original);
   else SetWindowRgn(shell,IntPtr.Zero,true);
  }
  shell=IntPtr.Zero;changed=original=Rectangle.Empty;
 }
 int resets;
 DateTime since=DateTime.MinValue,wait=DateTime.MinValue;
 void Update(){
  IntPtr task=Win.FindWindow("Shell_TrayWnd",null);
  if(task==IntPtr.Zero||task!=shell)Release();
  if(task==IntPtr.Zero||!Win.IsWindowVisible(cover)||!Win.IsWindowVisible(task)||Win.IsIconic(cover)||
    IsHungAppWindow(cover)||Win.Cloak(cover)){Release();return;}
  var bar=Win.Bounds(task);
  var tray=Win.Bounds(Win.FindWindowEx(task,IntPtr.Zero,"TrayNotifyWnd",null));
  var overlay=Win.Bounds(cover);
  if(bar.Width<700||bar.Height<30||bar.Height>110||tray.Width<50||tray.Left<bar.Left+350||
     tray.Right>bar.Right||tray.Top<bar.Top-2||tray.Bottom>bar.Bottom+2||
     overlay.Left!=bar.Left||overlay.Top!=bar.Top||overlay.Height!=bar.Height||overlay.Width<350||
     Math.Abs(overlay.Right-tray.Left)>200){Release();return;}
  var full=new Rectangle(Point.Empty,bar.Size);
  var desired=Rectangle.FromLTRB(tray.Left-bar.Left,0,bar.Width,bar.Height);
  var current=Read(task);
  if(shell==task&&current==changed&&changed==desired)return;
  if(current!=full&&(shell!=task||current!=changed)){Release();return;}
  var now=DateTime.UtcNow;
  if(now<wait)return;
  if((now-since).TotalSeconds>=2){since=now;resets=0;}
  if(++resets>15){Release();wait=now.AddSeconds(5);return;}
  shell=task;owner=Win.ProcessID(task);original=full;
  if(Put(task,desired))changed=desired;
  else wait=now.AddSeconds(5);
 }
 static int SelfID(){using(var p=Process.GetCurrentProcess())return p.Id;}
 public static void Watch(string[] args){
  if(args.Length!=3)return;
  int id;long value;
  if(!Int32.TryParse(args[1],out id)||!Int64.TryParse(args[2],out value)||id==SelfID())return;
  IntPtr window=new IntPtr(value);
  using(var p=Process.GetProcessById(id)){
   if(!String.Equals(p.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)||
     Win.ProcessID(window)!=(uint)id||Win.Title(window)!="SpanBar 1")return;
   var guard=new Tray{cover=window};
   try{
    while(!p.HasExited&&Win.IsWindow(window)&&Win.ProcessID(window)==(uint)id){
     guard.Update();
     if(p.WaitForExit(90))break;
    }
   }finally{guard.Release();}
  }
 }
 static Process watcher;
 static DateTime retry;
 public static void Ensure(IntPtr window){
  if(watcher!=null&&!watcher.HasExited)return;
  if(DateTime.UtcNow<retry)return;
  retry=DateTime.UtcNow.AddSeconds(10);
  if(watcher!=null){watcher.Dispose();watcher=null;}
  try{
   watcher=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--tray-guard "+SelfID()+" "+window.ToInt64()){
     WindowStyle=ProcessWindowStyle.Hidden,CreateNoWindow=true,UseShellExecute=false});
  }catch{}
 }
 public static bool Applied(Pair p){
  var box=Read(p.BarHandle);
  return box.Left==p.Tray.Left-p.Bar.Left&&box.Right==p.Bar.Width&&box.Height==p.Bar.Height;
 }
}
