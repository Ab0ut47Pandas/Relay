using System.Net;
using System.Net.Http;
using System.Text.Json;
using static Relay.Files;

namespace Relay;
internal sealed partial class Window {
    // Fixture responses stay in the test process. No account, API calls or cache writes.
    sealed class AchievementFixture : HttpMessageHandler {
        public int Lists;
        public bool CorrectRequests=true;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken stop){
            var url=request.RequestUri!;
            CorrectRequests&=url.Host=="retroachievements.org" && url.Scheme=="https" &&
                url.Query.Contains("&y=TestOnlySecret") && !url.Query.Contains("1bc674") &&
                request.Headers.UserAgent.ToString().Contains("Relay/");
            string json=url.AbsolutePath switch {
                "/API/API_GetUserProfile.php"=>"""{"User":"Tester","ID":15}""",
                "/API/API_GetGameList.php" when url.Query.Contains("i=1&f=1&h=1") && ++Lists==1=>
                    """[{"ConsoleID":1,"ID":1,"Title":"Sonic the Hedgehog","NumAchievements":2,"Points":15,"Hashes":["1bc674be034e43c96b86487ac69d9293"]}]""",
                "/API/API_GetUserCompletionProgress.php" when url.Query.Contains("o=0&")=>
                    """{"Total":2,"Results":[{"GameID":12345,"MaxPossible":6,"NumAwarded":4}]}""",
                "/API/API_GetUserCompletionProgress.php" when url.Query.Contains("o=1&")=>
                    """{"Total":2,"Results":[{"GameID":"1","MaxPossible":"2","NumAwarded":1,"NumAwardedHardcore":1}]}""",
                "/API/API_GetGameInfoAndUserProgress.php" when url.Query.Contains("&g=1&")=>
                    """{"ID":1,"ConsoleID":1,"Title":"Sonic the Hedgehog","NumAchievements":2,"Achievements":{"12":{"Title":"Test locked","Description":"Get rings","Points":10,"BadgeName":"../invalid","DisplayOrder":3},"11":{"Title":"Test unlocked","Description":"Complete a stage","Points":5,"BadgeName":"12345","DisplayOrder":1,"DateEarned":"2026-10-12 11:11:11","DateEarnedHardcore":"2026-10-12 11:11:11"}}}""",
                "/API/API_GetGameInfoAndUserProgress.php" when url.Query.Contains("&g=42&")=>
                    """{"ID":42,"ConsoleID":12,"Title":"Test disc","NumAchievements":1,"Achievements":{"1":{"Title":"Test","Description":"Win","Points":5}}}""",
                _=>""
            };
            return Task.FromResult(new HttpResponseMessage(json==""?HttpStatusCode.Unauthorized:HttpStatusCode.OK){Content=new StringContent(json)});
        }
    }
    async Task<RaState> CheckRetro(Action<string,bool> check){
        var game=library.Games.Values.First(g=>g.Source=="rom" && g.Platform=="MD" &&
            Path.GetFileName(g.Target)=="Sonic the Hedgehog (USA, Europe).md");
        var sample=new RaState{User="Previous"};
        sample.Lists[100]=[new Award("Other player","",true,10)];
        var fixture=new AchievementFixture();
        using var api=new RaApi("Tester","TestOnlySecret",fixture);
        await api.Sync(sample,[game],new Progress<string>(),CancellationToken.None);
        check("Sonic matches documented Genesis hash",sample.FilesById[game.Id].Digest=="1bc674be034e43c96b86487ac69d9293");
        check("Exact game match and paged completion with no double counting",sample.SetFor(game,new(game.Target))?.Id==1 &&
              sample.Progress.Count==1 && sample.Progress[1]==new RaProgress(2,1,1));
        check("No previous account lists after switch",sample.User=="Tester" && sample.Lists.Count==0);
        await api.LoadGame(sample,game,1,false,CancellationToken.None);
        check("Earned date, point values, locked badge and Hardcore mode",sample.Lists[1] is [{Earned:true,Time:>0},{Earned:false,Icon:""}] &&
              sample.Lists[1][0].Description.Contains("5 pts · Hardcore") && sample.Lists[1][0].Icon.EndsWith("12345.png"));
        check("Web API key stays out of saved data and library view",fixture.CorrectRequests &&
              !JsonSerializer.Serialize(sample,Json).Contains("TestOnlySecret") &&
              !JsonSerializer.Serialize(sample.Summary([game]),Json).Contains("TestOnlySecret"));
        var fake=new Game{Id="rom_unsupported",Title=game.Title,Platform="MD",Target=game.Target};
        check("Identical title without a matching file is ignored",sample.SetFor(fake,new(fake.Target))==null);
        bool reject=false;
        try{await api.LoadGame(sample,new Game{Id="rom_disc",Platform="PS"},1,true,CancellationToken.None);}
        catch(RaIssue){reject=true;}
        check("Cannot link the wrong console",reject && sample.Linked.Count==0);
        var disc=new Game{Id="rom_disc",Platform="PS"};
        await api.LoadGame(sample,disc,42,true,CancellationToken.None);
        check("Manual link is scoped to its disc",sample.Linked[disc.Id].Id==42 && sample.Progress[42]==new RaProgress(1,0,0));
        sample.Linked.Remove(disc.Id);
        var saved=JsonSerializer.Serialize(sample,Json);
        sample=JsonSerializer.Deserialize<RaState>(saved,Json)!;
        await api.Sync(sample,[game],new Progress<string>(),CancellationToken.None);
        check("Cache round trip and second sync reuse catalog and unchanged awards",fixture.Lists==1 && sample.Lists.Count==1 && sample.Lists[1].Count==2);
        bool unauth=false;
        try{await api.LoadGame(sample,game,123,false,CancellationToken.None);}
        catch(RaIssue ex){unauth=!ex.Message.Contains("TestOnlySecret");}
        check("Authentication failure omits secrets and preserves cached progress",unauth && sample.Progress[1].Won==1);
        sample.Lists[1][0]=sample.Lists[1][0] with {Icon=""};
        return sample;
    }
}
