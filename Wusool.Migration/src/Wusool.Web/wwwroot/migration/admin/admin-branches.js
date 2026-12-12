'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  try {const bulk=await import('/migration/admin/bulk-booking.js?v=20261109-approval-status');bulk.mountBulkBooking();}
  catch {WusoolUI.message(document.documentElement.lang==='ar'?'تعذر تحميل خيار التفعيل الجماعي؛ أعد تحميل الصفحة.':'Bulk activation could not load; reload the page.','warning');}
  const service = window.WusoolDataService;
  const tableBody = document.getElementById('branchesTableBody');
  const searchInput = document.getElementById('branchSearch');
  const statusFilter = document.getElementById('branchStatusFilter');for(const [value,label] of [['draft','Draft'],['pending-review','Pending review'],['rejected','Rejected']])if(![...statusFilter.options].some(o=>o.value===value))statusFilter.append(new Option(label,value));
  const organizationFilter = document.getElementById('branchOrganizationFilter');
  const cityFilter = document.getElementById('branchCityFilter');
  const pageRange = document.getElementById('branchRange');
  const pager = document.getElementById('branchPager');
  const pageSize = 20;
  let page = 1;
  let tableVersion = 0;
  const countLabel = document.getElementById('branchCount');
  const statsContainer = document.getElementById('branchStats');
  const branchOrganization = document.getElementById('branchOrganization');
  const branchModal = new bootstrap.Modal(document.getElementById('branchModal'));
  const detailsModal = new bootstrap.Modal(document.getElementById('branchDetailsModal'));
  const isApproved=status=>['approved','published'].includes(String(status).toLowerCase());
  const statusLabel=status=>isApproved(status)?'Approved':status;
  let editingBranch=null;
  const formError=document.createElement('p');formError.className='validation';formError.setAttribute('role','alert');document.querySelector('#branchForm .modal-body').prepend(formError);
  const formatDate = (value) => {
    return value ? new Date(value).toLocaleDateString() : '-';
  };
  const badgeClass = (status) => {
    const normalized = String(status).toLowerCase();
    if (normalized === 'approved' || normalized === 'published') {
      return 'badge-soft-success';
    }
    if (normalized === 'pending' || normalized === 'needs review') {
      return 'badge-soft-warning';
    }
    return 'badge-soft-danger';
  };
  const getOrganizationName = async (organizationId) => {
    return (await service.getOrganizationById(organizationId))?.name || 'Unknown Organization';
  };
  const loadOrganizationOptions = async () => {
    const organizations = await service.getOrganizations();
    const options = organizations
      .map(
        (item) => `
                    <option value="${WusoolUI.escape(item.id)}">
                        ${WusoolUI.escape(item.name)}
                    </option>
                `,
      )
      .join('');
    WusoolUI.html(branchOrganization, options);
    WusoolUI.html(
      organizationFilter,
      `
            <option value="">
                All Organizations
            </option>
        ` + options,
    );
    const queryOrganizationId = WusoolAdmin.getQuery('organizationId');
    if (queryOrganizationId && organizations.some(o=>String(o.id)===String(queryOrganizationId)&&!o.isDeleted)) {
      organizationFilter.value = queryOrganizationId;
    } else if(queryOrganizationId) {
      organizationFilter.value='';
      WusoolUI.message(document.documentElement.lang==='ar'?'المؤسسة محذوفة أو غير موجودة. هذه قائمة الفروع المتاحة.':'Organization deleted or not found. Showing available branches.','warning');
      const url=new URL(location.href);url.searchParams.delete('organizationId');history.replaceState(null,'',url);
    }
  };
  const getFiltered = async () => {
    const rows=await service.getBranches({
      search: searchInput.value.trim(),
      status: statusFilter.value==='approved'?'':statusFilter.value,
      organizationId: organizationFilter.value,
    });
    return statusFilter.value==='approved'?rows.filter(item=>isApproved(item.status)):rows;
  };
  const renderStats = async () => {
    const all = await service.getBranches();
    if (cityFilter) {
      const selected = cityFilter.value;
      const cities = [...new Set(all.map(item => item.city).filter(Boolean))].sort((a, b) => a.localeCompare(b));
      cityFilter.replaceChildren(new Option('All Cities', ''), ...cities.map(city => new Option(city, city)));
      cityFilter.value = cities.includes(selected) ? selected : '';
    }
    const approved = all.filter((item) => isApproved(item.status)).length;
    const pending = all.filter((item) => item.status === 'pending').length;
    const average = all.length
      ? Math.round(
          all.reduce((sum, item) => sum + Number(item.accessibilityScore || 0), 0) / all.length,
        )
      : 0;
    const cards = [
      {
        label: 'Branches',
        value: all.length,
        icon: 'bi-geo-alt',
      },
      {
        label: 'Approved',
        value: approved,
        icon: 'bi-check-circle',
      },
      {
        label: 'Pending',
        value: pending,
        icon: 'bi-hourglass-split',
      },
      {
        label: 'Average Score',
        value: `${average}%`,
        icon: 'bi-speedometer2',
      },
    ];
    WusoolUI.html(
      statsContainer,
      cards
        .map(
          (card) => `
                    <div class="col-12 col-sm-6 col-xl-3">
                        <article class="stat-card">
                            <div class="d-flex justify-content-between align-items-start">
                                <div>
                                    <p class="text-secondary mb-2">
                                        ${card.label}
                                    </p>

                                    <div class="metric">
                                        ${card.value}
                                    </div>
                                </div>

                                <span class="stat-icon">
                                    <i class="bi ${card.icon}"></i>
                                </span>
                            </div>
                        </article>
                    </div>
                `,
        )
        .join(''),
    );
  };
  const renderTable = async () => {
    const version = ++tableVersion;
    const results = await getFiltered();
    if (version !== tableVersion) return;
    const city = cityFilter?.value;
    const branches = city ? results.filter(item => item.city === city) : results;
    const totalPages = Math.max(1, Math.ceil(branches.length / pageSize));
    page = Math.min(page, totalPages);
    const start = (page - 1) * pageSize;
    const visible = branches.slice(start, start + pageSize);
    const pageButton = (label, target, accessibleLabel) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'btn btn-sm btn-outline-secondary';
      button.textContent = label;
      button.setAttribute('aria-label', accessibleLabel);
      button.disabled = target < 1 || target > totalPages;
      button.onclick = async () => {
        page = target;
        await renderTable();
        pager?.querySelector('[aria-current="page"]')?.focus();
      };
      return button;
    };
    if (pageRange) pageRange.textContent = branches.length ? `Showing ${start + 1}–${start + visible.length} of ${branches.length} branches` : '';
    if (pager) {
      const first = Math.max(1, Math.min(page - 2, totalPages - 4));
      const buttons = Array.from({ length: Math.min(5, totalPages) }, (_, i) => {
        const target = first + i;
        const button = pageButton(target, target, `Page ${target}`);
        if (target === page) {
          button.className = 'btn btn-sm btn-wusool';
          button.setAttribute('aria-current', 'page');
        }
        return button;
      });
      pager.replaceChildren(pageButton('‹', page - 1, 'Previous page'), ...buttons, pageButton('›', page + 1, 'Next page'));
      pager.hidden = totalPages <= 1;
    }
    countLabel.textContent = `${branches.length} branch${branches.length === 1 ? '' : 'es'}`;
    const markup = visible.length
        ? (
            await WusoolUI.mapAsync(
              visible,
              async (item) => `
                        <tr>
                            <td>${start + visible.indexOf(item) + 1}</td>
                            <td>
                                <div>
                                    <strong class="d-block">
                                        ${WusoolUI.escape(item.name)}
                                    </strong>

                                </div>
                            </td>

                            <td>
                                ${await getOrganizationName(item.organizationId)}
                            </td>

                            <td>
                                ${WusoolUI.escape(item.city || '-')}
                            </td>

                            <td>
                                <span class="score-pill">
                                    ${item.accessibilityScore == null ? '—' : WusoolUI.escape(item.accessibilityScore) + '%'}
                                </span>
                            </td>

                            <td>
                                <span class="badge ${badgeClass(item.status)} text-capitalize">
                                    ${WusoolUI.escape(statusLabel(item.status))}
                                </span>
                            </td>

                            <td>
                                ${formatDate(item.updatedAt)}
                            </td>

                            <td>
                                <div class="branch-actions"><button class="btn btn-sm btn-outline-primary" type="button" data-edit-hours-id="${WusoolUI.escape(item.id)}" data-hours-kind="branches"><i class="bi bi-clock" aria-hidden="true"></i> Working hours</button>
                                    <button
                                        class="btn btn-sm btn-outline-secondary"
                                        data-view-id="${WusoolUI.escape(item.id)}"
                                    >
                                        View
                                    </button>

                                    <button
                                        class="btn btn-sm btn-outline-primary"
                                        data-edit-id="${WusoolUI.escape(item.id)}"
                                    >
                                        Edit
                                    </button>

                                    ${item.status === 'pending-review' ? `<button class="btn btn-sm btn-outline-success" data-status-id="${WusoolUI.escape(item.id)}" data-status-value="approved">${document.documentElement.lang==='ar'?'اعتماد':'Approve'}</button><button class="btn btn-sm btn-outline-warning" data-status-id="${WusoolUI.escape(item.id)}" data-status-value="rejected">${document.documentElement.lang==='ar'?'رفض مع السبب':'Reject with reason'}</button>` : ''}
                                    <button
                                        class="btn btn-sm btn-outline-danger"
                                        data-delete-id="${WusoolUI.escape(item.id)}"
                                    >
                                        Delete
                                    </button>
                                </div>
                            </td>
                        </tr>
                    `,
            )
          ).join('')
        : `
                <tr>
                    <td
                        colspan="8"
                        class="text-center py-5 text-secondary"
                    >
                        No branches found.
                    </td>
                </tr>
            `;
    if (version === tableVersion) WusoolUI.html(tableBody, markup);
  };
  const renderAll = async () => {
    await renderStats();
    await renderTable();
  };
  const clearForm = () => {
    editingBranch=null;formError.textContent='';branchOrganization.disabled=false;
    document.getElementById('branchModalTitle').textContent = 'Add Branch';
    document.getElementById('branchId').value = '';
    document.getElementById('branchName').value = '';
    document.getElementById('branchCity').value = '';
    document.getElementById('branchPhone').value = '';
    document.getElementById('branchAddress').value = '';
    document.getElementById('branchScore').value = '';
    document.getElementById('branchStatus').value = 'draft';
    document.getElementById('branchStatus').disabled = true;
    document.getElementById('branchNotes').value = '';
    const queryOrganizationId = WusoolAdmin.getQuery('organizationId');
    if (queryOrganizationId) {
      branchOrganization.value = queryOrganizationId;
    }
  };
  const fillForm = (item) => {
    editingBranch=structuredClone(item);formError.textContent='';branchOrganization.disabled=true;
    document.getElementById('branchModalTitle').textContent = 'Edit Branch';
    document.getElementById('branchId').value = item.id;
    document.getElementById('branchName').value = item.name;
    branchOrganization.value = item.organizationId;
    document.getElementById('branchCity').value = item.city;
    document.getElementById('branchPhone').value = item.phone;
    document.getElementById('branchAddress').value = item.address;
    document.getElementById('branchScore').value = item.accessibilityScore ?? '';
    document.getElementById('branchStatus').disabled = true;
    const status=document.getElementById('branchStatus');const value=item.status==='published'?'approved':item.status;
    if(![...status.options].some(o=>o.value===value))status.append(new Option(statusLabel(value),value));status.value=value;
    document.getElementById('branchNotes').value = item.description ?? '';
  };
  WusoolUI.listen(document.getElementById('addBranchButton'), 'click', () => {
    clearForm();
    branchModal.show();
  });
  WusoolUI.listen(document.getElementById('branchForm'), 'submit', async (event) => {
    event.preventDefault();
    formError.textContent='';
    if(document.getElementById('branchId').value&&editingBranch?.id!==document.getElementById('branchId').value)throw Error('Reload the branch before editing.');
    let saved;
    try {saved = await service.saveBranch({
      ...editingBranch,
      id: document.getElementById('branchId').value || undefined,
      organizationId: branchOrganization.value,
      name: document.getElementById('branchName').value.trim(),
      city: document.getElementById('branchCity').value.trim(),
      phone: document.getElementById('branchPhone').value.trim(),
      address: document.getElementById('branchAddress').value.trim(),
      status: document.getElementById('branchId').value
        ? document.getElementById('branchStatus').value
        : 'draft',
      description: document.getElementById('branchNotes').value.trim(),
    });}catch(error){formError.textContent=error.message||'Save failed; your input is preserved.';throw error;}
    branchModal.hide();
    await renderAll();
    WusoolAdmin.toast(`${saved.name} saved successfully.`);
  });
  WusoolUI.listen(tableBody, 'click', async (event) => {
    const editButton = event.target.closest('[data-edit-id]');
    const deleteButton = event.target.closest('[data-delete-id]');
    const statusButton = event.target.closest('[data-status-id]');
    const viewButton = event.target.closest('[data-view-id]');
    if (editButton) {
      const item = await service.getBranchById(editButton.dataset.editId);
      if (!item) {
        throw Error(document.documentElement.lang==='ar'?'الفرع غير موجود أو مؤرشف.':'Branch not found or archived.');
      }
      fillForm(item);
      branchModal.show();
    }
    if (deleteButton) {
      const item = await service.getBranchById(deleteButton.dataset.deleteId);
      if(!item)throw Error(document.documentElement.lang==='ar'?'الفرع غير موجود أو مؤرشف.':'Branch not found or archived.');
      const reason=await WusoolAdmin.dialog(document.documentElement.lang==='ar'?'نقل الفرع إلى مركز الاسترجاع':'Move branch to Recovery Center',`${item.name} — ${document.documentElement.lang==='ar'?'أرشفة قابلة للاسترجاع دون حذف البيانات. اكتب سبب التأكيد.':'Recoverable archive; no data is permanently deleted. Enter the confirmation reason.'}`,true);
      if(!reason?.trim())return;
      await service.deleteBranch(item.id, reason.trim(),item.version);
      await renderAll();
      WusoolAdmin.toast('Branch moved to Recovery Center.');
    }
    if (statusButton) {
      const id = statusButton.dataset.statusId;
      const status = statusButton.dataset.statusValue;
      if (!(await WusoolAdmin.confirm(`Change branch status to ${status}?`))) return;
      const reason = await WusoolAdmin.dialog(document.documentElement.lang==='ar'?'سبب القرار':'Review reason',document.documentElement.lang==='ar'?'اكتب سبب اعتماد أو رفض الفرع.':'Provide the branch review decision reason.',true);
      if (!reason?.trim()) return;
      await service.saveBranch({id,status,isPublished:['approved','published'].includes(status),reason});
      await renderAll();
      WusoolAdmin.toast(`Branch status changed to ${status}.`);
    }
    if (viewButton) {
      await showDetails(viewButton.dataset.viewId);
    }
  });
  const showDetails = async (id) => {
    const item = await service.getBranchById(id);
    if (!item) {
      throw Error(document.documentElement.lang==='ar'?'الفرع غير موجود أو مؤرشف.':'Branch not found or archived.');
    }
    const organization = await service.getOrganizationById(item.organizationId);
    document.getElementById('branchDetailsTitle').textContent = item.name;
    WusoolUI.html(
      document.getElementById('branchDetailsContent'),
      `
        <div class="row g-4">

            <div class="col-12 col-xl-4">
                <article class="content-card h-100">
                    <p class="page-label mb-1">
                        OVERVIEW
                    </p>

                    <h3 class="h5 fw-bold">
                        Branch Information
                    </h3>

                    <dl class="row mb-0 mt-4">
                        <dt class="col-5">
                            Organization
                        </dt>

                        <dd class="col-7">
                            ${WusoolUI.escape(organization?.name || '-')}
                        </dd>

                        <dt class="col-5">
                            City
                        </dt>

                        <dd class="col-7">
                            ${WusoolUI.escape(item.city || '-')}
                        </dd>

                        <dt class="col-5">
                            Status
                        </dt>

                        <dd class="col-7">
                            <span class="badge ${badgeClass(item.status)}">
                                ${WusoolUI.escape(statusLabel(item.status))}
                            </span>
                        </dd>

                        <dt class="col-5">
                            Score
                        </dt>

                        <dd class="col-7">
                            <strong>
                                ${item.accessibilityScore == null ? '—' : WusoolUI.escape(item.accessibilityScore) + '%'}
                            </strong>
                        </dd>
                    </dl>
                </article>
            </div>

            <div class="col-12 col-xl-8">
                <article class="content-card">
                    <p class="page-label mb-1">
                        BRANCH CONTROL
                    </p>

                    <h3 class="h5 fw-bold mb-4">
                        Connected Management Areas
                    </h3>

                    <div class="row g-3">
                        ${[
                          ['bi-clock', 'Working Hours'],
                          ['bi-universal-access', 'Accessibility Checklist'],
                          ['bi-images', 'Photos'],
                          ['bi-stars', 'AI Analysis'],
                          ['bi-briefcase', 'Services'],
                          ['bi-ticket-perforated', 'Tickets'],
                        ]
                          .map(
                            ([icon, label]) => `
                                    <div class="col-12 col-md-6">
                                        <div class="border rounded-3 p-3">
                                            <i class="bi ${icon} me-2"></i>
                                            ${label}
                                        </div>
                                    </div>
                                `,
                          )
                          .join('')}
                    </div>
                </article>
            </div>

        </div>
    `,
    );
    if (window.WusoolLocationUI) {
      const host = document.createElement('section');
      document.getElementById('branchDetailsContent').append(host);
      const preview = window.WusoolLocationUI.mount(host, { value: item });
      document
        .getElementById('branchDetailsModal')
        ?.addEventListener('hidden.bs.modal', () => preview.destroy(), { once: true });
    }
    detailsModal.show();
  };
  const resetPage = () => {
    page = 1;
    return renderTable();
  };
  WusoolUI.listen(searchInput, 'input', resetPage);
  WusoolUI.listen(statusFilter, 'change', resetPage);
  WusoolUI.listen(organizationFilter, 'change', resetPage);
  if (cityFilter) WusoolUI.listen(cityFilter, 'change', resetPage);
  await loadOrganizationOptions();
  window.WusoolLive?.watch('admin-branches', async () => {
    await renderAll();
  });
  const requestedStatus = new URLSearchParams(location.search).get('status');
  if ([...statusFilter.options].some(option => option.value === requestedStatus)) statusFilter.value = requestedStatus;
  await renderAll();
  if (new URLSearchParams(location.search).get('action') === 'add') document.getElementById('addBranchButton')?.click();
  window.addEventListener('wusool:bulk-booking-applied',()=>{void renderAll();});
});
