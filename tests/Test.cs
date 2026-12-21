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
 Check(list.Items.Cast<ListViewItem>().All(i=>i.SubItems[3].Text=="모든 브라우저"),"program column shows 모든 브라우저");
 list.Items[0].Selected=true;Application.DoEvents();
 Check(((Button)F(editor,"modify")).Enabled,"selection enables edit");
 using(var timer=new Timer{Interval=80}){
 timer.Tick+=(s,e)=>{timer.Stop();var dlg=Application.OpenForms.Cast<Form>().Single(f=>f!=editor);
 var pad=(Control)F(dlg,"pad");var action=(ComboBox)F(dlg,"action");var key=(TextBox)F(dlg,"shortcut");var save=(Button)F(dlg,"save");
 Check(!key.Visible&&save.Enabled,"existing rule opens without self conflict");
 var app=(ComboBox)F(dlg,"app");Check(app.Text=="모든 브라우저"&&app.Items.Contains("허용한 프로그램")&&app.Items.IndexOf("모든 브라우저")==0,"program choices: 모든 브라우저, 허용한 프로그램");
 Mouse(pad,"OnMouseDown",25,25);Mouse(pad,"OnMouseUp",125,25);
 Check(!save.Enabled&&((Label)F(dlg,"status")).Text.Contains("앞으로"),"live conflict blocks save");
 Mouse(pad,"OnMouseDown",25,25);Mouse(pad,"OnMouseMove",100,25);Mouse(pad,"OnMouseMove",100,120);Mouse(pad,"OnMouseUp",190,120);
 action.SelectedItem="사용자 지정 단축키";key.Text="Ctrl+F";Check(key.Visible&&save.Enabled,"custom shortcut");
 action.SelectedItem="동작 미지정";Check(!key.Visible&&save.Enabled,"unassigned action");
 ((TextBox)F(dlg,"name")).Text="나중에 지정";save.PerformClick();};
 timer.Start();typeof(ListView).GetMethod("OnItemActivate",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(list,new object[]{EventArgs.Empty});
 }
 var saved=(System.Collections.IList)F(load.Invoke(null,null),"Rules");var r=saved[0];Func<string,string> val=n=>(string)r.GetType().GetProperty(n).GetValue(r,null);
 Check(saved.Count==12&&val("App")=="@browsers"&&val("Shape")=="→↓→"&&val("Shortcut")==""&&val("Name")=="나중에 지정","edited rule persisted");
 list.Items[0].Checked=false;Application.DoEvents();saved=(System.Collections.IList)F(load.Invoke(null,null),"Rules");Check(!(bool)saved[0].GetType().GetProperty("Enabled").GetValue(saved[0],null),"checkbox persisted");

 using(var timer=new Timer{Interval=80}){
 timer.Tick+=(s,e)=>{timer.Stop();var dlg=Application.OpenForms.Cast<Form>().Single(f=>f!=editor);((ComboBox)F(dlg,"app")).Text="notepad.exe";((ComboBox)F(dlg,"action")).SelectedItem="맨 위로";
 var pad=(Control)F(dlg,"pad");Mouse(pad,"OnMouseDown",100,100);Mouse(pad,"OnMouseUp",100,30);((Button)F(dlg,"save")).PerformClick();};
 timer.Start();editor.GetType().GetMethod("Edit",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(editor,new object[]{null});}
 saved=(System.Collections.IList)F(load.Invoke(null,null),"Rules");Check(saved.Count==13&&(string)saved[12].GetType().GetProperty("Shortcut").GetValue(saved[12],null)=="ScrollTop","add preset by drawing");
 // 1.10 allow list in 일반 설정.
 var allow=(ListBox)F(editor,"allowList");MethodInfo addAllowed=editor.GetType().GetMethod("AddAllowed",BindingFlags.NonPublic|BindingFlags.Instance);
 Func<System.Collections.IList> allowed=()=>(System.Collections.IList)F(load.Invoke(null,null),"Allowed");
 Check(allow.Items.Count==1&&(string)allow.Items[0]=="(비어 있음)"&&!allow.Enabled&&allowed().Count==0,"allow list starts empty");
 Check((bool)addAllowed.Invoke(editor,new object[]{"notepad.exe"})&&allowed().Count==1&&(string)allowed()[0]=="notepad.exe"&&allow.Enabled&&(string)allow.Items[0]=="notepad.exe","allow list: add saved");
 Check(!(bool)addAllowed.Invoke(editor,new object[]{"NOTEPAD.EXE"})&&allowed().Count==1,"allow list: same program not added twice");
 list.Items[1].Checked=false;Application.DoEvents();Check(allowed().Count==1,"allow list kept when a gesture changes");
 using(var timer=new Timer{Interval=80}){
 timer.Tick+=(s,e)=>{timer.Stop();var dlg=Application.OpenForms.Cast<Form>().Single(f=>f!=editor);((ComboBox)F(dlg,"app")).Text="허용한 프로그램";((ComboBox)F(dlg,"action")).SelectedItem="새로고침";
 var pad=(Control)F(dlg,"pad");Mouse(pad,"OnMouseDown",30,30);Mouse(pad,"OnMouseMove",30,100);Mouse(pad,"OnMouseMove",130,100);Mouse(pad,"OnMouseMove",130,30);Mouse(pad,"OnMouseUp",130,30);((Button)F(dlg,"save")).PerformClick();};
 timer.Start();editor.GetType().GetMethod("Edit",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(editor,new object[]{null});}
 saved=(System.Collections.IList)F(load.Invoke(null,null),"Rules");
 Check(saved.Count==14&&(string)saved[13].GetType().GetProperty("App").GetValue(saved[13],null)=="*"&&list.Items[13].SubItems[3].Text=="허용한 프로그램","add gesture for 허용한 프로그램");
 allow.SelectedIndex=0;editor.GetType().GetMethod("RemoveAllowed",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(editor,null);
 Check(allowed().Count==0&&(string)allow.Items[0]=="(비어 있음)","allow list: remove saved");
 using(var picker=(Form)Activator.CreateInstance(asm.GetType("RunningPicker"),new object[]{new string[0]})){picker.Show();Application.DoEvents();Check(picker.Visible,"running program picker opens");}
 editor.Close();
 }Console.WriteLine("Total "+checks);
 }}


