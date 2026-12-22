using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// Real update test with published files: the previous version runs, [업데이트 확인] is pressed in its settings window,
// and it downloads the latest published release from GitHub and replaces itself.
// Usage: UpdateTest.exe <previous StrokeDesk.exe> <latest version, e.g. 1.10.0> <SHA256 of the published file> <1.9.x settings.xml>
// Exit code 0 = all passed.
static class UpdateTest {
    delegate bool EnumProc(IntPtr h,IntPtr l);
    [DllImport("user32")]static extern bool EnumWindows(EnumProc f,IntPtr l);
    [DllImport("user32")]static extern bool EnumChildWindows(IntPtr parent,EnumProc f,IntPtr l);
    [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32")]static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);

    static int failures;
    static void Result(bool ok,string name,string detail){Console.WriteLine((ok?"PASS ":"FAIL ")+name+(ok||detail==null?"":"  ["+detail+"]"));if(!ok)failures++;}

    static int Main(string[] args){
        if(args.Length!=4){Console.WriteLine("usage: UpdateTest.exe <previous exe> <latest version> <sha256> <settings.xml>");return 2;}
        string dir=Path.Combine(Path.GetTempPath(),"sd-update-"+Process.GetCurrentProcess().Id);Directory.CreateDirectory(dir);
        string exe=Path.Combine(dir,"StrokeDesk.exe"),xml=Path.Combine(dir,"settings.xml");
        File.Copy(args[0],exe);
        string before=FileVersion(exe),oldHash=Hash(exe);
        // A personal settings file: one changed Brave gesture and one "모든 프로그램" gesture.
        string text=File.ReadAllText(args[3]);
        if(!text.Contains("<Shortcut>Ctrl+W</Shortcut>")||!text.Contains("</Rules>")){Console.WriteLine("FAIL test settings file not as expected");return 1;}
        text=text.Replace("<Shortcut>Ctrl+W</Shortcut>","<Shortcut>Ctrl+F4</Shortcut>")
            .Replace("</Rules>","<Rule><App>*</App><Shape>↓→</Shape><Name>창 닫기</Name><Shortcut>Alt+F4</Shortcut><Enabled>true</Enabled></Rule></Rules>");
        File.WriteAllText(xml,text,new UTF8Encoding(false));string xmlHash=Hash(xml);
        Console.WriteLine("INFO "+before+" -> "+args[1]);
        try{
            var old=Start(exe);Thread.Sleep(3500);
            Result(!old.HasExited,"previous version "+before+" running",null);

            Report("after the previous version started",xml,ref xmlHash);
            Settings(old,exe);Report("after its settings window opened",xml,ref xmlHash);

            // 1. The new version dies while starting: the previous EXE comes back and keeps running.
            Result(Ask(old,exe),"[업데이트 확인] offers the new version",AnyDialog(old));
            Answer(Dialog(old,"지금 업데이트할까요"),6);
            bool killed=false;var watch=Stopwatch.StartNew();
            while(!killed&&watch.ElapsedMilliseconds<60000){
                foreach(var p in Process.GetProcessesByName("StrokeDesk"))if(p.Id!=old.Id){try{p.Kill();killed=true;}catch(Exception){}}
                if(!killed)Thread.Sleep(2);
            }
            Result(killed,"new version stopped during its start (simulated failure)",AnyDialog(old));
            var failed=WaitDialog(old,"업데이트 실패",40000);
            Result(failed!=IntPtr.Zero,"previous version reports the failed update",AnyDialog(old));
            Answer(failed,1);Answer(failed,2);Thread.Sleep(1000);
            Result(!old.HasExited,"previous version still running",null);
            Result(File.Exists(exe)&&Hash(exe)==oldHash,"previous EXE restored unchanged",File.Exists(exe)?FileVersion(exe):"missing");
            bool same=Hash(xml)==xmlHash;string left=File.ReadAllText(xml);
            Result(same,"settings.xml untouched by the failed update","schema "+left.Substring(left.IndexOf("<Version>"),21)+", browsers "+Count(left,"@browsers"));
            Result(Files(dir)=="settings.xml,StrokeDesk.exe","no leftover files after the failed update",Files(dir));

            // 2. The real update.
            Result(Ask(old,exe),"[업데이트 확인] works again after the failure",AnyDialog(old));
            Answer(Dialog(old,"지금 업데이트할까요"),6);
            Result(old.WaitForExit(60000),"previous version closed",AnyDialog(old));
            Thread.Sleep(5000);
            var now=Process.GetProcessesByName("StrokeDesk");
            Result(now.Length==1,"exactly one StrokeDesk running",now.Length.ToString());
            Result(FileVersion(exe)==args[1],"EXE is now "+args[1],FileVersion(exe));
            Result(String.Equals(Hash(exe),args[2],StringComparison.OrdinalIgnoreCase),"EXE is exactly the published file (SHA256)",Hash(exe));
            Result(Files(dir)=="settings.xml,StrokeDesk.exe","only the EXE and settings.xml in the folder",Files(dir));
            string after=File.ReadAllText(xml);
            Result(after.Contains("<Shortcut>Ctrl+F4</Shortcut>")&&!after.Contains("<Shortcut>Ctrl+W</Shortcut>"),"changed Brave gesture kept",null);
            Result(after.Contains("창 닫기")&&after.Contains("Alt+F4"),"own gesture kept",null);
            Result(Count(after,"<App>brave.exe</App>")==1&&Count(after,"<App>@browsers</App>")==11,"11 default gestures for every browser, 1 Brave-only",Count(after,"<App>brave.exe</App>")+" / "+Count(after,"<App>@browsers</App>"));
            if(now.Length==1){
                Result(Settings(now[0],exe)!=IntPtr.Zero,"settings window of the new version opens",null);
                Press(now[0],"업데이트 확인");
                var latest=WaitDialog(now[0],"현재 최신 버전",30000);
                Result(latest!=IntPtr.Zero,"new version says it is the latest",AnyDialog(now[0]));
            }
            return failures==0?0:1;
        }
        catch(Exception ex){Console.WriteLine("FAIL exception  ["+ex+"]");failures++;return 1;}
        finally{
            foreach(var p in Process.GetProcessesByName("StrokeDesk"))try{p.Kill();p.WaitForExit(5000);}catch(Exception){}
            Thread.Sleep(500);try{Directory.Delete(dir,true);}catch(Exception){}
            Console.WriteLine(failures==0?"Update tests passed.":"Update tests failed: "+failures);
        }
    }
    // The previous version may tidy the file by itself (not part of the update); the comparison starts from that.
    static void Report(string when,string xml,ref string hash){
        string now=Hash(xml);if(now!=hash)Console.WriteLine("INFO settings.xml rewritten by the previous version itself "+when);
        hash=now;
    }
    // Opens the settings window, presses the button and waits for the offer. GitHub limits anonymous requests, so it retries.
    static bool Ask(Process p,string exe){
        for(int i=0;i<4;i++){
            if(Settings(p,exe)==IntPtr.Zero)return false;
            Press(p,"업데이트 확인");
            var w=Stopwatch.StartNew();
            while(w.ElapsedMilliseconds<30000){
                if(Dialog(p,"지금 업데이트할까요")!=IntPtr.Zero)return true;
                IntPtr limited=Dialog(p,"횟수 제한");if(limited==IntPtr.Zero)limited=Dialog(p,"연결하지 못했습니다");
                if(limited!=IntPtr.Zero){Console.WriteLine("INFO retry: "+AllText(limited).Trim());Answer(limited,1);Answer(limited,2);break;}
                Thread.Sleep(200);
            }
            Thread.Sleep(20000);
        }
        return false;
    }
    // Starting StrokeDesk again opens the settings window of the running copy; then the 일반 설정 tab is chosen.
    static IntPtr Settings(Process p,string exe){
        IntPtr form=SettingsForm(p);
        if(form==IntPtr.Zero){
            using(var again=Start(exe))again.WaitForExit(10000);
            var w=Stopwatch.StartNew();
            while((form=SettingsForm(p))==IntPtr.Zero&&w.ElapsedMilliseconds<8000)Thread.Sleep(200);
        }
        if(form==IntPtr.Zero)return form;
        EnumChildWindows(form,(c,l)=>{if(Class(c).Contains("SysTabControl32"))PostMessage(c,0x1330,new IntPtr(1),IntPtr.Zero);return true;},IntPtr.Zero);
        Thread.Sleep(800);
        return form;
    }
    static IntPtr SettingsForm(Process p){return Window(p,h=>{var t=Text(h);return t.StartsWith("StrokeDesk ")&&t.EndsWith("설정");});}
    static void Press(Process p,string button){
        IntPtr form=SettingsForm(p),found=IntPtr.Zero;
        EnumChildWindows(form,(c,l)=>{if(Text(c)==button&&Class(c).IndexOf("BUTTON",StringComparison.OrdinalIgnoreCase)>=0)found=c;return true;},IntPtr.Zero);
        if(found==IntPtr.Zero)Console.WriteLine("INFO button not found: "+button);
        else PostMessage(found,0x00F5,IntPtr.Zero,IntPtr.Zero);
    }
    static Process Start(string exe){return Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});}
    static IntPtr Window(Process p,Func<IntPtr,bool> match){
        IntPtr found=IntPtr.Zero;
        EnumWindows((h,l)=>{int pid;GetWindowThreadProcessId(h,out pid);if(pid==p.Id&&IsWindowVisible(h)&&match(h))found=h;return true;},IntPtr.Zero);
        return found;
    }
    static IntPtr Dialog(Process p,string words){return Window(p,h=>Class(h)=="#32770"&&AllText(h).Contains(words));}
    static IntPtr WaitDialog(Process p,string words,int ms){
        var w=Stopwatch.StartNew();IntPtr d;
        while((d=Dialog(p,words))==IntPtr.Zero&&w.ElapsedMilliseconds<ms)Thread.Sleep(150);
        return d;
    }
    static string AnyDialog(Process p){try{var d=Window(p,h=>Class(h)=="#32770");return d==IntPtr.Zero?"no dialog":AllText(d);}catch(Exception){return "no process";}}
    static void Answer(IntPtr dialog,int id){if(dialog!=IntPtr.Zero)PostMessage(dialog,0x0111,new IntPtr(id),IntPtr.Zero);}
    static string Class(IntPtr h){var sb=new StringBuilder(128);GetClassName(h,sb,128);return sb.ToString();}
    static string Text(IntPtr h){var sb=new StringBuilder(2048);GetWindowText(h,sb,2048);return sb.ToString();}
    static string AllText(IntPtr h){var sb=new StringBuilder(Text(h));EnumChildWindows(h,(c,l)=>{sb.Append(' ').Append(Text(c));return true;},IntPtr.Zero);return sb.ToString();}
    static string Files(string dir){return String.Join(",",Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).ToArray());}
    static int Count(string s,string part){return (s.Length-s.Replace(part,"").Length)/part.Length;}
    static string FileVersion(string f){var v=FileVersionInfo.GetVersionInfo(f);return v.FileMajorPart+"."+v.FileMinorPart+"."+v.FileBuildPart;}
    static string Hash(string f){using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","");}
}
