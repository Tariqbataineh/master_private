"""Local speech for the Wusool assistant.

Speech-to-text: Faster-Whisper on CUDA, with FFmpeg decoding the recording.
Text-to-speech is not here: the site reads replies through the local voice service (tools/wusool-voice).
"""
from __future__ import annotations

import json
import logging
import os
import shutil
import subprocess
import threading
import time
import urllib.request
from pathlib import Path
from threading import Lock, Semaphore

import contextlib

import gpu
import gpu_mutex

ROOT = Path(__file__).resolve().parent


def _ffmpeg_path() -> str | None:
    executable = shutil.which(os.environ.get("WUSOOL_FFMPEG", "ffmpeg"))
    if executable or os.name != "nt" or not os.environ.get("LOCALAPPDATA"):
        return executable
    # WinGet installs it per user. A website launched by an existing Windows process may inherit an older PATH.
    winget = Path(os.environ["LOCALAPPDATA"]) / "Microsoft" / "WinGet"
    link = winget / "Links" / "ffmpeg.exe"
    if link.is_file():
        return str(link)
    return next((str(path) for path in sorted((winget / "Packages").glob("Gyan.FFmpeg_*/*/bin/ffmpeg.exe"), reverse=True)
                 if path.is_file()), None)


FFMPEG = _ffmpeg_path()
SPEECH_WORKER = Semaphore(1)
log = logging.getLogger(__name__)


def stt_available() -> bool:
    return bool(FFMPEG and _FW["model"] is not None)


def warm_up() -> None:
    """Preload the fast recogniser (a no-op when faster-whisper is not installed)."""
    if FFMPEG:
        _fw_model()


def tts_available() -> bool:
    """Whether the local voice service says it is ready."""
    port = os.environ.get("WUSOOL_OMNIVOICE_PORT", "18793")
    try:
        with urllib.request.urlopen(f"http://127.0.0.1:{port}/health", timeout=0.5) as response:
            return json.loads(response.read()).get("ready") is True
    except (OSError, ValueError):
        return False


# ---- fast path: faster-whisper kept loaded in memory (needs the .runtime/wusool-stt environment) ------------------
_FW = {"model": None, "name": "", "device": "", "tried": False}
_FW_LOCK = Lock()
STT_MODEL = os.environ.get("WUSOOL_STT_MODEL", "large-v3-turbo")
STT_HINT = ("وصول، حجز موعد، أقرب فرع، خدمات الوصول، أكاديمية أورنج للبرمجة، إربد، عمّان. "
            "الأيام: الأحد الاثنين الثلاثاء الأربعاء الخميس الجمعة السبت. "
            "الشهور: كانون الثاني، شباط، آذار، نيسان، أيار، حزيران، تموز، آب، أيلول، تشرين الأول، تشرين الثاني، كانون الأول.")


def _fw_model():
    """Loads faster-whisper once on CUDA. The smaller model is also CUDA-only."""
    with _FW_LOCK:
        if _FW["tried"]:
            return _FW["model"]
        _FW["tried"] = True
        try:
            # A voice environment already ships CUDA 12 libraries (inside torch); reuse them for the GPU.
            for env in ("omnivoice", "chatterbox"):
                torch_lib = ROOT.parents[1] / ".runtime" / env / "venv" / "Lib" / "site-packages" / "torch" / "lib"
                if torch_lib.is_dir() and hasattr(os, "add_dll_directory"):
                    os.add_dll_directory(str(torch_lib))
                    os.environ["PATH"] = str(torch_lib) + os.pathsep + os.environ.get("PATH", "")
            from faster_whisper import WhisperModel
        except Exception:
            return None
        root = str(ROOT.parents[1] / ".runtime" / "wusool-stt" / "models")
        import numpy as np
        for name in dict.fromkeys((STT_MODEL, "small")):
            try:
                model = WhisperModel(name, device=os.environ.get("WUSOOL_STT_DEVICE", "cuda"), compute_type=os.environ.get("WUSOOL_STT_COMPUTE", "int8_float16"), download_root=root,
                                     local_files_only=True)
                list(model.transcribe(np.zeros(16000, dtype=np.float32), language="ar", beam_size=1)[0])
                _reuse_encoder(model)
                _FW.update(model=model, name=name, device=os.environ.get("WUSOOL_STT_DEVICE", "cuda"))
                return model
            except Exception as error:
                log.warning("Faster-Whisper %s could not start on CUDA: %s", name, type(error).__name__)
        return None


