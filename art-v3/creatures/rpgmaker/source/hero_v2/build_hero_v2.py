#!/usr/bin/env python3
"""Deterministically pack the generated Hero V2 walk and roll sheets."""
from pathlib import Path
from PIL import Image
import argparse, hashlib, io, json

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RUNTIME = ROOT.parents[2] / "godot" / "Assets" / "Art" / "CharactersRpgMaker"
CELL = 48
DIRECTIONS = ["down", "left", "right", "up"]


def crop_grid(src: Image.Image, columns: int, rows: int, row: int, col: int) -> Image.Image:
    # Fractional boundaries handle generated canvases that differ by a few pixels
    # from exact grid multiples (walk source is 1402x1122 for a 5x4 grid).
    box = (round(col * src.width / columns), round(row * src.height / rows),
           round((col + 1) * src.width / columns), round((row + 1) * src.height / rows))
    return src.crop(box).convert("RGBA")


def clean_edges(pose: Image.Image) -> Image.Image:
    px = pose.load()
    for y in range(pose.height):
        for x in range(pose.width):
            r, g, b, a = px[x, y]
            # The generated sheets contain a faint red matte fringe and alpha
            # noise around the otherwise clean transparent silhouette.
            if a < 20 or (a < 64 and r > 80 and r > g * 1.65 and r > b * 1.45 and g < 65 and b < 65):
                px[x, y] = (r, g, b, 0)
    return pose


def bounds(pose: Image.Image):
    pose = clean_edges(pose)
    bbox = pose.getchannel("A").point(lambda a: 255 if a >= 64 else 0).getbbox()
    if bbox is None:
        raise ValueError("empty source pose")
    return pose.crop(bbox)


