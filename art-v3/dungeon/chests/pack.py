"""Pack the two treasure chest poses on a common drawing and collision anchor."""
import argparse
from pathlib import Path

from PIL import Image

SOURCE = Path(__file__).with_name("treasure_chest_source.png")
OUTPUT = Path(__file__).resolve().parents[3] / "godot/Assets/Art/Dungeon/TreasureChest.png"
CELL = 56
BOTTOM = 47


def pack() -> Image.Image:
    sheet = Image.open(SOURCE).convert("RGBA")
    width = sheet.width // 2
    atlas = Image.new("RGBA", (2 * CELL, CELL))
    for column in range(2):
        pose = sheet.crop((column * width, 0, (column + 1) * width, sheet.height))
        mask = pose.getchannel("A").point(lambda alpha: 255 if alpha >= 160 else 0)
        bounds = mask.getbbox()
        if bounds is None:
            raise ValueError(f"Missing treasure chest pose {column}")
        pose = pose.crop(bounds)
        size = (42, round(pose.height * 42 / pose.width))
        pose = pose.resize(size, Image.Resampling.NEAREST)
        mask = mask.crop(bounds).resize(size, Image.Resampling.BOX)
        pose.putalpha(mask.point(lambda alpha: 255 if alpha >= 144 else 0))
        pose = pose.crop(pose.getbbox())
        atlas.alpha_composite(pose, (column * CELL + (CELL - pose.width) // 2, BOTTOM - pose.height))
    return atlas


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    result = pack()
    if parser.parse_args().check:
        with Image.open(OUTPUT) as existing:
            if result.tobytes() != existing.convert("RGBA").tobytes() or result.size != existing.size:
                raise SystemExit(f"Stale treasure chest atlas: {OUTPUT}")
    else:
        result.save(OUTPUT, optimize=True)
