using Microsoft.Web.WebView2.Core;
using System.Text.Json;
using static Relay.Files;
namespace Relay;

// Only explicit emulator integration tests launch a game, using isolated save directories.
internal sealed partial class Window {
    async Task RunChecks() {
        Directory.CreateDirectory("artifacts");
        string report=Path.GetFullPath(@"artifacts\ui-test.txt");
        File.WriteAllText(report,"Relay smoke test\n");
        async Task<string> Js(string code)=>await web.CoreWebView2.ExecuteScriptAsync(code);
        async Task Capture(string name){
            await Task.Delay(450);
            using var dest=File.Create(@"artifacts\"+name+".png");
            await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,dest);
        }
        void Check(string stage,bool status){
            File.AppendAllText(report,(status?"PASS ":"FAIL ")+stage+"\n");
            if(!status) Environment.ExitCode=1;
        }
        async Task Dom(string stage,string code){
            var result=await Js(code);
            Check(stage,result=="true");
        }
        async Task WaitFor(string code,int ms){
            for(int i=0;i<ms/150;i++){
                await Task.Delay(150);
                if(await Js(code)=="true")return;
            }
            File.AppendAllText(report,"TIMEOUT "+code+" "+await Js("document.body?.innerText.slice(0,110)")+"\n");
            Environment.ExitCode=1;
        }
        await WaitFor("!!document.querySelector('.card')",45000);
        if(Environment.GetCommandLineArgs().Contains("--test-emulators")){
            Directory.CreateDirectory(@"artifacts\gallery");
            Check("Only official setup links",RomCollection.SetupLink("retroarch")=="https://www.retroarch.com/platforms.html" &&
                RomCollection.SetupLink("cores")=="https://docs.libretro.com/guides/download-cores/" &&
                RomCollection.SetupLink("pcsx2")=="https://pcsx2.net/downloads/" && RomCollection.SetupLink("https://example.org")==null);
            // Capture only a sample profile. Discard personal settings, ownership, activity and profile fields.
            await Js("""
                window.demo={romCores:data.romCores,clients:[],games:[],favorites:[],views:[],plans:{},theme:"volt",density:"normal",sort:"Recent",layout:"grid"};
                window.samples=[
                    "Elden Ring","Celeste","Control Ultimate Edition","Stardew Valley","Hades","Portal 2","Red Dead Redemption 2",
                    "Sonic Mania","Terraria","Death Stranding","Subnautica","Disco Elysium","Frostpunk","No Man's Sky","Half-Life 2",
                    "Super Mario World","Metroid Fusion","Sonic the Hedgehog","Kirby's Adventure","Donkey Kong Country","F-Zero",
                    "Golden Sun","Super Mario Bros. 3","Mario Kart - Super Circuit","Chrono Trigger","Castlevania","Tetris",
                    "Mega Man X","Super Metroid","Final Fantasy VI Advance","EarthBound","Star Fox","Super Mario Kart","Super Mario Land",
                    "Super Mario Bros.","Mega Man 2","Street Fighter II","Super Castlevania IV","Contra","Sonic the Hedgehog 2"
                ].map((name,i)=>{
                    const g=data.games.find(x=>clean(x.title)===clean(name)&&!!x.cover&&(i>=15?x.source==="rom":x.source!=="rom"));
                    if(!g)return null;
                    const {id,title,source,platform,cover,hero,release,historyTopic,genre,hasManual}=g;
                    return {id,title,source,platform,cover,hero,release,historyTopic,genre,hasManual,installed:true,last:100-i,minutes:i<15?Math.round(840/(i+1)):0};
                }).filter(Boolean);
                setData(demo);go("rom");
                """);
            await Dom("Setup and Add ROMs available before import","!!$('[data-act=emulatorSetup]')&&!!$('[data-act=add][data-id=rom]')&&!romGroups.length");
            await Js("$('[data-act=emulatorSetup]').click()");
            await Dom("Core guide covers console profiles","Object.keys(data.romCores).length===12&&Object.keys(data.romCores).every(s=>$('.coreGuide').innerText.includes(consoleNames[s])&&$('.coreGuide').innerText.includes(coreNames[data.romCores[s]]))");
            await Dom("Fresh setup explains PCSX2 selection","$('#emulatorSetup').innerText.includes('pcsx2-qt.exe')&&document.querySelectorAll('#emulatorSetup [data-act=emulatorSite]').length===3");
            await Js("modal.close();setData({...demo,games:samples});go('library')");
            await Task.Delay(1300);
            await Dom("Sample library uses local profile","!data.username&&!data.avatar&&$('#profile').innerText.includes('Local player')&&!!$('.hero')&&romGroups.length>0");
            await Capture("gallery/library");
            await Js("data.theme='tide';accent();go('rom')");
            await Task.Delay(1000);
            await Capture("gallery/roms");
            await Js("$('.romTools [data-act=emulatorSetup]').click()");
            await Capture("gallery/emulators");
            await Dom("ROM toolbar opens setup","!!$('#emulatorSetup [data-act=add][data-id=rom]')");
            if(Environment.GetCommandLineArgs().Contains("--gallery")){
                await Js("go('library');data.theme='iris';accent()");
                await Task.Delay(200);
                await Js("showHistory('rom','','2026-11-21');calendarState.game=calendarState.rows.find(g=>g.title==='Super Mario World').id;drawHistory()");
                await WaitFor("!!$('.historyVideo,.noVideo')",15000);
                await Dom("Gallery includes history video previews","$('.calInfo h2')?.textContent==='Super Mario World'&&document.querySelectorAll('.historyVideo').length===4");
                await Task.Delay(950);
                await Capture("gallery/history");
            }
            await Js("modal.close();data.ps2=true;addGame();$('#modal [data-act=emulatorSetup]').click()");
            await Dom("Configured PCSX2 offers direct import from Add game","!!$('#emulatorSetup [data-act=add][data-id=ps2]')");
            ClientSize=new Size(900,600);await Task.Delay(300);
            await Dom("Emulator guide fits the compact dialog","$('#emulatorSetup').scrollWidth<=$('#emulatorSetup').clientWidth");
            Close();return;
        }
        if(Environment.GetCommandLineArgs().Contains("--test-history")){
            async Task Report(string code)=>File.AppendAllText(report,await Js(code)+"\n");
            Check("Ignore unknown dates",ReleaseHistory.UnixRelease(0,"Steam")==null && ReleaseHistory.UnixRelease(-1,"Steam")==null);
            Check("Public search safely encodes title",HistoryVideos.SearchUrl("A & B").EndsWith("history%20of%20A%20%26%20B"));
            Check("Disambiguate names by system",HistoryVideos.Topic(new Game{Id="rom_test",Platform="NES",Title="Star Voyager"})=="Star Voyager NES");
            Check("Empty video response supports browser fallback",HistoryVideos.ReadResults("<html></html>").Length==0);
            await Report("({total:calendarGames().length,pc:calendarGames('pc').length,rom:calendarGames('rom').length,steam:calendarGames().filter(g=>g.release.source.includes('Steam')).length,days:new Set(calendarGames().map(g=>g.release.date.slice(5))).size,day:todayKey(),matches:eventsOn(todayKey(),'all').map(g=>[g.title,g.release.date,g.release.source])})");
            await Dom("Desktop and console coverage","calendarGames('pc').length>1000&&calendarGames('rom').length>1000");
            await Dom("Calendar date math skips release year and handles leap day","anniversary('2000-02-29','2024-02-29')===24 && !anniversary('2000-02-29','2025-03-01') && !anniversary('2025-12-23','2025-12-23')");
            await Js("$('#nav [data-act=onThisDay]').click()");
            await WaitFor("!!$('#gamingHistory')",2500);
            await Dom("Only past matching month and day","calendarState.rows.length>0&&calendarState.rows.every(g=>anniversary(g.release.date,todayKey())>0)");
            await WaitFor("!!$('.historyVideo,.noVideo')",15000);
            await Report("[calendarState.game,document.querySelectorAll('.historyVideo').length,$('.calInfo')?.innerText]");
            await Capture("history/today");
            await Js("window.smw=all.find(g=>g.platform==='SNES'&&g.title==='Super Mario World');showHistory('rom','','2026-11-21')");
            await Dom("ROM day filter and platform date","calendarState.rows.every(g=>g.source==='rom')&&calendarState.rows.some(g=>g.titleKey===smw.titleKey)");
            await Js("calendarState.game=calendarState.rows.find(g=>g.titleKey===smw.titleKey).id;drawHistory()");
            await WaitFor("!!$('.historyVideo,.noVideo')",15000);
            await Dom("Four live YouTube results for the SNES title","document.querySelectorAll('.historyVideo').length===4&&$('.historyVideo').dataset.value.length===11");
            await Report("[...document.querySelectorAll('.historyVideo strong')].map(n=>n.textContent)");
            await Capture("history/rom");
            await Dom("Older replies cannot replace current results","(()=>{historyVideos({ticket:'stale',id:calendarState.game,items:[]});return !!$('.historyVideo')})()");
            await Js("if(calendarState.rows.length>1){window.oldPick=calendarState.game;perform('dayGame','random')}else window.oldPick=''");
            await Dom("Shuffle avoids repeat","calendarState.game!==oldPick");
            await Js("perform('historyMode','pc')");
            await Dom("PC only","calendarState.rows.every(g=>g.source!=='rom')");
            await Js("showHistory('all','','1950-01-01')");
            await Dom("Empty day has guidance","!!$('#gamingHistory .empty')");
            await Js("modal.close()");
            await Task.Delay(150);
            await Js("window.pcTitle=all.find(g=>g.title==='Cyberpunk 2077'&&g.source==='steam')||calendarGames('pc')[0];inspect(pcTitle.id)");
            await WaitFor("!!$('dialog [data-act=titleHistory]')",4000);
            await Js("$('dialog [data-act=titleHistory]').click()");
            await WaitFor("!!$('.historyVideo,.noVideo')",15000);
            await Dom("Game details open its own history","calendarState.game===pcTitle.id&&calendarState.single&&!!$('.historyVideo')");
            await Capture("history/pc");
            ClientSize=new Size(900,600);await Task.Delay(300);
            await Dom("Compact calendar fits the dialog","$('#gamingHistory').scrollWidth<=$('#gamingHistory').clientWidth");
            await Js("perform('editRelease');$('#customDay').value='1996-02-29';perform('saveDate',pcTitle.id)");
            await WaitFor("pcTitle.release?.date==='1996-02-29'",2500);
            await Dom("Custom release date appears on leap day","eventsOn('2024-02-29','pc').some(g=>g.titleKey===pcTitle.titleKey)");
            await Js("perform('resetDate',pcTitle.id)");
            await WaitFor("pcTitle.release?.source!=='Your date'",2500);
            await Js("modal.close();stopHistory()");
            Close();return;
        }
        if(Environment.GetCommandLineArgs().Contains("--test-personal")){
            await Js("go('library');settings();perform('theme','iris');perform('density','compact')");
            await WaitFor("document.documentElement.dataset.theme==='iris' && data.density==='compact'",3500);
            await Task.Delay(350);

            await Dom("Six themes and live size preview","document.querySelectorAll('.palette button').length===6 && getComputedStyle($('.play')).backgroundColor==='rgb(184, 161, 255)'");
            await Js("welcome()");
            await Capture("refine/welcome");
            await Js("modal.close()");
            await Task.Delay(200);
            Check("Save appearance without touching real preferences",prefs.Theme=="iris"&&prefs.Density=="compact");
            await Js("go('local');window.vodka=all.find(g=>g.source==='local'&&g.title.includes('Vodka 0.9.1'));inspect(vodka.id,'Launch options')");
            await WaitFor("!!$('dialog [data-act=overlaySettings]')",4000);
            await Dom("GTA Vodka installed once with Steam setup", "all.filter(g=>g.source==='local'&&g.title.includes('Vodka')).length===1&&vodka.installed&&!!$('dialog [data-act=play]')");
            var local=library.Games.Values.First(g=>g.Source=="local"&&g.Title.Contains("Vodka 0.9.1"));
            var localPlan=Launch.Plan(library,prefs,local);
            Check("Live local target supports Steam without launching GTA",System.Diagnostics.FileVersionInfo.GetVersionInfo(localPlan.FileName).ProductVersion=="0.9.1"&&SteamRomOverlay.CanRoute(local,prefs)&&SteamRomOverlay.Supported(localPlan));
            Check("Store URI and arbitrary argument lists excluded",!SteamRomOverlay.Supported(Launch.External("steam://rungameid/1"))&&!SteamRomOverlay.Supported(Launch.Exe(localPlan.FileName,"--unused")));
            await Js("perform('tab','Organize');perform('stage','backlog');$('#collections').value='Weekend, Co-op';$('dialog [data-act=commitPlan]').click()");
            await WaitFor("stateFor(vodka).status==='backlog'&&tab==='Overview'",3000);
            await Js("go('library');filters={...filters,source:'pc',availability:'installed',tag:'Weekend',status:'backlog'};extended=true;paint()");
            await Dom("Stacked filters select one installed PC title","chosenGames.length===1&&chosenGames[0]===vodka");
            await Js("perform('saveView');$('#viewName').value='Weekend test';perform('commitView')");
            await WaitFor("viewName==='Weekend test'&&!modal.open",3000);
            await Js("perform('clearFilters');perform('view','Weekend test')");
            await Dom("Saved filter restores search criteria","chosenGames.length===1&&chosenGames[0]===vodka && filters.tag==='Weekend'&&filters.source==='pc'");
            await Capture("refine/filtered");
            await Js("perform('pickGame')");
            await Dom("Picker respects filter and waits for Play","!!$('.suggestion [data-act=play]')&&$('.suggestion [data-act=play]').dataset.id===vodka.id");
            await Js("modal.close();perform('deleteView','Weekend test');perform('confirmView','Weekend test')");
            await WaitFor("!data.views.some(v=>v.name==='Weekend test')",2500);
            await Js("go('library');window.dupe=[...groups.values()].find(f=>f.length>1 && f[0].source!=='rom')||romGroups.find(f=>f.length>1);window.alt=dupe.at(-1);inspect(alt.id,'Organize')");
            await WaitFor("!!$('#preferred')",3000);
            await Js("$('#preferred').value=alt.id;$('#hideTitle').checked=true;perform('commitPlan',alt.id)");
            await WaitFor("stateFor(alt).hidden && alt.family[0]===alt",3500);
            await Dom("Hide all copies and retain preferred edition","!chosenGames.some(g=>g.titleKey===alt.titleKey)");
            await Js("modal.close();filters.visibility='hidden';paint()");
            await Dom("Hidden games remain accessible","chosenGames.includes(alt)");
            await Js("go('library');filters.availability='installable';extended=true;paint();perform('batch');[...document.querySelectorAll('[data-batch]')].slice(0,2).forEach(b=>b.click())");
            await Dom("Select two installable games","batchIds.size===2 && [...batchIds].every(id=>canInstall(byId.get(id)))");
            await Capture("refine/batch");
            await Js("perform('batchCommit')");
            await WaitFor("page==='downloads'&&[...batchIds].every(queued)",4000);
            Check("Batch queue routed to Downloads without installing",prefs.InstallQueue.Count>=2&&installRequests.Count==0);
            await Js("go('library');extended=true;filters.source='pc';filters.availability='installed';paint()");
            await Capture("refine/library");
            ClientSize=new Size(900,600);await Task.Delay(400);

            if(await Js("$('#page').scrollWidth>$('#page').clientWidth")=="true")File.AppendAllText(report,await Js("[...document.querySelectorAll('#page *')].filter(n=>n.getBoundingClientRect().right>$('#page').getBoundingClientRect().right+1||n.scrollWidth>n.clientWidth+8).slice(-12).map(n=>[n.className,n.scrollWidth,n.clientWidth])")+"\n");
            await Dom("Compact filters fit","$('#page').scrollWidth<=$('#page').clientWidth && $('.opts').scrollWidth<=$('.opts').clientWidth");
            await Capture("refine/narrow");
            Close();return;
        }
        if(Environment.GetCommandLineArgs().Contains("--test-rom-overlay")){
            await Js("go('rom')");
            await WaitFor("!!$('.systems [data-act=overlaySettings]')",4000);
            await Js("$('.systems [data-act=overlaySettings]').click()");
            await Dom("Steam ROM shortcut detected and enabled","!!$('#overlaySettings [data-id=off]') && overlayMode()==='On'");
            await Js("modal.close()");
            await CheckSteamOverlay(Check);
            Close();return;
        }
        if(Environment.GetCommandLineArgs().Contains("--test-family")){
            await Js("go('steam')");
            await Dom("Both Steam sync buttons","!!$('[data-act=syncFamily]') && !!$('[data-act=owned]')");
            await Dom("Six Steam family members read from local profile","data.steamFamily.members===6");
            await Capture("steam-family");
            if(library.FamilySynced>0){
                await Js("perform('scope','family')");
                await Dom("Active family cache reload","data.steamFamily.shared>0 && all.filter(g=>g.shared).length===data.steamFamily.shared && [...document.querySelectorAll('.card')].every(n=>byId.get(n.dataset.id).shared)");
                await Dom("Shared games have copy information","all.filter(g=>g.shared).every(g=>g.shared.owners.length>0 && g.source==='steam')");
                await Capture("steam-shared");
            }
            await Js("go('launchers')");
            await Dom("Epic, EA and Ubisoft official sign-in","document.querySelectorAll('[data-act=signIn]').length===3");
            await Js("go('origin')");
            await Capture("ea-account");
            var sample=CheckFamily(Check);
            library=sample;
            Send(library.View(new Preferences()));
            await WaitFor("data.steamFamily.shared===2",3000);
            await Js("go('steam');$('[data-act=scope][data-id=family]').click()");
            await Dom("Family filter and badges","scope==='family' && document.querySelectorAll('.card').length===2 && $('#page').innerText.includes('Owned + shared')");
            await Js("inspect('steam_11')");
            await WaitFor("modal.open && !!$('dialog [data-act=install]')",3500);
            await Dom("Lenders and snapshot availability","modal.innerText.includes('Member A, Member B') && modal.innerText.includes('1 available at sync')");
            Close();return;
        }
        if(Environment.GetCommandLineArgs().Contains("--test-ra")){
            await Js("go('rom')");
            await WaitFor("!!$('.systems [data-act=raSetup]')",4000);
            await Js("$('.systems [data-act=raSetup]').click()");
            await Dom("RetroAchievements setup and emulator shortcuts","!!$('#raSetup [data-id=retroarch]') && !!$('#raSetup [data-act=raSync]') && !!$('#raSetup [data-id=key]')");
            await Capture("retro-achievements");
            await Js("modal.close()");
            await Task.Delay(200);
            await Js("inspect(all.find(g=>g.source==='rom' && g.platform==='PS').id,'Achievements')");
            await WaitFor("!!$('#raId')",3000);
            await Dom("Disc link available in ROM achievements tab","!!$('#raId') && !!$('dialog [data-act=raLink]')");
            await Js("modal.close()");
            var snapshot=library.Roms.Ra;
            library.Roms.Ra=await CheckRetro(Check);
            Send(library.View(prefs));
            await WaitFor("data.ra.user==='Tester'",4000);
            await Js("perform('raBrowse')");
            await Dom("Achievements filter picks supported edition","romGroupsList().length===1 && romGroupsList()[0].retroId===1 && romGroupsList()[0].unlocked===1");
            await Js("inspect(romGroupsList()[0].id,'Achievements')");
            await WaitFor("!!$('dialog .award')",3000);
            await Dom("ROM award details and refresh controls","$('dialog').innerText.includes('Test unlocked') && $('dialog').innerText.includes('Test locked') && !!$('dialog [data-act=raGame]') && !!$('dialog [data-act=raOpen]')");
            await Capture("retro-fixture");
            await Js("go('achievements');query='Sonic the Hedgehog';paint()");
            await Dom("Matched ROM joins all-platform Achievements","[...document.querySelectorAll('.listitem')].some(el=>byId.get(el.dataset.id)?.retroId===1)");
            await Dom("Two ROM copies sharing a set count once","(()=>{const g=all.find(x=>x.retroId===1),first=achievements();all.push({...g,id:'rom_secondcopy'});try{return first===achievements()}finally{all.pop()}})()");
            library.Roms.Ra=snapshot;
            Close();
            return;
        }
        if(Environment.GetCommandLineArgs().Contains("--test-wheel")){
            var manual=library.Roms.Media.Values.First(r=>r.Manual?.File=="Super Mario World (en).pdf").Manual!;
            await CheckWheel(await ManualReader.LoadBook(await manual.Fetch()),Check);
            Close();
            return;
        }
        if(Environment.GetCommandLineArgs().Contains("--test-game-manual")){
            await CheckGameManual(Check);
            Close();
            return;
        }
        await Capture("library");
        File.AppendAllText(report,await Js("({titles:groups.size,entries:all.length,installed:all.filter(g=>g.installed).length,total:all.reduce((a,g)=>a+g.total,0),unlocked:all.reduce((a,g)=>a+g.unlocked,0),lists:all.filter(g=>g.total).length,contacts:data.friends.length,errors:data.warnings})")+"\n");
        if(library.Games.Count==0){Close();return;}
        Check("Scan completed without warnings",library.Warnings.Count==0);
        var plans=0;
        foreach(var g in library.Games.Values.Where(g=>g.Installed)){
            try {var plan=Launch.Plan(library,prefs,g);if(plan.FileName.Length>0)plans++;}
            catch(Exception ex){File.AppendAllText(report,"Launch plan failed "+g.Id+" "+ex.Message+"\n");}
        }
        Check($"{plans} installed launch targets resolved without executing",plans==library.Games.Values.Count(g=>g.Installed));
        var samples=new Dictionary<string,object>();
        foreach(var (folder,match) in new Dictionary<string,string>{
            ["GB"]="Tetris (World)",["GBC"]="Legend of Zelda",["GBA"]="Mother 3 (Eng",["NES"]="Super Mario Bros. (World)",
            ["SNES"]="Chrono Trigger",["MD"]="3 Ninjas",["GG"]="000 Sonic Chaos",["MS"]="Action Fighter",
            ["NGP"]="Renketsu",["NGC"]="Biomotor",["NEOGEO"]="mslug.zip",["PS"]="Ridge Racer"
        }){
            var item=library.Games.Values.FirstOrDefault(g=>g.Source=="rom" && g.Platform==folder && g.Installed &&
                Path.GetFileName(g.Target).StartsWith(match,StringComparison.OrdinalIgnoreCase));
            if(item==null)continue;
            var plan=Launch.Plan(library,prefs,item);
            samples[folder]=new{plan.FileName,plan.WorkingDirectory,args=plan.ArgumentList};
        }
        if(library.Roms.Index.Count>0)Check("Representative launch plan per system",samples.Count==12);
        File.WriteAllText(@"artifacts\rom-plans.json",JsonSerializer.Serialize(samples));
        var fixture=Path.GetFullPath(@"artifacts\Fixture & Test.gba");
        File.WriteAllBytes(fixture,[]);
        var dummy=new Entry(fixture,Application.ExecutablePath,"Test ROM");
        var p=new Preferences();p.Added.Add("rom_test",dummy);
        var testGame=new Game{Id="rom_test",Target=dummy.File,Installed=true};
        var rom=Launch.Plan(library,p,testGame);
        Check("ROM supplied as a single file argument",rom.ArgumentList.Count==1 && rom.ArgumentList[0]==dummy.File);
        if(library.Roms.HasPs2){
            var disc=Path.GetFullPath(@"artifacts\PS2 test & configuration.iso");
            File.WriteAllBytes(disc,[]);
            var discEntry=new Entry(disc,library.Roms.Pcsx2,"Disc test");
            var discPrefs=new Preferences();discPrefs.Added["rom_disc"]=discEntry;
            var tempLib=new Library();tempLib.Local(discPrefs);
            var ps2Game=tempLib.Games["rom_disc"];
            var ps2=Launch.Plan(tempLib,discPrefs,ps2Game);
            Check("PS2 disc opens in PCSX2",ps2Game.Platform=="PS2" && !ps2.UseShellExecute &&
                ps2.FileName==library.Roms.Pcsx2 && ps2.ArgumentList.SequenceEqual(new[]{"-nogui","-fullscreen","--",disc}));
        }
        p.Overrides.Add("steam_123",Application.ExecutablePath);
        Check("Custom EXE overrides missing launcher",Launch.Plan(library,p,new Game{Id="steam_123"}).FileName==Application.ExecutablePath);
        Check("Store search encoded",Launch.Store("steam","A & B").EndsWith("A%20%26%20B"));
        // The live catalog can have changed since the last production run.
        var snapshotPath=Path.GetFullPath(Path.Combine("artifacts","snapshot-"+Guid.NewGuid().ToString("N")+".json.gz"));
        library.SaveSnapshot(snapshotPath);
        var offline=Read<Library>(snapshotPath);
        File.Delete(snapshotPath);
        var permanent=library.Games.Values.Where(g=>!g.FamilyOnly && g.Source is not ("rom" or "local")).ToArray();
        Check("Independent catalog reload",offline.Games.Count==permanent.Length && offline.Games.Values.Sum(g=>g.Unlocked)==permanent.Sum(g=>g.Unlocked));
        Check("Existing catalog entries retained",Read<Library>(Files.Data).Games.Values.Where(g=>g.Origin!="Steam Families").All(g=>offline.Games.ContainsKey(g.Id)));
        Check("Family-only titles remain separate from permanent installs and play history",library.Games.Values.Where(g=>g.FamilyOnly).All(g=>!offline.Games.ContainsKey(g.Id) && g.Shared!=null));
        Check("Retained catalog art",offline.Games.Values.Where(g=>g.Cover!="").All(g=>File.Exists(Path.Combine(Art,g.Cover))));
        await Dom("Hero and covers rendered","document.querySelector('.hero img')?.naturalWidth>0 && document.querySelector('.card img')?.naturalWidth>0");
        await Dom("Game sort order","(()=>{const games=all.slice().sort(orderGames);return games.every((g,i)=>!i||g.last<=games[i-1].last) && !storeTerm && !document.querySelector('#toast.show')})()");
        await Dom("Carousel advances","(()=>{let id=$('.hero .title').dataset.id;$('.arrows button:last-child').click();return $('.hero .title').dataset.id!==id})()");
        await Dom("Installed filter","(()=>{document.querySelector('[data-act=scope][data-id=installed]').click();return [...document.querySelectorAll('.card')].every(x=>byId.get(x.dataset.id).installed)})()");
        await Dom("Search","(()=>{let q=$('#query'); q.value='cyberpunk 2077';q.dispatchEvent(new Event('input',{bubbles:true}));return document.querySelectorAll('.card').length===1})()");
        await Js("$('.card').click()");
        await WaitFor("!!document.querySelector('dialog[open] .tabs')",2000);
        await Dom("Steam Input shortcut in game details","!!$('dialog [data-act=steamInput][data-id=steam_1091500]')");
        await Js("$('.tabs button:nth-child(2)').click()");
        await WaitFor("!!document.querySelector('dialog .award')",2000);
        await Capture("detail");
        await Dom("Detailed Steam progress","detail?.awards.length>10 && detail.awards.some(a=>a.earned)");
        await Dom("Launch options","(()=>{$('.tabs button:last-child').click();return !!$('dialog [data-act=override]')})()");
        await Dom("EXE suggestions", "!!document.querySelector('dialog [data-act=candidate]')");
        await Capture("direct");
        var cp=library.Games["steam_1091500"];
        var directPaths=Direct.Options(cp);
        if(directPaths.Length>0){
            p.Overrides[cp.Id]=directPaths[0];
            var plan=Launch.Plan(offline,p,cp);
            Check("Direct plan uses chosen executable",plan.FileName==directPaths[0] && !plan.UseShellExecute);
            p.Overrides.Remove(cp.Id);
            Check("Reset returns to Steam",Launch.Plan(offline,p,cp).FileName=="steam://rungameid/1091500");
        }
        var tmp=Path.GetFullPath(@"artifacts\test-prefs.json");
        p.Favorites.Add(cp.Id);Save(tmp,p);
        Check("Favorites and ROMs round trip",Read<Preferences>(tmp).Favorites.Contains(cp.Id)&&Read<Preferences>(tmp).Added["rom_test"]==dummy);
        p.Favorites.Clear();Save(tmp,p);
        Check("Preference backup retained",Read<Preferences>(tmp+".bak").Favorites.Contains(cp.Id)&&Read<Preferences>(tmp).Favorites.Count==0);
        Check("Rejected missing executable",MissingExe());
        static bool MissingExe(){
            try {Launch.Exe("invalid");return false;}
            catch(FileNotFoundException){return true;}
        }
        await Js("go('achievements')");
        await Capture("achievements");
        await Dom("Progress records","!!$('.recent') && !!$('.tracks')");
        await Dom("Contact list","(()=>{go('friends');return !!$('.person')})()");
        Check("HID gamepad and joystick detection",
            ControllerDevices.Identify(0x3537,0x10b8,1,5,"",false)?.Mode=="Native HID" &&
            ControllerDevices.Identify(0x2dc8,0x6012,1,4,"",false)?.Mode=="Native HID" &&
            ControllerDevices.Identify(0x2dc8,0x310b,1,5,"",true)?.Mode=="XInput" &&
            ControllerDevices.Identify(0x3537,0x10c6,1,5,"",true)?.Mode=="XInput" &&
            ControllerDevices.Identify(0x3434,0x0ea0,1,5,"",false)?.Auxiliary==true &&
            ControllerDevices.Identify(0x3434,0x0ea0,1,6,"",false)==null &&
            ControllerDevices.Identify(1,1,1,5,"Other",false)?.Mode=="HID interface");
        Check("Controller links target Steam settings and game override only",
            SteamInput.Open(library,"settings").FileName=="steam://open/settings/controller" &&
            SteamInput.Open(library,"steam_1091500").FileName=="steam://gameproperties/1091500/controller" &&
            !SteamInput.Supported(new(){Id="steam_12/other"})&&!SteamInput.Supported(new(){Id="gog_1"})&&
            !SteamInput.Supported(new(){Id="steam_0"})&&!SteamInput.Supported(new(){Id="steam_99999999999999"}));
        await Js("$('#nav [data-id=controllers]').click()");
        await WaitFor("!!padState && !!$('.padsDevices')",5000);
        await Dom("Native Windows game controller query","!padState.failed && Array.isArray(padState.pads)");
        File.AppendAllText(report,await Js("padState.pads.map(p=>[p.hardware,p.mode])")+"\n");
        await Dom("Steam settings and game rows","!!$('.padsHero [data-act=steamInput][data-id=settings]') && !!$('.padGame') && [...document.querySelectorAll('.padGame .padAction')].every(x=>x.dataset.id.startsWith('steam_'))");
        await Capture("controllers");
        var before=Environment.GetEnvironmentVariable("SDL_GAMECONTROLLERCONFIG");
        var foot=AnalogTest.Plan("foot");var drive=AnalogTest.Plan("drive");
        Check("HE test launches isolate the keyboard mapping",!foot.UseShellExecute&&
            foot.Environment["SDL_GAMECONTROLLERCONFIG"]!.Contains("leftx:a0,lefty:a1,")&&
            drive.Environment["SDL_GAMECONTROLLERCONFIG"]!.Contains("lefttrigger:+a1,righttrigger:-a1")&&
            AnalogTest.Mapping("foot-flip").Contains("lefty:a1~")&&
            AnalogTest.Mapping("drive-flip").Contains("righttrigger:+a1")&&
            Environment.GetEnvironmentVariable("SDL_GAMECONTROLLERCONFIG")==before);
        Check("Analog endpoints and partial travel",HEStick.Normalize(0)==-100&&HEStick.Normalize(32767)==0&&
            HEStick.Normalize(65535)==100&&HEStick.Normalize(49151)==50);
        if(await Js("!!$('.padOther [data-act=analog]')")=="true"){
            await Js("$('.padOther [data-act=analog]').click()");
            await WaitFor("heOpen() && !!heInfo && $('#heW small').textContent.includes('mm')",4000);
            await Dom("K10 profile reports and live axes", "!!heInfo && [1,2,3].includes(heInfo.profile) && $('#heY').textContent.includes('%')");
            await Capture("gta-analog");
            await Dom("Existing game or launcher prevents duplicate start","!heInfo?.running || $('#heLaunch').disabled");
            await Js("$('.heChoices [data-id=drive]').click()");
            await Dom("Driving preset selection","heMode==='drive' && $('.heChoices .chosen').dataset.id==='drive'");
            await Js("modal.close()");
            await WaitFor("!heActive",2000);
            await Task.Delay(180);
            Check("Stop polling at dialog close",analogSession==null);
        }
        await Js("$('#query').value='Cyberpunk 2077';$('#query').dispatchEvent(new Event('input',{bubbles:true}))");
        await Dom("Game-specific controller search","!!$('.padGame [data-act=steamInput][data-id=steam_1091500]')");
        await Js("window.realPads=padState;receivePads({type:'pads',pads:[{name:'8BitDo Ultimate 2 Wireless',hardware:'2DC8:6012',mode:'Native HID'},{name:'Keychron K10 HE',hardware:'3434:0EA0',mode:'Keyboard gamepad interface',auxiliary:true}]})");
        await Dom("Hotplug preserves search and separates keyboard","padCount()===1 && !!$('.padOther') && $('.padRow .pill').textContent==='Native HID' && $('#query').value==='Cyberpunk 2077'");
        await Js("receivePads({type:'pads',pads:[]})");
        await Dom("Disconnect clears controller badge","padCount()===0 && !$('.padRow') && !$('#nav [data-id=controllers] .count')");
        await Js("receivePads(window.realPads);delete window.realPads");
        await Js("go('library');window.realPads=padState;receivePads({type:'pads',pads:[]});receivePads({type:'pads',pads:[{name:'Test gamepad',hardware:'3537:10B8',mode:'Native HID'}]})");
        await Dom("New pad offers Steam Input without forcing navigation","page==='library' && !!$('#toast.show [data-act=padSetup]') && getComputedStyle($('#toast [data-act=padSetup]')).pointerEvents==='auto'");
        await Js("go('controllers');receivePads(window.realPads);delete window.realPads;$('#toast').classList.remove('show')");
        CheckDownloads(Check);
        await Js("go('downloads')");
        await WaitFor("dlReady && !!$('.dlManagers')",8000);
        await Dom("Downloads and all launchers","document.querySelectorAll('.dlPlatform').length===9 && !!$('.dlMain') && !transfers.issues.length");
        await Capture("downloads");
        var savedQueue=prefs.InstallQueue;
        prefs.InstallQueue=[];SendTransfers(); // In-memory queue only in diagnostics.
        await Js("$('#actions [data-act=dlAdd]').click()");
        await Dom("Picker only includes uninstalled titles","!!$('#dlMatches button') && [...document.querySelectorAll('#dlMatches button')].every(x=>!byId.get(x.dataset.id).installed)");
        await Js("$('#dlSearch').value='fallout';$('#dlSearch').dispatchEvent(new Event('input'))");
        await Capture("install-list");
        await Dom("Picker filters games","!!$('#dlMatches button') && [...document.querySelectorAll('#dlMatches button')].every(x=>byId.get(x.dataset.id).searchKey.includes('fallout'))");
        await Js("$('#dlMatches [data-value=add]').click()");
        await WaitFor("transfers.queue.length===1 && !!$('#dlMatches [data-value=remove]')",2000);
        await Js("$('#dlMatches [data-value=add]').click()");
        await WaitFor("transfers.queue.length===2",2000);
        await Js("$('.dlFoot button').click()");
        await WaitFor("!modal.open && document.querySelectorAll('.planned').length===2",2000);
        string first=prefs.InstallQueue.FirstOrDefault()??"";
        await Js("$('.planned [data-value=down]:enabled').click()");
        await WaitFor("!!$('.planned [data-value=up]:enabled')",1800);
        await Task.Delay(150);
        Check("Picker and reorder through the app bridge",first!="" && prefs.InstallQueue.Count==2 && prefs.InstallQueue[1]==first);
        await Js("$('.planned [data-value=remove]').click()");
        await WaitFor("transfers.queue.length===1",2000);
        await Dom("Remove an item and retain the next action","document.querySelectorAll('.planned').length===1 && $('.dlSection [data-act=install]')?.dataset.id===transfers.queue[0]");
        await Js("$('.planned .dlTitle').click()");
        await WaitFor("!!$('dialog[open] [data-act=nav][data-id=downloads]')",2500);
        await Js("$('dialog [data-act=nav][data-id=downloads]').click()");
        await WaitFor("!modal.open && page==='downloads'",2000);
        prefs.InstallQueue=savedQueue;SendTransfers();
        const string sampleList="""
          receiveTransfers({...transfers,queue:all.filter(g=>g.route==='install'&&!g.installed).slice(0,2).map(g=>g.id),
           jobs:[{source:'gog',key:'file_test',title:'Sample file',kind:'Store file',state:'Downloading',done:37500000,total:100000000,canPause:true,canCancel:true},
                 {source:'steam',key:'steam_test',title:'Sample game',state:'Paused',kind:'Install',done:5678000000,total:8000000000}]})
          """;
        await Js(sampleList);
        await Dom("Transfer controls separated by source","document.querySelectorAll('.planned').length===2 && document.querySelectorAll('[data-act=fileJob]').length===2 && !!$('.dlRow [data-act=manager]') && !!$('.planned [data-value=up]:enabled') && !!$('[aria-valuenow=\"37\"]')");
        await Capture("download-fixture");
        await Dom("Stores","(()=>{go('stores');return document.querySelectorAll('.tile').length>=8})()");
        await Js("query='Cyberpunk 2077';header();compare()");
        await WaitFor("!!offers.steam&&!!offers.gog",15000);
        await Dom("Steam store lookup", "offers.steam.items.some(x=>x.id==='1091500')");
        await Dom("GOG store lookup", "offers.gog.items.some(x=>x.title==='Cyberpunk 2077')");
        await Task.Delay(600); await Capture("stores");
        await Dom("Launchers","(()=>{go('launchers');return !!$('[data-act=routes]')})()");
        await Capture("launchers");
        await Dom("Local games and ROM picker","(()=>{addGame();return document.querySelectorAll('dialog [data-act=add]').length===(data.ps2?3:2)})()");
        await Js("go('epic')");
        await Capture("epic");
        if(library.Roms.Index.Count>0){
            await Js("go('rom')");
            await WaitFor("!!$('.romcard .romPlay')",4000);
            await Task.Delay(1500);
            await Capture("roms");
            await Dom("ROM system filters","document.querySelectorAll('[data-act=console]').length>=13");
            if(library.Roms.HasPs2)await Dom("PS2 disc picker","!!$('.systems [data-act=add][data-id=ps2]')");
            await Dom("GBA system selection","(()=>{$('[data-act=console][data-id=GBA]').click();return !!$('.romcard')&&[...document.querySelectorAll('.romcard')].every(x=>byId.get(x.dataset.id).platform==='GBA')})()");
            await Js("$('#query').value='Mother 3';$('#query').dispatchEvent(new Event('input',{bubbles:true}))");
            await Dom("Mother 3 translation preferred","byId.get($('.romcard').dataset.id).edition.includes('Eng')");
            await Js("$('.romcard').click()");
            await WaitFor("!!$('dialog[open] #edition')",3000);
            await Dom("Version picker","$('#edition')?.options.length>=2");
            await Capture("rom-detail");
            if(library.Roms.Media.Count>0){
                var books=library.Roms.Media.Values.Where(row=>row.Manual!=null).Select(row=>row.Manual!).ToList();
                Check($"{books.Count} manual links scoped to supported sources",books.Count>0 && books.All(b=>Booklet.Trusted(new Uri(b.Address)))
                    && !Booklet.Trusted(new Uri("https://archive.org.example.org/test.pdf")));
                Check("Supplemental artwork on disk",library.Roms.Media.Values.Where(r=>r.Cover!="").All(r=>r.HasCover));
                await Dom("ROM PDF attachment control","!!$('dialog [data-act=attachManual]')");
                await Js("go('rom');$('#romMedia').value='manual';$('#romMedia').dispatchEvent(new Event('change',{bubbles:true}))");
                await Dom("Manual filter","romGroupsList().length>0 && romGroupsList().every(g=>g.hasManual)");
                await Js("inspect(romGroupsList().find(g=>g.platform==='SNES' && g.title==='Super Mario World').id)");
                await WaitFor("!!$('dialog[open] [data-act=manual]')",3000);
                await Dom("In-game manual shortcut hint","$('dialog .bookShortcut kbd')?.textContent==='F10'");
                await WaitFor("!!$('dialog .romMini img')?.naturalWidth",5000);
                await Capture("rom-manual");
                await Js("go('rom')");await Task.Delay(150);
                await Js("inspect(romGroupsList().find(g=>g.title==='Atomix' && g.platform==='GBA').id)");
                await WaitFor("!!$('dialog[open] .romMini img')?.naturalWidth",3000);
                await Dom("Local capture caption and manual fallback","$('dialog .romHero .label').textContent.includes('Game screen') && !!$('dialog [data-act=attachManual]') && !$('dialog [data-act=manual]')");
                await Dom("No shortcut hint without manual","!$('dialog .bookShortcut')");
                await Capture("rom-screen");
                await Js("go('rom');$('#romMedia').value='noart';$('#romMedia').dispatchEvent(new Event('change',{bubbles:true}))");
                await Dom("Missing art filter","romGroupsList().every(g=>!g.family.some(x=>x.cover))");
                await Js("go('rom');$('#romMedia').value='missing';$('#romMedia').dispatchEvent(new Event('change',{bubbles:true}))");
                await Dom("Missing manual filter","romGroupsList().every(g=>!g.hasManual)");
                var sample=books.First(b=>b.File=="Super Mario World (en).pdf");
                var doc=await ManualReader.LoadBook(await sample.Fetch());
                using var page=await ManualReader.Render(doc,0,new Size(850,650),false,1);
                using var inside=await ManualReader.Render(doc,1,new Size(850,650),true,1.25);
                page.Save(@"artifacts\manual-cover.png");
                inside.Save(@"artifacts\manual-page.png");
                Check("Windows PDF reader, second page, zoom and cache",page.Width>200 && inside.Width>850 && doc.PageCount>1 && sample.Cached);
                if(Environment.GetCommandLineArgs().Contains("--test-manuals")){
                    foreach(string file in new[]{"Castlevania II - Belmont's Revenge (en).pdf","Star Trek - 25th Anniversary (USA).pdf"}){
                        var remote=books.First(b=>b.File==file);
                        var downloaded=await remote.Fetch();
                        var checkBook=await ManualReader.LoadBook(downloaded);
                        Check($"Manual download and offline reopen for {file}",checkBook.PageCount>1 && remote.Cached && await remote.Fetch()==downloaded);
                    }
                    await CheckWheel(doc,Check);
                    using var preview=new ManualReader("Super Mario World",doc){Opacity=0,ShowInTaskbar=false};
                    preview.Show(this);
                    await Task.Delay(900);
                    using var shot=new Bitmap(preview.Width,preview.Height);
                    preview.DrawToBitmap(shot,preview.ClientRectangle);
                    shot.Save(@"artifacts\manual-reader.png");
                    preview.Close();
                }
            }
        }
        ClientSize=new Size((int)(960*DeviceDpi/96d),(int)(650*DeviceDpi/96d));
        await Js("go('library')");
        await Capture("compact");
        await Dom("Compact viewport","document.querySelector('main').scrollWidth<=document.querySelector('main').clientWidth && $('#page').scrollWidth<=$('#page').clientWidth");
        await Js("go('controllers')");
        await Capture("controllers-compact");
        await Dom("Compact controller layout","$('#page').scrollWidth<=$('#page').clientWidth && !!$('.padGame .padAction')");
        await Js("go('downloads');"+sampleList);
        await Capture("download-compact-fixture");
        await Dom("Compact Downloads layout","$('#page').scrollWidth<=$('#page').clientWidth && [...document.querySelectorAll('.dlRow')].every(el=>el.scrollWidth<=el.clientWidth+1)");
        await CheckStoreFile(Check,false);
        await CheckStoreFile(Check,true);
        Close();
    }
}



