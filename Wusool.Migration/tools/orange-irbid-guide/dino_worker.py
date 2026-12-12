"""DINOv2 helper process. Runs with the Python that has Wusool's DINOv2 packages; the guide talks to it over pipes.

Protocol: prints one JSON line when ready, then answers each base64 JPEG line with {"place": ..., "lead": ...}.
Read-only: local model files only, no network, nothing is stored.
"""
import os
os.environ.update(HF_HUB_OFFLINE="1", TRANSFORMERS_OFFLINE="1", HF_HUB_DISABLE_TELEMETRY="1")
import argparse
import base64
import io
import json
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent


def best_place(vector, vectors, places):
    """Same scoring as dino_eval.py: a place is the mean of its three most similar reference frames."""
    similarity = vectors @ vector
    scores = []
    for place in sorted(set(places)):
        top = np.sort(similarity[places == place])[-3:]
        scores.append((float(top.mean()), place))
    scores.sort(reverse=True)
    return {"place": str(scores[0][1]), "lead": scores[0][0] - scores[1][0]}


def say(value):
    sys.stdout.write(json.dumps(value) + "\n")
    sys.stdout.flush()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", default="C:/WusoolAI/models/dinov2-large")
    args = parser.parse_args()
    saved = np.load(HERE / "data" / "dino-refs.npz")
    vectors = saved["vectors"]
    places = np.array([str(name).split("/")[0] for name in saved["names"]])

    import torch
    from PIL import Image, ImageOps
    from transformers import AutoImageProcessor, Dinov2Model

    device = "cuda" if torch.cuda.is_available() else "cpu"
    processor = AutoImageProcessor.from_pretrained(args.model, local_files_only=True, use_fast=False)
    model = Dinov2Model.from_pretrained(args.model, local_files_only=True, use_safetensors=True).eval().to(device)
    with torch.inference_mode():  # the first run is slow on a GPU: do it before saying ready
        model(pixel_values=processor(images=[Image.new("RGB", (640, 480))], return_tensors="pt")["pixel_values"].to(device))
    say({"ready": device})
    for line in sys.stdin:
        try:
            image = ImageOps.exif_transpose(Image.open(io.BytesIO(base64.b64decode(line)))).convert("RGB")
            with torch.inference_mode():
                pixels = processor(images=[image], return_tensors="pt")["pixel_values"].to(device)
                cls = model(pixel_values=pixels).last_hidden_state[:, 0, :]
                vector = torch.nn.functional.normalize(cls, dim=1).cpu().numpy()[0]
            say(best_place(vector, vectors, places))
        except Exception as error:
            say({"error": str(error)[:200]})


if __name__ == "__main__":
    main()
