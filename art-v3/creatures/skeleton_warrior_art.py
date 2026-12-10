"""Animate the four pixel-painted warrior views on a shared foot plane."""

import math
from dataclasses import dataclass

from PIL import Image, ImageDraw


# 64-pixel turnaround cells use the actor origin at (32, 58).
TURNAROUND_ORDER = ("south", "east", "west", "north")
ORIGIN = (32, 58)
COMBAT_MARGIN = 24
INK = "#272227"
SHADE = "#846350"
BONE = "#d7ba92"
LIGHT = "#f5e1bd"


@dataclass(frozen=True)
class View:
    right_shoulder: tuple[int, int]
    left_shoulder: tuple[int, int]
    torso: tuple[tuple[int, int], ...]
    # Side views contain one clean near leg; the far leg shares its painting.
    legs: tuple[tuple[int, int], ...]


VIEWS = {
    "south": View((25, 27), (38, 27),
                  ((11, 7), (44, 7), (44, 29), (38, 31), (36, 37), (36, 43),
                   (34, 45), (31, 45), (29, 42), (26, 43), (26, 39),
                   (26, 33), (26, 29), (24, 26)), ((23, 31), (32, 40))),
    "east": View((28, 27), (34, 26),
                 ((22, 7), (41, 7), (41, 24), (36, 27), (36, 36), (34, 39),
                  (35, 44), (26, 45), (26, 41), (29, 36), (30, 29), (26, 26), (25, 23)),
                 ((26, 40),)),
    "west": View((29, 28), (36, 27),
                 ((21, 7), (41, 7), (41, 29), (36, 32), (33, 36), (34, 42), (33, 46),
                  (29, 45), (28, 41), (30, 34), (27, 33), (25, 26), (22, 24)),
                 ((24, 38),)),
    "north": View((37, 27), (25, 27),
                  ((22, 7), (41, 7), (41, 26), (37, 29), (38, 34), (37, 37),
                   (39, 42), (35, 44), (32, 46), (29, 43), (26, 42), (26, 35),
                   (27, 30), (22, 28)), ((23, 32), (33, 42))),
}


def extract(source, points):
    mask = Image.new("L", source.size)
    ImageDraw.Draw(mask).polygon(points, fill=255)
    layer = Image.new("RGBA", source.size)
    layer.paste(source, mask=mask)
    return layer


def polygon(draw, center, points, color):
    x, y = center
    draw.polygon([(round(x + a), round(y + b)) for a, b in points], fill=color)


def stroke(draw, points, color, width=1):
    draw.line([(round(x), round(y)) for x, y in points], fill=color, width=width)


def add(a, b):
    return a[0] + b[0], a[1] + b[1]


def limb(draw, start, end, upper):
    """Give the thin shafts room for a shaded joint and a light edge."""
    dx, dy = end[0] - start[0], end[1] - start[1]
    length = max(1, math.hypot(dx, dy))
    nx, ny = dy / length, -dx / length
    if nx > 0 or (nx == 0 and ny > 0):
        nx, ny = -nx, -ny

    def edge(t, side):
        return dx * t + nx * side, dy * t + ny * side

    width = 2.2 if upper else 1.9
    polygon(draw, start,
            [edge(-.13, -1), edge(-.07, width), edge(.2, width + .5), edge(.36, width - .5),
             edge(.70, width - .8), edge(.92, width), edge(1.09, 1), edge(1.1, -1.4),
             edge(.91, -width), edge(.71, 1.1 - width), edge(.30, .4 - width), edge(.08, -width)], INK)
    polygon(draw, start,
            [edge(-.03, 0), edge(.13, width - .65), edge(.39, width - 1.35), edge(.74, width - 1.3),
             edge(.92, width - .65), edge(1.01, -.7), edge(.90, .7 - width), edge(.65, 1.2 - width),
             edge(.33, 1 - width), edge(.13, .5 - width)], SHADE)
    polygon(draw, start,
            [edge(.09, width - .8), edge(.44, width - 1.4), edge(.76, width - 1.1), edge(.93, .5),
             edge(.72, -.45), edge(.35, -.1), edge(.14, .35)], BONE)
    stroke(draw, [add(start, edge(.13, width - 1)), add(start, edge(.41, width - 1.25))], LIGHT)


def arm(draw, shoulder, elbow, grip):
    limb(draw, shoulder, elbow, True)
    limb(draw, elbow, grip, False)
    x, y = elbow
    draw.point((x - 1, y), fill=LIGHT)