def stt_engine() -> str:
    return f"faster-whisper/{_FW['device']}" if _FW["model"] is not None else "unavailable"


def stt_model() -> str | None:
    return _FW["name"] or None


# faster-whisper discards the encoder output it computes to detect the language and then encodes the same 30-second
# window again to transcribe it: a second full encoder pass (about 1.5 s here). The last window is kept for the length
# of one request and reused only when the next window is exactly equal, so the transcript is unchanged.
_ENCODED: dict = {}


def _reuse_encoder(model) -> None:
    import numpy as np
    original = model.encode

    def encode(features):
        previous = _ENCODED.get("features")
        if previous is not None and previous.shape == features.shape and np.array_equal(previous, features):
            return _ENCODED["output"]
        output = original(features)
        _ENCODED.update(features=np.array(features, copy=True), output=output)
        return output

    model.encode = encode


def _arabic_or_english(model, samples, vad: dict) -> str:
    """The site speaks Arabic and English only: pick the likelier of the two from one encoder pass, which
    the transcription then reuses. Prepares the window exactly as WhisperModel.transcribe does."""
    from faster_whisper.audio import pad_or_trim
    from faster_whisper.vad import VadOptions, collect_chunks, get_speech_timestamps
    import numpy as np
    try:
        chunks, _ = collect_chunks(samples, get_speech_timestamps(samples, VadOptions(**vad)))
        audio = np.concatenate(chunks, axis=0)
        features = model.feature_extractor(audio)
        window = pad_or_trim(features[:, :min(model.feature_extractor.nb_max_frames, features.shape[-1] - 1)])
        scores = dict(model.model.detect_language(model.encode(window))[0])
    except (ValueError, IndexError, RuntimeError) as failure:  # no speech found: the transcription returns nothing anyway
        log.info("Language check skipped: %s", type(failure).__name__)
        return "ar"
    return "en" if scores.get("<|en|>", 0.0) > scores.get("<|ar|>", 0.0) else "ar"


def _decode(audio: bytes, timing: dict | None = None):
    """The recording as 16 kHz mono float samples (at most 25 s)."""
    import numpy as np
    started = time.perf_counter()
    raw = subprocess.run([FFMPEG, "-nostdin", "-hide_banner", "-loglevel", "error", "-i", "pipe:0", "-vn", "-ac", "1", "-ar", "16000",
                          "-t", "25", "-f", "f32le", "-"], input=audio, capture_output=True, timeout=30, check=True,
                         creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)).stdout
    samples = np.frombuffer(raw, dtype=np.float32)
    if timing is not None:
        timing["decode_ms"] = round((time.perf_counter() - started) * 1000)
        timing["audio_ms"] = round(samples.size / 16)
    return samples


def _fw_transcribe(model, audio: bytes, language: str, timing: dict | None = None) -> str:
    timing = {} if timing is None else timing
    return _fw_transcribe_samples(model, _decode(audio, timing), language, timing)


# A recognition has a deadline and can be cancelled. CTranslate2 cannot be interrupted once it is computing (a recognition is
# a few hundred ms on a free card), so every WAIT is bounded instead: for the line to the card, for the card's time shared with the
# voice and the language model (gpu_mutex), and the caller stops waiting for the answer at the deadline. A recognition that
# is still queued when its caller has gone away or its deadline has passed never starts.
STT_DEADLINE_S = float(os.environ.get("WUSOOL_STT_DEADLINE_S", "15"))
_SCOPE = threading.local()


class SttDeadline(Exception):
    """The recognition did not finish within its deadline (the card was busy with something else)."""


class SttCancelled(Exception):
    """The caller went away."""


@contextlib.contextmanager
def stt_scope(cancel, deadline_s: float | None = None):
    _SCOPE.value = (cancel, time.monotonic() + (STT_DEADLINE_S if deadline_s is None else deadline_s))
    try:
        yield
    finally:
        _SCOPE.value = None


