import argparse
import json
import math
from pathlib import Path

CLASSES = ("background", "stairs", "ramp", "door", "handrail")


def load_manifest(path, pilot=False, site_trial=False, evaluation_only=False):
    rows = json.loads(path.read_text(encoding="utf-8-sig"))
    groups = {"train": [], "test": []}
    branches = {}
    images = set()
    for row in rows:
        split = row["split"]
        branch = row["branch"].strip().casefold()
        group = (branch, row["clip"].strip().casefold()) if site_trial else branch
        if split not in groups or not branch:
            raise ValueError("Each image needs a branch and a train or test split.")
        if site_trial and not group[1]:
            raise ValueError("Site trial entries need a source clip.")
        if branches.setdefault(group, split) != split:
            raise ValueError(f"{group} appears in both splits.")
        image = (path.parent / row["image"]).resolve()
        if image in images or not image.is_file():
            raise ValueError(f"Duplicate or missing image: {image}")
        images.add(image)
        width, height = read_image(image).size
        for annotation in row["objects"]:
            label = annotation["label"]
            x1, y1, x2, y2 = annotation["box"]
            if (label not in CLASSES[1:] or not all(map(math.isfinite, (x1, y1, x2, y2)))
                    or not (0 <= x1 < x2 <= width and 0 <= y1 < y2 <= height)):
                raise ValueError(f"Invalid annotation in {image}")
        groups[split].append((image, row["objects"]))
    if pilot:
        if not any(objects for _, objects in groups["train"]) or groups["test"]:
            raise ValueError("Pilot mode needs labeled training images and no test entries.")
        return groups
    if evaluation_only:
        if groups["train"] or not any(objects for _, objects in groups["test"]):
            raise ValueError("Evaluation needs labeled test images and no training entries.")
        return groups
    required = set(CLASSES[1:])
    if site_trial:
        required = {obj["label"] for _, objects in groups["test"] for obj in objects}
        if not required:
            raise ValueError("Site trial needs labeled test images.")
    for split, entries in groups.items():
        labels = {obj["label"] for _, objects in entries for obj in objects}
        missing = required - labels
        if missing:
            raise ValueError(f"{split} needs examples of: {', '.join(sorted(missing))}")
    return groups


def read_image(path):
    from PIL import Image, ImageOps

    with Image.open(path) as source:
        return ImageOps.exif_transpose(source).convert("RGB")


def example(path, annotations):
    import torch
    from torchvision.transforms.functional import to_tensor

    image = read_image(path)
    boxes = [obj["box"] for obj in annotations]
    return to_tensor(image), {
        "boxes": torch.tensor(boxes, dtype=torch.float32).reshape(-1, 4),
        "labels": torch.tensor([CLASSES.index(obj["label"]) for obj in annotations], dtype=torch.int64),
    }


def model_for(pretrained=False):
    from torchvision.models.detection import (
        FasterRCNN_MobileNet_V3_Large_320_FPN_Weights,
        fasterrcnn_mobilenet_v3_large_320_fpn,
    )

    model = fasterrcnn_mobilenet_v3_large_320_fpn(weights=None, weights_backbone=None, num_classes=len(CLASSES))
    if pretrained:
        weights = FasterRCNN_MobileNet_V3_Large_320_FPN_Weights.DEFAULT.get_state_dict(progress=True, check_hash=True)
        prefix = "roi_heads.box_predictor."
        compatible = {key: value for key, value in weights.items() if not key.startswith(prefix)}
        missing, unexpected = model.load_state_dict(compatible, strict=False)
        if unexpected or any(not key.startswith(prefix) and not key.endswith("num_batches_tracked") for key in missing):
            raise RuntimeError("Pretrained detector architecture differs from the training model.")
    return model


def collate(batch):
    return tuple(zip(*batch))


class PositiveBatchSampler:
    """Include at least one labeled object per batch and retain every empty image."""

    def __init__(self, entries, batch_size):
        self.batch_size = batch_size
        self.positive = [i for i, (_, objects) in enumerate(entries) if objects]
        self.count = len(entries)
        if len(self.positive) < len(self):
            raise ValueError("Need at least one positive image per batch.")

    def __len__(self):
        return (self.count + self.batch_size - 1) // self.batch_size

    def __iter__(self):
        import torch

        anchors = [self.positive[i] for i in torch.randperm(len(self.positive)).tolist()[:len(self)]]
        anchored = set(anchors)
        remainder = [i for i in torch.randperm(self.count).tolist() if i not in anchored]
        width = self.batch_size - 1
        for i, anchor in enumerate(anchors):
            yield [anchor] + remainder[i * width:(i + 1) * width]


class DetectionDataset:
    def __init__(self, entries, augment=False):
        self.entries = entries
        self.augment = augment

    def __len__(self):
        return len(self.entries)

    def __getitem__(self, index):
        image, target = example(*self.entries[index])
        if self.augment:
            import torch

            if torch.rand(()).item() < 0.5:
                image = image.flip(-1)
                boxes = target["boxes"]
                boxes[:, [0, 2]] = image.shape[-1] - boxes[:, [2, 0]]
        return image, target


