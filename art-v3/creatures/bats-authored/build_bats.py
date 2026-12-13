"""Pack the authored bat poses at their original raster resolution."""
from __future__ import annotations

import argparse
import hashlib
import io
import json
from pathlib import Path

from PIL import Image, ImageOps

HERE = Path(__file__).resolve().parent
OUTPUT = HERE.parents[2] / "godot/Assets/Art/CreaturesV3"
CELL_WIDTH, CELL_HEIGHT = 768, 704
GROUND_Y = 620
BODY_Y = GROUND_Y - 228
ATLAS_SIZE = (1840, 1280)
PADDING = 8
DIRECTIONS = ("north", "west", "east", "south")
AUTHORED_ROW = {"south": 0, "east": 1, "west": 1, "north": 2}

# Each pair is the measured opaque bounds and the matching upper-torso anchor.
# Rows face south, east, then north. The columns raise, extend, and lower the wings.
POSES = {
    "cave_bat": (
        ((66, 8, 423, 291), (247, 207)),
        ((487, 90, 1047, 291), (770, 207)),
        ((1141, 76, 1417, 322), (1281, 202)),
        ((106, 319, 419, 585), (258, 483)),
        ((599, 355, 913, 655), (763, 484)),
        ((1148, 371, 1427, 669), (1306, 484)),
        ((47, 645, 435, 949), (242, 828)),
        ((487, 731, 1050, 950), (773, 827)),
        ((1142, 711, 1422, 994), (1282, 818)),
    ),
    "elder_bat": (
        ((69, 14, 413, 289), (246, 192)),
        ((500, 67, 1042, 273), (775, 182)),
        ((1128, 48, 1458, 327), (1293, 145)),
        ((107, 346, 388, 605), (260, 506)),
        ((535, 385, 936, 597), (776, 516)),
        ((1150, 358, 1422, 663), (1297, 514)),
        ((67, 672, 417, 950), (243, 828)),
        ((489, 732, 1049, 945), (773, 828)),
        ((1132, 702, 1455, 999), (1295, 815)),
    ),
}

# Each motion describes the wing pose and its vertical travel relative to the hovering torso.
# The original pixel data for a pose is shared wherever that pose recurs in an animation.
MOTIONS = {
    "idle": (7, True, None, [(0, -8), (1, -15), (2, 0), (1, 8), (0, 0)]),
    "walk": (12, True, None, [(0, -15), (1, -10), (2, 4), (1, 10), (0, 0)]),
    "charge": (8, False, 4, [(1, -8), (0, -17), (0, -23), (0, -31), (2, 4)]),
    "attack": (16, False, 3, [(0, -19), (1, 4), (2, 27), (2, 51), (1, 64), (0, 30)]),
    "recovery": (9, False, None, [(2, 57), (1, 35), (0, 7), (1, 2), (0, -5)]),
    "hit": (12, False, None, [(2, 8), (0, 26), (1, 13)]),
    "death": (9, False, None, [(2, 12), (2, 36), (2, 65), (2, 95), (2, 105)]),
}


def pack_poses(source: Image.Image, species: str):
    atlas = Image.new("RGBA", ATLAS_SIZE)
    packed = {}
    x = y = PADDING
    row_height = 0
    for direction in DIRECTIONS:
        for pose in range(3):
            bounds, torso = POSES[species][AUTHORED_ROW[direction] * 3 + pose]
            left, top, right, bottom = bounds
            # Keep the authored alpha fringe around the measured opaque component.
            left, top = left - 3, top - 3
            cutout = source.crop((left, top, right + 3, bottom + 3))
            pivot_x, pivot_y = torso[0] - left, torso[1] - top
            if direction == "west":
                cutout = ImageOps.mirror(cutout)
                pivot_x = cutout.width - 1 - pivot_x
            if x + cutout.width + PADDING > atlas.width:
                x = PADDING
                y += row_height + PADDING
                row_height = 0
            if y + cutout.height + PADDING > atlas.height:
                raise ValueError(f"Atlas overflow for {species}/{direction}/{pose}")
            atlas.paste(cutout, (x, y))
            packed[direction, pose] = (x, y, cutout.width, cutout.height, pivot_x, pivot_y)
            x += cutout.width + PADDING
            row_height = max(row_height, cutout.height)

    return atlas, packed


def pack_species(species: str):
    source_file = HERE / "source" / f"{species}_flight_poses_v1.png"
    with Image.open(source_file) as source:
        atlas, poses = pack_poses(source.convert("RGBA"), species)
    image_bytes = io.BytesIO()
    atlas.save(image_bytes, format="PNG", optimize=True)
    image = image_bytes.getvalue()

    elite = species == "elder_bat"
    frames = []
    actions = {}
    for action, (fps, loop, impact, sequence) in MOTIONS.items():
        if elite:
            fps = {"idle": 5.5, "walk": 9, "recovery": 4.5}.get(action, fps)
        actions[action] = {"frames": len(sequence), "fps": fps, "loop": loop}
        if impact is not None:
            actions[action]["impact_frame"] = impact
        for direction in DIRECTIONS:
            for pose, height_shift in sequence:
                x, y, width, height, pivot_x, pivot_y = poses[direction, pose]
                offset_x = CELL_WIDTH // 2 - pivot_x
                offset_y = BODY_Y - pivot_y + height_shift
                if not (0 <= offset_x < offset_x + width <= CELL_WIDTH
                        and 0 <= offset_y < offset_y + height <= CELL_HEIGHT):
                    raise ValueError(f"Invalid frame bounds for {species}/{direction}/{action}")
                frames.append([x, y, width, height, offset_x, offset_y])

    metadata = {
        "id": species,
        "name": "Elder Bat" if elite else "Cave Bat",
        "role": "large elite dive predator" if elite else "nimble diving flier",
        "file": f"{species}_actions.png",
        "cell_px": [CELL_WIDTH, CELL_HEIGHT],
        "layout": "Native RGBA poses with shared torso anchors and packed action regions",
        "direction_order": list(DIRECTIONS),
        "texture_pixels_per_unit": 4.8 if elite else 12.7,
        "foot_y": GROUND_Y,
        "actions": actions,
        "action_order": list(MOTIONS),
        "frame_rects": frames,
        "sha256": hashlib.sha256(image).hexdigest(),
        "size_bytes": len(image),
        "source_file": "art-v3/creatures/bats-authored/build_bats.py",
        "source_hash_sha256": hashlib.sha256(source_file.read_bytes()).hexdigest(),
    }
    return image, metadata


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Check the committed atlases and manifest")
    parser.add_argument("--metadata-dir", type=Path, help="Write the two manifest definitions here")
    args = parser.parse_args()

    if args.check:
        manifest = json.loads((OUTPUT / "manifest.json").read_text())
        definitions = {asset["id"]: asset for asset in manifest["assets"]}
    if args.metadata_dir:
        args.metadata_dir.mkdir(parents=True, exist_ok=True)

    for species in POSES:
        image, metadata = pack_species(species)
        target = OUTPUT / metadata["file"]
        if args.check:
            if target.read_bytes() != image or definitions.get(species) != metadata:
                raise SystemExit(f"{species} atlas or manifest entry needs regeneration")
        else:
            target.write_bytes(image)
        if args.metadata_dir:
            path = args.metadata_dir / f"{species}_manifest_entry.json"
            path.write_text(json.dumps(metadata, indent=2) + "\n")
        print(f"{species}: {len(metadata['frame_rects'])} cels, {len(image)} bytes")


if __name__ == "__main__":
    main()
