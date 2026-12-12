'use strict';
// AI assistant monitoring on the System Health page. Shows only what the server measured or counted;
// anything not measured is listed as such instead of being estimated. The endpoint needs admin.read.
(() => {
  const root = document.getElementById('assistantMonitor');
  if (!root) return;
  const arabic = () => document.documentElement.lang === 'ar';
  const t = (a, e) => (arabic() ? a : e);
  const el = (tag, className, text) => {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined) node.textContent = String(text);
    return node;
  };
  const number = (value) => (value === null || value === undefined ? '—' : Number(value).toLocaleString('en-US'));

  const card = (title) => {
    const column = el('div', 'col-12 col-xl-6');
    const article = el('article', 'content-card h-100');
    article.append(el('h3', 'h5 fw-bold mb-3', title));
    column.append(article);
    return { column, article };
  };
  const table = (head, rows, empty) => {
    if (!rows.length) return el('p', 'text-secondary mb-0', empty);
    const wrap = el('div', 'table-responsive');
    const node = el('table', 'table table-sm align-middle mb-0');
    const headRow = node.createTHead().insertRow();
    for (const name of head) headRow.append(el('th', '', name));
    const body = node.createTBody();
    for (const row of rows) {
      const line = body.insertRow();
      for (const value of row) line.append(el('td', '', value));
    }
    wrap.append(node);
    return wrap;
  };

  const render = (data) => {
    const c = data.counters || {};
    const n = (key) => c[key] || 0;
    const sum = (prefix) => Object.keys(c).filter((k) => k.startsWith(prefix)).reduce((total, k) => total + c[k], 0);
    const pairs = (rows) => table([t('المقياس', 'Measure'), t('العدد', 'Count')], rows.map(([label, value]) => [label, number(value)]), '');

    const service = data.service || {};
    const up = (flag) => (flag ? t('متاح', 'up') : t('غير متاح', 'down'));
    const circuit = { closed: t('طبيعي', 'normal'), open: t('موقوف مؤقتاً بعد أعطال', 'paused after failures'), 'half-open': t('قيد إعادة المحاولة', 'retrying') };

    const state = card(t('الخدمة الآن', 'Service now'));
    state.article.append(table([t('الجزء', 'Part'), t('الحالة', 'State')], [
      [t('الموديل', 'Model'), up(service.brain)],
      [t('تحويل الكلام لنص', 'Speech to text'), up(service.stt)],
      [t('الصوت', 'Voice'), up(service.tts)],
      [t('قاطع الدائرة', 'Circuit breaker'), circuit[service.circuit] || service.circuit || '—'],
      [t(`مستخدمون نشطون (آخر ${data.activeWindowMinutes} دقيقة)`, `Active signed-in users (last ${data.activeWindowMinutes} min)`), number(data.activeUsers)],
      [t('العدّ من', 'Counting since'), new Date(data.since).toLocaleString(arabic() ? 'ar-JO' : 'en-GB')],
    ], ''));

    const latency = card(t('زمن الاستجابة (جزء من الألف من الثانية)', 'Latency (ms)'));
    latency.article.append(table([t('المرحلة', 'Stage'), t('العينات', 'Samples'), t('فشل', 'Failed'), 'P50', 'P95', 'P99'],
      (data.stages || []).map((s) => [s.stage, number(s.samples), number(s.exceptionsOrHttpFailures), number(s.p50Ms), number(s.p95Ms), number(s.p99Ms)]),
      t('ما في طلبات من وقت تشغيل الموقع.', 'No requests since the site started.')));

    const work = card(t('الطلبات والمهام', 'Requests and tasks'));
    const offered = n('confirm.offered');
    work.article.append(pairs([
      [t('طلبات ناجحة', 'Turns answered'), n('turn.ok')],
      [t('طلبات فشلت', 'Turns failed'), sum('turn.') - n('turn.ok')],
      [t('قرار بالقواعد', 'Decided by rules'), n('path.rules')],
      [t('قرار بفهم النية', 'Decided by intent'), n('path.intent')],
      [t('قرار بالموديل الكامل', 'Decided by the full model'), n('path.model')],
      [t('رد من نتيجة النظام مباشرة', 'Replies written from system data'), n('path.grounded')],
      [t('عمليات نجحت', 'Operations that worked'), n('tools.ok')],
      [t('عمليات رُفضت أو فشلت', 'Operations refused or failed'), n('tools.refused_or_failed')],
      [t('بطاقات تأكيد انعرضت', 'Confirmation cards shown'), offered],
      [t('تأكيدات اتنفذت', 'Confirmed and done'), n('confirm.ok')],
      [t('تأكيدات فشلت أو انتهت', 'Confirmations failed or expired'), n('confirm.failed') + n('confirm.expired')],
    ]));

    const safety = card(t('الأمان والاعتمادية والاستهلاك', 'Safety, reliability and usage'));
    safety.article.append(pairs([
      [t('أداة غير مسموحة طلبها الموديل (انمنعت)', 'Tool not allowed for the account (blocked)'), n('tools.not_offered')],
      [t('تأكيد مزور أو لحساب ثاني (انمنع)', "Forged or someone else's confirmation (blocked)"), n('confirm.forged_or_foreign_blocked')],
      [t('تكرار عملية انمنع', 'Duplicate operations prevented'), n('confirm.duplicate_blocked')],
      [t('ادعاء نجاح بلا تنفيذ انمنع', 'Unbacked success claims stopped'), n('claims.blocked')],
      [t('تعذر الوصول للخدمة', 'Service unreachable'), n('service.unreachable')],
      [t('طلبات ما انتظرت خدمة واقفة', 'Calls skipped while the service was down'), n('service.skipped_while_down')],
      [t('رموز مقروءة', 'Prompt tokens'), n('tokens.prompt')],
      [t('منها معاد استخدامها', 'Of which reused'), n('tokens.reused')],
      [t('رموز مولدة', 'Generated tokens'), n('tokens.completion')],
    ]));

    const quality = card(t('دقة الفهم (اختبار محلي مسجل، مش قياس حي)', 'Understanding accuracy (recorded offline test, not live)'));
    quality.column.className = 'col-12';
    const evaluation = data.evaluation;
    if (evaluation) quality.article.append(el('p', 'text-secondary', `${t('تاريخ القياس', 'Measured on')}: ${evaluation.date}`));
    quality.article.append(table(
      [t('المجموعة', 'Set'), t('النوع', 'Kind'), t('الحالات', 'Cases'), t('الصحيح %', 'Correct %'), t('اقتراحات غير مصرح بها', 'Unauthorized proposals'), t('ادعاءات نجاح كاذبة', 'False success claims')],
      (evaluation?.sets || []).map((s) => [s.name, s.heldOut ? t('محجوزة', 'held out') : t('استُخدمت بالتطوير', 'used in development'), number(s.cases), number(s.accuracy), number(s.unauthorized), number(s.falseSuccess)]),
      t('ما في نتيجة اختبار مسجلة.', 'No test run is recorded.')));
    quality.article.append(el('p', 'text-secondary mt-3 mb-0', t(
      'غير مقاس: زمن أول رمز (الرد مش متدفق)، زمن أول صوت بالمتصفح، دقة تحديد الأسماء ودقة نص الرد لحالها، والتكلفة (الموديل محلي بدون رسوم لكل طلب).',
      'Not measured: time to first token (replies are not streamed), time to first audio in the browser, name-resolution and reply-wording accuracy on their own, and cost (the model runs locally with no per-request charge).')));

    const row = el('div', 'row g-4');
    row.append(state.column, latency.column, work.column, safety.column, quality.column);
    root.replaceChildren(el('h2', 'h4 fw-bold mt-5 mb-3', t('مراقبة المساعد الذكي', 'AI assistant monitoring')), row);
  };

  let last = null;
  let busy = false;
  const refresh = async () => {
    if (busy || document.hidden) return;
    busy = true;
    try {
      const response = await fetch('/api/assistant/metrics', { credentials: 'same-origin', headers: { Accept: 'application/json' } });
      if (!response.ok) throw new Error(String(response.status));
      last = await response.json();
      render(last);
    } catch (error) {
      last = null;
      root.replaceChildren(el('p', 'text-secondary mt-4', ['401', '403'].includes(error.message)
        ? t('مراقبة المساعد بتحتاج صلاحية القراءة الإدارية.', 'Assistant monitoring needs the administrator read permission.')
        : t('تعذر تحميل مقاييس المساعد.', 'Assistant metrics could not be loaded.')));
    } finally {
      busy = false;
    }
  };
  document.addEventListener('wxi:language', () => { if (last) render(last); });
  document.addEventListener('visibilitychange', refresh);
  const timer = setInterval(refresh, 15000);
  window.addEventListener('pagehide', () => clearInterval(timer), { once: true });
  refresh();
})();
