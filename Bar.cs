using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;
using Microsoft.Win32;

internal sealed class Slot {
 public Pin Pin;
 public TaskItem Task;
 public string Kind;
 public string OrderKey;
 public string Label {
  get{
   if(Kind=="Start")return "Start";
   if(Kind=="Weather")return Home.Weather;
   if(Kind=="More")return "More windows";
   if(Task!=null)return Task.Title;
   return Pin==null?"":Pin.Name;
  }
 }
 public Bitmap Icon {
  get{
   if(Task!=null&&Task.Icon!=null&&String.Equals(Path.GetFileName(Task.Exe),"SpanBarTest.exe",StringComparison.OrdinalIgnoreCase))return Task.Icon;
   if(Pin!=null&&Pin.Icon!=null)return Pin.Icon;
   return Task==null?null:Task.Icon;
  }
 }
 public string Key { get{return Kind??(Task!=null?Task.H.ToString():Pin.PathName);} }
}
internal static class Home {
 public static volatile string Weather="Widgets";
 public static volatile string Degrees="";
 static int updating;
 public static void Update(){
  if(Interlocked.Exchange(ref updating,1)!=0)return;
  ThreadPool.QueueUserWorkItem(delegate{
   try{
    var elem=Button("WidgetsButton");var text=elem==null?"":elem.Current.Name;
    if(!String.IsNullOrEmpty(text)){
     Weather=text;
     var m=System.Text.RegularExpressions.Regex.Match(text,@"[−-]?\d{1,3}°");
     Degrees=m.Success?m.Value:"";
    }
   }catch{}finally{Interlocked.Exchange(ref updating,0);}
  });
 }
 static AutomationElement Button(string id){
  var bar=Win.FindWindow("Shell_TrayWnd",null);if(bar==IntPtr.Zero)return null;
  var root=AutomationElement.FromHandle(bar);
  return root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,id));
 }
 public static void Toggle(string kind){
  ThreadPool.QueueUserWorkItem(delegate{
   try{
    var a=Button(kind=="Start"?"StartButton":"WidgetsButton");object obj;
    if(a!=null&&a.TryGetCurrentPattern(TogglePattern.Pattern,out obj)){
     ((TogglePattern)obj).Toggle();return;
    }
   }catch{}
   if(kind=="Start")Win.PostMessage(Win.FindWindow("Shell_TrayWnd",null),0x0112,new IntPtr(0xF130),IntPtr.Zero);
   else try{Process.Start("ms-widgets:");}catch{}
  });
 }
}

