#!/usr/bin/env python3
"""Restyle creative-town water bank colors without changing alpha geometry."""

from __future__ import annotations

import argparse
import json
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_ATLAS = ROOT / "godot/Assets/Art/CreativeTown/Water/water_autotile.png"
DEFAULT_MANIFEST = ROOT / "godot/Assets/Art/CreativeTown/Water/manifest.json"
TILE = 32
SHORE_BASE = (203, 190, 128, 205)
SHORE_LIGHT = (226, 211, 151, 205)
SHALLOW_BANK = (91, 164, 154, 225)
FOAM = (188, 221, 199, 210)
RESTYLED_BANK_COLORS = {
    (125, 105, 61), (76, 87, 49), (97, 101, 58), (86, 91, 53),
    (132, 169, 151), (61, 137, 143),
}


def qualifies_water(pixel: tuple[int, int, int, int]) -> bool:
    r, g, b, _ = pixel
    return r < 125 and g - r >= 24 and b - r >= 28


def bank_color(x: int, y: int, warm: bool) -> tuple[int, int, int, int]:
    noise = (x * 17 + y * 29 + (x // 3) * 11 + (y // 3) * 7) % 29
    if warm and noise < 7:
        return (125, 105, 61, 224)
    if noise in (8, 9, 10, 11, 12):
        return (76, 87, 49, 232)
    if noise in (17, 18):
        return (97, 101, 58, 228)
    return (86, 91, 53, 232)


def restyle(source: Path, output: Path, manifest_path: Path) -> None:
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    if manifest.get("tile_count") != 47 or tuple(manifest.get("tile_size_px", ())) != (TILE, TILE):
        raise ValueError("Expected a 47-mask atlas with 32px tiles")
    image = Image.open(source).convert("RGBA")
    if image.size != tuple(manifest.get("atlas_size_px", ())):
        raise ValueError("Atlas size does not match the manifest")
    original = image.copy()
    alpha = original.getchannel("A").tobytes()
    water_before = sum(qualifies_water(pixel) for pixel in original.getdata())
    changed = {"bank": 0, "inner": 0, "foam": 0}
    pixels = image.load()
    for y in range(image.height):
        for x in range(image.width):
            pixel = pixels[x, y]
            if pixel == SHORE_BASE:
                color = bank_color(x, y, False)
                pixels[x, y] = (color[0], color[1], color[2], pixel[3])
                changed["bank"] += 1
            elif pixel == SHORE_LIGHT:
                color = bank_color(x, y, True)
                pixels[x, y] = (color[0], color[1], color[2], pixel[3])
                changed["bank"] += 1
            elif pixel == SHALLOW_BANK:
                r, g, b = ((49, 117, 128), (52, 121, 132), (55, 124, 134))[(x * 13 + y * 19) % 3]
                pixels[x, y] = (r, g, b, pixel[3])
                changed["inner"] += 1
            elif pixel == FOAM:
                if (x * 7 + y * 11) % 4 == 0:
                    pixels[x, y] = (132, 169, 151, pixel[3])
                else:
                    pixels[x, y] = (61, 137, 143, pixel[3])
                changed["foam"] += 1
    if image.getchannel("A").tobytes() != alpha:
        raise AssertionError("Restyle changed water tile geometry or alpha connectivity")
    water_after = sum(qualifies_water(pixel) for pixel in image.getdata())
    if water_after < water_before:
        raise AssertionError(f"Water recognition mask shrank: {water_before} -> {water_after}")
    if not changed["bank"] and not changed["inner"]:
        already_restyled = any(pixel[:3] in RESTYLED_BANK_COLORS for pixel in image.getdata())
        if already_restyled:
            print("Water banks already use the target palette; atlas and alpha geometry are unchanged.")
            if output != source:
                image.save(output, optimize=True)
            return
        raise AssertionError(f"Expected source colors were not found: {changed}")
    output.parent.mkdir(parents=True, exist_ok=True)
    image.save(output, optimize=True)
    print(f"Retoned {changed}; alpha geometry unchanged; water-mask pixels {water_before}->{water_after}.")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=DEFAULT_ATLAS)
    parser.add_argument("--output", type=Path, default=DEFAULT_ATLAS)
    parser.add_argument("--manifest", type=Path, default=DEFAULT_MANIFEST)
    args = parser.parse_args()
    restyle(args.source, args.output, args.manifest)


if __name__ == "__main__":
    main()
