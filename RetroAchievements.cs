using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static Relay.Files;

namespace Relay;

public record RaFingerprint(int SystemId,long Bytes,long Modified,string Digest){
    public static int SystemFor(string platform)=>platform switch {
        "MD"=>1,"SNES"=>3,"GB"=>4,"GBA"=>5,"GBC"=>6,"NES"=>7,"MS"=>11,
        "NGP" or "NGC"=>14,"GG"=>15,"NEOGEO"=>27,"PS"=>12,"PS2"=>21,_=>0
    };
    public static bool Cartridge(int system)=>system is 1 or 3 or 4 or 5 or 6 or 7 or 11 or 14 or 15 or 27;
    // These are file identifiers for the RetroAchievements game catalog. Disc formats
    // need their own identification methods and must never be matched by the image MD5.
    public static string Identify(int system,string path){
        if(!Cartridge(system))return "";
        if(system==27)return Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(Path.GetFileNameWithoutExtension(path))));
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
        if(input.Length is <=0 or >67108864)return "";
        if(system==7 && input.Length>16){
            Span<byte> header=stackalloc byte[4];input.ReadExactly(header);
            input.Position=header.SequenceEqual("NES\x1a"u8) || header.SequenceEqual("FDS\x1a"u8)?16:0;
        }
        if(system==3 && input.Length%8192==512)input.Position=512;
        return Convert.ToHexStringLower(MD5.HashData(input));
    }
}
public record RaSet(int Id,int SystemId,string Title,int Total,int Points);
public record RaLibrary(long Updated,Dictionary<string,int> Hashes,Dictionary<int,RaSet> Sets);
public record RaProgress(int Total,int Won,int Hardcore);
public sealed class RaState {
    internal static string PathOnDisk=>Path.Combine(Home,"rom-achievements.json.gz");
    public Dictionary<string,RaFingerprint> FilesById {get;set;}=[];
    public Dictionary<int,RaLibrary> Systems {get;set;}=[];
    public Dictionary<string,RaSet> Linked {get;set;}=[];
    public string User {get;set;}="";
    public long LastSync {get;set;}
    public Dictionary<int,RaProgress> Progress {get;set;}=[];
    public Dictionary<int,List<Award>> Lists {get;set;}=[];
    public void Persist()=>Save(PathOnDisk,this);
    public static RaState Load()=>Read<RaState>(PathOnDisk);
    public RaFingerprint? ExactFile(Game game,FileInfo file){
        if(!FilesById.TryGetValue(game.Id,out var stamp) || !file.Exists ||
           stamp.SystemId!=RaFingerprint.SystemFor(game.Platform) || stamp.Bytes!=file.Length ||
           stamp.Modified!=file.LastWriteTimeUtc.Ticks)return null;
        return stamp;
    }
    public void Index(IEnumerable<Game> games,CancellationToken stop=default){
        foreach(var game in games){
            stop.ThrowIfCancellationRequested();
            int system=RaFingerprint.SystemFor(game.Platform);
            if(!RaFingerprint.Cartridge(system) || game.Source!="rom")continue;
            try{
                var file=new FileInfo(game.Target);
                if(!file.Exists || ExactFile(game,file)!=null)continue;
                var hash=RaFingerprint.Identify(system,game.Target);
                if(hash.Length==32)FilesById[game.Id]=new(system,file.Length,file.LastWriteTimeUtc.Ticks,hash);
            }catch(Exception ex) when (ex is IOException or UnauthorizedAccessException){FilesById.Remove(game.Id);}
        }
    }
    public RaSet? SetFor(Game game,FileInfo file){
        var stamp=ExactFile(game,file);
        if(stamp!=null && Systems.TryGetValue(stamp.SystemId,out var system) &&
           system.Hashes.TryGetValue(stamp.Digest,out var id) && system.Sets.TryGetValue(id,out var match))return match;
        return Linked.GetValueOrDefault(game.Id);
    }
    public void Apply(Game game,FileInfo file){
        game.RetroIndexed=ExactFile(game,file)!=null;
        if(SetFor(game,file) is not {} set)return;
        game.RetroId=set.Id;
        var stats=Progress.GetValueOrDefault(set.Id);
        int total=stats is {Total:>0}?stats.Total:set.Total;
        game.Progress("RetroAchievements · "+User,Lists.GetValueOrDefault(set.Id)??[],total,Math.Clamp(stats?.Won??0,0,total));
    }
    public object Summary(IEnumerable<Game> games){
        var roms=games.Where(g=>g.Source=="rom").ToArray();
        return new{User,LastSync,ready=roms.Count(g=>g.RetroIndexed),files=roms.Length,
            matched=roms.Where(g=>g.RetroId>0).Select(g=>g.Group).Distinct().Count()};
    }
    public object? Details(Game game){
        if(game.Source!="rom")return null;
        var file=new FileInfo(game.Target);
        var stamp=ExactFile(game,file);
        var set=SetFor(game,file);
        int system=RaFingerprint.SystemFor(game.Platform);
        return new{supported=RaFingerprint.Cartridge(system),disc=system is 12 or 21,scanned=Systems.ContainsKey(system),
            indexed=stamp!=null,linked=set!=null && Linked.GetValueOrDefault(game.Id)==set,
            title=set?.Title,points=set?.Points,hardcore=Progress.GetValueOrDefault(game.RetroId)?.Hardcore??0};
    }
}

