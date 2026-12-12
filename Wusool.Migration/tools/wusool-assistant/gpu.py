"""Who may use the graphics card next, and what the service can tell about its own health.

The speech recogniser and the language model share one 8 GB card. Before this module both waited on plain locks:
first come, first served, with no limit on how many callers piled up, so a background "wake word" probe could sit
in front of a person's real request. A `Gate` replaces such a lock:

* callers have a priority (a lower number goes first; equal priorities keep arrival order);
* the line is bounded: when it is full a caller is refused at once (`Busy`) instead of waiting for minutes;
* some work may be shed: a low priority caller is refused when anything else is running or waiting;
* every wait and every run is measured, so slowness can be traced to the queue or to the model.

Nothing here loads, unloads or warms a model.
"""
from __future__ import annotations

import collections
import contextlib
import itertools
import os
import statistics
import subprocess
import threading
import time

TURN, PLAN, WAKE = 0, 1, 2  # priorities: a person's recording, a model step, a background probe


class Busy(Exception):
    """The line is full or this work was shed. `retry_after` is a hint in seconds."""

    def __init__(self, reason: str, retry_after: int = 1):
        super().__init__(reason)
        self.reason, self.retry_after = reason, retry_after


class Gate:
    def __init__(self, name: str, slots: int = 1, max_waiting: int = 4, shed_priority: int | None = WAKE, window: int = 200):
        self.name, self.slots, self.max_waiting, self.shed_priority = name, slots, max_waiting, shed_priority
        self._cv = threading.Condition()
        self._running = 0
        self._waiting: list[tuple[int, int, object]] = []  # (priority, ticket, token)
        self._ticket = itertools.count()
        self.waits = collections.deque(maxlen=window)  # milliseconds spent in line
        self.runs = collections.deque(maxlen=window)  # milliseconds spent holding the slot
        self.counts = collections.Counter()

    # -- state -------------------------------------------------------------------------------------------------
    @property
    def depth(self) -> int:
        return len(self._waiting)

    @property
    def running(self) -> int:
        return self._running

    @contextlib.contextmanager
    def use(self, priority: int = PLAN, timeout: float | None = 30.0, kind: str = ""):
        queued = time.perf_counter()
        token = object()
        with self._cv:
            if self.shed_priority is not None and priority >= self.shed_priority and (self._running or self._waiting or WATCHDOG.pressure):
                self.counts["shed"] += 1
                raise Busy(f"{self.name} busy: background work shed")
            if len(self._waiting) >= self.max_waiting:
                self.counts["refused"] += 1
                raise Busy(f"{self.name} queue full", retry_after=2)
            entry = (priority, next(self._ticket), token)
            self._waiting.append(entry)
            deadline = None if timeout is None else queued + timeout
            try:
                while not (self._running < self.slots and min(self._waiting) is entry):
                    left = None if deadline is None else deadline - time.perf_counter()
                    if left is not None and left <= 0:
                        self.counts["timeout"] += 1
                        raise Busy(f"{self.name} wait timed out", retry_after=2)
                    self._cv.wait(left)
            except BaseException:
                self._waiting.remove(entry)
                self._cv.notify_all()
                raise
            self._waiting.remove(entry)
            self._running += 1
        started = time.perf_counter()
        self.waits.append((started - queued) * 1000)
        try:
            yield
        finally:
            self.runs.append((time.perf_counter() - started) * 1000)
            WATCHDOG.note_run(self.runs[-1], self.name + (':' + kind if kind else ''))
            self.counts["done" + (":" + kind if kind else "")] += 1
            with self._cv:
                self._running -= 1
                self._cv.notify_all()

    def stats(self) -> dict:
        return {"slots": self.slots, "running": self._running, "waiting": self.depth, "counts": dict(self.counts),
                "wait_ms": _summary(self.waits), "run_ms": _summary(self.runs)}


def _summary(values) -> dict:
    data = sorted(values)
    if not data:
        return {"n": 0}
    at = lambda p: round(data[min(len(data) - 1, int(len(data) * p))])
    return {"n": len(data), "p50": at(0.5), "p95": at(0.95), "p99": at(0.99), "max": round(data[-1])}


# One gate per heavy resource. STT and the language model are deliberately NOT one gate: measured on this card, a
# recording waiting behind a whole answer is far slower than the two sharing the card (see REPORT-PHASE2-AR.md).
STT = Gate("stt", slots=1, max_waiting=4)
LLM = Gate("llm", slots=1, max_waiting=4, shed_priority=None)


# -- process and card ---------------------------------------------------------------------------------------------
_GPU = {"at": 0.0, "value": {}}


