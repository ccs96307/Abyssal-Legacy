#!/usr/bin/env python3
"""Build the three runtime skeleton atlases on the same logical pixel grid."""

import argparse
from pathlib import Path

from PIL import Image

from skeleton_family_art import build_family
from skeleton_warrior_art import GUARD_FRAMES, build_warrior

CELL = 128
FOOT = 96
DIRECTIONS = ("north", "west", "east", "south")
WARRIOR_ACTIONS = dict(idle=4, walk=4, attack=8, charge=6, hit=2, death=4, guard=GUARD_FRAMES)
DESTINATION = Path(__file__).resolve().parents[2] / "godot/Assets/Art/CreaturesV3"
PIXEL_SOURCE = Path(__file__).resolve().parent / "skeleton"


def at(point, dx, dy):
    return point[0] + dx, point[1] + dy


# Each key contains an elbow, a grip, and the blade direction, in screen space
# relative to the right shoulder. The body is never mirrored onto the sword arm.
WARRIOR_SWING = {
    "south": (
        (-4, 5, -7, 10, 135), (-5, 4, -11, 6, 169), (-6, 1, -14, -1, 203),
        (-5, -4, -10, -8, 222), (2, 7, 9, 15, 82), (4, 5, 16, 10, 33),
        (3, 5, 12, 9, 12), (-4, 6, -6, 11, 120),
    ),
    "north": (
        (4, 5, 7, 10, 36), (6, 5, 12, 7, 14), (5, 3, 13, 2, -15),
        (5, -1, 11, -6, -41), (-2, -5, -8, -11, -104), (-3, -4, -13, -9, -145),
        (-3, 1, -11, -2, -170), (4, 5, 8, 7, 19),
    ),
    "east": (
        (-4, 5, 5, 11, 56), (-5, 4, 2, 8, 68), (-6, 0, -9, 1, 226),
        (-6, -4, -7, -10, 244), (5, 2, 17, 4, 4), (7, 5, 16, 10, 38),
        (1, 7, 9, 14, 61), (-3, 5, 5, 10, 51),
    ),
    "west": (
        (4, 5, -4, 9, 123), (5, 5, -2, 7, 98), (5, 0, 9, 2, -34),
        (6, -4, 8, -9, -59), (-5, 1, -17, 4, 177), (-7, 5, -16, 10, 145),
        (-2, 7, -10, 13, 121), (3, 5, -5, 9, 129),
    ),
}


def warrior_pose(facing, action, frame, right, left):
    ready = {
        "south": (-4, 6, -6, 10, 143, 3, 4, 3, 9),
        "north": (3, 6, 6, 9, 41, -3, 3, -3, 7),
        "east": (-4, 6, 5, 10, 20, 1, 4, 7, 7),
        "west": (3, 6, -5, 9, 165, -2, 4, -7, 7),
    }[facing]
    rex, rey, rhx, rhy, angle, lex, ley, lhx, lhy = ready
    extent = 18
    if action == "attack":
        rex, rey, rhx, rhy, angle = WARRIOR_SWING[facing][frame]
        if frame == 4:
            lhy -= 3
        extent = (18, 19, 20, 21, 24, 23, 22, 19)[frame]
    elif action == "charge":
        drive = (0, -2, 1, 4, 4, 2)[frame]
        if facing in ("west", "east"):
            sign = -1 if facing == "west" else 1
            lhx, lhy = (7 + drive) * sign, 4
            rhx, rhy = -3 * sign, 9
            angle = 36 if sign == -1 else 144
        else:
            lhy = 8 + drive * (1 if facing == "south" else -1)
            rhy += 3
    elif action == "hit":
        rhy -= 3 if frame == 0 else 1
        lhy -= 2
        angle += 15

    return (at(right, rex, rey), at(right, rhx, rhy),
            at(left, lex, ley), at(left, lhx, lhy), angle, extent)


def torso_position(facing, action, frame):
    x, y = 64, 66
    if action == "idle":
        y += (0, 0, -1, 0)[frame]
    elif action == "walk":
        y += (0, -1, 0, -1)[frame]
    elif action == "attack":
        step = (0, -1, -2, -1, 2, 1, 0, 0)[frame]
        if facing in ("east", "west"):
            x += step * (1 if facing == "east" else -1)
        else:
            y += step * (1 if facing == "south" else -1)
    elif action == "charge":
        y += (0, 2, 2, 2, 2, 1)[frame]
    elif action == "hit":
        x += -2 if facing != "west" else 2
        y += 1 if frame == 0 else 0
    elif action == "death":
        x += frame * 3
        y += frame * 8
    return x, y


def build(destination=DESTINATION):
    with Image.open(PIXEL_SOURCE / "warrior_turnaround.png") as artwork:
        build_warrior(artwork.convert("RGBA"), WARRIOR_ACTIONS, DIRECTIONS, destination, CELL, FOOT,
                      torso_position, warrior_pose)
    build_family(destination)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--destination", type=Path, default=DESTINATION,
                        help="Asset directory containing the creature manifest")
    build(parser.parse_args().destination)
