using System;
using System.Drawing;
using System.IO;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows.Forms;

internal static class Backdrop {
 [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDesktopWallpaper {
  void Skip1();
  [return:MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
  [return:MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
  uint GetMonitorDevicePathCount();
  Win.R GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor);
  void Skip2();
  uint GetBackgroundColor();
  void Skip3();
  int GetPosition();
 }
 const string theme=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
 static readonly Guid classId=new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");
 public static string PathAt(Rectangle monitor,out int mode){
  mode=4;
  var wall=(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(classId));
  try{
   mode=wall.GetPosition();
   uint n=wall.GetMonitorDevicePathCount();
   for(uint i=0;i<n;i++){
    string id=wall.GetMonitorDevicePathAt(i);
    if(wall.GetMonitorRECT(id).Rect==monitor)return wall.GetWallpaper(id);
   }
   return "";
  }finally{Marshal.ReleaseComObject(wall);}
 }
 static int Clip(double n){return Math.Min(255,Math.Max(0,(int)Math.Round(n)));}
 static Color Tint(double red,double green,double blue,bool light){
  double l=(Math.Max(red,Math.Max(green,blue))+Math.Min(red,Math.Min(green,blue)))*.5;
  double saturation=light?.19:.453;
  double bg=light?222+.095*l:33+.132*l;
  return Color.FromArgb(Clip(bg+saturation*(red-l)),Clip(bg+saturation*(green-l)),Clip(bg+saturation*(blue-l)));
 }
 public static Bitmap Draw(string path,Rectangle monitor,int height,int mode,bool light){
  int width=monitor.Width,step=8,sw=width/step+2;
  int sh=height/step+2;
  var samples=new Color[sh,sw];
  using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
  using(var wallpaper=Image.FromStream(input,false,false))
  using(var low=new Bitmap(sw,sh+6)){
   double sx=monitor.Width/(double)wallpaper.Width,sy=monitor.Height/(double)wallpaper.Height;
   if(mode==0)sx=sy=1;
   if(mode==4)sx=sy=Math.Max(sx,sy);
   if(mode==3)sx=sy=Math.Min(sx,sy);
   double w=wallpaper.Width*sx,h=wallpaper.Height*sy;
   using(var g=Graphics.FromImage(low)){
    g.Clear(SystemColors.Desktop);
    g.InterpolationMode=InterpolationMode.HighQualityBilinear;
    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    var rect=new RectangleF((float)((monitor.Width-w)/2/step),(float)(low.Height-(monitor.Height+h)/2/step),(float)(w/step),(float)(h/step));
    using(var attrs=new System.Drawing.Imaging.ImageAttributes()){
     attrs.SetWrapMode(WrapMode.TileFlipXY);
     g.DrawImage(wallpaper,Rectangle.Round(rect),0,0,wallpaper.Width,wallpaper.Height,GraphicsUnit.Pixel,attrs);
    }
   }
   int n=(width+step-1)/step;
   for(int j=0;j<sh;j++)for(int i=0;i<sw;i++){
    double red=0,green=0,blue=0,total=0;
    for(int a=-6;a<=6;a++)for(int b=-6;b<=6;b++){
     var p=low.GetPixel(Math.Max(0,Math.Min(n-1,i+a)),Math.Max(0,Math.Min(low.Height-1,low.Height-sh+j+b+2)));
     double k=(7-Math.Abs(a))*(7-Math.Abs(b));total+=k;
     red+=p.R*k;green+=p.G*k;blue+=p.B*k;
    }
    samples[j,i]=Tint(red/total,green/total,blue/total,light);
   }
  }
  var bg=new Bitmap(width,height);
  var rng=new Random(1247);
  for(int y=0;y<height;y++)for(int x=0;x<width;x++){
   int a=x/step,b=y/step;
   double s=(x%step)/(double)step,t=(y%step)/(double)step;
   var p=samples[b,a];var q=samples[b,a+1];var u=samples[b+1,a];var v=samples[b+1,a+1];
   double f=(1-s)*(1-t),g=s*(1-t),i=(1-s)*t,j=s*t;
   int noise=rng.Next(-2,3);
   double edge=y==0?(light?.9:.6):1;
   double bias= (y==0?(light?0:47):0)+noise;
   bg.SetPixel(x,y,Color.FromArgb(Clip((p.R*f+q.R*g+u.R*i+v.R*j)*edge+bias),
     Clip((p.G*f+q.G*g+u.G*i+v.G*j)*edge+bias),Clip((p.B*f+q.B*g+u.B*i+v.B*j)*edge+bias)));
  }
  return bg;
 }
 public static void Refresh(Strip strip,Rectangle screen,int height,bool light){
  string key="-";Bitmap next=null;
  try{
   if(!SystemInformation.HighContrast&&Convert.ToInt32(Registry.GetValue(theme,"EnableTransparency",1))==1){
    int mode;string path=PathAt(screen,out mode);
    if(!String.IsNullOrEmpty(path)&&Path.IsPathRooted(path)&&!path.StartsWith(@"\\")&&mode!=1&&mode!=5&&File.Exists(path)){
     key=path+"|"+File.GetLastWriteTimeUtc(path).Ticks+"|"+screen+"|"+height+"|"+mode+"|"+light;
     if(key==strip.WallKey)return;
     next=Draw(path,screen,height,mode,light);
    }
   }
  }catch{key="-";}
  if(key==strip.WallKey)return;
  var old=strip.Wall;strip.Wall=next;strip.WallKey=key;
  strip.Invalidate();if(old!=null)old.Dispose();
 }
}
