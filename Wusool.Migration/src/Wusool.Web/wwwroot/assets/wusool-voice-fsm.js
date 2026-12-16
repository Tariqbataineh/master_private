"use strict";

/*
 * Wusool voice turn state machine.
 *
 * One deterministic place that says which voice state the assistant is in, which events are allowed there,
 * which turn an event belongs to, and how long a state may last. It has no DOM, audio or network code, so it
 * runs unchanged in the browser (window.WusoolVoiceFsm) and in Node (unit tests).
 *
 *  - Transitions come from one table. An event that is not in the table is rejected and counted; the state
 *    does not change.
 *  - Every turn has an id. An event that carries the id of an older turn is rejected as stale, so a late
 *    transcript, reply or audio chunk of a cancelled turn can never move the machine.
 *  - Every state except Idle and WakeWordListening has a timeout and a recovery path.
 *  - In hands-free mode the machine returns to Listening after a spoken reply, and returns to wake-word
 *    mode (or Idle) after MAX_EMPTY_LISTENS listens with no speech, so there is no endless listening loop.
 *  - It is the controller of the microphone and of the assistant's audio. The page does not decide on its own when
 *    to listen, speak or stop: it registers options.effects ({ halt, <State>: fn }) and the machine calls them. Every
 *    way out of a turn that must silence the assistant (STOP, CANCEL, BARGE_IN, a new request) goes through one
 *    effect, halt(ctx), which stops playback, drops queued audio, aborts the request in flight and, unless the
 *    next state needs it, releases the microphone. mayOpenMic(), mayBargeIn() and allow() are the only gates.
 *  - It owns the life of a hands-free conversation: it ends it (silence, idle timeout, stop) and tells the page
 *    through options.onSessionEnd(reason); the page never keeps a conversation going that the machine has ended.
 *  - allow(action) answers whether the page may start something (a wake activation, a greeting, a resumed
 *    listen). A duplicate wake inside WAKE_DEBOUNCE_MS, or a wake while a conversation is running, is refused.
 */
