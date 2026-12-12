"""Print Arabic observations from a photo using the frozen r2 detector locally."""

import argparse
import json
from pathlib import Path
import sys

import torch
from torchvision.transforms.functional import to_tensor

from detector import CLASSES, detect, load_model, read_image
from video_eval import sha256


FROZEN = Path(__file__).resolve().parent / "data/runs/orange-ramp-r2/frozen-holdout-candidates"
ARABIC = {"door": "باب", "stairs": "درج", "ramp": "منحدر محتمل · يحتاج تحقق"}


def frozen_detector():
    recorded = json.loads((FROZEN / "freeze.json").read_text(encoding="utf-8"))["files"]
    weights = FROZEN / "new.pt"
    threshold_file = FROZEN / "new-thresholds.json"
    for path in (weights, threshold_file):
        if sha256(path) != recorded[path.name]:
            raise ValueError(f"تغيّرت بصمة الملف المثبّت: {path.name}")
    thresholds = json.loads(threshold_file.read_text(encoding="utf-8"))
    model, device = load_model(weights, None)
    return model, device, thresholds


@torch.inference_mode()
def analyze_image(path, model, device, thresholds):
    image = to_tensor(read_image(path)).to(device)
    output = detect(model, [image], flip_test=True)[0]
    observations = []
    for label, score in zip(output["labels"].tolist(), output["scores"].tolist()):
        name = CLASSES[label]
        if name in ARABIC and score >= thresholds[name]:
            observations.append((name, score))
    return observations


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description="حلّل صورة محلياً واعرض النتيجة كنص عربي.")
    parser.add_argument("image", type=Path, help="مسار الصورة التي تريد تحليلها")
    args = parser.parse_args()
    if not args.image.is_file():
        parser.error(f"ملف الصورة غير موجود: {args.image}")

    try:
        model, device, thresholds = frozen_detector()
        observations = analyze_image(args.image, model, device, thresholds)
    except (OSError, ValueError, RuntimeError) as error:
        parser.exit(1, f"تعذّر تحليل الصورة: {error}\n")
    if not observations:
        print("ما ظهر كشف للباب أو الدرج أو المنحدر فوق العتبات المثبّتة.")
        return
    for name, score in observations:
        print(f"- {ARABIC[name]} ({score:.1%})")


if __name__ == "__main__":
    main()
