'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  // Standing guidance, not a status: show it as an info note under the page header instead of the global alert bar.
  {
    const ar = document.documentElement.lang === 'ar';
    const note = document.createElement('p');
    note.className = 'wu-callout is-info';
    note.setAttribute('role', 'note');
    const icon = document.createElement('i');
    icon.className = 'bi bi-info-circle';
    icon.setAttribute('aria-hidden', 'true');
    const text = document.createElement('span');
    text.dataset.wusoolEn = 'Use Account Configuration for an audited Enterprise Admin grant with explicit entitlements. Grants do not represent a purchase or payment.';
    text.dataset.wusoolAr = 'استخدم إعدادات الحساب لمنح صلاحية المؤسسات المدقَّقة مع استحقاقات صريحة. المنح لا يمثل عملية شراء أو دفع.';
    text.textContent = ar ? text.dataset.wusoolAr : text.dataset.wusoolEn;
    note.append(icon, text);
    const header = document.querySelector('main .page-header, main .wu-primary-heading');
    if (header) header.after(note); else document.querySelector('main')?.prepend(note);
  }
  document.getElementById('addSubscriptionButton')?.setAttribute('disabled','');
  const service = WusoolDataService;
  const tbody = document.getElementById('subscriptionsTableBody');
  const search = document.getElementById('subscriptionSearch');
  const statusFilter = document.getElementById('subscriptionStatusFilter');
  const stats = document.getElementById('subscriptionStats');
  const modal = new bootstrap.Modal(document.getElementById('subscriptionModal'));
  const organizationSelect = document.getElementById('subscriptionOrganization');
  const badgeClass = (status) => {
    const normalized = String(status).toLowerCase();
    if (normalized === 'active') {
      return 'badge-soft-success';
    }
    if (normalized === 'paused') {
      return 'badge-soft-warning';
    }
    return 'badge-soft-danger';
  };
  const loadOrganizations = async () => {
    WusoolUI.html(
      organizationSelect,
      (await service.getOrganizations())
        .map(
          (item) => `
            <option value="${WusoolUI.escape(item.id)}">${WusoolUI.escape(item.name)}</option>
        `,
        )
        .join(''),
    );
  };
  const renderStats = async () => {
    const items = await service.getSubscriptions();
    const active = items.filter((item) => item.status === 'Active').length;
    const enterprise = items.filter((item) => item.plan === 'Enterprise').length;
    const expiring = items.filter((item) => {
      if (!item.endDate) {
        return false;
      }
      const ms = new Date(item.endDate).getTime() - Date.now();
      const days = ms / 86400000;
      return days >= 0 && days <= 7;
    }).length;
    const cards = [
      ['Subscriptions', items.length, 'bi-credit-card'],
      ['Active', active, 'bi-check-circle'],
      ['Enterprise', enterprise, 'bi-stars'],
      ['Expiring Soon', expiring, 'bi-calendar-x'],
    ];
    WusoolUI.html(
      stats,
      cards
        .map(
          ([label, value, icon]) => `
        <div class="col-12 col-sm-6 col-xl-3">
            <article class="stat-card">
                <div class="d-flex justify-content-between align-items-start">
                    <div>
                        <p class="text-secondary mb-2">${label}</p>
                        <div class="metric">${value}</div>
                    </div>
                    <span class="stat-icon"><i class="bi ${icon}"></i></span>
                </div>
            </article>
        </div>
    `,
        )
        .join(''),
    );
  };
  const render = async () => {
    const items = await service.getSubscriptions({
      search: search.value.trim(),
      status: statusFilter.value,
    });
    const branchRows = (await WusoolServices.listAll('branches')).items;
    WusoolUI.html(
      tbody,
      items.length
        ? (
            await WusoolUI.mapAsync(items, async (item) => {
              const organization = await service.getOrganizationById(item.organizationId);
              const capacity = Number(WusoolServices.effectiveBranchCapacity(item));
              const usage = WusoolServices.branchUsage(branchRows, item.organizationId);
              return `
                <tr>
                    <td>
                        <strong>${WusoolUI.escape(organization?.name || 'Unknown Organization')}</strong>
                    </td>

                    <td>${WusoolUI.escape(item.plan)}</td>

                    <td>
                        <span class="badge ${badgeClass(item.status)}">
                            ${WusoolUI.escape(item.status)}
                        </span>
                    </td>

                    <td><strong>${usage} / ${Number.isFinite(capacity) ? capacity : '—'}</strong> branches
                      ${capacity > 0 ? `<progress class="wu-branch-capacity ${usage >= capacity * .9 ? 'is-full' : ''}" value="${Math.min(usage,capacity)}" max="${capacity}" aria-label="Branch capacity used"></progress>` : ''}
                      <small class="d-block text-muted">Usage / الاستخدام: ${usage}<br>
                      Included / الأساسي: ${WusoolUI.escape(item.pricingSnapshot?.includedCapacity ?? '—')}<br>
                      Extra / الإضافي: ${WusoolUI.escape(item.pricingSnapshot?.extraBranches ?? '—')}<br>
                      ${WusoolUI.escape(item.pricingSnapshot ? item.pricingSnapshot.totalPrice + ' JOD / ' + item.billingCycle : item.developmentOnly || item.origin === 'admin-grant' ? 'No payment / لا يوجد دفع' : item.price == null ? 'Historical price unavailable' : item.price + ' JOD / ' + item.billingCycle)}</small>
                    </td>
                    <td>${WusoolUI.escape(item.billingCycle)}</td>
                    <td>${WusoolUI.escape(item.endDate || '-')}</td>

                    <td>
                        <div class="action-menu">${item.origin==='admin-grant'?`<button type="button" class="btn btn-sm btn-outline-warning" data-status="${WusoolUI.escape(item.id)}" data-value="${item.status==='Active'?'Paused':'Active'}">${item.status==='Active'?'Pause grant / تعليق المنحة':'Resume grant / استئناف المنحة'}</button><button type="button" class="btn btn-sm btn-outline-danger" data-status="${WusoolUI.escape(item.id)}" data-value="Cancelled">Cancel grant / إلغاء المنحة</button>`:''}${item.origin==='admin-grant'?`<button type="button" class="btn btn-sm btn-outline-primary" data-grant-edit="${WusoolUI.escape(item.organizationId)}" data-grant-name="${WusoolUI.escape(organization?.name || '')}"><i class="bi bi-sliders me-1"></i>Edit features / تعديل الصلاحيات</button>`:`<a class="btn btn-sm btn-outline-primary" href="./account-data-review.html?organizationId=${encodeURIComponent(item.organizationId)}">Manage audited grant / إدارة المنحة الموثقة</a>`}</div>
                    </td>
                </tr>
            `;
            })
          ).join('')
        : `
            <tr>
                <td colspan="7" class="text-center py-5 text-secondary">
                    No subscriptions found.
                </td>
            </tr>
        `,
    );
  };
  const clearForm = () => {
    document.getElementById('subscriptionModalTitle').textContent = 'Add Subscription';
    document.getElementById('subscriptionId').value = '';
    document.getElementById('subscriptionPlan').value = 'Standard';
    document.getElementById('subscriptionStatus').value = 'Active';
    document.getElementById('subscriptionBranchLimit').value = 5;
    document.getElementById('subscriptionPrice').value = 0;
    document.getElementById('subscriptionBilling').value = 'Monthly';
    document.getElementById('subscriptionStart').value = new Date().toISOString().slice(0, 10);
    document.getElementById('subscriptionEnd').value = '';
    document.getElementById('subscriptionAutoRenew').checked = true;
    document.getElementById('subscriptionNotes').value = '';
  };
  const fillForm = (item) => {
    document.getElementById('subscriptionModalTitle').textContent = 'Edit Subscription';
    document.getElementById('subscriptionId').value = item.id;
    organizationSelect.value = item.organizationId;
    document.getElementById('subscriptionPlan').value = item.plan;
    document.getElementById('subscriptionStatus').value = item.status;
    document.getElementById('subscriptionBranchLimit').value = item.branchLimit;
    document.getElementById('subscriptionPrice').value = item.price;
    document.getElementById('subscriptionBilling').value = item.billingCycle;
    document.getElementById('subscriptionStart').value = item.startDate;
    document.getElementById('subscriptionEnd').value = item.endDate;
    document.getElementById('subscriptionAutoRenew').checked = item.autoRenew;
    document.getElementById('subscriptionNotes').value = item.notes;
  };
  WusoolUI.listen(document.getElementById('addSubscriptionButton'), 'click', () => {
    clearForm();
    modal.show();
  });
  WusoolUI.listen(document.getElementById('subscriptionForm'), 'submit', async (event) => {
    event.preventDefault();
    await service.saveSubscription({
      id: document.getElementById('subscriptionId').value || undefined,
      organizationId: organizationSelect.value,
      plan: document.getElementById('subscriptionPlan').value,
      status: document.getElementById('subscriptionStatus').value,
      branchLimit: Number(document.getElementById('subscriptionBranchLimit').value),
      price: Number(document.getElementById('subscriptionPrice').value),
      billingCycle: document.getElementById('subscriptionBilling').value,
      startDate: document.getElementById('subscriptionStart').value,
      endDate: document.getElementById('subscriptionEnd').value,
      autoRenew: document.getElementById('subscriptionAutoRenew').checked,
      notes: document.getElementById('subscriptionNotes').value.trim(),
    });
    modal.hide();
    await renderStats();
    await render();
    WusoolAdmin.toast('Subscription saved.');
  });
  WusoolUI.listen(tbody, 'click', async (event) => {
    const edit = event.target.closest('[data-edit]');
    const status = event.target.closest('[data-status]');
    const remove = event.target.closest('[data-delete]');
    if (edit) {
      const item = await service.getSubscriptionById(edit.dataset.edit);
      if (!item) {
        return;
      }
      fillForm(item);
      modal.show();
    }
    if (status) {
      await service.setSubscriptionStatus(status.dataset.status, status.dataset.value);
      await renderStats();
      await render();
      WusoolAdmin.toast('Subscription status updated.');
    }
    if (remove) {
      const item = await service.getSubscriptionById(remove.dataset.delete);
      if (!item || !(await WusoolAdmin.confirm('Move this subscription to Recovery Center?'))) {
        return;
      }
      await service.deleteSubscription(item.id, 'Deleted from Admin Subscriptions');
      await renderStats();
      await render();
      WusoolAdmin.toast('Subscription moved to Recovery Center.');
    }
  });
  WusoolUI.listen(search, 'input', render);
  WusoolUI.listen(statusFilter, 'change', render);
  await loadOrganizations();
  await renderStats();
  window.WusoolLive?.watch('admin-subscriptions', async () => {
    await renderStats();
    await render();
  });
  await render();
});
WusoolUI.enqueue(async()=>{
 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en;
 const section=document.createElement('section');section.className='card p-4 mt-4';const heading=document.createElement('h2'),notice=document.createElement('p'),list=document.createElement('div'),next=document.createElement('button');heading.textContent=t('SQL invoice and payment ledger','سجل الفواتير والمدفوعات');notice.textContent=t('Read-only recorded states; no payment verification or activation is performed here.','حالات مسجلة للقراءة فقط؛ لا يتم تأكيد دفع أو تفعيل هنا.');next.type='button';next.className='btn btn-outline-secondary';next.textContent=t('Next page','الصفحة التالية');section.append(heading,notice,list,next);document.getElementById('subscriptionsTableBody')?.closest('article')?.after(section);let page=1;
 async function load(){next.disabled=true;try{const r=await WusoolHttp.request('/admin/billing/invoices?page='+page);if(!Array.isArray(r.items))throw Error('Invalid ledger');list.replaceChildren();for(const i of r.items){const row=document.createElement('article'),text=document.createElement('p'),button=document.createElement('button'),payments=document.createElement('div');row.className='border rounded p-3 mb-2';text.textContent=[i.number,i.organizationName||i.organizationId,i.total,i.currency,i.state].join(' · ');button.type='button';button.className='btn btn-outline-secondary btn-sm';button.textContent=t('Recorded payments','المدفوعات المسجلة');let paymentPage=1;button.onclick=async()=>{button.disabled=true;try{const p=await WusoolHttp.request('/admin/billing/invoices/'+encodeURIComponent(i.id)+'/payments?page='+paymentPage);if(!Array.isArray(p.items))throw Error('Invalid payments');for(const item of p.items){const line=document.createElement('p');line.textContent=[item.provider,item.amount,item.currency,item.state,item.confirmedAt||'—'].join(' · ');payments.append(line);}if(!p.total)payments.textContent=t('No recorded payments.','لا توجد مدفوعات مسجلة.');button.hidden=paymentPage*100>=p.total;paymentPage++;}catch(e){WusoolUI.message(e.message);}finally{button.disabled=false;}};row.append(text,button,payments);list.append(row);}if(!r.total)list.textContent=t('No recorded invoices.','لا توجد فواتير مسجلة.');next.hidden=page*100>=r.total;}catch(e){list.textContent=t('Ledger unavailable; no local records loaded.','السجل غير متاح؛ لم تُحمّل سجلات محلية.');WusoolUI.message(e.message);}finally{next.disabled=false;}}
 next.onclick=()=>{page++;load();};await load();
});
/* ---- Edit features of an admin grant (no payment). Prefilled from the live grant; saves with its strong ETag so the
   server's version check passes, and every save is recorded in SubscriptionGrantHistory with the given reason. ---- */