internal sealed class Layout {
 public int A,B,Used,StartX,PrimaryX,W,WeatherW,Left,Right;
 public bool Single;
 public Layout(int left,int right,int height,int count){
  Left=left;Right=right;W=Math.Max(34,(int)Math.Round(height*44.0/48));
  WeatherW=W*2;int pad=Math.Max(3,W/9);
  int start=WeatherW+pad;
  A=Math.Max(0,(left-start-pad)/W-1);
  B=Math.Max(0,(right-pad*2)/W);
  Single=count<=B;
  if(Single){
   // Count the primary capacity at normal spacing. Tighten only the last few
   // buttons so Start and weather can stay put until an app actually overflows.
   int margin=Math.Max(4,pad);
   W=Math.Min(W,(right-margin*2)/(count+3));
   WeatherW=2*W;
   StartX=Math.Max(margin+WeatherW,(right-(count+1)*W)/2);
   PrimaryX=StartX+W;Used=count;
   return;
  }
  // The extended row reads left to right, beginning on display 2.
  int two=Math.Min(A,count);
  PrimaryX=pad;
  StartX=Math.Max(start,(left-(two+1)*W)/2);
  Used=count>A+B?A+B-1:count;
 }
 public Rectangle Cell(int side,int index,int h){
  int x=side==2?StartX+W*(index+1):PrimaryX+W*(Single?index:index-A);
  return new Rectangle(x,0,W,h);
 }
}
internal class Hit {
 public Rectangle Box;
 public Slot S;
 public Hit(Rectangle b,Slot s){Box=b;S=s;}
}
internal sealed class Strip:Form {
 public int Side;
 public List<Hit> Parts=new List<Hit>();
 public Action<Slot,MouseButtons> ClickAction;
 public Action<Strip,Hit> PointAction;
 public Action<Slot,Point> PressAction;
 public ButtonDrag Drag;
 public Slot Moving;
 public bool DrawGhost;
 public int GhostX;
 public Action Arrange;
 public uint BarMessage,ExplorerMessage;
 public bool Registered;
 public IntPtr Active;
 public bool Light;
 public Bitmap Wall;
 public string WallKey;
 string weather="";
 ToolTip tip=new ToolTip{InitialDelay=430,ReshowDelay=100,AutoPopDelay=8000,ShowAlways=true};
 string hover="";
 public Strip(int side){
  Side=side;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;Text="SpanBar "+side;
  StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
  ControlBox=false;MaximizeBox=false;MinimizeBox=false;MinimumSize=Size.Empty;
  BarMessage=Win.RegisterWindowMessage("SpanBar.Position.v1");ExplorerMessage=Win.RegisterWindowMessage("TaskbarCreated");
  SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
 }
 protected override bool ShowWithoutActivation {get{return true;}}
 protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x08000080|8;return cp;}}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);int v=1;Win.DwmSetWindowAttribute(Handle,33,ref v,4);}
 public void Put(Rectangle rect){
  if(Bounds!=rect)Bounds=rect;
  if(!Visible)Show();
  Win.SetWindowPos(Handle,new IntPtr(-1),rect.Left,rect.Top,rect.Width,rect.Height,0x10|0x200);
 }
 public Win.AB Data(){
  return new Win.AB{cb=Marshal.SizeOf(typeof(Win.AB)),h=Handle,edge=3,message=BarMessage};
 }
 public bool DockAt(Rectangle monitor,int height){
  var d=Data();
  if(!Registered){
   if(Win.SHAppBarMessage(0,ref d)==UIntPtr.Zero)return false;
   Registered=true;
  }
  d.rect=new Win.R(new Rectangle(monitor.Left,monitor.Bottom-height,monitor.Width,height));
  Win.SHAppBarMessage(2,ref d);d.rect.T=d.rect.B-height;
  if(d.rect.B!=monitor.Bottom||d.rect.Rt-d.rect.L<monitor.Width-8){Undock();return false;}
  if(Win.SHAppBarMessage(3,ref d)==UIntPtr.Zero){Undock();return false;}
  if(d.rect.B!=monitor.Bottom||d.rect.B-d.rect.T!=height){Undock();return false;}
  Put(d.rect.Rect);Win.SHAppBarMessage(6,ref d);return true;
 }
 public void Undock(){
  if(Registered&&IsHandleCreated){Registered=false;var d=Data();Win.SHAppBarMessage(1,ref d);}
 }
 protected override void WndProc(ref Message m){
  if(BarMessage!=0&&m.Msg==BarMessage&&m.WParam.ToInt32()==1&&Arrange!=null)Arrange();
  if(ExplorerMessage!=0&&m.Msg==ExplorerMessage){Registered=false;if(Arrange!=null)Arrange();}
  if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
  if(m.Msg==0x84){m.Result=new IntPtr(1);return;}
  base.WndProc(ref m);
 }
 protected override void Dispose(bool d){if(d){Undock();tip.Dispose();if(Wall!=null){Wall.Dispose();Wall=null;}}base.Dispose(d);}
 Hit HitTest(Point p){return Parts.FirstOrDefault(i=>i.Box.Contains(p));}
 public void ClearHover(){
  hover="";tip.SetToolTip(this,null);Invalidate();
 }
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);
  var h=HitTest(e.Location);
  if(e.Button==MouseButtons.Left&&PressAction!=null&&h!=null&&h.S.Kind==null){
   PressAction(h.S,PointToScreen(e.Location));
  }
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(Drag!=null&&Drag.Pending){Drag.Move(PointToScreen(e.Location));return;}
  base.OnMouseMove(e);var item=HitTest(e.Location);var id=item==null?"":item.S.Key;
  if(hover==id)return;hover=id;
  tip.SetToolTip(this,item==null||item.S.Kind==null?null:item.S.Label.Replace("&","&&"));
  if(PointAction!=null)PointAction(this,item);
  Invalidate();
 }
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover="";tip.SetToolTip(this,null);Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){
  base.OnMouseUp(e);
  if(Drag!=null&&Drag.Pending){
   if(e.Button!=MouseButtons.Left){Drag.Cancel();return;}
   if(Drag.Finish(PointToScreen(e.Location)))return;
  }
  var hit=HitTest(e.Location);
  if(ClickAction!=null)ClickAction(hit==null?null:hit.S,e.Button);
 }
 public void Sync(List<Hit> items,bool light,IntPtr active){
  bool diff=Parts.Count!=items.Count||Light!=light||Active!=active;
  if(weather!=Home.Weather){weather=Home.Weather;diff=true;}
  if(!diff)for(int i=0;i<items.Count;i++){
   var a=Parts[i];var b=items[i];if(a.Box!=b.Box||a.S.Key!=b.S.Key||a.S.Icon!=b.S.Icon){diff=true;break;}
  }
  Parts=items;Active=active;Light=light;
  if(diff)Invalidate();
 }
 static GraphicsPath Round(Rectangle r,int radius){
  int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));var p=new GraphicsPath();
  p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }
 static void Fill(Graphics g,Color c,Rectangle r,int rad){
  using(var br=new SolidBrush(c))using(var p=Round(r,rad))g.FillPath(br,p);
 }
 static void DrawStart(Graphics g,int x,int y,int s){
  int a=(s-2)/2;
  using(var b=new LinearGradientBrush(new Rectangle(x,y,s,s),Color.FromArgb(62,193,255),Color.FromArgb(10,109,247),55f))
   for(int i=0;i<2;i++)for(int j=0;j<2;j++)g.FillRectangle(b,x+i*(a+2),y+j*(a+2),a,a);
 }
 static void DrawWeather(Graphics g,Rectangle r,Color fg,int s){
  string name=Home.Weather.ToLowerInvariant();
  bool rainy=name.Contains("rain")||name.Contains("shower")||name.Contains("storm");
  bool cloudy=rainy||name.Contains("cloud")||name.Contains("fog")||name.Contains("overcast");
  int size=Math.Max(15,s-4),x=r.Left+(Home.Degrees==""?(r.Width-size)/2:r.Height/4),y=r.Top+(r.Height-size)/2;
  if(Home.Degrees==""){
   Fill(g,Color.FromArgb(27,143,234),new Rectangle(x-2,y-2,s,s),4);
   Fill(g,Color.FromArgb(210,255,255,255),new Rectangle(x+1,y+1,6,s-6),2);
   Fill(g,Color.FromArgb(105,255,255,255),new Rectangle(x+9,y+1,8,s-6),2);return;
  }
  float q=size/20f;var saved=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(q,q);
  bool night=DateTime.Now.Hour<6||DateTime.Now.Hour>19;
  using(var b=new SolidBrush(night?Color.FromArgb(145,194,252):Color.FromArgb(250,182,25)))g.FillEllipse(b,0,0,cloudy?14:19,cloudy?14:19);
  if(night)using(var b=new SolidBrush(Color.FromArgb(53,77,131)))g.FillEllipse(b,6,0,13,13);
  if(cloudy){
   using(var b=new SolidBrush(Color.FromArgb(160,198,225))){g.FillEllipse(b,3,9,9,9);g.FillEllipse(b,7,5,13,13);g.FillEllipse(b,14,9,9,9);g.FillRectangle(b,7,12,11,6);}
   if(rainy)using(var p=new Pen(Color.DeepSkyBlue,1.6f))for(int j=0;j<3;j++)g.DrawLine(p,7+j*6,19,6+j*6,22);
  }
  g.Restore(saved);
  using(var font=new Font("Segoe UI",r.Height*.28f,FontStyle.Regular,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,Home.Degrees,font,new Rectangle(x+size+6,0,r.Right-x-size-6,r.Height),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
 }
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){PaintBar(e.Graphics,ClientSize);}
 public void PaintBar(Graphics g,Size sz){
  bool light=Light;var bg=light?Color.FromArgb(236,240,246):Color.FromArgb(33,34,37);
  var fg=light?Color.FromArgb(37,41,47):Color.FromArgb(238,240,245);
  if(Wall!=null&&Wall.Width>=sz.Width&&Wall.Height==sz.Height)g.DrawImageUnscaled(Wall,0,0);
  else {g.Clear(bg);using(var p=new Pen(light?Color.FromArgb(208,212,217):Color.FromArgb(54,55,58)))g.DrawLine(p,0,0,sz.Width,0);}
  g.SmoothingMode=SmoothingMode.AntiAlias;
  g.InterpolationMode=InterpolationMode.HighQualityBicubic;
  g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  foreach(var part in Parts){
   Rectangle r=part.Box;var entry=part.S;int h=r.Height;
   int icon=(Math.Max(16,h/2)/2)*2, cx=r.X+r.Width/2,cy=h/2,x=cx-icon/2,y=cy-icon/2;
   bool running=entry.Task!=null,active=running&&Active==entry.Task.H;
   if(entry==Moving){
    Fill(g,Color.FromArgb(35,fg),new Rectangle(r.Left+2,4,r.Width-4,h-8),6);
    Fill(g,light?Color.FromArgb(0,105,185):Color.FromArgb(109,203,252),new Rectangle(cx-9,h-5,18,3),1);
    continue;
   }
   bool hot=hover==entry.Key;
   if(hot||active)Fill(g,Color.FromArgb(hot?(active?44:31):21,fg),new Rectangle(r.Left+2,4,r.Width-4,h-8),6);
   if(entry.Kind=="Start"){DrawStart(g,x,y,icon);continue;}
   if(entry.Kind=="Weather"){DrawWeather(g,r,fg,icon);continue;}
   if(entry.Kind=="More"){
    using(var b=new SolidBrush(fg))for(int j=-1;j<=1;j++)g.FillEllipse(b,cx+j*7-2,cy-2,4,4);continue;
   }
   var img=entry.Icon;
   if(img!=null)g.DrawImage(img,new Rectangle(x,y,icon,icon));
   else {
    Fill(g,Color.SteelBlue,new Rectangle(x,y,icon,icon),5);
    string first=entry.Label.Length==0?"?":entry.Label.Substring(0,1).ToUpperInvariant();
    TextRenderer.DrawText(g,first,SystemFonts.MenuFont,r,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   }
   if(running){
    int n=active?Math.Max(12,icon*2/3):Math.Max(5,icon/4);
    Fill(g,active?(light?Color.FromArgb(0,105,185):Color.FromArgb(88,191,252)):Color.FromArgb(142,fg),new Rectangle(cx-n/2,h-6,n,3),1);
   }
  }
  if(DrawGhost&&Moving!=null){
   int h=sz.Height,icon=h*7/12,x=Math.Max(h/2,Math.Min(sz.Width-h/2,GhostX));
   Fill(g,Color.FromArgb(65,0,0,0),new Rectangle(x-h/2+3,5,h-6,h-6),9);
   Fill(g,light?Color.FromArgb(242,249,249,249):Color.FromArgb(244,67,67,73),new Rectangle(x-h/2+3,2,h-6,h-6),9);
   if(Moving.Icon!=null)g.DrawImage(Moving.Icon,new Rectangle(x-icon/2,(h-icon)/2-1,icon,icon));
   else TextRenderer.DrawText(g,Moving.Label.Substring(0,1),SystemFonts.MessageBoxFont,new Point(x-4,h/2-8),fg);
  }
 }
}
