"use strict";
(async()=>{
 const ar=()=>document.documentElement.lang==='ar',text=(en,arabic)=>ar()?arabic:en;
 const status=message=>{let n=document.getElementById('organizationServerStatus');if(!n){n=document.createElement('p');n.id='organizationServerStatus';n.className='alert alert-info m-3';n.setAttribute('role','status');document.querySelector('main')?.prepend(n);}n.textContent=message;};
 const get=id=>document.getElementById(id),value=id=>get(id)?.value||'',put=(id,v)=>{if(get(id))get(id).value=v??'';};let snapshot;
 const tag=()=>({'If-Match':'"'+snapshot.version.replaceAll('-','')+'"'});
 function render(r){if(!r||!r.organization||typeof r.version!=='string'||typeof r.canEdit!=='boolean')throw Error('Invalid server settings response.');snapshot=r;const o=r.organization,m=r.representative||{};
 for(const [id,v] of Object.entries({organizationName:o.name,organizationType:o.type,registrationNumber:m.registrationNumber,organizationEmail:o.email,organizationPhone:o.phone,organizationAddress:o.address,organizationWebsite:o.website,organizationDescription:o.description,managerFullName:m.name,managerPosition:m.position,managerEmail:m.email,managerPhone:m.phone}))put(id,v);
 for(const id of ['organizationName','organizationType','registrationNumber']){get(id)?.setAttribute('disabled','');get(id)?.setAttribute('title',text('Legal identity changes require a separate approved workflow.','تعديل الهوية القانونية يتطلب مسار اعتماد منفصل.'));}
 if(get('managerSummaryName'))get('managerSummaryName').textContent=m.name||'—';
 for(const id of ['organizationForm','managerForm'])for(const n of get(id)?.querySelectorAll('input,select,textarea,button')||[])if(!r.canEdit)n.disabled=true;
 }
 async function save(form,body){if(!snapshot.canEdit)throw Error(text('Verified primary representative required.','يلزم الممثل الرئيسي الموثق.'));const button=form.querySelector('[type=submit]');if(button)button.disabled=true;try{const r=await WusoolHttp.request('/organizations/me/settings',{method:'PATCH',headers:tag(),body});render(r);status(text('Contact details saved to the server.','حُفظت بيانات الاتصال في الخادم.'));}finally{if(button)button.disabled=!snapshot.canEdit;}}
 for(const id of ['organizationForm','managerForm'])get(id)?.addEventListener('submit',async e=>{e.preventDefault();if(!e.currentTarget.reportValidity())return;try{await save(e.currentTarget,id==='organizationForm'?{contact:{email:value('organizationEmail'),phone:value('organizationPhone'),address:value('organizationAddress'),website:value('organizationWebsite'),description:value('organizationDescription')},representative:null}:{contact:null,representative:{name:value('managerFullName'),position:value('managerPosition'),email:value('managerEmail'),phone:value('managerPhone')}});}catch(error){status(error.message);}});
 const notifications=get('notificationsForm');let preferenceSnapshot=null,preferenceSaving=false;
 const choices={branchReviewNotifications:'branchReviews',bookingNotifications:'bookings',reportNotifications:'reports',paymentNotifications:'payments',emailNotifications:'email'};
 function emailState(r){return r.emailDeliveryAvailable===true?text('Email is configured; this screen does not verify delivery.','البريد مُعدّ؛ لا تؤكد هذه الشاشة تسليم الرسائل.'):text('Email delivery is not configured.','إرسال البريد غير مُعدّ.');}
 function renderPreferences(r){
  if(r.scope!=='current-membership-feed'||!r.version||typeof r.emailDeliveryAvailable!=='boolean')throw Error('Invalid preference response.');preferenceSnapshot=r;
  for(const [id,key]of Object.entries(choices)){const n=get(id);if(!n)continue;n.disabled=false;n.checked=key==='email'?r[key]===true:r[key]!==false;n.indeterminate=r[key]===null;n.title=text('Personal feed choice. Use existing setting preserves the server default.','خيار لخلاصتك الشخصية. استخدام الإعداد الحالي يحافظ على القيمة الافتراضية.');if(key==='email')n.title+=' '+emailState(r);
   let reset=get(id+'-default');if(!reset){reset=document.createElement('button');reset.id=id+'-default';reset.type='button';reset.className='btn btn-link btn-sm';reset.textContent=text('Use existing setting','استخدام الإعداد الحالي');reset.setAttribute('aria-label',text('Use existing setting for ','استخدام الإعداد الحالي لـ ')+(n.labels?.[0]?.textContent.trim()||key));n.parentElement.append(reset);reset.onclick=()=>{if(preferenceSaving)return;n.indeterminate=true;n.checked=key!=='email';};}reset.disabled=false;
  }
  let state=get('organizationEmailConfiguration');if(!state){state=document.createElement('p');state.id='organizationEmailConfiguration';state.setAttribute('role','status');notifications?.append(state);}state.textContent=emailState(r);
  const button=notifications?.querySelector('[type=submit]');if(button)button.disabled=false;
 }
 notifications?.addEventListener('submit',async e=>{
  e.preventDefault();if(!preferenceSnapshot||preferenceSaving)return;preferenceSaving=true;
  const controls=[...notifications.querySelectorAll('input,button')];controls.forEach(n=>{n.disabled=true});
  try{const body=Object.fromEntries(Object.entries(choices).map(([id,key])=>{const n=get(id);return[key,n.indeterminate?null:n.checked];}));const result=await WusoolHttp.request('/organizations/me/notification-preferences',{method:'PUT',headers:{'If-Match':'"'+preferenceSnapshot.version.replaceAll('-','')+'"'},body});renderPreferences(result);status(text('Personal feed preferences saved. ','حُفظت تفضيلات الخلاصة الشخصية. ')+emailState(result));}
  catch(error){status(error.message);}finally{preferenceSaving=false;controls.forEach(n=>{n.disabled=false});}
 });
 WusoolHttp.request('/organizations/me/notification-preferences').then(renderPreferences).catch(error=>{for(const n of notifications?.querySelectorAll('input,button')||[])n.disabled=true;status(error.message);});
 get('passwordForm')?.addEventListener('submit',async e=>{e.preventDefault();if(!e.currentTarget.reportValidity())return;try{await WusoolHttp.request('/auth/change-password',{method:'POST',body:{currentPassword:value('currentPassword'),newPassword:value('newPassword'),confirmPassword:value('confirmPassword')}});e.target.reset();status(text('Password changed. Sign in again.','تغيرت كلمة المرور. سجّل الدخول مجددًا.'));location.assign('/org/html/organization-login.html');}catch(error){status(error.message);}});
 if(location.hash==='#manager-profile'){const tab=get('manager-tab');if(tab&&window.bootstrap?.Tab)bootstrap.Tab.getOrCreateInstance(tab).show();}
 // Preserve original show-password controls; no credential/session storage.
 for(const button of document.querySelectorAll('[data-password-target]'))button.addEventListener('click',()=>{const input=get(button.dataset.passwordTarget);if(input){input.type=input.type==='password'?'text':'password';button.setAttribute('aria-pressed',String(input.type==='text'));}});
 try{render(await WusoolHttp.request('/organizations/me/settings'));}catch(error){status(error.message);for(const n of document.querySelectorAll('main form input,main form textarea,main form select,main form button'))n.disabled=true;}
})();
