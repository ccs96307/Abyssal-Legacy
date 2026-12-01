#!/usr/bin/env python3
"""Pack the square-grid structural and surface art for custom town construction."""
import argparse
import json
from pathlib import Path

from PIL import Image, ImageChops, ImageColor, ImageDraw, ImageOps

from town_style import EARTH, MEADOW, SOURCE, STONE, WATER as WATER_RAMP, WOOD, cell, palette

ART = Path(__file__).resolve().parent
OUT = ART.parents[1] / "godot/Assets/Art/CreativeTown/Building"
TILE = 32
WALL_HEIGHT = 64
WATER = OUT.parent / "Water"
MATERIALS = {
    "oak_boards_east_west": (0, 0),
    "oak_boards_north_south": (1, 0),
    "weathered_boards_east_west": (2, 0),
    "weathered_boards_north_south": (3, 0),
    "meadow": (0, 1),
    "dirt_path": (1, 1),
    "tilled_soil": (2, 1),
    "limestone_paving": (3, 1),
    "end_grain_floor": (0, 2),
    "pebble_grass": (2, 2),
    "sand": (1, 2),
    "damp_earth": (1, 1),
}
EDGES = {"N": 1, "E": 2, "S": 4, "W": 8}
INK, BARK, RIM = WOOD[:3]
CAP, HIGHLIGHT = WOOD[4:6]
SURFACE_PALETTES = {
    "meadow": MEADOW, "pebble_grass": MEADOW + STONE[1:4],
    "dirt_path": EARTH[2:], "tilled_soil": EARTH[:4],
    "limestone_paving": STONE, "sand": EARTH[4:] + STONE[-2:],
    "damp_earth": EARTH[:4],
}


