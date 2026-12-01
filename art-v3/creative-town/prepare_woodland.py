#!/usr/bin/env python3
"""Extract and register the woodland pieces from the shared construction master."""
import argparse
from pathlib import Path

from PIL import Image, ImageDraw

from town_style import FOLIAGE, MEADOW, SOURCE, WOOD, cell, palette

ART = Path(__file__).resolve().parent
OUT = ART.parents[1] / "godot/Assets/Art/CreativeTown/Plants"
PREVIEW = ART / "preview/woodland_contact.png"
# Filename, runtime canvas, drawn dimensions at game scale.
PLANTS = (
    ("mature_tree", (96, 96), (94, 96)),
    ("young_tree", (64, 64), (62, 64)),
    ("sapling", (32, 40), (23, 29)),
    ("stump", (32, 24), (26, 21)),
)


def clean_matte(image):
    """Retain the colored silhouette and discard the generator's neutral matte."""
    clean = Image.new("RGBA", image.size)
    for y in range(image.height):
        for x in range(image.width):
            r, g, b, a = image.getpixel((x, y))
            if a < 128 or (min(r, g, b) >= 143 and max(r, g, b) - min(r, g, b) < 46):
                continue
            clean.putpixel((x, y), (r, g, b, 255))
    return clean


def generate():
    source = Image.open(SOURCE).convert("RGBA")
    sprites = {}
    for col, (name, size, max_draw) in enumerate(PLANTS):
        sprite = clean_matte(cell(source, col, 3, inset=10))
        bounds = sprite.getbbox()
        if bounds is None:
            raise ValueError(f"Blank plant cutout: {name}")
        sprite = sprite.crop(bounds)
        sprite.thumbnail(max_draw, Image.Resampling.NEAREST)
        sprite = palette(sprite, WOOD if name == "stump" else FOLIAGE + WOOD)
        canvas = Image.new("RGBA", size)
        canvas.alpha_composite(sprite, ((size[0] - sprite.width) // 2, size[1] - sprite.height))
        if canvas.getbbox()[3] != size[1] or canvas.getchannel("A").getextrema() != (0, 255):
            raise ValueError(f"Plant lacks its bottom anchor or clean transparency: {name}")
        sprites[name] = canvas
    return sprites


def make_contact(sprites):
    zoom = 2
    out = Image.new("RGBA", (832, 236), "#252b23")
    labels = ImageDraw.Draw(out)
    for i, (name, sprite) in enumerate(sprites.items()):
        panel = Image.new("RGBA", (96, 96), MEADOW[2])
        grid = ImageDraw.Draw(panel)
        for offset in (0, 32, 64, 95):
            grid.line((offset, 0, offset, 95), fill=MEADOW[1])
            grid.line((0, offset, 95, offset), fill=MEADOW[1])
        panel.alpha_composite(sprite, (48 - sprite.width // 2, 96 - sprite.height))
        x = 8 + i * 208
        labels.text((x, 7), f"{name.replace('_', ' ').title()} · {sprite.width}×{sprite.height}", fill="#e1d8b2")
        out.alpha_composite(panel.resize((96 * zoom, 96 * zoom), Image.Resampling.NEAREST), (x, 27))
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    sprites = generate()
    for name, sprite in sprites.items():
        path = OUT / f"{name}.png"
        if options.check:
            if Image.open(path).convert("RGBA").tobytes() != sprite.tobytes():
                raise SystemExit(f"Unified town plant differs: {name}")
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            sprite.save(path, optimize=True)
    if not options.check:
        PREVIEW.parent.mkdir(parents=True, exist_ok=True)
        make_contact(sprites).save(PREVIEW, optimize=True)
    print("PASS: four shared-palette plant silhouettes at the registered root line")


if __name__ == "__main__":
    main()
