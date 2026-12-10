#!/usr/bin/env python3
"""Paint the four-direction skeletons on the hero's native pixel grid."""

import json
import math
from pathlib import Path

from PIL import Image, ImageDraw

from skeleton_warrior_art import build_warrior
from undead_archer_poses import archer_pose, bow_release_point, draw_archer_weapon

CELL = 128
FOOT = 96
DIRECTIONS = ("north", "west", "east", "south")
ACTIONS = {
    "skeleton_warrior": dict(idle=4, walk=4, attack=8, charge=6, hit=2, death=4, guard=3),
    "skeleton_archer": dict(idle=4, walk=4, attack=6, hit=2, death=4),
}
DESTINATION = Path(__file__).resolve().parents[2] / "godot/Assets/Art/CreaturesV3"

INK = "#251c25"
HOLLOW = "#342833"
BONE_DARK = "#846854"
BONE_SHADE = "#b89a7c"
BONE = "#dec1a0"
BONE_LIGHT = "#f7e0bd"
STEEL_DARK = "#374454"
STEEL = "#596c7d"
STEEL_LIGHT = "#879da7"
OAK_DARK = "#4e3431"
OAK = "#784e39"
OAK_LIGHT = "#ab754b"
BRASS_DARK = "#8d5a39"
BRASS_LIGHT = "#e4b974"
TEAL_DARK = "#27383d"
TEAL = "#3a5958"
TEAL_LIGHT = "#588078"

# Both sources are original turnarounds reduced to the native pixel grid.
PIXEL_SOURCE = Path(__file__).resolve().parent / "skeleton"
HEAD_DIRECTIONS = ("south", "east", "west", "north")


def poly(draw, points, color):
    draw.polygon([(round(x), round(y)) for x, y in points], fill=color)


def line(draw, points, color, width=1):
    draw.line([(round(x), round(y)) for x, y in points], fill=color, width=width)


def shape(draw, x, y, points, color):
    poly(draw, [(x + dx, y + dy) for dx, dy in points], color)


def at(point, dx, dy):
    return point[0] + dx, point[1] + dy


def head(canvas, heads, chest, facing):
    index = HEAD_DIRECTIONS.index(facing)
    cel = heads.crop((index * 28, 0, index * 28 + 28, 28))
    canvas.alpha_composite(cel, (chest[0] - 14, chest[1] - 20))


def bone(draw, start, end, thick=2):
    """A pair of rounded condyles and a taper, shaded across the shaft."""
    dx, dy = end[0] - start[0], end[1] - start[1]
    length = max(1, math.hypot(dx, dy))
    ux, uy = dx / length, dy / length
    nx, ny = uy, -ux
    if nx > 0 or (nx == 0 and ny > 0):
        nx, ny = -nx, -ny

    def edge(t, w):
        x = start[0] + t * dx + w * nx
        y = start[1] + t * dy + w * ny
        return x, y

    poly(draw, [edge(-.13, 0), edge(0, thick + 1), edge(.31, thick),
                edge(.70, thick - .2), edge(1, thick + .5), edge(1.12, 0),
                edge(1, -thick - 1), edge(.66, -thick),
                edge(.33, -thick), edge(0, -thick - 1)], INK)
    poly(draw, [edge(0, thick), edge(.37, thick - 1), edge(.8, thick - 1),
                edge(1, thick), edge(1.03, -thick), edge(.6, -thick + .4),
                edge(.29, -thick + .4), edge(0, -thick)], BONE_DARK)
    poly(draw, [edge(0, thick - .4), edge(.24, thick - 1), edge(.73, thick - 1),
                edge(1, thick - .35), edge(.98, -.15), edge(.67, -.5),
                edge(.4, -.5), edge(.05, -thick + .6)], BONE)
    line(draw, [edge(.12, .7), edge(.47, .75), edge(.72, .7)], BONE_LIGHT)


