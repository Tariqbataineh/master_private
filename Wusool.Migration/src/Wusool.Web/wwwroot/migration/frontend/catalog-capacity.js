'use strict';
window.WusoolCapacity=Object.freeze({
 key:value=>String(value??'').replace(/[\t\r\n\u00a0]/g,' ').replace(/ +/g,' ').replace(/^ | $/g,'').toLowerCase(),
 async services(branch,items){const r=await WusoolHttp.request('/catalog-capacity/branch/'+encodeURIComponent(branch));const keys=new Set([...r.activeDeclaredNames,...items.filter(s=>s.active).map(s=>s.name)].map(window.WusoolCapacity.key));if(keys.size>4)throw Error(document.documentElement.lang==='ar'?'الحد الأقصى أربع خدمات مميزة إجمالًا لكل فرع، شاملة الخدمات المعلنة وخدمات الحجز.':'Maximum four distinct services total per branch, combining declared labels and ticket services.');},
 async branch(organization, branch, active, names) {
   const response = await WusoolHttp.request('/catalog-capacity/' +
     (branch ? 'branch/' + encodeURIComponent(branch) : 'organization/' + encodeURIComponent(organization)));
   const otherActiveBranches = response.activeBranches - (response.currentBranchActive ? 1 : 0);
   const limit = response.maximumActiveBranches;
   const arabic = document.documentElement.lang === 'ar';
   if (active && otherActiveBranches >= limit) {
     throw Error(arabic
       ? `السعة القصوى للفروع النشطة حسب اشتراك المؤسسة: ${limit}.`
       : `Active branch limit for this subscription: ${limit}.`);
   }
   if (new Set([...response.activeTicketNames, ...names].map(window.WusoolCapacity.key)).size > 4) {
     throw Error(arabic ? 'الحد الأقصى أربع خدمات مميزة إجمالًا لكل فرع.' : 'Maximum four distinct services total per branch.');
   }
 }
});
