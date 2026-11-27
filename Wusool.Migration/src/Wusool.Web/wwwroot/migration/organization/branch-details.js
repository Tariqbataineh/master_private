'use strict';
(async () => {
 const ar=()=>document.documentElement.lang==='ar', t=(en,a)=>ar()?a:en;
 const put=(id,value)=>{const node=document.getElementById(id);if(node)node.textContent=value??'—';};
 try {
  const id=new URLSearchParams(location.search).get('id');if(!/^[a-f0-9-]{36}$/i.test(id||''))throw Error(t('Open a branch from your branch list.','افتح الفرع من قائمة فروعك.'));
  const b=await WusoolServices.getBranchById(id);
  for(const [key,value] of Object.entries({branchName:b.name,branchLocation:[b.city,b.address].filter(Boolean).join(' · '),branchCode:b.code,branchType:b.type,serviceType:(b.services||[]).join(' · '),cityDistrict:[b.city,b.district].filter(Boolean).join(' · '),branchAddress:b.address,branchPhone:b.phone,branchEmail:b.email,branchDescription:b.description,branchStatusBadge:b.status,reviewStatus:b.status}))put(key,value);
  for(const [key,page] of Object.entries({editBranchLink:'edit-branch',manageBookableServicesLink:'visitor-tickets',editHoursLink:'branch-working-hours',managePhotosLink:'branch-photos-management',editAccessibilityLink:'branch-accessibility',aiReportLink:'branch-ai-review',trackReviewLink:'branch-review-status',statusActionLink:'branch-submit-review'})){const link=document.getElementById(key);if(link)link.href='./'+page+'.html?id='+encodeURIComponent(id)+(key==='manageBookableServicesLink'?'&manageServices=1':'');}
  const [hours,services,readiness,media,facilities]=await Promise.all([WusoolHttp.request('/branches/'+id+'/hours'),WusoolHttp.request('/branches/'+id+'/ticket-services?manage=true'),WusoolHttp.request('/branches/'+id+'/ai/readiness'),WusoolHttp.request('/branches/'+id+'/ai/media'),WusoolHttp.request('/branches/'+id+'/ai/facilities')]);
  const hoursHost=document.getElementById('workingHoursContainer');
  if(hoursHost){hoursHost.replaceChildren();if(!hours.hasSchedule)hoursHost.textContent=t('No configured schedule.','لا يوجد جدول تشغيل مُعدّ.');else{
   const days=['Sunday','Monday','Tuesday','Wednesday','Thursday','Friday','Saturday'],arabic=['الأحد','الاثنين','الثلاثاء','الأربعاء','الخميس','الجمعة','السبت'];
   for(const [index,day]of days.entries()){const value=hours.schedule.workingHours[day];const row=document.createElement('div');row.className='working-hours-item';const label=document.createElement('span');label.className='day-name';label.textContent=ar()?arabic[index]:day;const times=document.createElement('span');times.className='day-hours';const badge=document.createElement('span');
    if(!value){times.textContent=t('Unknown','غير معلوم');badge.textContent='—';}else if(!value.isOpen){times.textContent=t('Closed all day','مغلق طوال اليوم');badge.className='closed-badge';badge.textContent=t('Closed','مغلق');}else{const periods=value.periods?.length?value.periods:[value];times.textContent=periods.map(p=>p.openTime+' – '+p.closeTime).join(' / ');badge.className='open-badge';badge.textContent=t('Open','مفتوح');}row.append(label,times,badge);hoursHost.append(row);}
  }}
  put('bookableServicesStatus',services.items.filter(s=>s.bookingEligible).length+' / '+services.items.length);
  put('accessibilityScore',readiness.score==null?'—':readiness.score+'%');put('scoreCircleValue',readiness.score==null?'—':readiness.score+'%');put('scoreDescription',readiness.meaning);put('photosCount',media.items.length);
  // AI analysis + reported features (counted before admin review, labelled unverified).
  await new Promise(done=>{if(window.WusoolBranchInsight)return done();const sc=document.createElement('script');sc.src='/migration/organization/branch-insight.js?v=2';sc.onload=sc.onerror=done;document.head.append(sc);});
  const BI=window.WusoolBranchInsight;
  if(BI){
   const insight=await BI.get(id).catch(()=>null);
   const reported=insight?.features||facilities.items.map(x=>({code:x.code,name:x.name,available:x.record?.available??null,verified:Boolean(x.record?.verifiedAt)}));
   const sync=state=>{const l=state?.current||state?.latest;put('accessibilityScore',l?.score==null?'—':l.score+' / 100');const avail=reported.filter(f=>f.available===true).length;put('featuresCount',avail+' / '+reported.length);};
   const featureHost=document.getElementById('accessibilityContainer');if(featureHost)BI.features(featureHost,reported,'./branch-accessibility.html?id='+encodeURIComponent(id));
   const aiHost=document.getElementById('scoreCircle')?.closest('article');
   if(aiHost&&insight){const link=document.getElementById('aiReportLink')?.href;BI.card(aiHost,id,insight,sync);if(link){const a=BI.el('a','wbi-link',t('Open detailed AI review','فتح مراجعة الذكاء الاصطناعي المفصلة'));a.href=link;aiHost.append(a);}}
   sync(insight);
  }else{
   const verified=facilities.items.filter(x=>x.record?.verifiedAt&&x.record.available===true);put('featuresCount',verified.length);
   put('accessibilityContainer',facilities.items.map(x=>x.name+': '+(x.record?.available===true?t('Available','متوفر'):x.record?.available===false?t('Not available','غير متوفر'):t('Not set','غير محدد'))).join(' · '));
  }
  const holder=document.getElementById('photosContainer');let container=null;if(holder){holder.replaceChildren();holder.hidden=true;holder.style.setProperty('display','none','important');container=document.getElementById('wbiPhotos')||document.createElement('div');container.id='wbiPhotos';container.className='wbi-photos';container.replaceChildren();holder.after(container);}if(container){for(const m of media.items){const url='/api/branches/'+id+'/ai/media/'+m.id+'/download';const link=document.createElement('a');link.href=url;link.target='_blank';link.rel='noopener';link.className='wbi-photo';link.title=m.name;
    if((m.type||'').startsWith('image/')){const img=document.createElement('img');img.src=url;img.alt=m.name;link.append(img);}else{const i=document.createElement('i');i.className='bi bi-play-circle';i.setAttribute('aria-hidden','true');link.append(i);}
    const cap=document.createElement('span');cap.textContent=m.kind==='map'?t('Map','خريطة'):m.type==='video/mp4'?t('Video','فيديو'):t('Photo','صورة');link.append(cap);container.append(link);}
   if(!media.items.length)container.textContent=t('No branch photos yet. Add photos so the AI can analyze the entrance and approach.','لا توجد صور للفرع بعد. أضف صورًا ليحلل الذكاء الاصطناعي المدخل والطريق إليه.');}
  const svc=document.getElementById('bookableServicesStatus');if(svc)svc.textContent=t('Bookable services: ','الخدمات القابلة للحجز: ')+services.items.filter(s=>s.bookingEligible).length+' / '+services.items.length;
 }catch(e){put('branchDescription',e.message);for(const n of document.querySelectorAll('main button'))n.disabled=true;}
})();
