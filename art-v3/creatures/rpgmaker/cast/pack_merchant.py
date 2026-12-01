"""Dress the approved LPC camp avatar as the original Larkspur trader."""
from argparse import ArgumentParser
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[4]
ART = ROOT / "godot/Assets/Art"
SOURCE = ART / "SwordReference/lpc_idle.png"
OUT = ART / "CharactersRpgMaker/camp_merchant.png"
CELL = 128
COAT = {
    (75, 43, 19): (21, 48, 44),
    (112, 67, 37): (33, 76, 62),
    (117, 80, 45): (48, 105, 81),
    (154, 111, 55): (71, 136, 105),
}
INK = "#292334"
FELT = "#523951"
VELVET = "#79556e"
SEAM = "#b38783"
BRONZE = "#bc8d52"


def dress(source, row):
    out = source.copy()
    for y in range(65, 87):
        for x in range(48, 81):
            color = source.getpixel((x, y))
            if color[3] and color[:3] in COAT:
                out.putpixel((x, y), (*COAT[color[:3]], 255))

    head = source.crop((50, 42, 78, 59)).getbbox()
    crown_top = head[1] + 42
    center = 64 if row in (0, 3) else 65 if row == 1 else 63

    def points(offsets, level):
        return [(center + x, level + y) for x, y in offsets]

    draw = ImageDraw.Draw(out)
    draw.polygon(points([(-11, 8), (-13, 6), (-10, 2), (-8, 0), (6, 0), (10, 2),
                         (12, 4), (13, 7), (10, 9), (-8, 9)], crown_top - 2), fill=INK)
    draw.polygon(points([(-11, 6), (-9, 2), (-6, 1), (5, 1), (9, 3), (11, 5),
                         (10, 7), (-9, 7)], crown_top - 2), fill=FELT)
    draw.line(points([(-8, 3), (-5, 2), (4, 2), (8, 3)], crown_top - 2), fill=VELVET, width=2)
    draw.line(points([(-10, 6), (-4, 6), (4, 6), (9, 5)], crown_top - 2), fill=SEAM)
    draw.point((center + (7 if row != 2 else -7), crown_top + 4), fill=BRONZE)

    if row == 0:
        draw.line([(59, 68), (64, 70), (70, 67)], fill="#55402f", width=2)
        draw.line([(61, 69), (65, 72), (68, 69)], fill="#795340", width=2)
        draw.line([(56, 70), (67, 80)], fill="#624634", width=2)
        draw.point((62, 76), fill=BRONZE)
    elif row in (1, 2):
        offset = -1 if row == 1 else 1
        draw.line([(center + offset * 4, 66), (center + offset * 6, 69), (center + offset * 3, 71)],
                  fill="#694637", width=2)
    else:
        draw.polygon([(56, 70), (69, 70), (72, 74), (71, 85), (57, 85), (54, 82)], fill="#322334")
        draw.polygon([(57, 71), (68, 71), (70, 75), (69, 83), (57, 83), (55, 80)], fill="#796049")
        draw.line([(56, 76), (69, 76)], fill=BRONZE)
        draw.rectangle((61, 75, 64, 79), fill="#c69250", outline="#2e2531")
    return out


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    with Image.open(SOURCE) as im:
        atlas = im.convert("RGBA")
    result = Image.new("RGBA", atlas.size)
    for row in range(4):
        for frame in range(2):
            x, y = frame * CELL, row * CELL
            result.alpha_composite(dress(atlas.crop((x, y, x + CELL, y + CELL)), row), (x, y))
    if args.check:
        with Image.open(OUT) as shipped:
            if shipped.size != result.size or shipped.convert("RGBA").tobytes() != result.tobytes():
                raise SystemExit("Camp trader atlas differs from deterministic pack.")
    else:
        result.save(OUT)
    print("Verified camp trader, four facings and matching idle baseline.")


if __name__ == "__main__":
    main()
