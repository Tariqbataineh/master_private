'use strict';
// Shares identical same-origin GET calls to API/action routes made while a page is open, so several
// scripts asking for the same data (for example /api/auth/me) cause one server request, not many.
//  - A finished answer is reused for 1.5 s. Data that rarely changes while a page is open (the
//    signed-in account, announcements, display/accessibility preferences, the organization's own
//    record and branches, the dashboard summary, the public catalog) is reused for 15 s.
//  - "no-store" (live) calls only join a request still in flight.
//  - Any change request (POST/PUT/PATCH/DELETE) and any 401/403 answer clears everything, so data
//    is never stale after a write. Failed or non-OK answers are never reused.
//  - Nothing is written to browser storage: the project keeps data server-side only.
//    Speed between pages comes from the server-side caches instead.
(() => {
  if (window.__wusoolRequestSharing || typeof window.fetch !== 'function') return;
  window.__wusoolRequestSharing = true;
  const native = window.fetch.bind(window);
  const shared = new Map();
  const routes = /^\/(api|org\/actions|admin\/actions|user\/actions|visitor\/actions)\//;
  const STEADY = /^\/(api\/auth\/me|api\/auth\/security-context|api\/announcements|api\/users\/me\/display-preferences|user\/actions\/accessibility-preferences|user\/actions\/portal\/catalog|org\/actions\/organizations\/me|org\/actions\/organizations\/me\/branches|org\/actions\/organizations\/me\/access|org\/actions\/dashboard)$/;
  const methodOf = (input, init) => String(init?.method || (input instanceof Request ? input.method : 'GET')).toUpperCase();
  function keyOf(input, init) {
    if (methodOf(input, init) !== 'GET' || init?.body) return null;
    let url;
    try { url = new URL(input instanceof Request ? input.url : String(input), location.href); } catch { return null; }
    if (url.origin !== location.origin || !routes.test(url.pathname)) return null;
    const headers = new Headers(init?.headers || (input instanceof Request ? input.headers : undefined));
    const live = (init?.cache || (input instanceof Request ? input.cache : '')) === 'no-store';
    return { key: url.pathname + url.search + '|' + (headers.get('accept') || ''), live, ttl: STEADY.test(url.pathname) ? 15000 : 1500 };
  }
  window.fetch = function (input, init) {
    const k = keyOf(input, init);
    if (!k) {
      if (methodOf(input, init) !== 'GET') {
        shared.clear();
        // Clear again once the change is done, so reads made meanwhile are not reused.
        return native(input, init).finally(() => shared.clear());
      }
      return native(input, init);
    }
    const hit = shared.get(k.key);
    if (hit && (hit.pending || (!k.live && Date.now() - hit.at < k.ttl))) return hit.promise.then((r) => r.clone());
    const entry = { pending: true, at: Date.now(), promise: null };
    entry.promise = native(input, init).then(
      (response) => {
        entry.pending = false; entry.at = Date.now();
        if (response.status === 401 || response.status === 403) shared.clear();
        else if (!response.ok) shared.delete(k.key);
        return response;
      },
      (error) => { shared.delete(k.key); throw error; },
    );
    shared.set(k.key, entry);
    return entry.promise.then((r) => r.clone());
  };
})();
