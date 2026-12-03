#!/usr/bin/env python3
"""Pack the original civic sheets at the laboratory’s native pixel scale."""
import argparse
from pathlib import Path
from PIL import Image, ImageEnhance

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "godot/Assets/Art/ProceduralTown/Modular"


def pack(check: bool) -> None:
    def emit(name: str, image: Image.Image) -> None:
        path = OUTPUT / f"{name}.png"
        if check:
            with Image.open(path) as stored:
                if (stored.mode, stored.size, stored.tobytes()) != (image.mode, image.size, image.tobytes()):
                    raise SystemExit(f"Repack {path}")
        else:
            image.save(path, optimize=True)

    with Image.open(ROOT / "art-v3/procedural-town/source/civic-ground.png") as master:
        w, h = master.size
        stone = master.crop((0, 0, w // 2, h)).convert("RGB")
        grass = master.crop((w // 2, 0, w, h)).convert("RGB")
    # After ground projection a block in the running bond is about 24 by 11.
    stone = stone.resize((96, 128), Image.Resampling.BOX)
    stone = ImageEnhance.Color(stone).enhance(.7)
    grass = grass.resize((168, 192), Image.Resampling.BOX)
    grass = ImageEnhance.Color(grass).enhance(.76)
    grass = ImageEnhance.Contrast(grass).enhance(.86)
    for name, surface in (("civic_stone", stone), ("civic_lawn", grass)):
        packed = surface.quantize(colors=16, dither=Image.Dither.NONE)
        emit(name, packed.convert("RGB"))

    sheets = {
        "garden": [("basin", 132, 133), ("cherry", 94, 97), ("linden", 94, 100),
                   ("flowers", 48, 28), ("stall", 74, 75), ("lamp", 23, 78)],
        "fronts": [("door", 40, 76), ("workshop_door", 64, 64), ("window", 38, 54),
                   ("lancet", 32, 54), ("shop", 52, 58), ("dormer", 58, 70)],
    }
    for sheet, modules in sheets.items():
        with Image.open(Path(__file__).parent / f"source/civic-{sheet}.png") as master:
            for i, (name, width, height) in enumerate(modules):
                x, y = i % 3 * 512, i // 3 * 512
                part = master.crop((x, y, x + 512, y + 512))
                mask = part.getchannel("A").point(lambda a: 255 if a >= 128 else 0)
                part.putalpha(mask)
                part = part.crop(mask.getbbox()).resize((width, height), Image.Resampling.LANCZOS)
                alpha = part.getchannel("A").point(lambda a: 255 if a >= 128 else 0)
                pixels = Image.new("RGB", part.size)
                pixels.paste(part, mask=alpha)
                pixels = pixels.quantize(colors=40, dither=Image.Dither.NONE).convert("RGB")
                pixels.putalpha(alpha)
                emit(f"civic_{name}", pixels)


if __name__ == "__main__":
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--check", action="store_true", help="Compare every native pixel without writing.")
    pack(args.parse_args().check)
