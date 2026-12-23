using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Relay.Files;
namespace Relay;

internal sealed record HistoryVideo(string Id,string Title,string Channel,string Duration);

internal static class HistoryVideos {
    // Only a public title search. This client never receives WebView cookies, a store login or a local path.
    static readonly HttpClient http=new(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=System.Net.DecompressionMethods.All}){
        Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=6_000_000
    };
    public static string Topic(Game game){
        var context=game.Source!="rom"?"video game development":game.Platform switch{
            "MD"=>"Sega Genesis", "MS"=>"Sega Master System", "GG"=>"Game Gear",
            "NGP"=>"Neo Geo Pocket", "NGC"=>"Neo Geo Pocket Color", "NEOGEO"=>"Neo Geo",
            "PS"=>"PS1", "GB"=>"Game Boy", "GBC"=>"Game Boy Color", "GBA"=>"Game Boy Advance",
            "NES" or "SNES" or "PS2"=>game.Platform, _=>"retro video game"
        };
        return game.Title+" "+context;
    }
    public static string SearchUrl(string title){
        if(string.IsNullOrWhiteSpace(title)||title.Length>250||title.Contains('\\')||title.Contains("://")||title.StartsWith('/'))
            throw new ArgumentException("Use a game title instead of a path or URL to search YouTube.");
        return "https://www.youtube.com/results?search_query="+Uri.EscapeDataString("history of "+title.Trim());
    }
    static string Label(JsonElement owner,string prop){
        if(!owner.TryGetProperty(prop,out var text)||text.ValueKind!=JsonValueKind.Object)return "";
        if(text.Str("simpleText") is {Length:>0} simple)return simple;
        return text.TryGetProperty("runs",out var parts)&&parts.ValueKind==JsonValueKind.Array
            ?string.Concat(parts.EnumerateArray().Take(12).Select(p=>p.Str("text"))):"";
    }
    public static HistoryVideo[] ReadResults(string html){
        // Limit previews to ordinary videos in the primary results. Skip ads, Shorts shelves and recommendations.
        const string marker="var ytInitialData = ";
        int start=html.IndexOf(marker,StringComparison.Ordinal);
        if(start<0)return [];
        var reader=new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(html[(start+marker.Length)..]),new JsonReaderOptions{MaxDepth=100});
        using var json=JsonDocument.ParseValue(ref reader);
        var root=json.RootElement;
        foreach(var field in new[]{"contents","twoColumnSearchResultsRenderer","primaryContents","sectionListRenderer","contents"}){
            if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty(field,out root))return [];
        }
        if(root.ValueKind!=JsonValueKind.Array)return [];
        List<HistoryVideo> results=[];
        foreach(var section in root.EnumerateArray()){
            if(!section.TryGetProperty("itemSectionRenderer",out var list)||!list.TryGetProperty("contents",out var rows)||rows.ValueKind!=JsonValueKind.Array)continue;
            foreach(var item in rows.EnumerateArray()){
                if(!item.TryGetProperty("videoRenderer",out var video))continue;
                var id=video.Str("videoId");var title=Label(video,"title");
                if(!Regex.IsMatch(id,@"\A[a-zA-Z0-9_-]{11}\z")||title.Length is 0 or >260||results.Any(r=>r.Id==id))continue;
                string channel=Label(video,"ownerText");
                results.Add(new(id,title,channel.Length>0?channel:Label(video,"longBylineText"),Label(video,"lengthText")));
                if(results.Count==4)return results.ToArray();
            }
        }
        return results.ToArray();
    }
    public static async Task<HistoryVideo[]> Search(string title,CancellationToken cancel){
        using var request=new HttpRequestMessage(HttpMethod.Get,SearchUrl(title));
        request.Headers.UserAgent.ParseAdd("RelayGameLibrary/0.12 (Windows)");
        using var response=await http.SendAsync(request,cancel);
        response.EnsureSuccessStatusCode();
        var html=await response.Content.ReadAsStringAsync(cancel);
        return await Task.Run(()=>ReadResults(html),cancel);
    }
}
internal sealed partial class Window {
    readonly Dictionary<string,(DateTime at,HistoryVideo[] items)> historyResults=new(StringComparer.Ordinal);
    CancellationTokenSource? videoSearch;
    async Task SearchHistory(Game game,string ticket){
        if(ticket.Length>24)return;
        videoSearch?.Cancel();
        using var request=CancellationTokenSource.CreateLinkedTokenSource(historyStop.Token);
        videoSearch=request;
        try{
            var title=HistoryVideos.Topic(game);
            if(!historyResults.TryGetValue(title,out var entry)||DateTime.UtcNow-entry.at>TimeSpan.FromMinutes(30)){
                entry=(DateTime.UtcNow,await HistoryVideos.Search(title,request.Token));
                if(request.IsCancellationRequested)return;
                if(entry.items.Length>0){
                    if(historyResults.Count>=64)historyResults.Remove(historyResults.MinBy(x=>x.Value.at).Key);
                    historyResults[title]=entry;
                }
            }
            Send(new{type="historyVideos",game.Id,ticket,entry.items});
        }catch(Exception){
            if(!request.IsCancellationRequested)Send(new{type="historyVideos",game.Id,ticket,error=true});
        }finally{if(videoSearch==request)videoSearch=null;}
    }
    void OpenHistoryVideo(Game game,string id){
        var topic=HistoryVideos.Topic(game);
        if(id=="")Process.Start(Launch.External(HistoryVideos.SearchUrl(topic)))?.Dispose();
        else if(historyResults.TryGetValue(topic,out var entry)&&entry.items.Any(item=>item.Id==id))
            Process.Start(Launch.External("https://www.youtube.com/watch?v="+id))?.Dispose();
    }
}
