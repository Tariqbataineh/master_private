'use strict';
(()=>{
 const page=(window.WusoolPagePath || location.pathname).split('/').pop(),query=new URLSearchParams(location.search);
 const kind=['place-details.html','user-place-details.html','ai-accessibility-report.html'].includes(page)?'branch':page==='organization-services.html'?'organization':page==='service-preview.html'&&query.has('serviceId')?'service':null;
 const id=kind==='service'?query.get('serviceId'):query.get('id');if(!kind||!id)return;
 let loading=false;
 async function load(){const parent=document.querySelector('#main-content')||(!document.getElementById('app')&&document.querySelector('main'));if(!parent||parent.querySelector('[data-sql-public-images]')||loading)return;loading=true;
  const host=document.createElement('section');host.dataset.sqlPublicImages='true';host.className='d-flex flex-wrap gap-3 my-3';parent.append(host);
  try{const response=await fetch('/api/catalog-images/public/'+kind+'/'+encodeURIComponent(id)+'/list',{credentials:'same-origin',cache:'no-store',headers:{Accept:'application/json'}});if(!response.ok)throw Error();const result=await response.json();if(!Array.isArray(result.items))throw Error();for(const m of result.items){const image=document.createElement('img');image.src=m.url;image.alt=m.name||'';image.loading='lazy';image.style.maxWidth='240px';image.style.maxHeight='180px';host.append(image);}}
  catch{host.textContent=document.documentElement.lang==='ar'?'تعذر تحميل الصور العامة من الخادم.':'Published images could not be loaded from the server.';host.setAttribute('role','status');}
  finally{loading=false;}
 }
 const start=()=>{void load();const observer=new MutationObserver(()=>void load());observer.observe(document.body,{childList:true,subtree:true});window.addEventListener('pagehide',()=>observer.disconnect(),{once:true});};
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',start,{once:true});else start();
})();
