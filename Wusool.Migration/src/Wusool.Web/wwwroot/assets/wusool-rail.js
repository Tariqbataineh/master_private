/* Wusool rail sidebar (Admin + Organization).
   Turns the shared sidebar into a slim icon rail that expands on hover (styles: wusool-rail.css).
   Only re-arranges existing nodes — every id, link and listener the sidebar scripts rely on is kept. */
(() => {
  'use strict';
  const SELECTOR = '#adminSidebar,#organizationSidebar';

  function wrapLabels(aside) {
    aside.querySelectorAll('.nav-link,.sidebar-link').forEach((link) => {
      if (link.classList.contains('wr-logout')) return;
      for (const node of [...link.childNodes]) {
        if (node.nodeType === Node.TEXT_NODE && node.textContent.trim()) {
          const span = document.createElement('span');
          span.textContent = node.textContent.trim();
          node.replaceWith(span);
        }
      }
      const label = [...link.children].find((el) => el.tagName === 'SPAN' && !el.classList.contains('badge'));
      if (label) label.classList.add('wr-label');
    });
  }

  function adminFooter(aside) {
    const card = aside.querySelector('.sidebar-account');
    if (!card) return;
    card.classList.add('wr-foot');
    card.classList.remove('p-3');
    card.parentElement?.classList.add('wr-foot-wrap');
    const me = card.querySelector(':scope > .d-flex');
    if (me) {
      me.classList.add('wr-me');
      me.classList.remove('gap-3');
      const avatar = me.querySelector('.account-avatar');
      if (avatar) avatar.classList.add('wr-avatar');
      const text = me.querySelector('.flex-grow-1');
      if (text) text.classList.add('wr-me-text');
    }
    const logout = card.querySelector('#adminLogoutButton');
    if (logout) {
      logout.className = 'wr-logout';
      for (const node of [...logout.childNodes]) {
        if (node.nodeType === Node.TEXT_NODE && node.textContent.trim()) {
          const span = document.createElement('span');
          span.textContent = node.textContent.trim();
          span.className = 'wr-label';
          node.replaceWith(span);
        }
      }
      logout.querySelector('i')?.classList.remove('me-2');
    }
  }

  function organizationFooter(aside) {
    const foot = aside.querySelector('.sidebar-footer');
    if (!foot) return;
    foot.classList.add('wr-foot');
    const profile = aside.querySelector('.sidebar-organization');
    if (profile) {
      profile.classList.add('wr-me');
      profile.querySelector('.sidebar-avatar')?.classList.add('wr-avatar');
      profile.querySelector('.sidebar-organization-details')?.classList.add('wr-me-text');
      foot.append(profile);
    }
    const logout = foot.querySelector('#logoutButton');
    if (logout) {
      logout.classList.remove('sidebar-link');
      logout.classList.add('wr-logout');
      foot.append(logout);
    }
  }

  // Same light/dark button as the organization rail, for the admin rail.
  function adminThemeButton(aside) {
    const nav = aside.querySelector('.sidebar-navigation') || aside.querySelector('nav');
    if (!nav || aside.querySelector('.wo-theme-switch')) return;
    const root = document.documentElement, ar = () => root.lang === 'ar';
    const mode = () => root.dataset.wusoolColorMode === 'dark' ? 'dark' : 'light';
    const button = document.createElement('button');
    button.type = 'button'; button.className = 'wo-theme-switch';
    const render = () => {
      const dark = mode() === 'dark';
      const label = dark ? (ar() ? 'الوضع الفاتح' : 'Light mode') : (ar() ? 'الوضع الداكن' : 'Dark mode');
      const i = document.createElement('i'); i.className = 'bi ' + (dark ? 'bi-sun' : 'bi-moon-stars'); i.setAttribute('aria-hidden', 'true');
      const span = document.createElement('span'); span.className = 'wr-label'; span.textContent = label;
      button.setAttribute('aria-label', label); button.title = label; button.replaceChildren(i, span);
    };
    button.addEventListener('click', () => {
      const next = mode() === 'dark' ? 'light' : 'dark';
      Promise.resolve(window.WusoolTheme?.set ? window.WusoolTheme.set(next, button) : null).catch(() => {}).finally(render);
    });
    new MutationObserver(render).observe(root, { attributes: true, attributeFilter: ['lang', 'data-wusool-color-mode'] });
    render();
    const more = nav.querySelector('.wu-dashboard-more');
    if (more) more.querySelector('summary').after(button); else nav.prepend(button);
  }

  function enhance(aside) {
    if (!aside || aside.dataset.wrReady) return;
    aside.dataset.wrReady = '1';
    aside.classList.add('wr-rail');
    if (aside.id === 'adminSidebar') adminFooter(aside); else organizationFooter(aside);
    wrapLabels(aside);
    if (aside.id === 'adminSidebar') adminThemeButton(aside);
    // A tap or click on a link closes the rail immediately on desktop instead of waiting for mouse-out.
    aside.addEventListener('click', (event) => {
      if (event.target.closest('a[href]') && document.activeElement instanceof HTMLElement) document.activeElement.blur();
    });
  }

  // Solid icon set for both rails, and a common link class for styling.
  const SOLID = { 'bi-grid': 'bi-grid-1x2-fill', 'bi-speedometer2': 'bi-speedometer', 'bi-building': 'bi-building-fill', 'bi-buildings': 'bi-buildings-fill', 'bi-images': 'bi-image-fill', 'bi-ticket-perforated': 'bi-ticket-perforated-fill', 'bi-clock-history': 'bi-clock-fill', 'bi-star': 'bi-star-fill', 'bi-journal-text': 'bi-file-earmark-text-fill', 'bi-credit-card': 'bi-credit-card-fill', 'bi-gear': 'bi-gear-fill', 'bi-question-circle': 'bi-question-circle-fill', 'bi-briefcase': 'bi-briefcase-fill', 'bi-camera-video': 'bi-camera-video-fill', 'bi-bell': 'bi-bell-fill', 'bi-people': 'bi-people-fill', 'bi-person': 'bi-person-fill', 'bi-geo-alt': 'bi-geo-alt-fill', 'bi-house': 'bi-house-fill', 'bi-shield-check': 'bi-shield-fill-check', 'bi-megaphone': 'bi-megaphone-fill', 'bi-chat-dots': 'bi-chat-dots-fill', 'bi-bar-chart': 'bi-bar-chart-fill', 'bi-graph-up': 'bi-graph-up-arrow', 'bi-calendar-check': 'bi-calendar-check-fill', 'bi-file-earmark-text': 'bi-file-earmark-text-fill', 'bi-envelope': 'bi-envelope-fill', 'bi-robot': 'bi-robot', 'bi-flag': 'bi-flag-fill', 'bi-tags': 'bi-tags-fill', 'bi-folder': 'bi-folder-fill' };
  function solid(aside) {
    for (const a of aside.querySelectorAll('a[href]')) {
      const i = a.querySelector(':scope > i.bi'); if (!i) continue;
      a.classList.add('wr-link');
      if (aside.querySelector('.wu-dashboard-more')) continue;
      for (const [from, to] of Object.entries(SOLID)) if (i.classList.contains(from)) { i.classList.replace(from, to); break; }
    }
  }
  function scan() { document.querySelectorAll(SELECTOR).forEach(enhance); document.querySelectorAll('.wr-rail').forEach(solid); }
  scan();
  // Sidebars are fetched and injected after load; labels can also be re-rendered on language change.
  let queued = false;
  new MutationObserver(() => {
    if (queued) return;
    queued = true;
    requestAnimationFrame(() => {
      queued = false;
      scan();
      document.querySelectorAll('.wr-rail').forEach(wrapLabels);
    });
  }).observe(document.documentElement, { childList: true, subtree: true });
})();

