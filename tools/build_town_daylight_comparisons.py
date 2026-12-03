#!/usr/bin/env python3
"""Make 1:1 before/after comparison sheets from the town study captures."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1]
BEFORE = ROOT / "release/linux/town-study/reference"
AFTER = ROOT / "release/linux/town-daylight/reference"
OUTPUT = ROOT / "docs/art/town-daylight"

WIDTH, HEIGHT = 480, 640
GUTTER, MARGIN = 16, 24
IMAGE_TOP, IMAGE_BOTTOM = 114, 754
CANVAS_WIDTH, CANVAS_HEIGHT = 1024, 792
FONT_DIR = Path("/usr/share/fonts/opentype/noto")
REGULAR = FONT_DIR / "NotoSansCJK-Regular.ttc"
SEMIBOLD = FONT_DIR / "NotoSansCJK-Bold.ttc"


def load_font(path: Path, size: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(str(path), size=size)


def paste_crop(canvas: Image.Image, path: Path, left: int, top: int, dest: tuple[int, int]) -> None:
    with Image.open(path) as source:
        if source.size != (1536, 1024):
            raise ValueError(f"Expected native 1536×1024 capture: {path} is {source.size}")
        crop = source.crop((left, top, left + WIDTH, top + HEIGHT))
        canvas.paste(crop, dest)


def build_comparison(name: str, title: str, capture: str,
                     before_crop: tuple[int, int], after_crop: tuple[int, int]) -> None:
    canvas = Image.new("RGB", (CANVAS_WIDTH, CANVAS_HEIGHT), "#17201d")
    draw = ImageDraw.Draw(canvas)
    title_font = load_font(SEMIBOLD, 27)
    label_font = load_font(SEMIBOLD, 18)
    note_font = load_font(REGULAR, 14)
    small_font = load_font(REGULAR, 13)

    draw.text((MARGIN, 13), title, font=title_font, fill="#f0e8d6")
    draw.text((MARGIN, 49), "原生像素 1×｜角色比例相同｜屋頂至街面完整", font=note_font, fill="#c4cbbb")

    left_x = MARGIN
    right_x = MARGIN + WIDTH + GUTTER
    label_y = 82
    draw.text((left_x, label_y), "改前｜原參考", font=label_font, fill="#d7c8ae")
    draw.text((right_x, label_y), "改後｜日光材質", font=label_font, fill="#d9e7ce")

    draw.rounded_rectangle((left_x - 1, IMAGE_TOP - 1, left_x + WIDTH, IMAGE_BOTTOM),
                           radius=3, outline="#52605a", width=1)
    draw.rounded_rectangle((right_x - 1, IMAGE_TOP - 1, right_x + WIDTH, IMAGE_BOTTOM),
                           radius=3, outline="#708675", width=1)
    paste_crop(canvas, BEFORE / capture, before_crop[0], before_crop[1], (left_x, IMAGE_TOP))
    paste_crop(canvas, AFTER / capture, after_crop[0], after_crop[1], (right_x, IMAGE_TOP))
    draw.text((MARGIN, 766), "裁切依入口地面對齊；兩側畫面均未縮放。", font=small_font, fill="#c4cbbb")

    OUTPUT.mkdir(parents=True, exist_ok=True)
    canvas.save(OUTPUT / name, format="PNG", optimize=True)


def main() -> None:
    # The ground anchor is kept at the same image-relative height in each pair.
    build_comparison(
        "inn-before-after.png", "L 型旅店｜立面前後", "inn-02-textured.png",
        before_crop=(528, 180), after_crop=(528, 0),
    )
    build_comparison(
        "workshop-before-after.png", "U 型工坊｜立面前後", "workshop-02-textured.png",
        before_crop=(528, 168), after_crop=(528, 0),
    )


if __name__ == "__main__":
    main()
