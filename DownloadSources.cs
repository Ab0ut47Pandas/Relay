using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Relay.Files;

namespace Relay;

// A launcher job is a read-only observation, never a Relay install request.
internal sealed record Transfer(string Key,string Source,string Game,string Title,string State,
    long Done=0,long Total=0,long Time=0,long Speed=0,string Kind="",
    bool CanPause=false,bool CanResume=false,bool CanCancel=false,bool CanShow=false,int? Percent=null);
internal sealed class DownloadSnapshot {
    public List<Transfer> Jobs {get;}=[];
    public List<Transfer> Recent {get;}=[];
    public List<string> Sources {get;}=[];
    public List<string> Issues {get;}=[];
}
internal static class DownloadSources {
    static readonly string ProgramData=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    internal static Transfer? SteamJob(KV m){
        var flags=m.S("StateFlags").Num();
        var app=m.S("appid");
        if(app.Num()<=0 || string.IsNullOrWhiteSpace(m.S("name")) || (flags&2048)!=0)return null;
        bool Has(long mask)=>(flags&mask)!=0;
        var done=m.S("BytesDownloaded").Num();
        var total=m.S("BytesToDownload").Num();
        var stage=m.S("BytesToStage").Num();
        string state=Has(512)?"Paused":Has(8388608)?"Stopping":Has(4194304)?"Finishing":
            Has(131072)?"Verifying":Has(524288)?"Allocating":Has(1048576)?"Downloading":
            Has(2097152)?"Installing":Has(256)?"Updating":Has(1024)?"Queued":Has(2)?"Update available":"";
        if(state=="")return null;
        if(state is "Installing" or "Finishing"){
            done=m.S("BytesStaged").Num();total=stage;
        }else if(state is "Update available" or "Verifying" or "Allocating"){done=total=0;}
        var id="steam_"+app;
        return new(id,"steam",id,m.S("name"),state,Math.Max(0,done),Math.Max(0,total),Kind:Has(4)?"Update":"Install");
    }
    static string Tail(string path,int limit){
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        stream.Position=Math.Max(stream.Length-limit,0);
        using var reader=new StreamReader(stream);
        return reader.ReadToEnd();
    }
    static readonly Regex SteamLog=new(@"^\[([\d: -]{19})\] AppID (\d+) (?:(Workshop )?update changed : Running Update,Downloading|update started : download \d+/(\d+)|scheduler finished : removed from schedule \(result No Error,)",RegexOptions.Compiled);
    internal static IEnumerable<Transfer> SteamHistory(string data,IReadOnlyDictionary<string,string> titles){
        var recent=new Dictionary<string,Transfer>();
        var jobs=new Dictionary<string,long>();
        var mods=new HashSet<string>();
        foreach(var line in data.Split('\n')){
            var m=SteamLog.Match(line);
            if(!m.Success)continue;
            var id="steam_"+m.Groups[2].Value;
            if(m.Groups[4].Success){jobs[id]=m.Groups[4].Value.Num();mods.Remove(id);continue;}
            if(m.Groups[3].Success){mods.Add(id);continue;}
            if(!line.Contains("scheduler finished")||!jobs.Remove(id,out var bytes)||bytes<=0||
                !titles.TryGetValue(id,out var name))continue;
            if(!DateTimeOffset.TryParseExact(m.Groups[1].Value,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,out var time))continue;
            recent[id]=new("history_"+id,"steam",id,name,"Complete",bytes,bytes,time.ToUnixTimeSeconds(),Kind:mods.Contains(id)?"Workshop":"Game content");
        }
        return recent.Values.OrderByDescending(x=>x.Time).Take(12);
    }
    static void Steam(DownloadSnapshot result,string root,IReadOnlyDictionary<string,string> titles){
        if(!Directory.Exists(root))return;
        root=Path.GetFullPath(root);
        var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase){root};
        var paths=Path.Combine(root,"steamapps","libraryfolders.vdf");
        if(File.Exists(paths))foreach(var item in KV.Parse(paths).At("libraryfolders").Values){
            var path=item.S("path");
            if(Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\")&& !string.Equals(path,root,StringComparison.OrdinalIgnoreCase))dirs.Add(Path.GetFullPath(path));
        }
        var found=new HashSet<string>();
        foreach(var dir in dirs){
            var apps=Path.Combine(dir,"steamapps");
            if(!Directory.Exists(apps))continue;
            foreach(var path in Directory.EnumerateFiles(apps,"appmanifest_*.acf")){
                try{
                    if(new FileInfo(path).Length>4000000)continue;
                    var job=SteamJob(KV.Parse(path).At("AppState"));
                    if(job!=null&&found.Add(job.Key))result.Jobs.Add(job);
                }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){if(!result.Issues.Contains("steam"))result.Issues.Add("steam");}
            }
        }
        result.Sources.Add("steam");
        var log=Path.Combine(root,"logs","content_log.txt");
        if(File.Exists(log))result.Recent.AddRange(SteamHistory(Tail(log,350000),titles));
    }
    internal static void Galaxy(DownloadSnapshot result,string file){
        if(!File.Exists(file))return;
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=file,Mode=SqliteOpenMode.ReadOnly,Pooling=false,DefaultTimeout=1}.ToString());
        db.Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="""
          SELECT 'Install',a.jobId,a.productId,a.gameName,a.downloadSize,a.downloadProgress,j.jobOrderIndex
           FROM InstallProductJobs a JOIN Jobs j ON a.jobId=j.jobId
          UNION ALL
          SELECT 'Update',a.jobId,a.productId,a.gameName,a.downloadSize,a.downloadProgress,j.jobOrderIndex
           FROM UpdateProductJobs a JOIN Jobs j ON a.jobId=j.jobId
          UNION ALL
          SELECT 'Extra',a.jobId,a.productId,a.gameName,a.downloadSize,a.downloadProgress,j.jobOrderIndex
           FROM ExtrasDownloadJobs a JOIN Jobs j ON a.jobId=j.jobId
          ORDER BY 7 LIMIT 128
          """;
        using var rows=cmd.ExecuteReader();
        while(rows.Read()){
            long total=rows[4].ToString().Num(),done=rows[5].ToString().Num();
            if(total<0||done<0||done>total)done=total=0;
            // Galaxy's job order does not establish whether a transfer is paused.
            result.Jobs.Add(new("galaxy_"+rows[1],"gog","gog_"+rows[2],rows[3].ToString()!,"In Galaxy",done,total,Kind:rows[0].ToString()!));
        }
        result.Sources.Add("gog");
    }
    internal static void Epic(DownloadSnapshot result,string folder){
        if(!Directory.Exists(folder))return;
        foreach(string file in Directory.EnumerateFiles(folder,"*.item")){
            try {
                if(new FileInfo(file).Length>4000000)continue;
                using var doc=JsonDocument.Parse(Text(file));
                var item=doc.RootElement;
                if(!bool.TryParse(item.Str("bIsIncompleteInstall"),out var partial)||!partial||item.Str("DisplayName")=="")continue;
                var appName=item.Str("AppName");
                var id="epic_"+(appName.Length>0?appName:item.Str("CatalogItemId"));
                result.Jobs.Add(new("epic_"+Hash(file),"epic",id,item.Str("DisplayName"),"Incomplete",Kind:"Install"));
            }catch(JsonException){if(!result.Issues.Contains("epic"))result.Issues.Add("epic");}
        }
        result.Sources.Add("epic");
    }
    // Only accept a recent public progress field from a game status row written by the Battle.net agent.
    static void Blizzard(DownloadSnapshot result,IReadOnlyDictionary<string,string> titles){
        var dir=Path.Combine(ProgramData,"Battle.net","Agent");
        if(!Directory.Exists(dir))return;
        var log=Directory.EnumerateDirectories(dir,"Agent.*").Select(x=>Path.Combine(x,"Logs")).Where(Directory.Exists)
            .SelectMany(x=>Directory.EnumerateFiles(x,"Agent-*.log")).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if(log==null)return;
        result.Sources.Add("bnet");
        if(DateTime.UtcNow-File.GetLastWriteTimeUtc(log)>TimeSpan.FromSeconds(60))return;
        var raw=Tail(log,400000);
        result.Jobs.AddRange(BlizzardProgress(raw,titles,DateTime.UtcNow));
    }
    internal static IEnumerable<Transfer> BlizzardProgress(string raw,IReadOnlyDictionary<string,string> titles,DateTime now){
        var last=new Dictionary<string,Transfer>();
        foreach(Match match in Regex.Matches(raw,@"(?m)^\[I (\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\.\d+\] Request GET /game/([A-Za-z0-9_]+)\s+Response 200 [^\r\n]*?:\s*(?=\{)")){
            if(!DateTime.TryParseExact(match.Groups[1].Value,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out var time)||
                Math.Abs((now-time).TotalSeconds)>60)continue;
            var code=match.Groups[2].Value.ToLowerInvariant();
            var id=code switch{"heroes"=>"bnet_Hero","w3"=>"bnet_W3","wow"=>"bnet_WoW","wow_classic_era"=>"bnet_WoWC","pro"=>"bnet_Pro","d3"=>"bnet_D3","s2"=>"bnet_S2","wtcg"=>"bnet_WTCG","fen"=>"bnet_Fen","osi"=>"bnet_OSI","s1"=>"bnet_S1",_=>""};
            if(id==""||!titles.TryGetValue(id,out var title))continue;
            int start=match.Index+match.Length,end=raw.IndexOf("\n}",start,StringComparison.Ordinal);
            if(end<0||end-start>32000)continue;
            try{
                using var doc=JsonDocument.Parse(raw[start..(end+2)]);
                last.Remove(id);
                foreach(var field in new[]{"update_progress","background_download_progress"}){
                    if(doc.RootElement.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetDouble(out double ratio)&&ratio>0&&ratio<1){
                        last[id]=new(id,"bnet",id,title,"In Battle.net",Kind:"Update",Percent:(int)(ratio*100));break;
                    }
                }
            }catch(JsonException){}
        }
        return last.Values;
    }
    internal static DownloadSnapshot Read(string steam,IReadOnlyDictionary<string,string> titles){
        var result=new DownloadSnapshot();
        void Scan(string source,Action action){
            try{action();}catch(Exception){if(!result.Issues.Contains(source))result.Issues.Add(source);}
        }
        Scan("steam",()=>Steam(result,steam,titles));
        Scan("gog",()=>Galaxy(result,Path.Combine(ProgramData,"GOG.com","Galaxy","storage","jobs.db")));
        Scan("epic",()=>Epic(result,Path.Combine(ProgramData,"Epic","EpicGamesLauncher","Data","Manifests")));
        Scan("bnet",()=>Blizzard(result,titles));
        return result;
    }
}
