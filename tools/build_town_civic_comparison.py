#!/usr/bin/env python3
"""Build native-scale before/after contact sheets for town civic-space revisions."""

from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1]
OLD_DEFAULT = ROOT / "release/linux/town-daylight/towns"
NEW_DEFAULT = ROOT / "release/linux/town-civic/towns"
OUT_DEFAULT = ROOT / "docs/art/town-civic"

# seed, x, y, width, height in the older canvas. Align using world origins.
# Crop pixels are never resampled or annotated.
CASES = (
    (1010, 1758, 916, 389, 321),
    (1010, 2043, 135, 391, 265),
    (1011, 631, 376, 427, 599),
    # Broad square framing keeps both the fountain and nearby roof skyline visible.
    (1012, 1119, 98, 545, 572),
    (1012, 1158, 604, 292, 230),
    (1013, 1122, 177, 248, 194),
)

BG = (29, 33, 41)
CELL = (39, 44, 53)
LINE = (76, 83, 93)
TEXT = (240, 232, 211)
ACCENT = (205, 177, 119)


def font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    candidates = (
        "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/truetype/noto/NotoSansCJK-Regular.ttc",
    )
    for candidate in candidates:
        if Path(candidate).exists():
            return ImageFont.truetype(candidate, size=size)
    return ImageFont.load_default()


def load_pair(directory: Path, seed: int, box: tuple[int, int, int, int]) -> Image.Image:
    path = directory / f"seed-{seed}.png"
    if not path.is_file():
        raise FileNotFoundError(f"Missing town render: {path}")
    with Image.open(path) as source:
        source.load()
        x, y, width, height = box
        if x < 0 or y < 0 or x + width > source.width or y + height > source.height:
            raise ValueError(f"Crop {box} is outside {path} ({source.width}x{source.height})")
        return source.crop((x, y, x + width, y + height)).convert("RGB")


def build_sheet(cases: tuple[tuple[int, int, int, int, int], ...], old_dir: Path,
                new_dir: Path, destination: Path, first_case: int) -> None:
    loaded = []
    for case_number, (seed, x, y, width, height) in enumerate(cases, first_case):
        box = (x, y, width, height)
        old_crop = load_pair(old_dir, seed, box)
        # A north-edge prop extends the 1010 canvas by one projected row.
        offset = 22 if seed == 1010 else 0
        new_crop = load_pair(new_dir, seed, (x, y + offset, width, height))
        # Small interiors of the three reported gaps, clear of frames,
        # turquoise glazing and real gardens. Check the rendered pixels too.
        gaps = {1: (158, 156, 166, 167), 2: (170, 149, 186, 161),
                3: (300, 151, 320, 175)}
        if case_number in gaps:
            patch = new_crop.crop(gaps[case_number])
            if any(g > r + 8 and g > b + 12 for _, (r, g, b)
                   in patch.getcolors(patch.width * patch.height)):
                raise ValueError(f"Lawn visible in case {case_number}, seed {seed}")
        if case_number == 4:
            new_crop.save(destination.parent / "plaza-1012.png")
        if old_crop.size != new_crop.size:
            raise ValueError(f"Case {case_number} crop sizes differ: {old_crop.size} vs {new_crop.size}")
        loaded.append((case_number, seed, box, old_crop, new_crop))

    margin, gap = 22, 18
    label_font, title_font = font(20), font(17)
    cell_width = max(item[3].width for item in loaded) + 2 * margin
    row_heights = [item[3].height + 48 for item in loaded]
    header_height = 64
    sheet_width = margin * 2 + cell_width * 2 + gap
    sheet_height = header_height + sum(row_heights) + gap * (len(loaded) - 1) + margin
    sheet = Image.new("RGB", (sheet_width, sheet_height), BG)
    draw = ImageDraw.Draw(sheet)

    headers = ("前版", "本版")
    for col, label in enumerate(headers):
        cell_x = margin + col * (cell_width + gap)
        draw.rounded_rectangle((cell_x, 12, cell_x + cell_width, header_height - 8),
                               radius=8, fill=CELL, outline=LINE, width=1)
        draw.text((cell_x + 16, 21), label, font=label_font, fill=ACCENT)

    y = header_height
    for row_index, ((case_number, seed, box, old_crop, new_crop), row_height) in enumerate(zip(loaded, row_heights)):
        draw.text((margin, y + 1), f"種子 {seed}｜案例 {case_number}", font=title_font, fill=TEXT)
        image_y = y + 27
        for col, crop in enumerate((old_crop, new_crop)):
            cell_x = margin + col * (cell_width + gap)
            draw.rounded_rectangle((cell_x, image_y, cell_x + cell_width,
                                    image_y + row_height - 27), radius=5,
                                   fill=CELL, outline=LINE, width=1)
            x = cell_x + (cell_width - crop.width) // 2
            crop_y = image_y + (row_height - 27 - crop.height) // 2
            sheet.paste(crop, (x, crop_y))
        y += row_height
        if row_index < len(loaded) - 1:
            y += gap

    destination.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(destination, format="PNG", optimize=True)
    print(f"{destination}: {sheet.width}x{sheet.height}")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--old-towns", type=Path, default=OLD_DEFAULT,
                        help=f"old export directory (default: {OLD_DEFAULT})")
    parser.add_argument("--towns", type=Path, default=NEW_DEFAULT,
                        help=f"new export directory (default: {NEW_DEFAULT})")
    parser.add_argument("--out", type=Path, default=OUT_DEFAULT,
                        help=f"output directory (default: {OUT_DEFAULT})")
    args = parser.parse_args()

    build_sheet(CASES[:3], args.old_towns, args.towns, args.out / "structure.png", 1)
    build_sheet(CASES[3:], args.old_towns, args.towns, args.out / "square.png", 4)


if __name__ == "__main__":
    main()
