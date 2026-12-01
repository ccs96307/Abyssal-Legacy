#!/usr/bin/env python3
"""Convert original room concepts into crisp, palette-limited runtime backplates.

Concept originals are kept under environment/concepts/raw. This deterministic
cleanup crops to 16:9, resamples to a 480x270 logical pixel canvas, quantizes
without dithering, then enlarges 2x with nearest-neighbour filtering.
"""
from pathlib import Path
import hashlib
import json
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
RAW = ROOT / "environment" / "concepts" / "raw"
OUT = ROOT / "environment" / "backgrounds"
W, H = 480, 270
COLORS = 64
ASSETS = [
    ("00_entrance", "Ancient carved threshold", "00_entrance_concept.png"),
    ("01_dungeon", "Abandoned cells", "01_dungeon_concept.png"),
    ("02_goblin_hold", "Goblin timber hold", "02_goblin_hold_concept.png"),
    ("03_gloom_cavern", "Gloom cavern", "03_gloom_cavern_concept.png"),
    ("04_necropolis", "Necropolis reliquary", "04_necropolis_concept.png"),
    ("05_abyss", "Abyssal seal chamber", "05_abyss_concept.png"),
]


def center_crop_16_9(im):
    iw, ih = im.size
    target = 16 / 9
    if iw / ih > target:
        nw = round(ih * target)
        left = (iw - nw) // 2
        return im.crop((left, 0, left + nw, ih))
    nh = round(iw / target)
    top = (ih - nh) // 2
    return im.crop((0, top, iw, top + nh))


def cleanup(src):
    im = Image.open(src).convert("RGB")
    im = center_crop_16_9(im)
    # The deliberate 480x270 reduction removes sub-pixel paint noise; no dither
    # keeps adjacent colors in solid, readable pixel clusters.
    im = im.resize((W, H), Image.Resampling.LANCZOS)
    im = im.quantize(colors=COLORS, method=Image.Quantize.MEDIANCUT,
                     dither=Image.Dither.NONE).convert("RGB")
    # Keep the converted source at the intended pixel-art logical resolution.
    return im.resize((W * 2, H * 2), Image.Resampling.NEAREST)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    manifest = {
        "schema": "abyssal-concept-cleaned-backdrops-v1",
        "canvas": [960, 540],
        "logical_canvas": [W, H],
        "cleanup": "center crop 16:9; LANCZOS reduction to 480x270; 64-color median-cut quantization with no dithering; 2x nearest-neighbor enlargement",
        "runtime_role": "Full-screen static backdrop; place actors and gameplay props above it. The broad center lane is intentionally kept open by concept composition.",
        "files": [],
    }
    thumbs = []
    for ident, label, source_name in ASSETS:
        source = RAW / source_name
        if not source.is_file():
            raise FileNotFoundError(source)
        im = cleanup(source)
        dest = OUT / f"{ident}_pixel.png"
        im.save(dest, optimize=True)
        manifest["files"].append({
            "id": ident,
            "label": label,
            "file": str(dest.relative_to(ROOT)),
            "source_concept": str(source.relative_to(ROOT)),
            "source_sha256": hashlib.sha256(source.read_bytes()).hexdigest(),
            "sha256": hashlib.sha256(dest.read_bytes()).hexdigest(),
            "size": [960, 540],
            "logical_size": [W, H],
            "mode": "RGB",
            "description": "Concept-derived, palette-limited nearest-neighbour room backdrop with readable center space and distinct biome framing.",
        })
        thumbs.append((label, im))
    (OUT / "pixel_room_manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n")

    sheet = Image.new("RGB", (1440, 588), (10, 15, 23))
    draw = ImageDraw.Draw(sheet)
    for i, (label, im) in enumerate(thumbs):
        x, y = (i % 3) * 480, (i // 3) * 294 + 24
        draw.rectangle((x, y - 24, x + 479, y), fill="#101b29")
        draw.text((x + 9, y - 19), label, fill="#e9d397")
        sheet.paste(im, (x, y))
    sheet.save(OUT / "pixel_room_contact_sheet.png", optimize=True)

    # One game-scale sample per floor for camera-space and readability review.
    review = Image.new("RGB", (1920, 1620), (10, 15, 23))
    for i, (_, im) in enumerate(thumbs):
        review.paste(im, ((i % 2) * 960, (i // 2) * 540))
    review.save(OUT / "pixel_room_review_2up.png", optimize=True)
    print(f"Cleaned {len(thumbs)} concept backdrops: 480x270 logical -> 960x540 runtime")


if __name__ == "__main__":
    main()
