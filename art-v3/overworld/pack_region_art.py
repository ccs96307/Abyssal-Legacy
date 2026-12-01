#!/usr/bin/env python3
"""Pack original surface prop masters into separately loadable nearest-pixel sprites."""
from argparse import ArgumentParser
from math import sin
from pathlib import Path

from PIL import Image, ImageChops

HERE = Path(__file__).resolve().parent
OUTPUT = HERE.parents[1] / "godot/Assets/Art/Overworld/Regions"
# Each row declares cuts lying in its own transparent separators.
ROWS = (
    ("region-terrain-generated.png", (0, 375), (0, 435, 860, 1312),
     (("coast_rock", (64, 64)), ("coast_drift", (72, 37)), ("forest_boulder", (75, 63)))),
    ("region-terrain-generated.png", (375, 753), (0, 435, 860, 1312),
     (("forest_shrine", (96, 96)), ("marsh_pool", (160, 96)), ("marsh_reeds", (61, 58)))),
    ("region-terrain-generated.png", (753, 1199), (0, 435, 860, 1312),
     (("meadow_stone", (60, 67)), ("meadow_shrine", (83, 88)), ("highland_crag", (101, 91)))),
    ("region-landmark-generated.png", (0, 437), (0, 425, 872, 1312),
     (("highland_beacon", (80, 96)), ("settlement_hall", (192, 160)), ("ruin_gate", (160, 128)))),
    ("region-landmark-generated.png", (437, 831), (0, 422, 840, 1312),
     (("bandit_tent", (128, 115)), ("bandit_barricade", (114, 66)), ("dragon_mouth", (192, 160)))),
    ("region-landmark-generated.png", (831, 1199), (0, 421, 838, 1312),
     (("dragon_eggs", (72, 52)), ("dragon_hoard", (96, 73)), ("dragon_bones", (112, 70)))),
)


def mask(alpha: Image.Image, minimum: int) -> Image.Image:
    return alpha.point(lambda value: 255 if value >= minimum else 0)


def fit(sprite: Image.Image, size: tuple[int, int], min_area: int = 90) -> Image.Image:
    bounds = mask(sprite.getchannel("A"), 170).getbbox()
    if not bounds:
        raise ValueError("Empty cell in the surface master")
    cropped = sprite.crop(bounds)
    cropped.thumbnail(size, Image.Resampling.BOX)
    alpha = mask(cropped.getchannel("A"), 144)
    bounds = alpha.getbbox()
    if not bounds or alpha.histogram()[255] < min_area:
        raise ValueError("Insufficient solid area in the surface sprite")
    output = Image.new("RGBA", cropped.size)
    output.paste(cropped.convert("RGB"), mask=alpha)
    return output.crop(bounds)

def camp_join() -> Image.Image:
    ridge = OUTPUT.parents[1] / "SunlitCamp/Native27/Ground/Ridge.png"
    with Image.open(ridge) as source:
        image = source.convert("RGBA")
    alpha = Image.new("L", image.size)
    for y in range(image.height):
        for x in range(image.width):
            side = min(x, image.width - 1 - x)
            vertical = min(y, image.height - 1 - y)
            contour = 5 * sin(x * .18 + y * .16) + 7 * sin(x * .031 - y * .049)
            edge = min(side, vertical) + contour - 13
            fade = min(1, max(0, edge / 64))
            rim = min(1, max(0, (y - 121 + contour * .45) / 33))
            alpha.putpixel((x, y), round(255 * fade * fade * (3 - 2 * fade)
                                        * rim * rim * (3 - 2 * rim)))
    image.putalpha(alpha)
    return image


