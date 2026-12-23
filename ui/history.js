"use strict";
vectors.calendar='<rect x="3" y="5" width="18" height="16" rx="3"/><path d="M7 3v4m10-4v4M3 10h18M8 15h2m4 0h2"/>';
vectors.yt='<path fill="#ff3349" stroke="none" d="M23 12c0-3-.3-5.4-1.1-6.2C21 4.8 18 4.5 12 4.5S3 4.8 2.1 5.8C1.3 6.6 1 9 1 12s.3 5.4 1.1 6.2c.9 1 3.9 1.3 9.9 1.3s9-.3 9.9-1.3C22.7 17.4 23 15 23 12"/><path fill="white" stroke="none" d="M10 8.5 16 12l-6 3.5Z"/>';
const isoDay=d=>[d.getFullYear(),String(d.getMonth()+1).padStart(2,"0"),String(d.getDate()).padStart(2,"0")].join("-");
const todayKey=()=>isoDay(new Date());
const displayDay=(s,year=true)=>new Date(s+"T12:00:00").toLocaleDateString("en-US",{month:"long",day:"numeric",...(year?{year:"numeric"}:{})});
const anniversary=(date,day)=>date&&date.substring(5)===day.substring(5)?Number(day.substring(0,4))-Number(date.substring(0,4)):0;
let calendarState=null,videoTimer,videoTicket=0,updatingHistory=false;
let lastDay=todayKey();
function calendarGames(mode="all"){
 const result=[],seen=new Set();
 for(const list of groups.values())for(const g of list){
  if(!g.release?.date||g.software||stateFor(g).hidden||mode==="rom"&&g.source!=="rom"||mode==="pc"&&g.source==="rom")continue;
  const key=g.titleKey+"|"+g.release.date;
  if(seen.has(key))continue;
  seen.add(key);result.push(g);
 }
 return result;
}
function eventsOn(day,mode){
 return calendarGames(mode).filter(g=>anniversary(g.release.date,day)>0).sort((a,b)=>a.release.date.localeCompare(b.release.date)||nameSort(a,b));
}
function calendarNav(){
 const n=eventsOn(todayKey()).length;
 return `<button class="nav" ${act("onThisDay","all")} title="This day in gaming history">${svg("calendar")}On this day${n?`<span class="count">${n}</span>`:""}</button>`;
}
function gameHistoryLink(g){
 const when=g.release?.date;
 return button("titleHistory",g.id,"calendar",when?"Game history · "+displayDay(when):"Game history","","Release history and YouTube videos for "+g.title);
}
function stopHistory(){
 clearTimeout(videoTimer);
 if(calendarState){calendarState=null;videoTicket++;send("stopVideos")}
}
function showHistory(mode="all",id="",day=todayKey()){
 dialogId="";detail=null;
 calendarState={mode,day,single:!!id,game:id,rows:[],editing:false};
 chooseDay();
}
function chooseDay(){
 const c=calendarState;
 c.editing=false;
 c.rows=c.single?[byId.get(c.game)].filter(Boolean):eventsOn(c.day,c.mode);
 if(!c.single)c.game=c.rows[Math.floor(Math.random()*c.rows.length)]?.id||"";
 drawHistory();
}
function shiftDay(delta){
 const d=new Date(calendarState.day+"T12:00:00");d.setDate(d.getDate()+delta);
 if(d.getFullYear()<1950||d.getFullYear()>9999)return;
 calendarState.day=isoDay(d);chooseDay();
}
function closestDay(){
 const dates=calendarGames(calendarState.mode).map(g=>g.release.date);
 const d=new Date(calendarState.day+"T12:00:00");
 for(let i=1;i<=366;i++){
  d.setDate(d.getDate()+1);
  if(d.getFullYear()>9999)break;
  const key=isoDay(d);
  if(dates.some(s=>anniversary(s,key)>0))return key;
 }
 return "";
}
function drawHistory(){
 const c=calendarState,g=byId.get(c.game),index=c.rows.indexOf(g);
 const count=c.rows.length,ticket=String(++videoTicket);
 clearTimeout(videoTimer);send("stopVideos");
 const when=g?.release?.date;
 const age=anniversary(when,c.day);
 const milestone=age>0?`Released ${age} ${age===1?"year":"years"} ago${c.day===todayKey()?" today":""}`:"Release history";
 const facts=g?.release;
 const developer=facts?.developer||g?.developer,publisher=facts?.publisher;
 const target=g?.source==="rom"?romName(g):facts?.source==="Steam store"?"Steam":g?.source==="local"?"Local game":label(g?.source);
 const datePicker=`<div class="row calDate">${button("dayStep","-1","chevron-left","","","Previous day")}<input id="calDay" type="date" aria-label="Anniversary date" min="1950-01-01" max="9999-12-31" value="${c.day}">${button("dayStep","1","chevron-right","","","Next day")}${button("calToday","","","Today")}</div>`;
 const controls=c.single?button("onThisDay","all","calendar","Today’s picks"):
  `<div class="row calControls">${datePicker}${values("historyMode",{all:"All games",pc:"PC",rom:"ROMs"},c.mode)}</div>`;
 const choices=count>1?`<div class="calChoices row">${button("dayGame","-1","chevron-left","","","Previous game")}
 <select aria-label="Choose a game" id="calGame">${c.rows.map((x,i)=>`<option value="${e(x.id)}" ${x===g?"selected":""}>${i+1} / ${count} · ${e(x.title)} · ${x.release.date.slice(0,4)}</option>`).join("")}</select>
 ${button("dayGame","1","chevron-right","","","Next game")}${button("dayGame","random","shuffle","Pick another")}</div>`:"";
 let body="";
 if(!g){
  const next=closestDay();
  body=empty("calendar",`No anniversaries on ${displayDay(c.day,false)}`,"No games in this selection have a matching full release date. You can still open Game history from any game.",next?button("nextEvent",next,"chevron-right","Next date · "+displayDay(next,false),"primary"):button("historyData","","download","Find release dates"));
 }else{
  const editor=c.editing?`<div class="row editRelease"><input id="customDay" type="date" aria-label="Release date" min="1950-01-01" max="${todayKey()}" value="${e(when)}">
  ${button("saveDate",g.id,"check","Save","primary")}${facts?.source==="Your date"?button("resetDate",g.id,"refresh-cw","Reset"):""}${button("editRelease","","x","","","Cancel")}</div>`:"";
  const elapsed=when?`<strong>${displayDay(when)}</strong> · Source: ${e(facts.source)}`:g.year?`${g.year} · Exact date unknown`:"Release date unknown";
  body=`<section class="calFeature">${g.hero?pic(g.hero,"calBg",false):""}
    <div class="calPoster">${poster(g)}</div><div class="calInfo">
    <div class="label">${milestone}</div>
    <h2>${e(g.title)}</h2>
    <div class="calPlatform">${brand(g.source)}${e(target)}${g.genre?" · "+e(g.genre):""}</div>
    <div class="calMeta">${elapsed} ${button("editRelease","","pencil","","clear","Edit release date for this copy")}</div>
    ${editor}
    ${developer||publisher?`<div class="calCredits">${developer?`Developed by ${e(developer)}`:""}${publisher&&publisher.toLowerCase()!==developer?.toLowerCase()?`${developer?" · ":""}Published by ${e(publisher)}`:""}</div>`:""}
    <div class="heroactions">${play(g)}${button("detail",g.id,"library-big","Game details")}</div>
    </div></section>
    <div class="row ytHeading">${svg("yt")}<div class="grow"><h3>Game history on YouTube</h3><small class="ell">${e("history of "+g.historyTopic)}</small></div>
    ${button("watchHistory",g.id,"external-link","All results","","Open search in your browser")}</div>
    <div id="videoResults" role="status" data-ticket="${ticket}"><p class="small">Looking for videos…</p></div>`;
 }
 openBox(`<div id="gamingHistory" class="content"><div class="calHeading"><div><div class="label">Relay · ${c.single?"Library":displayDay(c.day,false)}</div><h2>${c.single?"Game history":"This day in gaming history"}</h2></div>${c.single?controls:""}</div>
 ${c.single?"":controls} ${choices} ${body}
 <div class="calFooter"><span>Dates vary by region and edition. Only full dates count.</span>${button("historyData","","database",updatingHistory?"Updating dates…":"Release dates","clear")}</div></div>`);
 modal.classList.add("calendarBox");
 if(g)videoTimer=setTimeout(()=>{if(String(videoTicket)===ticket&&calendarState&&modal.open)send("historyVideos",g.id,ticket)},350);
}
function historyVideos(msg){
 const box=$("#videoResults");
 if(!modal.open||!box||box.dataset.ticket!==msg.ticket||msg.id!==calendarState?.game)return;
 if(!msg.items?.length){
  box.innerHTML=`<div class="row noVideo"><p class="grow">${msg.error?"Video previews are unavailable.":"No video previews found."} Try the full search on YouTube.</p>${button("retryHistory","","refresh-cw","Retry")}</div>`;return;
 }
 box.innerHTML=`<div class="videoGrid">${msg.items.slice(0,4).map(x=>`<button class="historyVideo" ${act("watchHistory",msg.id,x.id)} title="${e(x.title)}">
 <div class="preview">${svg("play")}<img referrerpolicy="no-referrer" src="https://i.ytimg.com/vi/${e(x.id)}/mqdefault.jpg" alt="">${x.duration?`<span>${e(x.duration)}</span>`:""}</div>
 <strong>${e(x.title)}</strong><small class="ell">${e(x.channel)}</small></button>`).join("")}</div>`;
}
function historyData(){
 const total=calendarGames().length,roms=calendarGames("rom").length;
 openBox(`<div class="content stack"><h2>Release dates</h2><p>${number(total)} dated entries · ${number(roms)} ROMs</p>
 <p>Relay reads local Steam and GOG Galaxy dates. Import the LaunchBox Games Database to find more matches by platform and title. The download is about 110 MB and matching runs locally.</p>
 <p>${data.historyUpdated?"Last imported "+date(data.historyUpdated)+".":"No metadata downloaded yet."} The pencil by a game’s date lets you correct it for that copy.</p>
 <p>YouTube previews send the selected title and gaming context in a public search when you open game history. Search results can vary. Videos open in your browser.</p>
 <div class="tags">${button("historyBack","","chevron-left","Back")}${updatingHistory?"<small>Importing…</small>":button("updateHistory","","download","Import release dates","primary")}</div></div>`,true);
}
function historyAction(cmd,id){
 const c=calendarState;
 switch(cmd){
  case "onThisDay":showHistory(id||"all");break;
  case "titleHistory":showHistory("all",id);break;
  case "historyMode":c.mode=id;chooseDay();break;
  case "dayStep":shiftDay(Number(id));break;
  case "calToday":c.day=todayKey();chooseDay();break;
  case "nextEvent":c.day=id;chooseDay();break;
  case "dayGame":{
   const n=c.rows.length,i=c.rows.findIndex(g=>g.id===c.game),delta=id==="random"?1+Math.floor(Math.random()*(n-1)):Number(id);
   c.game=c.rows[(n+i+delta)%n].id;c.editing=false;drawHistory();break;
  }
  case "editRelease":c.editing=!c.editing;drawHistory();if(c.editing)$("#customDay").focus();break;
  case "saveDate":if(!$("#customDay").value||!$("#customDay").checkValidity()){toast("Choose a release date through today.");break}
   send("setRelease",id,$("#customDay").value);break;
  case "resetDate":send("setRelease",id,"");break;
  case "historyData":clearTimeout(videoTimer);send("stopVideos");historyData();break;
  case "updateHistory":if(!updatingHistory){updatingHistory=true;send("indexHistory");historyData()}break;
  case "historyBack":case "retryHistory":if(c)drawHistory();else showHistory();break;
  default:return false;
 }
 return true;
}
function historyUpdate(msg){
 if(msg.type==="releaseUpdated"){
  const game=byId.get(msg.id);if(!game)return;
  game.release=msg.release;nav();paint();
  if(calendarState?.game===game.id&&modal.open)showHistory("all",game.id);
 }else{
  updatingHistory=false;
  if(modal.open&&$("#modal [data-act=historyBack]"))historyData();
  toast(msg.ok?"Release dates updated.":"Import failed. Your previous dates are still available.");
 }
}
document.addEventListener("change",ev=>{
 if(!calendarState)return;
 if(ev.target.id==="calDay"&&ev.target.value&&ev.target.checkValidity()){calendarState.day=ev.target.value;chooseDay()}
 if(ev.target.id==="calGame"&&ev.target.value){calendarState.game=ev.target.value;calendarState.editing=false;drawHistory()}
});
document.addEventListener("keydown",ev=>{
 if(!modal.open||!$("#gamingHistory")||ev.target.matches("input,select")||!calendarState||calendarState.rows.length<2)return;
 if(["ArrowLeft","ArrowRight"].includes(ev.key)){ev.preventDefault();historyAction("dayGame",ev.key==="ArrowLeft"?"-1":"1")}
});
function updateDay(){
 const now=todayKey();if(!data||now===lastDay)return;
 const advance=calendarState?.day===lastDay&&!calendarState.single&&modal.open&&$("#gamingHistory");
 lastDay=now;nav();
 if(advance){calendarState.day=now;chooseDay()}
}
setInterval(updateDay,60000);
document.addEventListener("visibilitychange",updateDay);
