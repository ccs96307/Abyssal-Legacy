#!/usr/bin/env python3
"""Register original creature art to the live LPC foot and source-pixel grid."""

from pathlib import Path
from PIL import Image, ImageDraw, ImageOps

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[2] / "godot/Assets/Art/CreaturesV3"
CELL = 128
FOOT = 96
NEAREST = Image.Resampling.NEAREST
DIRECTION = ((0, -1), (-1, 0), (1, 0), (0, 1))
SPECS = {
    "giant_rat": ("rat", 56, (8, 3, 3, 1)),
    "cave_spider": ("spider", 60, (0, 0, 0, 0)),
}

# Cel = (authored pose index, forward displacement, vertical scale, palette accent).
IDLE = [(0, 0, 1, None), (0, 0, .95, None), (0, 0, .98, None)]
WALK = [(1, 0, 1, None), (4, 0, 1, None), (0, 0, .97, None),
        (4, 1, 1, None), (1, 1, 1, None), (0, 0, .99, None)]
ATTACK = [(0, 0, 1, None), (5, -2, 1, None), (3, -1, .98, None),
          (6, 4, 1, None), (6, 2, .97, None), (5, 0, 1, None), (0, 0, 1, None)]
CHARGE = [(0, 0, 1, None), (5, -2, 1, None), (6, 4, 1, None),
          (6, 2, .98, None), (5, 0, 1, None)]
HIT = [(2, -3, .96, "#77717a"), (5, -1, 1, None)]
DEATH = [(2, -1, .98, None), (5, -3, .92, None), (7, -4, 1.09, None),
         (7, -4, 1, None), (7, -4, .97, None), (7, -4, .97, None)]
RECOVERY = [(6, 1, .99, None), (5, 0, 1, None), (0, 0, 1, None)]
ACTIONS = {"idle": IDLE, "walk": WALK, "attack": ATTACK, "hit": HIT,
           "death": DEATH, "charge": CHARGE, "recovery": RECOVERY}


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


def add_motion_keys(poses, source, native_cell_width):
    with Image.open(HERE / "sources" / f"{source}-motion.png") as file:
        sheet = file.convert("RGBA")
    sheet.putalpha(sheet.getchannel("A").point(lambda value: 255 if value >= 205 else 0))
    pitch = native_cell_width * 4 / sheet.width
    for direction, row in enumerate(poses):
        for column in range(4):
            cell = sheet.crop((column*sheet.width//4, direction*sheet.height//4,
                               (column+1)*sheet.width//4, (direction+1)*sheet.height//4))
            # Discard neighboring silhouette crumbs that may extend into the gutter.
            labels = cell.getchannel("A")
            main_island, main_area = None, 0
            for y in range(cell.height):
                for x in range(cell.width):
                    if labels.getpixel((x, y)) != 255:
                        continue
                    island = labels.copy()
                    ImageDraw.floodfill(island, (x, y), 128)
                    mask = island.point(lambda value: 255 if value == 128 else 0)
                    area = mask.histogram()[255]
                    if area > main_area:
                        main_island, main_area = mask, area
                    labels.paste(0, mask=mask)
            if main_island is not None:
                cell.putalpha(main_island)
            bounds = cell.getbbox()
            if bounds is None:
                raise ValueError(f"Empty motion key for {source}/{direction}/{column}")
            sprite = cell.crop(bounds)
            sprite = sprite.resize((round(sprite.width*pitch), round(sprite.height*pitch)), NEAREST)
            if source == "spider" and column == 3:
                # Curling up closes the eyes to embers without darkening the chitin.
                for y in range(sprite.height):
                    for x in range(sprite.width):
                        r, g, b, a = sprite.getpixel((x,y))
                        if a and r > 152 and r > g * 1.2 and g > b * 1.3:
                            sprite.putpixel((x,y), (round(r * .58), round(g * .56), round(b * .62), a))
            row.append(sprite)


def pack(asset, source, native_cell_width, extra_y):
    poses = read_poses(source, native_cell_width)
    add_motion_keys(poses, source, native_cell_width)
    atlas = Image.new("RGBA", (max(map(len, ACTIONS.values())) * CELL, len(ACTIONS) * 4 * CELL))
    for action_row, (action, cels) in enumerate(ACTIONS.items()):
        for d, (fx, fy) in enumerate(DIRECTION):
            for index, (pose, forward, scale_y, color) in enumerate(cels):
                frame = poses[d][pose]
                if action == "walk" and index == 3 and d in (0, 3):
                    frame = ImageOps.mirror(frame)
                cel = apply_cel(frame, scale_y, color)
                x_shift = -fx * 4 if asset == "giant_rat" else 0
                x = CELL // 2 - cel.width // 2 + x_shift + fx * forward
                y = FOOT + extra_y[d] - cel.height + fy * forward
                assert 0 < x < x+cel.width < CELL and 0 < y < y+cel.height < CELL, (asset, action, d, index)
                atlas.alpha_composite(cel, (index * CELL + x, (action_row * 4 + d) * CELL + y))
    atlas.save(OUT / f"{asset}_actions.png", optimize=True)


if __name__ == "__main__":
    for asset_id, spec in SPECS.items():
        pack(asset_id, *spec)
