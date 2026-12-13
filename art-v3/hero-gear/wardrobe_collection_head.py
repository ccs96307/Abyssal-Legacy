"""Three LPC collection headwear overlays, registered to the shared bald hero.

Each style reuses the proven skull contour/pose fit in wardrobe_head and then
adds restrained palette work and hand-authored pixel accents.  The output stays
in the native 128x128 source cell so the compositor can preserve full quality.
"""
from __future__ import annotations

from PIL import Image, ImageDraw

from wardrobe_head import headwear as _base_headwear

SIZE = 128
_NAMES = {"hood_ridgewalker", "helm_forgeguard", "hat_runekeeper"}

# Color families are intentionally shared with the collection torso materials.
_PALETTES = {
    "hood_ridgewalker": {
        (75, 43, 19): (35, 52, 43), (112, 67, 37): (59, 82, 60),
        (117, 80, 45): (75, 99, 68), (154, 102, 59): (103, 125, 79),
        (39, 25, 32): (30, 39, 36), (43, 28, 29): (30, 39, 36),
        (196, 181, 159): (157, 166, 127), (229, 230, 199): (192, 204, 158),
    },
    "helm_forgeguard": {
        (75, 43, 19): (55, 55, 64), (112, 67, 37): (88, 93, 105),
        (117, 80, 45): (116, 123, 133), (154, 102, 59): (144, 151, 155),
        (39, 25, 32): (35, 34, 42), (43, 28, 29): (35, 34, 42),
        (196, 181, 159): (195, 186, 161), (229, 230, 199): (224, 216, 184),
    },
    "hat_runekeeper": {
        (75, 43, 19): (37, 39, 75), (112, 67, 37): (53, 56, 99),
        (117, 80, 45): (67, 71, 119), (154, 102, 59): (91, 91, 143),
        (39, 25, 32): (32, 31, 58), (43, 28, 29): (32, 31, 58),
        (196, 181, 159): (166, 151, 116), (229, 230, 199): (202, 185, 132),
    },
}

def _recolor(img: Image.Image, palette: dict) -> Image.Image:
    px = img.load()
    lut = {tuple(k): tuple(v) + (255,) for k, v in palette.items()}
    for y in range(img.height):
        for x in range(img.width):
            c = px[x, y]
            if c[3] and c[:3] in lut:
                px[x, y] = lut[c[:3]]
    return img

