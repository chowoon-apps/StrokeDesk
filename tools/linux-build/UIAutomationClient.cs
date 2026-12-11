[assembly: System.Reflection.AssemblyVersion("4.0.0.0")]
namespace System.Windows.Automation{
 public sealed class AutomationElement{
  public static bool operator==(AutomationElement a,AutomationElement b){throw null;}
  public static bool operator!=(AutomationElement a,AutomationElement b){throw null;}
  public override bool Equals(object o){throw null;}
  public override int GetHashCode(){throw null;}
  public static AutomationElement FromHandle(System.IntPtr h){throw null;}
  public static AutomationElement FromPoint(System.Windows.Point p){throw null;}
  public bool TryGetCurrentPattern(AutomationPattern pattern,out object o){throw null;}
 }
 public class ScrollPattern{
  public static readonly AutomationPattern Pattern=null;
  public const double NoScroll=-1;
  public struct ScrollPatternInformation{public bool VerticallyScrollable{get{throw null;}}}
  public ScrollPatternInformation Current{get{throw null;}}
  public void SetScrollPercent(double h,double v){throw null;}
 }
 public sealed class TreeWalker{public static readonly TreeWalker RawViewWalker=null;public AutomationElement GetParent(AutomationElement e){throw null;}}
 public static class Automation{public static bool Compare(AutomationElement a,AutomationElement b){throw null;}}
}
