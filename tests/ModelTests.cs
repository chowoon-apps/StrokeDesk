using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Serialization;

// Model and input-mapping regression tests. Build with all src\*.cs and /main:ModelTests,
// then run the EXE from a temporary folder (it writes settings.xml next to itself).
class ModelTests {
    static int count;
    static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);count++;}
    static void Reject(Action action,string name){try{action();}catch(Exception){Check(true,name);return;}throw new Exception("FAIL "+name);}
    static string Draw(string shape){
        var pos=new Point(0,0);var stroke=new Stroke(pos);
        foreach(char c in shape){for(int i=0;i<12;i++){pos.Offset(c=='←'?-4:c=='→'?4:0,c=='↑'?-4:c=='↓'?4:0);stroke.Move(pos,24);}}
        return stroke.Shape;
    }
    static int Main(){
        try{Run();Console.WriteLine("Total "+count);return 0;}
        catch(Exception e){Console.WriteLine(e.Message);return 1;}
    }
    static void Run(){
        // Defaults: 12 rules, every one reachable by drawing, every command valid.
        var cfg=Settings.Defaults();cfg.Validate();
        Check(cfg.Rules.Count==12&&cfg.Version==15,"12 default rules, schema 15");
        foreach(var r in cfg.Rules){
            bool valid=Settings.Wheel(r.Shortcut)||Settings.Edge(r.Shortcut)||Settings.Parse(r.Shortcut).Length>0;
            Check(cfg.Find("BrAvE.ExE",Draw(r.Shape))==r&&valid,"default "+r.Shape+" "+r.Shortcut);
        }
        var s=new Stroke(Point.Empty);s.Move(new Point(10,-4),24);Check(s.Shape=="","jitter");
        s.Move(new Point(30,30),24);Check(s.Shape=="","diagonal ambiguity");
        cfg.Rules.Add(new Rule{App="*",Shape="L",Name="global",Shortcut="F8"});cfg.Validate();
        Check(cfg.Rules.Last().Shape=="←","LRUD letters normalized to arrows");
        Check(cfg.Find("other.exe","←").Name=="global","global fallback");
        Check(cfg.Find("brave.exe","←").Shortcut=="Alt+Left","specific precedence");
        cfg.Rules[0].Enabled=false;Check(cfg.Find("brave.exe","←")==null,"disabled override");
        var ser=new XmlSerializer(typeof(Settings));using(var ms=new MemoryStream()){ser.Serialize(ms,cfg);ms.Position=0;var restored=(Settings)ser.Deserialize(ms);restored.Validate();Check(restored.Rules.Count==13&&!restored.Rules[0].Enabled,"xml round trip");}
        cfg.Rules.Add(cfg.Rules[0]);Reject(cfg.Validate,"duplicate binding");
        Reject(()=>Settings.Parse("Ctrl+Shift"),"modifier only");Reject(()=>Settings.Parse("Ctrl+Banana"),"invalid key");

        // Upgrade from an old 8-rule file adds the 4 scroll rules once.
        var old=Settings.Defaults();old.Rules.RemoveRange(8,4);old.Version=0;old.Upgrade();
        Check(old.Rules.Count==12&&old.Version==15,"upgrade adds scroll rules");
        old.Version=0;old.Upgrade();Check(old.Rules.Count==12,"upgrade is idempotent");

        // 1.9.1 input mapping (restored source).
        Check(Native.NavigationCommand("Brave.exe","alt+left")==1&&Native.NavigationCommand("brave.exe","Alt+Right")==2,"brave back/forward use app command");
        Check(Native.NavigationCommand("chrome.exe","Alt+Left")==0&&Native.NavigationCommand("brave.exe","Ctrl+T")==0,"other apps and keys use key input");
        var keys=Native.ChordKeys("Ctrl+Shift+T");
        Check(keys.SequenceEqual(new[]{Keys.LControlKey,Keys.LShiftKey,Keys.T}),"left-side modifiers");
        Check(Native.ChordKeys("Alt+Left")[0]==Keys.LMenu,"left alt, never right alt (Hangul key)");
        Check(Native.PendingReleases(keys,0).Length==0,"nothing sent, nothing to release");
        Check(Native.PendingReleases(keys,2).SequenceEqual(new[]{Keys.LShiftKey,Keys.LControlKey}),"partial press releases pressed keys");
        Check(Native.PendingReleases(keys,4).SequenceEqual(new[]{Keys.LShiftKey,Keys.LControlKey}),"partial release finishes the rest");
        Check(Native.PendingReleases(keys,5).SequenceEqual(new[]{Keys.LControlKey}),"last modifier released");
        Check((Native.KeyInput(Keys.Left,false).u.key.flags&1)==1&&(Native.KeyInput(Keys.T,true).u.key.flags)==2,"extended and key-up flags");

        // 1.9.2 settings check (installer) and damaged file recovery.
        string dir=Settings.Folder,good=Path.Combine(dir,"check-good.xml"),bad=Path.Combine(dir,"check-bad.xml"),wrong=Path.Combine(dir,"check-wrong.xml"),rule=Path.Combine(dir,"check-rule.xml");
        using(var f=File.Create(good))ser.Serialize(f,Settings.Defaults());
        File.WriteAllText(bad,"<Settings><Rules><Rule>");
        File.WriteAllText(wrong,"<?xml version=\"1.0\"?><Other/>");
        File.WriteAllText(rule,File.ReadAllText(good).Replace("<Shape>←</Shape>","<Shape>←←</Shape>"));
        Check(Settings.Check(good)==0,"check: valid file");
        Check(Settings.Check(bad)==2,"check: broken XML");
        Check(Settings.Check(wrong)==2,"check: not a settings file");
        Check(Settings.Check(rule)==2,"check: invalid rule");
        Check(Settings.Check(Path.Combine(dir,"missing.xml"))==3,"check: missing file");
        // Korean text in a BOM-less UTF-8 file must survive (installer and portable copies).
        var noBom=File.ReadAllBytes(good);if(noBom.Length>3&&noBom[0]==0xEF)noBom=noBom.Skip(3).ToArray();File.WriteAllBytes(good,noBom);
        Check(Settings.Check(good)==0,"check: UTF-8 without BOM");

        foreach(var f in Directory.GetFiles(dir,"settings*.xml"))File.Delete(f);
        File.WriteAllText(Settings.FileName,"<Settings><Rules><Rule><App>brave.exe");
        var recovered=Settings.Load();
        Check(recovered.Rules.Count==12&&Settings.Recovered!=null&&File.Exists(Settings.Recovered),"damaged settings: defaults and backup");
        Check(File.ReadAllText(Settings.Recovered)=="<Settings><Rules><Rule><App>brave.exe","damaged settings: backup is unchanged");
        Check(Settings.Check(Settings.FileName)==0,"damaged settings: new file is valid");
        Settings.Recovered=null;var again=Settings.Load();Check(again.Rules.Count==12&&Settings.Recovered==null,"valid settings load without recovery");
        foreach(var f in Directory.GetFiles(dir,"check-*.xml").Concat(Directory.GetFiles(dir,"settings.broken-*.xml")))File.Delete(f);

        // 1.9.3 updater: release parsing rules shared with ZipEasy.
        string hash=new string('a',64),other=new string('b',64);
        Func<string,string,string,string> release=(tag,asset,body)=>"{\"tag_name\":\""+tag+"\",\"html_url\":\"https://github.com/chowoon-apps/StrokeDesk/releases/tag/"+tag+"\",\"body\":\""+body+"\",\"assets\":[{\"name\":\""+asset+"\",\"size\":75000,\"browser_download_url\":\"https://github.com/x/"+asset+"\",\"digest\":\"sha256:"+hash+"\"}]}";
        var info=Updater.Parse(release("v1.9.4","StrokeDesk.exe","변경 사항\\n\\nSHA256: "+hash));
        Check(info.Version==new Version(1,9,4)&&info.Sha256==hash&&info.Size==75000,"update: release parsed");
        Check(Updater.IsNewer(Updater.Parse(release("v99.0.0","StrokeDesk.exe","")))&&!Updater.IsNewer(Updater.Parse(release("v"+AppInfo.Version,"StrokeDesk.exe","")))&&!Updater.IsNewer(null),"update: newer only");
        Check(!Updater.IsNewer(Updater.Parse(release("v1.9.2","StrokeDesk.exe",""))),"update: older release ignored");
        Reject(()=>Updater.Parse(release("v1.9.4","StrokeDesk-Setup.exe","")),"update: missing StrokeDesk.exe asset");
        Reject(()=>Updater.Parse(release("v1.9.4","StrokeDesk.exe","SHA256: "+other)),"update: conflicting SHA256");
        Reject(()=>Updater.Parse(release("latest","StrokeDesk.exe","")),"update: bad tag");
        Reject(()=>Updater.Parse(release("v1.9.4","StrokeDesk.exe","").Replace("https://github.com/x/","http://github.com/x/")),"update: http download refused");
        Check(Updater.Parse(release("v1.9.4","strokedesk.EXE","")).Url!=null,"update: asset name ignores case");

        // 1.9.7 autostart value parsing.
        Check(Startup.PathOf("\"C:\\Tools 2\\StrokeDesk.exe\" --tray")=="C:\\Tools 2\\StrokeDesk.exe","autostart: quoted path with argument");
        Check(Startup.PathOf("C:\\Tools\\StrokeDesk.exe /x")=="C:\\Tools\\StrokeDesk.exe","autostart: unquoted path");
        Check(Startup.PathOf("")==null&&Startup.PathOf(null)==null,"autostart: empty value");
    }
}
