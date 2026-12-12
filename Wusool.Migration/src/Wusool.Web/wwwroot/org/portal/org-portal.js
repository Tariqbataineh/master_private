'use strict';
// Wusool portal shell (Organization and Admin): one midnight-teal design for every portal page,
// plus accessible behaviour shared by all Bootstrap modals and native dialogs.
(() => {
  const root = document.documentElement;
  if (root.classList.contains('wo')) return;
  const page = ((window.WusoolPagePath || location.pathname).split('/').pop() || 'organization-dashboard.html').replace(/\.html$/, '');
  const isAdmin = /\/admin\/html\//.test((window.WusoolPagePath || location.pathname));
  root.classList.add('wo', isAdmin ? 'wo-admin' : 'wo-org', 'wo-page-' + page.replace(/[^a-z0-9-]/gi, ''));
  // Where each portal keeps its sidebar, active link and top-bar destinations.
  const PORTAL = isAdmin ? {
    host: 'adminSidebarContainer', sidebar: 'adminSidebar', active: '#adminSidebar .nav-link.active, #adminSidebar .nav-link[aria-current="page"]',
    pill: './admin-settings.html', pillIcon: 'bi-shield-lock', pillText: ['Control Center', 'مركز التحكم'], pillLabel: ['Admin settings — ', 'إعدادات الإدارة — '],
    bell: '#notifications', avatar: './admin-settings.html', avatarLabel: ['Admin profile', 'ملف المشرف'],
  } : {
    host: 'organizationSidebarContainer', sidebar: 'organizationSidebar', active: '#organizationSidebar .sidebar-link.active, #organizationSidebar .sidebar-link[aria-current="page"]',
    pill: './organization-settings.html', pillIcon: 'bi-bank', pillText: ['Organization', 'المؤسسة'], pillLabel: ['Organization settings — ', 'إعدادات المؤسسة — '],
    bell: './notifications.html', avatar: './organization-settings.html#manager-profile', avatarLabel: ['Manager profile', 'ملف المدير'],
  };

  // Theme: the whole site shares one setting (wusool-theme, owned by interaction-theme.js), so one
  // click switches every page — user, organization and admin — and every open tab at once.
  const currentMode = () => window.WusoolTheme?.mode || root.dataset.wusoolColorMode || 'dark';
  const setMode = (mode, origin) => {
    if (window.WusoolTheme?.set) return window.WusoolTheme.set(mode, origin);
    root.dataset.wusoolColorMode = mode;
    try { document.cookie = '__Host-Wusool.UI.ColorMode=' + mode + '; Path=/; Max-Age=31536000; Secure; SameSite=Strict'; } catch { /* Optional. */ }
    return Promise.resolve();
  };

  // ---- Modal / dialog accessibility -------------------------------------------------------
  const focusable = (el) => el && el.isConnected && typeof el.focus === 'function' && el !== document.body && !el.closest('[inert]');
  // Describe the opener so it can be found again if the page re-rendered it while the dialog was open.
  const describe = (el) => el && ({ el, id: el.id, tag: el.tagName, action: el.getAttribute('data-action'), dataId: el.getAttribute('data-id'),
    attrs: [...el.attributes].filter((a) => a.name.startsWith('data-') && a.value).map((a) => [a.name, a.value]),
    text: (el.textContent || '').trim().replace(/\s+/g, ' '), label: el.getAttribute('aria-label') });
  const relocate = (d) => {
    if (!d) return null;
    if (d.el?.isConnected) return d.el;
    if (d.id) { const byId = document.getElementById(d.id); if (byId) return byId; }
    if (d.attrs.length) {
      const sel = d.tag.toLowerCase() + d.attrs.map(([n, v]) => `[${n}="${CSS.escape(v)}"]`).join('');
      const byData = document.querySelector(sel); if (byData) return byData;
    }
    return [...document.querySelectorAll(d.tag.toLowerCase())].find((x) => x.offsetParent && !x.closest('dialog,.modal') &&
      ((d.label && x.getAttribute('aria-label') === d.label) || (d.text && (x.textContent || '').trim().replace(/\s+/g, ' ') === d.text))) || null;
  };
  const restore = (descriptor) => {
    const opener = relocate(descriptor);
    if (!focusable(opener)) return;
    // Only move focus when it was lost (to body) or is still inside the closed dialog.
    requestAnimationFrame(() => {
      const active = document.activeElement;
      if (!active || active === document.body || active.closest?.('.modal:not(.show),dialog:not([open])')) opener.focus({ preventScroll: false });
    });
  };
  const openers = new WeakMap();
  let lastPointerTarget = null;
  document.addEventListener('pointerdown', (e) => { lastPointerTarget = e.target.closest?.('button,a,[tabindex],input,select,textarea,summary') || null; }, true);
  document.addEventListener('keydown', (e) => { if (e.key === 'Enter' || e.key === ' ') lastPointerTarget = e.target.closest?.('button,a,[tabindex],summary') || lastPointerTarget; }, true);

  // Bootstrap modals opened from code (new bootstrap.Modal(...).show()) do not restore focus on their own.
  document.addEventListener('show.bs.modal', (e) => {
    const active = document.activeElement;
    const opener = e.relatedTarget || (active && active !== document.body ? active : lastPointerTarget);
    if (opener && !e.target.contains(opener)) openers.set(e.target, describe(opener));
    labelDialog(e.target);
  });
  document.addEventListener('shown.bs.modal', (e) => {
    const target = e.target.querySelector('[autofocus]') || e.target.querySelector('.modal-body :is(input,select,textarea):not([type=hidden]):not([disabled])') || e.target.querySelector('.modal-footer .btn:not([disabled])') || e.target.querySelector('.btn-close');
    const active = document.activeElement;
    if (target && (active === e.target || !e.target.contains(active))) target.focus();
  });

  // Keep Tab / Shift+Tab inside the open modal or dialog, and let Escape close it from anywhere.
  const tabbables = (box) => [...box.querySelectorAll('a[href],button:not([disabled]),input:not([disabled]):not([type=hidden]),select:not([disabled]),textarea:not([disabled]),[tabindex]:not([tabindex="-1"]),summary')]
    .filter((el) => el.offsetParent !== null || el.getClientRects().length);
  const openLayer = () => [...document.querySelectorAll('.modal.show, dialog[open]')].filter((m) => m.matches('.modal') || m.matches(':modal')).pop() || null;
  document.addEventListener('keydown', (e) => {
    const layer = openLayer();
    if (!layer) return;
    if (e.key === 'Tab') {
      const items = tabbables(layer);
      if (!items.length) { e.preventDefault(); layer.focus?.(); return; }
      const first = items[0], last = items[items.length - 1], active = document.activeElement;
      if (!layer.contains(active)) { e.preventDefault(); (e.shiftKey ? last : first).focus(); }
      else if (e.shiftKey && (active === first || active === layer)) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && active === last) { e.preventDefault(); first.focus(); }
    } else if (e.key === 'Escape' && layer.matches('.modal') && !layer.contains(document.activeElement)) {
      if (layer.getAttribute('data-bs-keyboard') !== 'false' && window.bootstrap?.Modal) window.bootstrap.Modal.getOrCreateInstance(layer).hide();
    }
  });
  document.addEventListener('hidden.bs.modal', (e) => { restore(openers.get(e.target)); openers.delete(e.target); });

  // Native <dialog>: remember the opener and give focus back after close.
  const proto = window.HTMLDialogElement?.prototype;
  if (proto && !proto.__woPatched) {
    for (const method of ['showModal', 'show']) {
      const original = proto[method];
      proto[method] = function (...args) {
        const active = document.activeElement;
        const opener = active && active !== document.body ? active : lastPointerTarget;
        if (opener && !this.contains(opener)) openers.set(this, describe(opener));
        // Carry the opener's intent so confirmations read as destructive (red) or cautionary (amber).
        if (opener && !this.dataset.intent) {
          if (opener.matches?.('.btn-danger,.btn-outline-danger,.is-danger')) this.dataset.intent = 'danger';
          else if (opener.matches?.('.btn-warning,.btn-outline-warning,.is-amber')) this.dataset.intent = 'warning';
        }
        if (!this.__woClose) {
          this.__woClose = true;
          this.addEventListener('close', () => { restore(openers.get(this)); openers.delete(this); });
        }
        labelDialog(this);
        return original.apply(this, args);
      };
    }
    proto.__woPatched = true;
  }

  // ---- Shared top bar (page title, organization, notifications, profile) -------------------
  // Added only on signed-in pages that do not already render their own header.
  const ar = () => root.lang === 'ar';
  const t = (en, a) => (ar() ? a : en);
  const make = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; };
  const icon = (name) => { const i = make('i', 'bi ' + name); i.setAttribute('aria-hidden', 'true'); return i; };
  function mountThemeButton() {
    const sidebar = document.getElementById(PORTAL.sidebar);
    const nav = sidebar?.querySelector('.sidebar-navigation');
    if (!nav || nav.querySelector('.wo-theme-switch')) return;
    const button = make('button', 'wo-theme-switch');
    button.type = 'button';
    const render = () => {
      const dark = currentMode() === 'dark';
      const label = dark ? t('Light mode', 'الوضع الفاتح') : t('Dark mode', 'الوضع الداكن');
      button.setAttribute('aria-label', label);
      button.title = label;
      button.replaceChildren(icon(dark ? 'bi-sun' : 'bi-moon-stars'), make('span', '', label));
    };
    button.addEventListener('click', () => {
      Promise.resolve(setMode(currentMode() === 'dark' ? 'light' : 'dark', button)).catch(() => {}).finally(render);
    });
    new MutationObserver(render).observe(root, { attributes: true, attributeFilter: ['lang', 'data-wusool-color-mode'] });
    render();
    const more = nav.querySelector('.wu-dashboard-more');
    if (more) more.querySelector('summary').after(button); else nav.prepend(button);
  }
  function mountOrganizationNotifications() {
    const panel = make('section', 'wo-notice-panel');
    panel.id = 'wo-organization-notices';
    panel.hidden = true;
    panel.setAttribute('role', 'dialog');
    const header = make('header', 'wo-notice-header');
    const title = make('h2', '', t('Notifications', 'الإشعارات'));
    title.id = 'wo-notice-title';
    panel.setAttribute('aria-labelledby', title.id);
    const count = make('span', 'wo-notice-count');
    const markAll = make('button', 'wo-notice-markall');
    markAll.type = 'button';
    header.append(title, count, markAll);
    const tabs = make('div', 'wo-notice-tabs');
    const tabAll = make('button', 'is-active'); tabAll.type = 'button'; tabAll.dataset.filter = 'all';
    const tabUnread = make('button', ''); tabUnread.type = 'button'; tabUnread.dataset.filter = 'unread';
    tabs.append(tabAll, tabUnread);
    const status = make('p', 'wo-notice-status');
    status.setAttribute('role', 'status');
    const list = make('div', 'wo-notice-list');
    panel.append(header, tabs, status, list);
    document.body.append(panel);

    let rows = [], filter = 'all', opener = null, generation = 0;
    const KIND = [[/interview|meeting|jitsi/i, 'bi-camera-video', 'is-violet'], [/recruit|job|applic|candidate/i, 'bi-briefcase', 'is-violet'],
      [/review|rating|feedback/i, 'bi-star', 'is-amber'], [/booking|visit|ticket|appointment/i, 'bi-calendar-check', 'is-sky'],
      [/approv|publish|accept/i, 'bi-check-circle', 'is-ok'], [/reject|cancel|fail|denied/i, 'bi-x-circle', 'is-bad'],
      [/branch|photo|media/i, 'bi-building', 'is-teal'], [/subscri|payment|plan|invoice/i, 'bi-credit-card', 'is-teal']];
    const kindOf = (n) => KIND.find(([re]) => re.test((n.type || '') + ' ' + n.title)) || [null, 'bi-bell', 'is-teal'];
    const ago = (iso) => {
      const d = new Date(iso), sec = (Date.now() - d) / 1000; if (Number.isNaN(+d)) return '';
      const rtf = new Intl.RelativeTimeFormat(ar() ? 'ar' : 'en', { numeric: 'auto' });
      for (const [u, n] of [['year', 31536000], ['month', 2592000], ['week', 604800], ['day', 86400], ['hour', 3600], ['minute', 60]]) if (Math.abs(sec) >= n) return rtf.format(-Math.round(sec / n), u);
      return t('just now', 'الآن');
    };
    const labels = () => {
      title.textContent = t('Notifications', 'الإشعارات');
      markAll.textContent = t('Mark all as read', 'تعليم الكل كمقروء');
      tabAll.textContent = t('All', 'الكل');
      tabUnread.textContent = t('Unread', 'غير المقروءة');
    };
    const syncBadges = () => {
      const unread = rows.filter((n) => !n.isRead).length;
      count.textContent = unread ? String(unread) : '';
      count.hidden = !unread;
      markAll.disabled = !unread;
      for (const el of document.querySelectorAll('.wo-bell-dot')) el.hidden = !unread;
      const badge = document.getElementById('topbarNotificationCount');
      if (badge) { badge.textContent = unread > 99 ? '99+' : String(unread); badge.hidden = !unread; }
      try { sessionStorage.removeItem('wusool-org-topbar'); } catch { /* optional */ }
    };
    const draw = () => {
      list.replaceChildren();
      const shown = filter === 'unread' ? rows.filter((n) => !n.isRead) : rows;
      status.textContent = shown.length ? '' : (filter === 'unread' ? t('You are all caught up.', 'لا توجد إشعارات غير مقروءة.') : t('No notifications yet.', 'لا توجد إشعارات بعد.'));
      for (const notice of shown.slice(0, 40)) {
        const [, ic, tone] = kindOf(notice);
        const item = make('article', 'wo-notice-item ' + tone + (notice.isRead ? '' : ' is-unread'));
        const badge = make('span', 'wo-notice-ico'); badge.append(icon(ic));
        const body = make('div', 'wo-notice-body');
        const heading = make('h3', '', notice.title); heading.dir = 'auto';
        body.append(heading);
        if (notice.message && notice.message.trim() !== notice.title.trim()) { const m = make('p', '', notice.message); m.dir = 'auto'; body.append(m); }
        const time = make('time', '', ago(notice.createdAt)); if (notice.createdAt) time.dateTime = notice.createdAt;
        body.append(time);
        item.append(badge, body);
        if (!notice.isRead) item.append(make('span', 'wo-notice-dot'));
        list.append(item);
      }
    };
    const place = () => {
      if (panel.hidden || !opener) return;
      const r = opener.getBoundingClientRect(), w = Math.min(420, innerWidth - 24);
      panel.style.width = w + 'px';
      panel.style.top = Math.round(r.bottom + 10) + 'px';
      const left = root.dir === 'rtl' ? r.left : r.right - w;
      panel.style.left = Math.round(Math.max(12, Math.min(left, innerWidth - w - 12))) + 'px';
    };
    const close = () => {
      if (panel.hidden) return;
      panel.hidden = true; generation++;
      opener?.setAttribute('aria-expanded', 'false');
      opener?.focus?.();
    };
    const load = async () => {
      const current = ++generation;
      status.textContent = t('Loading notifications…', 'جارٍ تحميل الإشعارات…');
      list.replaceChildren();
      try {
        const data = isAdmin
          ? (await window.WusoolServices.getAdminNotifications()).map((n) => ({ ...n, isRead: n.read === true || n.readAt != null }))
          : await window.WusoolServices.getOrganizationNotifications();
        if (current !== generation) return;
        rows = [...data].sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt));
        syncBadges(); draw();
      } catch {
        if (current === generation) status.textContent = t('Could not load notifications. Try again.', 'تعذّر تحميل الإشعارات. حاول مرة أخرى.');
      }
    };
    markAll.addEventListener('click', async () => {
      const canMark = isAdmin ? typeof window.WusoolServices?.markAdminNotificationsRead === 'function' : typeof window.WusoolServices?.saveOrganizationNotifications === 'function';
      if (!rows.some((n) => !n.isRead) || !canMark) return;
      markAll.disabled = true;
      try {
        if (isAdmin) await window.WusoolServices.markAdminNotificationsRead();
        else await window.WusoolServices.saveOrganizationNotifications(rows.map((n) => ({ ...n, isRead: true })));
        await load();
      } catch { status.textContent = t('Could not update notifications. Try again.', 'تعذّر تحديث الإشعارات. حاول مرة أخرى.'); markAll.disabled = false; }
    });
    for (const tab of [tabAll, tabUnread]) tab.addEventListener('click', () => {
      filter = tab.dataset.filter;
      tabAll.classList.toggle('is-active', filter === 'all'); tabUnread.classList.toggle('is-active', filter === 'unread');
      draw();
    });
    document.addEventListener('click', (event) => {
      const trigger = event.target.closest('a[href="./notifications.html"], a[href="./admin-notifications.html"], .wo-notice-trigger, .notification-button');
      if (trigger && !trigger.closest('.wo-notice-panel') && !trigger.closest('#organizationSidebar,#adminSidebar') && (!trigger.closest('main') || trigger.closest('.wo-topbar,.organization-topbar'))) {
        event.preventDefault();
        if (!panel.hidden && opener === trigger) { close(); return; }
        opener = trigger;
        trigger.setAttribute('aria-haspopup', 'dialog');
        trigger.setAttribute('aria-controls', panel.id);
        trigger.setAttribute('aria-expanded', 'true');
        labels();
        panel.hidden = false;
        place();
        load();
        return;
      }
      if (!panel.hidden && !event.target.closest('.wo-notice-panel')) close();
    });
    document.addEventListener('keydown', (event) => { if (event.key === 'Escape') close(); });
    addEventListener('resize', place);
    addEventListener('scroll', place, { passive: true });
    new MutationObserver(() => { if (!panel.hidden) { labels(); draw(); } }).observe(root, { attributes: true, attributeFilter: ['lang'] });
  }
  let organizationTopbar;
  async function loadAccount() {
    if (isAdmin) {
      const name = document.getElementById('sidebarAdminName')?.textContent.trim();
      return name ? { name, unread: 0 } : null;
    }
    organizationTopbar ??= fetch('/org/actions/topbar', {
      credentials: 'same-origin', cache: 'no-store', headers: { Accept: 'application/json' },
    }).then(response => response.ok ? response.json() : null).catch(() => null);
    return organizationTopbar;
  }
  function pageTitle() {
    const active = document.querySelector(PORTAL.active);
    const text = active?.querySelector('span:not(.badge)')?.textContent || active?.textContent;
    return (text || document.title.split('|')[0] || '').trim();
  }
  function configureOrganizationFrame(bar, main) {
    if (isAdmin || bar.querySelector('.org-frame-menu')) return;
    const body = document.body;
    for (let node = main; node && node !== body; node = node.parentElement) {
      node.classList.add('org-frame-content');
    }
    body.classList.add('org-frame');
    bar.classList.add('org-frame-bar');
    const menu = make('button', 'org-frame-menu');
    menu.type = 'button';
    const labelMenu = () => menu.setAttribute('aria-label', t('Toggle organization navigation', 'تبديل قائمة المؤسسة'));
    labelMenu();
    document.addEventListener('wusool:preferences', labelMenu);
    menu.setAttribute('aria-controls', PORTAL.sidebar);
    menu.append(icon('bi-list'));
    bar.prepend(menu);
    const desktop = matchMedia('(min-width: 992px)');
    const sync = () => {
      const sidebar = document.getElementById(PORTAL.sidebar);
      const closed = desktop.matches && body.classList.contains('org-frame-closed');
      if (sidebar) sidebar.inert = closed;
      menu.setAttribute('aria-expanded', String(!closed));
    };
    const host = document.getElementById(PORTAL.host);
    if (host) new MutationObserver(sync).observe(host, { childList: true });
    desktop.addEventListener('change', sync);
    menu.addEventListener('click', () => {
      if (!desktop.matches) return;
      body.classList.add('org-frame-interactive');
      body.classList.toggle('org-frame-closed');
      sync();
      if (matchMedia('(prefers-reduced-motion: reduce)').matches) window.dispatchEvent(new Event('resize'));
    });
    body.addEventListener('transitionend', (event) => {
      if (event.target === body && /^padding-(left|right|inline-start)$/.test(event.propertyName)) {
        window.dispatchEvent(new Event('resize'));
      }
    });
    sync();
  }

  async function mountTopbar() {
    if (!document.getElementById(PORTAL.host) && !document.getElementById(PORTAL.sidebar)) return;
    const main = document.querySelector('main');
    if (!main) return;
    const existing = document.querySelector('.organization-topbar,.admin-topbar,.page-topbar,.wo-topbar');
    if (existing) {
      configureOrganizationFrame(existing, main);
      return;
    }
    const anchor = main.parentElement?.closest('main') || main;
    const bar = make('header', 'wo-topbar');
    const title = make('div', 'wo-topbar-title', pageTitle());
    const actions = make('div', 'wo-topbar-actions');
    const org = make('a', 'wo-org-pill'); org.href = PORTAL.pill;
    const orgName = make('span', 'wo-org-name', t(...PORTAL.pillText));
    org.append(icon(PORTAL.pillIcon), orgName, icon('bi-chevron-down'));
    const bell = make('a', 'wo-bell wo-notice-trigger'); bell.href = PORTAL.bell;
    bell.setAttribute('aria-label', t('Notifications', 'الإشعارات'));
    const dot = make('span', 'wo-bell-dot'); dot.hidden = true;
    bell.append(icon('bi-bell'), dot);
    const avatar = make('a', 'wo-avatar'); avatar.href = PORTAL.avatar;
    avatar.setAttribute('aria-label', t(...PORTAL.avatarLabel));
    avatar.append(icon('bi-person-fill'));
    actions.append(org, make('span', 'wo-sep'), bell, make('span', 'wo-sep'), avatar);
    bar.append(title, actions);
    const dashboard = document.getElementById('wusoolDashboard');
    const referencePage = dashboard || document.getElementById('adminManagement');
    if (referencePage) {
      bar.classList.add('wu-dashboard-topbar');
      const menu = make('button', 'wu-dashboard-menu');
      menu.type = 'button';
      const labelMenu = () => menu.setAttribute('aria-label', t('Toggle admin navigation', 'تبديل قائمة الإدارة'));
      labelMenu();
      document.addEventListener('wusool:preferences', labelMenu);
      menu.setAttribute('aria-controls', PORTAL.sidebar);
      menu.append(icon('bi-list'));
      const desktop = matchMedia('(min-width: 992px)');
      const layout = referencePage.parentElement;
      const syncMenu = () => menu.setAttribute('aria-expanded', String(desktop.matches
        ? !layout.classList.contains('wu-dashboard-nav-hidden')
        : !!document.getElementById(PORTAL.sidebar)?.classList.contains('show')));
      desktop.addEventListener('change', syncMenu);
      document.addEventListener('shown.bs.offcanvas', syncMenu);
      document.addEventListener('hidden.bs.offcanvas', syncMenu);
      menu.addEventListener('click', () => {
        const sidebar = document.getElementById(PORTAL.sidebar);
        if (!sidebar) return;
        if (desktop.matches) {
          layout.classList.toggle('wu-dashboard-nav-hidden');
          window.dispatchEvent(new Event('resize'));
          syncMenu();
        } else {
          window.bootstrap.Offcanvas.getOrCreateInstance(sidebar).toggle(menu);
        }
      });
      syncMenu();
      bar.prepend(menu);
      const tools = document.getElementById('dashboardTools');
      if (tools) actions.prepend(tools);
      avatar.append(make('span', 'wu-dashboard-account-label', t('Admin', 'الإدارة')), icon('bi-chevron-down'));
    }
    bell.classList.add('wo-notice-trigger');
    // Insert above <main> only when its parent stacks children vertically; otherwise (grid or
    // row layouts) put the bar inside <main> so the page's own layout is never disturbed.
    const parent = anchor.parentElement;
    const ps = parent ? getComputedStyle(parent) : null;
    const stacks = ps && (ps.display === 'block' || ((ps.display === 'flex' || ps.display === 'inline-flex') && ps.flexDirection.startsWith('column')));
    if (stacks) {
      anchor.before(bar);
      // Follow <main>'s sidebar offset (left in English, right in Arabic) so the title is never under the sidebar.
      const sync = () => {
        bar.style.marginLeft = bar.style.marginRight = '0px';
        const side = document.getElementById(PORTAL.sidebar);
        if (!side || getComputedStyle(side).position !== 'fixed') return;
        const s = side.getBoundingClientRect(), b = bar.getBoundingClientRect();
        if (s.width < 2 || s.right <= b.left || s.left >= b.right) return;
        if (s.left <= b.left) bar.style.marginLeft = Math.round(s.right - b.left) + 'px';
        else bar.style.marginRight = Math.round(b.right - s.left) + 'px';
      };
      let syncFrame = 0;
      const scheduleSync = () => {
        if (syncFrame) return;
        syncFrame = requestAnimationFrame(() => { syncFrame = 0; sync(); });
      };
      sync();
      window.addEventListener('resize', scheduleSync);
      const host = document.getElementById(PORTAL.host);
      if (host) new MutationObserver(scheduleSync).observe(host, { childList: true });
      window.addEventListener('load', scheduleSync);
      setTimeout(scheduleSync, 600); setTimeout(scheduleSync, 1800);
      new MutationObserver(scheduleSync).observe(root, { attributes: true, attributeFilter: ['dir', 'lang'] });
    }
    else { bar.classList.add('is-inside'); anchor.prepend(bar); }
    configureOrganizationFrame(bar, main);
    if (dashboard) title.textContent = t('Dashboard', 'لوحة الإدارة');
    const refreshTitle = () => {
      if (dashboard) return;
      const value = referencePage?.querySelector('h1')?.textContent.trim() || pageTitle();
      if (value && value !== title.textContent) title.textContent = value;
    };
    const sidebar = document.getElementById(PORTAL.host) || document.getElementById(PORTAL.sidebar);
    if (sidebar) new MutationObserver(refreshTitle).observe(sidebar, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['class', 'aria-current'] });
    const showName = (data) => {
      if (dashboard || !data?.name) return false;
      orgName.textContent = data.name;
      org.setAttribute('aria-label', t(...PORTAL.pillLabel) + data.name);
      return true;
    };
    refreshTitle();
    let data = await loadAccount();
    if (!showName(data) && isAdmin && !dashboard) {
      // The admin sidebar fills in the admin's name asynchronously.
      const host = document.getElementById(PORTAL.host) || document.body;
      const mo = new MutationObserver(async () => { if (showName(await loadAccount())) mo.disconnect(); });
      mo.observe(host, { childList: true, subtree: true, characterData: true });
    }
    if (data?.unread) {
      dot.hidden = false;
      bell.setAttribute('aria-label', t(`Notifications, ${data.unread} unread`, `الإشعارات، ${data.unread} غير مقروءة`));
    }
  }
  // The shared sidebar shows the manager placeholder until a page fills it; use the real organization name.
  async function fillSidebarName() {
    const data = await loadAccount();
    if (!data?.name) return;
    const apply = () => {
      const el = document.getElementById('sidebarOrganizationName');
      if (el && el.textContent.trim() !== data.name && /^(Organization Manager|Organization|مدير المؤسسة|المؤسسة)$/i.test(el.textContent.trim())) {
        el.textContent = data.name;
        const initials = document.getElementById('sidebarOrganizationInitials');
        const parts = data.name.split(/\s+/).filter(Boolean);
        if (initials) initials.textContent = ((parts[0]?.[0] || '') + (parts[1]?.[0] || '')).toUpperCase() || 'OR';
      }
    };
    apply();
    const host = document.getElementById('organizationSidebarContainer');
    if (host) new MutationObserver(apply).observe(host, { childList: true, subtree: true, characterData: true });
  }
  document.addEventListener('DOMContentLoaded', () => {
    if (!/\/(org|admin)\/html\//.test((window.WusoolPagePath || location.pathname))) return;
    if (!document.getElementById(PORTAL.host) && !document.getElementById(PORTAL.sidebar)) return;
    mountTopbar();
    const sidebarHost = document.getElementById(PORTAL.host);
    if (sidebarHost) new MutationObserver(mountThemeButton).observe(sidebarHost, { childList: true });
    mountThemeButton();
    mountOrganizationNotifications();
    if (!isAdmin) fillSidebarName();
  });

  // Give each dialog an accessible name from its heading when it has none.
  function labelDialog(dialog) {
    if (!dialog || dialog.hasAttribute('aria-labelledby') || dialog.hasAttribute('aria-label')) return;
    const heading = dialog.querySelector('h1,h2,h3,.modal-title,legend');
    if (!heading) {
      // No heading: name the dialog from its first line of text (e.g. "Are you sure?").
      const first = dialog.querySelector('p,label');
      const text = first?.textContent.trim();
      if (text) dialog.setAttribute('aria-label', text.slice(0, 80));
      return;
    }
    if (!heading.id) heading.id = 'wo-dialog-title-' + Math.random().toString(36).slice(2, 8);
    dialog.setAttribute('aria-labelledby', heading.id);
  }
})();

