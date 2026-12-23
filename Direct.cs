using System.Text.RegularExpressions;

namespace Relay;

// Only suggest existing files from the selected install folder. Selection does not start a game.
internal static class Direct {
    static readonly Regex Utility=new(@"(?:crash|error|sdkmdns|^pers\.exe$|redist|vcredist|reporter|install|unins|helper|service|setup|unrealcef|updat|bootstrap|anti.?cheat|eaclauncher|prelaunch|launcher|config|createdump|diagnostic|benchmark|support|register|server|editor|unins|uninstall|dotnet|prereq|modkit)",RegexOptions.IgnoreCase);
    static readonly string[] Locations=["",@"bin",@"bin\x64",@"bin\x64_dx12",@"bin\win64",@"bin64",@"x64",@"Binaries",@"Binaries\Win64",@"Retail",@"_retail_",@"_retail_\x86_64",@"_classic_era_"];
    public static string[] Options(Game g) {
        if(g.Source is "local" or "rom" or "xboxone" or "minecraft" || !Directory.Exists(g.Folder))return [];
        try {
            var paths=new List<string>();
            foreach(var path in Locations) {
                string dir=Path.Combine(g.Folder,path);
                if(!Directory.Exists(dir))continue;
                var files=Directory.GetFiles(dir,"*.exe");
                if(path=="" && files.Any(f=>Path.GetFileName(f).Contains("anticheat",StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).StartsWith("EACLauncher",StringComparison.OrdinalIgnoreCase)))return [];
                foreach(var file in files){
                    var name=Path.GetFileName(file);
                    if(Utility.IsMatch(name) || !name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))continue;
                    if(g.Source=="bnet" && (g.Target=="WoWC" && path!="_classic_era_" || g.Target=="WoW" && path!="_retail_"))continue;
                    paths.Add(file);
                }
            }
            if(paths.Count==0 && g.Source=="steam"){
                foreach(var folder in Directory.EnumerateDirectories(g.Folder).Take(80)){
                    var directory=new DirectoryInfo(folder);
                    if(directory.Attributes.HasFlag(FileAttributes.ReparsePoint) || Utility.IsMatch(directory.Name))continue;
                    var file=Path.Combine(folder,directory.Name+".exe");
                    if(File.Exists(file))paths.Add(file);
                }
            }
            return paths.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f=>f).Take(6).ToArray();
        }catch(Exception ex){Files.Log("Looking for executable",ex);return [];}
    }
}

