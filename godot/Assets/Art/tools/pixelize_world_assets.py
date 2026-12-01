#!/usr/bin/env python3
"""Convert packed world textures from a source tree to two-pixel runtime art."""

import argparse
from pathlib import Path

from PIL import Image, ImageEnhance


PAVING = tuple(Path("DungeonTiles", name + "Paving.png") for name in
               ("Pilgrim", "Foundry", "Cavern", "Ivory", "Basalt"))
LANDMARKS = tuple(Path("Landmarks", name + ".png") for name in
                  ("Brazier", "Compass", "GoldenArch", "Mycelium", "PilgrimTent",
                   "RedStandard", "Reliquary", "Runner", "Sentinel", "Wyrdwood"))
CAMP = tuple(Path("Camp", name + ".png") for name in
             ("Altar", "Bed", "Chest", "Door", "Hearth", "Workbench"))


def convert(source: Path, output: Path, colors: int, contrast: float, hard_edges: bool) -> None:
    with Image.open(source) as original:
        image = original.convert("RGBA")
    small_size = (max(1, image.width // 2), max(1, image.height // 2))
    small = image.convert("RGB").resize(small_size, Image.Resampling.NEAREST)
    small = small.quantize(colors=colors, method=Image.Quantize.MEDIANCUT,
                           dither=Image.Dither.NONE).convert("RGB")
    small = ImageEnhance.Contrast(small).enhance(contrast)
    pixels = small.resize(image.size, Image.Resampling.NEAREST)
    alpha = image.getchannel("A")
    if hard_edges:
        alpha = alpha.resize(small_size, Image.Resampling.NEAREST).point(lambda a: 255 if a >= 128 else 0)
        alpha = alpha.resize(image.size, Image.Resampling.NEAREST)
    pixels.putalpha(alpha)
    output.parent.mkdir(parents=True, exist_ok=True)
    pixels.save(output, optimize=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source_tree", type=Path, help="Packed original textures, before pixel treatment")
    parser.add_argument("output_tree", type=Path, help="Separate runtime or staging texture tree")
    parser.add_argument("--group", choices=("all", "paving", "landmarks", "camp"), default="all")
    args = parser.parse_args()
    groups = {"paving": (PAVING, 32, 1.12, False),
              "landmarks": (LANDMARKS, 48, 1.08, False),
              "camp": (CAMP, 32, 1.12, True)}
    selected = groups.values() if args.group == "all" else [groups[args.group]]
    for paths, _, _, _ in selected:
        for relative in paths:
            source, output = args.source_tree / relative, args.output_tree / relative
            if not source.is_file():
                parser.error(f"missing source texture {source}")
            if source.resolve() == output.resolve() or (output.exists() and source.samefile(output)):
                parser.error(f"output would overwrite the source texture {source}")
    for paths, colors, contrast, hard_edges in selected:
        for relative in paths:
            convert(args.source_tree / relative, args.output_tree / relative, colors, contrast, hard_edges)


if __name__ == "__main__":
    main()
