using Microsoft.Win32;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Relay.Files;

namespace Relay;

public sealed partial class Library {
    static IEnumerable<(string name,string location,string publisher,string key,string icon)> UninstallEntries() {
        foreach(var path in new[]{@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"}) {
            using var parent=(path.StartsWith("HKEY_LOCAL_MACHINE") ? Registry.LocalMachine:Registry.CurrentUser).OpenSubKey(path[(path.IndexOf('\\')+1)..]);
            if(parent==null)continue;
            foreach(var id in parent.GetSubKeyNames()) {
                using var k=parent.OpenSubKey(id);
                if(k?.GetValue("DisplayName") is not string name)continue;
                yield return (name,k.GetValue("InstallLocation")?.ToString()?.Trim('"')??"",k.GetValue("Publisher")?.ToString()??"",id,k.GetValue("DisplayIcon")?.ToString()?.Split(',')[0].Trim('"')??"");
            }
        }
    }
    void FindClients() {
        var pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        void Detect(string key,string name,params string[] paths) {
            foreach(var p in paths.Where(Path.IsPathFullyQualified)){
                string path=Path.Combine(p,name);
                if(File.Exists(path)) {Clients[key]=path;return;}
            }
        }
        Detect("steam","steam.exe",SteamRoot);
        Detect("origin","EADesktop.exe",pf+@"\Electronic Arts\EA Desktop\EA Desktop");
        Detect("uplay","UbisoftConnect.exe",Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Ubisoft\Launcher","InstallDir"));
        Detect("bnet","Battle.net.exe",pf86+@"\Battle.net");
        Detect("epic","EpicGamesLauncher.exe",Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)+@"\Epic Games\Launcher",pf+@"\Epic Games\Launcher\Portal\Binaries\Win64",pf86+@"\Epic Games\Launcher\Portal\Binaries\Win64");
        Detect("minecraft","MinecraftLauncher.exe",pf86+@"\Minecraft Launcher",pf+@"\Minecraft Launcher");
        foreach(var item in UninstallEntries()) {
            if(item.name=="GOG GALAXY")Detect("gog","GalaxyClient.exe",item.location);
            if(item.name=="Battle.net")Detect("bnet","Battle.net.exe",item.location);
            if(item.name=="Ubisoft Connect")Detect("uplay","UbisoftConnect.exe",item.location);
        }
    }
    // The Windows Epic client caches its library separately from installation manifests.
    internal void EpicCache(string root) {
        if(!Directory.Exists(root))return;
        var accounts=Directory.EnumerateDirectories(root).Where(x=>Regex.IsMatch(Path.GetFileName(x),"^[a-fA-F0-9]{32}$"))
            .Select(x=>Path.Combine(x,"library-cache.json")).Where(File.Exists).Take(2).ToArray();
        if(accounts.Length!=1||new FileInfo(accounts[0]).Length>32000000)return;
        using var doc=JsonDocument.Parse(Text(accounts[0]));
        if(!doc.RootElement.TryGetProperty("items",out var records)||records.ValueKind!=JsonValueKind.Array)return;
        foreach(var app in records.EnumerateArray()){
            if(app.Str("recordType")!="APPLICATION"||!app.TryGetProperty("owned",out var owned)||owned.ValueKind!=JsonValueKind.True||
                !app.TryGetProperty("appId",out var key))continue;
            var code=key.Str("appName");var item=key.Str("itemId");var title=app.Str("title").Trim();
            if(!Regex.IsMatch(code,@"\A[\w.:-]{1,160}\z")||title.Length is 0 or >350)continue;
            var id="epic_"+code;
            if(!Games.ContainsKey(id)&&item.Length>0&&Games.ContainsKey("epic_"+item))id="epic_"+item;
            // Preserve existing per-title metadata, artwork, play history and preferences.
            if(Games.ContainsKey(id))Seen.Add(id);
            else Get(id,title,"Epic Games library cache");
        }
        Active.Add("epic");
    }
    void Epic() {
        var manifests=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests");
        if(!Directory.Exists(manifests))return;
        foreach(string path in Directory.EnumerateFiles(manifests,"*.item")){
            try {
                using var json=JsonDocument.Parse(Text(path));
                var item=json.RootElement;
                string folder=item.Str("InstallLocation"),id=item.Str("CatalogItemId"),name=item.Str("DisplayName");
                if(name=="" || id=="" || !Directory.Exists(folder) || item.Str("bIsIncompleteInstall")=="True" || item.Str("LaunchExecutable")=="") continue;
                var appName=item.Str("AppName");
                var g=Match("epic",Games.ContainsKey("epic_"+appName)?appName:id,name);
                g.Installed=true;g.Folder=folder;g.Target=folder;
                g.Size=item.Str("InstallSize").Num();
            }catch(Exception ex){Log("Epic manifest",ex);}
        }
        Active.Add("epic");
    }
    Game Match(string source,string key,string title) {
        string id=source+"_"+key;
        if(!Games.ContainsKey(id)){
            string name=Slug(title);
            var match=Games.Values.FirstOrDefault(g=>g.Source==source && Slug(g.Title)==name);
            if(match!=null)id=match.Id;
        }
        return Get(id,title,"Installed on this PC");
    }
    void Windows() {
        var pm=new Windows.Management.Deployment.PackageManager();
        foreach(var pkg in pm.FindPackagesForUser("")) {
            try {
                if(pkg.IsFramework || pkg.IsResourcePackage) continue;
                var name=pkg.Id.Name;
                bool mc=name.Contains("Minecraft",StringComparison.OrdinalIgnoreCase) || name=="Microsoft.4297127D64EC6";
                bool xbox=name=="Microsoft.GamingApp";
                var folder=pkg.InstalledLocation?.Path;
                if(!mc && !xbox && !name.Contains("SolitaireCollection") &&
                    (string.IsNullOrEmpty(folder) || !File.Exists(Path.Combine(folder,"MicrosoftGame.config")))) continue;
                var entries=pkg.GetAppListEntriesAsync().AsTask().GetAwaiter().GetResult();
                foreach(var entry in entries) {
                    string title=entry.DisplayInfo.DisplayName;
                    if(xbox){Clients["xboxone"]=entry.AppUserModelId;break;}
                    if(string.IsNullOrWhiteSpace(title))continue;
                    if(mc && title.Contains("Launcher"))Clients["minecraft"]=entry.AppUserModelId;
                    var g=Match(mc?"minecraft":"xboxone",pkg.Id.FamilyName,title);
                    g.Installed=true;g.Target=entry.AppUserModelId;g.Folder=folder??"";
                    break;
                }
            } catch(Exception ex) when(ex is UnauthorizedAccessException or IOException or System.Runtime.InteropServices.COMException or InvalidOperationException){continue;}
        }
        if(Clients.TryGetValue("minecraft",out var exe) && exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
            var g=Get("minecraft_java","Minecraft Launcher","Installed on this PC");
            g.Installed=true;g.Target=exe;
        }
        Active.Add("windows");
    }
    void Installs() {
        foreach(var item in UninstallEntries()) {
            if(!Directory.Exists(item.location))continue;
            if(item.publisher.Contains("Blizzard") && item.name!="Battle.net" && !item.name.Contains("Public Test")){
                var code=item.key switch {
                    "Hearthstone"=>"WTCG","Heroes of the Storm"=>"Hero","Warcraft III"=>"W3",
                    "World of Warcraft"=>"WoW","World of Warcraft Classic Era"=>"WoWC",
                    "Overwatch"=>"Pro","Diablo III"=>"D3","Diablo IV"=>"Fen","Diablo II Resurrected"=>"OSI",
                    "StarCraft II"=>"S2","StarCraft"=>"S1",_=>""
                };
                if(code=="" && !File.Exists(item.icon))continue;
                var g=Get("bnet_"+(code==""?Slug(item.name):code),item.name,"Battle.net installation");
                g.Installed=true;g.Folder=item.location;g.Target=code;g.Developer="Blizzard Entertainment";
            }
            if(item.key.StartsWith("Uplay Install ") && item.key[14..].Num()>0){
                var g=Match("uplay",item.key[14..],item.name);
                g.Installed=true;g.Folder=item.location;g.Target=item.key[14..];
            }
        }
        foreach(var branch in new[]{@"SOFTWARE\WOW6432Node\",@"SOFTWARE\"}) {
            using(var gog=Registry.LocalMachine.OpenSubKey(branch+@"GOG.com\Games")) {
                foreach(var id in gog?.GetSubKeyNames()??[]) {
                    using var k=gog!.OpenSubKey(id);
                    string? folder=k?.GetValue("path") as string, exe=k?.GetValue("exe") as string;
                    if(!Directory.Exists(folder) || k?.GetValue("gameName") is not string name)continue;
                    var g=Match("gog",id,name);
                    g.Folder=folder;g.Installed=true;
                    string target=Path.Combine(folder,exe??"");
                    g.Target=target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && File.Exists(target)?target:"";
                }
            }
            using var ea=Registry.LocalMachine.OpenSubKey(branch+@"EA Games");
            foreach(var key in ea?.GetSubKeyNames()??[]) {
                using var k=ea!.OpenSubKey(key);
                var folder=k?.GetValue("Install Dir") as string;
                if(!Directory.Exists(folder) || Games.Values.Any(g=>g.Installed && string.Equals(g.Folder.TrimEnd('\\'),folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)))continue;
                var g=Match("origin",Slug(key),k?.GetValue("DisplayName") as string??key);
                g.Installed=true;g.Folder=folder;
                var file=Path.Combine(folder,"__Installer","installerdata.xml");
                if(!File.Exists(file))continue;
                var doc=System.Xml.Linq.XDocument.Load(file);
                var path=doc.Descendants().FirstOrDefault(x=>x.Name.LocalName=="filePath")?.Value.Replace("[INSTALLLOCATION]",folder+"\\");
                if(path!=null && path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && File.Exists(path))g.Target=path;
            }
        }
    }
}