// The Web API needs an identifier for each system, never the player's file paths or ROM data.
internal sealed class RaApi(string user,string key,HttpMessageHandler? handler=null) : IDisposable {
    readonly HttpClient http=new(handler??new HttpClientHandler {
        AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.All
    }) {Timeout=TimeSpan.FromSeconds(35),MaxResponseContentBufferSize=32_000_000};
    public bool SameUser(string name)=>user.Equals(name,StringComparison.OrdinalIgnoreCase);
    public void Dispose()=>http.Dispose();
    long next;
    string Player=>"u="+Uri.EscapeDataString(user);
    static int Number(JsonElement value,string field)=>(int)Math.Clamp(value.Str(field).Num(),0,int.MaxValue);
    static RaIssue Invalid()=>new("RetroAchievements returned incomplete data. Your previous progress is still saved.");
    async Task<JsonElement> Get(string method,string parameters,CancellationToken stop){
        var wait=next-Environment.TickCount64;
        if(wait>0)await Task.Delay((int)wait,stop);
        next=Environment.TickCount64+1100;
        using var req=new HttpRequestMessage(HttpMethod.Get,"https://retroachievements.org/API/API_"+method+".php?"+parameters+"&y="+Uri.EscapeDataString(key));
        req.Headers.UserAgent.ParseAdd("Relay/0.8.0 (Windows; personal game library)");
        using var response=await http.SendAsync(req,stop);
        // Never expose URLs or server response bodies, which could include the API key.
        if(!response.IsSuccessStatusCode)throw new RaIssue(response.StatusCode switch {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden=>"Check your RetroAchievements username and Web API key.",
            HttpStatusCode.TooManyRequests=>"RetroAchievements is busy. Please try again in a few minutes.",
            HttpStatusCode.NotFound or HttpStatusCode.BadRequest=>"RetroAchievements could not find that account or game. Check the username and game ID.",
            _=>"RetroAchievements is unavailable. Try again later."
        });
        var json=JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsByteArrayAsync(stop));
        if(json.ValueKind==JsonValueKind.Object && json.TryGetProperty("Error",out _))throw Invalid();
        return json;
    }
    static RaLibrary Catalog(int system,JsonElement rows,long now){
        if(rows.ValueKind!=JsonValueKind.Array)throw Invalid();
        var catalog=new RaLibrary(now,[],[]);
        foreach(var row in rows.EnumerateArray()){
            int id=Number(row,"ID"),total=Number(row,"NumAchievements");
            if(id==0 || total==0 || Number(row,"ConsoleID")!=system)continue;
            if(!row.TryGetProperty("Hashes",out var hashes) || hashes.ValueKind!=JsonValueKind.Array)throw Invalid();
            catalog.Sets[id]=new(id,system,row.Str("Title"),total,Number(row,"Points"));
            foreach(var element in hashes.EnumerateArray()){
                string hash=element.ToString().ToLowerInvariant();
                if(hash.Length!=32 || !hash.All(char.IsAsciiHexDigit))continue;
                if(!catalog.Hashes.TryAdd(hash,id) && catalog.Hashes[hash]!=id)catalog.Hashes[hash]=0;
            }
        }
        return catalog;
    }
    public async Task Sync(RaState state,Game[] games,IProgress<string> report,CancellationToken stop){
        report.Report("Checking your RetroAchievements account…");
        var profile=await Get("GetUserProfile",Player,stop);
        if(string.IsNullOrWhiteSpace(profile.Str("User")))throw Invalid();
        report.Report("Checking new ROM files on this PC…");
        state.Index(games,stop);
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var systems=games.Select(g=>RaFingerprint.SystemFor(g.Platform)).Where(RaFingerprint.Cartridge).Distinct().ToArray();
        foreach(var system in systems){
            if(state.Systems.TryGetValue(system,out var catalog) && now-catalog.Updated is >=0 and <604800)continue;
            report.Report($"Downloading achievement sets for system {Array.IndexOf(systems,system)+1} of {systems.Length}…");
            state.Systems[system]=Catalog(system,await Get("GetGameList",$"i={system}&f=1&h=1",stop),now);
        }
        report.Report("Reading your unlocks…");
        var wanted=games.Select(g=>state.SetFor(g,new FileInfo(g.Target))).OfType<RaSet>()
            .DistinctBy(set=>set.Id).ToDictionary(set=>set.Id,set=>set.Total);
        var progress=new Dictionary<int,RaProgress>();
        for(int offset=0;;){
            var page=await Get("GetUserCompletionProgress",Player+"&c=500&o="+offset,stop);
            if(!page.TryGetProperty("Results",out var rows) || rows.ValueKind!=JsonValueKind.Array ||
               !page.TryGetProperty("Total",out _))throw Invalid();
            foreach(var row in rows.EnumerateArray()){
                int id=Number(row,"GameID"),total=Number(row,"MaxPossible");
                if(!wanted.ContainsKey(id) || total==0)continue;
                int hard=Math.Min(total,Number(row,"NumAwardedHardcore"));
                progress[id]=new(total,Math.Clamp(Number(row,"NumAwarded"),hard,total),hard);
            }
            offset+=rows.GetArrayLength();
            if(offset>=Number(page,"Total"))break;
            if(rows.GetArrayLength()==0 || offset>100000)throw Invalid();
        }
        if(!state.User.Equals(user,StringComparison.OrdinalIgnoreCase))state.Lists.Clear();
        foreach(int id in state.Lists.Keys.ToArray()){
            var current=progress.GetValueOrDefault(id)??new RaProgress(wanted.GetValueOrDefault(id),0,0);
            if(current.Total!=state.Lists[id].Count || current!=state.Progress.GetValueOrDefault(id))state.Lists.Remove(id);
            else progress[id]=current;
        }
        state.User=user;state.Progress=progress;state.LastSync=now;
    }
    public async Task LoadGame(RaState state,Game game,int id,bool manual,CancellationToken stop){
        if(id<=0 || !state.User.Equals(user,StringComparison.OrdinalIgnoreCase))throw Invalid();
        var info=await Get("GetGameInfoAndUserProgress",Player+"&g="+id,stop);
        int system=RaFingerprint.SystemFor(game.Platform);
        if(Number(info,"ID")!=id || system==0 || Number(info,"ConsoleID")!=system)
            throw new RaIssue("That game ID does not match this console.");
        if(!info.TryGetProperty("Achievements",out var list) || list.ValueKind!=JsonValueKind.Object || Number(info,"NumAchievements")==0)
            throw new RaIssue("No published achievement set found for this game.");
        List<Award> awards=[];
        int hardcore=0,points=0;
        foreach(var item in list.EnumerateObject().Select(p=>p.Value).OrderBy(a=>Number(a,"DisplayOrder"))){
            var earned=Unix(item.Str("DateEarned"));var hard=Unix(item.Str("DateEarnedHardcore"));
            if(hard>0)hardcore++;
            string badge=item.Str("BadgeName");
            string icon=badge.Length is >0 and <=12 && badge.All(char.IsAsciiDigit)?"https://media.retroachievements.org/Badge/"+badge+".png":"";
            int worth=Number(item,"Points");points+=worth;
            var description=item.Str("Description")+" · "+worth+" pts"+(hard>0?" · Hardcore":"");
            awards.Add(new(item.Str("Title"),description,earned>0 || hard>0,earned>0?earned:hard,icon));
        }
        if(awards.Count==0 || awards.Count!=Number(info,"NumAchievements"))throw Invalid();
        if(manual)state.Linked[game.Id]=new(id,system,info.Str("Title"),awards.Count,points);
        state.Lists[id]=awards;
        state.Progress[id]=new(awards.Count,awards.Count(a=>a.Earned),hardcore);
    }
}

