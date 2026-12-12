"""Pose-fitted LPC shield artwork.

The compositor uses the same 128px LPC cells and pose measurements as the body
packer, but keeps these small accessories separate from clothing modules.
"""
from __future__ import annotations

from collections import Counter
from math import hypot
from PIL import Image, ImageChops, ImageDraw

SIZE = 128
TRANSPARENT = (0, 0, 0, 0)

# Colors sampled from the licensed LPC base palette, with restrained metal and
# cool shield tones chosen to sit beside the fitted teal/blue-gray clothing.
INK = (39, 25, 32, 255)
INK_SOFT = (54, 39, 46, 255)
STEEL_DARK = (77, 74, 93, 255)
STEEL = (132, 126, 127, 255)
STEEL_LIGHT = (174, 159, 154, 255)
STEEL_HI = (196, 181, 159, 255)
WOOD_DARK = (67, 42, 35, 255)
WOOD = (105, 67, 43, 255)
WOOD_LIGHT = (145, 99, 57, 255)
LEATHER = (93, 61, 44, 255)
GOLD_DARK = (115, 82, 50, 255)
GOLD = (145, 105, 58, 255)
GOLD_LIGHT = (174, 130, 73, 255)

SKIN = {
    (249, 213, 186), (228, 164, 124), (204, 134, 101),
    (250, 236, 231), (255, 255, 255),
}


def _blank() -> Image.Image:
    return Image.new("RGBA", (SIZE, SIZE), TRANSPARENT)


def _pose_axes(info: dict) -> tuple[tuple[float, float], tuple[float, float]]:
    spine = info.get("spine", (0.0, 1.0))
    length = max(0.001, hypot(float(spine[0]), float(spine[1])))
    down = (float(spine[0]) / length, float(spine[1]) / length)
    perp = info.get("perp", (-down[1], down[0]))
    plen = max(0.001, hypot(float(perp[0]), float(perp[1])))
    outward_axis = (float(perp[0]) / plen, float(perp[1]) / plen)
    return down, outward_axis


def _hand_side(direction, hands):
    # The LPC positive perpendicular points to screen-left.  South-facing
    # characters therefore hold their off hand on screen-right; north-facing
    # characters hold it on screen-left.  Profile cels expose the near west
    # arm and far east arm respectively.
    desired = -1 if direction in ("down", "left") else 1
    if desired in hands or not hands:
        return desired
    return min(hands, key=lambda side: abs(side - desired))


def _skin_components(body_cell: Image.Image, skin_colors) -> list[set[tuple[int, int]]]:
    pixels = body_cell.load()
    width, height = body_cell.size
    active = bytearray(width * height)
    for y in range(height):
        for x in range(width):
            rgba = pixels[x, y]
            if rgba[3] and rgba[:3] in skin_colors:
                active[y * width + x] = 1
    seen = bytearray(width * height)
    components: list[set[tuple[int, int]]] = []
    for start, is_active in enumerate(active):
        if not is_active or seen[start]:
            continue
        stack = [start]
        seen[start] = 1
        points: set[tuple[int, int]] = set()
        while stack:
            index = stack.pop()
            x, y = index % width, index // width
            points.add((x, y))
            for yy in range(max(0, y - 1), min(height, y + 2)):
                for xx in range(max(0, x - 1), min(width, x + 2)):
                    neighbor = yy * width + xx
                    if active[neighbor] and not seen[neighbor]:
                        seen[neighbor] = 1
                        stack.append(neighbor)
        if len(points) >= 2:
            components.append(points)
    return sorted(components, key=len, reverse=True)


def _hand_skin_pixels(body_cell: Image.Image, target: tuple[float, float], skin_colors=SKIN) -> set[tuple[int, int]]:
    """Return the local wrist/hand skin component so it can occlude a shield."""
    components: list[tuple[float, set[tuple[int, int]]]] = []
    for points in _skin_components(body_cell, skin_colors)[1:]:
        cx = sum(x for x, _ in points) / len(points)
        cy = sum(y for _, y in points) / len(points)
        if cy < target[1] - 11:
            continue
        components.append((hypot(cx - target[0], cy - target[1]), points))
    return min(components, key=lambda item: item[0])[1] if components else set()


