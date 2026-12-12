'use strict';

// Admin audit log: KPIs, search + filters and a paged table.
// The newest 100 entries show at once; older pages load in the background, a few at a time.
// Every value is placed with textContent, so nothing from the server is parsed as HTML.
WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  const container = document.getElementById('auditLogRoot') || document.querySelector('main.main-content > div.container-fluid');
  if (!container) return;

  const root = document.documentElement, ar = () => root.lang === 'ar', t = (en, a) => (ar() ? a : en);
  const make = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; };
  const icon = (name) => { const i = make('i', 'bi ' + name); i.setAttribute('aria-hidden', 'true'); return i; };
  const num = (v) => Number(v || 0).toLocaleString(ar() ? 'ar-JO' : 'en-US');
  const PAGE = 25, BATCH = 100, PARALLEL = 4;
  const state = { page: 1, q: '', action: '', entity: '', period: '' };
  let rows = [], total = 0, loading = true, names = new Map();

  const tone = (action) => {
    const a = String(action || '').toLowerCase();
    if (/delete|remove|revoke|reject|suspend|lock|fail|disable/.test(a)) return 'is-failed';
    if (/create|add|approve|publish|activate|grant|register|enable/.test(a)) return 'is-paid';
    if (/update|save|edit|change|set|patch|move|reschedule/.test(a)) return 'is-pending';
    return '';
  };
  const human = (v) => String(v || '—').replace(/[._-]+/g, ' ').replace(/([a-z])([A-Z])/g, '$1 $2').replace(/^./, (c) => c.toUpperCase());
  const when = (iso) => {
    const d = new Date(iso);
    if (Number.isNaN(+d)) return ['—', ''];
    const sec = (Date.now() - d) / 1000, rtf = new Intl.RelativeTimeFormat(ar() ? 'ar' : 'en', { numeric: 'auto' });
    let rel = t('just now', 'الآن');
    for (const [u, n] of [['year', 31536000], ['month', 2592000], ['week', 604800], ['day', 86400], ['hour', 3600], ['minute', 60]]) if (Math.abs(sec) >= n) { rel = rtf.format(-Math.round(sec / n), u); break; }
    return [d.toLocaleString(ar() ? 'ar-JO' : 'en-GB', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }), rel];
  };
  const actorName = (id) => names.get(id) || (/^[0-9a-f-]{20,}$/i.test(id || '') ? t('Account ', 'حساب ') + id.slice(0, 8) : id || t('System', 'النظام'));
  const map = (x) => ({ actorId: String(x.actorId ?? ''), action: String(x.action ?? ''), entityType: String(x.entityType ?? ''), entityId: String(x.entityId ?? ''), timestamp: x.timestamp });

  // ---- Layout (built once) ----
  const kpiStrip = make('div', 'wa-kpis');
  const card = make('article', 'content-card');
  const bar = make('div', 'wa-list-bar wal-bar');
  const search = make('input', 'form-control'); search.type = 'search'; search.placeholder = t('Search by person, action, entity or ID…', 'ابحث بالشخص أو الإجراء أو الكيان أو المعرّف…'); search.setAttribute('aria-label', t('Search audit log', 'بحث في السجل'));
  const actionSel = make('select', 'form-select'); actionSel.setAttribute('aria-label', t('Action', 'الإجراء'));
  const entitySel = make('select', 'form-select'); entitySel.setAttribute('aria-label', t('Entity', 'الكيان'));
  const periodSel = make('select', 'form-select'); periodSel.setAttribute('aria-label', t('Period', 'الفترة'));
  for (const [v, l] of [['', t('Any time', 'أي وقت')], ['1', t('Today', 'اليوم')], ['7', t('Last 7 days', 'آخر 7 أيام')], ['30', t('Last 30 days', 'آخر 30 يومًا')]]) periodSel.append(new Option(l, v));
  const count = make('span', 'wa-list-count');
  bar.append(search, actionSel, entitySel, periodSel, count);
  const note = make('p', 'wal-note'); note.setAttribute('role', 'status');
  const wrap = make('div', 'table-responsive wa-table-wrap');
  const table = make('table', 'table wa-table wal-table');
  const head = table.createTHead().insertRow();
  for (const h of [t('Person', 'الشخص'), t('Action', 'الإجراء'), t('Entity', 'الكيان'), t('Reference', 'المرجع'), t('Time', 'الوقت')]) head.append(make('th', '', h));
  const body = table.createTBody();
  wrap.append(table);
  const pager = make('nav', 'wa-pager'); pager.setAttribute('aria-label', t('Pages', 'الصفحات'));
  card.append(bar, note, wrap, pager);
  container.replaceChildren(kpiStrip, card);

  const fillOptions = (select, key, allLabel) => {
    const current = select.value, values = [...new Set(rows.map((r) => r[key]).filter(Boolean))].sort();
    const sig = values.join('|'); if (select.dataset.sig === sig) return; select.dataset.sig = sig;
    select.replaceChildren(new Option(allLabel, ''), ...values.map((v) => new Option(human(v), v)));
    select.value = values.includes(current) ? current : '';
  };

  function kpis() {
    const today = new Date().toDateString(), week = Date.now() - 7 * 86400000;
    const items = [
      ['bi-journal-text', t('Total entries', 'إجمالي السجلات'), total || rows.length],
      ['bi-calendar-day', t('Today', 'اليوم'), rows.filter((r) => new Date(r.timestamp).toDateString() === today).length, 'ok'],
      ['bi-calendar-week', t('Last 7 days', 'آخر 7 أيام'), rows.filter((r) => +new Date(r.timestamp) >= week).length],
      ['bi-people', t('People', 'الأشخاص'), new Set(rows.map((r) => r.actorId)).size]
    ];
    kpiStrip.replaceChildren(...items.map(([ic, label, value, tn]) => { const c = make('div', 'wa-kpi' + (tn ? ' is-' + tn : '')); const i = make('span', 'wa-kpi-icon'); i.append(icon(ic)); const b = make('div'); b.append(make('strong', '', num(value)), make('span', '', label)); c.append(i, b); return c; }));
  }

  function render() {
    fillOptions(actionSel, 'action', t('All actions', 'كل الإجراءات'));
    fillOptions(entitySel, 'entityType', t('All entities', 'كل الكيانات'));
    kpis();
    const q = state.q.trim().toLowerCase(), since = state.period === '1' ? new Date(new Date().toDateString()).getTime() : state.period ? Date.now() - Number(state.period) * 86400000 : 0;
    const shown = rows.filter((r) => (!state.action || r.action === state.action) && (!state.entity || r.entityType === state.entity)
      && (!since || +new Date(r.timestamp) >= since)
      && (!q || [actorName(r.actorId), r.actorId, r.action, r.entityType, r.entityId].join(' ').toLowerCase().includes(q)));
    const pages = Math.max(1, Math.ceil(shown.length / PAGE));
    state.page = Math.min(Math.max(state.page, 1), pages);
    count.textContent = t(`${num(shown.length)} entries`, `${num(shown.length)} سجل`);
    note.textContent = loading ? t(`Loaded ${num(rows.length)} of ${num(total)} — older entries are still loading.`, `تم تحميل ${num(rows.length)} من ${num(total)} — يتم تحميل السجلات الأقدم.`) : '';
    note.hidden = !loading;
    body.replaceChildren();
    for (const r of shown.slice((state.page - 1) * PAGE, state.page * PAGE)) {
      const tr = body.insertRow();
      const person = make('td'); const who = make('div', 'wal-person'); const name = actorName(r.actorId);
      const av = make('span', 'wa-avatar', [...name].find((c) => /\S/.test(c))?.toUpperCase() || '?'); av.setAttribute('aria-hidden', 'true'); av.dataset.noTranslate = ''; av.setAttribute('translate', 'no');
      const nm = make('span', '', name); nm.dir = 'auto'; nm.title = r.actorId; who.append(av, nm); person.append(who);
      const action = make('td'); action.append(make('span', 'wa-pill ' + tone(r.action), human(r.action)));
      const entity = make('td', '', human(r.entityType));
      const ref = make('td'); if (r.entityId) { const code = make('span', 'wa-code', r.entityId.length > 13 ? r.entityId.slice(0, 12) + '…' : r.entityId); code.title = r.entityId; ref.append(code); } else ref.textContent = '—';
      const [date, rel] = when(r.timestamp); const time = make('td'); const tw = make('div', 'wal-when'); tw.append(make('strong', '', date), make('small', '', rel)); time.append(tw);
      tr.append(person, action, entity, ref, time);
    }
    if (!shown.length) { const tr = body.insertRow(); const td = make('td', 'wa-empty', rows.length ? t('No entries match these filters.', 'لا توجد سجلات مطابقة.') : loading ? t('Loading…', 'جارٍ التحميل…') : t('No audit entries yet.', 'لا توجد سجلات بعد.')); td.colSpan = 5; tr.append(td); }
    // Pager
    pager.replaceChildren();
    const go = (p) => { state.page = p; render(); card.scrollIntoView({ block: 'start', behavior: 'smooth' }); };
    const btn = (label, p, disabled, current) => { const b = make('button', 'wa-page' + (current ? ' is-current' : ''), label); b.type = 'button'; b.disabled = disabled; if (current) b.setAttribute('aria-current', 'page'); b.addEventListener('click', () => go(p)); return b; };
    pager.append(btn(t('‹ Prev', '‹ السابق'), state.page - 1, state.page <= 1));
    const nums = new Set([1, pages, state.page - 1, state.page, state.page + 1].filter((p) => p >= 1 && p <= pages));
    let last = 0; for (const p of [...nums].sort((a, b) => a - b)) { if (p - last > 1) pager.append(make('span', 'wa-gap', '…')); pager.append(btn(String(p), p, false, p === state.page)); last = p; }
    pager.append(btn(t('Next ›', 'التالي ›'), state.page + 1, state.page >= pages));
  }

  search.addEventListener('input', () => { state.q = search.value; state.page = 1; render(); });
  actionSel.addEventListener('change', () => { state.action = actionSel.value; state.page = 1; render(); });
  entitySel.addEventListener('change', () => { state.entity = entitySel.value; state.page = 1; render(); });
  periodSel.addEventListener('change', () => { state.period = periodSel.value; state.page = 1; render(); });

  const fetchPage = (p) => WusoolHttp.request('/audit?page=' + p + '&pageSize=' + BATCH);
  render();
  // Readable names for the people in the log (best effort: first 100 accounts).
  WusoolHttp.request('/admin/accounts?page=1').then((r) => { for (const a of r?.items || r?.accounts || []) names.set(String(a.id), a.profile?.name || a.email || a.id); render(); }).catch(() => {});
  try {
    const first = await fetchPage(1);
    total = first?.total || 0; rows = (first?.items || []).map(map);
    const pages = Math.ceil(total / BATCH);
    render();
    for (let p = 2; p <= pages; p += PARALLEL) {
      const batch = await Promise.all(Array.from({ length: Math.min(PARALLEL, pages - p + 1) }, (_, i) => fetchPage(p + i)));
      for (const r of batch) rows.push(...(r?.items || []).map(map));
      render();
    }
  } catch (e) {
    note.hidden = false; note.textContent = e.message;
  }
  loading = false;
  render();
  new MutationObserver(render).observe(root, { attributes: true, attributeFilter: ['lang'] });
});
