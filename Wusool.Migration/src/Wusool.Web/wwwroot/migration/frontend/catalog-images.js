'use strict';
// Resource-owned SQL images. No browser/file-system business persistence.
window.WusoolCatalogImages=Object.freeze({mount:async(parent,kind,id,position)=>{
 if(!parent||!id)return;const ar=()=>document.documentElement.lang==='ar',t=(e,a)=>ar()?a:e;
 const host=document.createElement('section');host.className='card p-3 my-3 wci-box';parent.append(host);const heading=document.createElement('h3');heading.className='wci-title';heading.textContent=t('Resource images','صور المورد');host.append(heading);
 const input=document.createElement('input');input.type='file';input.accept='image/png,image/jpeg,image/webp';input.className='form-control';input.setAttribute('aria-label',t('Image, maximum 8 MiB','صورة، بحد أقصى 8 ميغابايت'));
 const publicLabel=document.createElement('label'),publish=document.createElement('input');publicLabel.className='wci-check';publish.type='checkbox';publicLabel.append(publish,document.createTextNode(t(' I explicitly approve public display after this resource is published',' أوافق صراحة على العرض العام بعد نشر هذا المورد')));
 const button=document.createElement('button');button.type='button';button.className='btn btn-outline-primary my-2 wci-btn';button.textContent=t('Upload image to server','رفع الصورة إلى الخادم');
 const status=document.createElement('p');status.setAttribute('role','status');const list=document.createElement('div');list.className='d-flex flex-wrap gap-3 wci-list';const form=document.createElement('div');form.className='wci-form';form.append(input,publicLabel,button);status.className='wci-status';host.append(form,status,list);
 if(parent.closest('#orgSettingsReference')){
  const drop=document.createElement('div');drop.className='settings-image-drop';
  const symbol=document.createElement('i');symbol.className='bi bi-cloud-arrow-up';symbol.setAttribute('aria-hidden','true');
  const hint=document.createElement('span');hint.textContent=t('Drop an image here or choose a file','اسحب الصورة هنا أو اختر ملفًا');
  const formats=document.createElement('small');formats.textContent=t('PNG, JPG or WebP · up to 8 MiB','PNG أو JPG أو WebP · حتى 8 ميغابايت');
  drop.append(symbol,hint,input,formats);
  form.prepend(drop);
  drop.addEventListener('dragover',event=>event.preventDefault());
  drop.addEventListener('drop',event=>{
   event.preventDefault();
   if(input.disabled)return;
   const dropped=event.dataTransfer.files[0];
   if(!dropped)return;
   const files=new DataTransfer();
   files.items.add(dropped);
   input.files=files.files;
   input.dispatchEvent(new Event('change'));
  });
 }
 const isSettingsResource=parent.id==='settingsResourceMount';
 const preview=document.createElement('div');
 if(isSettingsResource){
  const title=document.createElement('strong');title.textContent=t('Preview','المعاينة');
  const blank=document.createElement('div');blank.className='settings-image-placeholder';
  const mark=document.createElement('i');mark.className='bi bi-buildings';mark.setAttribute('aria-hidden','true');
  const browse=document.createElement('button');browse.type='button';browse.className='btn btn-light';
  browse.setAttribute('aria-label',t('Choose an organization image','اختر صورة المؤسسة'));
  const edit=document.createElement('i');edit.className='bi bi-pencil';edit.setAttribute('aria-hidden','true');
  browse.append(edit);browse.onclick=()=>input.click();
  blank.append(mark,browse);preview.append(title,blank,list);
  preview.className='settings-resource-preview';host.classList.add('settings-resource-grid');host.append(preview);
 }
 const path='/catalog-images/'+kind+'/'+encodeURIComponent(id)+(position==null?'':'?position='+position);let pending=false,command=null,file=null;
 input.onchange=()=>{file=input.files[0];command=crypto.randomUUID();};
 async function load(){const result=await WusoolHttp.request(path);if(!Array.isArray(result.items))throw Error('Invalid image response');list.replaceChildren();if(isSettingsResource)preview.classList.toggle('has-images',result.items.length>0);for(const m of result.items){const card=document.createElement('figure');card.className='wci-item';const image=document.createElement('img'),caption=document.createElement('figcaption'),archive=document.createElement('button');image.src=m.url;image.alt=m.name||'';image.loading='lazy';image.style.maxWidth='180px';image.style.maxHeight='140px';caption.textContent=(m.isPublic?t('Public when resource is published','عامة عند نشر المورد'):t('Private','خاصة'))+' · '+m.name;archive.type='button';archive.className='btn btn-sm btn-outline-secondary';archive.textContent=t('Archive; retain bytes','أرشفة مع الاحتفاظ بالبيانات');archive.onclick=async()=>{archive.disabled=true;try{await WusoolHttp.request('/catalog-images/'+m.id+'/archive',{method:'POST',headers:{'If-Match':'"'+m.version.replaceAll('-','')+'"'}});await load();}catch(e){status.textContent=e.message;archive.disabled=false;}};card.append(image,caption,archive);list.append(card);}status.textContent=result.items.length?t('Images loaded from SQL Server.','حُمّلت الصور من SQL Server.'):t('No uploaded images.','لا توجد صور مرفوعة.');}
 button.onclick=async()=>{if(pending)return;if(!file||file.size<1||file.size>8*1024*1024){status.textContent=t('Select a PNG, JPEG or WebP image up to 8 MiB.','اختر صورة PNG أو JPEG أو WebP بحد أقصى 8 ميغابايت.');return;}pending=true;button.disabled=input.disabled=publish.disabled=true;try{const body=new FormData();body.append('file',file);body.append('confirmPublic',String(publish.checked));await WusoolHttp.request(path,{method:'POST',headers:{'Idempotency-Key':command||=crypto.randomUUID()},body});input.value='';file=null;command=null;await load();}catch(e){status.textContent=e.message;}finally{pending=false;button.disabled=input.disabled=publish.disabled=false;}};
 try{await load();}catch(e){status.textContent=e.message;}
}});
(()=>{const start=async()=>{const page=(window.WusoolPagePath || location.pathname).split('/').pop(),query=new URLSearchParams(location.search),parent=document.querySelector('main');if(!parent||!window.WusoolHttp)return;
 try{
  if(page==='organization-settings.html'){
   const resourceMount=document.getElementById('settingsResourceMount')||parent;
   const serviceMount=document.getElementById('settingsServiceMount')||parent;
   const org=await WusoolHttp.request('/organizations/me');
   await WusoolCatalogImages.mount(resourceMount,'organization',org.id);
   try{
    const result=await WusoolHttp.request('/catalog-image-resources/organizations/'+org.id+'/services');
    const select=document.createElement('select'),images=document.createElement('section');
    select.className='form-select';
    select.setAttribute('aria-label','Organization service images');
    select.append(new Option(document.documentElement.lang==='ar'?'اختر خدمة لصورها':'Choose a service',''),...result.items.map(service=>new Option(service.name,service.id)));
    select.onchange=async()=>{images.replaceChildren();if(select.value)await WusoolCatalogImages.mount(images,'catalog-service',select.value);};
    if(result.items.length)serviceMount.append(select,images);
    else{
     const empty=document.createElement('p');
     empty.className='wci-status';
     empty.textContent=document.documentElement.lang==='ar'?'لا توجد خدمات مرتبطة لعرض صورها.':'No organization services are available for image uploads.';
     const link=document.createElement('a');
     link.href='./visitor-tickets.html';
     link.className='settings-service-empty';
     const icon=document.createElement('i');
     icon.className='bi bi-plus-lg';icon.setAttribute('aria-hidden','true');
     link.append(icon,document.createTextNode(document.documentElement.lang==='ar'?'إدارة خدمات الفروع':'Manage branch services'));
     serviceMount.append(link,empty);
    }
   }catch(error){
    const message=document.createElement('p');message.setAttribute('role','status');message.textContent=error.message;serviceMount.append(message);
   }
  }
  if(['organization-branch-details.html','branch-photos-management.html','edit-branch.html'].includes(page))await WusoolCatalogImages.mount(parent,'branch',query.get('id')||query.get('branchId'));
  if(['organization-branch-details.html','branch-photos-management.html'].includes(page)){const id=query.get('id')||query.get('branchId');if(id){const r=await WusoolHttp.request('/catalog-capacity/branch/'+id);for(const s of r.declaredServices){const details=document.createElement('details'),summary=document.createElement('summary');summary.textContent=s.name;details.append(summary);parent.append(details);await WusoolCatalogImages.mount(details,'declared',id,s.position);}}}
 }catch(e){const n=document.createElement('p');n.setAttribute('role','alert');n.textContent=e.message;parent.append(n);}
 };if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',start,{once:true});else void start();})();
