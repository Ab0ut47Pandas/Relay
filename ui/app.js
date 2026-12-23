"use strict";
const $=selector=>document.querySelector(selector);
const send=(action,id="",value="")=>window.chrome.webview.postMessage({action,id,value});
const e=(x="")=>String(x??"").replace(/[&<>"']/g,c=>({"&":"&amp;","<":"&lt;",">":"&gt;","\"":"&quot;","'":"&#39;"}[c]));
const number=x=>(x||0).toLocaleString("en-US");
const date=t=>t?new Date(t*1000).toLocaleDateString(undefined,{year:"numeric",month:"short",day:"numeric"}):"";
const hours=n=>n>=60?`${(n/60).toLocaleString("en-US",{maximumFractionDigits:1})} h`:n?`${n} min`:"";
const bytes=n=>!n?"":n>=1073741824?(n/1073741824).toFixed(1)+" GB":n>=1048576?(n/1048576).toFixed(1)+" MB":n>=1024?(n/1024).toFixed(1)+" KB":n+" B";
const art=f=>f?(f.startsWith("https://")?e(f):(f.startsWith("box-")?"https://box.relay.invalid/":"https://art.relay.invalid/")+encodeURIComponent(f)):"";
const brands={steam:["Steam","steam"],gog:["GOG","gogdotcom"],epic:["Epic Games","epicgames"],origin:["EA","ea"],uplay:["Ubisoft","ubisoft"],xboxone:["Xbox / Microsoft","xbox"],bnet:["Battle.net","bnet"],minecraft:["Minecraft","minecraft"],local:["Local games","monitor"],rom:["ROMs","gamepad-2"],microsoft:["Microsoft Store","microsoftstore"]};
const pages={library:["Library","library-big"],favorites:["Favorites","heart"],downloads:["Downloads","download"],controllers:["Controllers","gamepad-2"],achievements:["Achievements","trophy"],friends:["Friends","users"],stores:["Stores","store"],launchers:["Launchers","panels-top-left"]};
const sources=Object.keys(brands).filter(k=>k!="microsoft");
const label=k=>(pages[k]||brands[k]||[""])[0];
const svg=(key,c="")=>`<svg class="${c}" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round" stroke-width="1.8">${vectors[key]||vectors["gamepad-2"]}</svg>`;
function brand(k){
 if(["local","rom"].includes(k))return svg(brands[k][1]);
 if(k==="bnet")return `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6">${[0,60,120].map(a=>`<ellipse cx="12" cy="12" rx="11" ry="4" transform="rotate(${a} 12 12)"/>`).join("")}<circle cx="12" cy="12" r="1" fill="currentColor"/></svg>`;
 return `<svg viewBox="0 0 24 24" fill="currentColor">${vectors[brands[k]?.[1]]||""}</svg>`;
}
const act=(cmd,id="",val="")=>`data-act="${cmd}" data-id="${e(id)}" data-value="${e(val)}"`;
const button=(cmd,id,icon,text="",cls="",hint="",value="")=>`<button class="${text?"btn":"icon"} ${cls}" ${act(cmd,id,value)} title="${e(hint||text)}" aria-label="${e(hint||text)}">${icon?svg(icon):""}${e(text)}</button>`;
const row=(i,text)=>`<span class="inline">${svg(i)}${e(text)}</span>`;
const empty=(icon,title,body,extra="")=>`<div class="empty">${svg(icon)}<h2>${e(title)}</h2><p>${e(body)}</p>${extra}</div>`;
const note=(icon,body,extra="")=>`<div class="note">${svg(icon)}<div class="grow">${body}</div>${extra}</div>`;
const avatar=(url,name)=>url?`<img class="avatar" loading="lazy" src="${art(url)}" alt="">`:`<span class="avatar">${e((name||"R").slice(0,1).toUpperCase())}</span>`;
const pic=(file,cls="",lazy=true)=>file?`<img class="${cls}" ${lazy?'loading="lazy"':""} draggable="false" src="${art(file)}" alt="">`:"";
const bar=(g)=>`<div class="bar"><i style="width:${percent(g)}%"></i></div>`;
const percent=g=>g.total?Math.round(100*(g.unlocked||0)/g.total):0;
const fraction=g=>`${number(g.unlocked)} / ${number(g.total)}`;
const collator=new Intl.Collator(undefined,{sensitivity:"base",numeric:true});
const nameSort=(a,b)=>collator.compare(a.title,b.title);
const clean=s=>String(s||"").toLowerCase().normalize("NFD").replace(/[\u0300-\u036f™®©]/g,"").replace(/[^\p{L}\d]/gu,"");
const find=(s,q=query)=>clean(s).includes(clean(q));
let data,all=[],byId=new Map(),groups=new Map(),stars=new Set(),live=null,page="library",query="",scope="all",sort="Recent",layout="grid",slide=0,limit=72,achFilter="all",tab="Overview",detail=null,dialogId="",reveal=false,toastTimer;
const modal=$("#modal"),scroller=$("#scroll");
function toast(text){
 const el=$("#toast");(modal.open?modal:document.body).append(el);
 el.textContent=text;el.classList.add("show");el.style.position=modal.open?"absolute":"fixed";
 clearTimeout(toastTimer);toastTimer=setTimeout(()=>el.classList.remove("show"),4300);
}
window.addEventListener("error",evt=>{
 if(evt.target instanceof HTMLImageElement){evt.target.remove();return}
 send("uiError","",String(evt.message)+" at "+evt.lineno);toast("An item could not be shown.");
},true);
function setData(state){
 transfers.queue=state.installQueue||[];if(page==="downloads")send("downloads");
 data=state;accent();send("controllers");stars=new Set(data.favorites);sort=data.sort;layout=data.layout;
 all=state.games.map(g=>({installed:false,total:0,unlocked:0,last:0,minutes:0,size:0,...g}));
 byId=new Map(all.map(g=>[g.id,g]));groups=new Map();
 const byName=new Map();
 for(const g of all)if(g.group&&g.source!=="rom")byName.set(clean(g.title),g.group);
 for(const g of all){
  const id=g.group||((g.source==="rom"||g.source==="local")?g.id:byName.get(clean(g.title))||clean(g.title));
  g.titleKey="title:"+id;
  if(!groups.has(id))groups.set(id,[]);
  g.family=groups.get(id);g.family.push(g);
 }
 for(const list of groups.values())list.sort(sortCopies);
 indexRoms();
 $("#splash")?.remove();render();
}
function nav(){
 const item=(k,n)=>`<button class="nav ${page===k?"on":""} ${brands[k]&&k!=="rom"?"sub":""}" ${act("nav",k)}>${pages[k]?svg(pages[k][1]):brand(k)}${e(label(k))}${n?`<span class="count">${number(n)}</span>`:""}</button>`;
 $("#nav").innerHTML=["library","rom","anniversary",...Object.keys(pages).slice(1)].map(k=>k==="anniversary"?calendarNav():item(k,k==="rom"?romGroups.length:k==="favorites"?stars.size:k==="downloads"?dlCount():k==="controllers"?padCount():0)).join("")+
 `<div class="divider"></div><div class="label">Platforms</div>`+
 sources.filter(k=>k!=="rom").map(k=>item(k,all.filter(g=>g.source===k).length)).join("");
 $("#profile").innerHTML=`<button class="me" ${act("nav","friends")}>${avatar(data.avatar,data.username)}<span><strong class="ell">${e(data.username||"Local player")}</strong><small>${data.username?"Steam profile":"Local library"}</small></span></button>${button("settings","","settings","","clear","Settings & data")}`;
}
function header(){
 $("#heading").textContent=label(page);
 const ph=({controllers:"Find Steam games",downloads:"Filter downloads",rom:"Search ROMs and systems",friends:"Find a contact",stores:"Search stores for a game",achievements:"Search games",launchers:"Filter launchers"})[page]||"Search your library";
 if(!$("#query"))$("#search").innerHTML=svg("search")+`<input id="query" type="search" maxlength="150" autocomplete="off" aria-label="Search"><kbd>Ctrl K</kbd>`;
 $("#query").placeholder=ph;$("#query").value=query;
 if(page==="controllers"){
  $("#actions").innerHTML=button("scanPads","","refresh-cw","Rescan","","Rescan Windows game controllers")+button("refresh","","library-big","","clear","Refresh local libraries");
  return;
 }
 $("#actions").innerHTML=button("refresh","","refresh-cw","","clear","Refresh local libraries")+(page==="achievements"&&romGroups.length?button("raSetup","","trophy","RetroAchievements"):page==="downloads"?button("dlAdd","","plus","Add to list","primary"):button("plus","","plus","Add game","primary"));
}
function render(){nav();header();paint()}
function go(k){
 if(k==="downloads")send("downloads");
 if(k==="controllers")send("controllers");
 resetLibrary();page=k;scope="all";systemFilter="all";mediaFilter="all";pcOnly=false;layout=data.layout;sort=data.sort;query="";slide=0;limit=72;achFilter="all";scroller.scrollTop=0;
 if(modal.open)modal.close();render();
}
function values(cmd,opts,selected){
 return `<div class="switch">${Object.entries(opts).map(([id,text])=>`<button ${act(cmd,id)} class="${id===selected?"sel":""}">${e(text)}</button>`).join("")}</div>`;
}
function selectSort(){
 return `<div class="select">${svg("arrow-down-wide-narrow")}${e(sort==="Recent"?"Recently played":sort)}${svg("chevron-down")}<select id="sort" aria-label="Sort games">${["Recent","Title","Playtime","Progress","Size"].map(x=>`<option ${x===sort?"selected":""} value="${x}">${x==="Recent"?"Recently played":x}</option>`).join("")}</select></div>`;
}
function orderGames(a,b){
 const diff=({Recent:b.last-a.last,Title:0,Playtime:b.minutes-a.minutes,Progress:percent(b)-percent(a),Size:b.size-a.size})[sort];
 return diff||nameSort(a,b);
}
function favorite(g,cls=""){
 return button("favorite",g.id,"heart","",cls+(stars.has(g.id)?" liked":""),stars.has(g.id)?"Remove from Favorites":"Favorite");
}
function play(g){
 if(g.installed)return button("play",g.id,"play",g.software?"Launch":"Play","play");
 if(g.route==="install")return button("install",g.id,"download","Install","primary");
 if(g.source==="local"||g.source==="rom")return button("options",g.id,"wrench","Locate game");
 if(g.source==="gog")return button("remoteGames","gog","download","Get installer","primary","Open GOG purchases for offline installers");
 return button("product",g.id,"store",canSearchStore(g.source)?"Find in store":"Browse store","primary");
}
function metadata(g){
 return `<div class="metadata"><span>${brand(g.source)}${label(g.source)}</span>${g.minutes?row("clock-3",hours(g.minutes)+" played"):""}${g.total?row("trophy",fraction(g)):g.size?row("hard-drive",bytes(g.size)):""}</div>`;
}
function hero(games){
 const eligible=games.filter(g=>g.installed && !g.software && g.hero && g.last).sort((a,b)=>b.last-a.last).slice(0,6);
 if(!eligible.length)return "";
 slide=(slide+eligible.length)%eligible.length;
 const g=eligible[slide];
 return `<section class="hero">${pic(g.hero,"bg",false)}
 <div class="label">Continue playing</div>
 <button class="title ${g.title.length>28?"long":""}" ${act("detail",g.id)} title="${e(g.title)}">${e(g.title)}</button>
 ${metadata(g)}
 <div class="heroactions">${play(g)}${favorite(g,"glass")}${button("detail",g.id,"ellipsis","","glass","Game details")}</div>
 ${eligible.length>1?`<div class="arrows"><div class="dots">${eligible.map((_,n)=>`<i class="${n===slide?"sel":""}"></i>`).join("")}</div>${button("prev","","chevron-left","","","Previous game")}${button("next","","chevron-right","","","Next game")}</div>`:""}
 </section>`;
}
function poster(g){
 const hue=[...g.title].reduce((a,c)=>a+c.codePointAt(0),0)%360;
 const cover=g.cover||g.family.find(x=>x.cover)?.cover;
 const ids=[...new Set((page==="library"?g.family:[g]).map(x=>x.source))];
 if(g.source==="rom")return `<div class="art romart ${cover?"":"libraryLabel"}" style="--h:${hue}">${titleMarks(g)}${brand("rom")}<span class="fallback">${e(g.title)}</span>${cover?pic(cover,"cover"):'<small>Library label</small>'}${g.family.length>1?`<span class="badge">${svg("copy")}${g.family.length}</span>`:""}</div>`;
 return `<div class="art" style="--h:${hue}">${titleMarks(g)}${brand(g.source)}<span class="fallback">${e(g.title)}</span>${pic(cover,"cover")}<span class="badge">${ids.slice(0,3).map(brand).join("")}</span></div>`;
}
function card(g){
 if(g.source==="rom")return romCard(g);
 const left=g.shared?(g.shared.ownCopy?"Owned + shared":"Family"):(g.minutes?hours(g.minutes):g.installed?"Installed":label(g.source));
 return `<article class="card" tabindex="0" role="button" ${act("detail",g.id)} title="${e(g.title)}">${poster(g)}${favorite(g)}${canInstall(g)?button(queued(g.id)?"nav":"queue",queued(g.id)?"downloads":g.id,queued(g.id)?"check":"plus","", "quickQueue"+(queued(g.id)?" queued":""),queued(g.id)?"View install list":"Add to install list","add"):""}
 <strong class="ell">${e(g.title)}</strong>
 <div class="subline">${g.shared?svg("users","green"):g.minutes?svg("clock-3"):g.installed?svg("circle-check","green"):svg("cloud")}<span class="ell">${e(left)}</span>${g.total?`<span class="push inline">${svg("trophy")}${number(g.unlocked)}/${number(g.total)}</span>`:g.installed&&g.minutes?`<span class="push">${svg("circle-check","green")}</span>`:""}</div></article>`;
}
function listrow(g){
 const stats=page==="achievements";
 return `<div class="listitem" tabindex="0" role="button" ${act(stats?"awards":"detail",g.id)}>
 ${poster(g)}<div class="grow"><strong class="ell">${e(g.title)}</strong><div class="subline">${brand(g.source)}${g.source==="rom"?e(romName(g)):g.shared?"Steam Family":label(g.source)} · ${g.installed?e(g.verified?"Tested by you":g.hasExe&&g.method==="Client"?"Client · EXE available":g.method):"In library"}</div></div>
 <span class="col">${hours(g.minutes)}</span>
 ${g.total?`<div class="tracks"><span class="row">${row("trophy",fraction(g))}<span class="push">${percent(g)}%</span></span>${bar(g)}</div>`:`<div class="tracks">${bytes(g.size)}</div>`}
 ${stats?svg("chevron-right"):favorite(g,"clear star")+(g.installed?button("play",g.id,"play","","","Play"):button("detail",g.id,"chevron-right","","clear","Details"))}
 </div>`;
}
function collection(games,stats=false){
 if(!games.length){
  if(filterCount())return empty("search","No matching games","Change your filters or start over.",button("clearFilters","","refresh-cw","Reset filters"));
  if(page==="steam" && scope==="family" && !query)
   return empty("users",data.steamFamily?.synced?"No shared games in your last sync":"Sync your Steam Family","Use Sync family above. Steam Guard will ask you to approve the sign-in.");
  if(page==="rom" && mediaFilter==="achievements" && !data.ra?.lastSync)
   return empty("trophy","Check your ROMs for achievements","Connect RetroAchievements to match the versions in your library.",button("raSetup","","trophy","RetroAchievements","primary"));
  const add=["local","rom"].includes(page);
  return empty(add?"gamepad-2":"search",query?"No matches":page==="favorites"?"No favorites yet":"No games here yet",query?"Try another title or clear the search.":page==="favorites"?"Click the heart on any game to save it here.":add?"Select one or more files to add them to Relay.":"Refresh after installing a game, or add a local copy.",add?button("add",page,"plus",page==="rom"?"Add ROMs":"Add games","primary"):"");
 }
 const grid=!stats&&layout==="grid";
 return `<div class="${grid?"grid":"list"} ${page==="rom"?"romGrid":""}">${games.slice(0,limit).map(grid?card:listrow).join("")}</div>${games.length>limit?`<div class="row section" style="justify-content:center">${button("more","","chevron-down","Show more")}<small>${limit} of ${number(games.length)}</small></div>`:""}`;
}
const signInButton=k=>button("signIn",k,"user-round","Sign in","","Open the official "+label(k)+" account page");
function familyNote(){
 const f=data.steamFamily||{},borrowed=all.filter(g=>g.shared&&!g.shared.ownCopy).length;
 const text=f.synced?`<strong>Steam Family</strong> · ${number(f.shared)} shared games · ${number(borrowed)} borrowed · Synced ${date(f.synced)}`:
  "<strong>Steam Family</strong> · Scan a Steam Guard QR code to import shared games, including titles you’ve never installed.";
 return note("users",text,`<div class="row steamSync">${button("syncFamily","","refresh-cw","Sync family","primary")}${button("owned","","database","Sync owned","","Use a Steam Web API key")}</div>`);
}
function familyDetails(g){
 const s=g.shared;
 if(!s)return "";
 const owners=s.owners.map(e);
 if(s.ownCopy)owners.unshift("You");
 const copies=owners.length;
 const usage=Number.isInteger(s.playing)?` · ${Math.max(0,copies-s.playing)} available at sync`:"";
 return note("users",`<strong>Steam Family</strong> · ${copies} ${copies===1?"copy":"copies"}${usage}<br>${owners.join(", ")}<br><span class="small">Steam checks access when you install or play.</span>`);
}
function libraryPage(){
 const chosen=chosenGames=chooseLibrary();
 const picks=page==="library"&&!query&&!filterCount()?hero(chosen):"";
 const selected=scope!=="all"?scope:filters.availability==="installed"?"installed":filters.source==="pc"?"pc":"all";
 const base=page==="library"&&romGroups.length?{all:"All",installed:"Installed",pc:"PC only"}:page==="steam"?{all:"All",installed:"Installed",family:"Family",...(data.steamFamily?.synced?{borrowed:"Borrowed"}:{})}:{all:"All",installed:"Installed"};
 const controls=values("scope",base,selected)+finderTools()+selectSort()+`<div class="switch views">${["grid","list"].map(v=>`<button class="${layout===v?"sel":""}" ${act("layout",v)} title="${v==="grid"?"Grid":"List"} view">${svg(v==="grid"?"layout-grid":"list")}</button>`).join("")}</div>`;
 let intro="";
 if(page==="steam")intro=familyNote();
 if(page==="gog")intro=note("download","Download offline backup installers from your GOG account. Add the installed EXE to launch it directly.",button("remoteGames","gog","arrow-up-right","My purchases"));
 if(["epic","origin","uplay"].includes(page))intro=note("user-round",`<strong>${label(page)} account</strong><br>Sign in to the official website here. Use the launcher for installs. Website sign-in alone doesn’t import your library.`,`<div class="row steamSync">${signInButton(page)}${data.clients.includes(page)?button("client",page,"external-link","Open client"):""}</div>`);
 if(page==="xboxone")intro=note("archive","Refresh scans this PC for supported installations.",data.clients.includes(page)?button("client",page,"external-link","Open client"):"");
 if(page==="minecraft")intro=note("box","Relay detects the Windows launcher and Bedrock packages. You can also add a launcher you use for Java.",button("store","minecraft","external-link","Minecraft"));
 if(page==="rom")intro=romBar();
 if(page==="local")intro=note("folder-open","Choose game executables to launch directly from Relay.",button("add",page,"plus",page==="rom"?"Add ROMs":"Add games"));
 return picks+intro+`<div class="toolbar libraryTools"><h2>${query?"Results":page==="library"?"Your games":page==="rom"?"Games":scope==="installed"?"Installed":scope==="family"?"Family games":scope==="borrowed"?"Borrowed games":"All titles"} <span class="pill">${number(chosen.length)}</span></h2><div class="opts">${controls}</div></div>`+filtersPanel()+collection(chosen);
}
function summary(items){
 return `<div class="summary">${items.map(([icon,name,n])=>`<div class="panel">${svg(icon)}<div><h2>${e(n)}</h2><p>${e(name)}</p></div></div>`).join("")}</div>`;
}
function emblem(item,locked=false){
 return `<div class="emblem">${svg(locked?"lock-keyhole":"trophy")}${pic(item.icon)}</div>`;
}
function achievements(){
 const seen=new Set();
 const games=all.filter(g=>{
  if(!g.total || !find(g.title) || (g.retroId && seen.has(g.retroId)))return false;
  if(g.retroId)seen.add(g.retroId);
  return true;
 });
 const won=games.reduce((n,g)=>n+g.unlocked,0),complete=games.filter(g=>g.unlocked===g.total).length;
 const recent=!query&&data.recent.length?`<h3 class="section">Latest unlocks</h3><div class="recent">${data.recent.slice(0,3).map(a=>`<button class="award link" ${act("awards",a.id)}>${emblem(a)}<div class="grow"><strong class="ell">${e(a.name)}</strong><p class="ell">${e(byId.get(a.id).title)}</p><small>${date(a.time)}</small></div></button>`).join("")}</div>`:"";
 const filtered=games.filter(g=>achFilter==="all" || (achFilter==="perfect"?g.total===g.unlocked:g.unlocked>0&&g.unlocked<g.total));
 return summary([["trophy","Unlocks recorded",number(won)],["gamepad-2","Platform entries with progress",number(games.length)],["crown","Completed lists",number(complete)]])+recent+
 `<div class="toolbar"><h2>Game progress</h2><div class="opts">${values("filter",{all:"All","playing":"In progress",perfect:"Complete"},achFilter)}${selectSort()}</div></div>`+
 collection(filtered.sort(orderGames),true);
}
function friends(){
 const src=live||data.friends;
 const contacts=src.filter(c=>find(c.name)).sort((a,b)=>(!!b.game)-(!!a.game)||(!!b.status)-(!!a.status)||a.name.localeCompare(b.name));
 const other=sources.filter(s=>s!=="steam" && data.clients.includes(s));
 return note("users",live?"<strong>Steam friends</strong> &nbsp; Status as of your last online refresh. Chat opens in Steam.":"<strong>Steam contacts</strong> &nbsp; Cached names can include past contacts. Use a Steam Web API key to refresh. Chat opens in Steam.",button("live","","refresh-cw",live?"Update friends":"Load Steam friends"))+
 `<div class="tags" style="flex-wrap:wrap">${other.map(s=>`<button class="btn" ${act("client",s)} title="Open ${e(label(s))} to see friends">${brand(s)}${e(label(s))} ${svg("arrow-up-right")}</button>`).join("")}</div>
 <div class="toolbar"><h2>${live?"Friends":"Cached contacts"} <span class="pill">${number(contacts.length)}</span></h2>${button("account","steam","external-link","Steam Community")}</div>
 <div class="tiles">${contacts.slice(0,limit).map(c=>`<div class="person">${avatar(c.avatar,c.name)}<div class="grow"><strong class="ell">${e(c.name)}</strong><small class="ell ${c.game||c.status?"green":""}">${e(c.game||(live?["Offline","Online","Busy","Away","Snooze","Trading","Looking to play"][c.status||0]:"Steam"))}</small></div>${button("profile",c.id,"user-round","","clear","Steam profile")}${button("chat",c.id,"message-circle","","","Open chat in Steam")}</div>`).join("")}</div>`+
 (!contacts.length?empty("users","No contacts found","Check your search or refresh Steam friends."):"")+
 (contacts.length>limit?`<div class="section">${button("more","","chevron-down","Show more")}</div>`:"");
}
function stores(){
 const list=sources.filter(k=>!["local","rom"].includes(k)).concat("microsoft");
 return compareBox()+
 `<div class="shopIntro"><h2>Browse stores</h2><p>Open a store in Relay or use the external link to browse separately.</p></div>`+
 `<div class="tiles">${list.map(k=>`<div class="tile"><h3>${brand(k)}${k==="xboxone"?"Xbox":label(k)}</h3>
 <div class="storeActions">${button("store",k,"chevron-right",query&&canSearchStore(k)?"Search store":"Browse in Relay","","Open "+storeName(k)+" in Relay",query)}
 ${button("storeExternal",k,"external-link","","","Open "+storeName(k)+" in browser",query)}
 ${data.clients.includes(k)?button("client",k,"monitor","", "", "Open "+label(k)+" client"):""}</div></div>`).join("")}</div>`;
}
function launchers(){
 const installed=all.filter(g=>g.installed);
 const direct=installed.filter(g=>g.method!=="Client");
 const platforms=sources.filter(k=>find(label(k)));
 return summary([["hard-drive","Installed entries",number(installed.length)],["panels-top-left","Client launch routes",number(installed.length-direct.length)],["monitor-play","Other launch routes",number(direct.length)]])+
 note("circle-alert","<strong>Before uninstalling a launcher</strong><br>Relay keeps your library and art. It does not back up games or saves. Steam’s uninstaller can delete installed games. Back up your files first. A game EXE can still start a client or need online services.")+
 `<div class="toolbar"><h2>Launch methods</h2>${button("settings","","database","Local data")}</div>
 <div class="stack">${platforms.map(k=>{
 const entries=installed.filter(g=>g.source===k);
 const via=entries.filter(g=>g.method==="Client");
 const candidates=via.filter(g=>g.hasExe).length;
 const tested=entries.filter(g=>g.verified).length;
 const text=({gog:"Offline installers available from GOG.",steam:"Some games require Steam even when started by EXE.",bnet:"Use Battle.net for updates and account sign-in.",epic:"Launcher and online requirements vary by game.",origin:"Steam games can require EA even with no EA installs here.",uplay:"Steam games can require Ubisoft Connect for sign-in.",xboxone:"Windows apps can require Xbox Gaming Services.",minecraft:"The launcher manages Java versions and sign-in.",local:"Your selected executable runs directly.",rom:"Each system uses its configured emulator."})[k];
 return `<div class="panel"><div class="grow"><h3 class="inline">${brand(k)}${label(k)}</h3><p class="small">${text}</p>${candidates||tested?`<small class="green">${candidates} with EXE options · ${tested} marked tested</small>`:""}</div>
 <div class="small">${entries.length?`<strong>${via.length} via client · ${entries.length-via.length} other</strong>`:"No direct installs found"}<br>${data.clients.includes(k)?"Client found":k==="rom"||k==="local"?"Local files":"Client not found"}</div>
 ${["origin","epic","uplay"].includes(k)?signInButton(k):""}${button("routes",k,"chevron-right","View")}</div>`;
 }).join("")}</div>`;
}
function paint(){
 $("#page").innerHTML=({achievements,friends,downloads,controllers,stores,launchers})[page]?.()??libraryPage();
}
function openBox(html,small=false){
 document.body.append($("#toast"));modal.className=small?"smallbox":"";
 modal.innerHTML=button("close","","x","","close","Close")+html;
 if(!modal.open)modal.showModal();
}
function addGame(){
 openBox(`<div class="content"><h2>Add to library</h2><p style="margin:8px 0 20px">Select one or more files from your PC.</p><div class="stack">
 <button class="option" ${act("add","local")}>${svg("monitor","largeicon")}<div class="grow"><strong>Local games</strong><p>Choose Windows executables.</p></div>${svg("chevron-right")}</button>
 <button class="option" ${act("add","rom")}>${svg("gamepad-2","largeicon")}<div class="grow"><strong>ROMs &amp; emulators</strong><p>Link game files and choose an emulator if prompted.</p></div>${svg("chevron-right")}</button>
 <button class="option" ${act("emulatorSetup")}>${svg("wrench","largeicon")}<div class="grow"><strong>Emulator setup</strong><p>Get RetroArch, its cores or PCSX2.</p></div>${svg("chevron-right")}</button>
   ${data.ps2?`<button class="option" ${act("add","ps2")}>${svg("gamepad-2","largeicon")}<div class="grow"><strong>PlayStation 2</strong><p>Choose PS2 disc images for PCSX2.</p></div>${svg("chevron-right")}</button>`:""}
 <button class="option" ${act("refresh")}>${svg("refresh-cw","largeicon")}<div class="grow"><strong>Refresh libraries</strong><p>Read local launchers and game installs again.</p></div>${svg("chevron-right")}</button>
 </div></div>`,true);
}
function settings(){
 openBox(`<div class="content"><h2>Settings &amp; data</h2><div class="stack section">
 ${appearance()}<div class="tags">${button("welcome","","panels-top-left","Quick setup")}${button("overlaySettings","","gamepad-2","Steam overlay")}</div>
 <div class="panel"><div class="grow"><h3>Local library</h3><p>${number(all.length)} entries · ${number(groups.size)} grouped titles<br>Scanned ${new Date(data.scanned*1000).toLocaleString()}</p></div>${button("refresh","","refresh-cw","","","Refresh")}</div>
 ${data.warnings.map(w=>note("circle-alert",e(w))).join("")}
 <p>Relay reads local Steam, Galaxy and Windows records. Cached titles, playtime, contacts and achievements can be outdated. History does not guarantee a current license.</p>
 <p>Your catalog, artwork and preferences stay in your Windows profile. Relay keeps one previous copy of each saved data file. Back up games and saves separately.</p>
 <div class="row">${button("data","","folder-open","Open data folder")}${button("nav","launchers","panels-top-left","Launchers")}</div>
 <h3>Online features</h3>
 <p>Relay caches Libretro covers as you browse. Some ROMs use title or game screens. Opening a manual downloads its PDF from Internet Archive or the Game Boy Manual List and saves it locally. A linked PDF stays in its original folder.</p>
 <p>Missing achievement icons may load from Steam or GOG. Steam Web API refreshes are optional. Your personal key stays in memory for this session and goes only to Steam.</p>
 <div class="row">${button("owned","","refresh-cw","Sync Steam games")}${button("nav","friends","users","Friends")}</div>
 <h3>Store browser</h3>
 <p>Stores have a separate browser profile in Relay. Cookies can keep you signed in here. Your regular browser has its own session. Use the browser button if sign-in or payment needs another site.</p>
 <div class="row">${button("clearStores","","trash-2","Clear store data")}</div>
 <small>Relay 0.12.0 · Windows x64</small></div></div>`,true);
}
function awardContent(g){
 const awards=[...detail.awards].sort((a,b)=>(!!b.earned)-(!!a.earned)||(b.time||0)-(a.time||0));
 return `<div class="toolbar"><h3>${number(g.unlocked)} of ${number(g.total)} unlocked</h3>
 <div class="row">${g.source==="rom"?"":button("reveal","",reveal?"lock-keyhole":"circle-help",reveal?"Hide spoilers":"Show hidden")}
 ${g.source==="steam"?button("stats",g.id,"refresh-cw","Steam sync"):""}</div></div>${bar(g)}
 <p class="small">${e(detail.statsFrom||"No cached achievement list")}${awards.length<g.total?` · ${awards.length} descriptions available`:""}</p>
 ${awards.length?awards.map(a=>{
 const hidden=!a.earned && a.hidden&&!reveal;
 return `<div class="award ${a.earned?"":"locked"}">${emblem(hidden?{}:a,!a.earned)}
 <div class="grow"><strong>${e(hidden?"Hidden achievement":a.name)}</strong><p>${e(hidden?"Reveal hidden achievements to see details.":a.description)}</p></div>
 <time>${a.earned?date(a.time)||"Unlocked":"Locked"}</time></div>`;
 }).join(""):empty("trophy","No cached achievements","Some games have no achievements. Others need an account sync or a refreshed client cache.")}`;
}
function executableChoices(g){
 const files=(detail.options||[]).filter(file=>file!==detail.path);
 if(!files.length)return "";
 return `<div class="stack"><div><h3>Executables in this installation</h3>
 <p>Choose a trusted game file to change the Play button. These files have not been tested without the client.</p></div>
 ${files.map(file=>`<div class="panel"><span class="path grow">${e(file)}</span>${button("candidate",g.id,"check","Use EXE","","Set as launch target",file)}</div>`).join("")}</div>`;
}
function optionContent(g){
 const manual=["local","rom"].includes(g.source);
 const custom=g.method==="Custom EXE";
 const direct=["Direct","Direct EXE","Custom EXE"].includes(g.method);
 const info=({Client:`The default launch route opens ${e(label(g.source))}. You can select a game executable to test a direct launch.`,"Library only":"No installation detected. If this game is already on your PC, select the installed executable.",Emulator:usingRetro()?`Full screen with ${e(coreNames[detail.core]||detail.core)}. Saves and save states stay in the RetroArch folder.`:"Relay passes the ROM to the selected emulator.","Windows app":"Windows starts this package. Its publisher may require additional services."})[g.method]||"Relay starts the executable directly. The game can still open a launcher or require sign-in.";
 return `<div class="stack"><div><h3>${e(g.method)}</h3><p>${info}</p></div>
 ${detail.path?`<div class="path">${e(detail.path)}</div>`:""}${detail.emulator?`<div class="path">${e(detail.emulator)}</div>`:""}
 <div class="tags">${g.source!=="rom"?button("override",g.id,"folder-open",custom?"Change EXE":"Choose EXE"):button("emulator",g.id,"folder-open","Change emulator")}
 ${custom?button("reset",g.id,"refresh-cw","Restore default"):""}${detail.folder?button("folder",g.id,"folder","Open folder"):""}
 ${button("cover",g.id,"image","Change cover")}</div>
 ${direct?note("shield-check",g.verified?"You marked this route as tested.":"Only mark this after testing with the original client fully closed and checking it stayed closed.",button("verified",g.id,"check",g.verified?"Undo":"Mark tested")):""}
 ${routeInfo(g)}
 ${executableChoices(g)}
 ${manual?`<div class="row"><input id="newName" class="edit" maxlength="150" aria-label="Game title" value="${e(g.title)}">${button("rename",g.id,"pencil","Rename")}</div>
 <div class="row">${button("remove",g.id,"trash-2","Remove from Relay","danger")}<small>Game files will stay on disk.</small></div>`:""}
 </div>`;
}
function details(){
 const g=byId.get(dialogId);if(!g||!detail)return;
 const store=!["local","rom"].includes(g.source);
 const tags=[g.genre,g.developer,g.size?bytes(g.size):"",g.last?"Last played "+date(g.last):""].filter(Boolean);
 const versions=g.source==="rom"?romVersions(g):g.family.length>1?`<div class="tags section">${g.family.map(x=>`<button ${act("version",x.id)} class="btn ${g===x?"liked":""}">${brand(x.source)}${label(x.source)}${x.installed?svg("circle-check"):""}</button>`).join("")}</div>`:"";
 const overview=`<div class="tags">${tags.map(t=>`<span class="pill">${e(t)}</span>`).join("")}</div>${versions}
 <div class="tags titleDates">${gameHistoryLink(g)}</div>
 ${familyDetails(g)}${stateFor(g).status||stateFor(g).tags?.length||stateFor(g).hidden?`<div class="tags planLine">${titleMarks(g)}${(stateFor(g).tags||[]).map(t=>`<span class="pill">${e(t)}</span>`).join("")}</div>`:""}
 ${detail.info?`<p style="margin:14px 0">${e(detail.info)}</p>`:""}
 ${g.source==="rom"?romManual(g):""}
 ${g.source==="rom"?romHint(g):note("monitor-play",`<strong>${e(g.method)}</strong> · ${e(detail.origin)}${g.saved?" · Saved copy":""}${g.verified?" · Tested by you":""}`,button("tab","Launch options","settings-2","Launch options"))}
 <div class="tags">${inputLink(g)}${queueButton(g)}${store?button("product",g.id,"store","Store page"):""}${data.clients.includes(g.source)?button("client",g.source,"external-link","Open "+label(g.source)):""}${detail.folder?button("folder",g.id,"folder-open","Show files"):""}</div>`;
 const content=tab==="Organize"?organize(g):tab==="Overview"?overview:tab==="Achievements"?(g.source==="rom"?romAwards(g):awardContent(g)):optionContent(g);
 openBox(`${g.source==="rom"?romBanner(g):`<div class="detailHero">${pic(g.hero,"detailbg",false)}<h2>${e(g.title)}</h2>${metadata(g)}
 <div class="heroactions">${play(g)}${favorite(g,"glass")}</div></div>`}
 <div class="tabs">${["Overview","Achievements","Organize","Launch options"].map(t=>`<button class="${t===tab?"sel":""}" ${act("tab",t)}>${t}${t==="Achievements"&&g.total?` <span class="pill">${g.total}</span>`:""}</button>`).join("")}</div>
 <div class="content">${content}</div>`);
}
function inspect(id,t="Overview"){stopHistory();dialogId=id;tab=t;reveal=false;send("detail",id)}
function changePage(){limit=72;slide=0;scroller.scrollTop=0;paint()}
function perform(cmd,id,value){
 if(shopState){
  if(cmd==="shop"){shopCommand(id);return}
  if(cmd==="nav"||cmd==="settings"){
   afterShop=cmd==="nav"&&id==="stores"&&page==="stores"?null:[cmd,id,value];
   shopCommand("close");
  }
  return;
 }
 if(historyAction(cmd,id)||organizeAction(cmd,id))return;
 switch(cmd){
  case "compare":compare();break;
  case "analog":analog();break;
  case "heMode":heChoose(id);break;
  case "heRetry":heResume();break;
  case "heLaunch":heLaunch();break;
  case "scanPads":padRescan=true;send("controllers");break;
  case "dlAdd":addDownloads();break;
  case "dlExpand":dlExpanded=!dlExpanded;paint();break;
  case "nav":go(id);break;
  case "padSetup":$("#toast").classList.remove("show");send("steamInput","settings");break;
  case "plus":addGame();break;
  case "settings":settings();break;
  case "raSetup":retroSetup(id);break;
  case "emulatorSetup":emulatorSetup();break;
  case "overlaySettings":overlaySettings();break;
  case "romOverlay":modal.close();send(cmd,id);break;
  case "raLink":send(cmd,id,$("#raId").value);break;
  case "raBrowse":go("rom");mediaFilter="achievements";changePage();break;
  case "close":modal.close();break;
  case "refresh":if(modal.open)modal.close();$("#actions button").classList.add("spin");toast("Scanning local libraries…");send("refresh");break;
  case "next":case "prev":slide+=cmd==="next"?1:-1;paint();break;
  case "console":systemFilter=id;changePage();break;
  case "scope":viewName="";scope=["family","borrowed"].includes(id)?id:"all";filters.availability=id==="installed"?"installed":"all";if(id==="pc")filters.source="pc";else if(id==="all")resetLibrary();changePage();break;
  case "layout":data.layout=layout=id;paint();send("layout","",id);break;
  case "filter":achFilter=id;changePage();break;
  case "more":limit+=96;paint();break;
  case "detail":case "awards":case "options":case "version":inspect(id,cmd==="awards"?"Achievements":cmd==="options"?"Launch options":cmd==="version"?tab:"Overview");break;
  case "reveal":reveal=!reveal;details();break;
  case "tab":tab=id;details();break;
  case "routes":go(id);scope=all.some(g=>g.source===id&&g.installed)?"installed":"all";layout="list";paint();break;
  case "rename":send("rename",id,$("#newName").value);break;
  case "remove":case "add":if(modal.open)modal.close();send(cmd,id);break;
  default:send(cmd,id,value);
 }
}
document.addEventListener("click",ev=>{
 if(ev.target===modal){
  const r=modal.getBoundingClientRect();
  if(ev.clientX<r.left||ev.clientX>r.right||ev.clientY<r.top||ev.clientY>r.bottom)modal.close();return;
 }
 const node=ev.target.closest("[data-act]");
 if(!node||!data)return;
 const {act:action,id,value}=node.dataset;
 perform(action,id,value);
});
document.addEventListener("keydown",ev=>{
 if(shopState){
  if(ev.ctrlKey&&ev.key.toLowerCase()==="w"){ev.preventDefault();shopCommand("close")}
  return;
 }
 if(ev.key==="Enter"&&ev.target.id==="viewName"){perform("commitView");return}
 if(ev.key==="Enter"&&page==="stores"&&ev.target.id==="query"){compare();return}
 if(ev.ctrlKey&&ev.key.toLowerCase()==="k"&&!modal.open){ev.preventDefault();$("#query").select()}
 if(ev.key==="Escape"&&!modal.open&&query){$("#query").value=query="";changePage()}
 if(["Enter"," "].includes(ev.key)&&ev.target.getAttribute("role")==="button"){ev.preventDefault();ev.target.click()}
});
document.addEventListener("input",ev=>{if(ev.target.id==="query"){query=ev.target.value.trim();viewName="";changePage()}});
document.addEventListener("change",ev=>{if(ev.target.id==="edition"){inspect(ev.target.value,tab);return}if(ev.target.id==="sort"){viewName="";data.sort=sort=ev.target.value;send("sort","",sort);changePage()}});
modal.addEventListener("close",()=>{stopHistory();heStop();document.body.append($("#toast"));dialogId="";detail=null});
window.chrome.webview.addEventListener("message",ev=>{
 const msg=ev.data;
 switch(msg.type){
 case "shop":receiveShop(msg);break;
 case "openAnalog":if(!modal.open&&!shopState){go("controllers");analog()}break;
 case "heInfo":case "heFrame":case "heError":heResponse(msg);break;
 case "heRecheck":if(heOpen())heResume();break;
 case "pads":receivePads(msg);break;
 case "transfers":receiveTransfers(msg);break;
 case "shopClosed":shopClosed(msg);break;
 case "offers":if(msg.term===storeTerm){offers[msg.platform]=msg;if(page==="stores"&&query===storeTerm)paint()}break;
 case "played":if(($(".suggestion")||$("#gamingHistory"))&&modal.open)modal.close();if(byId.has(msg.id)){const played=byId.get(msg.id);played.last=msg.time;played.family.sort(sortCopies);slide=0;paint()}break;
 case "state":setData(msg);break;
 case "openHistory":showHistory();break;
 case "historyVideos":historyVideos(msg);break;
 case "releaseUpdated":case "historyUpdated":historyUpdate(msg);break;
 case "welcome":welcome();break;
 case "personalized":personalized(msg);break;
 case "batchDone":go("downloads");toast(number(msg.count)+" added to your install list.");break;
 case "familyDone":go("steam");if(msg.count){scope="family";changePage()}break;
 case "openRetro":go("rom");retroSetup();break;
 case "raStatus":retroStatus(msg);break;
 case "detail":if(dialogId===msg.id){detail=msg;details()}break;
 case "stars":stars=new Set(msg.favorites);nav();paint();if(modal.open&&detail)details();break;
 case "live":live=msg.friends;paint();break;
 case "added":go(msg.source);break;
 case "toast":toast(msg.text);break;
 case "error":$("#actions button")?.classList.remove("spin");if($("#splash"))$("#splash span").textContent=msg.text;toast(msg.text);break;
 }
});


