#!/usr/bin/env python3
"""Pack original clean town wall, roof, and interior floor materials."""
from pathlib import Path
from bisect import bisect_right
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SOURCE_WALLS = ROOT / "art-v3/procedural-town/source/clean-architecture-materials.png"
SOURCE_STONE_TIMBER = ROOT / "art-v3/procedural-town/source/clean-stone-timber-walls.png"
SOURCE_ROOFS = ROOT / "art-v3/procedural-town/source/clean-roof-materials.png"
SOURCE_FLOORS = ROOT / "art-v3/procedural-town/source/clean-interior-floor-materials.png"
DESTINATION = ROOT / "godot/Assets/Art/ProceduralTown/Modular"
WALLS = ("clean_wall_plaster", "clean_wall_stone", "clean_wall_timber")
ROOFS = ("clean_roof_slate", "clean_roof_terracotta", "clean_roof_cedar")
FLOORS = ("clean_floor_oak", "clean_floor_flagstone")


def exact_cell(atlas: Image.Image, index: int, columns: int, rows: int, row: int = 0) -> Image.Image:
    x0, x1 = round(index * atlas.width / columns), round((index + 1) * atlas.width / columns)
    y0, y1 = round(row * atlas.height / rows), round((row + 1) * atlas.height / rows)
    return atlas.crop((x0, y0, x1, y1))


def packed_tile(source: Image.Image, size: int, colors: int | None = None) -> Image.Image:
    tile = source.convert("RGB").resize((size, size), Image.Resampling.NEAREST)
    if colors is not None:
        tile = tile.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    return tile


# The deepest joint and brightest lip each occupy only a small part of the
# original painted swatch. Keep the middle values far enough apart to read
# a cedar shake at game scale without turning its whole perimeter into ink.
ROOF_PALETTES = {
    "clean_roof_slate": ("#4f6478", "#60778b", "#6b8196", "#758b9d", "#8095a6", "#8d9eaa"),
    "clean_roof_terracotta": ("#884e41", "#9a584a", "#aa6453", "#b36e59", "#bb7962", "#c4846b"),
    "clean_roof_cedar": ("#634737", "#80563d", "#906446", "#9a6d4c", "#a47756", "#b18662"),
}


def calm_roof(source: Image.Image, palette: tuple[str, ...]) -> Image.Image:
    """Group painted shingle values into a legible, undithered six-color ramp."""
    swatch = source.convert("L").resize((64, 64), Image.Resampling.NEAREST)
    swatch = swatch.filter(ImageFilter.MedianFilter(3))
    values = sorted(swatch.tobytes())
    boundaries = [values[round((len(values) - 1) * q)] for q in (.05, .2, .48, .78, .94)]
    indexed = swatch.point([bisect_right(boundaries, value) for value in range(256)]).convert("P")
    indexed.putpalette(bytes.fromhex("".join(color[1:] for color in palette)))
    return indexed.convert("RGB")


def pack() -> None:
    walls = Image.open(SOURCE_WALLS).convert("RGB")
    stone_timber = Image.open(SOURCE_STONE_TIMBER).convert("RGB")
    roofs = Image.open(SOURCE_ROOFS).convert("RGB")
    floors = Image.open(SOURCE_FLOORS).convert("RGB")
    DESTINATION.mkdir(parents=True, exist_ok=True)

    # Retain the soft plaster from the first atlas; use the new neutral stone
    # and unframed plank surfaces so structure beams remain separate art.
    packed_tile(exact_cell(walls, 0, 3, 2, row=0), 64, colors=8).save(
        DESTINATION / f"{WALLS[0]}.png", optimize=True)
    for index, name in enumerate(WALLS[1:]):
        source = exact_cell(stone_timber, index, 2, 1, row=0)
        packed_tile(source, 64, colors=8).save(DESTINATION / f"{name}.png", optimize=True)

    # Calm repetitive dark joints and isolated bright pixels while preserving
    # the generated course shapes and restricting each roof to a six-tone ramp.
    for index, name in enumerate(ROOFS):
        source = exact_cell(roofs, index, 3, 1, row=0)
        calm_roof(source, ROOF_PALETTES[name]).save(DESTINATION / f"{name}.png", optimize=True)

    for index, name in enumerate(FLOORS):
        source = exact_cell(floors, index, 2, 1, row=0)
        packed_tile(source, 96, colors=8).save(DESTINATION / f"{name}.png", optimize=True)


if __name__ == "__main__":
    pack()
