// AI indoor guide inside Track Visit. Unlocks once reception verifies the visitor's QR pass; the visitor takes a photo
// and the local Python guide answers "where am I / where do I go next". Photos are sent once
// and never stored.
const ar = () => document.documentElement.lang === "ar";
const T = (en, a) => (ar() ? a : en);
const esc = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);

async function csrf() {
  const r = await fetch("/api/auth/antiforgery", { credentials: "same-origin", cache: "no-store" });
  return (await r.json()).requestToken;
}
async function status(id) {
  const r = await fetch(`/api/bookings/${encodeURIComponent(id)}/ai-guide/status`, { credentials: "same-origin", cache: "no-store" });
  if (!r.ok) return { available: false };
  return r.json();
}
async function ask(id, blob) {
  const form = new FormData();
  form.append("file", blob, "guide.jpg");
  const r = await fetch(`/api/bookings/${encodeURIComponent(id)}/ai-guide?lang=${ar() ? "ar" : "en"}`, {
    method: "POST", credentials: "same-origin", body: form, headers: { "X-CSRF-TOKEN": await csrf() },
  });
  const data = await r.json().catch(() => ({}));
  if (!r.ok) throw Object.assign(new Error(data.message || T("The AI guide could not answer.", "تعذّر على المرشد الذكي الإجابة.")), { code: data.code, status: r.status });
  return data;
}
async function shrink(source, w, h) {
  const scale = Math.min(1, 1280 / Math.max(w, h));
  const c = document.createElement("canvas");
  c.width = Math.round(w * scale); c.height = Math.round(h * scale);
  c.getContext("2d").drawImage(source, 0, 0, c.width, c.height);
  return new Promise((res) => c.toBlob(res, "image/jpeg", 0.86));
}

