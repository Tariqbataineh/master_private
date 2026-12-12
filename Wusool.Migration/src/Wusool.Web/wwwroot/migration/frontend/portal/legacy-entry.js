import {pages,api,refreshAccount,refreshCatalog,refreshBookings,store} from './store.js';
import {branches,institutions} from './data.js';
const page=(window.WusoolPagePath || location.pathname).split('/').at(-1).replace('.html','');
const legacy=new Set(['user-dashboard-legacy']);
const request=(path,options)=>window.WusoolHttp.request(path,options);
const unsupported=()=>{throw new Error(document.documentElement.lang==='ar'?'هذه العملية غير متاحة بعد؛ لم تُحفظ بيانات.':'This operation is unavailable; no data was saved.');};
const tag=x=>({'If-Match':'"'+x.version.replaceAll('-','')+'"'});
const blocked={
 'ai-accessibility-report':'A verified assessment provider and operational report are unavailable; historical demo analyses are not shown as verified.',
 'analyze-surroundings':'The server-side image analysis provider is not configured. No result will be simulated.',
 'visual-navigation-start':'A reviewed operational navigation graph and server navigation-session integration are required.',
 'navigation-guidance':'No verified operational route has been selected. Source navigation snapshots are private reconciliation evidence.',
 'navigation-complete':'A completed server navigation session is required. Completion will not be fabricated.',
 'smart-recommendations':'Personal accessibility-needs matching has not been integrated. Browse the SQL catalog instead.'
};
function fail(error){let node=document.getElementById('wusool-user-server-status');if(!node){node=document.createElement('p');node.id='wusool-user-server-status';node.className='alert alert-warning m-3';node.setAttribute('role','alert');document.body.prepend(node);}node.textContent=error?.message||'Server operation unavailable.';}
if(blocked[page]){
 fail({message:blocked[page]});
 if(page==='ai-accessibility-report')for(const [id,text]of Object.entries({overallScore:'—',scoreLabel:'Not verified',placeName:'No verified report selected'})){const node=document.getElementById(id);if(node)node.textContent=text;}
 if(page==='navigation-complete')for(const [selector,text]of Object.entries({'.completion-card .section-label':'NAVIGATION STATUS','.completion-card h1':'Completion not verified','.completion-card p.lead':'No server navigation session has been marked completed.'})){const node=document.querySelector(selector);if(node)node.textContent=text;}
 for(const form of document.querySelectorAll('main form'))form.addEventListener('submit',event=>{event.preventDefault();fail({message:blocked[page]});});
 for(const button of document.querySelectorAll('main button')){if(/language|theme|font|contrast|motion|focus|magnify/i.test(button.id))continue;button.disabled=true;button.title=blocked[page];}
}
if(page==='visit-summary'){
 try{
  await refreshAccount();const catalog=await refreshCatalog();const query=new URLSearchParams(location.search);
  const visitId=query.get('visitId')||query.get('id');let value;
  if(visitId)value=await request('/bookings/'+encodeURIComponent(visitId));
  else{
   const branch=catalog.branches.find(b=>b.id===(query.get('branchId')||query.get('placeId')));
   const service=catalog.services.find(s=>s.id===query.get('serviceId')&&s.branchId===branch?.id);
   const date=query.get('date'),time=query.get('time');
   if(!branch||!service||!/^\d{4}-\d{2}-\d{2}$/.test(date||'')||!/^\d{2}:\d{2}$/.test(time||'')){document.getElementById('visitContent')?.classList.add('d-none');document.getElementById('missingVisit')?.classList.remove('d-none');throw new Error('A complete server-verifiable booking selection is required; no local pending visit is read.');}
   if(!service.bookingEligible)throw new Error(service.unbookableReason||'Service is not bookable.');
   value={branchId:branch.id,serviceId:service.id,branchName:branch.branchName,organizationId:branch.organizationId,serviceName:service.name,date,time,purpose:query.get('purpose')||'',guidanceMethod:query.get('guidanceMethod')||null,requiresAssistant:query.get('requiresAssistant')==='true',address:branch.address};
  }
  const put=(id,text)=>{const node=document.getElementById(id);if(node)node.textContent=text||'';};
  put('placeName',catalog.organizations.find(o=>o.id===value.organizationId)?.name);put('branchName',value.branchName);put('destination',value.serviceName);put('visitPurpose',value.purpose);put('visitDate',value.date);put('visitTime',value.time);put('guidanceMethod',value.guidanceMethod);
  const form=document.getElementById('confirmationForm');const key=crypto.randomUUID();
  if(visitId){for(const node of form?.querySelectorAll('input,button')||[])node.disabled=true;put('visitNotes','Existing server booking: '+value.reference);}
  else form?.addEventListener('submit',async event=>{event.preventDefault();if(!form.reportValidity()||!document.getElementById('confirmInformation')?.checked)return;const button=form.querySelector('[type=submit]');button.disabled=true;try{const availability=await api().getBookingAvailability(value.branchId,value.date,value.serviceId,{requiresAssistant:value.requiresAssistant});if(!availability.slots.includes(value.time))throw new Error('The selected time is no longer available.');const result=await request('/bookings',{method:'POST',headers:{'Idempotency-Key':key},body:{branchId:value.branchId,serviceId:value.serviceId,date:value.date,time:value.time,purpose:value.purpose,guidanceMethod:value.guidanceMethod,requiresAssistant:value.requiresAssistant,timeZone:'Asia/Amman'}});if(!result?.id)throw new Error('Booking persistence was not confirmed.');location.assign('/user/html/my-tickets.html?created='+encodeURIComponent(result.id));}catch(error){fail(error);}finally{button.disabled=false;}});
 }catch(error){fail(error);for(const button of document.querySelectorAll('#confirmationForm button'))button.disabled=true;}
}
if(legacy.has(page)){
 try{
 const me=await refreshAccount();await refreshCatalog();
 const reportCache=new Map();const reviewCache=new Map();const visitCache=new Map();const uploadKeys=new WeakMap();
 const reviewRows=async()=>{const r={items:await pages('/users/me/reviews')};for(const x of r.items)if(!reviewCache.has(x.id))reviewCache.set(x.id,x);return r.items.map(x=>({...x,placeId:x.branchId,bookingId:x.visitId}));};
 const reportRows=async()=>{const r={items:await pages('/users/me/accessibility-reports')};return r.items.map(x=>{if(!reportCache.has(x.id))reportCache.set(x.id,x);const location=/^Issue location: ([^\n]*)\n/.exec(x.description||'');return {...x,issueLocation:location?.[1]||'',description:location?x.description.slice(location[0].length):x.description,placeId:x.branchId,visitId:x.bookingId,status:x.status==='Open'?'Pending Review':x.status,submittedAt:x.createdAt,placeName:branches.find(b=>b.id===x.branchId)?.organizationName||'',branch:branches.find(b=>b.id===x.branchId)?.branchName||''};});};
 const visits=async()=>{await refreshBookings();const reviewed=await pages('/users/me/reviews');return store.bookings().map(b=>{const row={...b,reviewed:reviewed.some(r=>r.visitId===b.id),placeId:b.branchId,placeName:branches.find(x=>x.id===b.branchId)?.organizationName,branch:b.branchName,status:b.statusCode,locationSnapshot:{branchName:b.branchName,organizationName:branches.find(x=>x.id===b.branchId)?.organizationName,address:b.address}};visitCache.set(b.id,row);return row;});};
 window.WusoolServices=Object.freeze({mode:'api',portal:Object.freeze({organizations:async()=>({items:institutions})}),journey:Object.freeze({...api().journey,directions:b=>{const value=[b.latitude,b.longitude].every(Number.isFinite)?b.latitude+','+b.longitude:[b.address,b.city].filter(Boolean).join(' ');return {available:Boolean(value),exact:[b.latitude,b.longitude].every(Number.isFinite),url:'https://www.google.com/maps/search/?api=1&query='+encodeURIComponent(value)};}}),bookingStatus:(id,status,reason,revision)=>status==='cancelled'?api().cancelBooking(id,reason,revision):unsupported(),getCurrentAccount:async()=>{const a=await refreshAccount();const f=await request('/users/me/portal/favorites');return {...a,name:a.email,savedPlaces:f.items.filter(x=>x.kind==='branch').map(x=>x.id)};},getBookings:visits,places:async()=>({items:branches.map(b=>({...b,name:b.branchName,branches:[b.branchName],score:b.accessibilityScore??null,scoreDescription:b.accessibilityScore==null?'No verified assessment is available.':'Recorded reviewed assessment; not accessibility certification.',...Object.fromEntries(b.facilities.map(f=>[f.code,f.verified?f.available:null]))}))}),getReviews:page==='community-reviews'?async()=>(await pages('/users/me/community-reviews')).map(r=>{const branch=branches.find(b=>b.id===r.branchId);return {...r,name:'Visitor',date:r.createdAt,text:r.comment,verified:false,city:branch?.city||'',category:branch?.category||'',placeName:[branch?.organizationName,branch?.branchName].filter(Boolean).join(' · ')};}):reviewRows,
  rawRead:async key=>{
   if(key==='wusool-user-name'){try{return (await request('/users/me/profile')).name;}catch(e){if(e.status===404)return me.email;throw e;}}
   if(key==='wusool-visits')return JSON.stringify(await visits());
   if(key==='wusool-user-reviews')return JSON.stringify(await reviewRows());
   if(key==='wusool-accessibility-reports')return JSON.stringify(await reportRows());
   return unsupported();
  },
  list:async kind=>{const items=kind==='bookings'?await visits():kind==='reviews'?await reviewRows():kind==='tickets'?(await request('/users/me/support-requests?page=1&pageSize=100')).items:unsupported();return {items,total:items.length};},
  setSavedPlace:async(id,saved)=>request('/users/me/portal/favorites/branch/'+id,{method:saved?'PUT':'DELETE'}),
  rawWrite:async(key,json)=>{
   if(key==='wusool-visits'){
    const values=JSON.parse(json);if(!Array.isArray(values))throw new Error('Invalid visit change.');const changed=values.filter(x=>{const old=visitCache.get(x.id);return !old||x.status!==old.status||x.guidanceMethod!==old.guidanceMethod;});
    if(changed.length!==1)throw new Error('One visit action is required.');const x=changed[0],old=visitCache.get(x.id);if(!old)throw new Error('Load the visit first.');
    if(x.status==='Cancelled')await request('/bookings/'+x.id+'/cancel',{method:'POST',headers:tag(old),body:{reason:'User requested cancellation',expectedRevision:old.revision}});
    else if(x.guidanceMethod!==old.guidanceMethod)await request('/bookings/'+x.id+'/guidance',{method:'PATCH',headers:tag(old),body:{method:x.guidanceMethod}});else unsupported();return;
   }
   if(key!=='wusool-accessibility-reports')return unsupported();
   const input=JSON.parse(json);if(!Array.isArray(input))throw new Error('Invalid report command.');
   // The source form assembles a collection. Translate its single changed row into a self-resource command.
   const previous=await reportRows();const missing=previous.filter(x=>!input.some(y=>y.id===x.id));
   if(missing.length){if(missing.length!==1||input.length!==previous.length-1)throw new Error('Only one report action is allowed.');const r=reportCache.get(missing[0].id);await request('/users/me/accessibility-reports/'+r.id,{method:'DELETE',headers:tag(r)});return;}
   const changed=input.filter(x=>{const old=previous.find(y=>y.id===x.id);return !old||x.description!==old.description||x.severity!==old.severity||x.issueType!==old.issueType||x.observedDate!==old.observedDate||x.photo?.id!==old.photo?.id||x.issueLocation!==old.issueLocation;});
   if(changed.length!==1)throw new Error('Only one changed report is allowed.');const x=changed[0];if(x.photo&&!x.photo.uploaded)throw new Error('Attachment upload was not confirmed.');
   const old=reportCache.get(x.id);const body={branchId:x.placeId||null,bookingId:x.visitId||null,subject:x.issueType||'Accessibility issue',description:(x.issueLocation?'Issue location: '+x.issueLocation+'\n':'')+x.description,issueType:x.issueType||null,severity:x.severity||null,observedDate:x.observedDate||null,photoMediaId:x.photo?.id||null};
   await request('/users/me/accessibility-reports'+(old?'/'+old.id:''),{method:old?'PATCH':'POST',headers:old?tag(old):{},body});
  },
  saveReview:async x=>{if(x.photo&&!x.photo.uploaded)throw new Error('Attachment upload was not confirmed.');const old=[...reviewCache.values()].find(r=>r.visitId===(x.visitId||x.bookingId));return request('/users/me/reviews'+(old?'/'+old.id:''),{method:old?'PATCH':'POST',headers:old?tag(old):{},body:{bookingId:x.visitId||x.bookingId,rating:x.rating,title:x.title||null,comment:x.comment,informationAccuracy:x.informationAccuracy||null,recommended:x.recommended||null,accessibilityFeatures:x.accessibilityFeatures||[],photoMediaId:x.photo?.id||null}});},
  deleteReview:async id=>{await reviewRows();const r=reviewCache.get(id);if(!r)throw new Error('Review unavailable.');return request('/users/me/reviews/'+id,{method:'DELETE',headers:tag(r)});},upload:async(file,options)=>{if(!uploadKeys.has(file))uploadKeys.set(file,crypto.randomUUID());const body=new FormData();body.append('file',file);body.append('purpose',options.purpose);const r=await request('/users/me/media',{method:'POST',headers:{'Idempotency-Key':uploadKeys.get(file)},body});if(!r?.uploaded||!r.id)throw new Error('Upload persistence was not confirmed.');return r;}});
 const ready=fn=>document.readyState==='loading'?document.addEventListener('DOMContentLoaded',()=>Promise.resolve(fn()).catch(fail),{once:true}):Promise.resolve().then(fn).catch(fail);
 const oldUI=window.WusoolUI;window.WusoolUI=Object.freeze({...oldUI,guard:async()=>{await refreshAccount();return true;},ready,enqueue:ready,listen:(node,event,fn)=>node?.addEventListener(event,e=>{try{Promise.resolve(fn(e)).catch(fail);}catch(error){fail(error);}}),message:(message)=>fail({message})});
 if(legacy.has(page))await import('./legacy/'+page+'.js');
 if(page==='add-place'){
  const form=document.getElementById('addPlaceForm');form?.addEventListener('submit',async event=>{event.preventDefault();if(!form.reportValidity())return;const button=form.querySelector('[type=submit]');button.disabled=true;try{const x=Object.fromEntries(new FormData(form));const r=await request('/users/me/place-submissions',{method:'POST',body:{name:x.placeName,address:x.address||null,city:x.city||null,latitude:null,longitude:null,description:null,placeType:x.placeType,accessibilityNotes:x.accessibilityNotes||null}});if(!r?.id)throw new Error('Unconfirmed place submission.');const status=document.getElementById('placeStatus');status.classList.remove('d-none');status.textContent=document.documentElement.lang==='ar'?'حُفظ الطلب للمراجعة.':'Submission saved for review.';form.reset();}catch(e){fail(e);}finally{button.disabled=false;}});
 }
 }catch(error){fail(error);}
}