def garment(draw, center, facing):
    x, y = center
    profile = facing in ("east", "west")
    half = 6 if profile else 9
    shape(draw, x, y, [(-half, -3), (half, -3), (half + 1, 1), (half - 1, 5),
                       (2, 7), (0, 4), (-3, 6), (-half + 1, 5), (-half - 1, 2)], INK)
    shape(draw, x, y, [(-half + 1, -2), (half - 1, -2), (half, 2), (half - 2, 4),
                       (2, 6), (0, 3), (-3, 5), (-half + 1, 4), (-half, 2)], TEAL)
    shape(draw, x, y, [(-half + 2, 1), (-half + 4, 1), (-half + 2, 4),
                       (-half + 1, 4)], TEAL_LIGHT)
    shape(draw, x, y, [(2, 0), (half - 1, 1), (half - 2, 4), (2, 6), (1, 3)], TEAL_DARK)
    line(draw, [(x - half, y), (x + half - 1, y)], OAK_DARK, 3)
    line(draw, [(x - half + 1, y - 1), (x + half - 1, y - 1)], OAK_LIGHT)
    if facing != "north":
        clasp = x + (3 if facing == "east" else -3 if facing == "west" else 0)
        draw.rectangle((clasp - 2, y - 2, clasp + 2, y + 1), fill=BRASS_DARK)
        line(draw, [(clasp - 1, y - 1), (clasp + 1, y - 1)], BRASS_LIGHT)


def cage(draw, center, facing):
    x, y = center
    profile = facing in ("east", "west")
    sign = -1 if facing == "west" else 1
    if profile:
        def projection(px, py):
            return x + px * sign, y + py

        poly(draw, [projection(*p) for p in [(-5, -3), (3, -3), (8, 0), (8, 5),
                                             (4, 12), (-3, 12), (-7, 8), (-8, 1)]], INK)
        poly(draw, [projection(*p) for p in [(-5, -2), (3, -2), (6, 1), (6, 5),
                                             (3, 10), (-3, 11), (-6, 7), (-7, 2)]], HOLLOW)
        for row in (0, 4, 8):
            line(draw, [projection(-5, row), projection(-1, row + 3),
                        projection(3, row + 3), projection(6 - (row > 0), row + 1)], BONE_SHADE, 2)
            line(draw, [projection(-4, row), projection(-1, row + 2), projection(2, row + 2)], BONE_LIGHT)
        line(draw, [projection(-6, 1), projection(-5, 8), projection(-3, 12)], BONE_DARK, 2)
        poly(draw, [projection(*p) for p in [(-7, -3), (5, -3), (5, 0), (0, 3),
                                             (-4, 2), (-8, 5), (-8, 0)]], TEAL_DARK)
        line(draw, [projection(-7, -2), projection(-3, -3), projection(3, -2)], TEAL_LIGHT, 2)
        return
    shape(draw, x, y, [(-11, -2), (-6, -5), (5, -5), (11, -2), (10, 5),
                       (8, 9), (5, 12), (-5, 12), (-8, 9), (-10, 5)], INK)
    shape(draw, x, y, [(-9, -1), (-5, -4), (5, -4), (9, -1), (8, 5),
                       (6, 9), (3, 11), (-4, 11), (-7, 8), (-9, 4)], HOLLOW)
    for row, width in ((0, 9), (4, 8), (8, 6)):
        line(draw, [(x - width, y + row), (x - width + 2, y + row + 2),
                    (x - 2, y + row + 3), (x + 2, y + row + 3),
                    (x + width - 2, y + row + 2), (x + width, y + row)], BONE_SHADE, 2)
        line(draw, [(x - width + 1, y + row), (x - width + 3, y + row + 1),
                    (x - 2, y + row + 2)], BONE_LIGHT)
    if facing == "north":
        line(draw, [(x, y - 4), (x - 1, y + 4), (x, y + 11)], BONE_DARK, 3)
        for row in (-2, 1, 4, 7, 10):
            draw.point((x, y + row), fill=BONE_LIGHT)
    else:
        line(draw, [(x, y - 3), (x, y + 8), (x - 1, y + 10)], BONE, 2)
        line(draw, [(x - 7, y - 2), (x - 3, y - 3), (x - 1, y - 1)], BONE_LIGHT, 2)
    shape(draw, x, y, [(-10, -4), (-4, -5), (5, -5), (10, -3), (10, 1),
                       (5, 2), (1, -1), (-4, 0), (-8, 3), (-10, 2)], TEAL_DARK)
    line(draw, [(x - 8, y - 3), (x - 3, y - 4), (x + 3, y - 4), (x + 8, y - 2)], TEAL_LIGHT)


