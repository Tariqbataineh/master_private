// One profile page: Personal Information, Accessibility, Favorites and Language & Appearance are in-page tabs
// (#info, #access, #favorites, #display). Each tab saves through the same server APIs the old pages used.
const ar = () => document.documentElement.lang === "ar";
const T = (en, a) => (ar() ? a : en);
const esc = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
const TABS = ["info", "access", "favorites", "display"];

async function csrf() { return (await (await fetch("/api/auth/antiforgery", { credentials: "same-origin", cache: "no-store" })).json()).requestToken; }
async function api(path, options = {}) {
  const headers = { Accept: "application/json", ...(options.headers || {}) };
  if (options.method && options.method !== "GET") headers["X-CSRF-TOKEN"] = await csrf();
  if (options.body !== undefined) headers["Content-Type"] = "application/json";
  const r = await fetch(path, { credentials: "same-origin", cache: "no-store", ...options, headers, body: options.body === undefined ? undefined : JSON.stringify(options.body) });
  const data = await r.json().catch(() => ({}));
  if (!r.ok) throw Object.assign(new Error(data.message || data.title || T("The change could not be saved.", "تعذّر حفظ التغيير.")), { status: r.status, code: data.code });
  return { data, etag: r.headers.get("ETag") };
}
function flash(panel, text, ok = true) {
  const n = panel.querySelector(".ph-flash"); if (!n) return;
  n.textContent = text; n.dataset.ok = ok ? "1" : "0"; n.hidden = false;
  clearTimeout(n._t); n._t = setTimeout(() => (n.hidden = true), 2600);
}

/* ---------------- Accessibility ---------------- */
async function renderAccess(panel) {
  const current = window.WusoolUserPreferences?.accessibility?.() || {};
  const s = { size: current.size || "normal", contrast: !!current.contrast, motion: !!current.motion, focus: !!current.focus, magnify: !!current.magnify };
  const toggles = [
    ["contrast", "bi-circle-half", T("High contrast", "تباين عالٍ"), T("Stronger colors and borders for easier reading.", "ألوان وحدود أقوى لقراءة أسهل.")],
    ["motion", "bi-pause-circle", T("Reduce motion", "تقليل الحركة"), T("Turn off animations and moving effects.", "إيقاف الحركات والتأثيرات المتحركة.")],
    ["focus", "bi-bounding-box-circles", T("Strong focus outline", "إطار تركيز واضح"), T("A clear outline on the element you are on.", "إطار واضح حول العنصر الذي تقف عليه.")],
    ["magnify", "bi-zoom-in", T("Magnifier", "المكبّر"), T("Enlarge text and controls when you hover them.", "تكبير النصوص والأزرار عند المرور عليها.")],
  ];
  panel.innerHTML = `
    <div class="ph-head"><span class="ph-ico"><i class="bi bi-universal-access"></i></span><div><h2>${T("Accessibility Settings", "إعدادات إمكانية الوصول")}</h2>
      <p>${T("Changes apply instantly on every page and are saved to your account.", "التغييرات تُطبَّق فورًا على كل الصفحات وتُحفظ في حسابك.")}</p></div></div>
    <h3 class="ph-sub">${T("Text size", "حجم النص")}</h3>
    <div class="ph-seg" role="radiogroup" aria-label="${T("Text size", "حجم النص")}">
      ${[["normal", "A", T("Normal", "عادي")], ["large", "A+", T("Large", "كبير")], ["xlarge", "A++", T("Extra large", "كبير جدًا")]].map(([v, a, l]) =>
        `<button type="button" role="radio" data-size="${v}" aria-checked="${s.size === v}"><b data-v="${v}">${a}</b><span>${l}</span></button>`).join("")}
    </div>
    <h3 class="ph-sub">${T("Display aids", "أدوات العرض")}</h3>
    <div class="ph-toggles">${toggles.map(([k, ic, t, d]) => `
      <label class="ph-toggle"><span class="ph-tico"><i class="bi ${ic}"></i></span><span class="txt"><strong>${t}</strong><small>${d}</small></span>
      <input type="checkbox" data-flag="${k}" ${s[k] ? "checked" : ""}><span class="ph-sw" aria-hidden="true"></span></label>`).join("")}</div>
    <h3 class="ph-sub">${T("How should we guide you?", "كيف تفضّل أن نوجّهك؟")}</h3>
    <div class="ph-seg ph-guide" role="radiogroup">
      ${[["text", "bi-card-text", T("Text", "نص")], ["voice", "bi-volume-up", T("Voice", "صوت")], ["both", "bi-collection", T("Both", "كلاهما")]].map(([v, ic, l]) =>
        `<button type="button" role="radio" data-guide="${v}" aria-checked="false"><i class="bi ${ic}"></i><span>${l}</span></button>`).join("")}
    </div>
    <p class="ph-flash" role="status" hidden></p>`;
  const save = async () => {
    try {
      window.WusoolUserPreferences?.applyAccessibility?.(s);
      await window.WusoolUserPreferences?.saveAccessibility?.(s);
      flash(panel, T("Saved — applied on every page.", "تم الحفظ — مطبّق على كل الصفحات."));
    } catch (e) { flash(panel, e.message, false); }
  };
  panel.querySelectorAll("[data-size]").forEach((b) => b.onclick = () => {
    s.size = b.dataset.size; panel.querySelectorAll("[data-size]").forEach((x) => x.setAttribute("aria-checked", x === b)); save();
  });
  panel.querySelectorAll("[data-flag]").forEach((c) => c.onchange = () => { s[c.dataset.flag] = c.checked; save(); });
  // Guidance method lives with the access needs; keep the selected needs/routes untouched.
  let needs = null, needsTag = null;
  try { const r = await api("/api/users/me/access-needs"); needs = r.data; needsTag = r.etag; } catch { needs = null; }
  const mark = (v) => panel.querySelectorAll("[data-guide]").forEach((x) => x.setAttribute("aria-checked", x.dataset.guide === v));
  if (needs?.exists) mark(needs.guidanceMethod);
  panel.querySelectorAll("[data-guide]").forEach((b) => b.onclick = async () => {
    const body = { guidanceMethod: b.dataset.guide, accessibilityNeeds: [...(needs?.accessibilityNeeds || [])], routePreferences: [...(needs?.routePreferences || [])] };
    try {
      const r = await api("/api/users/me/access-needs", { method: "PUT", body, headers: needs?.exists && needsTag ? { "If-Match": needsTag } : { "If-None-Match": "*" } });
      needs = r.data; needsTag = r.etag; mark(b.dataset.guide); flash(panel, T("Guidance preference saved.", "تم حفظ طريقة التوجيه."));
    } catch (e) { flash(panel, e.message, false); }
  });
}

