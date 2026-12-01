#!/usr/bin/env python3
"""Assemble a sample from the exact runtime cells and validate atlas contracts."""
from pathlib import Path
import json

from PIL import Image

ART = Path(__file__).resolve().parent
OUT = ART.parents[1] / "godot/Assets/Art/CreativeTown"
CELL = 32
CARDINAL = ((0, -1), (1, 0), (0, 1), (-1, 0))
WATER_NEIGHBORS = ((0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1))
WOOD_STAGES = {
    "sapling": ((32, 40), (16, 40)),
    "young_tree": ((64, 64), (32, 64)),
    "mature_tree": ((96, 96), (48, 96)),
    "stump": ((32, 24), (16, 24)),
}


def part(atlas, region):
    x, y, w, h = region
    assert w in (CELL, CELL * 2) and h in (CELL, CELL * 2, CELL * 3) and x % CELL == y % CELL == 0
    assert x + w <= atlas.width and y + h <= atlas.height
    return atlas.crop((x, y, x + w, y + h))


def wall_mask(members, x, y):
    return sum(1 << i for i, (dx, dy) in enumerate(CARDINAL) if (x + dx, y + dy) in members)


def water_mask(members, x, y):
    bits = [(x + dx, y + dy) in members for dx, dy in WATER_NEIGHBORS]
    for i in (1, 3, 5, 7):
        bits[i] = bits[i] and bits[i - 1] and bits[(i + 1) % 8]
    return sum(1 << i for i, bit in enumerate(bits) if bit)


def rectangle(left, top, right, bottom):
    return {(x, y) for y in range(top, bottom + 1) for x in range(left, right + 1)}


def outline(left, top, right, bottom):
    return rectangle(left, top, right, bottom) - rectangle(left + 1, top + 1, right - 1, bottom - 1)


def render():
    building = OUT / "Building"
    manifest = json.loads((building / "manifest.json").read_text())
    tiles = {}
    for name, regions in manifest["atlases"].items():
        atlas = Image.open(building / (name + ".png")).convert("RGBA")
        tiles[name] = {c["id"]: part(atlas, c["region"]) for c in regions}
    assert [len(tiles[name]) for name in ("surfaces", "timber_walls", "rail_fences", "wood_gates")] == [12, 16, 16, 8]
    water_folder = OUT / "Water"
    water_manifest = json.loads((water_folder / "manifest.json").read_text())
    atlas = Image.open(water_folder / water_manifest["file"]).convert("RGBA")
    water = {item["mask"]: part(atlas, item["pixel_rect"]) for item in water_manifest["tiles"]}
    possible = {water_mask({delta for bit, delta in enumerate(WATER_NEIGHBORS) if raw & 1 << bit}, 0, 0)
                for raw in range(256)}
    assert water.keys() == possible and len(water) == 47
    assert all(tile.getbbox() and tile.getchannel("A").getextrema()[1] == 255 for tile in water.values())

    ground = tiles["surfaces"]
    meadow = Image.open(building / manifest["meadow_pattern"]["file"]).convert("RGBA")
    waves = Image.open(water_folder / "water_surface_frames.png").convert("RGBA")
    fill = Image.open(water_folder / "water_fill_mask.png").convert("L")
    water_regions = {item["mask"]: item["pixel_rect"] for item in water_manifest["tiles"]}
    world = Image.new("RGBA", (28 * CELL, 17 * CELL))

    def stamp(tile, point):
        x, y = point
        world.alpha_composite(tile, (x * CELL, y * CELL))

    def stamp_tall(tile, point):
        # Elevated walls and doors share the tile's ground anchor and rise above it.
        x, y = point
        world.alpha_composite(tile, (x * CELL, (y + 1) * CELL - tile.height))

    for x, y in rectangle(0, 0, 27, 16):
        stamp(part(meadow, [(x % 4) * CELL, (y % 4) * CELL, CELL, CELL]), (x, y))
    for point in rectangle(5, 10, 8, 10) | rectangle(6, 11, 7, 12) | rectangle(7, 13, 14, 13):
        stamp(ground["dirt_path"], point)
    for point in rectangle(3, 4, 9, 8):
        stamp(ground["oak_boards_east_west"], point)
    for point in rectangle(11, 6, 13, 8):
        stamp(ground["weathered_boards_north_south"], point)
    for point in rectangle(16, 11, 22, 14):
        stamp(ground["tilled_soil"], point)
    for point in rectangle(15, 15, 23, 15):
        stamp(ground["limestone_paving"], point)

    pond = rectangle(17, 3, 22, 6) | rectangle(18, 2, 21, 7) | {(16, 4), (16, 5), (23, 4), (23, 5)}
    pond |= {(20, 8), (20, 9), (21, 9), (22, 9), (23, 9)}
    pond |= rectangle(23, 9, 24, 11) | {(25, 10), (24, 12)}
    for point in pond:
        mask = water_mask(pond, *point)
        stamp(water[mask], point)
        x, y = point
        material = part(waves, [(x % 2) * CELL, (y % 2) * CELL, CELL, CELL])
        material.putalpha(part(fill, water_regions[mask]))
        stamp(material, point)

    timber = (outline(2, 3, 10, 9) - {(6, 9), (7, 9)}) | {(11, 9), (12, 9), (13, 9), (13, 8), (13, 7), (13, 6)}
    fence = outline(15, 10, 23, 15) - {(19, 10), (20, 10), (21, 10), (22, 10), (23, 10), (23, 11)}
    for points, name, gateway in ((timber, "timber_walls", {(6, 9), (7, 9)}), (fence, "rail_fences", {(18, 15)})):
        for point in sorted(points, key=lambda p: p[1]):
            if name == "timber_walls":
                stamp_tall(tiles[name][f"mask_{wall_mask(points | gateway, *point):02x}"], point)
            else:
                stamp(tiles[name][f"mask_{wall_mask(points, *point):02x}"], point)
    # Wide two-cell gate replaces the two removed wall cells at the entrance.
    gate = tiles["wood_gates"]["east_west_wide_open"]
    world.alpha_composite(gate, (6 * CELL, 10 * CELL - gate.height))

    for name, point in (("mature_tree", (11, 3)), ("mature_tree", (24, 3)), ("young_tree", (26, 7)),
                        ("young_tree", (2, 13)), ("sapling", (8, 13)), ("sapling", (10, 14)),
                        ("sapling", (9, 15)), ("stump", (12, 14)), ("mature_tree", (4, 16))):
        sprite = Image.open(OUT / "Plants" / (name + ".png")).convert("RGBA")
        size, anchor = WOOD_STAGES[name]
        assert sprite.size == size and sprite.getchannel("A").getextrema() == (0, 255)
        x, y = point
        world.alpha_composite(sprite, (x * CELL + CELL // 2 - anchor[0], (y + 1) * CELL - anchor[1]))
    return world.convert("RGB")


if __name__ == "__main__":
    output = ART / "preview/construction-grid.png"
    output.parent.mkdir(parents=True, exist_ok=True)
    render().save(output, optimize=True)
    print("Verified and composited all tile sets and plant anchors.")
