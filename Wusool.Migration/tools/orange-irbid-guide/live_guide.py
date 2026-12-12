"""Local step-by-step guidance, spoken with the Wusool voice (OmniVoice; Laith when it is off)."""
import asyncio
from dataclasses import dataclass, field
from functools import lru_cache
from importlib.util import find_spec
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
from threading import Lock
from time import monotonic
import urllib.request

import guide
from recognizer import decide


WAITING = "وقّف ووجّه الكاميرا على معلم"
CHECK_ARRIVAL = "وقّف ووجّه الكاميرا على معلم الوجهة لتأكيد الوصول."
THANKS = "استمتع بوقتك، نحن نعمل من أجلك."
NO_ROUTE = "ما عندي طريق موثّق لهذا المسار."
ENGLISH = {
    WAITING: "Stop and point the camera at a landmark",
    CHECK_ARRIVAL: "Stop and point the camera at your destination's landmark to confirm you have arrived.",
    THANKS: "Enjoy your time, we work for you.",
    NO_ROUTE: "I have no documented route for this trip.",
}
VOICE_NAME = os.environ.get("WUSOOL_VOICE", "ar-SY-LaithNeural")  # the one voice used by Wusool
VOICE_RATE = os.environ.get("WUSOOL_VOICE_RATE", "+0%")
WAV_RATE = 22050  # callers and tests expect a mono 22.05 kHz WAV
FRESH_FOR = 20
WINDOW = 10  # seconds of recent frames whose scores may be added together
QR_PREFIX = "wusool-orange:"
DINO_LEAD = 0.15  # how far DINOv2's first place must be ahead of its second
RECEPTION_DINO_LEAD = 0.05
RECEPTION_MIN_SCORE = 25.0
RECEPTION_SCORE_RATIO = 1.10
RECEPTION_CONFIRM_FRAMES = 3
REPEAT_QUIET = 30  # seconds before a sentence already said is spoken automatically again
_voice_lock = Lock()


def _has_edge_tts():
    try:
        return find_spec("edge_tts") is not None
    except (ImportError, ValueError):
        return False


_site_voice = (float("-inf"), False)  # (when asked, answer)


def _site_voice_ready():
    """Whether the Wusool voice service says it is ready. Remembered briefly: this is asked on every camera frame."""
    global _site_voice
    if monotonic() - _site_voice[0] > 10:
        try:
            with urllib.request.urlopen(OMNIVOICE_URL + "/health", timeout=0.3) as response:
                ready = json.loads(response.read()).get("ready") is True
        except (OSError, ValueError):
            ready = False
        _site_voice = (monotonic(), ready)
    return _site_voice[1]


def voice_available():
    """Speech needs ffmpeg, and either the Wusool voice service or Laith (the edge-tts package and internet access)."""
    return shutil.which("ffmpeg") is not None and (_site_voice_ready() or _has_edge_tts())


async def _laith_mp3(text):
    import edge_tts

    audio = bytearray()
    async for chunk in edge_tts.Communicate(text, VOICE_NAME, rate=VOICE_RATE).stream():
        if chunk["type"] == "audio":
            audio += chunk["data"]
    if not audio:
        raise RuntimeError("Laith voice returned no audio")
    return bytes(audio)


@lru_cache(maxsize=64)
def _synthesize(text):
    return _to_wav(asyncio.run(_laith_mp3(text)))


def _to_wav(source):
    with tempfile.TemporaryDirectory() as folder:
        target = Path(folder) / "speech.wav"  # a real file keeps the WAV header sizes correct
        subprocess.run(
            [shutil.which("ffmpeg"), "-nostdin", "-hide_banner", "-loglevel", "error", "-y",
             "-i", "pipe:0", "-ac", "1", "-ar", str(WAV_RATE), str(target)],
            input=source, capture_output=True, timeout=30, check=True,
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
        )
        return target.read_bytes()


# The Wusool voice (OmniVoice, the same one the assistant speaks with). Laith is only the fallback when it is off.
OMNIVOICE_URL = os.environ.get("WUSOOL_OMNIVOICE_URL", "http://127.0.0.1:18793")