def boot(draw, foot, facing):
    x, y = foot
    toe = 3 if facing == "east" else -3 if facing == "west" else 0
    shape(draw, x, y, [(-4, -3), (3, -3), (4, -1), (5 + max(toe, 0), 0),
                       (5 + max(toe, 0), 3), (-4 + min(toe, 0), 3), (-5 + min(toe, 0), 1)], INK)
    shape(draw, x, y, [(-3, -2), (2, -2), (3, 0), (4 + max(toe, 0), 1),
                       (3 + max(toe, 0), 2), (-3 + min(toe, 0), 2), (-4 + min(toe, 0), 0)], STEEL_DARK)
    line(draw, [at(foot, -3, -2), at(foot, 2, -2)], STEEL_LIGHT)
    if facing != "north":
        shape(draw, x, y, [(-2 + min(toe, 0), -1), (2 + max(toe, 0), -1),
                           (3 + max(toe, 0), 0), (2 + max(toe, 0), 1), (-3 + min(toe, 0), 1)], STEEL)
        line(draw, [at(foot, min(toe, 0) - 2, 0), at(foot, max(toe, 0) + 1, 0)], STEEL_LIGHT)


def leg(draw, hip, knee, foot, facing):
    bone(draw, hip, knee)
    bone(draw, knee, at(foot, 0, -2), 1.7)
    boot(draw, foot, facing)


def quiver(draw, chest, facing):
    x, y = chest
    side = 1 if facing in ("north", "west") else -1
    center = x + 8 * side
    shape(draw, center, y, [(-3, -8), (3, -8), (4, 6), (1, 10), (-3, 9), (-4, 1)], INK)
    shape(draw, center, y, [(-2, -7), (2, -7), (3, 6), (0, 9), (-2, 8)], OAK)
    line(draw, [(center - 2, y - 5), (center + 2, y - 5)], OAK_LIGHT, 2)
    for offset, length in ((-2, 6), (0, 8), (2, 6)):
        line(draw, [(center + offset, y - 7), (center + offset - side, y - 7 - length)], OAK_LIGHT)
        line(draw, [(center + offset - side, y - 9 - length), (center + offset - side, y - 6 - length)], BONE_LIGHT, 2)


def hand(draw, wrist, elbow, enclosed=True):
    # Align the silhouette of the palm with the forearm. Fingers close over the grip.
    angle = math.atan2(wrist[1] - elbow[1], wrist[0] - elbow[0])
    px, py = math.cos(angle), math.sin(angle)

    def finger(forward, side):
        return wrist[0] + forward * px - side * py, wrist[1] + forward * py + side * px

    poly(draw, [finger(-3, -2), finger(0, -3), finger(3, -2), finger(4, 0),
                finger(2, 3), finger(-1, 3), finger(-3, 1)], INK)
    poly(draw, [finger(-2, -1), finger(0, -2), finger(2, -1), finger(3, 0),
                finger(1, 2), finger(-1, 2), finger(-2, 1)], BONE)
    line(draw, [finger(-1, -1), finger(1, -1)], BONE_LIGHT)
    if enclosed:
        line(draw, [finger(2, 0), finger(1, 2)], BONE_DARK)


# Each key contains an elbow, a grip, and the blade direction, in screen space
# relative to the right shoulder. The body is never mirrored onto the sword arm.
WARRIOR_SWING = {
    "south": (
        (-4, 5, -7, 10, 135), (-5, 4, -11, 6, 169), (-6, 1, -14, -1, 203),
        (-5, -4, -10, -8, 222), (2, 7, 9, 15, 82), (4, 5, 16, 10, 33),
        (3, 5, 12, 9, 12), (-4, 6, -6, 11, 120),
    ),
    "north": (
        (4, 5, 7, 10, 36), (6, 5, 12, 7, 14), (5, 3, 13, 2, -15),
        (5, -1, 11, -6, -41), (-2, -5, -8, -11, -104), (-3, -4, -13, -9, -145),
        (-3, 1, -11, -2, -170), (4, 5, 8, 7, 19),
    ),
    "east": (
        (-4, 5, 5, 11, 56), (-5, 4, 2, 8, 68), (-6, 0, -9, 1, 226),
        (-6, -4, -7, -10, 244), (5, 2, 17, 4, 4), (7, 5, 16, 10, 38),
        (1, 7, 9, 14, 61), (-3, 5, 5, 10, 51),
    ),
    "west": (
        (4, 5, -4, 9, 123), (5, 5, -2, 7, 98), (5, 0, 9, 2, -34),
        (6, -4, 8, -9, -59), (-5, 1, -17, 4, 177), (-7, 5, -16, 10, 145),
        (-2, 7, -10, 13, 121), (3, 5, -5, 9, 129),
    ),
}


