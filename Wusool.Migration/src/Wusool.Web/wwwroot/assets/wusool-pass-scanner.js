/* Wusool visitor-pass scanner (Organization + Admin bookings).
   Opens the camera, reads the visitor's QR with jsQR (assets/vendor/jsQR.js) and verifies it automatically.
   Manual paste stays available. Usage: WusoolPassScanner.open({ t, verify: async (payload) => {}, done: async () => {} }) */
window.WusoolPassScanner = (() => {
  'use strict';
  const CSS = `
  .wps{width:min(520px,94vw);padding:0!important;border:1px solid var(--c-2dd4bf-a300)!important;border-radius:22px!important;overflow:hidden;
    color:var(--c-e6f4f2);background:linear-gradient(180deg,var(--c-09263b),var(--c-071c2e))!important;box-shadow:0 30px 80px var(--c-000000-a550)!important}
  .wps::backdrop{background:var(--c-020c14-a700);backdrop-filter:blur(4px)}
  .wps-head{display:flex;align-items:flex-start;gap:12px;padding:18px 20px 12px}
  .wps-icon{flex:0 0 42px;height:42px;display:grid;place-items:center;border-radius:13px;color:var(--c-04201d);background:linear-gradient(135deg,var(--c-5eead4),var(--c-14b8a6));font-size:1.2rem}
  .wps-title{margin:0;font-size:1.08rem;font-weight:800;color:#fff}
  .wps-sub{margin:2px 0 0;font-size:.84rem;color:var(--c-9cc0bc)}
  .wps-x{margin-inline-start:auto;width:36px;height:36px;border-radius:10px;border:1px solid var(--c-94e6dc-a180);background:var(--c-ffffff-a40);color:#cfe;font-size:1rem}
  .wps-x:hover{background:var(--c-ffffff-a100);color:#fff}
  .wps-stage{position:relative;margin:0 20px;aspect-ratio:4/3;border-radius:18px;overflow:hidden;background:var(--c-020c14);border:1px solid var(--c-94e6dc-a140)}
  .wps-stage video{width:100%;height:100%;object-fit:cover;display:block}
  .wps-frame{position:absolute;inset:14% 22%;border-radius:18px;box-shadow:0 0 0 2000px var(--c-020c14-a450)}
  .wps-frame i{position:absolute;width:34px;height:34px;border:4px solid var(--c-2dd4bf);filter:drop-shadow(0 0 6px var(--c-2dd4bf-a800))}
  .wps-frame i:nth-child(1){top:-2px;left:-2px;border-right:0;border-bottom:0;border-top-left-radius:16px}
  .wps-frame i:nth-child(2){top:-2px;right:-2px;border-left:0;border-bottom:0;border-top-right-radius:16px}
  .wps-frame i:nth-child(3){bottom:-2px;left:-2px;border-right:0;border-top:0;border-bottom-left-radius:16px}
  .wps-frame i:nth-child(4){bottom:-2px;right:-2px;border-left:0;border-top:0;border-bottom-right-radius:16px}
  .wps-line{position:absolute;left:6%;right:6%;height:3px;border-radius:3px;background:linear-gradient(90deg,transparent,var(--c-5eead4),transparent);box-shadow:0 0 14px var(--c-2dd4bf);animation:wps-scan 2.2s ease-in-out infinite}
  @keyframes wps-scan{0%{top:6%}50%{top:92%}100%{top:6%}}
  .wps[data-state=ok] .wps-frame i{border-color:var(--c-4ade80)}.wps[data-state=ok] .wps-line,.wps[data-state=busy] .wps-line,.wps[data-state=off] .wps-line{display:none}
  .wps-empty{position:absolute;inset:0;display:grid;place-items:center;text-align:center;padding:24px;color:var(--c-9cc0bc);font-size:.9rem}
  .wps-empty b{display:block;font-size:2rem;color:var(--c-2dd4bf);margin-bottom:6px}
  .wps-status{display:flex;align-items:center;justify-content:center;gap:8px;margin:12px 20px 0;padding:9px 12px;border-radius:12px;font-size:.88rem;font-weight:700;
    background:var(--c-2dd4bf-a100);border:1px solid var(--c-2dd4bf-a250);color:var(--c-cffaf1)}
  .wps-status::before{content:"";width:8px;height:8px;border-radius:50%;background:var(--c-2dd4bf);box-shadow:0 0 10px var(--c-2dd4bf)}
  .wps[data-state=error] .wps-status{background:var(--c-f87171-a100);border-color:var(--c-f87171-a350);color:var(--c-fecaca)}
  .wps[data-state=error] .wps-status::before{background:var(--c-f87171);box-shadow:0 0 10px var(--c-f87171)}
  .wps[data-state=ok] .wps-status{background:var(--c-4ade80-a120);border-color:var(--c-4ade80-a400);color:var(--c-dcfce7)}
  .wps[data-state=ok] .wps-status::before{background:var(--c-4ade80);box-shadow:0 0 10px var(--c-4ade80)}
  .wps-tools{display:flex;gap:8px;justify-content:center;margin:12px 20px 0}
  .wps-btn{display:inline-flex;align-items:center;gap:8px;height:38px;padding:0 14px;border-radius:11px;font-weight:700;font-size:.84rem;
    color:var(--c-e6f4f2);background:var(--c-ffffff-a60);border:1px solid var(--c-94e6dc-a200)}
  .wps-btn:hover{background:var(--c-2dd4bf-a140);border-color:var(--c-2dd4bf-a450);color:#fff}
  .wps-btn.primary{color:var(--c-04201d);background:linear-gradient(135deg,var(--c-5eead4),var(--c-14b8a6));border:0}
  .wps-manual{margin:14px 20px 0;border-top:1px solid var(--c-94e6dc-a120);padding-top:10px}
  .wps-manual summary{cursor:pointer;font-weight:700;font-size:.86rem;color:var(--c-9cc0bc);list-style:none}
  .wps-manual summary::before{content:"\\F282";font-family:bootstrap-icons;margin-inline-end:6px;display:inline-block;transition:transform .15s}
  .wps-manual[open] summary::before{transform:rotate(180deg)}
  .wps-manual textarea{width:100%;min-height:80px;margin-top:8px;padding:10px 12px;border-radius:12px;font-family:ui-monospace,Consolas,monospace;font-size:.82rem;
    color:var(--c-e6f4f2);background:var(--c-ffffff-a40);border:1px solid var(--c-94e6dc-a200);direction:ltr}
  .wps-manual .wps-btn{margin-top:8px}
  .wps-foot{height:18px}
  @media (prefers-reduced-motion:reduce){.wps-line{animation:none;top:50%}}`;

  function style() {
    if (document.getElementById('wps-style')) return;
    const s = document.createElement('style'); s.id = 'wps-style'; s.textContent = CSS; document.head.append(s);
  }
  function loadDecoder() {
    if (window.jsQR) return Promise.resolve();
    return new Promise((resolve, reject) => {
      const s = document.createElement('script'); s.src = '/assets/vendor/jsQR.js';
      s.onload = () => (window.jsQR ? resolve() : reject(new Error('decoder')));
      s.onerror = () => reject(new Error('decoder')); document.head.append(s);
    });
  }

  function open({ t, verify, done }) {
    style();
    const d = document.createElement('dialog');
    d.className = 'wps'; d.dataset.state = 'busy';
    d.setAttribute('aria-labelledby', 'wpsTitle');
    d.innerHTML = `
      <div class="wps-head"><span class="wps-icon"><i class="bi bi-qr-code-scan"></i></span>
        <div><h2 class="wps-title" id="wpsTitle">${t('تحقق من تصريح الزائر', 'Verify visitor pass')}</h2>
        <p class="wps-sub">${t('وجّه الكاميرا نحو رمز QR الموجود عند الزائر', "Point the camera at the visitor's QR code")}</p></div>
        <button type="button" class="wps-x" data-close aria-label="${t('إغلاق', 'Close')}"><i class="bi bi-x-lg"></i></button></div>
      <div class="wps-stage"><video playsinline muted></video>
        <div class="wps-frame" aria-hidden="true"><i></i><i></i><i></i><i></i><span class="wps-line"></span></div>
        <div class="wps-empty" hidden><div><b><i class="bi bi-camera-video-off"></i></b><span data-empty></span></div></div></div>
      <div class="wps-status" role="status" aria-live="polite" data-status></div>
      <div class="wps-tools"><button type="button" class="wps-btn" data-switch hidden><i class="bi bi-arrow-repeat"></i>${t('تبديل الكاميرا', 'Switch camera')}</button>
        <button type="button" class="wps-btn" data-retry hidden><i class="bi bi-camera"></i>${t('تشغيل الكاميرا', 'Start camera')}</button></div>
      <details class="wps-manual"><summary>${t('إدخال الرمز يدويًا', 'Enter code manually')}</summary>
        <form><textarea name="payload" required aria-label="${t('رمز تصريح الزائر', 'Visitor pass payload')}" placeholder="${t('الصق رمز التصريح هنا', 'Paste the pass code here')}"></textarea>
        <button type="submit" class="wps-btn primary"><i class="bi bi-shield-check"></i>${t('تحقق', 'Verify')}</button></form></details>
      <div class="wps-foot"></div>`;
    document.body.append(d);
    const video = d.querySelector('video'), statusEl = d.querySelector('[data-status]'), empty = d.querySelector('.wps-empty');
    const set = (state, text) => { d.dataset.state = state; statusEl.textContent = text; };
    let stream = null, timer = 0, busy = false, cameras = [], camIndex = 0, closed = false;
    const stop = () => { clearInterval(timer); timer = 0; stream?.getTracks().forEach((x) => x.stop()); stream = null; };
    const close = () => { if (closed) return; closed = true; stop(); d.close(); d.remove(); };
    d.addEventListener('close', () => { closed = true; stop(); d.remove(); });
    d.addEventListener('focusin', (e) => e.stopPropagation());
    d.querySelector('[data-close]').onclick = close;
    d.addEventListener('click', (e) => { if (e.target === d) close(); });

    async function submit(payload) {
      if (busy || !payload) return;
      busy = true; clearInterval(timer); timer = 0;
      set('busy', t('جارٍ التحقق من التصريح…', 'Verifying pass…'));
      try {
        await verify(payload);
        set('ok', t('تم التحقق — الزائر مسجّل الوصول', 'Verified — visitor checked in'));
        stop();
        setTimeout(async () => { close(); try { await done?.(); } catch {} }, 1100);
      } catch (error) {
        set('error', error?.message || t('تعذّر التحقق من التصريح', 'The pass could not be verified'));
        busy = false;
        setTimeout(() => { if (!closed && stream) { set('scan', t('جاهز — وجّه الكاميرا نحو الرمز', 'Ready — point the camera at the code')); scan(); } }, 2200);
      }
    }
    // Reads every frame two ways in turn: the whole picture (scaled) and a full-resolution centre crop, which is what a
    // laptop camera needs to read a QR shown on a phone held in front of it. Uses the browser's own detector when present.
    let detector = null;
    try { if ('BarcodeDetector' in window) detector = new window.BarcodeDetector({ formats: ['qr_code'] }); } catch { detector = null; }
    function scan() {
      const canvas = document.createElement('canvas'), ctx = canvas.getContext('2d', { willReadFrequently: true });
      let pass = 0, working = false;
      clearInterval(timer);
      timer = setInterval(async () => {
        if (busy || working || !video.videoWidth) return;
        working = true;
        try {
          if (detector) {
            const found = await detector.detect(video).catch(() => []);
            if (found?.[0]?.rawValue) { navigator.vibrate?.(60); submit(found[0].rawValue.trim()); return; }
          }
          const vw = video.videoWidth, vh = video.videoHeight;
          let sx = 0, sy = 0, sw = vw, sh = vh;
          if (pass++ % 2 === 1) { const side = Math.round(Math.min(vw, vh) * 0.7); sx = Math.round((vw - side) / 2); sy = Math.round((vh - side) / 2); sw = sh = side; }
          const scale = Math.min(1, 1100 / Math.max(sw, sh));
          canvas.width = Math.round(sw * scale); canvas.height = Math.round(sh * scale);
          ctx.imageSmoothingEnabled = false;
          ctx.drawImage(video, sx, sy, sw, sh, 0, 0, canvas.width, canvas.height);
          const img = ctx.getImageData(0, 0, canvas.width, canvas.height);
          const hit = window.jsQR(img.data, img.width, img.height, { inversionAttempts: 'attemptBoth' });
          if (hit?.data) { navigator.vibrate?.(60); submit(hit.data.trim()); }
        } finally { working = false; }
      }, 180);
    }
    async function start() {
      stop(); empty.hidden = true; d.querySelector('[data-retry]').hidden = true;
      set('busy', t('جارٍ تشغيل الكاميرا…', 'Starting camera…'));
      try {
        if (!navigator.mediaDevices?.getUserMedia) throw Object.assign(new Error('insecure'), { name: 'InsecureContext' });
        await loadDecoder();
        const id = cameras[camIndex]?.deviceId;
        stream = await navigator.mediaDevices.getUserMedia({ audio: false, video: { ...(id ? { deviceId: { exact: id } } : { facingMode: { ideal: 'environment' } }), width: { ideal: 1920 }, height: { ideal: 1080 } } });
        if (closed) { stop(); return; }
        video.srcObject = stream; await video.play();
        try { await stream.getVideoTracks()[0]?.applyConstraints({ advanced: [{ focusMode: 'continuous' }] }); } catch {}
        if (!cameras.length) {
          cameras = (await navigator.mediaDevices.enumerateDevices()).filter((x) => x.kind === 'videoinput');
          camIndex = Math.max(0, cameras.findIndex((x) => x.deviceId === stream.getVideoTracks()[0]?.getSettings().deviceId));
        }
        d.querySelector('[data-switch]').hidden = cameras.length < 2;
        set('scan', t('جاهز — وجّه الكاميرا نحو الرمز', 'Ready — point the camera at the code'));
        scan();
      } catch (error) {
        stop();
        const msg = error?.name === 'NotAllowedError' ? t('تم رفض إذن الكاميرا. اسمح بالكاميرا من شريط العنوان أو أدخل الرمز يدويًا.', 'Camera permission was denied. Allow the camera from the address bar, or enter the code manually.')
          : error?.name === 'NotFoundError' ? t('لا توجد كاميرا متصلة بهذا الجهاز. أدخل الرمز يدويًا.', 'No camera was found on this device. Enter the code manually.')
          : error?.name === 'InsecureContext' ? t('الكاميرا تحتاج HTTPS أو localhost. أدخل الرمز يدويًا.', 'The camera needs HTTPS or localhost. Enter the code manually.')
          : error?.message === 'decoder' ? t('تعذّر تحميل قارئ الرموز. أدخل الرمز يدويًا.', 'The QR reader could not load. Enter the code manually.')
          : t('تعذّر تشغيل الكاميرا. أدخل الرمز يدويًا.', 'The camera could not start. Enter the code manually.');
        empty.hidden = false; d.querySelector('[data-empty]').textContent = msg;
        set('off', t('الكاميرا غير متاحة', 'Camera unavailable'));
        d.querySelector('[data-retry]').hidden = false;
        d.querySelector('.wps-manual').open = true;
      }
    }
    d.querySelector('[data-retry]').onclick = start;
    d.querySelector('[data-switch]').onclick = () => { camIndex = (camIndex + 1) % cameras.length; start(); };
    d.querySelector('form').onsubmit = (e) => { e.preventDefault(); submit(e.currentTarget.elements.payload.value.trim()); };
    d.showModal();
    start();
    return { close };
  }
  return { open };
})();