def _details(img: Image.Image, name: str, bounds=None, direction="down") -> None:
    """Add tiny readable construction details inside the fitted silhouette."""
    box = bounds or img.getbbox()
    if not box:
        return
    x0, y0, x1, y1 = box
    d = ImageDraw.Draw(img)
    if name == "hood_ridgewalker":
        # A clean bright binding follows the upper brow and a small seam marks
        # the crown; these remain inside the hood silhouette and off the eyes.
        c = (164, 177, 116, 255)
        d.line([(x0 + 3, y0 + 6), (x0 + 6, y0 + 3), (x0 + 10, y0 + 2)], fill=c)
        d.point((x0 + 5, y0 + 5), fill=(202, 204, 143, 255))
    elif name == "helm_forgeguard":
        # Open-face kettle helm: reinforced brow, cheek wings and warm rivets.
        # The clear central aperture keeps the LPC eye/face landmarks legible.
        c = (190, 139, 69, 255)
        d.line([(x0 + 4, y0 + 7), (x0 + 7, y0 + 6), (x0 + 10, y0 + 6), (x0 + 13, y0 + 7)], fill=c)
        d.line([(x0 + 2, y0 + 9), (x0 + 3, y0 + 13)], fill=(116, 123, 133, 255))
        d.line([(x1 - 3, y0 + 9), (x1 - 2, y0 + 13)], fill=(116, 123, 133, 255))
        d.point((x0 + 4, y0 + 10), fill=(224, 184, 105, 255))
        d.point((x1 - 5, y0 + 10), fill=(224, 184, 105, 255))
        if direction == "up":
            # A proper rear bowl reaches to the nape, fully covering the bald
            # scalp that showed beneath the old shallow cap.
            d.polygon([(x0 + 4, y0 + 9), (x0 + 7, y0 + 7), (x1 - 7, y0 + 7),
                       (x1 - 4, y0 + 10), (x1 - 5, y1 - 2), (x1 - 8, y1),
                       (x0 + 8, y1), (x0 + 5, y1 - 2)], fill=(88, 93, 105, 255))
            d.line([(x0 + 7, y0 + 10), (x0 + 8, y1 - 3), (x1 - 8, y1 - 3)],
                   fill=(144, 151, 155, 255))
            d.line([(x0 + 7, y1 - 5), (x1 - 7, y1 - 5)], fill=(190, 139, 69, 255))
        elif direction in ("left", "right"):
            # Extend the rear bowl down behind the exposed profile cheek. The
            # open front aperture and eye remain untouched by the final mask.
            bx = x1 - 7 if direction == "left" else x0 + 3
            edge = x1 - 2 if direction == "left" else x0 + 8
            d.polygon([(bx, y0 + 8), (edge, y0 + 10), (edge, y1 - 3),
                       (bx + (1 if direction == "left" else -1), y1 - 1),
                       (bx - (2 if direction == "left" else -2), y1 - 4)],
                      fill=(88, 93, 105, 255))
            d.line([(bx, y0 + 10), (bx, y1 - 4)], fill=(144, 151, 155, 255))
    else:
        # Broad folded wizard hat silhouette. This is real added art rather
        # than a recolored hood: a high tapered crown, turned brim and gold arc.
        outline = (32, 31, 58, 255)
        mid = (53, 56, 99, 255)
        light = (91, 91, 143, 255)
        gold = (205, 174, 101, 255)
        cx = (x0 + x1) // 2
        # Crown reaches upward but remains inside the 36px wearable envelope.
        d.polygon([(x0 + 6, y0 + 11), (x0 + 8, y0 + 4), (cx - 1, y0 - 8),
                   (cx + 5, y0 - 5), (x1 - 4, y0 + 7), (x1 - 3, y0 + 11)], fill=outline)
        d.polygon([(x0 + 8, y0 + 10), (x0 + 10, y0 + 5), (cx - 1, y0 - 5),
                   (cx + 3, y0 - 3), (x1 - 6, y0 + 8), (x1 - 5, y0 + 10)], fill=mid)
        d.line([(cx - 1, y0 - 5), (cx + 1, y0 - 3), (x1 - 7, y0 + 8)], fill=light)
        # Brim sweeps slightly up at each edge; its lower edge stays above eyes.
        d.polygon([(x0 + 1, y0 + 9), (x0 + 5, y0 + 7), (cx, y0 + 9),
                   (x1 - 4, y0 + 6), (x1, y0 + 9), (x1 - 2, y0 + 13),
                   (cx, y0 + 15), (x0 + 3, y0 + 13)], fill=outline)
        d.polygon([(x0 + 3, y0 + 9), (x0 + 6, y0 + 8), (cx, y0 + 10),
                   (x1 - 5, y0 + 8), (x1 - 2, y0 + 10), (x1 - 4, y0 + 11),
                   (cx, y0 + 13), (x0 + 5, y0 + 11)], fill=mid)
        # Distinctive arc and a tiny four-point stitch.
        d.line([(x0 + 9, y0 + 9), (x0 + 12, y0 + 7), (x0 + 15, y0 + 7),
                (x0 + 17, y0 + 9)], fill=gold)
        d.point((x0 + 14, y0 + 6), fill=(232, 211, 150, 255))

def collection_head(name, direction, body, info, action, frame=None):
    """Return a 128px transparent collection headwear cell or None.

    ``body`` and pose metadata are passed through the same skull-local fit used
    by legacy headwear, which keeps facial landmarks fixed across four facings,
    walk/attack/dodge cels, and the inverted roll seam poses.
    """
    if name not in _NAMES:
        return None
    base_name = "cap_iron" if name == "helm_forgeguard" else "hood_leather"
    result = _base_headwear(base_name, direction, body, info, action, frame)
    _recolor(result, _PALETTES[name])
    details = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    _details(details, name, result.getbbox(), direction)
    if action == "dodge" and frame == 5:
        # The shared fitter turns the rear-tuck skull shell upside down; turn
        # our additions around that same fitted shell center to keep the crown
        # pointing toward the head rather than the feet.
        box = result.getbbox()
        if box:
            cx, cy = (box[0] + box[2]) / 2, (box[1] + box[3]) / 2
            # The pointed cloth crown folds against the ground as the hero tucks.
            height_scale = .62 if name == "hat_runekeeper" else 1
            details = details.transform(
                (SIZE, SIZE), Image.Transform.AFFINE,
                (-1, 0, 2 * cx, 0, -1 / height_scale, cy + cy / height_scale),
                resample=Image.Resampling.NEAREST,
            )
    result.alpha_composite(details)
    # Keep original eye pixels completely clear, including pixels added by a
    # tall hat's lower brim on unusually short bob/walk poses.
    alpha = result.getchannel("A")
    ap = alpha.load()
    for y in range(body.height):
        for x in range(body.width):
            p = body.getpixel((x, y))
            if p[3] and p[:3] == (87, 206, 228):
                ap[x, y] = 0
    result.putalpha(alpha)
    return result
