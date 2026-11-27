'use strict';
(() => {
  const status = document.getElementById('status');
  const form = document.getElementById('activation');
  let proof;
  try {
    const raw = location.hash.startsWith('#invite=') ? location.hash.slice(8) : '';
    proof = JSON.parse(decodeURIComponent(raw));
    if (!proof || !proof.organizationId || !proof.userId || !proof.token || !proof.nonce) throw Error();
  } catch { form.hidden = true; status.textContent = 'Invalid invitation link. Request a fresh email from the organization administrator.'; return; }
  history.replaceState(null, '', location.pathname);
  form.addEventListener('submit', async e => {
    e.preventDefault();
    const button = form.querySelector('button'); button.disabled = true;
    const password = document.getElementById('password').value;
    const confirmPassword = document.getElementById('confirm').value;
    if (password !== confirmPassword) { status.textContent = 'Passwords do not match.'; button.disabled = false; return; }
    try {
      const anti = await fetch('/api/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' });
      if (!anti.ok) throw Error('Security token unavailable.');
      const csrf = await anti.json();
      const res = await fetch('/api/auth/activate-organization-account', {
        method: 'POST', credentials: 'same-origin', cache: 'no-store',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': csrf.requestToken },
        body: JSON.stringify({ ...proof, password, confirmPassword })
      });
      const result = await res.json().catch(() => ({}));
      if (!res.ok || result.state !== 'activated') throw Error(result.code || `Activation failed (${res.status}).`);
      form.reset(); form.hidden = true;
      status.textContent = 'Account activated. You can now sign in with this email and password.';
    } catch (error) { status.textContent = String(error.message || error); }
    finally { button.disabled = false; }
  });
})();
