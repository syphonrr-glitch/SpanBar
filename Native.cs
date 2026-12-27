using System;
using System.Drawing;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;

internal static class Win {
 [StructLayout(LayoutKind.Sequential)] public struct R {
  public int L,T,Rt,B;
  public R(Rectangle r){L=r.Left;T=r.Top;Rt=r.Right;B=r.Bottom;}
  public Rectangle Rect {get{return Rectangle.FromLTRB(L,T,Rt,B);}}
 }
 [StructLayout(LayoutKind.Sequential)] public struct AB {
  public int cb;
  public IntPtr h;
  public uint message,edge;
  public R rect;
  public IntPtr param;
 }
 [StructLayout(LayoutKind.Sequential)] public struct Mon {
  public int size;public R rect,work; public int flags;
  [MarshalAs(UnmanagedType.ByValArray,SizeConst=64)] public byte[] dev;
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 public struct Exec {
  public int size,mask;
  public IntPtr hwnd;
  public string verb,file,parameters,directory;
  public int show;
  public IntPtr instance,list,className,hKey;
  public int hotkey;
  public IntPtr icon,process;
 }
 [StructLayout(LayoutKind.Sequential)]
 public struct Key {public Guid set; public int index;}
 [StructLayout(LayoutKind.Explicit,Size=24)] public struct Value {[FieldOffset(0)]public ushort vt;[FieldOffset(8)]public IntPtr value;}
 [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 public interface Props {
  [PreserveSig]int GetCount(out uint n); [PreserveSig]int GetAt(uint i,out Key k);
  [PreserveSig]int GetValue(ref Key k, out Value val);
 }
 [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 public interface Images {
  [PreserveSig]int GetImage(Size size,int flags,out IntPtr bm);
 }
 public delegate bool Callback(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")]public static extern bool EnumWindows(Callback cb,IntPtr p);
 [DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]public static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")]public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]public static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")]public static extern IntPtr GetWindow(IntPtr h,int which);
 [DllImport("user32.dll")]public static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);
 [DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]public static extern IntPtr GetLastActivePopup(IntPtr h);
 [DllImport("user32.dll")]public static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]public static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindow(string c,string n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindowEx(IntPtr parent,IntPtr prev,string c,string n);
 [DllImport("user32.dll",SetLastError=true)]public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern uint RegisterWindowMessage(string name);
 [DllImport("user32.dll")]public static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,IntPtr l,int sf,int t,out IntPtr result);
 [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")]public static extern IntPtr GetClassLong(IntPtr h,int idx);
 [DllImport("user32.dll")]public static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")]public static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")]public static extern IntPtr GetAncestor(IntPtr h,uint f);
 [DllImport("user32.dll")]public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")]public static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("kernel32.dll")]public static extern IntPtr OpenProcess(int rights,bool inher,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]public static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder s,ref int n);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]public static extern int GetApplicationUserModelId(IntPtr h,ref uint n,StringBuilder name);
 [DllImport("kernel32.dll")]public static extern bool CloseHandle(IntPtr h);
 [DllImport("dwmapi.dll")]public static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int cb);
 [DllImport("dwmapi.dll")]public static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int cb);
 [DllImport("shell32.dll")]public static extern UIntPtr SHAppBarMessage(int m,ref AB d);
 [DllImport("shell32.dll")]public static extern int SHGetNameFromIDList(IntPtr p,uint f,out IntPtr res);
 [DllImport("shell32.dll")]public static extern int SHGetPropertyStoreForWindow(IntPtr h,ref Guid cls,out Props store);
 [DllImport("shell32.dll")]public static extern int SHGetPropertyStoreFromIDList(IntPtr p,int flags,ref Guid cls,out Props store);
 [DllImport("shell32.dll")]public static extern int SHCreateItemFromIDList(IntPtr p,ref Guid cls,out Images f);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]public static extern int SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid cls,out Images f);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]public static extern bool ShellExecuteEx(ref Exec e);
 [DllImport("ole32.dll")]public static extern int PropVariantClear(ref Value val);
 [DllImport("gdi32.dll")]public static extern bool DeleteObject(IntPtr h);
 public static IntPtr zero=IntPtr.Zero;
 public static uint ProcessID(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
 public static string Class(IntPtr h){var s=new StringBuilder(260);GetClassName(h,s,260);return s.ToString();}
 public static string Title(IntPtr h){var s=new StringBuilder(400);GetWindowText(h,s,400);return s.ToString();}
 public static Rectangle Bounds(IntPtr h){R r;return GetWindowRect(h,out r)?r.Rect:Rectangle.Empty;}
 public static bool Cloak(IntPtr h){int v;return DwmGetWindowAttribute(h,14,out v,4)==0&&v!=0;}
 public static string PidlName(IntPtr p,uint flag){
  IntPtr a;
  if(SHGetNameFromIDList(p,flag,out a)!=0 || a==zero)return "";
  try{return Marshal.PtrToStringUni(a)??"";}finally{Marshal.FreeCoTaskMem(a);}
 }
 public static string AppId(IntPtr h,IntPtr pidl){
  var iid=typeof(Props).GUID;Props props=null;
  try{
   int hr=pidl==zero?SHGetPropertyStoreForWindow(h,ref iid,out props):SHGetPropertyStoreFromIDList(pidl,0,ref iid,out props);
   if(hr!=0||props==null)return "";
   var k=new Key{set=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),index=5};
   Value val;
   if(props.GetValue(ref k,out val)==0){
    try{if(val.vt==31)return Marshal.PtrToStringUni(val.value)??"";}finally{PropVariantClear(ref val);}
   }
  }catch{}finally{if(props!=null)Marshal.ReleaseComObject(props);}
  return "";
 }
 public static string[] AppInfo(uint pid){
  string exe="",aum="";
  IntPtr p=OpenProcess(4096,false,pid);
  if(p!=zero)try{
   int n=2048;var buf=new StringBuilder(n);
   if(QueryFullProcessImageName(p,0,buf,ref n))exe=buf.ToString();
   buf.Clear();uint sz=2048;if(GetApplicationUserModelId(p,ref sz,buf)==0)aum=buf.ToString();
  }finally{CloseHandle(p);}
  return new[]{exe,aum};
 }
 public static void Activate(IntPtr window){
  if(!IsWindow(window))return;
  if(IsIconic(window))ShowWindowAsync(window,9);
  var popup=GetLastActivePopup(window);
  if(popup!=zero && IsWindowVisible(popup)&&!IsWindowEnabled(window))window=popup;
  SetForegroundWindow(window);
 }
}
