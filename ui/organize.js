"use strict";
vectors["sliders"]='<path d="M3 6h5m4 0h9M3 17h10m4 0h4"/><circle cx="10" cy="6" r="2.4"/><circle cx="15" cy="17" r="2.4"/>';
vectors["shuffle"]='<path d="M3 5h2c6 0 8 14 14 14h2m-4-4 4 4-4 3M3 19h2c2 0 4-2 5-4m4-7c2-2 3-3 5-3h2m-4-3 4 3-4 4"/>';
const themes={volt:["Volt","#c1fa67","#15161b"],tide:["Tide","#63e3dc","#0c222c"],iris:["Iris","#b8a1ff","#1d1633"],amber:["Amber","#ffba68","#2c1b12"],rose:["Rose","#ffa0be","#2b1622"],ice:["Glacier","#97cbff","#102037"]};
const stages={backlog:"Backlog",playing:"Playing",completed:"Completed",paused:"On hold",dropped:"Dropped"};
const freshFilters=()=>({source:"",availability:"all",status:"",tag:"",visibility:"visible",favorites:false,copies:false,unplayed:false});
let filters=freshFilters(),extended=false,viewName="",chosenGames=[],picked="",batchIds=new Set();
const stateFor=g=>data.plans?.[g.titleKey]||{};
const tagsFor=()=>[...new Set(Object.values(data.plans||{}).flatMap(p=>p.tags||[]))].sort(collator.compare);
function accent(){
 const root=document.documentElement;
 root.dataset.theme=data.theme||"volt";root.dataset.density=data.density||"normal";
 root.style.setProperty("--lime",(themes[data.theme]||themes.volt)[1]);
}
function palette(){
 return `<div class="palette" aria-label="Color scheme">${Object.entries(themes).map(([id,[name,ink,bg]])=>`<button ${act("theme",id)} aria-pressed="${id===data.theme}" style="--ink:${ink};--swatch:${bg}"><i></i>${name}${id===data.theme?svg("check"):""}</button>`).join("")}</div>`;
}
function appearance(){
 return `<section class="appearance"><h3>Color scheme</h3>${palette()}<div class="row"><strong class="grow">Cover size</strong>${values("density",{compact:"Small",normal:"Medium",large:"Large"},data.density)}</div></section>`;
}
function welcome(){
 const found=sources.filter(k=>data.clients.includes(k));
 openBox(`<div id="welcome" class="content"><div class="label">Quick setup</div><h2>Your library is ready</h2>
 <p>Relay found ${number(groups.size)} titles and ${number(found.length)} launchers on this PC. No Relay account required.</p>
 <div class="tags">${found.map(k=>`<button class="btn" ${act("nav",k)}>${brand(k)}${label(k)}</button>`).join("")}</div>
 ${appearance()}
 <section class="note">${svg("monitor-play")}<div class="grow"><strong>Steam overlay &amp; controller layouts</strong><br>${data.romOverlay?.available?"Your shared Steam shortcut is connected.":"Add Relay ROMs.exe as a non-Steam game once for compatible local games and ROMs."}</div>${button("overlaySettings","","settings-2","Setup")}</section>
 <div class="tags">${button("close","","library-big","Open library","primary")}${button("plus","","plus","Add games")}${button("nav","downloads","download","Downloads")}</div></div>`);
}
function routeInfo(g){
 if(!g.installed)return "";
 if(g.steamInput&&g.method!=="Custom EXE")return note("gamepad-2","<strong>Native Steam launch</strong><br>Steam controls the overlay and the layout for this game.",inputLink(g));
 const eligible=["Direct EXE","Direct","Custom EXE"].includes(g.method)||g.source==="rom"&&(usingRetro()||g.platform==="PS2");
 if(!eligible)return note("monitor","<strong>Launcher managed</strong><br>The original launcher starts this game. Steam may not be able to attach.");
 const available=data.romOverlay?.available,off=g.noOverlay,disabled=g.source==="rom"&&data.romOverlay?.disabled;
 const status=!available?"Steam shortcut unavailable":disabled?"Steam overlay off for ROMs":off?"Direct launch":"Through Steam";
 return note("gamepad-2",`<strong>${status}</strong><br>${available&&!disabled?"The shared Relay ROMs shortcut uses one Steam Input layout for all compatible games.":"Relay will open this game directly."}`,
  `<div class="tags">${available&&!disabled?button("gameOverlay",g.id,"monitor-play",off?"Use Steam":"Launch directly","","",off?"on":"off"):""}${button("overlaySettings","","settings-2","Setup")}</div>`);
}
function titleMarks(g){
 const p=stateFor(g),text=p.hidden?"Hidden":stages[p.status];
 return text?`<span class="mark">${text}</span>`:"";
}
function organize(g){
 const p=stateFor(g),tags=tagsFor();
 return `<div class="stack" id="organizer"><h3>Play status</h3>
 <div class="tags">${Object.entries({"":"No status",...stages}).map(([key,title])=>button("stage",key,"",title,(p.status||"")===key?"selectedStage":"")).join("")}</div>
 <input id="stage" type="hidden" value="${e(p.status)}">
 <label class="field">Collections<input class="edit" id="collections" maxlength="500" value="${e((p.tags||[]).join(", "))}" placeholder="Co-op, Weekend, Story games"></label>
 <small>Separate names with commas. Status and collections apply to all copies.</small>
 ${tags.length?`<div class="tags">${tags.slice(0,16).map(t=>button("tag",t,"plus",t)).join("")}</div>`:""}
 ${g.family.length>1?`<label class="field">Preferred copy<select id="preferred"><option value="">Automatic · installed first</option>${g.family.map(x=>`<option value="${e(x.id)}" ${x.id===p.preferred?"selected":""}>${e(label(x.source))} · ${e(x.edition||x.title)} · ${x.installed?"Installed":"In library"}</option>`).join("")}</select></label>`:""}
 <label class="tick"><input type="checkbox" id="hideTitle" ${p.hidden?"checked":""}>Hide this title from game lists</label>
 <div class="tags">${button("commitPlan",g.id,"check","Save changes","primary")}<small>Find hidden titles under Filters → Visibility.</small></div></div>`;
}
function applyPlans(){
 for(const list of groups.values())list.sort(sortCopies);
}
function fits(g){
 const p=stateFor(g),f=filters;
 return (f.visibility==="both"||!!p.hidden===(f.visibility==="hidden"))
 && (!f.status||f.status===p.status)&&(!f.tag||p.tags?.includes(f.tag))
 && (!f.copies||g.family.length>1)&&(!f.unplayed||(!g.minutes&&!g.last))&&(!f.favorites||stars.has(g.id))
 && (!f.source||(f.source==="pc"?g.source!=="rom":g.source===f.source))
 && (f.availability==="all"||(f.availability==="installed"?g.installed:f.availability==="missing"?!g.installed:canInstall(g)));
}
const canInstall=g=>!g.installed&&g.route==="install"&&g.method!=="Custom EXE";
function chooseLibrary(){
 let games;
 if(page==="library")games=Array.from(groups.values(),f=>f.find(fits)).filter(Boolean);
 else if(page==="rom")games=romGroupsList().filter(fits);
 else games=all.filter(g=>(page==="favorites"?stars.has(g.id):g.source===page)&&fits(g));
 if(query){
  const needle=clean(query),terms=query.split(/\s+/).map(clean).filter(Boolean);
  games=games.filter(g=>g.family.some(x=>x.searchKey.includes(needle)||terms.every(t=>x.searchKey.includes(t)))||stateFor(g).tags?.some(t=>find(t)));
 }
 if(scope==="family")games=games.filter(g=>g.shared);
 if(scope==="borrowed")games=games.filter(g=>g.shared&&!g.shared.ownCopy);
 if(scope==="installed")games=games.filter(g=>g.installed);
 return games.sort(orderGames);
}
function resetLibrary(){
 filters=freshFilters();extended=false;viewName="";picked="";
}
function filterCount(){return Object.entries(freshFilters()).filter(([k,v])=>filters[k]!==v).length}
function dropdown(key,title,values){
 const pairs=Array.isArray(values)?values:Object.entries(values);
 return `<label class="field">${title}<select data-filter="${key}" aria-label="${title}">${pairs.map(([k,name])=>`<option value="${e(k)}" ${filters[key]===k?"selected":""}>${e(name)}</option>`).join("")}</select></label>`;
}
function filtersPanel(){
 const views=page==="library"?data.views||[]:[];
 const buttons=views.length?`<div class="savedViews tags"><span class="label">Saved</span>${views.map(v=>button("view",v.name,"",v.name,v.name===viewName?"selectedStage":"")).join("")}${viewName?button("deleteView",viewName,"trash-2","","clear","Delete saved view"):""}</div>`:"";
 if(!extended)return buttons;
 return buttons+`<section class="filters">
 <div class="filterGrid">
 ${page==="library"||page==="favorites"?dropdown("source","Platform",{"":"All platforms",pc:"PC only",...Object.fromEntries(sources.map(k=>[k,label(k)]))}):""}
 ${dropdown("availability","Availability",{all:"All games",installed:"Installed",missing:"Not installed",installable:"Ready to install"})}
 ${dropdown("status","Play status",{"":"Any status",...stages})}
 ${dropdown("tag","Collection",[["","All collections"],...tagsFor().map(t=>[t,t])])}
 ${dropdown("visibility","Visibility",{visible:"Visible",hidden:"Hidden",both:"Include hidden"})}</div>
 <div class="tags">${[["favorites","Favorites"],["copies","Multiple copies"],["unplayed","No play history"]].map(([key,label])=>`<label class="tick"><input type="checkbox" data-filter="${key}" ${filters[key]?"checked":""}>${label}</label>`).join("")}
 <div class="grow"></div>${button("clearFilters","","refresh-cw","Reset","clear")}${page==="library"?button("saveView","","plus","Save view"):""}</div></section>`;
}
function finderTools(){
 const n=filterCount();
 return button("filters","","sliders",n?"Filters · "+n:"Filters",extended||n?"selectedStage":"")+
 (chosenGames.some(x=>x.installed&&!x.software)?button("pickGame","","shuffle","Pick for me","","Choose a random installed game from these results"):"")+
 (chosenGames.some(canInstall)?button("batch","","download","","","Select games to install"):"");
}
function pickGame(){
 let pool=chosenGames.filter(g=>g.installed&&!g.software);
 if(pool.length>1)pool=pool.filter(g=>g.id!==picked);
 if(!pool.length)return;
 const g=pool[Math.floor(Math.random()*pool.length)];picked=g.id;
 openBox(`<div class="content suggestion"><div class="label">From your results</div>${poster(g)}<h2>${e(g.title)}</h2>
 <p>${e(g.source==="rom"?romName(g):label(g.source))} · ${hours(g.minutes)||"Installed"}</p>
 <div class="tags">${play(g)}${button("detail",g.id,"ellipsis","Details")}${button("pickGame","","shuffle","Pick again")}</div></div>`,true);
}
function batchRows(q){
 const games=chosenGames.filter(g=>canInstall(g)&&!queued(g.id)&&find(g.title,q));
 return games.slice(0,100).map(g=>`<label class="tick batchRow"><input type="checkbox" data-batch="${e(g.id)}" ${batchIds.has(g.id)?"checked":""}>${brand(g.source)}<span class="grow ell">${e(g.title)}</span><small>${label(g.source)}</small></label>`).join("")+(games.length>100?"<p>Search to narrow the first 100 results.</p>":!games.length?"<p>No more matching titles to queue.</p>":"");
}
function batchDialog(){
 batchIds=new Set();
 openBox(`<div class="content stack" id="batch"><h2>Plan installations</h2><p>Choose games to add to Downloads. Start each install there and confirm in its launcher. This list uses your current filters.</p>
 <input id="batchSearch" class="edit" type="search" placeholder="Search installable games" aria-label="Search installable games">
 <div id="batchRows">${batchRows("")}</div><div class="row"><strong class="grow" id="batchCount">0 selected</strong>${button("nav","downloads","download","Downloads")}${button("batchCommit","","plus","Add to install list","primary")}</div></div>`);
 $("#batch [data-act=batchCommit]").disabled=true;$("#batchSearch").focus();
}
document.addEventListener("input",ev=>{if(ev.target.id==="batchSearch")$("#batchRows").innerHTML=batchRows(ev.target.value)});
document.addEventListener("change",ev=>{
 const el=ev.target,k=el.dataset.filter,id=el.dataset.batch;
 if(k){
  filters[k]=el.type==="checkbox"?el.checked:el.value;viewName="";
  if(k==="availability")scope="all";
  changePage();$('select[data-filter="'+k+'"],input[data-filter="'+k+'"]')?.focus({preventScroll:true});
 }
 if(id){
  if(el.checked&&batchIds.size>=100){el.checked=false;toast("Select up to 100 games at a time.");return}
  if(el.checked)batchIds.add(id);else batchIds.delete(id);
  $("#batchCount").textContent=batchIds.size+" selected";$("#batch [data-act=batchCommit]").disabled=!batchIds.size;
 }
});
