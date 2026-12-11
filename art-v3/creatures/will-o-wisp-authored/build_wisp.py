"""Paint the four-direction Will-o'-the-wisp game atlas."""
from __future__ import annotations

import hashlib
import json
import math
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[3]
FOLDER = ROOT / "godot/Assets/Art/CreaturesV3"
SHEET = FOLDER / "will_o_wisp_actions.png"
MANIFEST = FOLDER / "manifest.json"
PREVIEW = ROOT / "release/reviews/20261211-will-o-wisp/will_o_wisp_contact.png"

CELL = 128
FOOT = 104
DIRECTIONS = ("north", "west", "east", "south")
FRAMES = {"idle": 4, "walk": 6, "charge": 6, "attack": 7, "recovery": 5, "hit": 3, "death": 8}
FPS = {"idle": 5, "walk": 9, "charge": 7, "attack": 14, "recovery": 8, "hit": 12, "death": 9}

INK = "#1a1b24"
IRON = "#313542"
GILT_SHADOW = "#51443d"
GILT = "#8c6d4c"
GILT_LIGHT = "#b89966"
GILT_EDGE = "#e4cb88"
GLASS = "#1d454e"
GLASS_LIGHT = "#307078"
JADE = "#63bdba"
FLAME = "#b3f0d9"
WHITE = "#e9fff1"


def polygon(draw, points, fill, outline=None):
    draw.polygon(points, fill=fill)
    if outline:
        draw.line([*points, points[0]], fill=outline, width=2, joint="curve")


def ghost_flame(draw, x, y, width, sway, bright, dim=False):
    rim = "#2e6f7c" if dim else JADE
    body = "#6daeaa" if dim else FLAME
    polygon(draw, [(x-width, y+10), (x-width-1, y+3), (x-width+3, y-7),
                   (x-5, y-4), (x-3, y-14), (x+sway, y-21),
                   (x+sway+4, y-13), (x+sway+2, y-4), (x+8, y-6),
                   (x+width-1, y+1), (x+width, y+9), (x+6, y+14), (x-5, y+14)], rim)
    polygon(draw, [(x-width+4, y+8), (x-6, y+3), (x+sway+1, y-13), (x+3, y-2),
                   (x+width-4, y+1), (x+width-3, y+8), (x+5, y+12), (x-4, y+12)], body)
    if bright:
        polygon(draw, [(x-6, y+9), (x-1, y+3), (x+sway+1, y-7), (x+4, y+5),
                       (x+7, y+9), (x+3, y+12), (x-5, y+12)], WHITE)


