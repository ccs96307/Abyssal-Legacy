#!/usr/bin/env python3
"""Register original creature art to the live LPC foot and source-pixel grid."""

from pathlib import Path
from PIL import Image, ImageOps

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[2] / "godot/Assets/Art/CreaturesV3"
CELL = 128
FOOT = 96
NEAREST = Image.Resampling.NEAREST
DIRECTION = ((0, -1), (-1, 0), (1, 0), (0, 1))
SPECS = {
    "giant_rat": ("rat", 56, (8, 3, 3, 1)),
    "cave_spider": ("spider", 60, (0, 0, 0, 0)),
    "jade_colossus": ("guardian", 84, (0, 0, 0, 0)),
}

# Cel = (original pose column, forward displacement, vertical scale, palette accent).
IDLE = [(0, 0, 1, None), (0, 0, .97, None), (0, 0, 1, None)]
WALK = [(0, 0, 1, None), (1, 1, 1, None), (1, 0, .97, None),
        (0, -1, 1, None), (1, 1, 1, None), (0, 0, .97, None)]
ATTACK = [(0, 0, 1, None), (2, -2, 1, None), (2, -3, .96, None),
          (3, 4, 1, None), (3, 2, .98, None), (1, 1, 1, None), (0, 0, 1, None)]
CHARGE = [(0, 0, 1, None), (2, -2, .93, None), (3, 4, 1, None),
          (3, 2, 1, None), (0, 0, 1, None)]
HIT = [(2, -2, .93, "#95908c"), (0, -1, .98, None)]
DEATH = [(2, -1, .96, None), (2, -2, .83, None), (0, -3, .66, None),
         (0, -4, .49, None), (0, -4, .34, None), (0, -4, .27, None)]
RECOVERY = [(3, 1, 1, None), (2, 0, .97, None), (0, 0, 1, None)]
SLAM = [(0, 0, 1, None), (2, 0, 1, None), (2, 0, 1.02, None),
        (3, 3, .87, None), (3, 2, .91, None), (0, 0, .98, None), (0, 0, 1, None)]
RIFT = [(0, 0, 1, None), (2, -1, 1, "#258674"), (2, -2, 1, "#2d9c84"),
        (3, 3, 1, "#5bc499"), (3, 1, 1, "#448d75"), (2, 0, .98, None), (0, 0, 1, None)]
PHASE = [(0, 0, 1, "#3f8f75"), (2, 0, 1, "#5ec497"), (2, 0, 1.02, "#83dcae"),
         (3, 0, 1, "#429d85"), (0, 0, 1, "#56997c"), (0, 0, 1, None)]
BASE_ROWS = {"idle": IDLE, "walk": WALK, "attack": ATTACK, "hit": HIT,
             "death": DEATH, "charge": CHARGE, "recovery": RECOVERY}
BOSS_ROWS = {"idle": IDLE, "walk": WALK, "telegraph": ATTACK[:3], "melee": ATTACK,
             "slam": SLAM, "rift": RIFT, "hit": HIT, "phase_shift": PHASE,
             "recovery": RECOVERY, "death": DEATH}


def occupied_bands(intervals):
    bands = []
    for i, occupied in enumerate(intervals):
        if not occupied:
            continue
        if bands and bands[-1][1] == i:
            bands[-1] = (bands[-1][0], i + 1)
        else:
            bands.append((i, i + 1))
    if len(bands) != 4:
        raise ValueError(f"Expected four separated sprite bands, found {bands}")
    return bands


def read_poses(source, native_cell_width):
    with Image.open(HERE / "sources" / f"{source}.png") as file:
        sheet = file.convert("RGBA")
    alpha = sheet.getchannel("A").point(lambda value: 255 if value >= 175 else 0)
    sheet.putalpha(alpha)
    poses = []
    for top, bottom in occupied_bands(alpha.crop((0,y,alpha.width,y+1)).getbbox() for y in range(alpha.height)):
        frames = []
        for left, right in occupied_bands(alpha.crop((x,top,x+1,bottom)).getbbox() for x in range(alpha.width)):
            frame = sheet.crop((left,top,right,bottom))
            bounds = frame.getbbox()
            if bounds is None:
                raise ValueError(f"Empty generated cel in {source}/{top}/{left}")
            frame = frame.crop(bounds)
            pitch = native_cell_width * 4 / sheet.width
            frame = frame.resize((round(frame.width * pitch), round(frame.height * pitch)), NEAREST)
            frames.append(frame)
        poses.append(frames)
    return poses


def apply_cel(pose, scale_y, color):
    cel = pose if scale_y == 1 else pose.resize((pose.width, round(pose.height * scale_y)), NEAREST)
    if color is None:
        return cel
    rgb = Image.blend(cel.convert("RGB"), Image.new("RGB", cel.size, color), .23)
    rgb.putalpha(cel.getchannel("A"))
    return rgb


def pack(asset, source, native_cell_width, extra_y):
    poses = read_poses(source, native_cell_width)
    actions = BOSS_ROWS if asset == "jade_colossus" else BASE_ROWS
    atlas = Image.new("RGBA", (max(map(len, actions.values())) * CELL, len(actions) * 4 * CELL))
    for action_row, (action, cels) in enumerate(actions.items()):
        for d, (fx, fy) in enumerate(DIRECTION):
            for index, (pose, forward, scale_y, color) in enumerate(cels):
                frame = poses[d][pose]
                if action == "walk" and index in (4, 5) and d in (0, 3):
                    frame = ImageOps.mirror(frame)
                cel = apply_cel(frame, scale_y, color)
                x_shift = -fx * 4 if asset == "giant_rat" else 0
                x = index * CELL + CELL // 2 - cel.width // 2 + x_shift + fx * forward
                y = (action_row * 4 + d) * CELL + FOOT + extra_y[d] - cel.height + fy * forward
                atlas.alpha_composite(cel, (x, y))
    atlas.save(OUT / f"{asset}_actions.png", optimize=True)


if __name__ == "__main__":
    for asset_id, spec in SPECS.items():
        pack(asset_id, *spec)
