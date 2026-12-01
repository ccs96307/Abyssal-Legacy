#!/usr/bin/env python3
"""Build clean, frame-aligned walk/idle sheets from the authored hero charset.

Each output cell is copied whole from an original RPG Maker pose. Idle repeats
the centered c1 pose; walking steps through the authored c0/c1/c2/c1 poses twice.
Only old grayscale sword pixels are separated into the legacy weapon mask.
"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets" / "Art" / "CharactersRpgMaker"
SOURCE = ASSETS / "$Wanderer_no_weapon.png"  # retained for dimension validation
ORIGINAL = ASSETS / "$Wanderer.png"
WEAPON = ASSETS / "$Wanderer_weapon_mask.png"
OUT = ASSETS / "wanderer_motion_walk.png"
OUT_WEAPON = ASSETS / "wanderer_motion_weapon.png"
CELL = 48
COLUMNS = 12
POSES = (0, 0, 1, 1, 2, 2, 1, 1)

# The old polygon misses the outer tip pixels in a few authored poses. Extend
# only through the lower outboard blade lane, then require neutral blade colors.
BLADE_LANES = (
    (6, 29, 16, 41),  # down
    (7, 28, 17, 38),  # left
    (25, 28, 40, 41), # right
    (29, 29, 39, 41), # up
)


def blade_pixel(color: tuple[int, int, int, int]) -> bool:
    r, g, b, a = color
    return a > 0 and max(r, g, b) - min(r, g, b) <= 20


def build(output_path: Path, blade_only: bool) -> None:
    original = Image.open(ORIGINAL).convert("RGBA")
    old_mask = Image.open(WEAPON).convert("RGBA")
    source = Image.open(SOURCE).convert("RGBA")
    if original.size != (144, 192) or old_mask.size != original.size or source.size != original.size:
        raise ValueError(f"Expected 144x192 source sheets, got {original.size}, {old_mask.size}, {source.size}")

    output = Image.new("RGBA", (CELL * COLUMNS, CELL * 4), (0, 0, 0, 0))
    for row in range(4):
        x0, y0, x1, y1 = BLADE_LANES[row]
        for frame in range(COLUMNS):
            pose = 1 if frame >= 8 else POSES[frame]
            sx = pose * CELL
            cell = original.crop((sx, row * CELL, sx + CELL, (row + 1) * CELL))
            mask = old_mask.crop((sx, row * CELL, sx + CELL, (row + 1) * CELL))
            pixels, mask_pixels = cell.load(), mask.load()
            clean_body = cell.copy()
            clean_pixels = clean_body.load()
            clean_blade = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
            blade_pixels = clean_blade.load()
            for y in range(CELL):
                for x in range(CELL):
                    color = pixels[x, y]
                    in_lane = x0 <= x < x1 and y0 <= y < y1
                    if (mask_pixels[x, y][3] or in_lane) and blade_pixel(color):
                        blade_pixels[x, y] = color
                        clean_pixels[x, y] = (0, 0, 0, 0)
            output.alpha_composite(clean_blade if blade_only else clean_body, (frame * CELL, row * CELL))
    output.save(output_path, optimize=False)


if __name__ == "__main__":
    build(OUT, False)
    build(OUT_WEAPON, True)
    print(f"Wrote {OUT} and {OUT_WEAPON}")
