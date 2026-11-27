'use strict';
(() => {
  const table = document.getElementById('organizationsTableBody');
  if (!table || !window.bootstrap) return;
  const modal = document.createElement('div');
  modal.className = 'modal fade'; modal.tabIndex = -1; modal.setAttribute('aria-hidden', 'true');
  modal.innerHTML = `<div class="modal-dialog modal-dialog-centered"><div class="modal-content">
    <div class="modal-header"><h5 class="modal-title">Organization representative invitation</h5><button class="btn-close" data-bs-dismiss="modal" aria-label="Close" type="button"></button></div>
    <form id="org-invite-form"><div class="modal-body">
      <p id="org-invite-name"></p>
      <label class="form-label" for="org-invite-email">New representative email (optional for first activation)</label>
      <input class="form-control" id="org-invite-email" type="email" autocomplete="off" maxlength="500" placeholder="representative@company.com">
      <p class="small text-muted mt-2">For an active account, enter a different email. The current representative keeps access until the new recipient verifies their email and sets a password. Resending replaces the previous invitation.</p>
      <label class="form-label mt-2" for="org-invite-password">Confirm Admin password</label>
      <input class="form-control" id="org-invite-password" type="password" autocomplete="current-password" maxlength="1024" required>
      <div id="org-invite-status" class="small mt-2" role="status" aria-live="polite"></div>
    </div><div class="modal-footer"><button class="btn btn-secondary" type="button" data-bs-dismiss="modal">Cancel</button><button class="btn btn-primary" type="submit">Send / resend invitation</button></div></form>
    </div></div>`;
  document.body.append(modal);
  const dialog = bootstrap.Modal.getOrCreateInstance(modal);
  const form = modal.querySelector('form');
  const email = modal.querySelector('#org-invite-email');
  const password = modal.querySelector('#org-invite-password');
  const status = modal.querySelector('#org-invite-status');
  let target = null;
  function attachButtons() {
    for (const view of table.querySelectorAll('[data-view-id]')) {
      const row = view.closest('tr');
      if (!row || row.querySelector('[data-send-account-invitation]')) continue;
      const button = document.createElement('button'); button.type = 'button';
      button.className = 'btn btn-sm btn-outline-primary';
      button.dataset.sendAccountInvitation = view.getAttribute('data-view-id');
      button.textContent = 'Send / resend invitation';
      view.parentElement.append(button);
    }
  }
  new MutationObserver(attachButtons).observe(table, { childList: true, subtree: true }); attachButtons();
  table.addEventListener('click', e => {
    const button = e.target.closest('[data-send-account-invitation]');
    if (!button) return;
    target = button.dataset.sendAccountInvitation;
    modal.querySelector('#org-invite-name').textContent = button.closest('tr')?.querySelector('strong')?.textContent || 'Selected organization';
    status.textContent = ''; form.reset(); dialog.show();
  });
  form.addEventListener('submit', async e => {
    e.preventDefault(); if (!target) return;
    const submit = form.querySelector('[type=submit]'); submit.disabled = true;
    status.textContent = 'Sending invitation…';
    try {
      const anti = await fetch('/api/auth/antiforgery', { credentials:'same-origin', cache:'no-store' });
      if (!anti.ok) throw Error('Security token unavailable.');
      const csrf = await anti.json();
      const response = await fetch(`/api/admin/organizations/${encodeURIComponent(target)}/send-account-invitation`, {
        method: 'POST', credentials: 'same-origin', cache: 'no-store',
        headers: {'Content-Type': 'application/json', 'X-CSRF-TOKEN': csrf.requestToken},
        body: JSON.stringify({currentPassword: password.value, newEmail: email.value.trim() || null})
      });
      const result = await response.json().catch(() => ({}));
      if (!response.ok) throw Error(result.message || result.title || result.code || `Request failed (${response.status}).`);
      password.value = '';
      status.textContent = 'SMTP accepted the invitation. The old representative remains active until the new recipient completes activation.';
    } catch (error) { status.textContent = String(error.message || error); }
    finally { submit.disabled = false; }
  });
  modal.addEventListener('hidden.bs.modal', () => { password.value = ''; target = null; });
})();
