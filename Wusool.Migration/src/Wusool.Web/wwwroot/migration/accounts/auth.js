"use strict";
(() => {
 const mode=document.querySelector('meta[name="wusool-account-mode"]')?.content;
 const role=document.querySelector('meta[name="wusool-management-role"]')?.content;
 const destination=document.querySelector('meta[name="wusool-management-destination"]')?.content;
 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en;
 let proof=null;
 if(mode==='reset'){
  try{if(!location.hash.startsWith('#reset=')||location.hash.length>16000)throw Error();proof=JSON.parse(decodeURIComponent(location.hash.slice(7)));if(!proof||typeof proof.userId!=='string'||typeof proof.token!=='string'||proof.token.length>4096||Object.keys(proof).some(k=>!['userId','token','organizationSetup','accountSetup'].includes(k)))throw Error();}catch{proof=null;}
  history.replaceState(null,'',location.pathname+location.search);
 }
 WusoolUI.ready(()=>{
  const http=WusoolHttp;let busy=false;
  const region=document.getElementById('loginAlert')||document.getElementById('loginError')||document.getElementById('forgotAlert')||document.getElementById('resetAlert')||document.getElementById('errorMessage');
  function show(message){let n=region;if(!n){n=document.getElementById('accountServerFeedback');if(!n){n=document.createElement('div');n.id='accountServerFeedback';document.querySelector('form')?.prepend(n);}}if(n){n.className='alert alert-info';n.setAttribute('role','status');n.textContent=message;}}
  if(mode==='forgot'||mode==='reset'){
   document.querySelectorAll('a[href$="organization-login.html"]').forEach(a=>a.href='/org/html/organization-login.html');
   const portals=document.createElement('nav');portals.className='d-flex flex-wrap gap-2 mt-3';portals.setAttribute('aria-label',t('Sign-in portals','بوابات تسجيل الدخول'));
   for(const [href,en,a] of [['/visitor/html/login.html','User sign-in','دخول المستخدم'],['/org/html/organization-login.html','Organization sign-in','دخول المؤسسة'],['/admin/html/admin-login.html','Admin sign-in','دخول المسؤول']]){const link=document.createElement('a');link.href=href;link.className='btn btn-link';link.textContent=t(en,a);portals.append(link);}
   document.querySelector('form')?.after(portals);
  }
  const identity=value=>value&&typeof value.id==='string'&&value.id&&value.role===role&&value.authenticationStatus==='authenticated'&&typeof value.email==='string'&&Object.keys(value).every(k=>['id','email','role','authenticationStatus'].includes(k)||k==='next'&&role==='Organization'&&value.next==='/org/html/subscription-plans.html');
  // Optional sign-in scene (login page only): told about the real outcome, never decides it.
  const scene=(name,value)=>{try{return window.WusoolLoginScene?.[name]?.(value);}catch{return undefined;}};
  async function submit(form,action){if(busy||!form.reportValidity())return;busy=true;form.setAttribute('aria-busy','true');const b=form.querySelector('[type=submit]');if(b)b.disabled=true;try{await action();}catch(e){scene(['EMAIL_CODE_REQUIRED','MFA_REQUIRED'].includes(e.code)?'codeSent':'rejected',e.code);if(e.code==='EMAIL_VERIFICATION_REQUIRED'){show(t('Your email is not confirmed. Keep your existing email and password entered, select Resend email confirmation, then open the fresh link.','لم يُؤكّد بريدك. أبقِ بريدك وكلمة مرورك الحاليين، واضغط إعادة إرسال التأكيد ثم افتح الرابط الجديد.'));return;}if(e.code==='EMAIL_CODE_REQUIRED'){form.dataset.mfaMethod='email';const resend=form.querySelector('#resendEmailLoginCode');if(resend)resend.hidden=false;form.dataset.emailChallenge=e.fields?.challengeId||'';const resent=!!e.fields?.resent,to=e.fields?.sentTo||t('your email','بريدك');const input=form.querySelector('input[name=authenticatorCode]');if(input){if(!resent)input.value='';input.closest('label').hidden=false;input.required=true;input.focus();}show(resent?t(`We sent the same code again to ${to}. It is valid for 5 more minutes.`,`أعدنا إرسال نفس الرمز إلى ${to}. صالح لخمس دقائق إضافية.`):t(`We sent a 6-digit code to ${to}. It expires in 5 minutes.`,`أرسلنا رمزاً من 6 أرقام إلى ${to}. ينتهي خلال 5 دقائق.`));form.dispatchEvent(new CustomEvent('wusool:otp-sent',{detail:{resent,sentTo:to,resendAfter:e.fields?.resendAfter||30}}));return;}if(e.code==='MFA_REQUIRED'){form.dataset.mfaMethod='authenticator';const code=form.querySelector('input[name=authenticatorCode]');if(code){code.closest('label').hidden=false;code.closest('label').firstChild.textContent=t('Authenticator code','رمز تطبيق المصادقة');code.required=true;code.focus();}}show((/^EMAIL_(CODE|RESEND)/.test(e.code||'')?'':t('The server operation was not confirmed. No local fallback was attempted. ','لم تتأكد العملية على الخادم. لم تتم محاولة بديل محلي. '))+(e.code==='MFA_REQUIRED'?t('Enter the authenticator code and submit again.','أدخل رمز تطبيق المصادقة ثم أعد المحاولة.'):e.code==='EMAIL_CODE_INVALID'?t('That code is not correct or has expired. Check the latest email from Wusool and try again.','الرمز غير صحيح أو انتهت صلاحيته. تحقّق من آخر رسالة من وصول وحاول مرة أخرى.'):e.code==='EMAIL_CODE_THROTTLED'?t('Please wait a few seconds before resending the code.','انتظر بضع ثوانٍ قبل إعادة إرسال الرمز.'):e.code==='EMAIL_RESEND_LIMIT'?t('This code was sent several times. Sign in again to get a new code.','تم إرسال هذا الرمز عدة مرات. سجّل الدخول من جديد لتحصل على رمز جديد.'):e.status===401?t('Invalid credentials.','بيانات الدخول غير صحيحة.'):e.status===503?t('Storage or email delivery is unavailable.','التخزين أو إرسال البريد غير متاح.'):t('Check the input, link validity and service availability.','تحقق من المدخلات وصلاحية الرابط وتوفر الخدمة.')));}finally{busy=false;form.removeAttribute('aria-busy');if(b)b.disabled=false;}}
  document.querySelectorAll('button[id*="toggle"],button[id*="Toggle"],.password-toggle-button').forEach(button=>button.addEventListener('click',()=>{const input=button.closest('.input-group,.password-input-wrapper,.password-field')?.querySelector('input')||button.parentElement.querySelector('input');if(input&&['password','text'].includes(input.type)){input.type=input.type==='password'?'text':'password';button.setAttribute('aria-pressed',String(input.type==='text'));button.setAttribute('aria-label',input.type==='text'?t('Hide password','إخفاء كلمة المرور'):t('Show password','إظهار كلمة المرور'));const icon=button.querySelector('.bi');if(icon){icon.classList.toggle('bi-eye',input.type==='password');icon.classList.toggle('bi-eye-slash',input.type==='text');}}}));
  if(mode==='login'){
   const form=document.getElementById('loginForm')||document.getElementById('organizationLoginForm')||document.querySelector('form');
   const email=form.querySelector('input[type=email]'),password=form.querySelector('input[type=password]');
   if(role==='Organization'){const note=document.createElement('p');note.className='small text-secondary wu-invitation-note';note.textContent=t('Invited by Admin? Confirm your email, then set your private password from the setup email. There is no shared/default password.','تمت دعوتك من الأدمن؟ أكّد بريدك ثم أنشئ كلمة مرور خاصة من رسالة الإعداد. لا توجد كلمة مرور افتراضية أو مشتركة.');form.prepend(note);}
   password.removeAttribute('pattern');password.removeAttribute('minlength');password.maxLength=1024;password.autocomplete='current-password';
   const otpLabel=document.createElement('label');otpLabel.className='form-label mt-3';otpLabel.hidden=true;otpLabel.textContent=t('Email verification code','رمز التحقق من البريد');
   const otp=document.createElement('input');otp.className='form-control';otp.name='authenticatorCode';otp.inputMode='numeric';otp.autocomplete='one-time-code';otp.pattern='[0-9]{6}';otp.maxLength=6;otpLabel.append(otp);form.querySelector('[type=submit]').before(otpLabel);
   for(const field of [email,password])field.addEventListener('input',()=>{delete form.dataset.emailChallenge;otp.value='';otp.required=false;otpLabel.hidden=true;});const resendCode=document.createElement('button');resendCode.id='resendEmailLoginCode';resendCode.hidden=true;resendCode.type='button';resendCode.className='btn btn-link';resendCode.textContent=t('Resend code','إعادة إرسال الرمز');resendCode.onclick=()=>{if(resendCode.disabled)return;form.dataset.resend='1';otp.required=false;form.requestSubmit();};otpLabel.after(resendCode);const remember=form.querySelector('input[type=checkbox]');if(remember){remember.checked=false;remember.disabled=true;remember.title=t('Persistent sign-in is not supported.','الدخول الدائم غير مدعوم.');}
   document.querySelectorAll('input[name=accountType]').forEach(n=>n.addEventListener('change',()=>{if(n.value==='organization')location.assign('/org/html/organization-login.html');}));
   form.addEventListener('submit',event=>{event.preventDefault();void submit(form,async()=>{
    if(!password.value||password.value.length>1024)return;
    const result=await http.request('/auth/login',{method:'POST',body:{email:email.value.trim(),password:password.value,role,...(()=>{const again=form.dataset.resend;delete form.dataset.resend;return again&&form.dataset.emailChallenge?{resendCode:true,emailChallengeId:form.dataset.emailChallenge}:otp.value?(form.dataset.mfaMethod==='authenticator'?{authenticatorCode:otp.value}:{emailCode:otp.value,emailChallengeId:form.dataset.emailChallenge}):{};})()}});
    http.invalidate();const me=await http.request('/auth/me');if(role==='Organization'&&result?.next==='/org/html/registration-pending.html'&&result.role==='User'&&result.authenticationStatus==='authenticated'&&me?.role==='User'&&me.authenticationStatus==='authenticated'&&result.id===me.id){password.value='';location.assign('/org/html/registration-pending.html');return;}if(!identity(result)||!identity(me)||result.id!==me.id)throw Error('Unverified identity');password.value='';if(role==='Admin'){const security=await http.request('/auth/security-context');if(!security.mfaEnabled||!security.emailConfirmed){location.assign('/admin/html/admin-security-center.html');return;}}await scene('accepted');location.assign(role==='Organization'&&result.next==='/org/html/subscription-plans.html'?result.next:destination);
   });});
   const actions=document.createElement('div');actions.className='d-flex gap-2 mt-2';
   const resend=document.createElement('button');resend.type='button';resend.className='btn btn-link';resend.textContent=t('Resend email confirmation','إعادة إرسال تأكيد البريد');resend.onclick=async()=>{if(!email.reportValidity())return;resend.disabled=true;try{const result=await http.request('/auth/resend-confirmation',{method:'POST',body:{email:email.value.trim(),...(password.value?{currentPassword:password.value}:{})}});if(result?.delivery==='accepted-by-smtp'){show(t('The email server accepted a fresh confirmation. Open the newest message on this computer and select Confirm email. Inbox receipt is not yet verified.','قبل خادم البريد رسالة تأكيد جديدة. افتح أحدث رسالة على هذا الكمبيوتر واضغط تأكيد البريد. لم يُتحقق من وصولها للصندوق بعد.'));return;}show(t('Confirmation requested for any eligible pending account. Delivery is not confirmed here.','طُلب التأكيد للحساب المعلّق المؤهل؛ لا يُؤكد التسليم هنا.'));}catch{show(t('Confirmation delivery is unavailable.','إرسال التأكيد غير متاح.'));}finally{resend.disabled=false;}};
   const signout=document.createElement('button');signout.type='button';signout.className='btn btn-link';signout.textContent=t('Sign out server session','الخروج من جلسة الخادم');signout.onclick=async()=>{signout.disabled=true;try{http.invalidate();await http.request('/auth/logout',{method:'POST'});http.invalidate();try{await http.request('/auth/me');throw Error();}catch(e){if(e.status!==401)throw e;}show(t('Server sign-out confirmed.','تم تأكيد الخروج من الخادم.'));}catch{show(t('Sign-out was not confirmed.','لم يتأكد الخروج.'));}finally{signout.disabled=false;}};actions.append(resend,signout);
   if(form.closest('.wu-shared-login')){
    const help=document.createElement('details');help.className='wu-login-help';
    const summary=document.createElement('summary');summary.textContent=t('Account help','مساعدة الحساب');
    help.append(summary);
    const invitation=form.querySelector('.wu-invitation-note');
    if(invitation)help.append(invitation);
    help.append(actions);form.append(help);
   }else form.append(actions);
   const forgot=document.getElementById('forgotPasswordButton')||document.getElementById('forgotPassword');
   if(forgot)forgot.addEventListener('click',event=>{if(document.getElementById('forgotPasswordModal')){event.preventDefault();bootstrap.Modal.getOrCreateInstance(document.getElementById('forgotPasswordModal')).show();}else{event.preventDefault();location.assign('/account/forgot-password');}});
   const send=document.getElementById('sendResetButton');if(send)send.addEventListener('click',async()=>{const input=document.getElementById('resetEmail'),feedback=document.getElementById('resetMessage');if(!input.reportValidity())return;send.disabled=true;try{const result=await http.request('/auth/forgot-password',{method:'POST',body:{email:input.value.trim()}});if(result?.state!=='request-processed')throw Error();feedback.textContent=t('Request processed. Eligible verified accounts receive instructions; delivery is not confirmed here.','تمت معالجة الطلب. تتلقى الحسابات الموثقة المؤهلة التعليمات؛ لا يُؤكَّد التسليم هنا.');}catch{feedback.textContent=t('Recovery is unavailable; delivery was not confirmed.','الاستعادة غير متاحة؛ لم يتأكد الإرسال.');}finally{feedback.className='alert alert-info';send.disabled=false;}});
  }
  if(mode==='forgot'){
   const form=document.getElementById('forgotPasswordForm');form.addEventListener('submit',event=>{event.preventDefault();void submit(form,async()=>{const result=await http.request('/auth/forgot-password',{method:'POST',body:{email:form.querySelector('input[type=email]').value.trim()}});if(result?.state!=='request-processed')throw Error();show(t('Request processed. If eligible, instructions are sent to the verified email. This does not confirm delivery.','تمت معالجة الطلب. ترسل التعليمات إلى البريد الموثق إن كان الحساب مؤهلاً؛ هذا لا يؤكد التسليم.'));});});
  }
  if(mode==='reset'){
   const address=document.getElementById('organizationEmail');if(address)address.textContent=t('Verified email recovery link','رابط استعادة من البريد الموثق');
   const form=document.getElementById('resetPasswordForm');let setupTerms=null;if(proof?.organizationSetup===true||proof?.accountSetup===true){const label=document.createElement('label');label.className='form-check my-3';setupTerms=document.createElement('input');setupTerms.type='checkbox';setupTerms.required=true;setupTerms.className='form-check-input';label.append(setupTerms,document.createTextNode(t(' I accept the account terms and privacy policy.',' أوافق على شروط الحساب وسياسة الخصوصية.')));form.querySelector('[type=submit]').before(label);show(proof.accountSetup===true?t('Your email is verified. Choose your own private password to activate your Wusool account.','تم التحقق من بريدك. اختر كلمة مرور خاصة بك لتفعيل حسابك في وصول.'):t('Your email is verified. Choose your own private password to activate the organization account.','تم التحقق من بريدك. اختر كلمة مرور خاصة بك لتفعيل حساب المؤسسة.'));}if(!proof){show(t('A valid email recovery link is required.','رابط استعادة صالح من البريد مطلوب.'));form.querySelectorAll('input,button').forEach(n=>n.disabled=true);return;}
   form.addEventListener('submit',event=>{event.preventDefault();void submit(form,async()=>{await http.request('/auth/reset-password',{method:'POST',body:{userId:proof.userId,token:proof.token,newPassword:document.getElementById('newPassword').value,confirmPassword:document.getElementById('confirmPassword').value,terms:setupTerms?.checked===true}});proof=null;form.reset();http.invalidate();show(t('Password changed. Previous sessions are invalid. Sign in again.','تم تغيير كلمة المرور وإبطال الجلسات السابقة. سجل الدخول مجددًا.'));form.querySelectorAll('input,button').forEach(n=>n.disabled=true);});});
  }
 });
})();

