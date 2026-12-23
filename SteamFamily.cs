using QRCoder;
using SteamKit2;
using SteamKit2.Authentication;
using SteamKit2.Internal;
using static Relay.Files;
using SharedApp = SteamKit2.Internal.CFamilyGroups_GetSharedLibraryApps_Response.SharedApp;
using Running = SteamKit2.Internal.CFamilyGroupsClient_NotifyRunningApps_Notification;

namespace Relay;

internal sealed record FamilyTitle(uint Id,string Title,ulong[] Owners,int? Playing);
internal sealed record FamilyLibrary(ulong Account,ulong Group,long Updated,List<FamilyTitle> Titles){
    public FamilyLibrary():this(0,0,0,[]){}
    internal static string PathFor(ulong account)=>Path.Combine(Home,$"steam-family-{account}.json.gz");
    internal static FamilyLibrary Create(ulong account,ulong group,HashSet<ulong> members,IEnumerable<SharedApp> apps,Running? running){
        if(!members.Contains(account) || group==0)throw new FamilyIssue("Steam didn’t return the current family membership.");
        var games=new Dictionary<uint,FamilyTitle>();
        var used=running?.family_groupid==group?running.running_apps.GroupBy(x=>x.appid)
            .ToDictionary(g=>g.Key,g=>g.SelectMany(a=>a.playing_members).Select(m=>m.owner_steamid).Distinct().ToHashSet()):null;
        foreach(var app in apps){
            if(app.appid==0 || app.app_type!=EProtoAppType.k_EAppTypeGame || (int)app.exclude_reason!=0 ||
               string.IsNullOrWhiteSpace(app.name) || app.name.Length>512)continue;
            var owners=app.owner_steamids.Where(members.Contains).Distinct().ToArray();
            if(!owners.Any(id=>id!=account))continue;
            if(games.TryGetValue(app.appid,out var prev))owners=prev.Owners.Union(owners).ToArray();
            int? busy=used==null?null:used.TryGetValue(app.appid,out var lenders)?owners.Count(lenders.Contains):0;
            games[app.appid]=new(app.appid,app.name.Trim(),owners,busy);
        }
        return new(account,group,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),games.Values.ToList());
    }
}
internal sealed class FamilyIssue(string text):Exception(text);
internal record FamilyStep(string Text,string? Challenge=null);
internal static class FamilyService {
    sealed class WaitingDisconnected:Exception {}
    // A separate, temporary Steam session. No desktop session files, saved tokens or password fields.
    internal static async Task<FamilyLibrary> ReadAsync(ulong account,ulong expectedGroup,IProgress<FamilyStep> progress,CancellationToken stop){
        for(int attempt=0;;attempt++){
            try{return await ReadOnce(account,expectedGroup,progress,stop);}
            catch(WaitingDisconnected) when(!stop.IsCancellationRequested && attempt<3){
                progress.Report(new("Steam disconnected. Requesting a fresh code…"));
                await Task.Delay(1200,stop);
            }
        }
    }
    static async Task<FamilyLibrary> ReadOnce(ulong account,ulong expectedGroup,IProgress<FamilyStep> progress,CancellationToken stop){
        var client=new SteamClient();
        var manager=new CallbackManager(client);
        var user=client.GetHandler<SteamUser>()!;
        var family=client.GetHandler<SteamUnifiedMessages>()!.CreateService<FamilyGroups>();
        var connected=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var signedIn=new TaskCompletionSource<EResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var active=new TaskCompletionSource<Running>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(stop);
        var ct=lifetime.Token;
        using var c=manager.Subscribe<SteamClient.ConnectedCallback>(_=>connected.TrySetResult());
        using var d=manager.Subscribe<SteamClient.DisconnectedCallback>(_=>lifetime.Cancel());
        using var l=manager.Subscribe<SteamUser.LoggedOnCallback>(x=>signedIn.TrySetResult(x.Result));
        using var r=manager.SubscribeServiceNotification<FamilyGroupsClient,Running>(n=>{
            if(n.Body.family_groupid==expectedGroup)active.TrySetResult(n.Body);
        });
        async Task Pump(){
            try{while(!ct.IsCancellationRequested)await manager.RunWaitCallbackAsync(ct);}
            catch(Exception){lifetime.Cancel();}
        }
        var callbacks=Pump();
        string stage="connect";
        try{
            client.Connect();
            await connected.Task.WaitAsync(TimeSpan.FromSeconds(25),ct);
            stage="QR request";
            var session=await client.Authentication.BeginAuthSessionViaQRAsync(new AuthSessionDetails {
                DeviceFriendlyName="Relay Game Library",IsPersistentSession=false
            }).WaitAsync(TimeSpan.FromSeconds(30),ct);
            void Challenge()=>progress.Report(new("Scan with Steam Guard in the Steam mobile app.",session.ChallengeURL));
            session.ChallengeURLChanged=Challenge;
            stage="scan";
            Challenge();
            var login=await session.PollingWaitForResultAsync(ct);
            stage="sign-in";
            ct.ThrowIfCancellationRequested();
            progress.Report(new("Checking your Steam account…"));
            user.LogOn(new SteamUser.LogOnDetails{
                Username=login.AccountName,AccessToken=login.RefreshToken,
                LoginID=(uint)Random.Shared.Next(1,int.MaxValue),ShouldRememberPassword=false
            });
            if(await signedIn.Task.WaitAsync(TimeSpan.FromSeconds(30),ct)!=EResult.OK)
                throw new FamilyIssue("Steam declined the temporary sign-in. Your library hasn’t changed.");
            if(user.SteamID?.ConvertToUInt64()!=account)
                throw new FamilyIssue("Sign in with the same account that’s active in the Steam desktop app.");
            progress.Report(new("Reading your Steam Family’s shared games…"));
            stage="membership";
            var membership=await family.GetFamilyGroupForUser(new(){steamid=account,include_family_group_response=true})
                .ToTask().WaitAsync(TimeSpan.FromSeconds(30),ct);
            if(membership.Result!=EResult.OK)throw new FamilyIssue("Steam couldn’t verify your family membership.");
            var group=membership.Body.family_groupid;
            if(membership.Body.is_not_member_of_any_group || group==0)
                return new(account,0,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),[]);
            if(expectedGroup!=0 && expectedGroup!=group)
                throw new FamilyIssue("The family in Steam changed. Refresh your Steam desktop library and try again.");
            stage="members";
            var info=await family.GetFamilyGroup(new(){family_groupid=group,send_running_apps=true})
                .ToTask().WaitAsync(TimeSpan.FromSeconds(25),ct);
            var members=(info.Result==EResult.OK?info.Body:membership.Body.family_group)?.members
                .Select(m=>m.steamid).ToHashSet()??[];
            stage="games";
            var list=await family.GetSharedLibraryApps(new(){family_groupid=group,steamid=account,language="english",
                include_own=true,include_excluded=false,include_non_games=false})
                .ToTask().WaitAsync(TimeSpan.FromSeconds(45),ct);
            if(list.Result!=EResult.OK)throw new FamilyIssue("Steam didn’t return your shared library. The last successful sync is still available.");
            if(list.Body.owner_steamid!=0 && list.Body.owner_steamid!=account)
                throw new FamilyIssue("Steam returned a library for a different account.");
            await Task.WhenAny(active.Task,Task.Delay(950,ct));ct.ThrowIfCancellationRequested();
            return FamilyLibrary.Create(account,group,members,list.Body.apps,active.Task.IsCompletedSuccessfully?active.Task.Result:null);
        }catch(OperationCanceledException) when(stage=="scan" && !stop.IsCancellationRequested){
            throw new WaitingDisconnected();
        }catch(Exception ex) when(ex is not FamilyIssue && !stop.IsCancellationRequested){
            Log("Steam family "+stage,new Exception(ex.GetType().Name));
            throw new FamilyIssue("Steam interrupted the "+stage+" step. Check your connection and try again.");
        }finally{
            lifetime.Cancel();
            if(client.IsConnected){if(user.SteamID!=null)user.LogOff();client.Disconnect();}
            else client.Disconnect();
            await callbacks;
        }
    }
}

