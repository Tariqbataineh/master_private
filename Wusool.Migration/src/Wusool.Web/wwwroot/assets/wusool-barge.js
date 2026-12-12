"use strict";

/*
 * Wusool barge-in detector: has the PERSON started talking over the assistant?
 *
 * Pure logic (no DOM, audio or network) so it runs in the browser (window.WusoolBarge) and in Node (unit tests).
 * The page feeds it one frame per animation tick:
 *     { t: ms, mic: 0..1 RMS of the microphone (echo-cancelled stream), ref: 0..1 RMS of what the assistant is playing now }
 *
 * Why it does not trigger on the assistant's own voice:
 *   - the page asks the browser for echoCancellation, but the canceller leaves a residue, so this detector also learns how
 *     much of the playback level comes back through the microphone (the coupling k) and expects mic ~= k * ref + noise;
 *     only the energy ABOVE that expectation counts as the person;
 *   - nothing counts during the first GRACE_MS of a clip (the canceller has not converged);
 *   - the evidence must last MIN_SPEECH_MS (a door, a cough or a click is shorter) and must vary like speech
 *     (syllable-rate modulation); a steady fan or hum does not;
 *   - the state machine adds its own rules (mayBargeIn: grace window, never during a tool run).
 *
 * Limits (see the report): it has been verified with synthetic signals only. Real rooms, real speakers and real
 * microphones need the manual checks in MIC-CHECKLIST-AR.md.
 */
(function (root, factory) {
  if (typeof module === "object" && module.exports) module.exports = factory();
  else root.WusoolBarge = factory();
})(typeof self !== "undefined" ? self : this, function () {
  const DEFAULTS = Object.freeze({
    graceMs: 350,          // after playback starts: no decision
    minSpeechMs: 240,      // evidence must last this long
    hangoverMs: 90,        // short dips inside speech do not reset the count
    absMin: 0.018,         // never trigger below this level above the expected echo
    noiseRatio: 2.5,       // ...nor below this multiple of the noise floor
    initialCoupling: 0.4,  // before learning, assume a poor echo canceller (a high echo level)
    echoMargin: 1.6,       // the expected echo is multiplied by this before the excess is measured
    minModulation: 0.18,   // coefficient of variation of the level over the window (speech varies; hum does not)
    window: 18,            // frames kept for the modulation test
  });

  function create(options = {}) {
    const c = Object.assign({}, DEFAULTS, options);
    const st = { noise: 0.004, k: c.initialCoupling, kSamples: 0, since: null, lastEvidence: -Infinity, playingSince: null, wasPlaying: false, recent: [], lastT: null, triggered: false };

    function reset() { st.since = null; st.lastEvidence = -Infinity; st.recent.length = 0; st.triggered = false; }

    function feed(f) {
      const t = f.t, mic = Math.max(0, f.mic || 0), ref = Math.max(0, f.ref || 0), playing = !!f.playing && ref > 0.004;
      const dt = st.lastT == null ? 16 : Math.min(100, Math.max(1, t - st.lastT)); st.lastT = t;
      if (playing && !st.wasPlaying) { st.playingSince = t; reset(); }
      if (!playing) st.playingSince = null;
      st.wasPlaying = playing;

      // Noise floor: follows the quietest levels quickly downwards and very slowly upwards (only while nothing plays and nothing is evidence).
      if (!playing && t - st.lastEvidence > 400) st.noise = mic < st.noise ? mic * 0.5 + st.noise * 0.5 : st.noise + (mic - st.noise) * 0.002;
      const noise = Math.max(0.002, st.noise);

      const echo = playing ? st.k * ref : 0;
      const excess = mic - noise - echo * c.echoMargin;
      const graceOver = !playing || t - st.playingSince >= c.graceMs;
      const loud = excess > Math.max(c.absMin, noise * c.noiseRatio);

      st.recent.push(mic); if (st.recent.length > c.window) st.recent.shift();
      let modulated = true;
      if (st.recent.length >= 8) {
        const mean = st.recent.reduce((a, b) => a + b, 0) / st.recent.length;
        const sd = Math.sqrt(st.recent.reduce((a, b) => a + (b - mean) ** 2, 0) / st.recent.length);
        modulated = mean > 0 && sd / mean >= c.minModulation;
      }

      if (graceOver && loud) {
        if (st.since == null) st.since = t;
        st.lastEvidence = t;
      } else if (st.since != null && t - st.lastEvidence > c.hangoverMs) st.since = null;

      // Learn the echo coupling from frames that are clearly just the assistant (no evidence, strong reference).
      if (playing && graceOver && !loud && t - st.lastEvidence > 300 && ref > 0.03) {
        const sample = Math.max(0, (mic - noise) / ref);
        st.kSamples++;
        // Follow a LOWER envelope: fall fast to a smaller ratio, rise slowly, never below a floor, never above the start value.
        st.k = sample < st.k ? st.k * 0.8 + sample * 0.2 : st.k + (sample - st.k) * 0.01;
        st.k = Math.min(c.initialCoupling, Math.max(0.03, st.k));
      }

      const held = st.since != null ? t - st.since : 0;
      if (!st.triggered && held >= c.minSpeechMs && modulated) {
        st.triggered = true;
        return { trigger: true, reason: "speech", heldMs: Math.round(held), excess: +excess.toFixed(4), k: +st.k.toFixed(3), noise: +noise.toFixed(4) };
      }
      return { trigger: false, reason: !graceOver ? "grace" : !loud ? "quiet" : held < c.minSpeechMs ? "short" : !modulated ? "steady" : "already", heldMs: Math.round(held), dt };
    }

    return { feed, reset, state: () => ({ noise: st.noise, k: st.k, kSamples: st.kSamples }), config: c };
  }

  return { create, DEFAULTS };
});
