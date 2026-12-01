#!/usr/bin/env python3
"""Prepare Floor 0 artwork at the shared 27 px native grid using nearest-neighbor sampling."""
from pathlib import Path
import argparse
from io import BytesIO
from PIL import Image

ROOT = Path(__file__).resolve().parents[1] / "godot/Assets/Art/SunlitCamp"
OUT = ROOT / "Native27"
FACTOR = 27 / 48
PROP_SCALES = {
    "Fence": [1.00], "Tent": [1.22], "Firepit": [.44], "Crates": [.54],
    "Gate": [1.17], "Pennant": [.77], "Tree": [.71, .82, 1.16, 1.18, 1.32],
    "Flowers": [.27, .34, .38, .46], "Clothesline": [.79],
}
GENERIC_ASSETS = {"Butterfly.png", "Ground/Ridge.png", "Ground/Valley.png"}
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--check", action="store_true", help="verify prepared outputs without writing")
CHECK = parser.parse_args().check


def save_or_check(image: Image.Image, destination: Path) -> None:
    buffer = BytesIO()
    image.save(buffer, format="PNG", optimize=True)
    expected = buffer.getvalue()
    if CHECK:
        if not destination.exists() or destination.read_bytes() != expected:
            raise SystemExit(f"Prepared asset is missing or stale: {destination.relative_to(OUT)}")
    else:
        destination.parent.mkdir(parents=True, exist_ok=True)
        destination.write_bytes(expected)

def extract_trail_grass(ridge: Image.Image) -> Image.Image:
    """Isolate one of the painted meadow clusters from its lighter turf."""
    tuft = ridge.crop((85, 277, 104, 291)).convert("RGBA")
    for y in range(tuft.height):
        for x in range(tuft.width):
            r, g, b, _ = tuft.getpixel((x, y))
            if r >= 124 or r * 100 > g * 81:
                tuft.putpixel((x, y), (0, 0, 0, 0))
    return tuft.crop(tuft.getbbox())


for source in sorted(ROOT.rglob("*.png")):
    relative = source.relative_to(ROOT)
    if relative.parts[0] in {"Native27", "Keeper"}:
        continue
    if relative.as_posix() not in GENERIC_ASSETS:
        continue
    image = Image.open(source)
    width = round(image.width * FACTOR)
    height = round(image.height * FACTOR)
    if relative.as_posix() == "Butterfly.png":
        # Keep the five-frame horizontal sheet divisible into equal native-pixel frames.
        width = round(round(image.width / 5) * FACTOR) * 5
    resized = image.resize((width, height), Image.Resampling.NEAREST)
    destination = OUT / relative
    save_or_check(resized, destination)
    if relative.as_posix() == "Ground/Ridge.png":
        save_or_check(extract_trail_grass(resized), OUT / "CuttableGrass.png")
    print(f"{relative}: {image.size} -> {resized.size}")

# Each placed prop gets a pre-sized native raster. Runtime transforms therefore
# use one pixel pitch (48/27) for every prop while retaining the authored layout.
for piece, scales in PROP_SCALES.items():
    color_relative = Path("Clothesline.png") if piece == "Clothesline" else Path(piece) / f"{piece.lower()}.png"
    color_source = ROOT / color_relative
    for scale in scales:
        suffix = round(scale * 100)
        for source in [color_source, ROOT / "Motion" / f"{piece}.png"]:
            if not source.exists():
                continue
            image = Image.open(source)
            dimensions = (round(image.width * FACTOR * scale), round(image.height * FACTOR * scale))
            if dimensions[0] < 1 or dimensions[1] < 1:
                raise ValueError(f"Variant too small: {source} at {scale}")
            resized = image.resize(dimensions, Image.Resampling.NEAREST)
            mask_suffix = "_Motion" if source.parent.name == "Motion" else ""
            target = OUT / "Variants" / f"{piece}_{suffix}{mask_suffix}.png"
            save_or_check(resized, target)
            print(f"variant {target.relative_to(OUT)}: {image.size} -> {resized.size}")

# Split the pennant's cloth from its pole and flower base so visible motion does
# not remap transparent pixels over the meadow. Retain the original canvas and
# add a two-pixel transparent border; this keeps the placement offset simple and
# gives the independent cloth sprite room to move without clipping.
for scale in PROP_SCALES["Pennant"]:
    suffix = round(scale * 100)
    color_path = OUT / "Variants" / f"Pennant_{suffix}.png"
    mask_path = OUT / "Variants" / f"Pennant_{suffix}_Motion.png"
    color = Image.open(color_path).convert("RGBA")
    mask = Image.open(mask_path).convert("L")
    bounds = mask.point(lambda value: 255 if value > 8 else 0).getbbox()
    if bounds is None:
        raise ValueError(f"Pennant cloth mask is empty: {mask_path}")
    left, top, right, bottom = bounds
    base = color.copy()
    fabric = color.copy()
    base_pixels = base.load()
    fabric_pixels = fabric.load()
    # Keep the narrow pole edge at the left. Everything to its right in the
    # flag's vertical band belongs to cloth, including dark trim the painted
    # grayscale deformation mask intentionally excluded.
    cloth_left = min(color.width, left + 1)
    cloth_top = max(0, top - 1)
    cloth_bottom = min(color.height, bottom + 2)
    for y in range(color.height):
        for x in range(color.width):
            if cloth_left <= x < color.width and cloth_top <= y < cloth_bottom:
                base_pixels[x, y] = (*base_pixels[x, y][:3], 0)
            else:
                fabric_pixels[x, y] = (*fabric_pixels[x, y][:3], 0)
    # Keep only the main 4-connected cloth silhouette. This preserves the
    # crest and both joined tails while dropping the isolated opaque navy pixel
    # below the lower-right fringe in the authored source.
    visited: set[tuple[int, int]] = set()
    components: list[list[tuple[int, int]]] = []
    for y in range(cloth_top, cloth_bottom):
        for x in range(cloth_left, color.width):
            if (x, y) in visited or fabric_pixels[x, y][3] == 0:
                continue
            pending = [(x, y)]
            visited.add((x, y))
            component: list[tuple[int, int]] = []
            while pending:
                current_x, current_y = pending.pop()
                component.append((current_x, current_y))
                for neighbor in ((current_x - 1, current_y), (current_x + 1, current_y),
                                 (current_x, current_y - 1), (current_x, current_y + 1)):
                    nx, ny = neighbor
                    if cloth_left <= nx < color.width and cloth_top <= ny < cloth_bottom \
                            and neighbor not in visited and fabric_pixels[nx, ny][3] > 0:
                        visited.add(neighbor)
                        pending.append(neighbor)
            components.append(component)
    if not components:
        raise ValueError(f"Pennant cloth silhouette is empty: {color_path}")
    keep = max(components, key=len)
    keep_set = set(keep)
    for y in range(cloth_top, cloth_bottom):
        for x in range(cloth_left, color.width):
            if fabric_pixels[x, y][3] > 0 and (x, y) not in keep_set:
                fabric_pixels[x, y] = (*fabric_pixels[x, y][:3], 0)
    padded_fabric = Image.new("RGBA", (fabric.width + 4, fabric.height + 4), (0, 0, 0, 0))
    padded_fabric.paste(fabric, (2, 2))
    save_or_check(base, OUT / "Variants" / f"Pennant_{suffix}_Base.png")
    save_or_check(padded_fabric, OUT / "Variants" / f"Pennant_{suffix}_Cloth.png")
    print(f"split pennant cloth: {color.size} -> padded {padded_fabric.size} (mask bounds {bounds})")
