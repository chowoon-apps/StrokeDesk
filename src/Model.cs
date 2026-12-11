using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Serialization;

public class Rule {
    public string App {get;set;}
    public string Shape {get;set;}
    public string Name {get;set;}
    public string Shortcut {get;set;}
    public bool Enabled {get;set;}
    public Rule(){Enabled=true;}
}
public class Settings {
    public int Version;
    public int Distance=24;
    public bool Trail=true;
    public List<Rule> Rules=new List<Rule>();
    public static readonly string Folder=Path.GetDirectoryName(typeof(Settings).Assembly.Location);
    public static readonly string FileName=Path.Combine(Folder,"settings.xml");
    public static Settings Defaults(){
        var s=new Settings();
        string[] shapes={"←","→","↑","↓→","↓←","↑↓","↑←","↑→"};
        string[] names={"뒤로 가기","앞으로 가기","새 탭","탭 닫기","닫은 탭 복구","새로고침","이전 탭","다음 탭"};
        string[] keys={"Alt+Left","Alt+Right","Ctrl+T","Ctrl+W","Ctrl+Shift+T","F5","Ctrl+Shift+Tab","Ctrl+Tab"};
        for(int i=0;i<keys.Length;i++)s.Rules.Add(new Rule{App="brave.exe",Shape=shapes[i],Name=names[i],Shortcut=keys[i]});
        s.Upgrade();return s;
    }
    public static bool Edge(string s){return s=="ScrollTop"||s=="ScrollBottom";}
    public static bool Wheel(string s){return s=="WheelUp"||s=="WheelDown";}
    public void Upgrade(){
        if(Version<13){
            var shapes=new[]{"→↑","→↓","←↑","←↓"};var names=new[]{"위로 스크롤","아래로 스크롤","맨 위로","맨 아래로"};var commands=new[]{"WheelUp","WheelDown","ScrollTop","ScrollBottom"};
            for(int i=0;i<4;i++)if(!Rules.Any(r=>(String.Equals(r.App,"brave.exe",StringComparison.OrdinalIgnoreCase)||r.App=="*")&&r.Shape==shapes[i]))Rules.Add(new Rule{App="brave.exe",Shape=shapes[i],Name=names[i],Shortcut=commands[i]});
        }
        if(Version<15)foreach(var r in Rules.Where(r=>String.Equals(r.App,"brave.exe",StringComparison.OrdinalIgnoreCase))){
            if(r.Name=="맨 위로"&&r.Shortcut=="Ctrl+Home")r.Shortcut="ScrollTop";
            if(r.Name=="맨 아래로"&&r.Shortcut=="Ctrl+End")r.Shortcut="ScrollBottom";
        }
        Version=Math.Max(Version,15);
    }
    // 1.9.2: set when a damaged settings.xml was kept aside and defaults were used instead.
    public static string Recovered;
    static Settings Read(string path){using(var f=File.OpenRead(path)){var s=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(f);if(s==null)throw new InvalidDataException();s.Validate();return s;}}
    public static Settings Load(){
        if(!File.Exists(FileName)) {var fresh=Defaults();fresh.Save();return fresh;}
        Settings loaded;
        try{loaded=Read(FileName);}
        catch(Exception e){
            if(e is IOException||e is UnauthorizedAccessException||e is System.Security.SecurityException)throw;
            string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss"),backup=Path.Combine(Folder,"settings.broken-"+stamp+".xml");
            for(int i=2;File.Exists(backup);i++)backup=Path.Combine(Folder,"settings.broken-"+stamp+"-"+i+".xml");
            File.Copy(FileName,backup);
            var fresh=Defaults();fresh.Save();Recovered=backup;return fresh;
        }
        loaded.Upgrade();return loaded;
    }
    // 1.9.2: used by the installer. 0 valid, 2 invalid content, 3 unreadable.
    public static int Check(string path){
        try{Read(path);return 0;}
        catch(IOException){return 3;}catch(UnauthorizedAccessException){return 3;}catch(System.Security.SecurityException){return 3;}
        catch(Exception){return 2;}
    }
    public void Save(){
        Validate();Directory.CreateDirectory(Folder);
        string tmp=FileName+".tmp";
        using(var f=File.Create(tmp))new XmlSerializer(typeof(Settings)).Serialize(f,this);
        if(File.Exists(FileName))File.Replace(tmp,FileName,null);else File.Move(tmp,FileName);
    }
    public void Validate(){
        if(Distance<8||Distance>96)throw new Exception("감도 범위는 8~96픽셀입니다.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var r in Rules){
            r.App=(r.App??"").Trim();r.Shape=(r.Shape??"").Trim().ToUpperInvariant().Replace("L","←").Replace("R","→").Replace("U","↑").Replace("D","↓");
            if(r.App!="*" && (!r.App.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||r.App.IndexOfAny(Path.GetInvalidFileNameChars())>=0))throw new Exception("프로그램에 brave.exe 같은 파일명 또는 *를 입력하세요.");
            if(r.Shape.Length<1||r.Shape.Length>12||r.Shape.Any(c=>"←→↑↓".IndexOf(c)<0)||Enumerable.Range(1,r.Shape.Length-1).Any(i=>r.Shape[i]==r.Shape[i-1]))throw new Exception("방향은 1~12개이며 같은 방향을 연속 입력할 수 없습니다.");
            if(String.IsNullOrWhiteSpace(r.Name))throw new Exception("명령 이름을 입력하세요.");
            r.Shortcut=(r.Shortcut??"").Trim();if(r.Shortcut.Length>0&&!Wheel(r.Shortcut)&&!Edge(r.Shortcut))Parse(r.Shortcut);
            if(!seen.Add(r.App+"|"+r.Shape))throw new Exception("프로그램과 제스처 조합이 중복됩니다.");
        }
    }
    public static Keys[] Parse(string value){
        var keys=new List<Keys>();
        foreach(var raw in (value??"").Split('+')){
            string t=raw.Trim();Keys k;
            if(t.Equals("Ctrl",StringComparison.OrdinalIgnoreCase))k=Keys.ControlKey;
            else if(t.Equals("Alt",StringComparison.OrdinalIgnoreCase))k=Keys.Menu;
            else if(t.Equals("Shift",StringComparison.OrdinalIgnoreCase))k=Keys.ShiftKey;
            else if(t.Equals("Win",StringComparison.OrdinalIgnoreCase))k=Keys.LWin;
            else if(!Enum.TryParse<Keys>(t,true,out k)||!Enum.IsDefined(typeof(Keys),k)||(int)k<8||(int)k>254)throw new Exception("단축키 예시  Ctrl+Shift+T, Alt+Left, F5");
            if(keys.Contains(k))throw new Exception("단축키에 같은 키가 두 번 있습니다.");
            keys.Add(k);
        }
        if(keys.Take(keys.Count-1).Any(k=>!Mod(k))||Mod(keys.Last()))throw new Exception("보조 키 다음에 일반 키 하나를 입력하세요.");
        return keys.ToArray();
    }
    public static bool Mod(Keys k){return k==Keys.ControlKey||k==Keys.Menu||k==Keys.ShiftKey||k==Keys.LWin||k==Keys.RWin;}
    public Rule Find(string app,string shape){
        var r=Rules.FirstOrDefault(x=>String.Equals(x.App,app,StringComparison.OrdinalIgnoreCase)&&x.Shape==shape)??Rules.FirstOrDefault(x=>x.App=="*"&&x.Shape==shape);
        return r!=null&&r.Enabled?r:null;
    }
}
class Stroke {
    Point anchor;
    public string Shape="";
    public Stroke(Point p){anchor=p;}
    public void Move(Point p,int distance){
        int x=p.X-anchor.X,y=p.Y-anchor.Y,ax=Math.Abs(x),ay=Math.Abs(y);
        if(Math.Max(ax,ay)<distance)return;
        if(Math.Max(ax,ay)<Math.Min(ax,ay)*1.17)return;
        string d=ax>ay?(x<0?"←":"→"):(y<0?"↑":"↓");
        if(!Shape.EndsWith(d)&&Shape.Length<13)Shape+=d;
        anchor=p;
    }
}
