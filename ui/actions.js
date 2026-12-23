"use strict";
function organizeAction(cmd,id){
 switch(cmd){
  case "theme":case "density":
   data[cmd]=id;accent();
   if($(".appearance"))$(".appearance").outerHTML=appearance();
   send("appearance",data.theme,data.density);break;
  case "welcome":welcome();break;
  case "filters":extended=!extended;paint();break;
  case "batch":batchDialog();break;
  case "batchCommit":if(batchIds.size)send("queueBatch","",JSON.stringify([...batchIds]));break;
  case "pickGame":pickGame();break;
  case "clearFilters":
   resetLibrary();query="";scope="all";mediaFilter=systemFilter="all";header();changePage();break;
  case "stage":
   $("#stage").value=id;
   document.querySelectorAll('#organizer [data-act=stage]').forEach(el=>el.classList.toggle("selectedStage",el.dataset.id===id));break;
  case "tag":{
   const input=$("#collections"),tags=input.value.split(",").map(x=>x.trim()).filter(Boolean);
   input.value=(tags.includes(id)?tags.filter(t=>t!==id):tags.concat(id)).join(", ");break;
  }
  case "commitPlan":{
   const g=byId.get(id),tags=$("#collections").value.split(",").map(t=>t.trim()).filter(Boolean);
   send("planTitle",g.titleKey,JSON.stringify({tags,status:$("#stage").value,hidden:$("#hideTitle").checked,preferred:$("#preferred")?.value||""}));break;
  }
  case "saveView":
   openBox(`<div class="content stack"><h2>Save this view</h2><p>Keep these filters, your search and sort order together. Results update as your library changes.</p><input class="edit" id="viewName" maxlength="40" value="${e(viewName)}" placeholder="Weekend co-op" aria-label="View name">${button("commitView","","check","Save view","primary")}</div>`,true);
   $("#viewName").select();break;
  case "commitView":{
   const name=$("#viewName").value.trim();
   if(!name){$("#viewName").focus();return}
   if(data.views.some(v=>v.name.toLowerCase()===name.toLowerCase())&&$("#viewName").dataset.confirm!==name){
    $("#viewName").dataset.confirm=name;toast("View already exists. Save again to replace it.");return;
   }
   send("saveView","",JSON.stringify({...filters,name,search:query,sort}));break;
  }
  case "view":{
   const v=data.views.find(x=>x.name===id);if(!v)return;
   filters=freshFilters();for(const k of Object.keys(filters))filters[k]=v[k]??filters[k];
   scope="all";viewName=id;sort=v.sort;query=v.search;extended=true;header();changePage();break;
  }
  case "deleteView":
   openBox(`<div class="content stack"><h2>Remove saved view?</h2><p>Remove “${e(id)}” from the toolbar? Your games and collections will stay in place.</p><div class="tags">${button("confirmView",id,"trash-2","Remove","danger")}${button("close","","x","Cancel")}</div></div>`,true);break;
  case "confirmView":send("deleteView",id);break;
  default:return false;
 }
 return true;
}
function personalized(msg){
 Object.assign(data,{theme:msg.theme,density:msg.density,plans:msg.plans,views:msg.views});
 if(msg.action==="appearance"){accent();return}
 if(msg.action==="planTitle"){
  applyPlans();indexRoms();paint();tab="Overview";if(modal.open&&detail)details();toast("Library updated.");return;
 }
 if(msg.action==="saveView")viewName=msg.views.at(-1).name;
 if(msg.action==="deleteView")viewName="";
 modal.close();paint();
}