/* ---------------- Favorites ---------------- */
async function renderFavorites(panel, href) {
  panel.innerHTML = `<div class="ph-head"><span class="ph-ico"><i class="bi bi-heart"></i></span><div><h2>${T("Favorites", "المفضلة")}</h2>
    <p>${T("Organizations and services you saved for quick access.", "المؤسسات والخدمات التي حفظتها للوصول السريع.")}</p></div></div>
    <div class="ph-fav-grid"><p class="ph-muted">${T("Loading…", "جارٍ التحميل…")}</p></div><p class="ph-flash" role="status" hidden></p>`;
  const grid = panel.querySelector(".ph-fav-grid");
  const draw = (items) => {
    grid.innerHTML = items.length ? items.map((it) => {
      const kind = it.kind || it.type || (it.serviceId ? "service" : "organization");
      const id = it.id || it.targetId || it.organizationId;
      const name = it.name || it.title || it.serviceName || it.organizationName || "";
      const sub = it.organizationName && it.organizationName !== name ? it.organizationName : it.branchName || it.city || "";
      const orgId = it.organizationId || (kind === "organization" ? id : "");
      const link = orgId ? href("organization-services", { id: orgId }) : href("service-directory");
      return `<article class="ph-fav" data-kind="${esc(kind)}"><span class="ph-fav-ico"><i class="bi ${kind === "organization" ? "bi-buildings" : "bi-briefcase"}"></i></span>
        <div><strong>${esc(name)}</strong>${sub ? `<small>${esc(sub)}</small>` : ""}<em>${kind === "organization" ? T("Organization", "مؤسسة") : T("Service", "خدمة")}</em></div>
        <div class="ph-fav-act"><a class="btn soft" href="${esc(link)}">${T("Open", "فتح")}</a>
        <button type="button" class="ph-fav-x" data-unfav="${esc(kind)}|${esc(id)}" aria-label="${T("Remove", "إزالة")}"><i class="bi bi-heartbreak"></i></button></div></article>`;
    }).join("") : `<div class="ph-empty"><i class="bi bi-heart"></i><strong>${T("No favorites yet", "لا توجد مفضلة بعد")}</strong>
      <p>${T("Tap the heart on any organization or service to keep it here.", "اضغط القلب على أي مؤسسة أو خدمة لتظهر هنا.")}</p><a class="btn primary" href="${href("institutions")}">${T("Explore organizations", "استكشف المؤسسات")}</a></div>`;
    grid.querySelectorAll("[data-unfav]").forEach((b) => b.onclick = async () => {
      const [kind, id] = b.dataset.unfav.split("|");
      try { const r = await api(`/api/users/me/portal/favorites/${encodeURIComponent(kind)}/${encodeURIComponent(id)}`, { method: "DELETE" }); draw(r.data.items || []); flash(panel, T("Removed from favorites.", "أُزيلت من المفضلة.")); }
      catch (e) { flash(panel, e.message, false); }
    });
  };
  try { draw((await api("/api/users/me/portal/favorites")).data.items || []); }
  catch (e) { grid.innerHTML = `<p class="ph-muted">${esc(e.message)}</p>`; }
}