/* ---- Six-box email code entry + resend countdown (sign-in pages that use this script). ----
   The real input (name=authenticatorCode) stays in the form and always holds the joined digits, so the
   sign-in request is unchanged. Paste, arrows, backspace and phone one-time-code autofill are supported. */
(()=>{'use strict';
 const ar=()=>document.documentElement.lang==='ar';
 const css=`.wotp{display:flex;gap:10px;justify-content:center;direction:ltr;margin:10px 0 4px}
 .wotp input{width:clamp(40px,12vw,52px);height:clamp(50px,14vw,60px);padding:0;text-align:center;font:700 1.55rem/1 ui-monospace,SFMono-Regular,Menlo,Consolas,monospace;
  color:var(--wotp-text,var(--c-e9fffb));background:var(--wotp-bg,var(--c-ffffff-a60));border:1.5px solid var(--wotp-line,var(--c-94e6dc-a300));border-radius:14px;
  caret-color:var(--c-2dd4bf);outline:none;transition:border-color .15s,box-shadow .15s,transform .15s,background-color .15s}
 .wotp input:focus{border-color:var(--c-2dd4bf);box-shadow:0 0 0 4px var(--c-2dd4bf-a180),0 8px 24px var(--c-14b8a6-a180);transform:translateY(-1px);background:var(--c-2dd4bf-a80)}
 .wotp input.filled{border-color:var(--c-2dd4bf-a650)}
 .wotp.wotp-error input{border-color:var(--c-f87171);animation:wotp-shake .32s}
 @keyframes wotp-shake{25%{transform:translateX(-4px)}75%{transform:translateX(4px)}}
 .wotp-gap{width:10px}
 input.wotp-hidden{position:absolute!important;inset-inline-start:-10000px!important;width:1px!important;height:1px!important;min-width:0!important;padding:0!important;border:0!important;margin:0!important;opacity:0!important;box-shadow:none!important;clip-path:inset(50%)!important;pointer-events:none!important}
 .wotp-title{display:block;text-align:center;font-weight:700;margin-top:6px}
 #resendEmailLoginCode{display:block;margin:6px auto 0;font-weight:700;text-decoration:none}
 #resendEmailLoginCode:disabled{opacity:.55;text-decoration:none;cursor:default}
 :root:not([data-theme=dark]) body:not(.dark-mode) .wotp{--wotp-text:var(--c-0e2a3a);--wotp-bg:#fff;--wotp-line:var(--c-b9d7d2)}
 @media (prefers-color-scheme:dark){:root:not([data-theme=light]) .wotp{--wotp-text:var(--c-e9fffb);--wotp-bg:var(--c-ffffff-a60);--wotp-line:var(--c-94e6dc-a300)}}
 @media (prefers-reduced-motion:reduce){.wotp input{transition:none;animation:none}}`;
 function build(real){
  if(real.dataset.wotp)return;real.dataset.wotp='1';
  if(!document.getElementById('wotp-style')){const st=document.createElement('style');st.id='wotp-style';st.textContent=css;document.head.append(st);}
  const label=real.closest('label');const wrap=document.createElement('div');wrap.className='wotp';wrap.setAttribute('role','group');
  wrap.setAttribute('aria-label',ar()?'رمز التحقق من 6 أرقام':'6-digit verification code');
  const boxes=[];
  for(let i=0;i<6;i++){
   if(i===3){const g=document.createElement('span');g.className='wotp-gap';g.setAttribute('aria-hidden','true');wrap.append(g);}
   const b=document.createElement('input');b.type='text';b.inputMode='numeric';b.maxLength=1;b.autocomplete=i===0?'one-time-code':'off';
   b.setAttribute('aria-label',(ar()?'الرقم ':'Digit ')+(i+1));boxes.push(b);wrap.append(b);
  }
  real.classList.add('wotp-hidden');real.tabIndex=-1;real.setAttribute('aria-hidden','true');real.after(wrap);
  const form=real.form;
  const sync=(submit)=>{const v=boxes.map(b=>b.value).join('');real.value=v;real.dispatchEvent(new Event('input',{bubbles:false}));
   boxes.forEach(b=>b.classList.toggle('filled',!!b.value));wrap.classList.remove('wotp-error');
   if(submit&&v.length===6&&/^\d{6}$/.test(v))form?.requestSubmit();};
  const fill=(digits,from)=>{let i=from;for(const d of digits){if(i>5)break;boxes[i++].value=d;}boxes[Math.min(i,5)].focus();sync(true);};
  boxes.forEach((b,i)=>{
   b.addEventListener('input',()=>{const d=b.value.replace(/\D/g,'');if(d.length>1){fill(d,i);return;}b.value=d;if(d&&i<5)boxes[i+1].focus();sync(true);});
   b.addEventListener('keydown',e=>{
    if(e.key==='Backspace'&&!b.value&&i>0){boxes[i-1].value='';boxes[i-1].focus();sync(false);e.preventDefault();}
    else if(e.key==='ArrowLeft'&&i>0){boxes[i-1].focus();e.preventDefault();}
    else if(e.key==='ArrowRight'&&i<5){boxes[i+1].focus();e.preventDefault();}
    else if(e.key==='Enter'){e.preventDefault();form?.requestSubmit();}
   });
   b.addEventListener('paste',e=>{const d=(e.clipboardData?.getData('text')||'').replace(/\D/g,'');if(d){e.preventDefault();fill(d.slice(0,6),d.length>=6?0:i);}});
   b.addEventListener('focus',()=>b.select());
  });
  // The real input is focused by the page when a code is requested: hand focus to the first empty box instead.
  real.addEventListener('focus',()=>(boxes.find(b=>!b.value)||boxes[5]).focus());
  // Keep boxes in step when the page clears the real input (new code) and mark an incomplete submit.
  const clearIfEmpty=()=>{if(!real.value&&boxes.some(b=>b.value)){boxes.forEach(b=>b.value='');sync(false);}};
  form?.addEventListener('submit',()=>{clearIfEmpty();const v=boxes.map(b=>b.value).join('');if(!label?.hidden&&real.required&&v.length<6){wrap.classList.add('wotp-error');(boxes.find(b=>!b.value)||boxes[0]).focus();}},true);
  form?.addEventListener('wusool:otp-sent',e=>{if(!e.detail?.resent){boxes.forEach(b=>b.value='');sync(false);}setTimeout(()=>(boxes.find(b=>!b.value)||boxes[0]).focus(),30);});
  return {boxes,wrap};
 }
 function countdown(form,seconds){
  const btn=form.querySelector('#resendEmailLoginCode');if(!btn)return;
  const base=()=>ar()?'إعادة إرسال الرمز':'Resend code';clearInterval(btn._wotpTimer);let left=seconds;
  const tick=()=>{if(left<=0){clearInterval(btn._wotpTimer);btn.disabled=false;btn.textContent=base();return;}
   btn.disabled=true;btn.textContent=`${base()} (0:${String(left).padStart(2,'0')})`;left--;};
  tick();btn._wotpTimer=setInterval(tick,1000);
 }
 function scan(){
  document.querySelectorAll('input[name=authenticatorCode]').forEach(real=>{
   const form=real.form;if(!form||form.dataset.wotpBound)return;form.dataset.wotpBound='1';
   // Only email codes get boxes; an authenticator-app prompt keeps the plain field.
   form.addEventListener('wusool:otp-sent',e=>{build(real);countdown(form,Number(e.detail?.resendAfter)||30);});
  });
 }
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',scan);else scan();
 new MutationObserver(scan).observe(document.documentElement,{childList:true,subtree:true});
})();
