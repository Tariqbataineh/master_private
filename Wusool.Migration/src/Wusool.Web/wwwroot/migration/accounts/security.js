"use strict";
// Owner-only account security. No browser persistence, identity overrides or automatic retries.
(() => {
 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en;
 const el=(tag,cls,text)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(text)n.textContent=text;return n;};
 async function request(path,body){
  const headers={Accept:'application/json'};
  if(body!==undefined){const tokenResponse=await fetch('/api/auth/antiforgery',{credentials:'same-origin',cache:'no-store'});if(!tokenResponse.ok)throw Error(t('Sign in again.','سجل الدخول مجدداً.'));const token=await tokenResponse.json();headers['X-CSRF-TOKEN']=token.requestToken;headers['Content-Type']='application/json';}
  const response=await fetch('/api'+path,{method:body===undefined?'GET':'POST',credentials:'same-origin',cache:'no-store',headers,...(body===undefined?{}:{body:JSON.stringify(body)})});
  const result=response.status===204?null:await response.json();
  if(!response.ok)throw Error(result?.detail||result?.title||t('Security operation was not confirmed.','لم تتأكد العملية الأمنية.'));
  return result;
 }
 const fields=[];
 function field(form,label,type='text',required=true){const wrap=el('label','form-label d-block mt-3',label),input=el('input','form-control');input.type=type;input.required=required;input.autocomplete=type==='password'?'current-password':'off';if(type==='password')input.maxLength=1024;wrap.append(input);form.append(wrap);fields.push(input);return input;}
 function code(form){const input=field(form,t('Verification code','رمز التحقق'));input.inputMode='numeric';input.autocomplete='one-time-code';input.pattern='[0-9]{6}';input.maxLength=6;return input;}
 function button(form,text){const b=el('button','btn btn-primary mt-3',text);b.type='submit';form.append(b);return b;}
 function wire(form,action){let busy=false;form.addEventListener('submit',async e=>{e.preventDefault();if(busy||!form.reportValidity())return;busy=true;const submit=form.querySelector('[type=submit]');submit.disabled=true;try{await action();}catch(error){feedback.textContent=error.message;}finally{busy=false;submit.disabled=false;}});}
 let feedback;
 async function start(){
  const host=document.querySelector('main .container-fluid,main .container,main')||document.body;
  const panel=el('section','content-card card p-4 my-4');panel.id='accountSecurityControls';panel.append(el('h2','h4',t('Account security & Admin approval','أمان الحساب وموافقات المسؤول')));
  feedback=el('p','alert alert-info mt-3');feedback.setAttribute('role','status');panel.append(feedback);host.append(panel);
  let context;try{context=await request('/auth/security-context');}catch(e){feedback.textContent=e.message;return;}
  feedback.textContent=t(`Email verified: ${context.emailConfirmed?'yes':'no'}. Authenticator: ${context.mfaEnabled?'enabled':'not enrolled'}.`,`البريد موثق: ${context.emailConfirmed?'نعم':'لا'}. المصادقة: ${context.mfaEnabled?'مفعلة':'غير مفعلة'}.`);
  if(!context.emailConfirmed){panel.append(el('p','text-secondary',t('Use the verified email confirmation flow before enabling privileged operations. No account or role is created here.','وثّق البريد أولاً. لا يتم إنشاء حساب أو منح دور هنا.')));return;}
  if(!context.mfaEnabled&&context.mfaMethod!=='email'){
   const enrollment=el('form','border rounded p-3 mt-3');enrollment.append(el('h3','h5',t('Enroll an authenticator','ربط تطبيق مصادقة')));
   const password=field(enrollment,t('Current password','كلمة المرور الحالية'),'password');button(enrollment,t('Prepare authenticator setup','تجهيز ربط التطبيق'));
   const secret=el('pre','border rounded p-3 mt-3');secret.hidden=true;panel.append(enrollment,secret);
   const confirm=el('form','border rounded p-3 mt-3');confirm.hidden=true;
   const confirmPassword=field(confirm,t('Current password','كلمة المرور الحالية'),'password'),otp=code(confirm);button(confirm,t('Confirm enrollment & sign out','تأكيد الربط وتسجيل الخروج'));panel.append(confirm);
   wire(enrollment,async()=>{const result=await request('/auth/mfa/setup',{currentPassword:password.value});password.value='';window.WusoolHttp?.invalidate();secret.hidden=false;secret.textContent=t('Enter this secret in your authenticator app. Keep it private:\n','أدخل المفتاح في تطبيق المصادقة واحتفظ به سراً:\n')+result.sharedKey;confirm.hidden=false;feedback.textContent=t('Enter a generated six-digit code to confirm. Existing sessions will be invalidated.','أدخل رمزاً من ٦ أرقام للتأكيد؛ ستُبطل الجلسات السابقة.');});
   wire(confirm,async()=>{await request('/auth/mfa/confirm',{currentPassword:confirmPassword.value,authenticatorCode:otp.value});confirmPassword.value='';otp.value='';secret.textContent='';secret.hidden=true;window.WusoolHttp?.invalidate();feedback.textContent=t('Authenticator enabled. Sign in again using your password and code.','تم تفعيل المصادقة. سجل الدخول بكلمة المرور والرمز.');confirm.hidden=true;enrollment.hidden=true;});
   return;
  }
  if(!context.admin)return;
  panel.append(el('p','text-secondary',t('Privileged changes need an explicit SQL permission and fresh password + authenticator verification. Verification expires after five minutes and is bound to this session.','التغييرات الحساسة تتطلب صلاحية SQL صريحة وتحققاً حديثاً بكلمة المرور والرمز، صالحاً لخمس دقائق لهذه الجلسة.')));
  const proof=el('form','border rounded p-3 mt-3');proof.append(el('h3','h5',t('Verify privileged session','توثيق الجلسة الحساسة')));
  const password=field(proof,t('Current password','كلمة المرور الحالية'),'password'),otp=code(proof);button(proof,t('Verify for five minutes','تحقق لمدة خمس دقائق'));panel.append(proof);
  let emailChallenge=null;if(context.mfaMethod==='email'){otp.closest('label').classList.remove('d-block');otp.closest('label').hidden=true;otp.required=false;otp.closest('label').firstChild.textContent=t('Email verification code','رمز التحقق من البريد');const resend=el('button','btn btn-link mt-2',t('Request new email code','طلب رمز بريد جديد'));resend.type='button';resend.onclick=()=>{emailChallenge=null;otp.value='';otp.required=false;otp.closest('label').hidden=true;proof.requestSubmit();};proof.append(resend);}wire(proof,async()=>{const result=await request('/auth/admin-step-up',{currentPassword:password.value,...(context.mfaMethod==='email'?(emailChallenge?{emailCode:otp.value,emailChallengeId:emailChallenge}:{}):{authenticatorCode:otp.value})});if(result?.state==='email-code-required'){emailChallenge=result.challengeId;otp.closest('label').hidden=false;otp.required=true;otp.focus();feedback.textContent=t('Email server accepted your code. Enter it within five minutes.','قبل خادم البريد رسالة الرمز. أدخله خلال خمس دقائق.');return;}password.value='';otp.value='';emailChallenge=null;otp.required=false;feedback.textContent=t('Recent verification confirmed. Retry your intended action.','تم التحقق. أعد الإجراء المطلوب.');});
  panel.append(el('p','text-secondary mt-3',t('Your enforced permission codes: ','صلاحياتك المطبقة: ')+(context.permissionCodes.join(', ')||t('none; operator provisioning is required','لا يوجد؛ يلزم إعداد معتمد من مالك النظام'))));
  if(context.permissionCodes.includes('security.permissions.manage')){
   const load=el('button','btn btn-outline-primary mt-3',t('Load role permission editor','عرض محرر صلاحيات الدور'));load.type='button';panel.append(load);
   const area=el('div','mt-3');panel.append(area);
   load.addEventListener('click',async()=>{load.disabled=true;try{const data=await request('/admin/security/permissions');area.replaceChildren();
    for(const role of data.roles){const form=el('form','border rounded p-3 mt-3');form.append(el('h3','h5',role.name));
     const choose=el('select','form-select');for(const name of data.catalog){const option=el('option',null,name);option.value=name;choose.append(option);}form.append(choose);
     const granted=field(form,t('Grant this permission (uncheck to revoke)','منح الصلاحية (أزل العلامة للسحب)'),'checkbox',false),reason=field(form,t('Reason','السبب'));reason.minLength=3;reason.maxLength=2000;
     const update=()=>{granted.checked=data.grants.some(g=>g.roleId===role.id&&g.code===choose.value);};choose.addEventListener('change',update);update();button(form,t('Save explicit permission decision','حفظ قرار الصلاحية'));
     wire(form,async()=>{const prior=data.grants.find(g=>g.roleId===role.id&&g.code===choose.value);await request('/admin/security/permissions',{roleId:role.id,code:choose.value,granted:granted.checked,version:prior?.version||null,reason:reason.value});feedback.textContent=t('Permission decision committed. Reload the editor before another change.','حُفظ القرار. أعد تحميل المحرر قبل تعديل آخر.');form.querySelectorAll('input,select,button').forEach(n=>n.disabled=true);});area.append(form);}
   }catch(e){feedback.textContent=e.message;}finally{load.disabled=false;}});
  }
  if(context.permissionCodes.includes('security.admins.manage')){
   const form=el('form','border rounded p-3 mt-3');form.append(el('h3','h5',t('Request an independently reviewed Admin transition','طلب تغيير دور مسؤول بمراجعة مستقلة')));
   const target=field(form,t('Existing target account ID','معرّف الحساب المستهدف الموجود'));
   const operation=el('select','form-select mt-3');for(const [value,label] of [['grant-admin',t('Grant Admin to an eligible User','منح مسؤول لمستخدم مؤهل')],['revoke-admin',t('Revoke Admin, retaining User access','سحب مسؤول مع إبقاء دور المستخدم')]]){const o=el('option',null,label);o.value=value;operation.append(o);}form.append(operation);
   const reason=field(form,t('Reason','السبب'));reason.minLength=3;reason.maxLength=2000;button(form,t('Submit pending request','إرسال طلب معلّق'));panel.append(form);let command=crypto.randomUUID();
   wire(form,async()=>{const result=await request('/admin/security/privileged-requests',{commandId:command,targetUserId:target.value,operation:operation.value,reason:reason.value});command=crypto.randomUUID();feedback.textContent=t('Request saved; a different authorized Admin must review within 15 minutes. No role changed. ','حُفظ الطلب؛ يلزم مسؤول آخر مخوّل خلال ١٥ دقيقة. لم يتغير الدور. ')+result.id;});
   const load=el('button','btn btn-outline-primary mt-3',t('Load pending security requests','عرض طلبات الأمان'));load.type='button';const list=el('div','mt-3');panel.append(load,list);
   load.addEventListener('click',async()=>{load.disabled=true;try{const data=await request('/admin/security/privileged-requests');list.replaceChildren();for(const row of data.items){const entry=el('form','border rounded p-3 mb-3');entry.append(el('p',null,`${row.id} · ${row.state} · ${row.targetUserId}`));entry.append(el('p','text-secondary',row.reason));if(row.state.endsWith('-pending')){
    const why=field(entry,t('Independent review reason','سبب المراجعة المستقلة'));why.minLength=3;let approve=true;const yes=button(entry,t('Approve transition','الموافقة')),no=el('button','btn btn-outline-danger ms-2 mt-3',t('Reject','رفض'));no.type='submit';entry.append(no);yes.addEventListener('click',()=>{approve=true;});no.addEventListener('click',()=>{approve=false;});wire(entry,async()=>{if(approve&&!confirm(t('Approve this exact Admin role change?','هل توافق على تغيير دور المسؤول المحدد؟')))return;await request(`/admin/security/privileged-requests/${row.id}/review`,{version:row.version,approve,reason:why.value});feedback.textContent=t('Review committed. Reload the request list.','حُفظت المراجعة. أعد تحميل الطلبات.');entry.querySelectorAll('input,button').forEach(n=>n.disabled=true);});}list.append(entry);}
   }catch(e){feedback.textContent=e.message;}finally{load.disabled=false;}});
  }
 }
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',()=>void start(),{once:true});else void start();
 addEventListener('pagehide',()=>{for(const f of fields)f.value='';document.querySelector('#accountSecurityControls pre')?.replaceChildren();});
})();
