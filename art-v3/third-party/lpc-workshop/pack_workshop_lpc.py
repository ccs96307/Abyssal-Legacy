"""Pack licensed LPC source layers into native-density four-facing workshop atlases."""

import argparse
import csv
import hashlib
import json
import re
from dataclasses import dataclass, replace
from functools import cache
from pathlib import Path

from PIL import Image
from workshop_lpc_credits import sync_credits

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / "source"
DEST = ROOT.parents[2] / "godot/Assets/Art/WorkshopLpc"
ROLE_MANIFEST = DEST / "roles.json"
SELECTED_CREDITS = ROOT / "SELECTED_CREDITS.csv"
CELL = 192
ROWS = (2, 1, 3, 0)  # Up, Left, Down, Right to the game's Down, Left, Right, Up.
IDLE_GRIP = (0, 0)
IDLE_BOB = (0, -1)
GUARD_SHIFTS = ((6, -7), (-9, -6), (8, -6), (4, -6))

# Exact upstream ULPC swatches. Substituting RGB values preserves the original
# pixel coordinates, transparency, outlines and cel geometry.
HAIR_ORANGE = "260d14 6a1108 a42600 bf4000 e55600 ff8a00"
HAIR_CHESTNUT = "200c0d 3a130e 63200b 81310a b6550e d28102"
CLOTH_WHITE = "281820 4d4a5d 958080 c4b59f e5e6c7 ffffff"
CLOTH_CHARCOAL = "000000 130d14 1c2222 2a3034 4a5057 6e7675"
CLOTH_NAVY = "180716 20102b 281e41 322d6a 3c49ad 466ac9"
PALETTES = {
    "hair/curly_short/adult": (HAIR_ORANGE, HAIR_CHESTNUT),
    "beards/beard/trimmed": (HAIR_ORANGE, HAIR_CHESTNUT),
    "cape/tattered/fg": (CLOTH_WHITE, CLOTH_CHARCOAL),
    "cape/tattered/bg": (CLOTH_WHITE, CLOTH_CHARCOAL),
    "hat/cloth/bandana/adult": (CLOTH_WHITE, CLOTH_NAVY),
}


@dataclass(frozen=True)
class Layer:
    z: int
    filename: str
    credit_key: str
    frames: tuple[int, ...]
    lift: tuple[int, ...] = ()
    guard_progress: tuple[float, ...] = ()


def layer(z, directory, motion, frames, *, variant=None, lift=()):
    key = f"{directory}/{motion}.png"
    path = f"{directory}/{motion}/{variant}.png" if variant else key
    return Layer(z, path, key, tuple(frames), lift)


def custom(z, path, frames, *, credit_key=None):
    return Layer(z, path, credit_key or path, tuple(frames))


@dataclass(frozen=True)
class Garment:
    z: int
    directory: str
    variant: str | None = None
    has_idle: bool = True

    def pose(self, motion, frames):
        if motion == "idle" and not self.has_idle:
            return layer(self.z, self.directory, "walk", IDLE_GRIP, variant=self.variant, lift=IDLE_BOB)
        return layer(self.z, self.directory, motion, frames, variant=self.variant)


