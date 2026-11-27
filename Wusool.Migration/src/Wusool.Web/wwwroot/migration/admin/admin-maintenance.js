'use strict';
// Maintenance: one card per portal with its current state, saved windows as compact rows (open to edit),
// and a "Schedule maintenance" form. API calls and rules are unchanged.
(async()=>{
 const grid=document.getElementById('maintenanceGrid');if(!grid)return;
 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en;
 const local=value=>{const d=new Date(value);return new Date(d.getTime()-d.getTimezoneOffset()*60000).toISOString().slice(0,16)};
 const make=(tag,cls,text)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(text!=null)n.textContent=text;return n};
 const fmt=v=>new Date(v).toLocaleString(ar()?'ar-JO':'en-GB',{day:'numeric',month:'short',hour:'2-digit',minute:'2-digit'});
 const PORTALS={user:['bi-person',t('Visitor app','تطبيق المستخدمين'),t('People who book and visit places.','الأشخاص الذين يحجزون ويزورون الأماكن.')],organization:['bi-buildings',t('Organization portal','بوابة المؤسسات'),t('Organizations managing branches and bookings.','المؤسسات التي تدير الفروع والحجوزات.')],visitor:['bi-globe2',t('Public website','الموقع العام'),t('Anyone browsing without signing in.','أي شخص يتصفح دون تسجيل دخول.')]};
 try{
  const context=await WusoolHttp.request('/auth/security-context'),canWrite=context.permissionCodes?.includes('admin.write');
  async function load(){
   const result=await WusoolHttp.request('/admin/maintenance');const now=Date.now();
   grid.replaceChildren();
   const note=make('p','wm-note');note.innerHTML='<i class="bi bi-info-circle me-2" aria-hidden="true"></i>';note.append(t('Times use this device\'s time zone and are stored in UTC. Two enabled windows for the same portal cannot overlap.','الأوقات بتوقيت هذا الجهاز وتُحفظ بتوقيت UTC. لا يمكن تداخل نافذتين مفعّلتين لنفس البوابة.'));
   const noteCol=make('div','col-12');noteCol.append(note);grid.append(noteCol);
   for(const scope of ['user','organization','visitor']){
    const items=result.items.filter(x=>x.scope===scope).sort((a,b)=>new Date(b.startsAt)-new Date(a.startsAt));
    const live=items.find(x=>x.enabled&&new Date(x.startsAt)<=now&&new Date(x.endsAt)>now),next=items.filter(x=>x.enabled&&new Date(x.startsAt)>now).sort((a,b)=>new Date(a.startsAt)-new Date(b.startsAt))[0];
    const [ic,name,desc]=PORTALS[scope];
    const col=make('div','col-12 col-xl-4'),card=make('article','wm-card'+(live?' is-live':''));
    const head=make('header','wm-head');const i=make('span','wm-icon');i.innerHTML=`<i class="bi ${ic}" aria-hidden="true"></i>`;const ht=make('div');ht.append(make('h3','',name),make('p','',desc));
    const pill=make('span','wa-pill '+(live?'is-failed':next?'is-pending':'is-paid'),live?t('Under maintenance','تحت الصيانة'):next?t('Scheduled','مجدولة'):t('Online','تعمل'));
    head.append(i,ht,pill);card.append(head);
    if(live||next){const s=make('p','wm-status');s.textContent=live?t('Until ','حتى ')+fmt(live.endsAt):t('Starts ','تبدأ ')+fmt(next.startsAt)+' → '+fmt(next.endsAt);card.append(s)}
    const list=make('div','wm-list');
    if(!items.length)list.append(make('p','wm-empty',t('No maintenance windows yet.','لا توجد نوافذ صيانة بعد.')));
    for(const item of items){
     const d=make('details','wm-window');const sm=make('summary');
     const past=new Date(item.endsAt)<=now;
     const range=make('span','wm-range',fmt(item.startsAt)+' → '+fmt(item.endsAt));
     const st=make('span','wa-pill '+(past?'':item.enabled?'is-paid':''),past?t('Ended','انتهت'):item.enabled?t('Enabled','مفعّلة'):t('Off','متوقفة'));
     sm.append(range,st);d.append(sm);
     if(item.message)d.append(make('p','wm-msg',item.message));
     d.append(editor(scope,item));list.append(d);
    }
    card.append(list);
    const add=make('details','wm-add');const as=make('summary');as.innerHTML='<i class="bi bi-plus-lg me-2" aria-hidden="true"></i>';as.append(t('Schedule maintenance','جدولة صيانة'));add.append(as,editor(scope,null));
    if(canWrite)card.append(add);
    col.append(card);grid.append(col);
   }
  }
  function editor(scope,item){
   const form=make('form','wm-form');form.dataset.maintenanceWindow=item?.id||'new';
   const field=(label,type,value,wide)=>{const l=make('label','wm-field'+(wide?' is-wide':''));l.append(make('span','',label));const input=document.createElement(type==='textarea'?'textarea':'input');if(type!=='textarea')input.type=type;input.className='form-control';input.value=value;input.required=true;l.append(input);form.append(l);return input};
   const now=Date.now(),start=field(t('Starts','تبدأ'),'datetime-local',local(item?.startsAt||now+3600000)),end=field(t('Ends','تنتهي'),'datetime-local',local(item?.endsAt||now+7200000));
   const elapsed=item&&new Date(item.startsAt).getTime()<=now;if(elapsed)start.disabled=true;
   const message=field(t('Message shown to people','الرسالة التي تظهر للناس'),'textarea',item?.message||'',true);message.maxLength=2000;message.rows=3;
   const reason=field(t('Reason for this change','سبب التغيير'),'text','',true);reason.maxLength=2000;
   const sw=make('label','wm-switch form-check-label');const enabled=make('input');enabled.type='checkbox';enabled.checked=item?.enabled===true;sw.append(enabled,make('span','wm-track'),make('span','',t('Enable this window','تفعيل هذه النافذة')));form.append(sw);
   const button=make('button','btn btn-wusool wm-save',item?t('Save changes','حفظ التعديلات'):t('Schedule','جدولة'));button.type='submit';
   const status=make('p','wm-error');status.setAttribute('role','status');form.append(button,status);
   if(!canWrite){for(const input of form.querySelectorAll('input,textarea,button'))input.disabled=true;status.textContent=t('View only: admin.write is required.','عرض فقط: يلزم صلاحية admin.write.');}
   form.onsubmit=async event=>{event.preventDefault();if(button.disabled||!form.reportValidity())return;
    const body={scope,startsAt:elapsed?item.startsAt:new Date(start.value).toISOString(),endsAt:new Date(end.value).toISOString(),message:message.value,enabled:enabled.checked,reason:reason.value};
    if(body.enabled&&!confirm(t('Turn on maintenance for ','تفعيل الصيانة لـ ')+PORTALS[scope][1]+'\n'+fmt(body.startsAt)+' → '+fmt(body.endsAt)+'?'))return;
    button.disabled=true;
    try{await WusoolHttp.request('/admin/maintenance/windows'+(item?'/'+item.id:''),{method:item?'PUT':'POST',headers:item?{'If-Match':'"'+item.version.replaceAll('-','')+'"'}:{'Idempotency-Key':form.dataset.command||(form.dataset.command=crypto.randomUUID())},body});await load()}
    catch(e){status.textContent=e.message;button.disabled=false}};
   return form;
  }
  await load();
  document.addEventListener('wxi:language',()=>load().catch(()=>{}));
 }catch(e){WusoolUI.message(e.message)}
})();
