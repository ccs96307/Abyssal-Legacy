"""Build the native goblin atlases using the campaign's existing action and impact metadata."""

import argparse
import json
from pathlib import Path
from shutil import copyfile
from tempfile import TemporaryDirectory

from goblin_archer_native import RELEASE_POINTS, render_frame as archer_frame
from goblin_captain_native import render_frame as captain_frame
from skeleton_family_art import record_asset
from skeleton_warrior_art import pack_cels

DESTINATION = Path(__file__).resolve().parents[2] / "godot/Assets/Art/CreaturesV3"
CELL = 128
FOOT = 96
SOURCES = {
    "goblin_archer": (archer_frame, RELEASE_POINTS),
    "goblin_captain": (captain_frame, None),
}


def render_cels(asset, directions, render_frame):
    for action in asset["action_order"]:
        for direction in directions:
            for frame in range(asset["actions"][action]["frames"]):
                label = f"{asset['id']}/{action}/{direction}/{frame}"
                cel = render_frame(direction, action, frame)
                if cel.mode != "RGBA" or cel.size != (CELL, CELL):
                    raise ValueError(f"{label}: expected a {CELL} px RGBA cel")
                box = cel.getbbox()
                if not box or min(box[0], box[1], CELL - box[2], CELL - box[3]) < 2:
                    raise ValueError(f"{label}: empty artwork or insufficient space at cell edge")
                if action in ("idle", "walk") and box[3] != FOOT:
                    raise ValueError(f"{label}: foot contact leaves the {FOOT} px line")
                yield cel


def rebuild(destination):
    manifest = destination / "manifest.json"
    registry = json.loads(manifest.read_text())
    for asset in registry["assets"]:
        if asset["id"] not in SOURCES:
            continue
        render_frame, release = SOURCES[asset["id"]]
        atlas = destination / asset["file"]
        rects = pack_cels(atlas, render_cels(asset, registry["direction_order"], render_frame),
                          atlas_width=576, padding=2)
        record_asset(manifest, asset["id"], atlas, rects, CELL, FOOT,
                     "art-v3/creatures/rebuild_goblins.py", release, density=1)


def verify(destination):
    # Keep scratch data on the project filesystem. Native game tools use /tmp
    # and its user quota can be smaller than the free space on the workspace.
    with TemporaryDirectory(prefix=".goblin-atlas-", dir=destination) as scratch:
        generated = Path(scratch)
        copyfile(destination / "manifest.json", generated / "manifest.json")
        rebuild(generated)
        for actual in generated.iterdir():
            if actual.read_bytes() != (destination / actual.name).read_bytes():
                raise SystemExit(f"{actual.name} differs from the native goblin build.")
    print("Goblin atlas rebuild matches the files used by the game.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--destination", type=Path, default=DESTINATION)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    (verify if args.check else rebuild)(args.destination)
