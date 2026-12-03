#!/usr/bin/env python3
"""Crop four original pixel-art front fittings into runtime-scale modules."""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "art-v3/procedural-town/modular-front-fittings-final.png"
DESTINATION = ROOT / "godot/Assets/Art/ProceduralTown/Modular"

# The generated master is a transparent 2×2 sheet (1312×1199). Crop generous
# half-sheet cells; the alpha bounds, rather than cell edges, define silhouettes.
PARTS = (
    ("market_bay_fitting", (0, 0, 656, 599), (112, 104)),
    ("portal_oak_carved", (656, 0, 1312, 599), (96, 104)),
    ("workshop_double_door", (0, 599, 656, 1199), (96, 104)),
    ("gable_timbers_carved", (656, 599, 1312, 1199), (104, 96)),
)


def cutout(sheet: Image.Image, rect, limit) -> Image.Image:
    image = sheet.crop(rect).convert("RGBA")
    alpha = image.getchannel("A").point(lambda a: 255 if a >= 176 else 0)
    bounds = alpha.getbbox()
    if bounds is None:
        raise ValueError(f"No opaque pixels in source cell {rect}")
    image.putalpha(alpha)
    image = image.crop(bounds)
    scale = min(limit[0] / image.width, limit[1] / image.height)
    size = (max(1, round(image.width * scale)), max(1, round(image.height * scale)))
    # Resample premultiplied RGBA so the transparent sheet's edge colors cannot
    # bleed a colored fringe into the game sprite. Restore crisp pixel alpha.
    native = image.convert("RGBa").resize(size, Image.Resampling.LANCZOS).convert("RGBA")
    native.putalpha(native.getchannel("A").point(lambda a: 255 if a >= 118 else 0))
    return native.crop(native.getchannel("A").getbbox())


def main():
    DESTINATION.mkdir(parents=True, exist_ok=True)
    with Image.open(SOURCE) as sheet:
        if sheet.size != (1312, 1199) or sheet.mode != "RGBA":
            raise ValueError("Expected 1312×1199 RGBA front-fittings master")
        for name, region, limit in PARTS:
            cutout(sheet, region, limit).save(DESTINATION / f"{name}.png", optimize=True)


if __name__ == "__main__":
    main()
