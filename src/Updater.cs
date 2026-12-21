using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// 1.9.3: in-place update from GitHub releases (ported from ZipEasy Updater.cs, C# 5 syntax).
// - Checks only when the user asks. Sends nothing except the request itself.
// - The downloaded EXE must match the release size, SHA256, assembly name and version.
// - Replaces only StrokeDesk.exe in the folder it runs from. settings.xml is never touched.
// - The new EXE starts with --updated <old pid>; if it exits before signalling ready, the old EXE is restored.
static class AppInfo {
    public const string Version="1.10.0";
}
sealed class UpdateInfo {
    public Version Version;
    public string Tag,Notes,Url,Sha256,PageUrl;
    public long Size;
}
static class Updater {
    public const string Owner="chowoon-apps",Repo="StrokeDesk",Asset="StrokeDesk.exe";
    internal static string ApiBase="https://api.github.com";
    public static Version Current{get{return Normalize(new Version(AppInfo.Version));}}
    public static string ExePath{get{return Application.ExecutablePath;}}
    public static string OldPath{get{return ExePath+".old";}}
    public static string DownloadPath{get{return ExePath+".download";}}
    static string ReadyEventName(int oldPid){return @"Local\StrokeDesk.UpdateReady."+oldPid;}

    static HttpWebRequest Request(string url){
        try{ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;}catch(Exception){}
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="StrokeDesk-Updater/"+AppInfo.Version;req.Timeout=20000;req.ReadWriteTimeout=30000;req.AllowAutoRedirect=true;
        return req;
    }
    // Latest published release, or null when there is none.
    public static UpdateInfo CheckLatest(){
        var req=Request(ApiBase+"/repos/"+Owner+"/"+Repo+"/releases/latest");
        req.Accept="application/vnd.github+json";
        string json;
        try{
            using(var resp=(HttpWebResponse)req.GetResponse())
            using(var r=new StreamReader(resp.GetResponseStream(),Encoding.UTF8))json=r.ReadToEnd();
        }
        catch(WebException ex){
            var resp=ex.Response as HttpWebResponse;
            if(resp!=null&&resp.StatusCode==HttpStatusCode.NotFound)return null;
            if(resp!=null&&(int)resp.StatusCode==403)throw new IOException("GitHub 조회 횟수 제한에 걸렸습니다. 1시간쯤 뒤에 다시 시도하세요.");
            throw new IOException("업데이트 서버에 연결하지 못했습니다. 인터넷 연결을 확인하세요.\r\n"+ex.Message);
        }
        return Parse(json);
    }
    internal static UpdateInfo Parse(string json){
        var d=new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;
        if(d==null)throw new InvalidDataException("업데이트 정보를 읽을 수 없습니다.");
        string tag=d.ContainsKey("tag_name")?d["tag_name"] as string:null;
        Version v;
        if(tag==null||!System.Version.TryParse(tag.TrimStart('v','V'),out v))throw new InvalidDataException("업데이트 버전 형식이 올바르지 않습니다: "+tag);
        var info=new UpdateInfo{Version=Normalize(v),Tag=tag,Notes=d.ContainsKey("body")?(d["body"] as string??""):"",PageUrl=d.ContainsKey("html_url")?d["html_url"] as string:null};
        var assets=d.ContainsKey("assets")?d["assets"] as IEnumerable:null;
        if(assets!=null){
            foreach(var o in assets){
                var a=o as Dictionary<string,object>;
                if(a==null||!a.ContainsKey("name")||!String.Equals(a["name"] as string,Asset,StringComparison.OrdinalIgnoreCase))continue;
                info.Url=a["browser_download_url"] as string;info.Size=Convert.ToInt64(a["size"]);
                var digest=a.ContainsKey("digest")?a["digest"] as string:null;
                if(digest!=null&&digest.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase))info.Sha256=digest.Substring(7);
            }
        }
        // The "SHA256: ..." line in the release notes must agree with the asset digest when both exist.
        var m=Regex.Match(info.Notes,@"SHA256\s*[:=]\s*([0-9a-fA-F]{64})");
        if(m.Success){
            if(info.Sha256!=null&&!String.Equals(info.Sha256,m.Groups[1].Value,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("릴리스의 SHA256 값이 서로 다릅니다. 업데이트를 중단합니다.");
            info.Sha256=m.Groups[1].Value;
        }
        if(info.Url==null)throw new InvalidDataException("릴리스에 "+Asset+" 파일이 없습니다.");
        if(!info.Url.StartsWith("https://",StringComparison.OrdinalIgnoreCase)&&ApiBase.StartsWith("https://"))throw new InvalidDataException("안전하지 않은 다운로드 주소입니다.");
        if(info.Sha256==null)throw new InvalidDataException("릴리스에 검증용 SHA256 값이 없어 업데이트하지 않습니다.");
        return info;
    }
    static Version Normalize(Version v){return new Version(v.Major,v.Minor,Math.Max(0,v.Build));}
    public static bool IsNewer(UpdateInfo info){return info!=null&&info.Version>Current;}
    // True when StrokeDesk can replace its own EXE in this folder.
    public static bool FolderWritable(){
        string probe=Path.Combine(Path.GetDirectoryName(ExePath),".update-probe-"+Process.GetCurrentProcess().Id);
        try{File.WriteAllText(probe,"");File.Delete(probe);return true;}catch(Exception){return false;}
    }
    // Downloads and checks size, SHA256, assembly name and version. Deletes the file on any failure.
    public static void Download(UpdateInfo info,string target,Action<int> progress,CancellationToken cancel){
        try{
            if(File.Exists(target))File.Delete(target);
            var req=Request(info.Url);
            using(cancel.Register(()=>{try{req.Abort();}catch(Exception){}}))
            using(var resp=(HttpWebResponse)req.GetResponse())
            using(var input=resp.GetResponseStream())
            using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write))
            using(var sha=SHA256.Create()){
                long total=info.Size>0?info.Size:resp.ContentLength,done=0;
                var buffer=new byte[81920];int read,last=-1;
                while((read=input.Read(buffer,0,buffer.Length))>0){
                    cancel.ThrowIfCancellationRequested();
                    output.Write(buffer,0,read);sha.TransformBlock(buffer,0,read,null,0);done+=read;
                    if(done>50L*1024*1024)throw new InvalidDataException("받은 파일이 비정상적으로 큽니다.");
                    if(total>0&&progress!=null){int p=(int)Math.Min(100,done*100/total);if(p!=last){last=p;progress(p);}}
                }
                sha.TransformFinalBlock(new byte[0],0,0);
                string hash=BitConverter.ToString(sha.Hash).Replace("-","");
                if(info.Size>0&&done!=info.Size)throw new InvalidDataException("받은 파일 크기가 다릅니다.");
                if(!String.Equals(hash,info.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("받은 파일의 SHA256이 릴리스 정보와 다릅니다. 업데이트를 중단합니다.");
            }
            var name=AssemblyName.GetAssemblyName(target);
            if(name.Name!="StrokeDesk")throw new InvalidDataException("받은 파일이 StrokeDesk 프로그램이 아닙니다.");
            if(Normalize(name.Version)!=info.Version)throw new InvalidDataException("받은 프로그램의 버전("+name.Version+")이 릴리스("+info.Tag+")와 다릅니다.");
        }
        catch(WebException){
            TryDelete(target);
            if(cancel.IsCancellationRequested)throw new OperationCanceledException();
            throw;
        }
        catch(Exception){TryDelete(target);throw;}
    }
    // Renames the running EXE to .old, puts the new EXE in place and starts it.
    // Returns when the new version signalled ready (the caller then exits). Restores the old EXE and throws on failure.
    public static void ApplyAndLaunch(string downloaded){
        string exe=ExePath,old=OldPath;int pid=Process.GetCurrentProcess().Id;
        if(File.Exists(old))File.Delete(old);
        File.Move(exe,old);
        try{File.Move(downloaded,exe);}catch(Exception){File.Move(old,exe);throw;}
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,ReadyEventName(pid))){
            Process p;
            try{p=Process.Start(new ProcessStartInfo(exe,"--updated "+pid){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});}
            catch(Exception ex){Rollback(exe,old);throw new IOException("새 버전을 실행하지 못해 이전 버전으로 되돌렸습니다: "+ex.Message);}
            var watch=Stopwatch.StartNew();
            while(watch.Elapsed.TotalSeconds<30){
                if(ready.WaitOne(250))return;
                if(p.HasExited){Rollback(exe,old);throw new IOException("새 버전이 시작 중 종료되어 이전 버전으로 되돌렸습니다. (종료 코드 "+p.ExitCode+")");}
            }
            try{p.Kill();p.WaitForExit(5000);}catch(Exception){}
            Rollback(exe,old);
            throw new IOException("새 버전이 30초 안에 시작되지 않아 이전 버전으로 되돌렸습니다.");
        }
    }
    static void Rollback(string exe,string old){
        for(int i=0;i<20;i++){try{if(File.Exists(exe))File.Delete(exe);File.Move(old,exe);return;}catch(Exception){Thread.Sleep(250);}}
    }
    // New version: tells the old process that it started.
    public static void SignalReady(int oldPid){
        try{EventWaitHandle h;if(EventWaitHandle.TryOpenExisting(ReadyEventName(oldPid),out h))using(h)h.Set();}catch(Exception){}
    }
    // New version: waits for the old process, removes .old and refreshes the installed version number.
    public static void FinishAfterUpdate(int oldPid){
        try{using(var p=Process.GetProcessById(oldPid))p.WaitForExit(20000);}catch(Exception){}
        for(int i=0;i<20&&File.Exists(OldPath);i++){try{File.Delete(OldPath);}catch(Exception){Thread.Sleep(500);}}
        try{
            using(var k=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\StrokeDesk",true)){
                if(k!=null&&String.Equals((k.GetValue("InstallLocation") as string??"").TrimEnd('\\'),Path.GetDirectoryName(ExePath).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))k.SetValue("DisplayVersion",AppInfo.Version);
            }
        }catch(Exception){}
    }
    public static void CleanupLeftovers(){TryDelete(OldPath);TryDelete(DownloadPath);}
    static void TryDelete(string path){try{if(File.Exists(path))File.Delete(path);}catch(Exception){}}
}
