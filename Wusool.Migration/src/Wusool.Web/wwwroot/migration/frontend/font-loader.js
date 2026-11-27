'use strict';
// Web fonts must never block the first paint: pages render at once with the system fallback
// fonts, then switch when the (preloaded) font stylesheet arrives. A slow or offline Google
// Fonts connection therefore no longer delays the page.
(() => {
  const activate = () => {
    document.querySelectorAll('link[rel="preload"][data-wusool-fonts]').forEach((link) => {
      link.rel = 'stylesheet';
    });
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', activate, { once: true });
  else activate();
})();
