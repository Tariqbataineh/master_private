"""Loopback-only HTTP service used by the Wusool server for the AI assistant.

    POST /plan        JSON  {messages, tools, language, context} -> {reply, tool_calls}
    POST /plan?stream JSON  same request -> lines: {t:s,text} per spoken sentence, then {t:final,...}
    POST /transcribe  audio (webm/ogg/mp4/wav), ?lang=ar|en       -> {text}
    GET  /health                                                  -> {brain, stt, tts, model}

Browsers never call this service directly: the Wusool server authenticates the user,
chooses the tools they may use, and forwards requests here.
"""
from __future__ import annotations

import argparse
import socket
import json
import re
import subprocess
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlsplit

import brain
import gpu
import llm
import voice

HOSTS = {"127.0.0.1", "localhost"}
MAX_JSON = 256_000
MAX_AUDIO = 2_000_000
AUDIO_TYPES = {"audio/webm", "audio/ogg", "audio/mp4", "audio/wav", "audio/x-wav", "audio/mpeg"}


class Handler(BaseHTTPRequestHandler):
    server_version = "WusoolAssistant/1"

    def log_message(self, fmt, *args):
        try:
            sys.stderr.write("%s %s\n" % (self.address_string(), fmt % args))
        except (OSError, ValueError):
            # The host's diagnostic pipe can close while the service is still listening.
            # Request logging runs before response headers and must not abort the reply.
            pass

    def _loopback(self) -> bool:
        host = (self.headers.get("Host") or "").rsplit(":", 1)[0].strip("[]")
        return self.client_address[0] in {"127.0.0.1", "::1"} and host in HOSTS

    def _send(self, status: int, body: bytes, content_type: str, retry_after: int | None = None):
        try:
            self.send_response(status)
            if retry_after is not None:
                self.send_header("Retry-After", str(retry_after))
            self.send_header("Content-Type", content_type)
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.send_header("X-Content-Type-Options", "nosniff")
            self.end_headers()
            self.wfile.write(body)
        except (ConnectionError, OSError):
            self.close_connection = True  # client disconnected; never attempt a second response
            self.log_message("client disconnected while sending %s", status)

    def _json(self, status: int, value, retry_after: int | None = None):
        self._send(status, json.dumps(value, ensure_ascii=False).encode("utf-8"), "application/json; charset=utf-8", retry_after)

    def _body(self, limit: int, allow_empty: bool = False) -> bytes | None:
        try:
            size = int(self.headers.get("Content-Length", "-1"))
        except ValueError:
            size = -1
        if not (0 if allow_empty else 1) <= size <= limit:
            self._json(413, {"error": "payload size not accepted"})
            return None
        return self.rfile.read(size)

    def _bounded(self, fn, deadline_s: float | None = None):
        """Runs a recognition on a worker thread and waits for it at most `deadline_s`. The wait ends early when the client
        closes the connection; either way the worker is told to stop (a recognition still queued never starts)."""
        cancel, out = threading.Event(), {}

        def work():
            with voice.stt_scope(cancel, deadline_s):
                try:
                    out["value"] = fn()
                except BaseException as failure:  # noqa: BLE001 - handed back to the request thread
                    out["error"] = failure

        worker = threading.Thread(target=work, name="stt-request", daemon=True)
        worker.start()
        limit = time.monotonic() + (voice.STT_DEADLINE_S if deadline_s is None else deadline_s) + 1.0
        while worker.is_alive():
            worker.join(0.25)
            if worker.is_alive() and self._peer_gone():
                cancel.set()
                raise voice.SttCancelled()
            if worker.is_alive() and time.monotonic() > limit:
                cancel.set()
                raise voice.SttDeadline()
        if "error" in out:
            raise out["error"]
        return out["value"]

    def _peer_gone(self) -> bool:
        """True when the client closed its end of the connection (a read of 0 bytes), without consuming anything."""
        try:
            import select
            readable, _, _ = select.select([self.connection], [], [], 0)
            if not readable:
                return False
            return self.connection.recv(1, socket.MSG_PEEK) == b""
        except (BlockingIOError, InterruptedError):
            return False
        except OSError:
            return True

    def _stream_plan(self, payload: dict):
        """Same plan as /plan, sent as lines: {"t":"s","text":sentence} while the model writes, then {"t":"final",...}."""
        alive = True

        def line(value) -> bool:
            nonlocal alive
            if alive:
                try:
                    self.wfile.write(json.dumps(value, ensure_ascii=False).encode("utf-8") + b"\n")
                    self.wfile.flush()
                except (ConnectionError, OSError):
                    alive = False  # the page went away: stop the model, nobody will hear the rest
            return alive

        try:
            self.send_response(200)
            self.send_header("Content-Type", "application/x-ndjson; charset=utf-8")
            self.send_header("Cache-Control", "no-store")
            self.send_header("X-Content-Type-Options", "nosniff")
            self.send_header("Connection", "close")
            self.end_headers()
        except (ConnectionError, OSError):
            self.close_connection = True
            return
        self.close_connection = True  # the body has no length: it ends when the connection closes
        try:
            with llm.request_scope(cancel=self._peer_gone):
                result = brain.plan_stream(payload, lambda sentence: line({"t": "s", "text": sentence}), gone=self._peer_gone)
            line({"t": "final", **result})
        except llm.DeadlineExceeded:
            line({"t": "error", "error": "inference_deadline"})
        except llm.Cancelled:
            pass  # the page hung up: nothing to tell it
        except gpu.Busy as busy:
            line({"t": "error", "error": "busy", "reason": busy.reason})
        except (RuntimeError, TimeoutError, OSError, ValueError) as error:
            line({"t": "error", "error": f"model unavailable: {error.__class__.__name__}"})

    def do_GET(self):
        if not self._loopback():
            return self._json(403, {"error": "loopback only"})
        if urlsplit(self.path).path == "/health":
            return self._json(200, {"brain": brain.available(), "model": brain.MODEL,
                                    "stt": voice.stt_available(), "stt_engine": voice.stt_engine(), "stt_model": voice.stt_model(),
                                    "tts": voice.tts_available(), "degraded": gpu.health_flags()})
        if urlsplit(self.path).path == "/gpu/state":
            return self._json(200, gpu.state())
        if urlsplit(self.path).path == "/metrics":
            return self._json(200, gpu.metrics())
        self._json(404, {"error": "not found"})

    def do_POST(self):
        if not self._loopback() or self.headers.get("Origin"):
            return self._json(403, {"error": "loopback only"})
        url = urlsplit(self.path)
        if url.path == "/plan":
            raw = self._body(MAX_JSON)
            if raw is None:
                return
            try:
                payload = json.loads(raw)
                if not isinstance(payload, dict):
                    raise ValueError
            except ValueError:
                return self._json(400, {"error": "invalid JSON"})
            if "stream" in parse_qs(url.query):
                return self._stream_plan(payload)
            try:
                with llm.request_scope(cancel=self._peer_gone):
                    return self._json(200, brain.plan(payload))
            except llm.DeadlineExceeded:
                return self._json(504, {"error": "inference_deadline"})
            except llm.Cancelled:
                self.close_connection = True
                return None  # the client is gone
            except gpu.Busy as busy:
                return self._json(429, {"error": "busy", "reason": busy.reason}, busy.retry_after)
            except (RuntimeError, TimeoutError, OSError, ValueError) as error:
                return self._json(503, {"error": f"model unavailable: {error.__class__.__name__}"})
        if url.path == "/transcribe":
            if self.headers.get_content_type() not in AUDIO_TYPES:
                return self._json(415, {"error": "unsupported audio type"})
            query = parse_qs(url.query)
            raw = self._body(MAX_AUDIO, allow_empty=(query.get("op") or [""])[0] == "finish")
            if raw is None:
                return
            language = (query.get("lang") or ["auto"])[0]
            sid, op = (query.get("sid") or [""])[0], (query.get("op") or [""])[0]
            try:
                timing = {}
                if sid and op in {"feed", "finish"}:   # incremental recognition: see voice.stream_feed
                    if not re.fullmatch(r"[A-Za-z0-9_-]{8,64}", sid):
                        return self._json(400, {"error": "bad session"})
                    if op == "feed":
                        return self._json(200, self._bounded(lambda: voice.stream_feed(sid, raw, language), 8.0))
                    text = self._bounded(lambda: voice.stream_finish(sid, raw, language, timing))
                    return self._json(200, {"text": text, "timing": timing})
                text = self._bounded(lambda: voice.transcribe(raw, language, timing))
                return self._json(200, {"text": text, "timing": timing})
            except voice.SttDeadline:
                return self._json(504, {"error": "stt_deadline"}, 2)
            except voice.SttCancelled:
                self.close_connection = True
                return None  # the client is gone
            except gpu.Busy as busy:
                return self._json(429, {"error": "busy", "reason": busy.reason}, busy.retry_after)
            except RuntimeError as error:
                return self._json(503, {"error": str(error)})
            except (subprocess.SubprocessError, OSError):
                return self._json(422, {"error": "the recording could not be read"})
        self._json(404, {"error": "not found"})


