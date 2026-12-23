using System.Diagnostics;
using System.Text.RegularExpressions;
using static Relay.Files;
namespace Relay;

internal static class Launch {
    public static ProcessStartInfo External(string address) => new(address){UseShellExecute=true};
    public static ProcessStartInfo Exe(string path,string argument="") {
        if(!File.Exists(path) || !Path.IsPathFullyQualified(path) || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("Can't find the executable. Pick it again in launch options.");
        var result=new ProcessStartInfo(path){WorkingDirectory=Path.GetDirectoryName(path)!,UseShellExecute=false};
        if(argument!="")result.ArgumentList.Add(argument);
        return result;
    }
    static ProcessStartInfo WindowsApp(string name) {
        if(!Regex.IsMatch(name,@"^[\w.-]+![\w.-]+$"))throw new InvalidDataException("Windows app unavailable.");
        var info=Exe(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"));
        info.ArgumentList.Add(@"shell:AppsFolder\"+name);
        return info;
    }
    public static ProcessStartInfo Client(Library lib,string id,string args="") {
        if(!lib.Clients.TryGetValue(id,out string? file))throw new InvalidOperationException("This client isn't installed. Choose an executable or visit the store.");
        return file.Contains('!') && !file.EndsWith(".exe")?WindowsApp(file):Exe(file,args);
    }
    public static ProcessStartInfo Plan(Library lib,Preferences p,Game g){
        if(p.Overrides.TryGetValue(g.Id,out var exe)) return Exe(exe);
        if(!g.Installed)throw new InvalidOperationException("No installation found. Choose an executable or open the store.");
        var id=Uri.EscapeDataString(g.Key);
        return g.Source switch {
            "local"=>Exe(g.Target),
            "rom"=>RomCollection.Start(g,lib.LocalEntry(p,g.Id)??throw new InvalidOperationException("Missing ROM entry.")),
            "xboxone"=>WindowsApp(g.Target),
            "minecraft" when g.Target.Contains('!')=>WindowsApp(g.Target),
            "gog" or "origin" when g.Target!=""=>Exe(g.Target),
            "steam" when g.Key.Num()>0=>External($"steam://rungameid/{id}"),
            "uplay" when g.Target.Num()>0=>External($"uplay://launch/{g.Target}/0"),
            "epic"=>External($"com.epicgames.launcher://apps/{Uri.EscapeDataString(g.Folder)}?action=launch&silent=true"),
            "bnet" when g.Target!=""=>Client(lib,"bnet","--exec=launch "+g.Target),
            _=>Client(lib,g.Source)
        };
    }
    public static string Store(string source,string q) {
        string term=Uri.EscapeDataString(q.Trim());
        return source switch{
            "steam"=>"https://store.steampowered.com/"+(term==""?"":"search/?term="+term),
            "gog"=>"https://www.gog.com/en/"+(term==""?"":"games?query="+term),
            "epic"=>"https://store.epicgames.com/en-US/"+(term==""?"":"browse?q="+term),
            "xboxone"=>"https://www.xbox.com/en-US/"+(term==""?"games":"search?q="+term),
            "microsoft"=>"https://apps.microsoft.com/"+(term==""?"games":"search?query="+term),
            "origin"=>"https://www.ea.com/games"+(term==""?"":"/library"),
            "uplay"=>"https://store.ubisoft.com/us/"+(term==""?"":"search?q="+term),
            "bnet"=>"https://us.shop.battle.net/en-us",
            "minecraft"=>"https://www.minecraft.net/en-us/store/minecraft-java-bedrock-edition-pc",
            _=>throw new ArgumentException("Unknown store.")
        };
    }
    public static string Store(Game g) => g.Source=="steam" && g.Key.Num()>0 ?
        "https://store.steampowered.com/app/"+g.Key+"/" : Store(g.Source,g.Title);
    public static string Account(string key)=>key switch {
        "gog"=>"https://www.gog.com/en/account",
        "steam"=>"https://steamcommunity.com/my/friends/",
        "xboxone"=>"https://www.xbox.com/en-US/play/user",
        "bnet"=>"https://account.battle.net/games",
        "origin"=>"https://myaccount.ea.com/",
        "epic"=>"https://www.epicgames.com/account/personal",
        "uplay"=>"https://account.ubisoft.com/",
        "minecraft"=>"https://www.minecraft.net/en-us/msaprofile",
        _=>throw new ArgumentException("Unknown account.")
    };
}
