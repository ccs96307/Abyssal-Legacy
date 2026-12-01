#!/usr/bin/env python3
"""Pack the 12-frame four-way bald LPC roll atlas from native LPC cels and pose keys."""
from __future__ import annotations
import argparse
from pathlib import Path
from PIL import Image

PROJECT = Path(__file__).resolve().parents[2]
ART = PROJECT / 'godot/Assets/Art/SwordReference'
REF = PROJECT / 'art-v3/reference-rolls'
OUTPUT = ART / 'lpc_roll.png'
CELL = 128
DIRECTIONS = [('down', 0), ('left', 1), ('right', 2), ('up', 3)]
# Pose sequence uses the approved LPC roll cels for wind-up, hand plant and recovery,
# with the generated heel-over-back keys in the part of the roll that needed a readable arc.
ROLL_POSES = [
    ('idle', 0), ('old', 0), ('old', 1), ('old', 2), ('old', 3),
    ('key', 1), ('key', 2), ('old', 4), ('key', 3), ('old', 5),
    ('idle', 1), ('idle', 0),
]


def load_rgba(path: Path) -> Image.Image:
    return Image.open(path).convert('RGBA')


def source_cell(sheet: Image.Image, frame: int, direction: int) -> Image.Image:
    return sheet.crop((frame * CELL, direction * CELL, (frame + 1) * CELL, (direction + 1) * CELL))


def largest_sprite(image: Image.Image) -> Image.Image:
    """Discard generated red guide pixels and detached dust; keep the connected figure."""
    image = image.convert('RGBA')
    w, h = image.size
    px = image.load()
    active = bytearray(w * h)
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            red_guide = r > 190 and g < 105 and b < 105 and r > g * 1.7
            active[y * w + x] = int(a > 8 and not red_guide)
    seen = bytearray(w * h)
    best = []
    best_box = (0, 0, 0, 0)
    for start, on in enumerate(active):
        if not on or seen[start]:
            continue
        todo = [start]
        seen[start] = 1
        comp = []
        minx, miny, maxx, maxy = w, h, 0, 0
        while todo:
            idx = todo.pop()
            x = idx % w; y = idx // w
            comp.append(idx)
            minx, miny = min(minx, x), min(miny, y)
            maxx, maxy = max(maxx, x + 1), max(maxy, y + 1)
            for ny in range(max(0, y - 1), min(h, y + 2)):
                base = ny * w
                for nx in range(max(0, x - 1), min(w, x + 2)):
                    j = base + nx
                    if active[j] and not seen[j]:
                        seen[j] = 1
                        todo.append(j)
        if len(comp) > len(best):
            best = comp
            best_box = (minx, miny, maxx, maxy)
    if not best:
        raise ValueError('Pose donor cell contains no sprite pixels')
    # Copy only the winning component into the crop, clearing all detached edge noise.
    x0, y0, x1, y1 = best_box
    clean = Image.new('RGBA', (x1 - x0, y1 - y0), (0, 0, 0, 0))
    dst = clean.load()
    for idx in best:
        x = idx % w; y = idx // w
        r, g, b, a = px[x, y]
        dst[x - x0, y - y0] = (r, g, b, a)
    return clean


def donor_cell(sheet: Image.Image, col: int, row: int) -> Image.Image:
    x0, x1 = col * sheet.width // 4, (col + 1) * sheet.width // 4
    y0, y1 = row * sheet.height // 2, (row + 1) * sheet.height // 2
    return largest_sprite(sheet.crop((x0, y0, x1, y1)))


def palette_from_lpc(*sheets: Image.Image) -> list[tuple[int, int, int]]:
    colors = {p[:3] for sheet in sheets for p in sheet.get_flattened_data() if p[3] > 0}
    return sorted(colors)


def nearest_palette(image: Image.Image, palette: list[tuple[int, int, int]]) -> Image.Image:
    """Map every donor pixel to an exact LPC palette color; keep transparent pixels clean."""
    lookup: dict[tuple[int, int, int], tuple[int, int, int, int]] = {}
    result = Image.new('RGBA', image.size, (0, 0, 0, 0))
    src, dst = image.load(), result.load()
    for y in range(image.height):
        for x in range(image.width):
            r, g, b, a = src[x, y]
            if a <= 8:
                continue
            # Red specks and fringe have already been removed by component filtering.
            key = (r, g, b)
            mapped = lookup.get(key)
            if mapped is None:
                color = min(palette, key=lambda p: (r-p[0])**2 + (g-p[1])**2 + (b-p[2])**2)
                mapped = (*color, 255)
                lookup[key] = mapped
            dst[x, y] = mapped
    return result


