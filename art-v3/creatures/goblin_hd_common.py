"""Register authored goblin artwork on the existing logical creature grid."""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

CELL = 128
FOOT = 96
FACINGS = ("south", "east", "west", "north")


def _cuts(projection, count):
    length = len(projection)
    step = length / count
    cuts = [0]
    for index in range(1, count):
        center = round(index * step)
        radius = round(step * .21)
        transparent = [x for x in range(center - radius, center + radius + 1) if not projection[x]]
        if not transparent:
            raise ValueError(f"A sprite overlaps the expected gutter at pixel {center}.")
        cuts.append(min(transparent, key=lambda x: abs(x - center)))
    cuts.append(length)
    return cuts


def read_bank(path: Path, rows: int, facings=FACINGS, *, isolate_subject=False):
    """Extract separated sprite panels. The returned paintings are unresized RGBA."""
    with Image.open(path) as source:
        bank = source.convert("RGBA")
    for row_bank in bank_rows(bank, rows):
        columns = _cuts(row_bank.getchannel("A").point(lambda a: 255 if a >= 64 else 0).getprojection()[0], len(facings))
        yield {
            direction: trim_rgba(row_bank.crop((left, 0, right, row_bank.height)), isolate_subject)
            for direction, left, right in zip(facings, columns, columns[1:])
        }


def bank_rows(bank, rows):
    alpha = bank.getchannel("A").point(lambda a: 255 if a >= 64 else 0)
    cuts = _cuts(alpha.getprojection()[1], rows)
    for top, bottom in zip(cuts, cuts[1:]):
        yield bank.crop((0, top, bank.width, bottom))


def trim_rgba(paint, isolate_subject=False):
    """Keep the painted pixels and alpha while taking the bounding rectangle."""
    alpha = paint.getchannel("A")
    cutoff = 64 if isolate_subject else 16
    alpha = alpha.point(lambda a: 0 if a < cutoff else a)
    if isolate_subject:
        # Generated plates sometimes contain transparent extraction specks between figures.
        # Join diagonal edge pixels for the search, then retain source alpha inside the outline.
        remaining = alpha.point(lambda a: 255 if a else 0).filter(ImageFilter.MaxFilter(3))
        largest = None
        largest_area = 0
        while bounds := remaining.getbbox():
            row = remaining.crop((bounds[0], bounds[1], bounds[2], bounds[1] + 1)).getbbox()
            ImageDraw.floodfill(remaining, (bounds[0] + row[0], bounds[1]), 128)
            island = remaining.point(lambda a: 255 if a == 128 else 0)
            area = island.histogram()[255]
            if area > largest_area:
                largest, largest_area = island, area
            remaining.paste(0, mask=island)
        if largest is not None:
            alpha = Image.composite(alpha, Image.new("L", alpha.size), largest)
    bounds = alpha.getbbox()
    if bounds is None:
        raise ValueError("Empty painting in goblin source bank.")
    trimmed = paint.crop(bounds)
    trimmed.putalpha(alpha.crop(bounds))
    return trimmed


def stance_x(paint):
    """Estimate the stance from the lower silhouette, where the feet are drawn."""
    alpha = paint.getchannel("A").point(lambda a: 255 if a >= 128 else 0)
    bottom = alpha.crop((0, int(alpha.height * .84), alpha.width, alpha.height)).getbbox()
    return (bottom[0] + bottom[2]) // 2 if bottom else paint.width // 2


def place_pose(paint, density, anchor=None, offset=(0, 0)):
    """Return the cel and its placement origin. All units here are original pixels."""
    cell = CELL * density
    anchor = (stance_x(paint), paint.height) if anchor is None else anchor
    x = cell // 2 - anchor[0] + offset[0]
    y = FOOT * density - anchor[1] + offset[1]
    if min(x, y) < 1 or x + paint.width >= cell or y + paint.height >= cell:
        raise ValueError(f"Painting {paint.size} at {(x, y)} clips its {cell}px cel.")
    cel = Image.new("RGBA", (cell, cell))
    cel.alpha_composite(paint, (x, y))
    return cel, (x, y)