@lru_cache(maxsize=64)
def _omnivoice(text):
    request = urllib.request.Request(OMNIVOICE_URL + "/speak", json.dumps({"text": text}).encode("utf-8"),
                                     {"Content-Type": "application/json"})
    with urllib.request.urlopen(request, timeout=20) as response:
        return _to_wav(response.read())


def synthesize(text):
    with _voice_lock:
        try:
            return _omnivoice(text)
        except (OSError, subprocess.SubprocessError):
            return _synthesize(text)  # not cached as the Wusool voice: it is used again as soon as it is back


# Landmarks that follow each other when walking away from the reception, per side of the building.
RIGHT_SIDE = ["reception", "training_hall", "coaches_room", "manager_office"]
LEFT_SIDE = ["reception", "left_corridor", "kitchen"]


def on_the_way(origin, destination):
    """Landmarks the camera may see while walking this trip. Seeing one must not replace the route."""
    if origin in RIGHT_SIDE and destination in RIGHT_SIDE:
        a, b = sorted((RIGHT_SIDE.index(origin), RIGHT_SIDE.index(destination)))
        return set(RIGHT_SIDE[a + 1:b]) | {"right_corridor"}
    if origin == "reception":
        if destination == "kitchen":
            return {"left_corridor"}
        if destination in ("bathroom", "interior_stairs", "table_room"):
            return {"left_corridor", "kitchen"}
        if destination in ("accessible_wc", "regular_wc"):
            return {"left_corridor", "kitchen", "bathroom"}
    if destination == "reception" and origin == "kitchen":
        return {"left_corridor"}
    return set()


def _from_reception(place):
    """The landmarks in walking order from the reception to this place, or None when the order is not known."""
    for line in (RIGHT_SIDE, LEFT_SIDE + ["bathroom"]):
        if place in line:
            return line[:line.index(place) + 1]
    if place in ("accessible_wc", "regular_wc"):
        return LEFT_SIDE + ["bathroom", place]
    if place in ("interior_stairs", "table_room"):
        return LEFT_SIDE + [place]
    return {"right_corridor": ["reception", "right_corridor"], "entrance": ["reception", "entrance"],
            "courtyard": ["reception", "entrance", "courtyard"]}.get(place)


def trail(origin, destination):
    """The landmarks of a trip, in order, so the visitor can be shown the next one."""
    if origin == destination:
        return [destination]
    a, b = _from_reception(origin), _from_reception(destination)
    if not a or not b:
        return [origin, destination]
    shared = 0
    while shared < min(len(a), len(b)) and a[shared] == b[shared]:
        shared += 1
    return a[shared:][::-1] + b[shared - 1:]


def written_route(origin, destination, mode, lang="ar"):
    """The written route as spoken stages, and which landmark moves the visitor to which stage.

    Sentences that no landmark can separate are said together. No sentence is added or reworded.
    """
    result = guide.route(origin, destination, lang=lang, mode=mode)
    if not result["ok"]:
        return [], [], {}
    steps, sources = result["steps"], result["sources"]
    if len(steps) < 2:
        return steps, sources, {}
    trip = on_the_way(origin, destination)
    if origin == "reception" and trip:
        if destination in ("accessible_wc", "regular_wc"):
            cuts, triggers = [1, 2], {"left_corridor": 1, "kitchen": 1, "bathroom": 2}
        else:
            cuts, triggers = [1], {place: 1 for place in trip}
    elif origin != "reception" and destination != "reception" and origin in guide.TO_RECEPTION and (origin, destination) not in guide.DIRECT:
        # The way back to the reception is one stage; seeing the reception or a landmark past it opens the rest.
        cuts, triggers = [len(guide.TO_RECEPTION[origin])], {}
    else:
        cuts, triggers = [], {}
    cuts = [c for c in cuts if c < len(steps)]
    bounds = list(zip([0] + cuts, cuts + [len(steps)]))
    return ([" ".join(steps[a:b]) for a, b in bounds], [sources[a] for a, _ in bounds],
            {place: stage for place, stage in triggers.items() if stage < len(bounds)})