def train(args):
    groups = load_manifest(args.manifest, pilot=args.pilot, site_trial=args.site_trial)
    import torch
    from torch.utils.data import ConcatDataset, DataLoader, Subset

    torch.manual_seed(args.seed)
    device = torch.device(args.device or ("cuda" if torch.cuda.is_available() else "cpu"))
    if args.initialize_from:
        model, _ = load_model(args.initialize_from, str(device))
    else:
        model = model_for(pretrained=not args.from_scratch).to(device)
    optimizer = torch.optim.AdamW(model.parameters(), lr=args.lr)
    scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, T_max=args.epochs, eta_min=args.lr / 10) if args.cosine else None
    amp = args.amp and device.type == "cuda"
    scaler = torch.amp.GradScaler("cuda", enabled=amp)
    dataset = DetectionDataset(groups["train"], augment=args.augment)
    if args.repeat_directory:
        directory = args.repeat_directory.resolve()
        selected = [i for i, (path, _) in enumerate(groups["train"]) if path.is_relative_to(directory)]
        if not selected:
            raise ValueError("No training images in the repeat directory.")
        dataset = ConcatDataset([dataset] + [Subset(dataset, selected)] * (args.repeat_count - 1))
        print(f"Repeating {len(selected)} local images {args.repeat_count} times per epoch; total {len(dataset)}.", flush=True)
    batching = {"batch_size": args.batch_size, "shuffle": True}
    if args.anchor_positive_batches:
        if args.repeat_directory:
            raise ValueError("Positive batching requires a single training dataset without repeats.")
        batching = {"batch_sampler": PositiveBatchSampler(groups["train"], args.batch_size)}
    loader = DataLoader(dataset, **batching, collate_fn=collate, num_workers=args.workers,
                        persistent_workers=args.workers > 0, pin_memory=device.type == "cuda")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    best = -1.0
    for epoch in range(args.epochs):
        model.train()
        if not args.from_scratch:
            # Preserve normalization learned on the source dataset with small target batches.
            for layer in model.backbone.modules():
                if isinstance(layer, torch.nn.BatchNorm2d):
                    layer.eval()
        total = 0.0
        for batch, (images, targets) in enumerate(loader, 1):
            optimizer.zero_grad()
            with torch.autocast(device_type=device.type, enabled=amp):
                losses = model([image.to(device, non_blocking=True) for image in images],
                               [{key: value.to(device, non_blocking=True) for key, value in target.items()} for target in targets])
                loss = sum(losses.values())
            if not torch.isfinite(loss):
                raise RuntimeError("Training produced a non-finite loss.")
            scaler.scale(loss).backward()
            scaler.step(optimizer)
            scaler.update()
            total += loss.item()
            if batch % 100 == 0:
                print(f"Epoch {epoch + 1}/{args.epochs}, batch {batch}/{len(loader)}: loss={total / batch:.4f}", flush=True)
        print(f"Epoch {epoch + 1}/{args.epochs}: loss={total / len(loader):.4f}", flush=True)
        if scheduler is not None:
            scheduler.step()
        if args.select_on_validation:
            score = evaluate(model, groups["test"], device, selection=args.selection_metric)
            if score > best:
                best = score
                torch.save(model.state_dict(), args.output)
                print(f"Saved epoch {epoch + 1}: {args.selection_metric}={score:.3f}", flush=True)

    if args.select_on_validation:
        return
    if not args.pilot:
        evaluate(model, groups["test"], device)
    torch.save(model.state_dict(), args.output)


def detect(model, images, flip_test=False):
    predictions = model(images)
    if not flip_test:
        return predictions
    import torch
    from torchvision.ops import batched_nms

    mirrored = model([image.flip(-1) for image in images])
    results = []
    for image, original, flipped in zip(images, predictions, mirrored):
        flipped["boxes"][:, [0, 2]] = image.shape[-1] - flipped["boxes"][:, [2, 0]]
        combined = {key: torch.cat((value, flipped[key])) for key, value in original.items()}
        keep = batched_nms(combined["boxes"], combined["scores"], combined["labels"], 0.5)[:100]
        results.append({key: value[keep] for key, value in combined.items()})
    return results


def evaluate(model, entries, device, selection="map", flip_test=False):
    import torch
    from torchmetrics.detection import MeanAveragePrecision
    from torch.utils.data import DataLoader

    metric = MeanAveragePrecision(class_metrics=True)
    classes = torch.tensor(sorted({CLASSES.index(obj["label"]) for _, objects in entries for obj in objects}))
    loader = DataLoader(DetectionDataset(entries), batch_size=4 if device.type == "cuda" else 1, collate_fn=collate)
    model.eval()
    with torch.inference_mode():
        for images, targets in loader:
            predictions = detect(model, [image.to(device) for image in images], flip_test)
            filtered = []
            for prediction in predictions:
                cpu = {key: value.cpu() for key, value in prediction.items()}
                keep = torch.isin(cpu["labels"], classes)
                filtered.append({key: value[keep] for key, value in cpu.items()})
            metric.update(filtered, list(targets))
    result = metric.compute()
    print(f"Test mAP50={result['map_50'].item():.3f}, mAP50-95={result['map'].item():.3f}")
    for label, score in zip(result["classes"].tolist(), result["map_per_class"].reshape(-1).tolist()):
        print(f"{CLASSES[label]}: AP={score:.3f}")
    return result[selection].item()


