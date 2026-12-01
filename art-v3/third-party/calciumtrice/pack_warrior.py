#!/usr/bin/env python3
"""Arrange Calciumtrice's original sword poses without changing any pixels."""
import argparse
from pathlib import Path

from PIL import Image

SOURCE = Path(__file__).resolve().parent
DESTINATION = SOURCE.parents[2] / "godot/Assets/Art/SwordReference"
CELL = 64
# Source order is right, front, left, back. Output order is down, left, right, up.
SHEETS = {
    "actor": ((11, 17, 5, 23), 6),
    "walk": ((9, 15, 3, 21), 8),
    "idle": ((7, 13, 1, 19), 12),
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    original = Image.open(SOURCE / "warrior.png").convert("RGBA")
    for name, (rows, frames) in SHEETS.items():
        width = frames * CELL
        atlas = Image.new("RGBA", (width, len(rows) * CELL))
        for row, index in enumerate(rows):
            atlas.paste(original.crop((0, index * CELL, width, (index + 1) * CELL)), (0, row * CELL))
        path = DESTINATION / (name + ".png")
        if args.check:
            with Image.open(path) as shipped:
                if shipped.size != atlas.size or shipped.convert("RGBA").tobytes() != atlas.tobytes():
                    raise SystemExit(f"Original pixel check failed for {path.name}")
        else:
            atlas.save(path)
    print("Verified Calciumtrice's original four-facing sword, walk and idle cels.")


if __name__ == "__main__":
    main()
