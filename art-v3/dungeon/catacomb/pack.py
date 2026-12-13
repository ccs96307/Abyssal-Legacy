#!/usr/bin/env python3
"""Deterministically pack generated catacomb concepts into Godot-ready assets."""
from argparse import ArgumentParser
from pathlib import Path
from tempfile import TemporaryDirectory
from PIL import Image

ROOT = Path(__file__).resolve().parent
OUT = ROOT.parents[2] / 'godot' / 'Assets' / 'Art' / 'DungeonTiles' / 'Catacomb'
PAVING = ROOT / 'source' / 'Paving_original.png'
MODULES = ROOT / 'source' / 'Modules_original.png'
BRAZIER = OUT.parents[1] / 'Landmarks' / 'Brazier.png'
DETAILED_MODULES = {'Arch', 'Portcullis', 'Stair', 'BrokenColumn', 'Barrel'}


def paving(output):
    src = Image.open(PAVING).convert('RGB')
    out = Image.new('RGB', (192, 192))
    # Source is a four by four contact sheet; rounded coordinates preserve full rows/columns.
    for y in range(4):
        for x in range(4):
            box = (round(x * src.width / 4), round(y * src.height / 4),
                   round((x + 1) * src.width / 4), round((y + 1) * src.height / 4))
            tile = src.crop(box).resize((48, 48), Image.Resampling.LANCZOS)
            out.paste(tile, (x * 48, y * 48))
    out.save(output / 'Paving.png', optimize=False)


def modules(output):
    src = Image.open(MODULES).convert('RGBA')
    # Deliberately independent cells; modest gaps keep colored edge spill out of adjacent cutouts.
    cells = [
        ('WallSouth', (8, 8, 412, 410), 'wall'),
        ('WallSide', (425, 8, 815, 410), 'side'),
        ('Corner', (838, 8, 1246, 410), 'fit'),
        ('Arch', (8, 428, 410, 830), 'fit'),
        ('Portcullis', (425, 428, 815, 830), 'fit'),
        ('Stair', (838, 428, 1246, 830), 'fit'),
        ('Sconce', (8, 848, 410, 1246), 'fit'),
        ('BrokenColumn', (425, 848, 815, 1246), 'fit'),
        ('Barrel', (838, 848, 1246, 1246), 'fit'),
    ]
    for name, cell, mode in cells:
        cut = src.crop(cell)
        alpha = cut.getchannel('A')
        # Drop semitransparent anti-aliased glow/fringe while retaining solid pixel edges.
        alpha = alpha.point(lambda v: 0 if v < 96 else 255)
        cut.putalpha(alpha)
        bbox = alpha.getbbox()
        if not bbox:
            raise ValueError(f'{name}: no opaque pixels in cell')
        # One transparent safety pixel prevents neighboring color bleed in linear filtering.
        cut = cut.crop((max(0, bbox[0]-1), max(0, bbox[1]-1), min(cut.width, bbox[2]+1), min(cut.height, bbox[3]+1)))
        if name in DETAILED_MODULES:
            # The ground footprint sets world size independently of texture size.
            # Use the untouched cutout for buildings and fixtures at close zoom.
            detail = output / 'Detail'
            detail.mkdir(exist_ok=True)
            cut.save(detail / f'{name}.png', optimize=True)
        max_w = 48 if mode == 'wall' else 96
        max_h = 96
        scale = min(max_w / cut.width, max_h / cut.height, 1.0)
        size = (max(1, round(cut.width * scale)), max(1, round(cut.height * scale)))
        cut = cut.resize(size, Image.Resampling.LANCZOS)
        if mode == 'side':
            canvas = Image.new('RGBA', (48, 96), (0, 0, 0, 0))
            canvas.alpha_composite(cut, ((48-cut.width)//2, (96-cut.height)//2))
            cut = canvas
        elif mode == 'wall':
            canvas = Image.new('RGBA', (48, 48), (0, 0, 0, 0))
            canvas.alpha_composite(cut, ((48-cut.width)//2, 48-cut.height))
            cut = canvas
        cut.save(output / f'{name}.png', optimize=False)
        if name == 'Sconce':
            cut.paste((0, 0, 0, 0), (21, 0, cut.width, 33))
            cut.save(output / 'SconceBase.png', optimize=False)
        print(f'{name}: {size[0]}x{size[1]}' + (' on 48x96 canvas' if mode == 'side' else (' on 48x48 canvas' if mode == 'wall' else '')))


def pack(output):
    output.mkdir(parents=True, exist_ok=True)
    paving(output)
    modules(output)
    with Image.open(BRAZIER) as source:
        brazier = source.convert('RGBA')
        brazier.paste((0, 0, 0, 0), (0, 0, brazier.width, 17))
        brazier.save(output / 'BrazierBase.png', optimize=False)
    print('Paving: 192x192 (16 tiles, each 48x48)')


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='Compare a fresh pack with the committed PNGs.')
    args = parser.parse_args()
    if args.check:
        with TemporaryDirectory() as scratch:
            output = Path(scratch)
            pack(output)
            for expected in sorted(output.rglob('*.png')):
                actual = OUT / expected.relative_to(output)
                if not actual.is_file() or actual.read_bytes() != expected.read_bytes():
                    raise SystemExit(f'{actual.name} is missing or differs from a fresh pack')
    else:
        pack(OUT)
