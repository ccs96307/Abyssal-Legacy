"""Pack licensed LPC source layers into native-density four-facing workshop atlases."""

import argparse
from dataclasses import dataclass, replace
from functools import cache
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / "source"
DEST = ROOT.parents[2] / "godot/Assets/Art/WorkshopLpc"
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


def male(*costume):
    return (
        Garment(10, "body/bodies/male"),
        Garment(100, "head/heads/human/male"),
        *costume,
    )


def female(*costume):
    return (
        Garment(10, "body/bodies/female"),
        Garment(100, "head/heads/human/female"),
        *costume,
    )


def skeleton(*costume):
    return (
        Garment(10, "body/bodies/skeleton"),
        Garment(100, "head/heads/skeleton/adult"),
        *costume,
    )


def shield():
    return (
        Garment(2, "shield/crusader/bg", "crusader", has_idle=False),
        Garment(110, "shield/crusader/fg/male", "crusader", has_idle=False),
    )


OUTFITS = {
    "skeleton_guard": skeleton(
        Garment(20, "legs/pants/male"),
        Garment(25, "feet/boots/basic/male"),
        *shield(),
    ),
    "skeleton_archer": skeleton(
        Garment(5, "cape/tattered/bg"),
        Garment(8, "quiver", "quiver", has_idle=False),
        Garment(85, "cape/tattered/fg"),
    ),
    "heavy_knight": male(
        Garment(20, "legs/armour/plate/male"),
        Garment(25, "feet/boots/basic/male"),
        Garment(27, "feet/accessory/plate_toe/male"),
        Garment(50, "torso/chainmail/male"),
        Garment(60, "torso/armour/plate/male"),
        Garment(61, "arms/armour/plate/male"),
        Garment(62, "shoulders/pauldrons/male"),
        Garment(130, "hat/helmet/armet/adult"),
        Garment(140, "hat/accessory/crest/adult"),
        *shield(),
    ),
    "blacksmith": male(
        Garment(20, "legs/pants/male"),
        Garment(25, "feet/boots/basic/male"),
        Garment(35, "torso/clothes/longsleeve/longsleeve/male"),
        Garment(40, "torso/aprons/apron/male", "leather", has_idle=False),
        Garment(110, "beards/beard/trimmed"),
        Garment(120, "hair/curly_short/adult"),
    ),
    "miner": male(
        Garment(20, "legs/pants/male"),
        Garment(25, "feet/boots/basic/male"),
        Garment(35, "torso/clothes/longsleeve/longsleeve/male"),
        Garment(38, "torso/aprons/overalls/male", "bluegray"),
        Garment(120, "hat/cloth/bandana/adult"),
    ),
    "farmer": female(
        Garment(20, "legs/pants/thin"),
        Garment(25, "feet/boots/basic/thin"),
        Garment(35, "torso/clothes/longsleeve/longsleeve/female"),
        Garment(38, "torso/aprons/overalls/female", "forest"),
        Garment(9, "hair/high_ponytail/adult/bg"),
        Garment(120, "hair/high_ponytail/adult/fg"),
    ),
    "fisher": male(
        Garment(20, "legs/pants/male"),
        Garment(25, "feet/boots/basic/male"),
        Garment(35, "torso/clothes/longsleeve/longsleeve/male"),
        Garment(130, "hat/cloth/leather_cap/adult", "navy"),
        Garment(5, "backpack/basket/bg", "round", has_idle=False),
        Garment(110, "backpack/straps/male", "leather", has_idle=False),
        Garment(140, "backpack/basket/fg", "round", has_idle=False),
    ),
}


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


# Source cel order follows the upstream customAnimations definitions.
ACTIONS = {
    "skeleton_guard": ("slash", range(6), longsword),
    "skeleton_archer": ("shoot", range(13), recurve),
    "heavy_knight": ("slash", range(6), longsword),
    "blacksmith": ("slash", (5, 5, 4, 4, 1, 0, 0, 0, 0),
                   lambda motion, frames: swinging_tool("hammer", motion, frames)),
    "miner": ("slash", (5, 5, 4, 4, 3, 1, 0, 0, 0, 0),
              lambda motion, frames: swinging_tool("pickaxe", motion, frames)),
    "farmer": ("thrust", range(8), hoe),
    "fisher": ("thrust", (0, 1, 2, 3, 4, 5, 4, 4, 4, 5, 4, 2, 3), fishing_rod),
}


def recipe():
    for role, outfit in OUTFITS.items():
        action, action_frames, equipment = ACTIONS[role]
        for motion, frames, sheet in (("idle", range(2), "idle"),
                                      ("walk", range(9), "walk"),
                                      (action, action_frames, "action")):
            layers = [piece.pose(motion, frames) for piece in outfit]
            layers.extend(equipment(motion, frames))
            yield role, sheet, len(frames), sorted(layers, key=lambda piece: piece.z)
        if role in ("skeleton_guard", "heavy_knight"):
            for motion, input_frames, output_frames, progress, label in (
                ("idle", range(2), (0, 1, 1), (0, .5, 1), "guard"),
                ("walk", range(9), tuple(range(9)), (1,) * 9, "guard_walk"),
            ):
                layers = [piece.pose(motion, input_frames) for piece in outfit]
                layers.extend(equipment(motion, input_frames))
                raised = [make_guard_layer(piece, output_frames, progress) for piece in layers]
                yield role, label, len(output_frames), sorted(raised, key=lambda piece: piece.z)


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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Verify that the checked-in atlases match the original layers.")
    args = parser.parse_args()
    for role, sheet, count, layers in recipe():
        path = DEST / role / f"{sheet}.png"
        rendered = compose(count, layers)
        if args.check:
            with Image.open(path) as packed:
                if packed.size != rendered.size or packed.convert("RGBA").tobytes() != rendered.tobytes():
                    raise SystemExit(f"LPC workshop atlas differs from sources: {path}")
            continue
        path.parent.mkdir(parents=True, exist_ok=True)
        rendered.save(path, optimize=True)
    print("Verified native LPC workshop cels" if args.check else "Packed native LPC workshop cels")


if __name__ == "__main__":
    main()
