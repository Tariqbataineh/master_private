
import {
  header,
  href,
  esc,
  icon,
  empty,
  modal,
  toast,
} from "./components.js";

import {
  store,
  api,
  errorText,
  refreshAccount,
} from "./store.js";

// --------------------------------------------------
// Current page
// --------------------------------------------------

export const page =
  document.body.dataset.page || "user-dashboard";

let pageCleanup = () => {};

// --------------------------------------------------
// Page cleanup
// --------------------------------------------------

export function setCleanup(fn) {
  pageCleanup = fn || (() => {});
}

// --------------------------------------------------
// Application shell
// --------------------------------------------------

export function shell(content, active = page, cls = "") {
  pageCleanup();
  pageCleanup = () => {};
  // Glossy midnight-teal portal theme (portal-glass.css) for every page the shell renders.
  document.documentElement.classList.add("wusool-glass");

  document.querySelector("#app").innerHTML = `
    <div class="app-shell">
      ${header(active)}

      <main
        id="main-content"
        class="page ${cls}"
        tabindex="-1"
      >
        ${content}
      </main>

      <footer class="user-footer">
        <a href="${href("user-dashboard")}">
          Wusool
        </a>

        <span
          data-en="Accessible visits, together."
          data-ar="زيارات ميسّرة، معًا."
        >
          ${
            document.documentElement.lang === "ar"
              ? "زيارات ميسّرة، معًا."
              : "Accessible visits, together."
          }
        </span>
      </footer>
    </div>
  `;

  bindShared();
}

// --------------------------------------------------
// Page heading
// --------------------------------------------------

// Cinematic page header: banner art (decorative) + title, optional subtitle and action buttons.
// options.actions is trusted markup built by the page; options.banner picks the artwork.
const banners = {
  city: "/migration/frontend/portal/portal-banner-city.webp",
  citadel: "/migration/frontend/portal/portal-banner-citadel.webp",
};

export const heading = (title, subtitle = "", options = {}) => `
  <div class="page-heading glass-hero ${options.compact ? "glass-hero-compact" : ""}">
    <img class="glass-hero-art" src="${banners[options.banner] || banners.city}" alt="" aria-hidden="true" decoding="async">
    <div class="glass-hero-copy">
      <h1>${esc(title)}</h1>

      ${
        subtitle
          ? `<p>${esc(subtitle)}</p>`
          : ""
      }
    </div>
    ${options.actions ? `<div class="glass-hero-actions">${options.actions}</div>` : ""}
  </div>
`;

// --------------------------------------------------
// Shared interactions
// --------------------------------------------------