@dataclass
class Guidance:
    destination: str
    mode: str
    landmark_only: bool = field(default=False, kw_only=True)
    language: str = field(default="ar", kw_only=True)
    lock: Lock = field(default_factory=Lock, repr=False)
    updated: float = field(default_factory=monotonic)
    last_frame_at: float = float("-inf")
    previous_match: str | None = None
    previous_digest: str | None = None
    origin: str | None = None
    travelled: bool = False
    manual: bool = False  # the visitor said where they are and the camera has not confirmed a place since
    clock: float = 0.0
    quiet: bool = False
    spoken: dict = field(default_factory=dict)
    triggers: dict = field(default_factory=dict)
    trail: list = field(default_factory=list)
    reached: int = 0  # how far along the trail the camera has confirmed
    window: list = field(default_factory=list)
    previous_fused: str | None = None
    previous_vision: str | None = None
    reception_streak: int = field(default=0, init=False)
    steps: list[str] = field(default_factory=list)
    sources: list[str] = field(default_factory=list)
    index: int = 0
    revision: int = 1
    speech_id: int = 1
    status: str = "uncertain"
    text: str = WAITING

    def __post_init__(self):
        self.text = self._say(WAITING)

    def _say(self, arabic):
        return ENGLISH[arabic] if self.language == "en" else arabic

    def present(self, status, text):
        if (status, text) != (self.status, self.text):
            self.revision += 1
            if text != self.text:
                self.speech_id += 1
                # Losing and regaining a landmark must not make the voice loop: say it again only after a while.
                self.quiet = self.clock - self.spoken.get(text, float("-inf")) < REPEAT_QUIET
                if not self.quiet:
                    self.spoken[text] = self.clock
        self.status, self.text = status, text

    def uncertain(self):
        self.previous_match = None
        if self.manual:
            return
        self.present("uncertain", self._say(WAITING))

    def _current_step(self):
        if self.index < len(self.steps):
            self.present("step", self.steps[self.index])
        else:
            self.present("verify_destination", self._say(CHECK_ARRIVAL))

    def here(self, place, now):
        """The visitor states where they are, for when the camera cannot tell."""
        self.clock = now
        self.spoken.clear()
        self.previous_match = None
        self.manual = True
        self.travelled = False
        self._set_origin(place)
        self.revision += 1

    def _set_origin(self, place):
        self.origin = place
        self.index = 0
        self.steps = []
        self.sources = []
        self.steps, self.sources, self.triggers = written_route(place, self.destination, self.mode, self.language)
        if place == self.destination:
            self.steps = guide.route(place, place, lang=self.language, mode=self.mode)["steps"]
        self.trail = trail(place, self.destination) if self.steps else []
        self.reached = 0
        self._show()

    def _show(self):
        if self.origin == self.destination:
            name = guide.PLACES[self.destination][self.language]
            reached = f"You have reached {name}." if self.language == "en" else f"وصلت إلى {name}."
            first = reached if self.travelled else self.steps[0]
            self.present("arrived", f"{first} {self._say(THANKS)}")
        elif not self.steps:
            self.present("no_route", self._say(NO_ROUTE))
        else:
            self._current_step()

    def expected(self):
        """Landmarks of the current trip, where several recent frames together may confirm a place.

        The reception is left out: adding frames made false reception answers more frequent in testing.
        """
        if not self.steps or self.origin is None:
            return set()
        return (on_the_way(self.origin, self.destination) | {self.destination}) - {"reception"}

    def observe(self, digest, scores, marker, now, known, vision=None):
        """One camera frame: scores of that frame, and the place named by a QR marker if one is visible."""
        if self.status == "arrived":
            return
        if digest == self.previous_digest:
            return
        if marker:
            self.previous_digest = digest
            self.window = []
            self.previous_fused = self.previous_vision = None
            self.previous_match = marker
            self.last_frame_at = self.clock = now
            self._confirm(marker)
            return
        self.window = [w for w in self.window if now - w[0] <= WINDOW][-2:] + [(now, scores)]
        totals = {}
        for _, frame_scores in self.window:
            for place, value in frame_scores.items():
                totals[place] = totals.get(place, 0.0) + value
        fused = decide(totals, len(self.window))["place"]
        answer = decide(scores)
        single = answer["place"]
        # Only when this frame alone is undecided and still ranks that place first, so older frames cannot outvote it.
        if (single is None and fused and fused == self.previous_fused and fused in self.expected()
                and answer["best"] == fused):
            self.previous_match = single = fused
        self.previous_fused = fused
        # A second opinion: DINOv2 clearly ahead AND the photo matcher ranks the same place first, twice in a row.
        # Only for the reception (where the journey starts) and the landmarks of the current trip.
        agreed = None
        if vision and vision[1] >= DINO_LEAD and answer["best"] == vision[0]:
            agreed = vision[0]
        if (single is None and agreed and agreed == self.previous_vision
                and agreed in self.expected() | {"reception"}):
            self.previous_match = single = agreed
        self.previous_vision = agreed
        if self.landmark_only and self.origin is None:
            # A strong frame keeps the regular two-frame path. Moderate evidence needs three fresh frames.
            if now - self.last_frame_at > WINDOW:
                self.reception_streak = 0
            reception_agreement = (vision and vision[0] == answer["best"] == "reception"
                                   and vision[1] >= RECEPTION_DINO_LEAD
                                   and answer["score"] >= RECEPTION_MIN_SCORE
                                   and answer["score"] >= RECEPTION_SCORE_RATIO * max(answer["second"], 1.0))
            self.reception_streak = self.reception_streak + 1 if reception_agreement else 0
            if single is None and self.reception_streak >= RECEPTION_CONFIRM_FRAMES:
                self.previous_match = single = "reception"
        self.frame(digest, single if single in known else None, now)

    def frame(self, digest, match, now):
        self.clock = now
        if self.status == "arrived":
            return
        if now - self.last_frame_at > FRESH_FOR:
            self.uncertain()
        if digest == self.previous_digest:
            return
        self.previous_digest = digest
        self.last_frame_at = now
        if match is None or match != self.previous_match:
            self.uncertain()
            self.previous_match = match
            return

        self._confirm(match)

    def _confirm(self, match):
        self.manual = False
        if self.steps and match in on_the_way(self.origin, self.destination):
            # Still on the trip: the origin of the written route does not change; the landmark may open the next stage.
            self.index = max(self.index, self.triggers.get(match, self.index))
            self._current_step()
        elif self._passed_reception(match):
            # Coming from elsewhere and now past the reception, on the destination's side.
            self.origin = "reception"
            self.travelled = True
            self.steps, self.sources, self.triggers = written_route("reception", self.destination, self.mode, self.language)
            self.trail, self.reached = trail("reception", self.destination), 0
            self.index = self.triggers.get(match, 0)
            self._current_step()
        elif self.origin != match:
            self.travelled = self.origin is not None
            self._set_origin(match)
        else:
            self._show()
        if match in self.trail:
            self.reached = max(self.reached, self.trail.index(match))

    def _passed_reception(self, match):
        if self.mode != "walking" or self.origin in (None, "reception", match) or match == self.destination:
            return False
        if match not in on_the_way("reception", self.destination):
            return False
        sides = (set(RIGHT_SIDE[1:]) | {"right_corridor"}, set(LEFT_SIDE[1:]) | {"bathroom"})
        # Only when the visitor started on another side: on the same side the walking direction is unknown.
        return not any(self.origin in side and match in side for side in sides)

    def advance(self, revision, now):
        self.clock = now
        if now - self.last_frame_at > FRESH_FOR:
            self.uncertain()
        if revision != self.revision or self.status != "step":
            return
        old_revision = self.revision
        self.index += 1
        self._current_step()
        # Repeated text still represents a new step and must consume the old revision.
        if self.revision == old_revision:
            self.revision += 1

    def snapshot(self):
        stepping = self.status == "step"
        return {
            "path": [{"id": p, "name": guide.PLACES[p][self.language]} for p in self.trail], "reached": self.reached,
            "revision": self.revision, "speech_id": self.speech_id, "status": self.status,
            "text": self.text, "can_next": stepping, "manual": self.manual, "last_step": self.steps[self.index] if self.status == "uncertain" and self.index < len(self.steps) else None,
            "place": guide.PLACES[self.origin][self.language] if self.origin and self.status != "uncertain" else None,
            "step": self.index + 1 if stepping else None,
            "total": len(self.steps) if stepping else None,
            "source": self.sources[self.index] if stepping else None,
        }
