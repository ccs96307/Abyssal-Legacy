"""Build the native goblin atlases using the campaign's existing action and impact metadata."""

import argparse
import json
from pathlib import Path
from shutil import copyfile
from tempfile import TemporaryDirectory

from goblin_archer_hd import build_art as archer_art
from goblin_captain_hd import build_art as captain_art
from goblin_hd_common import CELL, FOOT
from goblin_lpc_palette import style_painting
from skeleton_family_art import record_asset
from skeleton_warrior_art import pack_cels

DESTINATION = Path(__file__).resolve().parents[2] / "godot/Assets/Art/CreaturesV3"
SOURCE_DIR = Path(__file__).resolve().with_name("goblin-hd")
SOURCES = {"goblin_archer": archer_art, "goblin_captain": captain_art}


def render_cels(asset, directions, art):
    cell = CELL * art.density
    foot = FOOT * art.density
    role = asset["id"].removeprefix("goblin_")
    for action in asset["action_order"]:
        for direction in directions:
            for frame in range(asset["actions"][action]["frames"]):
                label = f"{asset['id']}/{action}/{direction}/{frame}"
                cel = art.render_frame(direction, action, frame)
                if cel.mode != "RGBA" or cel.size != (cell, cell):
                    raise ValueError(f"{label}: expected a {cell} px RGBA cel")
                box = cel.getbbox()
                if not box or min(box[0], box[1], cell - box[2], cell - box[3]) < 2:
                    raise ValueError(f"{label}: empty artwork or insufficient space at cell edge")
                if action in ("idle", "walk") and box[3] != foot:
                    raise ValueError(f"{label}: foot contact leaves the {foot} px line")
                crop = cel.crop(box)
                styled = style_painting(crop, role)
                if styled.getchannel("A").tobytes() != crop.getchannel("A").tobytes():
                    raise ValueError(f"{label}: palette treatment changed the silhouette")
                cel.paste(styled, box[:2])
                yield cel


def rebuild(destination):
    manifest = destination / "manifest.json"
    registry = json.loads(manifest.read_text())
    for asset in registry["assets"]:
        if asset["id"] not in SOURCES:
            continue
        art = SOURCES[asset["id"]](SOURCE_DIR)
        atlas = destination / asset["file"]
        rects = pack_cels(atlas, render_cels(asset, registry["direction_order"], art),
                          atlas_width=4096, padding=12)
        release = art.release_points if asset["id"] == "goblin_archer" else None
        record_asset(manifest, asset["id"], atlas, rects, CELL, FOOT,
                     "art-v3/creatures/rebuild_goblins.py", release, density=art.density)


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