def toroidal_edges(tile, axis):
    """Match opposite edge pixels while preserving the interior planks and textures."""
    if axis == 1:
        tile = tile.transpose(Image.Transpose.TRANSPOSE)
    pixels = tile.load()
    width, height = tile.size
    for y in range(height):
        a, b = pixels[0, y], pixels[width - 1, y]
        seam = tuple((left + right) // 2 for left, right in zip(a, b))
        for x in (0, width - 1):
            pixels[x, y] = seam
        for x in (1, width - 2):
            pixels[x, y] = tuple((3 * value + border) // 4 for value, border in zip(pixels[x, y], seam))
    return tile.transpose(Image.Transpose.TRANSPOSE) if axis == 1 else tile


def swatch(source, col, row, size, ramp):
    cropped = cell(source, col, row, inset=9)
    tile = cropped.resize((size, size), Image.Resampling.BOX).convert("RGB")
    tile = palette(tile, ramp, smooth=ramp == MEADOW)
    return toroidal_edges(toroidal_edges(tile, 0), 1)


def meadow_pattern(source):
    swatch_image = cell(source, 0, 1, inset=9)
    canvas = palette(swatch_image.resize((128, 128), Image.Resampling.BOX),
                     ("#6b8341", "#708944", "#758e48"), smooth=True).convert("RGBA")
    donor = palette(swatch_image.resize((96, 96), Image.Resampling.BOX), MEADOW)
    light = {ImageColor.getrgb(tone) for tone in MEADOW[3:]}
    dark = ImageColor.getrgb(MEADOW[0])
    motifs = []
    for box in ((4, 5, 44, 34), (53, 34, 92, 63), (4, 61, 45, 94)):
        grass = donor.crop(box).convert("RGBA")
        pixels = grass.load()
        for y in range(grass.height):
            for x in range(grass.width):
                rgb = pixels[x, y][:3]
                if rgb in light:
                    pixels[x, y] = (*ImageColor.getrgb(MEADOW[4]), 255)
                elif rgb == dark:
                    pixels[x, y] = (*ImageColor.getrgb(MEADOW[1]), 255)
                else:
                    pixels[x, y] = (0, 0, 0, 0)
        extent = grass.getbbox()
        if extent:
            motifs.append(grass.crop(extent).resize((8, 6), Image.Resampling.NEAREST))
    if not motifs:
        raise ValueError("Shared grass swatch did not yield grass clusters")
    for i, point in enumerate(((11, 13), (73, 8), (107, 29), (39, 50), (87, 63),
                               (14, 83), (59, 103), (108, 108), (32, 118))):
        canvas.alpha_composite(motifs[i % len(motifs)], point)
    flat = canvas.convert("RGB")
    return toroidal_edges(toroidal_edges(flat, 0), 1).convert("RGBA")


def material_tiles(source):
    tiles = {}
    for name, (col, row) in MATERIALS.items():
        ramp = SURFACE_PALETTES.get(name, STONE if name.startswith("weathered_") else WOOD)
        tiles[name] = swatch(source, col, row, TILE, ramp)
    return tiles


def horizontal_run(sprite, x0, x1, grain, fence):
    d = ImageDraw.Draw(sprite)
    if fence:
        for y in (15, 21):
            d.rectangle((x0, y, x1, y + 3), fill=INK)
            d.line((x0, y + 1, x1, y + 1), fill=CAP)
            d.line((x0, y + 2, x1, y + 2), fill=RIM)
        return
    span = x1 - x0 + 1
    face = grain.crop((0, 5, TILE, 19)).resize((TILE, 12), Image.Resampling.NEAREST)
    sprite.paste(face.crop((x0, 0, x0 + span, 12)), (x0, 13))
    d.line((x0, 24, x1, 24), fill=INK)
    d.line((x0, 23, x1, 23), fill=BARK)
    d.rectangle((x0, 10, x1, 12), fill=CAP)
    d.line((x0, 10, x1, 10), fill=HIGHLIGHT)
    d.line((x0, 12, x1, 12), fill=RIM)
    for x in range(x0, x1 + 1):
        if x % 5 == 1:
            d.line((x, 13, x, 22), fill=BARK)
        if x % 10 == 3:
            d.point((x, 14), fill=INK)


def vertical_run(sprite, y0, y1, fence):
    d = ImageDraw.Draw(sprite)
    if fence:
        d.rectangle((14, y0, 18, y1), fill=INK)
        d.line((15, y0, 15, y1), fill=HIGHLIGHT)
        d.line((16, y0, 17, y1), fill=RIM)
        return
    d.rectangle((13, y0, 19, y1), fill=INK)
    d.line((14, y0, 14, y1), fill=HIGHLIGHT)
    d.rectangle((15, y0, 17, y1), fill=CAP)
    d.line((18, y0, 18, y1), fill=BARK)
    for y in range(y0, y1 + 1):
        if y % 9 == 3:
            d.point((16, y), fill=RIM)


def post(sprite, x, y, fence=False):
    d = ImageDraw.Draw(sprite)
    height = 12 if fence else 15
    d.rectangle((x - 3, y - height, x + 3, y), fill=INK)
    d.rectangle((x - 2, y - height + 2, x + 1, y - 2), fill=RIM)
    d.line((x - 2, y - height + 3, x - 2, y - 3), fill=CAP)
    d.line((x + 1, y - height + 3, x + 1, y - 2), fill=BARK)
    d.rectangle((x - 3, y - height, x + 2, y - height + 3), fill=CAP)
    d.line((x - 2, y - height, x + 1, y - height), fill=HIGHLIGHT)
    d.point((x, y - height + 2), fill=RIM)


def enclosure(mask, grain, fence):
    sprite = Image.new("RGBA", (TILE, TILE))
    if mask & EDGES["N"]:
        vertical_run(sprite, 0, 20, fence)
    if mask & EDGES["W"]:
        horizontal_run(sprite, 0, 16, grain, fence)
    if mask & EDGES["E"]:
        horizontal_run(sprite, 15, 31, grain, fence)
    if mask & EDGES["S"]:
        vertical_run(sprite, 21, 31, fence)
    # Corner, junction and endpoint meet the same post registration point.
    post(sprite, 16, 24, fence)
    return sprite


def wall_plank_face(sprite, mask, grain):
    """Make the façade and the narrow return meet at the same centerline."""
    d=ImageDraw.Draw(sprite)
    west,east=bool(mask&EDGES["W"]),bool(mask&EDGES["E"])
    north,south=bool(mask&EDGES["N"]),bool(mask&EDGES["S"])
    if not (west or east) and (north or south):
        # Side elevation is a narrow, uninterrupted profile, not stacked boxes.
        d.rectangle((11,5,20,62),fill=INK);d.rectangle((12,6,18,60),fill=BARK)
        d.rectangle((13,8,16,58),fill=RIM);d.line((13,9,13,57),fill=CAP);d.line((17,7,17,59),fill=INK)
        d.rectangle((10,3,21,8),fill=INK);d.rectangle((11,4,19,6),fill=CAP);d.line((12,4,18,4),fill=HIGHLIGHT)
        d.rectangle((10,58,21,63),fill=INK);d.line((12,59,19,59),fill=CAP)
        return sprite
    # At a turn, the front face meets a centered return at x=16. This makes
    # cap and sill trace the same L instead of continuing past the side wall.
    face_left = 16 if (north or south) and not west else 0
    face_right = 16 if (north or south) and not east else 31
    def front_panel(left, right):
        if left > right:
            return
        d.rectangle((left,5,right,62),fill=INK);d.rectangle((left,8,right,58),fill=BARK)
        d.rectangle((left,10,right,55),fill=ImageColor.getrgb(WOOD[2 if north else 3]))
        for i,(top,bottom) in enumerate(((11,21),(22,32),(33,43),(44,53))):
            plank=grain.crop((0,(i*7)%17,32,(i*7)%17+11)).resize((right-left+1,bottom-top+1),Image.Resampling.NEAREST)
            sprite.paste(plank,(left,top));d.line((left,top,right,top),fill=HIGHLIGHT if i==0 else CAP)
            d.line((left,bottom,right,bottom),fill=INK);d.line((left+2,top+1,right-2,top+1),fill=RIM)
            if i in (1,3) and right-left >= 8:
                x=left+(right-left)//2;d.point((x,top+5),fill=BARK);d.point((x+1,top+5),fill=CAP)
    front_panel(face_left, face_right)
    # The orthogonal return is a continuous narrow beam on the same x=10..21
    # footprint used by straight N/S walls. At corners it overlaps the face
    # by six pixels, so the upper cap and lower sill close without a gap.
    if north or south:
        d.rectangle((10,5,21,62),fill=INK);d.rectangle((11,8,19,58),fill=BARK)
        d.rectangle((12,10,18,55),fill=RIM);d.line((12,11,12,54),fill=CAP)
        d.line((18,10,18,55),fill=INK)
    # Continuous cap and sill; posts are reserved for exposed ends only.
    # Cap and sill exactly follow each face endpoint, including corners.
    d.rectangle((face_left,3,face_right,10),fill=INK);d.rectangle((face_left,4,face_right,8),fill=CAP)
    d.line((face_left,4,face_right,4),fill=HIGHLIGHT);d.line((face_left,8,face_right,8),fill=RIM)
    d.rectangle((face_left,54,face_right,63),fill=INK);d.rectangle((face_left,56,face_right,60),fill=BARK);d.line((face_left,56,face_right,56),fill=CAP)
    if north or south:
        d.rectangle((10,3,21,10),fill=INK);d.rectangle((11,4,19,8),fill=CAP);d.line((12,4,18,4),fill=HIGHLIGHT)
        d.rectangle((10,54,21,63),fill=INK);d.rectangle((11,56,19,60),fill=BARK);d.line((12,56,19,56),fill=CAP)
    if not west and face_left == 0:
        d.rectangle((0,8,3,55),fill=INK);d.rectangle((1,10,2,53),fill=CAP);d.line((1,11,1,52),fill=HIGHLIGHT)
    if not east and face_right == 31:
        d.rectangle((28,8,31,55),fill=INK);d.rectangle((29,10,30,53),fill=BARK);d.line((29,11,29,52),fill=RIM)
    return sprite


def tall_wall(mask, grain):
    sprite=Image.new("RGBA",(TILE,WALL_HEIGHT),(0,0,0,0))
    return wall_plank_face(sprite,mask,grain)


def tall_door(axis, opened, grain):
    """Full-height inset doorway; NS state uses a side-projected silhouette."""
    sprite=Image.new("RGBA",(TILE,WALL_HEIGHT),(0,0,0,0));d=ImageDraw.Draw(sprite)
    if axis=="north_south":
        # Narrow 10px side elevation centered over the same 32px ground cell.
        d.rectangle((11,4,20,63),fill=INK);d.rectangle((12,7,19,59),fill=BARK)
        d.rectangle((13,9,18,57),fill=RIM);d.line((13,10,13,56),fill=CAP);d.line((17,10,17,56),fill=INK)
        d.rectangle((10,3,21,10),fill=INK);d.rectangle((11,4,19,7),fill=CAP);d.line((12,4,18,4),fill=HIGHLIGHT)
        d.rectangle((10,57,21,63),fill=INK);d.line((12,58,19,58),fill=CAP)
        d.rectangle((13,12,18,56),fill=(31,24,21,255))
        if not opened:
            d.rectangle((13,13,18,55),fill=BARK);d.line((13,14,13,54),fill=CAP);d.line((16,14,16,54),fill=INK)
            d.rectangle((17,30,18,33),fill=HIGHLIGHT)
        else:
            d.rectangle((13,12,18,57),fill=(0,0,0,0))
            d.polygon([(17,15),(22,13),(22,55),(17,57)],fill=INK)
            d.rectangle((18,16,20,53),fill=CAP);d.line((18,17,18,52),fill=HIGHLIGHT)
            d.rectangle((17,21,21,23),fill=RIM);d.rectangle((17,47,21,49),fill=RIM)
        return sprite
    # EW façade fills the tile edges: jamb, lintel, threshold and open aperture.
    d.rectangle((0,4,31,63),fill=INK);d.rectangle((0,6,31,60),fill=BARK)
    d.rectangle((0,3,31,12),fill=INK);d.rectangle((0,5,31,9),fill=CAP)
    d.line((0,5,31,5),fill=HIGHLIGHT);d.line((0,9,31,9),fill=RIM)
    d.rectangle((0,57,31,63),fill=INK);d.rectangle((0,59,31,61),fill=BARK)
    d.rectangle((0,10,2,58),fill=INK);d.rectangle((1,11,2,56),fill=CAP);d.line((1,12,1,55),fill=HIGHLIGHT)
    d.rectangle((29,10,31,58),fill=INK);d.rectangle((29,11,30,56),fill=BARK);d.line((30,12,30,55),fill=RIM)
    d.rectangle((3,11,28,57),fill=(28,22,20,255))
    d.rectangle((2,10,29,14),fill=INK);d.rectangle((3,11,28,12),fill=CAP);d.line((4,11,27,11),fill=HIGHLIGHT)
    d.rectangle((2,56,29,60),fill=INK);d.line((3,57,28,57),fill=CAP)
    if not opened:
        # 26px doorway with substantial jambs and native human height.
        d.rectangle((3,14,28,55),fill=INK);d.rectangle((4,15,27,54),fill=BARK)
        d.rectangle((5,16,8,53),fill=CAP);d.rectangle((9,16,14,53),fill=RIM)
        d.rectangle((15,16,20,53),fill=CAP);d.rectangle((21,16,26,53),fill=BARK)
        d.line((8,16,8,53),fill=INK);d.line((14,16,14,53),fill=INK);d.line((20,16,20,53),fill=INK)
        d.rectangle((4,25,27,28),fill=RIM);d.line((5,25,26,25),fill=HIGHLIGHT)
        d.rectangle((4,45,27,48),fill=INK);d.line((5,46,26,46),fill=BARK)
        knob=20 if axis=="east_west" else 10
        d.rectangle((knob,33,knob+2,36),fill=INK);d.point((knob+1,34),fill=HIGHLIGHT)
        for y in (19,49):d.rectangle((3,y,5,y+3),fill=INK);d.point((4,y+1),fill=RIM)
    else:
        # Clear the actual wall pixels so runtime shows the interior floor through the passage.
        d.rectangle((3,14,28,55),fill=(0,0,0,0))
        if axis=="east_west":
            d.polygon([(3,15),(7,13),(7,54),(3,56)],fill=INK);d.rectangle((4,16,5,53),fill=CAP)
            d.line((4,17,4,52),fill=HIGHLIGHT);d.rectangle((3,21,7,23),fill=RIM);d.rectangle((3,47,7,49),fill=RIM)
        else:
            d.polygon([(24,13),(28,15),(28,56),(24,54)],fill=INK);d.rectangle((26,16,27,53),fill=BARK)
            d.line((27,17,27,52),fill=CAP);d.rectangle((24,21,28,23),fill=RIM);d.rectangle((24,47,28,49),fill=RIM)
    return sprite


def wide_door(axis, opened):
    """A wide two-cell EW opening or a two-cell-deep edge-on NS gate."""
    if axis == "east_west":
        sprite = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
        d = ImageDraw.Draw(sprite)
        # Two-cell wall face with its full-width cap and sill.
        d.rectangle((0, 4, 63, 63), fill=INK)
        d.rectangle((0, 6, 63, 60), fill=BARK)
        d.rectangle((0, 3, 63, 12), fill=INK)
        d.rectangle((0, 5, 63, 9), fill=CAP)
        d.line((0, 5, 63, 5), fill=HIGHLIGHT)
        d.line((0, 9, 63, 9), fill=RIM)
        d.rectangle((0, 57, 63, 63), fill=INK)
        d.rectangle((0, 59, 63, 61), fill=BARK)
        # Leave room for the frame and the open leaf along the left jamb.
        d.rectangle((6, 11, 57, 57), fill=(28, 22, 20, 255))
        d.rectangle((5, 10, 58, 14), fill=INK)
        d.rectangle((6, 11, 57, 12), fill=CAP)
        d.line((7, 11, 56, 11), fill=HIGHLIGHT)
        d.rectangle((5, 56, 58, 60), fill=INK)
        d.line((6, 57, 57, 57), fill=CAP)
        if opened:
            d.rectangle((6, 14, 57, 55), fill=(0, 0, 0, 0))
            # Leaf folds flush to the left jamb, with 45px clear beside it.
            d.polygon([(6, 15), (12, 13), (12, 54), (6, 56)], fill=INK)
            d.rectangle((8, 16, 10, 53), fill=CAP)
            d.line((8, 17, 8, 52), fill=HIGHLIGHT)
            d.rectangle((6, 21, 12, 23), fill=RIM)
            d.rectangle((6, 47, 12, 49), fill=RIM)
        else:
            d.rectangle((6, 14, 57, 55), fill=INK)
            d.rectangle((7, 15, 56, 54), fill=BARK)
            for x in (8, 17, 27, 37, 47, 54):
                d.rectangle((x, 16, min(x + 7, 55), 53), fill=CAP if (x // 9) % 2 == 0 else RIM)
                d.line((min(x + 7, 55), 16, min(x + 7, 55), 53), fill=INK)
            d.rectangle((7, 25, 56, 28), fill=RIM)
            d.line((8, 25, 55, 25), fill=HIGHLIGHT)
            d.rectangle((7, 45, 56, 48), fill=INK)
            d.line((8, 46, 55, 46), fill=BARK)
            d.rectangle((50, 33, 53, 36), fill=INK)
            d.point((51, 34), fill=HIGHLIGHT)
        return sprite

    sprite = Image.new("RGBA", (32, 96), (0, 0, 0, 0))
    d = ImageDraw.Draw(sprite)
    # Edge-on wall follows the 10–21 centerline through a two-cell depth.
    d.rectangle((10, 5, 21, 91), fill=INK)
    d.rectangle((11, 8, 19, 88), fill=BARK)
    d.rectangle((12, 10, 18, 85), fill=RIM)
    d.line((12, 11, 12, 84), fill=CAP)
    d.line((18, 10, 18, 85), fill=INK)
    d.rectangle((9, 3, 22, 12), fill=INK)
    d.rectangle((10, 4, 20, 8), fill=CAP)
    d.line((11, 4, 19, 4), fill=HIGHLIGHT)
    d.rectangle((9, 84, 22, 95), fill=INK)
    d.rectangle((10, 86, 20, 91), fill=BARK)
    d.line((11, 86, 19, 86), fill=CAP)
    # Narrow side-projected leaf with a clear 6px edge-on passage when open.
    d.rectangle((13, 18, 18, 81), fill=(31, 24, 21, 255))
    if opened:
        d.rectangle((13, 18, 18, 81), fill=(0, 0, 0, 0))
        d.polygon([(17, 20), (24, 18), (24, 79), (17, 81)], fill=INK)
        d.rectangle((21, 22, 22, 77), fill=CAP)
        d.line((22, 23, 22, 76), fill=HIGHLIGHT)
        d.rectangle((17, 27, 23, 29), fill=RIM)
        d.rectangle((17, 70, 23, 72), fill=RIM)
    else:
        d.rectangle((13, 19, 18, 80), fill=BARK)
        d.line((13, 20, 13, 79), fill=CAP)
        d.line((16, 20, 16, 79), fill=INK)
        d.rectangle((17, 43, 18, 46), fill=HIGHLIGHT)
    return sprite


def pack_cells(cells, columns, cell_size=(TILE, TILE)):
    cell_width, cell_height = cell_size
    atlas = Image.new("RGBA", (columns * cell_width, ((len(cells) + columns - 1) // columns) * cell_height))
    regions = []
    for i, (name, tile) in enumerate(cells):
        x, y = (i % columns) * cell_width, (i // columns) * cell_height
        if tile.size != cell_size:
            raise ValueError(f"{name} has size {tile.size}; expected {cell_size}")
        atlas.paste(tile, (x, y))
        regions.append({"id": name, "region": [x, y, cell_width, cell_height]})
    return atlas, regions


def pack_gate_atlas(wood):
    """Keep legacy 32x64 rects byte-position stable, then append large footprints."""
    legacy = [(f"{axis}_{state}", tall_door(axis, state == "open", wood))
              for axis in ("east_west", "north_south") for state in ("closed", "open")]
    wide = [(f"{axis}_wide_{state}", wide_door(axis, state == "open"))
            for axis in ("east_west", "north_south") for state in ("closed", "open")]
    atlas = Image.new("RGBA", (128, 224), (0, 0, 0, 0))
    regions = []
    for i, (name, tile) in enumerate(legacy):
        x = (i % 4) * TILE
        atlas.alpha_composite(tile, (x, 0))
        regions.append({"id": name, "region": [x, 0, TILE, WALL_HEIGHT]})
    placements = ((0, 64), (64, 64), (0, 128), (32, 128))
    for (name, tile), (x, y) in zip(wide, placements):
        atlas.alpha_composite(tile, (x, y))
        regions.append({"id": name, "region": [x, y, *tile.size]})
    return atlas, regions


def generate():
    source = Image.open(SOURCE).convert("RGB")
    mats = material_tiles(source)
    for name, tile in mats.items():
        for i in range(TILE):
            if tile.getpixel((0, i)) != tile.getpixel((31, i)) or tile.getpixel((i, 0)) != tile.getpixel((i, 31)):
                raise ValueError(f"Opposite tile edge mismatch for {name}")
    wood = mats["oak_boards_east_west"]
    sets = {
        "surfaces": (list(mats.items()), 4),
        "timber_walls": ([(f"mask_{mask:02x}", tall_wall(mask, wood)) for mask in range(16)], 4, (TILE, WALL_HEIGHT)),
        "rail_fences": ([(f"mask_{mask:02x}", enclosure(mask, wood, True)) for mask in range(16)], 4),
    }
    files, names = {}, {}
    for key, config in sets.items():
        cells, columns = config[:2]
        cell_size = config[2] if len(config) > 2 else (TILE, TILE)
        files[key + ".png"], names[key] = pack_cells(cells, columns, cell_size)
    files["wood_gates.png"], names["wood_gates"] = pack_gate_atlas(wood)
    files["meadow_pattern.png"] = meadow_pattern(source)
    return files, {
        "tile_size": TILE, "cardinal_bits": EDGES, "atlases": names,
        "meadow_pattern": {"file": "meadow_pattern.png", "grid": [4, 4], "repeat_from_world_origin": True},
    }


def water_material():
    source = Image.open(SOURCE).convert("RGB")
    sample = swatch(source, 3, 2, 64, WATER_RAMP)
    waves = ImageOps.colorize(ImageOps.autocontrast(sample.convert("L"), cutoff=5), WATER_RAMP[1], WATER_RAMP[3])
    waves = Image.blend(waves, Image.new("RGB", waves.size, WATER_RAMP[2]), .42).convert("RGBA")
    frames = Image.new("RGBA", (256, 64))
    for i, shift in enumerate((0, 1, 2, 1)):
        frames.paste(ImageChops.offset(waves, shift, -shift), (64 * i, 0))

    banks = Image.open(WATER / "water_autotile.png").convert("RGBA")
    interior = Image.new("L", banks.size)
    for y in range(banks.height):
        for x in range(banks.width):
            red, green, blue, alpha = banks.getpixel((x, y))
            if green - red >= 16 and blue - red >= 12:
                interior.putpixel((x, y), alpha)
    return {"water_surface_frames.png": frames, "water_fill_mask.png": interior.convert("RGBA")}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    files, manifest = generate()
    layers = water_material()
    text = json.dumps(manifest, ensure_ascii=False, indent=2) + "\n"
    if options.check:
        for name, image in files.items():
            if Image.open(OUT / name).convert("RGBA").tobytes() != image.tobytes():
                raise SystemExit(f"Creative town atlas differs: {name}")
        for name, expected in layers.items():
            if Image.open(WATER / name).convert("RGBA").tobytes() != expected.tobytes():
                raise SystemExit(f"Creative town water material differs: {name}")
        if (OUT / "manifest.json").read_text() != text:
            raise SystemExit("Creative town building manifest differs")
    else:
        OUT.mkdir(parents=True, exist_ok=True)
        for name, image in files.items():
            image.save(OUT / name, optimize=True)
        for name, layer in layers.items():
            layer.save(WATER / name, optimize=True)
        (OUT / "manifest.json").write_text(text)
    print("Verified 12 surfaces, a 4×4 meadow repeat, 16 tall wall masks, 16 fence masks, four legacy and four wide gate states, and a four-frame water surface.")


if __name__ == "__main__":
    main()
