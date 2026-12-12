"""Score a detector against frozen, uniformly sampled, manually labeled video frames."""

import argparse
import hashlib
import io
import json
import math
from pathlib import Path

from detector import CLASSES, detect, load_model

LABELS = CLASSES[1:4]


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def load_video(manifest, development_buildings):
    raw = manifest.read_bytes()
    data = json.loads(raw)
    building = data["building"].strip().casefold()
    if not building or building in development_buildings:
        raise ValueError("Use a building held out from training and model selection.")
    period = float(data["sample_period_seconds"])
    if not math.isfinite(period) or period <= 0:
        raise ValueError("Sampling period must be positive and finite.")
    rows = data["frames"]
    if not rows:
        raise ValueError("Label at least one frame.")
    source = (manifest.parent / data["video"]).resolve()
    frame_hashes = []
    start = float(rows[0]["time_seconds"])
    if not math.isfinite(start) or start < 0:
        raise ValueError("The first timestamp must be finite and nonnegative.")
    for index, row in enumerate(rows):
        if not math.isclose(row["time_seconds"], start + index * period, rel_tol=0, abs_tol=0.001):
            raise ValueError("All frames must follow the same sampling interval.")
        flat = row.get("flat_floor", row.get("flat_corridor"))
        excluded = row.get("excluded_reason")
        if "excluded_reason" in row and (not isinstance(excluded, str) or not excluded.strip() or row["objects"] or flat is not False):
            raise ValueError("Excluded samples need a reason, no boxes and flat_floor=false.")
        if type(flat) is not bool:
            raise ValueError("Label each frame's flat_floor flag.")
        row["flat_corridor"] = flat
        if flat and any(obj["label"] == "ramp" for obj in row["objects"]):
            raise ValueError("A flat-corridor evaluation frame cannot contain a labeled ramp.")
        image = (manifest.parent / row["image"]).resolve()
        frame_hashes.append(sha256(image))
    if len({row["image"] for row in rows}) != len(rows):
        raise ValueError("Each sampled timestamp needs its own frame file.")
    identity = {
        "building": building,
        "video_sha256": sha256(source),
        "manifest_sha256": hashlib.sha256(raw).hexdigest(),
        "frames_sha256": hashlib.sha256("".join(frame_hashes).encode()).hexdigest(),
        "sample_period_seconds": period,
        "frame_count": len(rows),
        "analyzed_frame_count": sum("excluded_reason" not in row for row in rows),
    }
    return rows, identity


def ratio(numerator, denominator):
    return numerator / denominator if denominator else None


def match_targets(prediction, target, label, threshold):
    import torch
    from torchvision.ops import box_iou

    pred_idx = torch.where((prediction["labels"] == label) & (prediction["scores"] >= threshold))[0]
    pred_idx = pred_idx[prediction["scores"][pred_idx].argsort(descending=True)]
    truth = target["boxes"][target["labels"] == label]
    overlap = box_iou(prediction["boxes"][pred_idx], truth)
    used = torch.zeros(len(truth), dtype=torch.bool)
    for row in overlap:
        if len(truth):
            value, match = row.masked_fill(used, -1).max(dim=0)
            if value >= 0.5:
                used[match] = True
    return torch.where(used)[0].tolist(), len(pred_idx), len(truth)


def match_counts(prediction, target, label, threshold):
    matched, predictions, truth = match_targets(prediction, target, label, threshold)
    tp = len(matched)
    return tp, predictions - tp, truth - tp


def score(predictions, targets, rows, period, thresholds):
    from torchmetrics.detection import MeanAveragePrecision

    classes = {}
    for label, name in enumerate(LABELS, 1):
        totals = [0, 0, 0]
        for pred, target in zip(predictions, targets):
            totals = [a + b for a, b in zip(totals, match_counts(pred, target, label, thresholds[name]))]
        tp, fp, fn = totals
        ap50 = ap = None
        if tp + fn:
            metric = MeanAveragePrecision()
            def only(record):
                keep = record["labels"] == label
                return {key: value[keep] for key, value in record.items()}
            metric.update([only(p) for p in predictions], [only(t) for t in targets])
            values = metric.compute()
            ap50, ap = values["map_50"].item(), values["map"].item()
        classes[name] = {
            "AP@0.5": ap50, "AP@0.5:0.95": ap,
            "precision": ratio(tp, tp + fp), "recall": ratio(tp, tp + fn),
            "TP": tp, "FP": fp, "FN": fn, "support": tp + fn,
        }

    return {"classes": classes, "flat_corridors": flat_corridor_metrics(predictions, rows, period, thresholds["ramp"])}


def flat_corridor_metrics(predictions, rows, period, threshold):
    flat_count = alarm_frames = episodes = 0
    previous_alarm = False
    previous_segment = None
    previous_time = None
    for row, pred in zip(rows, predictions):
        segment = row.get("segment_id")
        timestamp = row.get("time_seconds")
        if segment != previous_segment or (period is not None and timestamp is not None and previous_time is not None
                                           and not math.isclose(timestamp - previous_time, period, abs_tol=0.001)):
            previous_alarm = False
        flat = row["flat_corridor"]
        flat_count += flat
        alarm = flat and bool(((pred["labels"] == CLASSES.index("ramp")) &
                               (pred["scores"] >= threshold)).any())
        alarm_frames += alarm
        episodes += alarm and not previous_alarm
        previous_alarm = alarm
        previous_segment = segment
        previous_time = timestamp
    minutes = flat_count * period / 60 if period is not None else None
    return {
        "frames": flat_count, "sampled_minutes": minutes, "frames_with_false_ramp": alarm_frames,
        "false_ramp_frame_fraction": ratio(alarm_frames, flat_count),
        "false_ramp_frame_alarms_per_minute": ratio(alarm_frames, minutes),
        "false_ramp_episodes": episodes,
        "false_ramp_episodes_per_minute": ratio(episodes, minutes),
    }