def _stt_left() -> float | None:
    value = getattr(_SCOPE, "value", None)
    if value is None:
        return None
    cancel, deadline = value
    if cancel is not None and cancel.is_set():
        raise SttCancelled()
    left = deadline - time.monotonic()
    if left <= 0:
        raise SttDeadline()
    return left


def _fw_transcribe_samples(model, samples, language: str, timing: dict, priority: int | None = None) -> str:
    if samples.size < 1600:
        return ""

    wake = language == "wake"
    vad = {"min_silence_duration_ms": 300, **({"min_speech_duration_ms": 100, "speech_pad_ms": 300} if wake else {})}

    def run(lang):
        # Temperature fallback re-decodes a whole window; timestamps add tokens nobody reads. Both only cost time.
        segments, _ = model.transcribe(samples, language=lang, beam_size=int(os.environ.get("WUSOOL_STT_BEAM", "1")), condition_on_previous_text=False, vad_filter=True,
                                       temperature=0.0, without_timestamps=True, vad_parameters=vad,
                                       initial_prompt=None if wake else STT_HINT if lang == "ar" else None)
        return " ".join(seg.text.strip() for seg in segments).strip()

    queued = time.perf_counter()
    # A person's recording goes before a background wake probe, and a probe is dropped rather than queued.
    background = priority == gpu.WAKE or wake
    left = _stt_left()
    with gpu.STT.use(priority if priority is not None else gpu.WAKE if wake else gpu.TURN, timeout=min(20.0, left) if left is not None else 20.0, kind="wake" if wake else "turn"):
        timing["queue_ms"] = round((time.perf_counter() - queued) * 1000)
        try:
            left = _stt_left()
            # The card is shared with the voice and the language model: wait (bounded, cancellable) for the other process's turn.
            value = getattr(_SCOPE, "value", None)
            wait = min(1.5 if background else 10.0, left if left is not None else 10.0)
            try:
                with gpu_mutex.hold(wait, cancel=(value[0].is_set if value and value[0] is not None else None)):
                    _stt_left()
                    began = time.perf_counter()
                    chosen = "ar" if wake else language if language in {"ar", "en"} else _arabic_or_english(model, samples, vad)
                    timing["language_ms"] = round((time.perf_counter() - began) * 1000)
                    timing["lang"] = chosen
                    text = run(chosen)
            except gpu_mutex.Timeout as why:
                if str(why) == "cancelled":
                    raise SttCancelled()
                raise gpu.Busy("the voice is using the card", retry_after=2)
        finally:
            _ENCODED.clear()
        timing["recognize_ms"] = round((time.perf_counter() - queued) * 1000) - timing["queue_ms"]
    if wake:
        if os.environ.get("WUSOOL_WAKE_DEBUG") == "1":
            log.info("WAKE TRANSCRIPT: %r", text)
        else:
            log.info("Wake transcription completed (%d characters)", len(text))
    return " ".join(text.split())[:400]


def transcribe(audio: bytes, language: str, timing: dict | None = None) -> str:
    model = _fw_model() if FFMPEG else None
    if model is None:
        raise RuntimeError("Speech recognition requires a local CUDA model and FFmpeg.")
    return _fw_transcribe(model, audio, language, timing)


# ---------------------------------------------------------------------------------------------------------------------
# Incremental recognition. While a person is still speaking the page sends the recording in pieces (the same MediaRecorder
# stream, so the pieces simply concatenate). Whenever a pause of half a second follows a stretch of speech, that stretch is
# recognised and kept; when the recording ends only what came after the last pause is left to recognise. A background piece
# runs at the lowest priority, so a person's finished recording or a model step always goes first, and it is dropped (not
# queued) when the card is busy: the final step then simply recognises more. Nothing here changes what is recognised: a
# piece ends at a silence the VAD would have cut at anyway.
_SESSIONS: dict = {}
_SESSION_LOCK = threading.Lock()
MAX_SESSIONS, SESSION_TTL_S, MAX_SESSION_BYTES = 8, 90.0, 2_000_000
COMMIT_SILENCE = 8000          # 0.5 s at 16 kHz
MIN_COMMIT_SPEECH = 16000      # a piece is worth recognising from one second of audio


