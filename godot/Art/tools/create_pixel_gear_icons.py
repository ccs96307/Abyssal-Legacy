#!/usr/bin/env python3
"""Build a consistent low-resolution equipment icon set from the authored source icons."""
from __future__ import annotations

import argparse
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "Assets/Art/Interface/Gear"
DEST = ROOT / "Assets/Art/Interface/Gear/Pixel"
NAMES = (
    "Mantle", "Relic", "Fang", "LarkspurCap",
    "WayfarerStaff", "Pendant", "SilverAmulet", "WayfarerGloves", "Sword",
    "Shield", "Mail", "Hood", "TrailBoots", "Gloves", "Boots",
    "RatfangDagger", "PilgrimShoes", "LarkspurTrade", "Ash", "Potion",
    "Timber", "Stone", "Scroll", "Fungus",
)
NATIVE_ICONS = ("DeepstoneGreatsword", "Ring", "EmberBand")


def pixel_icon(source: Path) -> Image.Image:
    with Image.open(source) as original:
        image = original.convert("RGBA")
    alpha = image.getchannel("A").point(lambda value: 255 if value >= 128 else 0)
    image.putalpha(alpha)
    bounds = alpha.getbbox()
    if bounds is None:
        raise ValueError(f"Icon has no visible pixels: {source}")
    image = image.crop(bounds)
    scale = min(26 / image.width, 26 / image.height)
    width = max(1, round(image.width * scale))
    height = max(1, round(image.height * scale))
    image = image.resize((width, height), Image.Resampling.NEAREST)
    rgb = image.convert("RGB").quantize(
        colors=24, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE
    ).convert("RGB")
    image = Image.merge("RGBA", (*rgb.split(), image.getchannel("A")))
    canvas = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    canvas.alpha_composite(image, ((32 - width) // 2, (32 - height) // 2))
    return canvas.resize((128, 128), Image.Resampling.NEAREST)


def native_icon(name: str) -> Image.Image:
    image = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    if name == "DeepstoneGreatsword":
        # A long broad two-handed blade; its silhouette is intentionally wider than
        # the narrow sword and crescent Ratfang Dagger.
        draw.polygon([(9, 20), (23, 4), (28, 2), (30, 5), (18, 23), (14, 25)], fill="#202433")
        draw.polygon([(12, 19), (24, 5), (27, 5), (26, 9), (17, 21), (14, 22)], fill="#96aab1")
        draw.polygon([(24, 5), (27, 5), (26, 9), (16, 20), (15, 18)], fill="#e1e7dc")
        draw.line([(16, 20), (27, 7)], fill="#657e89", width=1)
        draw.line([(11, 18), (18, 25)], fill="#252c35", width=3)
        draw.line([(10, 19), (16, 25)], fill="#b79b5f", width=2)
        draw.line([(8, 23), (13, 28)], fill="#593a27", width=3)
        draw.line([(8, 23), (11, 26)], fill="#c39358", width=1)
        draw.rectangle((5, 26, 9, 29), fill="#30343c")
    elif name in ("Ring", "EmberBand"):
        # A separate jewelry silhouette: open gold band and a small mounted stone.
        stone = "#e67b45" if name == "EmberBand" else "#63a99e"
        stone_light = "#ffd48a" if name == "EmberBand" else "#c0eee0"
        draw.ellipse((5, 11, 27, 28), fill="#352316", outline="#17151a", width=1)
        draw.ellipse((8, 13, 24, 25), fill="#bb8b42", outline="#e0bd72", width=1)
        draw.ellipse((12, 16, 20, 23), fill=(0, 0, 0, 0))
        draw.line((8, 15, 12, 12), fill="#f4d28b", width=1)
        draw.line((20, 25, 24, 21), fill="#785027", width=1)
        draw.polygon([(13, 11), (16, 5), (20, 11), (16, 14)], fill="#45251f", outline="#17151a")
        draw.polygon([(14, 10), (16, 6), (18, 10), (16, 12)], fill=stone)
        draw.point((16, 7), fill=stone_light)
    return image


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true", help="Verify generated assets without writing")
    args = parser.parse_args()
    if not args.check:
        DEST.mkdir(parents=True, exist_ok=True)
    for name in NAMES + NATIVE_ICONS:
        target = DEST / f"{name}.png"
        generated = (native_icon(name).resize((128, 128), Image.Resampling.NEAREST)
                     if name in NATIVE_ICONS else pixel_icon(SOURCE / f"{name}.png"))
        if args.check:
            if not target.is_file():
                raise SystemExit(f"Missing pixel gear icon: {target}")
            with Image.open(target) as packed:
                if packed.size != generated.size or packed.convert("RGBA").tobytes() != generated.tobytes():
                    raise SystemExit(f"Repack pixel gear icon: {target}")
        else:
            generated.save(target, optimize=True)
    print(f"{'Checked' if args.check else 'Built'} {len(NAMES) + len(NATIVE_ICONS)} pixel gear icons")


if __name__ == "__main__":
    main()
