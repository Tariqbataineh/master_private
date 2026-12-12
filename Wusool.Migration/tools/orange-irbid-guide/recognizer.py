"""Where am I?  Match a visitor's photo against the labelled reference frames.

Method: RootSIFT features, ratio test, RANSAC geometric check.  A place scores by the strongest geometrically
consistent matches among its reference frames.  If the best place is not clearly ahead, the answer is "unsure" and the
caller asks the visitor to confirm from thumbnails; the recognizer never has to guess.
"""
from __future__ import annotations

import os
import pickle
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from pathlib import Path

import cv2
import numpy as np

HERE = Path(__file__).parent
REFS = HERE / "data" / os.environ.get("OIG_REFS", "refs")
CACHE = HERE / "data" / ("features.pkl" if REFS.name == "refs" else f"features-{REFS.name}.pkl")
MAX_SIDE = 480
RATIO = 0.78
MIN_MATCHES = 8
CAP = 100
GEOMETRY_WORKERS = ThreadPoolExecutor(max_workers=4, thread_name_prefix="landmark-geometry")


def _prepare(img: np.ndarray) -> np.ndarray:
    h, w = img.shape[:2]
    s = MAX_SIDE / max(h, w)
    if s < 1:
        img = cv2.resize(img, (int(w * s), int(h * s)), interpolation=cv2.INTER_AREA)
    gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY) if img.ndim == 3 else img
    return cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8)).apply(gray)


def features(img: np.ndarray):
    sift = cv2.SIFT_create(nfeatures=700, contrastThreshold=0.02)
    kp, desc = sift.detectAndCompute(_prepare(img), None)
    if desc is None or len(kp) == 0:
        return np.zeros((0, 2), np.float32), np.zeros((0, 128), np.float32)
    desc = desc / (desc.sum(axis=1, keepdims=True) + 1e-7)  # RootSIFT
    desc = np.sqrt(desc).astype(np.float32)
    return np.array([k.pt for k in kp], np.float32), desc


@dataclass
class Ref:
    place: str
    clip: str
    name: str
    pts: np.ndarray
    desc: np.ndarray


def load_refs() -> list[Ref]:
    cached = {}
    if CACHE.exists():
        cached = pickle.loads(CACHE.read_bytes())
    refs, dirty = [], False
    for folder in sorted(p for p in REFS.iterdir() if p.is_dir()):
        for f in sorted(folder.glob("*.jpg")):
            key = f"{folder.name}/{f.name}:{f.stat().st_size}"
            if key not in cached:
                pts, desc = features(cv2.imread(str(f)))
                cached[key] = (pts, desc)
                dirty = True
            pts, desc = cached[key]
            refs.append(Ref(folder.name, f.name.split("_")[0], f.name, pts, desc))
    if dirty:
        CACHE.write_bytes(pickle.dumps(cached))
    return refs


class Recognizer:
    def __init__(self, refs: list[Ref] | None = None, exclude_clips: tuple[str, ...] = ()):
        refs = refs if refs is not None else load_refs()
        self.refs = [r for r in refs if r.clip not in exclude_clips and len(r.desc) >= MIN_MATCHES]
        self.matcher = cv2.BFMatcher(cv2.NORM_L2)

    def _good_matches(self, qdesc, ref: Ref):
        pairs = self.matcher.knnMatch(qdesc, ref.desc, k=2)
        return [m for m, n in pairs if m.distance < RATIO * n.distance]

    def _inliers(self, qpts, ref: Ref, good) -> int:
        if len(good) < MIN_MATCHES:
            return 0
        a = qpts[[m.queryIdx for m in good]]
        b = ref.pts[[m.trainIdx for m in good]]
        matrix, mask = cv2.findFundamentalMat(a, b, cv2.FM_RANSAC, 3.0, 0.999, 3000)
        return int(np.count_nonzero(mask)) if matrix is not None and mask is not None else 0

    def raw(self, img: np.ndarray) -> list[int]:
        """Geometrically consistent matches against every reference frame, in self.refs order."""
        qpts, qdesc = features(img)
        if len(qdesc) < MIN_MATCHES:
            return [0] * len(self.refs)
        cv2.setRNGSeed(12345)  # RANSAC is random: fix it so the same photo always gives the same answer
        return [self._inliers(qpts, ref, self._good_matches(qdesc, ref)) for ref in self.refs]

    def aggregate(self, raw: list[int]) -> dict[str, float]:
        """Place score = sum of the three best reference frames, each capped so a repetitive pattern cannot decide alone."""
        per_place: dict[str, list[int]] = {}
        for r, n in zip(self.refs, raw):
            per_place.setdefault(r.place, []).append(min(n, CAP))
        return {p: float(sum(sorted(v, reverse=True)[:3])) for p, v in per_place.items()}

    def scores(self, img: np.ndarray) -> dict[str, float]:
        qpts, qdesc = features(img)
        if len(qdesc) < MIN_MATCHES:
            return dict.fromkeys((ref.place for ref in self.refs), 0.0)

        candidates = {}
        for ref in self.refs:
            good = self._good_matches(qdesc, ref)
            candidates.setdefault(ref.place, []).append((min(len(good), CAP), ref, good))

        scores = GEOMETRY_WORKERS.map(lambda matches: self._place_score(qpts, matches), candidates.values())
        return dict(zip(candidates, scores))

    def _place_score(self, qpts, matches) -> float:
        cv2.setRNGSeed(12345)
        best = [0, 0, 0]
        for limit, ref, good in sorted(matches, key=lambda match: match[0], reverse=True):
            # Geometry can only remove matches. A reference below the third best cannot affect the score.
            if limit < MIN_MATCHES or limit <= best[-1]:
                break
            score = min(self._inliers(qpts, ref, good), CAP)
            if score > best[-1]:
                best[-1] = score
                best.sort(reverse=True)
        return float(sum(best))

    def predict(self, img: np.ndarray) -> dict:
        return self.predict_many([img])

    def predict_many(self, imgs: list) -> dict:
        """1-3 photos of the same spot (different angles): their place scores are added up, then the shared rule decides."""
        totals: dict[str, float] = {}
        for img in imgs[:3]:
            for place, value in self.scores(img).items():
                totals[place] = totals.get(place, 0.0) + value
        return decide(totals, len(imgs[:3]))


# Decision rule, chosen on videos the recognizer had never seen (evaluate.py --grid / --fusion).
# More photos of the same spot make a clear winner much more likely, so the required lead can be smaller.
AUTO_MIN_SCORE_PER_PHOTO = 30.0
AUTO_MIN_RATIO = {1: 3.0, 2: 2.0, 3: 2.0}


def decide(scores: dict[str, float], photos: int = 1) -> dict:
    photos = max(1, min(photos, 3))
    ranked = sorted(scores.items(), key=lambda kv: kv[1], reverse=True)
    if not ranked:
        return {"place": None, "best": None, "score": 0.0, "second": 0.0, "ranked": [], "confident": False, "photos": photos}
    best, best_s = ranked[0]
    second_s = ranked[1][1] if len(ranked) > 1 else 0.0
    confident = best_s >= AUTO_MIN_SCORE_PER_PHOTO * photos and best_s >= AUTO_MIN_RATIO[photos] * max(second_s, 1.0)
    return {"place": best if confident else None, "best": best, "score": best_s, "second": second_s,
            "ranked": [p for p, v in ranked if v > 0][:3], "confident": confident, "photos": photos}
