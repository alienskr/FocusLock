using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace FocusLock {
 sealed class Updates {
    const string Endpoint="https://api.github.com/repos/alienskr/FocusLock/releases/latest";
    const string Releases="https://github.com/alienskr/FocusLock/releases/";
    public const string LatestPage=Releases+"latest";
    public static readonly Version Current=new Version(typeof(Updates).Assembly.GetName().Version.ToString(3));
    public Version Version {get;private set;}
    public string Page {get;private set;}
    public string Download {get;private set;}
    public class Asset {
        public string name {get;set;}
        public string state {get;set;}
    }
    public class Release {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool prerelease {get;set;}
        public Asset[] assets {get;set;}
    }
    public static Updates Parse(string json){
        var release=new JavaScriptSerializer().Deserialize<Release>(json);
        Version version;
        if(release==null||release.draft||release.prerelease||String.IsNullOrEmpty(release.tag_name)||
            !System.Version.TryParse(release.tag_name.TrimStart('v'),out version)||
            version.Build<0||version.Revision>=0||release.tag_name!="v"+version)
            throw new InvalidDataException("Unexpected release tag");
        // Build both browser destinations locally. Never launch a URL supplied by the response.
        string asset="FocusLock-"+version+"-win-x64.zip";
        var result=new Updates{Version=version,Page=Releases+"tag/"+release.tag_name};
        if(release.assets!=null&&release.assets.Any(a=>a!=null&&a.name==asset&&a.state=="uploaded"))
            result.Download=Releases+"download/"+release.tag_name+"/"+asset;
        return result;
    }
    public static async Task<Updates> Fetch(CancellationToken cancel){
        using(var client=new HttpClient(new HttpClientHandler{
            AllowAutoRedirect=false,UseCookies=false,SslProtocols=System.Security.Authentication.SslProtocols.Tls12
        })){
            client.Timeout=TimeSpan.FromSeconds(12);
            client.MaxResponseContentBufferSize=1024*1024;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FocusLock/"+Current);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using(var response=await client.GetAsync(Endpoint,cancel).ConfigureAwait(false)){
                response.EnsureSuccessStatusCode();
                return Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            }
        }
    }
 }
 partial class Dashboard {
    CancellationTokenSource checking;
    internal Func<CancellationToken,Task<Updates>> fetchUpdate=Updates.Fetch;
    void CancelUpdateCheck(){
        var old=checking;
        checking=null;
        if(old!=null)old.Cancel();
    }
    async void CheckUpdates(){
        if(checking!=null||closed)return;
        var panel=Popup("UPDATE","正在检查更新…",235,488);
        Info(panel,"正在向 GitHub 查询最新正式版。当前版本为 v"+Updates.Current+"。",87);
        Footer(panel,"取消",Dismiss,false);
        using(var request=new CancellationTokenSource()){
            checking=request;
            Updates latest=null;
            try{
                latest=await fetchUpdate(request.Token);
            }catch(Exception ex){
                if(!(ex is HttpRequestException || ex is OperationCanceledException || ex is IOException ||
                     ex is ArgumentException || ex is InvalidOperationException || ex is System.Net.WebException))throw;
            }
            if(checking!=request||closed)return;
            checking=null;
            ShowUpdate(latest);
        }
    }
    void VisitRelease(string url){
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(System.ComponentModel.Win32Exception){Notice("无法打开浏览器","请在浏览器中打开 "+Updates.LatestPage);}
        catch(InvalidOperationException){Notice("无法打开浏览器","请在浏览器中打开 "+Updates.LatestPage);}
    }
    void ShowUpdate(Updates latest){
        bool newer=latest!=null&&latest.Version>Updates.Current;
        string title=latest==null?"未能检查更新":newer?"发现新版本 v"+latest.Version:"暂无可用更新";
        var panel=Popup("UPDATE",title,278,508);
        panel.T("当前版本    v"+Updates.Current+(latest==null?"":"        /        最新正式版    v"+latest.Version),26,82,458,14,p.Ink,true);
        string note=latest==null?"请检查网络连接，或稍后重试。也可以直接打开 GitHub 发布页。":
            !newer?"当前版本无需更新，可以继续使用。":
            latest.Download==null?"暂未找到 Windows 免安装包，请前往发布页查看详情。":
            "浏览器将下载免安装 ZIP。请在专注结束后从托盘退出旧版，解压并启动新版。已有方案和记录会保留。";
        Info(panel,note,121);
        panel.Btn("关闭",26,206,85,43,Dismiss);
        bool download=newer&&latest.Download!=null;
        bool two=download||latest==null;
        panel.Btn("查看发布页",two?181:335,206,147,43,delegate{VisitRelease(latest==null?Updates.LatestPage:latest.Page);},
            two?p.Chip:p.Ink,two?p.Ink:p.Panel);
        if(download)panel.Btn("下载新版 ZIP",335,206,147,43,delegate{VisitRelease(latest.Download);},p.Ink,p.Panel);
        if(latest==null)panel.Btn("重试",335,206,147,43,CheckUpdates,p.Ink,p.Panel);
    }
 }
}