export function bindShared() {
  // Mobile navigation menu
  document
    .querySelector("[data-menu]")
    ?.addEventListener("click", (event) => {
      const opened = document
        .querySelector(".header")
        .classList.toggle("menu-open");

      event.currentTarget.setAttribute(
        "aria-expanded",
        opened,
      );
    });

  // Logout
  document
    .querySelector("[data-logout]")
    ?.addEventListener("click", async (event) => {
      await busy(event.currentTarget,()=>store.logout());
    });

  // Read the page aloud in the page's current language.
  bindReadPage(document.querySelector("[data-read-page]"));

  // Notifications live in a header dropdown (there is no separate notifications page).
  const bell = document.querySelector("[data-notifications]");
  if (bell) {
    const isAr = () => document.documentElement.lang === "ar";
    const L = (en, ar) => (isAr() ? ar : en);
    let panel = null;
    const close = () => { panel?.remove(); panel = null; bell.setAttribute("aria-expanded", "false"); };
    const place = () => {
      if (!panel) return;
      const r = bell.getBoundingClientRect(), w = Math.min(380, innerWidth - 24);
      panel.style.width = w + "px";
      panel.style.top = Math.round(r.bottom + 10) + "px";
      const left = isAr() ? r.left : r.right - w;
      panel.style.left = Math.round(Math.max(12, Math.min(left, innerWidth - w - 12))) + "px";
    };
    const open = async () => {
      panel = document.createElement("div");
      panel.className = "wn-panel";
      panel.setAttribute("role", "dialog");
      panel.setAttribute("aria-label", L("Notifications", "الإشعارات"));
      panel.innerHTML = `<div class="wn-head"><strong>${L("Notifications", "الإشعارات")}</strong><button type="button" class="wn-x" aria-label="${L("Close", "إغلاق")}">${icon("close")}</button></div><div class="wn-list"><p class="wn-empty">${L("Loading…", "جارٍ التحميل…")}</p></div>`;
      document.body.append(panel);
      bell.setAttribute("aria-expanded", "true");
      place();
      panel.querySelector(".wn-x").onclick = close;
      try {
        const response = await fetch("/api/users/me/notifications?page=1&pageSize=30", { credentials: "same-origin", cache: "no-store", headers: { Accept: "application/json" } });
        if (!response.ok) throw new Error(L("Notifications could not be loaded.", "تعذّر تحميل الإشعارات."));
        const rows = ((await response.json()).items || [])
          .sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt));
        if (!panel) return;
        panel.querySelector(".wn-list").innerHTML = rows.length
          ? rows.map((n) => {
              const career = n.kind === "recruitment" || /interview|exam|offer|application|vacanc|job|مقابلة|امتحان|عرض|طلب توظيف|وظيف/i.test(`${n.title} ${n.message}`);
              const link = n.bookingId ? `<a class="wn-act" href="${href("my-visits", { track: n.bookingId })}">${L("View visit", "عرض الزيارة")}</a>`
                : career ? `<a class="wn-act" href="${href("recruitment")}">${L("Open recruitment", "فتح التوظيف")}</a>` : "";
              const kind = n.bookingId ? "visit" : career ? "career" : "info";
              const unread = n.status && !/read/i.test(n.status);
              return `<article class="wn-item${unread ? " unread" : ""}" data-kind="${kind}"><span class="wn-dot" aria-hidden="true"></span><div><strong>${esc(n.title)}</strong>${n.message && n.message.trim() !== String(n.title || "").trim() ? `<p>${esc(n.message)}</p>` : ""}<small>${esc(safeDate(n.createdAt))}</small>${link}</div></article>`;
            }).join("")
          : `<div class="wn-none">${icon("bell")}<strong>${L("You're all caught up", "لا توجد إشعارات جديدة")}</strong><p>${L("Booking and recruitment updates will appear here.", "ستظهر هنا تحديثات الحجوزات والتوظيف.")}</p></div>`;
      } catch (error) {
        if (panel) panel.querySelector(".wn-list").innerHTML = `<p class="wn-empty">${esc(errorText(error))}</p>`;
      }
    };
    if (location.hash === "#notifications") setTimeout(() => { history.replaceState(null, "", location.pathname + location.search); open(); }, 500);
    bell.setAttribute("aria-haspopup", "dialog");
    bell.setAttribute("aria-expanded", "false");
    bell.addEventListener("click", (event) => { event.stopPropagation(); panel ? close() : open(); });
    document.addEventListener("click", (event) => { if (panel && !panel.contains(event.target) && !bell.contains(event.target)) close(); });
    document.addEventListener("keydown", (event) => { if (event.key === "Escape" && panel) { close(); bell.focus(); } });
    addEventListener("resize", place);
    addEventListener("scroll", place, { passive: true });
  }

  // Shared favorite buttons
  bindFavorites();

  // Keyboard navigation for tabs
  document
    .querySelectorAll('[role="tablist"]')
    .forEach((list) => {
      list.addEventListener("keydown", (event) => {
        if (
          ![
            "ArrowLeft",
            "ArrowRight",
            "Home",
            "End",
          ].includes(event.key)
        ) {
          return;
        }

        const buttons = [
          ...list.querySelectorAll('[role="tab"]'),
        ];

        let index = buttons.indexOf(
          document.activeElement,
        );

        if (index < 0) return;

        event.preventDefault();

        index =
          event.key === "Home"
            ? 0
            : event.key === "End"
              ? buttons.length - 1
              : (
                  index +
                  (event.key === "ArrowLeft" ? 1 : -1) +
                  buttons.length
                ) % buttons.length;

        buttons[index].focus();
        buttons[index].click();
      });
    });
}

// --------------------------------------------------
// Favorite buttons
// --------------------------------------------------