def load_roles():
    data = json.loads(ROLE_MANIFEST.read_text(encoding="utf-8"))
    roles = data.get("roles") if isinstance(data, dict) else None
    if not isinstance(roles, list) or not roles:
        raise ValueError(f"{ROLE_MANIFEST} must contain a non-empty roles array")
    seen = set()
    labels = ("name_en", "name_zh", "action_en", "action_zh")
    for role in roles:
        if not isinstance(role, dict):
            raise ValueError(f"Expected a role object: {role!r}")
        role_id = role.get("id")
        if not isinstance(role_id, str) or not re.fullmatch(r"[a-z0-9_]+", role_id) or role_id == "original":
            raise ValueError(f"Invalid role id: {role_id!r}")
        if role_id in seen:
            raise ValueError(f"Duplicate role id: {role_id}")
        seen.add(role_id)
        for field in labels:
            if not isinstance(role.get(field), str) or not role[field].strip():
                raise ValueError(f"Role {role_id} needs a non-empty {field}")
        behavior = role.get("behavior")
        if not isinstance(behavior, str) or behavior not in ACTIONS_BY_BEHAVIOR:
            raise ValueError(f"Unsupported behavior {behavior!r} for role {role_id}")
        outfit = role.get("outfit")
        if not isinstance(outfit, list) or not outfit:
            raise ValueError(f"Role {role_id} must have at least one outfit layer")
        for piece in outfit:
            if not isinstance(piece, dict) or not isinstance(piece.get("z"), int) or not isinstance(piece.get("directory"), str):
                raise ValueError(f"Invalid outfit layer in role {role_id}: {piece!r}")
        if behavior == "SwordShield" and not any(piece["directory"].startswith("shield/crusader/fg/") for piece in outfit):
            raise ValueError(f"Role {role_id} needs the foreground Crusader shield layer for its guard poses")
    return roles


def outfit_layers(role):
    return tuple(Garment(piece["z"], piece["directory"], piece.get("variant"), piece.get("has_idle", True))
                 for piece in role["outfit"])


def longsword(motion, frames):
    sword = "weapon/sword/longsword"
    if motion == "slash":
        return (
            custom(-1, f"{sword}/attack_slash/behind/longsword.png", frames,
                   credit_key=f"{sword}/attack_slash/behind/slash_oversize.png"),
            custom(150, f"{sword}/attack_slash/longsword.png", frames,
                   credit_key=f"{sword}/attack_slash/slash_oversize.png"),
        )
    return (
        Garment(9, f"{sword}/universal_behind", "longsword", has_idle=False).pose(motion, frames),
        Garment(140, sword, "longsword", has_idle=False).pose(motion, frames),
    )


def recurve(motion, frames):
    bow = "weapon/ranged/bow/recurve"
    if motion == "shoot":
        return (
            layer(-1, f"{bow}/universal/background", motion, frames, variant="medium"),
            layer(140, f"{bow}/universal/foreground", motion, frames, variant="medium"),
        )
    indices, lift = (IDLE_GRIP, IDLE_BOB) if motion == "idle" else (frames, ())
    return tuple(
        Layer(z, f"{bow}/walk/{side}/medium.png", f"{bow}/walk/{side}/walk_128.png",
              tuple(indices), lift)
        for z, side in ((-1, "background"), (141, "foreground"))
    )


def swinging_tool(name, motion, frames):
    directory = f"tools/{name}"
    if motion == "slash":
        return (custom(9, f"{directory}/bg.png", frames),
                custom(150, f"{directory}/fg.png", frames))
    return (Garment(140, f"{directory}/male", has_idle=False).pose(motion, frames),)


def hoe(motion, frames):
    return tuple(
        Garment(z, f"tools/hoe/{side}", has_idle=False).pose(motion, frames)
        for z, side in ((9, "bg"), (150, "fg"))
    )


def fishing_rod(motion, frames):
    # Upstream only supplies the rod during the casting animation.
    if motion == "thrust":
        return (custom(9, "tools/fishing_rod/bg.png", range(len(frames))),
                custom(150, "tools/fishing_rod/fg.png", range(len(frames))))
    return ()


# Source cel order follows the upstream customAnimations definitions. These are
# animation recipes, while each role's editable visual layers live in roles.json.
ACTIONS_BY_BEHAVIOR = {
    "SwordShield": ("slash", range(6), longsword),
    "Bow": ("shoot", range(13), recurve),
    "Hammer": ("slash", (5, 5, 4, 4, 1, 0, 0, 0, 0),
               lambda motion, frames: swinging_tool("hammer", motion, frames)),
    "Pickaxe": ("slash", (5, 5, 4, 4, 3, 1, 0, 0, 0, 0),
                lambda motion, frames: swinging_tool("pickaxe", motion, frames)),
    "Hoe": ("thrust", range(8), hoe),
    "FishingRod": ("thrust", (0, 1, 2, 3, 4, 5, 4, 4, 4, 5, 4, 2, 3), fishing_rod),
}


