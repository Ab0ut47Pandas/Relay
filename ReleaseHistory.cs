using System.Globalization;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using static Relay.Files;

namespace Relay;

public record GameRelease(string Date,string Source,string Developer="",string Publisher="");
internal sealed class ReleaseHistory {
    public Dictionary<string,GameRelease> Index {get;set;}=[];
    public long Updated {get;set;}
    static string Cache=>Path.Combine(Home,"release-history.json.gz");
    public static ReleaseHistory Load()=>Read<ReleaseHistory>(Cache);
    static readonly Dictionary<string,string> Systems=new(StringComparer.OrdinalIgnoreCase){
        ["Windows"]="pc",["Nintendo Game Boy"]="GB",["Nintendo Game Boy Color"]="GBC",
        ["Nintendo Game Boy Advance"]="GBA",["Nintendo Entertainment System"]="NES",
        ["Super Nintendo Entertainment System"]="SNES",["Sega Master System"]="MS",["Sega Genesis"]="MD",
        ["Sega Game Gear"]="GG",["SNK Neo Geo Pocket"]="NGP",["SNK Neo Geo Pocket Color"]="NGC",
        ["SNK Neo Geo AES"]="NEOGEO",["Sony Playstation"]="PS",["Sony Playstation 2"]="PS2"
    };
    static readonly Regex Article=new(@"(?:^(?:the|a|an)\s+|,\s*(?:the|a|an)$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
    static string Key(string system,string title){
        var name=title.Trim().Normalize(NormalizationForm.FormD).ToLowerInvariant();
        return system+"|"+Slug(Article.Replace(name,"").Replace("&","and"));
    }
    public static GameRelease? UnixRelease(long seconds,string source){
        if(seconds<=0||seconds>4_102_444_800L)return null;
        var day=DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
        if(day.Date>DateTime.Today||day.Month==1&&day.Day==1&&day.TimeOfDay==TimeSpan.Zero)return null;
        return new(day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),source);
    }
    public GameRelease? Resolve(Game g,Preferences p){
        if(p.ReleaseDates.TryGetValue(g.Id,out var custom))return new(custom,"Your date");
        if(g.Software)return null;
        if(g.CatalogRelease!=null)return g.CatalogRelease;
        if(g.Source!="rom" && g.SteamRelease?.Source=="Original release · Steam")return g.SteamRelease;
        if(Index.Count>0){
            string system=g.Source=="rom"?g.Platform:"pc";
            if(Index.TryGetValue(Key(system,g.Title),out var match)){
                int year=int.Parse(match.Date[..4],CultureInfo.InvariantCulture);
                // Titles can refer to a reissue, an unrelated game or an unlicensed port.
                if((g.Year==0||Math.Abs(g.Year-year)<=2) &&
                    (g.SteamRelease==null || Math.Abs(int.Parse(g.SteamRelease.Date[..4],CultureInfo.InvariantCulture)-year)<=2))
                    return match;
            }
        }
        return g.SteamRelease;
    }
    public static ReleaseHistory Import(string path,CancellationToken cancel){
        using var zip=ZipFile.OpenRead(path);
        var entry=zip.GetEntry("Metadata.xml")??throw new InvalidDataException("No LaunchBox game database found.");
        if(entry.Length>1_500_000_000)throw new InvalidDataException("The game database is too large.");
        using var input=entry.Open();
        using var reader=XmlReader.Create(input,new XmlReaderSettings{
            DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1_500_000_000,IgnoreWhitespace=true
        });
        var dates=new ReleaseHistory{Updated=DateTimeOffset.UtcNow.ToUnixTimeSeconds()};
        var ambiguous=new HashSet<string>();
        var today=DateOnly.FromDateTime(DateTime.Today);
        while(reader.Read()){
            if(reader.NodeType!=XmlNodeType.Element||reader.Depth!=1)continue;
            if(reader.Name=="GameImage"&&dates.Index.Count>0)break;
            if(reader.Name!="Game")continue;
            cancel.ThrowIfCancellationRequested();
            using var row=reader.ReadSubtree();
            var game=XElement.Load(row,LoadOptions.None);
            string Field(string k)=>game.Element(k)?.Value.Trim()??"";
            if(!Systems.TryGetValue(Field("Platform"),out var platform)||Field("ReleaseType")!="Released")continue;
            string name=Field("Name"),date=Field("ReleaseDate");
            if(name.Length is 0 or >320 ||!DateOnly.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)
                || day.Year<1950 || day>today || date.EndsWith("-01-01") || date.EndsWith("-12-31"))continue;
            var key=Key(platform,name);
            if(ambiguous.Contains(key))continue;
            if(dates.Index.TryGetValue(key,out var other)&&other.Date!=date){
                dates.Index.Remove(key);ambiguous.Add(key);continue;
            }
            string Short(string k)=>Field(k).Length is >0 and <=110 ? Field(k):"";
            dates.Index[key]=new(date,"LaunchBox",Short("Developer"),Short("Publisher"));
        }
        if(dates.Index.Count<1000)throw new InvalidDataException("Incomplete game database. Existing dates kept.");
        cancel.ThrowIfCancellationRequested();
        Save(Cache,dates);
        return dates;
    }
    public static async Task<ReleaseHistory> Download(CancellationToken cancellation){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(TimeSpan.FromMinutes(10));
        string temp=Path.Combine(Home,"history-"+Guid.NewGuid().ToString("N")+".zip");
        try{
            using var client=new HttpClient{Timeout=TimeSpan.FromMinutes(10)};
            using var response=await client.GetAsync("https://gamesdb.launchbox-app.com/Metadata.zip",HttpCompletionOption.ResponseHeadersRead,limit.Token);
            response.EnsureSuccessStatusCode();
            await using(var input=await response.Content.ReadAsStreamAsync(limit.Token))
            await using(var output=File.Create(temp)){
                byte[] buf=new byte[81920];
                int n;
                while((n=await input.ReadAsync(buf,limit.Token))>0){
                    if(output.Length+n>256_000_000)throw new InvalidDataException("Metadata archive too large.");
                    await output.WriteAsync(buf.AsMemory(0,n),limit.Token);
                }
            }
            return await Task.Run(()=>Import(temp,limit.Token),limit.Token);
        }finally{File.Delete(temp);}
    }
}

internal sealed partial class Window {
    readonly CancellationTokenSource historyStop=new();
    bool historyBusy;
    async Task RefreshHistory(){
        if(historyBusy)return;
        historyBusy=true;
        try{
            var refreshed=await ReleaseHistory.Download(historyStop.Token);
            if(IsDisposed)return;
            library.History=refreshed;
            Send(library.View(prefs));
            Send(new{type="historyUpdated",ok=true});
        }catch(Exception ex){
            Log("Release history",ex);
            Send(new{type="historyUpdated",ok=false});
        }finally{historyBusy=false;}
    }
    void SetRelease(Game game,string value){
        if(value!="" && (!DateOnly.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)
            ||d.Year<1950 || d>DateOnly.FromDateTime(DateTime.Today)))throw new InvalidDataException("Choose a date between 1950 and today.");
        var previous=prefs.ReleaseDates;
        prefs.ReleaseDates=new(previous);
        if(value=="")prefs.ReleaseDates.Remove(game.Id);else prefs.ReleaseDates[game.Id]=value;
        try{if(!test)Save(Files.Settings,prefs);}catch{prefs.ReleaseDates=previous;throw;}
        Send(new{type="releaseUpdated",game.Id,release=library.History.Resolve(game,prefs)});
    }
}