def wrap_axis(texture: Image.Image) -> Image.Image:
    width, height = texture.size
    shifted = ImageChops.offset(texture, width // 2, 0)
    stripe = Image.new("L", (width, 1))
    for x in range(width):
        strength = max(0, 1 - abs(x - width / 2) / 23)
        stripe.putpixel((x, 0), round(255 * strength * strength * (3 - 2 * strength)))
    return Image.composite(texture, shifted, stripe.resize((width, height)))


def surface_materials() -> dict[str, Image.Image]:
    with Image.open(HERE / "source/surface-materials-generated.png") as source:
        crops = {
            "grass": (10, 10, 623, 610), "path": (645, 10, 1258, 610),
            "water": (10, 630, 623, 1230), "loam": (645, 630, 1258, 1230),
        }
        materials = {}
        for kind, bounds in crops.items():
            sampled = source.crop(bounds).convert("RGB").resize((144, 144), Image.Resampling.BOX)
            sampled = wrap_axis(sampled).transpose(Image.Transpose.TRANSPOSE)
            materials[f"surface_{kind}"] = wrap_axis(sampled).transpose(
                Image.Transpose.TRANSPOSE).convert("RGBA")
        return materials


def stitch_texture_axis(texture: Image.Image, overlap: int) -> Image.Image:
    """Wrap a native crop along a low-contrast seam without averaging pixels."""
    width, height = texture.size
    step = width - overlap
    texture = texture.convert("RGB")
    source = texture.load()
    columns = range(3, overlap - 3)
    costs = {x: 0.0 for x in columns}
    parents = []
    for y in range(height):
        previous = costs
        costs = {}
        row = {}
        for x in columns:
            parent = min((i for i in (x - 1, x, x + 1) if i in previous), key=previous.__getitem__)
            row[x] = parent
            colors = zip(source[x, y], source[x + step, y])
            costs[x] = previous[parent] + sum((a - b) ** 2 for a, b in colors) + abs(x - overlap / 2)
        parents.append(row)

    output = texture.crop((0, 0, step, height))
    cut = min(costs, key=costs.__getitem__)
    for y in range(height - 1, -1, -1):
        output.paste(texture.crop((step, y, step + cut, y + 1)), (0, y))
        cut = parents[y][cut]
    return output


def camp_grass_patterns() -> dict[str, Image.Image]:
    with Image.open(OUTPUT.parents[1] / "SunlitCamp/Native27/Ground/Ridge.png") as ridge:
        patterns = {}
        for index, bounds in enumerate(((4, 228, 221, 324), (308, 228, 536, 324)), 1):
            crop = ridge.crop(bounds)
            horizontal = stitch_texture_axis(crop, 24).transpose(Image.Transpose.TRANSPOSE)
            patterns[f"camp_grass_{index}"] = stitch_texture_axis(horizontal, 20).transpose(
                Image.Transpose.TRANSPOSE).convert("RGBA")
        return patterns


def street_materials() -> dict[str, Image.Image]:
    with Image.open(HERE / "source/street-materials-generated.png") as source:
        textures = {}
        for i, (name, pitch) in enumerate((
            ("beaten_earth", 132), ("weathered_brick", 90), ("dressed_flagstone", 90),
        )):
            cell_width = source.width // 3
            bounds = (cell_width * i + 6, 4, cell_width * (i + 1) - 6, source.height - 4)
            overlap = 20
            size = pitch + overlap
            swatch = source.crop(bounds).convert("RGB").resize((size, size), Image.Resampling.BOX)
            horizontal = stitch_texture_axis(swatch, overlap).transpose(Image.Transpose.TRANSPOSE)
            swatch = stitch_texture_axis(horizontal, overlap).transpose(Image.Transpose.TRANSPOSE)
            textures[f"road_{name}"] = swatch.convert("RGBA")
        return textures


def build() -> dict[str, Image.Image]:
    sources = {name: Image.open(HERE / "source" / name).convert("RGBA") for name in {row[0] for row in ROWS}}
    sprites = {}
    for name, (top, bottom), cuts, items in ROWS:
        for index, (kind, size) in enumerate(items):
            sprites[kind] = fit(sources[name].crop((cuts[index], top, cuts[index + 1], bottom)), size)
    mouth_icon = fit(sprites["dragon_mouth"], (22, 22))
    icon = Image.new("RGBA", (24, 24))
    icon.alpha_composite(mouth_icon, ((24 - mouth_icon.width) // 2, (24 - mouth_icon.height) // 2))
    sprites["dragon_map_icon"] = icon
    sprites["camp_ridge_join"] = camp_join()
    sprites.update(surface_materials())
    sprites.update(street_materials())
    with Image.open(HERE / "source/river-footbridge-generated.png") as source:
        sprites["river_footbridge"] = fit(source.convert("RGBA"), (126, 40))
    sprites.update(camp_grass_patterns())
    with Image.open(HERE / "source/verge-props-generated.png") as source:
        for name, crop, size in (
            ("ridge_long", (0, 0, 870, 500), (104, 46)),
            ("ridge_bend", (870, 0, 1536, 500), (84, 49)),
            ("ridge_ferns", (0, 500, 810, 1024), (46, 30)),
            ("ridge_stones", (810, 500, 1536, 1024), (49, 30)),
        ):
            sprites[name] = fit(source.crop(crop), size)
    with Image.open(HERE / "source/bandit-camp-props-generated.png") as source:
        for name, crop, size in (
            ("bandit_watchtower", (0, 0, 504, 750), (77, 125)),
            ("bandit_palisade", (508, 175, 1261, 752), (76, 45)),
            ("bandit_canvas", (0, 751, 620, 1247), (69, 63)),
            ("bandit_supplies", (629, 751, 1261, 1247), (43, 34)),
        ):
            sprites[name] = fit(source.crop(crop), size)
        sprites["bandit_side_stakes"] = fit(source.crop((545, 301, 643, 652)), (18, 44))
    with Image.open(HERE / "source/village-props-sheet.png") as source:
        for name, left, right, size in (
            ("village_roof", 0, 556, (136, 94)),
            ("village_sign", 556, 850, (26, 38)),
            ("village_lamp", 850, 1086, (27, 57)),
        ):
            sprites[name] = fit(source.crop((left, 0, right, 362)), size)
    with Image.open(HERE / "source/village-repaired-roofs-generated.png") as source:
        midpoint = source.width // 2
        sprites["village_roof_hall_repaired"] = fit(
            source.crop((0, 0, midpoint, source.height)), (176, 94))
        sprites["village_roof_cottage_repaired"] = fit(
            source.crop((midpoint, 0, source.width, source.height)), (140, 75))
    with Image.open(HERE / "source/village-cedar-gable-generated.png") as source:
        sprites["village_roof_cedar_gable"] = fit(source.convert("RGBA"), (120, 150))
    for sheet, assets, size in (
        ("village-facades-generated.png", ("facade_oak", "facade_limestone", "facade_walnut"), (160, 74)),
        ("village-market-generated.png", ("stall_produce", "stall_textiles", "stall_bread"), (75, 64)),
    ):
        with Image.open(HERE / "source" / sheet) as source:
            alpha = source.convert("RGBA")
            for index, name in enumerate(assets):
                left = source.width * index // 3
                right = source.width * (index + 1) // 3
                sprites[f"village_{name}"] = fit(alpha.crop((left, 0, right, source.height)), size)
    with Image.open(HERE / "source/lake-fish-sheet.png") as source:
        for kind, left, right, size in (
            ("small", 0, 270, (16, 9)),
            ("medium", 270, 619, (26, 14)),
            ("large", 619, 1086, (38, 19)),
        ):
            sprite = source.crop((left, 0, right, 362))
            # ImageGen included a pale translucent halo around the fish.
            # Keep the dark underwater silhouettes and clear that matte.
            dark = sprite.getchannel("R").point(lambda red: 255 if red < 120 else 0)
            sprite.putalpha(ImageChops.multiply(dark, mask(sprite.getchannel("A"), 114)))
            sprites[f"lake_fish_{kind}"] = fit(sprite, size, min_area=28)
    return sprites


def main() -> None:
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    for name, sprite in build().items():
        path = OUTPUT / f"{name}.png"
        if options.check:
            with Image.open(path) as saved:
                if saved.size != sprite.size or saved.convert("RGBA").tobytes() != sprite.tobytes():
                    parser.error(f"{name} is out of date. Repack the surface masters.")
        else:
            OUTPUT.mkdir(parents=True, exist_ok=True)
            sprite.save(path, optimize=True)
        print(f"{name}: {sprite.width} × {sprite.height}")


if __name__ == "__main__":
    main()
