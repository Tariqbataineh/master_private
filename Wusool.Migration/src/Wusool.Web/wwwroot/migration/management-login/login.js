'use strict';
WusoolUI.enqueue(async()=>WusoolUI.ready(()=>{
 // /migration/accounts/auth.js owns sign-in on pages that load it (email codes, MFA, redirects). Running this
 // second submit handler too would re-request a code on every submit and cancel the code the user typed.
 if(document.querySelector('script[src*="/migration/accounts/auth.js"]'))return;
 const role=document.querySelector('meta[name="wusool-management-role"]').content;
 const destination=document.querySelector('meta[name="wusool-management-destination"]').content;
 const form=document.getElementById('organizationLoginForm')||document.querySelector('form');
 const email=form.querySelector('input[type=email]');const password=form.querySelector('input[type=password]');
 const region=document.getElementById('loginAlert')||document.getElementById('loginError');
 const ar=()=>document.documentElement.lang==='ar';let active=false;
 function show(en,arabic){region.textContent=ar()?arabic:en;region.classList.remove('d-none');region.setAttribute('role','alert');}
 document.querySelectorAll('[id*=togglePassword],[id*=TogglePassword]').forEach(button=>WusoolUI.listen(button,'click',()=>{password.type=password.type==='password'?'text':'password';button.setAttribute('aria-label',password.type==='password'?'Show password':'Hide password');}));
 const remember=form.querySelector('input[type=checkbox]');if(remember){remember.checked=false;remember.disabled=true;remember.setAttribute('title','Persistent sign-in is unavailable.');}
 const valid=value=>value&&typeof value.id==='string'&&value.id&&value.role===role&&typeof value.email==='string'&&value.authenticationStatus==='authenticated'&&Object.keys(value).every(k=>['id','role','email','authenticationStatus'].includes(k)||k==='next'&&role==='Organization'&&value.next==='/org/html/subscription-plans.html');
 WusoolUI.listen(form,'submit',async event=>{
  event.preventDefault();if(active||!form.reportValidity())return;
  if(!window.WusoolPasswordPolicy.accepts(password.value,'login')){show('Use the existing password rule: 6+ characters, uppercase, number and @ or _.','استخدم قاعدة كلمة المرور الحالية: ٦ أحرف فأكثر، وحرف كبير ورقم و@ أو _.');password.focus();return;}
  active=true;const button=form.querySelector('[type=submit]');button.disabled=true;form.setAttribute('aria-busy','true');
  try{
   const response=await window.WusoolHttp.request('/auth/login',{method:'POST',body:{email:email.value.trim(),password:password.value,role}});
   window.WusoolHttp.invalidate();const me=await window.WusoolHttp.request('/auth/me');
   if(!valid(response)||!valid(me)||response.id!==me.id)throw new Error('Invalid server identity confirmation.');
   password.value='';location.assign(role==='Organization'&&response.next==='/org/html/subscription-plans.html'?response.next:destination);
  }catch(error){
   show(error.code==='INVALID_CREDENTIALS'?'The email or password is incorrect.':'Server sign-in was not confirmed. The service or authorized organization context may be unavailable. No local sign-in was attempted.',error.code==='INVALID_CREDENTIALS'?'البريد الإلكتروني أو كلمة المرور غير صحيحة.':'لم يتأكد الدخول إلى الخادم. قد تكون الخدمة أو عضوية المؤسسة غير متاحة. لم تتم محاولة دخول محلية.');
   // A lost completion response is ambiguous. Offer real sign-out instead of local fallback.
   const logout=document.createElement('button');logout.type='button';logout.className='btn btn-outline-secondary mt-2';logout.textContent=ar()?'إلغاء جلسة الخادم إن وجدت':'Sign out of any server session';
   logout.onclick=async()=>{try{window.WusoolHttp.invalidate();await window.WusoolHttp.request('/auth/logout',{method:'POST'});window.WusoolHttp.invalidate();try{await window.WusoolHttp.request('/auth/me');throw new Error();}catch(e){if(e.status!==401)throw e;}show('Server sign-out confirmed.','تم تأكيد الخروج من الخادم.');}catch(e){show('Sign-out was not confirmed.','لم يتأكد تسجيل الخروج.');}};region.append(document.createElement('br'),logout);
  }finally{active=false;button.disabled=false;form.removeAttribute('aria-busy');}
 });
 const forgot=document.getElementById('forgotPassword');if(forgot)WusoolUI.listen(forgot,'click',event=>{event.preventDefault();show('Verified account recovery is not configured. No message has been sent.','استعادة الحساب الموثقة غير مهيأة. لم تُرسل أي رسالة.');});
}));
