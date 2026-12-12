'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  let pending=null;
  const read=async()=>{const items=[];for(let page=1;page<=100000;page++){const r=await WusoolHttp.request('/admin/announcements?page='+page);if(!Array.isArray(r.items))throw Error('Invalid SQL announcement list');items.push(...r.items);if(items.length>=r.total)return items;if(!r.items.length)throw Error('Announcement list changed; reload');}throw Error('Announcement limit exceeded');};
  const etag=x=>({'If-Match':'"'+x.version.replaceAll('-','')+'"'});
  let announcements = await read();
  const list = document.getElementById('announcementsList');
  const esc = WusoolUI.escape;
  const search = document.getElementById('announcementSearch');
  const status = document.getElementById('announcementStatus');
  const audience = document.getElementById('announcementAudienceFilter');
  const overview = document.getElementById('announcementOverview');
  const footer = document.getElementById('announcementPages');
  let page = 1;
  const pageSize = 5;
  const labels = {live:'Live now',upcoming:'Upcoming',ended:'Ended',disabled:'Disabled'};
  const state = (item, now) => item.enabled === false ? 'disabled' : Date.parse(item.end) <= now ? 'ended' : Date.parse(item.start) > now ? 'upcoming' : 'live';
  const fmt = value => value ? new Date(value).toLocaleString() : '—';
  const render = () => {
    const now = Date.now();
    const query = search.value.trim().toLocaleLowerCase();
    const items = announcements.filter(item => (!status.value || state(item,now)===status.value) &&
      (!audience.value || item.audience===audience.value) &&
      (item.title+' '+item.message).toLocaleLowerCase().includes(query));
    const audiences = [...new Set(announcements.map(item=>item.audience))].filter(Boolean);
    const selectedAudience = audience.value;
    audience.replaceChildren(new Option('All Audiences',''),...audiences.map(value=>new Option(value,value)));
    if (audiences.includes(selectedAudience)) audience.value=selectedAudience;
    const counts = [['Total',announcements.length,'bi-megaphone'],...['live','upcoming','ended'].map((key,index)=>[labels[key],announcements.filter(item=>state(item,now)===key).length,['bi-broadcast','bi-calendar3','bi-archive'][index]])];
    WusoolUI.html(overview, counts.map(([label,count,icon])=>`<div class="col-6 col-xl-3"><article class="wu-management-stat"><i class="bi ${icon} wu-management-stat-icon" aria-hidden="true"></i><div><strong>${count}</strong><small>${label}</small></div></article></div>`).join(''));
    const pages=Math.max(1,Math.ceil(items.length/pageSize));
    page=Math.min(page,pages);
    const offset=(page-1)*pageSize;
    WusoolUI.html(list, items.length ? `<div class="table-responsive"><table class="table align-middle"><thead><tr>${['#','Title','Message (preview)','Audience','Start','End','Status','Actions'].map(label=>`<th scope="col">${label}</th>`).join('')}</tr></thead><tbody>${items.slice(offset,offset+pageSize).map((item,index)=>{
      const current=state(item,now);
      return `<tr><td>${offset+index+1}</td><td><strong>${esc(item.title)}</strong></td><td class="wu-announcement-preview" title="${esc(item.message)}">${esc(item.message)}</td><td>${esc(item.audience)}</td><td>${esc(fmt(item.start))}</td><td>${esc(fmt(item.end))}</td><td><span class="badge ${current==='live'?'badge-soft-success':current==='upcoming'?'badge-soft-warning':'text-bg-secondary'}">${labels[current]}</span></td><td><div class="action-menu"><button type="button" class="btn btn-sm btn-outline-secondary" data-toggle="${esc(item.id)}">${item.enabled===false?'Enable':'Disable'}</button><button type="button" class="btn btn-sm btn-outline-danger" data-delete="${esc(item.id)}">Delete</button></div></td></tr>`;
    }).join('')}</tbody></table></div>` : '<p class="mb-0 py-3">No matching announcements.</p>');
    footer.replaceChildren();
    const count=document.createElement('span');
    count.textContent=items.length?`Showing ${offset+1}–${Math.min(offset+pageSize,items.length)} of ${items.length} announcements`:'';
    const nav=document.createElement('nav');
    nav.className='wu-list-pager';
    nav.setAttribute('aria-label','Announcement pages');
    for(const [label,target] of [['Previous',page-1],['Next',page+1]]){
      const button=document.createElement('button');
      button.type='button';button.className='btn btn-sm btn-outline-secondary';button.textContent=label;
      button.disabled=target<1||target>pages;
      button.onclick=()=>{page=target;render();footer.querySelector('button:not(:disabled)')?.focus();};
      nav.append(button);
    }
    footer.append(count,nav);
  };
  for(const control of [search,status,audience])control.addEventListener(control===search?'input':'change',()=>{page=1;render();});
  WusoolUI.listen(document.getElementById('publishAnnouncement'), 'click', async () => {
    const title = document.getElementById('announcementTitle').value.trim();
    const message = document.getElementById('announcementMessage').value.trim();
    if (!title || !message) {
      WusoolAdmin.toast('Enter title and message.', 'warning');
      return;
    }
    const localDate=id=>{const value=document.getElementById(id).value;return value?new Date(value).toISOString():null;};
    const body={title,message,audience:document.getElementById('announcementAudience').value,start:localDate('announcementStart'),end:localDate('announcementEnd')};const fingerprint=JSON.stringify(body);if(!pending||pending.fingerprint!==fingerprint)pending={id:crypto.randomUUID(),fingerprint};
    const saved=await WusoolHttp.request('/admin/announcements',{method:'POST',headers:{'Idempotency-Key':pending.id},body});if(!saved?.id||!saved.version)throw Error('Announcement persistence unconfirmed');pending=null;announcements=await read();
    document.getElementById('announcementTitle').value = '';
    document.getElementById('announcementMessage').value = '';
    render();
    WusoolAdmin.toast('Announcement published.');
  });
  WusoolUI.listen(list, 'click', async (event) => {
    const toggle = event.target.closest('[data-toggle]');
    const remove = event.target.closest('[data-delete]');
    if (toggle) {
      const item = announcements.find((x) => x.id === toggle.dataset.toggle);
      if (item) {
        await WusoolHttp.request('/admin/announcements/'+item.id,{method:'PATCH',headers:etag(item),body:{enabled:!item.enabled}});announcements=await read();
        render();
      }
    }
    if (remove) {
      const item=announcements.find(x=>x.id===remove.dataset.delete);if(!item)return;if(!await WusoolAdmin.confirm(document.documentElement.lang==='ar'?'حذف الإعلان غير المرتبط بسجل قراءة؟':'Delete announcement without read history?'))return;const result=await WusoolHttp.request('/admin/announcements/'+item.id,{method:'DELETE',headers:etag(item)});if(result.deleted!==true)throw Error('Deletion unconfirmed');announcements=await read();
      render();
    }
  });
  render();
});
