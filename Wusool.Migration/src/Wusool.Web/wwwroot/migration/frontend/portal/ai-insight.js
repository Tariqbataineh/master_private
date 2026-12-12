// "Accessibility & AI Analysis" for a branch: local Python detector reads the branch's published photos and the reported
// features and returns a score, feature-by-feature evidence, strengths, concerns and visitor tips (cached server-side).
const ar = () => document.documentElement.lang === "ar";
const T = (en, a) => (ar() ? a : en);
const esc = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
const FEATURES = {
  entrance: ["Entrance", "المدخل", "bi-door-open"], ramp: ["Ramp", "منحدر", "bi-signpost-2"], steps: ["Steps", "الدرج", "bi-bar-chart-steps"],
  automaticDoors: ["Automatic doors", "أبواب تلقائية", "bi-arrows-expand-vertical"], wideDoors: ["Wide doors", "أبواب واسعة", "bi-arrows-expand"],
  parking: ["Accessible parking", "مواقف مهيأة", "bi-p-square"], handrails: ["Handrails", "درابزين", "bi-grip-horizontal"],
  signage: ["Clear signage", "لافتات واضحة", "bi-signpost-split"], lighting: ["Lighting", "الإضاءة", "bi-lightbulb"],
  elevator: ["Elevator", "مصعد", "bi-building-up"], seating: ["Seating", "أماكن جلوس", "bi-person-workspace"], tactilePaving: ["Tactile paving", "ممرات لمسية", "bi-grid-3x3"],
};
const STATUS = { visible: ["Seen in photos", "ظاهر في الصور", "ok"], notVisible: ["Not seen in photos", "غير ظاهر في الصور", "no"], unclear: ["Unclear", "غير واضح", "maybe"] };
// "Steps" is a barrier: seeing steps is the concern, and no visible steps is the good outcome.
const STEP_STATUS = { visible: ["Steps present", "يوجد درج", "no"], notVisible: ["No steps seen", "لا يظهر درج", "ok"], unclear: ["Unclear", "غير واضح", "maybe"] };
const statusOf = (f) => (f.key === "steps" ? STEP_STATUS : STATUS)[f.status] || STATUS.unclear;

function lightbox(items, start) {
  let i = start;
  const d = document.createElement("dialog");
  d.className = "ai-lb";
  const draw = () => {
    d.innerHTML = `<button type="button" class="ai-lb-x" aria-label="${T("Close", "إغلاق")}"><i class="bi bi-x-lg"></i></button>
      ${items.length > 1 ? `<button type="button" class="ai-lb-nav prev" aria-label="${T("Previous", "السابق")}"><i class="bi bi-chevron-left"></i></button><button type="button" class="ai-lb-nav next" aria-label="${T("Next", "التالي")}"><i class="bi bi-chevron-right"></i></button>` : ""}
      <figure><img src="${esc(items[i].url)}" alt="${T("Analyzed photo", "صورة تم تحليلها")} ${i + 1}"><figcaption><i class="bi bi-stars"></i> ${T("Photo analyzed by the on-site AI", "صورة حلّلها الذكاء الاصطناعي المحلي")} · ${i + 1}/${items.length}</figcaption></figure>`;
    d.querySelector(".ai-lb-x").onclick = () => d.close();
    d.querySelector(".prev")?.addEventListener("click", () => { i = (i - 1 + items.length) % items.length; draw(); });
    d.querySelector(".next")?.addEventListener("click", () => { i = (i + 1) % items.length; draw(); });
  };
  draw();
  d.addEventListener("click", (e) => { if (e.target === d) d.close(); });
  d.addEventListener("close", () => d.remove());
  d.addEventListener("keydown", (e) => { if (e.key === "ArrowRight") d.querySelector(".next")?.click(); if (e.key === "ArrowLeft") d.querySelector(".prev")?.click(); });
  document.body.append(d);
  d.showModal();
}

