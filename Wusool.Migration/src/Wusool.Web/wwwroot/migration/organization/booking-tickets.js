'use strict';
WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  WusoolUI.ready(async () => {
    const account = await WusoolServices.getCurrentAccount(),
      admin = account.role === 'Admin',
      organization = account.role === 'Organization';
    const ar = document.documentElement.lang === 'ar',
      // Live language: labels and dialogs built after a language switch use the new language.
      t = (a, e) => (document.documentElement.lang === 'ar' ? a : e),
      esc = WusoolUI.escape;
    const panel = document.createElement('section');
    panel.className = 'booking-workspace mb-4';
    panel.id = 'bookingTicketsPanel';
    const statusLabels = {
      get pending() { return t('بانتظار الموافقة', 'Pending approval'); },
      get confirmed() { return t('مؤكد', 'Confirmed'); },
      get 'in-progress'() { return t('قيد التنفيذ', 'In progress'); },
      get completed() { return t('مكتمل', 'Completed'); },
      get cancelled() { return t('ملغي', 'Cancelled'); },
      get waitlisted() { return t('قائمة الانتظار', 'Waitlist'); },
    };
    WusoolUI.html(
      panel,
      `<h2 class="h3 fw-bold mb-3">${t(organization ? 'حجوزات الزوار' : admin ? 'إدارة الحجوزات' : 'تذاكري', organization ? 'Visitor Bookings' : admin ? 'Visit Bookings' : 'My Tickets')}</h2><div data-booking-stats class="row g-3 mb-4" aria-live="polite"></div><div data-journey-stats class="row g-3 mb-4" aria-live="polite"></div><article class="booking-table-card"><div class="booking-toolbar"><div class="vt-chips" data-status-chips role="group" aria-label="${t('تصفية حسب الحالة', 'Filter by status')}"></div><div class="booking-filters"><label class="vt-search"><i class="bi bi-search" aria-hidden="true"></i><input aria-label="${t('بحث في الحجوزات', 'Search bookings')}" class="form-control" data-search type="search" placeholder="${t('ابحث بالاسم أو المرجع أو الفرع…', 'Search by visitor, reference or branch…')}"></label><div class="d-flex gap-2 flex-wrap"><select aria-label="${t('الحالة', 'Status')}" class="form-select" data-status><option value="">${t('كل الحالات', 'All statuses')}</option>${Object.entries(
        statusLabels,
      )
        .map(([v, label]) => `<option value="${v}">${label}</option>`)
        .join(
          '',
        )}</select><select aria-label="${t('الفرع', 'Branch')}" class="form-select" data-branch><option value="">${t('كل الفروع', 'All branches')}</option></select></div></div>${!organization ? `<button class="btn btn-wusool d-inline-flex align-items-center gap-2" data-new><i class="bi bi-plus-lg" aria-hidden="true"></i>${t('إنشاء تيكت', 'Add Ticket')}</button>` : ''}</div><p class="booking-capacity text-secondary small">${t('يعتمد توفر المواعيد على دوام الخدمة ومدتها ووقت التجهيز والسعة وسعة المساعدة المهيأة.', 'Availability respects operating periods, service duration, buffer, service capacity and configured assistance capacity.')}</p><div class="d-flex justify-content-between flex-wrap gap-2 mb-3"><span data-count class="text-secondary small"></span><span data-jordan-clock class="text-secondary small" aria-live="off"></span></div><div data-error role="alert" class="alert alert-danger" hidden></div><div class="table-responsive"><table class="table align-middle"><thead><tr><th>${t('المرجع', 'Reference')}</th><th>${t('الفرع', 'Branch')}</th><th>${t('المستخدم', 'User')}</th><th>${t('الموعد', 'Date/time')}</th><th>${t('مساعد', 'Assistant')}</th><th>${t('الحالة', 'Status')}</th><th>${t('الإجراءات', 'Actions')}</th></tr></thead><tbody data-rows></tbody></table></div></article>`,
    );
    const compactBookings = !!document.querySelector('.org-bookings-content');
    let page = 1;
    const pageSize = 10;
    const dateOptions = [
      ['', t('كل التواريخ', 'All Dates')],
      ['today', t('اليوم', 'Today')],
      ['future', t('المواعيد القادمة', 'Upcoming dates')],
      ['past', t('المواعيد السابقة', 'Past dates')],
    ];
    const dateFilter = document.createElement('select');
    dateFilter.className = 'form-select';
    dateFilter.dataset.dateFilter = '';
    dateFilter.setAttribute('aria-label', t('تاريخ الزيارة', 'Visit date'));
    for (const [value, label] of dateOptions) dateFilter.add(new Option(label, value));
    if (compactBookings) {
      panel.querySelector('[data-branch]').after(dateFilter);
      const footer = document.createElement('footer');
      footer.className = 'vt-pagination';
      footer.append(panel.querySelector('[data-count]'));
      const controls = document.createElement('nav');
      controls.dataset.pagination = '';
      controls.setAttribute('aria-label', t('صفحات الحجوزات', 'Booking pages'));
      footer.append(controls);
      panel.querySelector('.table-responsive').after(footer);
    }
    const host = document.querySelector('[data-booking-host]');
    if (host) host.appendChild(panel);
    else document.querySelector('main').appendChild(panel);
    if (organization || admin) {
      const servicesButton = document.createElement('button'); servicesButton.type = 'button';
      servicesButton.className = 'btn btn-outline-primary'; servicesButton.textContent = t('إدارة خدمات الفروع', 'Manage branch services');
      servicesButton.id='manageBranchServicesButton';servicesButton.onclick = () => WusoolTicketServicesUI.manage(servicesButton,new URLSearchParams(location.search).get('id')); panel.querySelector('.booking-toolbar').append(servicesButton);
    }
    if (compactBookings) {
      const tools = document.createElement('details');
      tools.className = 'vt-booking-tools';
      const summary = document.createElement('summary');
      summary.textContent = t('أدوات الحجوزات وحركة الزوار', 'Booking tools and visitor flow');
      tools.append(summary, panel.querySelector('[data-journey-stats]'), panel.querySelector('.booking-capacity'), panel.querySelector('[data-jordan-clock]'));
      const services = panel.querySelector('#manageBranchServicesButton');
      if (services) tools.append(services);
      panel.append(tools);
    }
   let bookings = [],
  branches = [],
  users = [],
  placeDetails = [],
  reviews = [];
    const organizationFilter = document.createElement('select');
    organizationFilter.className = 'form-select';
    organizationFilter.setAttribute('aria-label', t('المؤسسة', 'Organization'));
    panel.querySelector('[data-branch]').before(organizationFilter);
    const syncBranches = () => {
      const select = panel.querySelector('[data-branch]'), previous = select.value;
      const scoped = branches.filter(b => !organizationFilter.value || b.organizationId === organizationFilter.value);
      WusoolUI.html(select, `<option value="">${t('كل الفروع','All branches')}</option>` + scoped.map(b => `<option value="${esc(b.id)}">${esc(b.name || b.branchName)}</option>`).join(''));
      select.value = scoped.some(b => b.id === previous) ? previous : '';
    };
    panel.addEventListener('click', (event) => {
      const chip = event.target.closest('[data-chip-status],[data-kpi-status]');
      if (!chip) return;
      const select = panel.querySelector('[data-status]');
      if (!select) return;
      const value = chip.dataset.chipStatus ?? chip.dataset.kpiStatus ?? '';
      select.value = [...select.options].some((o) => o.value === value) ? value : '';
      select.dispatchEvent(new Event('change', { bubbles: true }));
      select.dispatchEvent(new Event('input', { bubbles: true }));
    });
    const showError = (e) => {
      const n = panel.querySelector('[data-error]');
      n.hidden = false;
      n.textContent = e.message;
    };
    const labels = {
      get pending() { return t('بانتظار الموافقة', 'Pending approval'); },
      get confirmed() { return t('مؤكد', 'Confirmed'); },
      get 'in-progress'() { return t('قيد التنفيذ', 'In progress'); },
      get completed() { return t('مكتمل', 'Completed'); },
      get cancelled() { return t('ملغي', 'Cancelled'); },
      get waitlisted() { return t('قائمة الانتظار', 'Waitlist'); },
    };
    const journey = WusoolServices.journey,
      jlabels = {
        get 'not-started'() { return t('لم ينطلق', 'Not started'); },
        get 'on-the-way'() { return t('بالطريق', 'On the way'); },
        get arrived() { return t('وصل — بانتظار الاستقبال', 'Arrived · awaiting reception'); },
        get serving() { return t('قيد الخدمة', 'Being served'); },
        get completed() { return t('اكتملت الزيارة', 'Completed'); },
        get cancelled() { return t('ملغي', 'Cancelled'); },
        get waitlisted() { return t('قائمة الانتظار', 'Waitlist'); },
        get 'no-show'() { return t('لم يحضر', 'No-show'); },
      };
    const journeyButtons = (b) => {
      let timing;
      try {
        timing = journey.timing(b);
      } catch {
        timing = {};
      }
      let result = `<button class="btn btn-sm btn-outline-secondary" data-journey="history" data-id="${esc(b.id)}">${t('تتبّع الزيارة والخريطة', 'Track visit & map')}</button>`;
      const button = (action, label, enabled = true) =>
        `<button class="btn btn-sm btn-outline-primary" data-journey="${action}" data-id="${esc(b.id)}" ${enabled ? '' : 'disabled'}>${label}</button>`;
      if (account.role === 'User') {
        const d = journey.directions(b);
        if (d.available)
          result += `<a class="btn btn-sm btn-outline-primary" target="_blank" rel="noopener noreferrer" href="${esc(d.url)}">Get directions${d.exact ? '' : t(' — بحث بالعنوان', ' · address search')}</a>`;
        if (b.status === 'confirmed' && (!b.journeyState || b.journeyState === 'not-started')) {
          result += button('depart', t('أنا بالطريق', 'I am on my way'), Boolean(timing.canDepart));
          if (!timing.canDepart)
            result += `<small class="booking-action-note text-secondary">${t('يتفعّل في يوم الحجز من ساعتين قبل الموعد وحتى 30 دقيقة بعد بدايته.', 'Available on the booking day, from two hours before the appointment until 30 minutes after it starts.')}</small>`;
        }
        if (b.status === 'confirmed' && b.journeyState === 'on-the-way')
          result += button('arrive', t('لقد وصلت', 'I have arrived'), Boolean(timing.sameDay));
        if (b.journeyState === 'arrived')
          result += `<small class="d-block text-success">${t('تم إبلاغ المؤسسة بوصولك — بانتظار الاستقبال.', 'The organization has been notified of your arrival · awaiting reception.')}</small>`;
      } else {
        if (['on-the-way', 'arrived'].includes(b.journeyState))
          result += `<small class="d-block text-secondary">${t('حالة أبلغ عنها الزائر', 'Reported by the visitor')}</small>`;
        if (timing.canNoShow) result += button('no-show', t('لم يحضر', 'Mark no-show'));
      }
      if (admin) result += button('correct', t('تصحيح مع سبب', 'Correct with reason'));
      return result;
    };
    const trackingOnly = account.role === 'User' && (window.WusoolPagePath || location.pathname).endsWith('/my-tickets.html');
    panel.classList.toggle('booking-tracking-only', trackingOnly);
    const hasReviewed = (booking) =>
  reviews.some(review =>
    !review.isDeleted &&
    String(review.userId) === String(account.id) &&
    (
      String(review.visitId) === String(booking.id) ||
      String(review.bookingId) === String(booking.id)
    )
  );
    const render = () => {
      const roleCards = organization
        ? ['pending', 'confirmed', 'in-progress']
        : admin
          ? ['pending', 'confirmed', 'cancelled']
          : ['pending', 'confirmed', 'completed'];
      const icons = {
        total: 'bi-calendar3',
        pending: 'bi-hourglass-split',
        confirmed: 'bi-check-circle',
        'in-progress': 'bi-arrow-repeat',
        completed: 'bi-check-circle',
        cancelled: 'bi-x-circle',
      };
      const cards = [
        [
          'total',
          t(
            admin ? 'كل الحجوزات' : organization ? 'حجوزات المؤسسة' : 'حجوزاتي',
            admin ? 'All bookings' : organization ? 'Total Bookings' : 'My bookings',
          ),
          bookings.length,
        ],
        ...roleCards.map((key) => [
          key,
          labels[key],
          bookings.filter((b) => b.status === key).length,
        ]),
      ];
      const tones = { total: 'teal', pending: 'amber', confirmed: 'green', 'in-progress': 'sky', completed: 'green', cancelled: 'red' };
      const hints = {
        total: t('كل الحجوزات المسجلة', 'All recorded bookings'),
        pending: t('بانتظار موافقتك', 'Waiting for your approval'),
        confirmed: t('مؤكدة وجاهزة', 'Approved and scheduled'),
        'in-progress': t('قيد الخدمة الآن', 'Being served right now'),
        completed: t('زيارات منتهية', 'Finished visits'),
        cancelled: t('حجوزات ملغاة', 'Cancelled bookings'),
      };
      const active = panel.querySelector('[data-status]')?.value || '';
      WusoolUI.html(
        panel.querySelector('[data-booking-stats]'),
        cards
          .map(
            ([key, label, value]) =>
              `<div class="col-12 col-sm-6 col-xl-3"><button type="button" class="vt-kpi is-${tones[key] || 'teal'}${(key === 'total' ? !active : active === key) ? ' is-active' : ''}" data-kpi-status="${key === 'total' ? '' : esc(key)}"><span class="vt-kpi-ico"><i class="bi ${icons[key]}" aria-hidden="true"></i></span><span class="vt-kpi-body"><strong>${value}</strong><span>${label}</span><small>${hints[key] || ''}</small></span></button></div>`,
          )
          .join(''),
      );
      const flow = [['on-the-way', 'bi-signpost-split'], ['arrived', 'bi-geo-alt'], ['serving', 'bi-person-check']];
      WusoolUI.html(
        panel.querySelector('[data-journey-stats]'),
        `<div class="col-12"><article class="vt-flow"><div class="vt-flow-head"><span class="vt-live"></span><strong>${t('حركة الزوار الآن', 'Live visitor flow')}</strong><small>${t('يتحدث تلقائيًا', 'Updates automatically')}</small></div><ol class="vt-flow-steps">${flow
          .map(([key, ic], i) => {
            const n = bookings.filter((x) => x.journeyState === key).length;
            return `<li class="${n ? 'has-visitors' : ''}"><span class="vt-flow-ico"><i class="bi ${ic}" aria-hidden="true"></i></span><span class="vt-flow-txt"><b>${n}</b><span>${esc(jlabels[key])}</span></span>${i < flow.length - 1 ? '<i class="bi bi-chevron-right vt-flow-arrow" aria-hidden="true"></i>' : ''}</li>`;
          })
          .join('')}</ol></article></div>`,
      );
      const chips = panel.querySelector('[data-status-chips]');
      if (chips) {
        const counts = { '': bookings.length };
        for (const x of bookings) counts[x.status] = (counts[x.status] || 0) + 1;
        WusoolUI.html(
          chips,
          [['', t('الكل', 'All')], ...Object.keys(statusLabels).filter((k) => counts[k]).map((k) => [k, labels[k] || k])]
            .map(([k, label]) => `<button type="button" class="vt-chip is-${tones[k] || (k ? 'slate' : 'teal')}${active === k ? ' is-active' : ''}" data-chip-status="${esc(k)}">${esc(label)}<em>${counts[k] || 0}</em></button>`)
            .join(''),
        );
      }
      const q = panel.querySelector('[data-search]').value.trim().toLowerCase(),
        status = panel.querySelector('[data-status]').value,
        branchFilter = panel.querySelector('[data-branch]').value;
      const days = new Intl.DateTimeFormat('en-CA', {timeZone: 'Asia/Amman', year: 'numeric', month: '2-digit', day: '2-digit'})
        .formatToParts(new Date()).reduce((parts, part) => ({...parts, [part.type]: part.value}), {});
      const today = [days.year, days.month, days.day].join('-');
      const matchesDate = (date) => !dateFilter.value || (
        date && (dateFilter.value === 'today' ? date === today : dateFilter.value === 'future' ? date >= today : date < today)
      );
      const shown = bookings.filter(
        (b) =>
          (!status || b.status === status) &&
          matchesDate(b.date) &&
          (!organizationFilter.value || b.organizationId === organizationFilter.value) &&
          (!branchFilter || b.branchId === branchFilter) &&
          (!q ||
            [
              b.reference,
              b.visitorName,
              b.visitorEmail,
              b.branchName,
              b.locationSnapshot?.branchName,
              branches.find((x) => x.id === b.branchId)?.name,
              users.find((x) => x.id === b.userId)?.name,
            ]
              .join(' ')
              .toLowerCase()
              .includes(q)),
      );
      const pages = Math.max(1, Math.ceil(shown.length / pageSize));
      page = Math.min(page, pages);
      const start = (page - 1) * pageSize;
      const visible = compactBookings ? shown.slice(start, start + pageSize) : shown;
      const range = compactBookings && shown.length > pageSize ? (start + 1) + '–' + (start + visible.length) : visible.length;
      panel.querySelector('[data-count]').textContent = t('عرض ', 'Showing ') + range + t(' من ', ' of ') + bookings.length + t(' حجز', ' bookings');
      if (compactBookings) {
        WusoolUI.html(panel.querySelector('[data-pagination]'), [
          [page - 1, t('السابق', 'Previous'), 'bi-chevron-left', page === 1],
          [page, String(page), '', false],
          [page + 1, t('التالي', 'Next'), 'bi-chevron-right', page === pages],
        ].map(([target, label, symbol, disabled]) => symbol
          ? `<button type="button" data-page="${target}" aria-label="${label}" ${disabled ? 'disabled' : ''}><i class="bi ${symbol}" aria-hidden="true"></i></button>`
          : `<span aria-current="page">${label}</span>`).join(''));
      }

      WusoolUI.html(
        panel.querySelector('[data-rows]'),
        visible.length
          ? visible
              .map((b) => {
                const branch = branches.find((x) => x.id === b.branchId),
                  user = users.find((x) => x.id === b.userId);
                const ref = String(b.reference || b.id), refHex = ref.replace(/^[A-Za-z]+-/, "").replace(/-/g, "").match(/^([0-9A-Fa-f]{8,})$/), shortRef = refHex ? '#' + refHex[1].slice(0, 6).toUpperCase() : ref;
                const place = String(b.branchName || b.locationSnapshot?.branchName || branch?.branchName || branch?.name || t('فرع غير متاح حاليًا', 'Branch no longer available'));
                const [placeOrg, placeBranch] = place.includes(' — ') ? place.split(' — ') : ['', place];
                const who = String(user?.name || (!organization && !admin ? account.name : b.visitorName || b.userId) || '');
                const when = new Date(`${b.date}T${b.time || '00:00'}`);
                const dateText = Number.isNaN(+when) ? esc(b.date) : esc(new Intl.DateTimeFormat(document.documentElement.lang === 'ar' ? 'ar-JO' : 'en-GB', { day: 'numeric', month: 'short', year: 'numeric' }).format(when));
                const rel = (() => { if (Number.isNaN(+when)) return ''; const sec = (when - Date.now()) / 1000, rtf = new Intl.RelativeTimeFormat(document.documentElement.lang === 'ar' ? 'ar' : 'en', { numeric: 'auto' }); for (const [u, n] of [['year', 31536000], ['month', 2592000], ['week', 604800], ['day', 86400], ['hour', 3600], ['minute', 60]]) if (Math.abs(sec) >= n) return rtf.format(Math.round(sec / n), u); return t('الآن', 'now'); })();
                const assisted = b.requiresAssistant || (b.support || []).includes('Staff assistance');
                const tone = { pending: 'amber', confirmed: 'green', 'in-progress': 'sky', completed: 'teal', cancelled: 'red', waitlisted: 'slate' }[b.status] || 'slate';
                const sIcon = { pending: 'bi-hourglass-split', confirmed: 'bi-check2-circle', 'in-progress': 'bi-arrow-repeat', completed: 'bi-patch-check', cancelled: 'bi-x-circle', waitlisted: 'bi-list-ol' }[b.status] || 'bi-dot';
                return `<tr class="vt-row is-${tone}"><td><span class="vt-ref" title="${esc(ref)}"><i class="bi bi-ticket-perforated" aria-hidden="true"></i><bdi>${esc(shortRef)}</bdi></span></td><td><div class="vt-place"><strong dir="auto">${esc(placeBranch)}</strong>${placeOrg ? `<small dir="auto">${esc(placeOrg)}</small>` : ''}</div></td><td><div class="vt-user"><span class="vt-avatar" aria-hidden="true">${esc((who.trim()[0] || '?').toUpperCase())}</span><span dir="auto">${esc(who)}</span></div></td><td><div class="vt-when"><strong>${dateText}</strong><span><em><i class="bi bi-clock" aria-hidden="true"></i> <bdi>${esc(b.time || '')}</bdi></em>${rel ? `<small>${esc(rel)}</small>` : ''}</span></div></td><td>${assisted ? `<span class="vt-assist"><i class="bi bi-person-raised-hand" aria-hidden="true"></i>${t('مساعد', 'Assistant')}</span>` : `<span class="vt-muted">—</span>`}</td><td><span class="vt-status is-${tone}"><i class="bi ${sIcon}" aria-hidden="true"></i>${esc(labels[b.status] || b.status)}</span><small class="vt-journey"><i class="bi bi-signpost" aria-hidden="true"></i>${esc(jlabels[b.journeyState || 'not-started'] || b.journeyState)}</small>${(() => {
                  try {
                    return journey.timing(b).late
                      ? '<small class="vt-warn"><i class="bi bi-exclamation-triangle" aria-hidden="true"></i>' +
                          t('متأخر عن الموعد', 'Late for appointment') +
                          '</small>'
                      : '';
                  } catch {
                    return '';
                  }
                })()}${b.status === 'pending' && b.startPassed ? `<small class="vt-warn"><i class="bi bi-exclamation-triangle" aria-hidden="true"></i>${t('انتهى وقت الموعد — أعد الجدولة أو ألغِه', 'Time passed — reschedule or cancel')}</small>` : ''}${b.scheduleConflict ? `<p class="small mb-0 text-warning">${t('تغيير الدوام: الموعد يحتاج مراجعة', 'Hours changed: appointment needs review')}</p>` : ''}${b.cancellationReason ? `<p class="small mb-0">${esc(b.cancellationReason)}</p>` : ''}</td><td><div class="booking-actions">${!b.interviewId && (admin || (organization && ['pending', 'confirmed'].includes(b.status)) || (!organization && !admin && b.status === 'pending')) ? `<button class="btn btn-sm btn-outline-primary" data-edit="${esc(b.id)}">${t('تعديل الموعد', 'Reschedule')}</button>` : ''}${!b.interviewId && (admin || organization) && ['pending', 'confirmed', 'in-progress'].includes(b.status) ? `<button class="btn btn-sm btn-outline-secondary" data-cancel="${esc(b.id)}">${t('إلغاء', 'Cancel')}</button>` : ''}${(admin || organization) && b.status === 'pending' && !b.startPassed ? `<button class="btn btn-sm btn-outline-success" data-approve="${esc(b.id)}">${t('موافقة', 'Approve')}</button>` : ''}${(admin || organization) && ((b.journeyState === 'arrived' && b.status === 'confirmed' && b.qrVerified?.actorId === (account.accountId||account.id) && Date.now() - Date.parse(b.qrVerified.at) < 600000) || (b.journeyState === 'serving' && b.status === 'in-progress')) ? `<button class="btn btn-sm btn-outline-success" data-progress="${esc(b.id)}">${b.status === 'confirmed' ? t('تم استقبال الزائر', 'Receive visitor') : t('إكمال الزيارة', 'Complete visit')}</button>` : ''}${b.interviewId ? `<a class="btn btn-sm btn-outline-primary" href="./recruitment.html?view=interviews">${t("المقابلة", "Interview")}</a>` : ""}
                ${organization && b.status==='confirmed' && b.journeyState==='arrived' ? `<button class="btn btn-sm btn-outline-primary" data-verify-pass="${esc(b.id)}">${t('تحقق من تصريح الزائر','Verify visitor pass')}</button>` : ''}${journeyButtons(b)}
${!admin &&
  !organization &&
  account.role === 'User' &&
  String(b.userId) === String(account.id) &&
  b.status === 'completed'
    ? hasReviewed(b)
      ? `<span class="badge text-bg-success">
          <i class="bi bi-check-circle" aria-hidden="true"></i>
          ${t('تم التقييم', 'Reviewed')}
        </span>`
      : `<a
          class="btn btn-sm btn-wusool w-review-button"
          data-review-booking="${esc(b.id)}"
          href="./write-review.html?visitId=${encodeURIComponent(b.id)}"
        >
          <i class="bi bi-star-fill" aria-hidden="true"></i>
          ${t('قيّم زيارتك', 'Rate Your Visit')}
        </a>`
    : ''}
${window.WusoolVisitUX?.actions(b, account) || ''}${admin && !b.interviewId ? `<button class="btn btn-sm btn-outline-danger" data-delete="${esc(b.id)}">${t('حذف', 'Delete')}</button>` : ''}</div></td></tr>`;
              })
              .join('')
          : `<tr><td colspan="7" class="booking-empty"><div class="vt-empty"><i class="bi bi-ticket-perforated" aria-hidden="true"></i><strong>${bookings.length ? t('لا توجد حجوزات مطابقة', 'No bookings match these filters') : t('لا توجد تيكتات بعد.', 'No bookings yet')}</strong></div></td></tr>`,
      );
      if (compactBookings) panel.querySelectorAll('.booking-actions').forEach(group => {
        const actions = [...group.children];
        if (actions.length < 2) return;
        const primary = actions.find(action => action.matches('[data-progress],[data-verify-pass],[data-approve]'))
          || actions.find(action => action.matches('[data-edit],[data-journey="history"]')) || actions[0];
        const menu = document.createElement('details');
        menu.className = 'vt-row-menu';
        const summary = document.createElement('summary');
        summary.setAttribute('aria-label', t('المزيد من الإجراءات', 'More actions'));
        summary.textContent = '⋯';
        const items = document.createElement('div');
        for (const action of actions) if (action !== primary) items.append(action);
        menu.append(summary, items);
        group.append(menu);
      });
      if (trackingOnly) panel.querySelectorAll('.booking-actions').forEach(group => {
        const bank = document.createElement('span'); bank.hidden = true; bank.dataset.trackingActions = '';
       [...group.children]
  .filter(n =>
    n.dataset.journey !== 'history' &&
    !n.hasAttribute('data-review-booking') &&
    !n.classList.contains('text-bg-success')
  )
  .forEach(n => bank.append(n));
        group.append(bank); group.querySelector('[data-journey="history"]')?.classList.add('w-track-button');
      });
    };
    const refresh = async () => {
      await WusoolServices.visits?.process();
      placeDetails = organization || admin ? await WusoolServices.getBranches() : (await WusoolServices.places()).items;
      bookings = await WusoolServices.getBookings();
      if (account.role === 'User') {
  const response = await WusoolServices.getReviews();

  if (Array.isArray(response)) {
    reviews = response;
  } else if (Array.isArray(response?.items)) {
    reviews = response.items;
  } else {
    throw new Error('Invalid reviews response');
  }
}
      branches =
        organization || admin
          ? placeDetails
          : (await WusoolServices.places()).items;
      users = admin ? await WusoolServices.getUsers() : [];
      const previousOrganization = organizationFilter.value;
      const organizations = await WusoolServices.portal.organizations();
      const available = organizations.items.filter(o => !organization || o.id === account.id);
      WusoolUI.html(organizationFilter, `<option value="">${t('كل المؤسسات','All organizations')}</option>` + available.map(o => `<option value="${esc(o.id)}">${esc(o.name)}</option>`).join(''));
      organizationFilter.value = available.some(o => o.id === previousOrganization) ? previousOrganization : '';
      syncBranches();
      render();
      window.WusoolVisitUX?.update(bookings, branches);
    };
    window.WusoolVisitUX?.mount(panel, account, refresh);
    const resetPage = () => { page = 1; render(); };
    panel.querySelector('[data-search]').addEventListener('input', resetPage);
    panel.querySelector('[data-status]').addEventListener('change', resetPage);
    panel.querySelector('[data-branch]').addEventListener('change', resetPage);
    dateFilter.addEventListener('change', resetPage);
    panel.querySelector('[data-pagination]')?.addEventListener('click', event => {
      const button = event.target.closest('button[data-page]');
      if (!button || button.disabled) return;
      page = Number(button.dataset.page);
      render();
      const controls = panel.querySelector('[data-pagination]');
      controls.querySelector('button:not(:disabled)')?.focus();
    });
    organizationFilter.addEventListener('change', () => {
      panel.querySelector('[data-branch]').value = '';
      syncBranches();
      render();
    });
    document
      .getElementById('refreshTicketsButton')
      ?.addEventListener('click', () => refresh().catch(showError));
    const editor = async (booking) => {
      const previous = document.activeElement,
        d = document.createElement('dialog');
      d.className = 'wusool-initial-dialog';
      d.setAttribute('aria-labelledby', 'bookingEditorTitle');
      const options = branches
        .filter((b) => ['approved', 'published'].includes(b.status) || (!organization && !admin))
        .map((b) => `<option value="${esc(b.id)}">${esc(b.name)}</option>`)
        .join('');
      WusoolUI.html(
        d,
        `<form><h2 id="bookingEditorTitle">${booking ? t('تعديل موعد التيكت', 'Reschedule ticket') : t('إنشاء تيكت', 'Create ticket')}</h2>${
          !booking || admin
            ? `${
                admin
                  ? `<label>${t('المستخدم', 'User')}<select name="userId" class="form-select" required><option value="">${t('اختر مستخدمًا', 'Select user')}</option>${users
                      .filter((u) => u.role === 'User' && u.status === 'active')
                      .map(
                        (u) =>
                          `<option value="${esc(u.id)}">${esc(u.name)} · ${esc(u.email)}</option>`,
                      )
                      .join('')}</select></label>`
                  : ''
              }<label>${t('الفرع', 'Branch')}<select name="branchId" class="form-select" required><option value="">${t('اختر فرعًا', 'Select branch')}</option>${options}</select></label>`
            : ''
        }<div data-place-details aria-live="polite"></div><label>${t('التاريخ', 'Date')}<input name="date" type="date" class="form-control" required></label><label>${t('الوقت', 'Time')}<input name="time" type="time" class="form-control" required></label>${!organization ? `<label class="d-flex gap-2"><input name="requiresAssistant" type="checkbox">${t('أحتاج شخصًا للمساعدة', 'A person is needed to assist')}</label>` : ''}${booking && (admin || organization) ? `<label>${t('سبب تعديل الموعد', 'Reason for changing appointment')}<textarea name="reason" class="form-control" required minlength="3" maxlength="1000"></textarea></label>` : ''}<label>${t('مدة الزيارة المتوقعة بالدقائق', 'Expected visit duration (minutes)')}<select name="durationMinutes" class="form-select"><option value="30">30</option><option value="15">15</option><option value="60">60</option><option value="90">90</option><option value="120">120</option></select></label><p data-error role="alert"></p><div class="initial-actions"><button type="button" class="btn btn-outline-secondary" data-close>${t('إلغاء', 'Cancel')}</button><button type="submit" class="btn btn-wusool">${t('حفظ', 'Save')}</button></div></form>`,
      );
      document.body.appendChild(d);
      const form = d.querySelector('form');
      if (booking) {
        if (admin) {
          form.elements.userId.value = booking.userId;
          if (booking.status === 'confirmed') form.elements.userId.disabled = true;
          form.elements.branchId.value = booking.branchId;
        }
        form.elements.durationMinutes.value = String(booking.durationMinutes || 30);
        form.elements.date.value = booking.date;
        form.elements.time.value = booking.time;
        if (form.elements.requiresAssistant)
          form.elements.requiresAssistant.checked =
            booking.requiresAssistant || (booking.support || []).includes('Staff assistance');
      }
      const serviceEditor = WusoolTicketServicesUI.editor(d, booking);
      let locationPreview = null;
      let busy = false;
      const close = () => {
        if (busy) return;
        locationPreview?.destroy();
        document.removeEventListener('wxi:language', updateDetails);
        serviceEditor.destroy();
        d.close();
        d.remove();
        previous?.focus();
      };
      d.querySelector('[data-close]').addEventListener('click', close);
      d.addEventListener('cancel', (e) => {
        e.preventDefault();
        close();
      });
      const updateDetails = () => {
        locationPreview?.destroy();
        const selectedId = form.elements.branchId?.value || booking?.branchId;
        const selected =
          placeDetails.find((p) => p.id === selectedId) ||
          branches.find((p) => p.id === selectedId);
        WusoolUI.html(
          d.querySelector('[data-place-details]'),
          WusoolTicketPlaceDetails.render(selected, document.documentElement.lang === 'ar'),
        );
        if (selected && window.WusoolLocationUI) {
          const host = document.createElement('section');
          d.querySelector('[data-place-details]').append(host);
          locationPreview = window.WusoolLocationUI.mount(host, { value: selected });
        }
      };
      form.elements.branchId?.addEventListener('change', updateDetails);
      document.addEventListener('wxi:language', updateDetails);
      updateDetails();
      const validateSchedule = () => {
        const branch =
          placeDetails.find((p) => p.id === (form.elements.branchId?.value || booking?.branchId)) ||
          branches.find((p) => p.id === booking?.branchId);
        const date = form.elements.date,
          time = form.elements.time;
        date.setCustomValidity('');
        time.setCustomValidity('');
        if (!branch || !date.value) return;
        const special = (branch.specialHours || []).find((x) => x.date === date.value);
        if (special?.status === 'closed' || (branch.closedDates || []).includes(date.value)) {
          date.setCustomValidity(t('الفرع مغلق في هذا اليوم', 'The branch is closed on this date'));
          return;
        }
        const day = new Intl.DateTimeFormat('en-US', { timeZone: 'UTC', weekday: 'long' }).format(
          new Date(date.value + 'T00:00:00Z'),
        );
        const hours =
          special?.status === 'custom'
            ? special
            : Array.isArray(branch.workingHours)
              ? branch.workingHours.find(
                  (h) => String(h.day || h.name).toLowerCase() === day.toLowerCase(),
                )
              : branch.workingHours?.[day] || branch.workingHours?.[day.toLowerCase()];
        if (hours && (hours.isClosed || hours.closed || hours.isOpen === false))
          date.setCustomValidity(t('الفرع مغلق في هذا اليوم', 'The branch is closed on this day'));
        else if (
          hours &&
          time.value &&
          (time.value < (hours.openTime || hours.open || '00:00') ||
            time.value >= (hours.closeTime || hours.close || '24:00'))
        )
          time.setCustomValidity(
            t('اختر وقتًا ضمن أوقات عمل الفرع', 'Choose a time during branch working hours'),
          );
      };
      form.elements.date.addEventListener('change', validateSchedule);
      form.elements.time.addEventListener('change', validateSchedule);
      form.elements.branchId?.addEventListener('change', validateSchedule);
      const jordanParts = Object.fromEntries(
        new Intl.DateTimeFormat('en-GB', {
          timeZone: 'Asia/Amman',
          year: 'numeric',
          month: '2-digit',
          day: '2-digit',
        })
          .formatToParts(new Date())
          .map((x) => [x.type, x.value]),
      );
      form.elements.date.min = jordanParts.year + '-' + jordanParts.month + '-' + jordanParts.day;
      const retryKey = crypto.randomUUID();
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        validateSchedule();
        if (busy || !serviceEditor.validate() || !form.reportValidity()) return;
        busy = true;
        const submit = d.querySelector('[type="submit"]');
        submit.disabled = true;
        try {
          const input = {
            ...(booking ? { expectedRevision: booking.revision || 0 } : {}),
            date: form.elements.date.value,
            time: form.elements.time.value,
            durationMinutes: Number(form.elements.durationMinutes.value),
            serviceId: serviceEditor.selection(),
            reason: form.elements.reason?.value.trim() || '',
          };
          if (form.elements.requiresAssistant)
            input.requiresAssistant = form.elements.requiresAssistant.checked;
          if (booking)
            await WusoolServices.updateBooking(booking.id, {
              ...input,
              ...(admin
                ? { userId: form.elements.userId.value, branchId: form.elements.branchId.value }
                : {}),
            });
          else {
            const candidate = {
              ...input,
              branchId: form.elements.branchId.value,
              ...(admin ? { userId: form.elements.userId.value } : {}),
            };
            try {
              await WusoolServices.createBooking(candidate, retryKey);
            } catch (error) {
              if (
                error.code !== 'ASSISTANCE_CAPACITY' ||
                !(await confirmAction(
                  t(
                    'الساعة ممتلئة. الانضمام لقائمة الانتظار؟',
                    'This hour is full. Join the waitlist?',
                  ),
                ))
              )
                throw error;
              await WusoolServices.visits.joinWaitlist(candidate, retryKey);
            }
          }
          await refresh();
          busy = false;
          close();
        } catch (error) {
          d.querySelector('[data-error]').textContent = error.message;
          busy = false;
          submit.disabled = false;
        }
      });
      d.showModal();
      d.querySelector('input,select')?.focus();
    };
    const confirmAction = (message, needsReason = false) =>
      new Promise((resolve) => {
        const d = document.createElement('dialog');
        d.className = 'wusool-initial-dialog';
        WusoolUI.html(
          d,
          `<p>${esc(message)}</p>${needsReason ? `<label>${t('سبب الإلغاء', 'Cancellation reason')}<textarea class="form-control" required maxlength="1000" rows="3"></textarea></label>` : ''}<div class="initial-actions"><button class="btn btn-outline-secondary" data-no>${t('إلغاء', 'Cancel')}</button><button class="btn btn-wusool" data-yes>${t('تأكيد', 'Confirm')}</button></div>`,
        );
        document.body.appendChild(d);
        const finish = (v) => {
          d.close();
          d.remove();
          resolve(v);
        };
        d.querySelector('[data-no]').onclick = () => finish(false);
        d.querySelector('[data-yes]').onclick = () => {
          const reason = d.querySelector('textarea');
          if (needsReason && !reason.value.trim()) {
            reason.setCustomValidity(t('اكتب سبب الإلغاء', 'Enter a cancellation reason'));
            reason.reportValidity();
            return;
          }
          finish(needsReason ? reason.value.trim() : true);
        };
        d.querySelector('textarea')?.addEventListener('input', (e) =>
          e.target.setCustomValidity(''),
        );
        d.addEventListener('cancel', (e) => {
          e.preventDefault();
          finish(false);
        });
        d.addEventListener('focusin', (e) => e.stopPropagation());
        d.showModal();
      });
    window.WusoolBookingConfirm = confirmAction;
    WusoolUI.listen(panel, 'click', async (e) => {
      try {
        const button = e.target.closest('button');
        if (!button) return;
        if(button.dataset.verifyPass){const id=button.dataset.verifyPass;const go=()=>window.WusoolPassScanner.open({t,verify:payload=>WusoolServices.visits.verify(id,payload),done:refresh});if(window.WusoolPassScanner)go();else{const s=document.createElement('script');s.src='/assets/wusool-pass-scanner.js';s.onload=go;s.onerror=async ()=>(await WusoolDialog.alert(t('تعذّر تحميل ماسح الرموز.','The pass scanner could not load.')));document.head.append(s);}return;}
        if(button.dataset.journey){const booking=bookings.find(x=>String(x.id)===String(button.dataset.id));if(booking)await journeyDialog(booking,button.dataset.journey);return;}
        if (button.hasAttribute('data-new')) throw Error(t('إنشاء حجز نيابة عن زائر غير معتمد بعد','Booking on behalf of a visitor is not approved yet'));
        if (button.dataset.edit) return editor(bookings.find((b) => b.id === button.dataset.edit));
        if (button.dataset.progress) {
          const b = bookings.find((x) => x.id === button.dataset.progress);
          if (!(await confirmAction(t('تحديث حالة الزيارة؟', 'Update visit status?')))) return;
          await WusoolServices.bookingStatus(
            b.id,
            b.status === 'confirmed' ? 'in-progress' : 'completed',
            '',
            b.revision,
          );
          await refresh();
          return;
        }
        if (button.dataset.approve) {
          if (!(await confirmAction(t('الموافقة على الحجز؟', 'Approve this booking?')))) return;
          await WusoolServices.bookingStatus(
            button.dataset.approve,
            'confirmed',
            '',
            bookings.find((b) => b.id === button.dataset.approve)?.revision,
          );
          await refresh();
          return;
        }
        if (button.dataset.cancel || button.dataset.delete) {
          const reason = await confirmAction(
            t('هل أنت متأكد؟', 'Are you sure?'),
            Boolean(button.dataset.cancel),
          );
          if (!reason) return;
          if (button.dataset.delete) await WusoolServices.deleteBooking(button.dataset.delete);
          else
            await WusoolServices.bookingStatus(
              button.dataset.cancel,
              'cancelled',
              typeof reason === 'string' ? reason : '',
              bookings.find((b) => b.id === button.dataset.cancel)?.revision,
            );
          await refresh();
        }
      } catch (error) {
        showError(error);
      }
    });
    // Track Visit for Organization/Admin roles: same layout and styles as the visitor modal
    // (/assets/track-visit.css). Timeline left; branch map, place and role actions right.
    const trackVisitDialog = async (booking) => {
      const d = document.createElement('dialog');
      d.className = 'wusool-initial-dialog tv-modal tv-dialog';
      d.setAttribute('aria-labelledby', 'tv-title');
      const fmt = (at) => at ? new Intl.DateTimeFormat(ar ? 'ar-JO' : 'en-GB', { timeZone: 'Asia/Amman', dateStyle: 'medium', timeStyle: 'short' }).format(new Date(at)) : '';
      const current = () => bookings.find((x) => String(x.id) === String(booking.id)) || booking;
      const icon = (name) => `<i class="bi bi-${name}" aria-hidden="true"></i>`;
      WusoolUI.html(d, `<form class="tv-form" novalidate>
        <header class="modal-header tv-head">
          <span class="tv-icon" aria-hidden="true">${icon('pin-map')}</span>
          <div class="tv-titles"><h2 id="tv-title">${t('تتبع الزيارة', 'Track Visit')}</h2><p class="tv-subtitle" data-subtitle></p></div>
          <span class="tv-status" data-status role="status"></span>
          <button type="button" class="icon-btn tv-close" data-close aria-label="${t('إغلاق', 'Close')}">${icon('x-lg')}</button>
        </header>
        <div class="tv-cols">
          <section class="tv-panel tv-progress" aria-labelledby="tv-progress-title">
            <h3 class="tv-panel-title" id="tv-progress-title">${t('تقدم الزيارة', 'Visit Progress')}</h3>
            <div class="timeline tv-timeline" data-timeline aria-live="polite"></div>
            <p class="tv-reference">${t('المرجع', 'Reference')}: <bdi>${esc(booking.reference || booking.id)}</bdi></p>
          </section>
          <section class="tv-panel tv-location" aria-labelledby="tv-location-title">
            <h3 class="tv-panel-title" id="tv-location-title">${t('موقع الفرع', 'Branch Location')}</h3>
            <div class="tv-map-host" data-map-host></div>
            <article class="tv-place" data-place></article>
            <div class="tv-buttons" data-actions></div>
            <p class="tv-note">${t('يظهر موقع الزائر فقط أثناء مشاركته له بإذنه. تتوقف التحديثات المباشرة عند إغلاق هذه النافذة.', 'The visitor’s location appears only while they choose to share it. Live updates stop when you close this window.')}</p>
            <p data-error role="alert"></p>
          </section>
        </div>
        <details class="history-panel tv-history"><summary>${t('سجل التحديثات · توقيت الأردن', 'Update history · Jordan time')}</summary><ol data-history></ol></details>
      </form>`);
      document.body.append(d);
      const previous = document.activeElement;
      let outdoorCleanup = null, timer = null, signature = '';
      const close = () => {
        clearInterval(timer);
        window.removeEventListener('wusool:data-changed', draw);
        outdoorCleanup?.();
        d.close();
        d.remove();
        previous?.focus();
      };
      d.querySelector('[data-close]').onclick = close;
      d.addEventListener('cancel', (e) => { e.preventDefault(); close(); });
      d.querySelector('form').onsubmit = (e) => e.preventDefault();

      function draw() {
        const b = current();
        const next = JSON.stringify([b.status, b.journeyState, b.revision, (b.journeyHistory || []).length]);
        if (next === signature) return;
        signature = next;
        const status = String(b.status || '').toLowerCase();
        const state = b.journeyState || 'not-started';
        const closed = ['cancelled', 'no-show'].includes(status) || ['cancelled', 'no-show'].includes(state);
        const confirmed = ['confirmed', 'in-progress', 'completed'].includes(status);
        const reached = (list) => list.includes(state);
        const at = (to) => (b.journeyHistory || []).filter((h) => h.to === to).map((h) => h.at).pop();
        const steps = [
          [t('تأكيد الموعد', 'Appointment Confirmation'), confirmed ? t('تمت الموافقة على الموعد', 'Appointment approved') : t('بانتظار موافقتكم', 'Awaiting your approval'), confirmed ? 'done' : 'current', confirmed ? 'check-lg' : 'clock', confirmed ? (at('confirmed') || b.updatedAt) : b.createdAt],
          [t('في الطريق', 'On the Way'), t('يظهر عندما يختار الزائر «أنا في الطريق»', 'Shown when the visitor selects “I’m on My Way”'), reached(['on-the-way']) ? 'current' : reached(['arrived', 'serving', 'completed']) ? 'done' : '', 'signpost-2', at('on-the-way')],
          [t('الوصول إلى الفرع', 'Arrival at Branch'), t('يؤكد الزائر وصوله إلى الفرع', 'The visitor confirms arrival at the branch'), reached(['arrived']) ? 'current' : reached(['serving', 'completed']) ? 'done' : '', 'geo-alt', at('arrived')],
          [t('الانتظار في الدور', 'Waiting in Queue'), t('الزائر بانتظار الاستقبال', 'The visitor is waiting for reception'), reached(['arrived']) ? 'current' : reached(['serving', 'completed']) ? 'done' : '', 'hourglass-split', ''],
          [t('تلقي الخدمة', 'Receiving Service'), state === 'completed' ? t('اكتملت الزيارة', 'The visit is complete') : t('يحدّث موظفوكم هذه الحالة', 'Updated by your staff'), state === 'serving' ? 'current' : state === 'completed' ? 'done' : '', 'flag', at('serving') || at('completed')],
        ];
        const tone = closed ? 'closed' : status === 'completed' || state === 'completed' ? 'done' : status === 'pending' || status === 'waitlisted' ? 'pending' : 'active';
        const pill = d.querySelector('[data-status]');
        pill.className = 'tv-status tv-status--' + tone;
        pill.innerHTML = `${icon(tone === 'pending' ? 'clock' : tone === 'closed' ? 'x-circle' : 'check-circle')}<span>${esc(closed ? jlabels[state] || labels[status] || status : labels[status] || status)}</span>`;
        d.querySelector('[data-timeline]').innerHTML = steps.map(([title, text, cls, ic, when]) => `<div class="timeline-step ${closed ? '' : cls}"><span>${icon(cls === 'done' ? 'check-lg' : ic)}</span><div><h3>${esc(title)}</h3><p>${esc(text)}</p>${when ? `<small class="muted">${esc(fmt(when))}</small>` : ''}</div></div>`).join('');
        const branch = branches.find((x) => String(x.id) === String(b.branchId || b.placeId));
        const orgName = account.organizationName || branch?.organizationName || '';
        // English names/places come from the translation records when the UI is in English.
        const english = document.documentElement.lang !== 'ar';
        const branchName = (english && b.branchNameEn) || b.branchName || branch?.branchName || branch?.name || '';
        const city = (english && b.cityEn) || b.city || branch?.city || '';
        const address = (english && b.addressEn) || b.address || '';
        d.querySelector('[data-subtitle]').innerHTML = [orgName, branchName !== orgName ? branchName : '', city].filter(Boolean).map((x) => `<bdi>${esc(x)}</bdi>`).join(' <span aria-hidden="true">·</span> ');
        d.querySelector('[data-place]').innerHTML = `<span class="tv-place-icon" aria-hidden="true">${icon('buildings')}</span><div class="tv-place-text"><h4><bdi>${esc([orgName, branchName].filter(Boolean).join(' — '))}</bdi></h4>${[address, city].filter(Boolean).length ? `<p><bdi>${esc([address, city].filter(Boolean).join(', '))}</bdi></p>` : ''}<p class="tv-service"><bdi>${esc(b.serviceName || '')}</bdi> · <bdi dir="ltr">${esc(b.date || '')} ${esc(b.time || '')}</bdi></p></div>`;
        const lat = Number(b.latitude), lng = Number(b.longitude);
        const maps = Number.isFinite(lat) && Number.isFinite(lng) && b.latitude != null
          ? `https://www.google.com/maps/search/?api=1&query=${lat},${lng}`
          : `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent([b.address, b.city].filter(Boolean).join(' '))}`;
        // Same role-aware journey actions as the bookings table (never "history" again).
        const roleActions = journeyButtons(b).replace(/<button[^>]*data-journey="history"[^>]*>[\s\S]*?<\/button>/, '');
        d.querySelector('[data-actions]').innerHTML = `<a class="btn btn-outline-wusool tv-btn" target="_blank" rel="noopener noreferrer" href="${esc(maps)}">${icon('geo-alt-fill')} ${t('فتح في خرائط Google', 'Open in Google Maps')}</a>${roleActions}`;
        d.querySelectorAll('[data-actions] [data-journey]').forEach((button) => {
          button.onclick = async () => { close(); await journeyDialog(current(), button.dataset.journey); };
        });
        d.querySelector('[data-history]').innerHTML = (b.journeyHistory || []).map((h) => `<li><strong>${esc(jlabels[h.to] || h.to)}</strong> · ${esc(h.actorName || h.actorRole || '')}<br><small>${esc(fmt(h.at))}</small>${h.reason ? `<p>${esc(h.reason)}</p>` : ''}</li>`).join('') || `<li>${t('لا توجد حركة بعد', 'No history yet')}</li>`;
      }
      draw();
      d.showModal();
      // Live status: the page keeps refreshing `bookings`; redraw only when this booking changes.
      timer = setInterval(draw, 4000);
      window.addEventListener('wusool:data-changed', draw);
      if (window.WusoolOutdoor) {
        try { outdoorCleanup = await WusoolOutdoor.mount(d.querySelector('[data-map-host]'), booking, { organization: account.role === 'Organization' || admin }); }
        catch (error) { d.querySelector('[data-error]').textContent = error.message; }
      } else {
        d.querySelector('[data-map-host]').innerHTML = `<p class="outdoor-map-state" data-state="error" role="status">${t('مكوّن الخريطة غير متاح.', 'The live map component is unavailable.')}</p>`;
      }
      if (!d.isConnected) outdoorCleanup?.();
    };
    const journeyDialog = async (booking, action) => {
      if (action === 'history') return trackVisitDialog(booking);
      const d = document.createElement('dialog');
      d.className = 'wusool-initial-dialog';
      const title =
        action === 'history'
          ? t('سجل حركة الحجز', 'Booking timeline')
          : t('تحديث رحلة الزائر', 'Update visitor journey');
      WusoolUI.html(
        d,
        `<form><h2>${title}</h2><p>${esc(booking.reference)}</p>${action === 'history' ? `<ol>${(booking.journeyHistory || []).map((h) => `<li><strong>${esc(jlabels[h.to] || h.to)}</strong> · ${esc(h.actorName || h.actorRole)}<br>${esc(new Intl.DateTimeFormat(ar ? 'ar-JO' : 'en-GB', { timeZone: 'Asia/Amman', dateStyle: 'medium', timeStyle: 'short' }).format(new Date(h.at)))}<p>${esc(h.reason || '')}</p></li>`).join('') || t('لا توجد حركة بعد', 'No history yet')}</ol>` : `<p>${esc(jlabels[action === 'depart' ? 'on-the-way' : action === 'arrive' ? 'arrived' : action] || action)}</p>`}${
          action === 'correct'
            ? `<label>${t('الحالة الجديدة', 'New state')}<select name="journeyState" class="form-select">${Object.entries(
                jlabels,
              )
                .map(([key, label]) => `<option value="${key}">${label}</option>`)
                .join('')}</select></label>`
            : ''
        }${['correct', 'no-show'].includes(action) ? `<label>${t('السبب الذي يظهر للمستخدم', 'Reason visible to the user')}<textarea name="reason" required minlength="3" maxlength="1000" class="form-control"></textarea></label>` : ''}<p data-error role="alert"></p><div class="initial-actions"><button type="button" data-close class="btn btn-outline-secondary">${t('إغلاق', 'Close')}</button>${action !== 'history' ? `<button type="submit" class="btn btn-wusool">${t('تأكيد', 'Confirm')}</button>` : ''}</div></form>`,
      );
      document.body.append(d);
      const previous = document.activeElement;
      let trackingCleanup;let outdoorCleanup;
      const close = () => {
        trackingCleanup?.();outdoorCleanup?.();
        d.close();
        d.remove();
        previous?.focus();
      };
      d.querySelector('[data-close]').onclick = close;
      d.addEventListener('cancel', (e) => {
        e.preventDefault();
        close();
      });
      d.querySelector('form').onsubmit = async (e) => {
        e.preventDefault();
        if (!e.currentTarget.reportValidity()) return;
        const submit=e.currentTarget.querySelector('[type=submit]');if(submit.disabled)return;submit.disabled=true;
        try {
          const current=bookings.find(x=>String(x.id)===String(booking.id))||booking;
          await journey.change(booking.id, action, {
            expectedRevision: current.revision || 0,
            reason: e.currentTarget.elements.reason?.value.trim() || '',
            patch: { journeyState: e.currentTarget.elements.journeyState?.value },
          });
          await refresh();
          close();
        } catch (error) {
          d.querySelector('[data-error]').textContent = error.message;
        } finally {if(submit.isConnected)submit.disabled=false;}
      };
      d.showModal();
      if(action==='history'&&window.WusoolOutdoor)outdoorCleanup=await WusoolOutdoor.mount(d,booking,{organization:account.role==='Organization'});
      if (action === 'history' && window.WusoolBookingTracking) {
        trackingCleanup = WusoolBookingTracking.mount(d, {
          booking, account, panel, close,
          depart: async () => {const current=bookings.find(x=>String(x.id)===String(booking.id));if(!current)throw new Error(t('الحجز غير متاح','Booking unavailable'));await journey.change(current.id,'depart',{expectedRevision:current.revision||0});await refresh();},
          read: () => { const current = bookings.find((x) => x.id === booking.id); return { booking: current, branch: branches.find((x) => String(x.id) === String(current?.branchId || current?.placeId)) }; },
        });
      }
    };
    const tick = () => {
      panel.querySelector('[data-jordan-clock]').textContent =
        t('توقيت الأردن الآن: ', 'Jordan time now: ') +
        new Intl.DateTimeFormat(ar ? 'ar-JO' : 'en-GB', {
          timeZone: 'Asia/Amman',
          dateStyle: 'medium',
          timeStyle: 'medium',
        }).format(new Date());
    };
    tick();
    const clock = setInterval(tick, 1000),
      updates = setInterval(() => refresh().catch(showError), 15000);
    window.addEventListener(
      'pagehide',
      () => {
        clearInterval(clock);
        clearInterval(updates);
      },
      { once: true },
    );
    window.addEventListener('wusool:data-changed', () => refresh().catch(showError));
    // Language switch: redraw rows/labels in the new language.
    document.addEventListener('wusool:preferences', (e) => { if (e.detail?.language) refresh().catch(showError); });
    
    window.addEventListener('focus', () => refresh().catch(showError));
    window.WusoolLive?.watch('booking-tickets', refresh);
    await refresh();
    // Recruitment links use the existing authorized Track dialog, not a second tracker.
    const linkedId = new URLSearchParams(location.search).get('booking');
    const linkedBooking = linkedId && bookings.find(x => String(x.id) === linkedId);
    if (linkedBooking) await journeyDialog(linkedBooking, 'history');
  });
});
