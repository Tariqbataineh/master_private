"""Local server for the Orange Coding Academy Irbid visitor guide.

  python server.py                 -> http://127.0.0.1:8780   (this computer only)
  python server.py --host 0.0.0.0  -> reachable from phones on the same Wi-Fi (no internet, nothing leaves the network)

Photos are processed in memory and never stored.
"""
import argparse
import base64
import binascii
import hashlib
import json
import os
import secrets
import ssl
import sys
import threading
import webbrowser
from collections import OrderedDict
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from time import monotonic
from urllib.parse import urlsplit

os.environ.setdefault("OPENCV_IO_MAX_IMAGE_PIXELS", str(50_000_000))  # read by OpenCV when it is imported
import cv2
import numpy as np

import dino_client
import guide
import live_guide
from recognizer import REFS, Recognizer, decide

HERE = Path(__file__).parent
MAX_BODY = 15 * 1024 * 1024
MAX_LIVE_FRAME = 2 * 1024 * 1024
LOCK = threading.Lock()
RECOGNIZER = Recognizer()
SESSIONS = OrderedDict()
SESSIONS_LOCK = threading.Lock()
SESSION_LIFETIME = 20 * 60
MAX_SESSIONS = 64


def active_session(token, new_session=None):
    now = monotonic()
    with SESSIONS_LOCK:
        while SESSIONS and now - next(iter(SESSIONS.values())).updated > SESSION_LIFETIME:
            SESSIONS.popitem(last=False)
        if new_session is not None:
            SESSIONS[token] = new_session
            if len(SESSIONS) > MAX_SESSIONS:
                SESSIONS.popitem(last=False)
        session = SESSIONS.get(token)
        if session is not None:
            session.updated = now
            SESSIONS.move_to_end(token)
        return session


QR = cv2.QRCodeDetector()
QR_ARUCO = cv2.QRCodeDetectorAruco() if hasattr(cv2, "QRCodeDetectorAruco") else None  # newer OpenCV only


def qr_texts(img):
    """Decoding attempts, cheapest first: a code shown on a phone screen is often small, soft, washed out or mirrored."""
    gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY) if img.ndim == 3 else img
    if QR_ARUCO:
        yield QR_ARUCO, gray
    yield QR, img
    scale = 2 if max(gray.shape) <= 960 else 1  # large frames already have enough pixels
    big = cv2.resize(gray, None, fx=scale, fy=scale, interpolation=cv2.INTER_CUBIC) if scale > 1 else gray
    sharp = cv2.addWeighted(big, 1.8, cv2.GaussianBlur(big, (0, 0), 2), -0.8, 0)
    yield QR, sharp
    yield QR, cv2.flip(sharp, 1)


VISION = None  # the optional DINOv2 helper; started by the programs, never by importing this module


def start_vision():
    global VISION
    if VISION is None:
        VISION = dino_client.Vision()
        print(VISION.status, flush=True)


def vision_of(jpeg):
    return VISION.ask(jpeg) if VISION else None


def marker_in(img):
    """The place named by a Wusool QR marker in the frame, or None. Other QR codes are ignored."""
    for detector, picture in qr_texts(img):
        try:
            text = detector.detectAndDecode(picture)[0]
        except cv2.error:
            continue
        if text.startswith(live_guide.QR_PREFIX):
            place = text[len(live_guide.QR_PREFIX):]
            if place in guide.PLACES:
                return place
        elif text:
            return None  # some other QR code
    return None


def analysis(marker, scores):
    """What this one frame looked like, shown for troubleshooting only. It never produces a route."""
    if marker:
        return f"قرأت علامة QR: {guide.PLACES[marker]['ar']}"
    answer = decide(scores)
    if not answer["best"] or answer["score"] <= 0:
        return "ما في أي تشابه مع صور أماكن الأكاديمية."
    strength = "مؤكد بهاللقطة" if answer["confident"] else "غير مؤكد"
    return (f"أقرب مكان: {guide.PLACES[answer['best']]['ar']} ({strength}) · "
            f"النقاط {answer['score']:.0f} (المطلوب 30) · التاني {answer['second']:.0f} (المطلوب 3 أضعاف)")


def second_opinion(vision):
    if not vision:
        return f" · {VISION.status}" if VISION and not VISION.ready else ""
    return f" · DINOv2: {guide.PLACES[vision[0]]['ar']} (تقدّم {vision[1]:.2f}، المطلوب {live_guide.DINO_LEAD})"


def decode_image(raw: bytes):
    """The picture, or None when it is not an image or is too large to open safely."""
    try:
        return cv2.imdecode(np.frombuffer(raw, np.uint8), cv2.IMREAD_COLOR)
    except cv2.error:
        return None


