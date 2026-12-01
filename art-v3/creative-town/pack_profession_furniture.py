#!/usr/bin/env python3
"""Cut the two profession furniture masters into native Creative Town sprites."""
from argparse import ArgumentParser
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
OUTPUT = HERE.parents[1] / "godot" / "Assets" / "Art" / "CreativeTown" / "Professions"

# Bounds follow the source gaps. Native size is set independently from the floor footprint.
SHEETS = (
    ("profession-furniture-forge-farm-herbs.png", (0, 450, 796, 1263), (0, 410, 748, 1246), (
        ("smith_forge", (54, 47)), ("smith_anvil", (30, 33)), ("smith_tool_rack", (58, 41)),
        ("farmer_grain_bin", (57, 33)), ("farmer_seed_table", (53, 38)), ("farmer_drying_rack", (59, 41)),
        ("apothecary_bench", (56, 42)), ("apothecary_cabinet", (30, 48)), ("apothecary_herb_stand", (31, 46)),
    )),
    ("profession-furniture-kitchen-stone-maps.png", (0, 505, 830, 1263), (0, 396, 791, 1246), (
        ("cook_range", (55, 43)), ("cook_prep_table", (52, 37)), ("cook_dish_rack", (56, 42)),
        ("mason_bench", (56, 40)), ("mason_stone_bin", (30, 30)), ("mason_tool_stand", (31, 46)),
        ("cartographer_desk", (57, 44)), ("cartographer_map_cabinet", (31, 48)), ("cartographer_chart_stand", (31, 45)),
    )),
)


def keep_silhouette(alpha: Image.Image) -> Image.Image:
    """Drop disconnected alpha flecks introduced during generation or reduction."""
    width, height = alpha.size
    remaining = {(x, y) for y in range(height) for x in range(width) if alpha.getpixel((x, y))}
    largest: set[tuple[int, int]] = set()
    while remaining:
        seed = remaining.pop()
        stack = [seed]
        component = {seed}
        while stack:
            x, y = stack.pop()
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    point = (x + dx, y + dy)
                    if point in remaining:
                        remaining.remove(point)
                        component.add(point)
                        stack.append(point)
        if len(component) > len(largest):
            largest = component
    result = Image.new("L", alpha.size)
    for point in largest:
        result.putpixel(point, 255)
    return result


def pack_sprite(source: Image.Image, size: tuple[int, int]) -> Image.Image:
    alpha = source.getchannel("A")
    bounds = alpha.point(lambda value: 255 if value >= 160 else 0).getbbox()
    if bounds is None:
        raise ValueError("Empty furniture source cell")
    fitted = source.crop(bounds)
    fitted.thumbnail(size, Image.Resampling.BOX)
    alpha = keep_silhouette(fitted.getchannel("A").point(lambda value: 255 if value >= 128 else 0))
    silhouette = alpha.getbbox()
    if silhouette is None or alpha.histogram()[255] < 150:
        raise ValueError("Furniture silhouette is too small")
    fitted.putalpha(alpha)
    sprite = fitted.crop(silhouette)
    # Clear hidden RGB so the output is deterministic and clean when padded by the engine.
    clean = Image.new("RGBA", sprite.size)
    clean.paste(sprite.convert("RGB"), mask=sprite.getchannel("A"))
    return clean


def main() -> None:
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    for filename, x_bounds, y_bounds, items in SHEETS:
        source = Image.open(HERE / "source" / filename).convert("RGBA")
        if source.size != (x_bounds[-1], y_bounds[-1]):
            parser.error(f"{filename}: unexpected canvas {source.size}")
        for index, (item, size) in enumerate(items):
            row, col = divmod(index, 3)
            cell = source.crop((x_bounds[col], y_bounds[row], x_bounds[col + 1], y_bounds[row + 1]))
            sprite = pack_sprite(cell, size)
            path = OUTPUT / f"{item}.png"
            if options.check:
                with Image.open(path) as saved:
                    if saved.size != sprite.size or saved.convert("RGBA").tobytes() != sprite.tobytes():
                        parser.error(f"{item} is out of date. Repack the furniture.")
            else:
                OUTPUT.mkdir(parents=True, exist_ok=True)
                sprite.save(path, optimize=True)
            print(f"{item}: {sprite.width} × {sprite.height}")


if __name__ == "__main__":
    main()
