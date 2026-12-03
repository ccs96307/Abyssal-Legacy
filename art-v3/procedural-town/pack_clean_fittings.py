#!/usr/bin/env python3
"""Crop six palette-limited architectural fittings from their original artwork."""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "art-v3/procedural-town/source/clean-front-fittings.png"
DESTINATION = ROOT / "godot/Assets/Art/ProceduralTown/Modular"
MEDIEVAL_ENTRIES = (
    ("clean_door_oak", (48, 64)),
    ("clean_shop_window", (52, 52)),
    ("clean_casement", (48, 54)),
    ("clean_chimney", (28, 40)),
    ("clean_vent", (30, 24)),
)


def crop_cell(atlas: Image.Image, index: int) -> Image.Image:
    x0, x1 = round(index * atlas.width / 3), round((index + 1) * atlas.width / 3)
    cell = atlas.crop((x0, 0, x1, atlas.height)).convert("RGBA")
    alpha = cell.getchannel("A").point(lambda value: 255 if value >= 128 else 0)
    box = alpha.getbbox()
    if box is None:
        raise ValueError(f"Fitting cell {index} is empty")
    item = cell.crop(box)
    item.putalpha(alpha.crop(box))
    return item


def sprite_runs(atlas: Image.Image) -> list[Image.Image]:
    """Find the five column-isolated sprites, allowing silhouette width to vary."""
    alpha = atlas.getchannel("A").point(lambda value: 255 if value >= 128 else 0)
    active = [any(alpha.getpixel((x, y)) for y in range(atlas.height)) for x in range(atlas.width)]
    groups: list[tuple[int, int]] = []
    start = None
    previous = None
    for x, visible in enumerate(active):
        if visible:
            if start is None:
                start = x
            previous = x
        elif start is not None:
            groups.append((start, previous))
            start = previous = None
    if start is not None:
        groups.append((start, previous))
    if len(groups) != len(MEDIEVAL_ENTRIES):
        raise ValueError(f"Expected five isolated fitting silhouettes, got {len(groups)}")
    sprites = []
    for left, right in groups:
        crop_alpha = alpha.crop((left, 0, right + 1, atlas.height))
        box = crop_alpha.getbbox()
        if box is None:
            raise ValueError("Empty fitting silhouette")
        sprite = atlas.crop((left, 0, right + 1, atlas.height)).crop(box)
        sprite.putalpha(crop_alpha.crop(box))
        sprites.append(sprite)
    return sprites


def pack() -> None:
    atlas = Image.open(SOURCE).convert("RGBA")
    medieval = Image.open(ROOT / "art-v3/procedural-town/source/clean-medieval-fittings.png").convert("RGBA")
    DESTINATION.mkdir(parents=True, exist_ok=True)

    # Preserve the earlier useful workshop double door; replace single door
    # and shop glass only when a more articulated medieval rendering is packed.
    medieval_sprites = sprite_runs(medieval)
    modules = [
        ("clean_workshop_door", crop_cell(atlas, 1), (64, 64)),
        *((name, medieval_sprites[index], size)
          for index, (name, size) in enumerate(MEDIEVAL_ENTRIES)),
    ]
    for name, item, size in modules:
        scale = min(size[0] / item.width, size[1] / item.height)
        fitted_size = (max(1, round(item.width * scale)), max(1, round(item.height * scale)))
        item = item.resize(fitted_size, Image.Resampling.LANCZOS)
        # Deliberately quantize without dithering; alpha remains a hard silhouette.
        rgb = item.convert("RGB").quantize(colors=14, method=Image.Quantize.MEDIANCUT,
                                             dither=Image.Dither.NONE).convert("RGB")
        alpha = item.getchannel("A").point(lambda value: 255 if value >= 128 else 0)
        packed = Image.new("RGBA", size, (0, 0, 0, 0))
        packed.alpha_composite(Image.merge("RGBA", (*rgb.split(), alpha)),
                               ((size[0] - fitted_size[0]) // 2, (size[1] - fitted_size[1]) // 2))
        packed.save(DESTINATION / f"{name}.png", optimize=True)


if __name__ == "__main__":
    pack()
