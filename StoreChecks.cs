using Microsoft.Web.WebView2.Core;
using System.Text.RegularExpressions;
namespace Relay;

internal sealed partial class Window {
    readonly bool storeTest=Environment.GetCommandLineArgs().Contains("--test-stores");
    // Only the trusted Relay shell receives scripted inputs. The browser uses an isolated private test profile.
    async Task RunStoreChecks(){
        Directory.CreateDirectory("artifacts");
        string report=@"artifacts\store-test.txt";
        File.WriteAllText(report,"");
        void LogLine(string s)=>File.AppendAllText(report,s+Environment.NewLine);
        void Check(bool ok,string name){
            LogLine((ok?"PASS ":"FAIL ")+name);
            if(!ok)Environment.ExitCode=1;
        }
        Task<string> Js(string code)=>web.CoreWebView2.ExecuteScriptAsync(code);
        async Task<bool> Wait(Func<bool> done,int ms=15000){
            for(int i=0;i<ms;i+=100){if(done())return true;await Task.Delay(100);}
            return done();
        }
        async Task<bool> WaitShell(string expr,int ms=5000){
            for(int i=0;i<ms;i+=120){if(await Js(expr)=="true")return true;await Task.Delay(120);}
            return false;
        }
        async Task Capture(string key){
            using var a=new MemoryStream();
            await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,a);
            a.Position=0;
            using var frame=new Bitmap(a);
            if(shop is {Ready:true,Failed:false} cur && cur.View.Visible){
                using var b=new MemoryStream();
                await cur.View.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,b);
                b.Position=0;
                using var page=new Bitmap(b);
                using var gfx=Graphics.FromImage(frame);
                gfx.DrawImageUnscaled(page,cur.View.Left,cur.View.Top);
            }
            frame.Save(@"artifacts\store-"+key+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
        async Task<bool> Load(string site,string name,string command,int delay=1600){
            int old=shopNumber;
            await Js(command);
            if(!await Wait(()=>shop!=null&&shop.Id!=old&&shop.Site==site&&shop.Area.Width>0,5000)){
                Check(false,name+" opened from shell");return false;
            }
            var s=shop!;
            await Wait(()=>!s.Loading,16000);
            await Task.Delay(delay);
            if(!s.Ready||s.Failed||!s.View.Visible){
                Check(false,"UNAVAILABLE "+name+" "+s.Warning);
                return false;
            }
            var c=s.View.CoreWebView2;
            Check(!c.Settings.IsWebMessageEnabled&&!c.Settings.AreHostObjectsAllowed&&!c.Settings.IsPasswordAutosaveEnabled &&
                !c.Settings.IsGeneralAutofillEnabled&&c.Profile.IsInPrivateModeEnabled&&c.Profile.ProfileName!=web.CoreWebView2.Profile.ProfileName && !s.View.AllowExternalDrop,
                name+" isolated");
            if(name.EndsWith("-signin"))LogLine($"PAGE {name} {s.Status} {new Uri(s.Current).IdnHost} {s.Warning}");
            else{
                var title=Regex.Replace(c.DocumentTitle,@"\s+"," ");
                LogLine($"PAGE {name} {s.Status} {s.Loading} {c.Source.Split('?')[0]} {title[..Math.Min(90,title.Length)]} {s.Warning}");
                await Capture(name);
            }
            bool ok=s.Status>=200&&s.Status<400&&!s.Failed&&StoreSites.Allows(site,s.Current);
            Check(ok,name+" responded");
            return ok;
        }
        async Task ExitView(){
            if(shop!=null)await Js("$('#shop [data-id=close]')?.click()");
            Check(await WaitShell("!shopState && $('#shop').hidden")&&shop==null,"Close and release browser");
        }
        try {
            Check(StoreSites.Hosts.Keys.All(k=>StoreSites.Allows(k,Launch.Store(k,"")) && StoreSites.Allows(k,Launch.Store(k,"A & B"))),"All home and search links");
            Check(!new[]{"https://store.steampowered.com.example.org/","https://store.steampowered.com@example.org/","https://example.org@store.steampowered.com/",
                "https://store.steampowered.com:8123/","http://store.steampowered.com/","https://relay.invalid/","file:///C:/","steam://run/1","javascript:alert(1)","https://www.gog.com/"}
                .Any(x=>StoreSites.Allows("steam",x)),"Reject non-store navigation");
            Check(!StoreSites.PublicPage("steam","https://store.steampowered.com/login/?code=test") &&
                !StoreSites.PublicPage("gog","https://www.gog.com/en/game/game?token=abc") &&
                StoreSites.PublicPage("steam","https://store.steampowered.com/app/620/"),"Public page handoff only");
            if(!await WaitShell("!!document.querySelector('.card')",45000)){Check(false,"Shell started");return;}
            if(Environment.GetCommandLineArgs().Contains("--test-accounts")){
                foreach(var site in new[]{"origin","uplay","epic"}){
                    await Js("go('"+site+"')");
                    await Load(site,site+"-signin","$('[data-act=signIn][data-id="+site+"]').click()",1900);
                    await ExitView();
                }
                LogLine("COMPLETE");return;
            }
            await Js("go('downloads')");
            foreach(var site in new[]{"steam","gog"}){
                await Load(site,site+"-account","$('[data-act=remoteGames][data-id="+site+"]').click()",1500);
                await ExitView();
                Check(await Js("page==='downloads' && !!$('.downloadLayout')")=="true","Return to downloads");
            }
            await Js("go('stores')");
            if(Environment.GetCommandLineArgs().Contains("--searches")){
                await Load("bnet","bnet","$('.tile [data-id=bnet][data-act=store]').click()",3000);
                await ExitView();
                foreach(var pair in new Dictionary<string,string>{
                    ["bnet"]="Diablo",["origin"]="Battlefield",["epic"]="Fortnite",["uplay"]="Far Cry",
                    ["xboxone"]="Forza",["microsoft"]="Forza",["gog"]="Disco Elysium"
                }){
                    await Js($"query='{pair.Value}';header();paint()");
                    await Load(pair.Key,pair.Key+"-results","$('.tile [data-id="+pair.Key+"][data-act=store]').click()",3000);
                    await ExitView();
                }
                LogLine("COMPLETE");return;
            }
            await Task.Delay(350);
            Check(await Js("document.querySelectorAll('.tile [data-act=store]').length===9 && document.querySelectorAll('.tile [data-act=storeExternal]').length===9")=="true","Store controls");
            await Capture("directory");
            bool first=await Load("steam","steam","$('.tile [data-id=steam][data-act=store]').click()",2500);
            if(first){
                var s=shop!;
                await Js("$('#shopAudio').click()");
                Check(await Wait(()=>!s.View.CoreWebView2.IsMuted,1500),"Mute control");
                await Js("$('#shopAudio').click()");
                Check(await Wait(()=>s.View.CoreWebView2.IsMuted,1500),"Restore mute");
                var last=s.Navigation;
                s.View.CoreWebView2.Navigate(Launch.Store("steam","Portal 2"));
                Check(await Wait(()=>s.Navigation!=last&&!s.Loading&&s.View.CoreWebView2.CanGoBack),"Search navigation");
                await Task.Delay(600);await Capture("steam-search");
                await Js("$('#shop [data-id=back]').click()");
                Check(await Wait(()=>!s.Loading&&s.View.CoreWebView2.CanGoForward),"Back navigation");
                await Js("$('#shop [data-id=next]').click()");
                Check(await Wait(()=>!s.Loading&&s.Current.Contains("search/")),"Forward navigation");
                var publicUrl=s.Handoff;
                s.View.CoreWebView2.Navigate("https://relay.invalid/");
                Check(await Wait(()=>s.Warning!=""&&!s.Loading,2000)&&s.Handoff==publicUrl&&
                     StoreSites.Allows("steam",s.View.CoreWebView2.Source),"Local shell cannot open in the store");
                await Js("$('#shop [data-id=dismiss]').click()");
                Check(await Wait(()=>s.Warning=="",1200),"Dismiss browser notice");
            }
            await Load("gog","gog","$('#changeShop').value='gog';$('#changeShop').dispatchEvent(new Event('change'))",2300);
            await ExitView();
            if(!Environment.GetCommandLineArgs().Contains("--brief")){
                foreach(var site in StoreSites.Hosts.Keys.Except(new[]{"steam","gog"})){
                    await Load(site,site,"$('.tile [data-id="+site+"][data-act=store]').click()",2700);
                    await ExitView();
                }
            }
            await Js("query='Cyberpunk 2077';header();compare()");
            Check(await WaitShell("!!offers.steam && !!offers.gog",15000),"Compare prices");
            foreach(var site in new[]{"steam","gog"}){
                await Load(site,site+"-offer","$('.offer[data-id^="+site+"_]').click()",2100);
                await ExitView();
                Check(await Js("!!$('.offer')&&query==='Cyberpunk 2077'&&page==='stores'")=="true","Price comparison preserved");
            }
            await Js("go('library');inspect('steam_1091500')");
            Check(await WaitShell("!!$('dialog[open] [data-act=product]')"),"Game detail link");
            await Load("steam","details","$('dialog [data-act=product]').click()");
            ClientSize=new Size((int)(920*DeviceDpi/96d),(int)(615*DeviceDpi/96d));
            await Task.Delay(600);
            await Capture("compact");
            Check(await Js("$('.shopBar').scrollWidth<=$('.shopBar').clientWidth+1")=="true"&&shop?.View.Right==ClientSize.Width&&shop.View.Bottom==ClientSize.Height,"Compact store browser");
            await ExitView();
            Check(await WaitShell("dialogId==='steam_1091500'&&modal.open"),"Return to game details");
            await Js("go('stores');query='Portal 2';header();paint();$('.tile [data-id=steam][data-act=store]').click()");
            Check(await WaitShell("!!shopState"),"Open from search");
            await Js("$('#nav [data-id=library]').click()");
            Check(await WaitShell("!shopState&&page==='library'&&!$('main').inert")&&shop==null,"Sidebar closes a loading store");
            LogLine("COMPLETE");
        }catch(Exception ex){LogLine("ERROR "+ex);Environment.ExitCode=1;}
        finally{Close();}
    }
}
