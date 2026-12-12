"use strict";

(() => {
    if (document.getElementById("wusool-site-chat")) return;
    const ar = () => document.documentElement.lang.toLowerCase().startsWith("ar");
    const tr = (arabic, english) => ar() ? arabic : english;
    const make = (tag, text) => {
        const item = document.createElement(tag);
        if (text) item.textContent = text;
        return item;
    };
    const icon = (className, text) => {
        const item = make("span", text);
        item.className = className;
        item.setAttribute("aria-hidden", "true");
        return item;
    };
    const section = make("section");
    section.id = "wusool-site-chat";
    const open = make("button");
    open.type = "button";
    open.className = "wusool-chat-toggle";
    open.setAttribute("aria-expanded", "false");
    open.setAttribute("aria-controls", "wusool-chat-panel");
    open.append(icon("wusool-chat-orb", "✦"));
    const panel = make("div");
    panel.id = "wusool-chat-panel";
    panel.hidden = true;
    panel.setAttribute("role", "dialog");
    panel.setAttribute("aria-labelledby", "wusool-chat-title");
    const header = make("header");
    const brand = make("div");
    brand.className = "wusool-chat-brand";
    const title = make("div");
    const heading = make("h2");
    heading.id = "wusool-chat-title";
    const subtitle = make("span");
    title.append(heading, subtitle);
    brand.append(icon("wusool-chat-orb", "✦"), title);
    const controls = make("div");
    controls.className = "wusool-chat-controls";
    const minimize = make("button");
    const close = make("button");
    minimize.type = close.type = "button";
    minimize.append(icon("", "−"));
    close.append(icon("", "×"));
    controls.append(minimize, close);
    header.append(brand, controls);

    const body = make("div");
    body.className = "wusool-chat-body";
    const welcome = make("div");
    welcome.className = "wusool-chat-welcome";
    const greeting = make("h3");
    const intro = make("p");
    const suggestions = make("div");
    suggestions.className = "wusool-chat-suggestions";
    const places = make("button");
    places.type = "button";
    const visit = make("button");
    visit.type = "button";
    for (const [button, symbol] of [[places, "⌖"], [visit, "▦"]]) {
        button.append(icon("wusool-chat-suggestion-icon", symbol), make("span"), icon("wusool-chat-chevron", ""));
        suggestions.append(button);
    }
    welcome.append(icon("wusool-chat-orb", "✦"), greeting, intro, suggestions);
    const log = make("div");
    log.className = "wusool-chat-log";
    log.setAttribute("role", "log");
    log.setAttribute("aria-live", "polite");
    body.append(welcome, log);
    const form = make("form");
    const input = make("input");
    input.maxLength = 500;
    input.required = true;
    input.dir = "auto";
    const send = make("button");
    send.type = "submit";
    send.append(icon("wusool-chat-send-icon", ""));
    form.append(input, send);
    panel.append(header, body, form);
    section.append(open, panel);
    document.body.append(section);

    function labels() {
        section.dir = ar() ? "rtl" : "ltr";
        heading.textContent = tr("مساعد وصول", "Wusool assistant");
        subtitle.textContent = tr("مساعد ذكي", "Smart assistant");
        greeting.textContent = tr("أهلًا بك في وصول!", "Welcome to Wusool!");
        intro.textContent = tr("بقدر أساعدك تلاقي أماكن مهيّأة وتخطّط لزيارتك.", "I can help you find accessible places and plan your visit.");
        places.children[1].textContent = tr("دلّني على أماكن مهيّأة", "Find accessible places");
        visit.children[1].textContent = tr("ساعدني أخطّط لزيارة", "Help me plan a visit");
        open.setAttribute("aria-label", tr("افتح مساعد وصول", "Open Wusool assistant"));
        minimize.setAttribute("aria-label", tr("تصغير المحادثة", "Minimize chat"));
        close.setAttribute("aria-label", tr("إغلاق المحادثة", "Close chat"));
        send.setAttribute("aria-label", tr("إرسال", "Send"));
        input.placeholder = tr("اكتب سؤالك هون…", "Type your question…");
        input.setAttribute("aria-label", tr("رسالتك", "Your message"));
    }

    function add(text, mine, link, label) {
        const entry = make("p", text);
        entry.dir = "auto";
        if (mine) entry.className = "wusool-chat-own";
        if (link && /^\/(?:visitor|user)\/html\/[a-z-]+\.html$/.test(link)) {
            const anchor = make("a", label);
            anchor.href = link;
            entry.append(document.createElement("br"), anchor);
        }
        log.append(entry);
        body.scrollTop = body.scrollHeight;
    }

    function toggle(show) {
        panel.hidden = !show;
        open.setAttribute("aria-expanded", String(show));
        open.hidden = show;
        (show ? minimize : open).focus({ preventScroll: true });
    }
    open.addEventListener("click", () => toggle(panel.hidden));
    close.addEventListener("click", () => toggle(false));
    minimize.addEventListener("click", () => toggle(false));
    panel.addEventListener("keydown", event => { if (event.key === "Escape") toggle(false); });
    places.addEventListener("click", () => submit(places.children[1].textContent, places.children[1].textContent));
    visit.addEventListener("click", () => submit(visit.children[1].textContent, tr("ساعدني أحجز موعد لزيارة", "Help me book an appointment for a visit")));
    form.addEventListener("submit", async event => {
        event.preventDefault();
        const message = input.value.trim();
        if (message) await submit(message, message);
    });
    async function submit(label, message) {
        if (send.disabled) return;
        welcome.hidden = true;
        input.focus({ preventScroll: true });
        add(label, true);
        input.value = "";
        send.disabled = true;
        try {
            const response = await fetch("/api/site-chat", {
                method: "POST", headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ message, language: ar() ? "ar" : "en" })
            });
            if (!response.ok) throw new Error(String(response.status));
            const reply = await response.json();
            add(reply.message, false, reply.link, reply.label);
        } catch {
            add(tr("تعذّر إرسال السؤال. جرّب بعد قليل.", "Could not send your question. Try again shortly."), false);
        } finally {
            send.disabled = false;
        }
    }
    new MutationObserver(labels).observe(document.documentElement, { attributes: true, attributeFilter: ["lang"] });
    labels();
})();