def load_model(weights, device_name):
    import torch

    device = torch.device(device_name or ("cuda" if torch.cuda.is_available() else "cpu"))
    model = model_for().to(device)
    model.load_state_dict(torch.load(weights, map_location="cpu", weights_only=True))
    return model.eval(), device


def predict(args):
    import torch
    from PIL import ImageDraw
    from torchvision.transforms.functional import to_tensor

    model, device = load_model(args.weights, args.device)
    image = read_image(args.image)
    with torch.inference_mode():
        result = detect(model, [to_tensor(image).to(device)], args.flip_test)[0]
    draw = ImageDraw.Draw(image)
    detections = []
    for box, label, score in zip(result["boxes"].tolist(), result["labels"].tolist(), result["scores"].tolist()):
        if score >= args.threshold:
            name = CLASSES[label]
            draw.rectangle(box, outline="#00e5ff", width=4)
            draw.text((box[0], max(0, box[1] - 14)), f"{name} {score:.2f}",
                      fill="white", stroke_width=2, stroke_fill="black")
            detections.append({"label": name, "box": box, "score": score})
    args.output.parent.mkdir(parents=True, exist_ok=True)
    image.save(args.output)
    print(json.dumps(detections, indent=2))


def main():
    parser = argparse.ArgumentParser(description="Standalone accessibility object detector")
    commands = parser.add_subparsers(dest="command", required=True)
    validate = commands.add_parser("validate")
    validate.add_argument("manifest", type=Path)
    training = commands.add_parser("train")
    training.add_argument("manifest", type=Path)
    training.add_argument("--from-scratch", action="store_true")
    training.add_argument("--initialize-from", type=Path, help="start a new training run from saved detector weights")
    evaluation = training.add_mutually_exclusive_group()
    evaluation.add_argument("--pilot", action="store_true", help="train without reporting held-out metrics")
    evaluation.add_argument("--site-trial", action="store_true", help="measure a same-site trial with whole clips held out")
    training.add_argument("--epochs", type=int, default=20)
    training.add_argument("--batch-size", type=int, default=2)
    training.add_argument("--workers", type=int, default=0)
    training.add_argument("--amp", action="store_true", help="use mixed precision on CUDA")
    training.add_argument("--select-on-validation", action="store_true", help="save the highest-mAP epoch using the manifest's held-out split")
    training.add_argument("--selection-metric", choices=("map", "map_50"), default="map")
    training.add_argument("--augment", action="store_true", help="randomly flip training images and their boxes")
    training.add_argument("--anchor-positive-batches", action="store_true", help="include one labeled image in every training batch")
    training.add_argument("--repeat-directory", type=Path, help="oversample training images under this directory")
    training.add_argument("--repeat-count", type=int, default=1)
    training.add_argument("--cosine", action="store_true", help="decay the learning rate over the training run")
    training.add_argument("--lr", type=float, default=0.0003)
    training.add_argument("--seed", type=int, default=42)
    training.add_argument("--device")
    training.add_argument("--output", type=Path, default=Path("detector.pt"))
    inference = commands.add_parser("predict")
    inference.add_argument("weights", type=Path)
    inference.add_argument("image", type=Path)
    inference.add_argument("--device")
    inference.add_argument("--threshold", type=float, default=0.5)
    inference.add_argument("--flip-test", action="store_true")
    inference.add_argument("--output", type=Path, default=Path("prediction.jpg"))
    evaluation = commands.add_parser("evaluate")
    evaluation.add_argument("weights", type=Path)
    evaluation.add_argument("manifest", type=Path)
    evaluation.add_argument("--device")
    evaluation.add_argument("--flip-test", action="store_true")
    args = parser.parse_args()
    if args.command == "validate":
        for split, entries in load_manifest(args.manifest).items():
            print(f"{split}: {len(entries)} images")
    elif args.command == "train":
        if args.epochs < 1 or args.batch_size < 1 or not math.isfinite(args.lr) or args.lr <= 0:
            parser.error("epochs, batch size and learning rate must be positive")
        if args.workers < 0 or (args.pilot and args.select_on_validation):
            parser.error("workers must be nonnegative and pilot mode has no validation split")
        if args.initialize_from and args.from_scratch:
            parser.error("choose saved weights or training from scratch")
        if args.repeat_count < 1 or (args.repeat_count > 1 and not args.repeat_directory):
            parser.error("repeat count must be positive and a repeat directory is required to oversample")
        train(args)
    elif args.command == "evaluate":
        entries = load_manifest(args.manifest, evaluation_only=True)["test"]
        model, device = load_model(args.weights, args.device)
        evaluate(model, entries, device, flip_test=args.flip_test)
    else:
        if not 0 <= args.threshold <= 1:
            parser.error("threshold must be between 0 and 1")
        predict(args)


if __name__ == "__main__":
    main()