def lantern(draw, x, y, direction, sway, charged, released, dim, fractured=False):
    side = -1 if direction == "west" else 1 if direction == "east" else 0
    step = 6 * side
    cap = y - 24
    sill = y + 21

    # Forged handle and upper cap use the same light direction on every view.
    polygon(draw, [(x-10, cap+1), (x-11, cap-8), (x-6, cap-13), (x+6, cap-13),
                   (x+11, cap-8), (x+9, cap+1), (x+5, cap+1), (x+5, cap-7),
                   (x-4, cap-7), (x-6, cap+1)], GILT_SHADOW, INK)
    draw.line([(x-7, cap-8), (x-4, cap-10), (x+5, cap-10)], fill=GILT_LIGHT, width=2)
    polygon(draw, [(x-19, cap+8), (x-14, cap+2), (x-6, cap-2), (x+8, cap-2),
                   (x+17, cap+3), (x+21, cap+8), (x+17, cap+13), (x-17, cap+13)], GILT, INK)
    polygon(draw, [(x-17, cap+7), (x-7, cap+1), (x+8, cap+1), (x+16, cap+6),
                   (x+4, cap+6), (x-7, cap+5)], GILT_LIGHT)
    draw.line([(x-14, cap+9), (x+13, cap+9)], fill=GILT_EDGE, width=2)

    # An inner bottle surrounds the fire. The off-axis panes show the lantern's depth.
    polygon(draw, [(x-17, cap+12), (x+17, cap+12), (x+20, sill-7),
                   (x+14, sill), (x-14, sill), (x-21, sill-7)], IRON, INK)
    polygon(draw, [(x-13, cap+14), (x+11, cap+14), (x+16, sill-8),
                   (x+11, sill-4), (x-10, sill-4), (x-16, sill-7)], GLASS, INK)
    polygon(draw, [(x + step - 8, cap+17), (x + step + 5, cap+15),
                   (x + step + 10, sill-6), (x + step - 10, sill-5)], GLASS_LIGHT)
    ghost_flame(draw, x+4*side, y+1, 10 if not dim else 7, sway, charged or released, dim)
    if side:
        rear = x - side * 11
        polygon(draw, [(rear-3*side, cap+14), (rear+1*side, cap+12), (rear+4*side, sill-6),
                       (rear-2*side, sill-5), (rear-5*side, sill-8)], IRON, INK)
        draw.line([(rear+1*side,cap+15),(rear+3*side,sill-7)],fill=GILT,width=1)

    # Curved trim, fasteners and little chips are placed by hand in the source grid.
    for sx in (-1, 1):
        edge = x + sx * 17
        polygon(draw, [(edge-2, cap+11), (edge+2, cap+11), (edge+sx*4+2, sill-9),
                       (edge+sx*2+2, sill-4), (edge+sx*2-2, sill-4), (edge+sx*4-2, sill-10)],
                GILT_SHADOW, INK)
        draw.line([(edge-sx, cap+13), (edge+sx, y-3), (edge+sx*2, sill-10)],
                  fill=GILT_LIGHT if sx < 0 else GILT, width=2)
        for height in (cap+13, sill-7):
            draw.point((edge, height), fill=GILT_EDGE)
    if direction == "north":
        draw.line([(x-8, cap+12), (x-6, y+9), (x-5, sill-5)], fill=GILT, width=2)
        draw.line([(x+8, cap+12), (x+5, y+9), (x+5, sill-5)], fill=GILT_SHADOW, width=2)
    else:
        eye = x + side * 5
        polygon(draw, [(eye-9, y-6), (eye-5, y-8), (eye+2, y-7), (eye+8, y-8),
                       (eye+9, y-3), (eye+2, y), (eye-4, y-1), (eye-8, y+1)], INK)
        draw.line([(eye-6, y-5), (eye-3, y-3)], fill=WHITE if charged else FLAME, width=2)
        draw.line([(eye+3, y-3), (eye+6, y-5)], fill=WHITE if charged else FLAME, width=2)
        draw.line([(eye-2, y+5), (eye+3, y+5)], fill=GLASS, width=2)

    base_x = x + (2 if fractured else 0)
    polygon(draw, [(base_x-20, sill-5), (base_x-14, sill-8), (base_x+15, sill-8),
                   (base_x+20, sill-4), (base_x+17, sill+1), (base_x+9, sill+5),
                   (base_x-10, sill+5), (base_x-17, sill+2)], GILT_SHADOW, INK)
    draw.line([(base_x-15, sill-4), (base_x-3, sill-2), (base_x+12, sill-4)], fill=GILT_LIGHT, width=2)
    draw.point((base_x-10, sill-3), fill=GILT_EDGE)
    if not fractured:
        polygon(draw, [(x-4, sill+5), (x, sill+3), (x+4, sill+5), (x+3, sill+10),
                       (x, sill+13), (x-3, sill+10)], GILT, INK)
        draw.point((x-1, sill+7), fill=GILT_EDGE)


def pose(action, frame, direction):
    canvas = Image.new("RGBA", (CELL, CELL))
    draw = ImageDraw.Draw(canvas)
    sign = -1 if direction == "west" else 1
    # An eight-beat asymmetric hover: the wisp drifts up, pauses, then sinks
    # and catches itself. The visible flame bends independently around the case.
    sway = [0, -2, -3, -1, 1, 3, 2, -1][frame]
    x = CELL//2 + (sign * [0, 2, 3, 1, -2, -1][frame] if action == "walk" else 0)
    y = 66 + [0, -3, -4, -2, 1, 2, 1, -1][frame]
    if action == "charge":
        y -= frame
    elif action == "attack":
        y += [0, -3, -1, 3, 5, 2, 0][frame]
    elif action == "recovery":
        y += [5, 6, 4, 2, 0][frame]
    elif action == "hit":
        x += [-3, 3, 0][frame]
    elif action == "death":
        y += min(9, frame * 2)

    draw.ellipse((x-23, FOOT-4, x+23, FOOT+4), fill=(18, 21, 28, 62))
    draw.ellipse((x-16, FOOT-3, x+16, FOOT+2), fill=(18, 24, 29, 48))
    charged = action == "charge" and frame >= 2
    released = action == "attack" and frame <= 2
    dim = action == "recovery" or (action == "death" and frame >= 3)
    if not dim:
        # Scalloped vapor wraps the silhouette; use flat clusters to keep crisp motion.
        bx = x - sign * 20
        polygon(draw, [(x-15,y+17), (bx-10,y+23), (bx-18,y+19+sway), (bx-20,y+10+sway),
                       (bx-15,y+5+sway), (bx-12,y+9+sway), (bx-13,y+16+sway),
                       (bx-5,y+18), (x-7,y+13)], (38, 102, 115, 150))
        draw.line([(bx-16,y+17+sway), (bx-10,y+22+sway), (x-10,y+19)], fill=(99, 178, 177, 134), width=2)
        polygon(draw, [(x+18,y-1), (x+26,y+5), (x+31,y+1), (x+33,y-5+sway),
                       (x+38,y-7+sway), (x+36,y+sway), (x+28,y+10), (x+18,y+9)], (49, 121, 139, 145))
        draw.line([(x+29,y+4), (x+34,y-4+sway), (x+36,y-5+sway)], fill=(131, 208, 197, 170), width=1)

    if action == "death" and frame >= 5:
        # The frame scatters as the last flame rises from its casing.
        polygon(draw, [(x-21,FOOT-6), (x-9,FOOT-14), (x-3,FOOT-9), (x-4,FOOT-3), (x-17,FOOT)], IRON, INK)
        draw.line([(x-18,FOOT-5),(x-9,FOOT-10)],fill=GILT_LIGHT,width=2)
        polygon(draw, [(x+6,FOOT-2), (x+8,FOOT-10), (x+17,FOOT-13), (x+23,FOOT-5),
                       (x+18,FOOT)],GILT_SHADOW,INK)
        ghost_flame(draw,x,y-12-(frame-5)*4,8-(frame-5),sway,False,True)
    else:
        lantern(draw, x, y, direction, sway, charged, released, dim, action == "death" and frame >= 3)

    spark_count = 8 if released else 4 if charged else 2 if not dim else 1
    for index in range(spark_count):
        phase = (frame + index * 3) % 8
        angle = index * 2.06 + frame * .22
        radius = 23 + (phase * 2 if released else phase)
        sx = x + round(math.cos(angle) * radius)
        sy = y - 8 + round(math.sin(angle) * (radius * .68)) - phase
        length = 2 + (1 if charged or released else 0)
        draw.rectangle((sx, sy, sx+length, sy+1), fill=JADE if index % 2 else FLAME)
        if released and index % 2 == 0:
            draw.point((sx+1,sy-1),fill=WHITE)

    return canvas


