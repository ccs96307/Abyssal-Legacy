#!/usr/bin/env python3
"""Clean and register the Colossus key drawings to the game's directional atlas."""

from collections import deque
from pathlib import Path

from PIL import Image, ImageDraw, ImageEnhance, ImageOps


SOURCE = Path(__file__).resolve().parent
ROOT = SOURCE.parents[2]
DEST = ROOT / "godot/Assets/Art/CreaturesV3/jade_colossus_actions.png"
CELL = 128
FOOT = 96
PITCH = 0.32
NEAREST = Image.Resampling.NEAREST
HEADINGS = ((0, -1), (-1, 0), (1, 0), (0, 1))


def clean_alpha(pose):
    alpha = pose.getchannel("A").point(lambda value: 255 if value >= 210 else 0)
    remaining = {(x, y) for y in range(alpha.height) for x in range(alpha.width) if alpha.getpixel((x, y))}
    largest = []
    while remaining:
        seed = remaining.pop()
        component = [seed]
        search = deque([seed])
        while search:
            x, y = search.popleft()
            for neighbor in ((x-1, y), (x+1, y), (x, y-1), (x, y+1)):
                if neighbor not in remaining:
                    continue
                remaining.remove(neighbor)
                component.append(neighbor)
                search.append(neighbor)
        if len(component) > len(largest):
            largest = component
    mask = Image.new("L", alpha.size)
    ImageDraw.Draw(mask).point(largest, fill=255)
    pose.putalpha(mask)
    return pose.crop(mask.getbbox())


