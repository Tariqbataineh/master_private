"use strict";
// System Health: one summary line, then one clear row per service (icon, name, plain status, what was checked).
(async()=>{
 const grid=document.getElementById('healthGrid');if(!grid)return;
 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en;
 const make=(tag,cls,text)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(text!=null)n.textContent=text;return n};
 const ICONS=[[/database|sql connect/i,'bi-database'],[/schema|migration/i,'bi-diagram-3'],[/email|smtp|mail/i,'bi-envelope'],[/stripe|payment|cliq/i,'bi-credit-card'],[/ai|python-vision|model/i,'bi-cpu']];
 const NAMES={'Database connectivity':'الاتصال بقاعدة البيانات','SQL schema':'بنية قاعدة البيانات','Email server':'خادم البريد','Stripe sandbox':'Stripe (تجريبي)','Local AI':'الذكاء الاصطناعي المحلي'};
 const ok=s=>String(s).toLowerCase()==='healthy';
 let busy=false;
 async function load(){
  if(busy)return;busy=true;
  try{
   const started=performance.now();
   const r=await WusoolHttp.request('/admin/portal/health');
   if(!Array.isArray(r.components)||!r.checkedAt)throw Error('Invalid health response');
   const bad=r.components.filter(c=>!ok(c.status)).length;
   const checked=new Date(r.checkedAt),time=Number.isNaN(+checked)?r.checkedAt:checked.toLocaleString(ar()?'ar-JO':'en-GB',{day:'numeric',month:'short',hour:'2-digit',minute:'2-digit',second:'2-digit'});
   const summary=make('div','wh-summary'+(bad?' is-warn':''));
   const si=make('span','wh-summary-icon');si.innerHTML=`<i class="bi ${bad?'bi-exclamation-triangle':'bi-check2-circle'}" aria-hidden="true"></i>`;
   const st=make('div');st.append(make('strong','',bad?t(`${bad} of ${r.components.length} services need attention`,`${bad} من ${r.components.length} خدمات تحتاج متابعة`):t('All systems are working','كل الأنظمة تعمل بشكل طبيعي')),make('span','',t('Last checked ','آخر فحص ')+time));
   const again=make('button','btn btn-outline-primary wh-refresh');again.type='button';again.innerHTML='<i class="bi bi-arrow-clockwise me-2" aria-hidden="true"></i>';again.append(t('Check again','فحص مجددًا'));again.onclick=()=>{again.disabled=true;load()};
   summary.append(si,st,again);
   const list=make('div','wh-list');
   for(const c of r.components){
    const row=make('article','wh-row'+(ok(c.status)?'':' is-warn'));
    const ic=make('span','wh-icon');ic.innerHTML=`<i class="bi ${(ICONS.find(([re])=>re.test(c.name))||[,'bi-hdd-stack'])[1]}" aria-hidden="true"></i>`;
    const text=make('div','wh-text');text.append(make('strong','',ar()&&NAMES[c.name]?NAMES[c.name]:c.name),make('span','',c.message));
    const pill=make('span','wa-pill '+(ok(c.status)?'is-paid':'is-pending'));pill.innerHTML=`<i class="bi ${ok(c.status)?'bi-check-circle-fill':'bi-exclamation-circle-fill'} me-1" aria-hidden="true"></i>`;pill.append(ok(c.status)?t('Working','يعمل'):t('Needs attention','يحتاج متابعة'));
    row.append(ic,text,pill);list.append(row);
   }
   const detail=make('div','wu-health-overview');
   const card=(title,text,info)=>{
     const panel=make('article','content-card');
     panel.append(make('h2','h5 fw-bold',title),make('strong','wu-health-value',text),make('p','mb-0',info));
     detail.append(panel);
     return panel;
   };
   const total=r.components.length, working=total-bad;
   const percent=total?Math.round(working/total*100):0;
   const breakdown=card(t('Service Health','صحة الخدمات'),total?percent+'%':'—',t(`${working} working · ${bad} need attention`,`${working} تعمل · ${bad} تحتاج متابعة`));
   const chart=make('div','wu-report-donut');
   chart.setAttribute('aria-hidden','true');
   chart.style.background=`conic-gradient(#008e79 ${percent}%, #f1ac2b ${percent}% 100%)`;
   breakdown.append(chart);
   card(t('System Status','حالة النظام'),bad?t('Needs attention','يحتاج متابعة'):total?t('Operational','يعمل'):t('Unavailable','غير متاح'),t('Based on the latest service checks.','بناءً على آخر فحص للخدمات.'));
   card(t('Operational Details','التفاصيل التشغيلية'),Math.round(performance.now()-started)+' ms',t('Last checked ','آخر فحص ')+time);
   grid.className='wh-grid';grid.replaceChildren(summary,list,detail);
  }catch(e){WusoolUI.message(e.message);}finally{busy=false;}
 }
 await load();document.addEventListener('wxi:language',load);
})();