internal record FamilyBadge(string[] Owners,bool OwnCopy,int? Playing);

public sealed partial class Library {
    internal ulong FamilyGroup;
    internal long FamilySynced;
    internal int FamilyMembers;
    static ulong CurrentSteamUser(){
        long user=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",0)?.ToString().Num()??0;
        return user>0?(ulong)user+76561197960265728UL:0;
    }
    internal bool IsActiveSteamUser(ulong account)=>account!=0 && CurrentSteamUser()==account && SteamAccount==account.ToString();
    internal object FamilySummary()=>new {synced=FamilySynced,members=FamilyMembers,shared=Games.Values.Count(g=>g.Shared!=null)};
    void LoadFamily(KV group,bool active){
        if(!active || !ulong.TryParse(SteamAccount,out var account) || !ulong.TryParse(group.S("groupid"),out FamilyGroup) || FamilyGroup==0)return;
        var names=new Dictionary<ulong,string>();
        foreach(var row in group.At("members").Values){
            if(!uint.TryParse(row.S("accountid"),out var userId) || userId==0)continue;
            var name=row.S("nickname").Trim();
            if(name=="")name=row.S("name").Trim();
            names[userId+76561197960265728UL]=name==""?"Family member":name;
        }
        FamilyMembers=names.Count;
        var snapshot=Read<FamilyLibrary>(FamilyLibrary.PathFor(account));
        MergeFamily(snapshot,account,FamilyGroup,names);
    }
    internal void MergeFamily(FamilyLibrary snapshot,ulong account,ulong group,Dictionary<ulong,string> names){
        if(account==0 || group==0 || snapshot.Account!=account || snapshot.Group!=group ||
           snapshot.Updated<=0 || snapshot.Titles==null)return;
        FamilySynced=snapshot.Updated;
        foreach(var item in snapshot.Titles){
            if(item==null || item.Id==0 || item.Owners==null || string.IsNullOrWhiteSpace(item.Title))continue;
            var owners=item.Owners.Where(id=>id!=account && (names.Count==0 || names.ContainsKey(id))).Distinct().ToArray();
            if(owners.Length==0)continue;
            string key="steam_"+item.Id;
            if(!Games.TryGetValue(key,out var game)){
                game=Get(key,item.Title,"Steam Families");
                game.FamilyOnly=true;
            }
            Seen.Add(key);
            game.Shared=new(owners.Select(id=>names.GetValueOrDefault(id,"Family member")).ToArray(),
                item.Owners.Contains(account),item.Playing);
        }
    }
}

