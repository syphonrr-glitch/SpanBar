using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// DWM owns the window contents. Only the app icon, title and controls are painted here.
internal sealed class LiveCard:Form {
 [StructLayout(LayoutKind.Sequential)]
 struct Props {
  public uint flags;
  public Win.R dest,source;
  public byte opacity;
  public int visible,clientOnly;
 }
 [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr source,out IntPtr thumb);
 [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
 [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out Size size);
 [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref Props props);
 IntPtr thumbnail;
 Bitmap logo;
 string caption;
 bool light,closeHot;
 bool nameOnly;
 int header;
 Rectangle picture,close;
 public bool Live {get{return thumbnail!=IntPtr.Zero;}}
 public bool LabelOnly {get{return nameOnly;}}
 public void Fade(double amount){
  double level=Math.Max(.01,Math.Min(1,amount));
  if(Math.Abs(Opacity-level)>.001)Opacity=level;
  if(thumbnail!=IntPtr.Zero){
   var p=new Props{flags=4,opacity=(byte)Math.Round(255*level)};
   DwmUpdateThumbnailProperties(thumbnail,ref p);
  }
 }
 public Action<MouseButtons,bool> Chosen;
 public LiveCard(){
  Text="SpanBar window preview";FormBorderStyle=FormBorderStyle.None;
  ShowInTaskbar=false;ControlBox=false;MaximizeBox=false;MinimizeBox=false;
  AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
  DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000088;return cp;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
  base.WndProc(ref m);
 }
 void Drop(){
  if(thumbnail!=IntPtr.Zero){DwmUnregisterThumbnail(thumbnail);thumbnail=IntPtr.Zero;}
  if(logo!=null){logo.Dispose();logo=null;}
 }
 public void Dismiss(){if(Visible)Hide();Drop();}
 protected override void Dispose(bool d){if(d)Drop();base.Dispose(d);}
 public static Rectangle Position(Rectangle monitor,Rectangle button,int w,int h){
  int x=Math.Max(monitor.Left+5,Math.Min(button.Left+(button.Width-w)/2,monitor.Right-w-5));
  int y=Math.Max(monitor.Top+5,button.Top-h-8);
  return new Rectangle(x,y,w,h);
 }
 static GraphicsPath Bubble(int w,int h,int radius){
  var path=new GraphicsPath();
  int d=radius*2;
  path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);
  path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);
  path.CloseFigure();return path;
 }
 public void Present(Slot item,Rectangle button,Rectangle monitor,bool pale,bool animate=false){
  Drop();closeHot=false;light=pale;caption=item.Label;nameOnly=item.Task==null;
  if(Region!=null)Region=null;
  Fade(animate?.01:1.0);
  if(!nameOnly&&item.Icon!=null)logo=new Bitmap(item.Icon);
  int curve=nameOnly?3:2,dark=light?0:1;
  Win.DwmSetWindowAttribute(Handle,33,ref curve,4);
  Win.DwmSetWindowAttribute(Handle,20,ref dark,4);
  double scale=Math.Max(.85,button.Height/48.0);
  int pad=(int)Math.Round(9*scale);
  header=(int)Math.Round(36*scale);
  if(nameOnly){
   header=(int)Math.Round(32*scale);
   int text;
   using(var font=LabelFont())text=TextRenderer.MeasureText(caption,font,Size.Empty,TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding).Width;
   int labelWidth=Math.Min(monitor.Width-12,Math.Min((int)(380*scale),Math.Max(header,text+(int)(23*scale))));
   picture=close=Rectangle.Empty;
   Bounds=Position(monitor,button,labelWidth,header);
   using(var bubble=Bubble(Width,Height,Math.Max(4,header/7)))Region=new Region(bubble);
   if(!Visible)Show();
   Win.SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x213);
   Invalidate();return;
  }
  int maxW=Math.Min(monitor.Width-2*pad-16,(int)(262*scale));
  int maxH=Math.Min(monitor.Height/2,(int)(158*scale));
  Size size=Size.Empty;
  if(DwmRegisterThumbnail(Handle,item.Task.H,out thumbnail)==0&&thumbnail!=IntPtr.Zero)
   DwmQueryThumbnailSourceSize(thumbnail,out size);
  int dw=0,dh=0;
  if(size.Width>0&&size.Height>0){
   double fit=Math.Min(1.0,Math.Min((double)maxW/size.Width,(double)maxH/size.Height));
   dw=Math.Max(1,(int)Math.Round(size.Width*fit));dh=Math.Max(1,(int)Math.Round(size.Height*fit));
  }
  int w=Math.Max((int)(216*scale),dw+2*pad),h=header+(dh==0?pad/2:dh+pad);
  picture=new Rectangle((w-dw)/2,header,dw,dh);
  close=new Rectangle(w-header+2,4,header-8,header-8);
  var rect=Position(monitor,button,w,h);Bounds=rect;
  if(thumbnail!=IntPtr.Zero){
   var p=new Props{flags=0x1D,dest=new Win.R(picture),opacity=(byte)(animate?3:255),visible=1,clientOnly=0};
   if(dw==0||dh==0||DwmUpdateThumbnailProperties(thumbnail,ref p)<0){
    DwmUnregisterThumbnail(thumbnail);thumbnail=IntPtr.Zero;
    Bounds=Position(monitor,button,w,header+pad/2);
   }
  }
  if(!Visible)Show();
  Win.SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x213);
  Invalidate();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);
  bool hot=close.Contains(e.Location);if(hot!=closeHot){closeHot=hot;Invalidate();}
 }
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);closeHot=false;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){
  base.OnMouseUp(e);if(nameOnly||!ClientRectangle.Contains(e.Location)||Chosen==null)return;
  Chosen(e.Button,e.Button==MouseButtons.Middle||(e.Button==MouseButtons.Left&&close.Contains(e.Location)));
 }
 protected override void OnPaintBackground(PaintEventArgs e){}
 Font LabelFont(){return new Font("Segoe UI",header*.385f,FontStyle.Regular,GraphicsUnit.Pixel);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;var fg=light?Color.FromArgb(31,31,34):Color.FromArgb(249,249,249);
  g.Clear(light?Color.FromArgb(245,245,247):Color.FromArgb(44,44,48));
  if(nameOnly){
   using(var f=LabelFont())TextRenderer.DrawText(g,caption,f,new Rectangle(7,0,Width-14,Height),fg,
    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var edge=new Pen(light?Color.FromArgb(217,217,217):Color.FromArgb(70,70,74)))
   using(var bubble=Bubble(Width-1,Height-1,Math.Max(4,header/7)))g.DrawPath(edge,bubble);
   return;
  }
  int icon=header*4/9,x=header/3;
  g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
  if(logo!=null)g.DrawImage(logo,new Rectangle(x,(header-icon)/2,icon,icon));
  int tx=logo==null?x:x+icon+7;
  using(var font=new Font("Segoe UI",header*.343f,FontStyle.Regular,GraphicsUnit.Pixel)){
   TextRenderer.DrawText(g,caption,font,new Rectangle(tx,0,close.Left-tx-4,header),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
  }
  if(closeHot){
   using(var br=new SolidBrush(Color.FromArgb(193,43,28)))g.FillRectangle(br,close);
  }
  int cx=close.Left+close.Width/2,cy=header/2,d=Math.Max(4,header/8);
  using(var pen=new Pen(closeHot?Color.White:fg,1.3f)){
   g.DrawLine(pen,cx-d,cy-d,cx+d,cy+d);
   g.DrawLine(pen,cx-d,cy+d,cx+d,cy-d);
  }
  using(var p=new Pen(light?Color.FromArgb(200,200,203):Color.FromArgb(75,75,80)))g.DrawRectangle(p,0,0,Width-1,Height-1);
 }
}
internal sealed class Preview:IDisposable {
 readonly Timer timer=new Timer{Interval=15};
 readonly LiveCard card=new LiveCard();
 Strip strip;Hit focus;
 DateTime due,leave,shown;
 double level;
 Rectangle target;
 public int LiveCount,FallbackCount,LabelCount;
 public Action<Slot,MouseButtons> Click;
 public Preview(){
  timer.Tick+=delegate{try{Tick();}catch{Cancel();}};
  card.Chosen=delegate(MouseButtons b,bool close){
   if(focus==null)return;
   var item=focus.S;Cancel();
   if(item.Task==null||!Valid(item))return;
   if(close)Win.PostMessage(item.Task.H,0x10,IntPtr.Zero,IntPtr.Zero);
   else if(b==MouseButtons.Left)Win.Activate(item.Task.H);
   else if(b==MouseButtons.Right&&Click!=null)Click(item,b);
  };
 }
 static bool Valid(Slot s){
  if(s==null||s.Kind!=null)return false;
  if(s.Task==null)return s.Pin!=null;
  return Win.IsWindow(s.Task.H)&&Win.ProcessID(s.Task.H)==s.Task.Pid&&Win.IsWindowVisible(s.Task.H)&&!Win.Cloak(s.Task.H);
 }
 public void PointAt(Strip host,Hit hit){
  if(hit==null||!Valid(hit.S)){
   if(hit!=null||!card.Visible)Cancel();
   return;
  }
  if(strip==host&&focus!=null&&focus.S.Key==hit.S.Key&&focus.Box==hit.Box)return;
  bool warm=card.Visible;
  if(warm)card.Dismiss();
  strip=host;focus=hit;target=host.RectangleToScreen(hit.Box);
  level=0;leave=DateTime.MaxValue;due=DateTime.UtcNow.AddMilliseconds(warm?45:320);
  timer.Interval=24;timer.Start();
 }
 internal static double Smooth(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
 void Animate(double value){
  if(Math.Abs(level-value)>.001){card.Fade(value);level=value;}
  int beat=value>=1?45:15;
  if(timer.Interval!=beat)timer.Interval=beat;
 }
 void Tick(){
  if(focus==null||!strip.Visible||!Valid(focus.S)||!strip.Parts.Exists(i=>i.Box==focus.Box&&i.S.Key==focus.S.Key)){
   Cancel();return;
  }
  var pt=Cursor.Position;var now=DateTime.UtcNow;
  bool overButton=target.Contains(pt)&&Win.GetAncestor(Win.WindowFromPoint(pt),2)==strip.Handle;
  bool overPreview=card.Visible&&!card.LabelOnly&&card.Bounds.Contains(pt)&&Win.GetAncestor(Win.WindowFromPoint(pt),2)==card.Handle;
  if(overButton||overPreview){
   if(leave!=DateTime.MaxValue&&now>leave)shown=now.AddMilliseconds(-165*level);
   leave=DateTime.MaxValue;
   if(!card.Visible&&now>=due){
    card.Present(focus.S,target,Screen.FromPoint(pt).Bounds,strip.Light,true);
    shown=DateTime.UtcNow;timer.Interval=15;
    if(card.LabelOnly)LabelCount++;else if(card.Live)LiveCount++;else FallbackCount++;
   }
   if(card.Visible)Animate(Smooth((now-shown).TotalMilliseconds/165));
   return;
  }
  if(!card.Visible){Cancel();return;}
  if(leave==DateTime.MaxValue)leave=now.AddMilliseconds(card.LabelOnly?35:165);
  if(now<leave){Animate(Smooth((now-shown).TotalMilliseconds/165));return;}
  if((now-leave).TotalMilliseconds>=115){Cancel();return;}
  Animate(Math.Min(level,1-Smooth((now-leave).TotalMilliseconds/115)));
 }
 public void Cancel(){
  timer.Stop();card.Dismiss();focus=null;strip=null;
 }
 public void Dispose(){Cancel();timer.Dispose();card.Dispose();}
}