def read_keys(filename, poses):
    with Image.open(SOURCE / filename) as image:
        source = image.convert("RGBA")
    keys = {key: [] for key in poses}
    for row in range(4):
        for col, key in enumerate(poses):
            # Sample the centre of each even grid cell. Alpha cleanup removes sparse
            # generation fringe while the same pitch preserves proportions across cels.
            pose = clean_alpha(source.crop((source.width * col // 4, source.height * row // 4,
                                            source.width * (col + 1) // 4, source.height * (row + 1) // 4)))
            pose = pose.resize((round(pose.width * PITCH), round(pose.height * PITCH)), NEAREST)
            keys[key].append(pose)
    return keys


def reference_palette(keys):
    colors = [color[:3] for drawings in keys.values() for pose in drawings for color in pose.getdata() if color[3]]
    samples = Image.new("RGB", (len(colors), 1))
    samples.putdata(colors)
    return samples.quantize(colors=120, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)


def normalize(pose, palette):
    rgb = pose.convert("RGB").quantize(palette=palette, dither=Image.Dither.NONE).convert("RGBA")
    rgb.putalpha(pose.getchannel("A"))
    return rgb


def awaken(pose, amount):
    frame = pose.copy()
    colors = []
    for r, g, b, alpha in frame.getdata():
        if alpha and g > r * 1.22 and g > b * 1.06:
            lift = min(1, (g-r) / 95) * amount
            r, g, b = (round(r+(210-r)*lift), round(g+(255-g)*lift), round(b+(197-b)*lift))
        colors.append((r, g, b, alpha))
    frame.putdata(colors)
    return frame


def set_pose(pose, direction, forward=0, lift=0, height=1, glow=0):
    if height != 1:
        pose = pose.resize((pose.width, round(pose.height * height)), NEAREST)
    if glow:
        pose = awaken(pose, glow)
    x_dir, y_dir = HEADINGS[direction]
    frame = Image.new("RGBA", (CELL, CELL))
    frame.alpha_composite(pose, ((CELL - pose.width)//2 + x_dir * forward,
                                 FOOT - pose.height - lift + y_dir * forward))
    return frame


def draw_debris(frame, direction, progress):
    draw = ImageDraw.Draw(frame)
    # Individual armor, rubble and gemstone forms move away from the collapsed
    # body, with long side bevels and a dark base under each slab.
    chunks = (
        (-29, -7, 15, 11, "#3a3d42", "#736c63", "#a19985"),
        (-16, -15, 16, 10, "#292e33", "#505b59", "#a97c39"),
        (13, -13, 19, 13, "#27312f", "#4d6460", "#ba9252"),
        (23, -2, 16, 12, "#3d3c41", "#64656a", "#9e9f98"),
        (-2, 3, 14, 8, "#282e2c", "#5c6259", "#b58d50"),
        (-23, 4, 7, 7, "#292b2c", "#6f7068", "#a49c87"),
    )
    mirror = -1 if direction == 1 else 1
    for index, (dx, dy, w, h, shade, face, edge) in enumerate(chunks):
        x = CELL // 2 + round(dx * (.79 + progress * .21)) * mirror - w // 2
        y = FOOT + dy - round((1 - progress) * (4 + abs(dx) % 6))
        w = max(2, round(w * (.7 + .3 * progress)))
        poly = [(x, y-1), (x+3, y-h+2), (x+w-5, y-h), (x+w, y-h+5),
                (x+w-1, y+1), (x+2, y+2)]
        draw.polygon(poly, fill=shade, outline="#191923")
        draw.polygon([(x+2,y-h+4),(x+w-5,y-h+2),(x+w-2,y-h+5),
                      (x+w-5,y-2),(x+3,y-2)], fill=face)
        draw.line([(x+3,y-h+3),(x+w-5,y-h+1),(x+w-2,y-h+4)], fill=edge, width=1)
        center = x + w // 2
        if index in (1, 2) and w > 10:
            draw.line([(center-3,y-3),(center-3,y-7),(center+2,y-7),(center+2,y-4),(center,y-4)], fill=edge)
            draw.line([(x+3,y-1),(center,y-1),(center+2,y-2)], fill="#313930")
        elif w > 10:
            draw.line([(x+4,y-4),(center,y-5),(center+2,y-4),(x+w-4,y-5)], fill=shade)
            draw.line([(x+5,y-3),(center,y-4),(center+2,y-3)], fill=edge)
    if direction != 0:
        x,y = CELL//2+1, FOOT-10
        draw.polygon([(x-6,y),(x-1,y-6),(x+6,y-4),(x+8,y+1),(x+1,y+4)], fill="#153b3a", outline="#1b2227")
        draw.polygon([(x-3,y),(x,y-4),(x+4,y-2),(x+5,y),(x,y+2)], fill="#358d66")
        draw.line([(x-1,y-3),(x+2,y-3),(x+4,y-1)], fill="#8ac89c")


def draw_jade_shards(frame, age):
    draw = ImageDraw.Draw(frame)
    for side in (-1, 1):
        for index, (x, y) in enumerate(((32, 39), (36, 61), (23, 76))):
            x = CELL // 2 + side * (x + age * (index + 2))
            y -= age * (5 + index * 2)
            draw.polygon([(x,y-4),(x+3,y),(x+1,y+4),(x-3,y+1)], fill="#245555", outline="#141e25")
            draw.polygon([(x,y-3),(x+2,y),(x,y+2),(x-2,y)], fill="#80dbad" if age < 3 else "#4ea081")
            if age < 3:
                draw.point((x,y-1), fill="#c5fad5")


def build():
    keys = read_keys("guard-and-punch.png", ("stand", "step", "both_up", "cross"))
    keys.update(read_keys("heavy-attacks.png", ("slam_floor", "pull_back", "straight", "kneel")))
    keys.update(read_keys("walk-keys.png", ("lead_left", "pass_left", "lead_right", "pass_right")))
    # The front keys share the same leading boot in the source. During the
    # other half of the cycle, transfer the stance and arm swing to the other side.
    keys["lead_left"][3] = ImageOps.mirror(keys["lead_right"][3])
    keys["pass_left"][3] = ImageOps.mirror(keys["pass_right"][3])
    palette = reference_palette(keys)
    keys = {key: [normalize(pose, palette) for pose in drawings] for key, drawings in keys.items()}

    rows = {
        "idle": (("stand",), ("stand", 0, 0, .99, .20), ("stand", 0, 0, 1, .07)),
        "walk": (("lead_left",), ("pass_left",), ("pass_left", 0, 1),
                 ("lead_right",), ("pass_right",), ("pass_right", 0, 1)),
        "telegraph": (("stand",), ("pull_back",), ("both_up",)),
        "melee": (("stand",), ("pull_back", -1), ("pull_back", -2, 0, .96),
                  ("cross", 5), ("cross", 3), ("step", 1), ("stand",)),
        "slam": (("stand",), ("both_up", 0, 0, .97), ("both_up", 0, 1),
                 ("slam_floor", 2), ("slam_floor", 0, 0, .97), ("kneel",), ("stand",)),
        "rift": (("stand",), ("pull_back", -1, 0, 1, .39), ("pull_back", -2, 0, 1, .73),
                 ("straight", 4, 0, 1, .90), ("straight", 2, 0, 1, .45), ("step",), ("stand",)),
        "hit": (("stand", -2, 0, .97), ("stand", -1)),
        "phase_shift": (("kneel",), ("pull_back", 0, 0, 1, .30), ("both_up", 0, 0, 1, .65),
                        ("both_up", 0, 1, 1, .96), ("stand", 0, 0, 1, .65), ("stand", 0, 0, 1, .28)),
        "recovery": (("kneel",), ("pull_back",), ("stand",)),
        "death": (("stand", -2, 0, .97), ("kneel",), ("kneel", 0, 0, .92), (None,), (None,), (None,)),
    }
    sheet = Image.new("RGBA", (7 * CELL, len(rows) * 4 * CELL))
    for action_index, (action, entries) in enumerate(rows.items()):
        for direction in range(4):
            for col, (key, *motion) in enumerate(entries):
                if key:
                    pose = keys[key][direction]
                    if action == "death":
                        pose = ImageEnhance.Brightness(pose).enhance(1 - col * .17)
                    frame = set_pose(pose, direction, *motion)
                else:
                    frame = Image.new("RGBA", (CELL, CELL))
                if action == "death" and col >= 2:
                    draw_debris(frame, direction, (col - 2) / 3)
                if action == "phase_shift" and 2 <= col <= 4:
                    draw_jade_shards(frame, col-1)
                left, top, right, bottom = frame.getbbox()
                assert left >= 2 and top >= 2 and right <= CELL - 2 and bottom <= CELL - 2, (action, direction, col)
                sheet.alpha_composite(frame, (col * CELL, (action_index * 4 + direction) * CELL))
    sheet.save(DEST, optimize=True)
    print(f"{DEST} ({sheet.width}×{sheet.height})")


if __name__ == "__main__":
    build()
