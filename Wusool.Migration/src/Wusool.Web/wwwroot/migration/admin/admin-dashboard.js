'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  const stats = document.getElementById('statsContainer');
  const daily = document.getElementById('dashboardDailyActivity');
  const services = document.getElementById('dashboardServices');
  const period = document.getElementById('dashboardRange');
  const search = document.getElementById('globalSearch');
  const esc = WusoolUI.escape;
  const number = new Intl.NumberFormat().format;
  const date = new Intl.DateTimeFormat(undefined, { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' });
  const sum = rows => rows.reduce((total, row) => total + row.count, 0);
  const ar = () => document.documentElement.lang === 'ar';
  const t = (en, arabic) => (ar() ? arabic : en);
  // Audit action keys are machine names; show people a readable label (the raw key stays in the title).
  const ACTIONS = {
    'catalog-capacity-archive': ['Capacity archived', 'أرشفة السعة'],
    'save-display-preferences': ['Display preferences saved', 'حفظ تفضيلات العرض'],
    'submit-facility-evidence': ['Facility evidence submitted', 'إرسال أدلة المرافق'],
    'organization-notice-read': ['Organization notice read', 'قراءة إشعار المؤسسة'],
    'email-code-requested': ['Email code requested', 'طلب رمز البريد'],
    'booking-created': ['Booking created', 'إنشاء حجز'],
    'branch-ai-insight': ['Branch AI insight', 'تحليل الفرع بالذكاء الاصطناعي'],
    'identity-account': ['Account identity updated', 'تحديث هوية الحساب'],
    'user-preferences': ['User preferences saved', 'حفظ تفضيلات المستخدم'],
  };
  // Health checks are sent in English by the server; known names and messages get an Arabic label.
  const HEALTH_AR = {
    'Database connectivity': 'الاتصال بقاعدة البيانات',
    'SQL schema': 'مخطط SQL',
    'SQL connection check': 'فحص اتصال SQL',
    'Email server': 'خادم البريد',
    'Could not reach the configured SMTP port': 'تعذّر الوصول إلى منفذ SMTP المُعدّ',
    'SMTP or the public email origin is missing': 'إعداد SMTP أو عنوان البريد العام غير موجود',
    'SMTP port reachable; delivery and credentials were not tested': 'منفذ SMTP متاح؛ لم يُختبر الإرسال ولا بيانات الاعتماد',
    'Python photo analysis': 'تحليل الصور عبر Python',
    'Could not reach the local Python detector': 'تعذّر الوصول إلى كاشف Python المحلي',
    'Python photo analysis is disabled': 'تحليل الصور عبر Python معطّل',
    'The endpoint must be local': 'يجب أن تكون نقطة الاتصال محلية',
    'The local detector is not ready': 'الكاشف المحلي غير جاهز',
    'The local detector is ready': 'الكاشف المحلي جاهز',
    'Stripe sandbox': 'بيئة Stripe التجريبية',
    'Account verification is unavailable for this gateway': 'التحقق من الحساب غير متاح لهذه البوابة',
    'Sandbox account verification failed': 'فشل التحقق من حساب البيئة التجريبية',
    'Sandbox account verified without creating a payment': 'تم التحقق من حساب البيئة التجريبية دون إنشاء دفعة',
    'Sandbox settings are incomplete or disabled': 'إعدادات البيئة التجريبية غير مكتملة أو معطّلة',
  };
  const healthText = text => (ar() && HEALTH_AR[text]) || text;
  const actionLabel = key => {
    const known = ACTIONS[String(key)];
    if (known) return t(known[0], known[1]);
    const words = String(key ?? '').replace(/[-_.]+/g, ' ').trim();
    return words ? words[0].toUpperCase() + words.slice(1) : '—';
  };
  let sequence = 0;
  let expanded = false;
  let snapshot;

  async function loadSnapshot() {
    try {
      snapshot = await WusoolDataService.getDashboardSnapshot();
    } catch {
      // A temporary snapshot error does not hide the analytics data.
    }
    return snapshot ?? {};
  }

  async function renderActivity() {
    const request = ++sequence;
    try {
      const daysQuery = '?days=' + encodeURIComponent(period.value);
      const [data, overview] = await Promise.all([
        WusoolHttp.request('/admin/analytics/operations' + daysQuery),
        loadSnapshot(),
      ]);
      if (request !== sequence) return;
      const metrics = [
        ['Users', data.users, 'bi-people', 'users'],
        ['Organizations', sum(data.organizations), 'bi-buildings', 'organizations'],
        ['Branches', sum(data.branches), 'bi-geo-alt', 'branches', number(sum(data.branches.filter(branch => branch.isPublished))) + ' published'],
        ['Bookings', sum(data.bookings), 'bi-calendar3', 'tickets'],
        ['Reviews', sum(data.reviews), 'bi-star', 'reviews'],
        ['Open Tickets', overview.openTickets ?? sum(data.support.filter(item => !['Closed', 'Resolved'].includes(item.status))), 'bi-ticket-perforated', 'tickets'],
        ['Pending Branches', overview.pendingBranches, 'bi-hourglass-split', 'branches?status=pending'],
        ['Active Subscriptions', overview.activeSubscriptions, 'bi-credit-card', 'subscriptions'],
        ['Flagged Reviews', overview.flaggedReviews, 'bi-flag', 'reviews'],

      ];
      WusoolUI.html(stats, metrics.map(([label,value,icon,route,detail], index) =>
        `<a class="wu-kpi ${index >= 6 ? 'wu-dashboard-extra-kpi' : ''}" href="./admin-${route.replace(/\?|$/, match => '.html' + match)}"><span class="wu-kpi-icon"><i class="bi ${icon}" aria-hidden="true"></i></span><span class="wu-kpi-body"><strong class="wu-kpi-value">${value == null ? '—' : number(value)}</strong><span class="wu-kpi-label">${label}</span>${detail ? `<small>${detail}</small>` : ''}</span></a>`).join(''));
      renderAttention(overview);
      const days = [...data.daily].reverse().filter(day => day.auditEvents || day.securityEvents);
      if (!days.length) {
        daily.textContent = t('No activity recorded for this period.', 'لا يوجد نشاط مسجّل في هذه الفترة.');
        return;
      }
      const max = Math.max(1, ...days.map(day => day.auditEvents + day.securityEvents));
      WusoolUI.html(daily, `<div class="table-responsive wu-table-wrap"><table class="table wu-table align-middle">
        <thead><tr><th scope="col">Date</th><th scope="col">Admin &amp; audit</th><th scope="col">Security</th><th scope="col">Volume</th></tr></thead>
        <tbody>${(expanded ? days : days.slice(0,10)).map(day => {
          const volume = day.auditEvents + day.securityEvents;
          return `<tr><td>${esc(date.format(new Date(day.date+'T00:00:00Z')))}</td><td>${number(day.auditEvents)}</td><td>${number(day.securityEvents)}</td><td><progress value="${volume}" max="${max}" aria-label="${volume} recorded events"></progress></td></tr>`;
        }).join('')}</tbody></table></div>${days.length > 10 ? `<button id="dashboardActivityToggle" class="btn btn-sm btn-outline-secondary mt-3" type="button">${expanded ? 'Show fewer days' : `Show all ${days.length} days`}</button>` : ''}`);
      document.getElementById('dashboardActivityToggle')?.addEventListener('click', async () => {
        expanded = !expanded;
        await renderActivity();
        document.getElementById('dashboardActivityToggle')?.focus();
      });
    } catch {
      if (request === sequence) daily.textContent = t('Activity is currently unavailable.', 'النشاط غير متاح حاليًا.');
    }
  }

  function renderAttention(overview) {
    const host = document.getElementById('dashboardAttention');
    const items = [
      [overview.openTickets, t('Open support tickets', 'تذاكر دعم مفتوحة'), t('Review assignment, priority and ticket status.', 'راجع الإسناد والأولوية وحالة التذكرة.'), 'bi-ticket-perforated', './admin-tickets.html'],
      [overview.pendingBranches, t('Branches awaiting review', 'فروع بانتظار المراجعة'), t('Review branch submissions and approval status.', 'راجع طلبات الفروع وحالة الموافقة.'), 'bi-geo-alt', './admin-branches.html?status=pending'],
      [overview.flaggedReviews, t('Flagged reviews', 'مراجعات مُبلّغ عنها'), t('Review flagged content and moderation status.', 'راجع المحتوى المُبلّغ عنه وحالة الإشراف.'), 'bi-flag', './admin-reviews.html'],
    ];
    if (items.every(([count]) => count == null)) {
      host.textContent = t('Attention items are currently unavailable.', 'عناصر المتابعة غير متاحة حاليًا.');
      return;
    }
    const active = items.filter(([count]) => count > 0);
    document.getElementById('dashboardAttentionCount').textContent = number(active.length);
    WusoolUI.html(host, active.length ? active.map(([count,label,detail,icon,href]) =>
      `<a class="wu-dashboard-attention-item" href="${href}"><i class="bi ${icon}" aria-hidden="true"></i><span><strong>${number(count)} · ${label}</strong><small>${detail}</small></span><i class="bi bi-chevron-right" aria-hidden="true"></i></a>`).join('')
      : `<p class="mb-0">${t('No items currently need attention.', 'لا توجد عناصر تحتاج متابعة حاليًا.')}</p>`);
  }

  let activitySequence = 0;
  async function renderRecordedEvents() {
    const request = ++activitySequence;
    const actions = document.getElementById('dashboardActions');
    const recent = document.getElementById('dashboardRecentEvents');
    const total = document.getElementById('dashboardActionTotal');
    try {
      const result = await WusoolHttp.request('/admin/analytics/activity?days=' + encodeURIComponent(period.value));
      if (request !== activitySequence) return;
      const bars = result.actions.slice(0, 7);
      const max = Math.max(1, ...bars.map(item => item.count));
      total.textContent = number(result.auditEvents);
      WusoolUI.html(actions, bars.length ? `<ul class="wu-bars-list">${bars.map(item =>
        `<li class="wu-bar"><span class="wu-bar-label" title="${esc(item.action)}">${esc(actionLabel(item.action))}</span><span class="wu-bar-track"><span class="wu-bar-fill" style="inline-size:${100 * item.count / max}%"></span></span><span class="wu-bar-value">${number(item.count)}</span></li>`).join('')}</ul>` : '<p class="mb-0">No audit events for this period.</p>');
      const events = result.activities.slice(0, 3);
      WusoolUI.html(recent, events.length ? `<div class="table-responsive wu-table-wrap"><table class="table wu-table align-middle"><thead><tr><th scope="col">Action</th><th scope="col">Resource</th><th scope="col">Reference</th><th scope="col">Time</th></tr></thead><tbody>${events.map(event =>
        `<tr><td title="${esc(event.action)}">${esc(actionLabel(event.action))}</td><td><span class="wu-pill">${esc(event.resourceType)}</span></td><td><code class="wu-ref" title="${esc(event.resourceId ?? '')}">${esc(String(event.resourceId ?? '—').slice(0, 8))}</code></td><td class="text-nowrap">${esc(new Date(event.occurredAt).toLocaleString())}</td></tr>`).join('')}</tbody></table></div>` : '<p class="mb-0">No recent audit events for this period.</p>');
    } catch {
      if (request !== activitySequence) return;
      total.textContent = '';
      actions.textContent = t('Platform activity is currently unavailable.', 'نشاط المنصة غير متاح حاليًا.');
      recent.textContent = t('Recent activity is currently unavailable.', 'النشاط الأخير غير متاح حاليًا.');
    }
  }

  async function renderIncidentCount() {
    try {
      const {total} = await WusoolHttp.request('/admin/runtime-incidents?page=1');
      if (Number.isInteger(total)) document.getElementById('dashboardRecordedIncidents').textContent = `· ${number(total)} recorded`;
    } catch {
      // The Error Center link remains available when its count cannot be loaded.
    }
  }

  async function renderServices() {
    try {
      const {components} = await WusoolHttp.request('/admin/portal/health');
      if (!components?.length) throw Error('No results');
      WusoolUI.html(services, components.map(component => {
        const healthy = component.status?.toLowerCase() === 'healthy';
        return `<div class="wu-dashboard-service"><i class="bi ${healthy ? 'bi-check-circle' : 'bi-exclamation-triangle'}" aria-hidden="true"></i><span><strong>${esc(healthText(component.name))}</strong><small>${esc(healthText(component.message))}</small></span><span class="badge ${healthy ? 'badge-soft-success' : 'badge-soft-warning'}">${healthy ? t('Working', 'يعمل') : t('Needs attention', 'يحتاج متابعة')}</span></div>`;
      }).join(''));
    } catch {
      services.textContent = t('Service health is currently unavailable.', 'حالة الخدمات غير متاحة حاليًا.');
    }
  }

  const renderPeriod = () => Promise.all([renderActivity(), renderRecordedEvents()]);
  period.addEventListener('change', () => { expanded = false; void renderPeriod(); });
  search.addEventListener('keydown', event => {
    const query = search.value.trim();
    if (event.key === 'Enter' && query) location.href = './admin-global-search.html?q=' + encodeURIComponent(query);
  });
  window.WusoolLive?.watch('admin-dashboard', renderPeriod);
  // Re-render the script-built text when the user switches language.
  document.addEventListener('wusool:preferences', () => { void renderPeriod(); void renderServices(); });
  await Promise.all([renderPeriod(), renderServices(), renderIncidentCount()]);
});
