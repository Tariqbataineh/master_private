'use strict';
(() => {
  window.WusoolPagePath = new URL(document.baseURI).pathname;
  const settings = document.currentScript.dataset;
  const routes = JSON.parse(settings.pageLinks || '{}');
  const basePath = settings.pathBase || '';
  window.addEventListener('click', event => {
    if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const link = event.target.closest?.('a[href]');
    if (!link || link.target || link.hasAttribute('download')) return;
    const href = link.getAttribute('href');
    if (!href || href === '#') return;
    if (!href.startsWith('#')) {
      const url = new URL(link.href, document.baseURI);
      if (url.origin !== location.origin || !url.pathname.startsWith(basePath + '/')) return;
      const target = routes[url.pathname.slice(basePath.length).toLowerCase()];
      if (!target) return;
      event.preventDefault();
      location.assign(basePath + target + url.search + url.hash);
      return;
    }
    event.preventDefault();
    if (location.hash === href) {
      document.getElementById(href.slice(1))?.scrollIntoView();
    } else {
      location.hash = href;
    }
  });
})();
