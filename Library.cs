using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Relay;

public record Award(string Name, string Description, bool Earned, long Time, string Icon = "", double Rarity = 0, bool Hidden = false);
public record Contact(string Id, string Name, string Avatar);
public record Entry(string File, string Emulator = "", string Name = "");
public sealed class Game {
    public string Id { get; set; } = "";
    [JsonIgnore] public string Source => Id.Split('_',2)[0];
    [JsonIgnore] public string Key => Id.Split('_',2).Last();
    public string Title { get; set; } = "";
    public string Group { get; set; } = "";
    public string Genre { get; set; } = "";
    public string Platform {get;set;}="";
    public string Edition {get;set;}="";
    public int Rank {get;set;}
    public int Year {get;set;}
    public GameRelease? CatalogRelease {get;set;}
    public GameRelease? SteamRelease {get;set;}
    public string Developer { get; set; } = "";
    public string Info { get; set; } = "";
    public string Cover { get; set; } = "";
    public string Hero { get; set; } = "";
    public string Folder { get; set; } = "";
    public string Target { get; set; } = "";
    public string Origin { get; set; } = "";
    public bool Installed { get; set; }
    public bool Software { get; set; }
    public long Size { get; set; }
    public long Minutes { get; set; }
    public long Last { get; set; }
    public List<Award> Awards { get; set; } = [];
    public string StatsFrom { get; set; } = "";
    public int Total { get; set; }
    public int Unlocked { get; set; }
    [JsonIgnore] public int RetroId {get;set;}
    [JsonIgnore] public bool RetroIndexed {get;set;}
    [JsonIgnore] internal FamilyBadge? Shared {get;set;}
    [JsonIgnore] internal bool FamilyOnly {get;set;}
    public void Progress(string source, List<Award> list, int total = 0, int unlocked = 0) {
        if (list.Count == 0 && total == 0) return;
        Awards = list;
        Total = Math.Max(total,list.Count);
        Unlocked = total > 0 ? unlocked : list.Count(a=>a.Earned);
        StatsFrom = source;
    }
}
public sealed class Preferences {
    public string Theme {get;set;}="volt";
    public Dictionary<string,string> ReleaseDates {get;set;}=[];
    public string Density {get;set;}="normal";
    public Dictionary<string,TitlePlan> Plans {get;set;}=[];
    public List<SavedView> Views {get;set;}=[];
    public bool DisableRomOverlay {get;set;}
    public HashSet<string> DirectLaunch {get;set;}=[];
    public List<string> InstallQueue {get;set;}=[];
    public HashSet<string> RemovedRoms {get;set;}=[];
    public HashSet<string> Favorites { get; set; } = [];
    public Dictionary<string,Entry> Added { get; set; } = [];
    public Dictionary<string,string> Overrides { get; set; } = [];
    public Dictionary<string,string> Covers { get; set; } = [];
    public Dictionary<string,string> Manuals { get; set; } = [];
    public Dictionary<string,long> Launched { get; set; } = [];
    public HashSet<string> Verified { get; set; } = [];
    public string Layout { get; set; } = "grid";
    public string Sort { get; set; } = "Recent";
}
public static class Files {
    public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RelayLibrary");
    public static string Art => Path.Combine(Home,"art");
    public static string Data => Path.Combine(Home,"catalog.json.gz");
    public static string Settings => Path.Combine(Home,"preferences.json");
    public static JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };
    public static string Str(this JsonElement j,string key) => j.ValueKind==JsonValueKind.Object && j.TryGetProperty(key,out var p) ? p.ToString() : "";
    public static long Num(this string? s) => long.TryParse(s,out var n) ? n : 0;
    public static long Unix(string s) => DateTimeOffset.TryParse(s,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out var t) ? t.ToUnixTimeSeconds() : 0;
    public static string Reg(string key,string value) {
        try { return (Registry.GetValue(key,value,null) as string ?? "").Trim('"').Replace('/','\\'); } catch {return "";}
    }
    public static string Slug(string value) => Regex.Replace(value.ToLowerInvariant().Replace("(tm)","").Replace("™","").Replace("®",""),@"[^\p{L}\d]","");
    public static string Hash(string value) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)))[..24];
    public static string Text(string path) {
        using var file = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        using var r = new StreamReader(file);
        return r.ReadToEnd();
    }
    public static string Keep(string? path) {
        if(string.IsNullOrWhiteSpace(path)) return "";
        try {
            var file = new FileInfo(path);
            if(!file.Exists || file.Length > 16_000_000 || file.Length < 8) return "";
            var ext = file.Extension.ToLowerInvariant();
            if(ext=="") ext=".jpg";
            if(ext is not (".jpg" or ".jpeg" or ".png" or ".webp")) return "";
            var name = Hash(path+"|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks)+ext;
            var dest = Path.Combine(Art,name);
            if(!File.Exists(dest)) File.Copy(path,dest);
            return name;
        } catch {return "";}
    }
    public static void Save<T>(string path,T value) {
        var tmp = path+".new";
        using(var f=File.Create(tmp)) {
            if(path.EndsWith(".gz")) {
                using var zip = new GZipStream(f,CompressionLevel.Fastest);
                JsonSerializer.Serialize(zip,value,Json);
            } else JsonSerializer.Serialize(f,value,Json);
        }
        if(File.Exists(path)) File.Replace(tmp,path,path+".bak",true);
        else File.Move(tmp,path);
    }
    public static T Read<T>(string path) where T:new() {
        foreach(var file in new []{path,path+".bak"}) {
            if(!File.Exists(file)) continue;
            try {
                using var f=File.OpenRead(file);
                using Stream input=path.EndsWith(".gz") ? new GZipStream(f,CompressionMode.Decompress): f;
                return JsonSerializer.Deserialize<T>(input,Json) ?? new();
            } catch(Exception ex) {Log("Reading "+Path.GetFileName(file),ex);}
        }
        return new();
    }
    public static void Log(string area, Exception e) {
        try { File.AppendAllText(Path.Combine(Home,"relay.log"),$"{DateTime.Now:s} {area} {e.GetType().Name} {e.Message}\n"); } catch {}
    }
}
public sealed partial class Library {
    [JsonIgnore] internal ReleaseHistory History=new();
    public Dictionary<string,Game> Games {get;set;} = [];
    public List<Contact> Friends {get;set;} = [];
    public string Username {get;set;} = "";
    public string Avatar {get;set;} = "";
    public string SteamAccount {get;set;} = "";
    public long Scanned {get;set;}
    [JsonIgnore] public List<string> Warnings = [];
    [JsonIgnore] public Dictionary<string,string> Clients = [];
    [JsonIgnore] public HashSet<string> Active = [];
    [JsonIgnore] public HashSet<string> Seen = [];
    public Game Get(string id,string title,string origin) {
        if(!Games.TryGetValue(id,out var g)) Games[id]=g=new Game{Id=id};
        if(title.Length>0) g.Title=title;
        g.Origin=origin;
        g.FamilyOnly=false;
        Seen.Add(id);
        return g;
    }
    public void SaveSnapshot(string? destination=null) {
        var records=Games.Where(pair=>!pair.Value.FamilyOnly && pair.Value.Source is not ("local" or "rom")).ToDictionary();
        var snapshot=(Library)MemberwiseClone();
        snapshot.Games=records;
        Files.Save(destination??Files.Data,snapshot);
    }
    public static Library Scan(bool persist=true) {
        Directory.CreateDirectory(Files.Art);
        var lib=Files.Read<Library>(Files.Data);
        // Early snapshots placed borrowed entries in the permanent catalog. Rebuild them
        // exclusively from the active family's snapshot, with installs and history taking priority.
        foreach(var id in lib.Games.Values.Where(g=>g.Source=="steam" && g.Origin=="Steam Families").Select(g=>g.Id).ToArray())
            lib.Games.Remove(id);
        foreach(var game in lib.Games.Values) game.Installed=false;
        void Run(string name,Action scan) {
            try {scan();} catch(Exception ex) {lib.Warnings.Add(name+" could not be refreshed. Saved entries are still available.");Files.Log(name,ex);}
        }
        Run("Release dates",()=>lib.History=ReleaseHistory.Load());
        Run("ROM collection",()=>lib.Roms=RomCollection.Load());
        Run("Launchers",lib.FindClients);
        Run("GOG Galaxy",lib.Galaxy);
        Run("Steam",lib.Steam);
        Run("Epic library",()=>lib.EpicCache(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"com.epicgames.eglv2\cache\prod\account")));
        Run("Epic Games",lib.Epic);
        Run("Windows games",lib.Windows);
        Run("Installed games",lib.Installs);
        lib.Scanned=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if(persist)try { lib.SaveSnapshot(); } catch(Exception e){Files.Log("Saving",e);lib.Warnings.Add("Could not update your local copy.");}
        return lib;
    }
    public void Local(Preferences p) {
        foreach(var id in Games.Values.Where(g=>g.Source is "rom" or "local").Select(g=>g.Id).ToArray()) Games.Remove(id);
        var exists=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        foreach(var (id,row) in Roms.Index){
            if(!p.RemovedRoms.Contains(id))AddLocal(id,p.Added.GetValueOrDefault(id,row.entry),row.info,exists);
        }
        foreach(var (id,item) in p.Added)if(!Roms.Index.ContainsKey(id))AddLocal(id,item,null,exists);
    }
    public static string Method(Game g,Preferences p) {
        if(p.Overrides.ContainsKey(g.Id)) return "Custom EXE";
        if(!g.Installed) return "Library only";
        return g.Source switch {
            "rom"=>"Emulator", "local"=>"Direct", "xboxone"=>"Windows app",
            "gog" when g.Target!=""=>"Direct", "minecraft" when g.Target.Contains('!')=>"Windows app",
            "origin" when g.Target!=""=>"Direct EXE", _=>"Client"
        };
    }
    public object View(Preferences p) {
        Local(p);
        var games=Games.Values.Select(g=>new {
            g.Id,g.Title,g.Source,g.Group,g.Genre,g.Developer,g.Minutes,g.Size,g.Platform,g.Edition,g.Rank,g.Year,g.RetroId,g.Shared,
            release=History.Resolve(g,p),
            historyTopic=HistoryVideos.Topic(g),
            hasManual=g.Source=="rom" && (p.Manuals.ContainsKey(g.Group) || Roms.Media.GetValueOrDefault(g.Group)?.Manual!=null),
            last=Math.Max(g.Last,p.Launched.GetValueOrDefault(g.Id)),
            installed=g.Installed || (p.Overrides.TryGetValue(g.Id,out var file) && File.Exists(file)),
            steamInput=SteamInput.Supported(g),
            noOverlay=p.DirectLaunch.Contains(g.Id),
            route=InstallRoutes.Eligible(g)?InstallRoutes.ActionFor(this,g):null,
            hasExe=g.Installed && Direct.Options(g).Length>0,
            g.Software,cover=p.Covers.GetValueOrDefault(g.Id,g.Cover),g.Hero,g.Unlocked,g.Total,
            method=Method(g,p),saved=!Seen.Contains(g.Id),verified=p.Verified.Contains(g.Id)
        }).ToArray();
        var recent=Games.Values.Where(g=>g.Awards.Count>0).DistinctBy(g=>g.RetroId>0?"ra:"+g.RetroId:g.Id)
            .SelectMany(g=>g.Awards.Where(a=>a.Time>0 && a.Earned).Select(a=>new {g.Id,a.Name,a.Icon,a.Time})).OrderByDescending(a=>a.Time).Take(30);
        var romOverlay=new {available=SteamRomOverlay.Find()!=0,disabled=p.DisableRomOverlay};
        return new {type="state",historyUpdated=History.Updated,romOverlay,steamFamily=FamilySummary(),ra=Roms.Ra.Summary(Games.Values),romCores=RomCollection.CoreNames,romFolder=Directory.Exists(Roms.Folder),ps2=Roms.HasPs2,games,recent,Friends,Username,Avatar,Scanned,clients=Clients.Keys,active=Active,warnings=Warnings,p.Favorites,p.Layout,p.Sort,p.InstallQueue,p.Theme,p.Density,p.Plans,p.Views};
    }
}