def card(max_age: float = 2.0) -> dict:
    """Card memory and load from nvidia-smi, cached for `max_age` seconds. Empty when there is no NVIDIA tool."""
    now = time.monotonic()
    if now - _GPU["at"] < max_age:
        return _GPU["value"]
    value: dict = {}
    try:
        out = subprocess.run(["nvidia-smi", "--query-gpu=utilization.gpu,memory.used,memory.total", "--format=csv,noheader,nounits"],
                             capture_output=True, text=True, timeout=3, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)).stdout
        used = [int(x) for x in out.strip().splitlines()[0].split(",")]
        value = {"util_pct": used[0], "used_mb": used[1], "total_mb": used[2], "used_pct": round(100 * used[1] / used[2], 1)}
    except (OSError, ValueError, IndexError, subprocess.SubprocessError):
        value = {}
    _GPU.update(at=now, value=value)
    return value


def process_memory_mb() -> float | None:
    """Resident memory of this process, so growth over a long session is visible."""
    try:
        import ctypes
        from ctypes import wintypes

        class Counters(ctypes.Structure):
            _fields_ = [("cb", wintypes.DWORD), ("PageFaultCount", wintypes.DWORD), ("PeakWorkingSetSize", ctypes.c_size_t),
                        ("WorkingSetSize", ctypes.c_size_t), ("a", ctypes.c_size_t), ("b", ctypes.c_size_t), ("c", ctypes.c_size_t),
                        ("d", ctypes.c_size_t), ("PagefileUsage", ctypes.c_size_t), ("PeakPagefileUsage", ctypes.c_size_t)]

        c = Counters()
        c.cb = ctypes.sizeof(c)
        if os.name == "nt":
            kernel, psapi = ctypes.WinDLL("kernel32"), ctypes.WinDLL("psapi")
            kernel.GetCurrentProcess.restype = wintypes.HANDLE  # a 64-bit handle must not be truncated to an int
            psapi.GetProcessMemoryInfo.argtypes = [wintypes.HANDLE, ctypes.POINTER(Counters), wintypes.DWORD]
            psapi.GetProcessMemoryInfo.restype = wintypes.BOOL
            if psapi.GetProcessMemoryInfo(kernel.GetCurrentProcess(), ctypes.byref(c), c.cb):
                return round(c.WorkingSetSize / 1048576, 1)
    except Exception:
        return None
    try:
        with open("/proc/self/statm") as f:
            return round(int(f.read().split()[1]) * os.sysconf("SC_PAGE_SIZE") / 1048576, 1)
    except (OSError, ValueError):
        return None


STARTED = time.time()
THRESHOLDS = {"stt_run_p50_ms": 800, "gpu_used_pct": 93.0, "queue_depth": 3, "spill_mb": 256, "llm_stall_ms": 60000, "recover_probes": 3}


