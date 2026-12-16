"""Wusool voice service: Chatterbox Multilingual reading fully diacritized Standard Arabic in the selected Syrian voice.

Same contract as before (the site proxy and pages do not change):
    GET  /health -> {"ready": bool, ...}
    POST /speak  {"text": "..."} -> audio/wav

Arabic text is prepared by fusha_text.py: Standard-Arabic number words, full diacritics (CATT), kept punctuation and a
lexicon for names. Each reply is read clause by clause, because long diacritized clauses make Chatterbox run past the
text; every clause is capped to the length its words can need, and anything after a long inner pause is cut.
The previous engine stays in server_omnivoice.py (Start-Voice-OmniVoice.bat) for rollback.
"""
from __future__ import annotations

import asyncio
import collections
import gpu_mutex
from contextlib import asynccontextmanager
import hashlib
import logging
import os
from pathlib import Path
import re
import threading
import time

from fastapi import FastAPI, HTTPException, Request
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import FileResponse, Response
from pydantic import BaseModel

os.environ.setdefault("HF_HUB_OFFLINE", "1")  # everything is local; never wait on the network at startup

HERE = Path(__file__).resolve().parent
MIGRATION_ROOT = HERE.parents[1]
RUNTIME = MIGRATION_ROOT / ".runtime" / "chatterbox"
MODEL_DIR = Path(os.environ.get("CHATTERBOX_MODEL_DIR", str(RUNTIME / "models")))
REFERENCE_AUDIO = Path(os.environ.get("WUSOOL_VOICE_REFERENCE", str(HERE / "voice-reference-short.wav")))
CACHE = Path(os.environ.get("CACHE_DIR", str(RUNTIME / "audio-cache")))
CACHE.mkdir(parents=True, exist_ok=True)
MAX_CHARS = 1000
# The speak route is open to visitors, so the cache of finished readings has a ceiling; the oldest files go first.
CACHE_MAX_BYTES = int(os.environ.get("WUSOOL_VOICE_CACHE_MB", "500")) * 1024 * 1024
# The approved reading (Chatterbox defaults). Changing any of these changes the voice.
SETTINGS = {"exaggeration": 0.5, "cfg_weight": 0.5, "temperature": 0.8}
SEED = 7
PRECISION = os.environ.get("WUSOOL_VOICE_PRECISION", "bf16")  # "bf16" or "fp32"
# "1": token loop through fast_t3 (SDPA + CUDA graph, about 3x faster); "0": the library's own loop.
FAST_DECODE = os.environ.get("WUSOOL_VOICE_FAST", "1") == "1"
VERSION = "chatterbox-mtl-v2|tashkeel-catt-ed|clauses-v2|" + PRECISION + ("|fast-t3-v1" if FAST_DECODE else "")
SENTENCE_PAUSE_S = 0.32
COMMA_PAUSE_S = 0.16
ORIGINS = os.environ.get(
    "ALLOWED_ORIGINS",
    "http://localhost:5045,http://127.0.0.1:5045,http://localhost:7268,"
    "http://127.0.0.1:7268,https://localhost:7268,http://localhost:3000,http://localhost:8793",
).split(",")

logging.basicConfig(level=os.environ.get("LOG_LEVEL", "INFO"))
log = logging.getLogger("wusool-voice")
model = None
diacritize = None
voice_hash = None
model_error: str | None = None
cap = {"tokens": 1000}
generation_lock = threading.Lock()
# Phase III: a request waits at most this long for its turn on the GPU, then gets 503 + Retry-After (the page retries) instead of
# piling up behind earlier reads. A request whose client has gone away is dropped before and between clauses (an abandoned
# read used to keep the GPU for minutes: 96 s and 412 s reads were logged on 2026-12-11 after the service had been idle).
QUEUE_WAIT_S = float(os.environ.get("WUSOOL_VOICE_QUEUE_WAIT_S", "30"))
SLOW_RTF = float(os.environ.get("WUSOOL_VOICE_SLOW_RTF", "6"))   # generation time / audio time; healthy is 0.5-2
recent_rtf: collections.deque = collections.deque(maxlen=12)
counters = {"served": 0, "cached": 0, "busy_503": 0, "cancelled": 0, "slow_reads": 0}


class Cancelled(Exception):
    pass


class Busy(Exception):
    pass


def gpu_snapshot() -> str:
    """Used/total GPU memory and utilisation from nvidia-smi, for the slow-read warning only (never on the request path)."""
    import subprocess
    try:
        out = subprocess.run(["nvidia-smi", "--query-gpu=memory.used,memory.total,utilization.gpu,pstate", "--format=csv,noheader"],
                             capture_output=True, text=True, timeout=3).stdout.strip()
        return f"nvidia-smi: {out}"
    except Exception:  # noqa: BLE001
        return "nvidia-smi unavailable"