// ===== Admin pages: tidy row actions, one language per page =====
(() => {
  if (!/\/admin\/html\//.test((window.WusoolPagePath || location.pathname)) || /admin-login\.html$/.test((window.WusoolPagePath || location.pathname))) return;
  const root = document.documentElement, ar = () => root.lang === 'ar', t = (en, a) => (ar() ? a : en);
  const make = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; };

  // --- Row actions: up to two main buttons visible, the rest in a "More" menu --------------
  const ICONS = [
    [/delete|حذف|remove|إزالة/i, 'bi-trash3', 'danger'],
    [/suspend|تعليق|lock|قفل|disable|تعطيل|deactivate/i, 'bi-slash-circle', 'danger'],
    [/unlock|فتح|enable|تفعيل|activate|reactivate/i, 'bi-check-circle', ''],
    [/^\s*(cancel|إلغاء)/i, 'bi-x-circle', 'danger'],
    [/hide|إخفاء/i, 'bi-eye-slash', ''],
    [/show|إظهار|publish|نشر/i, 'bi-eye', ''],
    [/view|عرض|details|تفاصيل|open/i, 'bi-box-arrow-up-right', ''],
    [/edit|تعديل/i, 'bi-pencil-square', ''],
    [/hours|ساعات|دوام/i, 'bi-clock', ''],
    [/invitation|دعوة|resend|إعادة إرسال/i, 'bi-envelope-paper', ''],
    [/sessions|الجلسات|sign out|خروج/i, 'bi-box-arrow-right', ''],
    [/role|دور/i, 'bi-person-gear', ''],
    [/track|تتبع|map|خريطة/i, 'bi-geo-alt', ''],
    [/reschedule|جدولة/i, 'bi-calendar2-week', ''],
    [/moderate|إشراف|review|مراجعة/i, 'bi-shield-check', ''],
    [/approve|اعتماد|قبول/i, 'bi-patch-check', '']
  ];
  const kind = (b) => { const text = b.textContent.trim(); for (const [re, icon, tone] of ICONS) if (re.test(text)) return { icon, tone }; return { icon: 'bi-dot', tone: '' }; };
  const PRIMARY = /^(view|عرض|edit|تعديل|moderate|reschedule|إعادة الجدولة|track visit|approve|اعتماد)/i;
  let openMenu = null;
  const closeMenu = () => { if (!openMenu) return; openMenu.panel.hidden = true; openMenu.toggle.setAttribute('aria-expanded', 'false'); openMenu = null; };
  document.addEventListener('click', (e) => { if (openMenu && !openMenu.wrap.contains(e.target)) closeMenu(); }, true);
  document.addEventListener('keydown', (e) => { if (e.key === 'Escape' && openMenu) { const tg = openMenu.toggle; closeMenu(); tg.focus(); } });
  window.addEventListener('scroll', closeMenu, true);
  window.addEventListener('resize', closeMenu);

  function tidy(cell) {
    const buttons = [...cell.querySelectorAll(':scope button, :scope a.btn, :scope .action-menu > button, :scope .action-menu > a.btn, :scope .d-flex > button')].filter((b) => !b.closest('.wa-menu'));
    if (buttons.length < 3 || cell.dataset.waDone === String(buttons.length)) return;
    cell.dataset.waDone = String(buttons.length);
    for (const b of buttons) { const k = kind(b); if (!b.querySelector('i.bi')) { const i = make('i', 'bi ' + k.icon); i.setAttribute('aria-hidden', 'true'); b.prepend(i); } }
    const enabled = buttons.filter((b) => !b.disabled);
    const visible = enabled.filter((b) => PRIMARY.test(b.textContent.trim()) && kind(b).tone !== 'danger').slice(0, 2);
    if (!visible.length && enabled.length) visible.push(enabled.find((b) => kind(b).tone !== 'danger') || enabled[0]);
    // Disabled "… unavailable" buttons carry no action: keep them out of the menu.
    for (const b of buttons) if (b.disabled && !visible.includes(b)) b.hidden = true;
    const rest = buttons.filter((b) => !visible.includes(b) && !b.hidden);
    const bar = make('div', 'wa-actions');
    for (const b of visible) { b.classList.add('wa-btn'); bar.append(b); }
    if (rest.length) {
      const wrap = make('div', 'wa-menu');
      const toggle = make('button', 'wa-more'); toggle.type = 'button';
      toggle.setAttribute('aria-haspopup', 'menu'); toggle.setAttribute('aria-expanded', 'false');
      const ti = make('i', 'bi bi-three-dots'); ti.setAttribute('aria-hidden', 'true'); toggle.append(ti, make('span', 'wa-sr', t('More actions', 'إجراءات أخرى')));
      toggle.title = t('More actions', 'إجراءات أخرى');
      const panel = make('div', 'wa-panel'); panel.setAttribute('role', 'menu'); panel.hidden = true;
      const safe = rest.filter((b) => kind(b).tone !== 'danger'), danger = rest.filter((b) => kind(b).tone === 'danger');
      for (const b of safe) { b.classList.add('wa-item'); b.setAttribute('role', 'menuitem'); panel.append(b); }
      if (safe.length && danger.length) panel.append(make('div', 'wa-sep'));
      for (const b of danger) { b.classList.add('wa-item', 'is-danger'); b.setAttribute('role', 'menuitem'); panel.append(b); }
      panel.addEventListener('click', (e) => { if (e.target.closest('button, a')) setTimeout(closeMenu, 0); });
      toggle.addEventListener('click', (e) => {
        e.stopPropagation();
        if (openMenu?.panel === panel) { closeMenu(); return; }
        closeMenu();
        panel.hidden = false; toggle.setAttribute('aria-expanded', 'true');
        const r = toggle.getBoundingClientRect(), w = panel.offsetWidth, h = panel.offsetHeight;
        const left = Math.min(innerWidth - w - 8, ar() ? Math.max(8, r.left) : Math.max(8, r.right - w));
        const top = r.bottom + 6 + h > innerHeight ? Math.max(8, r.top - h - 6) : r.bottom + 6;
        panel.style.left = left + 'px'; panel.style.top = top + 'px';
        // Re-measure once laid out at its final position and keep it fully on screen.
        const fit = () => { const b = panel.getBoundingClientRect(); if (b.right > innerWidth - 8) panel.style.left = Math.max(8, innerWidth - b.width - 8) + 'px'; if (b.left < 8) panel.style.left = '8px'; if (b.bottom > innerHeight - 8) panel.style.top = Math.max(8, r.top - b.height - 6) + 'px'; };
        fit(); requestAnimationFrame(fit);
        openMenu = { wrap, panel, toggle };
        panel.querySelector('button:not(:disabled), a')?.focus({ preventScroll: true });
      });
      wrap.append(toggle, panel); bar.append(wrap);
    }
    // Keep the cell's original containers (event delegation stays on the table).
    const host = cell.querySelector('.action-menu, .d-flex') || cell;
    host.prepend(bar);
    for (const n of [...host.children]) if (n !== bar && n.matches?.('br')) n.remove();
  }

  // --- One language per page: "English / عربي" pairs show only the current language ---------
  const AR = /[؀-ۿ]/, LAT = /[A-Za-z]/;
  const originals = new WeakMap();
  const pick = (text) => {
    // "English / عربي" or "English / عربي: value" (a trailing value is kept as-is).
    const m = text.match(/^(\s*)([^/:]+?)\s+\/\s+([^/:]+?)((?:\s*:.*)?\s*)$/s);
    if (!m) return null;
    const [, lead, a, b, trail] = m;
    const aAr = AR.test(a) && !LAT.test(a), bAr = AR.test(b) && !LAT.test(b), aEn = LAT.test(a) && !AR.test(a), bEn = LAT.test(b) && !AR.test(b);
    if (aEn && bAr) return lead + (ar() ? b : a) + trail;
    if (aAr && bEn) return lead + (ar() ? a : b) + trail;
    return null;
  };
  function monolingual(scope) {
    const walker = document.createTreeWalker(scope, NodeFilter.SHOW_TEXT, { acceptNode: (n) => (n.parentElement?.closest('script,style,textarea,[contenteditable],[data-user-content]') ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT) });
    const nodes = []; while (walker.nextNode()) nodes.push(walker.currentNode);
    for (const n of nodes) {
      const source = originals.get(n) ?? n.nodeValue;
      const out = pick(source);
      if (out == null) continue;
      originals.set(n, source);
      if (n.nodeValue !== out) n.nodeValue = out;
    }
    for (const el of scope.querySelectorAll('[placeholder],[aria-label],[title]')) {
      for (const attr of ['placeholder', 'aria-label', 'title']) {
        if (!el.hasAttribute(attr)) continue;
        const key = 'waOrig' + attr.replace(/-./g, (s) => s[1].toUpperCase());
        const source = el.dataset[key] ?? el.getAttribute(attr);
        const out = pick(source); if (out == null) continue;
        el.dataset[key] = source; if (el.getAttribute(attr) !== out) el.setAttribute(attr, out);
      }
    }
  }

  let queued = false;
  const run = () => {
    queued = false;
    const main = document.querySelector('main'); if (!main) return;
    for (const cell of main.querySelectorAll('table tbody td:last-child, table tbody td.actions, .table tbody td:last-child')) tidy(cell);
    monolingual(main);
    for (const d of document.querySelectorAll('dialog[open], .modal.show')) monolingual(d);
  };
  const schedule = () => { if (!queued) { queued = true; requestAnimationFrame(run); } };
  const observer = new MutationObserver(schedule);
  const start = () => { schedule(); observer.observe(document.body, { childList: true, subtree: true, characterData: true }); new MutationObserver(() => { for (const c of document.querySelectorAll('[data-wa-done]')) delete c.dataset.waDone; schedule(); }).observe(root, { attributes: true, attributeFilter: ['lang'] }); };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();

// ===== Admin pages: page-specific presentation (data and handlers untouched) =====
(() => {
  if (!/\/admin\/html\//.test((window.WusoolPagePath || location.pathname))) return;
  const page = (window.WusoolPagePath || location.pathname).split('/').pop();
  const root = document.documentElement, ar = () => root.lang === 'ar', t = (en, a) => (ar() ? a : en);
  const make = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; };
  const icon = (name) => { const i = make('i', 'bi ' + name); i.setAttribute('aria-hidden', 'true'); return i; };
  const fmtDate = (v) => { const d = new Date(v); return Number.isNaN(d.getTime()) ? v : d.toLocaleDateString(ar() ? 'ar-JO' : 'en-GB', { day: 'numeric', month: 'short', year: 'numeric' }); };

  // KPI strip built from counts already on the page.
  function kpis(host, items) {
    let strip = host.querySelector(':scope > .wa-kpis');
    const key = JSON.stringify(items) + root.lang;
    if (strip?.dataset.key === key) return;
    if (!strip) { strip = make('div', 'wa-kpis'); host.prepend(strip); }
    strip.dataset.key = key;
    strip.replaceChildren(...items.map(([ic, label, value, tone]) => { const c = make('div', 'wa-kpi' + (tone ? ' is-' + tone : '')); const i = make('span', 'wa-kpi-icon'); i.append(icon(ic)); const b = make('div'); b.append(make('strong', '', String(value)), make('span', '', label)); c.append(i, b); return c; }));
  }

  function subscriptions() {
    const table = document.querySelector('main table'); if (!table) return;
    for (const tr of table.querySelectorAll('tbody tr')) {
      const cell = tr.children[3]; if (!cell || cell.dataset.waBar || cell.querySelector(".wu-branch-capacity")) continue;
      const limit = parseInt(cell.firstChild?.textContent, 10);
      const small = cell.querySelector('small'); const used = parseInt((small?.textContent.match(/(\d+)/) || [])[1], 10);
      if (!Number.isFinite(limit)) continue;
      cell.dataset.waBar = '1';
      const pct = Number.isFinite(used) && limit ? Math.min(100, Math.round(used / limit * 100)) : 0;
      const box = make('div', 'wa-usage');
      const top = make('div', 'wa-usage-top'); top.append(make('strong', '', (Number.isFinite(used) ? used : '—') + ' / ' + limit), make('span', '', t('branches', 'فرع')));
      const bar = make('div', 'wa-usage-bar' + (pct >= 90 ? ' is-full' : '')); const fill = make('span'); fill.style.width = pct + '%'; bar.append(fill);
      box.append(top, bar);
      if (small) { small.classList.add('wa-usage-meta'); box.append(small); }
      cell.firstChild?.remove(); cell.prepend(box);
      const end = tr.children[5]; if (end && /^\d{4}-\d{2}-\d{2}T/.test(end.textContent.trim())) end.textContent = fmtDate(end.textContent.trim());
    }
    // Payment ledger: rows of "number · org · amount · currency · state" become a table.
    const h = [...document.querySelectorAll('main h2')].find((x) => x.dataset.waLedgerTitle || /ledger|الفواتير|المدفوعات/i.test(x.textContent));
    const sec = h?.parentElement; const list = sec?.querySelector(':scope > div');
    if (!list) return;
    h.dataset.waLedgerTitle = '1'; h.textContent = t('Invoices & payments', 'الفواتير والمدفوعات');
    const count = list.querySelectorAll(':scope > article').length;
    if (!count || list.dataset.waLedger === String(count)) return;
    list.dataset.waLedger = String(count);
    list.querySelector(':scope > .wa-ledger')?.remove();
    const note = sec.querySelector(':scope > p'); if (note) note.classList.add('wa-muted');
    const rows = [...list.querySelectorAll(':scope > article')];
    if (!rows.length) return;
    const wrap = make('div', 'wa-ledger');
    const head = make('div', 'wa-ledger-row is-head'); for (const c of [t('Invoice', 'الفاتورة'), t('Organization', 'المؤسسة'), t('Method', 'الطريقة'), t('Amount', 'المبلغ'), t('Status', 'الحالة'), '']) head.append(make('span', '', c));
    wrap.append(head);
    let paid = 0, pending = 0, total = 0;
    for (const a of rows) {
      const p = a.querySelector('p'); const parts = (p?.textContent || '').split('·').map((s) => s.trim());
      const [number = '', org = '', amount = '', currency = '', state = ''] = parts;
      const method = /^CLIQ/i.test(number) ? 'CliQ' : /^STRIPE/i.test(number) ? t('Card', 'بطاقة') : '—';
      const type = /ADDON/i.test(number) ? t('Add branches', 'إضافة فروع') : t('Subscription', 'اشتراك');
      const n = Number(amount); if (state === 'paid' && Number.isFinite(n)) { paid++; total += n; } else if (state === 'pending') pending++;
      const row = make('div', 'wa-ledger-row');
      const inv = make('span', 'wa-ledger-inv'); inv.append(make('strong', '', type), make('small', '', number.replace(/^(STRIPE|CLIQ)-(ADDON|SANDBOX)-/, '#').slice(0, 14)));
      inv.title = number;
      const st = make('span', 'wa-pill is-' + (state || 'unknown'), state === 'paid' ? t('Paid', 'مدفوعة') : state === 'pending' ? t('Pending', 'معلّقة') : state === 'expired' ? t('Expired', 'منتهية') : state === 'failed' ? t('Failed', 'فشلت') : state);
      const btn = a.querySelector('button'); const detail = a.querySelector(':scope > div');
      const act = make('span', 'wa-ledger-act'); if (btn) { btn.className = 'wa-btn-ghost'; btn.textContent = t('Payments', 'الدفعات'); act.append(btn); }
      row.append(inv, make('span', '', org), make('span', '', method), make('span', 'wa-ledger-amt', (Number.isFinite(n) ? n.toLocaleString(ar() ? 'ar-JO' : 'en-US', { maximumFractionDigits: 3 }) : amount) + ' ' + currency), st, act);
      wrap.append(row);
      if (detail) { detail.classList.add('wa-ledger-detail'); wrap.append(detail); }
      a.hidden = true;
    }
    list.prepend(wrap);
    kpis(sec, [['bi-receipt', t('Invoices', 'فواتير'), rows.length], ['bi-check2-circle', t('Paid', 'مدفوعة'), paid, 'ok'], ['bi-hourglass-split', t('Pending', 'معلّقة'), pending, 'warn'], ['bi-cash-stack', t('Collected (JOD)', 'المحصّل (دينار)'), total.toLocaleString(ar() ? 'ar-JO' : 'en-US', { maximumFractionDigits: 3 })]]);
  }

  function viewAs() {
    for (const d of document.querySelectorAll('main details:not([data-wa-card])')) {
      d.dataset.waCard = '1'; d.classList.add('wa-person');
      const s = d.querySelector('summary'); if (!s) continue;
      const name = s.textContent.trim(); const av = make('span', 'wa-avatar', [...name].find((ch) => /\S/.test(ch)) || '?');
      av.setAttribute('data-no-translate', ''); av.setAttribute('translate', 'no');
      s.prepend(av);
      d.open = true;
      const parent = d.parentElement;
      if (parent && !parent.classList.contains('wa-people')) {
        let grid = parent.querySelector(':scope > .wa-people');
        if (!grid) { grid = make('div', 'wa-people'); d.before(grid); }
        grid.append(d);
      }
    }
  }

  // View As: KPI strip for both lists and a status filter on the organization cards.
  function viewAsExtras() {
    const grids = [...document.querySelectorAll('main .wa-people')]; if (!grids.length) return;
    const cardsOf = (g) => [...g.querySelectorAll(':scope > details.wa-person')];
    const val = (card, label) => { for (const dt of card.querySelectorAll('dt')) if (new RegExp(label, 'i').test(dt.textContent)) return (dt.nextElementSibling?.textContent || '').trim(); return ''; };
    const isOrg = (g) => cardsOf(g).some((c) => val(c, 'approval|الاعتماد'));
    const orgGrid = grids.find(isOrg), userGrid = grids.find((g) => !isOrg(g));
    const orgs = orgGrid ? cardsOf(orgGrid) : [], users = userGrid ? cardsOf(userGrid) : [];
    const active = orgs.filter((c) => /^active|نشط/i.test(val(c, 'status|الحالة'))).length;
    const pending = orgs.filter((c) => !/approved|معتمد/i.test(val(c, 'approval|الاعتماد'))).length;
    const host = document.querySelector('main .row') || grids[0].closest('main > *');
    if (host?.parentElement) {
      let holder = host.parentElement.querySelector(':scope > .wa-viewas-kpis');
      if (!holder) { holder = make('div', 'wa-viewas-kpis'); host.before(holder); }
      kpis(holder, [['bi-people', t('Users found', 'مستخدمون'), users.length], ['bi-buildings', t('Organizations', 'مؤسسات'), orgs.length], ['bi-check2-circle', t('Active', 'نشطة'), active, 'ok'], ['bi-hourglass-split', t('Awaiting approval', 'بانتظار الاعتماد'), pending, 'warn']]);
    }
    if (orgGrid && !orgGrid.previousElementSibling?.classList.contains('wa-chips')) {
      const chips = make('div', 'wa-chips'); chips.setAttribute('role', 'group');
      const apply = (key) => { for (const c of chips.children) c.classList.toggle('is-on', c.dataset.key === key); for (const card of cardsOf(orgGrid)) { const st = val(card, 'status|الحالة'), ap = val(card, 'approval|الاعتماد'); card.hidden = !(key === 'all' || (key === 'active' && /^active|نشط/i.test(st)) || (key === 'pending' && !/approved|معتمد/i.test(ap)) || (key === 'suspended' && /suspend|معلق/i.test(st))); } };
      for (const [key, en, a] of [['all', 'All', 'الكل'], ['active', 'Active', 'نشطة'], ['pending', 'Awaiting approval', 'بانتظار الاعتماد'], ['suspended', 'Suspended', 'معلّقة']]) { const b = make('button', 'wa-chip', t(en, a)); b.type = 'button'; b.dataset.key = key; b.addEventListener('click', () => apply(key)); chips.append(b); }
      orgGrid.before(chips); apply('all');
    }
  }

  function mediaLibrary() {
    const main = document.querySelector('main .content-card, main article, main section.card'); if (!main) return;
    const imgs = document.querySelectorAll('main img').length, items = document.querySelectorAll('main figure, main .media-card, main article article, main li').length;
    const pub = [...document.querySelectorAll('main h2, main h3')].find((x) => /public copies|النسخ العامة/i.test(x.textContent));
    const pubCount = pub ? pub.parentElement.querySelectorAll('figure, li, article').length : 0;
    kpis(main.parentElement, [['bi-collection', t('Private assets', 'وسائط خاصة'), Math.max(0, items - pubCount)], ['bi-image', t('Images', 'صور'), imgs], ['bi-globe2', t('Public copies', 'نسخ عامة'), pubCount]]);
  }

  function announcements() {
    const card = [...document.querySelectorAll('main h2, main h3')].find((x) => /schedule|جدول/i.test(x.textContent))?.closest('article, section, .content-card');
    if (!card) return;
    const items = [...card.querySelectorAll('article, li, .announcement-item')].filter((n) => !n.closest('.wa-kpis'));
    const now = Date.now(); let live = 0, upcoming = 0, ended = 0;
    for (const n of items) {
      const dates = (n.textContent.match(/\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}/g) || []).map((d) => Date.parse(d.replace(' ', 'T')));
      if (dates.length >= 2) { if (now < dates[0]) upcoming++; else if (now > dates[1]) ended++; else live++; }
    }
    kpis(card, [['bi-megaphone', t('Total', 'الإجمالي'), items.length], ['bi-broadcast', t('Live now', 'نشطة الآن'), live, 'ok'], ['bi-calendar-event', t('Upcoming', 'قادمة'), upcoming, 'warn'], ['bi-archive', t('Ended', 'منتهية'), ended]]);
  }

  let queued = false;
  const run = () => {
    queued = false;
    try {
      if (page === 'admin-subscriptions.html') subscriptions();
      if (/view-as|impersonat|preview/i.test(page)) { viewAs(); viewAsExtras(); }
      if (page === 'admin-media-library.html' && !document.getElementById('mediaOverview')) mediaLibrary();
      if (page === 'admin-announcements.html' && !document.getElementById('announcementOverview')) announcements();
    } catch { /* presentation only */ }
  };
  const schedule = () => { if (!queued) { queued = true; setTimeout(run, 120); } };
  const start = () => { schedule(); new MutationObserver(schedule).observe(document.body, { childList: true, subtree: true }); new MutationObserver(() => { for (const n of document.querySelectorAll('[data-wa-ledger],[data-wa-bar]')) { delete n.dataset.waLedger; delete n.dataset.waBar; } schedule(); }).observe(root, { attributes: true, attributeFilter: ['lang'] }); };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();

// ===== Admin long lists -> searchable, paginated tables (Device Sessions, Error Center, ...) =====
(() => {
  if (!/\/admin\/html\//.test((window.WusoolPagePath || location.pathname))) return;
  const root = document.documentElement, ar = () => root.lang === 'ar', t = (en, a) => (ar() ? a : en);
  const make = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; };
  const when = (v) => { const d = new Date(v); return Number.isNaN(d.getTime()) ? v : d.toLocaleString(ar() ? 'ar-JO' : 'en-GB', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }); };
  const short = (id) => (id && id.length > 12 ? id.slice(0, 8) + '…' : id);
  const PAGE = 15;

  // Column definitions per list: how to split each row's "a · b · c" text.
  const LISTS = {
    sessionsList: {
      columns: () => [t('Device', 'الجهاز'), t('Account', 'الحساب'), t('Started', 'البداية'), t('Expires', 'الانتهاء'), ''],
      parse: (text) => { const [device = '', user = '', range = ''] = text.split('·').map((s) => s.trim()); const [from = '', to = ''] = range.split('→').map((s) => s.trim()); return [device, short(user), when(from), when(to)]; },
      title: (text) => text.split('·')[1]?.trim() || ''
    },
    errorsList: {
      columns: () => [t('Error type', 'نوع الخطأ'), t('Page', 'الصفحة'), t('Time', 'الوقت'), t('Status', 'الحالة')],
      parse: (text) => { const [code = '', path = '', time = '', state = ''] = text.split('·').map((s) => s.trim()); return [code, path, when(time), state]; },
      pill: 0, state: 3,
      kpis: (data) => { const open = data.filter((d) => /open|مفتوح/i.test(d.cells[3])).length; const js = data.filter((d) => /^JS_/i.test(d.cells[0])).length; return [['bi-bug', t('Incidents', 'حوادث'), data.length], ['bi-exclamation-octagon', t('Open', 'مفتوحة'), open, 'warn'], ['bi-filetype-js', t('Script errors', 'أخطاء سكربت'), js], ['bi-cloud-slash', t('Resource / server', 'موارد / خادم'), data.length - js]]; }
    },
    recoveryItems: {
      columns: () => [t('Type', 'النوع'), t('Name', 'الاسم'), t('Status', 'الحالة'), ''],
      parse: (text) => { const [type = '', name = '', status = ''] = text.split('·').map((s) => s.trim()); const types = { branches: t('Branch', 'فرع'), organizations: t('Organization', 'مؤسسة'), reviews: t('Review', 'تقييم'), users: t('User', 'مستخدم') }; return [types[type] || type, name, status]; },
      pill: 0, state: 2,
      kpis: (data) => { const by = (re) => data.filter((d) => re.test(d.text.split('·')[0])).length; return [['bi-arrow-counterclockwise', t('Recoverable items', 'عناصر قابلة للاسترجاع'), data.length], ['bi-building', t('Organizations', 'مؤسسات'), by(/organization/i)], ['bi-geo-alt', t('Branches', 'فروع'), by(/branch/i)], ['bi-star', t('Reviews', 'تقييمات'), by(/review/i)]]; }
    }
  };

  function build(list, def) {
    const rows = [...list.children].filter((r) => r.classList.contains('admin-feature-row'));
    const sig = rows.length + ':' + (rows[0]?.textContent.length || 0) + root.lang;
    if (list.dataset.waTable === sig) return;
    list.dataset.waTable = sig;
    let shell = list.previousElementSibling?.classList.contains('wa-list') ? list.previousElementSibling : null;
    if (!shell) { shell = make('div', 'wa-list'); list.before(shell); }
    list.classList.add('wa-list-source');
    const state = shell.waState || (shell.waState = { page: 1, query: '' });
    const data = rows.map((r) => { const text = r.querySelector('p, strong')?.textContent || r.textContent; return { row: r, text, cells: def.parse(text) }; });

    const render = () => {
      const q = state.query.trim().toLowerCase();
      const visible = q ? data.filter((d) => d.text.toLowerCase().includes(q)) : data;
      const pages = Math.max(1, Math.ceil(visible.length / PAGE));
      state.page = Math.min(state.page, pages);
      const slice = visible.slice((state.page - 1) * PAGE, state.page * PAGE);
      // Toolbar
      const bar = make('div', 'wa-list-bar');
      const search = make('input', 'form-control'); search.type = 'search'; search.placeholder = t('Search…', 'بحث…'); search.value = state.query;
      search.addEventListener('input', () => { state.query = search.value; state.page = 1; render(); const s = shell.querySelector('input[type=search]'); s?.focus(); s?.setSelectionRange(s.value.length, s.value.length); });
      const count = make('span', 'wa-list-count', t(`${visible.length} of ${data.length}`, `${visible.length} من ${data.length}`));
      bar.append(search, count);
      // Table
      const table = make('table', 'table wa-table');
      const thead = make('thead'); const hr = make('tr');
      for (const c of def.columns()) hr.append(make('th', '', c));
      const hasControls = data.some((d) => d.row.querySelector('input,button'));
      if (hasControls && def.columns().at(-1) !== '') hr.append(make('th', '', ''));
      thead.append(hr);
      const tbody = make('tbody');
      for (const d of slice) {
        const tr = make('tr'); tr.title = def.title ? def.title(d.text) : '';
        d.cells.forEach((v, i) => {
          const td = make('td');
          if (i === def.pill) td.append(make('span', 'wa-code', v));
          else if (i === def.state) td.append(make('span', 'wa-pill ' + (/open|مفتوح/i.test(v) ? 'is-pending' : 'is-paid'), v));
          else td.textContent = v;
          tr.append(td);
        });
        if (hasControls) {
          const td = make('td', 'wa-list-controls');
          for (const c of d.row.querySelectorAll('input,button')) td.append(c); // moved, so original handlers still apply
          tr.append(td);
        }
        tbody.append(tr);
      }
      if (!slice.length) { const tr = make('tr'); const td = make('td', 'wa-empty', t('Nothing matches this search.', 'لا توجد نتائج مطابقة.')); td.colSpan = hr.children.length; tr.append(td); tbody.append(tr); }
      table.append(thead, tbody);
      // Pager
      const pager = make('nav', 'wa-pager'); pager.setAttribute('aria-label', t('Pages', 'الصفحات'));
      const go = (p) => { state.page = p; render(); shell.scrollIntoView({ block: 'start', behavior: 'smooth' }); };
      const btn = (label, p, disabled, current) => { const b = make('button', 'wa-page' + (current ? ' is-current' : ''), label); b.type = 'button'; b.disabled = disabled; if (current) b.setAttribute('aria-current', 'page'); b.addEventListener('click', () => go(p)); return b; };
      pager.append(btn(t('‹ Prev', '‹ السابق'), state.page - 1, state.page <= 1));
      const nums = new Set([1, pages, state.page - 1, state.page, state.page + 1].filter((p) => p >= 1 && p <= pages));
      let last = 0; for (const p of [...nums].sort((a, b) => a - b)) { if (p - last > 1) pager.append(make('span', 'wa-gap', '…')); pager.append(btn(String(p), p, false, p === state.page)); last = p; }
      pager.append(btn(t('Next ›', 'التالي ›'), state.page + 1, state.page >= pages));
      const wrap = make('div', 'table-responsive wa-table-wrap'); wrap.append(table);
      const parts = [bar, wrap, pager];
      if (def.kpis) { const strip = make('div', 'wa-kpis'); for (const [ic, label, value, tone] of def.kpis(data)) { const k = make('div', 'wa-kpi' + (tone ? ' is-' + tone : '')); const i = make('span', 'wa-kpi-icon'); const ii = make('i', 'bi ' + ic); ii.setAttribute('aria-hidden', 'true'); i.append(ii); const b = make('div'); b.append(make('strong', '', String(value)), make('span', '', label)); k.append(i, b); strip.append(k); } parts.unshift(strip); }
      shell.replaceChildren(...parts);
    };
    render();
  }

  let queued = false;
  const run = () => {
    queued = false;
    // Recovery Center renders its list inside the page banner; show it below the banner instead.
    const rec = document.getElementById('recoveryItems'); const banner = rec?.closest('header.page-header');
    if (rec && banner) { banner.after(rec); rec.classList.add('wa-moved'); }
    for (const [id, def] of Object.entries(LISTS)) { const list = document.getElementById(id); if (list && list.children.length && !(id === 'sessionsList' && document.getElementById('sessionOverview'))) build(list, def); } };
  const schedule = () => { if (!queued) { queued = true; setTimeout(run, 150); } };
  const start = () => {
    schedule();
    for (const id of Object.keys(LISTS)) { const list = document.getElementById(id); if (list) new MutationObserver(schedule).observe(list, { childList: true }); }
    new MutationObserver(() => { for (const n of document.querySelectorAll('[data-wa-table]')) delete n.dataset.waTable; schedule(); }).observe(root, { attributes: true, attributeFilter: ['lang'] });
    setTimeout(start2, 1500);
  };
  const start2 = () => { for (const id of Object.keys(LISTS)) { const list = document.getElementById(id); if (list && !list.dataset.waObserved) { list.dataset.waObserved = '1'; new MutationObserver(schedule).observe(list, { childList: true }); } } schedule(); };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();