def warrior_pose(facing, action, frame, right, left):
    ready = {
        "south": (-4, 6, -6, 10, 143, 3, 4, 3, 9),
        "north": (3, 6, 6, 9, 41, -3, 3, -3, 7),
        "east": (-4, 6, 5, 10, 20, 1, 4, 7, 7),
        "west": (3, 6, -5, 9, 165, -2, 4, -7, 7),
    }[facing]
    rex, rey, rhx, rhy, angle, lex, ley, lhx, lhy = ready
    extent = 18
    if action == "guard":
        # Raise the shield into the incoming lane while keeping the sword hand
        # low and close to the body.  The three cels show a quick lift, brace,
        # and settle instead of a static shield pasted onto the idle pose.
        height = (7, 4, 5)[frame]
        poses = {
            "south": (1, 4, 2, 9, 115, -2, 4, -4, height),
            "north": (-1, 3, -3, 8, 63, -4, 4, -5, height - 2),
            "east": (-3, 3, -4, 7, 120, 4, 4, 9, height - 3),
            "west": (3, 3, 4, 7, 59, -4, 4, -9, height - 3),
        }
        rex, rey, rhx, rhy, angle, lex, ley, lhx, lhy = poses[facing]
        extent = 17
    elif action == "attack":
        rex, rey, rhx, rhy, angle = WARRIOR_SWING[facing][frame]
        if frame == 4:
            lhy -= 3
        extent = (18, 19, 20, 21, 24, 23, 22, 19)[frame]
    elif action == "charge":
        drive = (0, -2, 1, 4, 4, 2)[frame]
        if facing in ("west", "east"):
            sign = -1 if facing == "west" else 1
            lhx, lhy = (7 + drive) * sign, 4
            rhx, rhy = -3 * sign, 9
            angle = 36 if sign == -1 else 144
        else:
            lhy = 8 + drive * (1 if facing == "south" else -1)
            rhy += 3
    elif action == "hit":
        rhy -= 3 if frame == 0 else 1
        lhy -= 2
        angle += 15

    return (at(right, rex, rey), at(right, rhx, rhy),
            at(left, lex, ley), at(left, lhx, lhy), angle, extent)


def torso_position(facing, action, frame):
    x, y = 64, 66
    if action == "idle":
        y += (0, 0, -1, 0)[frame]
    elif action == "walk":
        y += (0, -1, 0, -1)[frame]
    elif action == "attack":
        step = (0, -1, -2, -1, 2, 1, 0, 0)[frame]
        if facing in ("east", "west"):
            x += step * (1 if facing == "east" else -1)
        else:
            y += step * (1 if facing == "south" else -1)
    elif action == "charge":
        y += (0, 2, 2, 2, 2, 1)[frame]
    elif action == "hit":
        x += -2 if facing != "west" else 2
        y += 1 if frame == 0 else 0
    elif action == "death":
        x += frame * 3
        y += frame * 8
    elif action == "guard":
        y += (0, -1, 0)[frame]
    return x, y


