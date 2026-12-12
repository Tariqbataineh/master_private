WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  WusoolUI.ready(async () => {
    if (!(await protectBranchesPage())) {
      return;
    }
    initializeFilters();
    initializeSidebar();
    initializeAddBranchButtons();
    initializeDeleteBranch();
    initializeLogout();
    await loadOrganizationName();
    await initializeBranches();
    window.WusoolLive?.watch('organization-branches', initializeBranches);
  });
  const defaultBranches = [];
  let organizationBranches = [];
  let branchToDeleteId = null;
  let deleteBranchModal = null;
  const isArabic = () => document.documentElement.lang === 'ar';
  const text = (english, arabic) => (isArabic() ? arabic : english);
  const number = (value) => new Intl.NumberFormat(isArabic() ? 'ar-JO' : 'en-JO').format(value);
  const readStoredObject = async (key) => {
    try {
      const storedValue = await WusoolServices.rawRead(key);
      return storedValue ? JSON.parse(storedValue) : null;
    } catch (error) {
      throw error;
      console.error(`Unable to read ${key}:`, error);
      return null;
    }
  };
  const protectBranchesPage = async () => {const state=await WusoolServices.getOrganizationAccess();if(state.state!=='ready')throw new Error('Organization approval or an active subscription is required. No local data was loaded.');return true;};
  const getActiveSubscription = async () => {
    const access=await WusoolServices.getOrganizationAccess();
    if(!access.subscription)throw new Error('An active server subscription is required.');
    return access.subscription;
  };
  const getBranchLimit = async () => {
    const subscription = await getActiveSubscription();
    return WusoolServices.effectiveBranchCapacity(subscription);
  };
  const initializeBranches = async () => {
    const storedBranches = await readStoredObject('wusoolOrganizationBranches');
    if (Array.isArray(storedBranches)) {
      organizationBranches = storedBranches.map((branch) => ({
        ...branch,
        status:
          {
            active: 'approved',
            published: 'approved',
            pending: 'pending-review',
            'changes-requested': 'changes-required',
          }[String(branch.status).toLowerCase()] || String(branch.status).toLowerCase(),
      }));
    } else {
      const branchLimit = await getBranchLimit();
      organizationBranches = defaultBranches.slice(
        0,
        Math.min(branchLimit, defaultBranches.length),
      );
      await saveBranches();
    }
    populateCityFilter();
    await loadBranchCovers();
    await loadInsights();
    await renderBranches();
  };
  // Stored AI accessibility analysis per branch (photos + reported features), plus "analyze all".
  let insights = new Map();
  const loadInsights = async () => {
    await new Promise((done) => { if (window.WusoolBranchInsight) return done(); const s = document.createElement('script'); s.src = '/migration/organization/branch-insight.js?v=2'; s.onload = s.onerror = done; document.head.append(s); });
    const BI = window.WusoolBranchInsight; if (!BI) return;
    try { const data = await BI.list(); insights = new Map((data.items || []).filter((x) => x.current || x.latest).map((x) => [String(x.branchId).toLowerCase(), x.current || x.latest])); } catch { insights = new Map(); }
    mountAnalyzeAll(BI);
  };
  const mountAnalyzeAll = (BI) => {
    const card = document.querySelector('.branches-card'); if (!card || document.getElementById('wbiAllBar')) return;
    const bar = document.createElement('div'); bar.id = 'wbiAllBar'; bar.className = 'wbi-allbar';
    const copy = document.createElement('p'); const title = document.createElement('strong'); const hint = document.createElement('small');
    title.textContent = text('AI accessibility analysis', 'تحليل الوصول بالذكاء الاصطناعي');
    hint.textContent = text('Scores every branch from its photos and the features you reported (ramp, elevator, …). Unverified features count until admin review.', 'يقيّم كل فرع من صوره والميزات التي أدخلتها (الرامب، المصعد…). الميزات غير الموثقة تُحتسب لحين مراجعة الإدارة.');
    copy.append(title, hint);
    const button = document.createElement('button'); button.type = 'button'; button.className = 'wbi-btn is-inline'; button.textContent = text('Analyze all branches', 'حلّل كل الفروع');
    const status = document.createElement('p'); status.className = 'wbi-status'; status.setAttribute('role', 'status'); status.setAttribute('aria-live', 'polite');
    button.addEventListener('click', async () => {
      const list = organizationBranches.filter((b) => b.id); if (!list.length) return;
      button.disabled = true; button.classList.add('is-busy'); let ok = 0, failed = 0; const errors = [];
      for (const [i, b] of list.entries()) {
        status.className = 'wbi-status'; status.textContent = text(`Analyzing ${i + 1} of ${list.length}: ${b.name}…`, `جارٍ تحليل ${i + 1} من ${list.length}: ${b.name}…`);
        try { const r = await BI.analyze(b.id); insights.set(String(b.id).toLowerCase(), r); ok++; } catch (e) { failed++; errors.push(b.name + ': ' + e.message); }
        await renderBranches();
      }
      status.className = 'wbi-status' + (failed ? ' is-error' : ''); status.textContent = failed ? text(`${ok} analyzed, ${failed} not analyzed — `, `تم تحليل ${ok}، ولم يُحلَّل ${failed} — `) + errors.join(' · ') : text(`All ${ok} branches analyzed.`, `تم تحليل جميع الفروع (${ok}).`);
      button.disabled = false; button.classList.remove('is-busy');
    });
    const side = document.createElement('div'); side.append(button, status);
    const icon = document.createElement('span'); icon.className = 'wu-branch-ai-icon';
    icon.setAttribute('aria-hidden', 'true');
    const stars = document.createElement('i'); stars.className = 'bi bi-stars'; icon.append(stars);
    bar.append(icon, copy, side); card.before(bar);
  };
  // Real branch photos (first uploaded image per branch) from the organization media library.
  let branchCovers = new Map();
  const loadBranchCovers = async () => {
    try {
      const response = await fetch('/org/actions/organizations/me/media-library', { credentials: 'same-origin', headers: { Accept: 'application/json' } });
      if (!response.ok) return;
      const library = await response.json();
      const covers = new Map();
      for (const item of library.media || []) {
        if (!covers.has(item.branchId) && String(item.contentType || '').startsWith('image/') && item.hasStoredReference && item.mediaId) {
          covers.set(item.branchId, `/api/branches/${encodeURIComponent(item.branchId)}/ai/media/${encodeURIComponent(item.mediaId)}/download`);
        }
      }
      branchCovers = covers;
    } catch {
      branchCovers = new Map();
    }
  };
  const branchCover = (branch) => branchCovers.get(branch.id) || '/org/images/branch-thumb.webp';
  const saveBranches = async (branches = organizationBranches) => {
    await WusoolServices.rawWrite(
      'wusoolOrganizationBranches',
      JSON.stringify(branches),
    );
  };
  // Text added with the redesign, kept in step with the selected language.
  const applyStaticText = () => {
    const set = (id, en, ar) => { const el = document.getElementById(id); if (el) el.textContent = text(en, ar); };
    set('branchesHeroSubtitle', 'Manage branches and track accessibility reviews', 'أدر الفروع وتابع مراجعات إمكانية الوصول');
    set('branchCapacityTitle', 'Branch Capacity', 'سعة الفروع');
    set('branchListTitle', 'Branch List', 'قائمة الفروع');
    set('branchesLiveChip', 'Live data', 'بيانات مباشرة');
    const search = document.getElementById('branchSearch');
    if (search) search.placeholder = text('Branch name or city', 'اسم الفرع أو المدينة');
  };
  const renderBranches = async () => {
    applyStaticText();
    const filteredBranches = getFilteredBranches();
    const tableBody = document.getElementById('branchesTableBody');
    const emptyState = document.getElementById('emptyBranchesState');
    WusoolUI.html(tableBody, '');
    filteredBranches.forEach((branch) => {
      tableBody.appendChild(createBranchRow(branch));
    });
    const hasResults = filteredBranches.length > 0;
    document.querySelector('.branches-table').classList.toggle('d-none', !hasResults);
    emptyState.classList.toggle('d-none', hasResults);
    document.getElementById('resultsCount').textContent = text(`Showing ${formatBranchCount(filteredBranches.length)}`, `عرض ${formatBranchCount(filteredBranches.length)}`);
    const headerCount = document.getElementById('branchListCount');
    if (headerCount) headerCount.textContent = document.getElementById('resultsCount').textContent;
    updateStatistics();
    await updateSubscriptionUsage();
    await updateAddBranchButton();
  };
  const createBranchRow = (branch) => {
    const row = document.createElement('tr');
    WusoolUI.html(
      row,
      `
        <td>
            <div class="branch-name">
                <img class="branch-thumb" src="${WusoolUI.escape(branchCover(branch))}" alt="" loading="lazy" width="92" height="62">
                <div>
                    <strong>${escapeHtml(branch.name)}</strong>
                    ${branch.type ? `<small>${escapeHtml(branch.type)}</small>` : ''}
                </div>
            </div>
        </td>
        <td>${escapeHtml(branch.city)}</td>
        <td>
            ${
              insights.has(String(branch.id).toLowerCase())
                ? `<span class="wbi-list-score" data-wbi-score="${WusoolUI.escape(String(branch.id))}"></span>`
                : branch.score != null
                ? `<span class="score-value">${WusoolUI.escape(branch.score)}%</span>`
                : `<span class="score-none" aria-label="${WusoolUI.escape(text('Not evaluated', 'لم يُقيَّم'))}" title="${WusoolUI.escape(text('Not evaluated', 'لم يُقيَّم'))}">—</span>`
            }
        </td>
        <td>${createStatusBadge(branch.status)}</td>
        <td><span class="small">${formatDate(branch.updatedAt)}</span></td>
        <td>${createBranchActions(branch)}</td>
    `,
    );
    const scoreHost = row.querySelector('[data-wbi-score]'); const BI = window.WusoolBranchInsight;
    if (scoreHost && BI) { const latest = insights.get(String(branch.id).toLowerCase()); const copy = document.createElement('span'); const strong = document.createElement('strong'); const small = document.createElement('small'); strong.textContent = BI.bandText(latest.band); small.textContent = (latest.featureSummary?.unverified ? text('Unverified features', 'ميزات غير موثقة') : text('Verified', 'موثق')); copy.append(strong, small); scoreHost.append(BI.ring(latest.score, latest.band, 'sm'), copy); }
    // A missing or unauthorized photo falls back to the standard branch image.
    row.querySelector('.branch-thumb')?.addEventListener('error', (event) => {
      if (!event.target.src.endsWith('/org/images/branch-thumb.webp')) event.target.src = '/org/images/branch-thumb.webp';
    }, { once: true });
    return row;
  };
  const createStatusBadge = (status) => {
    const statusInformation = {
      approved: {
        label: text('Active', 'نشط'),
        icon: 'bi-check-circle',
      },
      'pending-review': {
        label: text('Pending Review', 'قيد المراجعة'),
        icon: 'bi-clock',
      },
      'changes-required': {
        label: text('Changes Required', 'التعديلات مطلوبة'),
        icon: 'bi-exclamation-circle-fill',
      },
      draft: {
        label: text('Draft', 'مسودة'),
        icon: 'bi-file-earmark-text',
      },
    };
    const currentStatus = statusInformation[status] || statusInformation.draft;
    return `
        <span class="
            status-badge
            status-${status}
        ">
            <i class="bi ${currentStatus.icon}"></i>
            ${currentStatus.label}
        </span>
    `;
  };
  // Row actions stay visible as small glossy buttons, side by side (no overflow menu).
  const createBranchActions = (branch) => {
    const id = encodeURIComponent(branch.id);
    const name = escapeHtml(branch.name);
    const link = (href, label, cls = '') => `<a href="${href}" class="wo-act ${cls}" aria-label="${WusoolUI.escape(label)} — ${name}">${escapeHtml(label)}</a>`;
    const details = link(`./organization-branch-details.html?id=${id}`, text('View Details', 'عرض التفاصيل'));
    const review = link(`./branch-review-status.html?id=${id}`, text('Review Status', 'حالة المراجعة'));
    let actions;
    if (branch.status === 'pending-review') {
      actions = [link(`./branch-review-status.html?id=${id}`, text('Track Review', 'تابع المراجعة'), 'is-amber'), details];
    } else if (branch.status === 'draft') {
      actions = [
        link(`./edit-branch.html?id=${id}`, text('Continue', 'متابعة')),
        details,
        review,
        `<button type="button" class="wo-act is-danger" data-delete-draft="${WusoolUI.escape(branch.id)}" aria-label="${WusoolUI.escape(text('Delete Draft', 'حذف المسودة'))} — ${name}">${escapeHtml(text('Delete Draft', 'حذف المسودة'))}</button>`,
      ];
    } else if (branch.status === 'changes-required') {
      actions = [link(`./edit-branch.html?id=${id}`, text('Edit', 'تعديل'), 'is-amber'), details, review];
    } else {
      actions = [details, review];
    }
    return `<div class="wo-actions">${actions.join('')}</div>`;
  };
  const getFilteredBranches = () => {
    const searchValue = document.getElementById('branchSearch').value.trim().toLowerCase();
    const selectedCity = document.getElementById('cityFilter').value;
    const selectedStatus = document.getElementById('statusFilter').value;
    const sortValue = document.getElementById('sortBranches').value;
    const filteredBranches = organizationBranches.filter((branch) => {
      const matchesSearch =
        branch.name.toLowerCase().includes(searchValue) ||
        branch.city.toLowerCase().includes(searchValue);
      const matchesCity = selectedCity === 'all' || branch.city === selectedCity;
      const matchesStatus = selectedStatus === 'all' || branch.status === selectedStatus;
      return matchesSearch && matchesCity && matchesStatus;
    });
    return sortBranchResults(filteredBranches, sortValue);
  };
  const sortBranchResults = (branches, sortValue) => {
    const sortedBranches = [...branches];
    if (sortValue === 'name') {
      return sortedBranches.sort((first, second) => {
        return first.name.localeCompare(second.name);
      });
    }
    if (sortValue === 'score-high') {
      return sortedBranches.sort((first, second) => {
        return (second.score ?? -1) - (first.score ?? -1);
      });
    }
    if (sortValue === 'score-low') {
      return sortedBranches.sort((first, second) => {
        return (first.score ?? 101) - (second.score ?? 101);
      });
    }
    return sortedBranches.sort((first, second) => {
      return new Date(second.updatedAt) - new Date(first.updatedAt);
    });
  };
  const initializeFilters = () => {
    const filterElements = [
      document.getElementById('branchSearch'),
      document.getElementById('cityFilter'),
      document.getElementById('statusFilter'),
      document.getElementById('sortBranches'),
    ];
    filterElements.forEach((element) => {
      WusoolUI.listen(element, element.tagName === 'INPUT' ? 'input' : 'change', renderBranches);
    });
  };
  const populateCityFilter = () => {
    const cityFilter = document.getElementById('cityFilter');
    const selected = cityFilter.value;
    Array.from(cityFilter.querySelectorAll('option'))
      .slice(1)
      .forEach((option) => option.remove());
    const cities = [...new Set(organizationBranches.map((branch) => branch.city))].sort();
    cities.forEach((city) => {
      const option = document.createElement('option');
      option.value = city;
      option.textContent = city;
      cityFilter.appendChild(option);
    });
    cityFilter.value = selected;
  };
  const updateStatistics = () => {
    const approvedCount = organizationBranches.filter(
      (branch) => branch.status === 'approved',
    ).length;
    const pendingCount = organizationBranches.filter(
      (branch) => branch.status === 'pending-review',
    ).length;
    const attentionCount = organizationBranches.filter(
      (branch) => branch.status === 'changes-required' || branch.status === 'draft',
    ).length;
    document.getElementById('totalBranches').textContent = organizationBranches.length;
    document.getElementById('approvedBranches').textContent = approvedCount;
    document.getElementById('pendingBranches').textContent = pendingCount;
    document.getElementById('attentionBranches').textContent = attentionCount;
  };
  const updateSubscriptionUsage = async () => {
    const subscription = await getActiveSubscription();
    const branchLimit = await getBranchLimit();
    const branchCount = WusoolServices.branchUsage(organizationBranches);
    const usagePercentage = Math.min((branchCount / branchLimit) * 100, 100);
    const excess = Math.max(0, branchCount - branchLimit);
    document.getElementById('currentPlanName').textContent = text(
      subscription.planName ? `${subscription.planName} plan` : 'Current subscription',
      subscription.planName ? `خطة ${subscription.planName}` : 'الاشتراك الحالي',
    );
    document.getElementById('branchUsageText').textContent = text(
      `${number(branchCount)} of ${number(branchLimit)} branches used`,
      `${number(branchCount)} من ${number(branchLimit)} فروع مستخدمة`,
    );
    const usageStatus = document.getElementById('branchCapacityStatus');
    usageStatus.textContent = excess
      ? text(
          `Capacity exceeded by ${number(excess)}. Existing branches remain available, but a subscription upgrade is required before adding another branch.`,
          `تم تجاوز السعة بمقدار ${number(excess)}. تبقى الفروع الحالية متاحة، ويلزم ترقية الاشتراك قبل إضافة فرع جديد.`,
        )
      : text(
          `${number(branchLimit - branchCount)} branch capacity remaining.`,
          `السعة المتبقية ${number(branchLimit - branchCount)} ${branchLimit - branchCount === 1 ? 'فرع' : 'فروع'}.`,
        );
    usageStatus.classList.toggle('capacity-exceeded', excess > 0);
    const progressBar = document.getElementById('branchUsageProgress');
    progressBar.style.width = `${usagePercentage}%`;
    const percentLabel = document.getElementById('branchUsagePercent');
    if (percentLabel) percentLabel.textContent = `${number(Math.round((branchCount / branchLimit) * 100))}%`;
    progressBar.setAttribute('aria-valuenow', usagePercentage.toString());
    progressBar.setAttribute('aria-valuemin', '0');
    progressBar.setAttribute('aria-valuemax', '100');
    progressBar.setAttribute(
      'aria-valuetext',
      text(
        `${number(branchCount)} branches used of ${number(branchLimit)} subscribed${excess ? `; ${number(excess)} over capacity` : ''}`,
        `${number(branchCount)} فرعًا مستخدمًا من أصل ${number(branchLimit)}${excess ? `؛ تجاوز بمقدار ${number(excess)}` : ''}`,
      ),
    );
  };
  const initializeAddBranchButtons = () => {
    WusoolUI.listen(document.getElementById('addBranchButton'), 'click', handleAddBranch);
    WusoolUI.listen(document.getElementById('emptyStateAddButton'), 'click', handleAddBranch);
  };
  const handleAddBranch = async () => {
    const branchLimit = await getBranchLimit();
    if (organizationBranches.length >= branchLimit) {
      showToast(
        text(
          `Your subscription includes ${number(branchLimit)} branches. Upgrade your subscription to add another branch.`,
          `يشمل اشتراكك ${number(branchLimit)} ${branchLimit === 1 ? 'فرعًا' : 'فروع'}. رقِّ الاشتراك لإضافة فرع آخر.`,
        ),
        'warning',
      );
      return;
    }
    window.location.href = './add-branch.html';
  };
  const updateAddBranchButton = async () => {
    const addBranchButton = document.getElementById('addBranchButton');
    const limitReached = organizationBranches.length >= (await getBranchLimit());
    WusoolUI.html(
      addBranchButton,
      limitReached
        ? `
                <i class="bi bi-lock me-2"></i>
                ${text('Branch capacity reached', 'تم بلوغ سعة الفروع')}
            `
        : `
                <i class="bi bi-plus-lg me-2"></i>
                ${text('Add New Branch', 'إضافة فرع جديد')}
            `,
    );
    addBranchButton.classList.toggle('btn-wusool', !limitReached);
    addBranchButton.classList.toggle('btn-secondary', limitReached);
    addBranchButton.setAttribute('aria-disabled', String(limitReached));
    addBranchButton.setAttribute('aria-describedby', 'branchCapacityStatus');
    document.getElementById('emptyStateAddButton')?.setAttribute('aria-disabled', String(limitReached));
  };
  const initializeDeleteBranch = () => {
    deleteBranchModal = new bootstrap.Modal(document.getElementById('deleteBranchModal'));
    WusoolUI.listen(document.getElementById('confirmDeleteButton'), 'click', deleteSelectedBranch);
    WusoolUI.listen(document.getElementById('deleteBranchModal'), 'hidden.bs.modal', () => {
      branchToDeleteId = null;
    });
    WusoolUI.listen(document.getElementById('branchesTableBody'), 'click', (event) => {
      const trigger = event.target.closest('[data-delete-draft]');
      if (!trigger) return;
      openDeleteBranchModal(trigger.dataset.deleteDraft);
    });
  };
  const openDeleteBranchModal = (branchId) => {
    const branch = WusoolBranchWorkflow.eligibleDraft(organizationBranches, branchId);
    if (!branch) {
      return;
    }
    branchToDeleteId = branchId;
    document.getElementById('deleteBranchName').textContent = branch.name;
    deleteBranchModal.show();
  };
  const deleteSelectedBranch = async () => {
    if (branchToDeleteId === null) return;
    // Do not update the UI's copy before storage confirms the soft delete.
    // This matters when a second tab changed the list after it was loaded.
    const draft = WusoolBranchWorkflow.eligibleDraft(organizationBranches, branchToDeleteId);
    if (!draft) return;
    const remaining = organizationBranches.filter((branch) => branch.id !== branchToDeleteId);
    try {
      await WusoolServices.deleteBranch(branchToDeleteId);
    } catch (error) {
      showToast(
        error?.code === 'CONFLICT'
          ? text('Branch data changed. Refresh the list and try again.', 'تغيّرت بيانات الفروع. حدّث القائمة ثم حاول مجددًا.')
          : text('Unable to delete the branch draft. Please try again.', 'تعذّر حذف مسودة الفرع. حاول مجددًا.'),
        'warning',
      );
      return;
    }
    organizationBranches = remaining;
    populateCityFilterAgain();
    await renderBranches();
    deleteBranchModal.hide();
    branchToDeleteId = null;
    showToast(text('The branch draft was deleted successfully.', 'تم حذف مسودة الفرع بنجاح.'), 'success');
  };
  const populateCityFilterAgain = () => {
    const cityFilter = document.getElementById('cityFilter');
    const selectedValue = cityFilter.value;
    WusoolUI.html(
      cityFilter,
      `
        <option value="all">
            All Cities
        </option>
    `,
    );
    populateCityFilter();
    const optionExists = Array.from(cityFilter.options).some((option) => {
      return option.value === selectedValue;
    });
    cityFilter.value = optionExists ? selectedValue : 'all';
  };
  const initializeSidebar = () => {
    const sidebar = document.getElementById('organizationSidebar');
    const overlay = document.getElementById('sidebarOverlay');
    const openButton = document.getElementById('openSidebarButton');
    const closeButton = document.getElementById('closeSidebarButton');
    const openSidebar = () => {
      sidebar.classList.add('open');
      overlay.classList.add('show');
      document.body.classList.add('overflow-hidden');
      closeButton.focus();
    };
    const closeSidebar = () => {
      sidebar.classList.remove('open');
      overlay.classList.remove('show');
      document.body.classList.remove('overflow-hidden');
      if (document.activeElement === closeButton || sidebar.contains(document.activeElement)) {
        openButton.focus();
      }
    };
    WusoolUI.listen(openButton, 'click', openSidebar);
    WusoolUI.listen(closeButton, 'click', closeSidebar);
    WusoolUI.listen(overlay, 'click', closeSidebar);
    WusoolUI.listen(document, 'keydown', (event) => {
      if (event.key === 'Escape' && sidebar.classList.contains('open')) closeSidebar();
    });
    WusoolUI.listen(window, 'resize', () => {
      if (window.innerWidth >= 992) {
        closeSidebar();
      }
    });
  };
  const initializeLogout = () => {
    WusoolUI.listen(document.getElementById('logoutButton'), 'click', async () => {
      await WusoolServices.logout();
      window.location.replace('./organization-login.html');
    });
  };
  const loadOrganizationName = async () => {
    const organization = await readStoredObject('wusoolOrganization');
    const organizationName =
      organization?.organizationName ||
      organization?.companyName ||
      organization?.name ||
      'Organization';
    document.getElementById('sidebarOrganizationName').textContent = organizationName;
  };
  const showToast = (message, type = 'success') => {
    const toastElement = document.getElementById('branchesToast');
    const toastMessage = document.getElementById('toastMessage');
    const toastIcon = document.getElementById('toastIcon');
    toastMessage.textContent = message;
    toastIcon.className =
      type === 'warning'
        ? 'bi bi-exclamation-triangle-fill text-warning me-2'
        : 'bi bi-check-circle-fill text-success me-2';
    const toast = bootstrap.Toast.getOrCreateInstance(toastElement);
    toast.show();
  };
  const formatDate = (dateValue) => {
    return new Intl.DateTimeFormat(isArabic() ? 'ar-JO' : 'en-JO', {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
    }).format(new Date(dateValue));
  };
  const formatBranchCount = (count) => {
    if (!isArabic()) return `${number(count)} ${count === 1 ? 'branch' : 'branches'}`;
    if (count === 0) return 'لا توجد فروع';
    if (count === 1) return 'فرع واحد';
    if (count === 2) return 'فرعان';
    if (count >= 3 && count <= 10) return `${number(count)} فروع`;
    return `${number(count)} فرعًا`;
  };
  const escapeHtml = (value) => {
    const temporaryElement = document.createElement('div');
    temporaryElement.textContent = value ?? '';
    return temporaryElement.innerHTML;
  };

  /*
      Needed because the table action is created
      dynamically using HTML.
  */
  WusoolUI.listen(document, 'wxi:language', renderBranches);
});