export function bindFavorites(
  root = document,
  onChange,
) {
  root
    .querySelectorAll("[data-favorite]")
    .forEach((button) => {
      button.onclick = async () => {
        if (button.disabled) return;

        button.disabled = true;

        try {
          await store.toggleFavorite(
            button.dataset.favorite,
          );

          const selected = store
            .favorites()
            .includes(button.dataset.favorite);

          root
            .querySelectorAll("[data-favorite]")
            .forEach((element) => {
              if (
                element.dataset.favorite !==
                button.dataset.favorite
              ) {
                return;
              }

              element.classList.toggle(
                "selected",
                selected,
              );

              element.setAttribute(
                "aria-pressed",
                selected,
              );

              element.setAttribute(
                "aria-label",
                selected
                  ? "Remove from Favorites"
                  : "Add to Favorites",
              );

              if (
                element.classList.contains("heart")
              ) {
                element.innerHTML = icon(
                  selected
                    ? "heartFill"
                    : "heart",
                );
              }
            });

          onChange?.();

          toast(
            selected
              ? "Added to Favorites"
              : "Removed from Favorites",
          );
        } catch (error) {
          toast(errorText(error));
        } finally {
          button.disabled = false;
        }
      };
    });
}

// --------------------------------------------------
// Search forms
// --------------------------------------------------

export function bindSearch(callback) {
  document
    .querySelectorAll("[data-search-form]")
    .forEach((form) => {
      form.addEventListener("submit", (event) => {
        event.preventDefault();

        callback(
          form
            .querySelector("input")
            .value.trim(),
        );
      });
    });
}

// --------------------------------------------------
// Tabs
// --------------------------------------------------

export function bindTabs(attribute, callback) {
  document
    .querySelectorAll(`[data-${attribute}]`)
    .forEach((button) => {
      button.onclick = () => {
        document
          .querySelectorAll(`[data-${attribute}]`)
          .forEach((element) => {
            element.classList.toggle(
              "active",
              element === button,
            );

            element.setAttribute(
              "aria-selected",
              element === button,
            );

            element.tabIndex =
              element === button ? 0 : -1;
          });

        callback(
          button.getAttribute(
            "data-" + attribute,
          ),
        );
      };
    });
}

// --------------------------------------------------
// Button loading and error handling
// --------------------------------------------------

export async function busy(button, fn) {
  if (button?.disabled) return;

  if (button) {
    button.disabled = true;

    button.setAttribute(
      "aria-busy",
      "true",
    );
  }

  try {
    return await fn();
  } catch (error) {
    toast(errorText(error));
    return null;
  } finally {
    if (button?.isConnected) {
      button.disabled = false;
      button.removeAttribute("aria-busy");
    }
  }
}

// --------------------------------------------------
// Confirmation popup
// --------------------------------------------------

export const confirmAction = (
  title,
  text,
  action,
) => {
  const dialog = modal(
    title,
    `<p>${esc(text)}</p>`,
    {
      footer: `
        <button
          class="btn primary"
          data-confirm
        >
          Confirm
        </button>
      `,
    },
  );

  dialog.host
    .querySelector("[data-confirm]")
    .onclick = (event) =>
      busy(event.currentTarget, async () => {
        await action();
        dialog.close();
      });

  return dialog;
};

// --------------------------------------------------
// Date formatting
// --------------------------------------------------

export function safeDate(iso) {
  if (!iso) return "";

  const date = new Date(iso);

  if (Number.isNaN(+date)) {
    return "";
  }

  const language =
    document.documentElement.lang === "ar"
      ? "ar"
      : "en";

  return new Intl.DateTimeFormat(language, {
    dateStyle: "medium",
    timeStyle: "short",
    numberingSystem: "latn",
    timeZone: "Asia/Amman",
  }).format(date);
}


// --------------------------------------------------
// Read page aloud (Web Speech API)
// --------------------------------------------------
// The visible page text is read in short pieces (long single utterances stop early in some
// browsers), in Arabic or English to match the page. Press again to stop. Nothing is sent to a server.
const reader = { active: false, button: null, watching: false };