def leg_pose(facing, action, frame, hips):
    profile = facing in ("east", "west")
    sign = -1 if facing == "west" else 1
    stride = (0, 3, 0, -3)[frame] if action == "walk" else 0
    feet = []
    for side in (-1, 1):
        if profile:
            x = 64 + side * 3 * sign + side * stride * sign
            y = FOOT - 4 - (side < 0) - max(0, side * stride // 2)
        else:
            x = 64 + side * (6 + (2 if action == "charge" else 0))
            y = FOOT - 4 - max(0, side * stride)
        if action == "attack" and side == (1 if facing in ("east", "south") else -1):
            step = (0, 0, -1, -1, 2, 2, 1, 0)[frame]
            if profile:
                x += step * sign
            else:
                y += step * (1 if facing == "south" else -1)
        if action == "death":
            x += side * 3 * frame
        hip = at(hips, side * (3 if profile else 4), 2)
        knee = ((x * 2 + hip[0]) // 3, (y + hip[1]) // 2 - (1 if profile else 0))
        feet.append((hip, knee, (x, y)))
    return feet


def collapsed(canvas, draw, heads, facing, frame):
    # A separate grounded pose. Recognizable pieces settle into one silhouette.
    x = 64 + frame
    y = 90
    bone(draw, (x - 19, y), (x - 13, y - 1), 1.6)
    bone(draw, (x + 2, y + 1), (x + 11, y - 3), 1.6)
    shape(draw, x, y, [(-11, -3), (1, -2), (5, 3), (3, 5), (-14, 4), (-15, 1)], INK)
    line(draw, [(x - 12, y), (x - 5, y), (x, y + 2), (x + 2, y + 2)], TEAL, 3)
    quiver(draw, (x - 13, y - 8), "east")
    direction = "east" if facing != "west" else "west"
    index = HEAD_DIRECTIONS.index(direction)
    cel = heads.crop((index * 28, 0, index * 28 + 28, 22))
    cel = cel.transpose(Image.Transpose.ROTATE_270)
    cel = cel.crop(cel.getbbox())
    canvas.alpha_composite(cel, (x + 2 + frame, FOOT - cel.height - 1))


def shoulder_positions(center, facing):
    shoulders = {
        "south": ((-9, 0), (9, 0)),
        "north": ((9, -1), (-9, -1)),
        "east": ((-2, 1), (3, -1)),
        "west": ((-3, -1), (2, 1)),
    }[facing]
    return tuple(at(center, *point) for point in shoulders)


def paint_archer(facing, action, frame, source):
    canvas = Image.new("RGBA", (CELL, CELL))
    draw = ImageDraw.Draw(canvas)
    if action == "death" and frame >= 2:
        collapsed(canvas, draw, source, facing, frame)
        return canvas

    center = torso_position(facing, action, frame)
    pelvis = at(center, 0, 13 - (2 if action == "death" else 0))
    for hip, knee, foot in leg_pose(facing, action, frame, pelvis):
        leg(draw, hip, knee, foot, facing)

    right, left = shoulder_positions(center, facing)
    re, rh, le, lh = archer_pose(facing, action, frame, right, left)
    quiver(draw, center, facing)
    near_left = facing in ("west", "south")
    far, near = ((right, re, rh), (left, le, lh)) if near_left else ((left, le, lh), (right, re, rh))
    bone(draw, far[0], far[1])
    bone(draw, far[1], far[2], 1.7)
    cage(draw, center, facing)
    garment(draw, pelvis, facing)
    if facing == "north":
        quiver(draw, center, facing)
    else:
        slope = 1 if facing == "west" else -1
        strap = [at(center, 6 * slope, 0), at(center, 2 * slope, 5), at(pelvis, -5 * slope, -1)]
        line(draw, strap, INK, 3)
        line(draw, strap, OAK)
        draw.point(at(center, 2 * slope, 5), fill=OAK_LIGHT)
    bone(draw, near[0], near[1])
    bone(draw, near[1], near[2], 1.7)
    head(canvas, source, center, facing)
    draw_archer_weapon(canvas, facing, action, frame, lh, rh)
    hand(draw, lh, le)
    hand(draw, rh, re, action == "attack" and frame < 2)
    return canvas


def build(asset):
    specs = ACTIONS[asset]
    if asset == "skeleton_warrior":
        with Image.open(PIXEL_SOURCE / "warrior_turnaround.png") as artwork:
            build_warrior(artwork.convert("RGBA"), specs, DIRECTIONS, DESTINATION, CELL, FOOT,
                          torso_position, warrior_pose)
        return
    with Image.open(PIXEL_SOURCE / "archer_heads.png") as source:
        artwork = source.convert("RGBA")
    sheet = Image.new("RGBA", (max(specs.values()) * CELL, len(specs) * len(DIRECTIONS) * CELL))
    for action_index, (action, frames) in enumerate(specs.items()):
        for direction_index, facing in enumerate(DIRECTIONS):
            for frame in range(frames):
                cel = paint_archer(facing, action, frame, artwork)
                row = action_index * len(DIRECTIONS) + direction_index
                sheet.alpha_composite(cel, (frame * CELL, row * CELL))
    sheet.save(DESTINATION / f"{asset}_actions.png", optimize=True)


def write_archer_release_points():
    points = {}
    for facing in DIRECTIONS:
        center = torso_position(facing, "attack", 2)
        right, left = shoulder_positions(center, facing)
        _, _, _, grip = archer_pose(facing, "attack", 2, right, left)
        points[facing] = list(bow_release_point(facing, grip))
    path = DESTINATION / "manifest.json"
    manifest = json.loads(path.read_text())
    archer = next(entry for entry in manifest["assets"] if entry["id"] == "skeleton_archer")
    if archer.get("projectile_release_px") != points:
        archer["projectile_release_px"] = points
        path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n")


if __name__ == "__main__":
    for asset in ACTIONS:
        build(asset)
    write_archer_release_points()
