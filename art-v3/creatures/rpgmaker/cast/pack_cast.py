#!/usr/bin/env python3
"""Pack and validate the generated NPC sheets against the approved hero."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import sys

from PIL import Image, ImageDraw

SOURCE = Path(__file__).resolve().parent
REPO = SOURCE.parents[3]
HERO = REPO / "art-v3/creatures/rpgmaker/$Wanderer.png"
RUNTIME = REPO / "godot/Assets/Art/CharactersRpgMaker"
PALETTE_FILE = SOURCE / "shared_palette_v1.json"
CONTACT = SOURCE / "cast_contact_sheet.png"
NAMES = ("ilyra", "mara", "survivor")
LABELS = {"hero": "APPROVED HERO", "ilyra": "KEEPER ILYRA", "mara": "SISTER MARA", "survivor": "SURVIVOR"}
CELL = 48
BASELINE = 46
FIT_HEIGHT = 42
SOURCE_ALPHA_THRESHOLD = 128


def fail(message: str) -> None:
    raise ValueError(message)


def read_palette() -> tuple[list[tuple[int, int, int]], Image.Image]:
    data = json.loads(PALETTE_FILE.read_text(encoding="utf-8"))
    if data.get("version") != "rpgmaker-cast-v1":
        fail("unsupported/missing palette version in shared_palette_v1.json")
    for reference in (HERO, RUNTIME / "$Wanderer.png"):
        with Image.open(reference) as sheet:
            if hashlib.sha256(sheet.convert("RGBA").tobytes()).hexdigest() != data.get("hero_reference_rgba_sha256"):
                fail(f"{reference.name}: reference pixels changed; review the cast together before updating the palette version")
    colors = [tuple(int(v) for v in rgb) for rgb in data.get("colors_rgb", [])]
    if len(colors) != 32 or len(set(colors)) != 32:
        fail("v1 palette must contain exactly 32 unique RGB colors")
    if any(len(rgb) != 3 or any(v < 0 or v > 255 for v in rgb) for rgb in colors):
        fail("palette RGB values must be three bytes")
    # Pillow expects a full 256-entry palette. Pad with an actual approved color,
    # never implicit black values that are absent from the documented palette.
    padded = colors + [colors[-1]] * (256 - len(colors))
    image = Image.new("P", (16, 16))
    image.putpalette([v for rgb in padded for v in rgb])
    return colors, image


def frame_bounds(sheet: Image.Image, col: int, row: int) -> tuple[int, int, int, int]:
    x0, x1 = round(col * sheet.width / 3), round((col + 1) * sheet.width / 3)
    y0, y1 = round(row * sheet.height / 4), round((row + 1) * sheet.height / 4)
    return x0, y0, x1, y1


def build_sheet(name: str, palette: Image.Image) -> Image.Image:
    source_path = SOURCE / f"{name}_generated.png"
    if not source_path.is_file():
        fail(f"missing retained source image: {source_path}")
    source = Image.open(source_path).convert("RGBA")
    if source.width % 3 or source.height % 4:
        fail(f"{name}: generated sheet must have a divisible 3x4 layout")
    atlas = Image.new("RGBA", (CELL * 3, CELL * 4), (0, 0, 0, 0))
    for row in range(4):
        for col in range(3):
            frame = source.crop(frame_bounds(source, col, row))
            # Generated sheets can contain low-alpha backdrop noise. Binarize first,
            # crop the true silhouette second, then resize and center that silhouette.
            alpha = frame.getchannel("A").point(
                lambda value: 255 if value >= SOURCE_ALPHA_THRESHOLD else 0
            )
            bbox = alpha.getbbox()
            if bbox is None:
                fail(f"{name}: blank source cell at row={row} col={col}")
            frame = frame.crop(bbox)
            alpha = alpha.crop(bbox)
            width = max(1, round(frame.width * FIT_HEIGHT / frame.height))
            rgb = frame.convert("RGB").resize((width, FIT_HEIGHT), Image.Resampling.BOX)
            # Nearest-neighbor mask resizing keeps the fitted silhouette exactly 42px high.
            mask = alpha.resize((width, FIT_HEIGHT), Image.Resampling.NEAREST)
            indexed = rgb.quantize(palette=palette, dither=Image.Dither.NONE)
            rgba = indexed.convert("RGBA")
            rgba.putalpha(mask)
            x = round((CELL - width) / 2)
            y = BASELINE - FIT_HEIGHT
            atlas.alpha_composite(rgba, (col * CELL + x, row * CELL + y))
    return atlas


def build_contact(palette: Image.Image) -> Image.Image:
    sheets = [("hero", Image.open(HERO).convert("RGBA"))]
    sheets += [(name, build_sheet(name, palette)) for name in NAMES]
    scale, label_height, gap = 4, 28, 12
    panel_w, panel_h = CELL * 3 * scale, CELL * 4 * scale
    canvas = Image.new("RGBA", (gap + len(sheets) * (panel_w + gap), label_height + panel_h + gap), (24, 23, 21, 255))
    draw = ImageDraw.Draw(canvas)
    for index, (name, sheet) in enumerate(sheets):
        x = gap + index * (panel_w + gap)
        draw.text((x, 7), LABELS[name], fill=(239, 226, 190, 255))
        enlarged = sheet.resize((panel_w, panel_h), Image.Resampling.NEAREST)
        canvas.alpha_composite(enlarged, (x, label_height))
    return canvas


def validate_frame(atlas: Image.Image, name: str, row: int, col: int,
                   colors: set[tuple[int, int, int]]) -> None:
    frame = atlas.crop((col * CELL, row * CELL, (col + 1) * CELL, (row + 1) * CELL)).convert("RGBA")
    alpha = frame.getchannel("A")
    bbox = alpha.getbbox()
    if bbox is None:
        fail(f"{name}: blank packed cell at row={row} col={col}")
    left, top, right, bottom = bbox
    height = bottom - top
    center_x = (left + right) / 2
    if height != FIT_HEIGHT:
        fail(f"{name} row={row} col={col}: silhouette height {height}, expected {FIT_HEIGHT}")
    if bottom != BASELINE:
        fail(f"{name} row={row} col={col}: feet baseline does not land on y={BASELINE}")
    if abs(center_x - CELL / 2) > 0.5:
        fail(f"{name} row={row} col={col}: silhouette center x={center_x}, expected 24±0.5")
    used = {rgba[:3] for _, rgba in frame.getcolors(CELL * CELL) if rgba[3] and rgba[:3] not in colors}
    if used:
        fail(f"{name} row={row} col={col}: colors outside fixed shared palette: {sorted(used)[:4]}")


def check_outputs(colors: list[tuple[int, int, int]], palette: Image.Image) -> None:
    allowed = set(colors)
    registered = {f"{name}_cast.png" for name in NAMES}
    unknown = {file.name for file in RUNTIME.glob("*_cast.png")} - registered
    if unknown:
        fail(f"unregistered cast sheets: {sorted(unknown)}")
    for name in NAMES:
        expected = build_sheet(name, palette)
        output = RUNTIME / f"{name}_cast.png"
        if not output.is_file():
            fail(f"missing built atlas: {output}")
        actual = Image.open(output).convert("RGBA")
        if actual.size != (CELL * 3, CELL * 4):
            fail(f"{output.name}: expected 144x192, got {actual.size}")
        if actual.tobytes() != expected.tobytes():
            fail(f"{output.name}: differs from deterministic rebuild; run pack_cast.py")
        facing_rows = set()
        for row in range(4):
            poses = []
            for col in range(3):
                validate_frame(actual, name, row, col, allowed)
                bounds = (col * CELL, row * CELL, (col + 1) * CELL, (row + 1) * CELL)
                poses.append(actual.crop(bounds).tobytes())
            if len(set(poses)) != 3:
                fail(f"{name} row={row}: expected three distinct walking poses")
            facing_rows.add(tuple(poses))
        if len(facing_rows) != 4:
            fail(f"{name}: a facing duplicates another direction")
    expected_contact = build_contact(palette)
    if not CONTACT.is_file() or Image.open(CONTACT).convert("RGBA").tobytes() != expected_contact.tobytes():
        fail("cast_contact_sheet.png is missing or stale; run pack_cast.py")
    print(f"Cast atlas check passed: {len(NAMES) * 12} nonblank cells, 42px silhouettes, baseline y=46, centered, fixed palette, deterministic rebuild.")


def pack(colors: list[tuple[int, int, int]], palette: Image.Image) -> None:
    RUNTIME.mkdir(parents=True, exist_ok=True)
    for name in NAMES:
        build_sheet(name, palette).save(RUNTIME / f"{name}_cast.png", optimize=True)
    build_contact(palette).save(CONTACT, optimize=True)
    check_outputs(colors, palette)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="validate existing sheets without changing files")
    args = parser.parse_args()
    try:
        colors, palette = read_palette()
        if args.check:
            check_outputs(colors, palette)
        else:
            pack(colors, palette)
    except (OSError, ValueError, json.JSONDecodeError) as error:
        print(f"cast art error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
