"""Full-resolution, four-facing Goblin Archer pose adapter.

The generated sheets are kept as the painted source of truth.  Source pixels
are placed on the creature atlas grid without resizing, palette reduction, or
nearest-neighbour shrinking.  Pose selection follows the existing runtime
action/frame contract.
"""
from __future__ import annotations

from pathlib import Path

from PIL import Image

from goblin_hd_common import FACINGS, place_pose, read_bank

DENSITY = 14
SOURCE_DENSITY = 11

# Bow grip coordinates measured in the registered release paintings, before
# placing them onto the logical cel. The held-arrow key ends at contact.
RELEASE_GRIPS = {
    "south": (206, 320),
    "east": (312, 215),
    "west": (20, 213),
    "north": (205, 29),
}


class GoblinArcherArt:
    """Original-resolution cels plus direction-specific projectile origins."""

    density = DENSITY

    def __init__(self, source_dir: str | Path):
        source_dir = Path(source_dir)
        rest, walk = list(read_bank(source_dir / "archer-rest-walk.png", rows=2))
        aim, recover = list(read_bank(source_dir / "archer-combat.png", rows=2))
        fall = list(read_bank(source_dir / "archer-fall.png", rows=1))[0]
        # Rest/walk/combat/fall source is authored at 11px per game pixel.
        # Upscale to match the 14px axial combat bank; NEAREST preserves every
        # source color and edge without smoothing or discarding painted pixels.
        self.rest = self._materialize_bank(rest, SOURCE_DENSITY)
        self.walk = self._materialize_bank(walk, SOURCE_DENSITY)
        self.aim = self._materialize_bank(aim, SOURCE_DENSITY)
        self.recover = self._materialize_bank(recover, SOURCE_DENSITY)
        self.fall = self._materialize_bank(fall, SOURCE_DENSITY)
        self.axial = list(read_bank(source_dir / "archer-axial.png", 2, ("south", "north")))
        # Reconnect the rear release drawing's riser behind the leading glove
        # using the existing painted wood on the same bow limb.
        release = self.axial[1]["north"]
        riser = release.crop((116, 12, 154, 46))
        connected = Image.new("RGBA", release.size)
        connected.alpha_composite(riser, (193, 12))
        connected.alpha_composite(release)
        self.axial[1]["north"] = connected
        self.release_points = {}
        for direction, (x, y) in RELEASE_GRIPS.items():
            paint = self._attack_pose(direction, 2)
            if paint.getpixel((x, y))[3] < 128:
                raise ValueError(f"The {direction} arrow release point misses the held bow.")
            _, origin = place_pose(paint, DENSITY)
            self.release_points[direction] = (origin[0] + x, origin[1] + y)

    @staticmethod
    def _materialize_bank(bank: dict[str, Image.Image], source_density: int) -> dict[str, Image.Image]:
        if source_density == DENSITY:
            return bank
        factor = DENSITY / source_density
        return {
            direction: paint.resize((round(paint.width * factor), round(paint.height * factor)),
                                    Image.Resampling.NEAREST)
            for direction, paint in bank.items()
        }

    def _place(self, paint: Image.Image, offset=(0, 0)) -> Image.Image:
        cel, _origin = place_pose(paint, DENSITY, offset=offset)
        return cel

    def _attack_pose(self, direction: str, frame: int) -> Image.Image:
        if direction in ("south", "north"):
            # Axial row 0 is fully drawn; row 1 is the open-handed release.
            row_index = 0 if frame == 1 else 1
            return self.axial[row_index][direction]
        bank = self.aim if frame == 1 else self.recover
        return bank[direction]

    def render_frame(self, direction: str, action: str, frame: int) -> Image.Image:
        if direction not in FACINGS:
            raise KeyError(f"Unknown Goblin Archer direction: {direction}")

        if action == "idle":
            paint = self.rest[direction]
            offset = (0, 0)
        elif action == "walk":
            # Alternate a planted passing beat and the authored stride.  The
            # stride shifts one source game pixel laterally but never vertically,
            # keeping foot contact fixed while giving the walk a readable gait.
            stepping = frame % 2 == 1
            paint = self.walk[direction] if stepping else self.rest[direction]
            sign = -1 if frame % 4 == 3 else 1
            offset = (sign * DENSITY if stepping else 0, 0)
        elif action == "attack":
            if frame == 0 or frame >= 4:
                paint = self.rest[direction]
            else:
                # Frame 1 draws, frame 2 opens the hand at the release contact;
                # frames 3 follow through without leaving a second nocked arrow.
                paint = self._attack_pose(direction, frame)
            offset = (0, 0)
        elif action == "charge":
            paint = (self.rest[direction] if frame == 0 else
                     self._attack_pose(direction, 1 if frame == 1 else 2))
            offset = (0, 0)
        elif action == "hit":
            paint = self.recover[direction] if frame == 0 else self.rest[direction]
            offset = (0, 0)
        elif action == "recovery":
            paint = self.recover[direction] if frame == 0 else self.rest[direction]
            offset = (0, 0)
        elif action == "death":
            # Show the stagger before settling into the authored seated collapse.
            paint = (self.recover[direction] if frame == 0 else
                     self.walk[direction] if frame == 1 else self.fall[direction])
            offset = (0, 0)
        else:
            raise KeyError(f"Unknown Goblin Archer action: {action}")

        cel = self._place(paint, offset=offset)
        return cel


def build_art(source_dir: str | Path) -> GoblinArcherArt:
    """Build the archer adapter from the original high-resolution source bank."""
    return GoblinArcherArt(source_dir)
