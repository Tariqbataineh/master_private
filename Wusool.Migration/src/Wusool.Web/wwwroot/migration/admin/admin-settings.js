"use strict";
(async()=>{const ids=['platformName','supportEmail','supportPhone','defaultLanguage','defaultCity'],ar=()=>document.documentElement.lang==='ar',get=id=>document.getElementById(id);let snapshot;
const status=text=>{const node=get('settingsFormStatus');if(node)node.textContent=text;else WusoolUI.message(text,'info');};for(const id of ['maxUploadMb','requireBranchApproval','enableAiByDefault','allowPublicReviews']){const n=get(id);if(n){n.disabled=true;n.title=ar()?'سياسة الخادم غير قابلة للتغيير من هذا النموذج.':'Server policy cannot be changed through this form.';if(n.type==='checkbox'){n.checked=false;n.indeterminate=true;}else n.value='';}}
function show(r){if(!r||typeof r.exists!=='boolean'||r.exists&&(!r.value||typeof r.version!=='string'))throw Error('Invalid settings response');snapshot=r;for(const id of ids)get(id).value=r.value?.[id]??'';
 const set=(id,value)=>{const node=get(id);if(node)node.textContent=value||'—';};
 set('settingsDefaultLanguage',r.value?.defaultLanguage==='ar'?'العربية':r.value?.defaultLanguage==='en'?'English':'');
 set('settingsDefaultCity',r.value?.defaultCity);
 set('settingsConfigurationId',r.id);
 set('settingsDatabaseStatus',ar()?'متصل':'Connected');
 const overview=get('settingsOverview');
 if(overview){
  const data=[[ar()?'الإعدادات':'Active configuration',r.exists?(ar()?'محفوظة':'Saved'):(ar()?'غير محفوظة بعد':'Not yet saved'),'bi-gear'],[ar()?'آخر تحديث':'Last updated',r.updatedAt?new Date(r.updatedAt).toLocaleString():'—','bi-calendar3'],[ar()?'بواسطة':'Updated by',r.updatedBy||'—','bi-person']];
  overview.replaceChildren(...data.map(([label,value,icon])=>{
   const col=document.createElement('div');col.className='col-12 col-md-4';
   const card=document.createElement('article');card.className='wu-management-stat';
   const glyph=document.createElement('i');glyph.className='bi '+icon+' wu-management-stat-icon';glyph.setAttribute('aria-hidden','true');
   const copy=document.createElement('div'),caption=document.createElement('small'),text=document.createElement('div');
   caption.textContent=label;text.textContent=value;text.className='fw-semibold text-break';copy.append(caption,text);card.append(glyph,copy);col.append(card);return col;
  }));
 }
}
try{show(await WusoolHttp.request('/admin/settings/contact'));status(ar()?'بيانات اتصال وتعريف فقط؛ لا تغيّر أمان الخادم أو سياسات الرفع أو الذكاء الاصطناعي.':'Contact/identity metadata only. This does not alter authentication, upload, moderation or AI policies.');}catch(e){status(e.message);get('saveSettings').disabled=true;return;}
get('saveSettings')?.addEventListener('click',async()=>{const button=get('saveSettings');button.disabled=true;try{const body=Object.fromEntries(ids.map(id=>[id,get(id).value]));const headers=snapshot.exists?{'If-Match':'"'+snapshot.version.replaceAll('-','')+'"'}:{'If-None-Match':'*'};show(await WusoolHttp.request('/admin/settings/contact',{method:'PUT',headers,body}));status(ar()?'حُفظت بيانات الاتصال في SQL؛ سياسات التشغيل لم تتغير.':'Contact metadata persisted in SQL. Runtime policies are unchanged.');}catch(e){status(e.message);}finally{button.disabled=false;}});
})();
