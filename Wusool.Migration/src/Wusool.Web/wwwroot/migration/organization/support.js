'use strict';
(async()=>{
 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en,form=document.getElementById('helpSupportForm');if(!form)return;
 let key=crypto.randomUUID(),busy=false;
 const message=document.getElementById('supportSuccessMessage')||document.createElement('p');message.setAttribute('role','status');
 const status=(value,error=false)=>{message.classList.remove('d-none','alert-success','alert-danger');message.classList.add('alert',error?'alert-danger':'alert-success');message.textContent=value;if(!message.isConnected)form.append(message);};
 const history=document.getElementById('savedSupportRequestList');
 const count=document.getElementById('supportMessageCount'),input=document.getElementById('supportMessage');
 const refreshCount=()=>{count.textContent=input.value.length+' / '+input.maxLength;};
 input.addEventListener('input',refreshCount);
 form.addEventListener('reset',()=>queueMicrotask(refreshCount));
 document.querySelector('a[href="#faqFour"]')?.addEventListener('click',event=>{
  event.preventDefault();
  const faq=document.getElementById('faqFour');
  window.bootstrap?.Collapse.getOrCreateInstance(faq,{toggle:false}).show();
  document.querySelector('[aria-controls="faqFour"]')?.focus();
 });
 async function load(){const response=await WusoolHttp.request('/organizations/me/support-requests');history.replaceChildren();for(const request of response.items){const item=document.createElement('article');item.className='border-bottom py-3';const title=document.createElement('h3');title.className='h6';title.textContent=request.subject+' · '+request.status;const description=document.createElement('p');description.textContent=request.description;item.append(title,description);for(const file of request.attachments||[]){const link=document.createElement('a');link.href='/org/actions/organizations/me/support-attachments/'+encodeURIComponent(file.id)+'/download';link.textContent=file.name+' · '+file.scanState;link.className='d-block';item.append(link);}history.append(item);}if(!response.items.length){const empty=document.createElement('p');empty.textContent=t('No support requests saved.','لا توجد طلبات دعم محفوظة.');history.append(empty);}}
 form.addEventListener('submit',async e=>{e.preventDefault();if(busy||!form.reportValidity())return;const attachment=document.getElementById('supportAttachment')?.files[0];if(attachment&&attachment.size>8*1024*1024){status(t('Maximum attachment size is 8 MiB. Nothing was submitted.','الحد الأقصى للمرفق 8 MiB. لم يُرسل الطلب.'),true);return;}busy=true;const button=form.querySelector('[type=submit]');if(button)button.disabled=true;
  try{const category=document.getElementById('supportCategory').value,priority=document.getElementById('supportPriority').value;const r=await WusoolHttp.request('/organizations/me/support-requests',{method:'POST',headers:{'Idempotency-Key':key},body:{subject:document.getElementById('supportSubject').value,description:'Category: '+category+'\nPriority requested: '+priority+'\n'+document.getElementById('supportMessage').value}});if(!r.id||!r.version)throw Error('Support persistence was not confirmed.');if(attachment){const file=new FormData();file.append('file',attachment);try{await WusoolHttp.request('/organizations/me/support-requests/'+r.id+'/attachment',{method:'POST',headers:{'If-Match':'"'+r.version.replaceAll('-','')+'"'},body:file});}catch(error){await load();throw Error(t('Request saved; attachment not confirmed: ','حُفظ الطلب دون تأكيد المرفق: ')+r.id+' · '+error.message);}}status(t('Support request saved: ','حُفظ طلب الدعم: ')+r.id);form.reset();key=crypto.randomUUID();await load();
  }catch(error){status(error.message,true);}finally{busy=false;if(button)button.disabled=false;}
 });
 try{await load();}catch(error){status(error.message,true);}
})();
