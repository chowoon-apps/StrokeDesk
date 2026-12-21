using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Real browser test. Checks gestures with and without the page context menu open, and prints window diagnostics.
// StrokeDesk gets a 1.9.7 settings file with the default Brave rules, so the 1.10 conversion to
// "모든 브라우저" is part of what is tested.
// Usage: MenuTest.exe <StrokeDesk.exe> <browser folder> <browser exe> [--as-brave]
//   --as-brave copies the folder and renames the exe to brave.exe (Brave itself is not on the test machine).
// Exit code 0 = all passed.
static class MenuTest {
    [StructLayout(LayoutKind.Sequential)]struct MouseInput{public int dx,dy;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)]struct KeyInput{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Explicit)]struct Union{[FieldOffset(0)]public MouseInput mouse;[FieldOffset(0)]public KeyInput key;}
    [StructLayout(LayoutKind.Sequential)]struct Input{public uint type;public Union u;}
    [StructLayout(LayoutKind.Sequential)]struct RECT{public int l,t,r,b;}
    [StructLayout(LayoutKind.Sequential)]struct GUITHREADINFO{public int cbSize,flags;public IntPtr active,focus,capture,menuOwner,moveSize,caret;public RECT caretRect;}
    [DllImport("user32",SetLastError=true)]static extern uint SendInput(uint n,Input[] inputs,int size);
    [DllImport("user32")]static extern IntPtr GetForegroundWindow();
    delegate bool EnumProc(IntPtr h,IntPtr l);
    [DllImport("user32")]static extern bool EnumWindows(EnumProc f,IntPtr l);
    [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")]static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32")]static extern bool GetWindowRect(IntPtr h,out RECT r);
    [DllImport("user32")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32")]static extern bool GetGUIThreadInfo(uint thread,ref GUITHREADINFO info);
    [DllImport("user32")]static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr h);

    static int failures;static string processName="brave";
    static void Result(bool ok,string name,string detail){Console.WriteLine((ok?"PASS ":"FAIL ")+name+(ok||detail==null?"":"  ["+detail+"]"));if(!ok)failures++;}
    static void Info(string s){Console.WriteLine("INFO "+s);}

    static int Main(string[] args){
        try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(Exception){}
        if(args.Length<3){Console.WriteLine("usage: MenuTest.exe <StrokeDesk.exe> <browser folder> <browser exe> [--as-brave]");return 2;}
        bool asBrave=args.Length>3&&args[3]=="--as-brave";string exeName=asBrave?"brave.exe":args[2];
        bool firefox=String.Equals(exeName,"firefox.exe",StringComparison.OrdinalIgnoreCase);
        processName=Path.GetFileNameWithoutExtension(exeName);
        Console.WriteLine("INFO browser "+args[2]+(asBrave?" renamed to brave.exe":""));
        string work=Path.Combine(Path.GetTempPath(),"sd-menu-"+Process.GetCurrentProcess().Id);Directory.CreateDirectory(work);
        Process desk=null;
        try{
            string browserDir=args[1];
            if(asBrave){browserDir=Path.Combine(work,"browser");CopyDir(args[1],browserDir);File.Move(Path.Combine(browserDir,args[2]),Path.Combine(browserDir,"brave.exe"));}
            string page=Path.Combine(work,"page.html");
            File.WriteAllText(page,"<!doctype html><html><head><meta charset='utf-8'><title>SD-A</title></head><body style='margin:0;height:3000px;background:#fff'>"+
                "<p style='font:20px sans-serif;padding:20px'>StrokeDesk menu test</p><script>"+
                "var n=(+sessionStorage.n||0)+1;sessionStorage.n=n;function t(){document.title=(location.hash=='#b'?'SD-B':'SD-A')+' r'+n;}"+
                "addEventListener('popstate',t);if(location.hash=='#b')t();else setTimeout(function(){history.pushState({},'','#b');t();},1500);</script></body></html>",new UTF8Encoding(false));
            // StrokeDesk with the default Brave rules for back/forward.
            string sd=Path.Combine(work,"sd");Directory.CreateDirectory(sd);File.Copy(args[0],Path.Combine(sd,"StrokeDesk.exe"));
            File.WriteAllText(Path.Combine(sd,"settings.xml"),
                "<?xml version=\"1.0\"?>\r\n<Settings xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n"+
                "  <Version>15</Version>\r\n  <Distance>24</Distance>\r\n  <Trail>true</Trail>\r\n  <Rules>\r\n"+
                "    <Rule><App>brave.exe</App><Shape>←</Shape><Name>뒤로 가기</Name><Shortcut>Alt+Left</Shortcut><Enabled>true</Enabled></Rule>\r\n"+
                "    <Rule><App>brave.exe</App><Shape>→</Shape><Name>앞으로 가기</Name><Shortcut>Alt+Right</Shortcut><Enabled>true</Enabled></Rule>\r\n"+
                "    <Rule><App>brave.exe</App><Shape>↑↓</Shape><Name>새로고침</Name><Shortcut>F5</Shortcut><Enabled>true</Enabled></Rule>\r\n"+
                "  </Rules>\r\n</Settings>\r\n",new UTF8Encoding(false));
            desk=Process.Start(new ProcessStartInfo(Path.Combine(sd,"StrokeDesk.exe")){UseShellExecute=false,WorkingDirectory=sd});
            string profile=Path.Combine(work,"profile"),url=new Uri(page).AbsoluteUri,arguments;
            if(firefox){
                Directory.CreateDirectory(profile);
                File.WriteAllText(Path.Combine(profile,"user.js"),String.Join("\n",new[]{
                    "user_pref(\"browser.shell.checkDefaultBrowser\", false);","user_pref(\"browser.aboutwelcome.enabled\", false);",
                    "user_pref(\"browser.startup.homepage_override.mstone\", \"ignore\");","user_pref(\"startup.homepage_welcome_url\", \"\");",
                    "user_pref(\"startup.homepage_welcome_url.additional\", \"\");","user_pref(\"datareporting.policy.dataSubmissionPolicyBypassNotification\", true);",
                    "user_pref(\"toolkit.telemetry.reportingpolicy.firstRun\", false);","user_pref(\"browser.tabs.warnOnClose\", false);",
                    "user_pref(\"trailhead.firstrun.didSeeAboutWelcome\", true);","user_pref(\"app.update.disabledForTesting\", true);",
                    "user_pref(\"browser.startup.page\", 0);",
                    // The test page adds its history entry without a click; Firefox would skip it on Back otherwise.
                    "user_pref(\"browser.navigation.requireUserInteraction\", false);",""}));
                arguments="-profile \""+profile+"\" -no-remote -new-instance -width 1100 -height 800 \""+url+"\"";
            }
            else arguments="--user-data-dir=\""+profile+"\" --no-first-run --no-default-browser-check --disable-sync --disable-extensions --new-window --window-position=120,120 --window-size=1100,800 \""+url+"\"";
            var browser=Process.Start(new ProcessStartInfo(Path.Combine(browserDir,exeName),arguments){UseShellExecute=false});
            IntPtr main=IntPtr.Zero;var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<45000){main=FindTitle("SD-B");if(main!=IntPtr.Zero)break;Thread.Sleep(300);}
            Result(main!=IntPtr.Zero,"browser shows the test page",null);
            if(main==IntPtr.Zero)return 1;
            Thread.Sleep(1500);
            RECT wr;GetWindowRect(main,out wr);
            var pagePoint=new Point(wr.l+(wr.r-wr.l)/3,wr.t+(wr.b-wr.t)/2);
            Info("browser window "+wr.l+","+wr.t+" - "+wr.r+","+wr.b+", page point "+pagePoint);
            MoveTo(pagePoint);Button(0x0002);Button(0x0004);Thread.Sleep(500);
            Info("foreground is browser: "+(GetForegroundWindow()==main));

            // 1. Baseline: ← goes back, → goes forward.
            Drag(pagePoint,-1,0);
            Result(WaitTitle(main,"SD-A",3000),"baseline: ← goes back",Title(main));
            Drag(pagePoint,1,0);
            Result(WaitTitle(main,"SD-B",3000),"baseline: → goes forward",Title(main));

            // 2. Open the page context menu with a short right click, then gesture outside the menu.
            foreach(var start in new[]{"outside the menu","on the menu"}){
                MoveTo(pagePoint);Button(0x0008);Thread.Sleep(40);Button(0x0010);Thread.Sleep(900);
                var popups=Popups(browser,main);
                Result(popups.Count>0,"context menu opened ("+start+")",null);
                Dump("menu open",main,popups);
                Point from=pagePoint;
                if(start=="on the menu"&&popups.Count>0){RECT m;GetWindowRect(popups[0],out m);from=new Point((m.l+m.r)/2,m.t+(m.b-m.t)*3/4);}
                else from=new Point(pagePoint.X-150,pagePoint.Y-150);
                bool overlay=Drag(from,-1,0);
                Info("trail window during gesture: "+overlay);
                bool back=WaitTitle(main,"SD-A",3000);
                var left=Popups(browser,main);
                Dump("after gesture",main,left);
                Result(back,"menu open, gesture "+start+": ← goes back",Title(main));
                Result(left.Count==0,"menu open, gesture "+start+": menu closed",left.Count+" popup(s) left");
                // Reset state for the next round.
                if(left.Count>0){Key(0x1B);Thread.Sleep(300);}
                if(Title(main).StartsWith("SD-A")){Drag(pagePoint,1,0);WaitTitle(main,"SD-B",3000);}
                Thread.Sleep(400);
            }
            // 3. Menu open, key command (F5 reload is sent as a key, not as a browser command).
            {
                string before=Title(main);int loads=int.Parse(System.Text.RegularExpressions.Regex.Match(before,@" r(\d+)").Groups[1].Value);
                MoveTo(pagePoint);Button(0x0008);Thread.Sleep(40);Button(0x0010);Thread.Sleep(900);
                Result(Popups(browser,main).Count>0,"context menu opened (key command)",null);
                var q=new Point(pagePoint.X-150,pagePoint.Y-150);MoveTo(q);Button(0x0008);Thread.Sleep(30);
                for(int i=0;i<14;i++){q.Offset(0,-10);MoveTo(q);Thread.Sleep(15);}
                for(int i=0;i<14;i++){q.Offset(0,10);MoveTo(q);Thread.Sleep(15);}
                Thread.Sleep(200);Button(0x0010);
                bool reloaded=WaitTitle(main,"SD-B r"+(loads+1)+" ",4000);
                var left=Popups(browser,main);Dump("after F5 gesture",main,left);
                Result(reloaded,"menu open, ↑↓ sends F5 to the page",Title(main));
                Result(left.Count==0,"menu open, ↑↓: menu closed",left.Count+" popup(s) left");
            }
            Result(!desk.HasExited,"StrokeDesk still running",null);
            return failures==0?0:1;
        }
        catch(Exception ex){Console.WriteLine("FAIL exception  ["+ex+"]");return 1;}
        finally{
            try{if(desk!=null&&!desk.HasExited)desk.Kill();}catch(Exception){}
            foreach(var p in Process.GetProcessesByName(processName)){try{p.Kill();}catch(Exception){}}
            Thread.Sleep(1500);
            try{Directory.Delete(work,true);}catch(Exception){}
            Console.WriteLine(failures==0?"Menu tests passed.":"Menu tests failed: "+failures);
        }
    }
    static void CopyDir(string from,string to){
        Directory.CreateDirectory(to);
        foreach(var f in Directory.GetFiles(from))File.Copy(f,Path.Combine(to,Path.GetFileName(f)));
        foreach(var d in Directory.GetDirectories(from))CopyDir(d,Path.Combine(to,Path.GetFileName(d)));
    }
    static bool Drag(Point start,int dx,int dy){
        var p=start;MoveTo(p);Button(0x0008);Thread.Sleep(30);
        for(int i=0;i<14;i++){p=new Point(p.X+dx*10,p.Y+dy*10);MoveTo(p);Thread.Sleep(15);}
        Thread.Sleep(200);bool overlay=OverlayVisible();
        Button(0x0010);Thread.Sleep(100);return overlay;
    }
    static bool OverlayVisible(){
        bool found=false;
        EnumWindows((h,l)=>{int pid;GetWindowThreadProcessId(h,out pid);
            try{if(IsWindowVisible(h)&&(GetWindowLong(h,-20)&0x80020)==0x80020&&Process.GetProcessById(pid).ProcessName=="StrokeDesk")found=true;}catch(Exception){}
            return true;},IntPtr.Zero);
        return found;
    }
    // Visible top-level popup windows of the browser other than the main window (menus).
    static List<IntPtr> Popups(Process browser,IntPtr main){
        int mainPid;GetWindowThreadProcessId(main,out mainPid);
        var list=new List<IntPtr>();
        EnumWindows((h,l)=>{int pid;GetWindowThreadProcessId(h,out pid);
            if(h!=main&&pid==mainPid&&IsWindowVisible(h)){
                RECT r;GetWindowRect(h,out r);
                if((GetWindowLong(h,-16)&unchecked((int)0x80000000))!=0&&r.r-r.l>80&&r.b-r.t>80)list.Add(h);
            }
            return true;},IntPtr.Zero);
        return list;
    }
    static void Dump(string when,IntPtr main,List<IntPtr> popups){
        var fg=GetForegroundWindow();int pid;uint thread=GetWindowThreadProcessId(main,out pid);
        var gi=new GUITHREADINFO{cbSize=Marshal.SizeOf(typeof(GUITHREADINFO))};GetGUIThreadInfo(thread,ref gi);
        Info(when+": foreground="+Describe(fg)+" (main="+(fg==main)+", owner="+Describe(GetWindow(fg,4))+")");
        Info(when+": browser GUI thread flags=0x"+gi.flags.ToString("X")+" active="+Describe(gi.active)+" focus="+Describe(gi.focus)+" capture="+Describe(gi.capture)+" menuOwner="+Describe(gi.menuOwner));
        foreach(var h in popups)Info(when+": popup "+Describe(h)+" owner="+Describe(GetWindow(h,4)));
    }
    static string Describe(IntPtr h){
        if(h==IntPtr.Zero)return "none";
        var c=new StringBuilder(128);GetClassName(h,c,128);RECT r;GetWindowRect(h,out r);
        return "0x"+h.ToString("X")+" "+c+" ["+r.l+","+r.t+" "+(r.r-r.l)+"x"+(r.b-r.t)+"] style=0x"+GetWindowLong(h,-16).ToString("X8")+" ex=0x"+GetWindowLong(h,-20).ToString("X8");
    }
    static IntPtr FindTitle(string prefix){
        IntPtr found=IntPtr.Zero;
        EnumWindows((h,l)=>{if(IsWindowVisible(h)&&Title(h).StartsWith(prefix))found=h;return true;},IntPtr.Zero);
        return found;
    }
    static string Title(IntPtr h){var sb=new StringBuilder(256);GetWindowText(h,sb,256);return sb.ToString();}
    static bool WaitTitle(IntPtr h,string prefix,int ms){var w=Stopwatch.StartNew();while(w.ElapsedMilliseconds<ms){if(Title(h).StartsWith(prefix))return true;Thread.Sleep(100);}return false;}
    static void Send(Input i){if(SendInput(1,new[]{i},Marshal.SizeOf(typeof(Input)))!=1)throw new Exception("SendInput failed: "+Marshal.GetLastWin32Error());}
    static void MoveTo(Point p){
        var v=System.Windows.Forms.SystemInformation.VirtualScreen;
        int x=(int)Math.Round((p.X-v.Left)*65535.0/(v.Width-1)),y=(int)Math.Round((p.Y-v.Top)*65535.0/(v.Height-1));
        Send(new Input{type=0,u=new Union{mouse=new MouseInput{dx=x,dy=y,flags=0x0001|0x8000|0x4000}}});
    }
    static void Button(uint flags){Send(new Input{type=0,u=new Union{mouse=new MouseInput{flags=flags}}});Thread.Sleep(10);}
    static void Key(ushort vk){Send(new Input{type=1,u=new Union{key=new KeyInput{vk=vk}}});Send(new Input{type=1,u=new Union{key=new KeyInput{vk=vk,flags=2}}});}
}
