using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.Serialization;
class Test{
 static Assembly asm;static int checks;
 static object F(object o,string n){return o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(o);}
 static void Check(bool b,string n){if(!b)throw new Exception(n);Console.WriteLine("PASS "+n);checks++;}
 static void Mouse(Control c,string msg,int x,int y){c.GetType().GetMethod(msg,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c,new object[]{new MouseEventArgs(MouseButtons.Right,1,x,y,0)});}
 [STAThread]static void Main(string[] args){
 asm=Assembly.LoadFrom(Path.GetFullPath(args[0]));var model=asm.GetType("Settings");var load=model.GetMethod("Load");object cfg=load.Invoke(null,null);
 if(args.Length>1)return;
 var rules=(System.Collections.IList)F(cfg,"Rules");
 Check(rules.Count==12,"portable defaults");
 var desktop=FormatterServices.GetUninitializedObject(asm.GetType("Desktop"));asm.GetType("Desktop").GetField("Config").SetValue(desktop,cfg);
 using(var editor=(Form)Activator.CreateInstance(asm.GetType("Editor"),desktop)){
 editor.Show();Application.DoEvents();var list=(ListView)F(editor,"list");
 Check(list.Items.Count==12&&!((Button)F(editor,"modify")).Enabled,"list and initial toolbar");
 list.Items[0].Selected=true;Application.DoEvents();
 Check(((Button)F(editor,"modify")).Enabled,"selection enables edit");
 using(var timer=new Timer{Interval=80}){
 timer.Tick+=(s,e)=>{timer.Stop();var dlg=Application.OpenForms.Cast<Form>().Single(f=>f!=editor);
 var pad=(Control)F(dlg,"pad");var action=(ComboBox)F(dlg,"action");var key=(TextBox)F(dlg,"shortcut");var save=(Button)F(dlg,"save");
 Check(!key.Visible&&save.Enabled,"existing rule opens without self conflict");
 Mouse(pad,"OnMouseDown",25,25);Mouse(pad,"OnMouseUp",125,25);
 Check(!save.Enabled&&((Label)F(dlg,"status")).Text.Contains("앞으로"),"live conflict blocks save");
 Mouse(pad,"OnMouseDown",25,25);Mouse(pad,"OnMouseMove",100,25);Mouse(pad,"OnMouseMove",100,120);Mouse(pad,"OnMouseUp",190,120);
 action.SelectedItem="사용자 지정 단축키";key.Text="Ctrl+F";Check(key.Visible&&save.Enabled,"custom shortcut");
 action.SelectedItem="동작 미지정";Check(!key.Visible&&save.Enabled,"unassigned action");
 ((TextBox)F(dlg,"name")).Text="나중에 지정";save.PerformClick();};
 timer.Start();typeof(ListView).GetMethod("OnItemActivate",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(list,new object[]{EventArgs.Empty});
 }
 var saved=(System.Collections.IList)F(load.Invoke(null,null),"Rules");var r=saved[0];Func<string,string> val=n=>(string)r.GetType().GetProperty(n).GetValue(r,null);
 Check(saved.Count==12&&val("Shape")=="→↓→"&&val("Shortcut")==""&&val("Name")=="나중에 지정","edited rule persisted");
 list.Items[0].Checked=false;Application.DoEvents();saved=(System.Collections.IList)F(load.Invoke(null,null),"Rules");Check(!(bool)saved[0].GetType().GetProperty("Enabled").GetValue(saved[0],null),"checkbox persisted");

 using(var timer=new Timer{Interval=80}){
 timer.Tick+=(s,e)=>{timer.Stop();var dlg=Application.OpenForms.Cast<Form>().Single(f=>f!=editor);((ComboBox)F(dlg,"app")).Text="notepad.exe";((ComboBox)F(dlg,"action")).SelectedItem="맨 위로";
 var pad=(Control)F(dlg,"pad");Mouse(pad,"OnMouseDown",100,100);Mouse(pad,"OnMouseUp",100,30);((Button)F(dlg,"save")).PerformClick();};
 timer.Start();editor.GetType().GetMethod("Edit",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(editor,new object[]{null});}
 saved=(System.Collections.IList)F(load.Invoke(null,null),"Rules");Check(saved.Count==13&&(string)saved[12].GetType().GetProperty("Shortcut").GetValue(saved[12],null)=="ScrollTop","add preset by drawing");
 editor.Close();
 }Console.WriteLine("Total "+checks);
 }}


