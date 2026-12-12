'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  const service = window.WusoolDataService;
  const tableBody = document.getElementById('organizationsTableBody');
  const searchInput = document.getElementById('organizationSearch');
  const statusFilter = document.getElementById('organizationStatusFilter');
  const countLabel = document.getElementById('organizationCount');
  const statsContainer = document.getElementById('organizationStats');
  const modalElement = document.getElementById('organizationModal');
  const organizationModal = new bootstrap.Modal(modalElement);
  const detailsModal = new bootstrap.Modal(document.getElementById('organizationDetailsModal'));
  // Permit preview is read-only and remains behind the server's Admin authorization.
  const permitElement = document.createElement('div');
  permitElement.className = 'modal fade';
  permitElement.tabIndex = -1;
  permitElement.setAttribute('aria-hidden', 'true');
  permitElement.innerHTML = `<div class="modal-dialog modal-xl modal-dialog-centered"><div class="modal-content">
    <div class="modal-header"><h2 class="modal-title fs-5" data-permit-title>Organization permit</h2><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>
    <div class="modal-body"><p class="small text-secondary">Private registration document. Admin access required.</p><iframe data-permit-frame title="Organization registration permit" style="width:100%;height:min(70vh,760px);border:1px solid var(--bs-border-color);" referrerpolicy="no-referrer"></iframe></div>
    <div class="modal-footer"><a data-permit-download class="btn btn-outline-secondary">Download original permit</a><button type="button" class="btn btn-secondary" data-bs-dismiss="modal">Close</button></div>
  </div></div>`;
  document.body.append(permitElement);
  const permitModal = new bootstrap.Modal(permitElement);
  permitElement.addEventListener('hidden.bs.modal', () => {
    permitElement.querySelector('[data-permit-frame]').removeAttribute('src');
  });
  // Dedicated accessible Bootstrap modal: never browser alert/prompt or password in URL/storage.
  const reviewElement = document.createElement('div');
  reviewElement.className = 'modal fade';
  reviewElement.tabIndex = -1;
  reviewElement.setAttribute('aria-hidden', 'true');
  reviewElement.innerHTML = `<div class="modal-dialog modal-dialog-centered"><div class="modal-content">
    <form data-review-form autocomplete="off">
      <div class="modal-header"><h2 class="modal-title fs-5" data-review-title>Review registration</h2><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>
      <div class="modal-body">
        <p data-review-message></p>
        <label class="form-label" for="registrationReviewPassword">Admin account password</label>
        <input id="registrationReviewPassword" class="form-control" type="password" autocomplete="current-password" required maxlength="1024" />
        <div data-review-rejection hidden class="mt-3"><label class="form-label" for="registrationReviewReason">Rejection reason</label>
          <textarea id="registrationReviewReason" class="form-control" maxlength="2000" rows="3"></textarea>
        </div>
        <div class="text-danger small mt-2" data-review-error role="alert"></div>
      </div>
      <div class="modal-footer"><button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Cancel</button>
        <button type="submit" class="btn btn-primary" data-review-submit>Confirm</button></div>
    </form>
  </div></div>`;
  document.body.append(reviewElement);
  const reviewModal = new bootstrap.Modal(reviewElement);
  const reviewForm = reviewElement.querySelector('[data-review-form]');
  const reviewPassword = reviewElement.querySelector('#registrationReviewPassword');
  const reviewReason = reviewElement.querySelector('#registrationReviewReason');
  const confirmReview = (name, approve, loginSetup = false) => new Promise(resolve => {
    const submit = reviewElement.querySelector('[data-review-submit]');
    const reasonWrapper = reviewElement.querySelector('[data-review-rejection]');
    let settled = false;
    reviewForm.reset();
    reasonWrapper.hidden = approve;
    reviewReason.required = !approve;
    reviewElement.querySelector('[data-review-title]').textContent = loginSetup ? 'Register organization login' : approve ? 'Approve organization' : 'Reject organization';
    reviewElement.querySelector('[data-review-message]').textContent = loginSetup ? `Register or invite the contact email for ${name}? No shared password, email verification, paid subscription or operational permission is granted. Reserved addresses remain pending.` : approve
      ? `Approve ${name}? The organization will be approved, but no paid subscription is activated.`
      : `Reject ${name}? The applicant will see the reason, and the request will disappear from the list after 10 minutes.`;
    reviewElement.querySelector('[data-review-error]').textContent = '';
    submit.textContent = loginSetup ? 'Register / invite account' : approve ? 'Approve organization' : 'Reject organization';
    submit.className = approve ? 'btn btn-success' : 'btn btn-danger';
    const cleanup = () => {
      reviewForm.removeEventListener('submit', onSubmit);
      reviewElement.removeEventListener('hidden.bs.modal', onHide);
      reviewElement.removeEventListener('shown.bs.modal', onShow);
      reviewPassword.value = '';
    };
    const finish = value => { if (settled) return; settled = true; cleanup(); resolve(value); };
    const onSubmit = event => {
      event.preventDefault();
      if (!reviewForm.reportValidity()) return;
      const password = reviewPassword.value;
      const reason = loginSetup ? 'Organization login setup explicitly authorized by administrator' : approve ? 'Approved by administrator' : reviewReason.value.trim();
      if (!password || !reason) return;
      finish({ currentPassword: password, reason });
      reviewModal.hide();
    };
    const onHide = () => finish(null);
    const onShow = () => reviewPassword.focus();
    reviewForm.addEventListener('submit', onSubmit);
    reviewElement.addEventListener('hidden.bs.modal', onHide);
    reviewElement.addEventListener('shown.bs.modal', onShow);
    reviewModal.show();
  });
  // Requests and established organizations are displayed in one table.
  // Decisions require a fresh admin password in a native Bootstrap modal.
  const requestApi = '/admin/organization-registrations';
  let reviewPermission = false;
  let registrationRequests = [];
  let loginStates = new Map();
  const loginLabel = state => ({registered:'Login ready',activated:'Login ready','confirmation-queued':'Activation email queued','confirmation-smtp-accepted':'Verification email sent','email-update-required':'Registered — replace placeholder email','admin-email-conflict':'Different email required — Admin address','email-confirmed-awaiting-password':'Email verified — password setup pending','password-setup-smtp-accepted':'Set your private password from email','confirmation-unconfirmed':'Email delivery unconfirmed','not-registered':'No login account'})[state] || 'Login status unavailable';
  let registrationError = '';
  const fetchRegistrationRequests = async () => {
    registrationError = '';
    try {
      const [security, requests] = await Promise.all([
        window.WusoolHttp.request('/auth/security-context'),
        window.WusoolHttp.request(requestApi),
      ]);
      const permissions = security?.permissionCodes || [];
      reviewPermission = permissions.includes('security.accounts.manage');
      if (!Array.isArray(requests)) throw new Error('Invalid registration response');
      registrationRequests = requests.filter(item => item.state === 'pending' || item.state === 'rejected');
    } catch (error) {
      registrationRequests = [];
      reviewPermission = false;
      registrationError = error.message || 'Registration requests could not be loaded';
    }
  };
  const openPermit = (id, name) => {
    if (!registrationRequests.some(item => String(item.id) === String(id))) return;
    const base = '/api/admin/organization-registrations/' + encodeURIComponent(id) + '/document';
    permitElement.querySelector('[data-permit-title]').textContent = 'Permit: ' + name;
    permitElement.querySelector('[data-permit-frame]').src = base + '/preview';
    permitElement.querySelector('[data-permit-download]').href = base;
    permitModal.show();
  };
  const renderRegistrationRows = () => {
    const query = searchInput.value.trim().toLowerCase();
    const selected = statusFilter.value.trim().toLowerCase();
    const rows = registrationRequests.filter(item =>
      (!query || [item.name, item.representativeName, item.phone, item.registrationNumber]
        .some(value => String(value || '').toLowerCase().includes(query))) &&
      (!selected || selected === item.state));
    const html = rows.map(item => {
      const pending = item.state === 'pending';
      const verified = item.emailConfirmed === true;
      const buttons = pending && reviewPermission ? `
        <button type="button" class="btn btn-sm btn-outline-success" data-registration-decision="approve" data-registration-id="${WusoolUI.escape(item.id)}" ${verified ? '' : 'disabled title="Email verification required"'}>Approve</button>
        <button type="button" class="btn btn-sm btn-outline-danger" data-registration-decision="reject" data-registration-id="${WusoolUI.escape(item.id)}">Reject</button>` : '';
      return `<tr data-registration-row="${WusoolUI.escape(item.id)}">
        <td><strong>${WusoolUI.escape(item.name || 'Unnamed organization')}</strong><small class="d-block text-secondary">${WusoolUI.escape(item.representativeName || '')}</small></td>
        <td>${WusoolUI.escape(item.organizationType || '-')}</td>
        <td>-</td>
        <td><span class="badge ${badgeClass(item.state)}">${WusoolUI.escape(item.state)}</span><small class="d-block">${verified ? 'Email verified' : 'Email not verified'}</small></td>
        <td>—</td><td>${formatDate(item.requestedAt)}</td>
        <td><div class="action-menu">
          <button type="button" class="btn btn-sm btn-outline-info" data-permit-id="${WusoolUI.escape(item.id)}">View permit</button><a class="btn btn-sm btn-outline-secondary" href="/api/admin/organization-registrations/${encodeURIComponent(item.id)}/document">Download permit</a>
          ${buttons}</div><small class="d-block text-danger" data-registration-error></small></td>
      </tr>`;
    }).join('');
    tableBody.insertAdjacentHTML('beforeend', html);
    if (registrationError) {
      const row = document.createElement('tr');
      const cell = document.createElement('td');cell.colSpan = 7;cell.textContent = 'Registration requests: ' + registrationError;
      row.append(cell);tableBody.append(row);
    }
    return rows.length;
  };
  const formatDate = (value) => {
    if (!value) {
      return '-';
    }
    return new Date(value).toLocaleDateString();
  };
