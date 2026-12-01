#!/usr/bin/env python3
"""Pack the redesigned adventurer's painted attacks with registered wrists."""

import argparse
import json
from math import cos, radians, sin
from pathlib import Path

from build_sword_motion import (
    ASSETS,
    CELL,
    DIRECTIONS,
    FIELDS,
    continuous_landmarks,
    controls,
    nearest_glove,
    posed_inbetween,
)
from PIL import Image

SOURCE = Path(__file__).resolve().parent / "source/hero_v2"
FRAMES = (0, 2, 7, 12, 17, 22, 27)
# The four cuts follow the body landmarks in screen orientation. Length is
# projected independently so the blade can pass edge-on during the chamber.
STEEL = {
    "down": {
        0: (157, 0.76),
        5: (108, 0.40),
        9: (26, 0.73),
        12: (62, 0.74),
        14: (91, 0.55),
        17: (149, 0.96),
        20: (154, 0.86),
        27: (157, 0.76),
    },
    "left": {
        0: (158, 0.76),
        5: (251, 0.82),
        8: (282, 0.84),
        11: (226, 0.94),
        14: (175, 0.98),
        18: (138, 0.94),
        22: (148, 0.84),
        27: (158, 0.76),
    },
    "right": {
        0: (22, 0.76),
        5: (281, 0.82),
        8: (239, 0.84),
        11: (309, 0.94),
        14: (5, 0.98),
        18: (42, 0.94),
        22: (32, 0.84),
        27: (22, 0.76),
    },
    "up": {
        0: (329, 0.76),
        5: (273, 0.43),
        9: (197, 0.79),
        12: (242, 0.93),
        14: (274, 0.98),
        17: (329, 0.96),
        20: (345, 0.87),
        27: (329, 0.76),
    },
}


def artwork():
    painting = Image.open(SOURCE / "swing_painting.png").convert("RGBA")
    packed = Image.new("RGBA", (5 * CELL, 4 * CELL))
    marks = {}
    for row, direction in enumerate(DIRECTIONS):
        cels = []
        for col in range(5):
            cel = painting.crop(
                (
                    col * painting.width // 5,
                    row * painting.height // 4,
                    (col + 1) * painting.width // 5,
                    (row + 1) * painting.height // 4,
                )
            )
            cel.putalpha(cel.getchannel("A").point(lambda a: 255 if a >= 128 else 0))
            bbox = cel.getbbox()
            if bbox is None:
                raise ValueError(f"Empty cel: {direction}, column {col}")
            cels.append(cel.crop(bbox))
        scale = 39 / sorted(cel.height for cel in cels)[2]
        marks[direction] = []
        for col, cel in enumerate(cels):
            width, height = round(scale * cel.width), round(scale * cel.height)
            feet = (
                cel.getchannel("A")
                .crop((0, int(cel.height * 0.78), cel.width, cel.height))
                .getbbox()
            )
            x = round(24 - scale * (feet[0] + feet[2]) / 2)
            y = 46 - height
            small = cel.resize((width, height), Image.Resampling.NEAREST)
            pixels = small.load()
            grip = []
            for sy in range(height):
                for sx in range(width):
                    r, g, b, a = pixels[sx, sy]
                    if a and g > 115 and b > 115 and g - r > 70 and b - r > 70:
                        grip.append((sx + x, sy + y))
                        pixels[sx, sy] = (133, 88, 58, a)
                    elif a and r > 160 and r - g > 105 and r - b > 85:
                        # Saturated red speckling along the generated outline.
                        pixels[sx, sy] = (71, 39, 31, a)
            canvas = Image.new("RGBA", (CELL, CELL))
            canvas.alpha_composite(small, (x, y))
            packed.alpha_composite(canvas, (CELL * col, CELL * row))
            marks[direction].append(
                [round(sum(p[i] for p in grip) / len(grip)) for i in (0, 1)]
                if grip
                else None
            )
    return packed, marks


def build(keys):
    walk = Image.open(ASSETS / "hero_v2_walk.png").convert("RGBA")
    motion = json.loads((SOURCE / "walk_grips.json").read_text())
    anatomy = json.loads((SOURCE / "swing_anatomy.json").read_text())
    atlas = Image.new("RGBA", (28 * CELL, 4 * CELL))
    grips, elbows, blades = {}, {}, {}
    for row, direction in enumerate(DIRECTIONS):
        neutral = walk.crop((8 * CELL, row * CELL, 9 * CELL, (row + 1) * CELL))
        body = [
            keys.crop((c * CELL, row * CELL, (c + 1) * CELL, (row + 1) * CELL))
            for c in range(5)
        ]
        poses = anatomy[direction]
        ready = dict(poses[0])
        ready["grip"] = motion["walkGrips"][direction][8]
        ready["elbow"] = motion["walkElbows"][direction][8]
        joints = [ready, *poses, ready]
        cels = [neutral, *body, neutral]
        grips[direction], elbows[direction] = [], []
        for frame in range(28):
            end = next(i for i in range(1, len(FRAMES)) if frame <= FRAMES[i])
            start = end - 1
            t = (frame - FRAMES[start]) / (FRAMES[end] - FRAMES[start])
            target = continuous_landmarks(joints, FRAMES, start, t)
            image = (
                cels[start]
                if t == 0
                else cels[end]
                if t == 1
                else posed_inbetween(
                    cels[start],
                    cels[end],
                    controls(joints[start]),
                    controls(joints[end]),
                    t,
                    target,
                )
            )
            grip = [round(v) for v in target[FIELDS.index("grip")]]
            grip = nearest_glove(image, grip, direction, frame)
            elbow = [round(v) for v in target[FIELDS.index("elbow")]]
            atlas.paste(image, (CELL * frame, CELL * row))
            grips[direction].append(grip)
            elbows[direction].append(elbow)
        blades[direction] = []
        for frame, (angle, projection) in STEEL[direction].items():
            pivot = grips[direction][frame]
            theta = radians(angle)
            tip = [round(pivot[0] + 15 * cos(theta)), round(pivot[1] + 15 * sin(theta))]
            blades[direction].append(
                {"frame": frame, "hilt": pivot, "tip": tip, "projection": projection}
            )
    return atlas, {
        "fps": 60,
        "grips": grips,
        "elbows": elbows,
        "bladeKeys": blades,
        **motion,
    }


def update_image(path, image, check):
    if check:
        with Image.open(path) as current:
            if (
                current.size != image.size
                or current.convert("RGBA").tobytes() != image.tobytes()
            ):
                raise SystemExit(f"Rebuild {path.name}")
    else:
        image.save(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--preview-source", action="store_true")
    args = parser.parse_args()
    keys, marks = artwork()
    if args.preview_source:
        update_image(SOURCE / "swing_keys.png", keys, False)
        print(json.dumps(marks))
        return
    atlas, data = build(keys)
    path = ASSETS / "hero_v2_swing.json"
    if args.check:
        if json.loads(path.read_text()) != data:
            raise SystemExit(f"Rebuild {path.name}")
    else:
        path.write_text(json.dumps(data, separators=(",", ":")) + "\n")
    update_image(ASSETS / "hero_v2_swing.png", atlas, args.check)
    print("Verified the redesigned four-direction hero sword atlas.")


if __name__ == "__main__":
    main()
