using System;
using System.Drawing;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
static class Edges{
    static int request;
    public static void Run(IntPtr window,Point point,bool top){
        int id=Interlocked.Increment(ref request);
        ThreadPool.QueueUserWorkItem(delegate{
            Func<bool> current=()=>id==Volatile.Read(ref request)&&Native.GetForegroundWindow()==window;
            if(!current()||Native.GetAncestor(Native.WindowFromPoint(point),2)!=window)return;
            try{
                var root=AutomationElement.FromHandle(window);
                var hit=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
                ScrollPattern candidate=null;
                for(int depth=0;hit!=null&&depth<100&&current();depth++){
                    object pattern;
                    if(candidate==null&&hit.TryGetCurrentPattern(ScrollPattern.Pattern,out pattern)){
                        var sc=(ScrollPattern)pattern;if(sc.Current.VerticallyScrollable)candidate=sc;
                    }
                    if(Automation.Compare(hit,root)){
                        if(candidate!=null&&current()){candidate.SetScrollPercent(ScrollPattern.NoScroll,top?0:100);return;}break;
                    }
                    hit=TreeWalker.RawViewWalker.GetParent(hit);
                }
            }catch(ElementNotAvailableException){}catch(ElementNotEnabledException){}catch(System.Runtime.InteropServices.COMException){}catch(InvalidOperationException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(NotSupportedException){}catch(TimeoutException){}catch(System.Security.SecurityException){}
            var mouse=Cursor.Position;if(current()&&Math.Abs(mouse.X-point.X)<=12&&Math.Abs(mouse.Y-point.Y)<=12&&Native.GetAncestor(Native.WindowFromPoint(mouse),2)==window)Native.WheelInput(top?32400:-32400,4);
        });
    }
}
