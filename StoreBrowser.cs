using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using System.Text.Json;

namespace Relay;

internal static class StoreSites {
    internal static readonly Dictionary<string,string[]> Hosts=new(){
        ["steam"]=["store.steampowered.com","checkout.steampowered.com","login.steampowered.com","steamcommunity.com"],
        ["gog"]=["www.gog.com","gog.com","auth.gog.com","payment.gog.com"],
        ["epic"]=["store.epicgames.com","www.epicgames.com","epicgames.com","accounts.epicgames.com"],
        ["origin"]=["www.ea.com","ea.com","accounts.ea.com","signin.ea.com","myaccount.ea.com"],
        ["uplay"]=["store.ubisoft.com","www.ubisoft.com","account.ubisoft.com","connect.ubisoft.com"],
        ["xboxone"]=["www.xbox.com","xbox.com","www.microsoft.com"],
        ["bnet"]=["us.shop.battle.net","shop.battle.net","eu.shop.battle.net","us.battle.net","account.battle.net","oauth.battle.net"],
        ["minecraft"]=["www.minecraft.net","minecraft.net"],
        ["microsoft"]=["apps.microsoft.com","www.microsoft.com"]
    };
    internal static bool Allows(string store,string? url) =>
        Hosts.TryGetValue(store,out var hosts) && Uri.TryCreate(url,UriKind.Absolute,out var u) &&
        u.Scheme==Uri.UriSchemeHttps && u.IsDefaultPort && u.UserInfo.Length==0 &&
        hosts.Contains(u.IdnHost,StringComparer.OrdinalIgnoreCase);
    // Only hand public catalog pages to the OS. Exclude sign-in redirects and order URLs.
    internal static bool PublicPage(string store,string? url){
        if(!Allows(store,url))return false;
        var uri=new Uri(url!);
        if(!Hosts[store][0].Equals(uri.IdnHost,StringComparison.OrdinalIgnoreCase))return false;
        var path=Uri.UnescapeDataString(uri.AbsolutePath).ToLowerInvariant();
        if(new[]{"login","signin","sign-in","auth","account","token","password","register","checkout","payment","purchase","order/","callback","redeem","wallet","/cart","billing","session","profile/","/api/"}.Any(path.Contains))return false;
        return uri.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries)
            .All(part=>part.Split('=')[0].ToLowerInvariant() is "q" or "query" or "term" or "search" or "l" or "cc" or "page" or "sort" or "lang" or "sortby" or "sortdir" or "count" or "start" or "snr" or "s");
    }
}