def _erase_points(layer: Image.Image, points: set[tuple[int, int]]) -> None:
    alpha = layer.getchannel("A")
    alpha_pixels = alpha.load()
    for x, y in points:
        alpha_pixels[x, y] = 0
    layer.putalpha(alpha)


def _skin_tone(rgb: tuple[int, int, int]) -> bool:
    r, g, b = rgb
    return rgb in SKIN or (r > g > b and r - b > 24 and 45 <= g <= 210)


def _draw_basis_point(draw: ImageDraw.ImageDraw, point: tuple[float, float],
                      outward: tuple[float, float], down: tuple[float, float],
                      u: float, v: float, color: tuple[int, int, int, int]) -> None:
    x = round(point[0] + outward[0] * u + down[0] * v)
    y = round(point[1] + outward[1] * u + down[1] * v)
    if 0 <= x < SIZE and 0 <= y < SIZE:
        draw.point((x, y), fill=color)


def _draw_basis_polygon(draw: ImageDraw.ImageDraw, point: tuple[float, float],
                        outward: tuple[float, float], down: tuple[float, float],
                        coords: list[tuple[float, float]], color: tuple[int, int, int, int]) -> None:
    mapped = []
    for u, v in coords:
        x = round(point[0] + outward[0] * u + down[0] * v)
        y = round(point[1] + outward[1] * u + down[1] * v)
        mapped.append((x, y))
    draw.polygon(mapped, fill=color)


def _shield_anchor(direction: str, body_cell: Image.Image, info: dict):
    hands = info.get("hands", {})
    side = _hand_side(direction, hands)
    hand = hands.get(side)
    if hand is None:
        return (None, (0.0, 1.0), (1.0, 0.0), set())

    down, perp = _pose_axes(info)
    outward = (perp[0] * side, perp[1] * side)
    anchor = (hand[0] + outward[0] * 2.0 - down[0] * 2.0,
              hand[1] + outward[1] * 2.0 - down[1] * 2.0)
    return anchor, down, outward, _hand_skin_pixels(body_cell, hand)


# Off-hand landmarks relative to the measured torso in the 128px body cel.
# Profile wrists reach into the threat direction, across the body's front.
GUARD_LANDMARKS = {
    "down": ((9, -4), (11, 6), (7, 4), (7, 5)),
    "left": ((5, -4), (4, 5), (-9, 2), (-12, 1)),
    "right": ((-5, -4), (-3, 4), (9, 2), (12, 1)),
    "up": ((-9, -4), (-12, 1), (-7, -4), (-9, -5)),
}


def guard_landmarks(info, direction):
    tx, ty = info["torso"]
    return tuple((tx + x, ty + y) for x, y in GUARD_LANDMARKS[direction])


def _shield_back(anchor, outward, down, direction) -> Image.Image:
    """Wooden reverse and strapped grip, placed on the under-body plane."""
    layer = _blank()
    draw = ImageDraw.Draw(layer)
    if direction in ("left", "right"):
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-2, -8), (2, -7), (2, -3), (1, 4), (-1, 7), (-2, 4), (-3, -3)], INK)
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-1, -7), (1, -6), (1, 3), (0, 5), (-1, 3), (-2, -3)], WOOD_DARK)
        _draw_basis_point(draw, anchor, outward, down, 0, -5, STEEL_DARK)
    else:
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-7, -8), (-3, -10), (3, -10), (7, -7), (8, -2), (7, 5), (3, 9), (0, 10), (-4, 8), (-8, 4), (-8, -3)], INK)
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-6, -7), (-3, -8), (3, -8), (6, -5), (7, -1), (6, 4), (2, 8), (0, 8), (-4, 6), (-7, 3), (-7, -3)], WOOD)
        for u, v in [(-5, -4), (-3, -2), (-1, 0), (1, 2), (3, 4), (5, 5)]:
            _draw_basis_point(draw, anchor, outward, down, u, v, WOOD_DARK)
        for u, v in [(-4, -5), (-2, -3), (0, -1), (2, 1), (4, 3)]:
            _draw_basis_point(draw, anchor, outward, down, u, v, LEATHER)
        _draw_basis_point(draw, anchor, outward, down, 0, -1, STEEL_DARK)
    return layer


