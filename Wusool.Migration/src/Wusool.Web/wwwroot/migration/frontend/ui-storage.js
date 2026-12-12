'use strict';
// Original presentation libraries receive volatile UI state only. Never touch
// native Web Storage; identity, business records and uploads remain server-owned.
(()=>{
 const allowed=new Set(['wusool-language','language','wusool-font-size','wusool-high-contrast','wusool-motion-enabled','wusool-reduce-motion','wusool-focus-mode','wusool-magnify','wusoolCursorLight','wusool-theme','wusool-color-mode']);
 const sdk=key=>/^(?:__sak$|maps\/|google|gm[_:-]|_?gmaps)/i.test(String(key));
 const make=()=>{const values=new Map();const cookies=Object.fromEntries(document.cookie.split(';').map(x=>x.trim().split('=')));
  const language=cookies['__Host-Wusool.UI.Language'],theme=cookies['__Host-Wusool.UI.ColorMode'];if(['en','ar'].includes(language)){values.set('wusool-language',language);values.set('language',language);}if(['light','dark','system'].includes(theme)){values.set('wusool-theme',theme);values.set('wusool-color-mode',theme);}
  const check=key=>{if(!allowed.has(String(key))&&!sdk(key))throw Error('Browser business persistence is forbidden.');};
  return Object.freeze({getItem(key){return values.get(String(key))??null;},setItem(key,value){check(key);key=String(key);value=String(value);values.set(key,value);const cookie=['wusool-language','language'].includes(key)&&['en','ar'].includes(value)?'__Host-Wusool.UI.Language':['wusool-theme','wusool-color-mode'].includes(key)&&['light','dark','system'].includes(value)?'__Host-Wusool.UI.ColorMode':null;if(cookie)document.cookie=cookie+'='+value+'; Path=/; Secure; SameSite=Strict';},removeItem(key){check(key);values.delete(String(key));},clear(){values.clear();},key:index=>[...values.keys()][index]??null,get length(){return values.size;}});
 };
 Object.defineProperty(window,'localStorage',{value:make(),configurable:true});Object.defineProperty(window,'sessionStorage',{value:make(),configurable:true});
 Object.defineProperty(window,'indexedDB',{get(){throw Error('Browser business persistence is forbidden.');},configurable:true});
})();
