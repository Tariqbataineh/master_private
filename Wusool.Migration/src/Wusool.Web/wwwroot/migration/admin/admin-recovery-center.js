'use strict';

(async () => {
  const host = document.getElementById('recoveryRecords');
  if (!host) return;
  const search = document.getElementById('recoverySearch');
  const filter = document.getElementById('recoveryKind');
  const overview = document.getElementById('recoveryOverview');
  const pager = document.getElementById('recoveryPager');
  const range = document.getElementById('recoveryRange');
  const ar = () => document.documentElement.lang === 'ar';
  const t = (en, arabic) => ar() ? arabic : en;
  const types = {
    organizations: ['Organizations', 'المؤسسات', 'bi-buildings'],
    branches: ['Branches', 'الفروع', 'bi-geo-alt'],
    reviews: ['Reviews', 'المراجعات', 'bi-star'],
  };
  const make = (tag, classes, content) => {
    const element = document.createElement(tag);
    element.className = classes;
    if (content != null) element.textContent = content;
    return element;
  };
  let records = [];
  let page = 1;
  const pageSize = 10;
  let version = 0;

  function render() {
    const columns = [[t('Recoverable items','عناصر قابلة للاستعادة'), records.length, 'bi-database']];
    for (const [kind,[en, arabic, icon]] of Object.entries(types)) columns.push([t(en,arabic),records.filter(row=>row.kind===kind).length,icon]);
    overview.replaceChildren(...columns.map(([label,value,icon])=>{
      const cell=make('div','col-6 col-xl-3');
      const card=make('article','wu-management-stat');
      const glyph=make('i','bi '+icon+' wu-management-stat-icon');
      glyph.setAttribute('aria-hidden','true');
      const copy=make('div','');
      copy.append(make('strong','',value),make('small','',label));
      card.append(glyph,copy); cell.append(card); return cell;
    }));

    const query=search.value.trim().toLocaleLowerCase();
    const matching=records.filter(({kind,item})=>(!filter.value || filter.value===kind) &&
      (!query || String(item.name ?? '').toLocaleLowerCase().includes(query)));
    const pages=Math.max(1,Math.ceil(matching.length/pageSize));
    page=Math.min(page,pages);
    const offset=(page-1)*pageSize;
    const shown=matching.slice(offset,offset+pageSize);
    const frame=make('div','table-responsive');
    const table=make('table','table align-middle');
    const headers=table.createTHead().insertRow();
    for (const heading of [t('Type','النوع'),t('Record','السجل'),t('Status','الحالة'),t('Actions','الإجراءات')]) {
      const cell=make('th','',heading);cell.scope='col';headers.append(cell);
    }
    const rows=table.createTBody();
    for (const {kind,item} of shown) {
      const row=rows.insertRow();
      row.insertCell().textContent=t(...types[kind]);
      row.insertCell().textContent=item.name ?? '—';
      row.insertCell().textContent=item.status;
      const restore=make('button','btn btn-sm btn-outline-primary',t('Restore','استعادة'));
      restore.type='button';
      restore.disabled=item.parentDeleted===true;
      if (restore.disabled) restore.title=t('Restore the parent organization first.','استعد المؤسسة أولاً.');
      restore.onclick=async()=>{
        const reason=await WusoolDialog.prompt(t('Reason for restoring this record. The record will require a separate approval to be published.','سبب استعادة السجل. يتطلب نشره موافقة منفصلة.'));
        if(!reason?.trim())return;
        restore.disabled=true;
        try{
          await WusoolHttp.request('/admin/recovery/'+kind+'/'+encodeURIComponent(item.id),{method:'POST',headers:{'If-Match':'"'+item.version.replaceAll('-','')+'"'},body:{reason:reason.trim()}});
          await load();
        }catch(error){WusoolUI.message(error.message);restore.disabled=false;}
      };
      row.insertCell().append(restore);
    }
    if(!shown.length){
      const cell=rows.insertRow().insertCell();cell.colSpan=4;
      cell.textContent=t('No recoverable records match.','لا توجد سجلات مطابقة قابلة للاستعادة.');
    }
    frame.append(table);host.replaceChildren(frame);
    range.textContent=shown.length?t(`Showing ${offset+1}–${offset+shown.length} of ${matching.length}`,`عرض ${offset+1}–${offset+shown.length} من ${matching.length}`):'';
    pager.replaceChildren();
    for(const [label,target] of [[t('Previous','السابق'),page-1],[t('Next','التالي'),page+1]]){
      const btn=make('button','btn btn-sm btn-outline-secondary',label);
      btn.type='button';btn.disabled=target<1||target>pages;
      btn.onclick=()=>{page=target;render();pager.querySelector('button:not(:disabled)')?.focus();};
      pager.append(btn);
    }
    pager.hidden=pages<=1;
  }

  async function load() {
    const token=++version;
    const groups=await Promise.all(Object.keys(types).map(async kind=>{
      const items=[];
      for(let number=1;number<=100000;number++){
        const response=await WusoolHttp.request('/admin/recovery/'+kind+'?page='+number);
        if(!Array.isArray(response.items))throw Error('Invalid recovery response');
        items.push(...response.items);
        if(items.length>=response.total)return items.map(item=>({kind,item}));
        if(!response.items.length)throw Error('Recovery list changed; reload.');
      }
      throw Error('Recovery list limit exceeded.');
    }));
    if(token!==version)return;
    records=groups.flat();render();
  }
  const reset=()=>{page=1;render();};
  search.addEventListener('input',reset);
  filter.addEventListener('change',reset);
  document.addEventListener('wxi:language',render);
  try{await load();}catch(error){host.textContent=error.message;}
})();