def recipe(roles, selected_role=None):
    for role in roles:
        role_id = role["id"]
        if selected_role and role_id != selected_role:
            continue
        outfit = outfit_layers(role)
        action, action_frames, equipment = ACTIONS_BY_BEHAVIOR[role["behavior"]]
        for motion, frames, sheet in (("idle", range(2), "idle"),
                                      ("walk", range(9), "walk"),
                                      (action, action_frames, "action")):
            layers = [piece.pose(motion, frames) for piece in outfit]
            layers.extend(equipment(motion, frames))
            yield role_id, sheet, len(frames), sorted(layers, key=lambda piece: piece.z)
        if role["behavior"] == "SwordShield":
            for motion, input_frames, output_frames, progress, label in (
                ("idle", range(2), (0, 1, 1), (0, .5, 1), "guard"),
                ("walk", range(9), tuple(range(9)), (1,) * 9, "guard_walk"),
            ):
                layers = [piece.pose(motion, input_frames) for piece in outfit]
                layers.extend(equipment(motion, input_frames))
                raised = [make_guard_layer(piece, output_frames, progress) for piece in layers]
                yield role_id, label, len(output_frames), sorted(raised, key=lambda piece: piece.z)


def role_dependencies(roles):
    dependencies = {role["id"]: set() for role in roles}
    for role_id, _sheet, _count, layers in recipe(roles):
        dependencies[role_id].update(piece.filename for piece in layers)
    return {role_id: sorted(paths) for role_id, paths in dependencies.items()}


def load_credit_ledger(dependencies, *, check):
    with SELECTED_CREDITS.open(encoding="utf-8", newline="") as stream:
        rows = list(csv.DictReader(stream))
    ledger = {}
    for row in rows:
        path = row["source_png"]
        if path in ledger:
            raise ValueError(f"Duplicate source attribution row: {path}")
        ledger[path] = row
    roles_by_path = {}
    for role_id, paths in dependencies.items():
        for path in paths:
            roles_by_path.setdefault(path, set()).add(role_id)
    for path in roles_by_path:
        row = ledger.get(path)
        if row is None:
            raise ValueError(f"No attribution/license record for source layer: {path}")
        for field in ("authors", "selected_license", "original_urls", "sha256"):
            if not row[field].strip():
                raise ValueError(f"Missing {field} attribution data for {path}")
        actual_hash = hashlib.sha256((SOURCE / path).read_bytes()).hexdigest()
        if row["sha256"] != actual_hash:
            raise ValueError(f"Source hash differs from attribution ledger: {path}")
    mapping_changed = False
    for path, row in ledger.items():
        role_ids = roles_by_path.get(path, set())
        credited_roles = {name.strip() for name in row["workshop_roles"].split(",") if name.strip()}
        if credited_roles != role_ids:
            if check:
                raise ValueError(f"Attribution role mapping differs for {path}; rebuild the pack to refresh it")
            row["workshop_roles"] = ",".join(sorted(role_ids))
            mapping_changed = True
    return ledger, mapping_changed


def save_credit_ledger(ledger):
    with SELECTED_CREDITS.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(next(iter(ledger.values()))), lineterminator="\n")
        writer.writeheader()
        writer.writerows(ledger.values())


def make_guard_layer(piece, output_frames, progress):
    held_shield = piece.filename.startswith("shield/crusader/")
    return replace(
        piece,
        z=160 if held_shield and "/fg/" in piece.filename else piece.z,
        frames=tuple(piece.frames[frame] for frame in output_frames),
        lift=tuple(piece.lift[frame] for frame in output_frames) if piece.lift else (),
        guard_progress=progress if held_shield else (),
    )


