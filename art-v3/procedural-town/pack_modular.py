#!/usr/bin/env python3
"""Crop the three original ImageGen sheets into individual architecture modules."""
import argparse
from pathlib import Path

from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
DESTINATION = ROOT / "godot/Assets/Art/ProceduralTown/Modular"
FACADE = [
    ("door_arch", 85, 84), ("door_oak", 72, 74), ("window_stone", 32, 35), ("window_oak", 27, 28),
    ("shop_window", 40, 36), ("window_bay", 39, 41), ("awning", 67, 39), ("lamp", 13, 16),
    ("post", 12, 40), ("quoin", 16, 33), ("foundation", 42, 16), ("window_flowers", 38, 35),
]
ROOF = [
    ("ridge_slate", 58, 15), ("ridge_terracotta", 58, 15), ("ridge_shingle", 58, 15), ("chimney", 22, 44),
    ("dormer", 38, 43), ("gable", 68, 61), ("turret", 47, 58), ("beam", 58, 22),
]
SURFACES = [
    ("slate", 82), ("terracotta", 76), ("shingle", 76),
    ("stone", 104), ("plaster", 112), ("timber", 112),
]


def region(image, index, columns, rows):
    column, row = index % columns, index // columns
    return image.crop((column * image.width // columns, row * image.height // rows,
                       (column + 1) * image.width // columns, (row + 1) * image.height // rows))


def cutouts(path, entries, rows, alpha_cutoff):
    source = Image.open(path).convert("RGBA")
    for index, (name, width, height) in enumerate(entries):
        part = region(source, index, 4, rows)
        alpha = part.getchannel("A").point(lambda value: 255 if value >= alpha_cutoff else 0)
        box = alpha.getbbox()
        if not box:
            raise ValueError(f"Empty architecture module {name}")
        part.putalpha(alpha)
        cropped = part.crop(box)
        # Area filtering preserves the source's carved shading at native scale.
        # Reapply a binary alpha boundary for nearest-neighbour in the game.
        native = cropped.resize((width, height), Image.Resampling.LANCZOS)
        native.putalpha(native.getchannel("A").point(lambda value: 255 if value >= 128 else 0))
        native.save(DESTINATION / f"{name}.png", optimize=True)


def surfaces(path):
    source = Image.open(path).convert("RGB")
    for index, (name, size) in enumerate(SURFACES):
        material = region(source, index, 3, 2)
        inset = 4
        material = material.crop((inset, inset, material.width - inset, material.height - inset))
        material = material.resize((size, size), Image.Resampling.LANCZOS)
        material = material.filter(ImageFilter.UnsharpMask(radius=.7, percent=68, threshold=2))
        material.save(DESTINATION / f"{name}.png", optimize=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("facades", type=Path)
    parser.add_argument("roofs", type=Path)
    parser.add_argument("surfaces", type=Path)
    args = parser.parse_args()
    DESTINATION.mkdir(parents=True, exist_ok=True)
    cutouts(args.facades, FACADE, 3, 210)
    cutouts(args.roofs, ROOF, 2, 185)
    surfaces(args.surfaces)


if __name__ == "__main__":
    main()
