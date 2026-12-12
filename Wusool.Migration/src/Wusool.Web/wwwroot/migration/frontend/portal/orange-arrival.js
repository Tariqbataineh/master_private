// Orange Coding Academy Irbid: when the visitor reaches the branch, the map in Track Visit gives its place to the
// indoor camera guide. Arrival comes from the booking journey, from the QR check-in at reception, or from a precise
// shared GPS position at the branch. The camera guide itself opens when the server allows it: after reception verifies
// the QR pass for an assisted visit, or after the visitor confirms arrival for a visit without assistance.
import "./orange-guide.js";

const BRANCH = "e79ef41c-9994-5be0-9f11-0fd188676d1a";
const GPS_MAX_ACCURACY = 30; // metres reported by the device
const GPS_RADIUS = 50;       // metres from the branch
const T = (en, ar) => (document.documentElement.lang === "ar" ? ar : en);

export const hasArrivalGuide = (branch) => String(branch?.id || "").toLowerCase() === BRANCH;

export function metres(a, b) {
  const rad = (v) => (v * Math.PI) / 180;
  const h = Math.sin(rad(b.lat - a.lat) / 2) ** 2
    + Math.cos(rad(a.lat)) * Math.cos(rad(b.lat)) * Math.sin(rad(b.lng - a.lng) / 2) ** 2;
  return 12742000 * Math.asin(Math.sqrt(h));
}

export function atBranch(o) {
  if (!o || o.state !== "active") return false;
  const values = [o.latitude, o.longitude, o.accuracy, o.destination?.latitude, o.destination?.longitude];
  if (values.some((v) => v === null || v === undefined || v === "" || !Number.isFinite(Number(v)))) return false;
  return Number(o.accuracy) <= GPS_MAX_ACCURACY && metres({ lat: Number(o.latitude), lng: Number(o.longitude) },
    { lat: Number(o.destination.latitude), lng: Number(o.destination.longitude) }) <= GPS_RADIUS;
}

async function read(url) {
  const r = await fetch(url, { credentials: "same-origin", cache: "no-store" });
  return r.ok ? r.json() : null;
}

function styles() {
  if (document.querySelector("link[data-orange-guide]")) return;
  const link = document.createElement("link");
  link.rel = "stylesheet";
  link.href = "/migration/frontend/portal/orange-guide.css";
  link.dataset.orangeGuide = "";
  document.head.append(link);
}

const el = (tag, className, text) => {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text) node.textContent = text;
  return node;
};
const button = (className, text, action) => {
  const node = el("button", "og-button " + className, text);
  node.type = "button";
  node.addEventListener("click", action);
  return node;
};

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

