#!/usr/bin/env python3
"""Create restrained weathered variants from the checked-in town modules.

These are deliberately derived from the game's native-scale materials so the
new finishes retain the same pixel density and palette as the existing kit.
"""
from pathlib import Path
import random

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
MODULES = ROOT / "godot/Assets/Art/ProceduralTown/Modular"


def tint(image, rgb, amount):
    base = image.convert("RGB")
    overlay = Image.new("RGB", base.size, rgb)
    return Image.blend(base, overlay, amount)


def worn_plaster():
    image = tint(Image.open(MODULES / "lime_sage.png"), (162, 137, 105), .27)
    draw = ImageDraw.Draw(image)
    # Small flakes, sheltered hairline cracks and a few warmer lime patches.
    rng = random.Random(4817)
    colors = ((99, 102, 78), (120, 116, 87), (191, 174, 132), (211, 193, 149))
    w, h = image.size
    for _ in range(56):
        x, y = rng.randrange(4, w - 4), rng.randrange(4, h - 4)
        color = colors[rng.randrange(len(colors))]
        if rng.random() < .68:
            draw.point((x, y), fill=color)
            if rng.random() < .38:
                draw.point((x + rng.choice((-1, 1)), y), fill=color)
        else:
            draw.line((x, y, x + rng.choice((-1, 0, 1)), y + rng.choice((1, 2, 3))), fill=color, width=1)
    for x, y in ((31, 24), (116, 85), (68, 107)):
        draw.point((x, y), fill=(195, 174, 128))
        draw.point((x + 1, y), fill=(195, 174, 128))
        draw.point((x, y + 1), fill=(102, 100, 77))
    return image


def worn_slate():
    image = Image.open(MODULES / "slate_lichen.png").convert("RGB")
    draw = ImageDraw.Draw(image)
    # Sparse mineral bloom and chipped lower shingle corners. Leave the outer
    # tile boundary untouched so repeating the material does not expose seams.
    rng = random.Random(9041)
    w, h = image.size
    moss = ((98, 111, 88), (112, 119, 91), (126, 127, 96))
    edge = ((49, 57, 57), (69, 76, 73), (139, 137, 119))
    for _ in range(34):
        x, y = rng.randrange(3, w - 3), rng.randrange(3, h - 3)
        if rng.random() < .63:
            draw.point((x, y), fill=moss[rng.randrange(len(moss))])
        elif y % 12 in (9, 10, 11):
            draw.point((x, y), fill=edge[rng.randrange(len(edge))])
    return image


def leaded_casement():
    image = Image.open(MODULES / "casement_indigo.png").convert("RGBA")
    draw = ImageDraw.Draw(image)
    # Fine blue-grey cames sit inside the existing dark wood rails and amber panes.
    ink = (53, 75, 84, 255)
    light = (111, 140, 147, 255)
    for x in (21, 29):
        draw.line((x, 14, x, 30), fill=ink, width=2)
        draw.point((x - 1, 16), fill=light)
        draw.point((x + 1, 25), fill=light)
    draw.line((18, 21, 32, 21), fill=ink, width=2)
    draw.line((19, 23, 31, 23), fill=light)
    return image


def main():
    MODULES.mkdir(parents=True, exist_ok=True)
    for name, image in (("lime_worn", worn_plaster()),
                        ("roof_worn_slate", worn_slate()),
                        ("casement_leaded", leaded_casement())):
        image.save(MODULES / f"{name}.png", optimize=True)


if __name__ == "__main__":
    main()
