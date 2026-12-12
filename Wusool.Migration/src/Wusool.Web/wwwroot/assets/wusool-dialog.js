'use strict';
/* Wusool dialogs — one popup system for the whole app.
   WusoolDialog.confirm(message, opts)  -> Promise<boolean>
   WusoolDialog.alert(message, opts)    -> Promise<void>
   WusoolDialog.prompt(message, value, opts) -> Promise<string|null>
   Declarative: add data-wu-confirm="Message" to any button, link or form (optional data-wu-confirm-title,
   data-wu-confirm-ok, data-wu-confirm-danger="true|false") and the action runs only after the user confirms.
   Look & colors come from wusool-dialogs.css + wusool-design.css (light/dark follow the site mode). */
(() => {
  if (window.WusoolDialog) return;
  const doc = document;
  const isAr = () => (doc.documentElement.lang || '').toLowerCase().startsWith('ar');
  const T = {
    confirmTitle: ['Please confirm', 'يرجى التأكيد'], warnTitle: ['Are you sure?', 'هل أنت متأكد؟'], deleteTitle: ['Delete this item?', 'حذف هذا العنصر؟'],
    noticeTitle: ['Notice', 'تنبيه'], inputTitle: ['Enter a value', 'أدخل قيمة'],
    ok: ['Confirm', 'تأكيد'], del: ['Delete', 'حذف'], cancel: ['Cancel', 'إلغاء'], close: ['OK', 'حسناً'], save: ['Save', 'حفظ'],
    undone: ['This action cannot be undone.', 'لا يمكن التراجع عن هذا الإجراء.'],
  };
  const t = (k) => T[k][isAr() ? 1 : 0];
  const DANGER = /\b(delete|remove|erase|discard|purge|permanent|permanently|cannot be undone|can't be undone)\b|حذف|إزالة|مسح|نهائي|لا يمكن التراجع/i;
  const WARN = /\b(suspend|deactivate|revoke|terminate|cancel|reject|decline|disable|archive|reset|lock|maintenance|expire)\b|إيقاف|تعطيل|تعليق|رفض|إلغاء|أرشفة|إبطال|صيانة/i;
  const variantFor = (text, forced) => (forced && ['danger', 'warning', 'confirm', 'save'].includes(forced) ? forced : (DANGER.test(text) ? 'danger' : (WARN.test(text) ? 'warning' : 'confirm')));
  const BTN = { danger: 'btn-danger', warning: 'btn-warning', confirm: 'btn-success', save: 'btn-primary' };
  const ICON = {
    danger: '<svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true"><path fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" d="M12 9v4m0 4h.01M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z"/></svg>',
    ask: '<svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true"><path fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" d="M9.1 9a3 3 0 1 1 4.6 2.5c-.9.6-1.7 1.2-1.7 2.5M12 17h.01"/><circle cx="12" cy="12" r="10" fill="none" stroke="currentColor" stroke-width="2"/></svg>',
    info: '<svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true"><circle cx="12" cy="12" r="10" fill="none" stroke="currentColor" stroke-width="2"/><path fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" d="M12 16v-4m0-4h.01"/></svg>',
  };
  // Make sure the popup stylesheet is present on every page (some pages never linked it).
  function ensureCss() {
    if (doc.querySelector('link[href*="wusool-dialogs.css"]')) return;
    const l = doc.createElement('link'); l.rel = 'stylesheet'; l.href = '/assets/wusool-dialogs.css'; l.setAttribute('data-wusool-dialogs', ''); doc.head.appendChild(l);
  }
  let chain = Promise.resolve();
  const queue = (fn) => { const p = chain.then(fn, fn); chain = p.catch(() => {}); return p; };
  function el(tag, cls, text) { const e = doc.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; }
  function open(cfg) {
    return queue(() => new Promise((resolve) => {
      ensureCss();
      const id = 'wud' + Math.random().toString(36).slice(2, 8);
      const d = el('dialog', 'wu-dialog wu-dialog--' + cfg.kind + ' wu-dialog--v-' + cfg.variant);
      d.setAttribute('role', cfg.kind === 'alert' ? 'alertdialog' : 'dialog'); d.setAttribute('aria-labelledby', id + 't'); d.setAttribute('aria-describedby', id + 'm');
      d.dir = doc.documentElement.dir || (isAr() ? 'rtl' : 'ltr'); if (doc.documentElement.lang) d.lang = doc.documentElement.lang;
      const form = el('form'); form.method = 'dialog';
      const head = el('div', 'wu-dialog__head');
      const ico = el('span', 'wu-dialog__icon'); ico.innerHTML = (cfg.variant === 'danger' || cfg.variant === 'warning') ? ICON.danger : (cfg.kind === 'alert' ? ICON.info : ICON.ask); head.appendChild(ico);
      const h = el('h2', 'wu-dialog__title', cfg.title); h.id = id + 't'; head.appendChild(h); form.appendChild(head);
      const content = el('div', 'wu-dialog__body');
      const p = el('p', 'wu-dialog__message', cfg.message); p.id = id + 'm'; content.appendChild(p);
      form.appendChild(content);
      let field = null;
      if (cfg.kind === 'prompt') {
        field = cfg.multiline ? el('textarea', 'form-control wu-dialog__field') : el('input', 'form-control wu-dialog__field');
        if (!cfg.multiline) field.type = 'text'; else field.rows = 4;
        field.value = cfg.value == null ? '' : String(cfg.value); if (cfg.placeholder) field.placeholder = cfg.placeholder;
        field.setAttribute('aria-labelledby', id + 'm'); content.appendChild(field);
      }
      const actions = el('div', 'dialog-actions wu-dialog__actions');
      let cancel = null;
      if (cfg.kind !== 'alert') { cancel = el('button', 'btn btn-outline-secondary', cfg.cancelText); cancel.type = 'button'; cancel.value = 'cancel'; actions.appendChild(cancel); }
      const ok = el('button', 'btn ' + BTN[cfg.variant], cfg.okText); ok.type = 'submit'; ok.value = 'ok'; actions.appendChild(ok);
      form.appendChild(actions); d.appendChild(form); doc.body.appendChild(d);
      let result = cfg.kind === 'confirm' ? false : (cfg.kind === 'prompt' ? null : undefined);
      const finish = (val) => { result = val; if (d.open) d.close(); };
      if (cancel) cancel.setAttribute('data-wu-cancel', '');
      if (cancel) cancel.addEventListener('click', () => finish(cfg.kind === 'prompt' ? null : false));
      form.addEventListener('submit', (e) => { e.preventDefault(); finish(cfg.kind === 'prompt' ? field.value : (cfg.kind === 'confirm' ? true : undefined)); });
      d.addEventListener('cancel', () => { result = cfg.kind === 'prompt' ? null : (cfg.kind === 'confirm' ? false : undefined); });
      d.addEventListener('click', (e) => { if (e.target === d) finish(cfg.kind === 'prompt' ? null : (cfg.kind === 'confirm' ? false : undefined)); });
      const previous = doc.activeElement;
      d.addEventListener('close', () => { d.remove(); try { previous && previous.focus && previous.focus(); } catch { /* element gone */ } resolve(result); });
      d.showModal();
      // Safer default: destructive questions start on "Cancel"; the rest on the primary action / input.
      (field || ((cfg.variant === 'danger' || cfg.variant === 'warning') && cancel) || ok).focus();
      if (field && field.select) field.select();
    }));
  }
  const norm = (m) => (m == null ? '' : String(m));
  const WusoolDialog = {
    // variant: 'danger' (delete, red) | 'warning' (orange) | 'confirm' (green) | 'save' (navy). Auto-detected from the text when omitted.
    confirm(message, opts = {}) {
      const msg = norm(message); const variant = variantFor(msg + ' ' + (opts.title || '') + ' ' + (opts.okText || ''), opts.variant || (opts.danger === true ? 'danger' : (opts.danger === false && !DANGER.test(msg) && !WARN.test(msg) ? 'confirm' : undefined)));
      const title = opts.title || (variant === 'danger' ? t('deleteTitle') : (variant === 'warning' ? t('warnTitle') : t('confirmTitle')));
      return open({ kind: 'confirm', message: msg, variant, title, okText: opts.okText || (variant === 'danger' ? t('del') : t('ok')), cancelText: opts.cancelText || t('cancel') });
    },
    alert(message, opts = {}) { return open({ kind: 'alert', message: norm(message), variant: opts.variant || 'save', title: opts.title || t('noticeTitle'), okText: opts.okText || t('close') }); },
    prompt(message, value, opts = {}) { return open({ kind: 'prompt', message: norm(message), value, variant: opts.variant || 'save', multiline: !!opts.multiline, placeholder: opts.placeholder, title: opts.title || t('inputTitle'), okText: opts.okText || t('save'), cancelText: opts.cancelText || t('cancel') }); },
  };
  window.WusoolDialog = WusoolDialog;

  // ---- Cancel is red everywhere: tag every control whose label starts with "Cancel" / "إلغاء" ----
  const CANCEL_LABEL = /^(cancel|إلغاء|الغاء)(?![a-z\u0600-\u06ff])/i;
  const CANDIDATES = 'button, a.btn, a[role="button"], [role="button"], input[type="button"], input[type="reset"], input[type="submit"]';
  function labelOf(e) { return ((e.tagName === 'INPUT' ? e.value : e.textContent) || '').replace(/\s+/g, ' ').trim(); }
  function tagCancel(root) {
    if (!root || root.nodeType !== 1) return;
    const list = root.matches && root.matches(CANDIDATES) ? [root] : [];
    if (root.querySelectorAll) list.push(...root.querySelectorAll(CANDIDATES));
    for (const e of list) {
      if (e.hasAttribute('data-wu-cancel')) continue;
      if (CANCEL_LABEL.test(labelOf(e))) e.setAttribute('data-wu-cancel', '');
    }
  }
  const scan = () => tagCancel(doc.body);
  if (doc.readyState === 'loading') doc.addEventListener('DOMContentLoaded', scan, { once: true }); else scan();
  let pending = new Set(); let queued = false;
  const flush = () => { queued = false; const nodes = pending; pending = new Set(); nodes.forEach(tagCancel); };
  new MutationObserver((muts) => {
    for (const m of muts) {
      if (m.type === 'childList') {
        m.addedNodes.forEach((n) => { if (n.nodeType === 1) pending.add(n); });
        // a label that was replaced inside an existing button (e.g. "Close" -> "Cancel", or a language switch)
        const own = m.target && m.target.closest ? m.target.closest(CANDIDATES) : null;
        if (own && !own.matches('[data-wu-cancel]:not(:empty)') || (own && m.removedNodes.length)) { own.removeAttribute('data-wu-cancel'); pending.add(own); }
      } else if (m.target) { const host = m.target.nodeType === 3 ? m.target.parentElement : m.target; if (host && host.closest) { const b = host.closest(CANDIDATES); if (b) { b.removeAttribute('data-wu-cancel'); pending.add(b); } } }
    }
    if (!queued && pending.size) { queued = true; requestAnimationFrame(flush); }
  }).observe(doc.documentElement, { childList: true, subtree: true, characterData: true });

  // ---- declarative confirmation: data-wu-confirm ------------------------------------------------
  const approved = new WeakSet();
  function attr(node, name) { return (isAr() && node.getAttribute(name + '-ar')) || node.getAttribute(name) || undefined; }
  function askFor(node) {
    const msg = attr(node, 'data-wu-confirm') || '';
    const dg = node.getAttribute('data-wu-confirm-danger');
    return WusoolDialog.confirm(msg, { title: attr(node, 'data-wu-confirm-title'), okText: attr(node, 'data-wu-confirm-ok'), variant: node.getAttribute('data-wu-confirm-variant') || undefined, danger: dg == null ? undefined : dg !== 'false' });
  }
  doc.addEventListener('click', (e) => {
    const node = e.target.closest && e.target.closest('[data-wu-confirm]:not(form)');
    if (!node || node.disabled || node.getAttribute('aria-disabled') === 'true') return;
    if (approved.has(node)) { approved.delete(node); return; }
    e.preventDefault(); e.stopImmediatePropagation();
    askFor(node).then((yes) => { if (yes) { approved.add(node); node.click(); } });
  }, true);
  doc.addEventListener('submit', (e) => {
    const form = e.target; if (!form || !form.matches || !form.matches('form[data-wu-confirm]')) return;
    if (approved.has(form)) { approved.delete(form); return; }
    if (form.checkValidity && !form.checkValidity()) return; // let the page show its field errors first
    e.preventDefault(); e.stopImmediatePropagation();
    const submitter = e.submitter;
    askFor(form).then((yes) => { if (yes) { approved.add(form); if (form.requestSubmit) form.requestSubmit(submitter || undefined); else form.submit(); } });
  }, true);
})();
