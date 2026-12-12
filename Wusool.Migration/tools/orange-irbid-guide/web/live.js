"use strict";

const $ = id => document.getElementById(id);
const video = $("camera");
const audio = $("voice");
let live = null;

async function fetchJson(path, options) {
  const response = await fetch(path, options);
  if (!response.ok) throw new Error(String(response.status));
  return response.json();
}

function render(run, state) {
  if (run !== live || state.revision < run.revision) return;
  run.revision = state.revision;
  if (state.seen) {
    run.frames = (run.frames || 0) + 1;
    $("seen").hidden = false;
    $("seen").textContent = "لقطة " + run.frames + ": " + state.seen;
  }
  $("route").hidden = false;
  $("place").hidden = !state.place;
  $("place").textContent = state.place ? "إنت عند: " + state.place : "";
  $("count").hidden = state.step === null;
  $("count").textContent = state.step === null ? "" : "الخطوة " + state.step + " من " + state.total;
  if ($("instruction").textContent !== state.text) $("instruction").textContent = state.text;
  $("last").hidden = !state.last_step;
  $("last").textContent = state.last_step ? "آخر خطوة: " + state.last_step : "";
  audio.hidden = !state.audio;
  if (state.audio && audio.getAttribute("src") !== state.audio) {
    audio.pause();
    audio.setAttribute("src", state.audio);
  }
  if (state.play_audio) audio.play().catch(() => {});
}

function stop(message = "") {
  const run = live;
  live = null;
  if (run) {
    run.abort.abort();
    clearTimeout(run.timer);
    run.stream?.getTracks().forEach(track => track.stop());
  }
  video.srcObject = null;
  video.hidden = true;
  audio.pause();
  audio.removeAttribute("src");
  audio.hidden = true;
  $("route").hidden = true;
  $("seen").hidden = true;
  $("stop").hidden = true;
  $("mode").disabled = false;
  $("destinations").querySelectorAll("button").forEach(button => { button.disabled = false; });
  $("notice").textContent = message;
}

async function send(run, path, body, type) {
  return fetchJson(path, {
    method: "POST", body, signal: run.abort.signal,
    headers: { "Content-Type": type, "X-Guide-Session": run.session },
  });
}

async function scan(run) {
  if (run !== live) return;
  try {
    if (video.readyState < 2 || !video.videoWidth) return;
    const scale = Math.min(1, 960 / Math.max(video.videoWidth, video.videoHeight));
    run.canvas.width = Math.round(video.videoWidth * scale);
    run.canvas.height = Math.round(video.videoHeight * scale);
    run.canvas.getContext("2d").drawImage(video, 0, 0, run.canvas.width, run.canvas.height);
    const frame = await new Promise(resolve => run.canvas.toBlob(resolve, "image/jpeg", 0.85));
    if (run !== live) return;
    if (!frame) throw new Error("frame");
    render(run, await send(run, "/api/live/frame", frame, "image/jpeg"));
  } catch {
    if (run === live) stop("انقطع الاتصال بالدليل. شغّل الإرشاد من جديد.");
  } finally {
    if (run === live) run.timer = setTimeout(() => scan(run), 1000);
  }
}

async function start(destination) {
  if (!navigator.mediaDevices?.getUserMedia) {
    $("notice").textContent = "الكاميرا تحتاج رابط HTTPS على الهاتف، أو افتح الدليل على نفس الكمبيوتر.";
    return;
  }
  const run = { abort: new AbortController(), canvas: document.createElement("canvas"), revision: 0 };
  live = run;
  $("mode").disabled = true;
  $("destinations").querySelectorAll("button").forEach(button => { button.disabled = true; });
  // Unlock audio while we are still inside the tap, so later steps can play by themselves on phones.
  audio.play().catch(() => {});
  $("stop").hidden = false;
  $("notice").textContent = "عم بفتح الكاميرا…";
  try {
    const stream = await navigator.mediaDevices.getUserMedia({
      audio: false, video: { facingMode: { ideal: "environment" }, width: { ideal: 960 } },
    });
    if (run !== live) {
      stream.getTracks().forEach(track => track.stop());
      return;
    }
    run.stream = stream;
    stream.getVideoTracks().forEach(track => track.addEventListener("ended", () => {
      if (run === live) stop("انقطع بث الكاميرا.");
    }));
    video.srcObject = stream;
    video.hidden = false;
    await video.play();
    const state = await fetchJson("/api/live/start", {
      method: "POST", signal: run.abort.signal,
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ destination, mode: $("mode").value }),
    });
    if (run !== live) return;
    run.session = state.session;
    $("notice").textContent = state.audio ? "" : "صوت ليث غير متاح حالياً. الخطوة ظاهرة بالنص.";
    render(run, state);
    void scan(run);
  } catch {
    if (run === live) stop("تعذّر تشغيل الإرشاد. تأكد من إذن الكاميرا وتشغيل الدليل.");
  }
}

function ask() {
  $("destinations").hidden = false;
  new Audio("/api/ask/audio").play().catch(() => {});
}

$("ask").addEventListener("click", ask);
$("stop").addEventListener("click", () => stop());
audio.addEventListener("error", () => {
  if (live && audio.hasAttribute("src")) $("notice").textContent = "تعذّر تشغيل الصوت. الخطوة ظاهرة بالنص.";
});
window.addEventListener("pagehide", () => stop());
document.addEventListener("visibilitychange", () => { if (document.hidden && live) stop(); });

fetchJson("/api/places").then(places => {
  for (const place of places.filter(item => item.destination)) {
    const button = document.createElement("button");
    button.type = "button";
    button.textContent = place.name;
    button.addEventListener("click", () => { if (!live) void start(place.id); });
    $("destinations").append(button);
  }
}).catch(() => { $("notice").textContent = "تعذّر تحميل وجهات الدليل."; });