internal sealed class RaIssue(string message) : Exception(message);
internal sealed partial class Window {
    readonly CancellationTokenSource raStop=new();
    bool raWorking;
    RaApi? raAccess;

    void OpenRetro(string id){
        var roms=library.Roms;
        if(id=="retroarch"){
            if(RomCollection.Retro(roms.Emulator) && File.Exists(roms.Emulator))Process.Start(Launch.Exe(roms.Emulator));
            else Toast("RetroArch was not found. Open your emulator to sign in.");
            return;
        }
        if(id=="pcsx2"){
            if(roms.HasPs2)Process.Start(Launch.Exe(roms.Pcsx2));
            return;
        }
        string path=id switch {
            "site"=>"/","key"=>"/controlpanel.php",
            _ when library.Games.TryGetValue(id,out var g) && g.RetroId>0=>"/game/"+g.RetroId,
            _=>""
        };
        if(path!="")Process.Start(Launch.External("https://retroachievements.org"+path));
    }
    RaApi? ConnectRetro(){
        using var box=new Form{Text="Relay  /  RetroAchievements",FormBorderStyle=FormBorderStyle.FixedDialog,
            AutoScaleMode=AutoScaleMode.Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(460,263),
            MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false};
        Label Caption(string prompt,int top)=>new(){Text=prompt,Bounds=new Rectangle(20,top,420,24)};
        var name=new TextBox{Text=library.Roms.Ra.User,Bounds=new Rectangle(20,43,420,28),MaxLength=64};
        var secret=new TextBox{UseSystemPasswordChar=true,Bounds=new Rectangle(20,108,420,28),MaxLength=256};
        var help=new Button{Text="Get Web API key",Bounds=new Rectangle(20,208,145,34)};
        help.Click+=(_,_)=>{try{OpenRetro("key");}catch{MessageBox.Show(box,"Open the Keys section in your RetroAchievements control panel.");}};
        var ok=new Button{Text="Sync",Bounds=new Rectangle(333,208,107,34),DialogResult=DialogResult.OK};
        var back=new Button{Text="Cancel",Bounds=new Rectangle(214,208,107,34),DialogResult=DialogResult.Cancel};
        box.Controls.AddRange([Caption("RetroAchievements username",19),name,Caption("Web API key from your account’s Keys section",84),secret,
            new Label{Text="Relay keeps this key in memory until you exit. Your profile name and achievement progress are saved on this PC.",Bounds=new Rectangle(20,148,420,53)},
            help,ok,back]);
        box.AcceptButton=ok;box.CancelButton=back;
        if(name.Text!="")box.ActiveControl=secret;
        if(box.ShowDialog(this)!=DialogResult.OK)return null;
        if(string.IsNullOrWhiteSpace(name.Text)||string.IsNullOrWhiteSpace(secret.Text)){
            Toast("Enter both a RetroAchievements username and a Web API key.");return null;
        }
        return new RaApi(name.Text.Trim(),secret.Text.Trim());
    }
    async Task SyncRetro(string action,string id,string value){
        if(raWorking){Toast("RetroAchievements sync is already running.");return;}
        var target=library;
        var game=target.Games.GetValueOrDefault(id);
        bool single=action is "raGame" or "raLink" or "raUnlink";
        bool link=action=="raLink",unlink=action=="raUnlink";
        if(single && game?.Source!="rom")return;
        int gameId=game?.RetroId??0;
        if(link){
            if(gameId>0 || RaFingerprint.SystemFor(game!.Platform) is not (12 or 21))return;
            if(!int.TryParse(value,out gameId) || gameId<=0){Toast("Enter the number from the game’s RetroAchievements URL.");return;}
        }
        if(single && gameId==0)return;
        raWorking=true;
        var stop=raStop.Token;
        void Status(string text,bool working=true)=>Send(new{type="raStatus",text,working});
        try{
            if(!unlink && (raAccess==null || action=="raSwitch")){
                var access=ConnectRetro();
                if(access==null)return;
                raAccess?.Dispose();raAccess=access;
            }
            var api=raAccess;
            var games=target.Games.Values.Where(g=>g.Source=="rom").ToArray();
            var report=new Progress<string>(s=>{if(raWorking)Status(s);});
            Status(single?"Updating this achievement set…":"Connecting to RetroAchievements…");
            // Stage the changes away from the active library. A failed request must leave
            // the previous user's progress and the last complete catalog intact.
            var updated=await Task.Run(async ()=>{
                var state=RaState.Load();
                if(unlink)state.Linked.Remove(id);
                else if(!single)await api!.Sync(state,games,report,stop);
                else{
                    if(!api!.SameUser(state.User))await api.Sync(state,games,report,stop);
                    await api.LoadGame(state,game!,gameId,link,stop);
                }
                return state;
            },stop);
            if(stop.IsCancellationRequested)return;
            if(target!=library || busy)throw new RaIssue("Your library changed during sync. Please sync again.");
            updated.Persist();
            target.Roms.Ra=updated;
            Send(target.View(prefs));
            if(target.Games.TryGetValue(id,out var current))Detail(current);
            Status(unlink?"Game link removed.":single?"Achievement set updated.":"Progress synced for "+updated.User+".",false);
        }catch(Exception ex){
            raAccess?.Dispose();raAccess=null;
            if(!stop.IsCancellationRequested)Status(ex is RaIssue?ex.Message:
                ex is IOException or UnauthorizedAccessException?"Unable to save achievements locally. Check your free space and try again.":
                "Couldn’t sync RetroAchievements. Check your connection and Web API key. Previous progress was kept.",false);
        }finally{raWorking=false;}
    }
}

