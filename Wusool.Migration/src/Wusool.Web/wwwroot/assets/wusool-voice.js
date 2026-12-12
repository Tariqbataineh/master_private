"use strict";

/*
 * Wusool voice client - all spoken site output uses the local Chatterbox voice (selected Syrian sample,
 * fully diacritized Standard Arabic).
 *
 *   WusoolVoice.speak(text)   read text aloud (split into short pieces, played in order; the next piece is
 *                             generated while the current one plays)
 *   WusoolVoice.stop()
 *   WusoolVoice.isSpeaking()
 *
 * No browser speech fallback: if the service is down a small message is shown.
 */
(function () {
  // Some pages set a small loader placeholder first; only the real client has isSpeaking, so replace the placeholder.
  if (window.WusoolVoice?.isSpeaking) return;

  const API = window.WUSOOL_VOICE_API || "/api/voice/speak";
  // The voice is generated at about real time, so pieces stay short: the first one is a single sentence
  // (first audio sooner) and none is long enough to near the request timeout.
  const MAX_CHUNK = 150;
  const TIMEOUT_MS = 60000;

  let session = 0;
  let audio = null;
  let speaking = false;
  let finishCurrent = null;
  let lastToast = 0;

  function chunkText(text) {
    const clean = String(text || "").replace(/\s+/g, " ").trim();
    if (!clean) return [];
    const sentences = clean.match(/[^.!?؟۔\n]+[.!?؟۔]*/g) || [clean];
    const chunks = [];
    let current = "";
    const push = () => {
      if (current.trim()) chunks.push(current.trim());
      current = "";
    };
    for (const sentence of sentences) {
      if (sentence.length > MAX_CHUNK) {
        push();
        let rest = sentence;
        while (rest.length > MAX_CHUNK) {
          let cut = rest.lastIndexOf(" ", MAX_CHUNK);
          if (cut < MAX_CHUNK / 2) cut = MAX_CHUNK;
          chunks.push(rest.slice(0, cut).trim());
          rest = rest.slice(cut);
        }
        current = rest;
      } else if ((current + " " + sentence).length > MAX_CHUNK || (current.trim() && !chunks.length)) {
        push();
        current = sentence;
      } else {
        current += " " + sentence;
      }
    }
    push();
    return chunks.filter(Boolean);
  }

  function toast(message) {
    const now = Date.now();
    if (now - lastToast < 8000) return;
    lastToast = now;
    const box = document.createElement("div");
    box.setAttribute("role", "status");
    box.textContent = message;
    box.style.cssText =
      "position:fixed;left:50%;bottom:24px;transform:translateX(-50%);z-index:99999;" +
      "background:#1c2430;color:#fff;padding:12px 18px;border-radius:10px;font:15px/1.5 system-ui,sans-serif;" +
      "box-shadow:0 6px 24px rgba(0,0,0,.25);max-width:90vw;text-align:center";
    document.body.appendChild(box);
    setTimeout(() => box.remove(), 6000);
  }

  async function fetchClip(text) {
    for (let attempt = 0; ; attempt++) {
      const controller = new AbortController();
      const timer = setTimeout(() => controller.abort(), TIMEOUT_MS);
      try {
        const response = await fetch(API, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ text }),
          signal: controller.signal,
        });
        if (response.status === 503 && attempt < 10) {
          await new Promise(resolve => setTimeout(resolve, 1000));
          continue;
        }
        if (!response.ok) throw new Error("voice service " + response.status);
        return URL.createObjectURL(await response.blob());
      } finally {
        clearTimeout(timer);
      }
    }
  }

  function playClip(url) {
    return new Promise((resolve) => {
      const player = new Audio(url);
      audio = player;
      let done = false;
      const finish = () => {
        if (done) return;
        done = true;
        finishCurrent = null;
        URL.revokeObjectURL(url);
        resolve();
      };
      finishCurrent = finish;
      player.onended = finish;
      player.onerror = finish;

      const start = () => player.play().catch((error) => {
        if (error && error.name === "NotAllowedError") {
          // Autoplay blocked: start on the first click/key press.
          const unlock = () => {
            document.removeEventListener("pointerdown", unlock, true);
            document.removeEventListener("keydown", unlock, true);
            if (!done) start();
          };
          document.addEventListener("pointerdown", unlock, true);
          document.addEventListener("keydown", unlock, true);
        } else {
          finish();
        }
      });
      start();
    });
  }

  function stop() {
    session++;
    speaking = false;
    if (audio) {
      audio.pause();
      audio = null;
    }
    if (finishCurrent) finishCurrent();
  }

  async function speak(text) {
    stop();
    const sid = session;
    const chunks = chunkText(text);
    if (!chunks.length) return;
    speaking = true;

    try {
      let next = fetchClip(chunks[0]);
      next.catch(() => {});
      for (let i = 0; i < chunks.length; i++) {
        const url = await next;
        if (sid !== session) {
          URL.revokeObjectURL(url);
          return;
        }
        if (i + 1 < chunks.length) {
          next = fetchClip(chunks[i + 1]);
          next.catch(() => {});
        }
        await playClip(url);
        if (sid !== session) return;
      }
    } catch (error) {
      if (sid === session) {
        toast("خدمة الصوت مش شغّالة. شغّل Start-Voice.bat • Voice service is not running.");
      }
    } finally {
      if (sid === session) speaking = false;
    }
  }

  window.addEventListener("beforeunload", stop);
  window.WusoolVoice = { speak, stop, isSpeaking: () => speaking };
})();