WusoolUI.enqueue(async () => {
  const ar = () => document.documentElement.lang === 'ar';
  const L = (en, a) => (ar() ? a : en);
  const FEATURES = [
    ['queueManagement', 'Queue & reception', 'الطابور والاستقبال', 'Verify visitor QR passes and receive visitors at the branch.', 'التحقق من تصريح الزائر (QR) واستقبال الزوار في الفرع.'],
    ['bookingManagement', 'Booking management', 'إدارة الحجوزات', 'Approve, reschedule and cancel visitor bookings.', 'الموافقة على حجوزات الزوار وإعادة جدولتها وإلغاؤها.'],
    ['serviceManagement', 'Service management', 'إدارة الخدمات', 'Add and edit the services offered at each branch.', 'إضافة وتعديل الخدمات المقدمة في كل فرع.'],
    ['accessibilityEvidence', 'Accessibility evidence', 'أدلة إمكانية الوصول', 'Upload photos and evidence for accessibility reviews.', 'رفع الصور والأدلة لمراجعات إمكانية الوصول.'],
    ['reporting', 'Reporting', 'التقارير', 'Organization reports and AI analysis reports.', 'تقارير المؤسسة وتقارير التحليل بالذكاء الاصطناعي.'],
    ['auditHistory', 'Audit history', 'سجل النشاط', 'View the organization activity log.', 'عرض سجل نشاط المؤسسة.'],
  ];
  const CSS = `
  .wge{width:min(640px,94vw);max-height:92vh;padding:0!important;border:1px solid var(--c-2dd4bf-a300)!important;border-radius:22px!important;overflow:hidden;color:var(--c-e6f4f2);
    background:linear-gradient(180deg,var(--c-09263b),var(--c-071c2e))!important;box-shadow:0 30px 80px var(--c-000000-a550)!important}
  .wge::backdrop{background:var(--c-020c14-a700);backdrop-filter:blur(4px)}
  .wge form{display:flex;flex-direction:column;max-height:92vh}
  .wge-head{display:flex;gap:12px;align-items:flex-start;padding:18px 20px 12px;border-bottom:1px solid var(--c-94e6dc-a120)}
  .wge-head .ico{flex:0 0 42px;height:42px;display:grid;place-items:center;border-radius:13px;color:var(--c-04201d);background:linear-gradient(135deg,var(--c-5eead4),var(--c-14b8a6));font-size:1.15rem}
  .wge-head h2{margin:0;font-size:1.08rem;font-weight:800;color:#fff}.wge-head p{margin:2px 0 0;font-size:.84rem;color:var(--c-9cc0bc)}
  .wge-x{margin-inline-start:auto;width:36px;height:36px;border-radius:10px;border:1px solid var(--c-94e6dc-a180);background:var(--c-ffffff-a40);color:#cfe}
  .wge-body{overflow:auto;padding:14px 20px 6px}
  .wge h3{font-size:.72rem;font-weight:800;letter-spacing:.12em;text-transform:uppercase;color:var(--c-70d9d4);margin:10px 0 8px}
  .wge-feat{display:flex;align-items:center;gap:12px;padding:11px 12px;margin-bottom:8px;border-radius:14px;background:var(--c-ffffff-a40);border:1px solid var(--c-94e6dc-a120);cursor:pointer}
  .wge-feat:hover{border-color:var(--c-2dd4bf-a400)}
  .wge-feat strong{display:block;font-size:.92rem;color:#fff}.wge-feat small{display:block;color:var(--c-9cc0bc);font-size:.78rem}
  .wge-feat .txt{flex:1;min-width:0}
  .wge-sw{position:relative;flex:0 0 46px;height:26px;border-radius:26px;background:var(--c-ffffff-a140);transition:background .15s}
  .wge-sw::after{content:"";position:absolute;top:3px;inset-inline-start:3px;width:20px;height:20px;border-radius:50%;background:#fff;transition:transform .15s}
  .wge-feat input{position:absolute;opacity:0;pointer-events:none}
  .wge-feat input:checked+.wge-sw{background:linear-gradient(135deg,var(--c-2dd4bf),var(--c-14b8a6))}
  .wge-feat input:checked+.wge-sw::after{transform:translateX(20px)}
  :dir(rtl) .wge-feat input:checked+.wge-sw::after{transform:translateX(-20px)}
  .wge-feat input:focus-visible+.wge-sw{outline:2px solid var(--c-2dd4bf);outline-offset:2px}
  .wge-grid{display:grid;grid-template-columns:repeat(3,1fr);gap:10px}
  .wge label.f{display:flex;flex-direction:column;gap:4px;font-size:.8rem;font-weight:700;color:#cfe}
  .wge input[type=number],.wge input[type=date],.wge textarea{padding:9px 11px;border-radius:11px;color:#fff;background:var(--c-ffffff-a60);border:1px solid var(--c-94e6dc-a200);font-size:.9rem}
  .wge textarea{min-height:64px;resize:vertical}
  .wge-check{display:flex;align-items:center;gap:8px;font-size:.86rem;font-weight:700;margin:4px 0 8px}
  .wge-msg{min-height:20px;margin:8px 20px 0;font-size:.85rem;font-weight:700}
  .wge-msg.err{color:var(--c-fca5a5)}.wge-msg.ok{color:var(--c-86efac)}
  .wge-foot{display:flex;gap:8px;justify-content:flex-end;padding:12px 20px 18px;border-top:1px solid var(--c-94e6dc-a120);margin-top:8px}
  .wge-btn{height:40px;padding:0 16px;border-radius:11px;font-weight:800;font-size:.88rem;border:1px solid var(--c-94e6dc-a200);background:var(--c-ffffff-a60);color:var(--c-e6f4f2)}
  .wge-btn.primary{border:0;color:var(--c-04201d);background:linear-gradient(135deg,var(--c-5eead4),var(--c-14b8a6))}
  .wge-btn:disabled{opacity:.6}
  @media (max-width:560px){.wge-grid{grid-template-columns:1fr}}`;
  const esc = (v) => WusoolUI.escape(String(v ?? ''));
  const tag = (version) => '"' + String(version).replace(/-/g, '') + '"';

  async function open(orgId, orgName) {
    if (!document.getElementById('wge-style')) { const st = document.createElement('style'); st.id = 'wge-style'; st.textContent = CSS; document.head.append(st); }
    const path = '/organizations/' + encodeURIComponent(orgId) + '/enterprise-grant';
    let grant;
    try { grant = await WusoolHttp.request(path); }
    catch (e) { WusoolAdmin?.toast?.(L('Could not load the grant: ', 'تعذّر تحميل المنحة: ') + (e.message || ''), 'danger'); return; }
    if (!grant?.entitlements) { WusoolAdmin?.toast?.(L('This organization has no admin grant.', 'لا توجد منحة لهذه المؤسسة.'), 'warning'); return; }
    const e = grant.entitlements;
    const d = document.createElement('dialog'); d.className = 'wge';
    d.innerHTML = `<form novalidate>
      <div class="wge-head"><span class="ico"><i class="bi bi-sliders"></i></span><div>
        <h2>${L('Edit features', 'تعديل الصلاحيات')} — ${esc(orgName)}</h2>
        <p>${L('Admin grant · no payment. Changes apply immediately and are recorded in the grant history.', 'منحة من الأدمن · بدون دفع. التغييرات تُطبَّق فورًا وتُسجَّل في سجل المنحة.')}</p></div>
        <button type="button" class="wge-x" data-x aria-label="${L('Close', 'إغلاق')}"><i class="bi bi-x-lg"></i></button></div>
      <div class="wge-body">
        <h3>${L('Features', 'الصلاحيات')}</h3>
        ${FEATURES.map(([k, en, a, den, dar]) => `<label class="wge-feat"><span class="txt"><strong>${L(en, a)}</strong><small>${L(den, dar)}</small></span>
          <input type="checkbox" name="${k}" ${e[k] ? 'checked' : ''}><span class="wge-sw" aria-hidden="true"></span></label>`).join('')}
        <h3>${L('Limits', 'الحدود')}</h3>
        <div class="wge-grid">
          <label class="f">${L('Branches', 'الفروع')}<input type="number" name="branches" min="1" step="1" value="${esc(e.branches)}" required></label>
          <label class="f">${L('Organization users', 'مستخدمو المؤسسة')}<input type="number" name="organizationUsers" min="1" step="1" value="${esc(e.organizationUsers)}" required></label>
          <label class="f">${L('AI analyses / month', 'تحليلات الذكاء/شهر')}<input type="number" name="aiAnalysesPerMonth" min="0" step="1" value="${esc(e.aiAnalysesPerMonth)}" required></label>
        </div>
        <h3>${L('Validity', 'الصلاحية الزمنية')}</h3>
        <label class="wge-check"><input type="checkbox" name="nonExpiring" ${grant.nonExpiring ? 'checked' : ''}>${L('Never expires', 'بدون تاريخ انتهاء')}</label>
        <label class="f" data-end ${grant.nonExpiring ? 'hidden' : ''}>${L('End date', 'تاريخ الانتهاء')}<input type="date" name="endDate" value="${esc((grant.endDate || '').slice(0, 10))}"></label>
        <h3>${L('Reason (saved in history)', 'السبب (يُحفظ في السجل)')}</h3>
        <textarea name="reason" required maxlength="4000">${L('Features updated by admin', 'تحديث الصلاحيات من الأدمن')}</textarea>
      </div>
      <div class="wge-msg" role="status" aria-live="polite"></div>
      <div class="wge-foot"><button type="button" class="wge-btn" data-x>${L('Cancel', 'إلغاء')}</button>
        <button type="submit" class="wge-btn primary"><i class="bi bi-check2-circle me-1"></i>${L('Save changes', 'حفظ التغييرات')}</button></div></form>`;
    document.body.append(d);
    const form = d.querySelector('form'), msg = d.querySelector('.wge-msg');
    const close = () => { d.close(); d.remove(); };
    d.querySelectorAll('[data-x]').forEach((b) => (b.onclick = close));
    d.addEventListener('close', () => d.remove());
    form.elements.nonExpiring.onchange = () => { d.querySelector('[data-end]').hidden = form.elements.nonExpiring.checked; };
    form.onsubmit = async (ev) => {
      ev.preventDefault();
      const f = form.elements, num = (n) => Number(f[n].value);
      const nonExpiring = f.nonExpiring.checked;
      const problem = !f.reason.value.trim() ? L('Write a reason.', 'اكتب سببًا.')
        : !(Number.isInteger(num('branches')) && num('branches') >= 1 && Number.isInteger(num('organizationUsers')) && num('organizationUsers') >= 1 && Number.isInteger(num('aiAnalysesPerMonth')) && num('aiAnalysesPerMonth') >= 0) ? L('Limits must be whole numbers.', 'الحدود يجب أن تكون أرقامًا صحيحة.')
        : !nonExpiring && !f.endDate.value ? L('Choose an end date or "Never expires".', 'اختر تاريخ انتهاء أو "بدون تاريخ انتهاء".') : '';
      if (problem) { msg.className = 'wge-msg err'; msg.textContent = problem; return; }
      const body = {
        reason: f.reason.value.trim(), startDate: grant.startDate, nonExpiring,
        endDate: nonExpiring ? null : new Date(f.endDate.value + 'T23:59:59+03:00').toISOString(),
        entitlements: { branches: num('branches'), organizationUsers: num('organizationUsers'), aiAnalysesPerMonth: num('aiAnalysesPerMonth'),
          ...Object.fromEntries(FEATURES.map(([k]) => [k, f[k].checked])) },
      };
      const save = form.querySelector('[type=submit]'); save.disabled = true; msg.className = 'wge-msg'; msg.textContent = L('Saving…', 'جارٍ الحفظ…');
      try {
        await WusoolHttp.request(path, { method: 'POST', body, headers: { 'If-Match': tag(grant.version) } });
        msg.className = 'wge-msg ok'; msg.textContent = L('Saved. The organization can use the enabled features now.', 'تم الحفظ. يمكن للمؤسسة استخدام الصلاحيات المفعّلة الآن.');
        WusoolAdmin?.toast?.(L('Features saved.', 'تم حفظ الصلاحيات.'));
        setTimeout(() => { close(); window.dispatchEvent(new Event('wusool:grant-saved')); }, 900);
      } catch (error) {
        save.disabled = false; msg.className = 'wge-msg err';
        msg.textContent = error.code === 'ENTITLEMENT_IN_USE' ? L('Limits cannot be lower than the branches or users already in use.', 'لا يمكن أن تكون الحدود أقل من الفروع أو المستخدمين الحاليين.')
          : error.status === 412 ? L('The grant changed meanwhile. Close and open it again.', 'تغيّرت المنحة في الأثناء. أغلق النافذة وافتحها من جديد.')
          : (error.message || L('Could not save.', 'تعذّر الحفظ.'));
      }
    };
    d.showModal();
  }
  document.addEventListener('click', (ev) => {
    const b = ev.target.closest('[data-grant-edit]');
    if (b) { ev.preventDefault(); open(b.dataset.grantEdit, b.dataset.grantName || ''); }
  });
  window.addEventListener('wusool:grant-saved', () => window.WusoolLive?.refresh?.('admin-subscriptions') ?? setTimeout(() => location.reload(), 50));
});