def _shield_face(anchor, outward, down, direction) -> Image.Image:
    """Paint the visible face, or the correctly foreshortened profile edge."""
    layer = _blank()
    draw = ImageDraw.Draw(layer)
    if direction in ("left", "right"):
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-2, -8), (2, -8), (3, -5), (2, 4), (0, 8), (-2, 4), (-3, -4)], INK)
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-1, -7), (1, -6), (2, -4), (1, 4), (0, 6), (-1, 3), (-2, -4)], STEEL_DARK)
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-1, -5), (0, -4), (1, -3), (0, 3), (-1, 4), (-1, -2)], WOOD_LIGHT)
        _draw_basis_point(draw, anchor, outward, down, 1, -4, STEEL_LIGHT)
        _draw_basis_point(draw, anchor, outward, down, -1, 1, GOLD_DARK)
        return layer

    # LPC buckler: a compact, slightly tapered round shield with an iron rim.
    outline = [(-7, -7), (-4, -9), (3, -9), (7, -6), (8, -2), (7, 4), (4, 8), (0, 10), (-4, 8), (-7, 4), (-8, -2)]
    rim = [(-6, -6), (-3, -8), (3, -8), (6, -5), (7, -2), (6, 3), (3, 7), (0, 8), (-3, 6), (-6, 3), (-7, -2)]
    face = [(-4, -6), (-2, -7), (2, -7), (5, -4), (5, -1), (4, 3), (1, 6), (0, 7), (-3, 5), (-5, 2), (-6, -2)]
    draw.polygon([_basis_coord(anchor, outward, down, uv) for uv in outline], fill=INK)
    draw.polygon([_basis_coord(anchor, outward, down, uv) for uv in rim], fill=STEEL_DARK)
    draw.polygon([_basis_coord(anchor, outward, down, uv) for uv in face], fill=WOOD)
    # Three fitted boards and a brighter upper-left iron bevel make the wood and
    # metal read separately at native 128px LPC scale.
    for u, v in [(-3, -4), (-3, -2), (-2, 0), (-1, 2), (1, 4), (2, 4)]:
        _draw_basis_point(draw, anchor, outward, down, u, v, WOOD_DARK)
    for u, v in [(-4, -5), (-3, -6), (-1, -7), (1, -7)]:
        _draw_basis_point(draw, anchor, outward, down, u, v, STEEL_LIGHT)
    # Raised iron boss and four small rivets.
    for u, v, color in [(0, -2, INK), (0, -1, GOLD_DARK), (0, 0, STEEL_HI), (0, 1, GOLD), (0, 2, GOLD_DARK)]:
        _draw_basis_point(draw, anchor, outward, down, u, v, color)
    for u, v in [(-5, -3), (5, -3), (-4, 4), (4, 4)]:
        _draw_basis_point(draw, anchor, outward, down, u, v, STEEL)
    if direction == "up":
        # Rear-facing view: leather cross straps replace the boss and bright face.
        for u, v in [(-4, -5), (-2, -3), (0, -1), (2, 1), (4, 3)]:
            _draw_basis_point(draw, anchor, outward, down, u, v, LEATHER)
        for u, v in [(4, -5), (2, -3), (0, -1), (-2, 1), (-4, 3)]:
            _draw_basis_point(draw, anchor, outward, down, u, v, GOLD_DARK)
        _draw_basis_point(draw, anchor, outward, down, 0, -1, STEEL_DARK)
    return layer


def _basis_coord(point, outward, down, uv):
    u, v = uv
    return (round(point[0] + outward[0] * u + down[0] * v),
            round(point[1] + outward[1] * u + down[1] * v))


