"""Register the original directional paintings for the adventurer's cut.

The cyan prop in the artist's sheet is a registration guide. The game equips
its own steel sprite. All coordinates in the key sheet use native 48px cells.
"""

from pathlib import Path
import argparse
import json
from PIL import Image, ImageFilter, ImageChops, ImageDraw

ROOT = Path(__file__).resolve().parent
MASTER = ROOT.parents[1] / "$Wanderer.png"
FACES = ("down", "left", "right", "up")
CELL = 48


def cut_guide(paint):
    px = paint.load()
    cyan = Image.new("L", paint.size)
    marked = cyan.load()
    for y in range(paint.height):
        for x in range(paint.width):
            r, g, b, a = px[x, y]
            if a >= 64 and g - r > 20 and b - r > 26:
                marked[x, y] = 255
    # Remove the one-pixel color fringe of the guide along with its fill.
    erase = cyan.filter(ImageFilter.MaxFilter(7))
    alpha = paint.getchannel("A").point(lambda a: 255 if a >= 128 else 0)
    alpha.paste(0, mask=erase)
    body = paint.copy()
    body.putalpha(alpha)
    return body, cyan


# Matching the four original hairlines, cheeks and eyes keeps the actor's
# face recognizable at playing size while the newly painted torso turns.
HEADS = {
    "down": (
        (25, 19),
        [
            (16, 2),
            (34, 2),
            (34, 16),
            (31, 17),
            (28, 19),
            (27, 21),
            (22, 21),
            (20, 19),
            (18, 17),
            (16, 16),
        ],
    ),
    "left": (
        (22, 19),
        [
            (14, 2),
            (34, 2),
            (34, 15),
            (29, 17),
            (25, 18),
            (25, 20),
            (20, 20),
            (18, 18),
            (15, 17),
        ],
    ),
    "right": (
        (27, 18),
        [
            (14, 2),
            (34, 2),
            (34, 16),
            (31, 18),
            (30, 20),
            (26, 20),
            (24, 18),
            (17, 17),
            (15, 15),
        ],
    ),
    "up": (
        (22, 18),
        [(12, 2), (32, 2), (32, 16), (29, 18), (25, 19), (18, 19), (15, 18), (12, 16)],
    ),
}


def restore_faces(cells, master):
    anatomy = json.loads((ROOT / "anatomy.json").read_text())
    for row, facing in enumerate(FACES):
        anchor, outline = HEADS[facing]
        mask = Image.new("L", (CELL, CELL))
        ImageDraw.Draw(mask).polygon(outline, fill=255)
        original_head = Image.new("RGBA", mask.size)
        original_head.paste(
            master.crop((CELL, row * CELL, 2 * CELL, (row + 1) * CELL)), mask=mask
        )
        for col, pose in enumerate(anatomy[facing]):
            x, y = pose["head"]
            cx, cy = pose["chin"]
            body = cells[row, col]
            wrist = pose["grip"]
            raised_glove = None
            if (facing, col) in (("left", 1), ("right", 1), ("up", 1)):
                gx, gy = wrist
                raised_glove = body.crop((gx - 1, gy - 1, gx + 2, gy + 2))
            # The lower edge follows the jaw, retaining the connection from the
            # new shoulder through the raised elbow underneath it.
            boundary = [
                (x - 10, 0),
                (x + 11, 0),
                (x + 11, y + 1),
                (x + 9, y + 4),
                (cx + 6, cy - 2),
                (cx + 4, cy),
                (cx - 4, cy),
                (cx - 7, cy - 2),
                (x - 10, y + 3),
            ]
            ImageDraw.Draw(body).polygon(boundary, fill=(0, 0, 0, 0))
            body.alpha_composite(original_head, (cx - anchor[0], cy - anchor[1]))
            if raised_glove is not None:
                body.alpha_composite(raised_glove, (wrist[0] - 1, wrist[1] - 1))


