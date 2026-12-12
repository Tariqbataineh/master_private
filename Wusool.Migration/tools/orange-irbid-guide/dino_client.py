"""Starts dino_worker.py once and asks it about frames. If it is missing or fails, the guide works without it."""
import base64
import json
import os
import queue
import subprocess
import sys
import threading
from pathlib import Path

HERE = Path(__file__).resolve().parent
PINS = HERE.parents[1] / "compatibility" / "dinov2" / "development-pins.json"
CONFIG = HERE / "config.json"  # optional: {"dino_python": "...", "dino_model": "..."}


def settings():
    try:
        return json.loads(CONFIG.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return {}


def python_with_dino():
    configured = os.environ.get("OIG_DINO_PYTHON") or settings().get("dino_python")
    if not configured and PINS.is_file():
        configured = json.loads(PINS.read_text(encoding="utf-8-sig")).get("PythonExecutable")
    return configured if configured and Path(configured).is_file() else None


class Vision:
    def __init__(self, command=None):
        self.process, self.ready, self.status = None, False, "DINOv2: غير مشغّل"
        self.lock = threading.Lock()
        self.answers = queue.Queue()
        if command is None:
            python = python_with_dino()
            if not python or not (HERE / "data" / "dino-refs.npz").is_file():
                self.status = "DINOv2: غير متاح (شغّل dino_eval.py، وتأكد من بيئة DINOv2)"
                return
            command = [python, "-u", str(HERE / "dino_worker.py")]
            if settings().get("dino_model"):
                command += ["--model", settings()["dino_model"]]
        try:
            self.process = subprocess.Popen(command, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                            text=True, encoding="utf-8", cwd=str(HERE))
        except OSError as error:
            self.status = f"DINOv2: ما اشتغل ({error})"
            return
        self.status = "DINOv2: عم يحمّل النموذج…"
        threading.Thread(target=self._read, daemon=True).start()

    def _read(self):
        for line in self.process.stdout:
            try:
                value = json.loads(line)
            except ValueError:
                continue
            if "ready" in value:
                self.ready, self.status = True, f"DINOv2: جاهز ({value['ready']})"
                print(self.status, file=sys.stderr, flush=True)
            else:
                self.answers.put(value)
        self.ready, self.status = False, "DINOv2: توقّف"

    def ask(self, jpeg, timeout=5):
        """(place, lead) for one frame, or None while loading or after any failure."""
        if not self.ready:
            return None
        with self.lock:
            try:
                self.process.stdin.write(base64.b64encode(jpeg).decode() + "\n")
                self.process.stdin.flush()
                value = self.answers.get(timeout=timeout)
                return (value["place"], value["lead"]) if "place" in value else None
            except (OSError, ValueError, queue.Empty):
                self.close()  # a late answer could belong to an older frame: stop using the helper
                self.status = "DINOv2: توقّف"
                return None

    def close(self):
        self.ready = False
        if self.process and self.process.poll() is None:
            self.process.kill()