def fist(draw, grip, elbow):
    dx, dy = grip[0] - elbow[0], grip[1] - elbow[1]
    length = max(1, math.hypot(dx, dy))

    def point(u, v):
        return (u * dx - v * dy) / length, (u * dy + v * dx) / length

    polygon(draw, grip, [point(-2, -2), point(1, -3), point(3, -2),
                         point(3, 2), point(0, 3), point(-2, 1)], INK)
    polygon(draw, grip, [point(-2, -1), point(0, -2), point(2, -1),
                         point(2, 1), point(0, 2), point(-2, 1)], SHADE)
    polygon(draw, grip, [point(-1, -1), point(1, -2), point(2, -1),
                         point(1, 1), point(0, 1), point(-2, 0)], BONE)
    stroke(draw, [add(grip, point(0, -1.5)), add(grip, point(1, -.5))], LIGHT)


def blade(draw, grip, angle, reach):
    angle = math.radians(angle)
    cosine, sine = math.cos(angle), math.sin(angle)

    def point(u, v):
        return u * cosine - v * sine, u * sine + v * cosine

    polygon(draw, grip, [point(3, -3), point(reach - 6, -3), point(reach, 0),
                         point(reach - 6, 3), point(3, 3)], INK)
    polygon(draw, grip, [point(5, -2), point(reach - 6, -2), point(reach - 1, 0),
                         point(reach - 6, 2), point(5, 2)], "#5b666e")
    polygon(draw, grip, [point(5, -2), point(reach - 6, -2), point(reach - 1, 0),
                         point(reach - 8, 0), point(5, 0)], "#8e9aa2")
    stroke(draw, [add(grip, point(6, -2)), add(grip, point(reach - 6, -2)),
                  add(grip, point(reach - 2, 0))], "#d0d7d7")
    stroke(draw, [add(grip, point(-7, 0)), add(grip, point(4, 0))], INK, 4)
    stroke(draw, [add(grip, point(-6, 0)), add(grip, point(4, 0))], "#846350", 2)
    polygon(draw, grip, [point(-8, -1), point(-7, -2), point(-5, -1),
                         point(-5, 1), point(-7, 2), point(-8, 1)], "#b78250")
    polygon(draw, grip, [point(2, -5), point(4, -6), point(6, -4), point(5, 4),
                         point(4, 6), point(2, 5)], INK)
    stroke(draw, [add(grip, point(4, -4)), add(grip, point(4, 4))], "#b78250", 2)
    stroke(draw, [add(grip, point(4, -4)), add(grip, point(4, -1))], "#ecc784")


def shield(draw, grip, facing):
    # The front planes are broader than the view from the weapon side.
    half = {"east": 4, "west": 6, "north": 5, "south": 6}[facing]
    polygon(draw, grip, [(-half, -7), (-1, -11), (half, -8), (half, 2), (half - 3, 7),
                          (0, 12), (-half + 3, 8), (-half, 3)], INK)
    polygon(draw, grip, [(-half + 1, -7), (-1, -10), (half - 1, -7), (half - 1, 2),
                          (half - 4, 7), (0, 10), (-half + 3, 7), (-half + 1, 2)], "#454c58")
    polygon(draw, grip, [(-half + 2, -6), (-1, -9), (half - 3, -6), (half - 3, 1),
                          (half - 5, 6), (0, 9), (-half + 4, 6), (-half + 2, 1)], "#554138")
    stroke(draw, [add(grip, (-half + 1, -6)), add(grip, (-1, -10)),
                  add(grip, (half - 2, -7))], "#afbcc0")
    stroke(draw, [add(grip, (-half + 1, -5)), add(grip, (-half + 1, 2)),
                  add(grip, (-half + 3, 6)), add(grip, (0, 10))], "#74808a")

    if facing == "north":
        for y in (-3, 3):
            stroke(draw, [add(grip, (3 - half, y)), add(grip, (half - 3, y + 1))], "#b39470", 2)
        return

    boards = ((0, -8, 7),) if half == 4 else ((-2, -6, 4), (1, -7, 6))
    for x, top, bottom in boards:
        stroke(draw, [add(grip, (x, top)), add(grip, (x, bottom))], "#6d4f3e")
        stroke(draw, [add(grip, (x + 1, top)), add(grip, (x + 1, top + 3))], "#846350")
    polygon(draw, grip, [(-3, 0), (-2, -2), (0, -3), (2, -2), (3, 0),
                         (2, 2), (0, 3), (-2, 2)], INK)
    polygon(draw, grip, [(-2, 0), (0, -2), (2, 0), (0, 2)], "#b78250")
    polygon(draw, grip, [(-2, -1), (0, -2), (1, -1), (0, 0)], "#ecc784")


