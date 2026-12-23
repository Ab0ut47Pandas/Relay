using System.Diagnostics;
using System.Text.Json.Serialization;
using System.Net.Http;
using System.Collections.Concurrent;
using Microsoft.Web.WebView2.Core;
using static Relay.Files;

namespace Relay;

public sealed class RomInfo {
    public string File {get;set;}="";
    public string Name {get;set;}="";
    public string System {get;set;}="";
    public string Genre {get;set;}="";
    public string Developer {get;set;}="";
    public int Year {get;set;}
    public string Edition {get;set;}="";
    public int Rank {get;set;}
    public string Box {get;set;}="";
    public string Cover {get;set;}="";
}

public sealed class RomCollection {
    public string Folder {get;set;}="";
    public string Emulator {get;set;}="";
    public string Pcsx2 {get;set;}="";
    [JsonIgnore] public bool HasPs2=>IsPcsx2(Pcsx2) && File.Exists(Pcsx2);
    public List<RomInfo> Games {get;set;}=[];
    [JsonIgnore] public Dictionary<string,string> Boxes {get;}=[];
    [JsonIgnore] public Dictionary<string,RomMedia> Media {get;}=[];
    [JsonIgnore] public RaState Ra {get;set;}=new();
    public static string GroupKey(string system,string title)=>"rom_"+Hash(system+"|"+title.ToUpperInvariant());
    [JsonIgnore] public Dictionary<string,(RomInfo info,Entry entry)> Index {get;}=[];
    public static string Catalog => Path.Combine(Home,"rom-library.json");
    static readonly Dictionary<string,(string Core,string Art)> Profiles=new(){
        ["GB"]=("gambatte","Nintendo_-_Game_Boy"),
        ["GBC"]=("gambatte","Nintendo_-_Game_Boy_Color"),
        ["GBA"]=("mgba","Nintendo_-_Game_Boy_Advance"),
        ["NES"]=("fceumm","Nintendo_-_Nintendo_Entertainment_System"),
        ["SNES"]=("snes9x","Nintendo_-_Super_Nintendo_Entertainment_System"),
        ["MD"]=("genesis_plus_gx","Sega_-_Mega_Drive_-_Genesis"),
        ["MS"]=("genesis_plus_gx","Sega_-_Master_System_-_Mark_III"),
        ["GG"]=("genesis_plus_gx","Sega_-_Game_Gear"),
        ["NGP"]=("mednafen_ngp","SNK_-_Neo_Geo_Pocket"),
        ["NGC"]=("mednafen_ngp","SNK_-_Neo_Geo_Pocket_Color"),
        ["NEOGEO"]=("fbneo","SNK_-_Neo_Geo"),
        ["PS"]=("pcsx_rearmed","Sony_-_PlayStation")
    };
    public static string Detect(string file) => Path.GetExtension(file).ToLowerInvariant() switch {
        ".gb"=>"GB",".gbc"=>"GBC",".gba"=>"GBA",".nes"=>"NES",".smc" or ".sfc"=>"SNES",
        ".bin" or ".md" or ".gen"=>"MD",".sms"=>"MS",".gg"=>"GG",".ngp"=>"NGP",".ngc"=>"NGC",".pbp"=>"PS",
        ".zip" when Path.GetFileName(Path.GetDirectoryName(file))?.Equals("NEOGEO",StringComparison.OrdinalIgnoreCase)==true=>"NEOGEO",
        _=>""
    };
    public static string Core(string platform)=>Profiles.TryGetValue(platform,out var pair) ? pair.Core:"";
    public static readonly IReadOnlyDictionary<string,string> CoreNames=Profiles.ToDictionary(p=>p.Key,p=>p.Value.Core);
    public static string? SetupLink(string key)=>key switch {
        "retroarch"=>"https://www.retroarch.com/platforms.html",
        "cores"=>"https://docs.libretro.com/guides/download-cores/",
        "pcsx2"=>"https://pcsx2.net/downloads/",
        _=>null
    };
    public static bool Retro(string exe)=>Path.GetFileName(exe).Equals("retroarch.exe",StringComparison.OrdinalIgnoreCase);
    public static bool IsPcsx2(string exe)=>Path.GetFileName(exe).Equals("pcsx2-qt.exe",StringComparison.OrdinalIgnoreCase);
    public static bool Ps2Image(string file)=>Path.GetExtension(file).ToLowerInvariant() is ".iso" or ".chd" or ".cso" or ".zso" or ".bin" or ".img" or ".mdf";
    public static string CorePath(string emulator,string platform) => Path.Combine(Path.GetDirectoryName(emulator)??"", "cores",Core(platform)+"_libretro.dll");
    public static ProcessStartInfo Start(Game game,Entry item) {
        if(!File.Exists(item.File))throw new FileNotFoundException("The game file is unavailable. Check the ROM folder.");
        if(IsPcsx2(item.Emulator)){
            var ps2=Launch.Exe(item.Emulator);
            foreach(var arg in new[]{"-nogui","-fullscreen","--",item.File})ps2.ArgumentList.Add(arg);
            return ps2;
        }
        if(!Retro(item.Emulator))return Launch.Exe(item.Emulator,item.File);
        var system=game.Platform!=""?game.Platform:Detect(item.File);
        var core=CorePath(item.Emulator,system);
        if(Core(system)==""||!File.Exists(core)) throw new InvalidOperationException("No matching RetroArch core. Change the emulator in Launch options.");
        var start=Launch.Exe(item.Emulator);
        start.ArgumentList.Add("-f");
        start.ArgumentList.Add("-L");
        start.ArgumentList.Add(core);
        start.ArgumentList.Add(item.File);
        return start;
    }
    public static RomCollection Load() {
        var catalog=Read<RomCollection>(Catalog);
        catalog.Ra=RaState.Load();
        if(!Path.IsPathFullyQualified(catalog.Folder)||!Path.IsPathFullyQualified(catalog.Emulator))return new(){Ra=catalog.Ra};
        var root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(catalog.Folder))+Path.DirectorySeparatorChar;
        var media=Read<Dictionary<string,RomMedia>>(Path.Combine(Home,"rom-media.json"));
        foreach(var info in catalog.Games) {
            if(!Profiles.TryGetValue(info.System,out var pair) || string.IsNullOrWhiteSpace(info.Name))continue;
            var full=Path.GetFullPath(info.File,root);
            if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase) || Detect(full)!=info.System)continue;
            var id="rom_"+Hash(full.ToUpperInvariant());
            catalog.Index[id]=(info,new Entry(full,catalog.Emulator,info.Name));
            if(media.GetValueOrDefault(info.System+"|"+info.Name) is RomMedia extra){
                catalog.Media[GroupKey(info.System,info.Name)]=extra;
                if(info.Cover=="" && info.Box=="" && extra.HasCover)info.Cover=extra.Cover;
            }
            if(info.Box.Length is >0 and <260 && info.Box.IndexOfAny(['\\','/'])==-1){
                var url=$"https://raw.githubusercontent.com/libretro-thumbnails/{pair.Art}/master/Named_Boxarts/{Uri.EscapeDataString(info.Box)}.png";
                var key="box-"+Hash(url)+".png";
                catalog.Boxes[key]=url;
                info.Cover=key;
            }
        }
        return catalog;
    }
}
public sealed partial class Library {
    [JsonIgnore] public RomCollection Roms {get;set;}=new();
    public Entry? LocalEntry(Preferences p,string id)=>p.Added.TryGetValue(id,out var added)?added : Roms.Index.TryGetValue(id,out var rec)?rec.entry:null;
    void AddLocal(string id,Entry item,RomInfo? meta,Dictionary<string,bool> exists){
        bool Found(string file){
            if(!exists.TryGetValue(file,out var ok))exists[file]=ok=File.Exists(file);
            return ok;
        }
        var g=Get(id,item.Name,meta==null?"Added by you":"Local ROM collection");
        g.Target=item.File;
        g.Folder=Path.GetDirectoryName(item.File)??"";
        if(g.Source=="rom"){
            g.Platform=RomCollection.IsPcsx2(item.Emulator)?"PS2":meta?.System??RomCollection.Detect(item.File);
            g.Group=meta==null?"rom_"+id:RomCollection.GroupKey(meta.System,meta.Name);
            g.Edition=meta?.Edition??"";
            g.Rank=meta?.Rank??0;
            g.Genre=meta?.Genre??"";
            g.Developer=meta?.Developer??"";
            g.Year=meta?.Year??0;
            g.Cover=meta?.Cover??"";
        }
        var f=new FileInfo(item.File);
        if(g.Source=="rom")Roms.Ra.Apply(g,f);
        g.Installed=f.Exists && (item.Emulator=="" || (Found(item.Emulator) &&
            (!RomCollection.Retro(item.Emulator) || Found(RomCollection.CorePath(item.Emulator,g.Platform)))));
        if(f.Exists) g.Size=f.Length;
    }
}