def unique_ramps(predictions, targets, rows, threshold):
    seen = set()
    detected = set()
    for pred, target, row in zip(predictions, targets, rows):
        ids = [obj["ramp_id"] for obj in row["objects"] if obj["label"] == "ramp"]
        seen.update(ids)
        matched, _, _ = match_targets(pred, target, CLASSES.index("ramp"), threshold)
        detected.update(ids[i] for i in matched)
    return {"labeled": len(seen), "detected": len(detected), "missed": len(seen - detected),
            "detected_ids": sorted(detected)}


def ramp_frame_recall(predictions, targets, threshold):
    label = CLASSES.index("ramp")
    positive = matched_frames = 0
    for prediction, target in zip(predictions, targets):
        matched, _, count = match_targets(prediction, target, label, threshold)
        positive += count > 0
        matched_frames += bool(matched)
    return {"labeled_positive_frames": positive, "matched_frames": matched_frames,
            "recall": ratio(matched_frames, positive)}


def run(args):
    import torch
    from PIL import Image, ImageOps
    from torchvision.transforms.functional import to_tensor

    buildings = {value.strip().casefold() for value in json.loads(args.development_buildings.read_text(encoding="utf-8-sig"))}
    rows, identity = load_video(args.manifest, buildings)
    expected = getattr(args, "expected_identity", None)
    if expected is not None and identity != expected:
        raise ValueError("Video, frame or annotation hashes do not match the approved input lock.")
    excluded = [{"time_seconds": row["time_seconds"], "image": row["image"], "reason": row["excluded_reason"]}
                for row in rows if "excluded_reason" in row]
    rows = [row for row in rows if "excluded_reason" not in row]
    thresholds = (json.loads(args.thresholds.read_text(encoding="utf-8-sig")) if args.thresholds
                  else {label: 0.5 for label in LABELS})
    if set(thresholds) != set(LABELS) or any(not 0 <= value <= 1 for value in thresholds.values()):
        raise ValueError("Supply a confidence threshold between 0 and 1 for each of the three classes.")
    if rows:
        model, device = load_model(args.weights, args.device)
    predictions, targets = [], []
    with torch.inference_mode():
        for row in rows:
            with Image.open(io.BytesIO((args.manifest.parent / row["image"]).read_bytes())) as encoded:
                image = ImageOps.exif_transpose(encoded).convert("RGB")
            boxes, labels = [], []
            for item in row["objects"]:
                x1, y1, x2, y2 = item["box"]
                if item["label"] not in LABELS or not (0 <= x1 < x2 <= image.width and 0 <= y1 < y2 <= image.height):
                    raise ValueError(f"Invalid annotation for {row['image']}.")
                boxes.append([x1, y1, x2, y2])
                labels.append(CLASSES.index(item["label"]))
            targets.append({"boxes": torch.tensor(boxes, dtype=torch.float32).reshape(-1, 4),
                            "labels": torch.tensor(labels, dtype=torch.long)})
            output = detect(model, [to_tensor(image).to(device)], args.flip_test)[0]
            predictions.append({key: value.cpu() for key, value in output.items()})
    result = score(predictions, targets, rows, identity["sample_period_seconds"], thresholds)
    report = {**identity, "weights_sha256": sha256(args.weights), "thresholds": thresholds,
              "flip_test": args.flip_test, "matching_iou": 0.5, "excluded_samples": excluded, **result}
    secondary = getattr(args, "secondary_thresholds", None)
    if secondary is not None:
        report["unique_ramps"] = unique_ramps(predictions, targets, rows, thresholds["ramp"])
        report["ramp_frame_recall"] = ramp_frame_recall(predictions, targets, thresholds["ramp"])
        report["fixed_operating_point"] = {
            "thresholds": secondary,
            **score(predictions, targets, rows, identity["sample_period_seconds"], secondary),
            "unique_ramps": unique_ramps(predictions, targets, rows, secondary["ramp"]),
            "ramp_frame_recall": ramp_frame_recall(predictions, targets, secondary["ramp"]),
        }
    args.output.write_text(json.dumps(report, indent=2, allow_nan=False), encoding="utf-8")


def compare(before, after):
    fields = ("building", "video_sha256", "manifest_sha256", "frames_sha256", "sample_period_seconds",
              "frame_count", "flip_test", "matching_iou")
    if any(before[field] != after[field] for field in fields):
        raise ValueError("The two runs must use the same frozen video, annotations, frames and inference settings.")
    return {key: {"before": before[key], "after": after[key]} for key in ("classes", "flat_corridors", "thresholds")}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    subcommands = parser.add_subparsers(dest="command", required=True)
    evaluate = subcommands.add_parser("evaluate")
    evaluate.add_argument("weights", type=Path)
    evaluate.add_argument("manifest", type=Path)
    evaluate.add_argument("--development-buildings", type=Path, required=True)
    evaluate.add_argument("--thresholds", type=Path)
    evaluate.add_argument("--device")
    evaluate.add_argument("--flip-test", action="store_true")
    evaluate.add_argument("--output", type=Path, required=True)
    comparison = subcommands.add_parser("compare")
    comparison.add_argument("before", type=Path)
    comparison.add_argument("after", type=Path)
    args = parser.parse_args()
    if args.command == "evaluate":
        run(args)
    else:
        print(json.dumps(compare(json.loads(args.before.read_bytes()), json.loads(args.after.read_bytes())), indent=2))