def place_donor(cell: Image.Image, scale: float, baseline: int = 94) -> Image.Image:
    # One fixed factor per donor family. Baseline and center are anchored identically to old LPC roll cels.
    scaled = cell.resize((max(1, round(cell.width * scale)), max(1, round(cell.height * scale))), Image.Resampling.NEAREST)
    out = Image.new('RGBA', (CELL, CELL), (0, 0, 0, 0))
    x = (CELL - scaled.width) // 2
    y = baseline - scaled.height
    out.alpha_composite(scaled, (x, y))
    return out


def build() -> Image.Image:
    idle = load_rgba(ART / 'lpc_idle.png')
    old = load_rgba(ART / 'slash_roll.png')
    if idle.size != (256, 512) or old.size != (768, 512):
        raise ValueError(f'Unexpected LPC source sizes: idle={idle.size}, roll={old.size}')
    side_keys = load_rgba(REF / 'lpc_side_roll_keys.png')
    vertical_keys = load_rgba(REF / 'lpc_vertical_roll_keys.png')
    palette = palette_from_lpc(idle, old)
    donor_key: dict[tuple[int, int], Image.Image] = {}
    for out_dir, (name, _) in enumerate(DIRECTIONS):
        donor_sheet = side_keys if name in ('left', 'right') else vertical_keys
        donor_row = {'left': 0, 'right': 1, 'down': 0, 'up': 1}[name]
        scale = 0.147 if name in ('left', 'right') else 0.132
        # Side and top/bottom inverted and heel-forward keys; up/down col0 intentionally omitted.
        for col in (1, 2, 3):
            raw = donor_cell(donor_sheet, col, donor_row)
            recolored = nearest_palette(raw, palette)
            donor_key[(out_dir, col)] = place_donor(recolored, scale)
    atlas = Image.new('RGBA', (12 * CELL, 4 * CELL), (0, 0, 0, 0))
    for di, (_, source_row) in enumerate(DIRECTIONS):
        for frame, (kind, pose) in enumerate(ROLL_POSES):
            if kind == 'idle':
                cell = source_cell(idle, pose, source_row)
            elif kind == 'old':
                # Old roll cels land at y96; shift the complete source pixels up 2px to match idle rect y94.
                cell = source_cell(old, pose, source_row)
                shifted = Image.new('RGBA', (CELL, CELL), (0, 0, 0, 0))
                shifted.alpha_composite(cell, (0, -2))
                cell = shifted
            else:
                # The two critical inversion/heel-forward keys and the hand plant are full generated pose cels.
                cell = donor_key[(di, pose)]
            atlas.alpha_composite(cell, (frame * CELL, di * CELL))
    return atlas


def verify(atlas: Image.Image) -> None:
    idle = load_rgba(ART / 'lpc_idle.png')
    if atlas.size != (1536, 512):
        raise ValueError(f'Atlas must be 1536x512, got {atlas.size}')
    for di, (_, source_row) in enumerate(DIRECTIONS):
        source = source_cell(idle, 0, source_row)
        first = atlas.crop((0, di * CELL, CELL, (di + 1) * CELL))
        last = atlas.crop((11 * CELL, di * CELL, 12 * CELL, (di + 1) * CELL))
        if first.tobytes() != source.tobytes() or last.tobytes() != source.tobytes():
            raise ValueError(f'Roll endpoints are not exact idle cels for {DIRECTIONS[di][0]}')
        if first.getchannel('A').getbbox() is None or first.getchannel('A').getbbox()[3] != 94:
            raise ValueError(f'Idle ground baseline changed for {DIRECTIONS[di][0]}')
    for di, (name, _) in enumerate(DIRECTIONS):
        cells = [atlas.crop((i * CELL, di * CELL, (i + 1) * CELL, (di + 1) * CELL)) for i in range(12)]
        if len({c.tobytes() for c in cells[1:11]}) < 9:
            raise ValueError(f'Too many repeated intermediate poses for {name}')


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument('--check', action='store_true', help='verify the runtime atlas against its deterministic packer')
    args = parser.parse_args()
    atlas = build()
    verify(atlas)
    if args.check:
        if not OUTPUT.exists() or load_rgba(OUTPUT).tobytes() != atlas.tobytes():
            raise SystemExit('FAIL: runtime lpc_roll.png differs from deterministic pack output')
        print('PASS: lpc_roll.png is 12×4, endpoints match LPC idle, intermediate cells are distinct')
    else:
        atlas.save(OUTPUT, optimize=True)
        print(f'Wrote {OUTPUT} ({atlas.width}x{atlas.height})')
    return 0

if __name__ == '__main__':
    raise SystemExit(main())