def fit_keys():
    source = Image.open(ROOT / "painted_keys.png").convert("RGBA")
    master = Image.open(MASTER).convert("RGBA")
    colors = [
        rgb[:3]
        for count, rgb in master.getcolors(master.width * master.height)
        if rgb[3] >= 128
        for _ in range(count)
    ]
    samples = Image.new("RGB", (len(colors), 1))
    samples.putdata(colors)
    palette = samples.quantize(colors=96, dither=Image.Dither.NONE)
    keys = Image.new("RGBA", (5 * CELL, 4 * CELL))
    guides = Image.new("RGBA", keys.size)
    cells, masks = {}, {}
    for row, facing in enumerate(FACES):
        for col in range(5):
            bounds = (
                round(col * source.width / 5),
                round(row * source.height / 4),
                round((col + 1) * source.width / 5),
                round((row + 1) * source.height / 4),
            )
            raw = source.crop(bounds)
            body, guide = cut_guide(raw)
            alpha = body.getchannel("A")
            cleaned = alpha.filter(ImageFilter.MedianFilter(7))
            # Tiny isolated dark prop outlines must not affect registration.
            (left, top, right, bottom) = cleaned.getbbox()
            foot = cleaned.crop(
                (0, bottom - round((bottom - top) * 0.18), raw.width, bottom)
            ).getbbox()
            center_x = (foot[0] + foot[2]) * 0.5
            if col == 0:
                world_per_pixel = (bottom - top) / 42
            size = world_per_pixel * CELL
            x = center_x - size / 2
            y = bottom - 46 * world_per_pixel
            extent = (x, y, x + size, y + size)

            def fit(im, method):
                # Oversample the crop so the final shade represents an area of
                # the painting, while the final silhouette remains pixel-hard.
                large = im.transform(
                    (CELL * 4, CELL * 4), Image.Transform.EXTENT, extent, method
                )
                return large.resize((CELL, CELL), Image.Resampling.BOX)

            rgb = fit(body.convert("RGB"), Image.Resampling.BILINEAR)
            packed = rgb.quantize(palette=palette, dither=Image.Dither.NONE).convert(
                "RGBA"
            )
            mask = fit(alpha, Image.Resampling.NEAREST).point(
                lambda a: 255 if a >= 128 else 0
            )
            packed.putalpha(mask)
            cells[row, col] = packed
            masks[row, col] = fit(guide, Image.Resampling.NEAREST)

    # Several props passed in front of a body part in the painting. Recover
    # the masked area from the same character in an adjacent unobstructed cel.
    # Each entry identifies a donor, its native-pixel alignment and the part
    # which can actually be behind the removed prop.
    repairs = [
        (
            (2, 0),
            (2, 4),
            (1, 0),
            [(19, 30), (25, 29), (36, 41), (35, 45), (27, 44), (24, 37)],
        ),  # forward shin
        ((3, 1), (3, 2), (0, 0), [(18, 7), (34, 7), (34, 20), (19, 20)]),  # rear hair
        ((0, 4), (0, 3), (5, 0), [(28, 30), (37, 30), (42, 44), (33, 44)]),  # far boot
        (
            (0, 2),
            (0, 1),
            (0, 0),
            [(19, 20), (27, 21), (26, 33), (18, 33)],
        ),  # tunic below wrist
        (
            (2, 1),
            (2, 0),
            (1, 0),
            [(18, 7), (26, 8), (27, 19), (21, 18)],
        ),  # hair by glove
    ]
    for target, source_cell, offset, polygon in repairs:
        part = Image.new("L", (CELL, CELL))
        ImageDraw.Draw(part).polygon(polygon, fill=255)
        prop = (
            masks[target]
            .filter(ImageFilter.MaxFilter(5))
            .point(lambda a: 255 if a else 0)
        )
        patch = Image.new("RGBA", (CELL, CELL))
        patch.paste(cells[source_cell], offset)
        hole = ImageChops.invert(cells[target].getchannel("A"))
        patch.putalpha(
            ImageChops.multiply(
                patch.getchannel("A"),
                ImageChops.multiply(part, ImageChops.multiply(prop, hole)),
            )
        )
        cells[target].alpha_composite(patch)
    restore_faces(cells, master)
    for (row, col), packed in cells.items():
        pos = (col * CELL, row * CELL)
        keys.paste(packed, pos)
        guides.paste(packed, pos)
        guides.paste(
            (0, 220, 238, 255),
            (pos[0], pos[1], pos[0] + CELL, pos[1] + CELL),
            masks[row, col],
        )
    return keys, guides


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--check",
        action="store_true",
        help="compare the shipped cels to a fresh extraction",
    )
    parser.add_argument(
        "--guides", type=Path, help="write a guide overlay for registration work"
    )
    args = parser.parse_args()
    keys, guides = fit_keys()
    anchors = json.loads((ROOT / "anatomy.json").read_text())
    registration = json.loads((ROOT / "grip_guides.json").read_text())
    for row, direction in enumerate(FACES):
        if len(anchors[direction]) != 5 or len(registration[direction]) != 5:
            raise ValueError(f"Missing painted pose registration for {direction}")
        for col, features in enumerate(anchors[direction]):
            x, y = features["grip"]
            if (
                features["grip"] != registration[direction][col]["grip"]
                or keys.getpixel((col * CELL + x, row * CELL + y))[3] == 0
            ):
                raise ValueError(
                    f"{direction} pose {col}: the grip must land on the drawn wrist"
                )
    path = ROOT / "body_keys.png"
    if args.check:
        with Image.open(path) as saved:
            if (
                saved.size != keys.size
                or saved.convert("RGBA").tobytes() != keys.tobytes()
            ):
                raise SystemExit(f"Rebuild {path.name} from the retained painting")
    else:
        keys.save(path)
    if args.guides:
        guides.save(args.guides)


if __name__ == "__main__":
    main()