def _session(sid: str, create: bool):
    now = time.monotonic()
    with _SESSION_LOCK:
        for key in [k for k, v in _SESSIONS.items() if now - v["touched"] > SESSION_TTL_S]:
            _SESSIONS.pop(key, None)
        entry = _SESSIONS.get(sid)
        if entry is None and create:
            if len(_SESSIONS) >= MAX_SESSIONS:
                raise gpu.Busy("too many open recordings", retry_after=2)
            entry = _SESSIONS[sid] = {"buf": bytearray(), "done": 0, "texts": [], "lang": None, "touched": now, "lock": threading.Lock(), "pieces": 0}
        if entry is not None:
            entry["touched"] = now
        return entry


def stream_feed(sid: str, chunk: bytes, language: str) -> dict:
    """Adds a piece of the recording; recognises the finished stretch of speech so far, if there is one. Never raises for load."""
    model = _fw_model() if FFMPEG else None
    if model is None:
        raise RuntimeError("Speech recognition requires a local CUDA model and FFmpeg.")
    entry = _session(sid, True)
    with entry["lock"]:
        if len(entry["buf"]) + len(chunk) > MAX_SESSION_BYTES:
            return {"text": " ".join(entry["texts"]), "pieces": entry["pieces"], "skipped": "too long"}
        entry["buf"] += chunk
        timing: dict = {}
        try:
            samples = _decode(bytes(entry["buf"]), timing)
            tail = samples[entry["done"]:]
            if tail.size < MIN_COMMIT_SPEECH + COMMIT_SILENCE:
                return {"text": " ".join(entry["texts"]), "pieces": entry["pieces"]}
            from faster_whisper.vad import VadOptions, get_speech_timestamps
            spans = get_speech_timestamps(tail, VadOptions(min_silence_duration_ms=300))
            cut = None
            for span in spans:                      # the last speech that is followed by at least half a second of quiet
                if tail.size - span["end"] >= COMMIT_SILENCE and span["end"] >= MIN_COMMIT_SPEECH:
                    cut = span["end"]
            if cut is None:
                return {"text": " ".join(entry["texts"]), "pieces": entry["pieces"]}
            piece = tail[:cut]
            began = time.perf_counter()
            info: dict = {}
            text = _fw_transcribe_samples(model, piece, entry["lang"] or language, info, priority=gpu.WAKE)
            if not text:
                return {"text": " ".join(entry["texts"]), "pieces": entry["pieces"]}
            entry["lang"] = entry["lang"] or info.get("lang")
            entry["texts"].append(text)
            entry["done"] += cut
            entry["pieces"] += 1
            log.info("Incremental piece %d: %d ms audio recognised in %d ms", entry["pieces"], cut // 16, round((time.perf_counter() - began) * 1000))
        except gpu.Busy:
            pass                                    # the card is busy with something more important; the final step covers it
        return {"text": " ".join(entry["texts"]), "pieces": entry["pieces"]}


def stream_finish(sid: str, chunk: bytes, language: str, timing: dict | None = None) -> str:
    """The last piece of the recording: the text of the kept stretches plus the recognition of everything after them."""
    model = _fw_model() if FFMPEG else None
    if model is None:
        raise RuntimeError("Speech recognition requires a local CUDA model and FFmpeg.")
    timing = {} if timing is None else timing
    entry = _session(sid, False)
    if entry is None:                               # nothing was sent before (or it expired): a plain, whole recognition
        timing["pieces"] = 0
        return transcribe(chunk, language, timing)
    with entry["lock"]:
        entry["buf"] += chunk
        try:
            samples = _decode(bytes(entry["buf"]), timing)
            tail = samples[entry["done"]:]
            timing["pieces"], timing["tail_ms"] = entry["pieces"], round(tail.size / 16)
            lang = entry["lang"] or language
            text = _fw_transcribe_samples(model, tail, lang if lang in {"ar", "en", "wake"} else language, timing)
            return " ".join((" ".join(entry["texts"]) + " " + text).split())[:400]
        finally:
            with _SESSION_LOCK:
                _SESSIONS.pop(sid, None)