def _under_body_plane(anchor, outward, down, direction, body_cell):
    # East/right presents the far off-hand, so its steel edge belongs behind
    # the silhouette. Other directions show the backplate or grip beneath it.
    back = (_shield_face(anchor, outward, down, direction) if direction == "right"
            else _shield_back(anchor, outward, down, direction))
    back.putalpha(ImageChops.subtract(back.getchannel("A"), body_cell.getchannel("A")))
    return back


def carried_shield_layers(direction: str, body_cell: Image.Image, info: dict) -> tuple[Image.Image, Image.Image]:
    """Return (under-body reverse, over-body face) for one actual LPC cel."""
    anchor, down, outward, hand = _shield_anchor(direction, body_cell, info)
    if anchor is None:
        return _blank(), _blank()
    back = _under_body_plane(anchor, outward, down, direction, body_cell)
    front = _blank() if direction == "right" else _shield_face(anchor, outward, down, direction)
    if direction != "right":
        _erase_points(front, hand)
    return back, front


def guard_body_pose(body_cell: Image.Image, reference_cell: Image.Image, info: dict,
                    direction: str, raised: bool) -> tuple[Image.Image, Image.Image]:
    """Replace the old off-hand arm; return the body cel and clothing keep-mask."""
    result = body_cell.copy()
    keep = Image.new("L", body_cell.size, 255)
    if not raised:
        return result, keep
    hands = info.get("hands", {})
    side = _hand_side(direction, hands)
    hand = hands.get(side)
    if hand is None:
        return result, keep
    shoulder, elbow, wrist, _ = guard_landmarks(info, direction)
    torso = info["torso"]
    old_arm = _hand_skin_pixels(reference_cell, hand, SKIN | {(153, 66, 60)})
    if not old_arm:
        return result, keep

    removed = set(old_arm)
    ink_colors = {(39, 25, 32), (43, 28, 29), (49, 18, 16), (29, 19, 30)}
    for x, y in old_arm:
        for yy in range(max(0, y - 1), min(SIZE, y + 2)):
            for xx in range(max(0, x - 1), min(SIZE, x + 2)):
                px = reference_cell.getpixel((xx, yy))
                if px[3] and px[:3] in ink_colors:
                    removed.add((xx, yy))
    # Clothing uses the same precisely fitted region to clip the old glove and
    # any outer sleeve; the removed set already includes its outline pixels.
    mask_px = keep.load()
    for x, y in removed:
        mask_px[x, y] = 0

    # Restore the chest edge only where the old arm overlapped it. Exposed arm
    # pixels are erased so lowering the arm leaves no spare wrist or silhouette.
    body_px = result.load()
    for x, y in removed:
        chest = body_cell.getpixel((round(torso[0]), y))
        overlap = abs(x - torso[0]) <= (7 if direction in ("down", "up") else 5)
        body_px[x, y] = chest if overlap and chest[3] and chest[:3] not in SKIN else TRANSPARENT

    # Match the sleeve to fabric adjacent to the shoulder and the hand to the
    # source style's actual arm palette (Original, Ranger or Knight).
    shoulder_colors = []
    for yy in range(max(0, round(shoulder[1]) - 3), min(SIZE, round(shoulder[1]) + 4)):
        for xx in range(max(0, round(shoulder[0]) - 4), min(SIZE, round(shoulder[0]) + 5)):
            rgba = body_px[xx, yy]
            if rgba[3] and not _skin_tone(rgba[:3]) and rgba[:3] not in ink_colors:
                shoulder_colors.append(rgba)
    sleeve = Counter(shoulder_colors).most_common(1)[0][0] if shoulder_colors else (112, 67, 37, 255)
    sleeve_light = max(shoulder_colors, key=lambda c: sum(c[:3])) if shoulder_colors else (154, 111, 55, 255)
    sleeve_dark = min(shoulder_colors, key=lambda c: sum(c[:3])) if shoulder_colors else (75, 43, 19, 255)
    skin_colors = []
    for x, y in old_arm:
        rgba = body_cell.getpixel((x, y))
        r, g, b = rgba[:3]
        if rgba[3] and r > g > b and r - b > 24 and 45 <= g <= 210:
            skin_colors.append(rgba)
    skin = Counter(skin_colors).most_common(1)[0][0] if skin_colors else (249, 213, 186, 255)
    skin_hi = max(skin_colors, key=lambda c: sum(c[:3])) if skin_colors else (250, 236, 231, 255)
    skin_lo = min(skin_colors, key=lambda c: sum(c[:3])) if skin_colors else (204, 134, 101, 255)

    arm = Image.new("RGBA", body_cell.size)
    draw = ImageDraw.Draw(arm)
    points = [(round(x), round(y)) for x, y in (shoulder, elbow, wrist)]
    draw.line(points, fill=INK, width=6, joint="curve")
    draw.line(points[:2], fill=sleeve_dark, width=4)
    draw.line(points[:2], fill=sleeve, width=2)
    draw.line([(x - 1, y) for x, y in points[:2]], fill=sleeve_light, width=1)
    draw.line(points[1:], fill=skin_lo, width=4)
    draw.line(points[1:], fill=skin, width=2)
    draw.ellipse((round(wrist[0]) - 2, round(wrist[1]) - 2,
                  round(wrist[0]) + 2, round(wrist[1]) + 2), fill=INK)
    draw.ellipse((round(wrist[0]) - 1, round(wrist[1]) - 1,
                  round(wrist[0]) + 1, round(wrist[1]) + 1), fill=skin)
    draw.point((round(wrist[0]) - 1, round(wrist[1]) - 1), fill=skin_hi)
    draw.point((round(wrist[0]) + 1, round(wrist[1]) + 1), fill=skin_lo)
    if direction in ("right", "up"):
        arm.alpha_composite(result)
        result = arm
    else:
        result.alpha_composite(arm)
    return result, keep


