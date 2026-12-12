"""Loopback HTTP API for the existing frozen Python photo detector."""
import argparse
import base64
import binascii
import io
import json
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from threading import Lock

import torch
from PIL import Image, ImageOps
from torchvision.transforms.functional import to_tensor

from detector import CLASSES, detect
from python_vision import frozen_detector


MAX_IMAGE = 8 * 1024 * 1024


class Handler(BaseHTTPRequestHandler):
    def send_json(self, status, payload):
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path == "/health":
            return self.send_json(200, {"ready": True, "model": "orange-ramp-r2"})
        return self.send_json(404, {"error": "not found"})

    def do_POST(self):
        # Only the web server calls this: refuse web pages (they send Origin) and foreign host names (DNS rebinding).
        host = (self.headers.get("Host") or "").rsplit(":", 1)[0].strip("[]")
        if host not in ("127.0.0.1", "localhost", "::1") or self.headers.get("Origin"):
            return self.send_json(403, {"error": "local only"})
        if self.path != "/api/vision":
            return self.send_json(404, {"error": "not found"})
        try:
            length = int(self.headers.get("Content-Length", "0"))
            if not 0 < length <= MAX_IMAGE * 8 + 1024:
                return self.send_json(413, {"error": "invalid size"})
            frames = json.loads(self.rfile.read(length))["frames"]
            if not isinstance(frames, list) or not 1 <= len(frames) <= 6:
                raise ValueError("one to six frames")
            images = [self.decode(frame) for frame in frames]
        except (KeyError, TypeError, ValueError, binascii.Error, OSError, Image.DecompressionBombError):
            return self.send_json(400, {"error": "invalid photo input"})

        if not self.server.model_lock.acquire(blocking=False):
            return self.send_json(429, {"error": "detector busy"})
        try:
            with torch.inference_mode():
                outputs = [detect(self.server.model, [to_tensor(image).to(self.server.device)], flip_test=True)[0]
                           for image in images]
            counts = {}
            for output in outputs:
                for label, score in zip(output["labels"].tolist(), output["scores"].tolist()):
                    name = CLASSES[label]
                    if name in self.server.thresholds and score >= self.server.thresholds[name]:
                        counts[name] = max(score, counts.get(name, 0.0))
            observations = [
                {"kind": name, "description": f"Possible {name} detected (confidence {score:.1%})."
                 + (" Needs verification." if name == "ramp" else "")}
                for name, score in counts.items()
            ]
            return self.send_json(200, {"observations": observations, "visibleText": "",
                                        "limitations": "Visual proposals for doors, stairs and ramps. Text, clearance and accessibility are not assessed."})
        except (RuntimeError, ValueError):
            return self.send_json(503, {"error": "detector unavailable"})
        finally:
            self.server.model_lock.release()

    @staticmethod
    def decode(frame):
        raw = base64.b64decode(frame, validate=True)
        if not raw or len(raw) > MAX_IMAGE:
            raise ValueError("invalid frame size")
        with Image.open(io.BytesIO(raw)) as image:
            if image.width * image.height > 20_000_000:
                raise ValueError("frame dimensions too large")
            return ImageOps.exif_transpose(image).convert("RGB")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--port", type=int, default=8781)
    args = cli.parse_args()
    model, device, thresholds = frozen_detector()
    with ThreadingHTTPServer(("127.0.0.1", args.port), Handler) as server:
        server.model, server.device, server.thresholds = model, device, thresholds
        server.model_lock = Lock()
        print(f"Python vision service on http://127.0.0.1:{args.port}", flush=True)
        server.serve_forever()


if __name__ == "__main__":
    main()
