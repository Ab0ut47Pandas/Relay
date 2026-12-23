using System.Text.Json;
using System.Text.RegularExpressions;
using System.Net.Http;
using static Relay.Files;

namespace Relay;
internal sealed partial class Window {
    HashSet<string> liveContacts=[];
    string? sessionKey;
    string? SteamKey() {
        if(sessionKey!=null)return sessionKey;
        using var box=new Form{Text="Relay  /  Steam Web API",FormBorderStyle=FormBorderStyle.FixedDialog,
            StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,
            ClientSize=new Size(460,187),AutoScaleMode=AutoScaleMode.Dpi};
        var label=new Label{Text="Enter your own Steam Web API user key for this session. Relay sends it only to api.steampowered.com and does not save it to disk. Leave blank to keep using the local cache.",Bounds=new Rectangle(19,17,421,64)};
        var input=new TextBox{UseSystemPasswordChar=true,Bounds=new Rectangle(20,88,420,27),MaxLength=32};
        var ok=new Button{Text="Connect",Bounds=new Rectangle(329,135,110,32),DialogResult=DialogResult.OK};
        var back=new Button{Text="Cancel",Bounds=new Rectangle(205,135,110,32),DialogResult=DialogResult.Cancel};
        box.Controls.AddRange([label,input,ok,back]);box.AcceptButton=ok;box.CancelButton=back;
        if(box.ShowDialog(this)!=DialogResult.OK || input.Text=="")return null;
        if(!Regex.IsMatch(input.Text,"^[A-Fa-f0-9]{32}$"))throw new ArgumentException("Steam Web API keys use 32 hexadecimal characters.");
        return input.Text;
    }
    async Task SteamLive(string mode="friends",Game? game=null){
        if(library.SteamAccount.Num()<=0) {Toast("Open Steam and sign in once, then refresh the library.");return;}
        var key=SteamKey();if(key==null)return;
        Toast("Contacting Steam…");
        var target=library;
        using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=new Uri("https://api.steampowered.com/"),Timeout=TimeSpan.FromSeconds(15)};
        http.DefaultRequestHeaders.Add("x-webapi-key",key);
        async Task<JsonElement> Fetch(string route){
            using var resp=await http.GetAsync(route);
            resp.EnsureSuccessStatusCode();
            using var result=JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            return result.RootElement.Clone();
        }
        try {
            if(mode=="friends"){
                var data=await Fetch("ISteamUser/GetFriendList/v1/?relationship=friend&steamid="+target.SteamAccount);
                var ids=data.GetProperty("friendslist").GetProperty("friends").EnumerateArray().Select(x=>x.Str("steamid")).Where(s=>s.Num()>0).ToArray();
                var list=new List<object>();
                foreach(var group in ids.Chunk(100)){
                    var details=await Fetch("ISteamUser/GetPlayerSummaries/v2/?steamids="+string.Join(",",group));
                    foreach(var contact in details.GetProperty("response").GetProperty("players").EnumerateArray()){
                        var id=contact.Str("steamid");
                        string? avatar=target.Friends.FirstOrDefault(f=>f.Id==id)?.Avatar;
                        list.Add(new{id,name=contact.Str("personaname"),avatar,game=contact.Str("gameextrainfo"),status=contact.Str("personastate").Num()});
                    }
                }
                liveContacts=ids.ToHashSet();
                Send(new{type="live",friends=list});Toast("Friend list updated from Steam.");
            } else if(mode=="owned") {
                var data=await Fetch("IPlayerService/GetOwnedGames/v1/?include_appinfo=true&include_played_free_games=true&steamid="+target.SteamAccount);
                var games=data.GetProperty("response").GetProperty("games");
                if(library!=target || busy)return;
                int count=0;
                foreach(var entry in games.EnumerateArray()){
                    string id=entry.Str("appid");
                    if(id.Num()<=0)continue;
                    if(!target.Games.ContainsKey("steam_"+id))count++;
                    var g=target.Get("steam_"+id,entry.Str("name"),"Steam Web API");
                    g.Minutes=entry.Str("playtime_forever").Num();g.Last=Math.Max(g.Last,entry.Str("rtime_last_played").Num());
                }
                target.SaveSnapshot();Send(target.View(prefs));Toast($"Steam reported {games.GetArrayLength():N0} titles. Added {count:N0}.");
            } else if(game?.Source=="steam" && game.Key.Num()>0){
                var data=await Fetch("ISteamUserStats/GetPlayerAchievements/v1/?l=english&steamid="+target.SteamAccount+"&appid="+game.Key);
                if(library!=target || busy)return;
                var list=new List<Award>();
                foreach(var row in data.GetProperty("playerstats").GetProperty("achievements").EnumerateArray()){
                    string name=row.Str("name");
                    var prior=game.Awards.FirstOrDefault(a=>a.Name==name);
                    list.Add(new(name==""?row.Str("apiname"):name,row.Str("description"),row.Str("achieved")=="1",row.Str("unlocktime").Num(),prior?.Icon??"",prior?.Rarity??0,prior?.Hidden??false));
                }
                game.Progress("Steam Web API",list);
                target.SaveSnapshot();Send(target.View(prefs));Detail(game);Toast("Steam achievements updated.");
            }
            sessionKey=key;
        }catch(Exception){sessionKey=null;Toast("Steam could not return these records. Check account privacy, key and connection. Local data is still available.");}
    }
}
