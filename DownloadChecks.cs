using Microsoft.Data.Sqlite;
using Microsoft.Web.WebView2.Core;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Relay;
internal sealed partial class Window {
    static void CheckDownloads(Action<string,bool> check){
        var row=new KV{["appid"]=new("20"),["name"]=new("Example"),["StateFlags"]=new("1048834"),
            ["BytesToDownload"]=new("20000"),["BytesDownloaded"]=new("5000")};
        var t=DownloadSources.SteamJob(row)!;
        check("Steam manifest transfer",t is {State:"Downloading",Done:5000,Total:20000,Game:"steam_20"});
        row["StateFlags"]=new("1538");
        check("Steam paused even if queued", DownloadSources.SteamJob(row)?.State=="Paused");
        row["StateFlags"]=new("4");
        check("Steam completed install is idle",DownloadSources.SteamJob(row)==null);
        var sample=new TransferSampler();
        check("Progress sampling measures changes and clears stale speeds",
            sample.Sample(t,100).Speed==0 && sample.Sample(t with {Done=8000},3100).Speed==1000 &&
            sample.Sample(t with {Done=8000},13000).Speed==0);
        var history=DownloadSources.SteamHistory("""
        [2026-12-18 12:02:03] AppID 20 update started : download 0/1200
        [2026-12-18 12:02:04] AppID 20 Workshop update changed : Running Update,Downloading,
        [2026-12-18 12:02:05] AppID 20 scheduler finished : removed from schedule (result No Error, state 0xc)
        """,new Dictionary<string,string>{{t.Game,t.Title}});
        check("Steam Workshop history",history.SingleOrDefault() is {Kind:"Workshop",Total:1200});
        var now=new DateTime(2026,10,10,1,2,3,DateTimeKind.Utc);
        var blizzard=new Dictionary<string,string>{{"bnet_Fen","Example"}};
        const string log="""
            [I 2026-10-10 01:02:03.0005] Request GET /game/fen
            Response 200 (3.5 ms): {
              "update_progress": 0.25
            }
            """;
        check("Only recent Battle.net progress",DownloadSources.BlizzardProgress(log,blizzard,now).SingleOrDefault()?.Percent==25 &&
            !DownloadSources.BlizzardProgress(log,blizzard,now.AddMinutes(5)).Any()&&
            !DownloadSources.BlizzardProgress(log.Replace("0.25","1.0"),blizzard,now).Any());
        var lib=new Library();
        foreach(string key in new[]{"steam","uplay","gog","epic"})lib.Clients[key]=Application.ExecutablePath;
        check("Install routes use validated client IDs",
            InstallRoutes.Start(lib,new(){Id="steam_20"}).FileName=="steam://install/20" &&
            InstallRoutes.Start(lib,new(){Id="gog_123"}).ArgumentList.SequenceEqual(new[]{"/gameId=123","/command=installGame"}) &&
            InstallRoutes.Start(lib,new(){Id="uplay_730"}).FileName=="uplay://install/730" &&
            InstallRoutes.ActionFor(lib,new(){Id="uplay_4e8-23"})=="client" &&
            InstallRoutes.ActionFor(lib,new(){Id="steam_20/other"})!="install" &&
            !InstallRoutes.Eligible(new(){Id="rom_test"}) && !InstallRoutes.Eligible(new(){Id="steam_20",Installed=true}));
        check("Steam, Epic and Microsoft management routes",
            InstallRoutes.Manager(lib,"steam").FileName=="steam://open/downloads" &&
            InstallRoutes.Manager(lib,"epic").FileName=="com.epicgames.launcher://library" &&
            InstallRoutes.Manager(lib,"microsoft").FileName=="ms-windows-store://downloadsandupdates");
        var folder=Path.GetFullPath(Path.Combine("artifacts","downloads-"+Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(folder);
        var tmp=Path.Combine(folder,"list.json");
        var q=new Preferences();
        var list=q.InstallQueue;
        check("Add, deduplicate, reorder and remove installs",UpdateQueue(list,"steam_20","add")&&
            !UpdateQueue(list,"steam_20","add")&&UpdateQueue(list,"gog_123","add")&&UpdateQueue(list,"gog_123","up")&&
            list.SequenceEqual(new[]{"gog_123","steam_20"})&&!UpdateQueue(list,"gog_123","up")&&
            UpdateQueue(list,"gog_123","down")&&list[0]=="steam_20"&&UpdateQueue(list,"gog_123","remove"));
        Files.Save(tmp,q);
        check("Install order persists",Files.Read<Preferences>(tmp).InstallQueue.SequenceEqual(new[]{"steam_20"}));
        var galaxy=Path.Combine(folder,"jobs.db");
        using(var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=galaxy,Pooling=false}.ToString())){
            db.Open();using var cmd=db.CreateCommand();
            cmd.CommandText="""
              CREATE TABLE Jobs(jobId,jobOrderIndex);
              CREATE TABLE InstallProductJobs(jobId,productId,gameName,downloadSize,downloadProgress);
              CREATE TABLE UpdateProductJobs(jobId,productId,gameName,downloadSize,downloadProgress);
              CREATE TABLE ExtrasDownloadJobs(jobId,productId,gameName,downloadSize,downloadProgress);
              INSERT INTO Jobs VALUES('a',1),('b',0);
              INSERT INTO InstallProductJobs VALUES('a',123,'A',5000,150);
              INSERT INTO UpdateProductJobs VALUES('b',456,'B',6000,250);
              """;
            cmd.ExecuteNonQuery();
        }
        var s=new DownloadSnapshot();
        DownloadSources.Galaxy(s,galaxy);
        check("Galaxy read-only jobs and order",s.Jobs.Count==2&&s.Jobs[0] is {Game:"gog_456",Done:250,Total:6000,Kind:"Update"}&&s.Jobs[1].Kind=="Install");
        var item=Path.Combine(folder,"sample.item");
        File.WriteAllText(item,"""{"DisplayName":"Sample","CatalogItemId":"abc","bIsIncompleteInstall":true}""");
        DownloadSources.Epic(s,folder);
        check("Epic incomplete installation",s.Jobs.Last() is {Game:"epic_abc",State:"Incomplete"});
        var account=Directory.CreateDirectory(Path.Combine(folder,Guid.NewGuid().ToString("N"))).FullName;
        var cache=Path.Combine(account,"library-cache.json");
        File.WriteAllText(cache,"""
            {"items":[
             {"recordType":"APPLICATION","title":"Foo","appId":{"appName":"one"},"owned":true},
             {"recordType":"APPLICATION","title":"Added","appId":{"appName":"two"},"owned":true},
             {"recordType":"APPLICATION","title":"Removed","appId":{"appName":"three"},"owned":false}
            ]}
            """);
        lib.Get("epic_one","Old title","Previous import").Minutes=42;
        lib.EpicCache(folder);
        check("Epic owned titles merge without losing play history",lib.Games.Count==2&&lib.Games["epic_one"].Minutes==42&&lib.Games["epic_two"].Title=="Added");
        File.Delete(cache);Directory.Delete(account);
        File.Delete(item);File.Delete(galaxy);File.Delete(tmp);Directory.Delete(folder);
    }
}
