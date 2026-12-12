'use strict';

/*
    Create the shared mobile overlay immediately. Page scripts register
    their DOMContentLoaded handlers before this file and can safely find
    the overlay when those handlers run.
*/
WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  if (document.getElementById('organizationSidebarContainer')) {
    findOrCreateSidebarOverlay();
  }
  await initializeSharedOrganizationSidebar();
  async function initializeSharedOrganizationSidebar() {
    const container = document.getElementById('organizationSidebarContainer');
    if (!container) {
      return;
    }
    try {
      let html = document.getElementById('wusool-portal-sidebar')?.innerHTML;
      if (!html) {
        const response = await fetch('../components/organization-sidebar.html');
        if (!response.ok) throw new Error(`Unable to load sidebar (${response.status})`);
        html = await response.text();
      }
      WusoolUI.html(container, html);
      document.body.classList.add('has-organization-sidebar');
      setOrganizationSidebarActiveLink();
      // Business profile is intentionally not loaded in this hosting-only phase.
      if(!document.querySelector('#sidebarToggleButton,#openSidebarButton,#sidebarToggle,[data-sidebar-toggle],[aria-controls="organizationSidebar"]')){const main=document.querySelector('main'),head=main?.querySelector('header')||main;if(head){const toggle=document.createElement('button');toggle.id='sidebarToggleButton';toggle.type='button';toggle.className='sidebar-toggle btn btn-outline-secondary d-lg-none';toggle.setAttribute('aria-controls','organizationSidebar');toggle.setAttribute('aria-label','Open navigation menu');toggle.innerHTML='<i class="bi bi-list" aria-hidden="true"></i>';head.prepend(toggle);}}
    connectOrganizationSidebarControls();
    } catch (error) {
      if (WusoolServices.mode === 'api') throw error;
      console.error(error);
      WusoolUI.html(
        container,
        `
            <div class="alert alert-danger m-3" role="alert">
                Navigation could not be loaded. Please refresh the page.
            </div>
        `,
      );
    }
  }
  function setOrganizationSidebarActiveLink() {
    const currentPage = (window.WusoolPagePath || location.pathname).split('/').pop() || 'organization-dashboard.html';
    const branchPages = new Set([
      'add-branch.html',
      'branch-accessibility.html',
      'branch-ai-review.html',
      'branch-photos.html',
      'branch-review-status.html',
      'branch-submission-success.html',
      'branch-submit-review.html',
      'branch-working-hours.html',
      'organization-branch-details.html',
    ]);
    const activePage = branchPages.has(currentPage) ? 'branches.html' : currentPage;
    document.querySelectorAll('#organizationSidebar .sidebar-link[data-page]').forEach((link) => {
      const isActive = link.dataset.page === activePage && (!link.dataset.recruitmentView || link.dataset.recruitmentView === (new URLSearchParams(location.search).get('view')||'overview'));
      link.classList.toggle('active', isActive);
      if (isActive) {
        link.setAttribute('aria-current', 'page');
      } else {
        link.removeAttribute('aria-current');
      }
    });
  }
  async function loadOrganizationSidebarProfile() {
    const organization = await readOrganizationSession();
    if (!organization) {
      return;
    }
    const organizationName =
      organization.organizationName ||
      organization.name ||
      organization.managerName ||
      'Organization Manager';
    const organizationEmail =
      organization.email || organization.managerEmail || '';
    const nameElement = document.getElementById('sidebarOrganizationName');
    const emailElement = document.getElementById('sidebarOrganizationEmail');
    const initialsElement = document.getElementById('sidebarOrganizationInitials');
    if (nameElement) {
      nameElement.textContent = organizationName;
    }
    if (emailElement) {
      emailElement.textContent = organizationEmail;
    }
    if (initialsElement) {
      initialsElement.textContent = getOrganizationInitials(organizationName);
    }
  }
  async function readOrganizationSession() {
    const storageKeys = [
      'wusoolOrganization',
      'wusoolCurrentOrganization',
      'currentOrganization',
      'organizationUser',
    ];
    for (const storageKey of storageKeys) {
      const storages = [sessionStorage, localStorage];
      for (const storage of storages) {
        try {
          const storedValue = await WusoolServices.rawRead(storageKey);
          if (storedValue) {
            return JSON.parse(storedValue);
          }
        } catch (error) {
          if (WusoolServices.mode === 'api') throw error;
          console.warn(`Unable to read ${storageKey}:`, error);
        }
      }
    }
    return null;
  }
  function getOrganizationInitials(name) {
    return (
      name
        .trim()
        .split(/\s+/)
        .slice(0, 2)
        .map((word) => word.charAt(0).toUpperCase())
        .join('') || 'OM'
    );
  }
  function connectOrganizationSidebarControls() {
    const sidebar = document.getElementById('organizationSidebar');
    const closeButton = document.getElementById('closeOrganizationSidebar');
    const overlay = findOrCreateSidebarOverlay();
    const toggleButtons = document.querySelectorAll(
      [
        '#sidebarToggleButton',
        '#openSidebarButton',
        '#sidebarToggle',
        '[data-sidebar-toggle]',
        "[data-bs-target='#organizationSidebar']",
      ].join(','),
    );
    if (!sidebar) {
      return;
    }
    const openSidebar = () => {
      sidebar.classList.add('open', 'show');
      sidebar.setAttribute('aria-modal', 'true');
      document.body.classList.add('organization-sidebar-open');
      if (overlay) {
        overlay.classList.add('show');
      }
      toggleButtons.forEach((button) => {
        button.setAttribute('aria-expanded', 'true');
      });
    };
    const closeSidebar = () => {
      sidebar.classList.remove('open', 'show');
      sidebar.removeAttribute('aria-modal');
      document.body.classList.remove('organization-sidebar-open');
      if (overlay) {
        overlay.classList.remove('show');
      }
      toggleButtons.forEach((button) => {
        button.setAttribute('aria-expanded', 'false');
      });
    };
    toggleButtons.forEach((button) => {
      /*
          The shared controller replaces Bootstrap's delegated
          offcanvas controller so the same button cannot toggle
          the sidebar twice.
      */
      if (button.getAttribute('data-bs-target') === '#organizationSidebar') {
        button.setAttribute('data-sidebar-toggle','');button.removeAttribute('data-bs-toggle');
        button.removeAttribute('data-bs-target');
      }
      WusoolUI.listen(button, 'click', (event) => {
        event.preventDefault();
        event.stopImmediatePropagation();
        if (sidebar.classList.contains('open') || sidebar.classList.contains('show')) {
          closeSidebar();
        } else {
          openSidebar();
        }
      });
    });
    WusoolUI.listen(closeButton, 'click', (event) => {
      event.stopImmediatePropagation();
      closeSidebar();
    });
    WusoolUI.listen(overlay, 'click', (event) => {
      event.stopImmediatePropagation();
      closeSidebar();
    });
    WusoolUI.listen(document, 'keydown', (event) => {
      if (event.key === 'Escape') {
        closeSidebar();
      }
    });
    WusoolUI.listen(window, 'resize', () => {
      if (window.innerWidth >= 992) {
        closeSidebar();
      }
    });
    const logoutButton = document.getElementById('logoutButton');
    WusoolUI.listen(logoutButton, 'click', async () => {
      await WusoolServices.logout();
      window.location.href = './organization-login.html';
    });
  }
  function findOrCreateSidebarOverlay() {
    const existingOverlay = document.querySelector('#sidebarOverlay, .sidebar-overlay');
    if (existingOverlay) {
      createSidebarBackdropCompatibilityNode();
      return existingOverlay;
    }
    const overlay = document.createElement('div');
    overlay.id = 'sidebarOverlay';
    overlay.className = 'sidebar-overlay';
    overlay.setAttribute('aria-hidden', 'true');
    document.body.appendChild(overlay);
    createSidebarBackdropCompatibilityNode();
    return overlay;
  }
  function createSidebarBackdropCompatibilityNode() {
    if (document.getElementById('sidebarBackdrop')) {
      return;
    }
    const compatibilityNode = document.createElement('div');
    compatibilityNode.id = 'sidebarBackdrop';
    compatibilityNode.hidden = true;
    compatibilityNode.setAttribute('aria-hidden', 'true');
    document.body.appendChild(compatibilityNode);
  }
});
// The signed-in account's real email comes from the server, never a placeholder.
(async () => {
  try {
    const r = await fetch('/api/auth/me', { credentials: 'same-origin', cache: 'no-store', headers: { Accept: 'application/json' } });
    if (!r.ok) return;
    const { email } = await r.json();
    if (typeof email !== 'string' || !email) return;
    const apply = () => { const n = document.getElementById('sidebarOrganizationEmail'); if (!n) return false; n.textContent = email; n.setAttribute('data-no-translate', ''); return true; };
    if (apply()) return;
    const watcher = new MutationObserver(() => { if (apply()) watcher.disconnect(); });
    watcher.observe(document.body, { childList: true, subtree: true });
    setTimeout(() => watcher.disconnect(), 15000);
  } catch { /* leave the email blank rather than show a placeholder */ }
})();
