'use strict';

(() => {
  const text = (en, ar) => document.documentElement.lang === 'ar' ? ar : en;
  const element = (tag, value, className = '') => {
    const node = document.createElement(tag);
    node.className = className;
    node.textContent = value;
    return node;
  };

  async function loadRows(endpoint) {
    const rows = [];
    for (let page = 1; ; page++) {
      const result = await WusoolHttp.request(endpoint + '?page=' + page + '&pageSize=100');
      if (!Array.isArray(result.items) || !Number.isSafeInteger(result.total)) {
        throw new Error(text('Could not load accounts.', 'تعذّر تحميل الحسابات.'));
      }
      rows.push(...result.items);
      if (rows.length >= result.total) return rows;
      if (!result.items.length) throw new Error(text('Refresh to load the latest results.', 'حدّث الصفحة لعرض آخر النتائج.'));
    }
  }

  async function mount(prefix, endpoint, convert) {
    const search = document.getElementById(prefix + 'ImpersonationSearch');
    const list = document.getElementById(prefix + 'ImpersonationList');
    if (!search || !list) return;
    list.setAttribute('aria-live', 'polite');
    list.textContent = text('Loading…', 'جارٍ التحميل…');
    try {
      const rows = (await loadRows(endpoint)).map(convert).filter(Boolean);
      const render = () => {
        const query = search.value.trim().toLocaleLowerCase();
        const matches = rows.filter(row => [row.name, ...row.fields.map(([, value]) => value)]
          .some(value => String(value ?? '').toLocaleLowerCase().includes(query)));
        list.replaceChildren(element('p', text('Results: ', 'النتائج: ') + matches.length, 'text-secondary'));
        for (const row of matches.slice(0, 30)) {
          const details = element('details', '', 'content-card mb-2 p-3');
          details.append(element('summary', row.name));
          const fields = element('dl', '', 'mb-0 mt-3');
          for (const [label, value] of row.fields) {
            const description = element('dd', value ?? '—');
            description.dir = 'auto';
            fields.append(element('dt', label), description);
          }
          details.append(fields);
          list.append(details);
        }
        if (matches.length > 30) list.append(element('p', text('Refine your search to see more matches.', 'ضيّق البحث لعرض المزيد من النتائج.')));
      };
      search.addEventListener('input', render);
      render();
    } catch (error) {
      list.textContent = error.message || text('Could not load accounts.', 'تعذّر تحميل الحسابات.');
    }
  }

  mount('user', '/admin/assignable-accounts', row => row.role === 'User' && ({
    name: row.name || row.email || '—',
    fields: [[text('Email', 'البريد الإلكتروني'), row.email], [text('Role', 'الدور'), row.role]],
  }));
  mount('org', '/admin/organizations', row => ({
    name: row.fields?.name || '—',
    fields: [[text('City', 'المدينة'), row.fields?.city], [text('Status', 'الحالة'), row.status],
      [text('Approval', 'الاعتماد'), row.approvalStatus]],
  }));
})();