export function mountAiGuide(host, bookingId) {
  const panel = document.createElement("section");
  panel.className = "tv-panel tv-ai";
  panel.setAttribute("aria-labelledby", "tv-ai-title");
  host.append(panel);
  let stream = null, timer = 0, lastResult = null, closed = false;
  const stopCamera = () => { stream?.getTracks().forEach((t) => t.stop()); stream = null; };
  const header = () => `
    <div class="tv-ai-head">
      <span class="tv-ai-ico" aria-hidden="true"><i class="bi bi-stars"></i></span>
      <div><h3 class="tv-panel-title" id="tv-ai-title">${T("AI Indoor Guide", "المرشد الذكي داخل الفرع")}</h3>
      <p class="tv-ai-sub">${T("Take a photo of what is in front of you and the AI tells you where to go next.", "صوّر ما أمامك ويخبرك الذكاء الاصطناعي إلى أين تتجه بعدها.")}</p></div>
      <span class="tv-ai-chip"><i class="bi bi-cpu"></i> Python · ${T("on-site AI", "ذكاء محلي")}</span>
    </div>`;

  let needsQr = true;
  function locked() {
    panel.dataset.state = "locked";
    if (!needsQr) {
      panel.innerHTML = header() + `
      <div class="tv-ai-locked">
        <span class="tv-ai-lock"><i class="bi bi-geo-alt"></i></span>
        <div><strong>${T("Opens after you confirm your arrival", "يفتح بعد ما تأكد وصولك")}</strong>
        <p>${T("On the appointment day, confirm your arrival and the camera guide unlocks here.", "بيوم الموعد أكّد وصولك، وبيفتح المرشد بالكاميرا هون.")}</p></div>
      </div>`;
      return;
    }
    panel.innerHTML = header() + `
      <div class="tv-ai-locked">
        <span class="tv-ai-lock"><i class="bi bi-qr-code-scan"></i></span>
        <div><strong>${T("Opens after your QR is verified", "يفتح بعد التحقق من رمز QR")}</strong>
        <p>${T("When you arrive, show your Visit QR Pass at reception. As soon as staff verify it, the camera guide unlocks here.", "عند وصولك اعرض بطاقة الزيارة (QR) على الاستقبال. فور تحقق الموظف منها يُفتح المرشد بالكاميرا هنا.")}</p>
        <ol class="tv-ai-mini"><li>${T("Arrive at the branch", "الوصول إلى الفرع")}</li><li>${T("Reception scans your QR", "الاستقبال يمسح رمزك")}</li><li>${T("Point your camera — get directions", "وجّه الكاميرا — واحصل على التوجيه")}</li></ol></div>
      </div>`;
  }

  function ready() {
    panel.dataset.state = "ready";
    panel.innerHTML = header() + `
      <div class="tv-ai-body">
        <div class="tv-ai-cam">
          <video playsinline muted></video>
          <img alt="" hidden>
          <div class="tv-ai-frame" aria-hidden="true"><i></i><i></i><i></i><i></i></div>
          <div class="tv-ai-scan" aria-hidden="true"></div>
          <div class="tv-ai-camoff" hidden><i class="bi bi-camera-video-off"></i><span data-camoff></span></div>
          <div class="tv-ai-controls">
            <label class="tv-ai-upload" title="${T("Upload a photo", "رفع صورة")}"><i class="bi bi-image"></i><input type="file" accept="image/*" capture="environment" hidden></label>
            <button type="button" class="tv-ai-shutter" aria-label="${T("Take photo and guide me", "التقط صورة ووجّهني")}"><span></span></button>
            <button type="button" class="tv-ai-flip" aria-label="${T("Switch camera", "تبديل الكاميرا")}" hidden><i class="bi bi-arrow-repeat"></i></button>
          </div>
        </div>
        <div class="tv-ai-out" aria-live="polite">
          <div class="tv-ai-empty"><i class="bi bi-signpost-split"></i>
            <strong>${T("Where are you now?", "أين أنت الآن؟")}</strong>
            <p>${T("Point the camera at the hall, signs or counters around you, then press the button.", "وجّه الكاميرا نحو القاعة أو اللافتات أو الكاونترات حولك ثم اضغط الزر.")}</p></div>
        </div>
      </div>`;
    const video = panel.querySelector("video"), img = panel.querySelector("img"), out = panel.querySelector(".tv-ai-out");
    let cams = [], camIndex = 0;
    async function startCamera() {
      stopCamera();
      try {
        const id = cams[camIndex]?.deviceId;
        stream = await navigator.mediaDevices.getUserMedia({ audio: false, video: { ...(id ? { deviceId: { exact: id } } : { facingMode: { ideal: "environment" } }), width: { ideal: 1280 } } });
        if (closed) return stopCamera();
        video.srcObject = stream; await video.play(); video.hidden = false; img.hidden = true;
        panel.querySelector(".tv-ai-camoff").hidden = true;
        if (!cams.length) cams = (await navigator.mediaDevices.enumerateDevices()).filter((d) => d.kind === "videoinput");
        panel.querySelector(".tv-ai-flip").hidden = cams.length < 2;
      } catch (e) {
        panel.querySelector(".tv-ai-camoff").hidden = false;
        panel.querySelector("[data-camoff]").textContent = e?.name === "NotAllowedError"
          ? T("Camera permission denied — use the photo button instead.", "تم رفض إذن الكاميرا — استخدم زر الصورة بدلاً من ذلك.")
          : T("Camera unavailable — use the photo button.", "الكاميرا غير متاحة — استخدم زر الصورة.");
      }
    }
    async function analyze(blob) {
      panel.dataset.busy = "1";
      out.innerHTML = `<div class="tv-ai-loading"><div class="tv-ai-orb"><span></span><span></span><span></span></div>
        <strong>${T("Analyzing your surroundings…", "جارٍ تحليل المكان من حولك…")}</strong>
        <p>${T("The on-site AI is reading signs, doors and paths.", "الذكاء المحلي يقرأ اللافتات والأبواب والممرات.")}</p></div>`;
      try { lastResult = await ask(bookingId, blob); render(lastResult); }
      catch (e) {
        out.innerHTML = `<div class="tv-ai-error"><i class="bi bi-exclamation-triangle"></i><strong>${esc(e.message)}</strong>
          <button type="button" class="btn soft" data-retry>${T("Try again", "حاول مجددًا")}</button></div>`;
        out.querySelector("[data-retry]").onclick = () => { img.hidden = true; video.hidden = false; };
      } finally { delete panel.dataset.busy; }
    }
    function render(r) {
      const conf = { high: T("High confidence", "ثقة عالية"), medium: T("Medium confidence", "ثقة متوسطة"), low: T("Low confidence", "ثقة منخفضة") }[r.confidence] || r.confidence;
      out.innerHTML = `
        <div class="tv-ai-result">
          <div class="tv-ai-where"><span class="tv-ai-label">${T("Where you are", "أين أنت")}</span><p>${esc(r.whereYouAre)}</p>
            <span class="tv-ai-conf" data-level="${esc(r.confidence)}">${esc(conf)}</span></div>
          ${r.destination?.service ? `<div class="tv-ai-dest"><i class="bi bi-flag"></i>${T("Destination", "وجهتك")}: <strong>${esc(r.destination.service)}</strong></div>` : ""}
          <ol class="tv-ai-steps">${(r.steps || []).map((s, i) => `<li><span class="n">${i + 1}</span><div><strong>${esc(s.instruction)}</strong>${s.landmark ? `<small><i class="bi bi-geo"></i> ${esc(s.landmark)}</small>` : ""}</div></li>`).join("")}</ol>
          ${r.accessibility?.length ? `<div class="tv-ai-tips ok"><span class="tv-ai-label"><i class="bi bi-universal-access"></i> ${T("Accessibility", "إمكانية الوصول")}</span><ul>${r.accessibility.map((x) => `<li>${esc(x)}</li>`).join("")}</ul></div>` : ""}
          ${r.hazards?.length ? `<div class="tv-ai-tips warn"><span class="tv-ai-label"><i class="bi bi-cone-striped"></i> ${T("Watch out", "انتبه")}</span><ul>${r.hazards.map((x) => `<li>${esc(x)}</li>`).join("")}</ul></div>` : ""}
          ${r.askStaff ? `<div class="tv-ai-staff"><i class="bi bi-person-raised-hand"></i>${T("Ask a staff member near you — your booking includes assistance or the AI is not fully sure.", "اطلب المساعدة من أقرب موظف — حجزك يشمل مساعدة أو أن الذكاء غير متأكد تمامًا.")}</div>` : ""}
          <div class="tv-ai-actions">
            <button type="button" class="btn primary" data-speak><i class="bi bi-volume-up"></i> ${T("Read aloud", "اقرأ بصوت")}</button>
            <button type="button" class="btn soft" data-again><i class="bi bi-camera"></i> ${T("New photo", "صورة جديدة")}</button>
          </div>
          <p class="tv-ai-disclaimer">${esc(r.disclaimer)}</p>
        </div>`;
      out.querySelector("[data-again]").onclick = () => { img.hidden = true; video.hidden = !stream; if (!stream) startCamera(); };
      out.querySelector("[data-speak]").onclick = () => speak(r);
    }
    function speak(r) {
      const text = [r.whereYouAre, ...(r.steps || []).map((s, i) => `${i + 1}. ${s.instruction}`), ...(r.hazards || [])].join(". ");
      if(!window.WusoolVoice){window.WusoolVoice={speak(t){const s=document.createElement('script');s.src='/assets/wusool-voice.js';s.onload=()=>window.WusoolVoice.speak(t);document.head.append(s);},stop(){}};}
      window.WusoolVoice.speak(text);
    }
    panel.querySelector(".tv-ai-shutter").onclick = async () => {
      if (panel.dataset.busy) return;
      if (!stream || !video.videoWidth) { panel.querySelector("input[type=file]").click(); return; }
      const blob = await shrink(video, video.videoWidth, video.videoHeight);
      img.src = URL.createObjectURL(blob); img.hidden = false; video.hidden = true;
      analyze(blob);
    };
    panel.querySelector(".tv-ai-flip").onclick = () => { camIndex = (camIndex + 1) % cams.length; startCamera(); };
    panel.querySelector("input[type=file]").onchange = async (e) => {
      const file = e.target.files?.[0]; if (!file) return;
      const bmp = await createImageBitmap(file).catch(() => null);
      const blob = bmp ? await shrink(bmp, bmp.width, bmp.height) : file;
      img.src = URL.createObjectURL(blob); img.hidden = false; video.hidden = true;
      analyze(blob); e.target.value = "";
    };
    startCamera();
  }

  async function check() {
    if (closed) return;
    const s = await status(bookingId).catch(() => ({ available: false }));
    if (s.available) { clearInterval(timer); if (panel.dataset.state !== "ready") ready(); }
    else if (panel.dataset.state !== "locked" || needsQr !== (s.needsQr !== false)) { needsQr = s.needsQr !== false; locked(); }
  }
  locked(); check();
  timer = setInterval(check, 12000);
  return () => { closed = true; clearInterval(timer); stopCamera(); window.WusoolVoice?.stop?.(); };
}

