#!/usr/bin/env python3
"""Build a four-way sword body animation from the approved hero's pixel art.

Authored pose keys come from the matching approved-color action study. Sparse
anatomical landmarks drive nearest-pixel in-betweens; the face is copied as a
rigid cutout and both endpoints are the exact neutral walk cel. No weapon is
painted into the atlas. Hand and blade anchors are emitted together per frame.
"""

import argparse
import json
from math import cos, radians, sin
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent
ASSETS = ROOT.parents[2] / "godot/Assets/Art/CharactersRpgMaker"
SOURCE = ROOT / "source/sword_action"
CELL = 48
DIRECTIONS = ("down", "left", "right", "up")
KEY_FRAMES = (0, 3, 7, 10, 14, 19, 27)
FIELDS = (
    "head",
    "chin",
    "pelvis",
    "shoulder",
    "elbow",
    "grip",
    "free_shoulder",
    "free_elbow",
    "free_hand",
    "left_knee",
    "left_boot",
    "right_knee",
    "right_boot",
)
NEUTRAL_LANDMARKS = {
    "down": [
        (25, 7),
        (25, 19),
        (24, 31),
        (19, 21),
        (17, 26),
        (16, 31),
        (32, 26),
        (32, 32),
        (21, 36),
        (22, 44),
        (28, 35),
        (27, 41),
    ],
    "left": [
        (24, 7),
        (22, 19),
        (25, 31),
        (24, 21),
        (24, 24),
        (21, 27),
        (26, 26),
        (26, 32),
        (23, 36),
        (24, 44),
        (27, 36),
        (27, 44),
    ],
    "right": [
        (25, 7),
        (27, 18),
        (21, 30),
        (22, 21),
        (22, 25),
        (26, 28),
        (17, 25),
        (16, 31),
        (19, 36),
        (20, 44),
        (23, 35),
        (24, 44),
    ],
    "up": [
        (22, 7),
        (22, 18),
        (22, 31),
        (28, 21),
        (29, 25),
        (31, 30),
        (15, 25),
        (14, 30),
        (19, 37),
        (19, 43),
        (25, 37),
        (26, 44),
    ],
}
# Screen angles and projected lengths. The tucked blade reads mostly edge-on
# during the load, extends through the hit, then folds toward guard.
VERTICAL_STEEL = {
    "down": {
        0: (162, .76), 5: (109, .39), 9: (27, .69),
        11: (41, .88), 14: (92, .61), 17: (146, .93), 20: (156, .86), 27: (162, .76),
    },
    "up": {
        0: (329, .76), 5: (273, .41), 9: (195, .81),
        11: (220, .90), 14: (275, .98), 17: (329, .94), 20: (345, .86), 27: (329, .76),
    },
}
VERTICAL_BODY_FRAMES = (0, 2, 8, 12, 17, 22, 27)
ANGLE_KEYS = {
    "left": [158, 213, 286, 248, 185, 149, 158],
    "right": [22, 321, 235, 283, 355, 30, 22],
}


def mix(a, b, t):
    return a + (b - a) * t


def point_mix(a, b, t):
    return [(mix(p[0], q[0], t), mix(p[1], q[1], t)) for p, q in zip(a, b)]


def neutral_landmarks(direction, action0):
    head, chin, pelvis, shoulder, elbow, grip, free_elbow, free_hand, lk, lb, rk, rb = (
        NEUTRAL_LANDMARKS[direction]
    )
    # The walk cel has a relaxed free arm. Its shoulder is close to the first
    # generated key's shoulder; this gives the interpolation a stable root.
    free_shoulder = action0["free_shoulder"]
    return {
        "head": list(head),
        "chin": list(chin),
        "pelvis": list(pelvis),
        "shoulder": list(shoulder),
        "elbow": list(elbow),
        "grip": list(grip),
        "free_shoulder": list(free_shoulder),
        "free_elbow": list(free_elbow),
        "free_hand": list(free_hand),
        "left_knee": list(lk),
        "left_boot": list(lb),
        "right_knee": list(rk),
        "right_boot": list(rb),
    }


