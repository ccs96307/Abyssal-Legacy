"""Pack the two treasure chest poses on a common drawing and collision anchor."""
import argparse
from pathlib import Path

from PIL import Image

SOURCE = Path(__file__).with_name("treasure_chest_source.png")
OUTPUT = Path(__file__).resolve().parents[3] / "godot/Assets/Art/Dungeon/TreasureChest.png"
def pack() -> Image.Image:
    sheet = Image.open(SOURCE).convert("RGBA")
    width = sheet.width // 2
    poses = []
    for column in range(2):
        pose = sheet.crop((column * width, 0, (column + 1) * width, sheet.height))
        mask = pose.getchannel("A").point(lambda alpha: 255 if alpha >= 160 else 0)
        bounds = mask.getbbox()
        if bounds is None:
            raise ValueError(f"Missing treasure chest pose {column}")
        pose.putalpha(mask)
        poses.append(pose.crop(bounds))

    cell_width = max(pose.width for pose in poses) + 4
    cell_height = max(pose.height for pose in poses) + 4
    atlas = Image.new("RGBA", (2 * cell_width, cell_height))
    for column, pose in enumerate(poses):
        # Preserve the painted source pixels and put both lids on one ground line.
        atlas.paste(pose, (column * cell_width + (cell_width - pose.width) // 2,
                          cell_height - 2 - pose.height))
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
