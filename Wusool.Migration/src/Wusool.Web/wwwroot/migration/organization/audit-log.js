'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  const byId = id => document.getElementById(id);
  const ar = () => document.documentElement.lang === 'ar';
  const t = (en, arabic) => ar() ? arabic : en;
  const pageSize = 10;
  let page = 1;
  const dayKey = date => new Intl.DateTimeFormat('sv-SE', { timeZone: 'Asia/Amman' }).format(date);
  const actionTone = action => {
    const tokens = String(action || '').toLowerCase().split(/[^a-z]+/);
    const has = (...verbs) => verbs.some(verb => tokens.includes(verb));
    if (has('delete', 'deleted', 'remove', 'removed', 'purge', 'purged', 'revoke', 'revoked', 'suspend', 'suspended', 'cancel', 'cancelled', 'canceled', 'archive', 'archived')) return 'danger';
    if (has('confirm', 'confirmed', 'approve', 'approved', 'publish', 'published')) return 'approved';
    if (has('create', 'created', 'add', 'added', 'login')) return 'success';
    if (has('update', 'updated', 'change', 'changed', 'save', 'saved', 'edit', 'edited', 'export', 'exported')) return 'info';
    return 'neutral';
  };
  const actionLabel = action => String(action || '').replaceAll(/[-_]+/g, ' ').replace(/^./, letter => letter.toUpperCase());
  let auditActivities = [];
  let filteredActivities = [];
  let auditDetailsModal = null;
  WusoolUI.ready(async () => {
    await initializeAuditLog();
  });
  const initializeAuditLog = async () => {
    try {
      const response = await WusoolHttp.request('/organizations/me/history');
      if (!Array.isArray(response.items)) throw new Error('Invalid audit history response');
      auditActivities = response.items;
      if (response.limit && auditActivities.length >= response.limit) {
        byId('auditScope').textContent = t('Showing the latest ' + response.limit + ' available activities.', 'عرض أحدث ' + response.limit + ' نشاط متاح.');
      }
    } catch {
      byId('auditScope').textContent = t('Audit history could not be loaded.', 'تعذر تحميل سجل النشاط.');
      return;
    }
    for (const [id, field] of [['actorFilter', 'actor'], ['actionTypeFilter', 'action']]) {
      const values = [...new Set(auditActivities.map(activity => activity[field]).filter(Boolean))].sort();
      for (const value of values) byId(id).add(new Option(field === 'action' ? actionLabel(value) : value, value));
    }
    filteredActivities = [...auditActivities];
    const modalElement = document.getElementById('auditDetailsModal');
    if (modalElement) {
      auditDetailsModal = new bootstrap.Modal(modalElement);
    }
    updateStatistics();
    renderAuditActivities(filteredActivities);
    connectAuditEvents();
  };
  const connectAuditEvents = () => {
    WusoolUI.listen(byId('auditFilterForm'), 'submit', event => {
      event.preventDefault();
      applyAuditFilters();
    });
    WusoolUI.listen(byId('actorFilter'), 'change', applyAuditFilters);
    byId('auditPages').addEventListener('click', event => {
      const button = event.target.closest('button[data-audit-page]');
      if (!button || button.disabled) return;
      page = Number(button.dataset.auditPage);
      renderAuditActivities(filteredActivities);
      byId('auditPages').querySelector('[aria-current="page"]')?.focus();
    });
    WusoolUI.listen(document.getElementById('auditSearch'), 'input', applyAuditFilters);
    WusoolUI.listen(document.getElementById('actionTypeFilter'), 'change', applyAuditFilters);
    WusoolUI.listen(document.getElementById('dateFilter'), 'change', applyAuditFilters);
    WusoolUI.listen(document.getElementById('clearFiltersButton'), 'click', resetAuditFilters);
    WusoolUI.listen(document.getElementById('emptyResetButton'), 'click', resetAuditFilters);
    WusoolUI.listen(document.getElementById('exportAuditButton'), 'click', exportAuditLog);
  };
  const applyAuditFilters = () => {
    const searchValue = document.getElementById('auditSearch').value.trim().toLowerCase();
    const selectedType = document.getElementById('actionTypeFilter').value;
    const selectedActor = byId('actorFilter').value;
    const selectedDate = document.getElementById('dateFilter').value;
    filteredActivities = auditActivities.filter((activity) => {
      const searchableContent = [
        activity.action,
        activity.actor,
        activity.target,
        activity.description,
        activity.type,
      ]
        .join(' ')
        .toLowerCase();
      const matchesSearch = searchableContent.includes(searchValue);
      const matchesType = selectedType === 'all' || activity.action === selectedType;
      const matchesDate = checkDateFilter(activity.createdAt, selectedDate);
      return matchesSearch && matchesType && matchesDate && (selectedActor === 'all' || activity.actor === selectedActor);
    });
    page = 1;
    renderAuditActivities(filteredActivities);
  };
  const checkDateFilter = (createdAt, selectedDate) => {
    if (selectedDate === 'all') {
      return true;
    }
    const activityDate = new Date(createdAt);
    const currentDate = new Date();
    if (!Number.isFinite(+activityDate)) return false;
    if (selectedDate === 'today') return dayKey(activityDate) === dayKey(currentDate);
    const days = selectedDate === '7-days' ? 7 : 30;
    const first = new Date(+currentDate - (days - 1) * 86400000);
    const activityDay = dayKey(activityDate);
    return activityDay >= dayKey(first) && activityDay <= dayKey(currentDate);
  };
  const resetAuditFilters = () => {
    byId('auditSearch').value = '';
    for (const id of ['actorFilter', 'actionTypeFilter', 'dateFilter']) byId(id).value = 'all';
    applyAuditFilters();
  };
  const renderAuditActivities = activities => {
    const tableBody = byId('auditTableBody');
    const last = Math.max(1, Math.ceil(activities.length / pageSize));
    page = Math.min(page, last);
    const start = (page - 1) * pageSize, end = Math.min(start + pageSize, activities.length);
    byId('resultsCount').textContent = activities.length
      ? t(`Showing ${start + 1} to ${end} of ${activities.length} activities`, `عرض ${start + 1} إلى ${end} من ${activities.length} نشاط`)
      : t('No matching activities', 'لا توجد أنشطة مطابقة');
    byId('emptyState').classList.toggle('d-none', activities.length > 0);
    byId('auditTableCard').querySelector('.table-responsive').hidden = !activities.length;
    WusoolUI.html(tableBody, activities.slice(start, end).map(activity => {
      const type = getTypeInformation(activity.type);
      const time = formatDateTime(activity.createdAt);
      const actor = String(activity.actor || '—');
      const tone = actionTone(activity.action);
      return `<tr class="audit-row is-${tone}">
        <td><div class="activity-date"><strong><i class="bi bi-calendar3 me-2" aria-hidden="true"></i>${time.date}</strong><span>${time.time}</span></div></td>
        <td><div class="audit-actor"><span aria-hidden="true">${escapeHtml(actor[0].toUpperCase())}</span><bdi>${escapeHtml(actor)}</bdi></div></td>
        <td><span class="audit-action"><i class="bi ${type.icon}" aria-hidden="true"></i>${escapeHtml(actionLabel(activity.action))}</span></td>
        <td class="audit-detail">${escapeHtml(activity.description || type.label)}${activity.target ? `<small><bdi>${escapeHtml(activity.target)}</bdi></small>` : ''}</td>
        <td><bdi>${escapeHtml(activity.ipAddress || '—')}</bdi></td>
        <td><button type="button" class="details-button" data-activity-id="${escapeHtml(activity.id)}" aria-label="${t('View activity details', 'عرض تفاصيل النشاط')}"><i class="bi bi-three-dots" aria-hidden="true"></i></button></td>
      </tr>`;
    }).join(''));
    const pages = [...new Set([1, page - 1, page, page + 1, last])].filter(n => n >= 1 && n <= last).sort((a, b) => a - b);
    const navButton = (target, text, aria, disabled = false) =>
      `<button type="button" data-audit-page="${target}" aria-label="${aria}" ${target === page && !disabled ? 'aria-current="page"' : ''} ${disabled ? 'disabled' : ''}>${text}</button>`;
    byId('auditPages').hidden = !activities.length;
    WusoolUI.html(byId('auditPages'),
      navButton(page - 1, '‹', t('Previous page', 'الصفحة السابقة'), page === 1)
      + pages.map((number, index) => (index > 0 && number - pages[index - 1] > 1 ? '<span aria-hidden="true">…</span>' : '')
        + navButton(number, number, t('Page ', 'الصفحة ') + number)).join('')
      + navButton(page + 1, '›', t('Next page', 'الصفحة التالية'), page === last));
    connectDetailsButtons();
  };
  const connectDetailsButtons = () => {
    const detailsButtons = document.querySelectorAll('[data-activity-id]');
    detailsButtons.forEach((button) => {
      WusoolUI.listen(button, 'click', () => {
        const activityId = String(button.dataset.activityId);
        showActivityDetails(activityId);
      });
    });
  };
  const showActivityDetails = (activityId) => {
    const selectedActivity = auditActivities.find((activity) => {
      return activity.id === activityId;
    });
    if (!selectedActivity) {
      return;
    }
    const typeInformation = getTypeInformation(selectedActivity.type);
    const formattedDate = formatDateTime(selectedActivity.createdAt);
    const modalIcon = document.getElementById('modalActivityIcon');
    modalIcon.className = `activity-icon ${selectedActivity.type}`;
    WusoolUI.html(
      modalIcon,
      `
        <i class="bi ${typeInformation.icon}"></i>
    `,
    );
    document.getElementById('modalAction').textContent = selectedActivity.action;
    document.getElementById('modalType').textContent = typeInformation.label;
    document.getElementById('modalDate').textContent =
      `${formattedDate.date} at ${formattedDate.time}`;
    document.getElementById('modalActor').textContent = selectedActivity.actor;
    document.getElementById('modalTarget').textContent = selectedActivity.target;
    document.getElementById('modalDescription').textContent = selectedActivity.description;
    document.getElementById('modalIpAddress').textContent = selectedActivity.ipAddress || '—';
    document.getElementById('modalDevice').textContent = selectedActivity.device || '—';
    auditDetailsModal.show();
  };
  const updateStatistics = () => {
    const todayCount = auditActivities.filter((activity) => {
      return checkDateFilter(activity.createdAt, 'today');
    }).length;
    byId('totalActivities').textContent = auditActivities.length;
    byId('todayActivities').textContent = todayCount;
    byId('actorActivities').textContent = new Set(auditActivities.map(activity => activity.actor).filter(Boolean)).size;
    byId('criticalActivities').textContent = auditActivities.filter(activity => actionTone(activity.action) === 'danger').length;
  };
  const getTypeInformation = (type) => {
    const activityTypes = {
      authentication: {
        label: 'Authentication',
        icon: 'bi-shield-lock',
      },
      branch: {
        label: 'Branch Management',
        icon: 'bi-building',
      },
      photos: {
        label: 'Branch Photos',
        icon: 'bi-images',
      },
      review: {
        label: 'AI Report',
        icon: 'bi-stars',
      },
      ticket: {
        label: 'Visitor Ticket',
        icon: 'bi-ticket-perforated',
      },
      subscription: {
        label: 'Subscription',
        icon: 'bi-credit-card',
      },
      settings: {
        label: 'Settings',
        icon: 'bi-gear',
      },
    };
    return (
      activityTypes[type] || {
        label: 'General Activity',
        icon: 'bi-clock-history',
      }
    );
  };
  const formatDateTime = (dateValue) => {
    const date = new Date(dateValue);
    if (!Number.isFinite(+date)) return {date: '—', time: '—'};
    const formattedDate = new Intl.DateTimeFormat(ar() ? 'ar-JO' : 'en-GB', {
      timeZone: 'Asia/Amman',
      year: 'numeric',
      month: 'short',
      day: 'numeric',
    }).format(date);
    const formattedTime = new Intl.DateTimeFormat(ar() ? 'ar-JO' : 'en-GB', {
      timeZone: 'Asia/Amman',
      hour: 'numeric',
      minute: '2-digit',
      second: '2-digit',
    }).format(date);
    return {
      date: formattedDate,
      time: formattedTime,
    };
  };
  const exportAuditLog = () => {
    if (filteredActivities.length === 0) {
      return;
    }
    const headings = [
      'Date',
      'Time',
      'Activity',
      'Type',
      'Actor',
      'Target',
      'Description',
      'IP Address',
      'Device',
    ];
    const rows = filteredActivities.map((activity) => {
      const formattedDate = formatDateTime(activity.createdAt);
      const typeInformation = getTypeInformation(activity.type);
      return [
        formattedDate.date,
        formattedDate.time,
        activity.action,
        typeInformation.label,
        activity.actor,
        activity.target,
        activity.description,
        activity.ipAddress,
        activity.device,
      ];
    });
    const csvContent = [headings, ...rows]
      .map((row) => {
        return row.map((value) => escapeCsvValue(value)).join(',');
      })
      .join('\n');
    const csvFile = new Blob([csvContent], {
      type: 'text/csv;charset=utf-8;',
    });
    const downloadUrl = URL.createObjectURL(csvFile);
    const downloadLink = document.createElement('a');
    downloadLink.href = downloadUrl;
    downloadLink.download = `wusool-audit-log-${getCurrentDateValue()}.csv`;
    document.body.appendChild(downloadLink);
    downloadLink.click();
    downloadLink.remove();
    URL.revokeObjectURL(downloadUrl);
  };
  const escapeCsvValue = (value) => {
    const raw = String(value ?? '');
    const safeValue = (/^[\s]*[=+@-]/.test(raw) || /^[\t\r\n]/.test(raw) ? "'" + raw : raw).replaceAll('"', '""');
    return `"${safeValue}"`;
  };
  const getCurrentDateValue = () => {
    const currentDate = new Date();
    return currentDate.toISOString().split('T')[0];
  };
  const escapeHtml = (value) => {
    const temporaryElement = document.createElement('div');
    temporaryElement.textContent = String(value ?? '');
    return temporaryElement.innerHTML;
  };
});
