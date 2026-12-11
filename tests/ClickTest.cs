using System;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Runtime.InteropServices;
class ClickTest{
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 static void Send(ListView v,Point p,int msg){PostMessage(v.Handle,msg,new IntPtr(msg==514?0:1),new IntPtr((p.Y<<16)|p.X));}
 [STAThread]static void Main(){
 var asm=Assembly.LoadFrom(System.IO.Path.GetFullPath("StrokeDesk/StrokeDesk.exe"));
 using(var f=new Form())using(var v=(ListView)Activator.CreateInstance(asm.GetType("GestureList"))){
 v.View=View.Details;v.FullRowSelect=true;v.CheckBoxes=true;v.Dock=DockStyle.Fill;v.Columns.Add("use",60);v.Columns.Add("action",180);f.Controls.Add(v);
 var row=v.Items.Add(new ListViewItem(new[]{"","Test"}));int edits=0;v.ItemActivate+=(s,e)=>edits++;f.Show();Application.DoEvents();
 var p=new Point(95,row.Bounds.Top+row.Bounds.Height/2);
 foreach(bool initial in new[]{false,true}){row.Checked=initial;int before=edits;Send(v,p,513);Send(v,p,514);Send(v,p,515);Send(v,p,514);Application.DoEvents();Application.DoEvents();if(row.Checked!=initial||edits!=before+1)throw new Exception("double click");Console.WriteLine("PASS row double click "+initial);}
 int x=0;while(x<60&&(v.HitTest(x,p.Y).Location&ListViewHitTestLocations.StateImage)==0)x++;if(x==60)throw new Exception("checkbox missing");
 p.X=x;int count=edits;Send(v,p,513);Send(v,p,514);Application.DoEvents();if(row.Checked||edits!=count)throw new Exception("checkbox");Console.WriteLine("PASS checkbox click");
 }}
}