// Topbar organization menu: "Organization Profile" opens the organization tab (it pointed at the manager tab),
// and "Log Out" works on every organization page (only the dashboard wired it before).
(() => {
  const fixLinks = () => {
    for (const a of document.querySelectorAll('.dropdown-menu a.dropdown-item[href*="organization-settings.html#manager-profile"]')) {
      if (/organization profile|ملف المؤسسة/i.test(a.textContent)) a.setAttribute('href', './organization-settings.html');
    }
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', fixLinks); else fixLinks();
  let leaving = false;
  document.addEventListener('click', async (event) => {
    const button = event.target.closest('#dropdownLogoutButton, [data-org-logout]');
    if (!button || leaving || /organization-dashboard\.html$/.test((window.WusoolPagePath || location.pathname))) return;
    leaving = true; button.disabled = true;
    try {
      if (window.WusoolServices?.logout) await window.WusoolServices.logout();
      else {
        const t = await (await fetch('/api/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' })).json();
        await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin', headers: { 'X-CSRF-TOKEN': t.requestToken } });
      }
    } catch { /* The login page re-checks the session either way. */ }
    location.href = '/org/html/organization-login.html';
  });
})();

// Sidebar: solid icons instead of outlined glyphs.
(() => {
  const SOLID = { 'bi-grid': 'bi-grid-1x2-fill', 'bi-building': 'bi-building-fill', 'bi-images': 'bi-image-fill', 'bi-ticket-perforated': 'bi-ticket-perforated-fill', 'bi-clock-history': 'bi-clock-fill', 'bi-star': 'bi-star-fill', 'bi-journal-text': 'bi-file-earmark-text-fill', 'bi-credit-card': 'bi-credit-card-fill', 'bi-gear': 'bi-gear-fill', 'bi-question-circle': 'bi-question-circle-fill', 'bi-briefcase': 'bi-briefcase-fill', 'bi-camera-video': 'bi-camera-video-fill', 'bi-bell': 'bi-bell-fill', 'bi-people': 'bi-people-fill', 'bi-calendar-check': 'bi-calendar-check-fill', 'bi-house': 'bi-house-fill', 'bi-person': 'bi-person-fill' };
  const solidify = () => {
    for (const i of document.querySelectorAll('#organizationSidebar .sidebar-link i.bi')) {
      for (const [from, to] of Object.entries(SOLID)) if (i.classList.contains(from)) { i.classList.replace(from, to); break; }
    }
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', solidify); else solidify();
  setTimeout(solidify, 1200);
})();

/* v2 (Agent B): action groups outside tables on Organization pages (cards, dialogs, forms, empty states).
   One primary button; 2 actions sit side by side at equal width; 3+ keep the primary and move the rest into a "⋯" menu
   (same .wu-row-* classes as the table helper in wu-table-labels.js). Presentation only: buttons are moved, never
   cloned, so their data-action delegation, form submission and handlers keep working. Table cells are left to that helper. */
(() => {
  'use strict';
  const root = document.documentElement;
  if (!root.classList.contains('wo-org')) return;
  const GROUPS = [
    '.recruitment-actions', '.recruit-v2-footer-actions', '.recruit-v3-cta-actions', '.recruit-v3-schedule-footer',
    '.form-actions', '.branch-dialog-actions', '.initial-actions', '.pending-actions',
    '.media-hero-actions', '.media-card-actions', '.branch-media-actions', '.branch-floor-actions', '.wo-actions',
    'form.recruitment-form > .wide',
  ].join(',');
  const PRIMARY = '.btn-primary,.btn-wusool,.btn-success,.btn-dark,.recruit-v3-primary,[type=submit]';
  const ar = () => (root.lang || '').startsWith('ar');
  const visible = (b) => !b.hidden && getComputedStyle(b).display !== 'none';
  const tidy = (group) => {
    // Table cells belong to the table helper, except the branches list (its a.wo-act links are not .btn).
    const inCell = !!group.closest('td, th');
    if (group.closest('.wu-row-actions, .wu-row-menu') || (inCell && !group.matches('.wo-actions'))) return;
    const isButton = (b) => b.matches('button, a.btn, a[role=button], .wo-act');
    const buttons = [...group.children].filter((b) => isButton(b) && visible(b));
    group.classList.remove('wu-action-single', 'wu-action-pair');
    if (!buttons.length) return;
    // Only lay out groups made of buttons alone; a group that also holds text keeps its own layout.
    if ([...group.children].some((c) => !isButton(c) && !c.matches('.wu-row-actions, input[type=hidden]'))) return;
    // Branches list: the first link is the main step (Continue / Edit / Track Review / Details).
    const primary = group.matches('.wo-actions') ? buttons[0] : buttons.filter((b) => b.matches(PRIMARY)).pop() || buttons[buttons.length - 1];
    primary.classList.add('wu-row-primary');
    if (buttons.length === 1) { if (!inCell) group.classList.add('wu-action-single'); return; }
    if (buttons.length === 2 && !inCell) { group.classList.add('wu-action-pair'); return; }
    const box = document.createElement('div'); box.className = 'wu-row-actions';
    const menu = document.createElement('details'); menu.className = 'wu-row-menu';
    const sum = document.createElement('summary'); sum.textContent = '⋯';
    sum.setAttribute('aria-label', ar() ? 'مزيد من الإجراءات' : 'More actions');
    const list = document.createElement('div'); list.className = 'wu-row-menu-list';
    menu.append(sum, list);
    group.prepend(box);
    box.append(primary, menu);
    for (const b of buttons) if (b !== primary) list.append(b);
  };
  let queued = false;
  const run = () => { queued = false; document.querySelectorAll(GROUPS).forEach(tidy); };
  const schedule = () => { if (!queued) { queued = true; requestAnimationFrame(run); } };
  const start = () => {
    run();
    new MutationObserver((records) => {
      for (const r of records) if ([...r.addedNodes].some((n) => n.nodeType === 1)) { schedule(); return; }
    }).observe(document.body, { childList: true, subtree: true });
    document.addEventListener('wusool:preferences', () => {
      document.querySelectorAll('.wu-row-menu > summary').forEach((s) => s.setAttribute('aria-label', ar() ? 'مزيد من الإجراءات' : 'More actions'));
    });
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start, { once: true }); else start();
})();
