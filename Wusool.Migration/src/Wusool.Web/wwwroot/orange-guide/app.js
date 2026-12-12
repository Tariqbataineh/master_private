'use strict';
/* Inside Orange Coding Academy Irbid: place -> destination -> written and spoken directions.
   Routes come from guide.json (looked up, never generated). The photo is only used to find the place and is not stored. */
(() => {
  const TEXT = {
    en: {
      title: 'Find your way inside', eyebrow: 'Orange Coding Academy · Irbid', skip: 'Skip to content', back: 'Back to the journey',
      lead: 'Take a photo of where you are, choose where you want to go, and get directions you can read or listen to.',
      q1: 'Where are you now?', s1: 'Take a photo of where you are standing and I will find your place, or choose it yourself.',
      snap: 'Take a photo of your place', busy: 'Finding your place…', manual: 'Or choose your place from the list',
      likely: 'You seem to be at:', yes: 'Yes, continue', no: 'No, not here',
      unsure: 'I am not sure where you are. Pick the photo closest to your spot:', none: 'I could not recognise the place. Please choose it from the list below.',
      unavailable: 'Landmark recognition is not available right now. Please choose your place from the list below.',
      q2: 'Where do you want to go?', here: p => 'You are at: ' + p, q3: 'Directions', to: p => 'To: ' + p,
      speak: 'Read it aloud', stop: 'Stop', again: 'Choose a new place', novoice: 'Your device has no English voice, so please read the steps above.',
      more: 'I am not sure yet. Stay in the same spot, turn a little or step to the side, and take another photo.',
      another: 'Take another photo', count: n => 'Photo ' + n + ' of 3', pickNow: 'Or pick the closest photo now:',
      err: 'Something went wrong. Please try again.', noroute: 'I do not have written directions for this trip. Please ask at the reception.',
      backVisit: 'Back to my bookings',
      foot: 'Directions use the building owner’s description and walkthrough videos. Your photo is only used to find your place and is not stored. If something looks different, ask reception.'
    },
    ar: {
      title: 'اعرف طريقك داخل الأكاديمية', eyebrow: 'أكاديمية أورنج للبرمجة · إربد', skip: 'تخطَّ إلى المحتوى', back: 'العودة إلى الرحلة',
      lead: 'صوّر المكان اللي إنت فيه، واختار وين بدك تروح، وبتوصلك الاتجاهات مكتوبة وبالصوت.',
      q1: 'وين إنت هلأ؟', s1: 'صوّر المكان اللي واقف فيه وبعرفك وين إنت، أو اختاره بإيدك.',
      snap: 'صوّر مكانك', busy: 'عم أتعرّف على المكان…', manual: 'أو اختر مكانك من القائمة',
      likely: 'يبدو إنك عند:', yes: 'صح، كمّل', no: 'لا، مش هون',
      unsure: 'مش متأكد من المكان. اختار أقرب صورة لمكانك:', none: 'ما قدرت أتعرّف على المكان. اختره من القائمة تحت.',
      unavailable: 'التعرّف على المعالم مش متوفر هلأ. اختر مكانك من القائمة تحت.',
      q2: 'وين بدك تروح؟', here: p => 'إنت هلأ عند: ' + p, q3: 'الطريق', to: p => 'إلى: ' + p,
      speak: 'اسمع الطريق', stop: 'وقف', again: 'اختر مكان جديد', novoice: 'جهازك ما فيه صوت عربي، فالشرح مكتوب فوق.',
      more: 'لسا مش متأكد. ابقَ بنفس المكان، لفّ شوي أو تحرّك لجنب، وصوّر صورة ثانية.',
      another: 'صوّر صورة ثانية', count: n => 'الصورة ' + n + ' من 3', pickNow: 'أو اختر أقرب صورة هلأ:',
      err: 'صار خطأ، جرّب مرة ثانية.', noroute: 'ما عندي وصف مكتوب لهذا الطريق. اسأل عند الاستقبال.',
      backVisit: 'العودة لحجوزاتي',
      foot: 'الاتجاهات مبنية على وصف صاحب المبنى والفيديوهات. صورتك بتستعمل بس لتحديد مكانك وما بتنحفظ. وإذا في شي مختلف، اسأل فريق الاستقبال.'
    }
  };
  const $ = id => document.getElementById(id);
  // opened from a booking's Track Visit window: text / voice / both is the visitor's choice there, and the back link returns to My Bookings
  const query = new URLSearchParams(location.search);
  const guidance = ['text', 'voice', 'both'].includes(query.get('guidance')) ? query.get('guidance') : 'both';
  const visitId = /^[A-Za-z0-9_-]{1,64}$/.test(query.get('visit') || '') ? query.get('visit') : null;
  let data = null, origin = null, dest = null, steps = [], shots = [];
  let live = null;
  const lang = () => (document.documentElement.lang === 'ar' ? 'ar' : 'en');
  const t = k => TEXT[lang()][k];
  const say = (en, ar) => lang() === 'ar' ? ar : en;
  const place = id => data.places.find(p => p.id === id);
  const pname = id => (place(id) ? place(id).name[lang()] : id);
  const thumb = p => '/orange-guide/' + p.thumb;

  function el(tag, cls, text) { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; }

  function pick(p, onPick, withHint) {
    const b = el('button', 'og-pick'); b.type = 'button';
    if (p.thumb) {
      const img = el('img'); img.src = thumb(p); img.alt = ''; img.loading = 'lazy'; b.append(img);
    }
    b.append(el('b', '', p.name[lang()]));
    if (withHint) b.append(el('small', '', p.hint[lang()]));
    b.onclick = onPick; return b;
  }

  function paint() {
    if (!data) return;
    for (const [id, k] of [['title', 'title'], ['eyebrow', 'eyebrow'], ['lead', 'lead'], ['q1', 'q1'], ['s1', 's1'], ['snap', 'snap'], ['busy', 'busy'], ['manual', 'manual'],
      ['q2', 'q2'], ['q3', 'q3'], ['speak', 'speak'], ['stop', 'stop'], ['again', 'again'], ['foot', 'foot'], ['skip', 'skip']]) $(id).textContent = t(k);
    $('back').textContent = t(visitId ? 'backVisit' : 'back');
    if (visitId) $('back').href = '/user/html/my-visits.html';
    $('lead').textContent = say('Use the live camera or pick a landmark to get directions.', 'شغّل الكاميرا المباشرة أو اختر معلم لتعرف الطريق.');
    $('live').disabled = false;
    $('routeModeLabel').textContent = say('Route type', 'نوع المسار');
    $('routeWalking').textContent = say('Walking', 'مشاة');
    $('routeWheelchair').textContent = say('Wheelchair', 'كرسي متحرك');
    $('rampNote').textContent = say('Ramp dimensions and slope have not been measured.', 'أبعاد المنحدر وميله غير مقاسة.');
    liveButton();
    $('all').replaceChildren(...data.places.map(p => pick(p, () => setOrigin(p.id), true)));
    paintDestinations();
    if (origin) $('here').textContent = t('here')(pname(origin));
    if (dest && origin) { $('to').textContent = t('to')(pname(dest)); showRoute(false); }
    document.title = t('title') + ' | Wusool';
  }

  // A destination with no documented route from here (in the chosen way of moving) is shown but cannot be picked.
  function paintDestinations() {
    const wheelchair = $('routeMode').value === 'wheelchair';
    const routes = (wheelchair ? data.wheelchairRoutes : data.routes)?.[origin];
    $('dest').replaceChildren(...data.places.filter(p => p.destination).map(p => {
      const b = el('button', 'og-btn', p.name[lang()]); b.type = 'button'; b.onclick = () => go(p.id);
      b.disabled = !!origin && p.id !== origin && !routes?.[p.id];
      if (b.disabled) b.title = say('No documented route from here. Ask at the reception.', 'ما في طريق موثّق من هون. اسأل عند الاستقبال.');
      return b;
    }));
    $('noRoutes').hidden = !$('dest').querySelector('button:disabled');
    $('noRoutes').textContent = say('Greyed places have no documented route from here yet. Ask at the reception.',
      'الأماكن الباهتة ما إلها طريق موثّق من مكانك بعد. اسأل عند الاستقبال.');
  }

  function setOrigin(id) {
    stopLive();
    origin = id; dest = null; stopSpeech(); clearShots();
    $('result').hidden = true; $('route').hidden = true; $('going').hidden = false;
    $('here').textContent = t('here')(pname(id));
    paintDestinations();
    $('going').scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  function showRoute(speakNow) {
    const routes = $('routeMode').value === 'wheelchair' ? data.wheelchairRoutes : data.routes;
    const route = routes?.[origin]?.[dest];
    steps = origin === dest ? [t('here')(pname(dest))] : route ? route[lang()] : [t('noroute')];
    $('steps').replaceChildren(...steps.map(s => el('li', '', s)));
    $('to').textContent = t('to')(pname(dest));
    $('route').hidden = false;
    if (speakNow) { if (!live) $('route').scrollIntoView({ behavior: 'smooth', block: 'start' }); if (guidance !== 'text') speak(); }
  }
  $('routeMode').onchange = () => {
    $('rampNote').hidden = $('routeMode').value !== 'wheelchair';
    stopSpeech();
    paintDestinations();
    if (origin && dest) showRoute(false);
  };
  function go(id) {
    dest = id;
    if (origin) showRoute(true);
  }

  function liveButton() {
    $('live').textContent = live ? say('Stop live camera', 'أوقف الكاميرا المباشرة') : say('Start live guidance', 'شغّل الإرشاد المباشر');
    $('live').setAttribute('aria-pressed', String(!!live));
  }
  function liveStatus(message) {
    const status = $('liveStatus');
    status.hidden = !message;
    if (status.textContent !== message) status.textContent = message;
  }
  function stopLive(message = '') {
    if (!live) return;
    const session = live;
    live = null;
    clearTimeout(session.timer);
    session.abort.abort();
    session.stream?.getTracks().forEach(track => track.stop());
    $('liveVideo').srcObject = null;
    $('liveVideo').hidden = true;
    stopSpeech();
    liveButton();
    liveStatus(message);
  }

  async function scan(session) {
    if (live !== session) return;
    const video = $('liveVideo');
    try {
      if (!video.videoWidth || video.readyState < 2) return;
      const scale = Math.min(1, 960 / Math.max(video.videoWidth, video.videoHeight));
      const canvas = session.canvas;
      canvas.width = Math.round(video.videoWidth * scale);
      canvas.height = Math.round(video.videoHeight * scale);
      canvas.getContext('2d').drawImage(video, 0, 0, canvas.width, canvas.height);
      const frame = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.85));
      if (live !== session) return;
      if (!frame) throw new Error('Camera frame unavailable');
      const response = await fetch('/orange-guide/api/locate', {
        method: 'POST', headers: { 'Content-Type': 'image/jpeg' }, body: frame, signal: session.abort.signal,
      });
      const answer = response.ok ? await response.json() : null;
      if (live !== session) return;
      if (!answer?.available) {
        stopLive(response.status === 429 ? say('Please wait a minute and restart guidance.', 'استنَ دقيقة وشغّل الإرشاد من جديد.') : t('unavailable'));
        $('manualBox').open = true;
        return;
      }
      const match = answer.confident && answer.auto && place(answer.auto) ? answer.auto : null;
      if (match && match === session.previous) {
        const changed = origin !== match;
        origin = match;
        const name = t('here')(pname(match));
        $('here').textContent = name;
        if (changed) paintDestinations();
        liveStatus(name);
        if (dest && (changed || $('route').hidden)) showRoute(changed);
      } else {
        // The last confirmed place and its directions stay readable while the camera looks for the next landmark.
        liveStatus((origin ? say('Last recognised place: ', 'آخر مكان تعرّفت عليه: ') + pname(origin) + '. ' : '') + say('Pause and slowly point your phone toward a sign, doorway or landmark.', 'وقف بمكانك ووجّه التلفون ببطء نحو لافتة أو باب أو معلم واضح.'));
      }
      session.previous = match;
    } catch {
      if (live === session) { stopLive(t('unavailable')); $('manualBox').open = true; }
    } finally {
      if (live === session) session.timer = setTimeout(() => scan(session), 3000);
    }
  }

  async function startLive() {
    if (live) { stopLive(); return; }
    const session = { abort: new AbortController(), canvas: el('canvas'), previous: null };
    live = session;
    origin = null;
    stopSpeech();
    $('here').textContent = '';
    $('route').hidden = $('result').hidden = true;
    $('going').hidden = false;
    liveButton();
    liveStatus(say('Opening the rear camera…', 'عم بفتح الكاميرا الخلفية…'));
    try {
      const stream = await navigator.mediaDevices.getUserMedia({
        audio: false, video: { facingMode: { ideal: 'environment' }, width: { ideal: 960 } },
      });
      if (live !== session) { stream.getTracks().forEach(track => track.stop()); return; }
      session.stream = stream;
      for (const track of stream.getVideoTracks()) track.addEventListener('ended', () => { if (live === session) stopLive(t('unavailable')); });
      const video = $('liveVideo');
      video.srcObject = stream;
      video.hidden = false;
      await video.play();
      if (live === session) void scan(session);
    } catch {
      if (live === session) {
        stopLive(say('Camera unavailable. Allow camera access or choose your location manually.', 'الكاميرا مش متاحة. اسمح باستخدامها أو اختر مكانك يدويًا.'));
        $('manualBox').open = true;
      }
    }
  }

  // Photo -> small JPEG as base64 using only long-standing image APIs: some phone browsers (in-app browsers,
  // older Safari) lack the newer ones. Drawing an <img> applies the camera's rotation on current browsers.
  async function photoData(file) {
    const url = URL.createObjectURL(file);
    try {
      const img = await new Promise((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = () => no(new Error('Could not read the photo')); i.src = url; });
      const s = Math.min(1, 960 / Math.max(img.naturalWidth, img.naturalHeight));
      const c = document.createElement('canvas');
      c.width = Math.max(1, Math.round(img.naturalWidth * s)); c.height = Math.max(1, Math.round(img.naturalHeight * s));
      c.getContext('2d').drawImage(img, 0, 0, c.width, c.height);
      const dataUrl = c.toDataURL('image/jpeg', 0.88);
      return { b64: dataUrl.split(',')[1], url: dataUrl };
    } finally { URL.revokeObjectURL(url); }
  }

  function showMessage(box, text, cls) { box.hidden = false; const p = el('p', cls || '', text); box.append(p); }

  function clearShots() { shots = []; }
  async function onFile(e) {
    stopLive();
    const f = e.target.files[0]; e.target.value = '';
    if (!f) return;
    if (shots.length >= 3) clearShots();           // a fourth photo starts a fresh attempt
    const box = $('result');
    $('busy').hidden = false; $('snap').disabled = true;
    try {
      shots.push(await photoData(f));
      // one request with every photo of this attempt: the recognizer adds their evidence up
      const r = await fetch('/orange-guide/api/locate-many', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ photos: shots.map(x => x.b64) }) });
      renderAnswer(box, r.ok ? await r.json() : null);
    } catch (_) { shots.pop(); box.hidden = false; box.replaceChildren(); showMessage(box, t('err'), 'og-warn'); }
    finally { $('busy').hidden = true; $('snap').disabled = false; }
  }

  function renderAnswer(box, j) {
    box.hidden = false; box.replaceChildren();
    const strip = el('div', 'og-shots');
    for (const x of shots) { const im = el('img', 'og-shot'); im.src = x.url; im.alt = ''; strip.append(im); }
    box.append(strip);
    if (!j) showMessage(box, t('err'), 'og-warn');
    else if (!j.available) { showMessage(box, t('unavailable')); $('manualBox').open = true; }
    else showResult(box, j);
  }

  function showResult(box, j) {
    const known = (j.candidates || []).filter(id => place(id));
    if (j.confident && j.auto && place(j.auto)) {
      const p = place(j.auto);
      const found = el('div', 'og-found'); const img = el('img'); img.src = thumb(p); img.alt = '';
      const tx = el('div'); tx.append(el('div', 'og-note', t('likely')), el('b', '', p.name[lang()])); found.append(img, tx);
      const row = el('div', 'og-row');
      const yes = el('button', 'og-btn og-primary', t('yes')); yes.type = 'button'; yes.onclick = () => setOrigin(p.id);
      const no = el('button', 'og-btn', t('no')); no.type = 'button';
      no.onclick = () => { box.querySelector('.og-found').remove(); row.remove(); offerCandidates(box, known.filter(id => id !== p.id)); };
      row.append(yes, no); box.append(found, row);
    } else offerCandidates(box, known);
  }

  function offerCandidates(box, ids) {
    const more = shots.length > 0 && shots.length < 3;
    if (more) {
      showMessage(box, t('more'));
      const row = el('div', 'og-row'); const b = el('button', 'og-btn og-primary', t('another') + ' (' + t('count')(shots.length + 1) + ')');
      b.type = 'button'; b.onclick = () => $('file').click(); row.append(b); box.append(row);
      if (ids.length) showMessage(box, t('pickNow'), 'og-note');
    } else if (!ids.length) { showMessage(box, t('none')); $('manualBox').open = true; return; }
    else showMessage(box, t('unsure'));
    if (ids.length) { const grid = el('div', 'og-grid'); grid.append(...ids.map(id => pick(place(id), () => setOrigin(id), false))); box.append(grid); }
    else $('manualBox').open = true;
  }

  function speak() { $('novoice').hidden = true; if(!window.WusoolVoice){window.WusoolVoice={speak(t){const s=document.createElement('script');s.src='/assets/wusool-voice.js';s.onload=()=>window.WusoolVoice.speak(t);document.head.append(s);},stop(){}};} window.WusoolVoice.speak(steps.join('. ')); }
  function stopSpeech() { window.WusoolVoice?.stop?.(); }

  $('live').onclick = startLive;
  addEventListener('pagehide', () => stopLive());
  document.addEventListener('visibilitychange', () => { if (document.hidden) stopLive(); });
  $('snap').onclick = () => { stopLive(); $('file').click(); };
  $('file').onchange = onFile;
  $('speak').onclick = speak;
  $('stop').onclick = stopSpeech;
  $('again').onclick = () => { stopLive(); stopSpeech(); clearShots(); origin = dest = null; $('going').hidden = $('route').hidden = $('result').hidden = true; window.scrollTo({ top: 0, behavior: 'smooth' }); };

  // follow the site-wide language switch (the shared preferences bar changes <html lang>)
  new MutationObserver(paint).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  

  fetch('/orange-guide/guide.json').then(r => r.json()).then(d => { data = d; paint(); }).catch(() => { $('lead').textContent = t('err'); });
})();