class SingleInstanceServer(ThreadingHTTPServer):
    """Windows lets two processes bind the same port unless address reuse is off. A second copy of this
    service would load the models again and overflow the graphics card, so it must fail at bind time."""
    allow_reuse_address = False

    def server_bind(self):
        if hasattr(socket, "SO_EXCLUSIVEADDRUSE"):
            self.socket.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        super().server_bind()


def main():
    # Some lines printed here are Arabic; a redirected Windows console is cp1252 and would stop the service.
    for stream in (sys.stdout, sys.stderr):
        if stream and hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8", errors="replace")
    import logging
    logging.basicConfig(level=logging.INFO)
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8794)
    args = parser.parse_args()
    def warm_models():
        voice.warm_up()
        print("llm:", brain.warm_up(), flush=True)
        print(f"Assistant models: brain={brain.available()} stt={voice.stt_available()} "
              f"({voice.stt_engine()}) tts={voice.tts_available()}", flush=True)

    with SingleInstanceServer(("127.0.0.1", args.port), Handler) as server:
        print(f"Wusool assistant ({brain.MODEL}): http://127.0.0.1:{server.server_port}", flush=True)
        threading.Thread(target=warm_models, name="assistant-warmup", daemon=True).start()
        gpu.WATCHDOG.start()   # memory-pressure / VRAM-spill detection (reports and sheds background work; never restarts anything)
        server.serve_forever()


if __name__ == "__main__":
    main()