def guard_shield_layers(direction: str, body_cell: Image.Image, info: dict,
                        raised: bool) -> tuple[Image.Image, Image.Image]:
    """Return (under-body reverse, foreground face) for the guard pose."""
    if not raised:
        return carried_shield_layers(direction, body_cell, info)
    _, _, _, anchor = guard_landmarks(info, direction)
    # Keep the face upright during guard; the body and weapons share the fixed camera.
    down, outward = (0, 1), (1, 0)
    back = _under_body_plane(anchor, outward, down, direction, body_cell)
    if direction in ("right", "up"):
        return back, _blank()
    front = _shield_face(anchor, outward, down, direction)
    return back, front


def guard_shield() -> Image.Image:
    """Tightly cropped buckler for actors using the detached fallback visual."""
    layer = Image.new("RGBA", (23, 26), TRANSPARENT)
    draw = ImageDraw.Draw(layer)
    outline = [(11, 0), (17, 2), (21, 6), (22, 12), (21, 17), (17, 22),
               (11, 25), (6, 23), (2, 19), (0, 13), (1, 7), (5, 2)]
    rim = [(11, 2), (16, 4), (19, 7), (20, 12), (19, 17), (16, 21),
           (11, 23), (6, 21), (3, 18), (2, 13), (3, 8), (6, 4)]
    face = [(11, 4), (15, 6), (17, 9), (18, 13), (17, 17), (14, 20),
            (11, 22), (7, 20), (5, 17), (4, 13), (5, 9), (7, 6)]
    draw.polygon(outline, fill=INK)
    draw.polygon(rim, fill=STEEL_DARK)
    draw.polygon(face, fill=WOOD)
    for point, color in [((7, 8), WOOD_LIGHT), ((8, 10), WOOD_DARK),
                         ((8, 13), WOOD_DARK), ((9, 16), WOOD_DARK),
                         ((12, 8), WOOD_LIGHT), ((13, 16), WOOD_DARK),
                         ((15, 18), WOOD_DARK), ((5, 10), STEEL_LIGHT),
                         ((6, 7), STEEL_LIGHT), ((11, 1), STEEL_LIGHT)]:
        draw.point(point, fill=color)
    draw.ellipse((9, 10, 13, 15), fill=INK)
    draw.ellipse((10, 11, 12, 14), fill=GOLD_DARK)
    draw.point((11, 12), fill=STEEL_HI)
    bbox = layer.getchannel("A").getbbox()
    return layer.crop(bbox) if bbox else layer
