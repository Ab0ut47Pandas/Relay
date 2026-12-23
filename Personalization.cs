using System.Text.Json;
using static Relay.Files;
namespace Relay;

public sealed record TitlePlan(string Status, string[] Tags, bool Hidden, string Preferred);
public sealed record SavedView(string Name,string Source,string Availability,string Status,string Tag,string Visibility,
    bool Favorites,bool Copies,bool Unplayed,string Search,string Sort);

internal sealed partial class Window {
    // Only data owned by the local user goes in preferences. Catalog scans can replace game rows.
    static string ShortLabel(string? value,int limit=40){
        var text=(value??"").Trim();
        if(text.Length>limit || text.Any(char.IsControl))throw new InvalidDataException("Please use a shorter name.");
        return text;
    }
    static string Choice(string value,params string[] options)=>options.Contains(value)?value:throw new InvalidDataException("Invalid library option.");
    static string Stage(string text)=>Choice(text,"","backlog","playing","completed","paused","dropped");
    void Personalize(string action,string id,string value){
        if(value.Length>8192 || id.Length>700)throw new InvalidDataException("This selection is too long.");
        var before=(prefs.Theme,prefs.Density,prefs.Plans,prefs.Views,prefs.InstallQueue);
        try{
            switch(action){
                case "appearance":
                    prefs.Theme=Choice(id,"volt","tide","iris","amber","rose","ice");
                    prefs.Density=Choice(value,"compact","normal","large");
                    break;
                case "planTitle":
                    if(!id.StartsWith("title:",StringComparison.Ordinal)||id.Length<=6)throw new InvalidDataException("Unknown title.");
                    var p=JsonSerializer.Deserialize<TitlePlan>(value,Json)??throw new InvalidDataException();
                    string preferred=p.Preferred??"";
                    if(preferred!="" && !library.Games.ContainsKey(preferred))throw new InvalidDataException("Copy unavailable.");
                    var tags=(p.Tags??[]).Select(s=>ShortLabel(s)).Where(s=>s!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    if(tags.Length>12)throw new InvalidDataException("Choose up to 12 collections per title.");
                    prefs.Plans=new(prefs.Plans);
                    if(Stage(p.Status)=="" && tags.Length==0 && !p.Hidden && preferred=="")prefs.Plans.Remove(id);
                    else prefs.Plans[id]=new(p.Status,tags,p.Hidden,preferred);
                    break;
                case "saveView":
                    var v=JsonSerializer.Deserialize<SavedView>(value,Json)??throw new InvalidDataException();
                    var name=ShortLabel(v.Name);
                    if(name.Length==0)throw new InvalidDataException("Name this view.");
                    var views=prefs.Views.Where(x=>!x.Name.Equals(name,StringComparison.OrdinalIgnoreCase)).ToList();
                    if(views.Count>=24)throw new InvalidDataException("Remove a saved view before adding another.");
                    views.Add(v with {Name=name,Source=Choice(v.Source,"","pc","steam","epic","gog","origin","uplay","xboxone","bnet","minecraft","local","rom"),
                        Availability=Choice(v.Availability,"all","installed","missing","installable"),Tag=ShortLabel(v.Tag),
                        Visibility=Choice(v.Visibility,"visible","hidden","both"),Status=Stage(v.Status),
                        Search=ShortLabel(v.Search,150),Sort=Choice(v.Sort,"Title","Recent","Playtime","Progress","Size")});
                    prefs.Views=views;
                    break;
                case "deleteView":prefs.Views=prefs.Views.Where(x=>x.Name!=id).ToList();break;
                case "queueBatch":
                    var ids=JsonSerializer.Deserialize<string[]>(value,Json)??[];
                    if(ids.Length is <1 or >100)throw new InvalidDataException("Select up to 100 games at a time.");
                    var next=prefs.InstallQueue.ToList();
                    foreach(var key in ids.Distinct()){
                        if(!library.Games.TryGetValue(key,out var g)||!InstallRoutes.Eligible(g)||
                           InstallRoutes.ActionFor(library,g)!="install"||prefs.Overrides.ContainsKey(key))continue;
                        UpdateQueue(next,key,"add");
                    }
                    prefs.InstallQueue=next;
                    break;
                default:return;
            }
            if(!test)Save(Files.Settings,prefs);
        }catch{
            (prefs.Theme,prefs.Density,prefs.Plans,prefs.Views,prefs.InstallQueue)=before;
            throw;
        }
        if(action=="queueBatch"){
            int count=prefs.InstallQueue.Count-before.InstallQueue.Count;
            SendTransfers();
            Send(new{type="batchDone",count});return;
        }
        Send(new{type="personalized",action,prefs.Theme,prefs.Density,prefs.Plans,prefs.Views});
    }
}
