'use strict';
// Only presentation helpers required by the original sidebar controllers.
(() => {
 const ready=fn=>document.readyState==='loading'?document.addEventListener('DOMContentLoaded',()=>Promise.resolve().then(fn).catch(error),{once:true}):Promise.resolve().then(fn).catch(error);
 function error(){const node=document.getElementById('wusool-frontend-status');if(node)node.textContent=document.documentElement.lang==='ar'?'تعذر إكمال التفاعل.':'The interaction could not be completed.';}
 const escape=value=>String(value??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 window.WusoolUI=Object.freeze({enqueue:fn=>ready(fn),ready,escape,guard:async()=>true,listen:(node,event,fn)=>node?.addEventListener(event,e=>{try{Promise.resolve(fn(e)).catch(error);}catch{error();}}),html:(node,value)=>{if(node)node.innerHTML=value;},insertHTML:(node,where,value)=>node?.insertAdjacentHTML(where,value),error,message:error});
})();
