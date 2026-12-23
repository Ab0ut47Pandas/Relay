"use strict";
let shopState=null,shopReturn=null,afterShop=null,shopObserver=null,shopPosition="";
const storeName=k=>k==="xboxone"?"Xbox":label(k);
const canSearchStore=k=>!["minecraft","origin","bnet"].includes(k);
function shopCommand(id,extra={}){
 if(shopState)window.chrome.webview.postMessage({action:"shop",id,key:shopState.key,...extra});
}
function sizeShop(){
 const slot=$("#shopSurface");
 if(!slot||!shopState||!innerWidth||!innerHeight)return;
 const rect=slot.getBoundingClientRect();
 const position=[shopState.key,innerWidth,innerHeight,rect.left,rect.top].join("/");
 if(position===shopPosition)return;
 shopPosition=position;
 shopCommand("rect",{left:rect.left/innerWidth,top:rect.top/innerHeight});
}
function shopNav(){
 for(const el of document.querySelectorAll("#nav .nav"))el.classList.toggle("on",el.dataset.id===(shopState?"stores":page));
}
function receiveShop(msg){
 const first=!shopState;
 const reset=first||shopState.key!==msg.key;
 if(first){
  shopReturn={game:modal.open?dialogId:"",tab,focus:document.activeElement};
  if(modal.open)modal.close();
  document.body.classList.add("shopping");
  $("main").inert=true;
  $("#shop").hidden=false;
 }
 shopState=msg;
 if(reset){
  shopNav();
  const options=[...sources.filter(k=>k!=="local"&&k!=="rom"),"microsoft"];
  const choose=`<div class="select changeShop" title="Switch store">${brand(msg.site)}<strong>${e(storeName(msg.site))}</strong>${svg("chevron-down")}
   <select id="changeShop" aria-label="Switch store">${options.map(k=>`<option value="${k}" ${msg.site===k?"selected":""}>${e(storeName(k))}</option>`).join("")}</select></div>`;
  $("#shop").innerHTML=`<div class="shopBar">
    ${choose}
    <div class="shopNav">${button("shop","back","chevron-left","","clear","Go back")}${button("shop","next","chevron-right","","clear","Go forward")}${button("shop","reload","refresh-cw","","clear","Reload page")}${button("shop","home","store","","clear","Store home")}</div>
    <div class="shopOrigin">${svg("lock-keyhole")}<span id="shopHost" class="ell"></span><button class="icon clear" ${act("shop","mute")} id="shopAudio"></button></div>
    ${button("shop","external","external-link","Open in browser","shopExternal","Open the last public store page in your browser")}
    ${button("shop","close","x","","clear","Close store and return to Relay (Ctrl+W)")}
   </div>
   <div class="shopWarning" hidden role="status">${svg("circle-alert")}<span class="grow"></span>${button("shop","dismiss","x","","clear","Dismiss")}</div>
   <div id="shopSurface"><div class="shopLoading">${brand(msg.site)}<h2>${e(storeName(msg.site))}</h2><div class="line"></div></div>
    <div class="shopError" hidden>${svg("cloud-off")}<h2>Store unavailable</h2><p></p><div>${button("shop","retry","refresh-cw","Try again")}${button("shop","external","external-link","Open in browser","primary")}</div></div>
   </div>`;
  $("#changeShop").onchange=ev=>{const site=ev.target.value;ev.target.value=msg.site;send("store",site)};
  shopObserver?.disconnect();
  shopObserver=new ResizeObserver(sizeShop);
  shopObserver.observe($("#shopSurface"));
  $('#shop [data-id="close"]').focus({preventScroll:true});
 }
 const action=k=>$('#shop [data-id="'+k+'"]');
 $("#shopHost").textContent=msg.host;
 $("#shopHost").title=msg.host;
 action("back").disabled=!msg.back;
 action("next").disabled=!msg.forward;
 action("home").disabled=action("reload").disabled=!!msg.failed;
 $("#shop").classList.toggle("waiting",!!msg.loading);
 const audio=$("#shopAudio");
 audio.title=msg.muted?"Unmute store":"Mute store";
 audio.setAttribute("aria-label",audio.title);
 audio.innerHTML=`<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" stroke-linecap="round"><path d="M3 9v6h4l5 4V5L7 9Z"/>${msg.muted?'<path d="m16 10 5 5m0-5-5 5"/>':'<path d="M16 9q3 3 0 6m3-9q6 6 0 12"/>'}</svg>`;
 const warning=$(".shopWarning");
 warning.hidden=!msg.warning||!!msg.failed;
 $(".shopWarning span").textContent=msg.warning||"";
 $(".shopLoading").hidden=!!msg.failed;
 $(".shopError").hidden=!msg.failed;
 $(".shopError p").textContent=msg.failed?msg.warning:"";
 sizeShop();
}
function shopClosed(msg){
 if(msg.key!==shopState?.key)return;
 shopObserver?.disconnect();shopObserver=null;
 shopState=null;shopPosition="";
 $("#shop").hidden=true;$("#shop").replaceChildren();
 $("main").inert=false;document.body.classList.remove("shopping");
 shopNav();
 const restore=shopReturn,command=afterShop;
 shopReturn=afterShop=null;
 if(command)perform(...command);
 else if(restore.game)inspect(restore.game,restore.tab);
 else if(restore.focus?.isConnected)restore.focus.focus({preventScroll:true});
}
window.addEventListener("resize",sizeShop);
