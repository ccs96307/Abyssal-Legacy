"""Compose the original LPC slash and unarmed locomotion into four-facing sheets."""
import argparse
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / "source"
DEST = ROOT.parents[2] / "godot/Assets/Art/SwordReference"
ROWS = (2, 1, 3, 0)  # LPC Up, Left, Down, Right -> Down, Left, Right, Up.
CELL = 128


def atlas(action: str, count: int, *, include_weapon: bool = True) -> Image.Image:
    body = "lpc-body.png" if action == "attack" else f"body/bodies/male/{action}.png"
    costume_action = "slash" if action == "attack" else action
    costume = (
        (body, 64),
        (f"legs/pants/male/{costume_action}.png", 64),
        (f"torso/armour/leather/male/{costume_action}.png", 64),
        (f"head/heads/human/male/{costume_action}.png", 64),
    )
    if action == "attack" and include_weapon:
        costume = (("lpc-back.png", 128), *costume, ("lpc-sword.png", 128))
    out = Image.new("RGBA", (count * CELL, len(ROWS) * CELL))
    for name, size in costume:
        with Image.open(SOURCE / name) as source:
            layer = source.convert("RGBA")
        if layer.size != (size * count, size * len(ROWS)):
            raise ValueError(f"Incorrect source sheet dimensions for {name}: {layer.size}")
        offset = (CELL - size) // 2
        for row, source_row in enumerate(ROWS):
            for frame in range(count):
                x, y = frame * size, source_row * size
                cel = layer.crop((x, y, x + size, y + size))
                out.alpha_composite(cel, (frame * CELL + offset, row * CELL + offset))
    return out


def blade_mask() -> Image.Image:
    """Mark exposed metal pixels only, using the original weapon layers and occlusion order."""
    unarmed = atlas("attack", 6, include_weapon=False)
    with Image.open(SOURCE / "lpc-sword.png") as source:
        foreground = source.convert("RGBA")
    with Image.open(SOURCE / "lpc-back.png") as source:
        background = source.convert("RGBA")
    metal = {(168, 179, 184, 255), (227, 231, 211, 255), (134, 126, 127, 255)}
    mask = Image.new("RGBA", unarmed.size)
    for row, source_row in enumerate(ROWS):
        for y in range(CELL):
            for x in range(mask.width):
                source_xy = (x, source_row * CELL + y)
                target_xy = (x, row * CELL + y)
                front = foreground.getpixel(source_xy)
                exposed_back = not front[3] and not unarmed.getpixel(target_xy)[3]
                if front in metal or (exposed_back and background.getpixel(source_xy) in metal):
                    mask.putpixel(target_xy, (255, 255, 255, 255))
    return mask


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    outputs = (
        ("attack", "slash_attack", 6, True),
        ("attack", "lpc_unarmed_attack", 6, False),
        ("walk", "lpc_walk", 9, False),
        ("idle", "lpc_idle", 2, False),
    )
    rendered = [(name, atlas(action, count, include_weapon=armed)) for action, name, count, armed in outputs]
    rendered.append(("slash_blade_mask", blade_mask()))
    for filename, image in rendered:
        path = DEST / f"{filename}.png"
        if args.check:
            with Image.open(path) as packed:
                if packed.size != image.size or packed.convert("RGBA").tobytes() != image.tobytes():
                    raise SystemExit(f"LPC source composition differs from {path.name}")
        else:
            image.save(path)
    print("Verified four facings of LPC slash, unarmed attack, walk and idle.")


if __name__ == "__main__":
    main()