last_timing: dict = {}
timing: dict = {}  # per request milliseconds, written only under generation_lock (logging, never changes audio)
ARABIC = re.compile(r"[؀-ۿ]")


def load_model() -> None:
    global model, diacritize, voice_hash, model_error
    import torch
    from chatterbox.mtl_tts import ChatterboxMultilingualTTS
    from fusha_text import Diacritizer

    if not REFERENCE_AUDIO.is_file():
        raise FileNotFoundError(f"Voice reference is missing: {REFERENCE_AUDIO}")
    if not torch.cuda.is_available():
        raise RuntimeError("The Wusool voice requires a CUDA GPU.")
    loaded = ChatterboxMultilingualTTS.from_local(MODEL_DIR, "cuda")
    loaded.prepare_conditionals(str(REFERENCE_AUDIO), exaggeration=SETTINGS["exaggeration"])
    if PRECISION == "bf16":
        # The 0.5B text-to-token model in bfloat16 needs about 1 GB less VRAM; the GPU is shared with the
        # assistant's LLM, and spilling into shared memory makes every reply several times slower.
        loaded.t3.to(dtype=torch.bfloat16)
        loaded.conds.t3.to(dtype=torch.bfloat16)
        torch.cuda.empty_cache()  # hand the freed float32 copy back, or the VRAM stays reserved
    if FAST_DECODE:
        import fast_t3
        fast_t3.install(loaded)
    # The library always allows 1000 speech tokens (40 s); each call is capped to what its clause can need.
    inference = loaded.t3.inference
    loaded.t3.inference = lambda *a, **k: inference(
        *a, **{**k, "max_new_tokens": min(k.get("max_new_tokens") or 1000, cap["tokens"])})
    # Where a read's time goes (diagnostics, added to the X-Voice-Timing header): the text-to-token model, and the speech decoder.
    for owner, name, key in ((loaded.t3, "inference", "t3_ms"), (loaded.s3gen, "inference", "s3gen_ms")):
        def timed(original=getattr(owner, name), key=key):
            def run(*a, **k):
                began = time.perf_counter()
                try:
                    return original(*a, **k)
                finally:
                    timing[key] = timing.get(key, 0) + (time.perf_counter() - began) * 1000
            return run
        setattr(owner, name, timed())
    diacritize = Diacritizer()
    voice_hash = hashlib.sha256(REFERENCE_AUDIO.read_bytes()).hexdigest()
    model = loaded
    model_error = None
    log.info("Chatterbox voice ready on CUDA GPU (%s, fast decode %s)", PRECISION, "on" if FAST_DECODE else "off")


active = 0  # requests being served now: phrase warming only runs while this is zero