# -- memory pressure and recovery -----------------------------------------------------------------------------------
# Measured on 2026-12-11: after the card sat near 7.8 of 8.2 GB, the language model took up to 379 s for one answer and the voice
# 96-412 s for one read, because Windows had moved part of the processes into shared (system) memory. A run of 100 % GPU load with
# no progress looks exactly like that. The watchdog notices it (card nearly full, shared GPU memory of the Python processes
# growing, a stalled call) and keeps a `pressure` state with these rules:
#   - while it is on, background work is refused at once (Busy) and the answer to the page says "busy" instead of hanging;
#   - it never restarts or unloads a model by itself (that would break a person's turn); it reports `advice` instead;
#   - it clears only after `recover_probes` clean probes in a row, so one good sample does not end it.
class Watchdog:
    def __init__(self, sampler=None, spill=None, clock=time.monotonic):
        self._sample, self._spill, self._clock = sampler or card, spill or spill_mb, clock
        self.pressure = False
        self.reasons: list[str] = []
        self.since: float | None = None
        self.clean = 0
        self.spill = 0
        self.stalls = 0
        self.events: collections.deque = collections.deque(maxlen=50)
        self._lock = threading.Lock()

    def note_run(self, ms: float, kind: str = "") -> None:
        """Called by the model wrapper after every call: a call that ran for minutes is evidence of a stall."""
        if ms >= THRESHOLDS["llm_stall_ms"]:
            with self._lock:
                self.stalls += 1
                self.events.append({"at": round(time.time()), "event": "stall", "kind": kind, "ms": round(ms)})

    def probe(self) -> bool:
        """One check. Returns True while pressure is on."""
        gpu = self._sample(0.0) if self._sample is card else self._sample()
        reasons = []
        if gpu.get("used_pct", 0) > THRESHOLDS["gpu_used_pct"]:
            reasons.append("card_nearly_full")
        # Shared-memory use only matters when the card is crowded; skip the slow lookup otherwise.
        self.spill = self._spill() if (reasons or self.pressure or self.stalls) else 0
        if self.spill > THRESHOLDS["spill_mb"]:
            reasons.append("vram_spill")
        with self._lock:
            if self.stalls and "vram_spill" in reasons:
                reasons.append("stalled_calls")
            if reasons:
                if not self.pressure:
                    self.since = self._clock(); self.events.append({"at": round(time.time()), "event": "pressure_on", "reasons": reasons, "spill_mb": self.spill})
                self.pressure, self.reasons, self.clean = True, reasons, 0
            elif self.pressure:
                self.clean += 1
                if self.clean >= THRESHOLDS["recover_probes"]:
                    self.pressure, self.reasons, self.since, self.stalls = False, [], None, 0
                    self.events.append({"at": round(time.time()), "event": "recovered"})
            return self.pressure

    def advice(self) -> str | None:
        if not self.pressure:
            return None
        if "vram_spill" in self.reasons:
            return "Part of the models is in shared memory. Close other GPU programs, or restart the voice service first and then the assistant (see assistant-gpu-budget)."
        return "The card is nearly full. Close other GPU programs."

    def state(self) -> dict:
        return {"pressure": self.pressure, "reasons": self.reasons, "spill_mb": self.spill, "stalls": self.stalls,
                "for_s": None if self.since is None else round(self._clock() - self.since), "advice": self.advice(), "events": list(self.events)[-10:]}

    def start(self, every: float = 20.0) -> threading.Thread:
        def loop():
            while True:
                try:
                    self.probe()
                except Exception:  # noqa: BLE001 - a failing probe must never take the service down
                    pass
                time.sleep(every)
        t = threading.Thread(target=loop, name="gpu-watchdog", daemon=True)
        t.start()
        return t


def spill_mb() -> int:
    """Shared (system) GPU memory held by Python processes, from the Windows GPU counters. 0 when unavailable. Slow (about a second):
    only the watchdog thread calls it, never a request."""
    if os.name != "nt":
        return 0
    script = ("$c=Get-Counter '\\GPU Process Memory(*)\\Shared Usage' -ErrorAction SilentlyContinue;"
              "$t=0;foreach($s in $c.CounterSamples){if($s.InstanceName -match 'pid_(\\d+)'){$p=Get-Process -Id $Matches[1] -ErrorAction SilentlyContinue;"
              "if($p -and $p.ProcessName -like 'python*'){$t+=$s.CookedValue}}};[int]($t/1MB)")
    try:
        out = subprocess.run(["powershell", "-NoProfile", "-Command", script], capture_output=True, text=True, timeout=10,
                             creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)).stdout.strip()
        return int(out or 0)
    except (OSError, ValueError, subprocess.SubprocessError):
        return 0


WATCHDOG = Watchdog()


def health_flags(stt: Gate = STT, llm: Gate = LLM, gpu: dict | None = None) -> list[str]:
    """Reasons the service looks degraded right now (empty when healthy). Based on the most recent requests only."""
    flags = []
    recent = list(stt.runs)[-20:]
    if len(recent) >= 5 and statistics.median(recent) > THRESHOLDS["stt_run_p50_ms"]:
        flags.append("stt_slow")
    gpu = card() if gpu is None else gpu
    if gpu.get("used_pct", 0) > THRESHOLDS["gpu_used_pct"]:
        flags.append("gpu_memory_pressure")
    if stt.depth >= THRESHOLDS["queue_depth"] or llm.depth >= THRESHOLDS["queue_depth"]:
        flags.append("queue_backlog")
    if stt.counts["timeout"] + llm.counts["timeout"]:
        flags.append("wait_timeouts")
    if WATCHDOG.pressure:
        flags.extend(f for f in WATCHDOG.reasons if f not in flags)
    return flags


def metrics() -> dict:
    gpu = card()
    return {"uptime_s": round(time.time() - STARTED), "process_mb": process_memory_mb(), "gpu": gpu,
            "stt": STT.stats(), "llm": LLM.stats(), "degraded": health_flags(gpu=gpu), "watchdog": WATCHDOG.state(), "thresholds": THRESHOLDS}


def state() -> dict:
    """What the other process (the voice) needs to decide whether to wait: the model is working now, and memory pressure."""
    return {"llm_running": LLM.running > 0, "stt_running": STT.running > 0, "llm_waiting": LLM.depth, "pressure": bool(WATCHDOG.pressure), "mutex": __import__("gpu_mutex").stats}
