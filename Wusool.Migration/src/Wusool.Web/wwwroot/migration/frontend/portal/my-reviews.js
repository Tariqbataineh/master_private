// My Reviews + Write Review, rendered inside the main portal shell (same header, banner and theme as
// every other user page). Reviews are read and written through the same server endpoints as before;
// organizations see them in their portal and admins moderate them.
import { href, esc, toast } from "./components.js";
import { shell, heading, busy, confirmAction, safeDate } from "./ui.js";
import { refreshBookings, store } from "./store.js";
import { branches, institutions } from "./data.js";

const request = (path, options) => window.WusoolHttp.request(path, options);
const tag = (x) => ({ "If-Match": '"' + String(x.version).replaceAll("-", "") + '"' });
const isAr = () => document.documentElement.lang === "ar";
const L = (en, ar) => (isAr() ? ar : en);

const FEATURES = [
  ["Accessible Entrance", "مدخل مهيأ", "bi-door-open"],
  ["Entrance Ramp", "منحدر للمدخل", "bi-signpost"],
  ["Accessible Parking", "مواقف مهيأة", "bi-p-square"],
  ["Elevator", "مصعد", "bi-arrow-down-up"],
  ["Accessible Restroom", "دورة مياه مهيأة", "bi-badge-wc"],
  ["Staff Assistance", "مساعدة الموظفين", "bi-person-raised-hand"],
];
const featureLabel = (key) => { const f = FEATURES.find((x) => x[0] === key); return f ? L(f[0], f[1]) : key; };
const ACCURACY = [["Accurate", "دقيقة"], ["Partially Accurate", "دقيقة جزئيًا"], ["Not Accurate", "غير دقيقة"]];

async function myReviews() {
  const rows = [];
  for (let page = 1; page <= 50; page++) {
    const r = await request("/users/me/reviews?page=" + page + "&pageSize=100");
    rows.push(...(r?.items || []));
    if (!r?.items?.length || rows.length >= r.total) break;
  }
  return rows;
}

// Visit rows carry the organization/branch names even when the branch is not in the public catalog.
let visitById = new Map();
function placeOf(branchId, visitId) {
  const b = branches.find((x) => x.id === branchId);
  const v = visitById.get(visitId) || [...visitById.values()].find((x) => x.branchId === branchId);
  const org = institutions.find((o) => o.id === (b?.organizationId || v?.organizationId || v?.institutionId));
  // Visit names come as "Organization — Branch" (with English copies).
  const full = (isAr() ? v?.branchName : v?.branchNameEn || v?.branchName) || "";
  const [fullOrg, fullBranch] = full.includes(" — ") ? full.split(" — ") : ["", full];
  return {
    branch: b?.branchName || fullBranch || "",
    org: org?.name || b?.organizationName || v?.organizationName || fullOrg || L("Organization", "المؤسسة"),
    service: (isAr() ? v?.serviceName : v?.serviceNameEn || v?.serviceName) || "",
    orgId: org?.id || b?.organizationId || v?.organizationId,
  };
}

const stars = (n, cls = "") => {
  const v = Math.max(0, Math.min(5, Math.round(Number(n) || 0)));
  return `<span class="rv-stars ${cls}" aria-label="${v}/5">${[1, 2, 3, 4, 5].map((i) => `<i class="bi bi-star${i <= v ? "-fill" : ""}"></i>`).join("")}</span>`;
};

const completed = (b) => /^completed$/i.test(String(b.statusCode || b.status || ""));

