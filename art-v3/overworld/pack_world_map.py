"""Slice ImageGen's transparent source and pack the actual 24 px atlas."""
from argparse import ArgumentParser
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "source" / "world_map_icons_generated.png"
OUTPUT = HERE.parents[1] / "godot" / "Assets" / "Art" / "Overworld" / "world_map_icons.png"
CELL = 24
COLUMNS = 6
ROWS = 3


def pack() -> Image.Image:
    source = Image.open(SOURCE).convert("RGBA")
    atlas = Image.new("RGBA", (COLUMNS * CELL, ROWS * CELL))
    for row in range(ROWS):
        for col in range(COLUMNS):
            cropped = source.crop((
                round(col * source.width / COLUMNS), round(row * source.height / ROWS),
                round((col + 1) * source.width / COLUMNS), round((row + 1) * source.height / ROWS),
            ))
            opaque_bounds = cropped.getchannel("A").point(lambda a: 255 if a >= 144 else 0).getbbox()
            if opaque_bounds is None:
                raise ValueError(f"Empty atlas sprite at column {col}, row {row}")
            sprite = cropped.crop(opaque_bounds)
            sprite.thumbnail((CELL - 2, CELL - 2), Image.Resampling.BOX)
            opaque_alpha = sprite.getchannel("A").point(lambda a: 255 if a >= 123 else 0)
            if not 60 <= opaque_alpha.histogram()[255] <= (CELL - 2) ** 2:
                raise ValueError(f"Invalid atlas silhouette at column {col}, row {row}")
            palette = sprite.convert("RGB").quantize(colors=21, dither=Image.Dither.NONE).convert("RGB")
            anchor = (col * CELL + (CELL - sprite.width) // 2, row * CELL + (CELL - sprite.height) // 2)
            atlas.paste(palette, anchor, opaque_alpha)
    return atlas


def main() -> None:
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    expected = pack()
    if options.check:
        current = Image.open(OUTPUT).convert("RGBA")
        if current.size != expected.size or current.tobytes() != expected.tobytes():
            parser.error("World map atlas is stale. Run the packer without --check.")
    else:
        expected.save(OUTPUT)


if __name__ == "__main__":
    main()
