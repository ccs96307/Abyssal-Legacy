#!/usr/bin/env python3
"""Fit the 5x2 vertical sword-action painting into 48px RPG Maker cels."""
from __future__ import annotations

import argparse
import json
from pathlib import Path

from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent
MASTER = ROOT.parents[1] / "$Wanderer.png"
SOURCE = ROOT / "vertical_painting.png"
OUTPUT = ROOT / "vertical_keys.png"
DEBUG = ROOT / "vertical_grips.json"
CELL = 48
COLS, ROWS = 5, 2
FACING = ("front", "back")


def build_palette(master: Image.Image):
    # Palette colors come only from the approved master sprite.
    colors = [rgb[:3] for count, rgb in master.getcolors(master.width * master.height)
              for _ in range(count) if rgb[3] >= 128]
    sample = Image.new("RGB", (len(colors), 1))
    sample.putdata(colors)
    palette = sample.quantize(colors=96, dither=Image.Dither.NONE)
    return palette


def cyan_mask(im: Image.Image) -> Image.Image:
    """Identify saturated cyan guide pixels (including anti-aliased fringe)."""
    px = im.load()
    mask = Image.new("L", im.size)
    out = mask.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a and g > 125 and b > 145 and g-r > 45 and b-r > 55 and abs(g-b) < 100:
                out[x, y] = 255
    return mask


def recolor_marker(im: Image.Image, mask: Image.Image, palette: Image.Image) -> Image.Image:
    # Replace cyan pixels with the nearest brown leather shade in the approved palette.
    pal = palette.getpalette()
    colors = [tuple(pal[i:i+3]) for i in range(0, len(pal), 3)]
    leather = [c for c in colors if c[0] > c[1] > c[2] and c[0] > 35]
    if not leather:
        raise ValueError("Approved master palette has no leather-brown colors")
    src, m = im.load(), mask.load()
    for y in range(im.height):
        for x in range(im.width):
            if m[x, y]:
                r, g, b, a = src[x, y]
                # A medium brown glove keeps the guide's tonal variation readable.
                target = (max(48, min(145, int((r+g+b)/3))), 0, 0)
                c = min(leather, key=lambda q: (q[0]-target[0])**2 + (q[1]-target[0]*.55)**2 + (q[2]-target[0]*.32)**2)
                src[x, y] = (*c, a)
    return im


def source_cells(source: Image.Image):
    # Grid boundaries are proportional so small export rounding is harmless.
    for row in range(ROWS):
        for col in range(COLS):
            bounds = (round(col*source.width/COLS), round(row*source.height/ROWS),
                      round((col+1)*source.width/COLS), round((row+1)*source.height/ROWS))
            yield row, col, source.crop(bounds)


def make_sheet():
    if not SOURCE.exists() or not MASTER.exists():
        raise FileNotFoundError(f"Required source/master missing: {SOURCE} / {MASTER}")
    source = Image.open(SOURCE).convert("RGBA")
    master = Image.open(MASTER).convert("RGBA")
    if source.width < 5 or source.height < 2:
        raise ValueError("Source image must contain a 5x2 grid")
    palette = build_palette(master)

    crops = {(r, c): im for r, c, im in source_cells(source)}
    # Each facing gets one shared scale, computed from its median figure height.
    bounds = {}
    for row in range(ROWS):
        heights = []
        for col in range(COLS):
            crop = crops[row, col]
            bbox = crop.getchannel("A").point(lambda a: 255 if a >= 32 else 0).getbbox()
            if not bbox:
                raise ValueError(f"Empty source cel at row {row}, column {col}")
            bounds[row, col] = bbox
            heights.append(bbox[3]-bbox[1])
        row_scale = 40.0 / sorted(heights)[len(heights)//2]
        bounds["scale", row] = row_scale

    sheet = Image.new("RGBA", (COLS*CELL, ROWS*CELL), (0, 0, 0, 0))
    debug = {"canvas": [sheet.width, sheet.height], "cell": CELL, "facing": {}}
    for row, facing in enumerate(FACING):
        row_scale = bounds["scale", row]
        debug["facing"][facing] = []
        for col in range(COLS):
            crop = crops[row, col]
            bbox = bounds[row, col]
            # Cyan glove center is retained as a canvas-space grip hint.
            guide = cyan_mask(crop)
            gb = guide.getbbox()
            grip = None
            if gb:
                gp = guide.load()
                points = [(x, y) for y in range(gb[1], gb[3]) for x in range(gb[0], gb[2]) if gp[x, y]]
                grip = [sum(p[0] for p in points)/len(points), sum(p[1] for p in points)/len(points)]
            crop = recolor_marker(crop, guide, palette)
            # Quantize all visible paint to the approved master palette.
            rgb = crop.convert("RGB").quantize(palette=palette, dither=Image.Dither.NONE).convert("RGB")
            rgb.putalpha(crop.getchannel("A"))
            crop = rgb
            # Estimate pelvis from the silhouette's horizontal center near 2/3 height.
            alpha = crop.getchannel("A").point(lambda a: 255 if a >= 32 else 0)
            left, top, right, bottom = bbox
            pelvic_y = top + int((bottom-top)*0.66)
            row_pixels = [x for x in range(left, right) if alpha.getpixel((x, pelvic_y)) >= 128]
            pelvis_x = (sum(row_pixels)/len(row_pixels)) if row_pixels else (left+right)/2
            target_w = crop.width*row_scale
            resized = crop.resize((max(1, round(target_w)), max(1, round(crop.height*row_scale))), Image.Resampling.NEAREST)
            sx = resized.width / crop.width
            sy = resized.height / crop.height
            # Align estimated pelvis to x=24 and lowest silhouette pixel to y=45.
            dy = round(45 - (bottom-1)*sy)
            dx = round(24 - pelvis_x*sx)
            layer = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
            layer.alpha_composite(resized, (dx, dy))
            sheet.alpha_composite(layer, (col*CELL, row*CELL))
            if grip is not None:
                cx = col*CELL + dx + round(grip[0]*sx)
                cy = row*CELL + dy + round(grip[1]*sy)
                grip = [cx, cy]
            debug["facing"][facing].append({"column": col, "grip_canvas": grip})
    return sheet, debug


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="verify generated sheet matches the checked-in output")
    parser.add_argument("--debug-json", action="store_true", help="write optional canvas-space grip coordinates")
    args = parser.parse_args()
    sheet, debug = make_sheet()
    if args.check:
        if not OUTPUT.exists() or Image.open(OUTPUT).convert("RGBA").tobytes() != sheet.tobytes():
            raise SystemExit("vertical_keys.png is missing or differs from deterministic extraction")
        print("vertical_keys.png matches")
        return
    sheet.save(OUTPUT)
    if args.debug_json:
        DEBUG.write_text(json.dumps(debug, indent=2) + "\n")
    print(f"Wrote {OUTPUT} ({sheet.width}x{sheet.height})")


if __name__ == "__main__":
    main()