def write_manifest(definition):
    content = MANIFEST.read_text()
    start = content.index("[", content.index('"assets"'))
    decoder = json.JSONDecoder()
    index = start + 1
    previous = index
    span = None
    while index < len(content):
        while content[index].isspace():
            index += 1
        if content[index] == "]":
            break
        item, end = decoder.raw_decode(content, index)
        if item["id"] == definition["id"]:
            span = (index, end)
        previous = index = end
        while content[index].isspace():
            index += 1
        if content[index] == ",":
            index += 1
    block = json.dumps(definition, indent=2).replace("\n", "\n    ")
    if span is None:
        content = content[:previous] + ",\n    " + block + content[previous:]
    else:
        start, end = span
        content = content[:start] + block + content[end:]
    MANIFEST.write_text(content)


def main():
    atlas = Image.new("RGBA", (CELL*8, CELL*len(FRAMES)*len(DIRECTIONS)))
    contact = Image.new("RGBA", (CELL*4, CELL*len(FRAMES)), "#10181b")
    for action_index, (action, count) in enumerate(FRAMES.items()):
        for direction_index, direction in enumerate(DIRECTIONS):
            sequence = [pose(action, frame, direction) for frame in range(count)]
            y = (action_index*4 + direction_index)*CELL
            for i in range(8):
                cel = sequence[min(i, count-1)]
                x0, y0, x1, y1 = cel.getbbox()
                assert min(x0, y0, CELL-x1, CELL-y1) > 0, (action, direction, i)
                atlas.alpha_composite(cel, (i*CELL, y))
            representative = {"charge": 4, "attack": 1}.get(action, count-1)
            contact.alpha_composite(sequence[representative], (direction_index*CELL, action_index*CELL))
    atlas.save(SHEET, optimize=True)
    PREVIEW.parent.mkdir(parents=True, exist_ok=True)
    contact.save(PREVIEW, optimize=True)
    write_manifest({
        "id": "will_o_wisp", "name": "Will-o'-the-wisp", "role": "soul tether caster",
        "file": SHEET.name, "cell_px": [CELL, CELL],
        "layout": "128px action-major cels with fixed footing and hovering lantern, eight columns",
        "texture_pixels_per_unit": 1.65, "direction_order": DIRECTIONS,
        "actions": {
            a: dict(frames=n, fps=FPS[a], loop=a in ("idle", "walk"),
                    **({"impact_frame": 5} if a == "charge" else {}))
            for a, n in FRAMES.items()
        },
        "action_order": list(FRAMES), "foot_y": FOOT,
        "source_file": Path(__file__).relative_to(ROOT).as_posix(),
        "sha256": hashlib.sha256(SHEET.read_bytes()).hexdigest(),
        "size_bytes": SHEET.stat().st_size,
    })


if __name__ == "__main__":
    main()
