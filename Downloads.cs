using System.Diagnostics;
using System.Text.RegularExpressions;
using static Relay.Files;

namespace Relay;

internal static class InstallRoutes {
    public static bool Eligible(Game game)=>game.Source is not ("rom" or "local") && StoreSites.Hosts.ContainsKey(game.Source) && !game.Installed;
    internal static bool Number(string s)=>s.Length is >0 and <=18 && s.All(char.IsAsciiDigit)&&s.Num()>0;
    public static string ActionFor(Library library,Game game){
        if(!library.Clients.ContainsKey(game.Source))return "store";
        return game.Source switch{
            "steam" or "gog" when Number(game.Key)=>"install",
            "uplay" when Number(game.Key)=>"install",
            _=>"client"
        };
    }
    public static ProcessStartInfo Start(Library library,Game game){
        if(!Eligible(game))throw new InvalidOperationException("This title is already installed or doesn't use a launcher.");
        var route=ActionFor(library,game);
        if(route=="install"){
            if(game.Source=="steam")return Launch.External("steam://install/"+game.Key);
            if(game.Source=="uplay")return Launch.External("uplay://install/"+game.Key);
            var p=Launch.Client(library,"gog");
            p.ArgumentList.Add("/gameId="+game.Key);p.ArgumentList.Add("/command=installGame");return p;
        }
        if(route!="client")throw new InvalidOperationException("This launcher isn't installed.");
        if(game.Source=="bnet" && Regex.IsMatch(game.Key,@"^[a-zA-Z0-9]{1,10}$"))
            return Launch.Client(library,"bnet","--game="+game.Key);
        return Manager(library,game.Source);
    }
    public static ProcessStartInfo Manager(Library lib,string site){
        if(site=="microsoft")return Launch.External("ms-windows-store://downloadsandupdates");
        if(!StoreSites.Hosts.ContainsKey(site)||!lib.Clients.ContainsKey(site))throw new InvalidOperationException("Launcher unavailable.");
        return site switch{
            "steam"=>Launch.External("steam://open/downloads"),
            "epic"=>Launch.External("com.epicgames.launcher://library"),
            _=>Launch.Client(lib,site)
        };
    }
}
internal sealed class TransferSampler {
    readonly Dictionary<string,(long done,long tick,long rate,long lastChange)> samples=[];
    public Transfer Sample(Transfer t,long tick){
        if(t.State is "Paused" or "Verifying" or "Complete" || t.Done<=0){samples.Remove(t.Key);return t;}
        if(!samples.TryGetValue(t.Key,out var last)||t.Done<last.done||tick-last.tick>15000){
            samples[t.Key]=(t.Done,tick,0,tick);return t;
        }
        var rate=last.rate;
        if(tick-last.tick>=900){
            var changed=last.lastChange;
            if(t.Done>last.done){
                var instant=(long)((t.Done-last.done)*1000d/Math.Max(1,tick-last.lastChange));
                rate=rate==0?instant:(long)(rate*0.5+instant*0.5);
                changed=tick;
            }else if(tick-last.lastChange>9000)rate=0;
            samples[t.Key]=(t.Done,tick,rate,changed);
        }
        return t with {Speed=rate, State=rate>0&&t.State=="In Galaxy"?"Downloading":t.State};
    }
}
internal sealed partial class Window {
    readonly TransferSampler transferSampler=new();
    bool readingJobs;
    DownloadSnapshot? lastJobs;
    long lastScanTick;
    readonly Dictionary<string,long> installRequests=[];
    Library? indexedLibrary;
    Dictionary<string,string> downloadNames=[];
    async Task ReadDownloads(){
        if(readingJobs||IsDisposed)return;
        readingJobs=true;
        try{
            var lib=library;
            var steam=Path.GetDirectoryName(lib.Clients.GetValueOrDefault("steam",""))??"";
            if(indexedLibrary!=lib){
                indexedLibrary=lib;
                downloadNames=lib.Games.Values.Where(g=>g.Source is "steam" or "bnet").ToDictionary(g=>g.Id,g=>g.Title);
            }
            var names=downloadNames;
            var snapshot=await Task.Run(()=>DownloadSources.Read(steam,names));
            if(IsDisposed||library!=lib)return;
            lastJobs=snapshot;lastScanTick=Environment.TickCount64;
            foreach(var id in installRequests.Keys.ToArray())
                if(!lib.Games.TryGetValue(id,out var g)||g.Installed||DateTimeOffset.UtcNow.ToUnixTimeSeconds()-installRequests[id]>180)installRequests.Remove(id);
            SendTransfers();
        }finally{readingJobs=false;}
    }
    void SendTransfers(){
        if(IsDisposed||Disposing)return;
        var snapshot=lastJobs??new DownloadSnapshot();
        var now=Environment.TickCount64;
        var files=StoreFiles().ToArray();
        var jobs=snapshot.Jobs.Concat(files.Where(x=>x.State!="Complete")).Select(t=>transferSampler.Sample(t,now)).ToArray();
        var recent=files.Where(x=>x.State=="Complete").Concat(snapshot.Recent).OrderByDescending(x=>x.Time).ToArray();
        Send(new{type="transfers",scanned=lastJobs!=null,jobs,recent,snapshot.Sources,snapshot.Issues,requests=installRequests.Keys,queue=prefs.InstallQueue});
    }
    static bool UpdateQueue(List<string> list,string id,string op){
        int i=list.IndexOf(id);
        if(op=="add"&&i<0){list.Add(id);return true;}
        if(i<0)return false;
        if(op=="remove"){list.RemoveAt(i);return true;}
        int next=op switch{"up"=>i-1,"down"=>i+1,"first"=>0,_=>i};
        if(next==i||next<0||next>=list.Count)return false;
        list.RemoveAt(i);list.Insert(next,id);return true;
    }
    async Task DownloadAction(string action,string id,string value){
        if(action=="downloads"){await ReadDownloads();return;}
        if(action=="fileJob"){ControlStoreFile(id,value);return;}
        if(action=="manager"){
            Process.Start(InstallRoutes.Manager(library,id));return;
        }
        if(action=="remoteGames"){
            if(id=="steam")await OpenStore("steam","https://steamcommunity.com/my/games/?tab=all");
            if(id=="gog")await OpenStore("gog","https://www.gog.com/en/account");
            return;
        }
        if(!library.Games.TryGetValue(id,out var g))return;
        if(action=="queue"){
            if(value=="add"&&!InstallRoutes.Eligible(g))return;
            var next=prefs.InstallQueue.ToList();
            if(UpdateQueue(next,id,value)){
                var old=prefs.InstallQueue;
                prefs.InstallQueue=next;
                try{if(!test)Save(Files.Settings,prefs);}catch{prefs.InstallQueue=old;throw;}
                SendTransfers();
                if(value=="add")Toast(g.Title+" added to Downloads.");
            }
            return;
        }
        if(action!="install"||!InstallRoutes.Eligible(g))return;
        var route=InstallRoutes.ActionFor(library,g);
        if(route=="store"){await OpenStore(g.Source,Launch.Store(g));return;}
        if(lastJobs!=null && Environment.TickCount64-lastScanTick<6000 && lastJobs.Jobs.Any(t=>t.Game==id && t.State is not ("Update available" or "Incomplete"))){
            Process.Start(InstallRoutes.Manager(library,g.Source));return;
        }
        if(installRequests.TryGetValue(id,out var at)&&DateTimeOffset.UtcNow.ToUnixTimeSeconds()-at<8){Toast("Request already sent. Check the launcher.");return;}
        Process.Start(InstallRoutes.Start(library,g));
        if(route=="install"){
            installRequests[id]=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Toast("Install requested. Confirm in the launcher.");
            SendTransfers();
        }else Toast("Choose "+g.Title+" in the launcher.");
    }
}