// --------------------------------------------------
// My Reviews
// --------------------------------------------------
export async function renderMyReviews() {
  shell(`${heading(L("My Reviews", "تقييماتي"), L("Your experiences help other visitors — and organizations improve.", "تجربتك تساعد الزوار الآخرين وتساعد المؤسسات على التحسين."), { banner: "citadel" })}<div class="mr-page"><p class="ph-muted">${L("Loading…", "جارٍ التحميل…")}</p></div>`, "my-reviews");
  const [reviews, bookings] = await Promise.all([myReviews(), refreshBookings().catch(() => store.bookings() || [])]);
  visitById = new Map(bookings.map((b) => [b.id, b]));
  const reviewed = new Set(reviews.map((r) => r.visitId));
  const pending = bookings.filter((b) => completed(b) && !reviewed.has(b.id));
  const total = reviews.length;
  const avg = total ? reviews.reduce((a, r) => a + (Number(r.rating) || 0), 0) / total : 0;
  const rec = reviews.filter((r) => r.recommended === "Yes").length;
  const visible = reviews.filter((r) => /visible|published|approved/i.test(String(r.status || ""))).length;

  const root = document.querySelector(".mr-page");
  root.innerHTML = `
    <section class="mr-stats">
      <div class="mr-stat"><span class="mr-sico"><i class="bi bi-chat-square-text"></i></span><div><b>${total}</b><small>${L("Reviews written", "تقييمات كتبتها")}</small></div></div>
      <div class="mr-stat"><span class="mr-sico gold"><i class="bi bi-star-fill"></i></span><div><b>${total ? avg.toFixed(1) : "—"}</b><small>${L("Average rating", "متوسط تقييمك")}</small></div></div>
      <div class="mr-stat"><span class="mr-sico"><i class="bi bi-hand-thumbs-up"></i></span><div><b>${total ? Math.round((rec / total) * 100) + "%" : "—"}</b><small>${L("Recommended", "أوصيت بها")}</small></div></div>
      <div class="mr-stat"><span class="mr-sico"><i class="bi bi-eye"></i></span><div><b>${visible}</b><small>${L("Visible to the organization", "ظاهرة للمؤسسة")}</small></div></div>
    </section>

    ${pending.length ? `
    <section class="panel mr-pending">
      <div class="mr-head"><h2><i class="bi bi-hourglass-split"></i> ${L("Waiting for your review", "بانتظار تقييمك")}</h2><span class="rv-count">${pending.length}</span></div>
      <div class="mr-pgrid">${pending.map((b) => { const p = placeOf(b.branchId); return `
        <article class="mr-pcard">
          <div><strong>${esc(b.organizationName || p.org)}</strong><small><i class="bi bi-geo-alt"></i> ${esc(b.branchName || p.branch)} · <bdi>${esc(b.date || "")}</bdi></small><small><i class="bi bi-briefcase"></i> ${esc(b.serviceName || "")}</small></div>
          <a class="btn primary" href="${href("write-review", { visitId: b.id })}"><i class="bi bi-star"></i> ${L("Rate visit", "قيّم الزيارة")}</a>
        </article>`; }).join("")}</div>
    </section>` : ""}

    <section class="panel mr-list">
      <div class="mr-head">
        <h2>${L("Your reviews", "تقييماتك")}</h2>
        ${total ? `<div class="mr-tools"><label class="mr-search"><i class="bi bi-search"></i><input type="search" id="mr-q" placeholder="${esc(L("Search your reviews", "ابحث في تقييماتك"))}"></label>
          <select id="mr-sort" aria-label="${esc(L("Sort", "ترتيب"))}"><option value="new">${L("Newest first", "الأحدث أولاً")}</option><option value="high">${L("Highest rating", "الأعلى تقييمًا")}</option><option value="low">${L("Lowest rating", "الأقل تقييمًا")}</option></select></div>` : ""}
      </div>
      <div class="rv-grid mr-grid"></div>
    </section>`;

  const grid = root.querySelector(".mr-grid");
  const draw = () => {
    const q = (root.querySelector("#mr-q")?.value || "").trim().toLowerCase();
    const sort = root.querySelector("#mr-sort")?.value || "new";
    let list = reviews.filter((r) => { const p = placeOf(r.branchId, r.visitId); return !q || [r.title, r.comment, p.org, p.branch].join(" ").toLowerCase().includes(q); });
    list.sort((a, b) => sort === "high" ? b.rating - a.rating : sort === "low" ? a.rating - b.rating : Date.parse(b.createdAt) - Date.parse(a.createdAt));
    if (!total) {
      grid.innerHTML = `<div class="rv-empty"><i class="bi bi-chat-square-heart"></i><strong>${L("No reviews yet", "لا توجد تقييمات بعد")}</strong><p>${L("After a completed visit you can rate the place here.", "بعد إتمام زيارتك تقدر تقيّم المكان من هنا.")}</p><a class="btn primary" href="${href("my-visits")}">${L("Go to my bookings", "اذهب إلى حجوزاتي")}</a></div>`;
      return;
    }
    if (!list.length) { grid.innerHTML = `<p class="hp-none">${L("No review matches your search.", "لا يوجد تقييم مطابق.")}</p>`; return; }
    grid.innerHTML = list.map((r) => {
      const p = placeOf(r.branchId, r.visitId);
      const locked = /locked|approved/i.test(String(r.status || "")) && r.moderationLocked;
      return `<article class="rv-card mr-card" data-rating="${Math.round(r.rating)}">
        <header><span class="rv-avatar"><i class="bi bi-building"></i></span>
          <div><strong>${esc(p.org)}</strong><small>${p.branch ? `<i class="bi bi-geo-alt"></i> ${esc(p.branch)}${p.service ? " · " + esc(p.service) : ""}` : ""}</small><small><i class="bi bi-clock"></i> ${esc(safeDate(r.createdAt))}</small></div>
          ${stars(r.rating)}</header>
        ${r.title && r.title !== r.comment ? `<h3>${esc(r.title)}</h3>` : ""}
        <p>${esc(r.comment || "")}</p>
        ${(r.accessibilityFeatures || []).length ? `<div class="rv-chips">${r.accessibilityFeatures.map((f) => `<em><i class="bi bi-check2-circle"></i>${esc(featureLabel(f))}</em>`).join("")}</div>` : ""}
        ${r.photo?.url ? `<img class="mr-photo" src="${esc(r.photo.url)}" alt="" loading="lazy">` : ""}
        <footer>
          ${r.recommended === "Yes" ? `<span class="ok"><i class="bi bi-hand-thumbs-up-fill"></i> ${L("Recommended", "أوصيت به")}</span>` : r.recommended === "No" ? `<span class="no"><i class="bi bi-hand-thumbs-down"></i> ${L("Not recommended", "لم توصِ به")}</span>` : ""}
          ${r.informationAccuracy ? `<span class="info"><i class="bi bi-patch-check"></i> ${esc(L(r.informationAccuracy, (ACCURACY.find((a) => a[0] === r.informationAccuracy) || [, r.informationAccuracy])[1]))}</span>` : ""}
          <span class="mr-status" data-s="${esc(String(r.status || "").toLowerCase())}">${esc(statusText(r.status))}</span>
        </footer>
        ${locked ? "" : `<div class="mr-actions">
          <a class="btn soft" href="${href("write-review", { visitId: r.visitId })}"><i class="bi bi-pencil"></i> ${L("Edit", "تعديل")}</a>
          <button type="button" class="btn mr-del" data-del="${esc(r.id)}"><i class="bi bi-trash3"></i> ${L("Delete", "حذف")}</button>
        </div>`}
      </article>`;
    }).join("");
    grid.querySelectorAll("[data-del]").forEach((btn) => btn.onclick = () => {
      const r = reviews.find((x) => x.id === btn.dataset.del);
      confirmAction(L("Delete review", "حذف التقييم"), L("This review will be removed for you and the organization.", "سيتم حذف هذا التقييم عندك وعند المؤسسة."), async () => {
        await request("/users/me/reviews/" + r.id, { method: "DELETE", headers: tag(r) });
        toast(L("Review deleted.", "تم حذف التقييم."));
        renderMyReviews();
      });
    });
  };
  root.querySelector("#mr-q")?.addEventListener("input", draw);
  root.querySelector("#mr-sort")?.addEventListener("change", draw);
  draw();
}