def normalized(pose: Image.Image, scale: float) -> Image.Image:
    pose = bounds(pose)
    size = (max(1, round(pose.width * scale)), max(1, round(pose.height * scale)))
    pose = pose.resize(size, Image.Resampling.NEAREST)
    dst = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    dst.alpha_composite(pose, ((CELL - size[0]) // 2, 45 - size[1]))
    return dst


def pack_walk():
    src = Image.open(HERE / "walk_painting.png").convert("RGBA")
    if src.width < 5 or src.height < 4:
        raise ValueError(f"invalid walk sheet size {src.size}")
    out = Image.new("RGBA", (12 * CELL, 4 * CELL), (0, 0, 0, 0))
    # Hold each of the four authored gait keys for two game frames.
    source_cols = [1, 1, 2, 2, 3, 3, 4, 4, 0, 0, 0, 0]
    for row in range(4):
        for col, source_col in enumerate(source_cols):
            pose = crop_grid(src, 5, 4, row, source_col)
            out.alpha_composite(normalized(pose, 39 / bounds(pose).height), (col * CELL, row * CELL))
    return out


def pack_roll():
    src = Image.open(HERE / "roll_painting.png").convert("RGBA")
    out = Image.new("RGBA", (6 * CELL, 4 * CELL), (0, 0, 0, 0))
    for row in range(4):
        poses = [bounds(crop_grid(src, 6, 4, row, col)) for col in range(6)]
        # One row scale anchored to its tallest upright pose preserves tuck and roll proportions.
        scale = min(39 / max(p.height for p in poses), 46 / max(p.width for p in poses))
        for col, pose in enumerate(poses):
            out.alpha_composite(normalized(pose, scale), (col * CELL, row * CELL))
    return out


def pack_icon():
    src = Image.open(HERE / "walk_painting.png").convert("RGBA")
    pose = crop_grid(src, 5, 4, 0, 0)
    pose = clean_edges(pose)
    alpha = pose.getchannel("A").point(lambda a: 255 if a >= 64 else 0)
    bbox = alpha.getbbox()
    if bbox is None:
        raise ValueError("empty front idle pose")
    x0, y0, x1, y1 = bbox
    # Retain the full head and shoulder silhouette, cropping at the belt line.
    pose = pose.crop((x0, y0, x1, y0 + round((y1 - y0) * 0.70)))
    pose = pose.crop(pose.getchannel("A").getbbox())
    scale = min(42 / pose.width, 42 / pose.height)
    size = (round(pose.width * scale), round(pose.height * scale))
    pose = pose.resize(size, Image.Resampling.NEAREST)
    icon = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    icon.alpha_composite(pose, ((CELL - size[0]) // 2, (CELL - size[1]) // 2))
    return icon


def png_bytes(image: Image.Image) -> bytes:
    stream = io.BytesIO()
    image.save(stream, format="PNG", optimize=True)
    return stream.getvalue()


def json_bytes(value) -> bytes:
    return (json.dumps(value, indent=2) + "\n").encode("utf-8")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true", help="verify packed runtime images and source metadata")
    args = parser.parse_args()
    outputs = {
        "hero_v2_walk.png": pack_walk(),
        "hero_v2_roll.png": pack_roll(),
        "hero_v2_icon.png": pack_icon(),
    }
    image_data = {name: png_bytes(image) for name, image in outputs.items()}
    hashes = {name: hashlib.sha256(data).hexdigest() for name, data in image_data.items()}
    # Hand anchors are adjusted to the nearest opaque pixel in each individual
    # cel, keeping moving fists registered even where one gait key shifts them.
    grip_anchors = {"down": (16, 29), "left": (24, 32), "right": (22, 31), "up": (31, 30)}
    elbow_anchors = {"down": (17, 26), "left": (24, 27), "right": (22, 27), "up": (32, 26)}

    def snap(row, col, anchor, radius=6):
        cx, cy = anchor
        cell = outputs["hero_v2_walk.png"].crop((col * CELL, row * CELL, (col + 1) * CELL, (row + 1) * CELL))
        candidates = []
        for yy in range(max(0, cy - radius), min(CELL, cy + radius + 1)):
            for xx in range(max(0, cx - radius), min(CELL, cx + radius + 1)):
                if cell.getpixel((xx, yy))[3] >= 64:
                    candidates.append(((xx - cx) ** 2 + (yy - cy) ** 2, yy, xx))
        if not candidates:
            raise ValueError(f"no opaque landmark near {anchor} in row {row}, column {col}")
        _, yy, xx = min(candidates)
        return [xx, yy]

    grips = {d: [snap(row, col, grip_anchors[d]) for col in range(12)] for row, d in enumerate(DIRECTIONS)}
    elbows = {d: [snap(row, col, elbow_anchors[d]) for col in range(12)] for row, d in enumerate(DIRECTIONS)}
    column_order = ["gait_1a", "gait_1b", "gait_2a", "gait_2b", "gait_3a", "gait_3b", "gait_4a", "gait_4b", "idle_1", "idle_2", "idle_3", "idle_4"]
    # Assert every stored coordinate lands on an opaque source pixel.
    for row, d in enumerate(DIRECTIONS):
        for col in range(12):
            for point in (grips[d][col], elbows[d][col]):
                if outputs["hero_v2_walk.png"].getpixel((col * CELL + point[0], row * CELL + point[1]))[3] < 64:
                    raise AssertionError(f"transparent registered landmark: {d} column {col} at {point}")
    grip_data = {"frame_size": [48, 48], "direction_rows": DIRECTIONS,
                 "column_order": column_order, "walkGrips": grips, "walkElbows": elbows}
    manifest = {"frame_size": [48, 48], "walk_sheet_size": [576, 192], "roll_sheet_size": [288, 192],
                "walk_columns": 12, "roll_columns": 6, "direction_rows": DIRECTIONS,
                "walk_columns_order": column_order, "sha256": hashes,
                "source_files": ["walk_painting.png", "roll_painting.png"],
                "packing": "build_hero_v2.py; only low-alpha red edge matte filtered; walk cels fit to 39px and grounded at y=45; roll cels share a row scale and baseline.",
                "note": "Each gait key occupies two columns, followed by four idle columns. Directions are down, left, right, up; no mirroring."}
    metadata = {"walk_grips.json": json_bytes(grip_data), "hero_v2_manifest.json": json_bytes(manifest)}
    targets = {RUNTIME / name: data for name, data in image_data.items()}
    targets.update({HERE / name: data for name, data in metadata.items()})
    if args.check:
        errors = [str(path) for path, expected in targets.items() if not path.is_file() or path.read_bytes() != expected]
        if errors:
            raise SystemExit("Hero V2 build check failed: " + ", ".join(errors))
        print("Hero V2 outputs and metadata match deterministic build.")
        return
    RUNTIME.mkdir(parents=True, exist_ok=True)
    for path, data in targets.items():
        path.write_bytes(data)
    print(json.dumps({"outputs": {k: list(v.size) for k, v in outputs.items()}, "sha256": hashes}, indent=2))

if __name__ == "__main__":
    main()
