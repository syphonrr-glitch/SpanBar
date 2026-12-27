using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;

// UIAutomationClient interface slots from the Windows SDK. Use the taskbar
// provider's context-menu command, without moving the pointer or sending keys.
internal static class Jump {
 [ComImport,Guid("352ffba8-0973-437c-a61f-f64cafd81df9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Condition {}
 [ComImport,Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Automation {
  void Slot3(); void Slot4(); void Slot5();
  Element ElementFromHandle(IntPtr hwnd);
  void Slot7(); void Slot8(); void Slot9();
  void Slot10(); void Slot11(); void Slot12(); void Slot13(); void Slot14(); void Slot15(); void Slot16(); void Slot17(); void Slot18(); void Slot19();
  void Slot20(); void Slot21(); void Slot22();
  Condition CreatePropertyCondition(int prop,[MarshalAs(UnmanagedType.Struct)]object value);
 }
 [ComImport,Guid("14314595-b4bc-4055-95f2-58f2e42c9855"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Elements {
  int Length();
  Element GetElement(int i);
 }
 [ComImport,Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Element {
  void Slot3(); void Slot4(); void Slot5();
  Elements FindAll(int scope,Condition condition);
  void Slot7(); void Slot8(); void Slot9();
  void Slot10(); void Slot11(); void Slot12(); void Slot13(); void Slot14(); void Slot15(); void Slot16(); void Slot17(); void Slot18(); void Slot19();
  void Slot20(); void Slot21(); void Slot22();
  [return:MarshalAs(UnmanagedType.BStr)]string Name();
  void Slot24(); void Slot25(); void Slot26(); void Slot27(); void Slot28();
  [return:MarshalAs(UnmanagedType.BStr)]string ID();
  void Slot30(); void Slot31(); void Slot32(); void Slot33(); void Slot34(); void Slot35(); void Slot36(); void Slot37(); void Slot38(); void Slot39();
  void Slot40(); void Slot41(); void Slot42();
  Win.R Bounds();
 }
 [ComImport,Guid("8471DF34-AEE0-4A01-A7DE-7DB9AF12C296"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Element3 {
  void Slot3(); void Slot4(); void Slot5(); void Slot6(); void Slot7(); void Slot8(); void Slot9();
  void Slot10(); void Slot11(); void Slot12(); void Slot13(); void Slot14(); void Slot15(); void Slot16(); void Slot17(); void Slot18(); void Slot19();
  void Slot20(); void Slot21(); void Slot22(); void Slot23(); void Slot24(); void Slot25(); void Slot26(); void Slot27(); void Slot28(); void Slot29();
  void Slot30(); void Slot31(); void Slot32(); void Slot33(); void Slot34(); void Slot35(); void Slot36(); void Slot37(); void Slot38(); void Slot39();
  void Slot40(); void Slot41(); void Slot42(); void Slot43(); void Slot44(); void Slot45(); void Slot46(); void Slot47(); void Slot48(); void Slot49();
  void Slot50(); void Slot51(); void Slot52(); void Slot53(); void Slot54(); void Slot55(); void Slot56(); void Slot57(); void Slot58(); void Slot59();
  void Slot60(); void Slot61(); void Slot62(); void Slot63(); void Slot64(); void Slot65(); void Slot66(); void Slot67(); void Slot68(); void Slot69();
  void Slot70(); void Slot71(); void Slot72(); void Slot73(); void Slot74(); void Slot75(); void Slot76(); void Slot77(); void Slot78(); void Slot79();
  void Slot80(); void Slot81(); void Slot82(); void Slot83(); void Slot84(); void Slot85(); void Slot86(); void Slot87(); void Slot88(); void Slot89();
  void Slot90();
  [PreserveSig]int ShowContextMenu();
 }
 static void Free(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
 static bool Eq(string a,string b){return !String.IsNullOrWhiteSpace(a)&&String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 public static string Result="Ready";
 static int Score(Slot s,string id,string caption){
  if(s.Kind!=null)return id==(s.Kind=="Start"?"StartButton":"WidgetsButton")?100:0;
  if(!id.StartsWith("Appid:",StringComparison.OrdinalIgnoreCase))return 0;
  string app=id.Substring(6).Trim();
  int score=0;
  if(s.Task!=null){
   if(Eq(app,s.Task.App)||Eq(app,s.Task.Package)||Eq(app,s.Task.Exe))score=90;
   if(Eq(app,"*PID"+s.Task.Pid.ToString("x8")))score=140;
   string exe=Path.GetFileNameWithoutExtension(s.Task.Exe);
   if(!String.IsNullOrEmpty(exe)&&(Eq(app,exe)||app.EndsWith("."+exe,StringComparison.OrdinalIgnoreCase)))score+=30;
   if(Eq(caption,s.Task.Title)||caption.StartsWith(s.Task.Title+" - ",StringComparison.OrdinalIgnoreCase))score+=55;
  }
  if(s.Pin!=null){
   if(Eq(app,s.Pin.App)||Eq(app,s.Pin.Target))score+=70;
   if(Eq(caption,s.Pin.Name)||Eq(caption,s.Pin.Name+" pinned")||caption.StartsWith(s.Pin.Name+" - ",StringComparison.OrdinalIgnoreCase))score+=40;
  }
  return score;
 }
 public static int Query(Slot slot,bool show,Action<string,Rectangle> debug=null){
  IntPtr bar=Win.FindWindow("Shell_TrayWnd",null);if(bar==IntPtr.Zero)return 0;
  Automation ui=null;Element root=null;Elements buttons=null;Condition condition=null;
  try{
   ui=(Automation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("e22ad333-b25f-460c-83d0-0581107395c9")));
   root=ui.ElementFromHandle(bar);
   condition=ui.CreatePropertyCondition(30012,slot!=null&&slot.Kind!=null?"ToggleButton":"Taskbar.TaskListButtonAutomationPeer");
   buttons=root.FindAll(4,condition);
   int n=buttons.Length(),best=-1,score=0;
   for(int i=0;i<n;i++){
    var b=buttons.GetElement(i);
    try{
     string id=b.ID()??"";
     if(debug!=null)debug(id,b.Bounds().Rect);
     if(slot==null)continue;
     int rank=Score(slot,id,b.Name()??"");
     if(rank>score){best=i;score=rank;}
    }finally{Free(b);}
   }
   if(slot==null)return n;
   if(best<0){Result="Unmatched";return 0;}
   if(!show)return score;
   var button=buttons.GetElement(best);
   try{
    int hr=((Element3)button).ShowContextMenu();
    Result="Context:"+hr.ToString("X8");
    return hr==0?1:0;
   }finally{Free(button);}
  }catch(Exception ex){Result="UIA:"+ex.HResult.ToString("X8");return 0;}
  finally{Free(buttons);Free(condition);Free(root);Free(ui);}
 }
}
