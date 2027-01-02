using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FocusLock {
 sealed class Updates {
    const string Endpoint="https://api.github.com/repos/alienskr/FocusLock/releases/latest";
    const string Releases="https://github.com/alienskr/FocusLock/releases/";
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
    internal Action<string> visitRelease=url=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    System.Windows.Forms.ToolStripItem updateMenu;
    Action refreshUpdate;
    Updates available;
    string updateText="检查更新";
    void UpdateStatus(string text){
        updateText=text;
        if(updateMenu!=null){
            updateMenu.Text=text;
            updateMenu.Enabled=checking==null;
        }
        if(refreshUpdate!=null)refreshUpdate();
    }
    void UpdateButton(Surface m){
        var face=new Surface(p,138,42,p.Ink){Clip=Surface.Cut(138,42,0,9)};
        var wash=face.Box(0,0,138,42,Palette.Signal);
        var scale=new ScaleTransform(0,1);wash.RenderTransform=scale;
        var title=face.T("",0,11,138,14,p.Panel,true,true);
        var progress=face.Box(0,39,48,3,Palette.Signal);
        var slide=new TranslateTransform();progress.RenderTransform=slide;
        var button=m.Hot(face,352,340,updateText,CheckUpdates);
        Action hover=delegate{
            bool hot=checking==null&&(button.IsMouseOver||button.IsKeyboardFocused);
            bool ready=available!=null;
            face.Background=checking!=null?Palette.Black:ready?Palette.Signal:p.Ink;
            wash.Fill=ready?p.Chip:Palette.Signal;
            title.Foreground=checking!=null?Palette.White:hot?(ready?p.Ink:Palette.Black):(ready?Palette.Black:p.Panel);
            Surface.Animate(scale,ScaleTransform.ScaleXProperty,scale.ScaleX,hot?1:0,160);
        };
        button.MouseEnter+=delegate{hover();};button.MouseLeave+=delegate{hover();};
        button.GotKeyboardFocus+=delegate{hover();};button.LostKeyboardFocus+=delegate{hover();};
        refreshUpdate=delegate{
            title.Text=updateText;
            title.FontSize=updateText.Length>10?12:14;
            AutomationProperties.SetName(button,updateText);
            button.IsEnabled=checking==null;
            progress.Visibility=checking==null?Visibility.Collapsed:Visibility.Visible;
            slide.BeginAnimation(TranslateTransform.XProperty,null);
            if(checking!=null&&SystemParameters.ClientAreaAnimation)
                slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-48,138,TimeSpan.FromMilliseconds(800)){
                    RepeatBehavior=RepeatBehavior.Forever});
            hover();
        };
        button.Unloaded+=delegate{slide.BeginAnimation(TranslateTransform.XProperty,null);};
        refreshUpdate();
    }
    void CancelUpdateCheck(){
        var old=checking;
        checking=null;
        if(old!=null)old.Cancel();
    }
    async void CheckUpdates(){
        if(checking!=null||closed)return;
        if(available!=null){
            try{
                visitRelease(available.Download??available.Page);
                UpdateStatus(available.Download==null?"已打开发布页":"已打开下载");
            }catch(System.ComponentModel.Win32Exception){UpdateStatus("打开失败，重试");}
            catch(InvalidOperationException){UpdateStatus("打开失败，重试");}
            return;
        }
        using(var request=new CancellationTokenSource()){
            checking=request;
            UpdateStatus("检查中…");
            Updates latest=null;
            try{
                latest=await fetchUpdate(request.Token);
            }catch(Exception ex){
                if(!(ex is HttpRequestException || ex is OperationCanceledException || ex is IOException ||
                     ex is InvalidDataException || ex is FormatException || ex is OverflowException ||
                     ex is ArgumentException || ex is InvalidOperationException || ex is System.Net.WebException))throw;
            }
            if(checking!=request||closed)return;
            checking=null;
            if(latest==null){UpdateStatus("检查失败，重试");return;}
            if(latest.Version<=Updates.Current){
                UpdateStatus(latest.Version==Updates.Current?"已是最新":"暂无更新");
                return;
            }
            available=latest;
            UpdateStatus("更新 v"+latest.Version);
        }
    }
 }
}
