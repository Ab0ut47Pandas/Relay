"use strict";
const consoleNames={GB:"Game Boy",GBC:"Game Boy Color",GBA:"Game Boy Advance",NES:"NES",SNES:"Super Nintendo",MD:"Sega Genesis",MS:"Master System",GG:"Game Gear",NGP:"Neo Geo Pocket",NGC:"Neo Geo Pocket Color",NEOGEO:"Neo Geo",PS:"PlayStation",other:"Other"};
const consoleColors={GB:"#b3d684",GBC:"#54dec5",GBA:"#a1a1fb",NES:"#ff847d",SNES:"#b5a4ff",MD:"#63bfff",MS:"#97c3eb",GG:"#6ce0fa",NEOGEO:"#ffcb63",NGC:"#f9b568",NGP:"#f6cc84",PS:"#74acea"};
const coreNames={gambatte:"Gambatte",mgba:"mGBA",snes9x:"Snes9x",genesis_plus_gx:"Genesis Plus GX",mednafen_ngp:"Beetle NeoPop",pcsx_rearmed:"PCSX ReARMed",fbneo:"FinalBurn Neo",fceumm:"FCEUmm"};
consoleNames.PS2="PlayStation 2";
consoleColors.PS2="#77aeff";
const romName=g=>consoleNames[g.platform]||"ROM";
const usingRetro=()=>/retroarch\.exe$/i.test(detail?.emulator||"");
let systemFilter="all",romGroups=[],pcOnly=false,mediaFilter="all";
function sortCopies(a,b){
 const preferred=stateFor(a).preferred;
 return (preferred?Number(preferred===b.id)-Number(preferred===a.id):0)||b.installed-a.installed||b.last-a.last||(b.rank||0)-(a.rank||0)||b.minutes-a.minutes;
}
function indexRoms(){
 romGroups=[...groups.values()].filter(f=>f[0].source==="rom");
 for(const g of all)g.searchKey=clean(g.title+" "+(g.developer||"")+" "+(g.genre||"")+" "+(g.source==="rom"?romName(g)+" "+g.edition:label(g.source)));
}
function matchMedia(f) {
 if(mediaFilter==="achievements")return f.some(g=>g.retroId);
 if(mediaFilter==="manual")return f.some(g=>g.hasManual);
 if(mediaFilter==="missing")return !f.some(g=>g.hasManual);
 if(mediaFilter==="noart")return !f.some(g=>g.cover);
 return true;
}
function romGroupsList(){
 return romGroups.filter(matchMedia).map(x=>mediaFilter==="achievements"?x.find(g=>g.retroId):x[0]).filter(g=>systemFilter==="all"||(g.platform||"other")===systemFilter);
}
function overlayMode(){
 return data.romOverlay?.disabled?"Off":data.romOverlay?.available?"On":"Setup";
}
function overlaySettings(){
 const enabled=!data.romOverlay?.disabled,available=data.romOverlay?.available;
 openBox(`<div class="content" id="overlaySettings">
 <div class="label">Local games &amp; emulators</div><h2>Steam overlay &amp; Steam Input</h2>
 <p>${available?"The <strong>Relay ROMs</strong> Steam shortcut is connected.":"In Steam, select <strong>Add a Game → Add a Non-Steam Game → Browse</strong>. Choose <strong>Relay ROMs.exe</strong> from the Relay folder, then refresh your library."}</p>
 <p>Relay shares this shortcut across compatible local games, RetroArch, PCSX2 and direct executable launches. It supports one session at a time. Steam games keep their own layouts.</p>
 <p>Press <strong>Shift+Tab</strong> while playing. For controller mapping, open <strong>Relay ROMs → Properties → Controller</strong> in Steam. Ensure the overlay is enabled in Steam settings and shortcut properties.</p>
 <p class="small">Steam groups captures under the shortcut. You can bypass Steam per game in Launch options. Launcher and Microsoft Store handoffs may not support Steam Input.</p>
 <div class="tags">${button("romOverlay",enabled?"off":"on","gamepad-2",enabled?"Disable for ROMs":"Enable for ROMs")}${button("installFolder","","folder-open","Relay folder")}${button("steamInput","settings","settings-2","Controller settings")}</div>
 </div>`);
}
function emulatorSetup(){
 dialogId="";detail=null;
 const links=(id,title)=>button("emulatorSite",id,"external-link",title);
 const cores=new Map();
 for(const [system,core] of Object.entries(data.romCores)){
  if(!cores.has(core))cores.set(core,[]);
  cores.get(core).push(consoleNames[system]||system);
 }
 openBox(`<div id="emulatorSetup" class="content">
 <div class="label">ROMs</div><h2>Emulator setup</h2>
 <p>These links open official sites in your browser. Install the emulator separately and use your own games and firmware.</p>
 <div class="raSteps">
 <section><h3>RetroArch</h3>
 <p>Install the Windows desktop version. In <strong>Online Updater → Core Downloader</strong>, get the core for your system. Keep it in the <strong>cores</strong> folder beside retroarch.exe.</p>
 <div class="tags">${links("retroarch","Get RetroArch")}${links("cores","Core guide")}</div></section>
 <section><h3>PCSX2 · PlayStation 2</h3>
 <p>Run PCSX2 once and configure your own PS2 BIOS. ${data.ps2?"Choose <strong>Add PS2 disc</strong> below.":"Choose <strong>Add ROMs</strong> below, select a PS2 disc image and pick <strong>pcsx2-qt.exe</strong>."}</p>
 <div class="tags">${links("pcsx2","Get PCSX2")}${data.ps2?button("add","ps2","plus","Add PS2 disc"):""}</div></section>
 </div>
 <h3>RetroArch cores by system</h3>
 <dl class="coreGuide">${[...cores].map(([core,names])=>`<div><dt>${e(names.join(" · "))}</dt><dd>${e(coreNames[core]||core)}</dd></div>`).join("")}</dl>
 <div class="row"><p class="grow">Select files for one emulator at a time. Choose <strong>retroarch.exe</strong> or another emulator when prompted. Change it later in <strong>Launch options</strong>.</p>
 ${button("add","rom","plus","Add ROMs","primary")}</div></div>`);
}
function romBar(){
 const ids=Object.keys(consoleNames).filter(k=>romGroups.some(group=>(group[0].platform||"other")===k));
 const count=romGroups.reduce((n,f)=>n+f.length,0);
 const setup=button("emulatorSetup","","wrench","Emulator setup");
 if(!count)return note("gamepad-2","Need an emulator? Find official downloads and the right core for your system.",setup);
 const manuals=romGroups.filter(f=>f.some(g=>g.hasManual)).length;
 const filtered=romGroups.filter(matchMedia);
 return `<div class="systems"><div class="row romTools">
  <div class="grow"><h2>${systemFilter==="all"?"All systems":e(consoleNames[systemFilter])}</h2><div class="small">${number(romGroups.length)} titles · ${number(count)} files · ${number(manuals)} manuals</div></div>
  ${button("onThisDay","rom","calendar","","","This day in ROM history")}
  ${setup}
  ${button("overlaySettings","","monitor-play","Steam overlay · "+overlayMode())}
  ${button("raSetup","","trophy","RetroAchievements")}
  <select id="romMedia" aria-label="Filter ROMs">${Object.entries({all:"All media",achievements:"With achievements",manual:"With manual",missing:"Missing manual",noart:"Missing artwork"}).map(([k,v])=>`<option value="${k}" ${mediaFilter===k?"selected":""}>${v}</option>`).join("")}</select>
  ${data.romFolder?button("romfolder","","folder-open","","","Open ROM folder"):""}
  ${data.ps2?button("add","ps2","plus","Add PS2 disc"):""}
  ${button("add","rom","plus","Add ROMs")}</div>
  <div class="consoles">${["all",...ids].map(id=>{
    const n=id==="all"?filtered.length:filtered.filter(x=>(x[0].platform||"other")===id).length;
    return `<button ${act("console",id)} style="--tone:${consoleColors[id]||"var(--lime)"}" class="system ${systemFilter===id?"sel":""}">${id==="all"?svg("gamepad-2"):"<i></i>"}${id==="all"?"All":consoleNames[id]} <span>${number(n)}</span></button>`;
  }).join("")}</div>
 </div>`;
}
function romVersions(g){
 if(g.family.length===1)return g.edition?`<p class="small section">${e(g.edition)}</p>`:"";
 return `<div class="edition"><span class="label">Version</span><select id="edition" aria-label="Game version">${g.family.map(x=>`<option value="${e(x.id)}" ${x===g?"selected":""}>${e(x.edition||x.title)}${x.retroId?" · Achievements":""}${x.size?" · "+bytes(x.size):""}</option>`).join("")}</select></div>`;
}
function romBanner(g){
 return `<div class="detailHero romHero" style="--tone:${consoleColors[g.platform]||"#9fa5c7"}"><div class="romMini">${poster(g)}</div><div class="grow">
 <div class="label">${e(romName(g))}${g.year?" · "+e(g.year):""}${detail?.media?.kind?" · "+e(detail.media.kind):""}</div><h2>${e(g.title)}</h2>
 <div class="heroactions">${play(g)}${favorite(g,"glass")}</div></div></div>`;
}
function romManual(g){
 const m=detail.media||{};
 const languages={en:"English","en-gb":"English (UK)",ja:"Japanese",fr:"French",de:"German",ko:"Korean",pt:"Portuguese",es:"Spanish",nl:"Dutch",und:"Language unknown"};
 const lang=m.language?.split(",").map(code=>languages[code]||code.toUpperCase()).join(", ");
 const attach=button("attachManual",g.id,"plus",m.name?"":"Add PDF","","Choose a PDF for this title");
 const detach=m.attached?button("detachManual",g.id,"x","","","Unlink PDF and keep the file"):"";
 const info=m.attached?(m.missing?"Linked PDF unavailable":m.name):m.name?[lang,m.source,bytes(m.size),m.cached?"Offline copy":"Saves on first open"].join(" · "):"No match yet. Link a PDF for this title.";
 const read=m.opening?'<button disabled class="btn">Downloading…</button>':m.name&&!m.missing?button("manual",g.id,"book-open","Read manual","",m.name):"";
 const shortcut=m.name&&!m.missing?`<div class="bookShortcut"><kbd>F10</kbd> Open or return during play${usingRetro()?"":" · Pause first if needed"}</div>`:"";
 return note("book-open",`<strong>Instruction manual</strong><br><span class="bookInfo">${e(info)}</span>${shortcut}`,`<div class="row bookButtons">${read}${attach}${detach}</div>`);
}
document.addEventListener("change",ev=>{if(ev.target.id==="romMedia"){mediaFilter=ev.target.value;changePage()}});
function romHint(g){
 if(g.platform==="PS2")return note("gamepad-2","<strong>PCSX2</strong><br>Press Esc for the pause menu. You can select a BIOS in PCSX2 settings.",button("tab","Launch options","settings-2","Launch options"));
 const custom=!usingRetro();
 const id=custom?"Emulator":`RetroArch · ${e(coreNames[detail.core]||detail.core)}`;
 const help=custom?"Uses your selected emulator.":`Press Esc to close the game or F1 for the emulator menu.${g.platform==="NEOGEO"?" Use Select to insert a coin, then Start.":""}`;
 return note("gamepad-2",`<strong>${id}</strong><br>${help}`,button("tab","Launch options","settings-2","Launch options"));
}
function romCard(g){
 const col=consoleColors[g.platform]||"#aaa";
 return `<article class="card romcard" style="--tone:${col}" tabindex="0" role="button" ${act("detail",g.id)} title="${e(g.title)} · ${e(romName(g))}">
 ${poster(g)}${favorite(g)}<strong class="ell">${e(g.title)}</strong>
 <div class="subline"><i></i><span class="ell">${e(romName(g))}</span>
 ${g.retroId?button("awards",g.id,"trophy","","raTrophy",fraction(g)+" unlocked"):""}
 ${g.installed?button("play",g.id,"play","","romPlay push","Play "+g.title):'<small class="push">Unavailable</small>'}</div></article>`;
}


