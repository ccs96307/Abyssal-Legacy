"""Build the Mimic's high-detail, four-direction action sheet from the dungeon chest source."""
from pathlib import Path
import hashlib
import json

from PIL import Image, ImageDraw
from mimic_profile import side_profile

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / "art-v3/dungeon/chests/treasure_chest_source.png"
OUTPUT = ROOT / "godot/Assets/Art/CreaturesV3/mimic_actions.png"
PREVIEW = ROOT / "release/reviews/20261211-mimic/mimic_contact.png"
MANIFEST = ROOT / "godot/Assets/Art/CreaturesV3/manifest.json"
CELL = 128
BASELINE = 96
DIRECTIONS = ["north", "west", "east", "south"]
ORDER = ["idle", "active_idle", "walk", "attack", "hit", "death", "charge", "recovery"]
COUNTS = {"idle": 1, "active_idle": 4, "walk": 4, "attack": 6, "hit": 2, "death": 6, "charge": 4, "recovery": 6}
MIMIC_DEFINITION = {
    "id": "mimic",
    "name": "Mimic",
    "role": "disguised chest ambusher",
    "file": "mimic_actions.png",
    "cell_px": [128, 128],
    "layout": "128px action-major cels; north, west, east, south; foot line at y=96",
    "texture_pixels_per_unit": 2.0,
    "direction_order": DIRECTIONS,
    "actions": {
        "idle": {"frames": 1, "fps": 1, "loop": True},
        "active_idle": {"frames": 4, "fps": 4, "loop": True},
        "walk": {"frames": 4, "fps": 7, "loop": True},
        "attack": {"frames": 6, "fps": 12, "loop": False, "impact_frame": 3},
        "hit": {"frames": 2, "fps": 10, "loop": False},
        "death": {"frames": 6, "fps": 7, "loop": False},
        "charge": {"frames": 4, "fps": 5, "loop": False, "impact_frame": 3},
        "recovery": {"frames": 6, "fps": 6, "loop": False},
    },
    "action_order": ORDER,
    "foot_y": BASELINE,
    "source_file": "art-v3/creatures/mimic-authored/build_mimic.py + art-v3/dungeon/chests/treasure_chest_source.png",
}


def source_pose(column: int, target_width: int = 82) -> Image.Image:
    src = Image.open(SOURCE).convert("RGBA")
    half = src.width // 2
    pose = src.crop((column * half, 0, (column + 1) * half, src.height))
    bounds = pose.getchannel("A").getbbox()
    if not bounds:
        raise ValueError(f"Missing source chest pose {column}")
    pose = pose.crop(bounds)
    # Keep full source detail in the build input; downsample once to native gameplay pixels.
    height = round(pose.height * target_width / pose.width)
    return pose.resize((target_width, height), Image.Resampling.LANCZOS)


CLOSED = source_pose(0)
OPEN = source_pose(1)


def anchored(chest: Image.Image, x_shift: int = 0, y_shift: int = 0) -> Image.Image:
    cell = Image.new("RGBA", (CELL, CELL))
    x = (CELL - chest.width) // 2 + x_shift
    y = BASELINE - chest.height + y_shift
    cell.alpha_composite(chest, (x, y))
    return cell


