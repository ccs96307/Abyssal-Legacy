"""Compose the bald LPC warrior's longsword thrust, walk, and guard atlases."""
import argparse

from PIL import Image

from extract import CELL, DEST, ROWS, SOURCE

BODY_LAYERS = ("body/bodies/male", "legs/pants/male",
               "torso/armour/leather/male", "head/heads/human/male")
SWORD = "weapon/sword/longsword"


def composite(out, name, source_cell, source_columns, frames, y_offsets=None):
    with Image.open(SOURCE / name) as source:
        layer = source.convert("RGBA")
    if layer.size != (source_columns * source_cell, len(ROWS) * source_cell):
        raise ValueError(f"Unexpected LPC layer size for {name}: {layer.size}")
    for row, source_row in enumerate(ROWS):
        for frame, source_frame in enumerate(frames):
            x, y = source_frame * source_cell, source_row * source_cell
            cel = layer.crop((x, y, x + source_cell, y + source_cell))
            offset = (CELL - source_cell) // 2
            if offset < 0:
                edge = source_cell + offset
                bounds = cel.getbbox()
                if bounds and (min(bounds[:2]) < -offset or max(bounds[2:]) > edge):
                    raise ValueError(f"Thrust crop clipped a weapon cel in {name}")
                cel = cel.crop((-offset, -offset, edge, edge))
                offset = 0
            lift = y_offsets[frame] if y_offsets is not None else 0
            out.alpha_composite(cel, (frame * CELL + offset, row * CELL + offset + lift))


def atlas(action, count):
    out = Image.new("RGBA", (count * CELL, len(ROWS) * CELL))
    if action == "thrust":
        blade = "attack_thrust/longsword.png"
        behind = "attack_thrust/behind/longsword.png"
        sword_cell, sword_count = 192, count
    else:
        blade, behind = "walk.png", "walk_behind.png"
        sword_cell, sword_count = 64, 9

    actor_frames = range(count)
    # Use the neutral grip and lift both sword layers with the raised idle pose.
    sword_frames = (0, 0) if action == "idle" else actor_frames
    sword_y = (0, -1) if action == "idle" else None
    composite(out, f"{SWORD}/{behind}", sword_cell, sword_count, sword_frames, sword_y)
    for part in BODY_LAYERS:
        composite(out, f"{part}/{action}.png", 64, count, actor_frames)
    composite(out, f"{SWORD}/{blade}", sword_cell, sword_count, sword_frames, sword_y)
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    for action, output, count in (("thrust", "attack", 8), ("walk", "walk", 9), ("idle", "idle", 2)):
        path = DEST / f"lpc_thrust_{output}.png"
        result = atlas(action, count)
        if args.check:
            with Image.open(path) as packed:
                if packed.size != result.size or packed.convert("RGBA").tobytes() != result.tobytes():
                    raise SystemExit(f"LPC source composition differs from {path.name}")
        else:
            result.save(path)
    print("Verified four facings of LPC longsword thrust, walk and idle.")


if __name__ == "__main__":
    main()
