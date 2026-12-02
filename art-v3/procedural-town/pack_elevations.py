#!/usr/bin/env python3
"""Pack isolated town elevations and paving from the crafted-town masters."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "release/art-sources/crafted-town"
RUNTIME = ROOT / "godot/Assets/Art/ProceduralTown"

# Row-major within each 2x2 master.
ELEVATIONS = {
    "homes": ("house_slates", "house_clay", "house_gable", "house_corner"),
    "halls": ("hall_clock", "hall_merchants", "hall_guild", "hall_watch"),
    "shops": ("shop_baker", "shop_tailor", "shop_inn", "shop_apothecary"),
    "civic": ("city_fountain", "city_planter", "city_statue", "city_market"),
}
PAVING = (("city_paving", 112), ("city_cobble", 96), ("city_border", 92))
TARGET_HEIGHT = 192

# Doorway portal measurements in the trimmed source silhouette's normalized
# coordinates. X is the center of the clear opening; Y is its threshold; H is
# the clear opening height as a fraction of the complete elevation height.
# The fourth value is the width inside the frame at shoulder height.
# (These are kept with the crops so building placement can align the hero.)
PORTALS = {
    "house_slates": (0.485, 0.951, 0.175, 0.153),
    "house_clay": (0.471, 0.974, 0.192, 0.124),
    "house_gable": (0.481, 0.961, 0.201, 0.133),
    "house_corner": (0.442, 0.961, 0.254, 0.153),
    "hall_clock": (0.644, 0.975, 0.199, 0.161),
    "hall_merchants": (0.728, 0.976, 0.192, 0.149),
    "hall_guild": (0.627, 0.962, 0.196, 0.112),
    "hall_watch": (0.466, 0.972, 0.220, 0.187),
    "shop_baker": (0.612, 0.971, 0.213, 0.139),
    "shop_tailor": (0.445, 0.965, 0.210, 0.124),
    "shop_inn": (0.528, 0.970, 0.255, 0.208),
    "shop_apothecary": (0.321, 0.951, 0.206, 0.153),
}


def clean_cutout(cell: Image.Image) -> Image.Image:
    """Remove low-alpha red matte pixels, then trim to the true alpha bounds."""
    rgba = cell.convert("RGBA")
    alpha = rgba.getchannel("A").point(lambda value: 255 if value >= 96 else 0)
    rgba.putalpha(alpha)
    bounds = alpha.getbbox()
    if bounds is None:
        raise ValueError("Found an empty elevation cell")
    rgba = rgba.crop(bounds)
    rgba.thumbnail((TARGET_HEIGHT * 2, TARGET_HEIGHT), Image.Resampling.LANCZOS)
    # Downsampling can reintroduce faint edge pixels; discard them and trim again.
    alpha = main_silhouette(rgba.getchannel("A").point(lambda value: value if value >= 72 else 0))
    rgba.putalpha(alpha)
    # ImageGen occasionally leaves a separate sliver from the next row along
    # the very bottom of a cell. Keep large detached cast pieces, but discard
    # tiny components whose entire bounds sit in the bottom 10%.
    rgba = remove_bottom_slivers(rgba)
    alpha = rgba.getchannel("A")
    bounds = alpha.getbbox()
    if bounds is None:
        raise ValueError("Elevation vanished during alpha cleanup")
    return rgba.crop(bounds)


def main_silhouette(alpha: Image.Image) -> Image.Image:
    """Keep the connected object instead of stray pixels from adjacent atlas cells."""
    width, height = alpha.size
    source = alpha.tobytes()
    unseen = set(index for index, value in enumerate(source) if value)
    largest = []
    while unseen:
        start = unseen.pop()
        pixels = [start]
        for index in pixels:
            x, y = index % width, index // width
            for dx, dy in ((-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1)):
                nx, ny = x + dx, y + dy
                neighbor = ny * width + nx
                if 0 <= nx < width and 0 <= ny < height and neighbor in unseen:
                    unseen.remove(neighbor)
                    pixels.append(neighbor)
        if len(pixels) > len(largest):
            largest = pixels
    clean = bytearray(len(source))
    for index in largest:
        clean[index] = source[index]
    return Image.frombytes("L", alpha.size, bytes(clean))


def remove_bottom_slivers(image: Image.Image) -> Image.Image:
    alpha = image.getchannel("A")
    width, height = image.size
    data = alpha.load()
    seen = bytearray(width * height)
    components: list[tuple[int, int, int, list[int]]] = []
    for y in range(height):
        for x in range(width):
            start = y * width + x
            if data[x, y] < 72 or seen[start]:
                continue
            seen[start] = 1
            todo = [start]
            count = 0
            top = bottom = y
            indices: list[int] = []
            while todo:
                index = todo.pop()
                px, py = index % width, index // width
                indices.append(index)
                count += 1
                top = min(top, py)
                bottom = max(bottom, py)
                for dy in (-1, 0, 1):
                    for dx in (-1, 0, 1):
                        nx, ny = px + dx, py + dy
                        if 0 <= nx < width and 0 <= ny < height:
                            neighbor = ny * width + nx
                            if not seen[neighbor] and data[nx, ny] >= 72:
                                seen[neighbor] = 1
                                todo.append(neighbor)
            components.append((count, top, bottom, indices))
    if not components:
        return image
    largest = max(count for count, _, _, _ in components)
    discard = [indices for count, top, _, indices in components
               if top >= height * 0.90 and count < largest * 0.02]
    if discard:
        pixels = image.load()
        for indices in discard:
            for index in indices:
                pixels[index % width, index // width] = (0, 0, 0, 0)
    return image


def pack() -> dict[str, Image.Image]:
    output: dict[str, Image.Image] = {}
    manifest: dict[str, dict[str, object]] = {}
    for sheet_name, names in ELEVATIONS.items():
        sheet = Image.open(SOURCE / f"{sheet_name}.png").convert("RGBA")
        # Half-cell boundaries are deliberately computed from the source size.
        # The generated sheets have a generous transparent gutter around every
        # sprite; a two-pixel inset prevents any neighboring cell edge artifacts.
        xmid, ymid = sheet.width // 2, sheet.height // 2
        boxes = (
            (2, 2, xmid - 2, ymid - 2),
            (xmid + 2, 2, sheet.width - 2, ymid - 2),
            (2, ymid + 2, xmid - 2, sheet.height - 2),
            (xmid + 2, ymid + 2, sheet.width - 2, sheet.height - 2),
        )
        for name, box in zip(names, boxes):
            sprite = clean_cutout(sheet.crop(box))
            output[name] = sprite
            portal = PORTALS.get(name)
            if portal:
                manifest[name] = {
                    "file": f"{name}.png",
                    "size": [sprite.width, sprite.height],
                    "portal": {"center_x": portal[0], "threshold_y": portal[1],
                               "clear_height": portal[2], "clear_width": portal[3]},
                }

    paving = Image.open(SOURCE / "paving.png").convert("RGB")
    col_width = paving.width // 3
    for index, (name, size) in enumerate(PAVING):
        x0, x1 = index * col_width, (index + 1) * col_width
        # The master is a continuous, edge-to-edge material strip, not isolated
        # objects. Crop an interior square region to avoid seams at column joins.
        tile = paving.crop((x0 + 4, 4, x1 - 4, paving.height - 4))
        tile = tile.resize((size, size), Image.Resampling.LANCZOS)
        output[name] = tile

    (RUNTIME / "elevation_manifest.json").write_text(
        json.dumps({"elevations": manifest}, indent=2) + "\n", encoding="utf-8"
    )
    return output


def main() -> None:
    RUNTIME.mkdir(parents=True, exist_ok=True)
    for name, image in pack().items():
        image.save(RUNTIME / f"{name}.png", optimize=True)
    sums = []
    for path in sorted(SOURCE.glob("*.png")):
        sums.append(f"{hashlib.sha256(path.read_bytes()).hexdigest()}  {path.name}")
    (SOURCE / "SHA256SUMS").write_text("\n".join(sums) + "\n", encoding="ascii")


if __name__ == "__main__":
    main()