internal sealed partial class Window {
    sealed class StorePage(string site,string url,int id){
        public readonly int Id=id;
        public readonly string Site=site, Initial=url;
        public readonly WebView2 View=new(){Visible=false,DefaultBackgroundColor=Color.FromArgb(21,22,27),TabStop=true};
        public string Current="", Handoff=url, Warning="";
        public bool Ready, HasDocument, Loading=true, Failed;
        public ulong Navigation;
        public int Status;
        public Rectangle Area;
    }
    StorePage? shop;
    int shopNumber;
    bool clearingStores;
    bool StoreActive(StorePage s)=>!IsDisposed && !Disposing && shop==s && !s.View.IsDisposed;
    CoreWebView2ControllerOptions StoreOptions(){
        var opts=web.CoreWebView2.Environment.CreateCoreWebView2ControllerOptions();
        opts.ProfileName=test?"StoreTests":"Stores";
        opts.IsInPrivateModeEnabled=test;
        return opts;
    }
    void StoreUpdate(StorePage s){
        if(!StoreActive(s))return;
        var c=s.Ready?s.View.CoreWebView2:null;
        Send(new{type="shop",key=s.Id,site=s.Site,host=new Uri(s.Current==""?s.Initial:s.Current).IdnHost,
            back=c?.CanGoBack==true,forward=c?.CanGoForward==true,loading=s.Loading,failed=s.Failed,warning=s.Warning,
            muted=c?.IsMuted!=false});
    }
    void StoreProblem(StorePage s,string warning,bool failed=false){
        if(!StoreActive(s))return;
        s.Warning=warning;
        if(failed){s.Loading=false;s.Failed=true;s.View.Visible=false;}
        StoreUpdate(s);
    }
    void CloseStore(bool tellShell=true){
        var prior=shop;
        if(prior==null)return;
        shop=null;
        prior.View.Visible=false;
        if(!RetainStore(prior)){
            Controls.Remove(prior.View);
            prior.View.Dispose();
        }
        if(tellShell&&!IsDisposed){
            Send(new{type="shopClosed",key=prior.Id});
            web.Focus();
        }
    }
    void LayoutStore(StorePage s,JsonElement message){
        if(!StoreActive(s))return;
        double left=message.GetProperty("left").GetDouble(),top=message.GetProperty("top").GetDouble();
        if(left is <0 or >0.6 || top is <0.02 or >0.8)return;
        int x=(int)Math.Round(ClientSize.Width*left),y=(int)Math.Round(ClientSize.Height*top);
        s.Area=Rectangle.FromLTRB(x,y,ClientSize.Width,ClientSize.Height);
        if(s.Area.Width<100||s.Area.Height<100)return;
        s.View.Bounds=s.Area;
        s.View.Visible=s.Ready&&s.HasDocument&&!s.Failed;
    }
    async Task OpenStore(string site,string url){
        if(!StoreSites.Allows(site,url))throw new InvalidOperationException("This link is outside the selected store.");
        if(clearingStores){Toast("Store data is being cleared. Try again shortly.");return;}
        CloseStore(false);
        var s=shop=new StorePage(site,url,++shopNumber);
        var v=s.View;
        Controls.Add(v);
        v.BringToFront();
        StoreUpdate(s);
        try {
            await v.EnsureCoreWebView2Async(web.CoreWebView2.Environment,StoreOptions());
            if(!StoreActive(s))return;
            var core=v.CoreWebView2;
            // This controller never receives Relay's local files, host mappings, scripts or message bridge.
            var cfg=core.Settings;
            cfg.IsWebMessageEnabled=false;
            cfg.AreHostObjectsAllowed=false;
            cfg.AreDevToolsEnabled=false;
            cfg.AreDefaultContextMenusEnabled=false;
            cfg.IsPasswordAutosaveEnabled=false;
            cfg.IsGeneralAutofillEnabled=false;
            cfg.IsBuiltInErrorPageEnabled=false;
            cfg.IsStatusBarEnabled=true;
            cfg.AreBrowserAcceleratorKeysEnabled=false;
            cfg.IsPinchZoomEnabled=false;
            cfg.IsZoomControlEnabled=false;
            v.AllowExternalDrop=false;
            core.IsMuted=true;
            core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.BasicAuthenticationRequested+=(_,e)=>e.Cancel=true;
            core.ServerCertificateErrorDetected+=(_,e)=>e.Action=CoreWebView2ServerCertificateErrorAction.Cancel;
            core.LaunchingExternalUriScheme+=(_,e)=>{
                e.Cancel=true;
                if(e.IsUserInitiated)StoreProblem(s,"To open another app, continue in your browser.");
            };
            core.DownloadStarting+=(_,e)=>OfferStoreFile(s,e);
            core.NewWindowRequested+=(_,e)=>{
                e.Handled=true;
                if(!StoreActive(s)||!e.IsUserInitiated)return;
                var dest=e.Uri;
                if(StoreSites.Allows(site,dest))BeginInvoke(new Action(()=>{if(StoreActive(s))core.Navigate(dest);}));
                else StoreProblem(s,"This link needs another site or window. Continue in your browser.");
            };
            core.NavigationStarting+=(_,e)=>{
                if(!StoreActive(s)){e.Cancel=true;return;}
                if(!StoreSites.Allows(site,e.Uri)){
                    e.Cancel=true;
                    s.Navigation=0;s.Loading=false;
                    if(storeTest && Uri.TryCreate(e.Uri,UriKind.Absolute,out var link))
                        File.AppendAllText(@"artifacts\store-test.txt","Blocked "+site+" host "+link.IdnHost+Environment.NewLine);
                    StoreProblem(s,"This step leaves the store. Open the store in your browser to continue.",s.Current=="");
                    return;
                }
                s.Navigation=e.NavigationId;s.Loading=true;s.Status=0;s.Failed=false;s.Warning="";
                StoreUpdate(s);
            };
            core.SourceChanged+=(_,_)=>{
                if(!StoreActive(s)||!StoreSites.Allows(site,core.Source))return;
                s.Current=core.Source;
                if(StoreSites.PublicPage(site,s.Current))s.Handoff=new UriBuilder(s.Current){Fragment=""}.Uri.AbsoluteUri;
                StoreUpdate(s);
            };
            core.ContentLoading+=(_,e)=>{
                if(!StoreActive(s)||s.Navigation!=e.NavigationId||e.IsErrorPage)return;
                s.HasDocument=true;
                if(s.Area.Width>=100&&s.Area.Height>=100)v.Visible=true;
            };
            core.HistoryChanged+=(_,_)=>StoreUpdate(s);
            core.NavigationCompleted+=(_,e)=>{
                if(!StoreActive(s)||s.Navigation!=e.NavigationId)return;
                s.Status=e.HttpStatusCode;s.Loading=false;
                if(!e.IsSuccess && e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled){
                    StoreProblem(s,"The store couldn't load. Retry or open it in your browser.",true);
                }else if(s.Status>=400){
                    StoreProblem(s,$"The store returned HTTP {s.Status}. Try its home page or open it in your browser.");
                }else StoreUpdate(s);
            };
            core.ProcessFailed+=(_,e)=>{
                if(e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)
                    StoreProblem(s,"The store browser stopped. Retry to reopen this page.",true);
            };
            v.PreviewKeyDown+=(_,e)=>{
                if(e.Control&&e.KeyCode==Keys.W&&StoreActive(s))BeginInvoke(new Action(()=>{if(StoreActive(s))CloseStore();}));
            };
            s.Ready=true;
            core.Navigate(url);
        }catch(Exception){
            if(StoreActive(s))StoreProblem(s,"Relay couldn't start the store browser. Open the store in your browser.",true);
        }
    }
    async Task StoreCommand(JsonElement message,string command){
        var s=shop;
        if(s==null||message.GetProperty("key").GetInt32()!=s.Id)return;
        switch(command){
            case "rect": LayoutStore(s,message);return;
            case "close":CloseStore();return;
            case "dismiss":s.Warning="";StoreUpdate(s);return;
            case "retry":await OpenStore(s.Site,s.Handoff);return;
            case "external":
                if(!test && StoreSites.Allows(s.Site,s.Handoff))Process.Start(Launch.External(s.Handoff));
                return;
        }
        if(!s.Ready||s.Failed)return;
        var core=s.View.CoreWebView2;
        switch(command){
            case "back":if(core.CanGoBack)core.GoBack();break;
            case "next":if(core.CanGoForward)core.GoForward();break;
            case "reload":core.Reload();break;
            case "home":core.Navigate(Launch.Store(s.Site,""));break;
            case "mute":core.IsMuted=!core.IsMuted;StoreUpdate(s);break;
        }
    }
    async Task ClearStores(){
        if(shop!=null||clearingStores)return;
        if(storeFiles.Values.Any(j=>j.Active)){Toast("Finish or cancel store files before clearing store data.");return;}
        if(MessageBox.Show(this,"Remove cookies, history and cached site data from Relay’s store browser? This signs you out of those stores in Relay.","Clear store data",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
        clearingStores=true;
        using var v=new WebView2{Visible=false};
        try {
            Controls.Add(v);
            await v.EnsureCoreWebView2Async(web.CoreWebView2.Environment,StoreOptions());
            await v.CoreWebView2.Profile.ClearBrowsingDataAsync();
            Toast("Store browser data cleared.");
        }finally{clearingStores=false;}
    }
}


