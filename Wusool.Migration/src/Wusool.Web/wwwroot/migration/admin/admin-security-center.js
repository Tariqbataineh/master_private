'use strict';

(async () => {
  const stats = document.getElementById('securityStats');
  const counters = document.getElementById('failedLogins');
  const rows = document.getElementById('securityEventRows');
  const range = document.getElementById('securityEventRange');
  const pager = document.getElementById('securityEventPages');
  if (!stats || !counters || !rows || !range || !pager) return;
  const ar = () => document.documentElement.lang === 'ar';
  const t = (en, arabic) => ar() ? arabic : en;
  const create = (tag, className, text) => {
    const el = document.createElement(tag);
    el.className = className;
    if (text != null) el.textContent = text;
    return el;
  };
  const number = value => Number(value).toLocaleString(ar() ? 'ar-JO' : 'en-JO');
  const pageSize = 10;
  let page = 1;
  let loading = false;
  let data;
  let overview;
  const pages = () => Math.max(1, Math.ceil((data?.total ?? 0) / pageSize));

  function renderOverview() {
    if (!overview) return;
    const metrics = [
      [t('Failed attempts now','المحاولات الفاشلة الآن'),number(overview.currentFailedAttemptCounters),'bi-exclamation-circle'],
      [t('Locked accounts','حسابات مقفلة'),number(overview.lockedAccounts),'bi-lock'],
      [t('Server roles','أدوار الخادم'),overview.roles.join(', ') || '—','bi-shield-check'],
      [t('Audit entries','سجلات التدقيق'),number(overview.auditEntries),'bi-journal-text'],
    ];
    stats.replaceChildren(...metrics.map(([label,value,icon])=>{
      const col=create('div','col-6 col-xl-3');
      const card=create('article','wu-management-stat');
      const glyph=create('i','bi '+icon+' wu-management-stat-icon');
      glyph.setAttribute('aria-hidden','true');
      const copy=create('div','');
      copy.append(create('small','',label),create('strong','',value));
      card.append(glyph,copy);col.append(card);return col;
    }));
    counters.replaceChildren(...overview.failedCounterAccounts.map(account =>
      create('p','admin-feature-row mb-0',(account.email||account.id)+' · '+number(account.accessFailedCount))));
    if (!overview.failedCounterAccounts.length) counters.textContent=t('No current failed-attempt counters.','لا توجد عدادات فشل حالية.');
  }

  function renderEvents() {
    if (!data) return;
    const offset=(page-1)*pageSize;
    const formatter=new Intl.DateTimeFormat(ar()?'ar-JO':'en-JO',{dateStyle:'medium',timeStyle:'short',timeZone:'Asia/Amman'});
    rows.replaceChildren();
    for (const [index,event] of data.items.entries()) {
      const row=rows.insertRow();
      row.insertCell().textContent=number(offset+index+1);
      const label=String(event.event||'—').replaceAll('-',' ');
      const tone=/succeeded/.test(event.event)?'badge-soft-success':/failed|denied|locked/.test(event.event)?'badge-soft-warning':'text-bg-secondary';
      row.insertCell().append(create('span','badge '+tone,label));
      const shortCode=(cell,value,length)=>{
        const full=String(value||'—');
        const code=create('code','',full.length>length ? full.slice(0,length)+'…' : full);
        code.title=full;
        cell.append(code);
      };
      shortCode(row.insertCell(),event.userId,14);
      const date=new Date(event.occurredAt);
      if (Number.isNaN(date.getTime())) row.insertCell().textContent='—';
      else {
        const time=create('time','',formatter.format(date));
        time.dateTime=date.toISOString();
        row.insertCell().append(time);
      }
      shortCode(row.insertCell(),event.correlationId,24);
    }
    if(!data.items.length){
      const cell=rows.insertRow().insertCell();cell.colSpan=5;
      cell.textContent=t('No authentication events recorded.','لا توجد أحداث مصادقة مسجّلة.');
    }
    range.textContent=data.items.length ? t(
      `Showing ${number(offset+1)}–${number(offset+data.items.length)} of ${number(data.total)} events`,
      `عرض ${number(offset+1)}–${number(offset+data.items.length)} من ${number(data.total)} حدث`) : '';
    renderPager();
  }

  function renderPager() {
    const last=pages();
    const button=(label,target,accessibleLabel)=>{
      const control=create('button','btn btn-sm btn-outline-secondary',label);
      control.type='button';
      control.disabled=loading||target<1||target>last;
      control.setAttribute('aria-label',accessibleLabel);
      control.onclick=()=>void loadPage(target,true);
      return control;
    };
    const numbers=[...new Set([1,last,...Array.from({length:5},(_,i)=>Math.max(1,Math.min(page-2,last-4))+i)])]
      .filter(value=>value<=last).sort((a,b)=>a-b);
    const buttons=[button('‹',page-1,t('Previous page','الصفحة السابقة'))];
    let previous=0;
    for(const target of numbers){
      if(previous&&target>previous+1)buttons.push(create('span','px-1','…'));
      const control=button(number(target),target,t(`Page ${number(target)}`,`الصفحة ${number(target)}`));
      if(target===page)control.setAttribute('aria-current','page');
      buttons.push(control);previous=target;
    }
    buttons.push(button('›',page+1,t('Next page','الصفحة التالية')));
    pager.replaceChildren(...buttons);
    pager.hidden=last<=1;
  }

  async function loadPage(target, restoreFocus=false) {
    if(loading||target<1||target>pages())return;
    loading=true;
    rows.setAttribute('aria-busy','true');
    renderPager();
    try{
      const result=await WusoolHttp.request(`/admin/security/events?page=${target}&pageSize=${pageSize}`);
      if(!Array.isArray(result.items)||!Number.isInteger(result.total))throw Error('Invalid security events');
      page=target;data=result;
      renderEvents();
    }catch(error){range.textContent=error.message;}
    finally{
      loading=false;rows.removeAttribute('aria-busy');renderPager();
      if(restoreFocus)pager.querySelector('[aria-current="page"]')?.focus();
    }
  }

  document.addEventListener('wxi:language',()=>{renderOverview();renderEvents();});
  await Promise.all([
    loadPage(1),
    WusoolHttp.request('/admin/security/overview').then(result=>{
      if(!Array.isArray(result.roles)||!Array.isArray(result.failedCounterAccounts))throw Error('Invalid security overview');
      overview=result;renderOverview();
    }).catch(error=>{counters.textContent=error.message;}),
  ]);
})();