def controls(landmarks):
    return [landmarks[name] for name in FIELDS]


def warp_nearest(image, source_points, target_points):
    """Inverse-map a single unblended pixel cel through measured body landmarks."""
    pa = image.load()
    out = Image.new("RGBA", image.size)
    po = out.load()
    shifts = [
        (tx, ty, tx - sx, ty - sy)
        for (sx, sy), (tx, ty) in zip(source_points, target_points)
    ]
    for y in range(CELL):
        for x in range(CELL):
            total = dx = dy = 0.0
            for sx, sy, vx, vy in shifts:
                d = (x - sx) ** 2 + (y - sy) ** 2 + 0.20
                w = 1.0 / (d * d)
                total += w
                dx += w * vx
                dy += w * vy
            sx = round(x - dx / total)
            sy = round(y - dy / total)
            if 0 <= sx < CELL and 0 <= sy < CELL:
                po[x, y] = pa[sx, sy]
    return out


def rigid_head(image, source, target):
    """Copy the source head as an unscaled, unrotated cutout at its new anchor."""
    sx, sy = source["head"]
    tx, ty = target["head"]
    chin_y = source["chin"][1]
    # Compact oval encloses hair and face, excluding most of the hood/shoulders.
    x0, y0 = round(sx - 8), round(sy - 8)
    x1, y1 = round(sx + 8), round(chin_y + 2)
    crop = image.crop((max(0, x0), max(0, y0), min(CELL, x1 + 1), min(CELL, y1 + 1)))
    mask = Image.new("L", crop.size)
    ImageDraw.Draw(mask).ellipse((0, 0, crop.width - 1, crop.height - 1), fill=255)
    crop.putalpha(
        Image.composite(crop.getchannel("A"), Image.new("L", crop.size), mask)
    )
    canvas = Image.new("RGBA", image.size)
    canvas.alpha_composite(
        crop, (round(tx - sx) + max(0, x0), round(ty - sy) + max(0, y0))
    )
    return canvas


def posed_inbetween(a, b, pa, pb, t, target=None):
    # Ease displacement, select one source cel at a time, and preserve its
    # palette/face. Both source sides meet at the same interpolated skeleton.
    u = t * t * (3 - 2 * t)
    if target is None:
        target = point_mix(pa, pb, u)
    source, src = (a, pa) if t < 0.5 else (b, pb)
    mapped = warp_nearest(source, src, target)
    # A hard rigid head cutout prevents the eyes/hairline from stretching or
    # crossfading while the rest of the silhouette follows the skeleton.
    src_dict = dict(zip(FIELDS, src))
    dst_dict = dict(zip(FIELDS, target))
    head_layer = rigid_head(source, src_dict, dst_dict)
    # Remove the warped original head before laying the rigid copy down; this
    # avoids doubled hair and facial features during translation.
    hx, hy = dst_dict["head"]
    clear = Image.new("L", (CELL, CELL))
    ImageDraw.Draw(clear).ellipse(
        (round(hx - 8), round(hy - 8), round(hx + 8), round(hy + 10)), fill=255
    )
    alpha = mapped.getchannel("A")
    mapped.putalpha(Image.composite(Image.new("L", (CELL, CELL)), alpha, clear))
    mapped.alpha_composite(head_layer)
    return mapped


def lean_extension(image, landmarks, direction):
    """Move the upper body two pixels over the lead foot without bending the face."""
    shifted = {name: list(point) for name, point in landmarks.items()}
    dx, dy = {"down": (0, 2), "left": (-2, 0), "right": (2, 0), "up": (0, -2)}[
        direction
    ]
    for name in (
        "head",
        "chin",
        "shoulder",
        "elbow",
        "grip",
        "free_shoulder",
        "free_elbow",
        "free_hand",
    ):
        shifted[name] = [shifted[name][0] + dx, shifted[name][1] + dy]
    shifted["pelvis"] = [
        shifted["pelvis"][0] + round(dx * 0.45),
        shifted["pelvis"][1] + round(dy * 0.45),
    ]
    posed = warp_nearest(image, controls(landmarks), controls(shifted))
    head = rigid_head(image, landmarks, shifted)
    hx, hy = shifted["head"]
    clear = Image.new("L", (CELL, CELL))
    ImageDraw.Draw(clear).ellipse(
        (round(hx - 8), round(hy - 8), round(hx + 8), round(hy + 10)), fill=255
    )
    posed.putalpha(
        Image.composite(Image.new("L", (CELL, CELL)), posed.getchannel("A"), clear)
    )
    posed.alpha_composite(head)
    return posed, shifted



