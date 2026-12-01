"""Build alternate weapons around the original LPC hand keys without changing the body cels."""
import argparse
from math import hypot

from PIL import Image, ImageDraw, ImageFilter

from extract import CELL, DEST, ROWS, SOURCE, atlas

# Up, left, down, right. These keys are in the source 128px oversized cels.
GRIPS = (
    ((53, 77), (48, 76), (50, 76), (53, 72), (77, 60), (89, 66)),
    ((56, 76), (53, 81), (56, 81), (47, 75), (44, 62), (49, 58)),
    ((74, 76), (67, 80), (63, 78), (67, 80), (81, 75), (83, 69)),
    ((71, 76), (74, 81), (71, 81), (80, 75), (83, 62), (78, 58)),
)
AXES = (
    ((-3, 10), (-6, 9), (-22, 7), (-17, -7), (13, -15), (22, -5)),
    ((-15, 16), (7, 19), (15, 12), (-14, 15), (-25, -4), (-17, -13)),
    ((-5, 17), (-16, 11), (-23, -8), (-19, 13), (16, 15), (20, 11)),
    ((15, 16), (-7, 19), (-15, 12), (14, 15), (25, -4), (17, -13)),
)
STEEL = {(168, 179, 184, 255), (227, 231, 211, 255), (134, 126, 127, 255)}


def weapon_cel(sheet, row, col):
    x, y = col * CELL, row * CELL
    return sheet.crop((x, y, x + CELL, y + CELL))


def scale_at_grip(cel, grip, scale):
    x, y = grip
    inverse = 1 / scale
    return cel.transform(cel.size, Image.Transform.AFFINE,
                         (inverse, 0, x * (1 - inverse), 0, inverse, y * (1 - inverse)),
                         Image.Resampling.NEAREST)


def broaden(cel):
    # Add a contour under the original blade and preserve the authored highlights.
    outline = Image.new("RGBA", cel.size, "#302737")
    outline.putalpha(cel.getchannel("A").filter(ImageFilter.MaxFilter(3)))
    outline.alpha_composite(cel)
    return outline


def staff_at_grip(grip, axis):
    frame = Image.new("RGBA", (CELL, CELL))
    marker = Image.new("RGBA", frame.size)
    length = hypot(*axis)
    ux, uy = axis[0] / length, axis[1] / length

    def at(distance, across=0):
        return round(grip[0] + ux * distance - uy * across), round(grip[1] + uy * distance + ux * across)

    ink = ImageDraw.Draw(frame)
    ink.line([at(-18), at(27)], fill="#2a2029", width=6)
    ink.line([at(-17), at(25)], fill="#7e4e38", width=3)
    ink.line([at(-16, 1), at(24, 1)], fill="#bc8853", width=1)
    for distance in (-15, -13, -5, -3, 5, 22, 24):
        ink.line([at(distance, -2), at(distance, 2)], fill="#daa366", width=2)
    ink.polygon([at(22), at(28, -5), at(34), at(28, 5)], fill="#292a36")
    ink.polygon([at(24), at(28, -3), at(32), at(28, 3)], fill="#4aa793")
    ink.line([at(26, -1), at(30)], fill="#c5f4c2", width=1)
    ImageDraw.Draw(marker).polygon([at(24), at(28, -3), at(32), at(28, 3)], fill="white")
    return frame, marker


def build(kind):
    actor = atlas("attack", 6, include_weapon=False)
    front_src = Image.open(SOURCE / "lpc-sword.png").convert("RGBA")
    back_src = Image.open(SOURCE / "lpc-back.png").convert("RGBA")
    output = Image.new("RGBA", actor.size)
    tint = Image.new("RGBA", actor.size)
    for row, source_row in enumerate(ROWS):
        for col in range(6):
            body = weapon_cel(actor, row, col)
            back, front = [weapon_cel(sheet, source_row, col) for sheet in (back_src, front_src)]
            grip = GRIPS[source_row][col]
            if kind == "staff":
                staff, mark = staff_at_grip(grip, AXES[source_row][col])
                behind = back.getbbox() is not None and front.getbbox() is None
                cel = staff.copy() if behind else body.copy()
                cel.alpha_composite(body if behind else staff)
                if behind:
                    mark.paste((0, 0, 0, 0), (0, 0, CELL, CELL), body.getchannel("A"))
            else:
                scale = .60 if kind == "dagger" else 1.16
                back, front = [scale_at_grip(layer, grip, scale) for layer in (back, front)]
                if kind == "greatsword":
                    back, front = broaden(back), broaden(front)
                cel = back.copy()
                cel.alpha_composite(body)
                cel.alpha_composite(front)
                mark = Image.new("RGBA", cel.size)
                for y in range(CELL):
                    for x in range(CELL):
                        if front.getpixel((x, y)) in STEEL or (
                            not front.getpixel((x, y))[3] and not body.getpixel((x, y))[3] and back.getpixel((x, y)) in STEEL
                        ):
                            mark.putpixel((x, y), (255, 255, 255, 255))
            point = (col * CELL, row * CELL)
            output.paste(cel, point)
            tint.paste(mark, point)
    return output, tint


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    for kind in ("dagger", "staff", "greatsword"):
        attack, blade = build(kind)
        for prefix, image in (("attack", attack), ("blade_mask", blade)):
            path = DEST / f"{kind}_{prefix}.png"
            if options.check:
                with Image.open(path) as actual:
                    if image.tobytes() != actual.convert("RGBA").tobytes():
                        raise SystemExit(f"Generated weapon does not match {path.name}")
            else:
                image.save(path)
    print("Verified dagger, staff and greatsword poses and palette masks.")


if __name__ == "__main__":
    main()