// Box-art requests can only resolve to filenames in the local index. No ROM data goes online.
internal sealed partial class Window {
    static readonly HttpClient boxHttp=new(new HttpClientHandler{AllowAutoRedirect=false}) {
        Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=8_000_000
    };
    static readonly SemaphoreSlim slots=new(4);
    readonly ConcurrentDictionary<string,Task<byte[]?>> fetching=new();
    static async Task<byte[]?> BoxBytes(string name,string url){
        var dest=Path.Combine(Art,name);
        await slots.WaitAsync().ConfigureAwait(false);
        try {
            if(File.Exists(dest))return await File.ReadAllBytesAsync(dest).ConfigureAwait(false);
            byte[] bytes=await boxHttp.GetByteArrayAsync(url).ConfigureAwait(false);
            if(bytes.Length<16||!bytes.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))return null;
            await File.WriteAllBytesAsync(dest+".part",bytes).ConfigureAwait(false);
            File.Move(dest+".part",dest,true);
            return bytes;
        }catch(Exception){return null;}
        finally{slots.Release();}
    }
    void BoxRequests(CoreWebView2 core,CoreWebView2Environment env){
        const string origin="https://box.relay.invalid/";
        core.AddWebResourceRequestedFilter(origin+"*",CoreWebView2WebResourceContext.Image);
        core.WebResourceRequested+=async (_,ev)=>{
            if(!ev.Request.Uri.StartsWith(origin,StringComparison.Ordinal))return;
            var key=ev.Request.Uri[origin.Length..];
            if(!library.Roms.Boxes.TryGetValue(key,out var url)){
                ev.Response=env.CreateWebResourceResponse(null,404,"Missing","");return;
            }
            var wait=ev.GetDeferral();
            try {
                var bytes=await fetching.GetOrAdd(key,_=>BoxBytes(key,url));
                fetching.TryRemove(key,out var completed);
                if(!IsDisposed)ev.Response=bytes==null ? env.CreateWebResourceResponse(null,404,"Missing",""):
                    env.CreateWebResourceResponse(new MemoryStream(bytes),200,"OK","Content-Type: image/png\r\nCache-Control: private, max-age=2592000");
            }catch(Exception ex){if(!IsDisposed)Log("Cover",ex);}
            finally{try{wait.Complete();}catch(Exception){}}
        };
    }
}

