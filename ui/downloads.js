"use strict";
let transfers={jobs:[],recent:[],sources:[],issues:[],queue:[],requests:[]},dlReady=false,dlExpanded=false;
const dlSites=["steam","gog","epic","origin","uplay","bnet","xboxone","microsoft","minecraft"];
const dlStatus=s=>s==="microsoft"||data.clients.includes(s);
const dlLabel=s=>s==="gog"?"GOG Galaxy":s==="uplay"?"Ubisoft Connect":storeName(s);
const pending=t=>!["Update available","Canceled","Interrupted","Incomplete"].includes(t.state)||t.canResume;
const dlCount=()=>transfers.jobs.filter(pending).length;
const queued=id=>transfers.queue.includes(id);
function queueButton(g){
 if(!g.route||g.installed)return "";
 return queued(g.id)?button("nav","downloads","check","On install list"):button("queue",g.id,"plus","Add to install list","","Add to Downloads","add");
}
function dlManager(s,compact=false){
 if(!dlStatus(s))return button("store",s,"store",compact?"Store":"Visit store","","Open "+dlLabel(s)+" in Relay");
 const text=s==="steam"||s==="microsoft"?"Downloads":s==="epic"?"Library":compact?"Open":"Open launcher";
 return button("manager",s,"arrow-up-right",text,"","Open "+dlLabel(s)+(text==="Downloads"?" downloads":""));
}
function dlManagers(){
 const names={steam:"Progress & history",gog:"Galaxy jobs",epic:"Incomplete installs",bnet:"Recent agent progress",microsoft:"Downloads & updates"};
 return `<div class="dlAside"><h3>Launchers</h3><div class="dlPanel dlManagers">${dlSites.map(s=>{
  let sub=!dlStatus(s)?"Launcher not detected":transfers.issues.includes(s)?"Status unavailable":
    s==="microsoft"?names[s]:transfers.sources.includes(s)?names[s]:"Manage in launcher";
  return `<div class="dlPlatform">${brand(s)}<div class="grow"><strong class="ell">${e(dlLabel(s))}</strong><small class="ell">${e(sub)}</small></div>${dlManager(s,true)}</div>`
 }).join("")}</div>
 <div class="dlWeb"><h3>Account downloads</h3>
 <button ${act("remoteGames","steam")}>${brand("steam")} Steam remote library ${svg("chevron-right","push")}</button>
 <button ${act("remoteGames","gog")}>${brand("gog")} GOG offline installers ${svg("chevron-right","push")}</button>
 </div></div>`;
}
function dlPic(g,s){
 return `<div class="dlPic">${brand(s)}${g?pic(g.hero||g.cover):""}</div>`;
}
function dlTitle(g,title){
 return g?`<button class="ell dlTitle" title="${e(title)}" ${act("detail",g.id)}>${e(title)}</button>`:`<strong class="ell" title="${e(title)}">${e(title)}</strong>`;
}
function dlTime(seconds){
 return seconds>=3600?Math.ceil(seconds/3600)+" h":seconds>=60?Math.ceil(seconds/60)+" min":Math.ceil(seconds)+" s";
}
function transferRow(t,finished=false){
 const g=byId.get(t.game),file=t.kind==="Store file";
 const pct=t.total>0?Math.max(0,Math.min(100,Math.floor(100*(t.done||0)/t.total))):t.percent;
 const amount=t.total?`${bytes(t.done)||"0 B"} of ${bytes(t.total)}`:t.done?bytes(t.done):"";
 const rate=t.speed>0?bytes(t.speed)+"/s":"";
 const eta=t.speed>0&&t.total>t.done?dlTime((t.total-t.done)/t.speed)+" left":"";
 const op=(id,icon,title)=>button("fileJob",t.key,icon,"","clear",title,id);
 const fileActions=(t.canPause?op("pause","pause","Pause"):t.canResume?op("resume","play","Resume"):"")+
  (t.canCancel?op("cancel","x","Cancel download"):t.canShow?op("show","folder-open","Show folder"):op("dismiss","x","Dismiss"));
 const status=finished?new Date(t.time*1000).toLocaleString(undefined,{month:"short",day:"numeric",hour:"numeric",minute:"2-digit"}):t.state;
 const progress=!finished&&pct!=null&&t.state!=="Canceled";
 return `<div class="dlRow ${finished?"completed":""}">${dlPic(g,t.source)}
  <div class="grow">${dlTitle(g,t.title)}
  <small class="ell">${[dlLabel(t.source),t.kind,finished?bytes(t.total):amount,rate,eta].filter(Boolean).map(x=>e(x)).join(" · ")}</small>
  ${progress?`<div class="bar" role="progressbar" aria-valuenow="${pct}" aria-label="Download progress"><i style="width:${pct}%"></i></div>`:""}
  </div><div class="dlStatus">${finished?svg("circle-check","green"):""}${e(status)}${progress?` <strong>${pct}%</strong>`:""}</div>
  ${file?`<div class="dlCommands">${fileActions}</div>`:finished?"":dlManager(t.source,true)}</div>`;
}
function installRow(id,i){
 const g=byId.get(id);
 if(!g)return "";
 const inLauncher=transfers.jobs.some(j=>j.game===id&&pending(j));
 const requested=transfers.requests.includes(id);
 const move=(dir,icon,hint,disabled=false)=>`<button class="icon clear" ${act("queue",id,dir)} title="${hint}" aria-label="${hint}" ${disabled?"disabled":""}>${svg(icon)}</button>`;
 const info=g.installed?"Installed":inLauncher?"In launcher":requested?"Request sent · confirm in launcher":g.route==="install"?"Ready to request":g.route==="store"?"Launcher not detected":"Choose in launcher";
 const ctl=g.installed?play(g):inLauncher?dlManager(g.source,true):g.route==="install"?button("install",id,"download",requested?"Request again":"Install","","Request installation in "+dlLabel(g.source)):g.route==="store"?button("product",id,"store","Store"):button("install",id,"arrow-up-right","Launcher","","Open "+dlLabel(g.source));
 return `<div class="dlRow planned"><span class="dlIndex">${i+1}</span>${dlPic(g,g.source)}<div class="grow">${dlTitle(g,g.title)}<small class="ell">${e(dlLabel(g.source))} · ${info}</small></div>
 <div class="dlCommands">${move("up","chevron-up","Move up",i===0)}${move("down","chevron-down","Move down",i===transfers.queue.length-1)}</div>${ctl}${move("remove","x","Remove from list")}</div>`;
}
function dlGames(term){
 const needle=clean(term);
 const found=all.filter(g=>g.route&&!g.installed&&(!needle||g.searchKey.includes(needle)||clean(dlLabel(g.source)).includes(needle))).sort((a,b)=>Number(stars.has(b.id))-Number(stars.has(a.id))||Number(b.route==="install")-Number(a.route==="install")||nameSort(a,b));
 return found.slice(0,60).map(g=>`<div class="dlRow">${dlPic(g,g.source)}<div class="grow"><strong class="ell" title="${e(g.title)}">${e(g.title)}</strong>
  <small>${e(dlLabel(g.source))} · ${g.route==="install"?"Install request":g.route==="store"?"View store":"Open launcher"}</small></div>
  ${queued(g.id)?button("queue",g.id,"check","Added","liked","Remove from install list","remove"):button("queue",g.id,"plus","Add","","Add to install list","add")}</div>`).join("")+(found.length>60?`<p class="dlHint">Showing 60 of ${number(found.length)} matches. Type more to narrow the list.</p>`:"")||
  `<p class="dlHint">No matching uninstalled games. Check the title or sync your library.</p>`;
}
function addDownloads(){
 openBox(`<div class="content picker"><h2>Add to install list</h2><p>Choose games from your library. You decide when to start each one. A past play record may not mean you still own the game.</p>
  <div class="dlInput">${svg("search")}<input id="dlSearch" type="search" aria-label="Find games to add" autocomplete="off" placeholder="Game or launcher" maxlength="150"></div>
  <div id="dlMatches">${dlGames("")}</div><div class="row dlFoot"><small class="grow" id="dlPicked">${number(transfers.queue.length)} on your list</small>${button("close","","check","Done","primary")}</div></div>`);
 $("#dlSearch").oninput=ev=>{$("#dlMatches").innerHTML=dlGames(ev.target.value);$("#dlMatches").scrollTop=0};
 $("#dlSearch").focus();
}
function downloads(){
 const matches=t=>!query||find(t.title+" "+dlLabel(t.source)+" "+t.state);
 const jobs=transfers.jobs.filter(matches);
 const recent=transfers.recent.filter(matches);
 const plans=transfers.queue.map((id,i)=>({id,i,g:byId.get(id)})).filter(x=>x.g&&matches({title:x.g.title,source:x.g.source,state:""}));
 const next=plans.find(x=>!x.g.installed&&!transfers.requests.includes(x.id)&&!transfers.jobs.some(t=>t.game===x.id&&pending(t)))?.g;
 const speed=jobs.reduce((n,t)=>n+(t.speed||0),0);
 const title=(name,count,extra="")=>`<div class="dlSection"><h3>${e(name)} <span class="pill">${count}</span></h3>${extra}</div>`;
 const idle=`<div class="dlIdle">${svg("download","dlBig")}<div><h2>${!dlReady?"Checking downloads…":query?"No matching transfers":"No transfers detected"}</h2>
  <p>${!dlReady?"Reading local launcher records.":query?"Try a different game or launcher.":"Relay checks local queues every 3 seconds. Use the launcher controls for transfers managed there."}</p></div></div>`;
 return `<div class="downloadLayout"><div class="dlMain">
 <div class="dlSection"><h2>Transfers</h2><div class="dlLive">${speed>0?e(bytes(speed))+"/s · ":""}<i></i>${dlReady?"Auto refresh":"Checking"}</div></div>
 ${jobs.length?`<div class="dlPanel">${jobs.map(t=>transferRow(t)).join("")}</div>`:idle}
 ${transfers.issues.length?`<p class="dlHint">Unable to read ${transfers.issues.map(k=>e(dlLabel(k))).join(", ")}. Open the launcher to check its queue.</p>`:""}
 ${title("Install list",plans.length,next?.route==="install"?button("install",next.id,"download","Start next","","Request "+next.title+" in "+dlLabel(next.source)):"")}
 ${plans.length?`<div class="dlPanel">${plans.map(x=>installRow(x.id,x.i)).join("")}</div><p class="dlHint">Start requests one at a time. Removing a title here leaves launcher downloads alone. Refresh the library after an install.</p>`:
  `<div class="dlPlanEmpty">${svg("list-filter-plus")}<div class="grow"><strong>${query?"No matching games":"Plan your next installs"}</strong><p>Add titles, change their order and start each install when ready.</p></div>${button("dlAdd","","plus","Add games")}</div>`}
 ${recent.length?title("Recently completed",recent.length,recent.length>5?button("dlExpand","",dlExpanded?"chevron-up":"chevron-down",dlExpanded?"Show fewer":"Show all","clear"):"")+
 `<div class="dlPanel">${recent.slice(0,dlExpanded?60:5).map(t=>transferRow(t,true)).join("")}</div>`:""}
 </div>${dlManagers()}</div>`;
}
function receiveTransfers(msg){
 const oldList=transfers.queue.join("|"),changed=!dlReady||JSON.stringify(transfers)!==JSON.stringify(msg);
 transfers=msg;dlReady=!!msg.scanned;
 if(!changed)return;
 data.installQueue=transfers.queue;
 if(oldList!==transfers.queue.join("|")){
  if(modal.open&&$("#dlSearch")){
   $("#dlMatches").innerHTML=dlGames($("#dlSearch").value);
   $("#dlPicked").textContent=number(transfers.queue.length)+" on your list";
  }else if(modal.open&&detail)details();
 }
 const navButton=$('#nav [data-id="downloads"]');
 if(navButton){navButton.querySelector(".count")?.remove();if(dlCount())navButton.insertAdjacentHTML("beforeend",`<span class="count">${dlCount()}</span>`)}
 if(page==="downloads"||oldList!==transfers.queue.join("|"))paint();
}
function checkDownloads(){
 if(!document.hidden&&!shopState&&data&&page==="downloads")send("downloads");
}
document.addEventListener("visibilitychange",checkDownloads);
setInterval(checkDownloads,3000);
setInterval(()=>{
 if(data&&!document.hidden&&!shopState&&page!=="downloads"&&(dlCount()||transfers.requests.length))send("downloads");
},15000);
