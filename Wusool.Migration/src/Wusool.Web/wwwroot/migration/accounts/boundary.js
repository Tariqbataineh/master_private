'use strict';
// Registration is a server-only, page-scoped operation. Global api-config stays local.
(() => {
 const allowed=new Set(['wusool-language','wusool-font-size','wusool-high-contrast','wusool-motion-enabled','wusool-reduce-motion','wusool-focus-mode','wusool-magnify','wusoolCursorLight']);
 const unavailable=()=>{throw new Error('Browser-local authentication and business persistence are unavailable on server registration.');};
 window.WusoolServices=Object.freeze({mode:'local',rawRead:async key=>{if(!allowed.has(key))return unavailable();return window.localStorage.getItem(key);},rawWrite:async(key,value)=>{if(!allowed.has(key))return unavailable();window.localStorage.setItem(key,value);},hasLocalSession:()=>false});
 window.WusoolRegistrationConfirmation=()=>{
  const form=document.getElementById('registerForm');if(form){form.hidden=true;form.addEventListener('submit',event=>event.preventDefault());form.querySelectorAll('input,button,select,textarea').forEach(n=>n.disabled=true);}document.title='Email confirmation | WUSOOL';let value=null;const raw=location.hash.slice('#confirm='.length);
  history.replaceState(null,'',location.pathname+location.search);
  const area=document.getElementById('registerAlert');const ar=()=>document.documentElement.lang==='ar';const heading=area.parentElement.querySelector('h2');if(heading)heading.textContent=ar()?'تأكيد البريد':'Confirm your email';const description=area.parentElement.querySelector('.form-description');if(description)description.textContent=ar()?'أكّد ملكية بريدك قبل تسجيل الدخول.':'Confirm ownership of your email before signing in.';
  const show=(en,arabic)=>{area.className='alert alert-info';area.setAttribute('role','status');area.textContent=ar()?arabic:en;};
  try{if(raw.length>16000)throw new Error();value=JSON.parse(decodeURIComponent(raw));if(!value||typeof value.userId!=='string'||value.userId.length>450||typeof value.token!=='string'||value.token.length>4096||Object.keys(value).some(k=>!['userId','token'].includes(k)))throw new Error();}
  catch{show('The confirmation link is invalid. Request a fresh link using your existing email and password.','رابط التأكيد غير صالح. اطلب رابطًا جديدًا باستخدام بريدك وكلمة مرورك الحاليين.');const retry=document.createElement('a');retry.href='/visitor/html/login.html';retry.className='btn btn-primary mt-2';retry.textContent=ar()?'إعادة إرسال التأكيد':'Resend confirmation';area.append(document.createElement('br'),retry);return;}
  show('Confirm ownership of this email to continue account setup.','أكد ملكية البريد لمتابعة تجهيز الحساب.');
  const button=document.createElement('button');button.type='button';button.className='btn btn-primary mt-2';button.textContent=ar()?'تأكيد البريد':'Confirm email';area.append(document.createElement('br'),button);
  button.addEventListener('click',async()=>{
   button.disabled=true;area.setAttribute('aria-busy','true');
   try{
    window.WusoolHttp.invalidate();await window.WusoolHttp.request('/auth/confirm-email',{method:'POST',body:value});value=null;
    show('Email confirmed. Invited organizations without a password receive a password-setup email next; complete it before Organization sign-in. No automatic session was created.','تم تأكيد البريد. حساب المؤسسة المدعو دون كلمة مرور يتلقى رسالة إعداد كلمة المرور؛ أكملها قبل دخول المؤسسة. لم تُنشأ جلسة تلقائية.');
    const link=document.createElement('a');link.href='/visitor/html/login.html?returnTo=%2Fuser%2Fhtml%2Fuser-dashboard.html';link.className='btn btn-primary mt-2';link.textContent=ar()?'تسجيل الدخول':'Sign in';area.append(document.createElement('br'),link);const orgLink=document.createElement('a');orgLink.href='/org/html/organization-login.html';orgLink.className='btn btn-outline-primary mt-2 ms-2';orgLink.textContent=ar()?'دخول المؤسسة وحالة الطلب':'Organization sign-in and request status';area.append(orgLink);
   }catch(error){show(error.status===400?'This link was not accepted: it may be invalid, expired or already used. Reopen the newest email or request a fresh confirmation.':'Confirmation could not be verified by the server. Retry when the service is available; no activation is implied.',error.status===400?'لم يُقبل الرابط؛ قد يكون غير صالح أو منتهيًا أو مستخدمًا. افتح أحدث رسالة أو اطلب رابطًا جديدًا.':'تعذر التحقق من التأكيد على الخادم. أعد المحاولة عند توفر الخدمة؛ لا يُفترض تفعيل الحساب.');area.append(document.createElement('br'),button);button.disabled=false;const retry=document.createElement('a');retry.href='/visitor/html/login.html';retry.className='btn btn-link';retry.textContent=ar()?'طلب رابط جديد':'Request a fresh link';area.append(retry);}
   finally{area.removeAttribute('aria-busy');}
  });
 };
})();
