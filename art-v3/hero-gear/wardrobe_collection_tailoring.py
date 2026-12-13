"""Silhouette details fitted in the same coordinates as the LPC torso."""
from PIL import Image, ImageDraw

from wardrobe_clothing import PANTS, SKIN, pixels_in_body


def tailoring(name, direction, body, info, action, frame, cuirass):
    color = Image.new("RGBA", body.size)
    ink = ImageDraw.Draw(color)
    cx, cy = info["torso"]
    rolling = action == "dodge" and frame not in (0, 10, 11)
    dx, dy = info["spine"] if rolling else (0, 1)
    profile = direction in ("left", "right")
    near = -1 if direction == "right" else 1

    def point(u, v):
        return round(cx + u * dy + v * dx), round(cy - u * dx + v * dy)

    def panel(coords, shade):
        ink.polygon([point(u, v) for u, v in coords], fill=shade)

    if name == "chest_forgeguard":
        # Mail sits under the plates. The exposed hands remain fitted by the
        # separate gauntlet layer, including when the off-hand changes pose.
        mail = ("#43262c", "#52313a", "#72414a", "#8b5356", "#a86765")
        for x, y, rgba in pixels_in_body(body):
            u = round((x - cx) * dy - (y - cy) * dx)
            v = round((x - cx) * dx + (y - cy) * dy)
            if -7 <= v <= 4 and 4 <= abs(u) <= 16 and rgba[:3] in SKIN:
                ink.point((x, y), mail[SKIN[rgba[:3]]])

        if not rolling:
            sides = (near,) if profile else (-1, 1)
            for side in sides:
                def plate(coords, shade):
                    panel([(side * u, v) for u, v in coords], shade)

                plate(((5, -6), (8, -9), (12, -8), (15, -4),
                       (15, 0), (12, 2), (7, 0)), "#272a3a")
                plate(((6, -6), (8, -8), (12, -7), (14, -4),
                       (14, -1), (11, 0), (8, -1)), "#627484")
                plate(((6, -6), (8, -8), (11, -7), (12, -5),
                       (8, -4)), "#a2b1b8" if side < 0 else "#8796a6")
                plate(((9, -2), (12, -3), (14, -2), (13, 0),
                       (10, 0)), "#424e64")
                ink.point(point(side * 11, -3), "#d1ae73")
    elif name == "chest_runekeeper":
        mantle = ("#382747", "#4b365f", "#654d78", "#846b97", "#a18ab2")
        for x, y, rgba in pixels_in_body(body):
            u = round((x - cx) * dy - (y - cy) * dx)
            v = round((x - cx) * dx + (y - cy) * dy)
            if -7 <= v <= 4 and 4 <= abs(u) <= 15 and rgba[:3] in SKIN:
                ink.point((x, y), "#ba9057" if v in (1, 2) else mantle[SKIN[rgba[:3]]])
            if -1 <= v <= 15 and 4 <= abs(u) <= 10 and rgba[:3] in PANTS:
                ink.point((x, y), "#5e4b6d")
        if not rolling:
            panel(((-7, 7), (6, 7), (9, 13), (10, 16), (5, 17),
                   (0, 16), (-7, 17), (-10, 15)), "#2b213c")
            panel(((-5, 8), (-2, 8), (-1, 15), (-7, 16), (-9, 15)), "#67517d")
            panel(((0, 8), (5, 8), (8, 13), (9, 16), (5, 16), (1, 14)), "#4a3b60")
            ink.line([point(-9, 15), point(-6, 16), point(-2, 15)], "#c4a169")
            ink.line([point(3, 15), point(5, 16), point(8, 15)], "#96784e")
    elif name == "chest_ridgewalker" and not rolling:
        bias = near if profile else -1
        panel(((bias * 1, -6), (bias * 5, -8), (bias * 9, -8),
               (bias * 12, -5), (bias * 12, -1), (bias * 6, 1)), "#2b3f36")
        panel(((bias * 3, -6), (bias * 6, -7), (bias * 9, -7),
               (bias * 11, -4), (bias * 11, -2), (bias * 6, -1)), "#59795d")
        ink.line([point(bias * 4, -6), point(bias * 7, -7), point(bias * 10, -5)], "#8aa278")
        if direction == "down":
            ink.point(point(bias * 5, -1), "#dfb76b")

    # Preserve the exact fitted body height and a short attachment overhang.
    x0, y0, x1, y1 = body.getbbox()
    bounds = (x0 - 6, y0, x1 + 6, y1)
    extended = Image.new("RGBA", body.size)
    extended.paste(color.crop(bounds), bounds[:2])
    cuirass.alpha_composite(extended)
    return cuirass
