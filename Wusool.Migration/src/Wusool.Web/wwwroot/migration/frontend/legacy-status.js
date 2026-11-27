"use strict";
(() => {
 function ready(){
  let node=document.getElementById('wusoolServiceStatus');
  if(!node){node=document.createElement('aside');node.className='alert alert-info m-3';node.id='wusoolServiceStatus';document.body.prepend(node);}
  node.setAttribute('role','status');
  node.dataset.wusoolEn='Business data and local account sessions are unavailable on this frontend-only page. Existing server login pilots remain controlled by server configuration.';
  node.dataset.wusoolAr='بيانات الأعمال وجلسات الحساب المحلية غير متاحة في هذه الواجهة. تفعيل تجربة الدخول الخادمية تحدده إعدادات الخادم فقط.';
  const update=()=>{const text=document.documentElement.lang==='ar'?node.dataset.wusoolAr:node.dataset.wusoolEn;if(node.textContent!==text)node.textContent=text;};
  // The original asynchronous runtime can refresh its old local-demo banner.
  // Coordinate on this owned status node rather than using a fixed delay.
  new MutationObserver(update).observe(node,{childList:true,characterData:true,subtree:true});
  document.addEventListener('wusool:preferences',update);
  new MutationObserver(update).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});
  update();
 }
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',ready,{once:true});else ready();
})();
