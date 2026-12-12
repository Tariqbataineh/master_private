'use strict';

(() => {
  const assetRoot = new URL('.', document.currentScript.src);
  const horizontal = [
    '.navbar-brand', '.navbar-logo', '.organization-nav-brand', '.footer-brand',
    '.wusool-logo', '.showcase-brand', '.mobile-logo', '.wsp-global-brand',
    'header a.brand', '.wx-pass-brand', '[data-wusool-logo]'
  ].join(',');
  const marks = [
    '.sidebar-brand-icon', '.sidebar-brand .brand-icon', '.brand-link .brand-icon',
    '.hero-brand .hero-logo', '.showcase-logo', '.organization-nav-mark', '.admin-login-page .brand-icon',
    'a:has(> .logo-text) > .logo-icon', '.wx-pass-brand-mark'
  ].join(',');
  const candidates = horizontal + ',' + marks;
  const animatedScene = '.wls,.wlt,.auth-scene,.wls-host,[data-wusool-home-animation]';

  // Dark mode uses a light-ink logo so the header can stay fully dark (no light plate).
  const isDark = () => document.documentElement.getAttribute('data-wusool-color-mode') === 'dark' || document.documentElement.getAttribute('data-bs-theme') === 'dark';
  const logoUrl = variant => new URL('wusool-' + variant + (isDark() ? '-dark' : '') + '.png', assetRoot).href;
  function syncMode() {
    for (const image of document.querySelectorAll('img.wu-brand-image')) {
      const variant = image.dataset.wuVariant || image.parentElement?.getAttribute('data-wusool-branded');
      if (!['full', 'horizontal', 'icon'].includes(variant) || image.closest(animatedScene)) continue;
      const next = logoUrl(variant);
      if (image.src !== next) image.src = next;
    }
  }

  function update(scope) {
    const matches = scope instanceof Element && scope.matches(candidates) ? [scope] : [];
    matches.push(...scope.querySelectorAll(candidates));
    for (const node of matches) {
      if (node.closest(animatedScene) || node.closest('[data-wusool-branded]') || node.querySelector(':scope > [data-wusool-branded]')) continue;
      const explicit = node.getAttribute('data-wusool-logo');
      const compact = node.matches(marks) && !explicit;
      const name = (node.getAttribute('aria-label') || '') + ' ' + node.textContent;
      if (!explicit && !compact && !/wusool|وصول/i.test(name)) continue;
      const variant = ['full','horizontal','icon'].includes(explicit) ? explicit : compact ? 'icon' : 'horizontal';
      const image = document.createElement('img');
      image.className = 'wu-brand-image';
      image.dataset.wuVariant = variant;
      image.src = logoUrl(variant);
      image.alt = compact || node.hasAttribute('aria-label') ? '' : 'وصول | Wusool';
      image.decoding = 'async';

      const subtitle = node.matches('.wsp-global-brand, header a.brand, .wx-pass-brand, .showcase-brand')
        ? node.querySelector('small') || (node.matches('header a.brand') ? node.querySelector('span') : null) : null;
      node.setAttribute('data-wusool-branded', variant);
      node.replaceChildren(image);
      if (subtitle) node.append(subtitle);
    }
  }

  update(document);
  syncMode();
  new MutationObserver(records => {
    for (const record of records) {
      for (const added of record.addedNodes) {
        if (!(added instanceof Element)) continue;
        update(added);
      }
    }
    syncMode();
  }).observe(document.body, { subtree: true, childList: true });
  new MutationObserver(syncMode).observe(document.documentElement, { attributes: true, attributeFilter: ['data-wusool-color-mode', 'data-bs-theme'] });
})();
