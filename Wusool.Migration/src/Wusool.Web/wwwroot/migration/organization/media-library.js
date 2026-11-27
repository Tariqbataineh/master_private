'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  // Original optional-presence indicator, not physical readiness or verified bytes.
  const requiredPhotoCount = 1;
  let organizationBranches = [];
  let filteredBranches = [];
  WusoolUI.ready(async () => {
    await loadBranches();
    configureFilters();
    renderPage();
  });
  const loadBranches = async () => {
    const data=await WusoolHttp.request('/organizations/me/media-library');
    if(!Array.isArray(data.branches)||!Array.isArray(data.media))throw Error('Invalid scoped media library');
    organizationBranches=data.branches.map(branch=>({...branch,photos:data.media.filter(m=>m.branchId===branch.id)}));
    filteredBranches=[...organizationBranches];
  };
  const configureFilters = () => {
    const searchInput = document.getElementById('branchSearch');
    const statusFilter = document.getElementById('photoStatusFilter');
    const clearFiltersButton = document.getElementById('clearFiltersButton');
    WusoolUI.listen(searchInput, 'input', filterBranches);
    WusoolUI.listen(statusFilter, 'change', filterBranches);
    WusoolUI.listen(clearFiltersButton, 'click', () => {
      searchInput.value = '';
      statusFilter.value = 'all';
      filterBranches();
    });
  };
  const filterBranches = () => {
    const searchValue = document.getElementById('branchSearch').value.trim().toLowerCase();
    const selectedStatus = document.getElementById('photoStatusFilter').value;
    filteredBranches = organizationBranches.filter((branch) => {
      const branchName = branch.name || '';
      const branchCity = branch.city || '';
      const searchableText = `${branchName} ${branchCity}`.toLowerCase();
      const matchesSearch = searchableText.includes(searchValue);
      const photoStatus = getBranchPhotoStatus(branch);
      const matchesStatus = selectedStatus === 'all' || selectedStatus === photoStatus;
      return matchesSearch && matchesStatus;
    });
    renderBranches();
  };
  const renderPage = () => {
    renderStatistics();
    renderBranches();
  };
  const renderStatistics = () => {
    const completeBranches = organizationBranches.filter((branch) => {
      return getBranchPhotoStatus(branch) === 'complete';
    }).length;
    const incompleteBranches = organizationBranches.filter((branch) => {
      return getBranchPhotoStatus(branch) !== 'complete';
    }).length;
    const totalPhotos = organizationBranches.reduce((total, branch) => {
      return total + getBranchPhotos(branch).length;
    }, 0);
    setTextContent('totalBranches', organizationBranches.length);
    setTextContent('completeBranches', completeBranches);
    setTextContent('incompleteBranches', incompleteBranches);
    setTextContent('totalPhotos', totalPhotos);
  };
  const renderBranches = () => {
    const branchesContainer = document.getElementById('branchesContainer');
    const emptyState = document.getElementById('emptyState');
    const resultsText = document.getElementById('resultsText');
    WusoolUI.html(branchesContainer, '');
    resultsText.textContent =
      `Showing ${filteredBranches.length} ` +
      `${filteredBranches.length === 1 ? 'branch' : 'branches'}`;
    if (filteredBranches.length === 0) {
      branchesContainer.classList.add('d-none');
      emptyState.classList.remove('d-none');
      return;
    }
    branchesContainer.classList.remove('d-none');
    emptyState.classList.add('d-none');
    filteredBranches.forEach((branch) => {
      WusoolUI.insertHTML(branchesContainer, 'beforeend', createBranchCard(branch));
    });
  };
  const createBranchCard = (branch) => {
    const branchPhotos = getBranchPhotos(branch);
    const photoCount = branchPhotos.length;
    const photoStatus = getBranchPhotoStatus(branch);
    const statusInformation = getStatusInformation(photoStatus);
    const progressPercentage = Math.min(Math.round((photoCount / requiredPhotoCount) * 100), 100);
    const progressClass =
      photoStatus === 'complete' ? '' : photoStatus === 'no-photos' ? 'empty' : 'incomplete';
    return `
        <div class="col-12 col-md-6 col-xl-4">
            <article class="branch-photo-card h-100">

                ${createGallery(branch, branchPhotos)}

                <div class="branch-photo-body">

                    <div
                        class="d-flex justify-content-between align-items-start gap-3 mb-3"
                    >
                        <div>
                            <h2 class="h5 fw-bold mb-1">
                                ${escapeHtml(branch.name || 'Unnamed Branch')}
                            </h2>

                            <p class="branch-location mb-0">
                                <i class="bi bi-geo-alt me-1"></i>

                                ${escapeHtml(branch.city || 'Location not provided')}
                            </p>
                        </div>

                        <span
                            class="photo-status ${photoStatus}"
                        >
                            <i class="bi ${statusInformation.icon}"></i>
                            ${statusInformation.label}
                        </span>
                    </div>

                    <p class="small text-secondary mb-2">
                        ${escapeHtml(branch.address || 'Branch address not provided')}
                    </p>

                    <div
                        class="d-flex justify-content-between small mb-2"
                    >
                        <span>
                            Photo coverage
                        </span>

                        <strong>
                            ${progressPercentage}%
                        </strong>
                    </div>

                    <div
                        class="photo-progress mb-4"
                        role="progressbar"
                        aria-label="Photo coverage"
                        aria-valuenow="${progressPercentage}"
                        aria-valuemin="0"
                        aria-valuemax="100"
                    >
                        <div
                            class="photo-progress-bar ${progressClass}"
                            style="width: ${progressPercentage}%"
                        ></div>
                    </div>

                    <div class="d-grid gap-2">

                        <a
                            href="./branch-photos.html?id=${encodeURIComponent(branch.id)}"
                            class="btn btn-wusool"
                        >
                            <i class="bi bi-images me-2"></i>
                            Manage Photos
                        </a>

                        <a
                            href="./organization-branch-details.html?id=${encodeURIComponent(branch.id)}"
                            class="btn btn-outline-wusool"
                        >
                            View Branch Details
                        </a>

                    </div>

                </div>

            </article>
        </div>
    `;
  };
  // Gallery: real branch images (private, organization-scoped download route); others show a tile.
  const mediaUrl = (item) => `/api/branches/${encodeURIComponent(item.branchId)}/ai/media/${encodeURIComponent(item.mediaId)}/download`;
  const isImage = (item) => String(item.contentType || '').startsWith('image/') && item.hasStoredReference && item.mediaId;
  const createGallery = (branch, items) => {
    const images = items.filter(isImage);
    const count = items.length;
    const countLabel = count === 0 ? 'No photos yet' : `${count} ${count === 1 ? 'photo' : 'photos'}`;
    if (!images.length) {
      return `<div class="branch-photo-cover wo-gallery is-empty">
                    <img src="/org/images/branch-thumb.webp" alt="" class="wo-gallery-main" loading="lazy">
                    <span class="photo-count"><i class="bi bi-images me-1"></i>${countLabel}</span>
                </div>`;
    }
    const name = escapeHtml(branch.name || 'Branch');
    const tile = (item, index, cls) => `<button type="button" class="${cls}" data-preview-branch="${escapeHtml(branch.id)}" data-preview-index="${index}" aria-label="Open photo ${index + 1} of ${images.length} for ${name}">
                        <img src="${escapeHtml(mediaUrl(item))}" alt="" loading="lazy">
                    </button>`;
    const thumbs = images.slice(1, 4).map((item, i) => tile(item, i + 1, 'wo-gallery-thumb')).join('');
    const more = images.length > 4 ? `<span class="wo-gallery-more">+${images.length - 4}</span>` : '';
    return `<div class="branch-photo-cover wo-gallery">
                    ${tile(images[0], 0, 'wo-gallery-main-btn')}
                    ${thumbs || more ? `<div class="wo-gallery-strip">${thumbs}${more}</div>` : ''}
                    <span class="photo-count"><i class="bi bi-images me-1"></i>${countLabel}</span>
                </div>`;
  };
  // Large preview dialog (Esc / close button; focus returns to the photo that opened it).
  let previewDialog = null;
  let previewState = null;
  const openPreview = (branchId, index) => {
    const branch = organizationBranches.find((b) => b.id === branchId);
    const images = getBranchPhotos(branch || {}).filter(isImage);
    if (!images.length) return;
    previewState = { branch, images, index: Math.max(0, Math.min(index, images.length - 1)) };
    if (!previewDialog) {
      previewDialog = document.createElement('dialog');
      previewDialog.className = 'wo-photo-dialog';
      previewDialog.setAttribute('aria-labelledby', 'woPhotoTitle');
      WusoolUI.html(previewDialog, `
        <header class="wo-photo-head">
            <h2 id="woPhotoTitle" class="h5 mb-0"></h2>
            <button type="button" class="btn-close" data-preview-close aria-label="Close preview"></button>
        </header>
        <figure class="wo-photo-figure"><img alt=""><figcaption></figcaption></figure>
        <footer class="wo-photo-foot">
            <button type="button" class="btn btn-outline-wusool" data-preview-step="-1"><i class="bi bi-chevron-left me-1"></i>Previous</button>
            <span class="wo-photo-pos" aria-live="polite"></span>
            <button type="button" class="btn btn-outline-wusool" data-preview-step="1">Next<i class="bi bi-chevron-right ms-1"></i></button>
            <a class="btn btn-wusool" data-preview-manage href="#">Manage Photos</a>
        </footer>`);
      document.body.append(previewDialog);
      previewDialog.addEventListener('click', (event) => {
        if (event.target === previewDialog || event.target.closest('[data-preview-close]')) previewDialog.close();
        const step = event.target.closest('[data-preview-step]');
        if (step) showPreview(previewState.index + Number(step.dataset.previewStep));
      });
      previewDialog.addEventListener('keydown', (event) => {
        if (event.key === 'ArrowRight') showPreview(previewState.index + 1);
        if (event.key === 'ArrowLeft') showPreview(previewState.index - 1);
      });
    }
    showPreview(previewState.index);
    previewDialog.showModal();
    previewDialog.querySelector('[data-preview-close]').focus();
  };
  const showPreview = (index) => {
    const { branch, images } = previewState;
    previewState.index = (index + images.length) % images.length;
    const item = images[previewState.index];
    previewDialog.querySelector('#woPhotoTitle').textContent = `${branch.name || 'Branch'} — photo ${previewState.index + 1} of ${images.length}`;
    const img = previewDialog.querySelector('img');
    img.src = mediaUrl(item);
    img.alt = item.caption || `${branch.name || 'Branch'} photo ${previewState.index + 1}`;
    previewDialog.querySelector('figcaption').textContent = item.caption || item.name || '';
    previewDialog.querySelector('.wo-photo-pos').textContent = `${previewState.index + 1} / ${images.length}`;
    previewDialog.querySelectorAll('[data-preview-step]').forEach((b) => { b.hidden = images.length < 2; });
    previewDialog.querySelector('[data-preview-manage]').href = `./branch-photos.html?id=${encodeURIComponent(branch.id)}`;
  };
  document.addEventListener('click', (event) => {
    const trigger = event.target.closest('[data-preview-branch]');
    if (trigger) openPreview(trigger.dataset.previewBranch, Number(trigger.dataset.previewIndex) || 0);
  });
  const getBranchPhotos = (branch) => {
    return [...(Array.isArray(branch.photos)?branch.photos:[]),...(Array.isArray(branch.videos)?branch.videos:[])];
  };
  const getBranchPhotoStatus = (branch) => {
    const photoCount = getBranchPhotos(branch).length;
    if (photoCount === 0) {
      return 'no-photos';
    }
    if (photoCount >= requiredPhotoCount) {
      return 'complete';
    }
    return 'incomplete';
  };
  const getStatusInformation = (status) => {
    const statuses = {
      complete: {
        label: 'Photos added',
        icon: 'bi-check-circle-fill',
      },
      incomplete: {
        label: 'Provided (optional)',
        icon: 'bi-exclamation-circle-fill',
      },
      'no-photos': {
        label: 'No photos',
        icon: 'bi-image',
      },
    };
    return statuses[status];
  };
  const setTextContent = (elementId, value) => {
    const element = document.getElementById(elementId);
    if (element) {
      element.textContent = value;
    }
  };
  const escapeHtml = (value) => {
    const temporaryElement = document.createElement('div');
    temporaryElement.textContent = String(value);
    return temporaryElement.innerHTML;
  };
});
