'use strict';
(() => {
  if (window.WusoolTheme) return;
  const system = matchMedia('(prefers-color-scheme: dark)');
  // One theme for the whole site: every portal (visitor, user, organization, admin) and every open
  // tab reads and writes the same browser setting, so a single click switches all pages at once.
  // Stored in the site-wide UI cookie that every portal's storage shim already shares (pages replace
  // window.localStorage with memory/cookie shims, so the cookie is the one store all pages see).
  const COOKIE = '__Host-Wusool.UI.ColorMode';
  const valid = (v) => ['light', 'dark', 'system'].includes(v);
  const readCookie = () => {
    const hit = document.cookie.split(';').map((x) => x.trim()).find((x) => x.startsWith(COOKIE + '='));
    const v = hit ? decodeURIComponent(hit.slice(COOKIE.length + 1)) : null;
    return valid(v) ? v : null;
  };
  const writeCookie = (v) => {
    try { document.cookie = COOKIE + '=' + v + '; Path=/; Max-Age=31536000; Secure; SameSite=Strict'; } catch { /* cookies unavailable */ }
  };
  const readLocal = () => {
    const v = readCookie();
    if (v) return v;
    // Carry over the older per-portal choice once.
    try {
      for (const k of ['wusool-portal-theme-organization', 'wusool-portal-theme-admin']) {
        const old = window.localStorage?.getItem?.(k);
        if (old === 'light' || old === 'dark') { writeCookie(old); return old; }
      }
    } catch { /* storage unavailable */ }
    return null;
  };
  const channel = typeof BroadcastChannel === 'function' ? new BroadcastChannel('wusool-theme') : null;
  let local = readLocal();
  let preference = local || 'system',
    transition = null;
  // Display preference comes from the authenticated server API where available.
  const resolve = () =>
    preference === 'system' ? (system.matches ? 'dark' : 'light') : preference;
  const apply = () => {
    document.documentElement.dataset.wusoolColorMode = resolve();
    document.documentElement.dataset.wusoolThemePreference = preference;
  };
  apply();
  // Respect server-rendered language; account preferences can update it via the API.
  const lang = document.documentElement.lang === 'ar' ? 'ar' : 'en';
  document.documentElement.lang = lang;
  document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
  system.addEventListener('change', () => {
    if (preference === 'system') apply();
  });
  // Another tab changed the theme: follow it immediately; re-check when a tab becomes visible.
  const follow = (value) => {
    if (!valid(value) || value === preference) return;
    local = value; preference = value; apply();
  };
  if (channel) channel.onmessage = (event) => follow(event.data);
  document.addEventListener('visibilitychange', () => { if (!document.hidden) follow(readCookie()); });
  window.WusoolTheme = {
    get preference() {
      return preference;
    },
    get mode() {
      return resolve();
    },
    async set(value, origin, persist=true) {
      if (!valid(value)) return Promise.resolve();
      // An account value loaded from the server never overrides the theme chosen in this browser.
      if (!persist && local) return Promise.resolve();
      if(persist&&window.WusoolUserPreferences)await window.WusoolUserPreferences.saveDisplay({theme:value});
      if (persist) { local = value; writeCookie(value); try { channel?.postMessage(value); } catch { /* closed */ } }
      preference = value;
      if (transition) transition.skipTransition();
      const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
      if (
        !document.startViewTransition ||
        reduced ||
        origin?.closest?.('.wusool-preferences') ||
        document.body?.classList.contains('high-contrast')
      ) {
        apply();
        return Promise.resolve();
      }
      const rect = origin?.getBoundingClientRect(),
        x = rect ? rect.left + rect.width / 2 : innerWidth / 2,
        y = rect ? rect.top + rect.height / 2 : innerHeight / 2;
      const radius = Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y));
      const root = document.documentElement;
      root.style.setProperty('--wxi-circle-x', x + 'px');
      root.style.setProperty('--wxi-circle-y', y + 'px');
      root.style.setProperty('--wxi-circle-radius', radius + 'px');
      const t = document.startViewTransition(apply);
      transition = t;
      return t.finished
        .catch(() => {})
        .finally(() => {
          if (transition === t) transition = null;
        });
    },
  };
})();