let raBusy="";
function raActivity(){
 return `<p class="small raActivity" role="status">${e(raBusy)}</p>`;
}
function retroStatus(msg){
 raBusy=msg.working?msg.text:"";
 const el=$(".raActivity");
 if(el)el.textContent=raBusy;
 if(!msg.working){
  if(modal.open && $("#raSetup"))retroSetup($("#raSetup").dataset.game);
  toast(msg.text);
 }
}
function retroSetup(gameId=""){
 const ra=data.ra||{},connected=!!ra.lastSync;
 dialogId="";detail=null;
 const summary=connected?
  `<strong>${e(ra.user)}</strong> · ${number(ra.matched)} titles with sets · Synced ${date(ra.lastSync)}`:
  `${number(ra.ready)} of ${number(ra.files)} files indexed locally · Sync to check for matches`;
 openBox(`<div id="raSetup" class="content" data-game="${e(gameId)}">
 <div class="label">ROMs &amp; emulators</div><h2 class="row">${svg("trophy")}RetroAchievements</h2>
 <p>${summary}</p>
 <div class="raSteps">
 <section><h3>1. Earn achievements</h3>
 <p>In RetroArch, open <strong>Settings → Achievements</strong>. Enable achievements and sign in. For PS2, sign in separately under the same menu in PCSX2.</p>
 <p class="small">Leave Hardcore off to keep using save states.</p>
 <div class="tags">${button("raOpen","retroarch","gamepad-2","RetroArch")}${data.ps2?button("raOpen","pcsx2","gamepad-2","PCSX2"):""}</div>
 </section>
 <section><h3>2. Sync with Relay</h3>
 <p>Use your RetroAchievements username and Web API key to check supported versions and import your unlocks. The key stays in memory until you exit Relay.</p>
 <p class="small">Your ROMs and file identifiers stay on this PC.</p>
 <div class="tags">${button("raSync","","refresh-cw",connected?"Sync progress":"Connect & sync","primary")}${button("raOpen","key","external-link","Get API key")}</div>
 </section>
 </div>
 ${raActivity()}
 <div class="tags">${gameId?button("awards",gameId,"gamepad-2","Back to game"):""}
 ${connected?button("raBrowse","","trophy","View matched games")+button("raSwitch","","refresh-cw","Switch account"):button("raOpen","site","external-link","Create a free account")}</div>
 </div>`);
}
function romAwards(g){
 const ra=detail.ra||{},setup=button("raSetup",g.id,"settings-2","RetroAchievements");
 let html=romVersions(g)+raActivity();
 if(g.retroId){
  const count=detail.awards?.length||0;
  html+=note("trophy",`<strong>${e(ra.title)}</strong><br>${ra.linked?"Manually linked · Version unverified":"Matched this version"} · ${number(ra.points)} points · ${number(ra.hardcore)} Hardcore unlock${ra.hardcore===1?"":"s"}`,button("raOpen",g.id,"external-link","Game page"));
  html+=`<div class="tags raActions">${button("raGame",g.id,"refresh-cw",count?"Refresh set":"Load achievements","primary")}${setup}${ra.linked?button("raUnlink",g.id,"x","Unlink"):""}</div>`;
  return html+(count?awardContent(g):`<h3 class="section">${number(g.unlocked)} of ${number(g.total)} unlocked</h3>${bar(g)}`);
 }
 if(ra.disc){
  html+=note("trophy","Find this game on RetroAchievements and enter its numeric game ID. A manual link displays progress. Your emulator verifies the disc when you play.",button("raOpen","site","external-link","Find game"));
  return html+`<div class="tags"><input id="raId" aria-label="RetroAchievements game ID" inputmode="numeric" maxlength="9" placeholder="Game ID">${button("raLink",g.id,"trophy","Link set","primary")}${setup}</div>`;
 }
 if(!ra.supported)return html+note("trophy","Relay can’t match this system automatically. Check your emulator for achievement support.",setup);
 const other=g.family.find(x=>x.retroId);
 if(other)html+=note("trophy","A different version of this game has an achievement set.",button("awards",other.id,"trophy","Show version"));
 if(!ra.scanned || !ra.indexed)return html+note("trophy","Sync RetroAchievements to check this exact version for a published set.",setup);
 return html+note("trophy","No published set matched this file in the last catalog check. Other versions may be supported.",setup);
}

