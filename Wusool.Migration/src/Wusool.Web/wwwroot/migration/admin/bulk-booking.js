const t=(ar,en)=>document.documentElement.lang==='ar'?ar:en;
const esc=value=>WusoolUI.escape(String(value??''));
const reasons={
 PUBLICATION_REQUIRED:['الفرع أو المؤسسة غير معتمد للنشر','Branch/organization publication approval required'],
 BOOKING_ENTITLEMENT_REQUIRED:['صلاحية حجز سارية للمؤسسة مطلوبة','Current organization booking entitlement required'],
 EXISTING_SUBSCRIPTION_REQUIRES_REVIEW:['يوجد اشتراك أو منحة سابقة؛ راجعه دون استبداله تلقائيًا','An existing subscription/grant needs review; it will not be replaced automatically'],
 NO_PUBLISHED_AVAILABLE_SERVICES:['لا توجد خدمات منشورة ومتاحة','No published available services'],
 SERVICE_DURATION_CAPACITY_BUFFER_REQUIRED:['مدة أو سعة أو فاصل خدمة ناقص/غير صالح','Missing/invalid service duration, capacity or buffer'],
 SERVICE_ORGANIZATION_MISMATCH:['ارتباط الخدمة بالمؤسسة يحتاج مراجعة','Service organization mismatch'],
 PENDING_HOURS_REVIEW:['يوجد طلب دوام ينتظر المراجعة','Pending hours proposal needs review'],
 EXISTING_SCHEDULE_REQUIRES_REVIEW:['جدول الدوام الموجود يحتاج مراجعة','Existing schedule requires review'],
 EXISTING_BOOKINGS_REQUIRE_HOURS_REVIEW:['حجوزات قائمة تحتاج مراجعة الدوام','Existing bookings require hours review'],
 SERVICE_SCHEDULE_REQUIRES_REVIEW:['دوام الخدمة يحتاج مراجعة','Service hours require review'],
 INVALID_EXISTING_BRANCH_POLICY:['إعداد حجز موجود غير صالح','Invalid existing booking policy']
};
export function mountBulkBooking(){
 const add=document.getElementById('addBranchButton');if(!add||document.getElementById('bulkBookingButton'))return;
 const toolbar=document.createElement('div');toolbar.className='branch-toolbar-actions';add.before(toolbar);toolbar.append(add);
 const open=document.createElement('button');open.type='button';open.id='bulkBookingButton';open.className='btn btn-outline-primary';open.textContent=t('تفعيل الحجز جماعيًا','Bulk booking activation');toolbar.prepend(open);
 open.onclick=()=>{
  const dialog=document.createElement('dialog');dialog.className='bulk-booking-dialog';dialog.setAttribute('aria-labelledby','bulkBookingTitle');
  dialog.innerHTML=`<header><h2 id="bulkBookingTitle">${t('تفعيل الحجز جماعيًا','Bulk booking activation')}</h2><button type="button" class="btn btn-outline-secondary" data-close aria-label="${t('إغلاق','Close')}">×</button></header>
   <p>${t('أي نقص يمنع الدفعة المحددة كلها دون حفظ جزئي. النشر والخدمات المخفية والاشتراكات السابقة لا تتغير.','Any blocker stops the entire selected batch without partial changes. Hidden branches/services and existing subscriptions remain unchanged.')}</p>
   <div class="bulk-booking-controls"><label>${t('النطاق','Scope')}<select class="form-select" data-scope><option value="all">${t('كل الفروع غير المحذوفة','All non-deleted branches')}</option><option value="published">${t('الفروع المنشورة للمستخدم فقط','Only publicly visible branches')}</option><option value="published-services">${t('المنشورة ولديها خدمات منشورة موجودة','Published branches with existing published services')}</option></select></label><button type="button" class="btn btn-outline-primary" data-preview>${t('معاينة النواقص','Preview requirements')}</button><button type="button" class="btn btn-outline-secondary" data-export disabled>${t('تنزيل الكشف','Download report')}</button></div>
   <label class="bulk-booking-confirm"><input type="checkbox" data-grant> ${t('أعتمد منحة حجز فقط عند عدم وجود أي اشتراك سابق: بدون دفع أو انتهاء، تبدأ عند التنفيذ، حد الفروع = العدد الحالي، حد مستخدمي المؤسسة = العدد النشط أو 1 كحد أدنى، AI = 0، دون صلاحيات إضافية. تُعرض الحدود قبل التنفيذ.','Approve a booking-only grant where no prior subscription exists: no payment or expiry, starting on execution; branch limit equals current count, organization-user limit equals active count (minimum 1), AI = 0, no extra features. Limits appear in the preview.')}</label>
   <p class="bulk-booking-hours">${t('الدوام المعتمد للفروع بلا جدول: الأحد–الخميس 09:00–17:00، الجمعة والسبت مغلق، بتوقيت الأردن. الجداول والاستثناءات الموجودة تُحفظ كما هي.','Approved hours for branches without a schedule: Sunday–Thursday 09:00–17:00, Friday/Saturday closed, Asia/Amman. Existing schedules and exceptions are preserved.')}</p>
   <p role="status" aria-live="polite" data-status></p><div class="bulk-booking-results" data-results></div>
   <label class="bulk-booking-confirm"><input type="checkbox" data-hours> ${t('أؤكد الدوام أعلاه للفروع بلا جدول','I confirm these hours for branches without a schedule')}</label>
   <label class="bulk-booking-confirm"><input type="checkbox" data-services> ${t('راجعت وأعتمد مدد وسعات وفواصل الخدمات المنشورة الحالية دون تغيير أرقامها','I reviewed and approve the existing published service duration/capacity/buffer values without changing them')}</label>
   <footer><p>${t('قبل أي حفظ: نسخة SQL احتياطية جديدة مع التحقق منها. أي فشل يوقف التنفيذ.','Before any activation: a fresh verified SQL backup. Any failure stops execution.')}</p><button type="button" class="btn btn-wusool" data-apply disabled>${t('تنفيذ الدفعة كاملة','Apply entire batch')}</button></footer>`;
  document.body.append(dialog);let data=null,busy=false;
  const q=s=>dialog.querySelector(s),status=q('[data-status]'),apply=q('[data-apply]'),preview=q('[data-preview]'),scope=q('[data-scope]');
  const approved=document.createElement('button');approved.type='button';approved.className='btn btn-wusool';approved.textContent=t('استخدام الدوام والقيم والمنحة التي اعتمدتها','Use the hours, values and grant I approved');preview.before(approved);
  const sync=()=>{apply.disabled=busy||!data?.preview.canApply||!q('[data-hours]').checked||!q('[data-services]').checked;approved.disabled=busy;preview.disabled=busy;scope.disabled=busy;q('[data-grant]').disabled=busy;q('[data-close]').disabled=busy;q('[data-export]').disabled=busy||!data;};
  const close=()=>{if(busy)return;dialog.close();dialog.remove();open.focus();};q('[data-close]').onclick=close;dialog.addEventListener('cancel',event=>{event.preventDefault();close();});
  for(const key of ['hours','services'])q(`[data-${key}]`).onchange=sync;
  const invalidate=()=>{data=null;q('[data-results]').replaceChildren();status.textContent=t('أعد المعاينة بعد تغيير النطاق أو المنحة.','Preview again after changing scope or grant approval.');sync();};
  const updatePreview=()=>{if(busy)return;invalidate();void load();};scope.onchange=updatePreview;q('[data-grant]').onchange=updatePreview;
  function expiredSession(error){
   if(error.status!==401&&error.code!=='UNAUTHENTICATED')return false;
   data=null;WusoolHttp.invalidate();q('[data-results]').replaceChildren();
   status.textContent=t('انتهت جلسة الأدمن. سجّل الدخول مجددًا وأكمل MFA، ثم أعد المعاينة. لم يتم تأكيد أي تفعيل.','Your Admin session expired. Sign in again with MFA, then preview again. No activation has been confirmed.');
   const login=document.createElement('a');login.className='btn btn-wusool';login.textContent=t('تسجيل دخول الأدمن مجددًا','Sign in as Admin again');login.href='/admin/html/admin-login.html?returnTo='+encodeURIComponent('/admin/html/admin-branches.html');status.append(document.createElement('br'),login);return true;
  }
  async function load(){
   busy=true;data=null;status.textContent=t('جارٍ فحص SQL…','Checking SQL…');q('[data-results]').replaceChildren();sync();
   try{
    data=await WusoolHttp.request('/admin/booking-activation/preview?scope='+scope.value+'&bookingOnlyGrant='+q('[data-grant]').checked,{timeoutMs:60000});
    const p=data.preview;if(!Array.isArray(p?.items)||typeof data.token!=='string')throw Error(t('استجابة غير صالحة','Invalid response'));
    const blocked=p.items.filter(b=>b.blockers.length).length;
    status.textContent=t(`${p.branches} فرعًا محددًا · ${p.services} خدمة · ${blocked} فرعًا به نواقص · ${p.excludedBranches} فرعًا خارج النطاق لن يتغير. ${p.canApply?'الدفعة جاهزة للمراجعة والتنفيذ.':'التنفيذ متوقف؛ لم تُغيّر أي بيانات.'}`,`${p.branches} selected branches · ${p.services} services · ${blocked} blocked · ${p.excludedBranches} branches outside the scope remain unchanged. ${p.canApply?'Ready for review and execution.':'Execution blocked; no data changed.'}`);
    q('[data-results]').innerHTML=`<table class="table align-middle"><thead><tr><th>${t('المؤسسة / الفرع','Organization / branch')}</th><th>${t('الخدمات','Services')}</th><th>${t('الحالة والنواقص','Readiness / requirements')}</th></tr></thead><tbody>${p.items.map(b=>`<tr><td><span translate="no">${esc(b.organization)}</span><br><strong translate="no">${esc(b.name)}</strong></td><td>${b.services}</td><td>${b.blockers.length?`<ul>${b.blockers.map(code=>`<li>${esc(reasons[code]?t(...reasons[code]):code)}</li>`).join('')}</ul>`:esc(b.createHours?t('جاهز؛ سيُضاف الدوام المعتمد','Ready; approved hours will be added'):t('جاهز؛ الدوام الحالي محفوظ','Ready; current hours preserved'))}</td></tr>`).join('')}</tbody></table>`;
    if(p.grants?.length){const grants=document.createElement('section');grants.innerHTML=`<h3>${t('منح الحجز المقترحة — بدون دفع','Proposed booking grants — no payment')}</h3><table class="table"><thead><tr><th>${t('المؤسسة','Organization')}</th><th>${t('حد الفروع','Branch limit')}</th><th>${t('حد مستخدمي المؤسسة','Organization-user limit')}</th></tr></thead><tbody>${p.grants.map(g=>`<tr><td translate="no">${esc(g.organization)}</td><td>${g.branchLimit}</td><td>${g.organizationUserLimit}</td></tr>`).join('')}</tbody></table>`;q('[data-results]').prepend(grants);}
   }catch(error){data=null;if(!expiredSession(error))status.textContent=error.message||t('تعذرت المعاينة','Preview failed');}finally{busy=false;sync();}
  }
  preview.onclick=load;
  approved.onclick=async()=>{
   if(busy)return;
   // Explicit user-selected preset; preview still binds the actual scope and
   // values. Execution remains a separate authenticated, CSRF-protected action.
   scope.value='published-services';q('[data-grant]').checked=true;q('[data-hours]').checked=true;q('[data-services]').checked=true;
   invalidate();await load();
   if(data?.preview.canApply){apply.scrollIntoView({block:'center',behavior:'smooth'});apply.focus({preventScroll:true});}
  };
  apply.onclick=async()=>{
   if(apply.disabled||busy)return;busy=true;sync();status.textContent=t('جارٍ التحقق والنسخ الاحتياطي والتنفيذ… لا تغلق الصفحة.','Validating, backing up and applying… Keep this page open.');
   try{
    const result=await WusoolHttp.request('/admin/booking-activation/apply',{method:'POST',body:{token:data.token,confirmHours:q('[data-hours]').checked,confirmExistingServiceValues:q('[data-services]').checked,confirmBookingOnlyGrant:q('[data-grant]').checked},timeoutMs:240000});
    if(result.applied!==true||result.backupVerified!==true||result.persistenceVerified!==true)throw Error(t('لم يتأكد حفظ الفروع والخدمات؛ أعد المعاينة.','Branch/service persistence was not confirmed; preview again.'));
    status.textContent=t(`تم التحقق من الحفظ في SQL: ${result.branches} فرعًا، ${result.services} خدمة، ${result.schedules} جدولًا جديدًا، إعادة ربط ${result.reusedSchedules} جدولًا موجودًا، ${result.grants} منحة جديدة.`,`SQL persistence verified: ${result.branches} branches, ${result.services} services, ${result.schedules} new schedules, ${result.reusedSchedules} existing schedules re-linked, ${result.grants} new grants.`);data=null;window.dispatchEvent(new CustomEvent('wusool:bulk-booking-applied'));
   }catch(error){if(!expiredSession(error))status.textContent=(error.message||t('لم يتأكد التنفيذ','Execution not confirmed'))+' '+t('أعد المعاينة قبل المحاولة مجددًا.','Preview again before retrying.');data=null;}finally{busy=false;sync();}
  };
  q('[data-export]').onclick=()=>{
   if(!data)return;const csv=v=>'"'+String(v??'').replace(/^[=+@\-]/,"'$&").replaceAll('"','""')+'"';
   const rows=[['BranchId','Organization','Branch','Services','CreateApprovedHours','Blockers'],...data.preview.items.map(b=>[b.id,b.organization,b.name,b.services,b.createHours,b.blockers.join(';')])];
   const url=URL.createObjectURL(new Blob(['\uFEFF'+rows.map(r=>r.map(csv).join(',')).join('\r\n')],{type:'text/csv;charset=utf-8'}));const a=document.createElement('a');a.href=url;a.download='wusool-booking-readiness.csv';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);
  };
  dialog.showModal();scope.focus();void load();
 };
}
