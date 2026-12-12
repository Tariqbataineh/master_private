"use strict";
(async()=>{const page=(window.WusoolPagePath || location.pathname).split('/').pop().replace('.html','');const status=message=>{let n=document.getElementById('organizationServerStatus');if(!n){n=document.createElement('p');n.id='organizationServerStatus';n.className='alert alert-warning m-3';n.setAttribute('role','status');document.querySelector('main')?.prepend(n);}n.textContent=message;};try{
 if(page==='reset-data'){status(document.documentElement.lang==='ar'?'لا تتاح إعادة الضبط؛ تحفظ السجلات والتاريخ ولا تُحذف نهائيًا.':'Reset is unavailable; records and history are retained without permanent deletion.');return;}
 await WusoolServices.getCurrentAccount();
 const load=name=>new Promise((resolve,reject)=>{const s=document.createElement('script');s.src='/migration/organization/'+name+'.js';s.onload=resolve;s.onerror=reject;document.body.append(s);});
 if(page==='user-ticket-details')await load('visitor-case-details');
 else if(page==='branch-accessibility')await load('accessibility-editor');
 else if(page==='branch-photos'){await load('authoring-client');await load('photos-editor');await load('branch-map-authoring');}
 else if(page==='branch-photos-management')await load('media-library');
 else if(['branch-accessibility','branch-ai-review','branch-photos','branch-photos-management'].includes(page)){await load('branch-ai');if(['branch-ai-review','branch-photos'].includes(page))await load('branch-map-authoring');}
 else if(['organization-dashboard','visit-reviews','audit-log'].includes(page))await load(page);
 else if(['branch-submit-review','branch-review-status'].includes(page))await load('branch-review');
 else if(page==='organization-branch-details')await load('branch-details');
 else if(['subscription-management','subscription-plans','subscription-checkout','payment-success','payment-failed'].includes(page))await load('subscriptions');
 else if(page==='review-history')await load('review-history');
 else if(page==='branch-submission-success')await load('branch-review');
 else if(page==='reset-data'){status(document.documentElement.lang==='ar'?'مسح بيانات المؤسسة غير متاح: يحتاج سياسة احتفاظ وحذف واعتمادًا منفصلًا. لم تُحذف أي بيانات.':'Organization data reset is unavailable: retention/deletion policy and separate approval are required. No data was deleted.');for(const n of document.querySelectorAll('main button,main input,main select')){n.disabled=true;n.title=document.documentElement.lang==='ar'?'عملية حذف غير معتمدة':'Unapproved destructive operation';}}
 else if(page==='organization-settings')await load('settings');
 else if(page==='help-support')await load('support');
 else if(page==='organization-approved'){const org=await WusoolHttp.request('/organizations/me');status(org.approvalStatus==='approved'?(document.documentElement.lang==='ar'?'موافقة المؤسسة مؤكدة من الخادم.':'Organization approval verified by server.'):'Organization approval is not confirmed.');}
 else if(page==='recruitment'||['visitor-tickets','user-ticket-details'].includes(page)){}
 else {if(['branch-submission-success','payment-success'].includes(page)){for(const heading of document.querySelectorAll('main h1,main h2'))heading.textContent=document.documentElement.lang==='ar'?'الحالة غير مؤكدة من الخادم':'Status not confirmed by server';}status(document.documentElement.lang==='ar'?'هذه الصفحة متاحة للعضوية الموثقة؛ العمليات غير المرتبطة أو التي تتطلب اعتمادًا غير متاحة بعد.':'Verified membership established. Unintegrated operations or operations needing approval remain unavailable.');for(const f of document.querySelectorAll('main form'))f.addEventListener('submit',e=>{e.preventDefault();status('This operation is not configured; nothing was saved.');});}
 }catch(error){status(error.message);for(const button of document.querySelectorAll('main button'))button.disabled=true;}})();
