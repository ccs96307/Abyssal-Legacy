"""LPC-aligned color-ramp treatment for the high-detail goblin paintings.

This works on a cel at its authored resolution. It preserves alpha, dimensions,
silhouette, and registration; the only operation is edge-preserving material
palette assignment with discrete LPC-like color ramps.
"""

from colorsys import rgb_to_hsv
from functools import lru_cache

from PIL import Image


# Palette colors are sampled from the shipped LPC hero and profession cels,
# with green skin and metal extended from the same compact, warm ramp language.
_RAMPS = {
    "outline": ((24, 18, 24), (39, 25, 32), (43, 28, 29), (58, 32, 32), (77, 43, 39)),
    "skin": ((30, 49, 35), (53, 78, 44), (83, 111, 55), (119, 144, 73), (151, 171, 100)),
    "leather": ((49, 24, 25), (75, 43, 29), (112, 67, 37), (153, 97, 60), (194, 136, 83)),
    "copper": ((58, 25, 22), (95, 49, 28), (137, 76, 38), (181, 123, 52), (224, 172, 85)),
    "steel": ((27, 28, 39), (46, 49, 66), (77, 77, 97), (121, 127, 146), (190, 191, 191)),
    "bone": ((83, 74, 57), (137, 126, 98), (180, 168, 131), (229, 230, 199), (250, 236, 218)),
    "cloth": ((49, 18, 27), (83, 29, 39), (117, 39, 48), (153, 66, 60), (194, 104, 77)),
    "olive": ((27, 40, 34), (43, 59, 38), (64, 82, 43), (91, 108, 54), (123, 136, 70)),
}


def _ramp_index(value):
    # Keep large authored light/shadow shapes while removing painted micro-noise.
    if value < 0.17:
        return 0
    if value < 0.30:
        return 1
    if value < 0.47:
        return 2
    if value < 0.69:
        return 3
    return 4


@lru_cache(maxsize=65536)
def _styled_rgb(rgb, skin_hue, cape):
    r, g, b = rgb
    h, s, v = rgb_to_hsv(r / 255.0, g / 255.0, b / 255.0)
    # LPC's plum-brown edge is a deliberate family color, rather than black.
    if v < 0.19:
        family = "outline"
    elif (s < 0.16 or 0.45 <= h <= 0.85 or (s < 0.27 and h <= 0.11)) and v < 0.91:
        family = "steel"
    elif s < 0.26 and v >= 0.80:
        family = "bone"
    elif cape and 0.134 <= h <= 0.25 and v < 0.68:
        family = "olive"
    elif skin_hue <= h <= 0.42 and s >= 0.31:
        family = "skin"
    elif h >= 0.91 or h <= 0.027:
        family = "cloth"
    elif h > 0.115 and s < 0.34 and v > 0.61:
        family = "bone"
    elif 0.075 <= h < skin_hue and v > 0.67:
        family = "copper"
    else:
        family = "leather"
    return _RAMPS[family][_ramp_index(v)]


def style_painting(paint, role):
    """Color an authored RGBA cel at its original resolution and alpha."""
    cape = role == "archer"
    # The two source banks use different ochres for skin. Keep thresholds tied
    # to their pigments so animation poses and attachments share the same ramp.
    skin_hue = 0.109 if cape else 0.098
    out = [(*_styled_rgb((r, g, b), skin_hue, cape), a) if a else (0, 0, 0, 0)
           for r, g, b, a in paint.getdata()]
    result = Image.new("RGBA", paint.size)
    result.putdata(out)
    return result