/* ---------------- Language & Appearance ---------------- */
function renderDisplay(panel) {
  const lang = window.WusoolPreferences?.language || document.documentElement.lang || "en";
  const theme = window.WusoolTheme?.preference || "system";
  panel.innerHTML = `
    <div class="ph-head"><span class="ph-ico"><i class="bi bi-palette"></i></span><div><h2>${T("Language & Appearance", "اللغة والمظهر")}</h2>
      <p>${T("Choose how Wusool looks and speaks to you. Saved to your account.", "اختر كيف يبدو وصول وبأي لغة يخاطبك. يُحفظ في حسابك.")}</p></div></div>
    <h3 class="ph-sub">${T("Language", "اللغة")}</h3>
    <div class="ph-cards">${[["en", "English", "Aa", "Left to right"], ["ar", "العربية", "أب", "من اليمين إلى اليسار"]].map(([v, l, g, d]) =>
      `<button type="button" class="ph-card" data-lang="${v}" aria-pressed="${lang === v}"><span class="ph-glyph">${g}</span><strong>${l}</strong><small>${d}</small><i class="bi bi-check-circle-fill ph-check"></i></button>`).join("")}</div>
    <h3 class="ph-sub">${T("Theme", "المظهر")}</h3>
    <div class="ph-cards">${[["light", T("Light", "فاتح"), "bi-sun"], ["dark", T("Dark", "داكن"), "bi-moon-stars"], ["system", T("System", "حسب الجهاز"), "bi-laptop"]].map(([v, l, ic]) =>
      `<button type="button" class="ph-card ph-theme" data-theme="${v}" aria-pressed="${theme === v}"><span class="ph-prev" data-t="${v}"><i></i><i></i><i></i></span><strong><i class="bi ${ic}"></i> ${l}</strong><i class="bi bi-check-circle-fill ph-check"></i></button>`).join("")}</div>
    <p class="ph-flash" role="status" hidden></p>`;
  panel.querySelectorAll("[data-lang]").forEach((b) => b.onclick = async () => {
    try { await window.WusoolPreferences?.setLanguage?.(b.dataset.lang); location.hash = "display"; renderDisplay(panel); flash(panel, T("Language saved.", "تم حفظ اللغة.")); }
    catch (e) { flash(panel, e.message, false); }
  });
  panel.querySelectorAll("[data-theme]").forEach((b) => b.onclick = async () => {
    try { await window.WusoolTheme?.set?.(b.dataset.theme, b); panel.querySelectorAll("[data-theme]").forEach((x) => x.setAttribute("aria-pressed", x === b)); flash(panel, T("Theme saved.", "تم حفظ المظهر.")); }
    catch (e) { flash(panel, e.message, false); }
  });
}

export function mountProfileHub(href) {
  const menu = document.querySelector(".profile-menu");
  const info = document.querySelector(".profile-card");
  if (!menu || !info) return;
  const layout = info.parentElement;
  const panels = {};
  for (const tab of ["access", "favorites", "display"]) {
    const p = document.createElement("section");
    p.className = "panel ph-panel"; p.dataset.ptab = tab; p.hidden = true;
    layout.append(p); panels[tab] = p;
  }
  const links = [...menu.querySelectorAll("a")];
  const tabOf = (a) => TABS[links.indexOf(a)] || "info";
  links.forEach((a) => { a.setAttribute("href", "#" + tabOf(a)); a.setAttribute("role", "tab"); });
  menu.setAttribute("role", "tablist");
  const loaded = {};
  const show = (tab) => {
    if (!TABS.includes(tab)) tab = "info";
    links.forEach((a) => { const on = tabOf(a) === tab; a.classList.toggle("active", on); a.setAttribute("aria-selected", on); on ? a.setAttribute("aria-current", "page") : a.removeAttribute("aria-current"); });
    info.hidden = tab !== "info";
    for (const [k, p] of Object.entries(panels)) p.hidden = k !== tab;
    if (tab !== "info" && !loaded[tab]) {
      loaded[tab] = true;
      ({ access: renderAccess, favorites: renderFavorites, display: renderDisplay })[tab](panels[tab], href);
    }
  };
  links.forEach((a) => a.addEventListener("click", (e) => { e.preventDefault(); history.replaceState(null, "", "#" + tabOf(a)); show(tabOf(a)); }));
  window.__wusoolProfileShow = show;
  if (!window.__wusoolProfileHash) { window.__wusoolProfileHash = true; addEventListener("hashchange", () => window.__wusoolProfileShow?.(location.hash.slice(1))); }
  show(location.hash.slice(1));
}
