'use strict';

(() => {
  const arabic = () => document.documentElement.lang === 'ar';
  let loading = false;

  async function refresh() {
    if (!document.querySelector('main') || loading || document.hidden) return;
    loading = true;
    try {
      const response = await fetch('/api/announcements', {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
        cache: 'no-store',
      });
      if (!response.ok) throw new Error('Announcements unavailable');
      const data = await response.json();
      if (!Array.isArray(data.items) || data.items.some(item =>
        typeof item.title !== 'string' || typeof item.message !== 'string')) {
        throw new Error('Invalid announcements response');
      }
      const main = document.querySelector('main');
      if (!main) return;
      const previous = document.getElementById('wusoolSqlAnnouncements');
      if (!data.items.length) {
        previous?.remove();
        return;
      }
      const signature = JSON.stringify([arabic(), data.items]);
      if (signature === previous?.dataset.signature) return;
      const region = document.createElement('aside');
      region.id = 'wusoolSqlAnnouncements';
      region.dataset.signature = signature;
      region.className = 'container-fluid my-3';
      region.setAttribute('aria-label', arabic() ? 'إعلانات المنصة' : 'Platform announcements');
      for (const item of data.items) {
        const card = document.createElement('article');
        const title = document.createElement('h2');
        const message = document.createElement('p');
        card.className = 'alert alert-info';
        title.className = 'h6';
        message.className = 'mb-0';
        title.dir = message.dir = 'auto';
        title.textContent = item.title;
        message.textContent = item.message;
        card.append(title, message);
        region.append(card);
      }
      if (previous) previous.replaceWith(region);
      else main.prepend(region);
    } catch {
      // Retain the last successful view during a temporary connection failure.
    } finally {
      loading = false;
    }
  }

  refresh();
  // The visitor portal renders its main element after loading account data and
  // replaces it during client-side navigation.
  const portal = document.getElementById('app');
  if (portal) new MutationObserver(refresh).observe(portal, { childList: true });
  window.setInterval(refresh, 45000);
  document.addEventListener('visibilitychange', refresh);
  document.addEventListener('wxi:language', refresh);
})();
