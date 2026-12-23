using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using static Relay.Files;
namespace Relay;

internal sealed partial class Window : Form {
    const string WebOrigin="https://relay.invalid/";
    readonly WebView2 web=new(){Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(15,16,20)};
    readonly Preferences prefs=Read<Preferences>(Files.Settings);
    Library library=new();
    readonly bool test;
    bool busy,started;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    public Window(bool testing){
        test=testing;
        Text="Relay"; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=web.DefaultBackgroundColor;
        AutoScaleMode=AutoScaleMode.None;
        var area=Screen.PrimaryScreen!.WorkingArea;
        var scale=DeviceDpi/96.0;
        MinimumSize=new Size((int)(900*scale),(int)(600*scale));
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(Math.Min(area.Width-65,(int)(1500*scale)),Math.Min(area.Height-95,(int)(960*scale)));
        if(test){ ShowInTaskbar=false;Opacity=0;ClientSize=new Size((int)(1450*scale),(int)(900*scale));}
        Controls.Add(web);
        Shown+=async (_,_)=>{
            try {
                int dark=1;
                DwmSetWindowAttribute(Handle,20,ref dark,sizeof(int));
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Home,test?"TestView":"WebView"));
                await web.EnsureCoreWebView2Async(env);
                var core=web.CoreWebView2;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.IsStatusBarEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;
                core.Settings.IsZoomControlEnabled=false;
                core.Settings.IsBuiltInErrorPageEnabled=false;
                core.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=WebOrigin;
                core.NewWindowRequested+=(_,e)=>e.Handled=true;
                core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.DownloadStarting+=(_,e)=>e.Cancel=true;
                BoxRequests(core,env);
                core.AddWebResourceRequestedFilter(WebOrigin+"*",CoreWebView2WebResourceContext.All);
                core.WebResourceRequested+=(_,e)=>{
                    string f=e.Request.Uri[WebOrigin.Length..];
                    if(f=="")f="index.html";
                    string type=f switch{"index.html"=>"text/html; charset=utf-8","app.css" or "shop.css" or "downloads.css" or "controllers.css" or "analog.css" or "personal.css" or "history.css"=>"text/css; charset=utf-8","app.js" or "icons.js" or "roms.js" or "shop.js" or "downloads.js" or "controllers.js" or "analog.js" or "organize.js" or "actions.js" or "history.js"=>"application/javascript; charset=utf-8","relay.ico"=>"image/x-icon",_=>""};
                    var stream=type!=""? Assembly.GetExecutingAssembly().GetManifestResourceStream("Relay.ui."+f):null;
                    e.Response=env.CreateWebResourceResponse(stream,stream==null?404:200,stream==null?"Not Found":"OK","Content-Type: "+type+"\r\nCache-Control: no-store");
                };
                Directory.CreateDirectory(Art);
                core.SetVirtualHostNameToFolderMapping("art.relay.invalid",Art,CoreWebView2HostResourceAccessKind.DenyCors);
                core.WebMessageReceived+=(_,e)=>{
                    if(e.Source!=WebOrigin)return;
                    var data=e.WebMessageAsJson;
                    BeginInvoke(new Action(async ()=>await HandleMessage(data)));
                };
                core.Navigate(WebOrigin);
                if(storeTest)await RunStoreChecks();
                else if(test)await RunChecks();
            } catch(Exception ex){Log("Window",ex);Environment.ExitCode=1;if(!test)MessageBox.Show(this,ex.Message,Text);Close();}
        };
        Deactivate+=(_,_)=>StopAnalog();
        FormClosed+=(_,_)=>{historyStop.Cancel();overlayStop.Cancel();raStop.Cancel();raAccess?.Dispose();StopGameManuals();bookStop.Cancel();StopAnalog();};
        FormClosing+=(_,evt)=>{if(busy && !test)evt.Cancel=true;ConfirmClosingDownloads(evt);};
    }
    void Send(object obj){
        if(!IsDisposed)web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(obj,Json));
    }
    void Toast(string text)=>Send(new{type="toast",text});
    void Changed(){Save(Files.Settings,prefs);Send(library.View(prefs));}
    void Detail(Game g) => Send(new{type="detail",g.Id,g.Awards,g.Info,g.Origin,g.StatsFrom,options=Direct.Options(g),folder=Directory.Exists(g.Folder)?g.Folder:"",path=prefs.Overrides.GetValueOrDefault(g.Id,g.Target),emulator=library.LocalEntry(prefs,g.Id)?.Emulator,core=RomCollection.Core(g.Platform),media=MediaDetails(g),ra=library.Roms.Ra.Details(g)});
    void PickLocal(bool rom,bool ps2=false) {
        using var pick=new OpenFileDialog{Title=rom?"Choose ROM files for the same emulator":"Choose game executables",Multiselect=true,
            Filter=rom?"Game images|*.nes;*.sfc;*.smc;*.gb;*.gbc;*.gba;*.nds;*.3ds;*.cia;*.n64;*.z64;*.v64;*.iso;*.cso;*.bin;*.cue;*.chd;*.rvz;*.gcm;*.wad;*.wbfs;*.pbp;*.ngp;*.ngc;*.gen;*.md;*.sms;*.gg;*.pce;*.zip;*.7z;*.rom;*.m3u;*.xci;*.nsp;*.wua|All files|*.*":"Windows games (*.exe)|*.exe"};
        if(ps2) {
            if(!library.Roms.HasPs2){Toast("PCSX2 is unavailable. Check your emulator folder.");return;}
            pick.Title="Choose PlayStation 2 discs";
            pick.Filter="PlayStation 2 images|*.iso;*.chd;*.cso;*.zso;*.bin;*.img;*.mdf";
        }
        if(pick.ShowDialog(this)!=DialogResult.OK)return;
        string emulator="";
        if(ps2){
            if(!pick.FileNames.All(RomCollection.Ps2Image)){Toast("Select PS2 disc images only.");return;}
            emulator=library.Roms.Pcsx2;
        }else if(rom){
            var retro=library.Roms.Emulator;
            bool ready=File.Exists(retro) && pick.FileNames.All(file=>RomCollection.Detect(file)!="" && !file.EndsWith(".bin",StringComparison.OrdinalIgnoreCase) && File.Exists(RomCollection.CorePath(retro,RomCollection.Detect(file))));
            emulator=ready?retro:PickExe("Choose the emulator executable");
            if(emulator=="")return;
        }
        int count=0;
        foreach(var path in pick.FileNames){
            if(!rom && !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))continue;
            string id=(rom?"rom_":"local_")+Hash(path.ToUpperInvariant());
            string title=prefs.Added.GetValueOrDefault(id)?.Name??Path.GetFileNameWithoutExtension(path);
            prefs.RemovedRoms.Remove(id);prefs.Added[id]=new Entry(path,emulator,title);count++;
        }
        Changed();Send(new{type="added",source=rom?"rom":"local"});Toast($"{count} added to your library.");
    }
    string PickExe(string title,string? folder=null){
        using var picker=new OpenFileDialog{Title=title,Filter="Windows executables (*.exe)|*.exe",InitialDirectory=folder??""};
        return picker.ShowDialog(this)==DialogResult.OK && picker.FileName.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?picker.FileName:"";
    }
    async Task HandleMessage(string raw){
        try {
            using var json=JsonDocument.Parse(raw);
            var data=json.RootElement;string action=data.Str("action"),id=data.Str("id"),value=data.Str("value").Trim();
            if(busy && action is "downloads" or "controllers")return;
            if(busy && action is not ("detail" or "fileJob")) {Toast("Please wait for the scan to finish.");return;}
            if(test && action is not ("ready" or "detail" or "uiError" or "compare" or "downloads" or "queue" or "controllers" or "heStart" or "heStop" or "hePing" or "appearance" or "planTitle" or "saveView" or "deleteView" or "queueBatch" or "setRelease" or "historyVideos" or "stopVideos") &&
                !(storeTest && action is "shop" or "remoteGames" or "store" or "product" or "offer" or "signIn"))return;
            if(test && action=="compare" && value!="Cyberpunk 2077")throw new InvalidOperationException("Unexpected test request");
            switch(action){
                case "uiError": Log("Interface",new Exception(value[..Math.Min(300,value.Length)]));return;
                case "ready" when started: return;
                case "indexHistory":await RefreshHistory();return;
                case "stopVideos":videoSearch?.Cancel();return;
                case "appearance":case "planTitle":case "saveView":case "deleteView":case "queueBatch":
                    Personalize(action,id,value);return;
                case "ready":case "refresh":
                    started=true;busy=true;
                    try {
                        library=await Task.Run(()=>Library.Scan(!test));
                        lastJobs=null;
                        Send(library.View(prefs));
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--history"))Send(new{type="openHistory"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--welcome"))Send(new{type="welcome"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--analog"))Send(new{type="openAnalog"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--controllers")) Send(new{type="added",source="controllers"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--downloads")) Send(new{type="added",source="downloads"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--roms")) Send(new{type="added",source="rom"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--retro-achievements"))Send(new{type="openRetro"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--stores")) Send(new{type="added",source="stores"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Any(x=>x is "--steam" or "--sync-family"))Send(new{type="added",source="steam"});
                        if(action=="ready" && Environment.GetCommandLineArgs().Contains("--family"))Send(new{type="familyDone",count=library.Games.Values.Count(g=>g.Shared!=null)});
                        if(action=="refresh")Toast("Local library refreshed.");
                    }finally{busy=false;}
                    if(action=="ready" && !test && Environment.GetCommandLineArgs().Contains("--sync-family"))await SyncFamily();
                    return;
                case "syncFamily":await SyncFamily();return;
                case "signIn" when id is "epic" or "origin" or "uplay":await OpenStore(id,Launch.Account(id));return;
                case "raSync":case "raSwitch":case "raGame":case "raLink":case "raUnlink":
                    await SyncRetro(action,id,value);return;
                case "raOpen":OpenRetro(id);return;
                case "emulatorSite":
                    if(RomCollection.SetupLink(id) is string setupUrl)Process.Start(Launch.External(setupUrl))?.Dispose();
                    return;
                case "add":PickLocal(id is "rom" or "ps2",id=="ps2");return;
                case "heStart":StartAnalog();return;
                case "heStop":StopAnalog();return;
                case "hePing":analogHeartbeat=Environment.TickCount64;return;
                case "hePlay":await StartMappedSession(id);return;
                case "controllers":await ReadControllers();return;
                case "steamInput":Process.Start(SteamInput.Open(library,id));return;
                case "downloads":case "queue":case "manager":case "fileJob":case "remoteGames":case "install":
                    await DownloadAction(action,id,value);return;
                case "client":Process.Start(Launch.Client(library,id));return;
                case "account":Process.Start(Launch.External(Launch.Account(id)));return;
                case "compare":if(value.Length is >=2 and <=150)await Compare(value);return;
                case "offer":if(storeResults.TryGetValue(id,out var url))await OpenStore(id.Split('_')[0],url);return;
                case "store":await OpenStore(id,Launch.Store(id,value[..Math.Min(180,value.Length)]));return;
                case "shop":await StoreCommand(data,id);return;
                case "clearStores":await ClearStores();return;
                case "storeExternal":
                    var link=Launch.Store(id,value[..Math.Min(180,value.Length)]);
                    if(StoreSites.Allows(id,link))Process.Start(Launch.External(link));
                    return;
                case "romOverlay" when id is "off" or "on":
                    prefs.DisableRomOverlay=id=="off";Changed();
                    Toast(prefs.DisableRomOverlay?"ROMs will launch directly.":"Steam overlay requested for supported ROMs.");return;
                case "romfolder":if(Directory.Exists(library.Roms.Folder))Process.Start(Launch.External(library.Roms.Folder));return;
                case "installFolder":Process.Start(Launch.External(AppContext.BaseDirectory));return;
                case "data":Process.Start(Launch.External(Home));return;
                case "profile":case "chat":
                    if(!library.Friends.Any(f=>f.Id==id) && id!=library.SteamAccount && !liveContacts.Contains(id))return;
                    if(id.Num()>0)Process.Start(Launch.External(action=="chat"?"steam://friends/message/"+id:"https://steamcommunity.com/profiles/"+id));return;
                case "sort": if(value is "Recent" or "Title" or "Playtime" or "Progress" or "Size"){prefs.Sort=value;Save(Files.Settings,prefs);} return;
                case "layout":if(value is "grid" or "list"){prefs.Layout=value;Save(Files.Settings,prefs);}return;
                case "live":await SteamLive();return;
                case "owned":await SteamLive("owned");return;
            }
            if(!library.Games.TryGetValue(id,out var g))return;
            switch(action){
                case "detail":Detail(g);break;
                case "setRelease":SetRelease(g,value);break;
                case "historyVideos":await SearchHistory(g,value);break;
                case "watchHistory":OpenHistoryVideo(g,value);break;
                case "manual" when g.Source=="rom":await ReadManual(g);break;
                case "attachManual" when g.Source=="rom":await AttachManual(g);break;
                case "detachManual" when g.Source=="rom":
                    prefs.Manuals.Remove(g.Group);Changed();Detail(g);break;
                case "stats":await SteamLive("stats",g);break;
                case "gameOverlay" when id!="" && value is "on" or "off":
                    if(value=="off")prefs.DirectLaunch.Add(id);else prefs.DirectLaunch.Remove(id);
                    Changed();Detail(g);break;
                case "play":
                    var plan=Launch.Plan(library,prefs,g);
                    var launched=SteamRomOverlay.CanRoute(g,prefs)?await StartGame(plan,g.Id):Process.Start(plan);
                    if(launched!=null){
                        if(g.Source=="rom")WatchGameManual(g,launched);
                        else launched.Dispose();
                    }
                    prefs.Launched[g.Id]=DateTimeOffset.UtcNow.ToUnixTimeSeconds();Save(Files.Settings,prefs);
                    Send(new{type="played",id,time=prefs.Launched[id]});Toast("Launch requested for "+g.Title+".");break;
                case "product":await OpenStore(g.Source,Launch.Store(g));break;
                case "folder":if(Directory.Exists(g.Folder))Process.Start(Launch.External(g.Folder));break;
                case "favorite":if(!prefs.Favorites.Add(id))prefs.Favorites.Remove(id);Save(Files.Settings,prefs);Send(new{type="stars",prefs.Favorites});break;
                case "candidate":
                    var selected=Direct.Options(g).FirstOrDefault(path=>path==value);
                    if(selected==null){Toast("File no longer available. Refresh the library.");return;}
                    prefs.Overrides[id]=selected;prefs.Verified.Remove(id);Changed();Detail(g);break;
                case "override":
                    string file=PickExe("Choose the game executable",g.Folder);
                    if(file=="")return;
                    prefs.Overrides[id]=file;prefs.Verified.Remove(id);Changed();Detail(g);break;
                case "reset":prefs.Overrides.Remove(id);prefs.Verified.Remove(id);Changed();Detail(g);break;
                case "verified":
                    if(Library.Method(g,prefs) is "Custom EXE" or "Direct EXE" or "Direct") {
                        if(!prefs.Verified.Add(id))prefs.Verified.Remove(id);
                        Changed();Detail(g);
                    }break;
                case "cover":
                    using(var image=new OpenFileDialog{Title="Choose cover artwork",Filter="Images|*.jpg;*.jpeg;*.png;*.webp"}){
                        if(image.ShowDialog(this)!=DialogResult.OK)return;
                        string key=Keep(image.FileName);
                        if(key==""){Toast("Choose a JPG, PNG or WebP under 16 MB.");return;}
                        prefs.Covers[id]=key;Changed();Detail(g);
                    }break;
                case "emulator":
                    if(g.Source=="rom" && library.LocalEntry(prefs,id) is Entry rom){
                        var emulator=PickExe("Choose the emulator executable");
                        if(emulator!=""){prefs.Added[id]=rom with {Emulator=emulator};Changed();Detail(g);}
                    }break;
                case "rename":
                    if(library.LocalEntry(prefs,id) is Entry saved && value.Length is >0 and <=150){
                        prefs.Added[id]=saved with {Name=value};Changed();Detail(g);
                    }break;
                case "remove":
                    if(library.Roms.Index.ContainsKey(id))prefs.RemovedRoms.Add(id);
                    if(prefs.Added.Remove(id)||prefs.RemovedRoms.Contains(id)){
                        prefs.Overrides.Remove(id);prefs.Favorites.Remove(id);prefs.Verified.Remove(id);prefs.Covers.Remove(id);prefs.Launched.Remove(id);Changed();Toast("Removed from Relay. Your files are untouched.");
                    }break;
            }
        } catch(Exception ex){Log("Action",ex);Send(new{type="error",text=ex.Message});}
    }
}