internal sealed partial class Window {
    static Bitmap FamilyCode(string challenge){
        using var generator=new QRCodeGenerator();
        using var code=generator.CreateQrCode(challenge,QRCodeGenerator.ECCLevel.M);
        using var qr=new PngByteQRCode(code);
        using var stream=new MemoryStream(qr.GetGraphic(6));
        using var img=Image.FromStream(stream);
        return new Bitmap(img);
    }
    bool syncingFamily;
    async Task SyncFamily(){
        if(syncingFamily || test || busy)return;
        var target=library;
        if(!ulong.TryParse(target.SteamAccount,out var account) || !target.IsActiveSteamUser(account)){
            Toast("Open Steam and sign in, then refresh Relay and try again.");return;
        }
        syncingFamily=true;
        var previousTitle=Text;
        try{
            using var cancel=new CancellationTokenSource(TimeSpan.FromMinutes(4));
            using var box=new Form{Text="Relay  /  Steam Families",FormBorderStyle=FormBorderStyle.FixedDialog,
                AutoScaleMode=AutoScaleMode.Dpi,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(466,524),
                MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=true,TopMost=true,BackColor=Color.FromArgb(22,24,30),ForeColor=Color.White};
            var heading=new Label{Text="Sync Steam Family",Font=new Font("Segoe UI",16,FontStyle.Bold),TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(16,11,434,44)};
            var info=new Label{Text="Connecting to Steam…",Bounds=new Rectangle(12,57,442,53),TextAlign=ContentAlignment.MiddleCenter};
            var picture=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(90,114,286,286),Visible=false,BackColor=Color.White};
            var caption=new Label{Text="Approve Relay Game Library for your current Steam account. Relay signs out after the import and keeps the game list locally.",TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(22,404,422,65),ForeColor=Color.Silver};
            var back=new Button{Text="Cancel",Bounds=new Rectangle(165,476,136,33),DialogResult=DialogResult.Cancel,UseVisualStyleBackColor=true,ForeColor=Color.Black};
            box.Controls.AddRange([heading,info,picture,caption,back]);box.CancelButton=back;
            FamilyLibrary? result=null;
            var progress=new Progress<FamilyStep>(step=>{
                if(box.IsDisposed || !box.Visible || cancel.IsCancellationRequested || result!=null)return;
                info.Text=step.Text;
                Text=step.Challenge==null?"Relay · Syncing family":"Relay · Scan with Steam Guard";
                var old=picture.Image;
                picture.Image=step.Challenge==null?null:FamilyCode(step.Challenge);
                picture.Visible=picture.Image!=null;
                old?.Dispose();
            });
            var stop=cancel.Token;
            box.FormClosing+=(_,_)=>cancel.Cancel();
            box.Shown+=async (_,_)=>{
                try{
                    box.BringToFront();box.Activate();
                    var snapshot=await Task.Run(()=>FamilyService.ReadAsync(account,target.FamilyGroup,progress,stop),stop);
                    if(stop.IsCancellationRequested || box.IsDisposed)return;
                    result=snapshot;
                    box.DialogResult=DialogResult.OK;
                }catch(Exception ex){
                    if(box.IsDisposed || !box.Visible)return;
                    string problem=ex is FamilyIssue?ex.Message:ex is OperationCanceledException && stop.IsCancellationRequested?
                        "Sign-in timed out. Choose Sync family to try again.":"Steam couldn’t complete this sync. Check Steam and your connection, then try again.";
                    picture.Visible=false;info.Text=problem;back.Text="Close";
                    caption.Text="Your previous library is unchanged.";
                    Text=box.Text="Relay  /  Steam Families  /  Sync incomplete";
                    if(ex is not OperationCanceledException || !stop.IsCancellationRequested)
                        Log("Steam Families",new Exception(ex is FamilyIssue?problem:ex.GetType().Name));
                }
            };
            var choice=box.ShowDialog(this);
            picture.Image?.Dispose();
            if(choice!=DialogResult.OK || result==null)return;
            if(library!=target || busy || !target.IsActiveSteamUser(account)){
                Toast("The active library changed. Refresh Relay and sync again.");return;
            }
            busy=true;
            try{
                var path=FamilyLibrary.PathFor(account);
                Save(path,result);
                library=await Task.Run(()=>Library.Scan());
                lastJobs=null;
                Send(library.View(prefs));
                int count=library.Games.Values.Count(g=>g.Shared!=null);
                Send(new{type="familyDone",count});
                Toast(result.Group==0?"Steam reports no family for this account.":count!=result.Titles.Count?
                    "Refresh the desktop Steam library to update your family membership.":$"Steam Family synced. {count:N0} shared games.");
            }finally{busy=false;}
        }finally{syncingFamily=false;Text=previousTitle;}
    }
}