let storeTerm="",offers={};
function compare(){
 if(page!=="stores")return;
 if(query.length<2){$("#query").focus();toast("Enter at least two characters to compare prices.");return}
 storeTerm=query;offers={};paint();send("compare","",query);
}
function compareBox(){
 const launch=note("search",`<strong>Compare Steam and GOG</strong><br>Search both US stores for current listings in USD. Press Enter or click Compare.`,button("compare","","search","Compare","primary"));
 if(!storeTerm||query!==storeTerm)return launch;
 function results(k){
  const r=offers[k];
  if(!r)return `<div class="note">Searching ${label(k)}…</div>`;
  if(!r.items.length)return note("store",r.error?"Store lookup unavailable.":"No matches returned.",button("store",k,"external-link","Visit store","","",query));
  return r.items.map(x=>{
   const id=k+"_"+x.id;
   const match=byId.has(id)||all.some(g=>clean(g.title)===clean(x.title));
   return `<button class="offer panel" title="Open in Relay" ${act("offer",id)}>${pic(x.image,"thumb")}<div class="grow"><strong>${e(x.title)}</strong>${match?'<small class="green">Title in library</small>':""}</div><div class="price">${x.before?`<s>${e(x.before)}</s>`:""}${e(x.price)}</div>${svg("chevron-right")}</button>`;
  }).join("");
 }
 return launch+`<div class="columns">${["steam","gog"].map(k=>`<div><h3 class="inline">${brand(k)} ${label(k)}</h3>${results(k)}</div>`).join("")}</div>
 <p class="small">Store prices can change. Check the edition, region and final total on the product page. A library match may be a past play session.</p>`;
}

send("ready");