// panel: the location section of Track Visit. It keeps the map; the guide is laid over its place and removed again.
export function mountArrival({ panel, bookingId, others, showPass, delay = 2600, interval = 4000 }) {
  styles();
  const id = encodeURIComponent(bookingId);
  const layout = panel.parentElement;
  const title = panel.querySelector(".tv-panel-title");
  let mapTitle = "";
  const host = el("div", "og-arrival");
  host.hidden = true;
  host.setAttribute("translate", "no");
  const back = el("div", "og-reopen");
  back.hidden = true;
  panel.append(host, back);

  let booking = null, view = "map", dismissed = false, verified = false, gpsHits = 0;
  let guide = null, openTimer = 0, closed = false, busy = false;

  const finished = () => ["completed", "cancelled", "no-show"].includes(String(booking?.status || "").toLowerCase().replaceAll(" ", "-"));
  const declared = () => ["arrived", "serving"].includes(booking?.journeyState) || String(booking?.status || "").toLowerCase().replaceAll(" ", "-") === "in-progress";

  function swap(on) {
    if (title && on && !mapTitle) { mapTitle = title.textContent; title.textContent = T("Indoor guide", "دليل الداخل"); }
    if (title && !on && mapTitle) { title.textContent = mapTitle; mapTitle = ""; }
    host.hidden = !on;
    panel.classList.toggle("og-swapped", on);
    layout?.classList.toggle("og-layout", on);
    if (others) others.hidden = on;
  }

  function stopGuide() {
    clearTimeout(openTimer);
    openTimer = 0;
    guide?.stop();
    guide = null;
  }

  function showMap() {
    stopGuide();
    view = "map";
    swap(false);
    host.replaceChildren();
  }

  function leave() {
    dismissed = true;
    showMap();
    back.replaceChildren(button("og-primary", T("Open the indoor guide", "افتح دليل الداخل"), () => {
      dismissed = false;
      back.hidden = true;
      view = "map";
      arrive(true);
    }));
    back.hidden = false;
  }

  const backButton = () => button("og-secondary og-back-map", T("Back to the map", "ارجع للخريطة"), leave);

  function welcome() {
    view = "welcome";
    const card = el("div", "og-arrived og-welcome");
    card.setAttribute("role", "status");
    card.append(checkMark(),
      el("h4", "og-welcome-title", T("You have arrived", "لقد وصلت إلى المكان")),
      el("p", "og-enjoy", T("Enjoy your time", "استمتع بوقتك")),
      el("p", "og-motto", T("We work for you", "نحن نعمل من أجلك")));
    const assisted = Boolean(booking?.requiresAssistant);
    const next = el("p", "og-next-step", verified
      ? T("Opening the indoor guide…", "عم نفتح دليل الداخل…")
      : assisted
        ? T("Show your visit QR pass at reception. The camera guide opens here as soon as staff verify it.",
            "ورّي رمز QR تبع زيارتك للاستقبال. أول ما يأكده الموظف، بيفتح دليل الكاميرا هون لحاله.")
        : T("Confirm your arrival with “I'm on My Way” then “I Have Arrived”. The camera guide opens here on its own.",
            "أكّد وصولك: اكبس «أنا في الطريق» وبعدها «وصلت». دليل الكاميرا بيفتح هون لحاله."));
    const actions = el("div", "og-side-actions");
    if (!verified && assisted && showPass) actions.append(button("og-primary", T("Show my QR pass", "اعرض رمز QR"), showPass));
    actions.append(backButton());
    const side = el("section", "og-card og-side");
    side.append(next, actions);
    const done = el("section", "og-card og-welcome-card");
    done.append(card);
    const split = el("div", "og-split");
    split.append(done, side);
    host.dir = document.documentElement.lang === "ar" ? "rtl" : "ltr";
    host.replaceChildren(split);
    swap(true);
    host.scrollIntoView({ block: "nearest" });
    if (verified) openTimer = setTimeout(openGuide, delay);
  }

  function openGuide() {
    openTimer = 0;
    if (closed || view !== "welcome") return;
    view = "guide";
    const root = el("div");
    host.dir = document.documentElement.lang === "ar" ? "rtl" : "ltr";
    host.replaceChildren(root, backButton());
    guide = window.OrangeGuide.mount(root, bookingId);
  }

  function arrive(force) {
    if (closed || finished() || (dismissed && !force)) return;
    if (view === "map") welcome();
    else if (view === "welcome" && verified && !openTimer) welcome();
  }

  async function check() {
    if (closed || busy || document.hidden || !booking) return;
    if (finished()) {
      back.hidden = true;
      if (view !== "map") showMap();
      return;
    }
    busy = true;
    try {
      if (!verified) {
        const s = await read(`/api/bookings/${id}/ai-guide/status`);
        verified = Boolean(s?.available);
      }
      if (!verified && !declared() && view === "map") {
        const position = await read(`/user/actions/bookings/${id}/outdoor`);
        gpsHits = atBranch(position) ? gpsHits + 1 : 0;
      }
      if (closed) return;
      // Two precise readings in a row: one stray GPS point must not replace the map.
      if (verified || declared() || gpsHits >= 2) arrive(false);
    } catch {
      // The map stays; the next check tries again.
    } finally {
      busy = false;
    }
  }

  const timer = setInterval(check, interval);

  return {
    update(value) { booking = value; check(); },
    dispose() {
      closed = true;
      clearInterval(timer);
      stopGuide();
      swap(false);
      host.remove();
      back.remove();
    },
  };
}
