'use strict';
// Branch AI review page layout: four clear sections built around the existing server-backed controls
// (branch-ai.js keeps all saving/uploading/analysis logic; this file only arranges and labels them).
(async () => {
 const main = document.querySelector('main'); if (!main || main.dataset.wbaLayout) return; main.dataset.wbaLayout = '1';
 const ar = () => document.documentElement.lang === 'ar', t = (en, a) => ar() ? a : en;
 await new Promise(done => { if (window.WusoolBranchInsight) return done(); const s = document.createElement('script'); s.src = '/migration/organization/branch-insight.js?v=2'; s.onload = s.onerror = done; document.head.append(s); });
 const BI = window.WusoolBranchInsight;
 const $ = id => document.getElementById(id);
 const el = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; };
 const panel = $('wbaPanel'), branch = $('wbaBranch'), refresh = $('wbaRefresh'), message = $('wbaMessage'), kind = $('wbaKind'), file = $('wbaFile'), upload = $('wbaUpload'), media = $('wbaMedia'), knowledge = $('wbaKnowledge');
 const facilities = $('serverBranchFacilities');
 const hero = main.querySelector('.wu-primary-heading'), steps = main.querySelector('.setup-progress-card');
 const id = () => branch?.value || new URL(location.href).searchParams.get('id');

 function section(key, icon, title, hint) {
  const s = el('section', 'wba-section'); s.id = 'wba-' + key;
  const head = el('header', 'wba-head'); const ic = el('span', 'wba-icon'); const i = el('i', 'bi ' + icon); i.setAttribute('aria-hidden', 'true'); ic.append(i);
  const copy = el('div'); copy.append(el('h2', 'wba-title', title)); if (hint) copy.append(el('p', 'wba-hint', hint));
  head.append(ic, copy); s.append(head); return s;
 }

 // Toolbar: which branch is being reviewed.
 const toolbar = el('div', 'wba-toolbar');
 if (branch) { const lab = el('label', 'wba-label', t('Branch', 'الفرع')); lab.htmlFor = 'wbaBranch'; toolbar.append(lab, branch); }
 if (message) { message.classList.add('wba-message'); toolbar.append(message); }

 // 1) AI score
 const scoreSec = section('score', 'bi-stars', t('AI accessibility score', 'علامة الوصول بالذكاء الاصطناعي'), t('The local AI reads this branch’s photos together with the features you report below.', 'يقرأ الذكاء الاصطناعي المحلي صور الفرع مع الميزات التي تحددها أدناه.'));
 const scoreHost = el('article', 'wba-score'); scoreSec.append(scoreHost);
 async function renderScore() { if (!BI || !id()) return; scoreHost.replaceChildren(el('p', 'wbi-muted', t('Loading…', 'جارٍ التحميل…'))); try { const state = await BI.get(id()); BI.card(scoreHost, id(), state); scoreHost.classList.add('is-wide'); } catch (e) { scoreHost.replaceChildren(el('p', 'wbi-status is-error', e.message)); } }

 // 2) Accessibility features
 const featSec = section('features', 'bi-universal-access', t('Accessibility features', 'ميزات الوصول'), t('Mark what this branch has. Your answers count in the score right away as “unverified” until a Wusool admin reviews them.', 'حدد ما يتوفر في الفرع. إجاباتك تُحتسب في العلامة فورًا كـ"غير موثقة" لحين مراجعة إدارة وصول.'));
 if (facilities) { facilities.classList.add('wba-features'); featSec.append(facilities); }
 if (refresh) { refresh.textContent = t('Send current evidence for admin review', 'إرسال الأدلة الحالية لمراجعة الإدارة'); refresh.className = 'wba-secondary'; const foot = el('div', 'wba-foot'); foot.append(refresh); featSec.append(foot); }

 function enhance(row) {
  if (row.dataset.wbaDone) return; row.dataset.wbaDone = '1';
  const select = row.querySelector('select'), notes = row.querySelector('textarea'), save = row.querySelector('button'), h3 = row.querySelector('h3'), note = row.querySelector('p');
  if (!select || !save) return;
  const pts = BI && select.value !== '' && row.dataset.code !== 'stairs' ? (select.value === 'true' ? (row.querySelector('.wba-evidence')?.value ? t('Full points', 'نقاط كاملة') : t('75% points — link a photo for full points', '75% من النقاط — اربط صورة للنقاط الكاملة')) : t('0 points — lowers the score', '0 نقاط — يقلل العلامة')) : '';
  const code = row.dataset.code; const name = BI ? BI.label({ code, name: h3?.textContent }) : h3?.textContent;
  const head = el('div', 'wba-feature-head'); const title = el('strong', '', name);
  const tag = el('span', 'wbi-tag ' + (row.dataset.verified ? 'is-verified' : 'is-unverified'), row.dataset.verified ? t('Verified', 'موثّق') : t('Unverified', 'غير موثّق'));
  head.append(title); if (select.value !== '') head.append(tag);
  const seg = el('div', 'wba-seg'); seg.setAttribute('role', 'radiogroup'); seg.setAttribute('aria-label', name);
  const opts = [['true', t('Available', 'متوفر'), 'is-yes'], ['false', t('Not available', 'غير متوفر'), 'is-no'], ['', t('Unknown', 'غير معلوم'), 'is-unk']];
  const paint = () => { row.dataset.state = select.value === 'true' ? 'yes' : select.value === 'false' ? 'no' : 'unknown'; for (const b of seg.children) { const on = b.dataset.value === select.value; b.classList.toggle('is-on', on); b.setAttribute('aria-checked', String(on)); } };
  for (const [value, label, cls] of opts) { const b = el('button', 'wba-seg-btn ' + cls, label); b.type = 'button'; b.dataset.value = value; b.setAttribute('role', 'radio'); b.addEventListener('click', () => { select.value = value; paint(); save.hidden = false; }); seg.append(b); }
  select.hidden = true; if (h3) h3.remove(); if (note) note.remove();
  const evidence = row.querySelector('.wba-evidence');
  if (evidence) { const wrap = el('label', 'wba-evidence-wrap'); const ic = el('i', 'bi bi-camera'); ic.setAttribute('aria-hidden', 'true'); wrap.append(ic, el('span', '', t('Photo proof', 'صورة إثبات'))); evidence.addEventListener('change', () => { save.hidden = false; }); evidence.before(wrap); wrap.append(evidence); if (evidence.value) row.dataset.photo = '1'; }
  if (notes) { notes.rows = 2; notes.placeholder = t('Notes (optional)', 'ملاحظات (اختياري)'); notes.addEventListener('input', () => { save.hidden = false; }); }
  save.textContent = t('Save', 'حفظ'); save.className = 'wba-save'; save.hidden = true;
  row.className = 'wba-feature'; row.prepend(head, seg); if (pts) seg.after(el('span', 'wba-points', pts)); paint();
 }
 const enhanceAll = () => facilities?.querySelectorAll('.wba-feature, .card').forEach(enhance);
 let rescore = 0;
 if (facilities) { enhanceAll(); new MutationObserver(() => { enhanceAll(); clearTimeout(rescore); rescore = setTimeout(() => renderScore(), 300); }).observe(facilities, { childList: true }); }

 // 3) Photos & AI findings
 const photoSec = section('photos', 'bi-images', t('Photos & AI findings', 'الصور ونتائج الذكاء الاصطناعي'), t('Upload clear photos of the entrance, ramp, doors and inside. The AI score uses them.', 'ارفع صورًا واضحة للمدخل والرامب والأبواب والداخل. علامة الذكاء الاصطناعي تعتمد عليها.'));
 const uploadRow = el('div', 'wba-upload'); for (const n of [kind, file, upload]) if (n) uploadRow.append(n); photoSec.append(uploadRow);
 if (media) { media.classList.add('wba-media'); photoSec.append(media); }
 if (knowledge) { const h = el('h3', 'wba-subtitle', t('AI findings per photo', 'نتائج الذكاء الاصطناعي لكل صورة')); photoSec.append(h, knowledge); }

 // 4) Indoor map (advanced, collapsed)
 const leftovers = [...main.children].filter(n => n.matches('section.card') && n !== panel && !n.closest('#wbaIndoorMap'));
 let mapSec = null;
 if (leftovers.length) {
  mapSec = el('details', 'wba-section wba-details'); const sum = el('summary', 'wba-head'); const ic = el('span', 'wba-icon'); const i = el('i', 'bi bi-map'); i.setAttribute('aria-hidden', 'true'); ic.append(i);
  const copy = el('div'); copy.append(el('h2', 'wba-title', t('Indoor map (advanced)', 'الخريطة الداخلية (متقدم)')), el('p', 'wba-hint', t('Optional: add landmarks and step-free connections inside the branch.', 'اختياري: أضف معالم ومسارات خالية من الدرج داخل الفرع.')));
  sum.append(ic, copy); mapSec.append(sum); for (const n of leftovers) { n.classList.remove('card', 'p-4', 'my-3'); n.classList.add('wba-map'); n.querySelector('h2')?.remove(); mapSec.append(n); }
 }

 // Static mock loader from the original page never finishes; the real analysis lives in the score card.
 $('analysisLoading')?.remove();
 $('wbaReadiness')?.remove();
 panel?.querySelector('h2')?.remove();

 const order = [hero, steps, toolbar, scoreSec, featSec, photoSec, mapSec].filter(Boolean);
 const indoor = $('wbaIndoorMap');
 for (const n of order.reverse()) main.prepend(n);
 if (panel && !panel.children.length) panel.remove(); else panel?.classList.add('wba-hidden');
 if (indoor) main.append(indoor);

 const badge = () => { const b = $('branchNameBadge'); if (b && branch?.selectedOptions[0]) b.textContent = branch.selectedOptions[0].textContent; }; badge();
 branch?.addEventListener('change', () => { badge(); setTimeout(renderScore, 50); });
 await renderScore();
})();
