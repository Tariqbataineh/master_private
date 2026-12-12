'use strict';
// Reports & Export: KPI strip, one toolbar, and every distribution as a small table with share bars.
WusoolUI.enqueue(async()=>{
 if(!(await WusoolUI.guard()))return;
 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en,stats=document.getElementById('reportStats');if(!stats)return;
 const make=(tag,cls,value)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(value!=null)n.textContent=value;return n};
 const num=v=>Number(v||0).toLocaleString(ar()?'ar-JO':'en-US');
 const WORDS={active:'نشط',inactive:'غير نشط',pending:'قيد الانتظار',approved:'معتمد',rejected:'مرفوض',suspended:'موقوف',draft:'مسودة',open:'مفتوحة',closed:'مغلقة',resolved:'محلولة',inprogress:'قيد المعالجة',waiting:'بانتظار الرد',completed:'مكتملة',cancelled:'ملغاة',canceled:'ملغاة',confirmed:'مؤكدة',notstarted:'لم تبدأ',visible:'ظاهرة',hidden:'مخفية',flagged:'مُبلّغ عنها',removed:'محذوفة',trial:'تجريبي',paid:'مدفوع',expired:'منتهي',manual:'يدوي',stripe:'بطاقة',cliq:'CliQ',published:'منشور',unpublished:'غير منشور'};
 const word=v=>{const s=String(v??'').trim();if(!s)return '—';const key=s.toLowerCase().replace(/[\s_-]/g,'');if(ar()&&WORDS[key])return WORDS[key];return s.replace(/[-_]/g,' ').replace(/([a-z])([A-Z])/g,'$1 $2').replace(/^./,c=>c.toUpperCase())};
 const sum=list=>list.reduce((n,x)=>n+x.count,0);

 // Toolbar: period + download + status note, above the KPIs.
 const bar=make('section','content-card mb-4 wr-toolbar');bar.dataset.operationalAnalytics='';
 const range=make('select','form-select');range.setAttribute('aria-label',t('Period','الفترة'));for(const days of [7,30,365])range.append(new Option(days===365?t('Last 12 months','آخر 12 شهرًا'):t(`Last ${days} days`,`آخر ${days} يومًا`),days));range.value='30';
 const label=make('label','wr-field');label.append(make('span','',t('Activity period','فترة النشاط')),range);
 const download=make('button','btn btn-outline-primary');download.type='button';download.innerHTML='<i class="bi bi-filetype-csv me-2" aria-hidden="true"></i>';download.append(t('Download report CSV','تنزيل التقرير CSV'));
 const jump=make('a','btn btn-wusool');jump.href='#export';jump.innerHTML='<i class="bi bi-download me-2" aria-hidden="true"></i>';jump.append(t('Export data','تصدير البيانات'));
 const actions=make('div','wr-actions');actions.append(download,jump);
 const status=make('p','wr-note');status.setAttribute('role','status');
 bar.append(label,actions,status);stats.before(bar);
 stats.className='wa-kpis';

 // Extra distribution cards live between the branch/ticket row and the export card.
 const grid=make('div','row g-4 mt-0');const exportCard=document.getElementById('export');(exportCard||stats.parentElement.lastElementChild).before(grid);
 const card=(eyebrow,title)=>{const col=make('div','col-12 col-xl-4');const a=make('article','content-card h-100');a.append(make('p','page-label mb-1',eyebrow),make('h2','h5 fw-bold mb-3',title));const host=make('div');a.append(host);col.append(a);grid.append(col);return host};
 const daily=make('article','content-card mt-4');const dailyHost=make('div');daily.append(make('p','page-label mb-1',t('RECORDED EVENTS','الأحداث المسجلة')),make('h2','h5 fw-bold mb-3',t('Daily activity','النشاط اليومي')),dailyHost);(exportCard||grid).before(daily);
 let data=null,sequence=0,showAllDays=false;

 function table(host,items,labelHead,withDonut=false){
  host.replaceChildren();
  if(!items.length){host.append(make('p','wa-muted mb-0',t('No records yet.','لا توجد سجلات بعد.')));return}
  const total=sum(items)||1,wrap=make('div','table-responsive wa-table-wrap'),tb=make('table','table wa-table wr-dist');
  const hr=tb.createTHead().insertRow();for(const h of [labelHead,t('Count','العدد'),t('Share','النسبة')])hr.append(make('th','',h));
  const body=tb.createTBody();
  for(const item of [...items].sort((a,b)=>b.count-a.count)){const row=body.insertRow();const pct=Math.round(item.count/total*100);
   row.append(make('td','',item.label),make('td','wr-count',num(item.count)));const cell=make('td','wr-share');const meter=make('span','wa-usage-bar');const fill=make('span');fill.style.width=pct+'%';meter.append(fill);cell.append(meter,make('small','',pct+'%'));row.append(cell)}
  wrap.append(tb);
  if (['branchReport','ticketReport'].includes(host.id) || withDonut) {
   const summary=make('div','wu-report-distribution');
   const donut=make('div','wu-report-donut');
   const colors=['#005e56','#00a690','#54dfc6','#93e6dd','#b7ccd4'];
   let offset=0;
   const stops=[...items].sort((a,b)=>b.count-a.count).map((item,index)=>{
     const start=offset;
     offset+=item.count/total*100;
     return `${colors[index%colors.length]} ${start}% ${offset}%`;
   });
   donut.style.background='conic-gradient('+stops.join(',')+')';
   donut.setAttribute('aria-hidden','true');
   donut.append(make('strong','',num(sum(items))));
   summary.append(donut,wrap);host.append(summary);
  }else host.append(wrap)}

 function renderDaily(){
  dailyHost.replaceChildren();if(!data)return;
  const days=[...data.daily].filter(d=>d.auditEvents||d.securityEvents).reverse();
  if(!days.length){dailyHost.append(make('p','wa-muted mb-0',t('No events recorded in this period.','لا توجد أحداث مسجلة في هذه الفترة.')));return}
  const max=Math.max(1,...days.map(d=>d.auditEvents+d.securityEvents)),shown=showAllDays?days:days.slice(0,10);
  const wrap=make('div','table-responsive wa-table-wrap'),tb=make('table','table wa-table wr-dist');const hr=tb.createTHead().insertRow();
  for(const h of [t('Date','التاريخ'),t('Admin & audit','إدارية وتدقيق'),t('Security','أمان'),t('Volume','الحجم')])hr.append(make('th','',h));
  const body=tb.createTBody();for(const d of shown){const row=body.insertRow();const when=new Date(d.date+'T00:00:00Z');
   row.append(make('td','',Number.isNaN(when.getTime())?d.date:when.toLocaleDateString(ar()?'ar-JO':'en-GB',{weekday:'short',day:'numeric',month:'short',timeZone:'UTC'})),make('td','wr-count',num(d.auditEvents)),make('td','wr-count',num(d.securityEvents)));
   const cell=make('td','wr-share');const meter=make('span','wa-usage-bar');const fill=make('span');fill.style.width=Math.round((d.auditEvents+d.securityEvents)/max*100)+'%';meter.append(fill);cell.append(meter);row.append(cell)}
  wrap.append(tb);
  const layout=make('div','wu-report-activity');
  const plot=make('div','wu-report-activity-plot');
  const points=[...shown].reverse(), limit=Math.max(1,...points.flatMap(day=>[day.auditEvents,day.securityEvents]));
  const svg=(name)=>document.createElementNS('http://www.w3.org/2000/svg',name);
  const chart=svg('svg');
  chart.setAttribute('viewBox','0 0 640 250');
  chart.setAttribute('aria-hidden','true');
  for(let tick=0;tick<=4;tick++){
   const y=14+tick*52;
   const guide=svg('line');
   guide.setAttribute('x1','40');guide.setAttribute('x2','630');guide.setAttribute('y1',y);guide.setAttribute('y2',y);
   guide.setAttribute('class','wu-report-chart-guide');chart.append(guide);
   const label=svg('text');label.setAttribute('x','0');label.setAttribute('y',y+4);label.textContent=num(Math.round(limit*(1-tick/4)));chart.append(label);
  }
  for(const [key,tone] of [['auditEvents','audit'],['securityEvents','security']]){
   const coordinates=points.map((day,index)=>[40+index*590/Math.max(1,points.length-1),222-day[key]/limit*208]);
   const path=svg('path'),trail=coordinates.map(([x,y])=>x+','+y).join(' L ');
   const area=svg('path');
   area.setAttribute('d','M '+trail+' L '+coordinates.at(-1)[0]+',222 L 40,222 Z');
   area.setAttribute('class','wu-report-chart-area is-'+tone);
   path.setAttribute('d','M '+trail);
   path.setAttribute('class','wu-report-chart-line is-'+tone);
   chart.append(area,path);
  }
  const dateLabel=(index,x,anchor)=>{
   const label=svg('text');label.setAttribute('x',x);label.setAttribute('y','243');label.setAttribute('text-anchor',anchor);
   label.textContent=new Date(points[index].date+'T00:00:00Z').toLocaleDateString(ar()?'ar-JO':'en-GB',{day:'numeric',month:'short',timeZone:'UTC'});chart.append(label);
  };
  dateLabel(0,40,'start');
  if(points.length>1)dateLabel(points.length-1,630,'end');
  const legend=make('div','wu-report-activity-legend');
  legend.append(make('span','is-audit',t('Admin & audit','إدارية وتدقيق')),make('span','is-security',t('Security','أمان')));
  plot.append(chart,legend);
  layout.append(plot,wrap);dailyHost.append(layout);
  if(days.length>10){const more=make('button','wa-btn-ghost mt-3',showAllDays?t('Show fewer days','عرض أيام أقل'):t(`Show all ${days.length} days`,`عرض كل الأيام (${days.length})`));more.type='button';more.onclick=()=>{showAllDays=!showAllDays;renderDaily()};dailyHost.append(more)}}

 function kpis(r){
  const open=r.support.filter(x=>!['Closed','Resolved'].includes(x.status)),published=r.branches.filter(x=>x.isPublished);
  const items=[['bi-people',t('Users','المستخدمون'),r.users],['bi-building',t('Organizations','الجهات'),sum(r.organizations)],['bi-geo-alt',t('Branches','الفروع'),sum(r.branches),'',t(`${num(sum(published))} published`,`${num(sum(published))} منشور`)],['bi-calendar-check',t('Bookings','الحجوزات'),sum(r.bookings)],['bi-star',t('Reviews','التقييمات'),sum(r.reviews)],['bi-life-preserver',t('Open support cases','حالات دعم مفتوحة'),sum(open),sum(open)?'warn':'ok']];
  stats.replaceChildren(...items.map(([ic,name,value,tone,sub])=>{const c=make('div','wa-kpi'+(tone?' is-'+tone:''));const i=make('span','wa-kpi-icon');i.innerHTML=`<i class="bi ${ic}" aria-hidden="true"></i>`;const b=make('div');b.append(make('strong','',num(value)),make('span','',name));if(sub)b.append(make('small','wr-sub',sub));c.append(i,b);return c}))}

 async function load(){const token=++sequence;download.disabled=true;data=null;status.textContent=t('Loading…','جارٍ التحميل…');try{const r=await WusoolHttp.request('/admin/analytics/operations?days='+range.value);if(token!==sequence)return;data=r;
  kpis(r);
  table(document.getElementById('branchReport'),r.branches.map(x=>({label:word(x.status)+' · '+(x.isPublished?t('Published','منشور'):t('Unpublished','غير منشور')),count:x.count})),t('Status','الحالة'));
  table(document.getElementById('ticketReport'),r.support.map(x=>({label:word(x.status),count:x.count})),t('Status','الحالة'));
  grid.replaceChildren();
  table(card(t('BOOKINGS','الحجوزات'),t('Bookings by stage','الحجوزات حسب المرحلة')),r.bookings.map(x=>({label:word(x.status)+(x.journeyState&&x.journeyState!==x.status?' · '+word(x.journeyState):''),count:x.count})),t('Stage','المرحلة'));
  table(card(t('REVIEWS','التقييمات'),t('Review moderation','إدارة التقييمات')),r.reviews.map(x=>({label:word(x.state),count:x.count})),t('State','الحالة'));
  table(card(t('SUBSCRIPTIONS','الاشتراكات'),t('Subscriptions','الاشتراكات')),r.subscriptions.map(x=>({label:word(x.status)+' · '+word(x.origin),count:x.count})),t('Status · source','الحالة · المصدر'),true);
  renderDaily();
  status.textContent=t('Counts are live from the database. Daily activity covers recorded events only.','الأعداد مباشرة من قاعدة البيانات. النشاط اليومي يشمل الأحداث المسجلة فقط.');download.disabled=false;
 }catch(e){if(token!==sequence)return;stats.replaceChildren();grid.replaceChildren();dailyHost.replaceChildren();for(const id of ['branchReport','ticketReport'])document.getElementById(id)?.replaceChildren();status.textContent=e.message}}
 download.onclick=()=>{if(!data)return;const records=[['scope','date_or_state','metric','count']];for(const day of data.daily){records.push(['recorded-events',day.date,'audit',day.auditEvents],['recorded-events',day.date,'security',day.securityEvents])}for(const [key,items] of Object.entries({organizations:data.organizations,branches:data.branches,support:data.support,bookings:data.bookings,reviews:data.reviews,subscriptions:data.subscriptions}))for(const item of items)records.push(['current-snapshot',Object.entries(item).filter(([k])=>k!=='count').map(([k,v])=>k+':'+v).join(' | '),key,item.count]);const cell=v=>'"'+String(/^[=+@\-\t\r]/.test(String(v))?"'"+v:v).replaceAll('"','""')+'"';const url=URL.createObjectURL(new Blob(['﻿'+records.map(row=>row.map(cell).join(',')).join('\r\n')],{type:'text/csv;charset=utf-8'}));const a=document.createElement('a');a.href=url;a.download='wusool-admin-analytics-'+data.days+'-days.csv';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000)};
 range.onchange=load;await load();
});