function readerText() {
  const root = document.querySelector("main") || document.querySelector(".app-shell") || document.body;
  const skip = "header,nav,footer,dialog:not([open]),script,style,noscript,svg,select,textarea,.visually-hidden,.sr-only,[aria-hidden='true'],[hidden],.wusool-preferences,.toast,[data-read-skip]";
  // Text is grouped by its nearest block, so a paragraph with links or bold words is read as one sentence.
  const block = "h1,h2,h3,h4,h5,h6,p,li,dt,dd,th,td,label,figcaption,blockquote,summary,legend,button,a,div,section,article,aside";
  const groups = new Map();
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const value = node.nodeValue.replace(/\s+/g, " ");
    if (!value.trim()) continue;
    const parent = node.parentElement;
    if (!parent || parent.closest(skip) || !parent.getClientRects().length) continue;
    const owner = parent.closest(block) || parent;
    groups.set(owner, (groups.get(owner) || "") + value);
  }
  const seen = new Set();
  const lines = [];
  for (const raw of groups.values()) {
    const text = raw.replace(/\s+/g, " ").trim();
    if (text.length < 2 || seen.has(text)) continue;
    seen.add(text);
    lines.push(/[.!?؟:،]$/.test(text) ? text : text + ".");
  }
  return lines.join(" ");
}

function readerChunks(text) {
  const parts = text.match(/[^.!?؟]+[.!?؟]*/g) || [text];
  const chunks = [];
  let current = "";
  for (const part of parts) {
    if ((current + part).length > 220 && current) { chunks.push(current.trim()); current = ""; }
    current += part;
  }
  if (current.trim()) chunks.push(current.trim());
  return chunks;
}

function readerVoices() {
  const now = window.speechSynthesis.getVoices();
  if (now.length) return Promise.resolve(now);
  return new Promise((resolve) => {
    const done = () => resolve(window.speechSynthesis.getVoices());
    window.speechSynthesis.addEventListener("voiceschanged", done, { once: true });
    setTimeout(done, 1200);
  });
}

function readerPaint() {
  const button = reader.button;
  if (!button) return;
  const ar = document.documentElement.lang === "ar";
  const label = reader.active ? (ar ? "إيقاف القراءة" : "Stop reading") : (ar ? "اقرأ الصفحة" : "Read page");
  button.setAttribute("aria-pressed", String(reader.active));
  button.setAttribute("aria-label", reader.active ? label : (ar ? "قراءة الصفحة بصوت عالٍ" : "Read this page aloud"));
  button.title = label;
  button.classList.toggle("is-reading", reader.active);
  button.querySelector("i").className = "bi " + (reader.active ? "bi-stop-fill" : "bi-volume-up");
  button.querySelector(".read-page-label").textContent = label;
}

function readerStop() {
  reader.active = false;
  if ("speechSynthesis" in window) window.speechSynthesis.cancel();
  readerPaint();
}

async function readerStart() {
  const ar = document.documentElement.lang === "ar";
  if (!("speechSynthesis" in window)) { toast(ar ? "القراءة الصوتية غير مدعومة في هذا المتصفح." : "Read aloud is not supported in this browser."); return; }
  const text = readerText();
  if (!text) { toast(ar ? "لا يوجد نص لقراءته في هذه الصفحة." : "There is no text to read on this page."); return; }
  const locale = ar ? "ar-JO" : "en-US";
  const voices = await readerVoices();
  const voice = voices.find((v) => v.lang.toLowerCase() === locale.toLowerCase())
    || voices.find((v) => v.lang.toLowerCase().startsWith(ar ? "ar" : "en"));
  if (ar && !voice) toast("لا يوجد صوت عربي مثبت على هذا الجهاز؛ قد تكون القراءة غير واضحة.");
  window.speechSynthesis.cancel();
  reader.active = true;
  readerPaint();
  const chunks = readerChunks(text);
  chunks.forEach((chunk, index) => {
    const speech = new SpeechSynthesisUtterance(chunk);
    speech.lang = locale;
    if (voice) speech.voice = voice;
    speech.rate = 0.95;
    if (index === chunks.length - 1) speech.onend = () => { if (reader.active) readerStop(); };
    speech.onerror = (event) => { if (event.error !== "interrupted" && event.error !== "canceled") readerStop(); };
    window.speechSynthesis.speak(speech);
  });
}

function bindReadPage(button) {
  if (!button) return;
  reader.button = button;
  readerPaint();
  button.addEventListener("click", () => (reader.active ? readerStop() : readerStart()));
  if (reader.watching) return;
  reader.watching = true;
  // A language change relabels the button and stops reading in the old language.
  new MutationObserver(() => { if (reader.active) readerStop(); else readerPaint(); })
    .observe(document.documentElement, { attributes: true, attributeFilter: ["lang"] });
  window.addEventListener("pagehide", readerStop);
  document.addEventListener("keydown", (event) => { if (event.key === "Escape" && reader.active) readerStop(); });
}
