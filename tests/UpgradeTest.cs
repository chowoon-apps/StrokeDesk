using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

// Real Windows test for 1.9.7: an older StrokeDesk running from another folder, and autostart pointing elsewhere.
// Usage: UpgradeTest.exe <new StrokeDesk.exe> <older StrokeDesk.exe>   Exit code 0 = all passed.
static class UpgradeTest {
    delegate bool EnumProc(IntPtr h,IntPtr l);
    [DllImport("user32")]static extern bool EnumWindows(EnumProc f,IntPtr l);
    [DllImport("user32")]static extern bool EnumChildWindows(IntPtr parent,EnumProc f,IntPtr l);
    [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32")]static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run",ApprovedPath=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",OwnPath=@"Software\StrokeDesk";

    static int failures;
    static void Result(bool ok,string name,string detail){Console.WriteLine((ok?"PASS ":"FAIL ")+name+(ok||detail==null?"":"  ["+detail+"]"));if(!ok)failures++;}

    static int Main(string[] args){
        if(args.Length!=2){Console.WriteLine("usage: UpgradeTest.exe <new StrokeDesk.exe> <older StrokeDesk.exe>");return 2;}
        string work=Path.Combine(Path.GetTempPath(),"sd-upgrade-"+Process.GetCurrentProcess().Id);
        string a=Path.Combine(work,"old"),b=Path.Combine(work,"new");Directory.CreateDirectory(a);Directory.CreateDirectory(b);
        string oldExe=Path.Combine(a,"StrokeDesk.exe"),newExe=Path.Combine(b,"StrokeDesk.exe");
        File.Copy(args[1],oldExe);File.Copy(args[0],newExe);
        object savedRun=Get(RunPath,"StrokeDesk"),savedApproved=Get(ApprovedPath,"StrokeDesk");
        try{
            // 1. Older copy running elsewhere, autostart points to it and is switched off in Windows Settings.
            Set(RunPath,"StrokeDesk","\""+oldExe+"\"");
            Set(ApprovedPath,"StrokeDesk",new byte[]{3,0,0,0,0,0,0,0,0,0,0,0});
            Delete(OwnPath,"KeepAutostart");
            var old=Start(oldExe);Thread.Sleep(3500);
            Result(!old.HasExited,"older version (1.9.3) running",null);
            var neu=Start(newExe);
            var dlg=WaitDialog(neu,"이전 버전",10000);
            Result(dlg!=IntPtr.Zero,"new version asks to replace the older one",null);
            Answer(dlg,6);
            Result(old.WaitForExit(8000),"older version closed after [예]",null);
            var auto=WaitDialog(neu,"로그인 시 실행",10000);
            Result(auto!=IntPtr.Zero,"new version asks to move autostart",null);
            Answer(auto,6);Thread.Sleep(2500);
            Result(!neu.HasExited,"new version keeps running",neu.HasExited?"exit "+neu.ExitCode:null);
            Result(String.Equals(Get(RunPath,"StrokeDesk") as string,"\""+newExe+"\"",StringComparison.OrdinalIgnoreCase),"autostart now points to the new file",Get(RunPath,"StrokeDesk") as string);
            Result(Get(ApprovedPath,"StrokeDesk")==null,"Windows 'off' switch cleared",null);
            // A third start opens the settings window of the running new version.
            var again=Start(newExe);
            Result(again.WaitForExit(10000)&&again.ExitCode==0,"starting again exits",null);
            string title=null;var w=Stopwatch.StartNew();
            while(title==null&&w.ElapsedMilliseconds<5000){title=WindowWith(neu,t=>t.StartsWith("StrokeDesk ")&&t.Contains("설정"));Thread.Sleep(200);}
            Result(title!=null,"running new version opens its settings",title);
            Kill(neu);

            // 2. [아니요] keeps the older version running and the new one exits.
            old=Start(oldExe);Thread.Sleep(3500);
            neu=Start(newExe);
            dlg=WaitDialog(neu,"이전 버전",10000);
            Result(dlg!=IntPtr.Zero,"asks again when the older version runs",null);
            Answer(dlg,7);
            Result(neu.WaitForExit(8000),"new version exits after [아니요]",null);
            Thread.Sleep(500);Result(!old.HasExited,"older version keeps running after [아니요]",null);
            Kill(old);

            // 3. Autostart elsewhere, [아니요] is remembered.
            Set(RunPath,"StrokeDesk","\""+oldExe+"\"");
            neu=Start(newExe);
            auto=WaitDialog(neu,"로그인 시 실행",10000);
            Result(auto!=IntPtr.Zero,"asks about autostart pointing elsewhere",null);
            Answer(auto,7);Thread.Sleep(1500);
            Result(String.Equals(Get(RunPath,"StrokeDesk") as string,"\""+oldExe+"\"",StringComparison.OrdinalIgnoreCase),"[아니요] leaves autostart unchanged",null);
            Kill(neu);
            neu=Start(newExe);Thread.Sleep(5000);
            Result(WaitDialog(neu,"로그인 시 실행",100)==IntPtr.Zero&&!neu.HasExited,"[아니요] is not asked again",null);
            Kill(neu);
            return failures==0?0:1;
        }
        catch(Exception ex){Console.WriteLine("FAIL exception  ["+ex+"]");return 1;}
        finally{
            foreach(var p in Process.GetProcessesByName("StrokeDesk"))Kill(p);
            Restore(RunPath,"StrokeDesk",savedRun);Restore(ApprovedPath,"StrokeDesk",savedApproved);Delete(OwnPath,"KeepAutostart");
            Thread.Sleep(1000);try{Directory.Delete(work,true);}catch(Exception){}
            Console.WriteLine(failures==0?"Upgrade tests passed.":"Upgrade tests failed: "+failures);
        }
    }
    static Process Start(string exe){return Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});}
    static void Kill(Process p){try{if(!p.HasExited){p.Kill();p.WaitForExit(5000);}}catch(Exception){}}
    // Message box (#32770) of the process whose text contains the given words.
    static IntPtr WaitDialog(Process p,string words,int ms){
        var w=Stopwatch.StartNew();
        do{
            IntPtr found=IntPtr.Zero;
            EnumWindows((h,l)=>{int pid;GetWindowThreadProcessId(h,out pid);
                if(pid==p.Id&&IsWindowVisible(h)&&Class(h)=="#32770"&&AllText(h).Contains(words))found=h;return true;},IntPtr.Zero);
            if(found!=IntPtr.Zero)return found;
            Thread.Sleep(150);
        }while(w.ElapsedMilliseconds<ms);
        return IntPtr.Zero;
    }
    static void Answer(IntPtr dialog,int id){if(dialog!=IntPtr.Zero)PostMessage(dialog,0x0111,new IntPtr(id),IntPtr.Zero);}
    static string WindowWith(Process p,Func<string,bool> match){
        string found=null;
        EnumWindows((h,l)=>{int pid;GetWindowThreadProcessId(h,out pid);if(pid==p.Id&&IsWindowVisible(h)){var t=Text(h);if(match(t))found=t;}return true;},IntPtr.Zero);
        return found;
    }
    static string Class(IntPtr h){var sb=new StringBuilder(64);GetClassName(h,sb,64);return sb.ToString();}
    static string Text(IntPtr h){var sb=new StringBuilder(1024);GetWindowText(h,sb,1024);return sb.ToString();}
    static string AllText(IntPtr h){var sb=new StringBuilder(Text(h));EnumChildWindows(h,(c,l)=>{sb.Append(' ').Append(Text(c));return true;},IntPtr.Zero);return sb.ToString();}
    static object Get(string key,string name){using(var k=Registry.CurrentUser.OpenSubKey(key))return k==null?null:k.GetValue(name);}
    static void Set(string key,string name,object value){using(var k=Registry.CurrentUser.CreateSubKey(key)){if(value is byte[])k.SetValue(name,value,RegistryValueKind.Binary);else k.SetValue(name,value);}}
    static void Delete(string key,string name){using(var k=Registry.CurrentUser.OpenSubKey(key,true))if(k!=null)k.DeleteValue(name,false);}
    static void Restore(string key,string name,object value){if(value==null)Delete(key,name);else Set(key,name,value);}
}
