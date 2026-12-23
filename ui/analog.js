"use strict";
let heInfo=null,heMode="foot",heInitial=0,heTick=0,heActive=false,heMoved=false,heKeys=false,hePartial=false;
const heOpen=()=>!!(modal.open&&$("#hePanel"));
function heStop(){
 if(!heActive)return;
 heActive=false;clearInterval(heTick);
 send("heStop");
}
function heResume(){
 if(!heOpen()||document.hidden)return;
 heStop();heActive=true;heInfo=null;
 $("#heLaunch").disabled=true;
 $("#heState").textContent="Checking keyboard…";
 $("#heStatus").textContent="Looking for the K10 HE and its Windows joystick.";
 send("heStart");heTick=setInterval(()=>{if(heOpen()&&!document.hidden)send("hePing");else heStop()},1000);
}
function hePause(){
 if(!heOpen())return;
 heStop();$("#heLaunch").disabled=true;
 $("#heState").textContent="Preview paused";
 $("#heStatus").textContent="Return to Relay to check your keyboard.";
}
function analog(){
 if(shopState||modal.open)return;
 heInfo=null;heInitial=0;heMoved=hePartial=heKeys=false;heMode="foot";
 openBox(`<div class="content" id="hePanel">
 <div class="label heLabel">${svg("gamepad-2")} Keychron K10 HE <span>·</span> USB</div>
 <h2>GTA VI analog test</h2>
 <div class="heSteps"><div><b>1</b> Gamepad profile <kbd>Fn + P + C</kbd></div><div><b>2</b> Press WASD slowly</div><div><b>3</b> Choose a test</div></div>
 <div class="hePreview">
 <section><div class="heTop"><h3>Key travel</h3><small id="heState">Connecting…</small></div>
 <div class="heKeys">${[..."WASD"].map(k=>`<div class="heKey" id="he${k}"><i></i><strong>${k}</strong><small>—</small></div>`).join("")}</div></section>
 <section><div class="heTop"><h3>Joystick output</h3><small>Windows</small></div>
 <div class="heScope"><div class="heStick"><i></i></div><div class="heAxes"><span>X <strong id="heX">—</strong></span><span>Y <strong id="heY">—</strong></span></div></div></section>
 </div>
 <p id="heStatus" role="status"></p>
 <div class="heChoices">
 <button class="chosen" ${act("heMode","foot")} aria-pressed="true">${svg("joystick")}<div><strong>On foot</strong><small>WASD → left stick</small></div>${svg("circle-check")}</button>
 <button ${act("heMode","drive")} aria-pressed="false">${svg("settings-2")}<div><strong>Driving</strong><small>A/D steer · W gas · S brake</small></div>${svg("circle-check")}</button>
 </div>
 <label class="heFlip"><input id="heFlip" type="checkbox"> Reverse W/S if W moves the dot down</label>
 <p class="heNote" id="heNote"></p>
 <div class="heActions">${button("heRetry","","refresh-cw","Recheck")}<div class="grow"><small id="heRestore">Return to Profile 2 with Fn + P + X</small></div>
 <button class="btn primary" id="heLaunch" ${act("heLaunch")} disabled>Open test launcher ${svg("arrow-up-right")}</button></div>
 <small class="heFooter">VODKA 0.9.1 · Session only. Start the game in the launcher. Exit both before changing tests.</small>
 </div>`);
 $("#heFlip").onchange=heMessage;
 heResume();
}
function heMessage(){
 if(!heOpen()||!heInfo)return;
 const info=heInfo;
 $("#heState").textContent="Profile "+info.profile+(info.profile===3?" · Gamepad":"");
 $("#heRestore").textContent="After testing, press Fn + P + "+(heInitial===1?"Z":"X")+" for Profile "+(heInitial===1?1:2)+".";
 const msg=info.profile!==3?"Press Fn + P + C to switch to Profile 3. You can check key travel on your current profile.":
   hePartial?"Partial stick movement detected. Check that a light press moves the dot less than a full press.":
   heMoved?"The stick moved. Press W slowly to check for partial movement.":
   "Press W slowly. The dot should move up in proportion to your press.";
 $("#heStatus").textContent=msg;
 const note=!info.present?"This test uses the local VODKA 0.9.1 launcher. It wasn’t found on this PC.":info.running?"Close the running VODKA launcher and game first. A fresh launch is needed to apply this mapping.":
   heKeys||info.typing?"Digital WASD may override analog movement. Disable typing on mapped keys in Keychron Launcher if needed. Other bindings stay unchanged.":
   heMode==="foot"?"Try walking at different speeds while moving the mouse. Use your regular HE profile for digital WASD.":
   "Try gentle steering and braking in a parked vehicle. Switch back to your regular HE profile for digital WASD.";
 $("#heNote").textContent=note;
 $("#heLaunch").disabled=!info.present||!!info.running||info.profile!==3||!heActive;
}
function heFrame(msg){
 if(!heOpen()||!heActive)return;
 for(let i=0;i<4;i++){
  const tile=$("#he"+"WASD"[i]),v=msg.depth[i]/10;
  tile.querySelector("small").textContent=v.toFixed(1)+" mm";
  tile.querySelector("i").style.height=Math.min(100,v/3.5*100)+"%";
 }
 const x=msg.x||0,y=msg.y||0;
 $(".heStick i").style.transform=`translate(-50%,-50%) translate(${x*.53}px,${y*.53}px)`;
 $("#heX").textContent=x+"%";$("#heY").textContent=y+"%";
 if(heInfo?.profile===3){
  const mag=Math.max(Math.abs(x),Math.abs(y));
  if(mag>3&&!heMoved){heMoved=true;heMessage()}
  if(mag>6&&mag<94&&!hePartial){hePartial=true;heMessage()}
 }
}
function heResponse(msg){
 if(!heOpen()||!heActive)return;
 if(msg.type==="heError"){
  heStop();heInfo=null;$("#heState").textContent="Unavailable";
  $("#heStatus").textContent=msg.text;$("#heLaunch").disabled=true;
  $("#heNote").textContent="Use cable mode. Close Keychron Launcher and click Recheck.";
 }else if(msg.type==="heInfo"){
  if(!heInitial)heInitial=msg.profile;
  if(heInfo?.profile!==msg.profile)heKeys=heMoved=hePartial=false;
  heInfo=msg;heMessage();
 }else heFrame(msg);
}
function heChoose(mode){
 heMode=mode;
 for(const b of document.querySelectorAll(".heChoices button")){
  const active=b.dataset.id===mode;b.classList.toggle("chosen",active);b.setAttribute("aria-pressed",String(active));
 }
 heMessage();
}
function heLaunch(){
 if(!heOpen()||$("#heLaunch").disabled)return;
 $("#heLaunch").disabled=true;
 send("hePlay",heMode+($("#heFlip").checked?"-flip":""));
}
window.addEventListener("blur",hePause);
window.addEventListener("focus",()=>{if(heOpen())heResume()});
document.addEventListener("visibilitychange",()=>{if(heOpen())document.hidden?hePause():heResume()});
document.addEventListener("keydown",ev=>{
 if(heOpen()&&heInfo?.profile===3&&/^Key[WASD]$/.test(ev.code)&&!ev.repeat){heKeys=true;heMessage()}
});

