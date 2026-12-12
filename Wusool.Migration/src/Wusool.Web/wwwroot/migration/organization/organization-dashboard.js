// Organization dashboard (v2): hero, publishing journey, KPIs, status breakdown and branch overview.
// Every figure comes from /org/actions/dashboard (SQL, caller's organization only).
WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  const access = await WusoolServices.getOrganizationAccess();
  if (access.state !== 'ready') {
    if (access.state === 'subscription-required') location.replace('./subscription-management.html' + (access.reason ? '?reason=' + encodeURIComponent(access.reason) : ''));
    else if (access.state === 'pending') location.replace('./registration-pending.html');
    else WusoolUI.message(access.message);
    return;
  }
  WusoolUI.ready(async () => {
    const $ = (id) => document.getElementById(id);
    const ar = () => document.documentElement.lang === 'ar';
    const t = (en, a) => (ar() ? a : en);
    const el = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text !== undefined && text !== null) n.textContent = String(text); return n; };
    const icon = (name) => { const i = el('i', 'bi ' + name); i.setAttribute('aria-hidden', 'true'); return i; };
    const setText = (id, v) => { const n = $(id); if (n) n.textContent = v; };
    const plural = (n, one, many) => n + ' ' + (n === 1 ? one : many);

    // Status categories used by every widget on the page.
    const REVIEW = ['pending-review', 'submitted', 'pending', 'under-review'];
    const category = (b) => (b.isPublished || b.status === 'published' ? 'published' : REVIEW.includes(b.status) ? 'review' : b.status === 'approved' ? 'approved' : 'draft');
    const META = {
      published: { en: 'Published', ar: 'منشور', icon: 'bi-check-circle' },
      review: { en: 'Under Review', ar: 'قيد المراجعة', icon: 'bi-clock' },
      approved: { en: 'Approved', ar: 'معتمد', icon: 'bi-patch-check' },
      draft: { en: 'Draft', ar: 'مسودة', icon: 'bi-file-earmark-text' },
    };
    const label = (c) => t(META[c].en, META[c].ar);
    let data = null;

    function featuredBranch(branches) {
      const rank = { review: 0, draft: 1, approved: 2, published: 3 };
      return [...branches].sort((a, b) => rank[category(a)] - rank[category(b)] || new Date(b.updatedAt || 0) - new Date(a.updatedAt || 0))[0] || null;
    }

    function renderShell() {
      setText('wdPageTitle', t('Organization Dashboard', 'لوحة تحكم المؤسسة'));
      setText('wdJourneyTitle', t('Branch Publishing Journey', 'رحلة نشر الفرع'));
      setText('wdAnalyticsTitle', t('Branch Analytics', 'تحليلات الفروع'));
      setText('wdDataChip', t('Live data', 'بيانات مباشرة'));
      setText('wdBreakdownTitle', t('Branch Status Breakdown', 'توزيع حالات الفروع'));
      setText('wdOverviewTitle', t('Branch Overview', 'نظرة عامة على الفروع'));
      setText('wdColBranch', t('Branch', 'الفرع'));
      setText('wdColCity', t('City', 'المدينة'));
      setText('wdColStatus', t('Publishing Status', 'حالة النشر'));
      setText('wdColPhotos', t('Photos', 'الصور'));
      setText('wdColUpdated', t('Last update', 'آخر تحديث'));
      setText('wdColAction', t('Open', 'فتح'));
      setText('wdOverviewAll', t('View all', 'عرض الكل'));
      setText('wdActivityTitle', t('Recent activity', 'آخر النشاطات'));
      setText('wdEyebrow', t('Organization dashboard', 'لوحة تحكم المؤسسة'));
      setText('wdWelcomeSub', t('Monitor your branches, visitor bookings, and publishing activity in one place.', 'تابع فروعك وحجوزات الزوار ونشاط النشر في مكان واحد.'));
      setText('wdWelcome', t('Organization Dashboard', 'لوحة تحكم المؤسسة'));
      for (const id of ['sidebarOrganizationName', 'topbarOrganizationName']) setText(id, name);
      const parts = name.trim().split(/\s+/).filter(Boolean);
      const initials = parts.length > 1 ? (parts[0][0] + parts[1][0]).toUpperCase() : (parts[0] || 'OR').slice(0, 2).toUpperCase();
      for (const id of ['sidebarOrganizationInitials', 'topbarOrganizationInitials']) setText(id, initials);
      if (data) {
        const count = $('topbarNotificationCount'), n = data.stats.unreadNotifications;
        if (count) { count.textContent = n > 99 ? '99+' : String(n); count.hidden = n === 0; }
      }
    }

    function renderJourney(featured) {
      const list = $('wdSteps'), note = $('wdJourneyNote'); if (!list) return;
      const c = featured ? category(featured) : null, past = c === 'review' || c === 'approved' || c === 'published';
      const done = [
        Boolean(featured && (featured.detailsComplete || past)),
        Boolean(featured && (featured.mediaCount > 0 || past)),
        c === 'approved' || c === 'published',
        c === 'published',
      ];
      const current = done.indexOf(false);
      const steps = [['Branch Details', 'بيانات الفرع'], ['Accessibility & Photos', 'الوصول والصور'], ['Review', 'المراجعة'], ['Published', 'النشر']];
      list.replaceChildren();
      steps.forEach(([en, a], i) => {
        const state = done[i] ? 'is-done' : i === current && featured ? 'is-current' : '';
        const li = el('li', 'wd-step ' + state), dot = el('span', 'wd-dot');
        dot.append(icon(done[i] ? 'bi-check-lg' : state === 'is-current' ? 'bi-clock' : 'bi-circle'));
        li.append(dot, el('span', 'wd-label', t(en, a)));
        if (state === 'is-current') li.setAttribute('aria-current', 'step');
        list.append(li);
      });
      if (!note) return;
      note.replaceChildren();
      if (!featured) { const a = el('a', '', t('Add your first branch', 'أضف فرعك الأول')); a.href = './add-branch.html'; note.append(a); return; }
      const next = [
        ['./edit-branch.html?id=', 'Complete branch details', 'أكمل بيانات الفرع'],
        ['./branch-photos.html?id=', 'Add accessibility photos', 'أضف صور الوصول'],
        ['./branch-review-status.html?id=', 'Track the review', 'تابع المراجعة'],
        ['./organization-branch-details.html?id=', 'Open the published branch', 'افتح الفرع المنشور'],
      ][current < 0 ? 3 : current];
      note.append(document.createTextNode(t(`Showing ${featured.name}. `, `يعرض ${featured.name}. `)));
      const a = el('a', '', t(next[1], next[2])); a.href = next[0] + encodeURIComponent(featured.id); note.append(a);
    }

    function counts() {
      const c = { published: 0, review: 0, approved: 0, draft: 0 };
      for (const b of data.branches) c[category(b)]++;
      return c;
    }

    function renderKpis(c) {
      const box = $('wdKpis'); if (!box) return;
      box.replaceChildren();
      const title = $('wdAnalyticsTitle'); if (title) box.append(title);
      const st = data.stats || {}, cap = data.subscription?.branchCapacity;
      for (const [cls, ic, value, en, a, hintEn, hintAr, href] of [
        ['', 'bi-buildings', data.branches.length, 'Total Branches', 'إجمالي الفروع', cap ? 'of ' + cap + ' allowed' : 'All branches', cap ? 'من أصل ' + cap : 'كل الفروع', './branches.html'],
        ['is-published', 'bi-check-circle', c.published, 'Published', 'منشورة', 'Visible to visitors', 'ظاهرة للزوار', './branches.html'],
        ['is-review', 'bi-hourglass-split', c.review, 'Under Review', 'قيد المراجعة', 'Waiting for admin', 'بانتظار الإدارة', './branch-review-status.html'],
        ['is-draft', 'bi-file-earmark-text', c.draft, 'Draft', 'مسودة', 'Not submitted yet', 'لم تُرسل بعد', './branches.html'],
        ['is-visits', 'bi-calendar-check', st.upcomingVisits ?? 0, 'Upcoming visits', 'زيارات قادمة', 'Booked by visitors', 'حجوزات الزوار', './visitor-tickets.html'],
        ['is-alerts', 'bi-bell', st.unreadNotifications ?? 0, 'Unread notifications', 'إشعارات غير مقروءة', 'Needs your attention', 'تحتاج انتباهك', './notifications.html'],
      ]) {
        const card = el('a', 'wd-kpi ' + cls), body = el('div');
        card.href = href;
        body.append(el('strong', '', value), el('span', '', t(en, a)), el('small', '', t(hintEn, hintAr)));
        const ico = el('span', 'wd-kpi-ico'); ico.append(icon(ic));
        card.append(ico, body); box.append(card);
      }
    }

    function renderBreakdown(c) {
      const bar = $('wdBar'), legend = $('wdLegend'); if (!bar || !legend) return;
      bar.replaceChildren(); legend.replaceChildren();
      const total = data.branches.length;
      const order = ['published', 'approved', 'review', 'draft'].filter((k) => k !== 'approved' || c.approved > 0);
      if (!total) { bar.append(el('div', 'wd-bar-empty', t('No branches to break down yet.', 'لا توجد فروع لعرض توزيعها بعد.'))); }
      // Largest-remainder rounding so the shown percentages always add up to 100.
      const raw = order.map((k) => (total ? (c[k] / total) * 100 : 0)), floor = raw.map(Math.floor);
      let left = total ? 100 - floor.reduce((s, v) => s + v, 0) : 0;
      raw.map((v, i) => [v - floor[i], i]).sort((x, y) => y[0] - x[0]).forEach(([, i]) => { if (left > 0 && c[order[i]] > 0) { floor[i]++; left--; } });
      const summary = [];
      order.forEach((k, i) => {
        if (total && c[k] > 0) {
          const seg = el('div', 'wd-seg is-' + k); seg.style.flex = `${c[k]} 1 0`;
          seg.append(el('b', '', floor[i] + '%'), el('small', '', `${label(k)} · ${c[k]}`));
          seg.title = `${label(k)}: ${t(plural(c[k], 'branch', 'branches'), c[k] + ' ' + (c[k] === 1 ? 'فرع' : 'فروع'))}`;
          bar.append(seg); summary.push(`${label(k)} ${floor[i]}%`);
        }
        const li = el('li'); li.append(el('span', 'wd-swatch is-' + k), document.createTextNode(label(k)), el('b', '', '· ' + c[k])); legend.append(li);
      });
      const donut = $('wdDonut');
      if (donut) {
        let acc = 0; const colors = { published: 'var(--wd-teal-2)', approved: 'var(--c-70ddcc)', review: 'var(--wd-amber)', draft: 'var(--wd-blue)' };
        const stops = order.filter((k) => c[k] > 0).map((k) => { const from = acc; acc += (c[k] / total) * 100; return colors[k] + ' ' + from + '% ' + acc + '%'; });
        donut.style.setProperty('--wd-donut', stops.length ? 'conic-gradient(' + stops.join(',') + ')' : 'conic-gradient(var(--wd-track) 0 100%)');
        setText('wdDonutValue', (total ? Math.round((c.published / total) * 100) : 0) + '%');
        setText('wdDonutLabel', t('Published', 'منشور'));
        donut.setAttribute('aria-label', t('Published share', 'نسبة الفروع المنشورة') + ': ' + (total ? Math.round((c.published / total) * 100) : 0) + '%');
      }
      bar.setAttribute('aria-label', t('Branch status breakdown: ', 'توزيع حالات الفروع: ') + (summary.join(', ') || t('no branches', 'لا توجد فروع')));
    }

    function renderTable() {
      const body = $('wdBranches'); if (!body) return;
      body.replaceChildren();
      if (!data.branches.length) {
        const tr = el('tr'), td = el('td', 'wd-empty'); td.colSpan = 7;
        const a = el('a', '', t('Add your first branch', 'أضف فرعك الأول')); a.href = './add-branch.html';
        td.append(el('div', '', t('You have no branches yet.', 'لا توجد لديك فروع بعد.')), a); tr.append(td); body.append(tr); return;
      }
      for (const b of data.branches) {
        const c = category(b), tr = el('tr'), name = el('td'), link = el('a', '', b.name);
        link.href = (c === 'review' ? './branch-review-status.html?id=' : './organization-branch-details.html?id=') + encodeURIComponent(b.id);
        const av = el('span', 'wd-branch-ico'); av.append(icon('bi-building'));
        const nm = el('div', 'wd-branch'); nm.append(av, link); name.append(nm);
        const st = el('td'), pill = el('span', 'wd-pill is-' + c); pill.append(icon(META[c].icon), el('span', '', label(c))); st.append(pill);
        const city = el('td'), cityChip = el('span', 'wd-city'); cityChip.append(icon('bi-geo-alt'), el('span', '', b.city || '—')); city.append(cityChip);
        const photos = el('td', 'wd-num'), ph = el('span', 'wd-photos' + (b.mediaCount ? '' : ' is-empty')); ph.append(icon('bi-images'), el('span', '', b.mediaCount || 0)); photos.append(ph);
        const upd = el('td', 'wd-muted', b.updatedAt ? ago(b.updatedAt) : '—');
        const act = el('td', 'wd-act'), go = el('a', 'wd-go'); go.href = link.href; go.setAttribute('aria-label', t('Open ', 'فتح ') + b.name); go.append(icon(document.documentElement.dir === 'rtl' ? 'bi-arrow-left' : 'bi-arrow-right')); act.append(go);
        tr.append(name, city, photos, el('td', 'wd-score', b.score == null ? '—' : b.score + '%'), upd, st, act); body.append(tr);
      }
    }

    function ago(iso) {
      const d = new Date(iso), s = (Date.now() - d) / 1000; if (Number.isNaN(+d)) return '—';
      const rtf = new Intl.RelativeTimeFormat(ar() ? 'ar' : 'en', { numeric: 'auto' });
      for (const [u, n] of [['year', 31536000], ['month', 2592000], ['week', 604800], ['day', 86400], ['hour', 3600], ['minute', 60]]) if (Math.abs(s) >= n) return rtf.format(-Math.round(s / n), u);
      return t('just now', 'الآن');
    }
    const ACTIONS = {
      'branch-ai-insight': ['AI accessibility analysis', 'تحليل الوصول بالذكاء الاصطناعي', 'bi-stars'],
      'branch-created': ['Branch created', 'إنشاء فرع', 'bi-plus-circle'],
      'branch-updated': ['Branch updated', 'تحديث فرع', 'bi-pencil-square'],
      'branch-submitted': ['Sent for review', 'إرسال للمراجعة', 'bi-send'],
      'branch-published': ['Branch published', 'نشر الفرع', 'bi-check-circle'],
      'media-uploaded': ['Photo uploaded', 'رفع صورة', 'bi-image'],
      'booking-verified': ['Visitor checked in', 'تسجيل وصول زائر', 'bi-qr-code-scan'],
    };
    function renderActivity() {
      const list = $('wdFeed'); if (!list) return; list.replaceChildren();
      const human = (a) => String(a || '').replace(/[-_]/g, ' ').replace(/^./, (x) => x.toUpperCase());
      const items = [
        ...(data.activity || []).map((a) => ({ at: a.occurredAt, ic: (ACTIONS[a.action] || [])[2] || 'bi-lightning-charge', title: ACTIONS[a.action] ? t(ACTIONS[a.action][0], ACTIONS[a.action][1]) : human(a.action), sub: a.target || '', kind: 'is-activity' })),
        ...(data.notifications || []).map((n) => ({ at: n.createdAt, ic: n.type === 'recruitment' ? 'bi-briefcase' : 'bi-bell', title: n.title, sub: n.message && n.message !== n.title ? n.message : '', kind: n.read ? 'is-note' : 'is-note is-unread' })),
      ].sort((x, y) => new Date(y.at) - new Date(x.at)).slice(0, 7);
      if (!items.length) { list.append(el('li', 'wd-feed-empty', t('No activity yet.', 'لا يوجد نشاط بعد.'))); return; }
      for (const it of items) {
        const li = el('li', 'wd-feed-item ' + it.kind), ic = el('span', 'wd-feed-ico'); ic.append(icon(it.ic));
        const body = el('div'); body.append(el('strong', '', it.title)); if (it.sub) body.append(el('span', '', it.sub));
        const time = el('time', '', ago(it.at)); if (it.at) time.dateTime = it.at;
        li.append(ic, body, time); list.append(li);
      }
    }
    let trendDays = 30;
    function renderTrend() {
      const chart = $('wdTrendChart');
      chart.replaceChildren();
      const end = new Date(data.bookingTrendEndDate + 'T00:00:00Z');
      if (!Number.isFinite(+end)) {
        chart.textContent = t('Booking activity is unavailable.', 'نشاط الحجوزات غير متاح.');
        return;
      }
      const counts = new Map((data.bookingsByDay || []).map(({ date, count }) => [date, count]));
      const format = new Intl.DateTimeFormat(ar() ? 'ar-JO' : 'en', {month:'short', day:'numeric', timeZone:'UTC'});
      const days = Array.from({length:trendDays}, (_, index) => {
        const date = new Date(+end);
        date.setUTCDate(date.getUTCDate() - (trendDays - 1 - index));
        return {label:format.format(date), count:counts.get(date.toISOString().slice(0, 10)) ?? 0};
      });
      const svg = (tag, attributes) => {
        const node = document.createElementNS('http://www.w3.org/2000/svg', tag);
        for (const [key,value] of Object.entries(attributes)) node.setAttribute(key,value);
        return node;
      };
      const total = days.reduce((sum, day) => sum + day.count, 0);
      const caption = t(total + ' bookings in this period', total + ' حجز في هذه الفترة');
      const graph = svg('svg', {viewBox:'0 0 420 105', role:'img', 'aria-label':caption});
      const peak = Math.max(1, ...days.map(day => day.count));
      const points = days.map((day, index) => [16 + index * 380 / (days.length - 1), 83 - day.count * 65 / peak]);
      for (const y of [18, 40, 62, 83]) graph.append(svg('line', {x1:16, x2:396, y1:y, y2:y, class:'wd-chart-grid'}));
      graph.append(svg('polygon', {points:[[16,83], ...points, [396,83]].join(' '), class:'wd-chart-area'}));
      graph.append(svg('polyline', {points:points.join(' '), class:'wd-chart-line'}));
      [0,Math.floor(days.length / 2),days.length - 1].forEach(index => {
        const label = svg('text', {x:points[index][0], y:102, 'text-anchor': index === 0 ? 'start' : index === days.length - 1 ? 'end' : 'middle'});
        label.textContent = days[index].label;
        graph.append(label);
      });
      chart.append(graph);
      setText('wdTrendHint', caption);
    }

    function renderInsights(c) {
      const rate = data.branches.length ? Math.round(c.published * 100 / data.branches.length) : null;
      const score = data.stats?.accessibilityScore;
      for (const [name, value] of [['Rate', rate], ['Access', score]]) {
        setText('wd' + name + 'Value', value == null ? '—' : value + '%');
        $('wd' + name + 'Donut').style.setProperty('--wd-donut', 'conic-gradient(var(--wd-teal-2) ' + (value ?? 0) + '%, var(--wd-track) 0)');
      }
      $('wdRateLegend').replaceChildren(...Array.from($('wdLegend').children, row => row.cloneNode(true)));
      setText('wdRateLabel', t('Published', 'منشور'));
      setText('wdAccessHint', score == null ? t('No verified scores yet', 'لا توجد درجات موثقة بعد') : t('Average verified accessibility score', 'متوسط درجة الوصول الموثقة'));
      renderTrend();
    }

    function renderAttention() {
      const list = $('wdAttention');
      const rows = [
        ['bi-images', data.branches.filter(b => !b.mediaCount).length, t('Branches missing photos', 'فروع بلا صور'), './branch-photos-management.html'],
        ['bi-hourglass-split', data.branches.filter(b => category(b) === 'review').length, t('Reviews pending', 'مراجعات معلّقة'), './branches.html'],
        ['bi-file-earmark-text', data.branches.filter(b => !b.detailsComplete).length, t('Incomplete branch details', 'تفاصيل فروع ناقصة'), './branches.html'],
        ['bi-bell', data.stats?.unreadNotifications ?? 0, t('Unread notifications', 'إشعارات غير مقروءة'), './notifications.html'],
      ].filter(([, total]) => total > 0);
      setText('wdAttentionTotal', rows.reduce((sum, [, total]) => sum + total, 0));
      list.replaceChildren();
      for (const [symbol, total, title, href] of rows) {
        const row = el('li', 'wd-feed-item');
        const link = el('a', '', title);
        link.href = href;
        row.append(icon(symbol), link, el('strong', '', total));
        list.append(row);
      }
      if (!rows.length) list.append(el('li', 'wd-feed-empty', t('Nothing needs attention.', 'لا توجد عناصر تحتاج انتباهك.')));
    }

    $('wdPeriod').addEventListener('click', event => {
      const button = event.target.closest('button[data-days]');
      if (!button) return;
      trendDays = Number(button.dataset.days);
      for (const item of $('wdPeriod').querySelectorAll('button')) item.setAttribute('aria-pressed', String(item === button));
      if (data) renderTrend();
    });

    function render() {
      renderShell();
      setText('wdTrendTitle', t('Visitor Bookings Trend', 'اتجاه حجوزات الزوار'));
      setText('wdRateTitle', t('Publishing Rate', 'نسبة النشر'));
      setText('wdAccessTitle', t('Accessibility Completion', 'اكتمال إمكانية الوصول'));
      setText('wdColScore', t('Accessibility', 'إمكانية الوصول'));
      setText('wdAttentionTitle', t('Needs Attention', 'تحتاج انتباهك'));
      for (const button of $('wdPeriod').querySelectorAll('button')) button.textContent = t('Last ' + button.dataset.days + ' days', 'آخر ' + button.dataset.days + ' يوم');
      if (!data) return;
      const featured = featuredBranch(data.branches), c = counts();
      renderJourney(featured); renderKpis(c); renderBreakdown(c); renderTable(); renderActivity(); renderInsights(c); renderAttention();
    }

    async function refresh() {
      try {
        const r = await fetch('/org/actions/dashboard', { credentials: 'same-origin', cache: 'no-store', headers: { Accept: 'application/json' } });
        if (r.status === 401) { location.replace('./organization-login.html?returnTo=' + encodeURIComponent((window.WusoolPagePath || location.pathname))); return; }
        const json = await r.json();
        if (!r.ok) throw Error(json.message || 'Dashboard unavailable');
        data = json; $('wdDashboardError').hidden = true; render();
      } catch {
        $('wdDashboardError').hidden = false;
        setText('wdDashboardError', t('Dashboard data could not be loaded. Please refresh.', 'تعذر تحميل البيانات. يرجى تحديث الصفحة.'));
      }
    }

    // Shell interactions (sidebar toggle and sign-out) are unchanged.
    const sidebar = $('organizationSidebar'), overlay = $('sidebarOverlay'), toggle = $('sidebarToggleButton');
    const closeSidebar = () => { sidebar?.classList.remove('open'); overlay?.classList.remove('show'); toggle?.setAttribute('aria-expanded', 'false'); document.body.classList.remove('sidebar-open'); };
    WusoolUI.listen(toggle, 'click', () => { const s = $('organizationSidebar'); if (!s) return; const open = s.classList.toggle('open'); overlay?.classList.toggle('show', open); toggle.setAttribute('aria-expanded', String(open)); document.body.classList.toggle('sidebar-open', open); });
    WusoolUI.listen(overlay, 'click', closeSidebar);
    WusoolUI.listen(window, 'resize', () => { if (window.innerWidth >= 992) closeSidebar(); });
    const logout = async () => { await WusoolServices.logout(); location.href = './organization-login.html'; };
    WusoolUI.listen($('logoutButton'), 'click', logout);
    WusoolUI.listen($('dropdownLogoutButton'), 'click', logout);

    renderShell();
    await refresh();
    new MutationObserver(render).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
    window.WusoolLive?.watch('dashboard', refresh);
    WusoolUI.listen(window, 'wusool:account-changed', () => location.reload());
  });
});