// Orange Coding Academy Irbid has its own guide for the inside of the building: the visitor photographs where they are,
// picks the manager's office, reception, kitchen, bathroom, coaches' room or training room, and gets written and spoken
// directions.  It needs no QR step, so it is offered as soon as the booking exists (not for cancelled visits).
const ORANGE_IRBID_BRANCH = "e79ef41c-9994-5be0-9f11-0fd188676d1a";
export function isOrangeIrbid(branch) {
  if (String(branch?.id || "").toLowerCase() === ORANGE_IRBID_BRANCH) return true;
  const text = [branch?.name, branch?.nameEn, branch?.branchName, branch?.branchNameEn].filter(Boolean).join(" ");
  return /orange|\u0623\u0648\u0631\u0646\u062c|\u0623\u0648\u0631\u0627\u0646\u062c/i.test(text)
    && /academy|\u0623\u0643\u0627\u062f\u064a\u0645\u064a\u0629/i.test(text)
    && /irbid|\u0625\u0631\u0628\u062f/i.test(text);
}

export function mountAcademyGuide(host, booking, branch) {
  if (!host || !isOrangeIrbid(branch)) return () => {};
  const status = String(booking?.status || "").toLowerCase();
  if (["cancelled", "no-show"].includes(status)) return () => {};
  const href = `/visitor/html/academy-guide.html?visit=${encodeURIComponent(booking.id)}&guidance=${encodeURIComponent(booking.guidanceMethod || "both")}`;
  const panel = document.createElement("section");
  panel.className = "tv-panel tv-ai tv-academy-guide";
  panel.setAttribute("aria-labelledby", "tv-academy-title");
  const draw = () => {
    panel.innerHTML = `
      <div class="tv-ai-head">
        <span class="tv-ai-ico" aria-hidden="true"><i class="bi bi-signpost-split"></i></span>
        <div><h3 class="tv-panel-title" id="tv-academy-title">${T("Inside the Academy – Find My Way", "داخل الأكاديمية – دلّني على الطريق")}</h3>
        <p class="tv-ai-sub">${T("Choose your destination and point your live camera at academy landmarks to get directions.", "اختار وجهتك ووجّه الكاميرا المباشرة نحو معالم الأكاديمية حتى يوصلك الإرشاد.")}</p></div>
      </div>
      <div class="tv-ai-actions"><a class="btn primary" id="tv-academy-open" href="${esc(href)}"><i class="bi bi-signpost-split"></i> ${T("Open the academy guide", "افتح دليل الأكاديمية")}</a></div>`;
  };
  draw();
  host.prepend(panel);
  document.addEventListener("wusool:preferences", draw);
  return () => { document.removeEventListener("wusool:preferences", draw); panel.remove(); };
}
