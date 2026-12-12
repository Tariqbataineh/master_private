"use strict";
// Page-scoped presentation preferences only. This is NOT a business-data or
// authentication fallback. Original immutable UI libraries see volatile values;
// No business Web Storage or IndexedDB is accessed. Only the shared UI language
// values travel across navigation using presentation-only cookies. Language/theme
// alone may cross navigation in secure session-only UI cookies, never identity.
(()=>{
 const allowed=new Set(['wusool-language','wusool-font-size','wusool-high-contrast','wusool-motion-enabled','wusool-reduce-motion','wusool-focus-mode','wusool-magnify','wusoolCursorLight','wusool-theme','wusool-color-mode','language']);
 const cookies=()=>Object.fromEntries(document.cookie.split(';').map(x=>x.trim().split('=')));
 function preferences(){
  const values=new Map(),seed=cookies();
  const language=seed['__Host-Wusool.UI.Language'],mode=seed['__Host-Wusool.UI.ColorMode'];
  if(['en','ar'].includes(language)){values.set('wusool-language',language);values.set('language',language);}
  if(['light','dark','system'].includes(mode)){values.set('wusool-color-mode',mode);values.set('wusool-theme',mode);}
  const guard=key=>{if(!allowed.has(String(key)))throw new Error('Browser business persistence is unavailable.');};
  const remember=(key,value)=>{const name=['wusool-language','language'].includes(key)?'__Host-Wusool.UI.Language':['wusool-color-mode','wusool-theme'].includes(key)?'__Host-Wusool.UI.ColorMode':null;if(!name)return;const valid=name.endsWith('Language')?['en','ar']:['light','dark','system'];if(valid.includes(value))document.cookie=name+'='+value+'; Path=/; Secure; SameSite=Strict';};
  if(['en','ar'].includes(language))remember('wusool-language',language);
  return Object.freeze({getItem:key=>{guard(key);return values.get(String(key))??null;},setItem:(key,value)=>{guard(key);values.set(String(key),String(value));remember(String(key),String(value));},removeItem:key=>{guard(key);values.delete(String(key));},clear:()=>values.clear(),key:index=>[...values.keys()][index]??null,get length(){return values.size;}});
 }

 Object.defineProperty(window,'localStorage',{value:preferences(),configurable:false});Object.defineProperty(window,'sessionStorage',{value:preferences(),configurable:false});
 Object.defineProperty(window,'indexedDB',{get(){throw new Error('Browser business persistence is unavailable.');},configurable:false});
})();
