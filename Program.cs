using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;

[assembly:AssemblyTitle("SpanBar")]
[assembly:AssemblyDescription("Two separate displays, one list of windows")]
[assembly:AssemblyProduct("SpanBar")]
[assembly:AssemblyVersion("1.5.0.0")]

static class Program {
 const string key=@"Local\SpanBar.21.73CB35C6";
 static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static void CheckOrder(string path,StringBuilder log){
  var file=Path.Combine(path,Guid.NewGuid().ToString("N")+".test");
  try{
   var fake=Enumerable.Range(0,46).Select(i=>new Slot{Pin=new Pin{Name="App"+i,PathName="App"+i}}).ToList();
   var state=new AppOrder(file);
   var all=state.Apply(fake);
   var moved=ButtonDrag.At(all,all[44],2);
   state.Remember(moved);
   var reload=new AppOrder(file);
   var actual=reload.Apply(fake);
   Require(actual.SequenceEqual(moved),"saved order after restart");
   var plan=new Layout(1920,1566,48,actual.Count);
   var bars=SpanContext.Place(plan,actual,48);
   Require(bars[0][4].S==fake[44]&&bars[1][0].S==fake[39],"display 1 to 2 drag");
   var changed=ButtonDrag.At(actual,actual[0],42);reload.Remember(changed);
   var updated=new AppOrder(file).Apply(fake);
   Require(updated.SequenceEqual(changed)&&SpanContext.Place(plan,updated,48)[1][2].S==fake[0],"display 2 to 1 drag");
   var without=fake.Where(s=>s!=fake[33]).ToList();
   Require(reload.Apply(without).SequenceEqual(changed.Where(s=>s!=fake[33])),"missing app");
   var tmp=reload.Apply(without);
   reload.Remember(ButtonDrag.At(tmp,tmp[1],4));
   Require(new AppOrder(file).Apply(fake).IndexOf(fake[33])==changed.IndexOf(fake[33]),"reopening a missing app");
   var running=new Slot{Pin=fake[0].Pin,Task=new TaskItem{H=(IntPtr)643,Title="window"}};
   var closed=new AppOrder(file).Apply(fake);
   Require(new AppOrder(file).Apply(fake.Select(x=>x==fake[0]?running:x).ToList()).IndexOf(running)==closed.IndexOf(fake[0]),"pin survives launch");
   reload.Reset();Require(new AppOrder(file).Apply(fake).SequenceEqual(fake),"reset order");
   Require(Preview.Smooth(0)==0&&Preview.Smooth(.5)==.5&&Preview.Smooth(1)==1,"fade curve");
   foreach(var display in new[]{new Rectangle(-1920,0,1920,1080),new Rectangle(0,0,1920,1080),new Rectangle(-2560,-200,2560,1440)}){
    var full=new Size(display.Width,display.Height-48);
    Require(Boards.MenuOrigin(display,48,full)==display.Location,"full Start surface");
    var small=new Rectangle(Boards.MenuOrigin(display,48,new Size(858,890)),new Size(858,890));
    Require(display.Contains(small)&&small.Bottom==display.Bottom-48&&small.Left-display.Left==display.Right-small.Right,"Start and Search placement");
   }
   log.AppendLine("PASS: Start and Search placement on primary, left and offset displays.");
   log.AppendLine("PASS: reorder in both directions, restart, missing and reopened apps, pin launch, reset, opacity curve.");
  }finally{if(File.Exists(file))File.Delete(file);}
 }
 static void Test(string path){
  Directory.CreateDirectory(path);var log=new StringBuilder();var pair=Pair.Detect();
  Require(pair!=null,"Display pair not available.");
  CheckOrder(path,log);
  var pins=Items.Pins(Items.ReadBand());var windows=Items.Windows(new List<TaskItem>(),pins);
  var normal=SpanContext.Order(pins,windows);
  log.AppendLine(String.Format("Real items: {0} pins / {1} tasks / {2} slots. Real app icons: {3}.",pins.Count,windows.Count,normal.Count,normal.Count(i=>Items.HasPixels(i.Icon))));
  Require(normal.Count(s=>s.Task!=null)==windows.Count,"count");Require(normal.Select(s=>s.Task).Where(t=>t!=null).Distinct().Count()==windows.Count,"no duplicate windows");
  Require(normal.Count>0,"No items");
  Home.Weather="Widgets Cloudy";Home.Degrees="8°";
  using(var l=new Strip(2))using(var r=new Strip(1)){
   foreach(var strip in new[]{l,r}){
    int mode;var screen=strip==l?pair.First:pair.Second;
    string wall=Backdrop.PathAt(screen,out mode);
    Backdrop.Refresh(strip,screen,pair.Bar.Height,false);
    log.AppendLine("Display "+strip.Side+" tint: "+Path.GetFileName(wall)+" mode "+mode+" ready="+(strip.Wall!=null));
    if(strip==r&&strip.Wall!=null)log.AppendLine("Seam: "+strip.Wall.GetPixel(pair.Overlay.Width-1,15));
   }
   int[] widths={1280,pair.First.Width,2560,3840};
   for(int j=0;j<widths.Length;j++){
    int w=widths[j],h=(j<=1?48:(j==2?60:96)),w2=j==1?pair.Overlay.Width:w-7*h;
    for(int n=0;n<=240;n++){
     var slots=Enumerable.Range(0,n).Select(i=>new Slot{Task=new TaskItem{H=new IntPtr(i+1),Title="Window "+i},Pin=normal[i%normal.Count].Pin}).ToList();
     var plan=new Layout(w,w2,h,n);
     var hit=SpanContext.Place(plan,slots,h);
     Require((n<=plan.B)==(hit[0].Count==0),"overflow at boundary");
     int expectedLeft=n<=plan.B?0:Math.Min(n,plan.A);
     int expectedRight=n<=plan.B?n:Math.Min(n-expectedLeft,plan.B-(n>plan.A+plan.B?1:0));
     Require(hit[0].Count(a=>a.S.Kind==null)==expectedLeft,"display 2 begins expanded row");
     Require(hit[1].Count(a=>a.S.Kind==null)==expectedRight,"display 1 hosts only remaining apps in expanded mode");
     var host=hit[n<=plan.B?1:0];
     Require(host[0].S.Kind=="Weather"&&host[1].S.Kind=="Start","controls on active bar");
     Require(hit[0].Concat(hit[1]).Count(a=>a.S.Kind=="Start"||a.S.Kind=="Weather")==2,"unique controls");
     Require(plan.Single==(n<=plan.B),"panel destination");
     var joined=hit[0].Concat(hit[1]).Where(a=>a.S.Kind==null).Select(a=>a.S).Concat(slots.Skip(plan.Used)).ToList();
     Require(joined.SequenceEqual(slots),"order preserved");
     Require(hit[1].Count(a=>a.S.Kind=="More")==((n>plan.A+plan.B)?1:0),"more menu on display 1");
     foreach(var list in hit){
      int bound=list==hit[0]?w:w2,previous=0;
      foreach(var cell in list){Require(cell.Box.Left>=previous&&cell.Box.Right<=bound,"overlap");previous=cell.Box.Right;}
     }
     if(j==1&&(n==plan.B||n==plan.B+1||n==plan.A||n==plan.A+1||n==plan.A+plan.B+1))
      log.AppendLine(n+" items: display 1 = "+hit[1].Count(a=>a.S.Kind==null)+", display 2 = "+hit[0].Count(a=>a.S.Kind==null)+", in More = "+(n-plan.Used)+", Start + Widgets on "+(plan.Single?1:2));
    }
   }
   for(int pass=0;pass<4;pass++){
    var items=normal.ToList();
    if(pass>0)while(items.Count<(pass==1?49:pass==2?88:new Layout(pair.Appbar.Width,pair.Overlay.Width,pair.Bar.Height,0).B))items.Add(normal[items.Count%normal.Count]);
    int h=pair.Bar.Height;
    var f=new Layout(pair.Appbar.Width,pair.Overlay.Width,h,items.Count);
    var bars=SpanContext.Place(f,items,h);
    l.Sync(bars[0],false,Win.GetForegroundWindow());r.Sync(bars[1],false,Win.GetForegroundWindow());
    using(var preview=new Bitmap(Math.Max(pair.Appbar.Width,pair.Overlay.Width),h*2+6)){
     using(var g=Graphics.FromImage(preview)){
      if(!f.Single)l.PaintBar(g,new Size(pair.Appbar.Width,h));
      using(var overlay=new Bitmap(pair.Overlay.Width,h)){
       using(var og=Graphics.FromImage(overlay))r.PaintBar(og,overlay.Size);
       g.DrawImageUnscaled(overlay,0,h+6);
      }
     }
     preview.Save(Path.Combine(path,"bar"+pass+".png"),ImageFormat.Png);
    }
   }
  }
  log.AppendLine("PASS: 964 layouts, 0–240 buttons, 4 display sizes. Display 1 alone, then 2 to 1, overflow menu last.");
  File.WriteAllText(Path.Combine(path,"test.txt"),log.ToString());
 }
 [STAThread] static void Main(string[] args){
  Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
  if(args.Length>0&&args[0]=="--tray-guard"){try{Tray.Watch(args);}catch{}return;}
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  bool silent=args.Contains("--silent");
  try{
   if(args.Length==2&&args[0]=="--test"){Test(args[1]);return;}
   using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,key+".Exit"))
   using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset,key+".Menu"))
   using(var single=new Mutex(false,key)){
    if(args.Contains("--restore")||args.Contains("--stop")){
     if(args.Contains("--restore"))Settings.Restore();
     stop.Set();return;
    }
    bool mine=false;
    try{mine=single.WaitOne(0);}catch(AbandonedMutexException){mine=true;}
    if(!mine){if(!silent)menu.Set();return;}
    try{
     if(!silent&&Pair.Detect()==null){
      MessageBox.Show("SpanBar needs display 2 to the left of primary display 1, with the Windows taskbar visible at the bottom of display 1 only. No display settings were changed.","SpanBar");return;
     }
     var ctx=new SpanContext(stop,menu,args.Contains("--enable"));
     Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e){
      try{ctx.End(false);}catch{}Settings.Save(e.Exception.ToString());Application.ExitThread();
     };
     try{Application.Run(ctx);}finally{ctx.left.Undock();}
    }finally{single.ReleaseMutex();}
   }
  }catch(Exception e){Settings.Save("Error "+e.ToString());if(!silent&&!args.Contains("--test"))MessageBox.Show(e.Message,"SpanBar");Environment.ExitCode=1;}
 }
}
