"""Shared source registration and pixel ramps for the creative-town kit."""
from functools import lru_cache
from pathlib import Path

from PIL import Image, ImageColor, ImageFilter

ART = Path(__file__).resolve().parent
SOURCE = ART / "source/unified-kit-master.png"

# One value ladder under upper-left sunlight. The wood ramp is shared by
# floorboards, the wall/fence profiles and plant trunks.
WOOD = ("#382c24", "#583b27", "#785034", "#97633a", "#b27c45", "#ca9655", "#e0b56e")
FOLIAGE = ("#33462f", "#485d34", "#59773b", "#6f8d43", "#84a34d", "#9dbb5c", "#b1c874")
MEADOW = ("#536837", "#627b3d", "#708944", "#7e994a", "#8da853")
EARTH = ("#534031", "#714e35", "#8b603e", "#a67747", "#bd8c52", "#d4a767")
STONE = ("#514f40", "#6d6953", "#858069", "#a09a78", "#b9b08f", "#d0c6a3", "#e0d5b1")
WATER = ("#285365", "#32677a", "#3a7d8a", "#4b9398", "#69aaa6")


def cell(source, col, row, inset=0):
    width, height = source.size
    x0, x1 = (round(i * width / 4) for i in (col, col + 1))
    y0, y1 = (round(i * height / 4) for i in (row, row + 1))
    return source.crop((x0 + inset, y0 + inset, x1 - inset, y1 - inset))


@lru_cache
def closest(rgb, ramp):
    return min(ramp, key=lambda color: sum(weight * (a - b) ** 2
                                           for a, b, weight in zip(rgb, color, (2, 4, 2))))


def palette(image, colors, smooth=False):
    """Constrain sampled pixels to the shared ramps without edge dithering."""
    ramp = tuple(ImageColor.getrgb(color) for color in colors)
    color = image.convert("RGB")
    if smooth:
        color = color.filter(ImageFilter.MedianFilter(3))
    size = color.size
    result = Image.new("RGB", size)
    result.putdata([closest(pixel, ramp) for pixel in color.get_flattened_data()])
    if image.mode == "RGBA":
        result.putalpha(image.getchannel("A"))
    return result
