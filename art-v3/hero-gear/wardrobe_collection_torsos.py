"""Pixel-crisp bespoke LPC torso layers for the first wearable collection.

The art is drawn in the hero's 128px cel coordinates.  It follows the original
garment pixels, body axis and articulation on every action/direction; no
character is flattened or replaced.  All accents remain inside the grounded
body bounds so the shared composer can layer them with hair, hands and weapons.
"""
from PIL import Image, ImageDraw

_BASE = {(75, 43, 19), (112, 67, 37), (117, 80, 45)}
_SETS = {
    "chest_ridgewalker": {
        "cloth": ("#263b31", "#355044", "#496855", "#66836b", "#9aaa79"),
        "edge": ("#392a27", "#594033", "#76543a", "#a77a4c", "#cfaa68"),
        "metal": ("#31383a", "#52605b", "#778174", "#a2a58a", "#d2c48e"),
    },
    "chest_forgeguard": {
        "cloth": ("#30313b", "#424653", "#596476", "#788b99", "#b5c2c3"),
        "edge": ("#39262c", "#64353a", "#914449", "#c16a4e", "#e4ac69"),
        "metal": ("#28313b", "#465462", "#687b88", "#9aadb2", "#d2d8cc"),
    },
    "chest_runekeeper": {
        "cloth": ("#28263e", "#393652", "#514b70", "#706b91", "#a49bb2"),
        "edge": ("#4a3430", "#76523d", "#a2774b", "#c19a61", "#ead298"),
        "metal": ("#312d48", "#4c496b", "#6c6b8e", "#999ab0", "#d6d3c5"),
    },
}


def _point(info, u, v):
    """Map body-axis coordinates to pixels, matching the packer's torso axis."""
    cx, cy = info["torso"]
    sx, sy = info["spine"]
    px, py = info.get("perp", (-sy, sx))
    return round(cx + px * u + sx * v), round(cy + py * u + sy * v)


def collection_torso(name, direction, body, info, action, frame):
    """Return a transparent fitted garment cell, or ``None`` for an unknown ID."""
    palette = _SETS.get(name)
    if palette is None:
        return None
    if body is None or body.size != (128, 128):
        return None
    layer = Image.new("RGBA", body.size)
    px, out = body.load(), layer.load()
    x0, y0, x1, y1 = body.getbbox() or (0, 0, 0, 0)
    cx, cy = info["torso"]
    spine = info["spine"]
    # Existing clothing pixels define the exact tailored torso, preserving the
    # hero's hands, sleeves, belt, weapon grip and the source animation pose.
    points = []
    for y in range(max(y0, int(cy - 15)), min(y1, int(cy + 18))):
        for x in range(max(x0, int(cx - 15)), min(x1, int(cx + 16))):
            c = px[x, y]
            if c[3] and c[:3] in _BASE:
                points.append((x, y, c))
    if not points:
        return layer

    cloth, trim, metal = palette["cloth"], palette["edge"], palette["metal"]
    sign = -1 if direction == "left" else 1
    for x, y, original in points:
        rx, ry = x - cx, y - cy
        # Axis projections keep the pattern consistent on side and back poses.
        along = round(rx * spine[0] + ry * spine[1])
        across = round(rx * -spine[1] + ry * spine[0])
        a = abs(across)
        if name == "chest_ridgewalker":
            # Short moss mantle on one shoulder, diagonal leather harness, and
            # a small brass clasp make a readable traveler's silhouette.
            tone = 1 + (1 if (along + across) % 5 == 0 else 0)
            if along <= -2 and across * sign > 1 and a >= 2:
                tone = 2 + int((along + across) % 3 == 0)
                color = metal[min(4, tone)]
            elif across * sign == max(1, -along // 2) and along in range(-2, 5):
                color = trim[3 if (along + across) % 3 else 4]
            elif along >= 3 and (across + along) % 4 == 0:
                color = trim[1]
            else:
                color = cloth[min(4, max(0, tone))]
        elif name == "chest_forgeguard":
            # Segmented steel cuirass, compact raised shoulder cap and a red
            # under-tunic edge.  Bright bevels face the upper-left light.
            tone = 2 + int((across <= 0 and along <= 1) or (along + across) % 6 == 0)
            if along <= -2 and a >= 3:
                color = metal[4 if across <= 0 else 2]
            elif a >= 4 or along >= 4:
                color = metal[1]
            elif along == 0 and a <= 1:
                color = metal[4]
            elif along >= 3 and (across + 1) % 3 == 0:
                color = trim[2]
            else:
                color = metal[min(4, tone)]
            if along == -1 and a == 0:
                color = trim[4]  # small brass gorget rivet
        else:
            # Cream front panel, indigo mantle and gold edging; the lower rows
            # lengthen into a restrained split robe without covering the feet.
            if along <= -2 and a >= 3:
                color = cloth[1 if across > 0 else 3]
            elif a <= 1 and -1 <= along <= 3:
                color = ("#655f78", "#d8ceb1", "#f0e5c7", "#e6d9b8", "#c4b68e")[min(4, max(0, along + 1))]
            elif along >= 3 and (a in (2, 3) or (along + across) % 4 == 0):
                color = trim[3]
            elif (along - across) % 5 == 0 and along >= 0:
                color = trim[2]
            else:
                color = cloth[2 if across <= 0 else 1]
        out[x, y] = tuple(bytes.fromhex(color[1:])) + (255,)

    # Small, clean pixel emblem at the center of the chest; omitted from the
    # rear-facing pose where the belt/back folds should remain visible.
    if name == "chest_runekeeper" and direction == "down":
        for du, dv, color in ((0, -1, trim[4]), (0, 0, trim[3]), (-1, 1, trim[3]), (1, 1, trim[3])):
            x, y = _point(info, du, dv)
            if x0 <= x < x1 and y0 <= y < y1 and px[x, y][3] and px[x, y][:3] in _BASE:
                out[x, y] = tuple(bytes.fromhex(color[1:])) + (255,)
    return layer