def teeth_and_eyes(cell: Image.Image, frame: int = 0, tongue: bool = False,
                   lunge: int = 0) -> None:
    d = ImageDraw.Draw(cell)
    # Teeth are attached to the real open chest's inner lid edge and lower sill.
    # All coordinates are authored at the rest width, then follow the lid/base
    # scale and lunge translation used to assemble the chest itself.
    def point(x: float, y: float) -> tuple[int, int]:
        return pose_point(x, y, lunge)

    def fang(x: float, root_y: float, length: float, upper: bool, width: float) -> None:
        direction = 1 if upper else -1
        # A dark root shadow seats each tooth in the mouth. Warm dentine and a
        # small enamel glint preserve shape at the actual gameplay size.
        outline = [(x - width, root_y - .6), (x + width, root_y - .3),
                   (x + width * .64, root_y + direction * length * .62),
                   (x + .08, root_y + direction * length),
                   (x - width * .58, root_y + direction * length * .68)]
        d.polygon([point(px, py) for px, py in outline], fill=(43, 22, 19, 255))
        inset = [(x - width * .55, root_y), (x + width * .55, root_y + .25),
                 (x + width * .34, root_y + direction * length * .56),
                 (x + .05, root_y + direction * (length - .8)),
                 (x - width * .24, root_y + direction * length * .58)]
        d.polygon([point(px, py) for px, py in inset],
                  fill=(211, 180, 133, 255) if upper else (188, 155, 112, 255))
        glint = [(x - width * .24, root_y + direction * .8),
                 (x + .2, root_y + direction * 1.0),
                 (x + .02, root_y + direction * max(1.6, length * .48))]
        d.line([point(px, py) for px, py in glint], fill=(245, 224, 183, 255), width=1)

    # The upper lid overhang and the lower brass lip stay visible as the gums;
    # irregular canine lengths stop the opening reading as a zipper.
    upper = ((42.5, 5.4, 1.25), (49.7, 3.9, .95), (57.0, 3.6, 1.0),
             (64.0, 3.7, 1.0), (71.2, 3.8, .95), (78.5, 4.2, 1.0),
             (85.4, 5.6, 1.25))
    lower = ((43.8, 4.4, 1.05), (51.0, 3.5, .9), (58.0, 3.8, .95),
             (65.0, 3.5, .95), (72.0, 3.9, .95), (79.0, 3.5, .9),
             (86.0, 4.5, 1.05))
    # Eyes sit behind the tooth rows inside the cavity, with a dark socket to
    # prevent detached red pixels on the narrow side views.
    eye_y = 49.5 + ((frame // 2) % 2)
    for ex in (45.5, 82.5):
        x, y = point(ex, eye_y)
        d.ellipse((x - 2, y - 1, x + 2, y + 1), fill=(45, 19, 19, 255))
        d.point((x, y), fill=(224, 61, 48, 255))
        d.point((x - 1, y - 1), fill=(255, 183, 105, 255))
    if tongue:
        # Tongue stays inside the dark cavity and behind the lower teeth, so it
        # reads as coming from the throat instead of hanging from the chest.
        y = 50 + (frame % 2)
        tongue_shape = [(62, y), (66, y), (68, y + 3), (66, y + 9),
                        (64, y + 10), (62, y + 7)]
        d.polygon([point(x, py) for x, py in tongue_shape], fill=(91, 26, 34, 255))
        d.polygon([point(x, py) for x, py in ((62.5, y + 1), (65.5, y + 1),
                                               (66, y + 4), (64.8, y + 7),
                                               (63, y + 6))],
                  fill=(169, 49, 58, 255))
        d.line([point(63, y + 2), point(64, y + 5)],
               fill=(224, 103, 99, 255), width=1)
    for x, length, width in upper:
        fang(x, 37.6, length, True, width)
    for x, length, width in lower:
        fang(x, 61.7, length, False, width)


def pose_point(x, y, lunge):
    scale = (82 + 8 * lunge) / 82
    return (round(64 + (x - 64) * scale + 3 * lunge),
            round(BASELINE + (y - BASELINE) * scale - 2 * lunge))


def tendrils(cell: Image.Image, frame: int, lunge: int) -> None:
    draw = ImageDraw.Draw(cell)
    stride = (0, -2, 1, 2)[frame]
    for side in (-1, 1):
        x, y = pose_point(64 + 18 * side, 78, lunge)
        tip = (x + side * (9 + stride * side), BASELINE - 2)
        points = [(x - side * 3, y), (x + side * 3, y - 1), (tip[0] - side, tip[1] - 4),
                  (tip[0] + side * 2, tip[1]), (tip[0] - side * 4, tip[1]),
                  (x - side * 1, y + 8)]
        draw.polygon(points, fill="#48291f", outline="#221613")
        draw.line([(x + side, y + 1), (tip[0] - side * 2, tip[1] - 5), (tip[0] + side, tip[1] - 1)],
                  fill="#95613f", width=1)


def rear_hardware(cell: Image.Image, lunge: int) -> None:
    # Replace the lock on the rear with planking sampled from the same chest.
    left, top = pose_point(54.5, 60, lunge)
    right, bottom = pose_point(73.5, 73.5, lunge)
    board_left, _ = pose_point(47.6, 60, lunge)
    board_right, _ = pose_point(54, 60, lunge)
    board = cell.crop((board_left, top, board_right, bottom))
    cell.paste(board.resize((right - left, bottom - top), Image.Resampling.NEAREST), (left, top))
    draw = ImageDraw.Draw(cell)
    for x in (48.5, 80.25):
        hinge = (*pose_point(x - 2.2, 46, lunge), *pose_point(x + 2.2, 52.6, lunge))
        draw.rounded_rectangle(hinge, radius=1, fill="#6c462d", outline="#2e1e19")
        draw.line([pose_point(x - 1.3, 47, lunge), pose_point(x + 1.65, 47, lunge)], fill="#c29551")
        draw.point(pose_point(x, 50.8, lunge), fill="#d0a169")


def open_pose(frame: int, direction: str, lunge: int = 0, tongue: bool = False,
              walking: bool = False) -> Image.Image:
    width = 82 + 8 * lunge
    height = round(OPEN.height * width / OPEN.width)
    chest = OPEN.resize((width, height), Image.Resampling.LANCZOS)
    cell = anchored(chest, x_shift=3 * lunge, y_shift=-2 * lunge)
    if direction == "north":
        rear_hardware(cell, lunge)
    else:
        teeth_and_eyes(cell, frame, tongue, lunge)
    if walking:
        tendrils(cell, frame, lunge)
    if direction in ("east", "west"):
        return side_profile(cell, direction, scale=width / 82,
                            offset_x=3 * lunge, offset_y=-2 * lunge)
    return cell


def pose_for(action: str, frame: int, direction: str) -> Image.Image:
    if action == "idle":
        # Preserve the disguise cel exactly, including its latch glint.
        cell = anchored(CLOSED)
        draw = ImageDraw.Draw(cell)
        draw.point((64, 68), fill=(226, 170, 78, 255))
        draw.point((64, 69), fill=(100, 48, 27, 255))
        return cell
    if action == "active_idle":
        cell = anchored(CLOSED, y_shift=(0 if frame in (0, 3) else -1))
        draw = ImageDraw.Draw(cell)
        # The closed seam can pulse while the chest still looks shut.
        draw.line((48, 54, 53, 55, 58, 54), fill=(35, 16, 13, 255), width=1)
        eye_x = 53 + (frame % 2)
        draw.rectangle((eye_x - 1, 53, eye_x + 1, 54), fill=(175, 48, 40, 255))
        draw.point((eye_x, 53), fill=(255, 145, 72, 255))
        draw.point((77, 54), fill=(211, 78, 54, 255))
        draw.point((64, 68), fill=(246, 189, 100, 255))
        return cell
    if action == "walk":
        return open_pose(frame, direction, lunge=int(frame == 2), walking=True)
    if action == "charge":
        if frame == 0:
            return pose_for("active_idle", 2, direction)
        return open_pose(frame, direction)
    if action == "attack":
        lunge = (0, 0, 1, 2, 1, 0)[frame]
        return open_pose(frame, direction, lunge=lunge, tongue=frame >= 3)
    if action == "recovery":
        cell = open_pose(frame, direction, lunge=int(frame == 0))
        # Settle the complete mouth, hinges and base in one movement.
        shift = (0, 1, 1, -1, -1, -1)[frame]
        return cell.transform(cell.size, Image.Transform.AFFINE,
                              (1, 0, -shift, 0, 1, 0), resample=Image.Resampling.NEAREST)
    if action == "hit":
        cell = anchored(CLOSED, x_shift=(-3 if frame == 0 else 2), y_shift=(1 if frame == 0 else -1))
        draw = ImageDraw.Draw(cell)
        draw.line((31, 61, 36, 58), fill=(250, 216, 153, 255), width=2)
        draw.line((93, 62, 98, 59), fill=(250, 216, 153, 255), width=2)
        return cell
    if action == "death":
        if frame < 2:
            return open_pose(frame, direction, lunge=frame, tongue=frame == 1)
        if frame == 2:
            cell = open_pose(frame, direction)
            return cell.rotate(-4 if direction == "east" else 4,
                               resample=Image.Resampling.NEAREST, center=(64, BASELINE))
        return anchored(CLOSED, x_shift=(-3, 2, 0)[frame - 3], y_shift=(6, 10, 14)[frame - 3])
    raise KeyError(action)


def build() -> Image.Image:
    sheet = Image.new("RGBA", (max(COUNTS.values()) * CELL, len(ORDER) * len(DIRECTIONS) * CELL))
    for action_index, action in enumerate(ORDER):
        for direction_index, direction in enumerate(DIRECTIONS):
            row = action_index * len(DIRECTIONS) + direction_index
            for frame in range(COUNTS[action]):
                cel = pose_for(action, frame, direction)
                sheet.alpha_composite(cel, (frame * CELL, row * CELL))
    return sheet


def contact(sheet: Image.Image) -> Image.Image:
    # Large preview only; source/runtime cels remain 128px with no softened resample.
    w, h = sheet.size
    return sheet.resize((w * 2, h * 2), Image.Resampling.NEAREST)


def register_manifest() -> None:
    """Record the atlas fingerprint without rewriting the other creature entries."""
    text = MANIFEST.read_text(encoding="utf-8")
    contents = OUTPUT.read_bytes()
    definition = dict(MIMIC_DEFINITION,
                      source_file=f"{MIMIC_DEFINITION['source_file']} + art-v3/creatures/mimic-authored/mimic_profile.py",
                      sha256=hashlib.sha256(contents).hexdigest(), size_bytes=len(contents))
    entry = json.dumps(definition, indent=2, ensure_ascii=False)
    entry = "\n".join("    " + line for line in entry.splitlines())
    start = text.find('    {\n      "id": "mimic"')
    if start != -1:
        end = text.index("\n    }", start) + len("\n    }")
        text = text[:start] + entry + text[end:]
    else:
        close = "  ]\n}\n"
        if not text.endswith(close):
            raise ValueError(f"Unexpected creature manifest ending: {MANIFEST}")
        text = text[:-len(close)].rstrip() + ",\n" + entry + "\n" + close
    MANIFEST.write_text(text, encoding="utf-8")


if __name__ == "__main__":
    atlas = build()
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    atlas.save(OUTPUT, optimize=True)
    register_manifest()
    PREVIEW.parent.mkdir(parents=True, exist_ok=True)
    contact(atlas).save(PREVIEW, optimize=True)
    print(f"Built {OUTPUT} ({atlas.width}x{atlas.height}) and {PREVIEW}")
