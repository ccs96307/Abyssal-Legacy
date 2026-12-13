#!/usr/bin/env python3
"""Paint 48-pixel wall surrounds from the eight neighboring floor cells."""
from __future__ import annotations

import argparse
from functools import lru_cache
from pathlib import Path

from PIL import Image

TILE = 48
COLUMNS = 16
OUT = Path(__file__).resolve().parents[3] / "godot/Assets/Art/DungeonTiles/JoinedWalls.png"

# The projected face north of the room is higher than the rear coping seen
# south of it. Side returns expose the thickness of the wall.
NEIGHBORS = ((0, -1), (1, 0), (0, 1), (-1, 0),
             (1, -1), (1, 1), (-1, 1), (-1, -1))
SIDE_WIDTH = 24
FRONT_HEIGHT = 39
REAR_WIDTH = 18


def shade(color, amount):
    return tuple(max(0, min(255, value + amount)) for value in color)


def stone_face(x, y):
    """Courses align on the 48-pixel grid, and the first stone spans a tile seam."""
    row = y // 12
    u = (x + 5 + 11 * (row % 2)) % 48
    boundary = (0, 16, 33, 48) if row % 2 == 0 else (0, 21, 35, 48)
    brick = 0 if u < boundary[1] else 1 if u < boundary[2] else 2
    along = u - boundary[brick]
    down = y % 12
    variation = ((brick * 7 + row * 5) % 15) - 7
    stone = shade((91, 101, 106), variation)
    chip = ((x * 19) ^ (y * 13) ^ (x * y * 3)) % 43
    if down == 0 or along == 0:
        return (42, 49, 55)
    if down == 1:
        return shade(stone, 17 if along > 1 else 6)
    if down >= 10:
        return shade(stone, -15 if down == 11 else -9)
    if along == 1:
        return shade(stone, 10)
    return shade(stone, 8 if chip == 0 else -8 if chip <= 3 else 0)


def coping(x, y, coordinate, distance, width, east_facing=False):
    """Muted slate caps with bevels and intermittent slab joints."""
    u = (coordinate + 5) % 16
    depth = width - 1 - distance
    chip = ((x * 11) ^ (y * 31)) % 29 == 0
    slate = (120, 129, 124) if not east_facing else (106, 117, 116)
    if depth <= 0:
        return (62, 72, 77)
    if depth <= 2:
        return shade(slate, 23 - depth * 4)
    if u == 0:
        return shade(slate, -24)
    if u == 1:
        return shade(slate, 11)
    return shade(slate, (coordinate // 16 % 3 - 1) * 4 + (8 if chip else 0))


def nearest_floor(mask, x, y):
    best = None
    for index, (dx, dy) in enumerate(NEIGHBORS):
        if not mask & (1 << index):
            continue
        horizontal = TILE - 1 - x if dx > 0 else x if dx < 0 else 0
        vertical = TILE - 1 - y if dy > 0 else y if dy < 0 else 0
        y_width = FRONT_HEIGHT if dy > 0 else REAR_WIDTH
        h = horizontal / SIDE_WIDTH
        v = vertical / y_width
        # The smaller term adds a restrained bevel to outside corners while
        # preserving the exact profile where both tiles meet.
        distance = max(h, v) + min(h, v) * 0.16
        if distance >= 1 or (best is not None and distance >= best[0]):
            continue
        if dy and (not dx or v >= h):
            best = (distance, dy, 0, vertical, y_width)
        else:
            best = (distance, 0, dx, horizontal, SIDE_WIDTH)
    return best


@lru_cache
def wall_tile(mask):
    tile = Image.new("RGBA", (TILE, TILE))
    if mask == 0:
        return tile
    pixels = tile.load()
    for y in range(TILE):
        for x in range(TILE):
            hit = nearest_floor(mask, x, y)
            if hit is None:
                continue
            normalized, vertical, horizontal, distance, width = hit
            if normalized > 0.976:
                color = (53, 64, 70)
            elif distance <= 1:
                color = (49, 55, 62) if vertical > 0 else (57, 66, 70)
            elif vertical > 0 and distance <= 25:
                color = shade(stone_face(x, y), -9 if distance <= 4 else 0)
            elif horizontal and distance <= 7:
                color = shade(stone_face(x, y), -21 if horizontal > 0 else -11)
            elif vertical > 0 and distance == 26:
                color = (60, 71, 75)
            else:
                color = coping(x, y, x if vertical else y, distance, width, horizontal > 0)
            pixels[x, y] = (*color, 255)
    return tile


def mask_at(cell, floors):
    x, y = cell
    return sum(1 << i for i, (dx, dy) in enumerate(NEIGHBORS) if (x + dx, y + dy) in floors)


def verify_shared_edges():
    """Check both sides of every feasible join between two adjacent solid cells."""
    for (dx, dy) in ((1, 0), (0, 1)):
        neighbor = (dx, dy)
        around = set(NEIGHBORS) | {(x + dx, y + dy) for x, y in NEIGHBORS}
        cells = sorted(around - {(0, 0), neighbor})
        for arrangement in range(1 << len(cells)):
            floors = {cell for i, cell in enumerate(cells) if arrangement & (1 << i)}
            first = mask_at((0, 0), floors)
            second = mask_at(neighbor, floors)
            a = wall_tile(first).load()
            b = wall_tile(second).load()
            for offset in range(TILE):
                p = a[TILE - 1, offset] if dx else a[offset, TILE - 1]
                q = b[0, offset] if dx else b[offset, 0]
                assert p[3] == q[3], (dx, dy, first, second, offset)


def build():
    atlas = Image.new("RGBA", (COLUMNS * TILE, COLUMNS * TILE))
    for mask in range(256):
        tile = wall_tile(mask)
        assert (tile.getbbox() is None) == (mask == 0), mask
        atlas.paste(tile, (mask % COLUMNS * TILE, mask // COLUMNS * TILE))
    # A one-tile partition between two corridors is a single piece of masonry.
    for opposite_sides in ((1 << 1) | (1 << 3), (1 << 0) | (1 << 2)):
        assert wall_tile(opposite_sides).getchannel("A").getextrema() == (255, 255)
    verify_shared_edges()
    return atlas


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="verify the checked-in PNG")
    args = parser.parse_args()
    atlas = build()
    if args.check:
        with Image.open(OUT) as existing:
            if existing.size != atlas.size or existing.convert("RGBA").tobytes() != atlas.tobytes():
                raise SystemExit(f"Generated wall atlas differs from {OUT}")
        print(f"Verified all 255 wall masks and shared edge profiles in {OUT.name}.")
    else:
        atlas.save(OUT, optimize=True)
        print(f"Wrote {OUT.name} and verified shared edge profiles.")


if __name__ == "__main__":
    main()
