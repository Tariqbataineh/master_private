"use strict";
(async()=>{const grid=document.getElementById('mediaGrid'),search=document.getElementById('mediaSearch'),upload=document.getElementById('mediaUpload'),ar=()=>document.documentElement.lang==='ar';if(!grid||!upload)return;const intro=document.querySelector('.page-header p.text-secondary');if(intro)intro.textContent=ar()?'وسائط خاصة محفوظة في الخادم؛ إعادة الاستخدام العام والاستبدال يحتاجان مسارًا معتمدًا.':'Server-persisted private media. Public reuse and replacement need a reviewed lifecycle.';upload.accept='.png,.jpg,.jpeg,.webp';let rows=[];const commands=new Map();
const types = document.getElementById('mediaType');
const range = document.getElementById('mediaRange');
const pager = document.getElementById('mediaPager');
const drop = document.getElementById('mediaDrop');
const overview = document.getElementById('mediaOverview');
const pageSize = 6;
let page = 1;
let publicCount = null;
const image = m => String(m.type || '').toLowerCase().startsWith('image') || /\.(png|jpe?g|webp)$/i.test(m.name || '');
const mediaType = m => image(m) ? 'image' : m.type;
const countText = n => n === null ? '—' : n.toLocaleString(ar() ? 'ar-JO' : 'en');
const updateOverview = () => {
  if (!overview) return;
  const stats = [[ar()?'أصول خاصة':'Private assets', rows.length,'bi-archive'],[ar()?'صور':'Images',rows.filter(image).length,'bi-image'],[ar()?'نسخ عامة':'Public copies',publicCount,'bi-globe2']];
  overview.innerHTML = stats.map(([label,value,icon])=>`<div class="col-12 col-sm-4"><article class="wu-management-stat"><i class="bi ${icon} wu-management-stat-icon" aria-hidden="true"></i><div><strong>${countText(value)}</strong><small>${label}</small></div></article></div>`).join('');
};
window.addEventListener('wusool:public-media-count', ({detail}) => {
  publicCount = detail;
  updateOverview();
});
const updatePager = (total, first, size, totalPages) => {
  if (!pager || !range) return;
  range.textContent = !total ? '' : ar() ? `عرض ${first + 1}–${first + size} من ${total}` : `Showing ${first + 1}–${first + size} of ${total} assets`;
  const button = (text,target,label) => {
    const control = document.createElement('button');
    control.type = 'button';
    control.className = 'btn btn-sm btn-outline-secondary';
    control.textContent = text;
    control.setAttribute('aria-label', label);
    control.disabled = target < 1 || target > totalPages;
    control.onclick = () => {
      page = target;
      render();
      pager.querySelector('[aria-current="page"]')?.focus();
    };
    return control;
  };
  const firstPage = Math.max(1,Math.min(page - 2,totalPages - 4));
  const links = Array.from({length: Math.min(5,totalPages)}, (_,i) => {
    const target = firstPage + i;
    const control = button(target,target,ar()?`صفحة ${target}`:`Page ${target}`);
    if (target === page) {
      control.className = 'btn btn-sm btn-wusool';
      control.setAttribute('aria-current','page');
    }
    return control;
  });
  pager.replaceChildren(button('‹',page - 1,ar()?'السابق':'Previous page'),...links,button('›',page + 1,ar()?'التالي':'Next page'));
  pager.hidden = totalPages <= 1;
};
function render(){
 const q=(search?.value||'').trim().toLocaleLowerCase();
 const filtered=rows.filter(m=>(m.name||'').toLocaleLowerCase().includes(q) && (!types?.value || mediaType(m) === types.value));
 const totalPages=Math.max(1,Math.ceil(filtered.length/pageSize));
 page=Math.min(page,totalPages);
 const first=(page-1)*pageSize;
 const visible=filtered.slice(first,first+pageSize);
 updateOverview();
 updatePager(filtered.length,first,visible.length,totalPages);
 grid.replaceChildren();
 for(const m of visible){const col=document.createElement('div');col.className='col-6 col-md-4 col-xl-2';const card=document.createElement('article');card.className='media-card';const preview=document.createElement('div');preview.className='media-preview';if(m.previewUrl){const img=document.createElement('img');img.loading='lazy';img.decoding='async';img.src=m.previewUrl;img.alt=m.name||'';img.className='w-100 h-100 object-fit-cover';img.onerror=()=>{img.remove();preview.textContent=ar()?'الملف غير متاح أو لم تُتحقق سلامته.':'Private bytes unavailable or integrity unverified.';};preview.append(img);}const body=document.createElement('div');body.className='media-card-body';const title=document.createElement('strong'),note=document.createElement('small');title.className='d-block text-truncate';title.textContent=m.name||'—';note.className='text-secondary d-block';note.textContent=[m.type,m.size+' B',m.status,m.scanState].join(' · ');const actions=document.createElement('details');
actions.className='wu-media-actions';
const summary=document.createElement('summary');
summary.textContent='···';
summary.setAttribute('aria-label',ar()?'خيارات الملف':'Asset actions');
actions.append(summary);
body.append(title,note);if(m.downloadUrl){const a=document.createElement('a');a.href=m.downloadUrl;a.className='btn btn-outline-secondary btn-sm mt-2';a.textContent=ar()?'تنزيل خاص':'Private download';actions.append(a);}if(m.canDelete&&m.previewUrl){const publish=document.createElement('button');publish.type='button';publish.className='btn btn-outline-warning btn-sm mt-2';publish.textContent=ar()?'نشر نسخة عامة صريحة':'Publish explicit public copy';let pending=null;publish.onclick=async()=>{if(!await WusoolAdmin.confirm(ar()?'ستتاح نسخة جديدة لأي شخص. تحقق من حقوق النشر وعدم وجود معلومات خاصة. الصورة غير مفحوصة ضد البرمجيات الخبيثة.':'A separate copy will be public to anyone. Verify publication rights and absence of private information. No malware scan is claimed.'))return;const reason=(await WusoolDialog.prompt(ar()?'سبب النشر العام':'Public publication reason'));if(!reason?.trim())return;pending=pending||crypto.randomUUID();publish.disabled=true;try{const r=await WusoolHttp.request('/admin/media/'+m.id+'/public-copy',{method:'POST',headers:{'If-Match':'"'+m.version.replaceAll('-','')+'"','Idempotency-Key':pending},body:{confirmPublic:true,reason:reason.trim()}});pending=null;WusoolUI.message((ar()?'معرّف الصورة العامة للمكونات: ':'Public image ID for components: ')+r.id,'info');window.dispatchEvent(new CustomEvent('wusool:public-media-changed'));}catch(e){WusoolUI.message(e.message);}finally{publish.disabled=false;}};actions.append(publish);}if(m.canDelete){const button=document.createElement('button');button.type='button';button.className='btn btn-outline-danger btn-sm mt-2';button.textContent=m.status.endsWith('-retired')?(ar()?'إعادة تنظيف الملف':'Retry file cleanup'):(ar()?'حذف ملف غير مستخدم':'Delete unused file');button.onclick=async()=>{if(!await WusoolAdmin.confirm(ar()?'حذف الملف الخاص غير المستخدم؟ يبقى سجل التدقيق.':'Delete this unused private file? Audit metadata is retained.'))return;button.disabled=true;try{const r=await WusoolHttp.request('/admin/media/'+m.id,{method:'DELETE',headers:{'If-Match':'"'+m.version.replaceAll('-','')+'"'}});if(r.deleted!==true)throw Error('Cleanup not confirmed');for(const [key,value]of commands)if(value.assetId===m.id)commands.delete(key);await load();}catch(e){WusoolUI.message(e.message);await load();}};actions.append(button);}if(actions.childElementCount>1)body.append(actions);card.append(preview,body);col.append(card);grid.append(col);}if(!grid.childElementCount){const empty=document.createElement('p');empty.className='wml-empty';empty.textContent=rows.length?(ar()?'لا توجد نتائج مطابقة.':'No matching media.'):(ar()?'لا توجد وسائط بعد. ارفع صورة لتبدأ.':'No media yet. Upload an image to get started.');grid.replaceChildren(empty);}}
async function load(){const current=[];for(let page=1;page<=100000;page++){const r=await WusoolHttp.request('/admin/media?page='+page);if(!Array.isArray(r.items))throw Error('Invalid media collection');current.push(...r.items);if(current.length>=r.total)break;if(!r.items.length)throw Error('Media collection changed; reload');}rows=current;
 if (types) {
   const selected=types.value;
   const values=[...new Set(rows.map(mediaType).filter(Boolean))].sort();
   types.replaceChildren(new Option(ar()?'كل الأنواع':'All Types',''),...values.map(value=>new Option(value==='image'?(ar()?'صور':'Images'):value,value)));
   types.value=values.includes(selected)?selected:'';
 }
 render();
}
document.addEventListener('wxi:language',()=>{render();if(intro)intro.textContent=ar()?'وسائط خاصة محفوظة في الخادم؛ إعادة الاستخدام العام والاستبدال يحتاجان مسارًا معتمدًا.':'Server-persisted private media. Public reuse and replacement need a reviewed lifecycle.';});const reset = () => { page=1; render(); };
search?.addEventListener('input',reset);
types?.addEventListener('change',reset);
const uploadFiles = async files => {
 if (upload.disabled || !files.length) return;
 upload.disabled=true;
 if(drop)drop.disabled=true;try{for(const file of files){if(file.size>8*1024*1024)throw Error('Maximum private image size is 8 MiB.');const hash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',await file.arrayBuffer())),b=>b.toString(16).padStart(2,'0')).join('');const fingerprint=[file.name,file.type,file.size,hash].join('|');if(!commands.has(fingerprint))commands.set(fingerprint,{id:crypto.randomUUID()});const pending=commands.get(fingerprint);const body=new FormData();body.append('file',file);const r=await WusoolHttp.request('/admin/media',{method:'POST',headers:{'Idempotency-Key':pending.id},body});if(!r.id||!r.version)throw Error('Private upload unconfirmed');pending.assetId=r.id;}upload.value='';await load();WusoolUI.message(ar()?'حُفظت الملفات الخاصة؛ لم تُفحص ضد البرمجيات الخبيثة ولم تُنشر للعامة.':'Private files persisted; not malware-scanned or publicly published.','success');}catch(e){WusoolUI.message(e.message);try{await load();}catch{}}finally{upload.disabled=false;if(drop)drop.disabled=false;}};
upload.addEventListener('change',()=>uploadFiles([...upload.files]));
drop?.addEventListener('click',()=>upload.click());
drop?.addEventListener('dragover',event=>{
 event.preventDefault();
 if(!upload.disabled)drop.classList.add('is-dragging');
});
drop?.addEventListener('dragleave',()=>drop.classList.remove('is-dragging'));
drop?.addEventListener('drop',event=>{
 event.preventDefault();
 drop.classList.remove('is-dragging');
 void uploadFiles([...event.dataTransfer.files]);
});
try{await load();{const grid=document.getElementById('mediaGrid');if(grid&&!document.getElementById('mediaRules')){const n=document.createElement('p');n.id='mediaRules';n.className='wm-note mb-3';const ic=document.createElement('i');ic.className='bi bi-shield-lock me-2';ic.setAttribute('aria-hidden','true');n.append(ic,document.createTextNode(ar()?'مكتبة خاصة لـ Admin: PNG/JPEG/WebP حتى 8 MiB. الحذف للرافع فقط ويُرفض عند وجود مراجع. النشر العام يتطلب تأكيد نسخة منفصلة؛ تبقى الأصول خاصة.':'Private Admin library: PNG/JPEG/WebP up to 8 MiB. Only uploader can delete unused files. Explicit public copies require a separate confirmation; private originals remain private.'));(drop || grid).before(n);}}}catch(e){WusoolUI.message(e.message);upload.disabled=true;}})();

(async () => {
 const collection = document.getElementById('mediaCollection');
 if (!collection) return;
 const ar = () => document.documentElement.lang === 'ar';
 const section = document.createElement('section');
 section.className = 'content-card wu-public-media';
 const title = document.createElement('h2');
 title.className = 'h5 fw-bold';
 title.textContent = ar() ? 'النسخ العامة الصريحة' : 'Explicit public copies';
 const intro = document.createElement('p');
 intro.textContent = ar() ? 'نسخ يمكن للعامة إعادة استخدامها عبر المنصة.' : 'Publicly reusable copies that can be referenced across the platform.';
 const wrapper = document.createElement('div');
 wrapper.className = 'table-responsive';
 const table = document.createElement('table');
 table.className = 'table align-middle';
 const heading = table.createTHead().insertRow();
 for (const label of (ar() ? ['#','النسخة العامة','الحالة','الفحص','الإجراءات'] : ['#','Public copy','Status','Scan state','Actions'])) {
   const th = document.createElement('th');
   th.scope = 'col';
   th.textContent = label;
   heading.append(th);
 }
 const rows = table.createTBody();
 wrapper.append(table);
 section.append(title,intro,wrapper);
 collection.after(section);
 let requestVersion = 0;
 async function load() {
   const version = ++requestVersion;
   const items = [];
   for (let page = 1; page <= 100000; page++) {
     const result = await WusoolHttp.request('/admin/media/public-copies?page='+page);
     if (version !== requestVersion) return;
     if (!Array.isArray(result.items)) throw Error('Invalid public media collection');
     items.push(...result.items);
     if(page*100>=result.total || !result.items.length)break;
   }
   rows.replaceChildren();
   window.dispatchEvent(new CustomEvent('wusool:public-media-count',{detail:items.filter(m=>m.url).length}));
   if (!items.length) {
     const cell=rows.insertRow().insertCell();
     cell.colSpan=5;
     cell.textContent=ar()?'لا توجد نسخ عامة.':'No public copies.';
   }
   for (const [index,m] of items.entries()) {
     const row = rows.insertRow();
     for (const text of [index+1,m.name,m.status,m.scanState])row.insertCell().textContent=text;
     const actions = row.insertCell();
     if(m.url){
       const link=document.createElement('a');
       link.href=m.url;
       link.className='btn btn-outline-secondary btn-sm';
       link.textContent=ar()?'عرض عام':'Public view';
       link.target='_blank';
       link.rel='noopener noreferrer';
       actions.append(link);
     }
     if(m.canRetract){
       const button=document.createElement('button');
       button.type='button';
       button.className='btn btn-outline-danger btn-sm ms-2';
       button.textContent=ar()?'إلغاء النشر مع الاحتفاظ بالملف':'Retract / retain bytes';
       button.onclick=async()=>{
         const reason=await WusoolDialog.prompt(ar()?'سبب إلغاء النشر؛ يجب إزالة المراجع أولًا.':'Retraction reason; published references must be removed first.');
         if(!reason?.trim())return;
         button.disabled=true;
         try{
           await WusoolHttp.request('/admin/media/'+m.id+'/retract-public',{method:'POST',headers:{'If-Match':'"'+m.version.replaceAll('-','')+'"'},body:{confirmPublic:false,reason:reason.trim()}});
           await load();
         }catch(error){WusoolUI.message(error.message);button.disabled=false;}
       };
       actions.append(button);
     }
   }
 }
 const refresh = () => load().catch(error=>WusoolUI.message(error.message));
 window.addEventListener('wusool:public-media-changed',refresh);
 await refresh();
})();