const isDirectoryOrganization = (item) =>
  item.directoryOnly === true ||
  item.approvalStatus === "unclaimed";

const organizationLabel = (item) =>
  isDirectoryOrganization(item)
    ? '<span class="badge badge-soft-info ms-2">Directory</span>'
    : '<span class="badge badge-soft-success ms-2">Registered</span>';


  const badgeClass = (status) => {
    const map = {
      active: 'badge-soft-success',
      pending: 'badge-soft-warning',
      suspended: 'badge-soft-danger',
      rejected: 'badge-soft-danger',
    };
    
    return map[String(status).toLowerCase()] || 'badge-soft-info';
  };
  const getFiltered = async () => {
    return await service.getOrganizations({
      search: searchInput.value.trim(),
      status: statusFilter.value,
    });
  };
  const renderStats = async () => {
    const all = await service.getOrganizations();
    const active = all.filter((item) => item.status === 'active').length;
    const pending = all.filter((item) => item.status === 'pending').length + registrationRequests.filter(item => item.state === 'pending').length;
    const branches = (await service.getBranches()).length;
    const cards = [
      {
        label: 'Organizations',
        value: all.length + registrationRequests.length,
        icon: 'bi-buildings',
      },
      {
        label: 'Active',
        value: active,
        icon: 'bi-check-circle',
      },
      {
        label: 'Pending',
        value: pending,
        icon: 'bi-hourglass-split',
      },
      {
        label: 'Total Branches',
        value: branches,
        icon: 'bi-geo-alt',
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
    const organizations = await getFiltered();
    countLabel.textContent = `${organizations.length} organization${organizations.length === 1 ? '' : 's'}`;
    WusoolUI.html(
      tableBody,
      organizations.length
        ? (
            await WusoolUI.mapAsync(organizations, async (item) => {
              const branchCount = (
                await service.getBranches({
                  organizationId: item.id,
                })
              ).length;
              return `
                            <tr>
                                <td>
                                    <div class="d-flex align-items-center gap-3">
                                        <span class="organization-avatar">
                                            ${item.name
                                              .split(' ')
                                              .map((part) => part[0])
                                              .join('')
                                              .slice(0, 2)
                                              .toUpperCase()}
                                        </span>

                                        <div>
                                            <strong class="d-block">
                                                ${WusoolUI.escape(item.name)}
                                            </strong>

                                            <small class="text-secondary">
                                                Contact: ${WusoolUI.escape(item.email || 'No email')}<br>Login: ${WusoolUI.escape(loginStates.get(item.id)?.loginEmail || 'Not registered')}<br><span class="small">${WusoolUI.escape(loginLabel(loginStates.get(item.id)?.state))}</span>
                                            </small>
                                        </div>
                                    </div>
                                </td>

                                <td>
                                    <i class="bi ${({education:'bi-mortarboard',bank:'bi-bank',government:'bi-bank2',telecom:'bi-broadcast-pin'})[String(item.type).toLowerCase()] || 'bi-buildings'} wu-org-type-icon" aria-hidden="true"></i>
                                    ${WusoolUI.escape(item.type)}
                                </td>

                                <td>
                                    ${WusoolUI.escape(item.city || '-')}
                                </td>

                                <td>
                                    <span class="badge ${badgeClass(item.status)} text-capitalize">
                                        ${WusoolUI.escape(item.status)}
                                    </span>
                                </td>

                                <td>
                                    ${branchCount}
                                </td>

                                <td>
                                    ${formatDate(item.updatedAt)}
                                </td>

                                <td>
                                    <div class="action-menu"><button class="btn btn-sm btn-outline-primary" type="button" data-edit-hours-id="${WusoolUI.escape(item.id)}" data-hours-kind="organizations" title="Opens this organization's branches; hours are set per branch"><i class="bi bi-clock" aria-hidden="true"></i> Branch hours</button>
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

${item.directoryOnly||item.imported||item.approvalStatus==='unclaimed'||item.sourceUrl ? `<button class="btn btn-sm btn-outline-warning" data-adopt-id="${WusoolUI.escape(item.id)}">Authorize representative (imported record)</button><p class="small">Imported source data; adoption does not verify its content.</p>` : ''}

                                        ${
                                          item.status !== 'active' || item.approvalStatus !== 'approved'
                                            ? `
                                                    <button
                                                        class="btn btn-sm btn-outline-success"
                                                        data-status-id="${WusoolUI.escape(item.id)}"
                                                        data-status-value="active"
                                                    >
                                                        Approve
                                                    </button>
                                                `
                                            : `
                                                    <button
                                                        class="btn btn-sm btn-outline-warning"
                                                        data-status-id="${WusoolUI.escape(item.id)}"
                                                        data-status-value="suspended"
                                                    >
                                                        Suspend
                                                    </button>
                                                `
                                        }

                                        <button
                                            class="btn btn-sm btn-outline-danger"
                                            data-delete-id="${WusoolUI.escape(item.id)}"
                                        >
                                            Delete
                                        </button>
                                    </div>
                                </td>
                            </tr>
                        `;
            })
          ).join('')
        : `
                <tr>
                    <td
                        colspan="7"
                        class="text-center py-5 text-secondary"
                    >
                        No organizations found.
                    </td>
                </tr>
            `,
    );
    const requestCount = renderRegistrationRows();
    if (requestCount) countLabel.textContent = `${organizations.length + requestCount} organizations / registration requests`;
  };
  const renderAll = async () => {
    await fetchRegistrationRequests();
    try { const result=await WusoolHttp.request('/admin/organizations/login-access'); loginStates=new Map(result.items.map(x=>[x.id,x])); } catch { loginStates=new Map(); }
    await renderStats();
    await renderTable();
  };
  const clearForm = () => {
    document
      .getElementById('organizationForm')
      .querySelectorAll('input,select,textarea')
      .forEach((field) => field.setCustomValidity(''));
    WusoolAdmin.formError(document.getElementById('organizationForm'), '');
    document.getElementById('organizationModalTitle').textContent = 'Add Organization';
    document.getElementById('saveOrganizationButton').textContent = 'Create Organization';
    document.getElementById('organizationId').value = '';
    document.getElementById('organizationName').value = '';
    document.getElementById('organizationType').value = 'Bank';
    document.getElementById('organizationEmail').value = '';
    document.getElementById('organizationPhone').value = '';
    document.getElementById('organizationCity').value = 'Amman';
    document.getElementById('organizationStatus').value = 'active';
    document.getElementById('organizationAddress').value = '';
    document.getElementById('organizationWebsite').value = '';
    document.getElementById('organizationNotes').value = '';
  };
  const fillForm = (item) => {
    document
      .getElementById('organizationForm')
      .querySelectorAll('input,select,textarea')
      .forEach((field) => field.setCustomValidity(''));
    WusoolAdmin.formError(document.getElementById('organizationForm'), '');
    document.getElementById('organizationModalTitle').textContent = 'Edit Organization';
    document.getElementById('saveOrganizationButton').textContent = 'Save Changes';
    document.getElementById('organizationId').value = item.id;
    document.getElementById('organizationName').value = item.name;
    document.getElementById('organizationType').value = item.type;
    document.getElementById('organizationEmail').value = item.email;
    document.getElementById('organizationPhone').value = item.phone;
    document.getElementById('organizationCity').value = item.city;
    document.getElementById('organizationStatus').value = item.status;
    document.getElementById('organizationAddress').value = item.address;
    document.getElementById('organizationWebsite').value = item.website;
    document.getElementById('organizationNotes').value = item.notes;
  };
  WusoolUI.listen(document.getElementById('addOrganizationButton'), 'click', () => {
    clearForm();
    organizationModal.show();
  });
  WusoolUI.listen(document.getElementById('organizationForm'), 'input', (event) =>
    event.target.setCustomValidity?.(''),
  );
  WusoolUI.listen(document.getElementById('organizationForm'), 'submit', async (event) => {
    event.preventDefault();
    const form = event.currentTarget;
    try {
      if (!(await WusoolAdmin.validateAccountForm('organization'))) return;
      const editing = Boolean(document.getElementById('organizationId').value);
      const name = document.getElementById('organizationName').value.trim();
      if (
        !(await WusoolAdmin.confirm(
          editing ? `Save changes to ${name}?` : `Are you sure you want to register ${name}?`,
        ))
      )
        return;
      const reason = await WusoolAdmin.statusReason(
        document.getElementById('organizationStatus').value,
      );
      if (reason === null) return;
      const creating = !document.getElementById('organizationId').value;
      const savedResult = await (
        creating
          ? service.createOrganization.bind(service)
          : service.saveOrganization.bind(service)
      )({
        reason,
        id: document.getElementById('organizationId').value || undefined,
        name: document.getElementById('organizationName').value.trim(),
        type: document.getElementById('organizationType').value,
        email: document.getElementById('organizationEmail').value.trim(),
        phone: document.getElementById('organizationPhone').value.trim(),
        city: document.getElementById('organizationCity').value.trim(),
        status: document.getElementById('organizationStatus').value,
        address: document.getElementById('organizationAddress').value.trim(),
        ...window.WusoolLocation.fields({
          googlePlaceId: document.querySelector('[data-location-place-id]')?.value,
          governorate: document.querySelector('[data-location-governorate]')?.value,
          latitude: document.getElementById('organizationLatitude')?.value,
          longitude: document.getElementById('organizationLongitude')?.value,
        }),
        website: document.getElementById('organizationWebsite').value.trim(),
        notes: document.getElementById('organizationNotes').value.trim(),
      });
      const saved = savedResult;
      if (creating) {
        searchInput.value = '';
        statusFilter.value = '';
      }
      await renderAll();
      organizationModal.hide();
      WusoolAdmin.toast(`${saved.name} saved successfully.`);
      if(creating)await WusoolAdmin.dialog('Organization record saved','The organization record was saved. No Identity account, credentials or invitation email was created. Assign an existing authorized representative separately.');
    } catch (error) {
      WusoolAdmin.formError(form, error.message);
    }
  });
  WusoolUI.listen(tableBody, 'click', async (event) => {
    const permitButton = event.target.closest('[data-permit-id]');
    if (permitButton) {
      const item = registrationRequests.find(row => String(row.id) === String(permitButton.dataset.permitId));
      if (item) openPermit(item.id, item.name || 'Organization');
      return;
    }
    const decisionButton = event.target.closest('[data-registration-decision]');
    if (decisionButton) {
      const request = registrationRequests.find(item => item.id === decisionButton.dataset.registrationId);
      if (!request || request.state !== 'pending') return;
      const approve = decisionButton.dataset.registrationDecision === 'approve';
      if (approve && !request.emailConfirmed) return;
      const confirmation = await confirmReview(request.name || 'this organization', approve);
      if (!confirmation) return;
      const row = decisionButton.closest('tr');
      const errorNode = row.querySelector('[data-registration-error]');
      const buttons = [...row.querySelectorAll('[data-registration-decision]')];
      buttons.forEach(button => button.disabled = true);
      try {
        const response = await window.WusoolHttp.request(requestApi + '/' + encodeURIComponent(request.id) + '/review', {
          method: 'POST', body: { version: request.version, approve, reason: confirmation.reason, currentPassword: confirmation.currentPassword },
        });
        if (response?.state !== (approve ? 'approved' : 'rejected')) throw new Error('Decision was not confirmed by server');
        await renderAll();
        WusoolAdmin.toast(approve ? 'Registration approved. No subscription activated.' : 'Registration rejected.');
      } catch (error) {
        errorNode.replaceChildren();
        const message = document.createElement('span');
        message.textContent = error.message || 'Server did not confirm the decision.';
        errorNode.append(message);
        buttons.forEach(button => button.disabled = button.dataset.registrationDecision === 'approve' && !request.emailConfirmed);
      }
      return;
    }
    const loginButton=event.target.closest('[data-login-access]');
    if(loginButton){
      const item=await service.getOrganizationById(loginButton.dataset.loginAccess);if(!item)return;
      const confirmation=await confirmReview(item.name,true,true);if(!confirmation)return;
      loginButton.disabled=true;
      try{const result=await WusoolHttp.request('/admin/organizations/'+encodeURIComponent(item.id)+'/login-access',{method:'POST',body:{version:item.version,reason:confirmation.reason,currentPassword:confirmation.currentPassword}});await renderAll();WusoolAdmin.toast(loginLabel(result.state)+'. '+(result.canSignIn?'Use the existing private password; Forgot password supports recovery.':'The representative must verify the email and set their own password.'));}catch(error){WusoolUI.message(error.code==='STEP_UP_REQUIRED'?'Confirm recent authentication in Security Center, then retry.':error.message);}finally{loginButton.disabled=false;}
      return;
    }
    const adoptButton=event.target.closest('[data-adopt-id]');
    if(adoptButton){
      const email=(await WusoolDialog.prompt('Authorized representative email (verify authorization before continuing):'));if(!email)return;
      const reason=(await WusoolDialog.prompt('Record how representative authorization was verified:'));if(!reason)return;
      const invitation=await WusoolServices.adoptOrganization({id:adoptButton.dataset.adoptId,email,reason});
      await renderAll();await WusoolAdmin.showInvitation(invitation);return;
    }
    const editButton = event.target.closest('[data-edit-id]');
    const deleteButton = event.target.closest('[data-delete-id]');
    const statusButton = event.target.closest('[data-status-id]');
    const viewButton = event.target.closest('[data-view-id]');
    if (editButton) {
      const item = await service.getOrganizationById(editButton.dataset.editId);
      if (!item) {
        return;
      }
      fillForm(item);
      organizationModal.show();
    }
    if (deleteButton) {
      const item = await service.getOrganizationById(deleteButton.dataset.deleteId);
      if (!item || !(await WusoolAdmin.confirm(`Move ${item.name} to Recovery Center?`))) {
        return;
      }
      await service.deleteOrganization(item.id, 'Deleted from Admin Organizations');
      await renderAll();
      WusoolAdmin.toast('Organization moved to Recovery Center.');
    }
    if (statusButton) {
      const id = statusButton.dataset.statusId;
      const status = statusButton.dataset.statusValue;
      if (!(await WusoolAdmin.confirm(`Change organization status to ${status}?`))) return;
      const reason = await WusoolAdmin.statusReason(status);
      if (reason === null) return;
      await service.setOrganizationStatus(id, status, reason);
      await renderAll();
      WusoolAdmin.toast(`Organization status changed to ${status}.`);
    }
    if (viewButton) {
      await showDetails(viewButton.dataset.viewId);
    }
  });
  const showDetails = async (id) => {
    const item = await service.getOrganizationById(id);
    if (!item) {
      return;
    }
    const branches = await service.getBranches({
      organizationId: item.id,
    });
    document.getElementById('organizationDetailsTitle').textContent = item.name;
    WusoolUI.html(
      document.getElementById('organizationDetailsContent'),
      `
        <header class="organization-profile-hero mb-4"><span class="organization-profile-avatar"><i class="bi bi-buildings" aria-hidden="true"></i></span><div class="flex-grow-1"><p class="page-label mb-1">ORGANIZATION PROFILE</p><h3 class="h3 fw-bold mb-2">${WusoolUI.escape(item.name)}</h3><p class="mb-0">${WusoolUI.escape(item.city || 'Location not supplied')} · ${branches.length} branches</p></div><span class="badge ${badgeClass(item.status)}">${WusoolUI.escape(item.status)}</span></header>
        <div class="row g-4 organization-profile-grid">
            <div class="col-12 col-xl-4">
                <article class="content-card h-100">
                    <p class="page-label mb-1">
                        OVERVIEW
                    </p>

                    <h3 class="h5 fw-bold">
                        Organization Details
                    </h3>

                    <dl class="row mb-0 mt-4">
                        <dt class="col-5">
                            Type
                        </dt>

                        <dd class="col-7">
                            ${WusoolUI.escape(item.type)}
                        </dd>

                        <dt class="col-5">
                            Status
                        </dt>

                        <dd class="col-7">
                            <span class="badge ${badgeClass(item.status)}">
                                ${WusoolUI.escape(item.status)}
                            </span>
                        </dd>

                        <dt class="col-5">
                            City
                        </dt>

                        <dd class="col-7">
                            ${WusoolUI.escape(item.city || '-')}
                        </dd>

                        <dt class="col-5">
                            Email
                        </dt>

                        <dd class="col-7">
                            ${WusoolUI.escape(item.email || '-')}
                        </dd>
                        <dt class="col-5">Phone</dt><dd class="col-7">${WusoolUI.escape(item.phone || '—')}</dd>
                        <dt class="col-5">Address</dt><dd class="col-7">${WusoolUI.escape(item.address || '—')}</dd>
                    </dl>
                </article>
            </div>

            <div class="col-12 col-xl-8">
                <article class="content-card">
                    <div class="d-flex justify-content-between align-items-center mb-3">
                        <div>
                            <p class="page-label mb-1">
                                BRANCHES
                            </p>

                            <h3 class="h5 fw-bold mb-0">
                                ${branches.length} Branches
                            </h3>
                        </div>

                        <a
                            href="./admin-branches.html?organizationId=${WusoolUI.escape(item.id)}"
                            class="btn btn-sm btn-outline-primary"
                        >
                            Manage Branches
                        </a>
                    </div>

                    ${
                      branches.length
                        ? branches
                            .map(
                              (branch) => `
                                        <div class="admin-list-item">
                                            <span class="item-icon">
                                                <i class="bi bi-geo-alt"></i>
                                            </span>

                                            <div class="flex-grow-1">
                                                <strong class="d-block">
                                                    ${WusoolUI.escape(branch.name)}
                                                </strong>

                                                <small class="text-secondary">
                                                    ${WusoolUI.escape(branch.city)} · Score ${WusoolUI.escape(branch.accessibilityScore)}%
                                                </small>
                                            </div>

                                            <span class="badge ${badgeClass(branch.status)}">
                                                ${WusoolUI.escape(branch.status)}
                                            </span>
                                        </div>
                                    `,
                            )
                            .join('')
                        : `
                                <p class="text-secondary mb-0">
                                    No branches yet.
                                </p>
                            `
                    }
                </article>
            </div>
        </div>
    `,
    );
    if (window.WusoolLocationUI) {
      const host = document.createElement('section');
      document.getElementById('organizationDetailsContent').append(host);
      const preview = window.WusoolLocationUI.mount(host, { value: item });
      document
        .getElementById('organizationDetailsModal')
        ?.addEventListener('hidden.bs.modal', () => preview.destroy(), { once: true });
    }
    detailsModal.show();
  };
  WusoolUI.listen(searchInput, 'input', renderTable);
  WusoolUI.listen(statusFilter, 'change', renderTable);
  window.WusoolLive?.watch('admin-organizations', async () => {
    await renderAll();
  });
  await renderAll();
  if (new URLSearchParams(location.search).get('action') === 'add') document.getElementById('addOrganizationButton')?.click();
});
