using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text;
using static Relay.Files;

namespace Relay;

// Only public-facing display fields from the client caches are kept in the catalog.
internal sealed class KV : Dictionary<string,KV> {
    internal KV(string value="") : base(StringComparer.OrdinalIgnoreCase){ V=value; }
    public readonly string V;
    public KV At(string key)=>TryGetValue(key,out var value)? value : Empty;
    public string S(string key)=>At(key).V;
    static readonly KV Empty = new();
    static readonly Regex Tokens = new("""//[^\r\n]*|"(?:\\.|[^"\\])*"|[{}]|[^\s{}"]+""",RegexOptions.Compiled);
    public static KV Parse(string file) {
        using var matches=Tokens.Matches(Text(file)).Cast<Match>().Where(m=>!m.Value.StartsWith("//")).GetEnumerator();
        string Unquote(string s) => s.StartsWith('"') && s.Length>=2 ? s[1..^1].Replace("\\\\","\\").Replace("\\\"","\""):s;
        KV Read(int level) {
            if(level>48)throw new InvalidDataException();
            var result=new KV();
            while(matches.MoveNext()) {
                var key=matches.Current.Value;
                if(key=="}" || !matches.MoveNext())break;
                string value=matches.Current.Value;
                result[Unquote(key)]=value=="{"? Read(level+1) : new(Unquote(value));
            }
            return result;
        }
        return Read(0);
    }
    public static KV Binary(string path) {
        byte[] bytes=File.ReadAllBytes(path);
        int pos=0;
        string Z(){
            int end=Array.IndexOf(bytes,(byte)0,pos);
            if(end<0) throw new InvalidDataException();
            string s=Encoding.UTF8.GetString(bytes,pos,end-pos);pos=end+1;return s;
        }
        KV Read(int level){
            if(level>32)throw new InvalidDataException();
            var node=new KV();
            while(pos<bytes.Length) {
                byte t=bytes[pos++];
                if(t==8)break;
                string k=Z();
                if(t==0)node[k]=Read(level+1);
                else if(t==1)node[k]=new(Z());
                else if(t is 2 or 3 or 4 or 6){node[k]=new(BitConverter.ToUInt32(bytes,pos).ToString());pos+=4;}
                else if(t is 7 or 10){node[k]=new(BitConverter.ToUInt64(bytes,pos).ToString());pos+=8;}
                else throw new InvalidDataException("Unknown VDF type.");
            }
            return node;
        }
        return Read(0);
    }
}

