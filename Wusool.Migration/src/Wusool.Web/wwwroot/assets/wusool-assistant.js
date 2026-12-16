"use strict";

/*
 * Wusool AI assistant - one global floating panel (orb launcher, voice, text, result cards).
 * It only talks to /api/assistant/*: the server authenticates the user, picks the tools that user
 * may use, runs them through the existing services and returns cards. Nothing here touches data.
 */
(() => {
  if (document.getElementById("wusool-assistant")) return;
  if (document.documentElement.hasAttribute("data-wusool-no-assistant")) return;

  const PREF = "wusool-assistant.prefs.v1";    // localStorage: user choices (voice replies, wake word, shortcut)
  const LOGO = "/assets/branding/wusool-icon.png";
  const NS = "http://www.w3.org/2000/svg";
  const isAr = () => document.documentElement.lang.toLowerCase().startsWith("ar");
  const tr = (ar, en) => (isAr() ? ar : en);
  // What the assistant says inside a turn follows the language the person wrote or spoke, not the language of the page.
  let turnLanguage = null;
  const pageLanguage = () => isAr() ? "ar" : "en";
  const inLanguage = (language, ar, en) => language === "ar" ? ar : en;
  const replyIn = (ar, en) => inLanguage(turnLanguage || pageLanguage(), ar, en);
  function languageOf(text, fallback = pageLanguage()) {
    const words = text.match(/\p{Script=Arabic}+|[A-Za-z]+/gu) || [];
    const arabic = words.filter(word => /\p{Script=Arabic}/u.test(word)).length;
    return arabic * 2 === words.length
      ? (words.length ? (/\p{Script=Arabic}/u.test(words[0]) ? "ar" : "en") : fallback)
      : arabic * 2 > words.length ? "ar" : "en";
  }

  // ------------------------------------------------------------------ small helpers
  const el = (tag, props = {}, ...kids) => {
    const n = document.createElement(tag);
    for (const [k, v] of Object.entries(props)) {
      if (v === undefined || v === null || v === false) continue;
      if (k === "class") n.className = v;
      else if (k === "text") n.textContent = v;
      else if (k.startsWith("on")) n.addEventListener(k.slice(2), v);
      else n.setAttribute(k, v === true ? "" : v);
    }
    for (const kid of kids.flat(Infinity)) if (kid != null && kid !== false) n.append(kid);
    return n;
  };
  const ICONS = {
    mic: "M12 14a3.5 3.5 0 0 0 3.5-3.5v-5a3.5 3.5 0 0 0-7 0v5A3.5 3.5 0 0 0 12 14Zm6-3.5a6 6 0 0 1-12 0M12 17v3.5M8.5 20.5h7",
    close: "M6 6l12 12M18 6 6 18",
    minus: "M5 12h14",
    send: "M4 12 20 4l-4 16-4-6-8-2Zm8 2 4-6",
    keyboard: "M3 7h18v10H3zM7 11h.01M11 11h.01M15 11h.01M7 14h10",
    gear: "M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6Zm7.4-3a7.4 7.4 0 0 0-.1-1.2l2-1.6-2-3.4-2.4 1a7.5 7.5 0 0 0-2-1.2L14.5 2h-4l-.4 2.6a7.5 7.5 0 0 0-2 1.2l-2.4-1-2 3.4 2 1.6a7.4 7.4 0 0 0 0 2.4l-2 1.6 2 3.4 2.4-1a7.5 7.5 0 0 0 2 1.2l.4 2.6h4l.4-2.6a7.5 7.5 0 0 0 2-1.2l2.4 1 2-3.4-2-1.6c.1-.4.1-.8.1-1.2Z",
    spark: "M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8ZM19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8Z",
    calendar: "M6 4v3M18 4v3M4 9h16M5 6h14a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1ZM8 13h2M13 13h2M8 16h2",
    pin: "M12 21s7-6.2 7-11.5A7 7 0 0 0 5 9.5C5 14.8 12 21 12 21Zm0-8.5a3 3 0 1 0 0-6 3 3 0 0 0 0 6Z",
    access: "M12 5.5a1.6 1.6 0 1 0 0-3.2 1.6 1.6 0 0 0 0 3.2ZM8 8.5h8M12 8.5v5.5M9.5 21l2.5-7 2.5 7M6.5 15.5a6 6 0 1 0 10.7 3.4",
    building: "M4 21V5l8-2 8 2v16M4 21h16M9 8h2M13 8h2M9 12h2M13 12h2M10 21v-4h4v4",
    chev: "M9 6l6 6-6 6",
    check: "M5 12.5 10 17.5 19 7",
    qr: "M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h2v2h-2zM18 14h2v2M14 18h2v2M18 18h2v2",
    bell: "M6 17V11a6 6 0 0 1 12 0v6l1.5 2h-15ZM10 21a2 2 0 0 0 4 0",
    heart: "M12 20s-7-4.4-7-10a4 4 0 0 1 7-2.6A4 4 0 0 1 19 10c0 5.6-7 10-7 10Z",
    briefcase: "M4 8h16v11H4zM9 8V5h6v3M4 13h16",
    help: "M12 17v.01M9.5 9.5a2.5 2.5 0 1 1 3.5 2.3c-.7.4-1 .9-1 1.7M4 12a8 8 0 1 0 16 0 8 8 0 0 0-16 0Z",
    user: "M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM5 21a7 7 0 0 1 14 0",
    warn: "M12 4 3 20h18ZM12 10v5M12 17.5v.01",
  };
  const svg = (name, extra = "") => {
    const s = document.createElementNS(NS, "svg");
    s.setAttribute("viewBox", "0 0 24 24"); s.setAttribute("fill", "none"); s.setAttribute("stroke", "currentColor");
    s.setAttribute("stroke-width", "1.8"); s.setAttribute("stroke-linecap", "round"); s.setAttribute("stroke-linejoin", "round");
    s.setAttribute("aria-hidden", "true"); s.setAttribute("focusable", "false");
    const p = document.createElementNS(NS, "path"); p.setAttribute("d", ICONS[name] || ICONS.spark); s.append(p);
    if (extra) s.setAttribute("class", extra);
    return s;
  };
  const safeUrl = (u) => (typeof u === "string" && (u === "/account/forgot-password" || /^\/(?:user|visitor|org|admin)\/html\/[a-z0-9-]+\.html(?:\?[A-Za-z0-9=&._%-]*)?$/.test(u)) ? u : null);
  const loadJson = (store, key, fallback) => { try { return JSON.parse(store.getItem(key)) ?? fallback; } catch { return fallback; } };
  const saveJson = (store, key, value) => { try { store.setItem(key, JSON.stringify(value)); } catch { /* storage full or blocked */ } };

  const storedPrefs = loadJson(localStorage, PREF, {});
  const prefs = Object.assign({ speak: true, wake: false, wakeOff: true, shortcut: "Alt+W", barge: true, notify: false }, storedPrefs);
  // Existing permission/opt-out is respected. Enable the requested voice bundle once for users who already opted in.
  if (prefs.wake && !prefs.voiceBundle20261208) {
    prefs.speak = true; prefs.barge = true; prefs.voiceBundle20261208 = true;
    saveJson(localStorage, PREF, prefs);
  }
  const memory = { open: false, log: [], context: "", choice: null, listening: false, preference: {} };
  // Voice turn state machine (wusool-voice-fsm.js). It owns the life of a hands-free conversation: it ends it after
  // a stop (onSessionEnd), refuses a duplicate wake activation and a second
  // greeting, and numbers every utterance. The page asks it before starting a wake activation or a greeting.
  const vm = (() => { try { return window.WusoolVoiceFsm ? window.WusoolVoiceFsm.create({ maxEmptyListens: Infinity, sessionIdleMs: 0, onSessionEnd: endConversation, effects: { halt: (ctx) => haltOutput(ctx.type), Interrupted: () => resumeAfterBarge() } }) : null; } catch { return null; } })();
  function endConversation() {
    setConversation(false);
  }
  const vmSend = (type, turn) => { try { return vm ? vm.send(type, null, turn) : null; } catch { return null; } };
  try { if (vm && ["localhost", "127.0.0.1", "[::1]"].includes(location.hostname)) window.WusoolVoiceDebug = { waterfall: () => JSON.parse(JSON.stringify(turnLog)), report: () => ({ state: vm.state, turn: vm.turnId, rejected: vm.rejected, timeline: vm.timeline(), history: vm.history.slice(-60), micOpen: vm.micOpen, audioPlaying: vm.audioPlaying, halts: vm.halts, handsFree: vm.handsFree }),
    // Development-only hooks for the browser harness (localhost): the greeting text and a wake activation without the recogniser.
    greeting: (lang) => wakeGreetingText(lang || "ar"), wake: (lang) => activateWake({ request: "", lang: lang || "ar" }), submit: (t, v) => submit(t, !!v) }; } catch { /* storage blocked */ }
  let lastAudioEndAt = 0;
  // Per-turn waterfall (development diagnostics): every time is performance.now() (monotonic) relative to the turn's start.
  // Each spoken segment records when it was asked for, when its audio was ready, when it began and ended playing, and whether it was cancelled.
  const turnLog = []; let curTurn = null, turnCounter = 0, lastStt = null;
  const tlNew = (text) => { curTurn = { id: ++turnCounter, chars: String(text || "").length, t0: performance.now(), marks: {}, segments: [], stt: lastStt && performance.now() - lastStt.at < 15000 ? lastStt.ms : null }; turnLog.push(curTurn); if (turnLog.length > 40) turnLog.shift(); return curTurn; };
  const tlMark = (name, turn = curTurn) => { if (turn && !(name in turn.marks)) turn.marks[name] = Math.round(performance.now() - turn.t0); };
  const tlNow = (turn) => (turn ? Math.round(performance.now() - turn.t0) : null);
  // Restore conversations only from the server's account-scoped session.
  let syncTimer = 0;
  const persist = () => {
    memory.log = memory.log.slice(-40);
    clearTimeout(syncTimer);
    syncTimer = setTimeout(() => {
      const json = JSON.stringify({ open: memory.open, log: memory.log, context: memory.context, choice: memory.choice, listening: false, preference: memory.preference, prefs });
      if (json.length < 78000) api("/api/assistant/conversation", { method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ json }) }).catch(() => {});
    }, 500);
  };
  const savePrefs = () => { saveJson(localStorage, PREF, prefs); persist(); };

  // ------------------------------------------------------------------ DOM
  const root = el("div", { id: "wusool-assistant" });
  const edge = el("div", { class: "wa-edge", "aria-hidden": "true" });

  const orbParts = (small) => {
    const o = el("span", { class: "wa-orb", "aria-hidden": "true" });
    const progress = document.createElementNS(NS, "svg");
    progress.setAttribute("class", "wa-orb-progress"); progress.setAttribute("viewBox", "0 0 100 100");
    const circle = document.createElementNS(NS, "circle"); circle.setAttribute("cx", "50"); circle.setAttribute("cy", "50"); circle.setAttribute("r", "47");
    progress.append(circle);
    const check = el("span", { class: "wa-orb-check" }, svg("check"));
    check.firstChild.setAttribute("stroke", "#fff"); check.firstChild.setAttribute("stroke-width", "2.6");
    o.append(el("img", { class: "wa-orb-logo", src: LOGO, alt: "", draggable: "false" }), check, progress);
    return o;
  };

  const launcher = el("button", { class: "wa-launcher", type: "button", "aria-haspopup": "dialog", "aria-expanded": "false", "aria-controls": "wa-panel" }, orbParts());
  const panel = el("section", { class: "wa-panel", id: "wa-panel", role: "dialog", "aria-modal": "false", "aria-labelledby": "wa-title", "data-state": "idle", hidden: true });

  const closeBtn = el("button", { class: "wa-round", type: "button" }, svg("close"));
  const minBtn = el("button", { class: "wa-round", type: "button" }, svg("minus"));
  const title = el("h2", { class: "wa-title", id: "wa-title" });
  const head = el("header", { class: "wa-head" },
    closeBtn,
    el("div", { class: "wa-brand" }, el("img", { src: "/assets/branding/wusool-horizontal.png", alt: "" }), title),
    minBtn);

  const waves = (() => {
    const s = document.createElementNS(NS, "svg");
    s.setAttribute("class", "wa-waves"); s.setAttribute("viewBox", "0 0 440 220"); s.setAttribute("preserveAspectRatio", "none"); s.setAttribute("aria-hidden", "true");
    const defs = [
      ["wa-wave1", "M-20 150 C 60 60, 140 70, 220 140 S 380 200, 470 90", "rgb(94 234 212 / .55)", 26],
      ["wa-wave2", "M-20 120 C 70 190, 150 120, 230 90 S 390 40, 470 130", "rgb(52 211 153 / .4)", 16],
      ["wa-wave3", "M-20 100 C 80 40, 170 150, 250 120 S 400 90, 470 60", "rgb(255 255 255 / .85)", 10],
    ];
    for (const [cls, d, color, w] of defs) {
      const p = document.createElementNS(NS, "path");
      p.setAttribute("class", cls); p.setAttribute("d", d); p.setAttribute("stroke", color); p.setAttribute("stroke-width", String(w));
      s.append(p);
    }
    return s;
  })();

  const stageOrb = orbParts();
  const greet = el("h3", { class: "wa-greet" });
  const sub = el("p", { class: "wa-sub" });
  const stage = el("div", { class: "wa-stage" }, waves, stageOrb, el("div", {}, greet, sub));
  const log = el("div", { class: "wa-log", role: "log", "aria-live": "polite", "aria-relevant": "additions" });

  const status = el("p", { class: "wa-status", role: "status", "aria-live": "polite" });
  const bars = Array.from({ length: 31 }, (_, i) => el("i", { class: "wa-bar", style: `--i:${i};--h:.15` }));
  const waveRow = el("div", { class: "wa-wave", "aria-hidden": "true" }, bars);
  const micLive = el("span", { class: "wa-mic-live", hidden: true });
  const mic = el("button", { class: "wa-mic", type: "button", "aria-pressed": "false" }, svg("mic"), micLive);
  const voice = el("div", { class: "wa-voice" }, status, waveRow, mic);

  const chipDefs = [
    ["calendar", "Book a visit", "احجز زيارة", "بدي أحجز موعد"],
    ["pin", "Find nearby branch", "أقرب فرع", "وين أقرب فرع إلي؟"],
    ["access", "Accessibility services", "خدمات الوصول", "شو الخدمات المتوفرة؟"],
    ["calendar", "Show my bookings", "حجوزاتي", "ورجيني حجوزاتي"],
  ];
  const chips = el("div", { class: "wa-chips" }, chipDefs.map(([icon, en, ar, say]) =>
    el("button", { class: "wa-chip", type: "button", "data-say": say, "data-en": en, "data-ar": ar }, svg(icon), el("span"))));

  const input = el("input", { type: "text", maxlength: "800", enterkeyhint: "send", autocomplete: "off", dir: "auto" });
  const sendBtn = el("button", { class: "wa-icon-btn wa-send", type: "submit" }, svg("send"));
  const gearBtn = el("button", { class: "wa-icon-btn", type: "button", "aria-expanded": "false" }, svg("gear"));
  const compose = el("form", { class: "wa-compose" }, input, gearBtn, sendBtn);

  // settings sheet
  const speakBox = el("input", { type: "checkbox", id: "wa-set-speak" });
  const wakeBox = el("input", { type: "checkbox", id: "wa-set-wake" });
  const bargeBox = el("input", { type: "checkbox", id: "wa-set-barge" });
  const notifyBox = el("input", { type: "checkbox", id: "wa-set-notify" });
  const keyInput = el("input", { class: "wa-key", id: "wa-set-key", type: "text", readonly: true, "aria-describedby": "wa-set-key-help" });
  const settings = el("div", { class: "wa-settings", hidden: true, role: "group", "aria-labelledby": "wa-set-title" },
    el("h3", { id: "wa-set-title" }),
    el("label", { class: "wa-setting", for: "wa-set-speak" }, el("span", { "data-s": "speak" }), speakBox),
    el("label", { class: "wa-setting", for: "wa-set-wake" }, el("span", { "data-s": "wake" }), wakeBox),
    el("label", { class: "wa-setting", for: "wa-set-barge" }, el("span", { "data-s": "barge" }), bargeBox),
    el("label", { class: "wa-setting", for: "wa-set-notify" }, el("span", { "data-s": "notify" }), notifyBox),
    el("div", { class: "wa-setting" }, el("label", { for: "wa-set-key", "data-s": "key" }), keyInput),
    el("button", { class: "wa-btn", type: "button", "data-s": "clear" }));

  const edgeOverlay = edge;
  panel.append(head, el("div", { class: "wa-body" }, stage, log, voice, chips), compose, settings);
  root.append(launcher, panel, edgeOverlay);
  document.body.append(root);

  // ------------------------------------------------------------------ copy (language-aware)
  function labels() {
    const dir = isAr() ? "rtl" : "ltr";
    root.dir = dir;
    title.textContent = "";
    title.append(tr("مساعد وصول", "Wusool Assistant"), svg("spark"));
    greet.textContent = tr("كيف بقدر أساعدك اليوم؟", "How can I help you today?");
    sub.textContent = tr("اطلب مني أحجز زيارة، أدلك على فرع، أفحص إمكانية الوصول، أو أساعدك بالدعم.", "Ask me to book a visit, find a branch, check accessibility, or get support.");
    closeBtn.setAttribute("aria-label", tr("إغلاق المساعد", "Close assistant"));
    minBtn.setAttribute("aria-label", tr("تصغير المساعد", "Minimize assistant"));
    launcher.setAttribute("aria-label", tr("افتح مساعد وصول الذكي", "Open Wusool AI assistant"));
    input.placeholder = tr("أو اكتب طلبك هون…", "Or type your request…");
    input.setAttribute("aria-label", tr("اكتب طلبك للمساعد", "Type your request to the assistant"));
    sendBtn.setAttribute("aria-label", tr("إرسال", "Send"));
    gearBtn.setAttribute("aria-label", tr("إعدادات المساعد", "Assistant settings"));
    chips.querySelectorAll(".wa-chip").forEach((c) => { c.lastChild.textContent = isAr() ? c.dataset.ar : c.dataset.en; });
    settings.querySelector("h3").textContent = tr("إعدادات المساعد", "Assistant settings");
    settings.querySelector('[data-s="speak"]').textContent = tr("الرد بالصوت", "Speak replies");
    settings.querySelector('[data-s="barge"]').textContent = tr("مقاطعة صوتية بقول «يا وصول وقف» أثناء الكلام (اختياري؛ خدمة تعرف المتصفح قد تستخدم الإنترنت)", "Voice interruption: say Ya Wusool stop (optional; browser recognition may use the internet)");
    settings.querySelector('[data-s="notify"]').textContent = tr("تنبيه عند إشعار جديد أثناء فتح الموقع", "Alert for new notifications while the site is open");
    settings.querySelector('[data-s="wake"]').innerHTML = "";
    settings.querySelector('[data-s="wake"]').append(tr("تفعيل النداء «يا وصول» (المايك شغال دايماً)", "Always listen for “Ya Wusool”"), el("small", { text: tr("يستخدم التعرف الصوتي بالمتصفح أثناء فتح الموقع؛ قد يحتاج الإنترنت.", "Uses browser speech recognition while enabled; may require internet access.") }));
    settings.querySelector('[data-s="key"]').textContent = tr("اختصار لوحة المفاتيح", "Keyboard shortcut");
    keyInput.value = prefs.shortcut;
    keyInput.setAttribute("aria-label", tr("اختصار لوحة المفاتيح. اضغط على الحقل ثم الاختصار الجديد.", "Keyboard shortcut. Focus the field, then press the new shortcut."));
    settings.querySelector('[data-s="clear"]').textContent = tr("مسح المحادثة", "Clear conversation");
    setStatus(current.status);
    mic.setAttribute("aria-label", micLabel());
  }
  const micLabel = () => (state === "listening" ? tr("إيقاف الاستماع", "Stop listening") : tr("اضغط وتكلم", "Press and speak"));

  // ------------------------------------------------------------------ state machine
  let state = "idle";
  const current = { status: { key: "ready" } };
  const STATUS = {
    ready: () => replyIn("اضغط المايك أو اكتب طلبك", "Press the microphone or type your request"),
    listening: () => replyIn("عم بسمعك…", "Listening…"),
    processing: () => replyIn("عم أفكر…", "Thinking…"),
    speaking: () => replyIn("عم أحكي…", "Speaking…"),
    executing: () => replyIn("عم أنفّذ…", "Working on it…"),
    success: () => replyIn("تم", "Done"),
    transcribing: () => replyIn("عم أفهم كلامك…", "Understanding your voice…"),
    noSpeech: () => replyIn("ما سمعت صوت. جرّب مرة ثانية.", "I didn't hear anything. Try again."),
    speechBusy: () => replyIn("تفريغ الصوت مشغول هسا. أعد محاولة تفريغ نفس التسجيل.", "Speech recognition is busy. Retry transcribing this recording."),
    speechRetry: () => replyIn("لحظة، رح أعيد تفريغ نفس التسجيل.", "One moment, retrying this recording."),
    recordingUnreadable: () => replyIn("تعذّرت قراءة التسجيل. جرّب تسجّل مرة ثانية.", "The recording couldn't be read. Try recording again."),
    sessionEnded: () => replyIn("انتهت المحادثة. ناديني «يا وصول» أو اضغط المايك.", "Conversation ended. Say “Ya Wusool” or press the microphone."),
    holding: () => replyIn("تمام، خذ وقتك. بسمعك…", "Take your time. I'm listening…"),
    micDenied: () => replyIn("المايك مرفوض. فعّله من إعدادات المتصفح أو اكتب طلبك.", "Microphone access is blocked. Allow it in your browser settings or type instead."),
    micMissing: () => replyIn("ما لقيت مايك على هالجهاز. اكتب طلبك.", "No microphone found. Type your request instead."),
    sttDown: () => replyIn("التعرف على الصوت مش شغّال هسا. اكتب طلبك.", "Voice recognition isn't available right now. Type your request instead."),
    voiceLoading: () => replyIn("الصوت عم يحمّل، لحظات…", "The voice is loading, one moment…"),
    voiceDown: () =>tr("تعذّر تشغيل صوت مساعد وصول من خدمة بايثون.", "Couldn't play the Wusool assistant's voice from the Python service."),
    audioBlocked: () => replyIn("المتصفح مانع تشغيل الصوت. اضغط إعادة المحاولة لتسمع مساعد وصول.", "The browser blocked audio. Press Retry to hear the Wusool assistant."),
    wakeDown: () => replyIn("المتصفح ما قدر يشغّل التعرّف على نداء «يا وصول».", "The browser couldn't start recognizing “Ya Wusool”."),
    failed: () => replyIn("صار خطأ. جرّب مرة ثانية.", "Something went wrong. Try again."),
  };
  // Voice reads are idempotent (the service caches by text and drops a read whose client left), but a retry must stay bounded:
  // 503 "busy" is retried up to 3 times after the Retry-After the service names; 504 "too slow" once (the proxy already waited);
  // anything else, never. After 3 failed reads in a row the circuit opens for 20 s so a struggling service is not hammered.
  const voiceBreaker = { fails: 0, openUntil: 0 };
  async function voiceRetryDelay(r, attempt) {
    const retriable = (r.status === 503 && attempt < 2) || (r.status === 504 && attempt < 1);
    if (!retriable) {
      voiceBreaker.fails += 1;
      if (voiceBreaker.fails >= 3) voiceBreaker.openUntil = Date.now() + 20000;
      throw new Error(String(r.status));
    }
    if (Date.now() < voiceBreaker.openUntil) throw new Error("circuit-open");
    const after = parseInt(r.headers.get("Retry-After") || "", 10);
    await new Promise((resolve) => setTimeout(resolve, Math.min(4000, (Number.isFinite(after) ? after * 1000 : 750) + 250 * attempt)));
  }
  // Allow one quick retry during startup so an unavailable voice cannot hold the conversation open.
  async function voiceRequest(text, signal, mine, language) {
    for (let tries = 0; ; tries++) {
      const r = await fetch("/api/voice/speak", { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ text, language }), signal });
      if (tries >= 1 || mine !== speakSession || r.ok || r.headers.get("X-Voice-Failure") !== "unreachable") return r;
      setStatus({ key: "voiceLoading" });
      await new Promise((resolve) => setTimeout(resolve, 900));
      signal.throwIfAborted();
    }
  }
  function setStatus(s, error = false, retry = null) {
    current.status = s;
    const text = typeof s === "string" ? s : (STATUS[s.key] || STATUS.ready)();
    status.textContent = text;
    status.classList.toggle("wa-err", error);
    if (retry) status.append(el("button", { class: "wa-retry", type: "button", onclick: retry, text: tr("إعادة المحاولة", "Retry") }));
  }
  function setState(next) {
    state = next;
    panel.dataset.state = next;
    launcher.dataset.state = next;
    const active = next !== "idle";
    edge.classList.toggle("wa-on", panel.hidden === false && ["listening", "processing", "speaking", "executing"].includes(next));
    mic.setAttribute("aria-pressed", String(next === "listening"));
    mic.setAttribute("aria-label", micLabel());
    micLive.hidden = next !== "listening";
    if (!active) setLevel(0);
  }
  const rootStyle = root.style;
  function setLevel(v) {
    rootStyle.setProperty("--wa-level", v.toFixed(3));
    const t = performance.now() / 1000;
    for (let i = 0; i < bars.length; i++) {
      const centre = 1 - Math.abs(i - (bars.length - 1) / 2) / ((bars.length - 1) / 2);
      const wobble = 0.55 + 0.45 * Math.sin(t * 9 + i * 0.9);
      bars[i].style.setProperty("--h", String(Math.max(0.12, Math.min(1, 0.12 + v * 1.5 * (0.3 + 0.7 * centre) * wobble))));
    }
  }

  // ------------------------------------------------------------------ network
  let csrf = null;
  async function token() {
    if (csrf) return csrf;
    const r = await fetch("/api/auth/antiforgery", { credentials: "same-origin", cache: "no-store" });
    if (!r.ok) throw new Error("antiforgery");
    csrf = (await r.json()).requestToken;
    return csrf;
  }
  async function api(path, init = {}, retried = false) {
    const headers = Object.assign({ "X-CSRF-TOKEN": await token() }, init.headers || {});
    const r = await fetch(path, Object.assign({ credentials: "same-origin", cache: "no-store" }, init, { headers }));
    if (r.status === 400 && !retried) { csrf = null; if ((await r.clone().text()).toLowerCase().includes("antiforgery")) return api(path, init, true); }
    return r;
  }
  const postJson = (path, body) => api(path, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });

  let session = { signedIn: false, role: "", brain: true, stt: true, tts: true };
  async function loadSession() {
    try {
      const r = await fetch("/api/assistant/session", { credentials: "same-origin", cache: "no-store" });
      if (r.ok) session = await r.json();
    } catch { /* offline: keep defaults, errors show on use */ }
    mic.disabled = false;
  }

  // ------------------------------------------------------------------ conversation rendering
  function addMessage(role, text, remember = true) {
    const m = el("div", { class: `wa-msg wa-msg-${role === "user" ? "user" : role === "note" ? "note" : "ai"}`, dir: "auto", text });
    panel.classList.add("wa-chat");
    log.append(m);
    scroll();
    if (remember && role !== "note") { memory.log.push({ role, text }); persist(); }
    return m;
  }
  const scroll = () => { log.scrollTop = log.scrollHeight; };
  function addCards(cards, remember = true, language = turnLanguage || pageLanguage()) {
    if (cards?.length) panel.classList.add("wa-chat");
    for (const c of cards || []) { const n = renderCard(c, language); if (n) log.append(n); }
    scroll();
    if (remember && cards?.length) { memory.log.push({ role: "cards", language, cards: cards.filter((c) => c.type !== "confirm" && c.type !== "qr") }); persist(); }
  }

  let cardLanguage = null;
  const T = (ar, en) => inLanguage(cardLanguage || turnLanguage || pageLanguage(), ar, en);
  const statusPill = (s) => {
    const map = { confirmed: ["wa-pill-ok", T("مؤكد", "Confirmed")], pending: ["wa-pill-wait", T("بالانتظار", "Pending")], cancelled: ["wa-pill-off", T("ملغي", "Cancelled")], completed: ["wa-pill-ok", T("مكتمل", "Completed")], waitlisted: ["wa-pill-wait", T("قائمة الانتظار", "Waitlisted")] };
    const [cls, label] = map[s] || ["", s || ""];
    return el("span", { class: `wa-pill ${cls}`, text: label });
  };
  const link = (url, label, primary = false) => safeUrl(url) ? el("a", { class: `wa-btn${primary ? " wa-btn-primary" : ""}`, href: url, text: label }) : null;
  const nameOf = (o, en, ar) => T(o[ar] || o[en], o[en + "En"] || o[en]);

  function row(icon, main, subText, trailing) {
    return el("div", { class: "wa-row" }, el("span", { class: "wa-row-icon" }, svg(icon)), el("div", {}, el("b", { dir: "auto", text: main }), subText ? el("span", { dir: "auto", text: subText }) : null), trailing || el("span"));
  }

  function renderCard(c, language = turnLanguage || pageLanguage()) {
    const previous = cardLanguage;
    cardLanguage = language;
    try {
      const node = buildCard(c, language);
      if (node) { node.lang = language; node.dir = language === "ar" ? "rtl" : "ltr"; }
      return node;
    } finally { cardLanguage = previous; }
  }
  function buildCard(c, language) {
    switch (c.type) {
      case "places": return card(T("الأماكن", "Places"), "pin", c.items.map((p) => {
        const km = p.distanceKm != null ? ` · ${p.distanceKm} ${T("كم", "km")}` : "";
        const buttons = el("div", { class: "wa-actions" },
          link(p.detailsUrl, T("التفاصيل", "Details")), link(p.planUrl, T("احجز", "Book"), true),
          p.latitude != null ? el("button", { class: "wa-btn", type: "button", onclick: () => openDirections(p.latitude, p.longitude), text: T("الاتجاهات", "Directions") }) : null);
        const wrap = el("div", { class: "wa-row", style: "grid-template-columns:auto 1fr" }, el("span", { class: "wa-row-icon" }, svg("building")),
          el("div", {}, el("b", { dir: "auto", text: `${p.organization} — ${p.name}` }), el("span", { dir: "auto", text: `${p.city || ""}${km}${p.score != null ? ` · ${T("إمكانية الوصول", "Accessibility")} ${Math.round(p.score)}%` : ""}` }),
            p.facilities?.length ? el("div", { class: "wa-chipset" }, p.facilities.slice(0, 4).map((f) => el("span", { class: "wa-pill", text: f.replace(/[-_]/g, " ") }))) : null, buttons));
        return wrap;
      }));
      case "services": return card(T("الخدمات", "Services"), "access", c.items.length ? c.items.map((s) =>
        el("div", { class: "wa-row", style: "grid-template-columns:auto 1fr" }, el("span", { class: "wa-row-icon" }, svg("access")),
          el("div", {}, el("b", { dir: "auto", text: s.name }), el("span", { dir: "auto", text: [s.organization, s.branch].filter(Boolean).join(" — ") }),
            el("div", { class: "wa-actions" }, link(s.planUrl, T("احجز", "Book"), true), s.branchId ? el("button", { class: "wa-btn", type: "button", text: T("أوقات متاحة", "Free times"), onclick: () => submit(T(`شو الأوقات المتاحة بـ ${s.branch} لخدمة ${s.name}؟`, `What times are free at ${s.branch} for ${s.name}?`)) }) : null)))) : [el("span", { text: T("ما في خدمات منشورة لهالفرع.", "This branch has no published services.") })]);
      case "bookings": return card(c.staff ? T("حجوزات الزوار", "Visitor bookings") : T("حجوزاتي", "My bookings"), "calendar", c.items.length ? c.items.map((b) =>
        row("calendar", `${(isAr() ? b.place : (b.placeEn || b.place))}`, `${b.date} · ${b.time} · ${(isAr() ? b.service : (b.serviceEn || b.service)) || ""}${b.visitor ? " · " + b.visitor : ""}`,
          el("div", {}, statusPill(b.status), link(b.url, T("فتح", "Open"))))) : [el("span", { text: T("ما في حجوزات.", "No bookings.") })]);
      case "slots": {
        const bound = memory.choice;
        const slots = Array.isArray(c.slots) ? c.slots.slice(0, 12) : [];
        return card(`${c.place} · ${c.date}`, "calendar", slots.length ? [
          el("div", { class: "wa-slots" }, slots.map((t, i) => el("button", { class: "wa-slot", type: "button", text: t, disabled: !bound, onclick: () => {
            if (!bound || bound !== memory.choice) { addMessage("note", inLanguage(language, "هاي قائمة قديمة. افحص المواعيد من جديد.", "This list is stale. Check availability again."), false); return; }
            void submit(inLanguage(language, `الخيار ${i+1}`, `option ${i+1}`));
          } }))),
          c.slots.length > 12 ? el("p", { text: T("معروض أول 12 موعد. افتح صفحة الحجز للمواعيد الأخرى.", "First 12 slots shown. Open the booking page for more.") }) : null,
          c.slots.length > 12 && !c.rescheduleOf && /^[0-9a-f-]{36}$/i.test(c.branchId || "") ? link(`/user/html/plan-visit.html?placeId=${c.branchId}`, T("صفحة الحجز", "Booking page")) : null
        ] : [el("span", { text: T("ما في أوقات متاحة بهاليوم.", "No free times on this day.") })]);
      }
      case "confirm": return confirmCard(c, language);
      case "history": return historyCard(c);
      case "result": return el("div", { class: "wa-card wa-card-result" }, el("div", { class: "wa-result" },
        el("span", { class: `wa-result-icon${c.ok ? "" : " wa-fail"}` }, svg(c.ok ? "check" : "warn")),
        el("div", {}, el("h4", { dir: "auto", text: c.title }), c.detail && !c.booking ? el("p", { class: "wa-card-detail", dir: "auto", text: c.detail }) : null)),
        c.booking ? bookingFacts(c.booking) : null, c.url ? el("div", { class: "wa-actions" }, link(c.url, T("فتح التفاصيل", "Open details"), true)) : null);
      case "qr": return qrCard(c);
      case "navigation": return card(T("الطريق للفرع", "Getting there"), "pin", [el("dl", { class: "wa-dl" },
        el("dt", { text: T("الفرع", "Branch") }), el("dd", { dir: "auto", text: `${c.organization} — ${c.name}` }),
        el("dt", { text: T("العنوان", "Address") }), el("dd", { dir: "auto", text: [c.address, c.city].filter(Boolean).join("، ") }),
        c.distanceKm != null ? [el("dt", { text: T("المسافة", "Distance") }), el("dd", { text: `${c.distanceKm} ${T("كم", "km")}` })] : null),
        el("div", { class: "wa-actions" }, el("button", { class: "wa-btn wa-btn-primary", type: "button", text: T("افتح الاتجاهات", "Open directions"), onclick: () => openDirections(c.latitude, c.longitude) }))]);
      case "hours": return hoursCard(c);
      case "tracking": return card(T("متابعة الزيارة", "Visit tracking"), "pin", [bookingFacts(c.booking),
        c.queue ? el("dl", { class: "wa-dl" }, el("dt", { text: T("رقمك بالدور", "Queue number") }), el("dd", { text: String(c.queue.number ?? "") }),
          c.queue.position != null ? [el("dt", { text: T("ترتيبك", "Position") }), el("dd", { text: String(c.queue.position) })] : null) : null,
        el("div", { class: "wa-actions" }, link(c.url, T("فتح المتابعة", "Open tracking"), true))]);
      case "jobs": return card(T("الوظائف", "Jobs"), "briefcase", c.items.length ? c.items.map((j) => row("briefcase", j.title || j.name || T("وظيفة", "Vacancy"), [j.organizationName || j.organization, j.city || j.location, j.closingDate ? `${T("آخر موعد", "Closes")} ${String(j.closingDate).slice(0, 10)}` : ""].filter(Boolean).join(" · "))).concat([el("div", { class: "wa-actions" }, link(c.url, T("كل الوظائف", "All jobs"), true))]) : [el("span", { text: T("ما في وظائف مفتوحة حالياً.", "No open vacancies right now.") })]);
      case "applications": return card(T("طلبات التوظيف", "Job applications"), "briefcase", c.items.length ? c.items.map((a) => row("briefcase", a.title || a.vacancyTitle || T("طلب", "Application"), [a.status, a.organizationName].filter(Boolean).join(" · "))).concat([el("div", { class: "wa-actions" }, link(c.url, T("فتح", "Open")))]) : [el("span", { text: T("ما قدمت على أي وظيفة.", "No applications yet.") })]);
      case "notifications": return card(T("الإشعارات", "Notifications"), "bell", c.items.length ? c.items.map((n) => row("bell", n.title, n.message)).concat([el("div", { class: "wa-actions" }, link(c.url, T("كل الإشعارات", "All notifications")))]) : [el("span", { text: T("ما في إشعارات.", "No notifications.") })]);
      case "support": return card(T("طلبات الدعم", "Support requests"), "help", c.items.length ? c.items.map((s) => row("help", s.subject, String(s.at || "").slice(0, 10), statusPill(s.status))).concat([el("div", { class: "wa-actions" }, link(c.url, T("المساعدة والدعم", "Help & Support")))]) : [el("span", { text: T("ما في طلبات دعم.", "No support requests.") })]);
      case "organization": return card(c.organization || T("المنظمة", "Organization"), "building", [el("dl", { class: "wa-dl" },
        el("dt", { text: T("الدور", "Role") }), el("dd", { text: c.role || "" }), el("dt", { text: T("الفروع", "Branches") }), el("dd", { dir: "auto", text: (c.branches || []).join("، ") })),
        el("div", { class: "wa-actions" }, link(c.url, T("إدارة الفروع", "Manage branches"), true))]);
      case "signIn": return card(T("سجّل دخولك أولاً", "Sign in first"), "user", [el("span", { text: T("هاي الميزة تحتاج حساب.", "This feature needs an account.") }), el("div", { class: "wa-actions" }, link(c.url, T("تسجيل الدخول", "Sign in"), true))]);
      case "location": return card(T("الموقع", "Location"), "pin", [el("span", { text: T("لأدلك على أقرب فرع، بحتاج أعرف موقعك.", "To find the nearest branch I need your location.") }),
        el("div", { class: "wa-actions" }, el("button", { class: "wa-btn wa-btn-primary", type: "button", text: T("شارك موقعي", "Share my location"), onclick: shareLocation }))]);
      default: return null;
    }
  }
  function card(title, icon, children) {
    return el("div", { class: "wa-card" }, el("h4", {}, svg(icon), title), ...children);
  }
  function bookingFacts(b) {
    return el("dl", { class: "wa-dl wa-facts" },
      el("dt", { text: T("الفرع", "Branch") }), el("dd", { dir: "auto", text: nameOf(b, "place", "place") }),
      el("dt", { text: T("الموعد", "When") }), el("dd", {}, el("bdi", { dir: "ltr", text: `${b.date} · ${b.time}` })),
      el("dt", { text: T("الحالة", "Status") }), el("dd", {}, statusPill(b.status)),
      el("dt", { text: T("رقم الحجز", "Reference") }), el("dd", {}, el("bdi", { class: "wa-reference", dir: "ltr", text: b.reference })));
  }
  function hoursCard(c) {
    const days = T(["الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"], ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"]);
    const hm = (m) => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;
    if (!c.hours?.configured || !c.hours.week) return card(c.place, "calendar", [el("span", { text: T("ما في ساعات دوام منشورة.", "No opening hours are published.") })]);
    return card(`${c.place} — ${T("ساعات الدوام", "Opening hours")}`, "calendar", [el("dl", { class: "wa-dl" }, c.hours.week.map((d) => [
      el("dt", { text: days[(d.day ?? d.Day) % 7] }),
      el("dd", { text: d.isOpen ?? d.IsOpen ? (d.periods || []).map((p) => `${hm(p.openMinute)}–${hm(p.closeMinute)}`).join("، ") : T("مغلق", "Closed") })]))]);
  }
  function qrCard(c) {
    const box = el("div", { class: "wa-qr" });
    const holder = el("div");
    const description = T("رمز QR للزيارة", "Visit QR code");
    const unavailable = T("تعذّر رسم الرمز. افتح الحجز لعرضه.", "Couldn't draw the code. Open the booking to see it.");
    const draw = () => {
      try {
        const q = window.qrcode(0, "M"); q.addData(c.payload); q.make();
        holder.innerHTML = q.createSvgTag({ cellSize: 4, margin: 0, scalable: true });
        holder.firstChild?.setAttribute("role", "img"); holder.firstChild?.setAttribute("aria-label", description);
      } catch { holder.replaceChildren(el("span", { text: unavailable })); }
    };
    if (typeof window.qrcode === "function") draw();
    else { const s = el("script", { src: "/assets/vendor/qrcode.js" }); s.onload = draw; s.onerror = draw; document.head.append(s); }
    box.append(holder);
    box.append(el("b", { text: c.reference }), el("span", { dir: "auto", text: `${c.place} · ${c.date} · ${c.time}` }));
    return el("div", { class: "wa-card" }, el("h4", {}, svg("qr"), T("رمز الدخول", "QR pass")), box);
  }
  function confirmCard(c, cardLocale) {
    const yes = el("button", { class: `wa-btn ${c.danger ? "wa-btn-danger" : "wa-btn-primary"}`, type: "button", text: T("تأكيد", "Confirm") });
    const no = el("button", { class: "wa-btn", type: "button", text: T("إلغاء", "Cancel") });
    const wrap = el("div", { class: `wa-card wa-card-confirm${c.danger ? " wa-card-danger" : ""}`, role: "group", "aria-label": c.title },
      el("h4", {}, svg(c.danger ? "warn" : "check"), c.title),
      el("dl", { class: "wa-dl wa-facts" }, c.lines.flatMap(l => [el("dt", { text: l.label }), el("dd", {}, el("bdi", { dir: "auto", text: l.value }))])),
      el("div", { class: "wa-actions" }, yes, no));
    const cancel = (viaVoice = false, language = cardLocale) => {
      if (voiceBooking?.token === c.token) voiceBooking = null;
      const reply = inLanguage(language, "تم إلغاء الطلب.", "Request cancelled.");
      wrap.replaceWith(el("div", { class: "wa-msg wa-msg-note", dir: "auto", text: reply }));
      if (viaVoice) return speakVoiceReply(reply, true, language);
      say(reply, false);
    };
    const confirm = async (viaVoice = false, language = cardLocale) => {
      if (yes.disabled) return;
      yes.disabled = no.disabled = true;
      setState("executing"); setStatus({ key: "executing" });
      try {
        const r = await postJson("/api/assistant/confirm", { token: c.token, language });
        if (r.status === 401 || r.status === 403) throw Object.assign(new Error("auth"), { auth: true });
        if (!r.ok) throw new Error(String(r.status));
        const data = await r.json();
        memory.choice = data.choice || null;
        if (voiceBooking?.token === c.token) voiceBooking = null;
        wrap.replaceWith(...(data.cards || []).map(card => renderCard(card, language)).filter(Boolean));
        addMessage("ai", data.reply);
        if (data.ok) { flashSuccess(); } else { setState("error"); setStatus(data.reply, true); setTimeout(() => setState("idle"), 2500); }
        if (viaVoice) await speakVoiceReply(data.reply, true, language);
        else speak(data.reply, false, undefined, language);
      } catch (e) {
        yes.disabled = no.disabled = false;
        setState("error"); setStatus(e.auth ? T("سجّل دخولك لتكمل.", "Sign in to continue.") : STATUS.failed(), true, () => yes.click());
        if (viaVoice) await speakVoiceReply(e.auth
          ? inLanguage(language, "سجّل دخولك عشان تكمّل.", "Sign in to continue.")
          : inLanguage(language, "ما قدرت أتأكد من نتيجة العملية. راجع حجوزاتك.", "I couldn't verify the result. Check your bookings."), true, language);
      }
    };
    if (voiceBooking && voiceBooking.token === c.token) Object.assign(voiceBooking, { confirm, cancel });
    yes.addEventListener("click", () => { void confirm(); });
    no.addEventListener("click", () => { void cancel(); });
    return wrap;
  }
  function flashSuccess() {
    setState("success"); setStatus({ key: "success" });
    setTimeout(() => { if (state === "success") { setState("idle"); setStatus({ key: "ready" }); } }, 2200);
  }

  // ------------------------------------------------------------------ client actions
  function openDirections(lat, lng) {
    if (lat == null || lng == null) return;
    const url = `https://www.google.com/maps/dir/?api=1&destination=${encodeURIComponent(lat)},${encodeURIComponent(lng)}&travelmode=driving`;
    window.open(url, "_blank", "noopener,noreferrer");
  }
  function shareLocation() {
    if (!navigator.geolocation) { addMessage("ai", replyIn("المتصفح ما بيدعم تحديد الموقع.", "This browser can't share location.")); return; }
    const voice = memory.listening;
    const previous = memory.log.findLast(message => message.role === "user");
    const arabic = previous ? /[\u0600-\u06FF]/.test(previous.text) : isAr();
    navigator.geolocation.getCurrentPosition((p) => {
      place = { latitude: p.coords.latitude, longitude: p.coords.longitude };
      submit(arabic ? "شاركت موقعي. كمّل طلب أقرب فرع." : "I shared my location. Continue finding the nearest branch.", voice);
    },
      () => addMessage("ai", replyIn("ما قدرت أحدد موقعك. اسمح للمتصفح بالموقع أو قلّي المدينة.", "I couldn't get your location. Allow location access or tell me the city.")), { enableHighAccuracy: false, timeout: 10000, maximumAge: 300000 });
  }
  let place = null;

  function historyCard(c) {
    const names = { ok: T("تمت", "worked"), failed: T("فشلت", "failed"), not_permitted: T("غير مسموحة", "not permitted"), sign_in_required: T("تحتاج دخول", "needs sign-in"), confirmation_used: T("مستخدمة سابقاً", "already used") };
    return card(T("آخر عملياتي معك", "Recent assistant activity"), "check", c.items?.length ? c.items.map((h) =>
      row("check", (h.kind === "confirm" ? T("تأكيد عملية", "Confirmed action") : (h.tool || "").replace(/_/g, " ")), `${new Date(h.at).toLocaleString(isAr() ? "ar-JO" : "en-GB")} · ${names[h.outcome] || h.outcome || ""}`))
      : [el("span", { text: T("ما في عمليات مسجّلة بعد.", "No recorded activity yet.") })]);
  }

  // Undo stack: only things the assistant changed on this page (settings and typed form values).
  const undoStack = [];
  function setTheme(mode) {
    const select = document.getElementById("wusoolThemePreference");
    if (select) { select.value = mode; select.dispatchEvent(new Event("change", { bubbles: true })); }
    else document.documentElement.setAttribute("data-wusool-color-mode", mode === "dark" ? "dark" : "light");
  }
  function a11yState() {
    const root = document.documentElement;
    return { size: root.style.fontSize, classes: ["contrast", "motion", "focus"].filter((k) => root.classList.contains(`a11y-${k}`)) };
  }
  function restoreA11y(prev) {
    const root = document.documentElement;
    root.style.fontSize = prev.size;
    ["contrast", "motion", "focus"].forEach((k) => root.classList.toggle(`a11y-${k}`, prev.classes.includes(k)));
  }
  function undoLast() {
    const entry = undoStack.pop();
    if (!entry) { addMessage("ai", replyIn("ما في إشي أتراجع عنه هون.", "There is nothing to undo here.")); return; }
    entry();
    addMessage("ai", replyIn("تم التراجع.", "Undone."));
  }

  // Looks up a visible element by its text/label. Matching is exact-then-contains, never by instructions in the page.
  function visible(el) {
    if (!el || el.closest("#wusool-assistant,[hidden],[aria-hidden=true]")) return false;
    const r = el.getBoundingClientRect();
    return r.width > 0 && r.height > 0 && getComputedStyle(el).visibility !== "hidden";
  }
  function findByText(text, selector) {
    const needle = text.trim().toLowerCase();
    const candidates = [...document.querySelectorAll(selector)].filter(visible);
    const label = (el) => (el.getAttribute("aria-label") || [...(el.labels || [])].map(l => l.innerText).join(" ") || el.innerText || el.placeholder || "").replace(/\s+/g, " ").trim().toLowerCase();
    if (!needle) return null;
    const exact = candidates.filter(n => label(n) === needle);
    if (exact.length === 1) return exact[0];
    if (exact.length > 1) return null;
    const partial = candidates.filter(n => label(n).includes(needle));
    return partial.length === 1 ? partial[0] : null;
  }
  function highlight(text) {
    const el = findByText(text, "a,button,h1,h2,h3,label,input,select,textarea,[role=button],[role=link],[role=tab],summary");
    if (!el) { addMessage("ai", replyIn(`ما لقيت "${text}" على هالصفحة.`, `I couldn't find "${text}" on this page.`)); return; }
    el.scrollIntoView({ behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "center" });
    el.classList.add("wusool-assistant-pointer");
    setTimeout(() => el.classList.remove("wusool-assistant-pointer"), 5000);
  }
  // Fields the assistant must never type into, whatever the user dictated.
  const PROTECTED = /pass|otp|verification|one-time|cvv|cvc|card|iban|pin\b|secret|token|national|ssn|كلمة|رمز|بطاقة|رقم وطني/i;
  function fillField(label, value) {
    // No model-invented form value. The user must have explicitly supplied it in this turn.
    const last = memory.log.findLast(m => m.role === "user")?.text || "";
    if (typeof value !== "string" || !value.trim() || !last.includes(value)) {
      addMessage("ai", replyIn("احكيلي قيمة الحقل بشكل صريح أولاً.", "Please dictate the exact field value first.")); return;
    }
    const el = findByText(label, "input,textarea,select");
    if (!el) { addMessage("ai", replyIn(`ما لقيت حقل "${label}" على هالصفحة.`, `I couldn't find a field called "${label}" on this page.`)); return; }
    const meta = [el.type, el.name, el.id, el.autocomplete, el.getAttribute("aria-label"), el.placeholder, [...(el.labels || [])].map(l => l.innerText).join(" ")].join(" ");
    if (["password", "hidden", "file", "checkbox", "radio", "submit", "button"].includes(el.type) || PROTECTED.test(meta) || el.readOnly || el.disabled) {
      addMessage("ai", replyIn("هاد الحقل محمي أو ما بينكتب فيه. عبّيه بنفسك.", "That field is protected or read-only, so please fill it yourself."));
      return;
    }
    const before = el.value;
    if (el.tagName === "SELECT") {
      const option = [...el.options].find((o) => o.text.trim().toLowerCase() === value.trim().toLowerCase() || o.value === value);
      if (!option) { addMessage("ai", replyIn("ما لقيت هالخيار بالقائمة.", "That option isn't in the list.")); return; }
      el.value = option.value;
    } else el.value = value;
    el.dispatchEvent(new Event("input", { bubbles: true })); el.dispatchEvent(new Event("change", { bubbles: true }));
    el.classList.add("wusool-assistant-pointer"); setTimeout(() => el.classList.remove("wusool-assistant-pointer"), 3000);
    undoStack.push(() => { el.value = before; el.dispatchEvent(new Event("input", { bubbles: true })); el.dispatchEvent(new Event("change", { bubbles: true })); });
    addMessage("ai", replyIn("عبّيته. راجعه وبعدين أرسل النموذج بنفسك.", "Filled it in. Review it, then submit the form yourself."));
  }
  // Short outline of what is on screen, sent as untrusted context so the assistant can name elements.
  function pageOutline() {
    const bits = [`title: ${document.title}`];
    const take = (sel, label, max) => {
      const seen = new Set();
      for (const el of document.querySelectorAll(sel)) {
        if (!visible(el) || root.contains(el) || PROTECTED.test([el.type,el.name,el.id,el.autocomplete,el.getAttribute("aria-label"),el.placeholder].join(" "))) continue;
        const t = (el.getAttribute("aria-label") || (el.matches("input,textarea,select") ? el.placeholder : el.innerText) || "").replace(/\s+/g, " ").trim().slice(0, 50);
        if (t && !seen.has(t) && seen.size < max) seen.add(t);
      }
      if (seen.size) bits.push(`${label}: ${[...seen].join(" | ")}`);
    };
    take("h1,h2", "headings", 6); take("button,[role=button]", "buttons", 10); take("a[href]", "links", 10); take("input:not([type=hidden]):not([type=password]),select,textarea", "fields", 10);
    return bits.join("\n").slice(0, 1100);
  }

  // Only explicit navigation + one authorized open_page result. Never auto-confirm a mutation.
  function explicitNavigation(text, data, session) {
    if (!session.signedIn || session.role !== "User" || data.mode !== "ai" || data.awaitingConfirmation || (data.actions || []).length || data.cards?.length !== 1) return null;
    const t = canonicalV3(text);
    if (!/^(?:(?:يا وصول|لو سمحت|بدي|اريد ان|اريد|ممكن) )*(?:انقلني|تنقلني|وديني|خذني|افتح|انتقل|رجعني|navigate|open|go to) /.test(t)) return null;
    const c = data.cards[0];
    if (c.type !== "result" || c.ok !== true || !["افتح الصفحة", "Open the page"].includes(c.title)) return null;
    const u = safeUrl(c.url);
    return u && /^\/user\/html\/[a-z0-9-]+\.html$/.test(u) ? u : null;
  }
  async function navigateWithHistory(url) {
    const signal = controller?.signal;
    clearTimeout(syncTimer);
    const json = JSON.stringify({open:memory.open, log:memory.log.slice(-40), context:memory.context, choice:memory.choice, listening:false, preference:memory.preference, prefs});
    if (json.length < 78000) {
      try { await Promise.race([api("/api/assistant/conversation",{method:"PUT",headers:{"Content-Type":"application/json"},body:JSON.stringify({json}),keepalive:true}),new Promise(r=>setTimeout(r,700))]); } catch { /* best effort continuity */ }
    }
    if (!signal?.aborted && !panel.hidden) location.assign(url);
  }
  function runAction(a) {
    switch (a.type) {
      case "navigate": { const u = safeUrl(a.url); if (u) setTimeout(() => { location.href = u; }, 700); break; }
      case "theme": {
        const previous = document.getElementById("wusoolThemePreference")?.value || document.documentElement.getAttribute("data-wusool-color-mode") || "light";
        setTheme(a.mode);
        undoStack.push(() => setTheme(previous));
        break;
      }
      case "language": { const previous = isAr() ? "ar" : "en"; window.WusoolPreferences?.setLanguage(a.value); undoStack.push(() => window.WusoolPreferences?.setLanguage(previous)); break; }
      case "textSize": case "a11y": { const previous = a11yState(); applyA11y(a); undoStack.push(() => restoreA11y(previous)); break; }
      case "highlight": highlight(a.text); break;
      case "fillField": fillField(a.label, a.value); break;
      case "undo": undoLast(); break;
      case "readPage": readPage(); break;
      case "directions": break; // the card carries the button; opening a tab unprompted would be blocked
      default: break;
    }
  }
  function applyA11y(a) {
    const root = document.documentElement;
    const s = a.settings;
    if (a.size || s?.size) root.style.fontSize = { normal: "16px", large: "18px", xlarge: "20px" }[a.size || s.size] || "16px";
    const set = (key, v) => { if (typeof v === "boolean") root.classList.toggle(`a11y-${key}`, v); };
    set("contrast", s ? s.contrast : a.contrast); set("motion", s ? s.motion : a.reduce_motion ?? a.motion); set("focus", s ? s.focus : a.focus);
  }
  function readPage() {
    const main = document.querySelector("main, [role=main], .page, body");
    // Only actually rendered, non-interactive text. No input values, hidden DOM or password fields.
    const walker = document.createTreeWalker(main, NodeFilter.SHOW_TEXT);
    const bits = [];
    let length = 0;
    for (let node = walker.nextNode(); node && length < 1400; node = walker.nextNode()) {
      const parent = node.parentElement;
      if (!parent || !visible(parent) || parent.closest("script,style,nav,input,textarea,select,option,[contenteditable],#wusool-assistant")) continue;
      const t = node.textContent.trim();
      if (t) { bits.push(t); length += t.length + 1; }
    }
    const text = bits.join(" ").replace(/\s+/g, " ").trim().slice(0, 1400);
    if (!text) { say(T("ما لقيت نص أقرأه بهالصفحة.", "I couldn't find any text to read on this page.")); return; }
    say(text, true);
  }

  // ------------------------------------------------------------------ talking to the assistant
  let busy = false, controller = null, voiceBooking = null, turnSeq = 0, pendingText = "";
  const HOLD_COMMAND = /^(?:(?:يا وصول|hey wusool) )?(?:استنى شوي|استنى|دقيقه|دقيقة|لحظه|لحظة|ثواني|اسمعني|wait|hold on|one moment|just a moment|give me a moment|listen)(?: لو سمحت| please)?$/i;
  const REPEAT_COMMAND = /^(?:(?:يا وصول|hey wusool) )?(?:عيد الجواب|عيد جوابك|عيد كلامك|عيد اللي حكيته|عيد|شو حكيت|شو قلت|شو حكيتلي|repeat(?: that)?|say that again|what did you say)(?: لو سمحت| please)?$/i;
  // The one way the assistant is silenced. The state machine calls it for STOP, CANCEL, BARGE_IN and for a new request that
  // replaces the one in flight: stale inference is aborted (its late reply is dropped by the turn number), the speech request
  // and every queued clip are dropped, playback stops, and nothing the old turn started can speak after this.
  let activeLive = null;
  function haltOutput(reason) {
    turnSeq++; try { controller?.abort(); } catch { /* already finished */ } controller = null; busy = false; pendingText = "";
    try { activeLive?.cancel(); } catch { /* nothing queued */ } activeLive = null;
    try { visionAbort?.abort(); } catch { /* none */ }
    stopSpeaking();
    // A pending spoken booking confirmation (voiceBooking) is kept: interrupting the reading of a card never cancels or confirms it.
    console.info("[Wusool voice] halt", reason);
  }
  // After a barge-in the person is already talking: open the capture at once, reusing the stream the detector holds.
  function resumeAfterBarge() { stopBargeMic(true); if (memory.listening) void startListening(); }
  // May the page open the microphone by itself (after a reply, a greeting, a hold)? The machine decides.
  const canResume = () => memory.listening && !panel.hidden && !document.hidden && !starting && (vm ? (vm.mayOpenMic() && !vm.micOpen) : !busy);
  async function submit(text, viaVoice = false) {
    text = (text || "").trim();
    if (!text) return;
    if (isStopCommand(text)) {
      vmSend("STOP");
      controller?.abort(); visionAbort?.abort();
      setConversation(false); stopSpeaking(); stopWake();
      if (recorder && recorder.state !== "inactive") stopListening(true);
      heldText = ""; holds = 0; voiceBooking = null;
      input.value = ""; setState("idle"); setStatus({key:"ready"});
      const spokenStop = stopCommandText(text);
      if (/^(?:طفي المايك|اطفئ المايك|turn off microphone)$/.test(spokenStop)) { prefs.wake=false; prefs.wakeOff=true; wakeBox.checked=false; savePrefs(); }
      else if (viaVoice && END_CONVERSATION.test(spokenStop)) {
        // A natural ending: a short goodbye (spoken and written), then the wake word listens again. "Stop" stays silent.
        const bye = /[\u0600-\u06FF]/.test(text) ? "على راحتك، ناديني متى ما بدك." : "Okay, call me whenever you need me.";
        addMessage("ai", bye); void speak(bye, true);
      } else scheduleWake(600);
      return;
    }
    if (busy) {
      if (text === pendingText) return; // the same words twice are one request
      turnSeq++; controller?.abort(); controller = null; busy = false;
    }
    const latest = memory.log.at(-1);
    const nearest = latest?.role === "cards" && latest.cards.find(c => c.type === "places")
      ?.items?.find(item => Number.isFinite(item.distanceKm));
    const accepted = text.replace(/[\u064B-\u065F\u0670]/g, "").replace(/[.!؟?،]+$/g, "").trim();
    const offeredBooking = /حجز|\bbook\w*\b/i.test(memory.log.findLast(message => message.role === "ai")?.text || "");
    const acceptsNearest = /^(?:[آأا]ه|نعم|[اأ]كيد|تمام|موافق|(?:احجز(?:لي)?|[آأا]ه بدي [اأ]حجز) (?:في |ب)?(?:هذا|هاض|هاد) الفرع|yes|yes please|book (?:at )?this branch)$/i.test(accepted);
    let requestText = offeredBooking && acceptsNearest && nearest && /^[\da-f-]{36}$/i.test(nearest.id)
      ? `${text}\n[Wusool selected nearby branch: ${nearest.id}]`
      : text;
    const language = languageOf(text, turnLanguage || pageLanguage());
    turnLanguage = language;
    if (viaVoice) {
      const command = text.replace(/[\u064B-\u065F\u0670]/g, "").replace(/[.!؟?،]+$/g, "").trim();
      // "Wait a moment": say nothing, keep listening, and be patient with the silence that follows.
      if (HOLD_COMMAND.test(command)) {
        patientUntil = performance.now() + 40000;
        vmSend("RESPONSE_DONE");
        setState("idle"); setStatus({ key: "holding" });
        await startListening();
        return;
      }
      // "Say that again": the last answer is read again, exactly as it was written. Nothing is asked of the model.
      if (REPEAT_COMMAND.test(command)) {
        const last = memory.log.findLast(message => message.role === "ai" && message.text)?.text;
        if (!last) { vmSend("RESPONSE_DONE"); setState("idle"); setStatus({ key: "holding" }); await startListening(); return; }
        addMessage("user", text);
        const again = async () => { if (canResume()) await startListening(); };
        await speak(last, true, again);
        return;
      }
      if (voiceBooking) {
        if (/^(?:[أا]كد الحجز|[أا]كد حجز الزيارة|confirm booking)$/i.test(command)) {
          addMessage("user", text);
          await voiceBooking.confirm(true, language);
          return;
        }
        if (/^(?:الغي الحجز|ألغي الحجز|إلغي الحجز|إلغاء|الغاء|cancel|cancel booking)$/i.test(command)) {
          await voiceBooking.cancel(true, language);
          return;
        }
        voiceBooking = null;
      }
    } else {
      voiceBooking = null;
    }
    vmSend("SUBMIT");   // the machine halts whatever is running and numbers the new turn
    openPanel();
    if (viaVoice) { stopWake(); setConversation(true); } else stopWake();
    stopSpeaking();
    log.querySelectorAll(".wa-card-confirm").forEach(n => n.replaceWith(el("div", { class: "wa-msg wa-msg-note", text: T("التأكيد السابق انتهى بهالطلب الجديد.", "Previous confirmation superseded by the new request.") })));
    addMessage("user", text);
    if (await localIntelligence(text, viaVoice, language)) { input.value = ""; return; }
    if (session.signedIn && session.role === "User" && /حسب تفضيلاتي|according to my preferences/i.test(text)) {
      const pref = memory.preference;
      const hint = [pref.period === "afternoon" ? "prefers afternoon" : pref.period === "morning" ? "prefers morning" : "", pref.assistance === "yes" ? "usually wants assistance" : pref.assistance === "no" ? "usually prefers no assistance" : ""].filter(Boolean).join(", ");
      if (hint) requestText += "\n[Explicit session preferences, confirm booking type: " + hint + "]";
    }
    input.value = "";
    busy = true; pendingText = text;
    const tl = tlNew(text);
    setState("processing"); setStatus({ key: "processing" });
    const mine = ++turnSeq, own = controller = new AbortController();
    let live = null, liveMsg = null;  // speech that began while the model was still writing the reply
    try {
      const history = memory.log.filter((m) => m.role === "user" || m.role === "ai").slice(-13, -1).map((m) => ({ role: m.role === "ai" ? "assistant" : "user", content: m.text }));
      const turnStartedAt = performance.now();
      const r = await api((viaVoice || prefs.speak) ? "/api/assistant/turn/stream" : "/api/assistant/turn", { method: "POST", headers: { "Content-Type": "application/json" }, signal: own.signal,
        body: JSON.stringify({ text: requestText, language, history, memory: memory.context, choice: memory.choice, page: location.pathname + location.search, location: place, pageContext: pageOutline() }) });
      if (r.status === 429) throw Object.assign(new Error("rate"), { rate: true });
      if (!r.ok) throw new Error(String(r.status));
      let planned = false;
      const markPlanned = () => { if (!planned) { planned = true; vmSend("PLANNED"); } };
      const data = /ndjson/i.test(r.headers.get("content-type") || "")
        ? await readTurnStream(r, (sentence) => {
          if (mine !== turnSeq || own.signal.aborted || panel.hidden) return;
          markPlanned();
          tlMark("firstSentence", tl);
          live ||= startStreamSpeech(viaVoice, tl, language); activeLive = live;
          if (!live) return;
          // The text of a sentence appears when its audio starts, so the page never runs ahead of the voice.
          live.push(sentence, () => {
            if (liveMsg) liveMsg.textContent += " " + sentence; else liveMsg = addMessage("ai", sentence, false);
            scroll();
          });
        }, () => { live?.cancel(); liveMsg?.remove(); live = liveMsg = null; })
        : await r.json();
      if (mine !== turnSeq) { live?.cancel(); return; }
      console.info("[Wusool latency] assistant turn ms", Math.round(performance.now() - turnStartedAt));
      markPlanned();
      tlMark("planDone", tl); tl.server = data.timing || null; tl.path = data.mode || null;
      memory.context = data.memory || ""; memory.choice = data.choice || null; persist();
      if (data.mode === "limited") addMessage("note", replyIn("المساعد الذكي مش شغّال هسا، هاي مساعدة عامة.", "The AI model is offline, so this is general help only."));
      if (data.awaitingConfirmation) vmSend("NEEDS_CONFIRM");
      const booking = viaVoice && data.awaitingConfirmation && data.cards?.find(c => c.type === "confirm" && c.action === "create_booking");
      let reply = data.reply;
      if (booking) {
        voiceBooking = { token: booking.token };
        reply = booking.earliest ? `${data.reply} ${inLanguage(language, "أو احكي «أكّد الحجز».", "Or say “confirm booking”.")}` : language === "ar"
          ? "راجع تفاصيل الموعد بالبطاقة. احكي «أكّد الحجز» أو «ألغي الحجز»."
          : "Review the appointment card. Say “confirm booking” or “cancel booking”.";
      }
      // For spoken replies, align the cards/text with actual playback, with a bounded fallback.
      // Never delay navigation or other client actions, and never hide a failed audio reply.
      const navigation = explicitNavigation(text, data, session);
      if (navigation) {
        addMessage("ai", language === "ar" ? "هسا بفتحلك الصفحة." : "Opening the page.");
        if (viaVoice || prefs.speak) {
          await Promise.race([new Promise(resolve => { void speak(language === "ar" ? "هسا بفتحلك الصفحة." : "Opening the page.", viaVoice, resolve).then(played => { if (!played) resolve(); }).catch(resolve); }), new Promise(resolve => setTimeout(resolve, 2500))]);
        }
        if (!own.signal.aborted) await navigateWithHistory(navigation);
        return;
      }
      const hasActions = !!(data.actions || []).length;
      const shouldSpeak = !!reply && (viaVoice || prefs.speak) && !(data.actions || []).some(a => a.type === "readPage");
      let earlySpeech = null;
      const afterSpeech = viaVoice ? async () => {
        if (data.mode !== "limited" && (!data.awaitingConfirmation || !!booking) && canResume()) await startListening();
        if (state !== "listening") maybeResumeWake();
      } : undefined;
      // What was spoken while the model wrote must be exactly the reply that passed every check. If not, say the checked reply instead.
      if (live && !(shouldSpeak && spokenMatches(live.text(), reply))) {
        live.cancel(); liveMsg?.remove(); live = liveMsg = null;
      }
      if (live) {
        earlySpeech = live.first;
        // The full checked reply replaces the sentences only when the voice has finished (or could not play), never before.
        const showFinal = () => { if (liveMsg) liveMsg.textContent = reply; else liveMsg = addMessage("ai", reply, false); };
        live.setOnEnded(async () => { showFinal(); if (afterSpeech) await afterSpeech(); });
        live.setOnFail(showFinal);
        live.close();
      } else if (shouldSpeak && !hasActions) {
        earlySpeech = speak(reply, viaVoice, afterSpeech, language);
        await Promise.race([earlySpeech, new Promise(resolve => setTimeout(resolve, 1200))]);
      }
      if (mine !== turnSeq) return;
      if (own.signal.aborted || panel.hidden) { voiceBooking = null; stopSpeaking(); return; }
      if (live) { memory.log.push({ role: "ai", text: reply }); persist(); } else addMessage("ai", reply);
      addCards(data.cards, true, language);
      for (const a of data.actions || []) runAction(a);
      if (state !== "speaking") {
        if (data.awaitingConfirmation) { setState("idle"); setStatus({ key: "ready" }); }
        else if ((data.actions || []).length && !data.cards?.length) flashSuccess();
        else setState("idle");
      }
      if (state === "idle") setStatus({ key: "ready" });
      // The server turn has finished: do not keep the mic/send button locked during playback.
      if (!earlySpeech && shouldSpeak) {
        if (viaVoice) void speakVoiceReply(reply, data.mode !== "limited" && (!data.awaitingConfirmation || !!booking), language);
        else void speak(reply, false, undefined, language);
      }
    } catch (e) {
      if (live) { live.cancel(); liveMsg?.remove(); live = liveMsg = null; }
      if (mine !== turnSeq) return;
      if (e.name === "AbortError") { setState("idle"); setStatus({ key: "ready" }); }
      else {
        setState("error");
        setStatus(e.rate ? T("طلبات كثيرة. استنى شوي.", "Too many requests. Wait a moment.") : STATUS.failed(), true, () => submit(text));
        const message = e.rate ? T("طلبات كثيرة بوقت قصير. جرّب بعد دقيقة.", "Too many requests in a short time. Try again in a minute.") : T("ما قدرت أوصل للمساعد. تأكد إن الخدمة شغّالة وجرّب مرة ثانية.", "I couldn't reach the assistant. Check that the service is running and try again.");
        addMessage("ai", message, false);
        if (viaVoice) await speakVoiceReply(message, false);
      }
    } finally {
      if (mine === turnSeq) {
        busy = false; controller = null; pendingText = ""; activeLive = null;
        if (viaVoice) input.value = "";
        // A turn that produced no audio is over: tell the machine (it returns to listening or rest). With audio, SPEAK_END does it.
        if (vm && !speechFetch && !audio && ["Understanding", "Planning", "Executing", "StreamingResponse"].includes(vm.state)) vmSend("RESPONSE_DONE");
        maybeResumeWake();
      }
    }
  }

  async function speakVoiceReply(text, listenAgain = true, language = "auto") {
    const played = await speak(text, true, async () => {
      if (listenAgain && canResume()) await startListening();
      if (state !== "listening") maybeResumeWake();
    }, language === "auto" ? languageOf(text) : language);
    if (!played && memory.listening && !panel.hidden && !document.hidden) maybeResumeWake(); else if (!played) scheduleWake(600);
  }

  // ------------------------------------------------------------------ speaking (server voice, waveform from the real audio)
  let audio = null, speakCtx = null, speakRaf = 0, speakSession = 0, speakUrl = null, speechFetch = null;
  // Generate the first sentence, then prefetch one following clip during playback.
  function splitSentences(text) {
    const parts = [];
    let current = "";
    for (const piece of text.replace(/\s+/g, " ").trim().split(/(?<=[.!?؟۔:؛])\s+/)) {
      if (current && (parts.length === 0 || (current + " " + piece).length > 150)) { parts.push(current); current = piece; }
      else current = current ? current + " " + piece : piece;
    }
    if (current) parts.push(current);
    // The first clip decides how long "Thinking…" stays up: speak the first sentence clause by clause
    // (at commas, pieces of three words or more) so playback starts after one short clause.
    if (parts.length) {
      const clauses = [];
      for (const piece of parts[0].split(/(?<=[،,])\s+/)) {
        if (clauses.length && clauses[clauses.length - 1].split(" ").length < 3) clauses[clauses.length - 1] += " " + piece;
        else clauses.push(piece);
      }
      if (clauses.length > 1 && clauses[clauses.length - 1].split(" ").length < 3) { const tail = clauses.pop(); clauses[clauses.length - 1] += " " + tail; }
      parts.splice(0, 1, ...clauses);
    }
    return parts.flatMap(part => part.match(/.{1,350}(?: |$)|.{1,350}/gu).map(chunk => chunk.trim()));
  }
  let cancelPlayback = null, playbackLevel = 0, analyserLive = false;
  function playBlob(blob, mine, onPlaying) {
    return new Promise((resolve, reject) => {
      const url = URL.createObjectURL(blob);
      const el = new Audio(url);
      audio = el; speakUrl = url;
      let settled = false, node = null, analyser = null;
      const done = (error) => {
        stopBarge();
        node?.disconnect(); analyser?.disconnect();
        if (settled) return;
        settled = true; lastAudioEndAt = performance.now(); playbackLevel = 0; analyserLive = false; vm?.audioEnded();
        if (cancelPlayback === cancel) cancelPlayback = null;
        cancelAnimationFrame(speakRaf); URL.revokeObjectURL(url);
        if (speakUrl === url) speakUrl = null;
        if (error) reject(error); else resolve();
      };
      const cancel = () => { el.pause(); done(); };
      cancelPlayback = cancel;
      el.addEventListener("ended", () => done(), { once: true });
      el.addEventListener("playing", () => { if (mine === speakSession) { vmSend("SPEAK_START"); onPlaying?.(); startBarge(mine); } }, { once: true });
      el.addEventListener("error", () => done(el.error || new Error("audio")), { once: true });
      try {
        speakCtx ||= new (window.AudioContext || window.webkitAudioContext)();
        if (speakCtx.state === "running") {
          analyser = speakCtx.createAnalyser(); analyser.fftSize = 256;
          node = speakCtx.createMediaElementSource(el); node.connect(analyser); analyser.connect(speakCtx.destination);
          const data = new Uint8Array(analyser.frequencyBinCount);
          const tick = () => { analyser.getByteTimeDomainData(data); let sum = 0; for (const v of data) sum += ((v - 128) / 128) ** 2; playbackLevel = Math.sqrt(sum / data.length); analyserLive = true; setLevel(Math.min(1, playbackLevel * 3.2)); speakRaf = requestAnimationFrame(tick); };
          speakRaf = requestAnimationFrame(tick);
        }
      } catch { /* no analyser: still plays */ }
      setState("speaking"); setStatus({ key: "speaking" });
      el.play().catch(done);
    });
  }
  async function speak(text, force = false, onEnded, language = languageOf(text || "")) {
    if (!text || (!prefs.speak && !force)) return;
    spokenLanguage = language;
    const mine = ++speakSession;
    stopSpeaking(true);
    const parts = splitSentences(text);
    if (!parts.length) return;
    const voiceStartedAt = performance.now();
    const speechAbort = new AbortController();
    speechFetch = speechAbort;
    stopWake();
    const playbackFailed = (error) => {
      if (mine !== speakSession) return;
      endSpeak(mine);
      setStatus({ key: error?.name === "NotAllowedError" ? "audioBlocked" : "voiceDown" }, true,
        () => { void speak(text, force, onEnded); });
      maybeResumeWake();
    };
    const fetchPart = async (part) => {
      for (let attempt = 0; attempt < 6 && mine === speakSession; attempt++) {
        if (Date.now() < voiceBreaker.openUntil) throw new Error("circuit-open");
        const r = await voiceRequest(part, speechAbort.signal, mine, language);
        if (r.ok) { voiceBreaker.fails = 0; return r.blob(); }
        await voiceRetryDelay(r, attempt);
      }
    };
    let started;
    const firstPlaying = new Promise((resolve) => { started = resolve; });
    (async () => {
      try {
        let next = fetchPart(parts[0]);
        next.catch(() => {});
        for (let i = 0; i < parts.length; i++) {
          const blob = await next;
          if (mine !== speakSession) return;
          // Start playback before requesting the next clip; do not queue all clips on the GPU.
          const playing = playBlob(blob, mine, i === 0 ? () => {
            console.info("[Wusool latency] first audio playing ms", Math.round(performance.now() - voiceStartedAt));
            started(true);
          } : undefined);
          if (i + 1 < parts.length) {
            next = fetchPart(parts[i + 1]);
            next.catch(() => {});
          }
          await playing;
          if (mine !== speakSession) return;
        }
        endSpeak(mine);
        if (speechFetch === speechAbort) speechFetch = null;
        if (onEnded) onEnded(); else maybeResumeWake();
      } catch (error) { playbackFailed(error); }
      finally { if (speechFetch === speechAbort) speechFetch = null; speechAbort.abort(); started(false); if (mine === speakSession) maybeResumeWake(); }
    })();
    return firstPlaying;
  }
  const plainWords = (t) => String(t || "").replace(/[^\p{L}\p{N}]+/gu, "").toLowerCase();
  const spokenMatches = (spoken, reply) => !!spoken && plainWords(spoken) === plainWords(reply);

  // The turn arrives as lines: {"t":"s","text"} for each sentence the model finished, then {"t":"final","data"}.
  async function readTurnStream(r, onSentence, onDiscard) {
    const reader = r.body.getReader(), decoder = new TextDecoder();
    let buffer = "", final = null;
    const handle = (line) => {
      if (!line.trim()) return;
      let o; try { o = JSON.parse(line); } catch { return; }
      if (o.t === "s" && typeof o.text === "string") onSentence(o.text);
      else if (o.t === "d") onDiscard?.();
      else if (o.t === "final") final = o.data;
      else if (o.t === "error") throw new Error("stream");
    };
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      buffer += decoder.decode(value, { stream: true });
      let nl;
      while ((nl = buffer.indexOf("\n")) >= 0) { handle(buffer.slice(0, nl)); buffer = buffer.slice(nl + 1); }
    }
    handle(buffer);
    if (!final) throw new Error("stream-incomplete");
    return final;
  }

  // Speech that starts with the first sentence and takes the others as they arrive: the voice is made for
  // sentence n+1 while sentence n plays. push() adds a sentence, close() says no more are coming.
  function startStreamSpeech(force, tl, language) {
    if (!prefs.speak && !force) return null;
    const mine = ++speakSession;
    stopSpeaking(true);
    const abort = new AbortController();
    speechFetch = abort;
    stopWake();
    const parts = [], clips = [], segs = [], starts = [];
    let closed = false, wakeUp = null, onEnded, onFail, current = 0;
    const startedAt = performance.now();
    let firstPlaying; const first = new Promise((resolve) => { firstPlaying = resolve; });
    const fetchClip = async (part) => {
      for (let attempt = 0; attempt < 6 && mine === speakSession; attempt++) {
        if (Date.now() < voiceBreaker.openUntil) throw new Error("circuit-open");
        const seg = segs[parts.indexOf(part)];
        if (seg && seg.requestedAt == null) seg.requestedAt = tlNow(tl);
        const r = await voiceRequest(part, abort.signal, mine, language);
        if (r.ok) { voiceBreaker.fails = 0; const blob = await r.blob(); if (seg) seg.readyAt = tlNow(tl); return blob; }
        await voiceRetryDelay(r, attempt);
      }
    };
    const clip = (k) => { if (!clips[k]) { clips[k] = fetchClip(parts[k]); clips[k].catch(() => {}); } return clips[k]; };
    spokenLanguage = language;
    (async () => {
      try {
        for (let i = 0; ; i++) {
          current = i;
          while (i >= parts.length && !closed) await new Promise((resolve) => { wakeUp = resolve; });
          if (mine !== speakSession) return;
          if (i >= parts.length) break;
          const blob = await clip(i);
          if (mine !== speakSession) return;
          const playing = playBlob(blob, mine, () => {
            if (segs[i]) segs[i].startAt = tlNow(tl);
            starts[i]?.();
            if (i === 0) { tlMark("firstAudio", tl); console.info("[Wusool latency] first streamed audio ms", Math.round(performance.now() - startedAt)); firstPlaying(true); }
          });
          if (i + 1 < parts.length) clip(i + 1);
          await playing;
          if (segs[i]) segs[i].endAt = tlNow(tl);
          if (mine !== speakSession) return;
        }
        endSpeak(mine); tlMark("speechEnd", tl);
        if (onEnded) onEnded(); else maybeResumeWake();
      } catch (error) {
        if (mine === speakSession) {
          endSpeak(mine);
          setStatus({ key: error?.name === "NotAllowedError" ? "audioBlocked" : "voiceDown" }, true);
          onFail?.();
          maybeResumeWake();
        }
      } finally {
        for (const seg of segs) if (seg.endAt == null && mine !== speakSession) seg.cancelled = true;
        if (speechFetch === abort) speechFetch = null;
        abort.abort(); firstPlaying(false);
        if (mine === speakSession) maybeResumeWake();
      }
    })();
    return {
      first,
      text: () => parts.join(" "),
      push(sentence, onStart) {
        parts.push(sentence); starts.push(onStart);
        const seg = { seq: parts.length - 1, text: sentence, pushedAt: tlNow(tl), requestedAt: null, readyAt: null, startAt: null, endAt: null, cancelled: false };
        segs.push(seg); tl?.segments.push(seg);
        if (parts.length - 1 <= current + 1) clip(parts.length - 1);
        wakeUp?.();
      },
      setOnEnded(fn) { onEnded = fn; },
      setOnFail(fn) { onFail = fn; },
      close() { closed = true; wakeUp?.(); },
      cancel() { closed = true; for (const seg of segs) if (seg.endAt == null) seg.cancelled = true; if (mine === speakSession) stopSpeaking(); wakeUp?.(); },
    };
  }
  function endSpeak(mine) {
    if (mine !== speakSession) return;
    vmSend("SPEAK_END");
    cancelAnimationFrame(speakRaf); setLevel(0);
    if (speakUrl) { URL.revokeObjectURL(speakUrl); speakUrl = null; }
    audio = null;
    if (state === "speaking") { setState("idle"); setStatus({ key: "ready" }); }
  }
  function stopSpeaking(quiet = false) {
    stopBarge();
    if (speechFetch) { speechFetch.abort(); speechFetch = null; }
    if (cancelPlayback) cancelPlayback();
    if (audio) { audio.pause(); audio = null; }
    cancelAnimationFrame(speakRaf);
    if (speakUrl) { URL.revokeObjectURL(speakUrl); speakUrl = null; }
    if (!quiet) speakSession++;
    if (state === "speaking") { setState("idle"); setStatus({ key: "ready" }); setLevel(0); }
  }
  const say = (text, force) => { addMessage("ai", text); speak(text, force); };

  // ------------------------------------------------------------------ listening (MediaRecorder + volume meter, silence ends the turn)
  let stream = null, recorder = null, chunks = [], micCtx = null, micRaf = 0, heardVoice = false, quietSince = 0, startedAt = 0;
  const NOISE_FLOOR = 0.004, NOISE_CEILING = 0.03, MAX_MS = 20000;
  // Speech has to stand out from the quietest level heard so far (fan, street), within fixed limits.
  const speechThreshold = (quietest) => Math.min(NOISE_CEILING, Math.max(NOISE_FLOOR, quietest * 2.2));
  // Wait for the speaker to finish: a short burst of speech gets a longer pause before it counts as finished.
  const quietNeeded = (spokenMs) => (spokenMs < 1000 ? 850 : 450);
  let heldText = "", holds = 0, firstVoice = 0;
  const TRAILING = /(?:^|\s)(?:و|بس|يعني|ل|لل|عن|في|على|من|الى|إلى|مع|اللي|بدي|عايز|and|or|the|to|a|an|for|with|my|at|on|in|but|i want|i need|want|need)$/i;
  const looksUnfinished = (t) => { const x = t.replace(/[\u064B-\u065F]/g, "").trim(); return /[،,]$|\.\.\.$/.test(x) || TRAILING.test(x); };

  let starting = false;
  async function startListening() {
    const language = "auto";
    if (state === "listening") { stopListening(false); return; }
    if (starting || document.hidden || (vm ? !(vm.mayOpenMic() || vm.state === "Listening") : busy)) return; // opening the microphone takes a moment: never start two recordings at once
    stopSpeaking();
    if (!navigator.mediaDevices?.getUserMedia || typeof MediaRecorder === "undefined") { setStatus({ key: "sttDown" }, true); input.focus(); return; }
    stopWake();
    openPanel();
    setConversation(true);
    starting = true;
    try {
      stream = takeBargeStream() || await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true } });
    } catch (e) {
      starting = false;
      setConversation(false);
      setStatus({ key: e.name === "NotFoundError" ? "micMissing" : "micDenied" }, true);
      input.focus();
      maybeResumeWake();
      return;
    }
    if (panel.hidden || document.hidden || !memory.listening) { releaseMic(); starting = false; return; }
    const type = ["audio/webm;codecs=opus", "audio/webm", "audio/ogg;codecs=opus", "audio/mp4"].find((t) => MediaRecorder.isTypeSupported(t)) || "";
    discardRecording = false;
    chunks = []; heardVoice = false; quietSince = 0; firstVoice = 0; startedAt = performance.now();
    const current = new MediaRecorder(stream, type ? { mimeType: type } : undefined), own = chunks;
    recorder = current;
    current.ondataavailable = (e) => { if (e.data.size) own.push(e.data); };
    current.onstop = () => { if (recorder === current) finishRecording(current.mimeType || type || "audio/webm", language); };
    recorder.start(250);
    inc = startIncremental(own, type || "audio/webm", language);
    starting = false;
    if (vm && (vm.state === "Idle" || vm.state === "WakeWordListening")) vmSend("MANUAL_START");
    else if (vm && !vm.handsFree) vm.setHandsFree(true); // the person pressed the microphone: the machine must count silence for this conversation too
    vmSend("MIC_OPEN");
    try {
      micCtx = new (window.AudioContext || window.webkitAudioContext)();
      void micCtx.resume().catch(() => {});
      const src = micCtx.createMediaStreamSource(stream);
      const analyser = micCtx.createAnalyser(); analyser.fftSize = 512; src.connect(analyser);
      const data = new Float32Array(analyser.fftSize);
      let quietest = Infinity;
      const tick = () => {
        analyser.getFloatTimeDomainData(data);
        let sum = 0; for (const v of data) sum += v * v;
        const level = Math.sqrt(sum / data.length);
        setLevel(Math.min(1, level * 4));
        const now = performance.now();
        if (level > 0.001) quietest = Math.min(quietest, level); // exact silence means the meter has not started yet
        if (level > speechThreshold(Number.isFinite(quietest) ? quietest : 0)) { if (!heardVoice) vmSend("SPEECH"); heardVoice = true; firstVoice ||= now; quietSince = 0; } else if (heardVoice && !quietSince) quietSince = now;
        if (heardVoice && quietSince && now - quietSince > quietNeeded(quietSince - firstVoice)) return stopListening(false);
        // The meter only decides when to stop. Whisper decides whether the recording contains words.
        if (!heardVoice && now - startedAt > (heldText ? 3500 : now < patientUntil ? 25000 : 7500)) return stopListening(false);
        if (now - startedAt > MAX_MS) return stopListening(false);
        micRaf = requestAnimationFrame(tick);
      };
      micRaf = requestAnimationFrame(tick);
    } catch { /* meter unavailable: user presses the mic again to stop */ }
    setState("listening"); setStatus({ key: "listening" });
  }
  function releaseMic() {
    cancelAnimationFrame(micRaf);
    stream?.getTracks().forEach((t) => t.stop()); stream = null;
    micCtx?.close().catch(() => {}); micCtx = null;
  }
  // After the last empty listen the machine has ended the conversation: say that, not "try again".
  const noSpeechStatus = () => ({ key: vm && vm.endReason === "silence" && !memory.listening ? "sessionEnded" : "noSpeech" });
  let patientUntil = 0; // "wait a moment": give the speaker a longer silence before this listen counts as empty
  function stopListening(discard, noSpeech = false) {
    discardRecording = discard;
    vmSend(noSpeech ? "NO_SPEECH" : discard ? "CANCEL" : "ENDPOINT");
    if (recorder && recorder.state !== "inactive") recorder.stop(); else releaseMic();
  }
  let discardRecording = false;
  // Recognise completed phrases during longer turns. Keep the complete recording as a fallback.
  let inc = null;
  function startIncremental(own, mime, language) {
    const raw = (crypto.randomUUID ? crypto.randomUUID() : String(Math.random()).slice(2) + Date.now()).replace(/[^A-Za-z0-9_-]/g, "");
    const s = { sid: raw.slice(0, 40).padEnd(8, "0"), own, mime, language, sent: 0, committed: false, pending: null, abort: new AbortController(), dead: false, timer: 0 };
    s.timer = setInterval(() => flushIncremental(s), 1000);
    return s;
  }
  function flushIncremental(s) {
    if (s.dead || s.pending || !heardVoice || performance.now() - startedAt < 1900 || s.own.length <= s.sent) return;
    const part = new Blob(s.own.slice(s.sent), { type: s.mime }); s.sent = s.own.length;
    s.pending = (async () => {
      try {
        const r = await api(`/api/assistant/transcribe/piece?lang=${s.language}&sid=${s.sid}`, { method: "POST", headers: { "Content-Type": s.mime.split(";")[0] }, body: part, signal: AbortSignal.any([s.abort.signal, AbortSignal.timeout(1400)]) });
        if (r.ok) s.committed ||= Boolean((await r.json()).text?.trim());
        else s.dead = true;
      } catch { s.dead = true; }
      finally { s.pending = null; }
    })();
  }
  async function finishRecording(mime, language) {
    releaseMic(); recorder = null;
    const incremental = inc; inc = null;
    if (incremental) clearInterval(incremental.timer);
    const blob = new Blob(chunks, { type: mime }); chunks = [];
    if (discardRecording || blob.size === 0) {
      incremental?.abort.abort();
      if (!discardRecording) vmSend("TRANSCRIPT_EMPTY");
      const held = heldText; heldText = ""; holds = 0;
      if (held && !discardRecording) { await submit(held, true); return; } // the speaker stopped: answer what was said so far
      setState("idle"); setStatus(noSpeechStatus()); discardRecording = false; maybeResumeWake(); return; }
    await transcribeRecording(blob, mime, language, incremental);
  }
  async function transcribeRecording(blob, mime, language, incremental = null) {
    setState("processing"); setStatus({ key: "transcribing" });
    try {
      const sttStartedAt = performance.now();
      const upload = () => api(`/api/assistant/transcribe?lang=${language}`, { method: "POST", headers: { "Content-Type": mime.split(";")[0] }, body: blob });
      let r = null, usedIncremental = false;
      if (incremental && !incremental.dead) {
        if (incremental.pending) {
          // Never let speculative work delay the final transcript by a full request timeout.
          let timer;
          await Promise.race([incremental.pending, new Promise(resolve => { timer = setTimeout(resolve, 90); })]);
          clearTimeout(timer);
        }
        if (!incremental.pending && !incremental.dead && incremental.committed) {
          try {
            r = await api(`/api/assistant/transcribe?lang=${language}&sid=${incremental.sid}&op=finish`, { method: "POST", headers: { "Content-Type": mime.split(";")[0] }, body: new Blob(incremental.own.slice(incremental.sent), { type: mime }) });
            usedIncremental = r.ok;
            if (!r.ok && r.status !== 429 && r.status !== 504) r = null;
          } catch { r = null; }
        }
      }
      if (!r) {
        incremental?.abort.abort();
        r = await upload();
      }
      if (r.status === 429 || r.status === 504) {
        const retryAfter = Number(r.headers.get("Retry-After") ?? 2);
        if (Number.isFinite(retryAfter) && retryAfter >= 0 && retryAfter <= 3) {
          setStatus({ key: "speechRetry" });
          await new Promise(resolve => setTimeout(resolve, Math.max(350, retryAfter * 1000)));
          if (discardRecording || !memory.listening || panel.hidden || document.hidden) return;
          // Finalizing a partial session may already have consumed it. Retry with the original recording.
          r = await upload();
          usedIncremental = false;
        }
      }
      lastStt = { ms: Math.round(performance.now() - sttStartedAt), at: performance.now() };
      console.info("[Wusool latency] transcribe", { language, ms: lastStt.ms, status: r.status, incremental: usedIncremental });
      if (r.status === 429 || r.status === 504) {
        vmSend("CANCEL");
        vmSend("RESET");
        setState("idle");
        setStatus({ key: "speechBusy" }, true, () => {
          if (state !== "idle" || !memory.listening || panel.hidden || document.hidden) return;
          discardRecording = false;
          void transcribeRecording(blob, mime, language);
        });
        return;
      }
      if (r.status === 422) {
        vmSend("CANCEL");
        vmSend("RESET");
        setState("idle"); setStatus({ key: "recordingUnreadable" }, true); maybeResumeWake(); return;
      }
      if (!r.ok) throw new Error(String(r.status));
      const { text } = await r.json();
      if (discardRecording || !memory.listening || panel.hidden || document.hidden) { discardRecording = false; if (state === "processing") setState("idle"); return; }
      voiceFailures = 0;
      vmSend(text ? "TRANSCRIPT" : "TRANSCRIPT_EMPTY");
      if (!text) { setState("idle"); setStatus(noSpeechStatus()); maybeResumeWake(); return; }
      const full = (heldText + " " + text).trim();
      if (looksUnfinished(full) && holds < 2) { heldText = full; holds++; console.info("[Wusool latency] continuation requested", { holds }); await startListening(); return; } // sounds unfinished: keep listening
      heldText = ""; holds = 0;
      const wakeHit = parseWake(full);
      if (wakeHit && !wakeHit.request) {
        setState("idle");
        const greeting = wakeGreetingText(wakeHit.lang);
        addMessage("ai", greeting);
        await speakVoiceReply(greeting, true, wakeHit.lang);
        maybeResumeWake(); return;
      }
      await submit(wakeHit?.request || full, true);
    } catch (e) {
      heldText = ""; holds = 0;
      voiceBooking = null;
      setState("error"); setStatus({ key: "sttDown" }, true);
      vmSend("ERROR");
      maybeResumeWake(Math.min(15000, 2000 * ++voiceFailures));
    }
  }

  // ------------------------------------------------------------------ wake word (only where the browser supports it, only when enabled)
  const Recognition = window.SpeechRecognition || window.webkitSpeechRecognition;
  let wake = null;
  let wakeGreeting = false;
  let wakeNeedsGesture = false, wakeTimer = 0;
  // The wake name can be followed immediately by a request.
  const WAKE = /^(?:(?:يا|يَا|هاي|هلا|هلو|اهلا|أهلا)\s*)?وصول(?:\s+(.*))?$/i;
  const WAKE_LATIN = /^(?:ya\s*|hey\s*|hi\s*)?(?:wusool|wasool)(?![a-z])[\s,.!?]*(.*)$/i;
  function parseWake(text) {
    const original = String(text || "").replace(/[ً-ٰٟـ]/g, "").replace(/[“”"«»]/g, "").replace(/^[\s،,.!?؟:؛]+/, "").trim();
    const prefix = /^(?:(?:يا|يَا|هاي|هلا|هلو|اهلا|أهلا)\s*(?:وصول(?:ه|ة)?|و صول)|(?:hey|ya|hi)\s+(?:wusool|wasool|wusul))(?=$|[\s،,.!?؟:؛])/i.exec(original);
    if (prefix) return {request: original.slice(prefix[0].length).replace(/^[\s،,.!?؟:؛]+/, "").trim(), lang: /^[a-z]/i.test(prefix[0]) ? "en" : "ar"};
    // A bare brand name is accepted only as the entire utterance.
    if (/^(?:وصول|wusool|wasool)[\s،,.!?؟:؛]*$/i.test(original)) return {request:"", lang: /^[a-z]/i.test(original) ? "en" : "ar"};
    return null;
  }
  const localWakeSupported = () => !!Recognition;
  // The greeting uses the name the server read from the signed-in account's claims; visitors get a generic greeting.
  function wakeGreetingText(lang) {
    const name = session.signedIn && typeof session.name === "string" ? session.name.trim().slice(0, 40) : "";
    if (lang === "en") return name ? `Hi ${name}, how can I help?` : "Hi, how can I help?";
    return name ? `أهلاً ${name}، كيف بقدر أساعدك؟` : "أهلاً فيك، كيف بقدر أساعدك؟";
  }
  // A short rising tone that confirms the wake word immediately, before the (slower) spoken greeting is ready.
  function wakeChime() {
    try {
      speakCtx ||= new (window.AudioContext || window.webkitAudioContext)();
      if (speakCtx.state !== "running") return;
      const t = speakCtx.currentTime, osc = speakCtx.createOscillator(), gain = speakCtx.createGain();
      osc.type = "sine"; osc.frequency.setValueAtTime(660, t); osc.frequency.exponentialRampToValueAtTime(990, t + 0.09);
      gain.gain.setValueAtTime(0.0001, t); gain.gain.exponentialRampToValueAtTime(0.06, t + 0.02); gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.12);
      osc.connect(gain); gain.connect(speakCtx.destination); osc.start(t); osc.stop(t + 0.13);
    } catch { /* no audio context: the greeting still plays */ }
  }
  // Ask the voice service for the greeting ahead of time so the wake-word reply comes from its audio cache.
  let greetingPrewarmed = "";
  function prewarmGreeting() {
    if (!prefs.wake || !prefs.speak || document.hidden) return;
    const text = wakeGreetingText("ar");
    if (greetingPrewarmed === text) return;
    greetingPrewarmed = text;
    for (const part of splitSentences(text)) fetch("/api/voice/speak", { method: "POST", credentials: "same-origin", priority: "low", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ text: part }) }).catch(() => {});
  }
  async function activateWake(hit) {
    // The machine refuses a repeat of the same wake (the greeting played three times once) and a wake while a
    // conversation is already being captured or understood.
    const gate = vm ? vm.allow("wake") : { ok: true };
    if (!gate.ok && (gate.reason === "duplicate" || ["Activating", "Greeting", "Listening", "SpeechDetected", "Transcribing"].includes(vm.state))) {
      console.info("[Wusool Wake] ignored", gate.reason); return;
    }
    wakeChime(); vmSend("WAKE");
    stopWake(); openPanel(); setConversation(true);
    settings.hidden=true; gearBtn.setAttribute("aria-expanded","false");
    setState("idle"); setStatus({key:"ready"});
    if(hit.request){await submit(hit.request,true);maybeResumeWake();return;}
    if (vm && !vm.allow("greet").ok) { maybeResumeWake(); return; }
    const greeting=wakeGreetingText(hit.lang);
    wakeGreeting=true; addMessage("ai",greeting); vmSend("GREET");
    try { await speak(greeting,true,()=>{wakeGreeting=false;vmSend("GREETING_DONE");maybeResumeWake();}); }
    finally {wakeGreeting=false;maybeResumeWake();}
  }
  function startWake() {
    if (!prefs.wake || document.hidden || wakeNeedsGesture || wake || !Recognition) return;
    if (wakeGreeting || busy || starting || speechFetch || memory.listening || ["listening","speaking","processing","executing"].includes(state)) { scheduleWake(700); return; }
    let r;
    try {
      r = new Recognition(); wake = r;
      r.continuous = true; r.interimResults = true; r.lang = "ar-JO";
      r.onstart = () => { if (wake === r && !panel.hidden) setStatus(tr("بانتظار نداء يا وصول…", "Waiting for Ya Wusool…")); };
      r.onresult = e => {
        if (wake !== r || !prefs.wake || document.hidden) return;
        if (performance.now() - lastAudioEndAt < 1200 || (vm && (vm.audioPlaying || !vm.allow("wake").ok && vm.allow("wake").reason === "own-voice"))) return; // the assistant's own voice may still be in the recogniser's buffer
        for (let i = e.resultIndex; i < e.results.length; i++) {
          const hit = parseWake(e.results[i][0].transcript);
          if (!hit || (hit.request && !e.results[i].isFinal)) continue;
          console.info("[Wusool Wake] browser activated");
          void activateWake(hit).catch(error => {
            console.warn("[Wusool Wake] activation failed", error.name);
            wakeGreeting = false; setState("idle"); maybeResumeWake();
          });
          return;
        }
      };
      r.onend = () => { if (wake === r) { wake = null; scheduleWake(350); } };
      r.onerror = e => {
        if (wake !== r) return;
        if (["not-allowed","service-not-allowed","language-not-supported"].includes(e.error)) {
          stopWake(); wakeNeedsGesture = true;
          setStatus({key:e.error === "not-allowed" ? "micDenied" : "wakeDown"}, true, wakeOnGesture);
        } else if (e.error !== "no-speech") {
          stopWake(); setStatus({key:"wakeDown"}, true, wakeOnGesture); scheduleWake(3000);
        }
      };
      r.start();
    } catch (error) {
      stopWake(); console.warn("[Wusool Wake] browser start failed", error.name);
      scheduleWake(2000);
    }
  }
  function scheduleWake(delay) {
    clearTimeout(wakeTimer);
    if (prefs.wake && !document.hidden && !wakeNeedsGesture && Recognition) wakeTimer = setTimeout(startWake, delay);
  }
  function stopWake() {
    clearTimeout(wakeTimer);
    if (!wake) return;
    const r = wake; wake = null;
    r.onstart = r.onresult = r.onend = r.onerror = null;
    try { r.abort(); } catch { /* already stopped */ }
  }
  // Conversation mode: once the user starts talking, the microphone reopens after every reply (and after silence)
  // until they say stop or explicitly close the panel or microphone.
  let resumeTimer = 0, voiceFailures = 0;
  function setConversation(on) {
    clearTimeout(resumeTimer);
    if (memory.listening === on) return;
    memory.listening = on; persist();
  }
  const maybeResumeWake = (delay = 120) => {
    if (!memory.listening || panel.hidden || document.hidden) { scheduleWake(600); return; }
    clearTimeout(resumeTimer);
    resumeTimer = setTimeout(() => {
      if (!memory.listening || panel.hidden || document.hidden || state === "listening") return;
      if (busy || starting || speechFetch || wakeGreeting || state === "speaking" || state === "processing" || state === "executing") { maybeResumeWake(); return; }
      if (vm?.state === "Error") vmSend("RESET");
      void startListening();
    }, delay);
  };
  // Browsers only allow the first microphone start after a user action: retry on the first click or key press.
  const wakeOnGesture = () => { wakeNeedsGesture = false; startWake(); };
  document.addEventListener("pointerdown", wakeOnGesture, { capture: true });
  document.addEventListener("keydown", wakeOnGesture, { capture: true });

  // ------------------------------------------------------------------ open / close / minimize
  function openPanel() {
    if (!panel.hidden) return;
    panel.hidden = false; launcher.hidden = true; launcher.setAttribute("aria-expanded", "true");
    panel.classList.remove("wa-leaving");
    memory.open = true; persist();
    setState(state);
    setTimeout(() => (document.activeElement === document.body || !root.contains(document.activeElement)) && input.focus({ preventScroll: true }), 60);
  }
  function closePanel(clear) {
    if (panel.hidden) return;
    voiceBooking = null;
    setConversation(false);
    stopListening(true); stopSpeaking(); controller?.abort(); stopWake(); visionAbort?.abort();
    panel.classList.add("wa-leaving");
    const done = () => { panel.hidden = true; panel.classList.remove("wa-leaving"); launcher.hidden = false; launcher.setAttribute("aria-expanded", "false"); edge.classList.remove("wa-on"); launcher.focus({ preventScroll: true }); };
    matchMedia("(prefers-reduced-motion: reduce)").matches ? done() : setTimeout(done, 200);
    memory.open = false; if (clear) { memory.log = []; memory.context = ""; memory.choice = null; } persist();
    setState("idle"); setStatus({ key: "ready" });
    if (prefs.wake) setTimeout(startWake, 500);
  }

  // ------------------------------------------------------------------ events
  launcher.addEventListener("click", openPanel);
  closeBtn.addEventListener("click", () => closePanel(false));
  minBtn.addEventListener("click", () => closePanel(false));
  mic.addEventListener("click", () => {
    // Pressing the mic while it is waiting and nothing was said turns the conversation off.
    if (state === "listening" && !heardVoice) { setConversation(false); stopListening(true); return; }
    void startListening();
  });
  compose.addEventListener("submit", (e) => { e.preventDefault(); submit(input.value); });
  // Suggestions follow the page the user is on (the four-chip layout stays the same).
  const pageChipSets = [
    [/login|register|forgot|reset/i, [["access", "Read this page", "اقرأ الصفحة", "اقرأ لي الصفحة"], ["access", "Larger text", "خط أكبر", "كبّر الخط"]]],
    [/map|places|organizations|services/i, [["pin", "Nearest branch", "أقرب فرع", "وين أقرب فرع إلي؟"], ["access", "Step-free places", "أماكن بدون عوائق", "دلني على أماكن ميسّرة"]]],
  ];
  const hit = pageChipSets.find(([re]) => re.test(location.pathname));
  if (hit) hit[1].forEach(([icon, en, ar, say], i) => {
    const chip = chips.querySelectorAll(".wa-chip")[i + 2];
    if (chip) { chip.dataset.say = say; chip.dataset.en = en; chip.dataset.ar = ar; chip.replaceChildren(svg(icon), el("span", { text: isAr() ? ar : en })); }
  });
  chips.addEventListener("click", (e) => { const b = e.target.closest(".wa-chip"); if (b) submit(b.dataset.say); });
  gearBtn.addEventListener("click", () => { settings.hidden = !settings.hidden; gearBtn.setAttribute("aria-expanded", String(!settings.hidden)); });
  speakBox.addEventListener("change", () => { prefs.speak = speakBox.checked; savePrefs(); if (!prefs.speak) stopSpeaking(); });
  wakeBox.addEventListener("change", () => {
    if (wakeBox.checked && !localWakeSupported()) { wakeBox.checked = false; setStatus(tr("متصفحك ما بيدعم التفعيل بالصوت. استخدم المايك أو الاختصار.", "Your browser doesn't support voice activation. Use the microphone or the shortcut."), true); return; }
    prefs.wake = wakeBox.checked; prefs.wakeOff = !wakeBox.checked;
    if(prefs.wake){prefs.speak=true;prefs.barge=true;prefs.voiceBundle20261208=true;speakBox.checked=true;bargeBox.checked=!!Recognition;}
    savePrefs(); if(prefs.wake)wakeOnGesture();else{setConversation(false);stopListening(true);stopWake();}
  });
  bargeBox.addEventListener("change", () => { prefs.barge = bargeBox.checked; savePrefs(); if (!prefs.barge) stopBarge(); });
  notifyBox.addEventListener("change", () => { prefs.notify = notifyBox.checked; notificationSeen = null; savePrefs(); if (prefs.notify) void checkNotifications(); });
  settings.querySelector('[data-s="clear"]').addEventListener("click", () => { memory.log = []; memory.context = ""; memory.choice = null; memory.preference = {}; persist(); log.replaceChildren(); panel.classList.remove("wa-chat"); settings.hidden = true; gearBtn.setAttribute("aria-expanded", "false"); });
  keyInput.addEventListener("keydown", (e) => {
    if (e.key === "Tab" || e.key === "Escape") return;
    e.preventDefault();
    if (["Control", "Alt", "Shift", "Meta"].includes(e.key)) return;
    if (!(e.ctrlKey || e.altKey || e.metaKey)) { setStatus(tr("اختصار الاختصار لازم يحتوي Ctrl أو Alt.", "A shortcut needs Ctrl or Alt."), true); return; }
    const combo = [e.ctrlKey && "Ctrl", e.altKey && "Alt", e.shiftKey && "Shift", e.metaKey && "Meta", e.key.length === 1 ? e.key.toUpperCase() : e.key].filter(Boolean).join("+");
    prefs.shortcut = combo; keyInput.value = combo; savePrefs();
  });
  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && !panel.hidden && root.contains(document.activeElement)) { if (!settings.hidden) { settings.hidden = true; gearBtn.setAttribute("aria-expanded", "false"); gearBtn.focus(); } else closePanel(false); return; }
    const combo = [e.ctrlKey && "Ctrl", e.altKey && "Alt", e.shiftKey && "Shift", e.metaKey && "Meta", e.key.length === 1 ? e.key.toUpperCase() : e.key].filter(Boolean).join("+");
    if (combo === prefs.shortcut && document.activeElement !== keyInput) { e.preventDefault(); panel.hidden ? (openPanel(), startListening()) : closePanel(false); }
  });
  panel.addEventListener("keydown", (e) => { // keep Tab inside the panel while it is open
    if (e.key !== "Tab") return;
    const f = [...panel.querySelectorAll("button:not([disabled]),input:not([disabled]),a[href]")].filter((n) => n.offsetParent !== null);
    if (!f.length) return;
    if (e.shiftKey && document.activeElement === f[0]) { e.preventDefault(); f.at(-1).focus(); }
    else if (!e.shiftKey && document.activeElement === f.at(-1)) { e.preventDefault(); f[0].focus(); }
  });
  window.addEventListener("pagehide", () => { setConversation(false); stopListening(true); stopSpeaking(); stopWake(); stopBarge(); visionAbort?.abort(); });
  document.addEventListener("visibilitychange", () => {
    if (document.hidden) { stopListening(true); stopWake(); stopBarge(); visionAbort?.abort(); }
    else { maybeResumeWake(); void checkNotifications(); }
  });
  new MutationObserver(labels).observe(document.documentElement, { attributes: true, attributeFilter: ["lang"] });
  document.addEventListener("wusool:preferences", labels);

  async function restoreConversation() {
    try {
      const r = await fetch("/api/assistant/conversation", { credentials: "same-origin" });
      if (!r.ok) return;
      const { state } = await r.json();
      if (!state || memory.log.length) return;
      const saved = JSON.parse(state);
      if (!Array.isArray(saved.log)) return;
      memory.log = saved.log.slice(-40); memory.context = String(saved.context || ""); memory.listening = false;
      if (saved.preference && typeof saved.preference === "object") {
        if (["morning", "afternoon"].includes(saved.preference.period)) memory.preference.period = saved.preference.period;
        if (["yes", "no"].includes(saved.preference.assistance)) memory.preference.assistance = saved.preference.assistance;
      }
      // Live voice settings are device-local; stale server history must never override them.
      speakBox.checked = prefs.speak; wakeBox.checked = prefs.wake;
      for (const m of memory.log) {
        if (m.role === "cards") for (const c of m.cards || []) {
          const language = ["ar", "en"].includes(m.language) ? m.language : languageOf(c.title || "", pageLanguage());
          const n = renderCard(c, language); if (n) log.append(n);
        }
        else addMessage(m.role === "user" ? "user" : "ai", String(m.text || "").slice(0, 1500), false);
      }
      // Set after drawing: old slot buttons stay disabled, while "the second one" still works. The server checks the owner and expiry.
      memory.choice = typeof saved.choice === "string" && saved.choice.length <= 8192 ? saved.choice : null;
      panel.classList.add("wa-chat"); scroll();
      if (saved.open && panel.hidden) { memory.open = true; panel.hidden = false; launcher.hidden = true; launcher.setAttribute("aria-expanded", "true"); setState("idle"); }
      // Never restore live microphone capture from persisted history.
    } catch { /* continuity is best effort */ }
  }

  // V3 features are intentionally bounded to existing authorized site contracts.
  let barge = null, visionAbort = null, notificationSeen = null, notificationBusy = false;
  let spokenLanguage = "ar";
  function stopBarge() {
    if (!barge) return;
    const old = barge; barge = null; old.onresult = old.onend = old.onerror = null;
    try { old.abort(); } catch { /* browser already stopped */ }
  }
  function startBarge(mine) {
    if (!prefs.barge || !Recognition || panel.hidden || document.hidden || barge) return;
    try {
      const r = new Recognition(); barge = r; r.lang = spokenLanguage === "ar" ? "ar-JO" : "en-US"; r.continuous = true; r.interimResults = true;
      r.onresult = e => {
        if (mine !== speakSession || barge !== r || document.hidden) return;
        for (let i = e.resultIndex; i < e.results.length; i++) {
          const phrase = e.results[i][0].transcript.replace(/[ً-ٰٟ،,.!?؟]/g, "").trim().toLowerCase();
          if (!isStopCommand(phrase) || !/^(?:يا وصول|hey wusool)\b|^يا وصول /.test(phrase)) continue;
          vmSend("BARGE_IN");
          void submit(phrase, true);
          return;
        }
      };
      r.onend = r.onerror = () => { if (barge === r) barge = null; };
      r.start();
    } catch { stopBarge(); }
  }
  // Barge-in by normal speech. While the assistant thinks or talks inside a hands-free conversation, a second microphone stream
  // (echo-cancelled) is analysed by wusool-barge.js against the level of what is being played. When the person starts talking,
  // the machine is told BARGE_IN: it halts everything (halt effect) and the same stream becomes the recording, so the first
  // words are not lost to a second microphone start. Nothing is recorded or sent while only the detector is listening.
  let bargeMic = null, bargeMicStarting = false, heldBargeStream = null, heldTimer = 0;
  function takeBargeStream() {
    clearTimeout(heldTimer);
    const st = heldBargeStream; heldBargeStream = null;
    return st && st.getTracks().some((t) => t.readyState === "live") ? st : null;
  }
  function stopBargeMic(keepStream = false) {
    if (!bargeMic) return;
    const b = bargeMic; bargeMic = null;
    cancelAnimationFrame(b.raf); try { b.src.disconnect(); } catch { /* gone */ }
    b.ctx.close().catch(() => {});
    if (keepStream || b.handoff) { heldBargeStream = b.stream; clearTimeout(heldTimer); heldTimer = setTimeout(() => { heldBargeStream?.getTracks().forEach((t) => t.stop()); heldBargeStream = null; }, 4000); }
    else b.stream.getTracks().forEach((t) => t.stop());
  }
  async function startBargeMic() {
    if (bargeMic || bargeMicStarting || !prefs.barge || !memory.listening || !window.WusoolBarge || !vm || panel.hidden || document.hidden || !navigator.mediaDevices?.getUserMedia) return;
    bargeMicStarting = true;
    try {
      const st = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: false } });
      if (bargeMic || !memory.listening || !vm.isBusy() || panel.hidden) { st.getTracks().forEach((t) => t.stop()); return; }
      const ctx = new (window.AudioContext || window.webkitAudioContext)(); void ctx.resume().catch(() => {});
      const src = ctx.createMediaStreamSource(st), an = ctx.createAnalyser(); an.fftSize = 512; src.connect(an);
      const data = new Uint8Array(an.fftSize), det = window.WusoolBarge.create();
      const b = bargeMic = { stream: st, ctx, src, raf: 0, handoff: false };
      const tick = () => {
        if (bargeMic !== b) return;
        an.getByteTimeDomainData(data);
        let sum = 0; for (const v of data) sum += ((v - 128) / 128) ** 2;
        const playing = !!(audio && !audio.paused);
        const ref = playing ? (analyserLive ? playbackLevel : 0.25) : 0;   // no analyser: assume a loud clip, never "silence"
        const r = det.feed({ t: performance.now(), mic: Math.sqrt(sum / data.length), ref, playing });
        if (r.trigger) {
          if (vm.mayBargeIn().ok) { b.handoff = true; console.info("[Wusool voice] barge-in", r.heldMs, "ms"); vmSend("BARGE_IN"); return; }
          det.reset();
        }
        b.raf = requestAnimationFrame(tick);
      };
      b.raf = requestAnimationFrame(tick);
    } catch { /* no second microphone stream: the keyword barge-in still works */ } finally { bargeMicStarting = false; }
  }
  if (vm) vm.on(({ to }) => {
    if (["Understanding", "Planning", "StreamingResponse", "Speaking", "Greeting"].includes(to)) void startBargeMic();
    else if (to !== "Interrupted") stopBargeMic();
  });
  async function localAnswer(reply, viaVoice, language, remember = true) {
    addMessage("ai", reply, remember); setState("idle"); setStatus({key:"ready"});
    if (viaVoice) await speakVoiceReply(reply, true, language); else if (prefs.speak) void speak(reply, false, undefined, language);
    return true;
  }
  const canonicalV3 = t => t.toLowerCase().replace(/[ً-ٰٟـ]/g, "").replace(/[أإآ]/g,"ا").replace(/ى/g,"ي").replace(/ة/g,"ه").replace(/[.!?؟،]/g," ").replace(/\s+/g," ").trim();
  const stopCommandText = text => canonicalV3(text).replace(/^(?:يا وصول|hey wusool) /, "").replace(/ (?:لو سمحت|please)$/, "");
  const END_CONVERSATION = /^(?:يعطيكم? العافيه|الله يعطيك العافيه|خلص شكرا|(?:ا?وقف|انهي|انه|سكر) المحادثه|(?:end|stop) (?:the )?conversation)$/;
  function isStopCommand(text) {
    const command = stopCommandText(text);
    return END_CONVERSATION.test(command) || /^(?:طفي المايك|اطفئ المايك|turn off microphone|وقف|توقف|وقفي|اسكت|وقف الكلام|توقف عن الكلام|وقف الحكي|وقف الصوت|stop|stop speaking)$/.test(command);
  }
  function scrollDirection(text) {
    const t = canonicalV3(text).replace(/^(?:(?:يا وصول|لو سمحت|اريد ان|اريد|بدي|ممكن|رجاء|please|can you|i want you to) )+/, "").replace(/ (?:لو سمحت|please)$/, "").replace(/ (?:مره ثانيه|مره كمان|كمان مره|again)$/, "");
    if (/^(?:(?:انزل|تنزل|نزل|مرر|تمرير|حرك|تحرك)(?: (?:الصفحه|بالصفحه|في الصفحه))? (?:ل?تحت|للاسفل|الي الاسفل|اسفل|شوي)(?: (?:الصفحه|بالصفحه|في الصفحه))?|scroll (?:the page )?down)$/.test(t)) return 1;
    if (/^(?:(?:اطلع|تطلع|طلع|اصعد|تصعد|مرر|تمرير|حرك|تحرك)(?: (?:الصفحه|بالصفحه|في الصفحه))? (?:ل?فوق|للاعلى|للاعلي|الي الاعلي|اعلي|شوي)(?: (?:الصفحه|بالصفحه|في الصفحه))?|scroll (?:the page )?up)$/.test(t)) return -1;
    return 0;
  }
  function movePage(direction) {
    const root = document.scrollingElement;
    const candidates = new Set();

    if (root) candidates.add(root);

    for (const n of document.querySelectorAll("body *")) {
        if (n.closest("#wusool-assistant")) continue;

        const style = getComputedStyle(n);
        const rect = n.getBoundingClientRect();

        if (rect.width < 100 || rect.height < 100) continue;
        if (rect.bottom <= 0 || rect.top >= innerHeight) continue;
        if (rect.right <= 0 || rect.left >= innerWidth) continue;
        if (n.scrollHeight <= n.clientHeight + 2) continue;

        if (/auto|scroll|overlay/.test(style.overflowY)) {
            candidates.add(n);
        }
    }

    const ordered = [...candidates].sort(
        (a, b) =>
            (b.clientWidth * b.clientHeight) -
            (a.clientWidth * a.clientHeight)
    );

    for (const n of ordered) {
        const before = n.scrollTop;
        const max = n.scrollHeight - n.clientHeight;

        const distance = Math.max(
            250, Math.round(n.clientHeight * 0.8)
        );

        const target = Math.max(
            0, Math.min(max, before + direction * distance)
        );

        if (Math.abs(target - before) < 2) continue;

        n.scrollTo({ top: target, behavior: "instant" });

        if (Math.abs(n.scrollTop - before) >= 2) {
            return true;
        }
    }

    return false;
}

  async function localIntelligence(text, viaVoice, language) {
    const t = canonicalV3(text);
    const answer = (a,b,remember=true) => localAnswer(language === "ar" ? a : b, viaVoice, language, remember);
    if (["شو هاي الصفحه", "شو هالصفحه", "اشرح الصفحه الحاليه", "what is this page"].includes(t)) {
      const headings = [...document.querySelectorAll("main h1,main h2,[role=main] h1")].filter(visible).map(x => x.innerText.trim()).filter(Boolean).slice(0,3);
      const titleText = (headings.join("، ") || document.title).slice(0,300);
      return answer(`الصفحة الحالية: ${titleText}. احكيلي اقرأ الصفحة أو دلّني على زر محدد.`, `Current page: ${titleText}. Ask me to read it or locate a specific button.`, false);
    }
    const direction = scrollDirection(text);
    if (direction) {
      if (movePage(direction)) return answer("حرّكت الصفحة.", "Scrolled the page.", false);
      return answer("ما في مجال للتمرير أكثر بهذا الاتجاه.", "No more scrolling in this direction.", false);
    }
    if (["شو ناقصني", "شو الحقول الناقصه", "what fields are missing"].includes(t)) {
      const fields = [...document.querySelectorAll("input:required,select:required,textarea:required")].filter(n => visible(n) && !n.disabled && !n.readOnly && !PROTECTED.test([n.type,n.name,n.id,n.autocomplete,n.getAttribute("aria-label"),n.placeholder,[...(n.labels || [])].map(l=>l.innerText).join(" ")].join(" ")) && n.validity?.valueMissing);
      const labels = fields.map(n => (n.getAttribute("aria-label") || [...(n.labels || [])].map(l=>l.innerText).join(" ") || n.placeholder || "").trim().slice(0,60)).filter(Boolean).slice(0,6);
      return answer(labels.length ? `في حقول ظاهرة مطلوبة: ${labels.join("، ")}.` : "ما لقيت حقول ظاهرة ناقصة أقدر أحددها. راجع النموذج قبل الإرسال.", labels.length ? `Visible required fields: ${labels.join(", ")}.` : "No identifiable visible missing fields. Review the form before submitting.", false);
    }
    if (["شو سبب الخطا", "شو الخطا بالصفحه", "what is the error"].includes(t)) {
      const msgs = [...document.querySelectorAll(".field-validation-error,.validation-summary-errors,.invalid-feedback,[role=alert]")].filter(visible).map(n=>n.innerText.trim()).filter(Boolean).slice(0,4).join("، ").slice(0,400);
      return answer(msgs ? `رسالة الصفحة: ${msgs}` : "ما في رسالة خطأ ظاهرة أقدر أقرأها.", msgs ? `Page error: ${msgs}` : "I found no visible error message.", false);
    }
    if (["شو قدامي", "حلل صوره", "اقرالي اللوحه", "افتح الكاميرا", "analyze image", "read the sign"].includes(t)) {
      if (!session.signedIn || session.role !== "User") return answer("سجّل دخول بحساب مستخدم أولاً لتحليل صورة فرع.", "Sign in with a user account to analyze a branch photo.");
      const id = new URLSearchParams(location.search).get("id");
      if (location.pathname !== "/user/html/user-place-details.html" || !/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(id || "")) return answer("افتح تفاصيل الفرع أولاً، وبعدين اطلب تحليل صورة. ما بقدر أحدد موقعك من الصورة.", "Open branch details first, then request photo analysis. A photo cannot establish your location.");
      showVisionPicker(id); return answer("اختار أو التقط صورة للفرع من البطاقة. التحليل ملاحظات بصرية فقط، مش تعليمات مشي.", "Select or capture a branch photo in the card. Observations are not walking instructions.", false);
    }
    if (["افتح التوجيه الداخلي", "دلني داخل الفرع", "open indoor guidance"].includes(t) && location.pathname === "/user/html/visit-details.html") {
      const guide = document.querySelector(".indoor-guidance-panel");
      if (guide && visible(guide)) {
        guide.scrollIntoView({block:"center",behavior:"auto"}); guide.classList.add("wusool-assistant-pointer"); setTimeout(()=>guide.classList.remove("wusool-assistant-pointer"),4000);
        return answer("هاي منطقة التوجيه. اتبع فقط المسار المعتمد بعد تأكيد نقطة البداية، وإذا مش متاح تواصل مع الاستقبال.", "Here is the guidance area. Use only a reviewed route after confirming the actual start landmark. If unavailable, contact reception.", false);
      }
      // Let the authenticated tool check the actual visit state, never infer a route from the screen.
    }
    if (["امسح تفضيلاتي", "انسي تفضيلاتي", "forget my preferences"].includes(t)) {
      memory.preference = {}; persist(); return answer("مسحت تفضيلات المساعد المؤقتة.", "Cleared temporary assistant preferences.");
    }
    const pref = {"تذكر اني بفضل بعد الظهر":["period","afternoon"], "تذكر اني بفضل الصبح":["period","morning"], "تذكر اني بفضل مع مساعده":["assistance","yes"], "تذكر اني بفضل بدون مساعده":["assistance","no"], "remember i prefer afternoon":["period","afternoon"], "remember i prefer morning":["period","morning"]}[t];
    if (pref) {
      if (!session.signedIn || session.role !== "User") return answer("سجّل دخول بحسابك أولاً.", "Sign in first.");
      memory.preference[pref[0]]=pref[1]; persist();
      return answer("حفظت تفضيلك لهالمحادثة. رح نراجعه عند أي حجز، والتوافر من النظام.", "Saved your preference for this conversation. Booking details and availability must still be checked.");
    }
    if (["شو تفضيلاتي", "my preferences"].includes(t)) {
      if (!session.signedIn || session.role !== "User") return answer("سجّل دخول بحسابك أولاً.", "Sign in first.");
      const p=memory.preference, ar=[p.period==="morning"?"الصبح":p.period==="afternoon"?"بعد الظهر":"",p.assistance==="yes"?"مع مساعدة":p.assistance==="no"?"بدون مساعدة":""].filter(Boolean);
      const en=[p.period,p.assistance==="yes"?"with assistance":p.assistance==="no"?"without assistance":""].filter(Boolean);
      return answer(ar.length?`تفضيلات هالمحادثة: ${ar.join("، ")}.`:"ما عندك تفضيلات محفوظة بهالمحادثة.",en.length?`Conversation preferences: ${en.join(", ")}.`:"No preferences saved for this conversation.");
    }
    if (["شو اداء المساعد", "assistant performance"].includes(t) && session.role === "Admin") { await showMetrics(log); return answer("هاي آخر قياسات الخادم، مش نسبة دقة الإجابات.", "These are server timing samples, not answer accuracy.", false); }
    return false;
  }
  // A full phone photo (4-12 MP, several MB) mostly costs upload and decode time: the detector resizes every image to
  // at most 640 px. 1800 px is the size its thresholds were validated on (same observations on 58 of 60 validation
  // photos; the two differences were JPEG re-encoding alone, which is skipped for photos already that small).
  async function shrinkImage(original, maxSide = 1800, quality = 0.85) {
    try {
      const bitmap = await createImageBitmap(original, { imageOrientation: "from-image" });
      const scale = Math.min(1, maxSide / Math.max(bitmap.width, bitmap.height));
      if (scale === 1 && original.size <= 2 * 1024 * 1024) { bitmap.close(); return original; }
      const canvas = document.createElement("canvas");
      canvas.width = Math.max(1, Math.round(bitmap.width * scale)); canvas.height = Math.max(1, Math.round(bitmap.height * scale));
      const ctx = canvas.getContext("2d"); ctx.imageSmoothingQuality = "high";
      ctx.fillStyle = "#fff"; ctx.fillRect(0, 0, canvas.width, canvas.height); // transparent PNG areas become white, not black
      ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height); bitmap.close();
      const blob = await new Promise((done) => canvas.toBlob(done, "image/jpeg", quality));
      return blob && blob.size < original.size ? new File([blob], "photo.jpg", { type: "image/jpeg" }) : original;
    } catch { return original; } // an image the browser cannot decode is sent as chosen; the server validates it
  }
  function showVisionPicker(branchId) {
    const file = el("input", {type:"file", accept:"image/jpeg,image/png,image/webp", capture:"environment", "aria-label":T("اختر صورة الفرع","Choose branch photo")});
    const send = el("button", {type:"button", class:"wa-btn wa-btn-primary", text:T("حلل الصورة","Analyze photo")});
    const result = el("div", {role:"status", "aria-live":"polite"});
    const cancel = el("button", {type:"button",class:"wa-btn",text:T("إلغاء","Cancel")});
    const box = card(T("مساعد الرؤية","Vision assistant"),"eye",[el("p",{text:T("اختر صورة بدون وجوه أو مستندات خاصة. التحليل لا يثبت الموقع أو سلامة المسار.","Avoid faces and private documents. Analysis does not establish location or safety.")}),file,el("div",{class:"wa-actions"},send,cancel),result]);
    cancel.onclick = ()=>{visionAbort?.abort(); file.value=""; box.remove();};
    send.onclick = async ()=>{
      if (visionAbort) return;
      const picked=file.files?.[0]; if (!picked || picked.size>32*1024*1024 || !["image/jpeg","image/png","image/webp"].includes(picked.type)) {result.textContent=T("اختار صورة JPEG أو PNG أو WebP حجمها حتى 8 ميجابايت.","Choose JPEG, PNG or WebP up to 8 MB.");return;}
      const controller = new AbortController(); visionAbort=controller; send.disabled=true; result.textContent=T("عم أحلل الصورة…","Analyzing image…");
      try {
        const shrinkStartedAt = performance.now();
        const image = await shrinkImage(picked);
        console.info("[Wusool latency] photo prepared", { ms: Math.round(performance.now() - shrinkStartedAt), before: picked.size, after: image.size });
        if (image.size>8*1024*1024) {result.textContent=T("اختار صورة JPEG أو PNG أو WebP حجمها حتى 8 ميجابايت.","Choose JPEG, PNG or WebP up to 8 MB.");return;}
        const form=new FormData();form.append("file",image);
        const r=await api(`/api/users/me/branches/${branchId}/vision`,{method:"POST",body:form,signal:controller.signal});
        if (!r.ok) throw new Error(String(r.status));
        const d=await r.json(), v=d.result;
        if (!v || !Array.isArray(v.observations) || controller.signal.aborted || panel.hidden) throw new Error("invalid vision result");
        result.replaceChildren(el("strong",{text:T("ملاحظات غير مؤكدة","Unverified observations")}),...v.observations.slice(0,15).map(o=>el("p",{text:String(o.description||"").slice(0,800)})),el("p",{text:String(v.visibleText||"").slice(0,2000)}),el("p",{text:String(v.limitations||"").slice(0,2000)}),el("p",{text:T("لا تستخدم الصورة وحدها لتحديد الطريق أو سلامته.","Do not use the photo alone to determine a route or safe passage.")}));
        const summary=v.observations.slice(0,3).map(o=>String(o.description||"").slice(0,160)).join(". ");
        if(summary) result.append(el("button",{type:"button",class:"wa-btn",text:T("اقرأ الملاحظات","Read observations"),onclick:()=>void speak(T("ملاحظات غير مؤكدة. ","Unverified observations. ")+summary,true)}));
      } catch(e) { if(e.name!=="AbortError") result.textContent=T("تحليل الصورة غير متاح هسا. تواصل مع الاستقبال إذا احتجت مساعدة.","Photo analysis is unavailable. Contact reception if you need help."); }
      finally { if(visionAbort===controller)visionAbort=null;send.disabled=false;file.value=""; }
    };
    panel.classList.add("wa-chat");log.append(box);scroll();
  }
  // Poll an existing read-only, account-scoped endpoint only while opted in and visible.
  async function checkNotifications() {
    if (!prefs.notify || document.hidden || notificationBusy || !session.signedIn || session.role!=="User") return;
    notificationBusy=true;
    try {
      const r=await fetch("/api/users/me/notifications?page=1&pageSize=20",{credentials:"same-origin",cache:"no-store"});
      if (!r.ok) { if(r.status===401||r.status===403) notificationSeen=null; return; }
      const data=await r.json(); if(!Array.isArray(data.items) || !prefs.notify || document.hidden)return;
      const next=new Set(data.items.map(n=>String(n.id||"")).filter(Boolean));
      if(notificationSeen && data.items.some(n=>n.id && n.status==="unread" && !notificationSeen.has(String(n.id)))) {
        // Do not automatically expose private notification details or interrupt audio.
        const note=el("div",{class:"wa-card"},el("p",{text:T("وصلك إشعار جديد.","You have a new notification.")}),link("/user/html/notifications.html",T("فتح الإشعارات","Open notifications")));
        log.append(note); if(panel.hidden) launcher.setAttribute("aria-label",T("افتح مساعد وصول، إشعار جديد","Open Wusool assistant, new notification")); else scroll();
      }
      notificationSeen=next;
    } catch { /* network unavailable; do not invent notification data */ }
    finally {notificationBusy=false;}
  }
  async function showMetrics(host) {
    const section=el("section",{class:"wa-card",role:"region","aria-label":"AI performance"},el("h4",{text:"AI Performance — server samples"}));
    host.append(section);
    try {
      const r=await fetch("/api/assistant/metrics",{credentials:"same-origin",cache:"no-store"}); if(!r.ok)throw new Error(String(r.status));
      const d=await r.json();
      if(!Array.isArray(d.stages))throw new Error("invalid metrics");
      section.append(el("p",{text:T("آخر 256 عينة لكل مرحلة في عملية الخادم الحالية. أزمنة ناجحة فقط؛ ليست نسبة دقة.","Last 256 samples per stage in this web process. Successful timings only; not answer accuracy.")}));
      for(const m of d.stages) section.append(el("p",{text:`${m.stage}: n=${m.samples}, p50=${m.p50Ms??"—"} ms, p95=${m.p95Ms??"—"} ms, failures=${m.exceptionsOrHttpFailures}`}));
      if(!d.stages.length)section.append(el("p",{text:T("لسا ما في قياسات.","No samples yet.")}));
    }catch{section.append(el("p",{text:T("القياسات غير متاحة أو الصلاحية غير كافية.","Metrics unavailable or not permitted.")}));}
    section.append(el("button",{type:"button",class:"wa-btn",text:T("تحديث القياسات","Refresh metrics"),onclick:()=>{section.remove();void showMetrics(host);}}));
  }
  async function bootIntelligence() {
    await loadSession();
    bargeBox.checked=!!prefs.barge && !!Recognition; bargeBox.disabled=!Recognition;
    notifyBox.checked=!!prefs.notify; notifyBox.disabled=session.role!=="User";
    setTimeout(prewarmGreeting, 4000);
    if(session.role==="Admin" && location.pathname==="/admin/html/admin-ai-copilot.html") {
      const host=document.querySelector("main");if(host)void showMetrics(host);
    }
    void checkNotifications();
  }
  setInterval(()=>{void checkNotifications();},45000);

  // ------------------------------------------------------------------ boot
  console.info("[Wusool] Fast Browser Wake 2026-12-08 loaded");
  labels();
  speakBox.checked = prefs.speak; wakeBox.checked = prefs.wake && localWakeSupported();
  setStatus({ key: "ready" });
  void bootIntelligence();
  restoreConversation();
  if (prefs.wake && localWakeSupported()) startWake();
  window.WusoolAssistant = { open: openPanel, close: () => closePanel(false), ask: submit, listen: startListening };
})();