def legs(source, view, stride, walk):
    layer = Image.new("RGBA", source.size)
    profile = len(view.legs) == 1
    for index, (start, stop) in enumerate(view.legs):
        dy = stride * (-1 if index else 1)
        foot = source.crop((start, 44, stop + 1, 58))
        if profile and walk:
            far = Image.new("RGBA", foot.size, "#342f37")
            far.putalpha(foot.getchannel("A").point(lambda a: a * 160 // 255))
            far = Image.alpha_composite(foot, far)
            layer.alpha_composite(far, (start - stride, 43 - max(0, -dy)))
        dx = stride if profile else 0
        layer.alpha_composite(foot, (start + dx, 44 - max(0, dy)))
    return layer


def draw_neutral(source, view, action, frame):
    if action == "idle" and frame != 2:
        return source

    walk = action == "walk"
    stride = (3, 1, -3, -1)[frame] if walk else 0
    body_lift = (-1, 0, -1, 0)[frame] if walk else -1
    layer = legs(source, view, stride, walk)
    layer.alpha_composite(source.crop((0, 0, source.width, 46)), (0, body_lift))
    return layer


def draw_fall(source, facing, frame, canvas, foot_y):
    side = 1 if facing == "east" else -1
    fall = source.crop(source.getbbox()).rotate(side * (12, 38, 74, 90)[frame],
                                                  Image.Resampling.NEAREST, expand=True)
    fall = fall.crop(fall.getbbox())
    x = canvas.width // 2 - fall.width // 2 - side * (0, 4, 8, 11)[frame]
    canvas.alpha_composite(fall, (x, foot_y - fall.height))
    return canvas


def draw_combat(source, view, facing, action, frame, center, pose):
    margin = COMBAT_MARGIN
    layer = Image.new("RGBA", (source.width + margin * 2, source.height + margin * 2))
    draw = ImageDraw.Draw(layer)
    layer.alpha_composite(legs(source, view, 0, False), (margin, margin))
    center = add(center, (margin, margin))
    right, left = add(view.right_shoulder, center), add(view.left_shoulder, center)
    re, rh, le, lh, angle, extent = pose(facing, action, frame, right, left)
    if facing == "east" and action == "attack" and frame in (2, 3):
        # The ready crop is centred over the ribs, so this bent backswing
        # needs one extra pixel of separation between forearm and skull.
        re, rh = add(re, (-1, 1)), add(rh, (-1, 1))

    sword_foreground = facing in ("south", "east") or (facing != "north" and frame == 4)
    shield_foreground = facing != "east" or action == "guard"
    if not sword_foreground:
        arm(draw, right, re, rh)
        blade(draw, rh, angle, extent)
        fist(draw, rh, re)
    if not shield_foreground:
        arm(draw, left, le, lh)
        shield(draw, lh, facing)
    layer.alpha_composite(extract(source, view.torso), center)

    if sword_foreground:
        arm(draw, right, re, rh)
        blade(draw, rh, angle, extent)
        fist(draw, rh, re)
    if shield_foreground:
        arm(draw, left, le, lh)
        shield(draw, lh, facing)

    # The painted pauldron sits over the shoulder that carries the shield.
    shoulder = {"south": ((37, 21), (44, 22), (45, 28), (42, 30), (37, 31), (35, 27)),
                "west": ((33, 22), (39, 23), (42, 26), (41, 30), (38, 31), (33, 29)),
                "north": ((21, 21), (27, 22), (30, 24), (27, 28), (25, 29), (21, 28))}
    if facing in shoulder:
        layer.alpha_composite(extract(source, shoulder[facing]), center)
    return layer


def paint_warrior(source, facing, action, frame, canvas, foot_y, torso_position, warrior_pose):
    x = TURNAROUND_ORDER.index(facing) * 64
    cel = source.crop((x, 0, x + 64, 64))
    if action == "death":
        return draw_fall(cel, facing, frame, canvas, foot_y)

    view = VIEWS[facing]
    origin = (canvas.width // 2 - ORIGIN[0], foot_y - ORIGIN[1])
    if action in ("idle", "walk"):
        layer = draw_neutral(cel, view, action, frame)
    else:
        x, y = torso_position(facing, action, frame)
        layer = draw_combat(cel, view, facing, action, frame, (x - 64, y - 66), warrior_pose)
        origin = add(origin, (-COMBAT_MARGIN, -COMBAT_MARGIN))
    canvas.alpha_composite(layer, origin)
    return canvas
