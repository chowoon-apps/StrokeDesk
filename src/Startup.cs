using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

// 1.9.7: one StrokeDesk at a time, and autostart that points to the copy the user actually runs.
static class Startup {
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ApprovedPath=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    const string Name="StrokeDesk";
    const string OwnPath=@"Software\StrokeDesk";
    static string Exe{get{return Application.ExecutablePath;}}
    static string Quoted{get{return "\""+Exe+"\"";}}

    static string RunValue(){
        try{using(var k=Registry.CurrentUser.OpenSubKey(RunPath))return k==null?null:k.GetValue(Name) as string;}catch(Exception){return null;}
    }
    // File path of a Run value: quotes and arguments removed.
    internal static string PathOf(string value){
        if(String.IsNullOrWhiteSpace(value))return null;
        value=value.Trim();
        if(value.StartsWith("\"")){int end=value.IndexOf('"',1);return end>1?value.Substring(1,end-1):value.Trim('"');}
        int exe=value.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
        return exe>0?value.Substring(0,exe+4):value;
    }
    static bool SamePath(string a,string b){
        if(a==null||b==null)return false;
        try{return String.Equals(Path.GetFullPath(a).TrimEnd('\\'),Path.GetFullPath(b).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}
        catch(Exception){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    }
    // Windows Settings > Apps > Startup stores its on/off switch here; an odd first byte means "off".
    static bool SwitchedOffInWindows(){
        try{using(var k=Registry.CurrentUser.OpenSubKey(ApprovedPath)){var b=k==null?null:k.GetValue(Name) as byte[];return b!=null&&b.Length>0&&(b[0]&1)==1;}}catch(Exception){return false;}
    }
    // The checkbox state: registered for this file and not switched off in Windows Settings.
    public static bool Enabled(){return SamePath(PathOf(RunValue()),Exe)&&!SwitchedOffInWindows();}
    public static void Enable(){
        using(var k=Registry.CurrentUser.CreateSubKey(RunPath))k.SetValue(Name,Quoted);
        try{using(var k=Registry.CurrentUser.OpenSubKey(ApprovedPath,true))if(k!=null)k.DeleteValue(Name,false);}catch(Exception){}
    }
    public static void Disable(){
        using(var k=Registry.CurrentUser.CreateSubKey(RunPath))k.DeleteValue(Name,false);
    }

    // Autostart registered for another StrokeDesk file: offer once to point it to this file.
    public static void CheckAutostart(){
        string other=PathOf(RunValue());
        if(other==null||SamePath(other,Exe))return;
        try{using(var k=Registry.CurrentUser.OpenSubKey(OwnPath))if(k!=null&&SamePath(k.GetValue("KeepAutostart") as string,other))return;}catch(Exception){}
        bool exists=File.Exists(other);
        var answer=MessageBox.Show(
            "Windows 로그인 시 실행이 다른 위치의 StrokeDesk를 가리키고 있습니다.\r\n\r\n등록된 파일: "+other+(exists?"":"  (지금은 없는 파일)")+
            "\r\n지금 실행한 파일: "+Exe+"\r\n\r\n로그인 시 지금 실행한 파일이 시작되도록 바꿀까요?\r\n(아니요를 누르면 다시 묻지 않습니다.)",
            "StrokeDesk 시작 설정",MessageBoxButtons.YesNo,MessageBoxIcon.Question);
        try{
            if(answer==DialogResult.Yes)Enable();
            else using(var k=Registry.CurrentUser.CreateSubKey(OwnPath))k.SetValue("KeepAutostart",other);
        }
        catch(Exception ex){MessageBox.Show(ex.Message,"StrokeDesk 시작 설정");}
    }

    public enum Running{OpenIt,Replaced,Declined}
    // Another StrokeDesk holds the single-instance lock. An older copy in another folder is offered for replacement.
    public static Running ReplaceOlder(){
        int self=Process.GetCurrentProcess().Id;
        var current=new Version(AppInfo.Version);
        foreach(var p in Process.GetProcessesByName("StrokeDesk")){
            using(p){
                if(p.Id==self)continue;
                string path=Native.ProcessPath(p.Id);
                if(path==null||SamePath(path,Exe))continue;
                Version v;
                try{var info=FileVersionInfo.GetVersionInfo(path);v=new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart);}catch(Exception){v=new Version(0,0,0);}
                if(v>=current)continue;
                string label=v.Major==0&&v.Minor==0?"이전 버전":"이전 버전 "+v;
                var answer=MessageBox.Show(
                    label+"의 StrokeDesk가 실행 중입니다.\r\n\r\n실행 중: "+path+"\r\n지금 실행한 파일: "+Exe+" (버전 "+AppInfo.Version+")\r\n\r\n이전 버전을 종료하고 이 버전으로 실행할까요?",
                    "StrokeDesk",MessageBoxButtons.YesNo,MessageBoxIcon.Question);
                if(answer!=DialogResult.Yes)return Running.Declined;
                try{p.Kill();if(!p.WaitForExit(5000))throw new TimeoutException();}
                catch(Exception){MessageBox.Show("이전 버전을 종료하지 못했습니다. 작업 표시줄 트레이 아이콘에서 직접 종료한 뒤 다시 실행하세요.","StrokeDesk",MessageBoxButtons.OK,MessageBoxIcon.Warning);return Running.Declined;}
                return Running.Replaced;
            }
        }
        return Running.OpenIt;
    }
}
