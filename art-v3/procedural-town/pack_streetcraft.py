#!/usr/bin/env python3
"""Pack the three Streetcraft master sheets into Godot's native pixel modules."""
from argparse import ArgumentParser
from pathlib import Path
from PIL import Image, ImageFilter

from pack_modular import DESTINATION, region

BAYS = ("braces", "shutters", "apothecary", "oriel", "flowers", "tracery", "loading", "arcade")
GROUND = ("square_ashlar", "street_setts", "verge_gravel", "interior_oak", "interior_flagstone", "meadow")
PROPS = (
    ("square_lime", 130, 154), ("square_plum", 105, 124), ("oak_bench", 63, 34),
    ("guild_lamp", 38, 78), ("herbal_stall", 90, 89), ("bakery_stall", 92, 90),
    ("rose_bed", 50, 34), ("shrine_statue", 74, 95),
)


def finish(image, size):
    return image.resize(size, Image.Resampling.LANCZOS).filter(
        ImageFilter.UnsharpMask(radius=.65, percent=80, threshold=3))


CROWNS = (
    ("shop_crossgable", 82, 73), ("slate_lucarne", 53, 58), ("long_clerestory", 101, 62),
    ("guild_clock", 65, 101), ("corner_turret", 59, 86), ("chapel_belfry", 66, 98),
    ("stack_pots", 40, 49), ("gable_rose", 82, 55),
)


def pack(bays, props, ground, crowns):
    DESTINATION.mkdir(parents=True, exist_ok=True)
    for path, names, columns, side in ((bays, BAYS, 4, 72), (ground, GROUND, 3, 96)):
        with Image.open(path) as sheet:
            for i, name in enumerate(names):
                tile = region(sheet.convert("RGB"), i, columns, 2)
                tile = tile.crop((2, 2, tile.width - 2, tile.height - 2))
                name = "bay_" + name if columns == 4 else name
                finish(tile, (side, side)).save(DESTINATION / (name + ".png"), optimize=True)

    pack_cutouts(props, PROPS, True)
    pack_cutouts(crowns, CROWNS, False)


def pack_cutouts(path, entries, clear_matte):
    with Image.open(path) as sheet:
        for i, (name, width, height) in enumerate(entries):
            part = region(sheet.convert("RGBA"), i, 4, 2)
            # Remove the props' white studio matte, including the diffuse shadow
            # sheltered between leaves. Roof pieces already have native transparency.
            if clear_matte:
                alpha = Image.new("L", part.size)
                alpha.putdata([255 if a >= 218 and not (min(r,g,b) > 192 and max(r,g,b)-min(r,g,b) < 31)
                               else 0 for r,g,b,a in part.getdata()])
            else:
                alpha = part.getchannel("A").point(lambda a: 255 if a >= 175 else 0)
            part.putalpha(alpha)
            bounds = alpha.getbbox()
            if bounds is None:
                raise ValueError(f"Empty cutout: {name}")
            part = part.crop(bounds)
            scale = min(width / part.width, height / part.height)
            native = finish(part, (max(1, round(part.width * scale)), max(1, round(part.height * scale))))
            native.putalpha(native.getchannel("A").point(lambda a: 255 if a >= 125 else 0))
            native.save(DESTINATION / (name + ".png"), optimize=True)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    for arg in ("bays", "props", "ground", "crowns"):
        parser.add_argument(arg, type=Path)
    args = parser.parse_args()
    pack(args.bays, args.props, args.ground, args.crowns)
