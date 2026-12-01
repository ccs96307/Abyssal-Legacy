"""Pose-fitted LPC shield artwork.

The compositor uses the same 128px LPC cells and pose measurements as the body
packer, but keeps these small accessories separate from clothing modules.
"""
from __future__ import annotations

from math import hypot
from PIL import Image, ImageDraw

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
TEAL_DARK = (48, 69, 71, 255)
TEAL = (70, 93, 93, 255)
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
    desired = -1 if direction == "right" else 1
    if desired in hands or not hands:
        return desired
    return min(hands, key=lambda side: abs(side - desired))


def _skin_components(body_cell: Image.Image) -> list[set[tuple[int, int]]]:
    pixels = body_cell.load()
    width, height = body_cell.size
    active = bytearray(width * height)
    for y in range(height):
        for x in range(width):
            rgba = pixels[x, y]
            if rgba[3] and rgba[:3] in SKIN:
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


def _hand_skin_pixels(body_cell: Image.Image, target: tuple[float, float]) -> set[tuple[int, int]]:
    """Return the local wrist/hand skin component so it can occlude a shield."""
    components: list[tuple[float, set[tuple[int, int]]]] = []
    for points in _skin_components(body_cell)[1:]:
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


def carried_shield(direction: str, body_cell: Image.Image, info: dict) -> Image.Image:
    hands = info.get("hands", {})
    side = _hand_side(direction, hands)
    hand = hands.get(side)
    if hand is None:
        return _blank()

    down, perp = _pose_axes(info)
    outward = (perp[0] * side, perp[1] * side)
    torso = info.get("torso", (hand[0], hand[1] - 8))
    # Find the arm's shoulder end from the measured torso axis. The shield rests
    # beside the hand and shifts toward the shoulder just enough to overlap its wrist.
    shoulder = (torso[0] + perp[0] * side * 8.0 - down[0] * 3.0,
                torso[1] + perp[1] * side * 8.0 - down[1] * 3.0)
    arm = (hand[0] - shoulder[0], hand[1] - shoulder[1])
    arm_len = max(0.001, hypot(*arm))
    anchor = (hand[0] - arm[0] / arm_len * 1.2 + outward[0] * 4.0,
              hand[1] - arm[1] / arm_len * 1.2 + outward[1] * 4.0)

    layer = _blank()
    draw = ImageDraw.Draw(layer)
    if direction in ("left", "right"):
        # Edge-on side view: a thin steel rim and wrapped grip, rather than the
        # face-on upright badge copied into a profile.
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-1.5, -6), (1.5, -6), (2.0, -3), (1.5, 4), (0, 7), (-1.5, 4), (-2.0, -3)], INK)
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-0.5, -5), (1.0, -4), (1.0, 3), (0, 5), (-0.5, 3)], STEEL_DARK)
        _draw_basis_point(draw, anchor, outward, down, 0.8, -3, STEEL_LIGHT)
        _draw_basis_point(draw, anchor, outward, down, -1.2, 0, LEATHER)
        _draw_basis_point(draw, anchor, outward, down, 1.0, 1, GOLD_DARK)
    elif direction == "up":
        # From behind, the buckler reads as a dark backplate with crossing straps;
        # no bright face boss leaks through the rear view.
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-3, -6), (3, -6), (5, -4), (4, 3), (0, 7), (-4, 3), (-5, -4)], INK)
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-2, -5), (2, -5), (4, -3), (3, 2), (0, 5), (-3, 2), (-4, -3)], STEEL_DARK)
        for u, v in [(-2, -3), (-1, -2), (0, -1), (1, 0), (2, 1)]:
            _draw_basis_point(draw, anchor, outward, down, u, v, LEATHER)
        for u, v in [(2, -3), (1, -2), (0, -1), (-1, 0), (-2, 1)]:
            _draw_basis_point(draw, anchor, outward, down, u, v, GOLD_DARK)
        _draw_basis_point(draw, anchor, outward, down, 0, 0, INK_SOFT)
    else:
        # Front view: faceted rim, cool steel face and small restrained boss.
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-3, -6), (3, -6), (5, -4), (4, 3), (0, 7), (-4, 3), (-5, -4)], INK)
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-2, -5), (2, -5), (4, -3), (3, 2), (0, 5), (-3, 2), (-4, -3)], STEEL_DARK)
        _draw_basis_polygon(draw, anchor, outward, down,
            [(-1, -4), (1, -4), (2, -2), (1, 2), (0, 3), (-1, 2), (-2, -2)], TEAL)
        for u, v in [(-2, -4), (-1, -5), (0, -5)]:
            _draw_basis_point(draw, anchor, outward, down, u, v, STEEL_LIGHT)
        _draw_basis_point(draw, anchor, outward, down, 0, -1, GOLD_DARK)
        _draw_basis_point(draw, anchor, outward, down, 0, 0, GOLD)
        _draw_basis_point(draw, anchor, outward, down, 0, 1, GOLD_DARK)

    # The measured hand skin is the foremost layer: let it cover the inner shield
    # edge so the wrist appears to hold the strapped grip, not float above it.
    _erase_points(layer, _hand_skin_pixels(body_cell, hand))
    return layer


def guard_shield() -> Image.Image:
    """Return a tightly cropped, round-crested guard buckler texture."""
    layer = _blank()
    draw = ImageDraw.Draw(layer)
    outline = [(64, 54), (70, 56), (74, 61), (75, 67), (72, 73),
               (68, 77), (64, 79), (60, 77), (56, 73), (53, 67),
               (54, 61), (58, 56)]
    face = [(64, 56), (69, 58), (72, 62), (73, 67), (70, 72),
            (67, 75), (64, 77), (61, 75), (58, 72), (56, 67),
            (57, 62), (60, 58)]
    inner = [(64, 59), (68, 61), (70, 64), (70, 68),
             (67, 72), (64, 74), (61, 72), (58, 68),
             (58, 64), (60, 61)]
    draw.polygon(outline, fill=INK)
    draw.polygon(face, fill=STEEL_DARK)
    draw.polygon(inner, fill=TEAL_DARK)
    draw.line([(58, 62), (60, 59), (64, 57), (68, 59)], fill=STEEL_LIGHT, width=1)
    draw.line([(57, 66), (59, 63), (61, 62)], fill=STEEL, width=1)
    draw.line([(71, 65), (70, 69), (67, 73)], fill=INK_SOFT, width=1)
    # A compact circlet crest sits proud of the face without turning into a badge.
    draw.ellipse((61, 62, 67, 68), fill=INK)
    draw.ellipse((62, 63, 66, 67), fill=GOLD_DARK)
    draw.ellipse((63, 64, 65, 66), fill=STEEL_LIGHT)
    draw.point((64, 65), fill=GOLD_LIGHT)
    bbox = layer.getchannel("A").getbbox()
    return layer.crop(bbox) if bbox else layer
