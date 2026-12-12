'use strict';
// Hosting-only boundary: display preferences are ephemeral; business data stays server-owned.
(() => {
 const keys=new Set(['wusool-language','wusool-font-size','wusool-high-contrast','wusool-motion-enabled','wusool-reduce-motion','wusool-focus-mode','wusool-magnify','wusoolCursorLight']);
 const unavailable=()=>{throw Object.assign(new Error(document.documentElement.lang==='ar'?'هذه العملية غير متصلة بالخادم بعد. لم تُحفظ أي بيانات.':'This operation is not connected yet. No business data was loaded or saved.'),{code:'FRONTEND_ONLY'});};
 const transient=new Map();
 const methods={mode:'local',getCurrentAccount:async()=>{const n=document.querySelector('meta[name="wusool-host-identity"]');if(!n)return unavailable();return Object.freeze(JSON.parse(n.content));},logout:async()=>window.WusoolFrontendLogout(),rawRemove:async key=>{if(key!=='wusool-search')return unavailable();transient.delete(key);},rawRead:async key=>{if(key==='wusool-search'){const q=new URLSearchParams(location.search);return transient.get(key)||(q.has('search')?JSON.stringify({query:q.get('search'),city:q.get('city')||'',accessibilityNeed:q.get('accessibilityNeed')||''}):null);}if(!keys.has(key))return unavailable();return transient.has(key)?transient.get(key):null;},rawWrite:async(key,value)=>{if(key==='wusool-search'){transient.set(key,value);return;}if(!keys.has(key))return unavailable();transient.set(key,value);},hasLocalSession:()=>false};
 const blocked=new Proxy(unavailable,{get:(_,key)=>key==='then'?undefined:blocked,apply:()=>Promise.reject(Object.assign(new Error('This operation is not connected yet. No business data was loaded or saved.'),{code:'FRONTEND_ONLY'}))});
 window.WusoolFrontendOnly=Object.freeze({unavailable});
 window.WusoolServices=new Proxy(Object.freeze(methods),{get:(target,key)=>key in target?target[key]:key==='then'?undefined:blocked});
 window.WusoolDataService=window.WusoolServices;
})();
