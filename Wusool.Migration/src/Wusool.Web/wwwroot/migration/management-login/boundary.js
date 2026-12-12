'use strict';
// Registration is a server-only, page-scoped operation. Global api-config stays local.
(() => {
 const allowed=new Set(['wusool-language','wusool-font-size','wusool-high-contrast','wusool-motion-enabled','wusool-reduce-motion','wusool-focus-mode','wusool-magnify','wusoolCursorLight']);
 const unavailable=()=>{throw new Error('Browser-local authentication and business persistence are unavailable on server registration.');};
 window.WusoolServices=Object.freeze({mode:'local',rawRead:async key=>{if(!allowed.has(key))return unavailable();return localStorage.getItem(key);},rawWrite:async(key,value)=>{if(!allowed.has(key))return unavailable();localStorage.setItem(key,value);},hasLocalSession:()=>false});
 window.WusoolRegistrationConfirmation=()=>{
  let value=null;const raw=location.hash.slice('#confirm='.length);
  history.replaceState(null,'',location.pathname+location.search);
  const area=document.getElementById('registerAlert');const ar=()=>document.documentElement.lang==='ar';
  const show=(en,arabic)=>{area.className='alert alert-info';area.setAttribute('role','status');area.textContent=ar()?arabic:en;};
  try{if(raw.length>16000)throw new Error();value=JSON.parse(decodeURIComponent(raw));if(!value||typeof value.userId!=='string'||value.userId.length>450||typeof value.token!=='string'||value.token.length>4096||Object.keys(value).some(k=>!['userId','token'].includes(k)))throw new Error();}
  catch{show('The confirmation link is invalid.','رابط التأكيد غير صالح.');return;}
  show('Confirm ownership of this email to activate your User account.','أكد ملكية البريد لتفعيل حساب المستخدم.');
  const button=document.createElement('button');button.type='button';button.className='btn btn-primary mt-2';button.textContent=ar()?'تأكيد البريد':'Confirm email';area.append(document.createElement('br'),button);
  button.addEventListener('click',async()=>{
   button.disabled=true;area.setAttribute('aria-busy','true');
   try{
    window.WusoolHttp.invalidate();await window.WusoolHttp.request('/auth/confirm-email',{method:'POST',body:value});value=null;
    show('Email confirmed. Sign in using the login page; no automatic session was created.','تم تأكيد البريد. سجّل الدخول من صفحة الدخول؛ لم تُنشأ جلسة تلقائية.');
    const link=document.createElement('a');link.href='/visitor/html/login.html';link.className='btn btn-primary mt-2';link.textContent=ar()?'تسجيل الدخول':'Sign in';area.append(document.createElement('br'),link);
   }catch{show('Confirmation was not completed. The link may be invalid or expired, or the service may be unavailable.','لم يكتمل التأكيد. قد يكون الرابط غير صالح أو منتهيًا، أو الخدمة غير متاحة.');}
   finally{area.removeAttribute('aria-busy');}
  },{once:true});
 };
})();
