"""Fit the two reference actors' new roll paintings into their native atlases."""
import argparse
from pathlib import Path

from PIL import Image

SOURCE = Path(__file__).resolve().parent
ASSETS = SOURCE.parents[1] / "godot/Assets/Art/SwordReference"
COLUMNS, ROWS = 6, 4
CONFIG = {
    "slash": (128, 96, 42, "slash_idle.png"),
    "thrust": (64, 48, 29, "idle.png"),
}


def prepare(name: str, cell: int, baseline: int, standing_height: int, idle: str) -> Image.Image:
    with Image.open(SOURCE / f"{name}_painting.png") as uploaded:
        source = uploaded.convert("RGBA")
    with Image.open(ASSETS / idle) as reference:
        rgba = reference.convert("RGBA")
    colors = sorted({pixel[:3] for pixel in rgba.get_flattened_data() if pixel[3] == 255})
    palette = Image.new("P", (1, 1))
    palette.putpalette([channel for rgb in colors[:256] for channel in rgb])
    out = Image.new("RGBA", (cell * COLUMNS, cell * ROWS))
    for row in range(ROWS):
        cels = []
        for col in range(COLUMNS):
            figure = source.crop((
                source.width * col // COLUMNS, source.height * row // ROWS,
                source.width * (col + 1) // COLUMNS, source.height * (row + 1) // ROWS,
            ))
            figure.putalpha(figure.getchannel("A").point(lambda a: 255 if a >= 180 else 0))
            bounds = figure.getbbox()
            if bounds is None:
                raise ValueError(f"Empty {name} roll cel at row {row}, column {col}.")
            cels.append(figure.crop(bounds))
        scale = standing_height / max(cels[0].height, cels[-1].height)
        for col, figure in enumerate(cels):
            width, height = round(figure.width * scale), round(figure.height * scale)
            if width >= cell or height > baseline:
                raise ValueError(f"{name} roll cel is wider or taller than its frame.")
            figure = figure.resize((width, height), Image.Resampling.NEAREST)
            rgb = figure.convert("RGB").quantize(palette=palette, dither=Image.Dither.NONE).convert("RGB")
            rgb.putalpha(figure.getchannel("A"))
            out.alpha_composite(rgb, (col * cell + (cell - width) // 2, row * cell + baseline - height))
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    check = parser.parse_args().check
    for name, config in CONFIG.items():
        result = prepare(name, *config)
        output = ASSETS / f"{name}_roll.png"
        if check:
            with Image.open(output) as packed:
                if packed.size != result.size or packed.convert("RGBA").tobytes() != result.tobytes():
                    raise SystemExit(f"Repack {output.name} from its painting.")
        else:
            result.save(output)
    print("Verified 24 directional roll cels for each weapon.")


if __name__ == "__main__":
    main()
