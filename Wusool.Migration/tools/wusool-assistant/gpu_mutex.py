"""One GPU-time lock shared by the assistant (language model) and the voice (Chatterbox), across processes. Windows named mutex.

Why: measured on this 8 GB card, the same model steps run alone take 2.0 s (language model) and 5.1 s (voice), but started at the same moment
they BOTH take ~29 s (e2e/concurrency.py), far worse than running one after the other (7 s). Two processes time-slicing one GPU is the
failure, so the heavy work of the two is serialised: whoever holds the mutex generates, the other waits (bounded) or is refused (Busy).
The recogniser (0.3 s, measured fine beside the model) is NOT behind it. A holder keeps only this one lock while working, so there is no
hold-and-wait and no deadlock; if a holder process dies the OS releases the mutex (WAIT_ABANDONED is treated as acquired).
Identical copy lives in tools/wusool-voice/. WUSOOL_GPU_MUTEX=off disables it.
"""
from __future__ import annotations

import contextlib
import ctypes
import os
import sys
import threading
import time

NAME = "Local\\WusoolGpuTurn"
ENABLED = os.environ.get("WUSOOL_GPU_MUTEX", "on") != "off" and sys.platform == "win32"
_WAIT_OBJECT_0, _WAIT_ABANDONED, _WAIT_TIMEOUT = 0, 0x80, 0x102
stats = {"acquired": 0, "waited_ms": 0, "timeouts": 0, "max_wait_ms": 0}
_handle = None
_init = threading.Lock()


class Timeout(Exception):
    """The other process held the card for the whole time allowed."""


def _get():
    global _handle
    with _init:
        if _handle is None:
            k = ctypes.windll.kernel32
            k.CreateMutexW.restype = ctypes.c_void_p
            _handle = k.CreateMutexW(None, False, NAME)
    return _handle


@contextlib.contextmanager
def hold(timeout_s: float = 20.0, cancel=None):
    """Acquire for the with-block (same thread must release: it does). cancel() true while waiting -> Timeout('cancelled')."""
    if not ENABLED:
        yield
        return
    k = ctypes.windll.kernel32
    k.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_uint32]
    k.ReleaseMutex.argtypes = [ctypes.c_void_p]
    handle = _get()
    began = time.perf_counter()
    while True:
        left = timeout_s - (time.perf_counter() - began)
        if left <= 0:
            stats["timeouts"] += 1
            raise Timeout("gpu busy")
        result = k.WaitForSingleObject(handle, int(min(left, 0.25) * 1000))
        if result in (_WAIT_OBJECT_0, _WAIT_ABANDONED):
            break
        if cancel is not None and cancel():
            raise Timeout("cancelled")
    waited = (time.perf_counter() - began) * 1000
    stats["acquired"] += 1
    stats["waited_ms"] += int(waited)
    stats["max_wait_ms"] = max(stats["max_wait_ms"], int(waited))
    try:
        yield
    finally:
        k.ReleaseMutex(handle)
