using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;
using System.Text;
using System.Threading.Tasks;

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
    [StructLayout(LayoutKind.Sequential)]internal struct Mouse{public int x,y;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)]internal struct Key{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Explicit)]internal struct Union{[FieldOffset(0)]public Mouse mouse;[FieldOffset(0)]public Key key;}
    [StructLayout(LayoutKind.Sequential)]internal struct Input{public uint type;public Union u;}
    // 1.9.2: message loop for the dedicated hook thread
    [StructLayout(LayoutKind.Sequential)]public struct Msg{public IntPtr hwnd;public uint message;public IntPtr wParam,lParam;public uint time;public Point pt;}
    [DllImport("user32")]public static extern int GetMessage(out Msg m,IntPtr window,uint min,uint max);
    [DllImport("user32")]public static extern bool TranslateMessage(ref Msg m);
    [DllImport("user32")]public static extern IntPtr DispatchMessage(ref Msg m);
    [DllImport("user32",SetLastError=true)]public static extern bool PostThreadMessage(uint thread,uint message,IntPtr wParam,IntPtr lParam);
    [DllImport("kernel32")]public static extern uint GetCurrentThreadId();
    [DllImport("user32")]public static extern bool AllowSetForegroundWindow(int pid);
    // 1.9.2: process file name without a process snapshot and without exceptions
    [DllImport("kernel32",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder name,ref int size);
    [DllImport("kernel32")]static extern bool CloseHandle(IntPtr handle);
    // Full path of a process's EXE, or null.
    public static string ProcessPath(int pid){
        IntPtr process=OpenProcess(0x1000,false,pid);
        if(process==IntPtr.Zero)return null;
        try{var name=new StringBuilder(1024);int size=name.Capacity;return QueryFullProcessImageName(process,0,name,ref size)?name.ToString(0,size):null;}
        catch(Exception){return null;}finally{CloseHandle(process);}
    }
    public static string ProcessFile(int pid){
        string path=ProcessPath(pid);
        if(path!=null)return System.IO.Path.GetFileName(path);
        try{using(var p=Process.GetProcessById(pid))return p.ProcessName+".exe";}catch(Exception){return "";}
    }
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
        // 1.10: every supported browser takes the browser back/forward command (works even while a menu is open).
        if(!Settings.IsBrowser(app))return 0;
        if(String.Equals(chord,"Alt+Left",StringComparison.OrdinalIgnoreCase))return 1;
        if(String.Equals(chord,"Alt+Right",StringComparison.OrdinalIgnoreCase))return 2;
        return 0;
    }
    // 1.9.6: menus and other non-activating popups (a browser's context menu) belong to the window that owns them.
    [DllImport("user32")]static extern int GetWindowLong(IntPtr w,int index);
    [DllImport("user32")]static extern IntPtr GetWindow(IntPtr w,uint cmd);
    [StructLayout(LayoutKind.Sequential)]struct GuiRect{public int l,t,r,b;}
    [StructLayout(LayoutKind.Sequential)]struct GuiThreadInfo{public int size,flags;public IntPtr active,focus,capture,menuOwner,moveSize,caret;public GuiRect caretRect;}
    [DllImport("user32")]static extern bool GetGUIThreadInfo(uint thread,ref GuiThreadInfo info);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr w,StringBuilder name,int size);
    [DllImport("user32")]static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32")]static extern bool GetWindowRect(IntPtr w,out GuiRect r);
    delegate bool WindowProc(IntPtr w,IntPtr data);
    [DllImport("user32")]static extern bool EnumThreadWindows(uint thread,WindowProc proc,IntPtr data);
    // 1.10: Firefox draws its menus in owned "MozillaDropShadowWindowClass" windows that neither hold the mouse
    // nor use WS_EX_NOACTIVATE. Small ones are tooltips and are not treated as menus.
    static bool FirefoxMenu(IntPtr w){
        var name=new StringBuilder(64);
        if(GetClassName(w,name,64)==0||name.ToString()!="MozillaDropShadowWindowClass")return false;
        GuiRect r;return GetWindowRect(w,out r)&&r.r-r.l>=40&&r.b-r.t>=40;
    }
    static bool OwnedPopup(IntPtr w,out IntPtr owner){
        owner=IntPtr.Zero;
        if(w==IntPtr.Zero||((GetWindowLong(w,-20)&0x08000000)==0&&!FirefoxMenu(w)))return false;
        IntPtr o=GetWindow(w,4);if(o==IntPtr.Zero)return false;
        owner=GetAncestor(o,2);return owner!=IntPtr.Zero;
    }
    // The top-level window a gesture at this point is meant for.
    public static IntPtr TargetAt(Point p){
        IntPtr root=GetAncestor(WindowFromPoint(p),2),owner;
        return OwnedPopup(root,out owner)?owner:root;
    }
    // True while the window's thread shows a menu (classic Win32 menu, or a popup that holds the mouse capture).
    public static bool MenuOpen(IntPtr window){
        int pid;uint thread=GetWindowThreadProcessId(window,out pid);
        var info=new GuiThreadInfo{size=Marshal.SizeOf(typeof(GuiThreadInfo))};
        if(thread==0||!GetGUIThreadInfo(thread,ref info))return false;
        if((info.flags&(0x4|0x10))!=0)return true;
        IntPtr owner;
        if(info.capture!=IntPtr.Zero&&info.capture!=window&&OwnedPopup(info.capture,out owner)&&owner==window)return true;
        bool open=false;
        EnumThreadWindows(thread,(w,d)=>{
            if(IsWindowVisible(w)&&FirefoxMenu(w)&&GetAncestor(GetWindow(w,4),2)==window){open=true;return false;}
            return true;},IntPtr.Zero);
        return open;
    }
    // Closes an open menu with Esc so the following command reaches the window, not the menu.
    public static void CloseMenu(IntPtr window){
        for(int i=0;i<3&&MenuOpen(window);i++){
            Send(new[]{KeyInput(Keys.Escape,false),KeyInput(Keys.Escape,true)});
            for(int t=0;t<15&&MenuOpen(window);t++)Thread.Sleep(20);
        }
    }
    internal static Input KeyInput(Keys key,bool release){
        bool ext=(key>=Keys.Prior&&key<=Keys.Down)||key==Keys.Insert||key==Keys.Delete||key==Keys.LWin||key==Keys.RWin||key==Keys.RMenu||key==Keys.RControlKey;
        return new Input{type=1,u=new Union{key=new Key{vk=(ushort)key,flags=(uint)((release?2:0)|(ext?1:0)),extra=Marker}}};
    }
    internal static Keys[] ChordKeys(string chord){
        Keys[] keys=Settings.Parse(chord);
        for(int i=0;i<keys.Length;i++){
            if(keys[i]==Keys.ControlKey)keys[i]=Keys.LControlKey;
            else if(keys[i]==Keys.Menu)keys[i]=Keys.LMenu;
            else if(keys[i]==Keys.ShiftKey)keys[i]=Keys.LShiftKey;
        }
        return keys;
    }
    internal static Keys[] PendingReleases(Keys[] keys,int inserted){
        int n=keys.Length;int count=Math.Min(inserted,2*n-inserted);
        var result=new Keys[count];
        for(int i=0;i<count;i++)result[i]=keys[count-1-i];
        return result;
    }
    public static bool Press(IntPtr window,string app,string chord){
        if(Settings.Wheel(chord))return WheelInput(chord=="WheelUp"?360:-360,1);
        if(ModifierHeld())return false;
        int command=NavigationCommand(app,chord);
        // 1.10: marked as coming from the mouse (FAPPCOMMAND_MOUSE). Firefox ignores the keyboard form without a real key press;
        // Chromium browsers read only the command.
        if(command!=0)return PostMessage(window,0x319,window,new IntPtr((command|0x8000)<<16));
        Keys[] keys=ChordKeys(chord);
        var input=new Input[keys.Length*2];
        for(int i=0;i<keys.Length;i++){input[i]=KeyInput(keys[i],false);input[input.Length-1-i]=KeyInput(keys[i],true);}
        int sent=(int)SendInput((uint)input.Length,input,Marshal.SizeOf(typeof(Input)));
        if(sent==input.Length)return true;
        if(sent>0)Send(PendingReleases(keys,sent).Select(k=>KeyInput(k,true)).ToArray());
        return false;
    }
}
// 1.9.2: the trail window is reused between gestures and repaints only the changed area.
class Overlay:Form {
    readonly List<Point> points=new List<Point>();
    string caption="";Rectangle captionBox;Size captionSize;
    readonly Pen pen=new Pen(Color.DodgerBlue,4){LineJoin=LineJoin.Round};
    public Overlay(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;BackColor=Color.Magenta;TransparencyKey=BackColor;StartPosition=FormStartPosition.Manual;Font=new Font("Malgun Gothic",13,FontStyle.Bold);
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.Opaque,true);SetStyle(ControlStyles.OptimizedDoubleBuffer,false);
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
    public void Clear(){points.Clear();caption="";captionBox=Rectangle.Empty;}
    // Adds screen points and returns nothing; invalidates only the area that changed.
    public void Append(IList<Point> added,bool replace,string text){
        bool full=replace&&points.Count>0;
        if(replace)points.Clear();
        int from=Math.Max(0,points.Count-1);points.AddRange(added);
        if(points.Count==0)return;
        var dirty=Rectangle.Empty;
        if(!full)for(int i=from;i<points.Count;i++)dirty=Join(dirty,new Rectangle(points[i].X-Left-6,points[i].Y-Top-6,12,12));
        if(text!=caption)captionSize=TextRenderer.MeasureText(text,Font);
        var last=new Point(points[points.Count-1].X-Left,points[points.Count-1].Y-Top);
        var box=new Rectangle(Math.Max(0,Math.Min(Width-captionSize.Width-16,last.X+18)),Math.Max(0,Math.Min(Height-captionSize.Height-10,last.Y+20)),captionSize.Width+12,captionSize.Height+8);
        if(box!=captionBox||text!=caption){dirty=Join(Join(dirty,Grow(captionBox)),Grow(box));captionBox=box;caption=text;}
        if(full)Invalidate();else if(!dirty.IsEmpty)Invalidate(dirty);
    }
    // 1.9.5: clear a margin around the caption so no edge pixels are left behind when it moves.
    static Rectangle Grow(Rectangle r){return r.IsEmpty?r:Rectangle.Inflate(r,3,3);}
    static Rectangle Join(Rectangle a,Rectangle b){return a.IsEmpty?b:b.IsEmpty?a:Rectangle.Union(a,b);}
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
        var clip=e.ClipRectangle;if(clip.Width<=0||clip.Height<=0)return;
        if((long)clip.Width*clip.Height>1000000L){Draw(e.Graphics,clip);return;}
        using(var buffer=BufferedGraphicsManager.Current.Allocate(e.Graphics,clip)){Draw(buffer.Graphics,clip);buffer.Render(e.Graphics);}
    }
    void Draw(Graphics g,Rectangle clip){
        using(var back=new SolidBrush(BackColor))g.FillRectangle(back,clip);
        if(points.Count==0)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(points.Count>1){var a=new Point[points.Count];for(int i=0;i<a.Length;i++)a[i]=new Point(points[i].X-Left,points[i].Y-Top);g.DrawLines(pen,a);}
        if(!captionBox.IsEmpty){g.SmoothingMode=SmoothingMode.None;g.FillRectangle(Brushes.MidnightBlue,captionBox);TextRenderer.DrawText(g,caption,Font,captionBox,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.PreserveGraphicsClipping);}
    }
    protected override void Dispose(bool disposing){if(disposing){pen.Dispose();var f=Font;base.Dispose(disposing);if(f!=null)f.Dispose();return;}base.Dispose(disposing);}
}
class Desktop:ApplicationContext {
    public volatile Settings Config;
    volatile bool paused;
    Overlay overlay;
    readonly System.Windows.Forms.Timer paint=new System.Windows.Forms.Timer{Interval=25};
    readonly System.Windows.Forms.Timer idle=new System.Windows.Forms.Timer{Interval=15000};
    readonly NotifyIcon tray=new NotifyIcon();
    Editor editor; readonly Control dispatch=new Control(); readonly int ownPid=Process.GetCurrentProcess().Id;
    RegisteredWaitHandle openWait;
    // Hook thread state: touched only by the hook thread.
    Native.Hook callback;IntPtr hook,target;string app;Stroke stroke;bool moved,discardRelease;Point start;
    Thread hookThread;uint hookThreadId;int hookError;
    // Trail shared between the hook thread (writer) and the UI thread (reader).
    readonly object trailLock=new object();
    readonly List<Point> trailPoints=new List<Point>();
    bool trailActive,trailTrimmed;int trailGeneration,trailVersion;string trailShape="",trailApp="";
    int shownGeneration=-1,shownCount,shownVersion=-1;
    ToolStripMenuItem pauseItem;bool updating;
    public Desktop(EventWaitHandle open,bool updated){
        dispatch.CreateControl(); Config=Settings.Load();var menu=new ContextMenuStrip();
        menu.Items.Add("제스처 설정",null,(s,e)=>OpenEditor());
        menu.Items.Add("업데이트 확인",null,(s,e)=>CheckUpdate(null));
        var pause=new ToolStripMenuItem("일시 정지"){CheckOnClick=true};pause.CheckedChanged+=(s,e)=>{paused=pause.Checked;};menu.Items.Add(pause);pauseItem=pause;
        menu.Items.Add("종료",null,(s,e)=>ExitThread());
        tray.Icon=Ui.AppIcon;tray.Text="StrokeDesk · 마우스 제스처";tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>OpenEditor();
        paint.Tick+=(s,e)=>PaintTrail();
        idle.Tick+=(s,e)=>{idle.Stop();if(overlay!=null&&!overlay.Visible){overlay.Dispose();overlay=null;}};
        using(var ready=new ManualResetEvent(false)){
            hookThread=new Thread(HookLoop){IsBackground=true,Name="StrokeDesk hook",Priority=ThreadPriority.AboveNormal};
            hookThread.Start(ready);ready.WaitOne(5000);
        }
        if(hook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(hookError);
        tray.Visible=true;
        // 1.10: notices are joined, because a new balloon replaces the one before.
        var notice=new List<string>();
        if(updated)notice.Add("StrokeDesk "+AppInfo.Version+"(으)로 업데이트했습니다. 제스처 설정은 그대로입니다.");
        if(Config.Upgraded&&Config.Rules.Any(r=>r.App==Settings.Browsers))notice.Add("기본 제스처가 이제 모든 브라우저(Chrome, Edge, 웨일 등)에서 동작합니다.");
        if(Config.AllowNotice)notice.Add("‘허용한 프로그램’ 제스처는 이제 허용 목록에 넣은 프로그램에서만 동작합니다. 설정 > 일반 설정에서 프로그램을 추가하세요.");
        if(notice.Count>0)tray.ShowBalloonTip(8000,"StrokeDesk",String.Join("\r\n",notice),ToolTipIcon.Info);
        // The converted settings are written once the start has finished (after an update has been confirmed),
        // so a rollback to the older version never meets a file it cannot read.
        if(Config.Upgraded){var converted=Config;Post(()=>{if(Config==converted)try{converted.Save();}catch(Exception){}});}
        if(Settings.Recovered!=null)tray.ShowBalloonTip(6000,"StrokeDesk","설정 파일을 읽을 수 없어 기본 설정으로 시작했습니다. 기존 파일은 "+System.IO.Path.GetFileName(Settings.Recovered)+" 이름으로 보관했습니다.",ToolTipIcon.Warning);
        if(open!=null)openWait=ThreadPool.RegisterWaitForSingleObject(open,(s,t)=>Post(OpenEditor),null,-1,false);
    }
    void HookLoop(object ready){
        hookThreadId=Native.GetCurrentThreadId();
        callback=OnMouse;hook=Native.SetWindowsHookEx(14,callback,Native.GetModuleHandle(null),0);
        if(hook==IntPtr.Zero)hookError=Marshal.GetLastWin32Error();
        ((ManualResetEvent)ready).Set();
        if(hook==IntPtr.Zero)return;
        Native.Msg m;while(Native.GetMessage(out m,IntPtr.Zero,0,0)>0){Native.TranslateMessage(ref m);Native.DispatchMessage(ref m);}
        Native.UnhookWindowsHookEx(hook);
    }
    void Post(Action action){try{if(!dispatch.IsDisposed)dispatch.BeginInvoke(action);}catch(InvalidOperationException){}}
    void OpenEditor(){if(editor==null||editor.IsDisposed)editor=new Editor(this);editor.Show();if(editor.WindowState==FormWindowState.Minimized)editor.WindowState=FormWindowState.Normal;editor.Activate();}
    // Runs on the hook thread. Any failure lets the input through instead of breaking the hook.
    IntPtr OnMouse(int code,IntPtr msg,IntPtr data){
        if(code>=0){
            try{if(Handle(msg.ToInt32(),data))return new IntPtr(1);}
            catch(Exception){stroke=null;discardRelease=false;EndTrail();}
        }
        return Native.CallNextHookEx(hook,code,msg,data);
    }
    bool Handle(int m,IntPtr data){
        if(m==0x204)discardRelease=false;
        if(m==0x205&&discardRelease){discardRelease=false;return true;}
        if(stroke!=null&&(m==0x201||m==0x207||m==0x20A||m==0x20B)){stroke=null;EndTrail();discardRelease=true;}
        if(m!=0x204&&(stroke==null||(m!=0x200&&m!=0x205)))return false;
        var ev=(Native.Event)Marshal.PtrToStructure(data,typeof(Native.Event));
        if(ev.extra==Native.Marker)return false;
        var cfg=Config;
        if(m==0x204){
            if(stroke!=null){stroke=null;EndTrail();}
            if(paused||Native.GetAsyncKeyState(16)<0||Native.GetAsyncKeyState(1)<0)return false;
            target=Native.TargetAt(ev.p);
            if(target==IntPtr.Zero)return false;
            int pid;Native.GetWindowThreadProcessId(target,out pid);
            if(pid==ownPid)return false;
            app=Native.ProcessFile(pid);
            // 1.10: only programs with a gesture (the program itself, a browser, or one on the allow list).
            if(!cfg.Covers(app))return false;
            if(target!=Native.GetForegroundWindow()&&!Native.SetForegroundWindow(target))return false;
            start=ev.p;stroke=new Stroke(start);moved=false;return true;
        }
        stroke.Move(ev.p,cfg.Distance);
        moved|=Math.Max(Math.Abs(ev.p.X-start.X),Math.Abs(ev.p.Y-start.Y))>=cfg.Distance;
        if(m==0x200){if(moved&&cfg.Trail)AddTrail(ev.p);return false;}
        var rule=cfg.Find(app,stroke.Shape);bool click=!moved;IntPtr window=target;string targetApp=app;var point=ev.p;
        stroke=null;EndTrail();
        if(click||(rule!=null&&!String.IsNullOrWhiteSpace(rule.Shortcut)))Post(()=>Execute(click,rule,window,targetApp,point));
        return true;
    }
    void AddTrail(Point p){
        bool first=false;
        lock(trailLock){
            if(!trailActive){trailActive=true;trailPoints.Clear();trailPoints.Add(start);trailGeneration++;trailApp=app;first=true;}
            var last=trailPoints[trailPoints.Count-1];
            if(Math.Abs(last.X-p.X)+Math.Abs(last.Y-p.Y)>3){if(trailPoints.Count>=1024){trailPoints.RemoveRange(0,256);trailTrimmed=true;}trailPoints.Add(p);}
            trailShape=stroke.Shape;trailVersion++;
        }
        if(first)Post(StartTrail);
    }
    void EndTrail(){
        bool was;lock(trailLock){was=trailActive;trailActive=false;trailPoints.Clear();}
        if(was)Post(HideTrail);
    }
    void StartTrail(){idle.Stop();if(!paint.Enabled)paint.Start();PaintTrail();}
    void PaintTrail(){
        Point[] added;bool replace;string shape,targetApp;
        lock(trailLock){
            if(!trailActive){added=null;replace=false;shape=targetApp="";}
            else{
                if(trailGeneration==shownGeneration&&trailVersion==shownVersion&&!trailTrimmed)return;
                replace=trailGeneration!=shownGeneration||trailTrimmed;trailTrimmed=false;
                int from=replace?0:Math.Min(shownCount,trailPoints.Count);
                added=trailPoints.GetRange(from,trailPoints.Count-from).ToArray();
                shownCount=trailPoints.Count;shownGeneration=trailGeneration;shownVersion=trailVersion;shape=trailShape;targetApp=trailApp;
            }
        }
        if(added==null){HideTrail();return;}
        var cfg=Config;if(!cfg.Trail)return;
        var r=cfg.Find(targetApp,shape);
        if(overlay==null||overlay.IsDisposed)overlay=new Overlay();
        if(!overlay.Visible){overlay.Clear();overlay.Bounds=SystemInformation.VirtualScreen;}
        overlay.Append(added,replace,shape+"  "+(r==null?"미등록":r.Name));
        if(!overlay.Visible)overlay.Show();
    }
    void HideTrail(){
        lock(trailLock){if(trailActive)return;}
        paint.Stop();shownGeneration=-1;
        if(overlay!=null){overlay.Hide();overlay.Clear();}
        idle.Stop();idle.Start();
    }
    // 1.9.3: [업데이트 확인] from the tray menu or the settings window.
    public async void CheckUpdate(IWin32Window owner){
        if(updating)return;updating=true;
        try{
            UpdateInfo info;
            try{info=await Task.Run(()=>Updater.CheckLatest());}
            catch(Exception ex){MessageBox.Show(owner,ex.Message,"업데이트 확인",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            if(!Updater.IsNewer(info)){MessageBox.Show(owner,"현재 최신 버전을 사용 중입니다.\r\n현재 버전: "+AppInfo.Version+(info!=null?"\r\n배포된 최신 버전: "+info.Tag.TrimStart('v','V'):""),"업데이트 확인");return;}
            string version=info.Tag.TrimStart('v','V');
            if(!Updater.FolderWritable()){MessageBox.Show(owner,"새 버전 "+version+"이(가) 있지만 StrokeDesk가 있는 폴더에 쓸 수 없어 업데이트할 수 없습니다.\r\n쓰기 가능한 폴더로 옮기거나 아래 주소에서 직접 내려받으세요.\r\n"+info.PageUrl,"StrokeDesk 업데이트",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            string notes=System.Text.RegularExpressions.Regex.Replace(info.Notes,@"(?im)^\s*SHA256\s*[:=].*$","").Trim();
            if(notes.Length>700)notes=notes.Substring(0,700)+" …";
            if(MessageBox.Show(owner,"새 버전 "+version+"이(가) 있습니다. (현재 "+AppInfo.Version+")"+(notes.Length>0?"\r\n\r\n"+notes:"")+"\r\n\r\n지금 업데이트할까요? 받은 파일을 검사한 뒤 StrokeDesk가 다시 시작됩니다.\r\n제스처 설정(settings.xml)은 그대로 유지됩니다.","StrokeDesk 업데이트",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            tray.Text="StrokeDesk · 업데이트 내려받는 중";
            try{
                await Task.Run(()=>Updater.Download(info,Updater.DownloadPath,null,CancellationToken.None));
                paused=true;
                await Task.Run(()=>Updater.ApplyAndLaunch(Updater.DownloadPath));
                ExitThread();
            }
            catch(Exception ex){paused=pauseItem!=null&&pauseItem.Checked;MessageBox.Show(owner,"업데이트 실패: "+ex.Message+"\r\n현재 버전은 그대로 사용할 수 있습니다.","StrokeDesk 업데이트",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
        finally{updating=false;try{tray.Text="StrokeDesk · 마우스 제스처";}catch(Exception){}}
    }
    // Runs on the UI thread after the gesture ends.
    void Execute(bool click,Rule rule,IntPtr window,string targetApp,Point point){
        if(paused)return;
        if(click){if(!Native.Click())Feedback();return;}
        if(Native.GetForegroundWindow()!=window){Native.SetForegroundWindow(window);if(Native.GetForegroundWindow()!=window){Feedback("대상 창이 바뀌어 제스처를 실행하지 않았습니다.");return;}}
        Native.CloseMenu(window);
        if(Settings.Wheel(rule.Shortcut)&&Native.TargetAt(Cursor.Position)!=window)return;
        if(Settings.Edge(rule.Shortcut)){Edges.Run(window,point,rule.Shortcut=="ScrollTop");return;}
        if(!Native.Press(window,targetApp,rule.Shortcut))Feedback();
    }
    void Feedback(){Feedback("입력을 전달하지 못했습니다. 보조 키와 창 권한을 확인하세요.");}
    void Feedback(string text){tray.ShowBalloonTip(1500,"StrokeDesk",text,ToolTipIcon.Info);}
    protected override void ExitThreadCore(){
        if(openWait!=null)openWait.Unregister(null);
        if(hookThreadId!=0)Native.PostThreadMessage(hookThreadId,0x12,IntPtr.Zero,IntPtr.Zero);
        if(hookThread!=null)hookThread.Join(2000);
        paint.Dispose();idle.Dispose();if(overlay!=null)overlay.Dispose();dispatch.Dispose();tray.Visible=false;tray.Dispose();base.ExitThreadCore();
    }
}
static class Program {
    const string OpenEvent=@"Local\StrokeDesk.v1.Open";
    [STAThread]static int Main(string[] args){
        if(args.Length==2&&args[0]=="--check-settings")return Settings.Check(args[1]);
        int updatedFrom;
        if(!(args.Length==2&&args[0]=="--updated"&&int.TryParse(args[1],out updatedFrom)))updatedFrom=0;
        try{Native.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){Native.SetProcessDPIAware();}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool first;using(var mutex=new Mutex(updatedFrom==0,@"Local\StrokeDesk.v1",out first)){
            if(updatedFrom==0&&!first){
                // 1.9.7: an older copy elsewhere is offered for replacement; otherwise open the running copy's settings.
                var running=Startup.ReplaceOlder();
                if(running==Startup.Running.Declined)return 0;
                if(running==Startup.Running.OpenIt){try{Native.AllowSetForegroundWindow(-1);using(var open=EventWaitHandle.OpenExisting(OpenEvent))open.Set();}catch(Exception){}return 0;}
                try{first=mutex.WaitOne(10000);}catch(AbandonedMutexException){first=true;}
                if(!first){MessageBox.Show("이전 버전이 아직 종료되지 않았습니다. 잠시 뒤 다시 실행하세요.","StrokeDesk");return 1;}
            }
            using(var open=new EventWaitHandle(false,EventResetMode.AutoReset,OpenEvent)){
                Desktop desktop;
                try{desktop=new Desktop(open,updatedFrom!=0);}catch(Exception e){MessageBox.Show(e.Message,"StrokeDesk 시작 오류");return 1;}
                if(updatedFrom!=0){
                    // 1.9.3 update: the old process exits after this signal; then take over the single-instance mutex.
                    Updater.SignalReady(updatedFrom);
                    try{mutex.WaitOne(20000);}catch(AbandonedMutexException){}
                    int old=updatedFrom;ThreadPool.QueueUserWorkItem(_=>Updater.FinishAfterUpdate(old));
                }
                else{Updater.CleanupLeftovers();Startup.CheckAutostart();}
                try{Application.Run(desktop);}catch(Exception e){MessageBox.Show(e.Message,"StrokeDesk 오류");return 1;}
            }
        }
        return 0;
    }
}