export function mountInsight(host, branchId) {
  host.className = "ai-insight";
  let token = 0;
  const load = async (refresh = false) => {
    const mine = ++token;
    host.innerHTML = `<div class="ai-ins-loading"><div class="ai-ins-orb"><span></span><span></span><span></span></div>
      <strong>${T("The on-site AI is studying this branch…", "الذكاء الاصطناعي المحلي يدرس هذا الفرع…")}</strong>
      <p>${T("Reading the entrance, ramps, doors and signs in the published photos. The first analysis can take up to a minute.", "يقرأ المدخل والمنحدرات والأبواب واللافتات في الصور المنشورة. التحليل الأول قد يستغرق حتى دقيقة.")}</p>
      <div class="ai-ins-bar"><i></i></div></div>`;
    try {
      const r = await fetch(`/api/users/me/branches/${encodeURIComponent(branchId)}/ai-insight?lang=${ar() ? "ar" : "en"}${refresh ? "&refresh=true" : ""}`, { credentials: "same-origin", cache: "no-store" });
      const data = await r.json().catch(() => ({}));
      if (mine !== token) return;
      if (!r.ok) throw Object.assign(new Error(data.message || T("The AI analysis is unavailable right now.", "تحليل الذكاء الاصطناعي غير متاح حاليًا.")), { code: data.code });
      render(data);
    } catch (e) {
      if (mine !== token) return;
      host.innerHTML = `<div class="ai-ins-error"><i class="bi bi-${e.code === "NO_PHOTOS" ? "images" : "exclamation-triangle"}"></i><strong>${esc(e.message)}</strong>
        ${e.code === "NO_PHOTOS" ? `<p>${T("Once the organization publishes photos of its entrance, the AI can analyze them here.", "عندما تنشر المؤسسة صورًا لمدخلها سيحللها الذكاء الاصطناعي هنا.")}</p>` : `<button type="button" class="btn soft" data-retry>${T("Try again", "حاول مجددًا")}</button>`}</div>`;
      host.querySelector("[data-retry]")?.addEventListener("click", () => load());
    }
  };
  const render = (d) => {
    const hasScore = typeof d.score === "number" && Number.isFinite(d.score);
    const score = Math.max(0, Math.min(100, Number(d.score) || 0));
    const level = score >= 70 ? "good" : score >= 45 ? "mid" : "low";
    const verdict = { good: T("Good visible accessibility", "إمكانية وصول جيدة ظاهريًا"), mid: T("Partly accessible", "إمكانية وصول جزئية"), low: T("Limited accessibility", "إمكانية وصول محدودة") }[level];
    const feats = d.features || [];
    const count = (k) => feats.filter((f) => statusOf(f)[2] === k).length;
    const photos = d.photoItems || [];
    const when = d.analyzedAt ? new Date(d.analyzedAt).toLocaleString(ar() ? "ar-JO" : "en-GB", { dateStyle: "medium", timeStyle: "short" }) : "";
    const list = (title, icon, items, cls) => items?.length ? `<div class="ai-ins-col ${cls}"><h4><i class="bi ${icon}"></i>${title}</h4><ul>${items.map((x) => `<li>${esc(x)}</li>`).join("")}</ul></div>` : "";
    host.innerHTML = `
      <div class="ai-ins-hero">
        ${photos.length ? `<div class="ai-ins-gallery">
          <button type="button" class="ai-ins-main" data-photo="0" aria-label="${T("Open analyzed photo", "فتح الصورة المحللة")}">
            <img src="${esc(photos[0].url)}" alt="${T("Analyzed photo", "صورة تم تحليلها")}" loading="lazy">
            <span class="ai-ins-scan" aria-hidden="true"><i></i><i></i><i></i><i></i></span>
            <span class="ai-ins-tag"><i class="bi bi-stars"></i> ${T("Analyzed by AI", "حلّلها الذكاء الاصطناعي")}</span>
            <span class="ai-ins-zoom"><i class="bi bi-arrows-fullscreen"></i></span>
          </button>
          ${photos.length > 1 ? `<div class="ai-ins-thumbs">${photos.map((p, i) => `<button type="button" data-photo="${i}"><img src="${esc(p.url)}" alt="" loading="lazy"></button>`).join("")}</div>` : ""}
        </div>` : ""}
        <div class="ai-ins-score">
          <span class="ai-ins-chip"><i class="bi bi-stars"></i> ${T("AI accessibility reading", "قراءة الذكاء الاصطناعي لإمكانية الوصول")}</span>
          ${hasScore ? `
          <div class="ai-ins-scorerow">
            <div class="ai-ins-ring" data-level="${level}" style="--p:${score}"><div><b>${score}</b><small>/100</small></div></div>
            <div><h4>${verdict}</h4>
              <div class="ai-ins-scale" aria-hidden="true"><span class="low"></span><span class="mid"></span><span class="good"></span><i style="--p:${score}"></i></div>
              <div class="ai-ins-scale-l"><span>${T("Limited", "محدودة")}</span><span>${T("Partial", "جزئية")}</span><span>${T("Good", "جيدة")}</span></div></div>
          </div>
          ` : `<p class="ai-ins-unscored">${T("No accessibility score from these photos", "ما في درجة لإمكانية الوصول من هاي الصور")}</p>`}
          <p class="ai-ins-summary">${esc(d.summary)}</p>
          <div class="ai-ins-stats">
            <div data-s="ok"><b>${count("ok")}</b><span>${T("Positive", "إيجابي")}</span></div>
            <div data-s="no"><b>${count("no")}</b><span>${T("Missing / barrier", "غير ظاهر / عائق")}</span></div>
            <div data-s="maybe"><b>${count("maybe")}</b><span>${T("Unclear", "غير واضح")}</span></div>
          </div>
        </div>
      </div>
      ${feats.length ? `<div class="ai-ins-sec"><h4><i class="bi bi-ui-checks-grid"></i> ${T("What the AI checked", "ما فحصه الذكاء الاصطناعي")}</h4>
        <div class="ai-ins-legend"><span data-s="ok">${T("Positive", "إيجابي")}</span><span data-s="no">${T("Missing or barrier", "غير ظاهر أو عائق")}</span><span data-s="maybe">${T("Unclear from photos", "غير واضح من الصور")}</span></div></div>
      <div class="ai-ins-grid">${feats.map((f) => { const m = FEATURES[f.key] || [f.key, f.key, "bi-dot"]; const s = statusOf(f);
        return `<div class="ai-ins-feat" data-s="${s[2]}"><span class="ico"><i class="bi ${m[2]}"></i></span><div><strong>${T(m[0], m[1])}</strong><em>${T(s[0], s[1])}</em>${f.evidence ? `<small>${esc(f.evidence)}</small>` : ""}</div></div>`; }).join("")}</div>` : ""}
      <div class="ai-ins-cols">
        ${list(T("Strengths", "نقاط القوة"), "bi-hand-thumbs-up", d.strengths, "good")}
        ${list(T("Concerns", "ملاحظات"), "bi-exclamation-circle", d.concerns, "warn")}
        ${list(T("Tips for your visit", "نصائح لزيارتك"), "bi-lightbulb", d.tips, "tip")}
      </div>
      <div class="ai-ins-foot">
        <span><i class="bi bi-images"></i> ${d.photos} ${T(d.photoSource === "branch" ? "branch photo(s)" : "building photo(s)", d.photoSource === "branch" ? "صورة للفرع" : "صورة للمبنى")}</span>
        <span><i class="bi bi-cpu"></i> ${esc(d.model)}</span>
        ${when ? `<span><i class="bi bi-clock-history"></i> ${esc(when)}</span>` : ""}
        <button type="button" class="ai-ins-refresh" data-refresh><i class="bi bi-arrow-clockwise"></i> ${T("Re-analyze", "إعادة التحليل")}</button>
        <p><i class="bi bi-info-circle"></i> ${esc(d.disclaimer)}</p>
      </div>`;
    host.querySelector("[data-refresh]").onclick = () => load(true);
    host.querySelectorAll("[data-photo]").forEach((b) => b.addEventListener("click", () => lightbox(photos, Number(b.dataset.photo))));
  };
  load();
  return () => { token++; };
}