def nearest_glove(image, grip, direction, frame):
    """Return an opaque glove sample near the measured wrist; reject bad rigs."""
    x, y = grip
    if image.getpixel((x, y))[3] >= 40:
        return [x, y]
    near = [
        (dx * dx + dy * dy, x + dx, y + dy)
        for radius in (1, 2)
        for dx in range(-radius, radius + 1)
        for dy in range(-radius, radius + 1)
        if max(abs(dx), abs(dy)) == radius
        and 0 <= x + dx < CELL
        and 0 <= y + dy < CELL
        and image.getpixel((x + dx, y + dy))[3] >= 40
    ]
    if not near:
        raise ValueError(
            f"No registered glove pixel at {direction} frame {frame}, grip {grip}"
        )
    _, x, y = min(near)
    return [x, y]


def smooth_grip(a, b, t):
    u = t * t * (3 - 2 * t)
    return [round(mix(a[0], b[0], u)), round(mix(a[1], b[1], u))]


def continuous_landmarks(keys, frames, segment, t):
    """Carry a joint's velocity across keys until that joint reverses."""
    def tangent(index, joint, axis):
        if index == 0 or index == len(frames) - 1:
            return 0
        a, b, c = (keys[i][joint][axis] for i in (index - 1, index, index + 1))
        back = (b - a) / (frames[index] - frames[index - 1])
        forward = (c - b) / (frames[index + 1] - frames[index])
        return 2 * back * forward / (back + forward) if back * forward > 0 else 0

    span = frames[segment + 1] - frames[segment]
    u = 1 - t
    weight = t * t * (3 - 2 * t)
    result = []
    for joint in FIELDS:
        result.append(tuple(
            mix(keys[segment][joint][axis], keys[segment + 1][joint][axis], weight)
            + span * u * t * (u * tangent(segment, joint, axis) - t * tangent(segment + 1, joint, axis))
            for axis in (0, 1)
        ))
    return result


