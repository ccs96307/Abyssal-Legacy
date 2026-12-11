"""Build the Mimic's high-detail, four-direction action sheet from the dungeon chest source."""
from pathlib import Path
import json

from PIL import Image, ImageDraw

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


def teeth_and_eyes(cell: Image.Image, frame: int = 0, tongue: bool = False) -> None:
    d = ImageDraw.Draw(cell)
    # The original open chest has a deep triangular cavity. Teeth sit on its rim and
    # use high-contrast warm ivory pixels to stay readable at the normal game scale.
    x0, x1 = 35, 93
    top, bottom = 48, 61
    d.line((x0, top, x1, top), fill=(28, 15, 12, 255), width=2)
    d.line((x0 + 2, bottom, x1 - 2, bottom), fill=(31, 16, 14, 255), width=2)
    for i, x in enumerate(range(x0 + 3, x1 - 2, 7)):
        tip = top + 5 + (i % 2)
        d.polygon([(x - 1, top), (x + 2, top), (x, tip)], fill=(236, 207, 151, 255))
        d.line((x, top + 2, x, tip - 1), fill=(255, 238, 190, 255))
    for i, x in enumerate(range(x0 + 3, x1 - 2, 8)):
        tip = bottom - 4 - (i % 2)
        d.polygon([(x - 1, bottom), (x + 2, bottom), (x, tip)], fill=(226, 190, 137, 255))
    # Deep red eyes peer from just behind the upper teeth.
    for ex in (46, 81):
        ey = 44 + ((frame + (ex // 10)) % 2)
        d.ellipse((ex - 3, ey - 3, ex + 3, ey + 3), fill=(68, 17, 24, 255))
        d.point((ex, ey), fill=(255, 94, 68, 255))
        d.point((ex - 1, ey - 1), fill=(255, 218, 151, 255))
    if tongue:
        y = 64 + (frame % 2)
        d.polygon([(59, y), (67, y + 1), (71, y + 14), (65, y + 17), (61, y + 11)], fill=(145, 41, 48, 255))
        d.line((65, y + 4, 66, y + 12), fill=(232, 91, 86, 255), width=1)


def tendrils(cell: Image.Image, frame: int) -> None:
    d = ImageDraw.Draw(cell)
    dy = (frame % 2)
    wood = (66, 39, 31, 255)
    hi = (148, 86, 50, 255)
    for flip in (False, True):
        sign = -1 if flip else 1
        x = 29 if flip else 99
        d.polygon([(x, 88), (x + sign * 7, 91), (x + sign * 10, 98 + dy), (x + sign * 3, 96 + dy)], fill=wood)
        d.line((x + sign * 4, 91, x + sign * 7, 96 + dy), fill=hi, width=2)
        d.line((x + sign * 7, 96 + dy, x + sign * 12, 99 + dy), fill=wood, width=2)


def open_pose(frame: int, lunge: int = 0, tongue: bool = False) -> Image.Image:
    # Stretch only during the strike; resize with nearest at the final native pixel grid.
    w = 82 + (8 * lunge)
    h = round(OPEN.height * w / OPEN.width)
    chest = OPEN.resize((w, h), Image.Resampling.LANCZOS)
    cell = anchored(chest, x_shift=(3 * lunge), y_shift=(-2 * lunge))
    teeth_and_eyes(cell, frame, tongue)
    return cell


def blend_pose(amount: float, frame: int) -> Image.Image:
    closed = anchored(CLOSED)
    opening = open_pose(frame)
    return Image.blend(closed, opening, amount)


def pose_for(action: str, frame: int) -> Image.Image:
    if action == "idle":
        cell = anchored(CLOSED, x_shift=(1 if frame in (1, 2) else 0))
        d = ImageDraw.Draw(cell)
        # Tiny moving latch notch makes the disguise alive without revealing the maw.
        d.point((64 + (frame % 2), 68), fill=(226, 170, 78, 255))
        d.point((64 + (frame % 2), 69), fill=(100, 48, 27, 255))
        return cell
    if action == "active_idle":
        cell = anchored(CLOSED, y_shift=(0 if frame in (0, 3) else -1))
        d = ImageDraw.Draw(cell)
        # Hairline jaw seam and a restrained ember flicker read as a living chest
        # while preserving the convincing shut silhouette.
        d.line((48, 54, 53, 55, 58, 54), fill=(35, 16, 13, 255), width=1)
        eye_x = 53 + (frame % 2)
        d.rectangle((eye_x - 1, 53, eye_x + 1, 54), fill=(175, 48, 40, 255))
        d.point((eye_x, 53), fill=(255, 145, 72, 255))
        d.point((77, 54), fill=(211, 78, 54, 255))
        d.point((64, 68), fill=(246, 189, 100, 255))
        return cell
    if action == "walk":
        cell = open_pose(frame, lunge=(frame == 2))
        tendrils(cell, frame)
        return cell
    if action == "charge":
        if frame == 0:
            # A living seam glow is the first telegraph cue before the maw snaps open.
            return pose_for("active_idle", 2)
        # The wind-up player only advances frames 0..2 before impact; reveal the
        # full teeth on frame 1 so most of the tell holds clearly open.
        return open_pose(frame)
    if action == "attack":
        # The charge action already opened the maw. The box gathers, lunges to a
        # two-beat maximum at impact, then visibly recoils into its open recovery.
        if frame in (2, 4):
            return open_pose(frame, lunge=1, tongue=frame == 4)
        if frame == 3:
            return open_pose(frame, lunge=2, tongue=True)
        return open_pose(frame, tongue=frame == 5)
    if action == "recovery":
        cell = open_pose(frame, lunge=(frame == 0))
        # Six 6 fps frames keep the maw visibly open for a full second while the
        # whole box eases back from the lunge before snapping to its living idle.
        if frame in (1, 2):
            cell = cell.transform((CELL, CELL), Image.Transform.AFFINE, (1, 0, -1, 0, 1, 0), resample=Image.Resampling.NEAREST)
        elif frame in (3, 4, 5):
            cell = cell.transform((CELL, CELL), Image.Transform.AFFINE, (1, 0, 1, 0, 1, 0), resample=Image.Resampling.NEAREST)
        return cell
    if action == "hit":
        cell = anchored(CLOSED, x_shift=(-3 if frame == 0 else 2), y_shift=(1 if frame == 0 else -1))
        d = ImageDraw.Draw(cell)
        d.line((31, 61, 36, 58), fill=(250, 216, 153, 255), width=2)
        d.line((93, 62, 98, 59), fill=(250, 216, 153, 255), width=2)
        return cell
    if action == "death":
        if frame == 0:
            return open_pose(frame)
        if frame == 1:
            return open_pose(frame, lunge=True, tongue=True)
        if frame == 2:
            c = open_pose(frame)
            return c.rotate(4, resample=Image.Resampling.NEAREST, center=(64, 96))
        if frame == 3:
            return anchored(CLOSED, x_shift=-3, y_shift=6)
        if frame == 4:
            return anchored(CLOSED, x_shift=2, y_shift=10)
        return anchored(CLOSED, y_shift=14)
    raise KeyError(action)


def orient(cell: Image.Image, direction: str, action: str) -> Image.Image:
    # The disguised pose is a real chest prop in its authored south-facing angle.
    # Keep it exactly the same for every requested facing until the reveal.
    if action == "idle" or direction == "south":
        return cell

    if direction == "north":
        # Rear-facing view stays upright: remove the front lock plate, add wood
        # rear-planking and two brass hinge tabs while leaving an open maw legible.
        result = cell.copy()
        d = ImageDraw.Draw(result)
        d.rectangle((53, 63, 75, 82), fill=(77, 41, 29, 255))
        d.line((55, 65, 55, 80), fill=(111, 60, 36, 255), width=1)
        d.line((59, 65, 59, 81), fill=(50, 26, 22, 255), width=1)
        d.line((68, 64, 68, 81), fill=(105, 54, 34, 255), width=1)
        d.line((73, 65, 73, 80), fill=(48, 25, 21, 255), width=1)
        d.line((53, 63, 75, 63), fill=(119, 68, 39, 255), width=1)
        hinge_y = 41 if action in ("walk", "attack", "charge", "recovery") else 54
        for hx in (42, 82):
            d.rectangle((hx, hinge_y, hx + 6, hinge_y + 5), fill=(80, 44, 28, 255), outline=(158, 106, 53, 255))
            d.rectangle((hx + 2, hinge_y + 1, hx + 4, hinge_y + 3), fill=(215, 166, 85, 255))
        return result

    # Side facings remain upright and foreshorten the broad front plane. A narrow,
    # darker end board with brass edging establishes depth without rotating the art.
    narrow_width = 68
    front = cell.resize((narrow_width, CELL), Image.Resampling.LANCZOS)
    result = Image.new("RGBA", (CELL, CELL))
    result.alpha_composite(front, ((CELL - narrow_width) // 2, 0))
    d = ImageDraw.Draw(result)
    # East view has the visible end board on the right; west is its true mirror.
    # Find the actual front edge in this pose so the end board always joins it,
    # including the wider attack stretch and the crawling tendrils.
    alpha = front.getchannel("A")
    front_bounds = alpha.getbbox()
    lower_bounds = alpha.crop((0, 64, CELL, 92)).getbbox() or front_bounds
    front_right = (CELL - narrow_width) // 2 + lower_bounds[2]
    left = min(104, max(70, front_right - 4))
    right = min(CELL - 5, left + 12)
    # Keep the lid silhouette untouched; this shallow board is the visible side
    # of the wooden base below the teeth and sits directly over the front's edge.
    d.polygon([(left, 65), (right, 68), (right, 90), (left + 3, 96), (left, 92)], fill=(54, 29, 24, 255), outline=(31, 19, 17, 255))
    d.line((left + 2, 68, left + 2, 90), fill=(124, 72, 40, 255), width=2)
    d.line((right - 3, 69, right - 3, 89), fill=(35, 21, 19, 255), width=1)
    d.line((left, 77, right, 79), fill=(184, 130, 63, 255), width=2)
    d.line((left + 1, 87, right, 88), fill=(184, 130, 63, 255), width=2)
    d.point((right - 3, 79), fill=(236, 190, 102, 255))
    d.point((right - 3, 88), fill=(236, 190, 102, 255))
    if direction == "west":
        result = result.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return result


def build() -> Image.Image:
    rows = []
    for action in ORDER:
        for direction in DIRECTIONS:
            frames = []
            for i in range(COUNTS[action]):
                frames.append(orient(pose_for(action, i), direction, action))
            rows.append(frames)
    sheet = Image.new("RGBA", (max(COUNTS.values()) * CELL, len(rows) * CELL))
    for row, frames in enumerate(rows):
        for column, frame in enumerate(frames):
            sheet.alpha_composite(frame, (column * CELL, row * CELL))
    return sheet


def contact(sheet: Image.Image) -> Image.Image:
    # Large preview only; source/runtime cels remain 128px with no softened resample.
    w, h = sheet.size
    return sheet.resize((w * 2, h * 2), Image.Resampling.NEAREST)


def register_manifest() -> None:
    """Append the entry once without reserializing or reformatting existing assets."""
    text = MANIFEST.read_text(encoding="utf-8")
    if '"id": "mimic"' in text:
        return
    close = "  ]\n}\n"
    if not text.endswith(close):
        raise ValueError(f"Unexpected creature manifest ending: {MANIFEST}")
    entry = json.dumps(MIMIC_DEFINITION, indent=2, ensure_ascii=False)
    entry = "\n".join("    " + line for line in entry.splitlines())
    prefix = text[:-len(close)].rstrip()
    MANIFEST.write_text(prefix + ",\n" + entry + "\n  ]\n}\n", encoding="utf-8")


if __name__ == "__main__":
    atlas = build()
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    atlas.save(OUTPUT, optimize=True)
    register_manifest()
    PREVIEW.parent.mkdir(parents=True, exist_ok=True)
    contact(atlas).save(PREVIEW, optimize=True)
    print(f"Built {OUTPUT} ({atlas.width}x{atlas.height}) and {PREVIEW}")
