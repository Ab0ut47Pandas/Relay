using Microsoft.Data.Sqlite;
using System.Text.Json;
using static Relay.Files;

namespace Relay;

public sealed partial class Library {
    public void Galaxy() {
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"GOG.com","Galaxy");
        string file=Path.Combine(root,"storage","galaxy-2.0.db");
        if(!File.Exists(file)) return;
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=file,Mode=SqliteOpenMode.ReadOnly,Pooling=false,DefaultTimeout=3}.ToString());
        db.Open();
        void Query(string sql,Action<SqliteDataReader> consume) {
            using var cmd=db.CreateCommand();
            cmd.CommandText=sql;
            using var rows=cmd.ExecuteReader();
            while(rows.Read()) consume(rows);
        }
        string user="";
        Query("SELECT DISTINCT userId FROM LibraryReleases",row=>{
            if(user!="") throw new InvalidDataException("Multiple Galaxy accounts detected. Skipping combined import.");
            user=row[0].ToString()!;
        });
        if(!long.TryParse(user,out _))return;
        var art=Path.Combine(root,"webcache",user);
        Query("""
        SELECT l.releaseKey,r.gameId,max(CASE WHEN t.type='title' THEN g.value END),
               max(CASE WHEN t.type='meta' THEN g.value END),max(CASE WHEN t.type='summary' THEN g.value END),
               coalesce(m.minutesInGame,0),d.lastPlayedDate
        FROM LibraryReleases l JOIN ReleaseProperties r USING(releaseKey)
        JOIN GamePieces g ON g.releaseKey=l.releaseKey
        JOIN GamePieceTypes t ON g.gamePieceTypeId=t.id
        LEFT JOIN GameTimes m ON m.userId=l.userId AND m.releaseKey=l.releaseKey
        LEFT JOIN LastPlayedDates d ON d.userId=l.userId AND d.gameReleaseKey=l.releaseKey
        LEFT JOIN UserReleaseProperties u ON u.userId=l.userId AND u.releaseKey=l.releaseKey
        WHERE r.isDlc=0 AND r.isVisibleInLibrary=1 AND ifnull(u.isHidden,0)=0
        AND t.type IN ('title','meta','summary') GROUP BY l.releaseKey
        """,row=>{
            string id=row.GetString(0);
            if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^(steam|gog|origin|uplay|epic|xboxone)_[\w.:@-]+$")) return;
            if(row.IsDBNull(2))return;
            using var title=JsonDocument.Parse(row.GetString(2));
            var name=title.RootElement.Str("title");
            if(string.IsNullOrWhiteSpace(name))return;
            var g=Get(id,name,"Galaxy cache");
            g.Group=row[1].ToString()!;
            if(!row.IsDBNull(3)){
                using var meta=JsonDocument.Parse(row.GetString(3));
                string Tag(string key) => meta.RootElement.TryGetProperty(key,out var list) && list.ValueKind==JsonValueKind.Array ? string.Join(", ",list.EnumerateArray().Take(3).Select(v=>v.ToString())) : "";
                g.Genre=Tag("genres");g.Developer=Tag("developers");
                g.CatalogRelease=ReleaseHistory.UnixRelease(meta.RootElement.Str("releaseDate").Num(),"GOG Galaxy");
            }
            if(!row.IsDBNull(4)) {
                using var msg=JsonDocument.Parse(row.GetString(4));
                g.Info=msg.RootElement.Str("summary");
            }
            g.Minutes=Math.Max(g.Minutes,row.GetInt64(5));
            g.Last=Math.Max(g.Last,Unix(row[6].ToString()!));
            
            string dir=Path.Combine(art,g.Source,g.Key.Replace(":",""));
            if(!Directory.Exists(dir)) return;
            var pics=Directory.GetFiles(dir,"*.webp");
            if(g.Cover.Length==0 || g.Source!="steam") g.Cover=Keep(pics.FirstOrDefault(p=>p.Contains("vertical_cover")));
            if(g.Hero.Length==0 || g.Source!="steam") g.Hero=Keep(pics.FirstOrDefault(p=>p.Contains("_glx_bg_")));
        });
        Active.Add("galaxy");
        var awards=new Dictionary<string,List<Award>>();
        Query("""
        SELECT a.gameReleaseKey, coalesce(n.name,a.apikey), n.description, u.isUnlocked, u.unlockTime, a.rarity, a.isVisible, a.imageUnlockedUrl
        FROM Achievements a JOIN UserAchievements u USING(gameReleaseKey,apikey)
        JOIN LibraryReleases l ON l.releaseKey=a.gameReleaseKey AND l.userId=u.userId
        LEFT JOIN LocalizedAchievements n ON n.gameReleaseKey=a.gameReleaseKey AND n.apikey=a.apikey
             AND n.languageId=(SELECT id FROM Languages WHERE code='en-US' LIMIT 1)
        """,row=>{
            var id=row.GetString(0);
            if(!Seen.Contains(id))return;
            if(!awards.TryGetValue(id,out var list)) awards[id]=list=[];
            var url=row[7].ToString()!;
            list.Add(new(row[1].ToString()!,row[2].ToString()!,row.GetBoolean(3),Unix(row[4].ToString()!),
                url.StartsWith("https://images.gog.com/")?url:"", row.IsDBNull(5)?0:row.GetDouble(5),!row.GetBoolean(6)));
        });
        foreach(var (id,list) in awards) {
            var game=Games[id];
            if(!game.StatsFrom.StartsWith("Steam")) game.Progress("Galaxy cache",list);
        }
    }
}



