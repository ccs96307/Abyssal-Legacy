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

DENSITY = 8

# The north-facing grip is occluded. Its arrow becomes visible at the leading edge of the hood.
RELEASE_POINTS = {
    "south": (161, 224),
    "east": (236, 170),
    "west": (38, 171),
    "north": (115, 32),
}


class GoblinArcherArt:
    """Original-resolution cels plus direction-specific projectile origins."""

    density = DENSITY

    def __init__(self, source_dir: str | Path):
        source_dir = Path(source_dir)
        rest, walk = list(read_bank(source_dir / "archer-lpc-rest-walk.png", rows=2,
                                    isolate_subject=True))
        aim, release = list(read_bank(source_dir / "archer-lpc-combat.png", rows=2,
                                      isolate_subject=True))
        fall = list(read_bank(source_dir / "archer-lpc-fall.png", rows=1,
                              isolate_subject=True))[0]
        # All new archer banks are authored at the native atlas density. Keep
        # their original pixels and raised four-facing projection intact.
        self.rest = rest
        self.walk = walk
        self.aim = aim
        self.release = release
        self.fall = fall
        self.release_points = {}
        for direction, (x, y) in RELEASE_POINTS.items():
            paint = self.release[direction]
            if paint.getpixel((x, y))[3] < 128:
                raise ValueError(f"The {direction} arrow release point misses its painted contact cel.")
            _, origin = place_pose(paint, DENSITY)
            self.release_points[direction] = (origin[0] + x, origin[1] + y)

    def _place(self, paint: Image.Image, offset=(0, 0)) -> Image.Image:
        cel, _origin = place_pose(paint, DENSITY, offset=offset)
        return cel

    def _attack_pose(self, direction: str, frame: int) -> Image.Image:
        bank = self.aim if frame == 1 else self.release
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
            paint = self.release[direction] if frame == 0 else self.rest[direction]
            offset = (0, 0)
        elif action == "recovery":
            paint = self.release[direction] if frame == 0 else self.rest[direction]
            offset = (0, 0)
        elif action == "death":
            # Show the stagger before settling into the authored seated collapse.
            paint = (self.release[direction] if frame == 0 else
                     self.walk[direction] if frame == 1 else self.fall[direction])
            offset = (0, 0)
        else:
            raise KeyError(f"Unknown Goblin Archer action: {action}")

        cel = self._place(paint, offset=offset)
        return cel


def build_art(source_dir: str | Path) -> GoblinArcherArt:
    """Build the archer adapter from the original high-resolution source bank."""
    return GoblinArcherArt(source_dir)
