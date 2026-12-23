"use strict";
let padState=null,padRescan=false;
const padCount=()=>padState?.pads.filter(p=>!p.auxiliary).length||0;
const canUseSteam=()=>data.clients.includes("steam");
function inputLink(g,compact=false){
 if(!g?.steamInput||!canUseSteam())return "";
 return button("steamInput",g.id,compact?"arrow-up-right":"gamepad-2",compact?"Configure":"Steam Input","padAction","Open Steam’s Controller tab for "+g.title);
}
function padIllustration(){
 return `<svg viewBox="0 0 245 164" class="padArt" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round" stroke-width="3" aria-hidden="true">
 <path d="M36 51l8-18Q48 26 65 26h14l6 12m75 0 6-12h14q17 0 21 7l8 18" stroke-width="6"/>
 <path d="M86 42Q50 23 33 54c-14 26-21 70-14 86 7 17 25 13 37-4l22-28h89l22 28c12 17 30 21 37 4 7-16 0-60-14-86q-17-31-53-12z" fill="#202b26"/>
 <g fill="#18201d"><circle cx="95" cy="101" r="22"/><circle cx="150" cy="101" r="22"/></g>
 <g stroke-width="2.4"><circle cx="95" cy="101" r="13"/><circle cx="150" cy="101" r="13"/><circle cx="122.5" cy="60" r="7"/>
 <path d="M57 54h10v11h11v10H67v11H57V75H46V65h11zM94 61h5m47 0h5"/>
 <g fill="currentColor"><circle cx="184" cy="54" r="4.5"/><circle cx="184" cy="85" r="4.5"/><circle cx="168" cy="69.5" r="4.5"/><circle cx="200" cy="69.5" r="4.5"/></g></g></svg>`;
}
function padDevices(){
 const pads=padState?.pads||[],active=padCount();
 const title=!padState?"Checking devices…":padState.failed?"Couldn’t read Windows devices":active?number(active)+(active===1?" controller interface":" controller interfaces"):"No gamepad detected";
 const hint=padState?.failed?"Rescan or open Steam to check your controller.":active?"Check Connected Controllers in Steam to confirm which pads are awake and ready.":"Connect or wake a controller. Relay checks for changes automatically.";
 return `<section class="padsCard padsDevices" aria-live="polite">
 <div class="label">Windows devices</div>
 <h3>${e(title)}</h3>
 ${pads.filter(p=>!p.auxiliary).map(p=>`<div class="padRow">${svg("gamepad-2")}<div class="grow"><strong class="ell">${e(p.name)}</strong><small>${e(p.hardware)}</small></div><span class="pill">${e(p.mode)}</span></div>`).join("")}
 <p>${e(hint)}</p>
 ${pads.filter(p=>p.auxiliary).map(p=>`<div class="padOther">${svg("cpu")}<div class="grow"><strong>${e(p.name)}</strong><small>${e(p.mode)} · ${e(p.hardware)}</small></div>${p.hardware==="3434:0EA0"?button("analog","","joystick","Analog test","","GTA VI analog test"):""}</div>`).join("")}
 </section>`;
}
function padGames(){
 const games=all.filter(g=>g.steamInput&&!g.software&&(query?find(g.title):g.installed));
 games.sort((a,b)=>Number(b.installed)-Number(a.installed)||b.last-a.last||nameSort(a,b));
 const rows=games.slice(0,limit).map(g=>`<div class="padGame">
 ${dlPic(g,"steam")}<div class="grow"><button class="ell dlTitle" ${act("detail",g.id)} title="${e(g.title)}">${e(g.title)}</button>
 <small>${g.installed?"Installed":"Library only"}${g.last?" · Last played "+e(date(g.last)):""}</small></div>
 ${inputLink(g,true)}</div>`).join("");
 return `<section class="padsGames">
 <h2>${query?"Steam results":"Installed Steam games"} <span class="pill">${number(games.length)}</span></h2>
 <p>Choose <strong>Configure</strong>, then <strong>Controller Configurator</strong> in Steam to edit a layout.</p>
 ${games.length?`<div class="padsCard">${rows}</div>`:empty("search","No games found",query?"Search for the Steam edition of a game.":"Search your Steam library by title.")}
 ${games.length>limit?`<div class="section">${button("more","","chevron-down","Show more")}</div>`:""}</section>`;
}
function controllers(){
 const steam=canUseSteam();
 return `<div class="padsLayout">
 <section class="padsHero">${padIllustration()}<div class="label">${brand("steam")} Steam Input</div>
 <h2>Controller setup</h2>
 <p>${steam?"Select your controller in Steam to test the inputs or set up its buttons.":"Install Steam and refresh your library to enable controller setup."}</p>
 ${steam?button("steamInput","settings","arrow-up-right","Open Steam settings","primary","Open Steam → Settings → Controller"):button("store","steam","store","Steam store","primary")}</section>
 ${padDevices()}
 ${steam?padGames():`<section class="padsGames"><h2>Game layouts</h2><p>Steam is required for game layouts. Use Refresh after installing it.</p></section>`}
 <section class="padsHelp"><h2>In Steam</h2><div class="padsCard">
 <div>${svg("gamepad-2")}<div><h3>Native HID</h3><p>For a new pad, choose <strong>Begin Setup</strong> if shown. If Steam treats it as generic, check <strong>Show Advanced Settings → Enable Steam Input for generic controllers</strong>.</p></div></div>
 <div>${svg("settings-2")}<div><h3>One game only</h3><p>Use the game’s <strong>Override</strong> menu to enable Steam Input just for that game. Launch through Steam for its layout.</p></div></div>
 <div>${svg("monitor")}<div><h3>Desktop &amp; shortcuts</h3><p>Under <strong>Show Advanced Settings</strong>, scroll to <strong>Non-Game Controller Layouts</strong>. Edit the desktop layout or Guide button chords.</p></div></div>
 </div></section></div>`;
}
function receivePads(msg){
 const previous=padState;
 padState=msg;
 if(!data)return;
 if(padRescan){
  padRescan=false;
  if(page==="controllers")toast(msg.failed?"Windows device scan failed.":padCount()?"Controller list refreshed.":"No gamepad detected. Try waking your controller.");
 }
 if(JSON.stringify(previous)===JSON.stringify(msg))return;
 const navButton=$('#nav [data-id="controllers"]');
 if(navButton){
  navButton.querySelector(".count")?.remove();
  if(padCount())navButton.insertAdjacentHTML("beforeend",`<span class="count">${padCount()}</span>`);
 }
 if(page==="controllers"&&$(".padsDevices"))$(".padsDevices").outerHTML=padDevices();
 else if(previous&&!previous.failed&&!msg.failed&&!modal.open&&!shopState&&!document.hidden){
  const added=msg.pads.find(p=>!p.auxiliary&&!previous.pads.some(x=>x.hardware===p.hardware&&x.mode===p.mode));
  if(added){
   toast(added.name+" · "+added.mode+" detected");
   if(canUseSteam()){
    $("#toast").insertAdjacentHTML("beforeend",button("padSetup","","arrow-up-right","Steam Input","primary","Configure in Steam"));
    clearTimeout(toastTimer);toastTimer=setTimeout(()=>$("#toast").classList.remove("show"),8500);
   }
  }
 }
}
function checkPads(){if(data&&!document.hidden&&page==="controllers"&&!shopState)send("controllers")}
window.addEventListener("focus",checkPads);
setInterval(checkPads,5000);

