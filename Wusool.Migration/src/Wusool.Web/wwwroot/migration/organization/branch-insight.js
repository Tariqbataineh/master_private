'use strict';
// Branch AI accessibility analysis for organizations: score card, feature grid and "analyze all".
// The server computes and stores the score (local AI on branch photos + reported features); the browser only displays it.
(() => {
 if (window.WusoolBranchInsight) return;
 const ar = () => document.documentElement.lang === 'ar', t = (en, a) => ar() ? a : en;
 const el = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text !== undefined && text !== null) n.textContent = text; return n; };
 const LABELS = {
  accessibleEntrance: ['Accessible entrance', 'مدخل مهيأ', 'bi-door-open'], entranceRamp: ['Entrance ramp', 'رامب المدخل', 'bi-signpost-split'],
  elevator: ['Elevator', 'مصعد', 'bi-arrow-down-up'], accessibleParking: ['Accessible parking', 'موقف مهيأ', 'bi-p-square'],
  accessibleRestroom: ['Accessible restroom', 'دورة مياه مهيأة', 'bi-badge-wc'], automaticDoors: ['Automatic doors', 'أبواب تلقائية', 'bi-door-closed'],
  widePathways: ['Wide pathways', 'ممرات واسعة', 'bi-arrows-expand'], wheelchairAvailable: ['Wheelchair available', 'كرسي متحرك متاح', 'bi-person-wheelchair'],
  tactilePaving: ['Tactile paving', 'مسارات لمسية', 'bi-grid-3x3'], brailleSigns: ['Braille signs', 'لوحات بريل', 'bi-braces'],
  hearingSupport: ['Hearing support', 'دعم السمع', 'bi-ear'], staffAssistance: ['Staff assistance', 'مساعدة الموظفين', 'bi-people'], stairs: ['Stairs', 'درج', 'bi-bar-chart-steps']
 };
 const label = f => LABELS[f.code] ? t(LABELS[f.code][0], LABELS[f.code][1]) : (f.name || f.code);
 const BANDS = { excellent: ['Excellent', 'ممتاز'], good: ['Good', 'جيد'], fair: ['Fair', 'مقبول'], 'needs-work': ['Needs work', 'يحتاج تحسين'], 'not-analyzed': ['Not analyzed yet', 'لم يُحلَّل بعد'] };
 const bandText = b => t(...(BANDS[b] || BANDS['not-analyzed']));
 const when = v => { const d = new Date(v); return Number.isNaN(d.getTime()) ? '' : d.toLocaleString(ar() ? 'ar-JO' : 'en-GB', { dateStyle: 'medium', timeStyle: 'short' }); };

 async function token() { const r = await fetch('/api/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' }); const j = await r.json(); return j.requestToken; }
 async function api(path, post) {
  const headers = { Accept: 'application/json' }; if (post) headers['X-CSRF-TOKEN'] = await token();
  const r = await fetch(path, { method: post ? 'POST' : 'GET', credentials: 'same-origin', cache: 'no-store', headers });
  const data = r.headers.get('content-type')?.includes('json') ? await r.json() : null;
  if (!r.ok) { const err = Error(r.status === 429 ? t('Too many analyses in a short time. Wait a minute and try again.', 'تحليلات كثيرة خلال وقت قصير. انتظر دقيقة وحاول مجددًا.') : data?.message || t('The analysis could not be completed. Try again.', 'تعذر إكمال التحليل. حاول مرة أخرى.')); err.status = r.status; throw err; }
  return data;
 }
 const get = id => api('/api/branches/' + encodeURIComponent(id) + '/ai/insight');
 async function analyze(id, attempt = 0) {
  try { return await api('/api/branches/' + encodeURIComponent(id) + '/ai/insight?lang=' + (ar() ? 'ar' : 'en'), true); }
  catch (e) { if (e.status === 429 && attempt < 3) { await new Promise(r => setTimeout(r, 20000)); return analyze(id, attempt + 1); } throw e; }
 }
 const list = () => api('/api/branches/ai/insights');

 function ring(score, band, size = 'lg') {
  const r = el('div', 'wbi-ring wbi-ring-' + size + ' is-' + (band || 'not-analyzed'));
  r.style.setProperty('--p', (score ?? 0) + '%'); r.setAttribute('role', 'img');
  r.setAttribute('aria-label', score == null ? bandText('not-analyzed') : t(`Accessibility score ${score} of 100`, `علامة الوصول ${score} من 100`));
  const inner = el('div', 'wbi-ring-inner'); inner.append(el('strong', '', score == null ? '—' : String(score)), el('span', '', '/ 100')); r.append(inner); return r;
 }

 /** Feature grid: available / not available / not set, with an "unverified" tag until admin review. */
 function features(host, items, editHref) {
  host.replaceChildren(); host.classList.add('wbi-features');
  const sorted = [...items].sort((a, b) => (a.available === true ? 0 : a.available === false ? 1 : 2) - (b.available === true ? 0 : b.available === false ? 1 : 2));
  for (const f of sorted) {
   const neutral = f.code === 'stairs', state = f.available == null ? 'unknown' : neutral ? 'neutral' : f.available ? 'yes' : 'no';
   const card = el('div', 'wbi-feature is-' + state);
   const icon = el('span', 'wbi-feature-icon'); const i = el('i', 'bi ' + (LABELS[f.code]?.[2] || 'bi-universal-access')); i.setAttribute('aria-hidden', 'true'); icon.append(i);
   const body = el('div', 'wbi-feature-body'); body.append(el('strong', '', label(f)));
   const meta = el('span', 'wbi-feature-meta', state === 'neutral' ? (f.available ? t('Present (not scored)', 'موجود (لا يُحتسب)') : t('None (not scored)', 'غير موجود (لا يُحتسب)')) : state === 'yes' ? t('Available', 'متوفر') : state === 'no' ? t('Not available', 'غير متوفر') : t('Not set', 'غير محدد'));
   body.append(meta);
   const tag = el('span', 'wbi-tag ' + (f.verified ? 'is-verified' : 'is-unverified'), f.available == null ? '' : f.verified ? t('Verified', 'موثّق') : t('Unverified', 'غير موثّق'));
   if (f.available != null) { const metaRow = el('span', 'wbi-feature-row'); body.replaceChild(metaRow, meta); metaRow.append(meta, tag); if (f.hasPhoto) { const ph = el('span', 'wbi-tag is-photo'); const pi = el('i', 'bi bi-camera'); pi.setAttribute('aria-hidden', 'true'); ph.append(pi, document.createTextNode(' ' + t('Photo', 'صورة'))); metaRow.append(ph); } }
   const pts = points(f); if (pts) body.append(el('span', 'wbi-points', pts));
   card.append(icon, body); host.append(card);
  }
  if (!items.length) host.append(el('p', 'wbi-muted', t('No accessibility features are defined yet.', 'لا توجد ميزات وصول معرّفة بعد.')));
  if (editHref) { const a = el('a', 'wbi-link', t('Update accessibility features', 'تحديث ميزات الوصول')); a.href = editHref; host.append(a); }
 }

 /** Points one feature adds: full with a linked photo, 75 % without, none when unavailable. */
 const points = f => f.credit == null ? '' : f.credit >= 1 ? t('Full points', 'نقاط كاملة') : f.credit > 0 ? t('75% points — add a photo', '75% من النقاط — أضف صورة') : t('0 points', '0 نقاط');

 /** Score ranges legend + how each feature moves the score. */
 function legend() {
  const box = el('div', 'wbi-legend');
  const bands = el('div', 'wbi-bands');
  for (const [cls, range, key] of [['is-needs-work', '0–39', 'needs-work'], ['is-fair', '40–59', 'fair'], ['is-good', '60–79', 'good'], ['is-excellent', '80–100', 'excellent']]) { const b = el('span', 'wbi-band-chip ' + cls); b.append(el('strong', '', range), el('span', '', bandText(key))); bands.append(b); }
  box.append(bands);
  const rules = el('ul', 'wbi-rules');
  for (const [cls, text] of [['is-yes', t('Available with a photo = full points', 'متوفر مع صورة = نقاط كاملة')], ['is-mid', t('Available without a photo = 75% of the points', 'متوفر بدون صورة = 75% من النقاط')], ['is-no', t('Not available = 0 points (lowers the score)', 'غير متوفر = 0 نقاط (يقلل العلامة)')], ['is-unk', t('Unknown = not counted', 'غير معلوم = لا يُحتسب')]]) rules.append(el('li', cls, text));
  box.append(rules);
  box.append(el('p', 'wbi-muted', t('Final score = half from the AI reading of the photos + half from the features.', 'العلامة النهائية = نصفها من قراءة الذكاء الاصطناعي للصور + نصفها من الميزات.')));
  return box;
 }

 /** Score card: live score (stored AI photo reading + features as saved now), breakdown, ranges and AI summary. */
 function card(host, id, state, onChange) {
  const latest = state.latest, now = state.current || null, fs = (now && now.featureSummary) || state.featureScore || {};
  const score = now?.score ?? latest?.score ?? null, band = now?.band || latest?.band || 'not-analyzed';
  host.replaceChildren(); host.classList.add('wbi-card');
  host.append(el('p', 'wbi-eyebrow', t('AI accessibility analysis', 'تحليل الوصول بالذكاء الاصطناعي')));
  host.append(ring(score, band));
  host.append(el('h2', 'wbi-band', bandText(band)));
  const rows = el('div', 'wbi-breakdown');
  const row = (k, v) => { const d = el('div', 'wbi-row'); d.append(el('span', '', k), el('strong', '', v)); rows.append(d); };
  const ai = now?.aiScore ?? latest?.aiScore;
  const featureValue = now?.featureScore ?? fs.score;
  row(t('Photos (AI reading)', 'الصور (قراءة الذكاء الاصطناعي)'), ai == null ? (latest ? t('No readable photos', 'لا صور مقروءة') : t('Not analyzed yet', 'لم تُحلَّل بعد')) : ai + ' / 100');
  row(t('Features', 'الميزات'), featureValue == null ? '—' : featureValue + ' / 100');
  row(t('Available', 'المتوفرة'), (fs.available ?? 0) + ' / ' + ((fs.available ?? 0) + (fs.unavailable ?? 0)));
  row(t('Available with a photo', 'المتوفرة مع صورة'), (fs.withPhoto ?? 0) + ' / ' + (fs.available ?? 0));
  host.append(rows);
  if ((fs.unverified ?? 0) > 0) host.append(el('p', 'wbi-warn', t(`${fs.unverified} features are unverified — counted until the admin reviews them.`, `${fs.unverified} ميزة غير موثّقة — محسوبة لحين مراجعة الإدارة.`)));
  host.append(legend());
  if (latest) {
   if (latest.summary) host.append(el('p', 'wbi-summary', latest.summary));
   for (const [key, title, cls] of [['strengths', t('Strengths', 'نقاط القوة'), 'is-good'], ['concerns', t('Needs attention', 'بحاجة لاهتمام'), 'is-bad'], ['tips', t('Suggestions', 'اقتراحات'), 'is-tip']]) {
    const items = latest[key] || []; if (!items.length) continue;
    const box = el('div', 'wbi-list ' + cls); box.append(el('strong', '', title)); const ul = el('ul'); for (const x of items) ul.append(el('li', '', x)); box.append(ul); host.append(box);
   }
   host.append(el('p', 'wbi-when', t('Photos last analyzed: ', 'آخر تحليل للصور: ') + when(latest.analyzedAt) + ' · ' + t('feature changes update the score immediately', 'تغييرات الميزات تحدّث العلامة فورًا')));
  } else if (featureValue == null) {
   host.append(el('p', 'wbi-muted', t('Add branch photos or mark which features are available, then run the analysis.', 'أضف صور الفرع أو حدّد الميزات المتوفرة، ثم شغّل التحليل.')));
  }
  const status = el('p', 'wbi-status'); status.setAttribute('role', 'status'); status.setAttribute('aria-live', 'polite');
  const btn = el('button', 'wbi-btn', latest ? t('Re-analyze photos with AI', 'إعادة تحليل الصور بالذكاء الاصطناعي') : t('Analyze with AI', 'حلّل بالذكاء الاصطناعي'));
  btn.type = 'button';
  btn.addEventListener('click', async () => {
   btn.disabled = true; btn.classList.add('is-busy'); status.className = 'wbi-status'; status.textContent = t('Analyzing photos and features… this can take up to a minute.', 'جارٍ تحليل الصور والميزات… قد يستغرق ذلك دقيقة.');
   try { const result = await analyze(id); const fresh = await get(id).catch(() => null); Object.assign(state, fresh || { latest: result, current: null }); card(host, id, state, onChange); onChange?.(state); }
   catch (e) { status.className = 'wbi-status is-error'; status.textContent = e.message; btn.disabled = false; btn.classList.remove('is-busy'); }
  });
  host.append(btn, status);
  if (latest?.note) host.append(el('p', 'wbi-note', latest.note));
 }

 window.WusoolBranchInsight = { get, analyze, list, card, features, ring, label, bandText, points, legend, el, t };
})();
