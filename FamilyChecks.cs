using SteamKit2.Internal;
using static Relay.Files;
using SharedApp = SteamKit2.Internal.CFamilyGroups_GetSharedLibraryApps_Response.SharedApp;
using Running = SteamKit2.Internal.CFamilyGroupsClient_NotifyRunningApps_Notification;
namespace Relay;

internal sealed partial class Window {
    static Library CheckFamily(Action<string,bool> check){
        static SharedApp Title(uint id,string title,params ulong[] owners){
            var entry=new SharedApp{appid=id,name=title,app_type=EProtoAppType.k_EAppTypeGame};
            entry.owner_steamids.AddRange(owners);
            return entry;
        }
        var excluded=Title(10,"Excluded",9);excluded.exclude_reason=ESharedLibraryExcludeReason.k_ESharedLibrary_LicensePrivate;
        var tool=Title(12,"Tool",9);tool.app_type=EProtoAppType.k_EAppTypeTool;
        var running=new Running{family_groupid=4};
        var active=new Running.RunningApp{appid=11};
        active.playing_members.Add(new Running.PlayingMember{member_steamid=7,owner_steamid=9});
        running.running_apps.Add(active);
        var titles=FamilyLibrary.Create(7,4,[7,8,9],[Title(11,"Test shared game",8,9),Title(11,"Test shared game",9),
            Title(15,"Existing entry",7,8),Title(13,"Just mine",7),Title(14,"Other group",18),excluded,tool],running);
        check("Eligible family titles only, including unplayed games",titles.Titles.Count==2 && titles.Titles[0].Owners.Length==2 && titles.Titles[0].Playing==1);
        check("Unknown availability is not reported as free",FamilyLibrary.Create(7,4,[7,8],[Title(12,"Test",8)],null).Titles.Single().Playing==null);
        var names=new Dictionary<ulong,string>{{7,"You"},{8,"Member A"},{9,"Member B"}};
        var sample=new Library();
        sample.Clients["steam"]="steam.exe";
        var installed=sample.Get("steam_15","Installed sample","Steam manifest");
        installed.Installed=true;installed.Minutes=55;installed.Progress("Steam",[new Award("Existing unlock","",true,10)]);
        sample.MergeFamily(titles,77,4,names);
        sample.MergeFamily(titles,7,2,names);
        check("A different account or family cannot inherit the snapshot",sample.Games.Count==1 && sample.FamilySynced==0);
        var saved=Path.GetFullPath(@"artifacts\family\fixture.json.gz");Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
        Save(saved,titles);
        sample.MergeFamily(Read<FamilyLibrary>(saved),7,4,names);
        var loan=sample.Games["steam_11"];
        check("Profile data, install state and personal achievements preserved",installed.Installed && installed.Minutes==55 &&
            installed.Unlocked==1 && installed.Shared?.OwnCopy==true && !installed.FamilyOnly && loan.FamilyOnly && sample.Games.Count==2);
        check("Family titles install and launch through Steam",InstallRoutes.Start(sample,loan).FileName=="steam://install/11" &&
            Launch.Plan(sample,new(),installed).FileName=="steam://rungameid/15");
        var path=Path.GetFullPath(@"artifacts\family\test-catalog.json.gz");sample.SaveSnapshot(path);
        var data=Read<Library>(path);
        check("Expired loans are not saved as permanent games",data.Games.Count==1 && data.Games.ContainsKey("steam_15") && data.Games.Values.First().Shared==null);
        using var image=FamilyCode("test-stub");
        check("Native QR renderer",image.Height==image.Width && image.Width>=100);
        return sample;
    }
}
