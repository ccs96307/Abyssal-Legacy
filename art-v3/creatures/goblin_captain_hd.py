"""Register the original high-density Goblin Captain sprite banks.

The painted PNGs are the source of truth: this module crops and positions their
original pixels on the existing 128-unit creature grid without resizing them.
"""
from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path

from PIL import Image

from goblin_hd_common import place_pose, read_bank


DENSITY = 9
DIRECTIONS = ("north", "west", "east", "south")
FRAME_COUNTS = {
    "idle": 2,
    "walk": 4,
    "attack": 5,
    "hit": 2,
    "death": 4,
    "charge": 3,
    "recovery": 2,
}


def _direction_offset(direction: str, amount: int) -> tuple[int, int]:
    if direction == "north":
        return 0, -amount
    if direction == "south":
        return 0, amount
    if direction == "east":
        return amount, 0
    return -amount, 0


@dataclass
class CaptainArt:
    density: int
    idle: dict[str, Image.Image]
    walk: dict[str, Image.Image]
    strike: dict[str, Image.Image]
    charge_pose: dict[str, Image.Image]
    windup: dict[str, Image.Image]
    follow_through: dict[str, Image.Image]
    fall: dict[str, Image.Image]

    def _pose(self, bank: dict[str, Image.Image], direction: str, offset=(0, 0)) -> Image.Image:
        cel, _ = place_pose(bank[direction], self.density, offset=offset)
        return cel

    def render_frame(self, direction: str, action: str, frame: int) -> Image.Image:
        if direction not in DIRECTIONS or action not in FRAME_COUNTS:
            raise ValueError(f"Unknown Captain pose: {direction}/{action}")
        frame = max(0, min(int(frame), FRAME_COUNTS[action] - 1))

        if action == "idle":
            # The rest/walk sheet supplies one complete rest portrait. Preserve
            # its exact pixels and grounded stance on both idle beats.
            return self._pose(self.idle, direction)

        if action == "walk":
            # Alternate the authored planted stride with the clean neutral
            # stance. Both source paintings stay intact and keep their feet on
            # the exact same baseline; no whole-sprite bob breaks contact.
            return self._pose(self.walk if frame % 2 == 0 else self.idle, direction)

        if action == "attack":
            # The weapon crosses its target on the committed contact frame.
            bank = (self.windup, self.windup, self.strike, self.strike, self.follow_through)[frame]
            distance = (0, DENSITY, 0, DENSITY, 0)[frame]
            return self._pose(bank, direction, _direction_offset(direction, distance))

        if action == "charge":
            # Frame 1 is the rush contact frame. The drawn crouch is kept intact
            # and only translated a single logical pixel into its run direction.
            if frame == 0:
                return self._pose(self.walk, direction, _direction_offset(direction, -DENSITY))
            if frame == 1:
                return self._pose(self.charge_pose, direction)
            return self._pose(self.charge_pose, direction, _direction_offset(direction, DENSITY))

        if action == "hit":
            recoil = _direction_offset(direction, -DENSITY if frame == 0 else -2 * DENSITY)
            return self._pose(self.idle, direction, recoil)

        if action == "death":
            # Read as a sequence: recoil, lose balance, hit the ground, settle.
            # The bank provides the final grounded pose; frame 1 uses the
            # authored low rush stance as the bend before the fall.
            if frame == 0:
                return self._pose(self.idle, direction, _direction_offset(direction, -DENSITY))
            if frame == 1:
                return self._pose(self.charge_pose, direction,
                                  _direction_offset(direction, -DENSITY))
            if frame == 2:
                return self._pose(self.fall, direction, (0, -DENSITY))
            return self._pose(self.fall, direction)

        if action == "recovery":
            if frame == 0:
                return self._pose(self.follow_through, direction)
            return self._pose(self.idle, direction)

        raise AssertionError(action)


def build_art(source_dir: str | Path) -> CaptainArt:
    root = Path(source_dir)
    idle, walk = read_bank(root / "captain-lpc-rest-walk.png", 2, isolate_subject=True)
    strike, charge = read_bank(root / "captain-lpc-combat.png", 2, isolate_subject=True)
    windup, follow_through = read_bank(root / "captain-lpc-strike-transitions.png", 2, isolate_subject=True)
    fall, = read_bank(root / "captain-lpc-fall.png", 1, isolate_subject=True)
    return CaptainArt(DENSITY, idle, walk, strike, charge, windup, follow_through, fall)