def warm_cache() -> None:
    """Reads the replies the assistant says over and over (warm-phrases.json) once, so they are on disk before anyone asks.
    It runs one phrase at a time and only while nobody is waiting, and it uses the same voice and settings as a live request."""
    import json

    try:
        phrases = json.loads((HERE / "warm-phrases.json").read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return
    done = 0
    for phrase in phrases:
        while active:
            time.sleep(1.0)
        try:
            out = cache_path(phrase)
            if model is None:
                return
            if not out.is_file():
                synthesize_to_file(phrase, out)
                done += 1
        except Exception:  # a phrase that fails is simply read when someone asks for it
            log.exception("Warming one phrase failed")
        time.sleep(0.4)
    log.info("Phrase cache warm: %d new of %d", done, len(phrases))


_SINGLETON = None


def ensure_single_instance() -> None:
    """A second copy of this service would load the voice model again (~2.5 GB of the shared 8 GB card) and push every model into
    slow shared memory; on 2026-12-12 two copies started 8 s apart did exactly that (VRAM spill, an LLM call stalled for 14 min).
    A named Windows mutex makes the later copy exit before it loads anything. WUSOOL_VOICE_SINGLE=0 turns the check off."""
    global _SINGLETON
    if os.environ.get("WUSOOL_VOICE_SINGLE", "1") == "0" or os.name != "nt":
        return
    import ctypes
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.CreateMutexW.restype = ctypes.c_void_p
    port = os.environ.get("WUSOOL_OMNIVOICE_PORT", "18793")
    _SINGLETON = kernel.CreateMutexW(None, False, f"Local\\WusoolVoiceSingleton{port}")
    if ctypes.get_last_error() == 183:      # ERROR_ALREADY_EXISTS: another copy owns it
        log.error("Another Wusool voice service is already running on port %s; this copy exits without loading the model.", port)
        os._exit(3)


@asynccontextmanager
async def lifespan(_: FastAPI):
    global model, model_error
    ensure_single_instance()
    try:
        await asyncio.to_thread(load_model)
        if os.environ.get("WUSOOL_VOICE_WARM", "0") == "1":
            threading.Thread(target=warm_cache, name="warm-phrases", daemon=True).start()
    except Exception as exc:  # keep /health available for startup diagnostics
        model_error = f"{type(exc).__name__}: {exc}"
        log.exception("Chatterbox voice failed to load")
    yield
    model = None


app = FastAPI(title="Wusool local voice", lifespan=lifespan)
app.add_middleware(CORSMiddleware, allow_origins=ORIGINS, allow_methods=["GET", "POST"], allow_headers=["*"])


@app.middleware("http")
async def local_only(request: Request, call_next):
    """CORS hides a reply from another site but does not stop the read from running, and a re-pointed DNS name would reach a
    loopback port: both are refused here before anything touches the GPU. The web server sends no Origin."""
    origin = request.headers.get("origin")
    if request.url.hostname not in ("127.0.0.1", "localhost", "::1") or (origin and origin not in ORIGINS):
        return Response(status_code=403)
    return await call_next(request)


class Req(BaseModel):
    text: str
    language: str | None = None


def clauses(sentence: str) -> list[str]:
    """Split at commas so no chunk is long; short pieces are merged into the one before."""
    parts, out = [p.strip() for p in re.split(r"(?<=[،,])\s+", sentence) if p.strip()], []
    for part in parts:
        if out and len(out[-1].split()) < 4:
            out[-1] = f"{out[-1]} {part}"
        else:
            out.append(part)
    return out


def trim(audio, sr: int):
    """Trim edge silence, then drop anything after the first long inner gap (the model running past the text)."""
    import librosa
    import numpy as np

    audio, _ = librosa.effects.trim(audio, top_db=38)
    hop = int(sr * 0.02)
    rms = librosa.feature.rms(y=audio, frame_length=hop * 2, hop_length=hop)[0]
    if rms.size == 0:
        return audio
    quiet = rms < 0.06 * np.percentile(rms, 90)
    run = spoken = 0
    for i, q in enumerate(quiet):
        if q:
            run += 1
            if run * 0.02 >= 0.55 and spoken * 0.02 >= 1.0:
                return audio[: (i - run + 1) * hop + int(sr * 0.08)]
        else:
            run, spoken = 0, spoken + 1
    return audio


def read_clause(text: str, language: str):
    import numpy as np
    import torch

    # Diacritized Arabic reads at about 0.55 s a word; a take that reaches the cap has run past its text,
    # and trim() cuts the run-on part after the pause that follows the real words.
    cap_s = 0.75 * len(text.split()) + 1.5
    cap["tokens"] = int(cap_s * 25)  # speech tokens run at 25 per second
    audio = None
    for attempt in range(2):
        torch.manual_seed(SEED + 1000 * attempt)
        began = time.perf_counter()
        with torch.inference_mode():
            wav = model.generate(text, language_id=language, **SETTINGS)
        raw = wav.squeeze(0).cpu().numpy().astype(np.float32)
        generated = time.perf_counter()
        audio = trim(raw, model.sr)
        timing["generate_ms"] = timing.get("generate_ms", 0) + (generated - began) * 1000
        timing["trim_ms"] = timing.get("trim_ms", 0) + (time.perf_counter() - generated) * 1000
        timing["clauses"] = timing.get("clauses", 0) + 1
        ran_to_cap = len(raw) / model.sr >= cap_s - 0.2
        if audio.size and (not ran_to_cap or len(audio) < 0.85 * len(raw)):
            return audio  # ended by itself, or the run-on tail was found and cut
    return audio


# Text preparation (the Arabic diacritiser, a CPU model) runs BEFORE a read waits for the GPU, under its own lock, so while one
# sentence is being generated the next sentence's vowels are already being added. The result is identical to preparing inside
# the GPU lock (the same function on the same text), so the voice does not change; a small cache skips repeated clauses.
prepare_lock = threading.Lock()
prep_cache: "collections.OrderedDict[str, str]" = collections.OrderedDict()


def _diacritized(clause: str) -> str:
    hit = prep_cache.get(clause)
    if hit is not None:
        prep_cache.move_to_end(clause)
        return hit
    out = diacritize(clause)
    prep_cache[clause] = out
    if len(prep_cache) > 512:
        prep_cache.popitem(last=False)
    return out


def prepare(text: str, language: str | None = None):
    """(language, units, diacritize_ms) for a text. Pure text work, no GPU."""
    from fusha_text import sentences

    began = time.perf_counter()
    if language == "ar" or (language is None and ARABIC.search(text)):
        with prepare_lock:
            units = [_diacritized(c) for s in sentences(text) for c in clauses(s)]
        return "ar", units, (time.perf_counter() - began) * 1000
    cleaned = re.sub(r"\s+", " ", re.sub(r"[*_#`~<>\[\]{}|\\^=+@]", " ", text)).strip()
    return "en", [c for s in re.split(r"(?<=[.!?])\s+", cleaned) for c in clauses(s)], 0.0


def synthesize(text: str, cancel: threading.Event | None = None, prepared=None):
    import numpy as np

    sr = model.sr
    language, units, prep_ms = prepared or prepare(text)
    if prep_ms:
        timing["diacritize_ms"] = prep_ms
    pieces = []
    for unit in units:
        if not re.search(r"\w", unit):
            continue
        if cancel is not None and cancel.is_set():
            raise Cancelled()
        pieces.append(generate_clause(unit, language, cancel))
        end = SENTENCE_PAUSE_S if unit.rstrip().endswith((".", "!", "?", "؟")) else COMMA_PAUSE_S
        pieces.append(np.zeros(int(sr * end), dtype=np.float32))
    if not pieces:
        raise ValueError("nothing to read")
    audio = np.concatenate(pieces[:-1])
    peak = float(np.max(np.abs(audio))) or 1.0
    return audio * (0.95 / peak) if peak > 0.95 else audio


def cache_path(text: str, language: str | None = None) -> Path:
    detected = "ar" if ARABIC.search(text) else "en"
    key_text = text if language is None or language == detected else f"{language}|{text}"
    key = hashlib.sha256(f"{VERSION}|{voice_hash}|{sorted(SETTINGS.items())}|{SEED}|{key_text}".encode("utf-8")).hexdigest()
    return CACHE / f"{key}.wav"


# Cross-process admission: the card's time is shared with the assistant's language model through gpu_mutex (a Windows named mutex).
# Measured here, a model step and a read started together each take ~29 s instead of 2 s and 5 s; one after the other is 7 s.
# So each clause is generated while holding the mutex; the model step waits at most one clause (a few seconds), and a read waits
# (bounded) for a model step, else gives up with Busy and the page retries once.
ADMISSION_WAIT_S = float(os.environ.get("WUSOOL_VOICE_ADMISSION_WAIT_S", "20"))
counters.update({"admission_timeouts": 0})


def generate_clause(unit, language, cancel):
    try:
        with gpu_mutex.hold(ADMISSION_WAIT_S, cancel=(cancel.is_set if cancel is not None else None)):
            return read_clause(unit, language)
    except gpu_mutex.Timeout as why:
        if str(why) == "cancelled":
            raise Cancelled()
        counters["admission_timeouts"] += 1
        raise Busy()


SYNTH_DEADLINE_S = float(os.environ.get("WUSOOL_VOICE_DEADLINE_S", "55"))


class Gone(threading.Event):
    """A cancel flag that also trips when the read has run longer than its deadline (checked between clauses: one clause
    cannot be interrupted once the model is generating it, so the deadline stops the NEXT clause from starting)."""

    def __init__(self):
        super().__init__()
        self.deadline = None
        self.expired = False

    def is_set(self) -> bool:
        if super().is_set():
            return True
        if self.deadline is not None and time.monotonic() > self.deadline:
            self.expired = True
            return True
        return False


def prune_cache(keep: Path) -> None:
    files = []
    for path in CACHE.glob("*.wav"):
        try:
            stat = path.stat()
        except OSError:
            continue
        files.append((stat.st_mtime, stat.st_size, path))
    total = sum(size for _, size, _ in files)
    for _, size, path in sorted(files):
        if total <= CACHE_MAX_BYTES:
            break
        if path == keep:
            continue
        try:
            path.unlink(missing_ok=True)
            total -= size
        except OSError:  # being sent right now: it goes next time
            pass


def synthesize_to_file(text: str, out: Path, cancel: threading.Event | None = None, language: str | None = None) -> None:
    import numpy as np
    import soundfile as sf

    tmp = out.with_suffix(".part.wav")
    prepared = prepare(text, language)     # before waiting for the GPU: overlaps with the read that holds it
    if cancel is not None and cancel.is_set():
        raise Cancelled()
    if not generation_lock.acquire(timeout=QUEUE_WAIT_S):
        raise Busy()
    try:
        if out.is_file():
            return
        if cancel is not None and cancel.is_set():
            raise Cancelled()          # the client left while waiting: do not spend the GPU on it
        if isinstance(cancel, Gone):
            cancel.deadline = time.monotonic() + SYNTH_DEADLINE_S
        try:
            began = time.perf_counter()
            timing.clear()
            audio = synthesize(text, cancel, prepared)
            if audio.ndim != 1 or audio.size == 0 or not np.isfinite(audio).all():
                raise RuntimeError("Chatterbox returned invalid audio")
            sf.write(tmp, audio, model.sr, subtype="PCM_16", format="WAV")
            tmp.replace(out)
            prune_cache(out)
            summary = ", ".join(f"{k}={v:.0f}" for k, v in timing.items())
            last_timing["text"] = f"total={(time.perf_counter() - began) * 1000:.0f}, audio_ms={len(audio) / model.sr * 1000:.0f}, {summary}"
            log.info("spoke %d chars as %.1f s audio in %.1f s (%s)", len(text), len(audio) / model.sr,
                     time.perf_counter() - began, summary)
            rtf = timing.get("generate_ms", 0) / 1000 / max(0.5, len(audio) / model.sr)
            recent_rtf.append(rtf)
            if rtf > SLOW_RTF:
                counters["slow_reads"] += 1
                log.warning("slow read: generation took %.1fx the audio length (healthy is 0.5-2). GPU memory pressure? %s", rtf, gpu_snapshot())
        finally:
            tmp.unlink(missing_ok=True)
            # Hand the allocator's spare blocks back after every read: on this shared 8 GB card a few hundred MB of cache
            # held here pushes the speech and language models into slow shared memory (VRAM spill).
            import torch
            torch.cuda.empty_cache()
    finally:
        generation_lock.release()


@app.get("/health")
def health():
    if model is None:
        return {"ready": False, "model": "chatterbox-multilingual", "error": model_error or "loading"}
    rtf = sorted(recent_rtf)[len(recent_rtf) // 2] if recent_rtf else None
    return {"ready": True, "model": "chatterbox-multilingual", "device": "cuda",
            "voice": "selected Syrian sample, fully diacritized Standard Arabic", "sample_rate": model.sr,
            "generating": generation_lock.locked(), "active": active, "counters": counters, "gpu_mutex": gpu_mutex.stats,
            "rtf_median": None if rtf is None else round(rtf, 2), "degraded": bool(rtf is not None and rtf > SLOW_RTF)}


@app.post("/speak")
async def speak(r: Req, request: Request):
    text = (r.text or "").strip()
    if not text or len(text) > MAX_CHARS:
        raise HTTPException(400, f"text must be 1-{MAX_CHARS} characters")
    if model is None:
        raise HTTPException(503, "The voice is not ready. Check /health and the voice service log.")
    global active
    language = r.language if r.language in ("ar", "en") else None
    out = cache_path(text, language)
    measured = None
    if not out.is_file():
        active += 1
        cancel = Gone()
        job = asyncio.ensure_future(asyncio.to_thread(synthesize_to_file, text, out, cancel, language))
        try:
            # While the read runs, notice a client that has gone away (timeout, barge-in, page closed) and stop the work
            # at the next clause boundary instead of finishing a read nobody will hear.
            while not job.done():
                await asyncio.wait({job}, timeout=0.5)
                if not job.done() and await request.is_disconnected():
                    cancel.set()
            await job
        except Busy:
            counters["busy_503"] += 1
            raise HTTPException(503, "The voice is busy. Try again.", headers={"Retry-After": "2"})
        except Cancelled:
            if cancel.expired:
                counters["deadline_504"] = counters.get("deadline_504", 0) + 1
                log.warning("read abandoned at its %.0f s deadline", SYNTH_DEADLINE_S)
                raise HTTPException(504, "The read ran past its deadline.")
            counters["cancelled"] += 1
            return Response(status_code=499)
        except Exception as exc:
            log.exception("Voice synthesis failed")
            raise HTTPException(502, "The voice could not read this reply.") from exc
        finally:
            cancel.set() if request is not None and job.done() is False else None
            active -= 1
        counters["served"] += 1
        measured = last_timing.get("text")
    if measured is None:
        counters["cached"] += 1
    # Milliseconds of the last uncached read (diagnostics only; a cached reply carries none).
    return FileResponse(out, media_type="audio/wav", filename="wusool-voice.wav",
                        headers={"X-Voice-Timing": measured} if measured else None)
