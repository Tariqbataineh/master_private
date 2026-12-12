'use strict';
// Refresh management lists every 30 seconds; focus and successful writes still refresh immediately.
// No browser business signatures,
// browser visit processing, persisted form snapshots, or a local fallback.
window.WusoolLive=(()=>{
 const watches=new Map();let timer=null,frame=0,stopped=false;
 async function run(entry){if(entry.running){entry.again=true;return;}entry.running=true;try{do{entry.again=false;await entry.fn();}while(entry.again&&!stopped);}catch(error){window.WusoolUI?.error(error);}finally{entry.running=false;}}
 function refresh(){if(stopped||document.hidden)return;for(const entry of watches.values())run(entry);}
 function start(){if(timer!==null)clearInterval(timer);stopped=false;timer=setInterval(refresh,30000);}
 function scheduleRefresh(){
  if(frame||stopped||document.hidden||!watches.size)return;
  frame=requestAnimationFrame(()=>{frame=0;refresh();});
 }
 addEventListener('focus',scheduleRefresh);document.addEventListener('visibilitychange',scheduleRefresh);
 addEventListener('pagehide',()=>{stopped=true;if(timer!==null)clearInterval(timer);timer=null;if(frame)cancelAnimationFrame(frame);frame=0;});
 addEventListener('pageshow',event=>{if(event.persisted){start();scheduleRefresh();}});start();
 return Object.freeze({watch:(name,fn)=>{const entry={fn,running:false,again:false};watches.set(name,entry);return()=>watches.delete(name);},refresh,saved:refresh});
})();
