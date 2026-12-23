using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Relay.Files;
namespace Relay;

internal sealed record Offer(string Platform,string Id,string Title,string Price,string Before,string Image,string Link);
internal static class CatalogSearch {
    static readonly HttpClient client=new(){Timeout=TimeSpan.FromSeconds(9),MaxResponseContentBufferSize=4_000_000};
    public static async Task<Offer[]> Search(string source,string keyword){
        string q=Uri.EscapeDataString(keyword.Trim());
        if(q.Length<2)return [];
        string api=source=="steam" ?
            $"https://store.steampowered.com/api/storesearch/?term={q}&l=english&cc=US":
            $"https://catalog.gog.com/v1/catalog?limit=12&query={q}&order=desc:score&countryCode=US&locale=en-US&currencyCode=USD";
        string content=await client.GetStringAsync(api);
        using var json=JsonDocument.Parse(content);
        var result=new List<Offer>();
        foreach(var item in json.RootElement.GetProperty(source=="steam"?"items":"products").EnumerateArray()){
            string id=item.Str("id");
            if(id.Num()<=0)continue;
            string title,url,img,price="",before="";
            bool has=item.TryGetProperty("price",out var cost)&&cost.ValueKind==JsonValueKind.Object;
            if(source=="steam"){
                if(item.Str("type")!="app")continue;
                title=item.Str("name");
                url="https://store.steampowered.com/app/"+id+"/";
                img=item.Str("tiny_image");
                if(!Regex.IsMatch(img,@"^https://shared(\.akamai|\.fastly)?\.steamstatic\.com/"))img="";
                if(has && cost.Str("currency")=="USD" && cost.Str("final")!=""){
                    var amount=cost.Str("final").Num();var start=cost.Str("initial").Num();
                    price=amount==0?"Free":"$"+(amount/100m).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
                    if(start>amount)before="$"+(start/100m).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
                }
            }else{
                title=item.Str("title");url=item.Str("storeLink");img=item.Str("coverHorizontal");
                if(!url.StartsWith("https://www.gog.com/en/game/"))continue;
                if(!img.StartsWith("https://images.gog-statics.com/"))img="";
                if(has && cost.TryGetProperty("finalMoney",out var money) && money.Str("currency")=="USD"){
                    price=cost.Str("final")=="$0.00"?"Free":cost.Str("final");
                    if(price!=cost.Str("base"))before=cost.Str("base");
                }
            }
            result.Add(new(source,id,title,price!=""?price:"View price",before,img,url));
        }
        return result.OrderByDescending(x=>Slug(x.Title)==Slug(keyword)).ThenByDescending(x=>Slug(x.Title).StartsWith(Slug(keyword))).Take(6).ToArray();
    }
}

internal sealed partial class Window {
    readonly Dictionary<string,string> storeResults=[];
    int searchGeneration;
    async Task Compare(string term) {
        int current=++searchGeneration;
        storeResults.Clear();
        async Task Load(string platform){
            try {
                var items=await CatalogSearch.Search(platform,term);
                if(current!=searchGeneration)return;
                foreach(var item in items) storeResults[platform+"_"+item.Id]=item.Link;
                Send(new{type="offers",term,platform,items});
            }catch(Exception){if(current==searchGeneration)Send(new{type="offers",term,platform,error=true,items=Array.Empty<Offer>()});}
        }
        await Task.WhenAll(Load("steam"),Load("gog"));
    }
}
