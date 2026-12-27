using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

// The persisted values are hashes of app identities plus an occurrence index.
// They do not include live window titles or handles.
internal sealed class AppOrder {
 readonly string path;
 List<string> order=new List<string>();
 readonly Dictionary<string,string> keys=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 public int Count {get{return order.Count;}}
 public AppOrder(string path){
  this.path=path;
  try{
   if(File.Exists(path))order=File.ReadLines(path).Where(k=>k.Length==64&&k.All(Uri.IsHexDigit)).Distinct().Take(4096).ToList();
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 string Identity(Slot s){
  if(s.Pin!=null){
   var p=s.Pin;
   return "pin:"+(!String.IsNullOrEmpty(p.App)?p.App:!String.IsNullOrEmpty(p.PathName)?p.PathName:!String.IsNullOrEmpty(p.Target)?p.Target:p.Name);
  }
  var t=s.Task;
  if(!String.IsNullOrEmpty(t.App)&&!t.App.StartsWith("*PID",StringComparison.OrdinalIgnoreCase))return "app:"+t.App;
  if(!String.IsNullOrEmpty(t.Package))return "package:"+t.Package;
  return "program:"+(String.IsNullOrEmpty(t.Exe)?t.Class:t.Exe);
 }
 public List<Slot> Apply(List<Slot> all){
  var found=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  foreach(var s in all){
   string identity=Identity(s);
   int i;found.TryGetValue(identity,out i);found[identity]=i+1;
   string key=identity+"\n"+i;
   string digest;
   if(!keys.TryGetValue(key,out digest)){
    using(var hash=SHA256.Create())digest=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key.ToUpperInvariant()))).Replace("-","");
    keys[key]=digest;
   }
   s.OrderKey=digest;
  }
  if(order.Count==0)return all;
  var index=new Dictionary<string,int>();
  for(int i=0;i<order.Count;i++)index[order[i]]=i;
  return all.OrderBy(s=>{int n;return index.TryGetValue(s.OrderKey,out n)?n:Int32.MaxValue;}).ToList();
 }
 void Store(List<string> values){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllLines(temp,values,new UTF8Encoding(false));
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
   order=values;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public void Remember(List<Slot> all){
  var live=all.Select(s=>s.OrderKey).ToList();
  var active=new HashSet<string>(live);
  if(active.Contains(null)||active.Count!=all.Count)throw new InvalidDataException("Invalid button identities.");
  // Keep placeholders for apps that are currently closed. New entries get
  // inserted without changing the order of the still-visible buttons.
  var merged=new List<string>();int n=0;
  foreach(var old in order){
   if(active.Contains(old))merged.Add(live[n++]);else merged.Add(old);
  }
  merged.AddRange(live.Skip(n));
  if(merged.Count>4096)merged=live;
  Store(merged);
 }
 public void Reset(){Store(new List<string>());}
}

internal sealed class ButtonDrag:IDisposable {
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 readonly Strip left,right;
 readonly Timer watch=new Timer{Interval=15};
 readonly Action<List<Slot>> show,save;
 List<Slot> initial;
 Slot picked;
 Point down,last;
 int current;
 bool dragging,inside;
 int released;
 public bool Pending {get{return picked!=null;}}
 public ButtonDrag(Strip left,Strip right,Action<List<Slot>> show,Action<List<Slot>> save){
  this.left=left;this.right=right;this.show=show;this.save=save;
  watch.Tick+=delegate{
   if(!Pending)return;
   var position=Cursor.Position;
   if((GetAsyncKeyState(SystemInformation.MouseButtonsSwapped?2:1)&0x8000)==0){
    // Let a normal WM_LBUTTONUP take precedence over the capture fallback.
    if(++released>=3)Finish(position);
   }else{
    released=0;Move(position);
   }
  };
 }
 public void Begin(Slot item,Point pt,List<Slot> items){
  if(Pending)Cancel();
  if(item==null||item.Kind!=null||!items.Contains(item))return;
  initial=items.ToList();picked=item;down=last=pt;
  current=initial.IndexOf(item);released=0;inside=true;dragging=false;watch.Start();
 }
 public static List<Slot> At(List<Slot> items,Slot item,int dest){
  var result=items.ToList();result.Remove(item);result.Insert(dest,item);return result;
 }
 public void Move(Point pt){
  if(!Pending||pt==last)return;
  last=pt;
  if(!dragging){
   var minimum=SystemInformation.DragSize;
   if(Math.Abs(pt.X-down.X)<Math.Max(5,minimum.Width)&&Math.Abs(pt.Y-down.Y)<Math.Max(5,minimum.Height))return;
   dragging=true;
   left.ClearHover();right.ClearHover();
  }
  var bar=BarAt(pt);
  inside=bar!=null;
  int dest=inside?Nearest(bar,pt.X):initial.IndexOf(picked);
  if(dest!=current){current=dest;show(At(initial,picked,dest));}
  foreach(var strip in new[]{left,right}){
   strip.Moving=inside?picked:null;
   strip.DrawGhost=inside&&strip==bar;
   strip.GhostX=pt.X-strip.Left;
   if(strip.Visible)strip.Invalidate();
  }
 }
 Strip BarAt(Point p){
  foreach(var bar in new[]{left,right}){
   if(!bar.Visible||!bar.Parts.Any(i=>i.S.Kind==null))continue;
   if(p.X>=bar.Left&&p.X<bar.Right&&p.Y>=bar.Top-18&&p.Y<bar.Bottom+12)return bar;
  }
  return null;
 }
 int Nearest(Strip bar,int x){
  int offset=bar==left?0:left.Parts.Count(i=>i.S.Kind==null);
  var cells=bar.Parts.Where(i=>i.S.Kind==null).ToList();
  int px=x-bar.Left;
  int target=0,dist=Int32.MaxValue;
  for(int i=0;i<cells.Count;i++){
   var bounds=cells[i].Box;
   int d=Math.Abs(px-bounds.X-bounds.Width/2);if(d<dist){dist=d;target=i;}
  }
  return offset+target;
 }
 public bool Finish(Point pt){
  if(!Pending)return false;
  Move(pt);
  bool consumed=dragging;
  var order=initial;
  bool commit=dragging&&inside&&current!=order.IndexOf(picked);
  if(commit)order=At(order,picked,current);
  Clear();
  if(consumed)show(order);
  if(commit)save(order);
  return consumed;
 }
 void Clear(){
  watch.Stop();
  picked=null;initial=null;dragging=false;
  foreach(var bar in new[]{left,right}){
   bar.Moving=null;bar.DrawGhost=false;bar.ClearHover();
  }
 }
 public void Cancel(){
  if(!Pending)return;
  var before=initial;bool changed=dragging;Clear();if(changed)show(before);
 }
 public void Dispose(){Cancel();watch.Dispose();}
}
