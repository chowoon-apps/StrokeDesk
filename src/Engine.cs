using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

static class Native {
    public delegate IntPtr Hook(int code,IntPtr msg,IntPtr data);
    [DllImport("user32",SetLastError=true)]public static extern IntPtr SetWindowsHookEx(int id,Hook cb,IntPtr module,uint thread);
    [DllImport("kernel32",CharSet=CharSet.Auto)]public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32")]public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")]public static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr msg,IntPtr data);
    [DllImport("user32")]public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")]public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")]public static extern IntPtr GetAncestor(IntPtr w,uint flags);
    [DllImport("user32")]public static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
    [DllImport("user32")]public static extern short GetAsyncKeyState(int k);
    [DllImport("user32")]public static extern bool SetProcessDPIAware();
    [DllImport("user32")]public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32",SetLastError=true)]static extern uint SendInput(uint count,Input[] input,int size);
    [StructLayout(LayoutKind.Sequential)]public struct Event{public Point p;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)]struct Mouse{public int x,y;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)]struct Key{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Explicit)]struct Union{[FieldOffset(0)]public Mouse mouse;[FieldOffset(0)]public Key key;}
    [StructLayout(LayoutKind.Sequential)]struct Input{public uint type;public Union u;}
    public static UIntPtr Marker=new UIntPtr(0x53444731);
    static readonly int[] modifierKeys={16,17,18,91,92};
    static bool Send(Input[] a){return SendInput((uint)a.Length,a,Marshal.SizeOf(typeof(Input)))==a.Length;}
    public static bool Click(){return Send(new uint[]{8,16}.Select(f=>new Input{u=new Union{mouse=new Mouse{flags=f,extra=Marker}}}).ToArray());}
    static bool ModifierHeld(){foreach(int k in modifierKeys)if(GetAsyncKeyState(k)<0)return true;return false;}
    public static bool WheelInput(int delta,int count){
        if(ModifierHeld())return false;
        var input=new Input{u=new Union{mouse=new Mouse{flags=0x0800,data=unchecked((uint)delta),extra=Marker}}};return Send(Enumerable.Repeat(input,count).ToArray());
    }
    [DllImport("user32")]public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32",SetLastError=true)]static extern bool PostMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);
    public static int NavigationCommand(string app,string chord){
        if(!String.Equals(app,"brave.exe",StringComparison.OrdinalIgnoreCase))return 0;
        if(String.Equals(chord,"Alt+Left",StringComparison.OrdinalIgnoreCase))return 1;
        if(String.Equals(chord,"Alt+Right",StringComparison.OrdinalIgnoreCase))return 2;
        return 0;
    }
    static Input KeyInput(Keys key,bool release){
        bool ext=(key>=Keys.Prior&&key<=Keys.Down)||key==Keys.Insert||key==Keys.Delete||key==Keys.LWin||key==Keys.RWin||key==Keys.RMenu||key==Keys.RControlKey;
        return new Input{type=1,u=new Union{key=new Key{vk=(ushort)key,flags=(uint)((release?2:0)|(ext?1:0)),extra=Marker}}};
    }
    static Keys[] ChordKeys(string chord){
        Keys[] keys=Settings.Parse(chord);
        for(int i=0;i<keys.Length;i++){
            if(keys[i]==Keys.ControlKey)keys[i]=Keys.LControlKey;
            else if(keys[i]==Keys.Menu)keys[i]=Keys.LMenu;
            else if(keys[i]==Keys.ShiftKey)keys[i]=Keys.LShiftKey;
        }
        return keys;
    }
    static Keys[] PendingReleases(Keys[] keys,int inserted){
        int n=keys.Length;int count=Math.Min(inserted,2*n-inserted);
        var result=new Keys[count];
        for(int i=0;i<count;i++)result[i]=keys[count-1-i];
        return result;
    }
    public static bool Press(IntPtr window,string app,string chord){
        if(Settings.Wheel(chord))return WheelInput(chord=="WheelUp"?360:-360,1);
        if(ModifierHeld())return false;
        int command=NavigationCommand(app,chord);
        if(command!=0)return PostMessage(window,0x319,window,new IntPtr(command<<16));
        Keys[] keys=ChordKeys(chord);
        var input=new Input[keys.Length*2];
        for(int i=0;i<keys.Length;i++){input[i]=KeyInput(keys[i],false);input[input.Length-1-i]=KeyInput(keys[i],true);}
        int sent=(int)SendInput((uint)input.Length,input,Marshal.SizeOf(typeof(Input)));
        if(sent==input.Length)return true;
        if(sent>0)Send(PendingReleases(keys,sent).Select(k=>KeyInput(k,true)).ToArray());
        return false;
    }
}
class Overlay:Form {
    public readonly List<Point> Points=new List<Point>();
    public string Caption="";
    public Overlay(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;BackColor=Color.Magenta;TransparencyKey=BackColor;DoubleBuffered=true;StartPosition=FormStartPosition.Manual;Font=new Font("Malgun Gothic",13,FontStyle.Bold);}
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        if(Points.Count==0)return;
        var a=Points.Select(p=>new Point(p.X-Left,p.Y-Top)).ToArray();
        using(var pen=new Pen(Color.DodgerBlue,4)){pen.LineJoin=LineJoin.Round;if(a.Length>1)g.DrawLines(pen,a);}
        var last=a[a.Length-1];var size=TextRenderer.MeasureText(Caption,Font);
        var box=new Rectangle(Math.Max(0,Math.Min(Width-size.Width-16,last.X+18)),Math.Max(0,Math.Min(Height-size.Height-10,last.Y+20)),size.Width+12,size.Height+8);
        g.FillRectangle(Brushes.MidnightBlue,box);TextRenderer.DrawText(g,Caption,Font,box,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
}
class Desktop:ApplicationContext {
    public Settings Config;
    Overlay overlay;
    readonly System.Windows.Forms.Timer paint=new System.Windows.Forms.Timer{Interval=25};
    readonly NotifyIcon tray=new NotifyIcon();
    Native.Hook callback;IntPtr hook,target;string app;Stroke stroke;bool dirty,moved,paused;Point start;
    Editor editor; readonly Control dispatch=new Control(); readonly int ownPid=Process.GetCurrentProcess().Id; bool discardRelease;
    public Desktop(){
        dispatch.CreateControl(); Config=Settings.Load();var menu=new ContextMenuStrip();
        menu.Items.Add("제스처 설정",null,(s,e)=>OpenEditor());
        var pause=new ToolStripMenuItem("일시 정지"){CheckOnClick=true};pause.CheckedChanged+=(s,e)=>{paused=pause.Checked;};menu.Items.Add(pause);
        menu.Items.Add("종료",null,(s,e)=>ExitThread());
        tray.Icon=Ui.AppIcon;tray.Text="StrokeDesk · 마우스 제스처";tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>OpenEditor();
        callback=OnMouse;hook=Native.SetWindowsHookEx(14,callback,Native.GetModuleHandle(null),0);
        if(hook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
        tray.Visible=true;paint.Tick+=(s,e)=>{paint.Stop();if(dirty&&overlay!=null&&stroke!=null&&moved&&Config.Trail){dirty=false;
            var r=Config.Find(app,stroke.Shape);overlay.Caption=stroke.Shape+"  "+(r==null?"미등록":r.Name);
            if(!overlay.Visible){overlay.Bounds=SystemInformation.VirtualScreen;overlay.Show();}overlay.Invalidate();}};
    }
    void ReleaseTrail(){paint.Stop();dirty=false;if(overlay!=null){overlay.Dispose();overlay=null;}}
    void OpenEditor(){if(editor==null||editor.IsDisposed)editor=new Editor(this);editor.Show();editor.Activate();}
    IntPtr OnMouse(int code,IntPtr msg,IntPtr data){
        if(code>=0){
            int m=msg.ToInt32();
            if(m==0x204)discardRelease=false;
            if(m==0x205&&discardRelease){discardRelease=false;return new IntPtr(1);}
            if(stroke!=null&&(m==0x201||m==0x207||m==0x20A||m==0x20B)){stroke=null;ReleaseTrail();discardRelease=true;}
            if(m==0x204||stroke!=null&&(m==0x200||m==0x205)){
                var ev=(Native.Event)Marshal.PtrToStructure(data,typeof(Native.Event));
                if(ev.extra!=Native.Marker){
                    if(m==0x204 && !paused && Native.GetAsyncKeyState(16)>=0&&Native.GetAsyncKeyState(1)>=0){
                        target=Native.GetAncestor(Native.WindowFromPoint(ev.p),2);
                        if(target!=IntPtr.Zero){
                            int pid;Native.GetWindowThreadProcessId(target,out pid);
                            if(pid==ownPid)return Native.CallNextHookEx(hook,code,msg,data);
                            try{using(var p=Process.GetProcessById(pid))app=p.ProcessName+".exe";}catch(ArgumentException){app="";}catch(System.ComponentModel.Win32Exception){app="";}
                            if(app!=""&&Config.Rules.Any(r=>r.Enabled&&(r.App=="*"||String.Equals(r.App,app,StringComparison.OrdinalIgnoreCase)))){
                                if(target!=Native.GetForegroundWindow()&&!Native.SetForegroundWindow(target))return Native.CallNextHookEx(hook,code,msg,data);
                                start=ev.p;stroke=new Stroke(start);moved=false;return new IntPtr(1);
                            }
                        }
                    }else if(stroke!=null){
                        stroke.Move(ev.p,Config.Distance);
                        moved|=Math.Max(Math.Abs(ev.p.X-start.X),Math.Abs(ev.p.Y-start.Y))>=Config.Distance;
                        if(m==0x200&&moved&&Config.Trail){
                            if(overlay==null){overlay=new Overlay();overlay.Points.Add(start);}
                            var pts=overlay.Points;Point last=pts[pts.Count-1];if(Math.Abs(last.X-ev.p.X)+Math.Abs(last.Y-ev.p.Y)>3){
                                if(pts.Count>=1024)pts.RemoveRange(0,256);pts.Add(ev.p);dirty=true;
                            }
                            if(dirty&&!paint.Enabled)paint.Start();
                        }
                        if(m==0x205){
                            var rule=Config.Find(app,stroke.Shape);bool click=!moved;IntPtr window=target;string targetApp=app;var point=ev.p;stroke=null;ReleaseTrail();dirty=false;
                            if(click||(rule!=null&&!String.IsNullOrWhiteSpace(rule.Shortcut)))dispatch.BeginInvoke((Action)(()=>{
                                if(paused||Native.GetForegroundWindow()!=window)return;
                                if((click||Settings.Wheel(rule.Shortcut))&&Native.GetAncestor(Native.WindowFromPoint(Cursor.Position),2)!=window)return;
                                if(!click&&Settings.Edge(rule.Shortcut)){Edges.Run(window,point,rule.Shortcut=="ScrollTop");return;}
                                if(!(click?Native.Click():Native.Press(window,targetApp,rule.Shortcut)))Feedback();
                            }));
                            return new IntPtr(1);
                        }
                    }
                }
            }
        }
        return Native.CallNextHookEx(hook,code,msg,data);
    }
    void Feedback(){tray.ShowBalloonTip(1500,"StrokeDesk","입력을 전달하지 못했습니다. 보조 키와 창 권한을 확인하세요.",ToolTipIcon.Info);}
    protected override void ExitThreadCore(){Native.UnhookWindowsHookEx(hook);ReleaseTrail();paint.Dispose();dispatch.Dispose();tray.Visible=false;tray.Dispose();base.ExitThreadCore();}
}
static class Program {
    [STAThread]static void Main(){
        bool first;using(var mutex=new Mutex(true,@"Local\StrokeDesk.v1",out first)){
            if(!first)return;
            try{Native.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){Native.SetProcessDPIAware();}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try{Application.Run(new Desktop());}catch(Exception e){MessageBox.Show(e.Message,"StrokeDesk 시작 오류");}
        }
    }
}