def thumb_for(place: str) -> str:
    """A fixed, representative reference frame for each place (middle frame of its longest clip)."""
    files = sorted((REFS / place).glob("*.jpg"))
    by_clip: dict[str, list[Path]] = {}
    for f in files:
        by_clip.setdefault(f.name.split("_")[0], []).append(f)
    best = max(by_clip.values(), key=len)
    return best[len(best) // 2].name


# A visitor adds photos one at a time, and each request carries all of them.  Keep the place SCORES of recent photos
# (never the photos) for a few minutes so only the new photo is matched.
SCORE_CACHE: "OrderedDict[str, dict]" = OrderedDict()
SCORE_CACHE_MAX = 64


def scores_for(raw: bytes, img) -> dict:
    key = hashlib.sha1(raw).hexdigest()
    if key in SCORE_CACHE:
        SCORE_CACHE.move_to_end(key)
        return SCORE_CACHE[key]
    scores = RECOGNIZER.scores(img)
    SCORE_CACHE[key] = scores
    while len(SCORE_CACHE) > SCORE_CACHE_MAX:
        SCORE_CACHE.popitem(last=False)
    return scores


THUMBS = {p: thumb_for(p) for p in guide.PLACES if (REFS / p).is_dir()}


def places_payload(lang: str) -> list[dict]:
    return [{"id": p, "name": guide.PLACES[p][lang], "hint": guide.PLACES[p]["hint_" + lang],
             "thumb": f"/thumb/{p}/{THUMBS[p]}" if p in THUMBS else None, "destination": p in guide.DESTINATIONS}
            for p in guide.PLACES]


PHOTOS = HERE / "data" / "photos"  # one hand-picked picture per place (no people), shown to the visitor


def photo_places() -> list:
    return [p for p in guide.PLACES if (PHOTOS / f"{p}.jpg").is_file()]


def status_payload(lang: str = "ar") -> dict:
    """Whether the service is usable, for a local application to check before using the guide."""
    return {"name": "orange-irbid-guide", "ready": True, "places": len(THUMBS), "references": len(RECOGNIZER.refs),
            "voice": live_guide.voice_available(), "vision_ready": bool(VISION and VISION.ready),
            "vision": VISION.status if VISION else "DINOv2: غير مشغّل", "modes": ["walking", "wheelchair"], "photos": photo_places(),
            "destinations": [{"id": p, "name": guide.PLACES[p][lang],
                              "wheelchair": any(end == p for _, end in guide.WHEELCHAIR_ROUTES)} for p in guide.DESTINATIONS]}


class Handler(BaseHTTPRequestHandler):
    server_version = "OrangeGuide/1.0"

    def log_message(self, fmt, *args):  # quiet
        pass

    def _send(self, code: int, body: bytes, ctype: str, cache: str = "no-store"):
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", cache)
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Content-Security-Policy", "default-src 'self'; img-src 'self' blob: data:; media-src 'self' blob:; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; frame-ancestors 'none'")
        self.send_header("Referrer-Policy", "no-referrer")
        self.end_headers()
        self.wfile.write(body)

    def _json(self, code: int, obj):
        self._send(code, json.dumps(obj, ensure_ascii=False).encode("utf-8"), "application/json; charset=utf-8")

    def _allowed(self) -> bool:
        """Refuses other sites' pages (Origin of another host) and, on a loopback server, foreign host names (DNS rebinding)."""
        host = self.headers.get("Host") or ""
        origin = self.headers.get("Origin")
        if origin and urlsplit(origin).netloc != host:
            return False
        if self.server.server_address[0] not in ("127.0.0.1", "::1"):
            return True  # opened to the Wi-Fi on purpose (--host 0.0.0.0): phones use the machine's address
        return host.rsplit(":", 1)[0].strip("[]") in ("127.0.0.1", "localhost", "::1")

    def _live_state(self, token, session, previous_speech, seen=None):
        state = session.snapshot()
        state["audio"] = (f"/api/live/audio/{token}/{state['speech_id']}" if live_guide.voice_available() else None)
        state["play_audio"] = state["audio"] is not None and previous_speech != state["speech_id"] and not session.quiet
        return self._json(200, {"session": token, "seen": seen, **state})

    def do_GET(self):
        if not self._allowed():
            return self._json(403, {"error": "local only"})
        path, _, query = self.path.partition("?")
        pages = {
            "/": ("live.html", "text/html; charset=utf-8"),
            "/photo": ("index.html", "text/html; charset=utf-8"),
            "/live.js": ("live.js", "text/javascript; charset=utf-8"),
        }
        if path in pages:
            name, content_type = pages[path]
            return self._send(200, (HERE / "web" / name).read_bytes(), content_type)
        if path == "/visit":
            return self._send(200, (HERE / "web" / "visit.html").read_bytes(), "text/html; charset=utf-8")
        assets = {"/visit.js": ("web/visit.js", "text/javascript"), "/orange-guide.js": ("integration/orange-guide.js", "text/javascript"),
                  "/orange-guide.css": ("integration/orange-guide.css", "text/css")}
        if path in assets:
            name, content_type = assets[path]
            return self._send(200, (HERE / name).read_bytes(), content_type + "; charset=utf-8")
        if path == "/api/ask/audio":
            if live_guide.voice_available():
                try:
                    return self._send(200, live_guide.synthesize("وين بدك تروح؟"), "audio/wav")
                except Exception:
                    pass
            return self._json(503, {"error": "Piper audio unavailable"})
        if path.startswith("/api/live/audio/"):
            parts = path.split("/")
            if len(parts) == 6 and (session := active_session(parts[4])):
                with session.lock:
                    if parts[5] != str(session.speech_id):
                        return self._json(404, {"error": "audio changed"})
                    text = session.text
                try:
                    if live_guide.voice_available():
                        return self._send(200, live_guide.synthesize(text), "audio/wav")
                except Exception:
                    return self._json(503, {"error": "Piper audio unavailable"})
                return self._json(503, {"error": "Piper audio unavailable"})
        if path == "/accuracy":
            page = HERE / "web" / "accuracy.html"   # phone page for measuring the recognizer yourself
            if page.is_file():
                return self._send(200, page.read_bytes(), "text/html; charset=utf-8")
        if path.startswith("/photo-place/") and path.endswith(".jpg"):
            place = path[len("/photo-place/"):-len(".jpg")]
            if place in photo_places():
                return self._send(200, (PHOTOS / f"{place}.jpg").read_bytes(), "image/jpeg", "public, max-age=3600")
        if path == "/api/status":
            return self._json(200, status_payload("en" if "lang=en" in query else "ar"))
        if path == "/favicon.ico":
            return self._send(204, b"", "image/x-icon")
        if path == "/api/places":
            lang = "en" if "lang=en" in query else "ar"
            return self._json(200, places_payload(lang))
        if path.startswith("/thumb/"):
            parts = path.split("/")
            if len(parts) == 4 and parts[2] in guide.PLACES and parts[3].endswith(".jpg") and "/" not in parts[3] and ".." not in parts[3]:
                f = REFS / parts[2] / parts[3]
                if f.is_file():
                    return self._send(200, f.read_bytes(), "image/jpeg", "public, max-age=86400")
        self._json(404, {"error": "not found"})

    def do_POST(self):
        if not self._allowed():
            return self._json(403, {"error": "local only"})
        path = self.path.split("?")[0]
        try:
            length = int(self.headers.get("Content-Length") or 0)
        except ValueError:
            return self._json(400, {"error": "invalid content length"})
        limit = MAX_LIVE_FRAME if path.startswith("/api/live/") else MAX_BODY
        if length <= 0 or length > limit:
            return self._json(413, {"error": "bad size"})
        body = self.rfile.read(length)
        if path == "/api/live/start":
            try:
                config = json.loads(body)
                destination, mode = config["destination"], config["mode"]
                landmark_only = config.get("landmark_only", False)
                language = "en" if config.get("language") == "en" else "ar"
                if destination not in guide.DESTINATIONS or mode not in ("walking", "wheelchair") or type(landmark_only) is not bool:
                    raise ValueError("invalid destination or mode")
            except (ValueError, KeyError, TypeError):
                return self._json(400, {"error": "invalid destination or mode"})
            token = secrets.token_urlsafe(24)
            session = active_session(token, live_guide.Guidance(destination, mode, landmark_only=landmark_only, language=language))
            return self._live_state(token, session, None)
        if path in ("/api/live/frame", "/api/live/next", "/api/live/here"):
            token = self.headers.get("X-Guide-Session", "")
            session = active_session(token)
            if session is None:
                return self._json(404, {"error": "session expired"})
            with session.lock:
                previous_speech = session.speech_id
                if path == "/api/live/frame":
                    if self.headers.get_content_type() != "image/jpeg" or not body.startswith(b"\xff\xd8\xff"):
                        return self._json(400, {"error": "JPEG required"})
                    digest = hashlib.sha256(body).hexdigest()
                    seen = None
                    if digest != session.previous_digest:
                        started = monotonic()
                        img = decode_image(body)
                        if img is None or max(img.shape[:2]) > 1920:
                            return self._json(400, {"error": "invalid camera frame"})
                        with LOCK:
                            marker = None if session.landmark_only else marker_in(img)
                            scores = {} if marker else scores_for(body, img)
                        answer = decide(scores)
                        needs_second_opinion = not marker and not answer["confident"]
                        vision = vision_of(body) if needs_second_opinion else None
                        session.observe(digest, scores, marker, monotonic(), THUMBS, vision)
                        seen = f"{analysis(marker, scores)}{second_opinion(vision)} · {monotonic() - started:.1f} ثانية"
                        print(f"frame {img.shape[1]}x{img.shape[0]} brightness={img.mean():.0f} qr={marker} "
                              f"best={answer['best']} score={answer['score']:.0f}/{answer['second']:.0f} "
                              f"dino={vision} -> {session.status} "
                              f"({monotonic() - started:.1f}s)", flush=True)
                elif path == "/api/live/here":
                    try:
                        place = json.loads(body)["place"]
                        if place not in guide.PLACES:
                            raise ValueError("unknown place")
                    except (ValueError, KeyError, TypeError):
                        return self._json(400, {"error": "invalid place"})
                    session.here(place, monotonic())
                else:
                    try:
                        revision = json.loads(body)["revision"]
                        if type(revision) is not int:
                            raise ValueError("revision must be an integer")
                    except (ValueError, KeyError, TypeError):
                        return self._json(400, {"error": "invalid revision"})
                    session.advance(revision, monotonic())
                return self._live_state(token, session, previous_speech, seen if path == "/api/live/frame" else None)
        if path == "/api/locate":
            img = decode_image(body)
            if img is None:
                return self._json(400, {"error": "not an image"})
            with LOCK:
                res = RECOGNIZER.predict(img)
            lang = "en" if "lang=en" in self.path else "ar"
            return self._json(200, {"auto": res["place"], "confident": res["confident"],
                                    "candidates": [{"id": p, "name": guide.PLACES[p][lang], "thumb": f"/thumb/{p}/{THUMBS[p]}"}
                                                   for p in res["ranked"] if p in THUMBS]})
        if path == "/api/locate-many":
            try:
                photos = json.loads(body).get("photos")
                if not isinstance(photos, list) or not 1 <= len(photos) <= 3:
                    raise ValueError("1 to 3 photos")
                raws = [base64.b64decode(p, validate=True) for p in photos]
                imgs = [decode_image(r) for r in raws]
                if any(i is None for i in imgs):
                    raise ValueError("not an image")
            except (ValueError, TypeError, AttributeError, binascii.Error):
                return self._json(400, {"error": "bad photos"})
            with LOCK:
                totals: dict = {}
                for raw, img in zip(raws, imgs):
                    for place, value in scores_for(raw, img).items():
                        totals[place] = totals.get(place, 0.0) + value
                res = decide(totals, len(imgs))
            return self._json(200, {"auto": res["place"], "confident": res["confident"], "photos": res["photos"],
                                    "candidates": [{"id": p} for p in res["ranked"] if p in THUMBS]})
        if path in ("/api/route", "/api/photo/audio"):
            try:
                req = json.loads(body)
                if not isinstance(req, dict):
                    raise ValueError("expected an object")
                lang = "en" if req.get("lang") == "en" else "ar"
                out = guide.route(str(req.get("from")), str(req.get("to")), lang, req.get("mode", "walking"))
            except (ValueError, TypeError):
                return self._json(400, {"error": "bad request"})
            if path == "/api/photo/audio":
                if lang != "ar" or not live_guide.voice_available():
                    return self._json(503, {"error": "Arabic Piper audio unavailable"})
                if not out["ok"]:
                    return self._json(400, out)
                try:
                    return self._send(200, live_guide.synthesize(" ".join(out["steps"])), "audio/wav")
                except Exception:
                    return self._json(503, {"error": "Piper audio unavailable"})
            return self._json(200, out)
        self._json(404, {"error": "not found"})


def main():
    # Some lines printed here are Arabic; a redirected Windows console is cp1252 and would stop the service.
    for stream in (sys.stdout, sys.stderr):
        if stream and hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8", errors="replace")
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=8780)
    ap.add_argument("--certificate", type=Path, help="PEM TLS certificate for access from a phone")
    ap.add_argument("--private-key", type=Path, help="PEM key for the TLS certificate")
    ap.add_argument("--open", action="store_true", help="open the visitor screen in the browser")
    a = ap.parse_args()
    start_vision()
    if bool(a.certificate) != bool(a.private_key):
        ap.error("Provide both the TLS certificate and its private key.")
    scheme = "http"
    with ThreadingHTTPServer((a.host, a.port), Handler) as server:
        if a.certificate:
            context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
            context.load_cert_chain(a.certificate, a.private_key)
            server.socket = context.wrap_socket(server.socket, server_side=True)
            scheme = "https"
        print(f"Orange Irbid guide: {len(RECOGNIZER.refs)} reference frames, {len(THUMBS)} places -> {scheme}://{a.host}:{a.port}", flush=True)
        if a.open:
            webbrowser.open(f"{scheme}://localhost:{a.port}/visit")
        server.serve_forever()


if __name__ == "__main__":
    main()
