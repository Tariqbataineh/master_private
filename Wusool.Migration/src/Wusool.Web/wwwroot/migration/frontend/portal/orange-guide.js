"use strict";
// Visitor guidance screen: "you have arrived, where do you want to go?"
// In the app:     OrangeGuide.mount(element, bookingId)
// Guide service: OrangeGuide.mount(element, null, {direct: true})
window.OrangeGuide = {
  mount(root, bookingId, options = {}) {
    const base = options.direct ? "/api/live" : "/api/bookings/" + encodeURIComponent(bookingId) + "/orange-guide";
    // The language of the page when the guide opens; the service words its sentences and place names in the same one.
    const lang = (options.lang || document.documentElement?.lang) === "en" ? "en" : "ar";
    const T = (en, ar) => (lang === "en" ? en : ar);
    const statusUrl = (options.direct ? "/api/status" : base + "/status") + "?lang=" + lang;
    const debug = new URLSearchParams(location.search).has("debug");
    const HINT_AFTER = options.hintAfter || 15000;
    const make = (tag, className, text) => {
      const node = document.createElement(tag);
      if (className) node.className = className;
      if (text) node.textContent = text;
      return node;
    };
    const button = (className, text, action) => {
      const node = make("button", "og-button " + className, text);
      node.type = "button";
      node.addEventListener("click", action);
      return node;
    };
    let lastSpokenText = "";
    // Portal pages do not include the site voice script, so load it before the first sentence.
    let voiceLoading = null;
    const siteVoice = () => window.WusoolVoice ? Promise.resolve(window.WusoolVoice) : voiceLoading ||= new Promise(resolve => {
      const script = document.createElement("script");
      script.src = "/assets/wusool-voice.js?v=3";
      script.onload = () => resolve(window.WusoolVoice);
      script.onerror = () => { voiceLoading = null; script.remove(); resolve(null); };
      document.head.append(script);
    });
    const say = text => {
      lastSpokenText = text || "";
      return siteVoice().then(voice => voice?.speak(lastSpokenText));
    };
    let mode = "walking";
    let places = [];
    let photos = new Set();
    let disclaimer = T("Experimental camera guidance. Follow the signs and staff instructions.", "إرشاد تجريبي من الكاميرا. اتبع اللافتات وتعليمات الموظفين.");
    let run = null;
    let screenId = 0;

    // The picture of a place, or null when there is none (or it fails to load).
    function photo(place, className, label) {
      if (!photos.has(place.id)) return null;
      const image = make("img", className);
      image.alt = label;
      image.src = options.direct ? "/photo-place/" + place.id + ".jpg" : base + "/photo/" + place.id;
      image.addEventListener("error", () => { image.hidden = true; });
      return image;
    }

    // A titled block of the screen; the app lays these out side by side.
    const section = (className, ...nodes) => {
      const node = make("section", "og-card " + className);
      node.append(...nodes);
      return node;
    };

    function screen(...nodes) {
      screenId++;
      const main = make("main", "og-screen");
      main.append(...nodes);
      root.replaceChildren(make("header", "og-header", T("Orange Coding Academy · Irbid", "أكاديمية أورنج للبرمجة · إربد")), main);
      const title = main.querySelector("h1");
      if (title) {
        title.tabIndex = -1;
        title.focus();
      }
      return main;
    }

    function helpBox() {
      const box = make("div", "og-help");
      box.hidden = true;
      box.setAttribute("role", "alert");
      box.append(make("strong", "", T("Need help?", "بدك مساعدة؟")),
        make("p", "", T("Stay where you are and ask the nearest staff member or reception. Show them this screen.", "وقّف مكانك، واطلب من أقرب موظف، أو من موظف الاستقبال. ورّيه هاي الشاشة.")));
      const toggle = button("og-secondary", T("I need staff help", "بدي مساعدة موظف"), () => {
        box.hidden = !box.hidden;
        if (!box.hidden) navigator.vibrate?.(200);
      });
      return [toggle, box];
    }

    function end() {
      const old = run;
      run = null;
      if (old) {
        old.abort.abort();
        clearTimeout(old.timer);
        old.stream?.getTracks().forEach(track => track.stop());
        old.lock?.release().catch(() => {});
      }
      window.WusoolVoice?.stop?.();
    }

    function home() {
      end();
      const modes = make("div", "og-modes");
      modes.setAttribute("role", "group");
      modes.setAttribute("aria-label", T("How you move", "طريقة التنقل"));
      for (const [value, name] of [["walking", T("Walking", "مشي")], ["wheelchair", T("Wheelchair", "كرسي متحرك")]]) {
        const choice = button("og-mode", name, () => {
          mode = value;
          modes.querySelectorAll("button").forEach(b => b.setAttribute("aria-pressed", String(b === choice)));
          markRoutes();
        });
        choice.setAttribute("aria-pressed", String(mode === value));
        modes.append(choice);
      }
      const list = make("div", "og-places");
      const others = make("div", "og-places");
      const choices = [];
      const noWheelchair = make("p", "og-small", T("Greyed places have no documented wheelchair route yet. Ask reception for help.", "الوجهات المعطّلة ما إلها طريق موثّق للكرسي المتحرك بعد. اطلب مساعدة من الاستقبال."));
      noWheelchair.setAttribute("role", "status");
      function markRoutes() {
        let blocked = false;
        for (const [place, choice] of choices) {
          choice.disabled = mode === "wheelchair" && place.wheelchair === false;
          blocked ||= choice.disabled;
        }
        noWheelchair.hidden = !blocked;
      }
      // Places with a picture first, as large cards; the rest as plain buttons below.
      for (const place of places) {
        const choice = button("og-place", "", () => guideTo(place));
        const picture = photo(place, "og-thumb", "");
        if (picture) choice.append(picture);
        choice.append(make("span", "", place.name));
        (picture ? list : others).append(choice);
        choices.push([place, choice]);
      }
      markRoutes();
      const head = section("og-head", make("h1", "", T("Welcome, where do you want to go?", "أهلاً، وين بدك تروح؟")));
      head.append(button("og-secondary", T("Hear the question", "اسمع السؤال"), () => say(T("Welcome, where do you want to go? Choose how you move and your destination.", "أهلاً، وين بدك تروح؟ اختار طريقة التنقل والوجهة."))));
      const how = make("div", "og-how");
      how.append(make("h2", "", T("1. How will you move?", "١. كيف رح تتنقل؟")), modes);
      head.append(how);
      const where = section("og-where-to", make("h2", "", T("2. Tap your destination", "٢. اكبس على وجهتك")), noWheelchair, list);
      if (others.childElementCount) where.append(make("h2", "", T("Other places", "أماكن تانية")), others);
      others.classList.add("og-others");
      const [help, helpPanel] = helpBox();
      const foot = make("div", "og-foot");
      foot.append(help, make("p", "og-small", disclaimer));
      screen(head, where, foot, helpPanel);
    }

    function problem(message, retry) {
      end();
      const text = make("p", "og-instruction", message);
      text.setAttribute("role", "alert");
      screen(make("h1", "", T("We could not continue", "ما قدرنا نكمّل")), text, button("og-primary", T("Try again", "جرّب مرة تانية"), retry),
        button("og-secondary", T("Back", "رجوع"), home), ...helpBox());
    }

    function checkMark() {
      const ns = "http://www.w3.org/2000/svg";
      const svg = document.createElementNS(ns, "svg");
      svg.setAttribute("viewBox", "0 0 100 100");
      svg.setAttribute("class", "og-check");
      svg.setAttribute("aria-hidden", "true");
      const circle = document.createElementNS(ns, "circle");
      circle.setAttribute("cx", "50");
      circle.setAttribute("cy", "50");
      circle.setAttribute("r", "46");
      const tick = document.createElementNS(ns, "path");
      tick.setAttribute("d", "M28 52 L44 68 L74 36");
      svg.append(circle, tick);
      return svg;
    }

    function arrived(place, message, speech) {
      const keep = speech;
      end();
      const text = make("p", "og-visually-hidden", message);
      text.setAttribute("role", "status");
      const card = make("div", "og-arrived");
      card.append(checkMark(), make("h1", "", T("You have reached your destination", "لقد وصلت إلى وجهتك")), make("p", "og-where", place.name),
        make("p", "og-enjoy", T("Enjoy your time", "استمتع بوقتك")), make("p", "og-motto", T("We work for you", "نحن نعمل من أجلك")));
      const split = make("div", "og-split");
      split.append(section("og-done-card", card, text));
      const picture = photo(place, "og-photo", T("Photo of ", "صورة ") + place.name);
      if (picture) split.append(section("og-done-photo", picture));
      const actions = make("div", "og-actions");
      actions.append(button("og-primary", T("New destination", "وجهة جديدة"), home));
      if (keep) {
        say(keep);
        actions.append(button("og-secondary", T("Say it again", "أعد الكلام"), replay));
      }
      const [help, helpPanel] = helpBox();
      actions.append(help);
      screen(split, actions, helpPanel);
    }

    function finished(title, message, speech, picture) {
      const keep = speech;
      end();
      const text = make("p", "og-instruction", message);
      text.setAttribute("role", "status");
      const nodes = [make("h1", "", title)];
      if (picture) nodes.push(picture);
      nodes.push(text);
      if (keep) {
        say(keep);
        nodes.push(button("og-secondary", T("Say it again", "أعد الكلام"), replay));
      }
      nodes.push(button("og-primary", T("New destination", "وجهة جديدة"), home), ...helpBox());
      screen(...nodes);
    }

    function replay() {
      if (!lastSpokenText) return;
      run?.speak?.(lastSpokenText) ?? say(lastSpokenText);
    }

    // Inside the app every POST needs the antiforgery token; the standalone service has none.
    let token = null;
    async function protect(request) {
      if (options.direct || request?.method !== "POST") return request;
      if (!token) {
        const reply = await fetch("/api/auth/antiforgery", { credentials: "same-origin", cache: "no-store", signal: request.signal });
        token = (await reply.json().catch(() => ({}))).requestToken || null;
      }
      return { ...request, credentials: "same-origin", headers: { ...request.headers, "X-CSRF-TOKEN": token || "" } };
    }

    async function call(url, request) {
      const response = await fetch(url, await protect(request));
      if (response.status === 400) token = null;
      const body = await response.json().catch(() => ({}));
      if (!response.ok) {
        const error = new Error(response.status === 403 ? T("Reception must verify your booking (QR) before the guide opens.", "لازم موظف الاستقبال يأكد حجزك (QR) قبل ما يفتح الإرشاد.")
          : response.status === 404 && body.code === "GUIDE_NOT_FOR_BRANCH" ? T("Live guidance is not available at this branch.", "الإرشاد المباشر مش متوفر بهاد الفرع.")
          : response.status === 410 || (response.status === 404 && body.error) ? T("The guidance session ended.", "انتهت جلسة الإرشاد.")
          : T("The guide is not available right now.", "خدمة الإرشاد مش متاحة هلأ."));
        error.sessionExpired = response.status === 410 || (response.status === 404 && Boolean(body.error));
        error.final = response.status < 500 && !error.sessionExpired;
        throw error;
      }
      return body;
    }

    async function guideTo(place) {
      end();
      const current = run = { abort: new AbortController(), canvas: make("canvas"), failures: 0, since: Date.now() };
      const video = make("video", "og-video");
      video.muted = true;
      video.playsInline = true;
      video.setAttribute("aria-label", T("Camera view", "صورة الكاميرا"));
      const chip = make("p", "og-chip", T("Starting the camera…", "عم نشغّل الكاميرا…"));
      const instruction = make("p", "og-instruction", T("Hold on a moment.", "وقّف لحظة."));
      instruction.setAttribute("aria-live", "assertive");
      const last = make("p", "og-last");
      const hint = make("p", "og-hint", T("We do not know where you are yet. Point the camera at a door, sign or office and hold it for two seconds. If it stays like this, ask staff for help.", "لسا ما عرفنا مكانك. وجّه الكاميرا على باب أو لافتة أو مكتب، وثبّتها ثانيتين. وإذا ضل هيك، اطلب مساعدة موظف."));
      hint.hidden = true;
      const again = button("og-primary", T("Say it again", "أعد الكلام"), replay);
      again.hidden = true;
      const seen = make("p", "og-small");
      seen.hidden = !debug;
      const top = make("div", "og-top");
      top.append(make("h1", "", T("To ", "إلى ") + place.name), button("og-secondary og-cancel", T("Cancel", "إلغاء"), home));
      const strip = make("ol", "og-trail");
      strip.setAttribute("aria-label", T("Landmarks on the way", "معالم الطريق"));
      const target = make("div", "og-target");
      const praise = make("p", "og-praise");
      praise.setAttribute("role", "status");
      praise.hidden = true;
      let shown = null, passed = null, praiseTimer;
      // The landmarks of the trip in order, with the next one shown large.
      function showTrail(state) {
        const path = state.path || [], reached = state.reached || 0;
        const next = path.length ? path[Math.min(reached + 1, path.length - 1)] : place;
        const key = path.map(p => p.id).join() + ":" + reached;
        if (key === shown) return;
        shown = key;
        strip.hidden = path.length < 2;
        strip.replaceChildren(...path.map((stop, i) => {
          const item = make("li", i <= reached ? "og-done" : i === reached + 1 ? "og-next" : "");
          const picture = photo(stop, "og-dot", "");
          item.append(picture || make("span", "og-dot"), make("span", "og-stop", (i <= reached ? "✓ " : "") + stop.name));
          if (i === reached + 1) item.setAttribute("aria-current", "step");
          return item;
        }));
        const current = path.length ? path[reached] : null;
        if (current && passed && current.id !== passed) {
          praise.textContent = T("✓ Great! You reached: ", "✓ ممتاز! وصلت: ") + current.name;
          praise.hidden = false;
          clearTimeout(praiseTimer);
          praiseTimer = setTimeout(() => { praise.hidden = true; }, 5000);
          navigator.vibrate?.([120, 80, 120]);
        }
        if (current) passed = current.id;
        const last = !path.length || next.id === place.id;
        const label = !path.length ? T("Your destination looks like this:", "هيك شكل وجهتك:")
          : last ? T("Last stop, your destination: ", "آخر محطة، وجهتك: ") + next.name : T("Next landmark: ", "المعلم الجاي: ") + next.name;
        target.replaceChildren(make("p", "og-label", label));
        const picture = photo(next, "og-photo", T("Photo of ", "صورة ") + next.name);
        if (picture) target.append(picture);
      }
      const [help, helpPanel] = helpBox();
      help.textContent = T("Staff help", "مساعدة موظف");
      const actions = make("div", "og-actions");
      actions.append(again, help);
      showTrail({});
      const split = make("div", "og-split");
      split.append(section("og-next-card", target), section("og-cam", video, chip, hint));
      screen(section("og-head", top, strip), praise, split, section("og-say", instruction, last, actions), helpPanel, seen,
        make("p", "og-small", disclaimer));
      const retry = () => guideTo(place);

      // A landmark's sentences are always finished: no new frame is read (so nothing can replace them) until then.
      let talkUntil = 0;
      const hold = milliseconds => { talkUntil = Date.now() + milliseconds; };
      current.speak = text => {
        hold(25000);
        return Promise.resolve(say(text)).finally(() => hold(700));
      };
      current.read = () => hold(Math.max(3500, instruction.textContent.length * 80)); // no sound: reading time

      function show(state) {
        const fresh = instruction.textContent !== state.text;
        if (fresh) {
          instruction.textContent = state.text;
          if (state.status === "step") navigator.vibrate?.([120, 80, 120]);
        }
        const known = state.status !== "uncertain";
        if (known) current.since = Date.now();
        hint.hidden = known || Date.now() - current.since < HINT_AFTER;
        const at = state.place && state.path?.length ? state.path[state.reached || 0].name : state.place;
        chip.textContent = at ? T("You are at: ", "إنت عند: ") + at : T("Looking for a landmark…", "عم ندوّر على معلم…");
        chip.classList.toggle("og-found", Boolean(state.place));
        if (state.status !== "arrived") showTrail(state);
        // Keep the next landmark in view when there are many of them.
        strip.querySelector(".og-next")?.scrollIntoView({ block: "nearest", inline: "center" });
        const previous = state.lastStep ?? state.last_step;
        last.textContent = previous ? T("Last step: ", "آخر خطوة: ") + previous : "";
        if (debug && state.seen) seen.textContent = state.seen;
        // "Point the camera" is only a prompt: the camera keeps looking while it is said, and a landmark may cut it.
        const landmark = state.status !== "arrived" && state.status !== "no_route";
        if (fresh && state.text && landmark) {
          again.hidden = false;
          if (known) current.speak(state.text);
          else say(state.text);
        } else if (fresh && state.text) current.read();
        if (state.status === "arrived" || state.status === "no_route") {
          const speech = state.text;
          if (state.status === "arrived") {
            navigator.vibrate?.([300, 100, 300]);
            arrived(place, state.text, speech);
          } else {
            finished(T("No documented route", "ما في طريق موثّق"), state.text + T(" Ask staff for help.", " اطلب مساعدة موظف."), speech);
          }
        }
      }

      async function scan() {
        if (current !== run) return;
        if (Date.now() < talkUntil) {
          current.since = Date.now();
          current.timer = setTimeout(scan, 300);
          return;
        }
        try {
          if (!document.hidden && video.readyState >= 2 && video.videoWidth) {
            if (!current.session) {
              const initial = await call(base + "/start", { method: "POST", signal: current.abort.signal,
                headers: { "Content-Type": "application/json" }, body: JSON.stringify({ destination: place.id, mode, language: lang }) });
              if (current !== run) return;
              current.session = initial.session;
              current.since = Date.now();
              show(initial);
            }
            const scale = Math.min(1, 960 / Math.max(video.videoWidth, video.videoHeight));
            current.canvas.width = Math.round(video.videoWidth * scale);
            current.canvas.height = Math.round(video.videoHeight * scale);
            current.canvas.getContext("2d").drawImage(video, 0, 0, current.canvas.width, current.canvas.height);
            const frame = await new Promise(done => current.canvas.toBlob(done, "image/jpeg", 0.85));
            if (current !== run) return;
            const state = await call(base + "/frame", { method: "POST", body: frame, signal: current.abort.signal,
              headers: { "Content-Type": "image/jpeg", "X-Guide-Session": current.session } });
            if (current !== run) return;
            current.failures = 0;
            show(state);
          }
        } catch (error) {
          if (current !== run) return;
          if (error.final) return problem(error.message, retry);
          if (error.sessionExpired) current.session = null;
          current.failures++;
          chip.textContent = T("Reconnecting, then we keep looking…", "عم نرجّع الاتصال وبنكمّل البحث عن معلم…");
          chip.classList.remove("og-found");
          instruction.textContent = T("Stay where you are for a moment.", "وقّف مكانك لحظة.");
        }
        if (current === run) current.timer = setTimeout(scan, current.failures ? Math.min(5000, 500 * current.failures) : 80);
      }

      try {
        if (!navigator.mediaDevices) throw new Error(T("The camera needs a secure (https) link.", "الكاميرا بدها رابط آمن (https)."));
        const stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: "environment", width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false })
          .catch(() => { throw new Error(T("We could not open the camera. Allow it in your browser settings.", "ما قدرنا نفتح الكاميرا. اسمح للتطبيق يستخدمها من إعدادات المتصفح.")); });
        if (current !== run) return stream.getTracks().forEach(track => track.stop());
        current.stream = stream;
        video.srcObject = stream;
        await video.play();
        navigator.wakeLock?.request("screen").then(lock => {
          if (current === run) current.lock = lock; else lock.release();
        }).catch(() => {});
        if (current === run) scan();
      } catch (error) {
        if (current === run) problem(error.name === "TypeError" ? T("The guide is not available right now.", "خدمة الإرشاد مش متاحة هلأ.") : error.message, retry);
      }
    }

    async function load() {
      end();
      screen(make("h1", "", T("One moment…", "لحظة…")));
      try {
        const status = await call(statusUrl);
        places = status.destinations;
        photos = new Set(status.photos || []);
        disclaimer = status.disclaimer || disclaimer;
        home();
      } catch (error) {
        problem(error.name === "TypeError" ? T("The guide is not available right now.", "خدمة الإرشاد مش متاحة هلأ.") : error.message, load);
      }
    }

    root.classList.add("og-root");
    // The page translator must not rewrite single words of this screen: it is already in one language.
    root.setAttribute("translate", "no");
    root.dir = lang === "ar" ? "rtl" : "ltr";
    root.lang = lang;
    load();
    return { stop: end };
  },
};