public sealed partial class Library {
    static string SteamRoot => Reg(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath");
    // Read dated fields only from the common block, not nested branches or depot manifests.
    static Dictionary<string,(string name,string type,GameRelease? release)> AppNames(string dir) {
        Dictionary<string,(string,string,GameRelease?)> result=[];
        if(!Directory.Exists(dir))return result;
        foreach(var file in Directory.EnumerateFiles(dir,"appinfo_*.vdf")){
            try {
                byte[] b=File.ReadAllBytes(file);
                int Int(int i)=>BitConverter.ToInt32(b,i);
                if(Int(0)!=0x0756442a || Int(4)!=1) continue;
                int size=Int(20),start=44+size+Int(28);
                if(size<0 || Int(16)*80!=size || start<44 || start>b.Length) continue;
                string[] keys=Encoding.UTF8.GetString(b,44+size,Int(28)).Split('\0');
                for(int i=44;i<44+size;i+=80) {
                    int pos=start+Int(i+4)+20,end=start+Int(i+4)+Int(i+8);
                    if(pos<start || end>b.Length || pos+24>end) continue;
                    if(b[pos]!=0 || b[pos+5]!=2 || b[pos+14]!=0)continue;
                    pos+=19;
                    string name="",type="";
                    int depth=0,original=0,store=0;
                    while(pos<end){
                        byte tag=b[pos++];
                        if(tag==8){if(depth==0)break;depth--;continue;}
                        if(pos+4>end)break;
                        int k=Int(pos);pos+=4;
                        if(k<0||k>=keys.Length)break;
                        if(tag==0){depth++;continue;}
                        if(tag is 2 or 3 or 4 or 6){
                            if(pos+4>end)break;
                            if(depth==0 && tag==2){
                                if(keys[k]=="original_release_date")original=Int(pos);
                                if(keys[k]=="steam_release_date")store=Int(pos);
                            }
                            pos+=4;continue;
                        }
                        if(tag is 7 or 10){pos+=8;continue;}
                        if(tag!=1)break;
                        int z=Array.IndexOf(b,(byte)0,pos,end-pos);
                        if(z<0)break;
                        if(depth==0&&keys[k]=="name")name=Encoding.UTF8.GetString(b,pos,z-pos);
                        if(depth==0&&keys[k]=="type")type=Encoding.UTF8.GetString(b,pos,z-pos);
                        pos=z+1;
                    }
                    if(name!="")result[Int(i).ToString()]=(name,type,
                        ReleaseHistory.UnixRelease(original,"Original release · Steam")??ReleaseHistory.UnixRelease(store,"Steam store"));
                }
            } catch(Exception ex) { Log("Steam app names",ex); }
        }
        return result;
    }
    public void Steam() {
        var root=SteamRoot;
        if(string.IsNullOrEmpty(root) || !Directory.Exists(root))return;
        var cache=Path.Combine(root,"appcache");
        var names=AppNames(Path.Combine(cache,"appinfo"));
        var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase){root};
        var folders=Path.Combine(root,"steamapps","libraryfolders.vdf");
        if(File.Exists(folders)) foreach(var item in KV.Parse(folders).At("libraryfolders").Values) if(item.S("path")!="")dirs.Add(item.S("path"));
        foreach(var dir in dirs) {
            var apps=Path.Combine(dir,"steamapps");
            if(!Directory.Exists(apps))continue;
            foreach(var path in Directory.EnumerateFiles(apps,"appmanifest_*.acf")) {
                var m=KV.Parse(path).At("AppState");
                var id=m.S("appid");
                if(id.Num()<=0 || id=="228980" || m.S("name")=="" || (m.S("StateFlags").Num()&4)==0)continue;
                var folder=Path.Combine(apps,"common",m.S("installdir"));
                if(!Directory.Exists(folder))continue;
                var g=Get("steam_"+id,m.S("name"),"Steam manifest");
                g.Installed=true;g.Folder=folder;g.Size=m.S("SizeOnDisk").Num();
                g.Last=Math.Max(g.Last,m.S("LastPlayed").Num());
                g.Software=names.TryGetValue(id,out var item) && item.type is "Application" or "Tool" or "Music";
            }
        }
        var userdata=Path.Combine(root,"userdata");
        var configs=Directory.Exists(userdata)?Directory.GetDirectories(userdata).Where(p=>Path.GetFileName(p).Num()>0 && File.Exists(Path.Combine(p,"config","localconfig.vdf"))).OrderByDescending(p=>File.GetLastWriteTimeUtc(Path.Combine(p,"config","localconfig.vdf"))).ToArray():[];
        var active=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",0)?.ToString();
        string? account=configs.FirstOrDefault(p=>Path.GetFileName(p)==active) ?? configs.FirstOrDefault();
        if(account==null) return;
        string user=Path.GetFileName(account);
        var conf=Path.Combine(account,"config");
        var config=KV.Parse(Path.Combine(conf,"localconfig.vdf")).At("UserLocalConfigStore");
        SteamAccount=(76561197960265728L+user.Num()).ToString();
        var friends=config.At("friends");
        var appsPlayed=config.At("Software").At("Valve").At("Steam").At("apps");
        if(friends.Count>0) {
            Friends.Clear();
            Username=friends.S("PersonaName");
            foreach(var (id,entry) in friends) {
                if(id.Num()<=0 || id.Num()>uint.MaxValue || entry.S("name")=="")continue;
                string pic="",hash=entry.S("avatar");
                if(Regex.IsMatch(hash,@"^[a-f0-9]{40}$")){
                    var stem=Path.Combine(cache,"avatarcache",hash[..2],hash);
                    pic=Keep(File.Exists(stem+"_medium.jpg")?stem+"_medium.jpg":stem+".jpg");
                }
                if(id==user) Avatar=pic;
                else Friends.Add(new((76561197960265728L+id.Num()).ToString(),entry.S("name"),pic));
            }
        }
        foreach(var (id,record) in appsPlayed) {
            if(id.Num()<=0 || record.S("Playtime").Num()<=0)continue;
            if(!Games.TryGetValue("steam_"+id,out var g)) {
                if(!names.TryGetValue(id,out var meta) || meta.type.ToLowerInvariant() is not ("game" or "demo" or "application" or "mod" or "beta"))continue;
                g=Get("steam_"+id,meta.name,"Steam play history");
                g.Software=meta.type.Equals("Application",StringComparison.OrdinalIgnoreCase);
            }
            Seen.Add(g.Id);
            g.Minutes=record.S("Playtime").Num();
            g.Last=Math.Max(g.Last,record.S("LastPlayed").Num());
        }
        LoadFamily(config.At("FamilyGroup"),user==active);
        int failed=0;
        foreach(var g in Games.Values.Where(x=>x.Source=="steam" && x.Key.Num()>0)) {
            var id=g.Key;
            if(names.TryGetValue(id,out var details))g.SteamRelease=details.release;
            var dir=Path.Combine(cache,"librarycache",id);
            if(Directory.Exists(dir)) {
                string[] jpg=Directory.GetFiles(dir,"*.jpg",SearchOption.AllDirectories);
                string pic=Keep(jpg.FirstOrDefault(f=>Path.GetFileName(f) is "library_capsule.jpg" or "library_600x900.jpg"));
                string hero=Keep(jpg.FirstOrDefault(f=>Path.GetFileName(f)=="library_hero.jpg"));
                if(pic!="")g.Cover=pic;
                if(hero!="")g.Hero=hero;
            }
            try {SteamAwards(g,user,conf,cache);} catch(Exception ex){ if(failed++<3) Log("Steam stats "+id,ex); }
        }
        if(failed>0)Warnings.Add($"{failed} Steam achievement files could not be read.");
        Active.Add("steam");
    }
    static void SteamAwards(Game g,string user,string config,string cache) {
        var id=g.Key;
        var path=Path.Combine(config,"librarycache",id+".json");
        int total=0,earned=0;
        Dictionary<string,Award> partials=new(StringComparer.OrdinalIgnoreCase);
        if(File.Exists(path)){
            using var json=JsonDocument.Parse(Text(path));
            foreach(var pair in json.RootElement.EnumerateArray()){
                if(!pair[1].TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Object)continue;
                if(pair[0].GetString()=="descriptions" && g.Info.Length==0)
                    g.Info=System.Net.WebUtility.HtmlDecode(Regex.Replace(data.Str("strSnippet"),"<[^>]+>",""));
                if(pair[0].GetString()!="achievements")continue;
                total=(int)data.Str("nTotal").Num();earned=(int)data.Str("nAchieved").Num();
                foreach(var prop in data.EnumerateObject().Where(p=>p.Value.ValueKind==JsonValueKind.Array))
                    foreach(var item in prop.Value.EnumerateArray()) {
                        string key=item.Str("strID");
                        if(key=="")continue;
                        var url=item.Str("strImage");
                        partials[key]=new(item.Str("strName"),item.Str("strDescription"),item.Str("bAchieved")=="True",item.Str("rtUnlocked").Num(),
                            url.StartsWith("https://shared.steamstatic.com/")?url:"",double.TryParse(item.Str("flAchieved"),out var num)?num:0,item.Str("bHidden")=="True");
                    }
            }
        }
        var schema=Path.Combine(cache,"stats","UserGameStatsSchema_"+id+".bin");
        var stats=Path.Combine(cache,"stats",$"UserGameStats_{user}_{id}.bin");
        List<Award> all=[];
        if(File.Exists(schema) && File.Exists(stats)){
            var state=KV.Binary(stats).At("cache");
            var defs=KV.Binary(schema).At(id).At("stats");
            foreach(var (index,set) in defs) {
                var group=state.At(index);
                long value=group.S("data").Num();
                foreach(var (bit,def) in set.At("bits")){
                    if(!int.TryParse(bit,out var n) || n<0 || n>31)continue;
                    var title=def.At("display");
                    string label=title.At("name").S("english");
                    if(label=="")label=title.S("name");
                    if(label=="")label=def.S("name");
                    if(label=="")continue;
                    var icon=title.S("icon");
                    string url="";
                    if(Regex.IsMatch(icon,@"^[a-fA-F0-9]{40}\.(?:jpg|png)$")) {
                        url=Keep(Path.Combine(cache,"achievementscache",id,Path.GetFileNameWithoutExtension(icon)));
                        if(url=="")url=$"https://shared.steamstatic.com/community_assets/images/apps/{id}/{icon}";
                    }
                    bool unlocked=(value & (1L<<n))!=0;
                    long stamp=unlocked ? group.At("AchievementTimes").S(bit).Num():0;
                    var item=partials.GetValueOrDefault(def.S("name"));
                    string description=title.At("desc").S("english");
                    all.Add(new(label,description!=""?description:title.S("desc"),unlocked,stamp,url,item?.Rarity??0,title.S("hidden")=="1"));
                }
            }
        }
        if(all.Count>0)g.Progress("Steam stats",all);
        else if(total>0 && (g.Awards.Count==0 || partials.Count==total || earned>g.Unlocked))
            g.Progress("Steam highlights",partials.Values.ToList(),total,earned);
    }
}

