#!/usr/bin/env python3
"""Cut the fixture atlas into tightly framed, full-resolution Godot sprites."""
from argparse import ArgumentParser
from pathlib import Path

from PIL import Image


HERE = Path(__file__).resolve().parent
OUT = HERE.parents[2] / "godot/Assets/Art/Dungeon/Fixtures"
NAMES = ("Waystone", "Reliquary", "Cistern", "Lever", "Altar", "SupplyChest")


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    with Image.open(HERE / "source/FixtureAtlas.png") as atlas:
        assert atlas.mode == "RGBA" and atlas.size == (1536, 1024)
        if not options.check:
            OUT.mkdir(parents=True, exist_ok=True)
        for index, name in enumerate(NAMES):
            x, y = index % 3 * 512, index // 3 * 512
            cell = atlas.crop((x, y, x + 512, y + 512))
            # Clear the faint matte outside the silhouette and retain the
            # original coverage on the visible edge. No resampling.
            alpha = cell.getchannel("A").point(lambda opacity: opacity if opacity >= 48 else 0)
            cell.putalpha(alpha)
            bounds = alpha.getbbox()
            if not bounds or bounds[0] <= 1 or bounds[1] <= 1 or bounds[2] >= 511 or bounds[3] >= 511:
                raise ValueError(f"{name}: silhouette leaves its atlas cell")
            left, top, right, bottom = bounds
            sprite = cell.crop((left - 1, top - 1, right + 1, bottom + 1))
            path = OUT / f"{name}.png"
            if options.check:
                with Image.open(path) as current:
                    assert current.size == sprite.size and current.tobytes() == sprite.tobytes(), name
            else:
                sprite.save(path, optimize=True)
            print(f"{name}: {sprite.width} × {sprite.height} intact source pixels")


if __name__ == "__main__":
    main()
