using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// End-to-end test on a real Windows desktop: starts a copy of StrokeDesk.exe with test rules for this
// program, drives the mouse with SendInput and checks what this window receives.
// Usage: GestureTest.exe <StrokeDesk.exe>   Exit code 0 = all passed.
class GestureTest:Form {
    [StructLayout(LayoutKind.Sequential)]struct MouseInput{public int dx,dy;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)]struct KeyInput{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Explicit)]struct Union{[FieldOffset(0)]public MouseInput mouse;[FieldOffset(0)]public KeyInput key;}
    [StructLayout(LayoutKind.Sequential)]struct Input{public uint type;public Union u;}
    [DllImport("user32",SetLastError=true)]static extern uint SendInput(uint n,Input[] inputs,int size);
    [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")]static extern IntPtr GetForegroundWindow();
    delegate bool EnumProc(IntPtr h,IntPtr l);
    [DllImport("user32")]static extern bool EnumWindows(EnumProc f,IntPtr l);
    [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")]static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32")]static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32")]static extern short GetAsyncKeyState(int vk);

    readonly List<string> log=new List<string>();
    void Log(string s){lock(log)log.Add(s);}
    string[] Snapshot(){lock(log)return log.ToArray();}
    void Clear(){lock(log)log.Clear();}
    protected override void OnKeyDown(KeyEventArgs e){Log("key "+e.KeyCode+(e.Control?" ctrl":"")+(e.Shift?" shift":"")+(e.Alt?" alt":""));e.Handled=true;base.OnKeyDown(e);}
    protected override void OnMouseDown(MouseEventArgs e){Log("down "+e.Button);base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){Log("up "+e.Button);base.OnMouseUp(e);}

    static int failures;static Process desk;static string work;
    static void Result(bool ok,string name,string detail){Console.WriteLine((ok?"PASS ":"FAIL ")+name+(ok||detail==null?"":"  ["+detail+"]"));if(!ok)failures++;}

    [STAThread]static int Main(string[] args){
        try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(Exception){}
        if(args.Length!=1||!File.Exists(args[0])){Console.WriteLine("usage: GestureTest.exe <StrokeDesk.exe>");return 2;}
        Application.EnableVisualStyles();
        work=Path.Combine(Path.GetTempPath(),"sd-gesture-"+Process.GetCurrentProcess().Id);Directory.CreateDirectory(work);
        string exe=Path.Combine(work,"StrokeDesk.exe");File.Copy(args[0],exe,true);
        string me=Path.GetFileName(Application.ExecutablePath);
        File.WriteAllText(Path.Combine(work,"settings.xml"),
            "<?xml version=\"1.0\"?>\r\n<Settings xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n"+
            "  <Version>15</Version>\r\n  <Distance>24</Distance>\r\n  <Trail>true</Trail>\r\n  <Rules>\r\n"+
            "    <Rule><App>"+me+"</App><Shape>→</Shape><Name>시험 1</Name><Shortcut>F8</Shortcut><Enabled>true</Enabled></Rule>\r\n"+
            "    <Rule><App>"+me+"</App><Shape>↓→</Shape><Name>시험 2</Name><Shortcut>Ctrl+Shift+F9</Shortcut><Enabled>true</Enabled></Rule>\r\n"+
            "  </Rules>\r\n</Settings>\r\n",new UTF8Encoding(false));
        var form=new GestureTest{Text="StrokeDesk gesture test",StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(80,80,900,700),TopMost=true,KeyPreview=true,BackColor=Color.White};
        int code=0;
        form.Shown+=(s,e)=>{var t=new Thread(()=>{code=form.Run(exe);try{form.BeginInvoke((Action)form.Close);}catch(Exception){}}){IsBackground=true};t.Start();};
        Application.Run(form);
        try{if(desk!=null&&!desk.HasExited){desk.Kill();desk.WaitForExit(5000);}}catch(Exception){}
        try{Directory.Delete(work,true);}catch(Exception){}
        Console.WriteLine(failures==0&&code==0?"Gesture tests passed.":"Gesture tests failed: "+failures);
        return failures==0&&code==0?0:1;
    }

    Point center;
    int Run(string exe){
        try{
            Invoke((Action)(()=>{center=PointToScreen(new Point(ClientSize.Width/3,ClientSize.Height/3));}));
            desk=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});
            Thread.Sleep(3500);
            Result(!desk.HasExited,"StrokeDesk starts and stays running",desk.HasExited?"exit "+desk.ExitCode:null);
            if(desk.HasExited)return 1;
            // Make this window foreground with a normal left click.
            MoveTo(center);Button(0x0002);Button(0x0004);Thread.Sleep(300);
            Result(Invoke((Func<bool>)(()=>GetForegroundWindow()==Handle)).Equals(true),"test window is foreground",null);
            Clear();

            // A: → runs F8, the right button is swallowed, the trail window shows and hides.
            bool overlay;Drag(new[]{new Size(1,0)},out overlay);
            var a=WaitFor(l=>l.Contains("key F8"),2500);
            Result(a.Contains("key F8"),"gesture → sends F8",String.Join(", ",a));
            Result(!a.Any(x=>x.EndsWith("Right")),"gesture right button not delivered",String.Join(", ",a));
            Result(overlay,"trail window visible while drawing",null);
            Result(captionBlue>800&&captionText>40,"caption box shows white text inside","box pixels "+captionBlue+", text pixels "+captionText);
            Thread.Sleep(400);Result(!OverlayVisible(),"trail window hidden after release",null);
            Clear();

            // A2: when the caption box moves on, its old place must be fully cleared (no purple edges left).
            {
                var q=center;MoveTo(q);Button(0x0008);Thread.Sleep(20);
                for(int i=0;i<12;i++){q.Offset(10,0);MoveTo(q);Thread.Sleep(15);}
                Thread.Sleep(300);var first=FindBox(q);
                for(int i=0;i<20;i++){q.Offset(0,-10);MoveTo(q);Thread.Sleep(15);}
                for(int i=0;i<10;i++){q.Offset(10,0);MoveTo(q);Thread.Sleep(15);}
                Thread.Sleep(300);
                int marks=first.IsEmpty?-1:CountMarks(Rectangle.Inflate(first,3,3));
                Button(0x0010);
                Result(!first.IsEmpty,"caption box found",null);
                Result(marks==0,"old caption place left clean","leftover pixels "+marks+" at "+first);
                Thread.Sleep(400);Clear();
            }

            // B: ↓→ runs Ctrl+Shift+F9 with left-side modifiers.
            Drag(new[]{new Size(0,1),new Size(1,0)},out overlay);
            var b=WaitFor(l=>l.Any(x=>x.StartsWith("key F9")),2500);
            Result(b.Contains("key F9 ctrl shift"),"gesture ↓→ sends Ctrl+Shift+F9",String.Join(", ",b));
            Thread.Sleep(300);
            var held=new[]{0x10,0x11,0x12,0x5B}.Where(k=>GetAsyncKeyState(k)<0).ToArray();
            Result(held.Length==0,"no modifier key left pressed",String.Join(",",held));
            Clear();

            // C: a short right click is replayed as a normal right click.
            for(int i=0;i<5;i++){
                MoveTo(center);Button(0x0008);Thread.Sleep(30);Button(0x0010);
                var c=WaitFor(l=>l.Contains("up Right"),2000);
                Result(c.Contains("down Right")&&c.Contains("up Right"),"short right click "+(i+1)+" delivered",String.Join(", ",c));
                Clear();Thread.Sleep(150);
            }

            // D: left click during a gesture cancels it.
            MoveTo(center);Button(0x0008);for(int i=1;i<=6;i++){MoveTo(new Point(center.X+i*10,center.Y));Thread.Sleep(15);}
            Button(0x0002);Button(0x0004);Button(0x0010);
            var d=WaitFor(l=>false,900);
            Result(!d.Contains("key F8"),"left click cancels gesture",String.Join(", ",d));
            Result(d.Contains("down Left"),"left click still delivered",String.Join(", ",d));
            Thread.Sleep(300);Clear();

            // E: Shift + right drag passes through untouched.
            Key(0xA0,false);MoveTo(center);Button(0x0008);for(int i=1;i<=10;i++){MoveTo(new Point(center.X+i*10,center.Y));Thread.Sleep(15);}Button(0x0010);Key(0xA0,true);
            var e2=WaitFor(l=>l.Contains("up Right"),1500);
            Result(e2.Contains("down Right")&&e2.Contains("up Right")&&!e2.Contains("key F8"),"shift + right drag passes through",String.Join(", ",e2));
            Clear();

            // F: starting StrokeDesk again opens the settings window of the running copy.
            var second=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});
            bool quit=second.WaitForExit(10000);
            Result(quit&&second.ExitCode==0,"second start exits",quit?"exit "+second.ExitCode:"still running");
            string title=null;var watch=Stopwatch.StartNew();
            while(title==null&&watch.ElapsedMilliseconds<5000){title=WindowTitle(t=>t.StartsWith("StrokeDesk ")&&t.Contains("설정"));Thread.Sleep(200);}
            Result(title!=null,"second start opens settings window",title);
            Result(!desk.HasExited,"StrokeDesk still running after the second start",null);

            // G (1.10): a "허용한 프로그램" gesture runs only in programs on the allow list.
            string me=Path.GetFileName(Application.ExecutablePath);
            foreach(bool listed in new[]{false,true}){
                try{desk.Kill();desk.WaitForExit(5000);}catch(Exception){}
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe),"settings.xml"),
                    "<?xml version=\"1.0\"?>\r\n<Settings xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n"+
                    "  <Version>16</Version>\r\n  <Distance>24</Distance>\r\n  <Trail>true</Trail>\r\n  <Rules>\r\n"+
                    "    <Rule><App>*</App><Shape>→</Shape><Name>허용 시험</Name><Shortcut>F8</Shortcut><Enabled>true</Enabled></Rule>\r\n"+
                    "    <Rule><App>@browsers</App><Shape>←</Shape><Name>뒤로 가기</Name><Shortcut>Alt+Left</Shortcut><Enabled>true</Enabled></Rule>\r\n"+
                    "  </Rules>\r\n  <Allowed>"+(listed?"<string>"+me+"</string>":"")+"</Allowed>\r\n</Settings>\r\n",new UTF8Encoding(false));
                desk=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});
                Thread.Sleep(3500);
                Result(!desk.HasExited,"allow list "+(listed?"with":"without")+" this program: StrokeDesk running",null);
                MoveTo(center);Button(0x0002);Button(0x0004);Thread.Sleep(300);Clear();
                Drag(new[]{new Size(1,0)},out overlay);
                var g=WaitFor(l=>l.Contains("key F8")||l.Contains("up Right"),2500);
                if(listed){
                    Result(g.Contains("key F8")&&!g.Any(x=>x.EndsWith("Right")),"listed program: gesture → sends F8",String.Join(", ",g));
                    Result(overlay,"listed program: trail window shown",null);
                }else{
                    Result(!g.Contains("key F8"),"program not on the list: no gesture",String.Join(", ",g));
                    Result(g.Contains("down Right")&&g.Contains("up Right"),"program not on the list: right drag delivered unchanged",String.Join(", ",g));
                    Result(!overlay,"program not on the list: no trail window",null);
                }
                Thread.Sleep(300);Clear();
            }
            Result(!desk.HasExited,"StrokeDesk still running at the end",null);
            return 0;
        }
        catch(Exception ex){Console.WriteLine("FAIL exception  ["+ex+"]");failures++;return 1;}
    }
    void Drag(Size[] legs,out bool overlay){
        overlay=false;var p=center;MoveTo(p);Button(0x0008);Thread.Sleep(20);
        foreach(var leg in legs){for(int i=0;i<12;i++){p=new Point(p.X+leg.Width*10,p.Y+leg.Height*10);MoveTo(p);Thread.Sleep(15);}}
        // The first gesture after start creates the trail window, which can take a moment on a cold start.
        var appear=Stopwatch.StartNew();Thread.Sleep(250);
        while(!(overlay=OverlayVisible())&&appear.ElapsedMilliseconds<1500)Thread.Sleep(50);
        captionBlue=0;captionText=0;CheckCaption(p,out captionBlue,out captionText);
        Button(0x0010);
    }
    int captionBlue,captionText;
    // The caption is a MidnightBlue box with white text drawn right-below the cursor.
    // Counts box pixels and white text pixels inside the box (the test window behind is white, so only pixels inside the box count).
    static void CheckCaption(Point cursor,out int blue,out int text){
        var area=new Rectangle(cursor.X,cursor.Y,520,160);
        using(var bmp=new Bitmap(area.Width,area.Height))
        using(var g=Graphics.FromImage(bmp)){
            g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            int minX=int.MaxValue,minY=int.MaxValue,maxX=-1,maxY=-1;blue=0;
            for(int y=0;y<bmp.Height;y++)for(int x=0;x<bmp.Width;x++){var c=bmp.GetPixel(x,y);if(Math.Abs(c.R-25)<6&&Math.Abs(c.G-25)<6&&Math.Abs(c.B-112)<8){blue++;if(x<minX)minX=x;if(y<minY)minY=y;if(x>maxX)maxX=x;if(y>maxY)maxY=y;}}
            text=0;if(maxX<0)return;
            for(int y=minY+1;y<maxY;y++)for(int x=minX+1;x<maxX;x++){var c=bmp.GetPixel(x,y);if(c.R>200&&c.G>200&&c.B>200)text++;}
        }
    }
    // Screen rectangle of the MidnightBlue caption box right-below the cursor, or Empty.
    static Rectangle FindBox(Point cursor){
        var area=new Rectangle(cursor.X,cursor.Y,520,160);
        using(var bmp=new Bitmap(area.Width,area.Height))
        using(var g=Graphics.FromImage(bmp)){
            g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            int minX=int.MaxValue,minY=int.MaxValue,maxX=-1,maxY=-1;
            for(int y=0;y<bmp.Height;y++)for(int x=0;x<bmp.Width;x++){var c=bmp.GetPixel(x,y);if(Math.Abs(c.R-25)<6&&Math.Abs(c.G-25)<6&&Math.Abs(c.B-112)<8){if(x<minX)minX=x;if(y<minY)minY=y;if(x>maxX)maxX=x;if(y>maxY)maxY=y;}}
            return maxX<0?Rectangle.Empty:new Rectangle(area.X+minX,area.Y+minY,maxX-minX+1,maxY-minY+1);
        }
    }
    // Pixels that are not the white test window background.
    static int CountMarks(Rectangle r){
        using(var bmp=new Bitmap(r.Width,r.Height))
        using(var g=Graphics.FromImage(bmp)){
            g.CopyFromScreen(r.Location,Point.Empty,r.Size);int n=0;
            for(int y=0;y<bmp.Height;y++)for(int x=0;x<bmp.Width;x++){var c=bmp.GetPixel(x,y);if(c.R<235||c.G<235||c.B<235)n++;}
            return n;
        }
    }
    string[] WaitFor(Func<string[],bool> done,int ms){
        var watch=Stopwatch.StartNew();string[] s;
        do{Thread.Sleep(50);s=Snapshot();}while(!done(s)&&watch.ElapsedMilliseconds<ms);
        return s;
    }
    static void Send(Input i){if(SendInput(1,new[]{i},Marshal.SizeOf(typeof(Input)))!=1)throw new Exception("SendInput failed: "+Marshal.GetLastWin32Error());}
    static void MoveTo(Point p){
        var v=SystemInformation.VirtualScreen;
        int x=(int)Math.Round((p.X-v.Left)*65535.0/(v.Width-1)),y=(int)Math.Round((p.Y-v.Top)*65535.0/(v.Height-1));
        Send(new Input{type=0,u=new Union{mouse=new MouseInput{dx=x,dy=y,flags=0x0001|0x8000|0x4000}}});
    }
    static void Button(uint flags){Send(new Input{type=0,u=new Union{mouse=new MouseInput{flags=flags}}});Thread.Sleep(10);}
    static void Key(ushort vk,bool up){Send(new Input{type=1,u=new Union{key=new KeyInput{vk=vk,flags=up?2u:0u}}});Thread.Sleep(20);}
    static bool OverlayVisible(){
        bool found=false;
        EnumWindows((h,l)=>{int pid;GetWindowThreadProcessId(h,out pid);
            if(desk!=null&&pid==desk.Id&&IsWindowVisible(h)&&(GetWindowLong(h,-20)&0x80020)==0x80020)found=true;return true;},IntPtr.Zero);
        return found;
    }
    static string WindowTitle(Func<string,bool> match){
        string found=null;
        EnumWindows((h,l)=>{int pid;GetWindowThreadProcessId(h,out pid);
            if(desk!=null&&pid==desk.Id&&IsWindowVisible(h)){var sb=new StringBuilder(256);GetWindowText(h,sb,256);if(match(sb.ToString()))found=sb.ToString();}return true;},IntPtr.Zero);
        return found;
    }
}
