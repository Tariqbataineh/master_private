'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  let pending=null;
  const read=async()=>{const items=[];for(let page=1;page<=100000;page++){const r=await WusoolHttp.request('/admin/announcements?page='+page);if(!Array.isArray(r.items))throw Error('Invalid SQL announcement list');items.push(...r.items);if(items.length>=r.total)return items;if(!r.items.length)throw Error('Announcement list changed; reload');}throw Error('Announcement limit exceeded');};
  const etag=x=>({'If-Match':'"'+x.version.replaceAll('-','')+'"'});
  let announcements = await read();
  const list = document.getElementById('announcementsList');
  const render = () => {
    WusoolUI.html(
      list,
      announcements.length
        ? announcements
            .map(
              (item) => `
            <div class="admin-list-item">
                <span class="item-icon">
                    <i class="bi bi-megaphone"></i>
                </span>

                <div class="flex-grow-1">
                    <div class="d-flex flex-wrap gap-2 align-items-center">
                        <strong>${WusoolUI.escape(item.title)}</strong>

                        <span class="badge text-bg-light border">
                            ${WusoolUI.escape(item.audience)}
                        </span>

                        <span class="badge ${item.enabled !== false ? 'badge-soft-success' : 'badge-soft-danger'}">
                            ${item.enabled !== false ? 'Enabled' : 'Disabled'}
                        </span>
                    </div>

                    <p class="text-secondary mb-1 mt-2">
                        ${WusoolUI.escape(item.message)}
                    </p>

                    <small class="text-secondary">
                        ${WusoolUI.escape(item.start || 'Now')} → ${WusoolUI.escape(item.end || 'No end date')}
                    </small>
                </div>

                <div class="d-flex flex-column gap-2">
                    <button class="btn btn-sm btn-outline-warning" data-toggle="${WusoolUI.escape(item.id)}">
                        ${item.enabled !== false ? 'Disable' : 'Enable'}
                    </button>

                    <button class="btn btn-sm btn-outline-danger" data-delete="${WusoolUI.escape(item.id)}">
                        Delete
                    </button>
                </div>
            </div>
        `,
            )
            .join('')
        : `
            <div class="text-center py-5 text-secondary">
                No announcements yet.
            </div>
        `,
    );
  };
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
