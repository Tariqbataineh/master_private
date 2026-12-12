'use strict';
// Wusool sign-in driveway. Presentation only: authentication stays in /migration/accounts/auth.js,
// which reports its real outcome through window.WusoolLoginScene (codeSent / rejected / accepted).
(() => {
  const BASE = '/migration/accounts/login-scene/';
  const ar = () => document.documentElement.lang === 'ar';
  const t = (en, a) => (ar() ? a : en);
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');

  // Until the scene is ready the hooks are harmless no-ops, so sign-in never waits on the animation.
  const pending = { verdict: null };
  window.WusoolLoginScene = {
    codeSent() { pending.verdict = 'code'; },
    rejected() { pending.verdict = 'rejected'; },
    accepted() { pending.verdict = 'accepted'; return Promise.resolve(); },
  };

  const load = (src) => new Promise((resolve, reject) => {
    const s = document.createElement('script');
    s.src = BASE + src;
    s.onload = resolve;
    s.onerror = () => reject(new Error('Could not load ' + src));
    document.body.append(s);
  });

  function build() {
    const form = document.getElementById('loginForm') || document.getElementById('organizationLoginForm');
    const hero = document.querySelector('.login-hero, .login-visual-section');
    if (!form || !hero || document.getElementById('driveway')) return;
    document.body.classList.add('wls-on');
    hero.classList.add('wls-host');
    const host = document.createElement('div');
    host.className = 'wls';
    host.setAttribute('aria-hidden', 'true');
    if (form.id === 'organizationLoginForm') document.body.classList.add('wls-org');
    host.innerHTML = `
      <div class="wls-frame">
        <div class="wls-scene" id="driveway" data-phase="idle" data-view="wide">
          <span class="access-glow"></span>
          <span class="gate"><span class="gate-post"><span class="reader"></span></span><span class="gate-arm"></span><span class="gate-hinge"></span></span>
          <span class="car"><span class="car-photo"></span></span>
        </div>
      </div>
      <div class="wls-top"><a class="wls-brand" href="./home.html" tabindex="-1">Wusool<span>.</span></a><span class="wls-badge" data-wls-badge></span></div>
      <p class="wls-tagline" data-wls-tagline></p>
      <div class="wls-tools"><span class="wls-status" data-wls-status></span><button type="button" class="wls-cam" data-wls-cam tabindex="-1"></button></div>`;
    hero.append(host);
    return { form, host };
  }

  async function start() {
    if (reduced.matches) return;
    const parts = build();
    if (!parts) return;
    const { form, host } = parts;
    const scene = host.querySelector('#driveway');
    const status = host.querySelector('[data-wls-status]');
    const cam = host.querySelector('[data-wls-cam]');
    const submit = form.querySelector('[type=submit]');
    const email = form.querySelector('input[type=email]');
    const password = form.querySelector('input[type=password]');

    try {
      await load('three.runtime.js');
      await load('suv.asset.js');
      await load('car-scene.js');
    } catch (error) {
      console.warn('Login scene unavailable; the form works normally.', error);
    }
    const drive = window.wusoolDriveway;
    if (!drive) return;

    const labels = {
      idle: ['Barrier closed', 'الحاجز مغلق'],
      ready: ['Vehicle ready', 'السيارة جاهزة'],
      approach: ['Vehicle approaching', 'السيارة تتقدّم'],
      waiting: ['Waiting for sign-in', 'بانتظار تسجيل الدخول'],
      checking: ['Driving to the barrier', 'السيارة تتوجّه للحاجز'],
      scanning: ['Checking your access', 'جارٍ التحقّق من الدخول'],
      code: ['Enter the code from your email', 'أدخل الرمز المرسل لبريدك'],
      opening: ['Access granted', 'تمّ السماح بالدخول'],
      entering: ['Lane clear', 'المسار مفتوح'],
      closing: ['Barrier lowering', 'الحاجز ينخفض'],
      complete: ['Welcome to Wusool', 'أهلًا بك في وصول'],
      error: ['Access denied — check your details', 'الدخول مرفوض — تحقّق من بياناتك'],
    };
    let state = 'idle', intro = null, manualView = false, verdict = null, signingIn = false;

    function paint() {
      const i = ar() ? 1 : 0;
      status.textContent = (intro ? t('Preview · ', 'معاينة · ') : '') + labels[state][i];
      cam.textContent = intro ? t('Skip intro', 'تخطَّ العرض') : scene.dataset.view !== 'wide' ? t('Full view', 'المشهد كامل') : t('Zoom to gate', 'قرّب البوابة');
      host.querySelector('[data-wls-badge]').textContent = t('Every journey belongs', 'لكل رحلة مكان');
      host.querySelector('[data-wls-tagline]').textContent = t('Find places that meet your accessibility needs.', 'اكتشف أماكن تناسب احتياجاتك في الوصول.');
      scene.dataset.phase = state;
      host.dataset.phase = state;
      if (scene.dataset.view !== 'wide') host.dataset.viewClose = ''; else delete host.dataset.viewClose;
    }
    function setState(next) {
      state = next;
      const shots = { checking: 'tracking', scanning: 'gate', code: 'gate', opening: 'gate', entering: 'passage', closing: 'wide' };
      if (!manualView && shots[next]) scene.dataset.view = shots[next];
      form.dataset.wls = next === 'error' ? 'error' : ['opening', 'entering', 'closing', 'complete'].includes(next) ? 'success' : '';
      paint();
    }
    new MutationObserver(paint).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });

    cam.addEventListener('click', () => {
      if (intro) { stopIntro(); return; }
      manualView = true;
      scene.dataset.view = scene.dataset.view === 'wide' ? 'gate' : 'wide';
      paint();
    });

    function approach() {
      if (signingIn) return;
      if (state === 'error' || state === 'code') { setState('waiting'); return; }
      if (state === 'complete') { drive.reset(); setState('ready'); }
      if (state === 'ready' || state === 'idle') {
        setState('approach');
        drive.driveTo('approach').then((arrived) => { if (arrived && state === 'approach') setState('waiting'); });
      }
    }
    for (const input of [email, password]) {
      input?.addEventListener('focus', () => { stopIntro(); if (state === 'idle') setState('ready'); });
      input?.addEventListener('input', () => { if (email.value || password.value) approach(); });
    }

    // The real outcome from auth.js.
    let decide = null;
    const waitVerdict = () => new Promise((resolve) => { decide = resolve; if (verdict) resolve(verdict); });
    window.WusoolLoginScene = {
      codeSent() { verdict = 'code'; decide?.('code'); },
      rejected() { verdict = 'rejected'; decide?.('rejected'); },
      accepted() {
        verdict = 'accepted'; decide?.('accepted');
        // Navigation waits for the car to pass the barrier, never longer than 6 seconds.
        return Promise.race([entered, new Promise((r) => setTimeout(r, reduced.matches ? 0 : 6000))]);
      },
    };
    let enteredDone; let entered = new Promise((r) => { enteredDone = r; });

    async function signIn() {
      stopIntro();
      signingIn = true;
      verdict = null;
      entered = new Promise((r) => { enteredDone = r; });
      if (state === 'complete') drive.reset();
      setState('checking');
      await drive.driveTo('barrier');
      setState('scanning');
      await drive.scan();
      const result = await waitVerdict();
      signingIn = false;
      if (result === 'code') { setState('code'); return; }
      if (result === 'rejected') { setState('error'); return; }
      setState('opening');
      await drive.setGate(true);
      setState('entering');
      await drive.driveTo('inside');
      enteredDone();
      setState('complete');
    }
    // Capture phase: runs before auth.js's own submit handler, and only for a form that will be sent.
    form.addEventListener('submit', () => { if (form.checkValidity() && !signingIn) void signIn(); }, true);

    function stopIntro() {
      if (!intro) return;
      intro = null;
      manualView = false;
      scene.dataset.view = 'wide';
      delete scene.dataset.fade;
      setState(drive.takeControl());
    }
    async function playIntro() {
      const run = {};
      intro = run;
      paint();
      await drive.ready;
      const hold = (ms) => new Promise((r) => setTimeout(r, reduced.matches ? 0 : ms));
      await hold(600); if (run !== intro) return;
      setState('checking'); await drive.driveTo('barrier'); if (run !== intro) return;
      setState('scanning'); await drive.scan(); if (run !== intro) return;
      setState('opening'); await drive.setGate(true); if (run !== intro) return;
      setState('entering'); await drive.driveTo('inside'); if (run !== intro) return;
      setState('closing'); await drive.setGate(false); if (run !== intro) return;
      await hold(700); if (run !== intro) return;
      scene.dataset.fade = '';
      await hold(400); if (run !== intro) return;
      drive.reset();
      intro = null;
      delete scene.dataset.fade;
      scene.dataset.view = 'wide';
      setState('idle');
    }
    for (const type of ['pointerdown', 'focusin', 'input']) form.addEventListener(type, stopIntro, true);
    reduced.addEventListener('change', () => { if (reduced.matches) stopIntro(); });

    // A verdict that arrived while the scene was still loading.
    if (pending.verdict) verdict = pending.verdict;
    paint();
    if (!reduced.matches && !form.contains(document.activeElement)) void playIntro();
  }

  const run = () => {
    const startScene = () => {
      start().catch((error) => console.warn('Login scene unavailable.', error));
    };
    if ('requestIdleCallback' in window) {
      window.requestIdleCallback(startScene, { timeout: 1500 });
    } else {
      requestAnimationFrame(() => setTimeout(startScene, 0));
    }
  };
  if (window.WusoolUI?.enqueue) window.WusoolUI.enqueue(async () => run());
  else if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', run, { once: true });
  else run();
})();