function statusText(s) {
  const v = String(s || "").toLowerCase();
  if (/visible|published|approved/.test(v)) return L("Published", "منشور");
  if (/pending|review|submitted/.test(v)) return L("Under review", "قيد المراجعة");
  if (/hidden|rejected|removed/.test(v)) return L("Hidden by moderator", "مخفي من المشرف");
  return s || "";
}

// --------------------------------------------------
// Write / edit a review
// --------------------------------------------------
export async function renderWriteReview() {
  const params = new URLSearchParams(location.search);
  const visitId = params.get("visitId") || params.get("bookingId") || params.get("id");
  shell(`${heading(L("Rate your visit", "قيّم زيارتك"), L("Tell other visitors how accessible the place really was.", "أخبر الزوار الآخرين عن مدى سهولة الوصول فعلاً."), { banner: "citadel" })}<div class="wr-page"><p class="ph-muted">${L("Loading…", "جارٍ التحميل…")}</p></div>`, "my-visits");
  const [reviews, bookings] = await Promise.all([myReviews(), refreshBookings()]);
  visitById = new Map(bookings.map((b) => [b.id, b]));
  const root = document.querySelector(".wr-page");
  const booking = bookings.find((b) => b.id === visitId);
  if (!booking || !completed(booking)) {
    const choices = bookings.filter((b) => completed(b) && !reviews.some((r) => r.visitId === b.id));
    root.innerHTML = `<section class="panel rv-empty wr-missing"><i class="bi bi-calendar2-x"></i><strong>${L("Choose a completed visit", "اختر زيارة مكتملة")}</strong>
      <p>${L("You can rate a place after your visit is completed.", "تقدر تقيّم المكان بعد ما تكتمل زيارتك.")}</p>
      ${choices.length ? `<div class="mr-pgrid">${choices.map((b) => `<article class="mr-pcard"><div><strong>${esc(b.organizationName || placeOf(b.branchId).org)}</strong><small>${esc(b.branchName || "")} · <bdi>${esc(b.date || "")}</bdi></small></div><a class="btn primary" href="${href("write-review", { visitId: b.id })}">${L("Rate", "قيّم")}</a></article>`).join("")}</div>`
        : `<a class="btn primary" href="${href("my-visits")}">${L("Go to my bookings", "اذهب إلى حجوزاتي")}</a>`}</section>`;
    return;
  }
  const existing = reviews.find((r) => r.visitId === booking.id);
  const p = placeOf(booking.branchId);
  const v = existing || { rating: 0, title: "", comment: "", accessibilityFeatures: [], informationAccuracy: "", recommended: "" };
  root.innerHTML = `
    <form class="wr-form" novalidate>
      <aside class="panel wr-visit">
        <span class="wr-vico"><i class="bi bi-building-check"></i></span>
        <strong>${esc(booking.organizationName || p.org)}</strong>
        <small><i class="bi bi-geo-alt"></i> ${esc(booking.branchName || p.branch)}</small>
        <small><i class="bi bi-briefcase"></i> ${esc(booking.serviceName || "")}</small>
        <small><i class="bi bi-calendar-check"></i> <bdi>${esc(booking.date || "")} ${esc(booking.time || "")}</bdi></small>
        ${existing ? `<p class="wr-note"><i class="bi bi-pencil-square"></i> ${L("You're editing your existing review.", "أنت تعدّل تقييمك السابق.")}</p>` : ""}
        <p class="wr-note"><i class="bi bi-eye"></i> ${L("The organization sees your review and can improve its services.", "المؤسسة بتشوف تقييمك وبتقدر تحسّن خدماتها.")}</p>
      </aside>
      <section class="panel wr-main">
        <h2>${L("Overall rating", "التقييم العام")}</h2>
        <div class="wr-stars" role="radiogroup" aria-label="${esc(L("Rating", "التقييم"))}">
          ${[1, 2, 3, 4, 5].map((n) => `<button type="button" role="radio" data-star="${n}" aria-checked="${v.rating === n}" aria-label="${n}/5"><i class="bi bi-star-fill"></i></button>`).join("")}
          <span class="wr-star-label"></span>
        </div>

        <label class="field">${L("Title (optional)", "العنوان (اختياري)")}<input name="title" maxlength="120" value="${esc(v.title || "")}" placeholder="${esc(L("e.g. Easy entrance and helpful staff", "مثال: مدخل سهل وموظفين متعاونين"))}"></label>
        <label class="field">${L("Your experience", "تجربتك")}<textarea name="comment" required minlength="3" maxlength="500" rows="5" placeholder="${esc(L("What went well? What was difficult?", "شو كان منيح؟ وشو كان صعب؟"))}">${esc(v.comment || "")}</textarea><small class="wr-count"><span>0</span>/500</small></label>

        <h3 class="ph-sub">${L("What was available?", "شو كان متوفر؟")}</h3>
        <div class="wr-chips">${FEATURES.map(([k, ar, ic]) => `<label class="wr-chip"><input type="checkbox" name="feature" value="${esc(k)}" ${(v.accessibilityFeatures || []).includes(k) ? "checked" : ""}><span><i class="bi ${ic}"></i>${esc(L(k, ar))}</span></label>`).join("")}</div>

        <div class="wr-two">
          <div><h3 class="ph-sub">${L("Was our information accurate?", "هل كانت المعلومات دقيقة؟")}</h3>
            <div class="wr-seg">${ACCURACY.map(([k, ar]) => `<label><input type="radio" name="accuracy" value="${esc(k)}" ${v.informationAccuracy === k ? "checked" : ""}><span>${esc(L(k, ar))}</span></label>`).join("")}</div></div>
          <div><h3 class="ph-sub">${L("Would you recommend it?", "هل توصي به؟")}</h3>
            <div class="wr-seg">${[["Yes", "نعم", "bi-hand-thumbs-up"], ["No", "لا", "bi-hand-thumbs-down"]].map(([k, ar, ic]) => `<label><input type="radio" name="recommended" value="${k}" ${v.recommended === k ? "checked" : ""}><span><i class="bi ${ic}"></i> ${L(k, ar)}</span></label>`).join("")}</div></div>
        </div>

        <p class="wr-error" role="alert" hidden></p>
        <div class="wr-submit">
          <a class="btn soft" href="${href("my-reviews")}">${L("Cancel", "إلغاء")}</a>
          <button class="btn primary" type="submit"><i class="bi bi-send"></i> ${existing ? L("Save changes", "حفظ التعديلات") : L("Publish review", "نشر التقييم")}</button>
        </div>
      </section>
    </form>`;

  const form = root.querySelector("form");
  let rating = v.rating || 0;
  const labels = ["", L("Poor", "سيء"), L("Fair", "مقبول"), L("Good", "جيد"), L("Very good", "جيد جدًا"), L("Excellent", "ممتاز")];
  const paint = (n) => { form.querySelectorAll("[data-star]").forEach((b) => { b.classList.toggle("on", +b.dataset.star <= n); b.setAttribute("aria-checked", String(+b.dataset.star === rating)); }); form.querySelector(".wr-star-label").textContent = labels[n] || L("Tap a star", "اضغط على نجمة"); };
  form.querySelectorAll("[data-star]").forEach((b) => {
    b.onclick = () => { rating = +b.dataset.star; paint(rating); };
    b.onmouseenter = () => paint(+b.dataset.star);
    b.onmouseleave = () => paint(rating);
  });
  paint(rating);
  const comment = form.elements.comment, count = form.querySelector(".wr-count span");
  const upd = () => (count.textContent = comment.value.length); comment.oninput = upd; upd();
  const err = form.querySelector(".wr-error");
  form.onsubmit = async (e) => {
    e.preventDefault();
    const text = comment.value.trim();
    const problem = !rating ? L("Choose a star rating.", "اختر عدد النجوم.") : text.length < 3 ? L("Write at least 3 characters about your experience.", "اكتب 3 أحرف على الأقل عن تجربتك.") : "";
    err.hidden = !problem; err.textContent = problem;
    if (problem) return;
    if (!(await WusoolDialog.confirm(existing ? L("Save your changes to this review?", "حفظ تعديلاتك على هذا التقييم؟") : L("Publish this review? It becomes visible to the organization.", "نشر هذا التقييم؟ سيظهر للمنظمة."), { variant: existing ? "save" : "confirm", title: existing ? L("Save changes", "حفظ التعديلات") : L("Publish review", "نشر التقييم"), okText: existing ? L("Save", "حفظ") : L("Publish", "نشر") }))) return;
    busy(form.querySelector("[type=submit]"), async () => {
      const body = {
        bookingId: booking.id, rating, title: form.elements.title.value.trim() || null, comment: text,
        informationAccuracy: form.querySelector("[name=accuracy]:checked")?.value || null,
        recommended: form.querySelector("[name=recommended]:checked")?.value || null,
        accessibilityFeatures: [...form.querySelectorAll("[name=feature]:checked")].map((x) => x.value),
        photoMediaId: existing?.photo?.id || null,
      };
      await request("/users/me/reviews" + (existing ? "/" + existing.id : ""), { method: existing ? "PATCH" : "POST", headers: existing ? tag(existing) : {}, body });
      toast(existing ? L("Review updated.", "تم تحديث التقييم.") : L("Thanks! Your review was published.", "شكرًا! تم نشر تقييمك."));
      location.href = href("my-reviews");
    });
  };
}

// Old detail pages now open the matching page of the main portal.
export function redirectToBranch() {
  const params = new URLSearchParams(location.search);
  const id = params.get("id") || params.get("placeId") || params.get("branchId");
  const b = branches.find((x) => x.id === id);
  const org = b ? b.organizationId : institutions.find((o) => o.id === id)?.id;
  location.replace(org ? href("organization-services", b ? { id: org, branch: b.id } : { id: org }) : href("institutions"));
}
