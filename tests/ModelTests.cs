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
        Check(cfg.Rules.Count==12&&cfg.Version==16&&cfg.Rules.All(r=>r.App==Settings.Browsers)&&cfg.Allowed.Count==0,"12 default rules for every browser, schema 16, empty allow list");
        Check(!cfg.Upgraded&&!cfg.AllowNotice,"fresh defaults are not an upgrade");
        foreach(var r in cfg.Rules){
            bool valid=Settings.Wheel(r.Shortcut)||Settings.Edge(r.Shortcut)||Settings.Parse(r.Shortcut).Length>0;
            Check(cfg.Find("BrAvE.ExE",Draw(r.Shape))==r&&valid,"default "+r.Shape+" "+r.Shortcut);
        }
        var s=new Stroke(Point.Empty);s.Move(new Point(10,-4),24);Check(s.Shape=="","jitter");
        s.Move(new Point(30,30),24);Check(s.Shape=="","diagonal ambiguity");
        // 1.10: browser group and allow list.
        foreach(var b in new[]{"brave.exe","chrome.exe","MSEDGE.EXE","whale.exe","firefox.exe","opera.exe","vivaldi.exe"})
            Check(cfg.Find(b,"←")!=null&&cfg.Find(b,"←").Shortcut=="Alt+Left"&&cfg.Covers(b),"browser group: "+b);
        Check(cfg.Find("notepad.exe","←")==null&&!cfg.Covers("notepad.exe")&&!cfg.Covers(""),"browser group: other programs untouched");
        cfg.Rules.Add(new Rule{App="*",Shape="L",Name="global",Shortcut="F8"});cfg.Validate();
        Check(cfg.Rules.Last().Shape=="←","LRUD letters normalized to arrows");
        Check(cfg.Find("other.exe","←")==null&&!cfg.Covers("other.exe"),"allowed-program rule: nothing while the allow list is empty");
        cfg.Allowed.Add("Other.exe");cfg.Validate();
        Check(cfg.Find("other.exe","←").Name=="global"&&cfg.Covers("OTHER.EXE"),"allowed-program rule: works for a listed program");
        Check(cfg.Find("chrome.exe","←").Shortcut=="Alt+Left","browser group before allowed programs");
        cfg.Allowed.Add("chrome.exe");Check(cfg.Find("chrome.exe","←").Shortcut=="Alt+Left","browser group still first when a browser is also allowed");cfg.Allowed.Remove("chrome.exe");
        cfg.Rules.Add(new Rule{App="brave.exe",Shape="←",Name="brave only",Shortcut="F9"});cfg.Validate();
        Check(cfg.Find("brave.exe","←").Name=="brave only"&&cfg.Find("chrome.exe","←").Name=="뒤로 가기","single program before browser group");
        cfg.Rules.RemoveAt(cfg.Rules.Count-1);
        cfg.Rules[0].Enabled=false;Check(cfg.Find("brave.exe","←")==null,"disabled override");
        Check(cfg.Covers("brave.exe"),"other enabled browser gestures keep the browser covered");
        var only=new Settings{Rules={new Rule{App="*",Shape="→",Name="x",Shortcut="F8",Enabled=false}},Allowed={"a.exe"}};
        Check(!only.Covers("a.exe"),"disabled gestures do not cover a program");
        var ser=new XmlSerializer(typeof(Settings));using(var ms=new MemoryStream()){ser.Serialize(ms,cfg);ms.Position=0;var restored=(Settings)ser.Deserialize(ms);restored.Validate();Check(restored.Rules.Count==13&&!restored.Rules[0].Enabled&&restored.Allowed.SequenceEqual(new[]{"Other.exe"})&&restored.Rules[0].App==Settings.Browsers,"xml round trip");}
        var list=new Settings{Allowed={" notepad.exe ","NOTEPAD.EXE","","code.exe"}};list.Validate();
        Check(list.Allowed.SequenceEqual(new[]{"notepad.exe","code.exe"}),"allow list trimmed and de-duplicated");
        Reject(new Settings{Allowed={"notepad"}}.Validate,"allow list needs an exe name");
        Reject(new Settings{Allowed={"a/b.exe"}}.Validate,"allow list refuses a path");
        Reject(new Settings{Rules={new Rule{App="@other",Shape="→",Name="x"}}}.Validate,"unknown group refused");
        Check(Settings.Display(Settings.Browsers)=="모든 브라우저"&&Settings.Display("*")=="허용한 프로그램"&&Settings.Display("a.exe")=="a.exe","program names shown in Korean");
        Check(Settings.FromDisplay("모든 브라우저")==Settings.Browsers&&Settings.FromDisplay(" 허용한 프로그램 ")=="*"&&Settings.FromDisplay("모든 프로그램")=="*"&&Settings.FromDisplay("a.exe")=="a.exe","program names read back");
        cfg.Rules.Add(cfg.Rules[0]);Reject(cfg.Validate,"duplicate binding");
        Reject(()=>Settings.Parse("Ctrl+Shift"),"modifier only");Reject(()=>Settings.Parse("Ctrl+Banana"),"invalid key");

        // Upgrade from an old 8-rule file adds the 4 scroll rules once.
        var old=Settings.Defaults();old.Rules.RemoveRange(8,4);foreach(var r in old.Rules)r.App="brave.exe";old.Version=0;old.Upgrade();
        Check(old.Rules.Count==12&&old.Version==16&&old.Rules.All(r=>r.App==Settings.Browsers),"upgrade adds scroll rules");
        old.Version=0;old.Upgrade();Check(old.Rules.Count==12,"upgrade is idempotent");

        // 1.10: a 1.9.7 file. Unchanged default Brave rules become browser rules; changed and added Brave rules stay Brave-only;
        // "모든 프로그램" rules become "허용한 프로그램" with an empty allow list and a one-time notice.
        var v197=Settings.Defaults();foreach(var r in v197.Rules)r.App="brave.exe";v197.Version=15;
        v197.Rules[3].Shortcut="Ctrl+F4";v197.Rules[5].Enabled=false;
        v197.Rules.Add(new Rule{App="brave.exe",Shape="↓↑",Name="내 제스처",Shortcut="Ctrl+D"});
        v197.Rules.Add(new Rule{App="*",Shape="↓→",Name="창 닫기",Shortcut="Alt+F4"});
        v197.Rules.Add(new Rule{App="potplayermini64.exe",Shape="→",Name="다음",Shortcut="PageDown"});
        v197.Upgrade();
        Check(v197.Version==16&&v197.Upgraded&&v197.AllowNotice,"1.9.7 file: upgraded with notice");
        Check(v197.Rules.Count(r=>r.App==Settings.Browsers)==11,"1.9.7 file: 11 unchanged defaults now for every browser");
        Check(v197.Rules[3].App=="brave.exe"&&v197.Rules[3].Shortcut=="Ctrl+F4","1.9.7 file: changed default stays Brave-only");
        Check(v197.Rules[5].App==Settings.Browsers&&!v197.Rules[5].Enabled,"1.9.7 file: switched-off default stays switched off");
        Check(v197.Rules[12].App=="brave.exe"&&v197.Rules[13].App=="*"&&v197.Rules[14].App=="potplayermini64.exe","1.9.7 file: own rules kept");
        Check(v197.Find("brave.exe","↓→").Shortcut=="Ctrl+F4"&&v197.Find("chrome.exe","↓→")==null&&v197.Find("notepad.exe","↓→")==null,"1.9.7 file: priorities after upgrade");
        Check(v197.Find("potplayermini64.exe","→").Name=="다음"&&v197.Covers("potplayermini64.exe"),"1.9.7 file: single-program rules unchanged");
        v197.Validate();int n=v197.Rules.Count;v197.Upgrade();Check(v197.Rules.Count==n&&v197.Version==16,"1.9.7 file: upgrade runs once");
        var plain=Settings.Defaults();foreach(var r in plain.Rules)r.App="brave.exe";plain.Version=15;plain.Upgrade();
        Check(plain.Upgraded&&!plain.AllowNotice,"1.9.7 file without 모든 프로그램 rules: no allow-list notice");

        // 1.9.1 input mapping (restored source).
        Check(Native.NavigationCommand("Brave.exe","alt+left")==1&&Native.NavigationCommand("brave.exe","Alt+Right")==2,"brave back/forward use app command");
        Check(Native.NavigationCommand("chrome.exe","Alt+Left")==1&&Native.NavigationCommand("msedge.exe","Alt+Right")==2&&Native.NavigationCommand("firefox.exe","Alt+Left")==1&&Native.NavigationCommand("whale.exe","Alt+Left")==1,"every browser: back/forward use app command");
        Check(Native.NavigationCommand("notepad.exe","Alt+Left")==0&&Native.NavigationCommand("brave.exe","Ctrl+T")==0,"other apps and keys use key input");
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
        // 1.10: loading a 1.9.7 file converts it in memory only; the program saves it after a successful start,
        // so the file stays readable for 1.9.7 if an update has to be rolled back.
        var file197=Settings.Defaults();foreach(var r in file197.Rules)r.App="brave.exe";file197.Version=15;
        using(var f=File.Create(Settings.FileName))ser.Serialize(f,file197);
        string before=File.ReadAllText(Settings.FileName);var loaded=Settings.Load();
        Check(loaded.Upgraded&&loaded.Rules.All(r=>r.App==Settings.Browsers)&&File.ReadAllText(Settings.FileName)==before,"1.9.7 file: load converts in memory, file untouched");
        loaded.Save();var reloaded=Settings.Load();
        Check(!reloaded.Upgraded&&reloaded.Version==16&&reloaded.Rules.All(r=>r.App==Settings.Browsers),"1.9.7 file: saved once, loads as 1.10 without another notice");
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
