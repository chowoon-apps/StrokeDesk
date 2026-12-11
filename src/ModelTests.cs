using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Serialization;

class ModelTests {
    static int count;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);count++;}
    static void Reject(Action action,string name){try{action();}catch(Exception){Check(true,name);return;}throw new Exception(name);}
    static void Main(){
        var cfg=Settings.Defaults();cfg.Validate();
        foreach(var r in cfg.Rules){
            var pos=new Point(0,0);var stroke=new Stroke(pos);
            foreach(char c in r.Shape){for(int i=0;i<12;i++){pos.Offset(c=='←'?-4:c=='→'?4:0,c=='↑'?-4:c=='↓'?4:0);stroke.Move(pos,24);}}
            Check(cfg.Find("BrAvE.ExE",stroke.Shape)==r&&Settings.Parse(r.Shortcut).Length>0,r.Shortcut);
        }
        var s=new Stroke(Point.Empty);s.Move(new Point(10,-4),24);Check(s.Shape=="","jitter");
        s.Move(new Point(30,30),24);Check(s.Shape=="","diagonal ambiguity");
        cfg.Rules.Add(new Rule{App="*",Shape="L",Name="global",Shortcut="F8"});cfg.Validate();
        Check(cfg.Find("other.exe","←").Name=="global","global fallback");
        Check(cfg.Find("brave.exe","←").Shortcut=="Alt+Left","specific precedence");
        cfg.Rules[0].Enabled=false;Check(cfg.Find("brave.exe","←")==null,"disabled override");
        var ser=new XmlSerializer(typeof(Settings));using(var ms=new MemoryStream()){ser.Serialize(ms,cfg);ms.Position=0;var restored=(Settings)ser.Deserialize(ms);restored.Validate();Check(restored.Rules.Count==9&&!restored.Rules[0].Enabled,"xml round trip");}
        cfg.Rules.Add(cfg.Rules[0]);Reject(cfg.Validate,"duplicate binding");
        Reject(()=>Settings.Parse("Ctrl+Shift"),"modifier only");Reject(()=>Settings.Parse("Ctrl+Banana"),"invalid key");
        Console.WriteLine("Total "+count);
    }
}