@cache
def read_layer(path):
    with Image.open(SOURCE / path) as image:
        rgba = image.convert("RGBA")
    cell = rgba.height // len(ROWS)
    if cell not in (64, 128, 192) or rgba.height != cell * len(ROWS) or rgba.width % cell:
        raise ValueError(f"Unexpected native LPC dimensions {rgba.size} in {path}")
    palette = PALETTES.get(path.rsplit("/", 1)[0])
    if palette:
        source, target = (tuple(bytes.fromhex(color) for color in colors.split()) for colors in palette)
        substitutions = dict(zip(source, target, strict=True))
        pixels = bytearray(rgba.tobytes())
        for index in range(0, len(pixels), 4):
            if pixels[index + 3]:
                key = bytes(pixels[index:index + 3])
                pixels[index:index + 3] = substitutions.get(key, key)
        rgba = Image.frombytes("RGBA", rgba.size, bytes(pixels))
    return rgba, cell


def compose(count, layers):
    out = Image.new("RGBA", (CELL * count, CELL * len(ROWS)))
    for layer_spec in layers:
        image, cell = read_layer(layer_spec.filename)
        if len(layer_spec.frames) != count or max(layer_spec.frames) >= image.width // cell:
            raise ValueError(f"Invalid source frame sequence in {layer_spec.filename}")
        padding = (CELL - cell) // 2
        for row, source_row in enumerate(ROWS):
            for frame, source_frame in enumerate(layer_spec.frames):
                x, y = source_frame * cell, source_row * cell
                image_cel = image.crop((x, y, x + cell, y + cell))
                lift = layer_spec.lift[frame] if layer_spec.lift else 0
                progress = layer_spec.guard_progress[frame] if layer_spec.guard_progress else 0
                shift_x, shift_y = GUARD_SHIFTS[row]
                out.alpha_composite(image_cel, (frame * CELL + padding + round(shift_x * progress),
                                               row * CELL + padding + lift + round(shift_y * progress)))
    return out


def validate_cels(image, count, path):
    alpha = image.getchannel("A")
    for row in range(len(ROWS)):
        for frame in range(count):
            x, y = frame * CELL, row * CELL
            if alpha.crop((x, y, x + CELL, y + CELL)).getbbox() is None:
                raise ValueError(f"Empty LPC direction {row + 1}, frame {frame + 1} in {path}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Verify atlases, source attributions and generated credits without writing.")
    parser.add_argument("--role", help="Pack or check one manifest role by id.")
    parser.add_argument("--list", action="store_true", help="List roles and their in-game action metadata.")
    args = parser.parse_args()
    roles = load_roles()
    known_ids = {role["id"] for role in roles}
    if args.role and args.role not in known_ids:
        parser.error(f"unknown role id {args.role!r}; use --list to see available roles")
    if args.list:
        for role in roles:
            print(f'{role["id"]}\t{role["name_en"]} / {role["name_zh"]}\t{role["action_en"]} / {role["action_zh"]}\t{role["behavior"]}')
        return

    dependencies = role_dependencies(roles)
    ledger, mapping_changed = load_credit_ledger(dependencies, check=args.check)
    rendered_sheets = []
    for role, sheet, count, layers in recipe(roles, args.role):
        path = DEST / role / f"{sheet}.png"
        rendered = compose(count, layers)
        validate_cels(rendered, count, path)
        if args.check:
            with Image.open(path) as packed:
                if packed.size != rendered.size or packed.convert("RGBA").tobytes() != rendered.tobytes():
                    raise SystemExit(f"LPC workshop atlas differs from sources: {path}")
        rendered_sheets.append((path, rendered))
    if not args.check:
        for path, rendered in rendered_sheets:
            path.parent.mkdir(parents=True, exist_ok=True)
            rendered.save(path, optimize=True)
        if mapping_changed:
            save_credit_ledger(ledger)
    sync_credits(roles, dependencies, ledger, check=args.check)
    operation = "Verified" if args.check else "Packed"
    scope = f" {args.role}" if args.role else ""
    print(f"{operation}{scope}: native LPC workshop cels and role credits")


if __name__ == "__main__":
    main()