def build():
    walk = Image.open(ASSETS / "wanderer_motion_walk.png").convert("RGBA")
    action = Image.open(SOURCE / "body_keys.png").convert("RGBA")
    anatomy = json.loads((SOURCE / "anatomy.json").read_text())
    guides = json.loads((SOURCE / "grip_guides.json").read_text())
    vertical_art = Image.open(SOURCE / "vertical_keys.png").convert("RGBA")
    vertical_anatomy = json.loads((SOURCE / "vertical_anatomy.json").read_text())
    atlas = Image.new("RGBA", (28 * CELL, 4 * CELL))
    all_grips, all_elbows, blade_keys = {}, {}, {}
    for direction in DIRECTIONS:
        if len(anatomy[direction]) != 5 or len(guides[direction]) != 5:
            raise ValueError(f"Expected five measured poses for {direction}")
        for index, guide in enumerate(guides[direction]):
            if guide["grip"] != anatomy[direction][index]["grip"]:
                raise ValueError(f"Grip guide mismatch: {direction} pose {index}")
    for row, direction in enumerate(DIRECTIONS):
        neutral = walk.crop((8 * CELL, row * CELL, 9 * CELL, (row + 1) * CELL))
        vertical = direction in VERTICAL_STEEL
        sheet = vertical_art if vertical else action
        source_row = (0 if direction == "down" else 1) if vertical else row
        body_keys = [
            sheet.crop((col * CELL, source_row * CELL, (col + 1) * CELL, (source_row + 1) * CELL))
            for col in range(5)
        ]
        action_lms = (vertical_anatomy if vertical else anatomy)[direction]
        if not vertical:
            body_keys[3], action_lms[3] = lean_extension(
                body_keys[3], action_lms[3], direction
            )
        n = neutral_landmarks(direction, action_lms[0])
        lm_keys = [n, *action_lms, n]
        cells = [neutral, *body_keys, neutral]
        frames = VERTICAL_BODY_FRAMES if vertical else KEY_FRAMES
        sampled = []
        elbows = []
        for frame in range(28):
            seg = min(
                len(frames) - 2,
                next(
                    (
                        i
                        for i in range(len(frames) - 1)
                        if frame <= frames[i + 1]
                    ),
                    len(frames) - 2,
                ),
            )
            f0, f1 = frames[seg], frames[seg + 1]
            t = 0.0 if f1 == f0 else (frame - f0) / (f1 - f0)
            target = continuous_landmarks(lm_keys, frames, seg, t) if vertical else None
            if frame == f0:
                pose = cells[seg]
            elif frame == f1:
                pose = cells[seg + 1]
            else:
                pose = posed_inbetween(
                    cells[seg],
                    cells[seg + 1],
                    controls(lm_keys[seg]),
                    controls(lm_keys[seg + 1]),
                    t,
                    target,
                )
            hand = smooth_grip(lm_keys[seg]["grip"], lm_keys[seg + 1]["grip"], t)
            if target is not None:
                hand = [round(x) for x in target[FIELDS.index("grip")]]
            hand = nearest_glove(pose, hand, direction, frame)
            sampled.append(hand)
            elbow = (
                [round(x) for x in target[FIELDS.index("elbow")]]
                if target is not None
                else smooth_grip(lm_keys[seg]["elbow"], lm_keys[seg + 1]["elbow"], t)
            )
            elbows.append(elbow)
            atlas.alpha_composite(pose, (frame * CELL, row * CELL))
        # Preserve byte-exact neutral endpoint bodies and expose the exact same
        # registered hand path that produced the interpolated body poses.
        atlas.paste(neutral, (0, row * CELL))
        atlas.paste(neutral, (27 * CELL, row * CELL))
        sampled[0] = [round(v) for v in n["grip"]]
        sampled[27] = [round(v) for v in n["grip"]]
        all_grips[direction] = sampled
        all_elbows[direction] = elbows
        keys = VERTICAL_STEEL[direction].items() if vertical else (
            (frame, (angle, None)) for frame, angle in zip(KEY_FRAMES, ANGLE_KEYS[direction])
        )
        bk = []
        for frame, (degrees, projection) in keys:
            hilt = sampled[frame]
            angle = radians(degrees)
            tip = [round(hilt[0] + 15 * cos(angle)), round(hilt[1] + 15 * sin(angle))]
            key = {"frame": frame, "hilt": hilt, "tip": tip}
            if projection is not None:
                key["projection"] = projection
            bk.append(key)
        blade_keys[direction] = bk
    return atlas, {
        "fps": 60,
        "phases": list(KEY_FRAMES),
        "grips": all_grips,
        "elbows": all_elbows,
        "bladeKeys": blade_keys,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    atlas, data = build()
    png = ASSETS / "wanderer_sword_motion.png"
    sidecar = ASSETS / "wanderer_sword_motion.json"
    if args.check:
        with Image.open(png) as current:
            if (
                current.size != atlas.size
                or current.convert("RGBA").tobytes() != atlas.tobytes()
            ):
                raise SystemExit("Stale sword motion atlas")
        if json.loads(sidecar.read_text()) != data:
            raise SystemExit("Stale sword motion registration")
    else:
        atlas.save(png)
        sidecar.write_text(json.dumps(data, separators=(",", ":")) + "\n")
    print(
        "Verified 112 body poses, exact neutral endpoints, anatomical anchors, and direction-specific sword keys."
    )


if __name__ == "__main__":
    main()