(function (root, factory) {
  if (typeof module === "object" && module.exports) module.exports = factory();
  else root.WusoolVoiceFsm = factory();
})(typeof self !== "undefined" ? self : this, function () {
  const S = Object.freeze({
    Idle: "Idle", WakeWordListening: "WakeWordListening", Activating: "Activating", Greeting: "Greeting",
    Listening: "Listening", SpeechDetected: "SpeechDetected", Transcribing: "Transcribing",
    Understanding: "Understanding", Planning: "Planning", Executing: "Executing",
    AwaitingConfirmation: "AwaitingConfirmation", StreamingResponse: "StreamingResponse", Speaking: "Speaking",
    Interrupted: "Interrupted", Cancelled: "Cancelled", Recovering: "Recovering", Error: "Error",
  });

  // Events that reach the machine. TIMEOUT is produced by the machine itself.
  const E = Object.freeze({
    WAKE_ENABLE: "WAKE_ENABLE", WAKE_DISABLE: "WAKE_DISABLE", WAKE: "WAKE", MANUAL_START: "MANUAL_START",
    GREET: "GREET", GREETING_DONE: "GREETING_DONE", MIC_OPEN: "MIC_OPEN", SPEECH: "SPEECH", ENDPOINT: "ENDPOINT",
    TRANSCRIPT: "TRANSCRIPT", TRANSCRIPT_EMPTY: "TRANSCRIPT_EMPTY", UNDERSTOOD: "UNDERSTOOD", PLANNED: "PLANNED",
    EXEC_START: "EXEC_START", EXEC_DONE: "EXEC_DONE", NEEDS_CONFIRM: "NEEDS_CONFIRM", CONFIRMED: "CONFIRMED",
    RESPONSE_STREAM: "RESPONSE_STREAM", SPEAK_START: "SPEAK_START", SPEAK_END: "SPEAK_END", RESPONSE_DONE: "RESPONSE_DONE",
    BARGE_IN: "BARGE_IN", CANCEL: "CANCEL", STOP: "STOP", ERROR: "ERROR", RECOVERED: "RECOVERED", GIVE_UP: "GIVE_UP",
    RESET: "RESET", TIMEOUT: "TIMEOUT", NO_SPEECH: "NO_SPEECH", SUBMIT: "SUBMIT",
  });

  // Milliseconds a state may last before TIMEOUT fires. Idle and WakeWordListening wait for the user, so they have none.
  const TIMEOUTS = Object.freeze({
    Activating: 4000, Greeting: 12000, Listening: 30000, SpeechDetected: 20000, Transcribing: 15000,
    Understanding: 10000, Planning: 20000, Executing: 25000, AwaitingConfirmation: 120000, StreamingResponse: 30000,
    Speaking: 60000, Interrupted: 3000, Cancelled: 500, Recovering: 5000, Error: 5000,
  });

  // from -> event -> target. "@next" targets are resolved by the machine (hands-free, wake-word or idle).
  const T = {
    Idle: { SUBMIT: "Understanding", WAKE_ENABLE: "WakeWordListening", MANUAL_START: "Activating", WAKE: "Activating" },
    WakeWordListening: { SUBMIT: "Understanding", WAKE: "Activating", MANUAL_START: "Activating", WAKE_DISABLE: "Idle", ERROR: "Error" },
    Activating: { SUBMIT: "Understanding", GREET: "Greeting", MIC_OPEN: "Listening", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    Greeting: { SUBMIT: "Understanding", SPEAK_START: "Greeting", SPEAK_END: "Greeting", GREETING_DONE: "Listening", BARGE_IN: "Interrupted", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    Listening: { SUBMIT: "Understanding", SPEECH: "SpeechDetected", MIC_OPEN: "Listening", ENDPOINT: "Transcribing", NO_SPEECH: "@empty", TIMEOUT: "@empty", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error" },
    SpeechDetected: { SUBMIT: "Understanding", ENDPOINT: "Transcribing", TIMEOUT: "Transcribing", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error" },
    Transcribing: { SUBMIT: "Understanding", TRANSCRIPT: "Understanding", TRANSCRIPT_EMPTY: "@empty", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    Understanding: { SUBMIT: "Understanding", BARGE_IN: "Interrupted", PLANNED: "Planning", RESPONSE_STREAM: "StreamingResponse", SPEAK_START: "Speaking", RESPONSE_DONE: "@next", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    Planning: { SUBMIT: "Understanding", BARGE_IN: "Interrupted", EXEC_START: "Executing", RESPONSE_STREAM: "StreamingResponse", SPEAK_START: "Speaking", NEEDS_CONFIRM: "AwaitingConfirmation", RESPONSE_DONE: "@next", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    Executing: { SUBMIT: "Understanding", EXEC_DONE: "StreamingResponse", NEEDS_CONFIRM: "AwaitingConfirmation", SPEAK_START: "Speaking", RESPONSE_DONE: "@next", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    AwaitingConfirmation: { SUBMIT: "Understanding", CONFIRMED: "Executing", SPEAK_START: "Speaking", MANUAL_START: "Activating", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Cancelled" },
    StreamingResponse: { SUBMIT: "Understanding", SPEAK_START: "Speaking", RESPONSE_DONE: "@next", BARGE_IN: "Interrupted", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    Speaking: { SUBMIT: "Understanding", SPEAK_START: "Speaking", SPEAK_END: "@next", RESPONSE_DONE: "@next", NEEDS_CONFIRM: "AwaitingConfirmation", BARGE_IN: "Interrupted", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    Interrupted: { SUBMIT: "Understanding", MIC_OPEN: "Listening", SPEECH: "SpeechDetected", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Recovering" },
    Cancelled: { SUBMIT: "Understanding", RESET: "@rest", TIMEOUT: "@rest", WAKE_ENABLE: "WakeWordListening" },
    Recovering: { SUBMIT: "Understanding", RECOVERED: "@next", GIVE_UP: "Error", CANCEL: "Cancelled", STOP: "Cancelled", ERROR: "Error", TIMEOUT: "Error" },
    Error: { SUBMIT: "Understanding", RESET: "@rest", TIMEOUT: "@rest", MANUAL_START: "Activating" },
  };

  const NEW_TURN_STATES = new Set([S.Activating, S.Interrupted]);
  const MIC_OPEN_STATES = new Set([S.Listening, S.SpeechDetected]);
  const MAX_HISTORY = 200;
  const WAKE_DEBOUNCE_MS = 3000;
  const ECHO_GUARD_MS = 1200;     // the assistant's own voice may still be in the recogniser or the echo path for this long
  const BARGE_GRACE_MS = 350;     // after a clip starts, the echo canceller has not converged yet: no barge-in decision
  const HALT_STATES = new Set([S.Interrupted, S.Cancelled]);
  const SESSION_IDLE_MS = 180000; // a hands-free conversation with no speech for this long ends
  // Events that show a person is really there (they spoke, or started the conversation).
  const ACTIVITY = new Set(["SPEECH", "TRANSCRIPT", "WAKE", "MANUAL_START", "CONFIRMED"]);

  function create(options = {}) {
    const now = options.now || (() => (typeof performance !== "undefined" ? performance.now() : Date.now()));
    const setTimer = options.setTimer || ((fn, ms) => setTimeout(fn, ms));
    const clearTimer = options.clearTimer || ((id) => clearTimeout(id));
    const timeouts = Object.assign({}, TIMEOUTS, options.timeouts || {});
    const maxEmptyListens = options.maxEmptyListens ?? 3;
    const sessionIdleMs = options.sessionIdleMs ?? SESSION_IDLE_MS;
    const onSessionEnd = options.onSessionEnd || null;
    const effects = options.effects || {};
    const echoGuardMs = options.echoGuardMs ?? ECHO_GUARD_MS;
    const listeners = [];
    if (options.onChange) listeners.push(options.onChange);

    const m = {
      state: S.Idle, sessionId: options.sessionId || `s${Math.floor(now())}`, turnId: 0,
      handsFree: false, wakeEnabled: false, emptyListens: 0, micOpen: false, audioPlaying: false, lastAudioEndAt: -Infinity, halts: 0, enteredAt: now(), utterance: 0, lastWakeAt: -Infinity, endReason: null, greeted: false,
      rejected: { stale: 0, invalid: 0 }, history: [], turns: new Map(),
    };
    let timer = null, idleTimer = null;

    // The one place a hands-free conversation ends. The page is told why and must stop reopening the microphone.
    function endSession(reason) {
      if (!m.handsFree) return;
      m.handsFree = false; m.emptyListens = 0; m.endReason = reason; m.greeted = false;
      if (idleTimer !== null) { clearTimer(idleTimer); idleTimer = null; }
      if (onSessionEnd) { try { onSessionEnd(reason); } catch { /* the page's handler must not break the machine */ } }
    }
    function armIdle() {
      if (idleTimer !== null) { clearTimer(idleTimer); idleTimer = null; }
      if (!m.handsFree || !sessionIdleMs) return;
      idleTimer = setTimer(() => {
        idleTimer = null;
        if (!m.handsFree) return;
        // Work in progress (thinking, speaking, waiting for a confirmation) is not idleness: check again later.
        if (m.state === S.Listening || m.state === S.Idle || m.state === S.WakeWordListening || m.state === S.Cancelled) {
          endSession("idle");
          if (m.state === S.Listening) m.send(E.CANCEL);
        } else armIdle();
      }, sessionIdleMs);
    }

    const rest = () => (m.wakeEnabled ? S.WakeWordListening : S.Idle);
    const next = () => (m.handsFree ? S.Listening : rest());

    function mark(state) {
      const t = m.turns.get(m.turnId);
      if (t) (t.marks[state] ||= now());
      if (t && (state === S.Speaking)) t.firstSpeakAt ||= now();
    }

    function arm() {
      if (timer !== null) { clearTimer(timer); timer = null; }
      const ms = timeouts[m.state];
      if (ms) { const armedFor = m.state, armedTurn = m.turnId; timer = setTimer(() => { timer = null; if (m.state === armedFor && m.turnId === armedTurn) m.send(E.TIMEOUT); }, ms); }
    }

    function record(entry) {
      m.history.push(entry);
      if (m.history.length > MAX_HISTORY) m.history.shift();
    }

    function run(name, ctx) {
      const fn = effects[name];
      if (typeof fn !== "function") return;
      try { fn(ctx); } catch { /* an effect must not break the machine */ }
    }

    /**
     * Sends an event. `turn` (optional) is the turn id the sender was working for; an event for any turn other
     * than the current one is rejected. Returns { ok, from, to, reason }.
     */
    m.send = function send(type, payload, turn) {
      const from = m.state;
      if (turn !== undefined && turn !== null && turn !== m.turnId && type !== E.CANCEL && type !== E.STOP && type !== E.WAKE_DISABLE) {
        m.rejected.stale++;
        record({ at: now(), from, type, ok: false, reason: "stale", turn });
        return { ok: false, from, to: from, reason: "stale" };
      }
      // Stop-style events are always allowed, except while already settled.
      let target = T[from] && T[from][type];
      if ((type === E.CANCEL || type === E.STOP) && !target && from !== S.Idle && from !== S.WakeWordListening && from !== S.Cancelled) target = S.Cancelled;
      if (type === E.WAKE_ENABLE && from !== S.WakeWordListening) { m.wakeEnabled = true; if (from === S.Idle) target = S.WakeWordListening; else if (!target) { record({ at: now(), from, type, ok: true, to: from, note: "wake enabled for later" }); return { ok: true, from, to: from, reason: "deferred" }; } }
      if (type === E.WAKE_DISABLE) { m.wakeEnabled = false; if (!target) { record({ at: now(), from, type, ok: true, to: from }); return { ok: true, from, to: from, reason: "noop" }; } }
      if (!target) {
        m.rejected.invalid++;
        record({ at: now(), from, type, ok: false, reason: "invalid" });
        return { ok: false, from, to: from, reason: "invalid" };
      }
      if (target === "@next") target = next();
      else if (target === "@rest") target = rest();
      else if (target === "@empty") {
        // A listen that produced no usable speech. Hands-free ends after maxEmptyListens in a row.
        m.emptyListens++;
        if (m.handsFree && m.emptyListens >= maxEmptyListens) { endSession("silence"); target = rest(); }
        else target = m.handsFree ? S.Listening : rest();
      }
      if (type === E.TRANSCRIPT || type === E.SPEECH) m.emptyListens = 0;
      if (type === E.MANUAL_START || type === E.WAKE) { if (!m.handsFree) { m.greeted = false; m.endReason = null; } m.handsFree = true; }
      if (type === E.WAKE) m.lastWakeAt = now();
      if (type === E.GREET) m.greeted = true;
      if (type === E.STOP || type === E.WAKE_DISABLE) endSession("stop");
      // Every utterance has its own number, so a late reply to an earlier one is recognised as stale.
      if (target === S.SpeechDetected && from !== S.SpeechDetected) m.utterance++;
      if ((type === E.SUBMIT && from !== S.Understanding) || NEW_TURN_STATES.has(target) && (from === S.Idle || from === S.WakeWordListening || from === S.Error || from === S.AwaitingConfirmation || from === S.Speaking || from === S.StreamingResponse || from === S.Greeting)) {
        m.turnId++;
        m.turns.set(m.turnId, { id: m.turnId, startedAt: now(), marks: {}, cause: type });
        if (m.turns.size > 50) m.turns.delete(m.turns.keys().next().value);
      }
      if (type === E.MIC_OPEN) m.micOpen = true;
      else if (type === E.ENDPOINT || type === E.NO_SPEECH || type === E.TRANSCRIPT_EMPTY || type === E.CANCEL || type === E.STOP || type === E.TRANSCRIPT || type === E.SUBMIT || type === E.ERROR || target === S.Cancelled) m.micOpen = false;
      if (type === E.SPEAK_START) { m.audioPlaying = true; m.audioStartedAt = now(); }
      if (m.audioPlaying && (type === E.SPEAK_END && from !== S.Greeting || type === E.GREETING_DONE || type === E.RESPONSE_DONE || HALT_STATES.has(target) || target === S.Understanding || target === S.Error)) { m.audioPlaying = false; m.lastAudioEndAt = now(); }
      m.state = target;
      m.enteredAt = now();
      mark(target);
      record({ at: m.enteredAt, from, type, to: target, ok: true, turn: m.turnId });
      arm();
      if (ACTIVITY.has(type)) armIdle();
      const ctx = { from, to: target, type, payload, turn: m.turnId, machine: m };
      // Effects run first and in a fixed order: the halt (if this transition silences the assistant), then the state's own effect.
      if (HALT_STATES.has(target) || (type === E.SUBMIT && from !== S.Idle && from !== S.WakeWordListening && from !== S.Understanding)) { m.halts++; run("halt", ctx); }
      run(target, ctx);
      for (const fn of listeners) { try { fn(ctx); } catch { /* a listener must not break the machine */ } }
      return { ok: true, from, to: target, reason: "ok" };
    };

    m.isCurrent = (turn) => turn === m.turnId;
    m.isCurrentUtterance = (n) => n === m.utterance;
    /**
     * May the page start this? action: "wake" (an activation by the wake word), "greet" (speak the greeting),
     * "resume" (reopen the microphone after a reply). Returns { ok, reason }.
     */
    m.allow = function allow(action) {
      if (action === "wake") {
        if (now() - m.lastWakeAt < WAKE_DEBOUNCE_MS) return { ok: false, reason: "duplicate" };
        if (m.audioPlaying || now() - m.lastAudioEndAt < echoGuardMs) return { ok: false, reason: "own-voice" };
        if (m.state !== S.Idle && m.state !== S.WakeWordListening) return { ok: false, reason: "busy" };
        return { ok: true, reason: "ok" };
      }
      if (action === "greet") return m.greeted ? { ok: false, reason: "already-greeted" } : { ok: true, reason: "ok" };
      if (action === "resume") return m.handsFree ? { ok: true, reason: "ok" } : { ok: false, reason: m.endReason || "not-hands-free" };
      return { ok: false, reason: "unknown-action" };
    };
    /** True when a new microphone capture may start: nothing else owns the microphone and the assistant is not talking. */
    m.canOpenMic = () => !MIC_OPEN_STATES.has(m.state) && m.state !== S.Speaking && m.state !== S.Greeting && m.state !== S.StreamingResponse;
    /**
     * May the page open the microphone now? Not while a capture is open or opening, and not while the assistant is
     * thinking or talking (a barge-in goes through mayBargeIn and BARGE_IN, which halts the output first).
     */
    m.mayOpenMic = () => !m.micOpen && (m.state === S.Listening || m.state === S.Idle || m.state === S.WakeWordListening || m.state === S.Activating || m.state === S.Interrupted || m.state === S.AwaitingConfirmation || m.state === S.Cancelled || m.state === S.Error);
    /** Is the assistant busy with a request or talking (so nothing else may start by itself)? */
    m.isBusy = () => m.state === S.Understanding || m.state === S.Planning || m.state === S.Executing || m.state === S.StreamingResponse || m.state === S.Speaking || m.state === S.Greeting || m.state === S.Transcribing;
    /** Sound from the user while the assistant works or talks: may it interrupt? level/reference are the page's measurements. */
    m.mayBargeIn = () => {
      if (!(m.state === S.Speaking || m.state === S.Greeting || m.state === S.StreamingResponse || m.state === S.Understanding || m.state === S.Planning)) return { ok: false, reason: "nothing-to-interrupt" };
      if (m.state === S.Speaking || m.state === S.Greeting) {
        if (!m.audioPlaying) return { ok: true, reason: "ok" };
        if (now() - m.audioStartedAt < BARGE_GRACE_MS) return { ok: false, reason: "grace" };
      }
      return { ok: true, reason: "ok" };
    };
    /** The page reports the assistant's audio ended or stopped (it may differ from the machine's own view: a clip ended between two sentences). */
    m.audioEnded = () => { m.lastAudioEndAt = now(); };
    m.micOwner = () => (m.micOpen ? "capture" : MIC_OPEN_STATES.has(m.state) ? "capture" : m.state === S.WakeWordListening ? "wake" : null);
    m.on = (fn) => { listeners.push(fn); return () => listeners.splice(listeners.indexOf(fn), 1); };
    m.setHandsFree = (on) => { m.handsFree = !!on; if (!on) m.emptyListens = 0; };
    /** Time spent in each state of one turn, in ms, for diagnostics (never contains user text). */
    m.timeline = (turn = m.turnId) => {
      const t = m.turns.get(turn);
      if (!t) return null;
      const rows = Object.entries(t.marks).sort((a, b) => a[1] - b[1]);
      const out = { turn, startedAt: t.startedAt, cause: t.cause, stages: {} };
      rows.forEach(([name, at], i) => { out.stages[name] = Math.round((rows[i + 1] ? rows[i + 1][1] : now()) - at); });
      if (t.firstSpeakAt) out.firstAudioMs = Math.round(t.firstSpeakAt - t.startedAt);
      return out;
    };
    m.dispose = () => { if (timer !== null) clearTimer(timer); if (idleTimer !== null) clearTimer(idleTimer); timer = idleTimer = null; listeners.length = 0; };
    arm();
    return m;
  }

  return { create, ECHO_GUARD_MS, BARGE_GRACE_MS, STATES: S, EVENTS: E, TIMEOUTS, TRANSITIONS: T };
});
