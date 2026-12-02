#!/usr/bin/env python3
"""Extract transparent architectural fittings and a basin at playable scale."""
import argparse
from pathlib import Path
from PIL import Image, ImageChops, ImageStat
from pack_streetcraft import DESTINATION, finish

# Crop using the natural gutter between objects, which falls above the centerline.
PARTS = (
    ("market_basin", (0, 0, 521, 488), (142, 125)),
    ("merchant_loggia", (532, 0, 1015, 490), (104, 91)),
    ("herbal_loggia", (1035, 0, 1536, 490), (98, 92)),
    ("bracket_oriel", (20, 495, 510, 1024), (57, 75)),
    ("moss_porch", (530, 496, 1005, 1024), (84, 87)),
    ("produce_counter", (1040, 496, 1536, 1024), (56, 54)),
)


JOINERY = (
    ("frame_braced", (0, 0, 465, 508), (78, 71)),
    ("casement_indigo", (474, 0, 1000, 508), (52, 46)),
    ("casement_herb", (1003, 0, 1536, 508), (54, 46)),
    ("lancet_glass", (0, 517, 405, 1024), (28, 43)),
    ("jetty_brackets", (419, 520, 1197, 1024), (80, 24)),
    ("stone_chain", (1200, 517, 1536, 1024), (12, 34)),
)
PASSAGES = (
    ("alley_hood", (0, 0, 580, 1024), (24, 63)),
    ("key_sign", (600, 0, 1536, 1024), (28, 24)),
)
ROOFS = ("slate_marine", "clay_burnished", "shake_chestnut", "slate_lichen", "clay_rose", "shake_ash")
WALLS = ("lime_cream", "lime_sage", "limestone", "chestnut_board", "rubble", "lime_rose")


def pack_cutouts(master, parts):
    with Image.open(master) as sheet:
        if sheet.size != (1536, 1024) or sheet.mode != "RGBA":
            raise ValueError("Expected a 1536×1024 transparent master")
        for name, rect, limit in parts:
            image = sheet.crop(rect)
            alpha = image.getchannel("A").point(lambda value: 255 if value >= 144 else 0)
            image.putalpha(alpha)
            image = image.crop(alpha.getbbox())
            scale = min(limit[0] / image.width, limit[1] / image.height)
            native = finish(image, (round(image.width * scale), round(image.height * scale)))
            native.putalpha(native.getchannel("A").point(lambda value: 255 if value >= 128 else 0))
            native.save(DESTINATION / (name + ".png"), optimize=True)


def match_edges(surface):
    # Select matching gutter phases in the painted slate courses, in both axes.
    def trim_axis(tile):
        a = tile.width
        bands = [tile.crop((x, 0, x + 2, tile.height)) for x in range(a - 1)]
        _, left, right = min(
            (sum(ImageStat.Stat(ImageChops.difference(bands[x], bands[y])).mean), x, y)
            for x in range(12) for y in range(a - 15, a - 2))
        return tile.crop((left + 1, 0, right + 1, tile.height))
    surface = trim_axis(surface)
    return trim_axis(surface.transpose(Image.Transpose.TRANSPOSE)).transpose(Image.Transpose.TRANSPOSE)


def pack_surfaces(master, names, size):
    with Image.open(master) as sheet:
        if sheet.size != (1536, 1024):
            raise ValueError("Expected 3 × 2 square material samples")
        for i, name in enumerate(names):
            x, y = i % 3 * 512, i // 3 * 512
            sample = sheet.crop((x + 4, y + 4, x + 508, y + 508)).convert("RGB")
            native = match_edges(finish(sample, size))
            native.save(DESTINATION / (name + ".png"), optimize=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("masters", type=Path)
    folder = parser.parse_args().masters
    pack_cutouts(folder / "master.png", PARTS)
    pack_cutouts(folder / "joinery.png", JOINERY)
    pack_cutouts(folder / "side-passages.png", PASSAGES)
    pack_surfaces(folder / "roof-materials.png", ROOFS, (111, 87))
    pack_surfaces(folder / "wall-materials.png", WALLS, (160, 144))
