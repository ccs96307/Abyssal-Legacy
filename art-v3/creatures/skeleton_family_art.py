"""Rebase both complete robes and weapons on the approved skeleton in the native cel grid."""

import argparse
import hashlib
import json
import math
import re
from pathlib import Path

from PIL import Image, ImageDraw

from skeleton_warrior_art import DENSITY, ORIGIN, VIEWS, Part, WarriorArt, add, draw_fall, extract, feet, mix, pack_cels, pixels
from skeleton_guardian_gear import (draw_glaive, draw_guardian_circlet, draw_guardian_grip, draw_guardian_pauldron,
                                   draw_tomb_ward, guardian_pose, paint_line, paint_polygon, rivet)
from undead_archer_poses import archer_pose, bow_release_point

DIRECTIONS = ("north", "west", "east", "south")
CELL, FOOT = 128, 96
BASE = (CELL//2 - ORIGIN[0], FOOT - ORIGIN[1])
HERE = Path(__file__).resolve().parent
MASTER = HERE / "skeleton/warrior_turnaround.png"
DESTINATION = HERE.parents[1] / "godot/Assets/Art/CreaturesV3"
ASSET_IDS = ("skeleton_archer", "tomb_guardian")
INK = "#23212a"
OAK = ("#392b28", "#584333", "#8c5f3c", "#bc9261", "#e0be84")
TEAL = ("#25363c", "#395158", "#587672", "#8ca39a")


# Each contour follows the anatomy underneath the original sword/shoulder/shield.
CONTOUR = {
    "south": ((23.1,7), (41,7), (41,20.9), (37.5,21.6), (36.0,24.6), (36.17,26.6),
              (36.4,28.3), (35.55,30.25), (35.1,32.86), (35.4,37.7), (36.1,40.1),
              (36.4,43.5), (34.0,45), (30.4,45.4), (28.2,43.2), (26,43.3),
              (26.3,39), (26.8,32.5), (25.4,28.7), (25.8,25.7), (24.6,23.7), (23.1,22)),
    "north": ((21.4,7), (41.1,7), (41.1,21.4), (38.2,24.6), (36.4,25.85),
              (36.85,29.8), (37.25,31.6), (37.7,38.0), (39.1,42.7), (35.5,44.9),
              (32.4,46.1), (27,42.4), (26.8,39.6), (27.4,32.2), (27.9,28.6),
              (28.7,24.6), (27.3,21.8), (21.4,21.8)),
    "west": ((20,7), (40.9,7), (40.9,21.0), (34.6,22.25), (31.3,23.1), (30.7,25.55),
             (30.9,28.6), (31.45,29.9), (30.25,31.43), (32.15,32.5), (31.38,34.4),
             (28.2,34.3), (27.4,31.5), (25.0,29.5), (25.65,25.6), (24.4,23.95), (20,21.6)),
    "east": ((20,7), (41.5,7), (41.5,22.8), (37.3,24.4), (36.3,27.7), (36.3,30.9),
             (34.3,32.95), (33.2,34.5), (29.7,34.5), (28.2,32.35), (29.1,30.1),
             (27.35,28.55), (25.6,25.88), (24.5,23.1), (20,22)),
}
SIDE_CLOTH = ((26.45,32.7), (35.1,32.7), (35.35,37.5), (36.12,43.5),
              (34.1,44.9), (30.5,45.2), (28.35,42.8), (25.87,43.5), (26.1,38.3))


def cleaned_family_body(sources, facing):
    original = sources[facing]
    body = extract(original, CONTOUR[facing])
    if facing in ("east", "west"):
        waist = Part.crop(sources["south"], SIDE_CLOTH, (31.8,34.1))
        layer = Image.new("RGBA", original.size)
        waist.place(layer, (31.75 if facing == "east" else 30.55, 33.8), scale=(.6,1))
        layer.alpha_composite(body)
        return layer
    return body


def archer_joints(facing, action, frame, right, left):
    right_elbow, draw_hand, left_elbow, bow_hand = archer_pose(facing, action, frame, right, left)
    # The original 128px archer used larger offset pose tables. Reproject
    # each recorded arm onto the joints of the retained warrior painting.
    reach = .79 if action == "attack" else .61
    return (mix(right, right_elbow, .84), mix(right, draw_hand, reach),
            mix(left, left_elbow, .84), mix(left, bow_hand, reach))


def paint_bow(layer, facing, action, frame, grip, draw_hand):
    draw = ImageDraw.Draw(layer)
    aimed = action == "attack" and frame in (0, 1, 2, 3, 4)
    side = -1 if facing in ("west", "north") else 1
    flow = {"south": (0, 1), "north": (0, -1), "east": (1, 0), "west": (-1, 0)}[facing]
    orient = flow if aimed else (side, -.25)
    sideways = (-.83, .55) if aimed and facing in ("north", "south") else (side*.23, .97)

    def at(reach, spread):
        return add(grip, (orient[0]*reach + sideways[0]*spread, orient[1]*reach + sideways[1]*spread))

    layout = [(-3.8,-10.7), (-5.1,-9.3), (-5.1,-7.6), (-4.6,-6.2), (-2.7,-4.3),
              (-.6,-2.14), (0,0), (-.64,2.18), (-2.9,4.4), (-4.81,6.38), (-5.2,8.08),
              (-4.87,9.67), (-3.7,10.9)]
    outer = [at(x, y) for x, y in layout]
    string = [outer[0], draw_hand, outer[-1]] if aimed and frame < 2 else [outer[0], outer[-1]]
    paint_line(draw, string, INK, .66)
    paint_line(draw, string, "#b7a589", .35)
    paint_line(draw, outer, INK, 2.12)
    paint_line(draw, outer, OAK[2], 1.61)
    highlight = [at(x + .35, y - .16) for x, y in layout]
    paint_line(draw, highlight, OAK[3], .58)
    paint_line(draw, [at(-.2, -2), at(-.2, 2)], OAK[1], 1.66)
    for spread in (-1.75, -1.12, -.45, .25, .95, 1.6):
        paint_line(draw, [at(.52, spread), at(-.52, spread + .12)], OAK[3], .23)
    for spread in (layout[0][1], layout[-1][1]):
        x, y = at(-3.8, spread)
        draw.rectangle(pixels((x - .48, y - .42, x + .48, y + .42)), fill=OAK[4])
    pin = bow_release_point(facing, grip)
    if aimed and frame < 2:
        tip = add(pin, (flow[0] * 2.2, flow[1] * 2.2))
        paint_line(draw, [draw_hand, tip], INK, .68)
        paint_line(draw, [draw_hand, tip], "#d5ba88", .34)
    return pin


def archer_quiver(layer, facing, center):
    draw = ImageDraw.Draw(layer)
    sign = 1 if facing in ("west", "north") else -1
    base = add(center, (33 + sign * 3.7, 29.2))

    def at(x, y):
        return add(base, (x * sign, y))

    def shape(points, color):
        paint_polygon(draw, [at(x, y) for x, y in points], color)

    def line(points, color, width):
        paint_line(draw, [at(x, y) for x, y in points], color, width)

    # The shafts and fletching rise together from the quiver lip.
    for offset,depth in ((0,0),(1.64,1.6),(3.15,1)):
        line([(offset, -4.9-depth),(offset*.7-3.2,7.3)],INK,.63)
        line([(offset, -4.9-depth),(offset*.7-3.2,7.3)],OAK[3],.27)
        shape([(offset,-4.8-depth),(offset+.72,-4.42-depth),(offset+.21,-3.1-depth),
               (offset-.52,-2.5-depth),(offset-.37,-3.81-depth)], "#c4b996")
    shape(((-.5,-.4),(3.8,.3),(3.05,3.4),(-.25,12.7),(-1.56,14.6),
           (-4.75,13.0),(-5.0,11.1)), INK)
    shape(((-.17,.36),(3.17,.77),(2.42,3.44),(-.88,12.67),(-1.73,14),
           (-4.15,12.65),(-4.39,11.1)), OAK[1])
    shape(((-.18,1.75),(1.54,1.93),(-.24,7.89),(-2.25,12.63),(-3.68,12.25)),OAK[2])
    shape(((-.64,-.48),(3.74,.11),(3.45,1.86),(-1.24,1.1)), OAK[3])
    line([(-.39,-.18),(3.38,.25)], OAK[4], .25)
    line([(-4.48,10.5),(-1.13,11.4)], OAK[3], .64)
    rivet(draw, at(0, 2.65), .4)


def archer_cowl(layer, facing, center):
    draw = ImageDraw.Draw(layer)
    mantle = {
        "south": ((24.15,23.8),(27.0,22.6),(29.1,23.3),(32,25.3),(35.9,23.2),
                  (37.97,22.92),(40.28,25.19),(39.74,28.2),(36.88,27.42),(33.3,27.35),
                  (31.83,28.8),(28.27,26.48),(25.15,28.05)),
        "north": ((24.45,23.7),(28.9,22.5),(32.35,23.6),(36.25,22.3),(39.2,23.8),
                  (38.15,26.5),(34.95,25.7),(32.26,27.9),(29.98,26.7),(25.4,27.2)),
        "west": ((25.37,24.5),(27.31,22.87),(31.64,23.8),(34.73,23.41),(36.48,25.18),
                 (36.1,28.42),(33.37,27.79),(30.48,27.3),(27.02,26.75)),
        "east": ((26.27,25.1),(28.57,23.35),(32.47,24.06),(35.45,22.87),(37.89,23.42),
                 (38.42,25.4),(35.02,27.3),(31.49,27.27),(27.97,28.18)),
    }[facing]
    points = [add(center, point) for point in mantle]
    paint_polygon(draw, points, INK)
    midpoint = (sum(x for x, _ in points) / len(points), sum(y for _, y in points) / len(points))
    cloth = [mix(midpoint, point, .87) for point in points]
    paint_polygon(draw, cloth, TEAL[1])
    paint_line(draw, cloth[:len(cloth)//2], TEAL[2], .61)
    paint_line(draw, cloth[-4:], TEAL[0], .57)
    if facing == "south":
        rivet(draw, add(center, (31.7, 26.9)), .72)


class SkeletonFamilyArt:
    def __init__(self):
        with Image.open(MASTER) as image:
            self.warrior=WarriorArt(image.convert("RGBA"))
        self.bodies={face:cleaned_family_body(self.warrior.views,face) for face in DIRECTIONS}
        self.release={}

    def frame(self,facing,action,frame,guardian):
        cel=Image.new("RGBA",(CELL*DENSITY,)*2)
        if action=="death":
            live=self.frame(facing,"idle",0,guardian)
            draw_fall(live,facing,frame,cel,FOOT*DENSITY)
            return cel
        view=VIEWS[facing]
        stride= (3,1,-3,-1)[frame] if action=="walk" else 0
        lift={"idle":(0,-.45,-.75,-.45),"walk":(-1,0,-1,0),"hit":(-1.7,-.55),
              "attack": (0,-.1,-.55,-1.1,.45,.12,0,0)}[action][frame]
        facing_axis={"north":(0,-1),"south":(0,1),"east":(1,0),"west":(-1,0)}[facing]
        step=.6 if action=="attack" and frame==4 and guardian else 0
        center=add(BASE,(facing_axis[0]*step,lift+facing_axis[1]*step))
        cel.alpha_composite(feet(self.warrior.leg_paints[facing],view,stride,action=="walk"),pixels(BASE))
        shoulders=tuple(add(center,point) for point in (view.right_shoulder,view.left_shoulder))
        if guardian:
            pose=guardian_pose(facing,action,frame,center,*shoulders)
            re,rh,le,lh=pose.right_elbow,pose.right,pose.left_elbow,pose.left
        else:
            re,rh,le,lh=archer_joints(facing,action,frame,*shoulders)
        arms=[(shoulders[0],re,rh),(shoulders[1],le,lh)]
        near=1 if facing=="west" else 0
        side=(1,-1) if facing=="north" else (-1,1)
        if not guardian and facing!="north":
            archer_quiver(cel,facing,center)
        if guardian and facing=="north":
            draw_glaive(cel,pose)
        if not guardian and facing=="north":
            anchor=paint_bow(cel,facing,action,frame,lh,rh)
        self.warrior.draw_arm(cel,*arms[1-near])
        if guardian:
            draw_guardian_pauldron(cel,shoulders[1-near],side[1-near],far=True)
        cel.alpha_composite(self.bodies[facing],pixels(center))
        if not guardian and facing=="north":
            archer_quiver(cel,facing,center)
        if guardian:
            draw_guardian_circlet(cel,facing,center)
            draw_tomb_ward(cel, facing, center)
        else:
            archer_cowl(cel,facing,center)
        self.warrior.draw_arm(cel,*arms[near])
        if guardian:
            draw_guardian_pauldron(cel,shoulders[near],side[near])
            if facing!="north":
                draw_glaive(cel,pose)
            draw_guardian_grip(cel,rh,pose.angle,dim=near!=0)
            draw_guardian_grip(cel,lh,pose.angle,dim=near!=1)
        else:
            if facing!="north":
                anchor=paint_bow(cel,facing,action,frame,lh,rh)
            draw_guardian_grip(cel,lh,math.pi/2,dim=(facing == "north"))
            if action=="attack" and frame<2:
                draw_guardian_grip(cel,rh,.6,dim=True)
            if action=="attack" and frame==2:
                self.release[facing]=list(pixels(anchor))
        return cel

    def build(self, asset, destination):
        asset_id = asset["id"]
        guardian = asset_id == "tomb_guardian"
        atlas = destination / asset["file"]
        cels = (self.frame(facing, action, frame, guardian)
                for action in asset["action_order"] for facing in DIRECTIONS
                for frame in range(asset["actions"][action]["frames"]))
        rectangles = pack_cels(atlas, cels)
        record_asset(destination / "manifest.json", asset_id, atlas, rectangles, CELL, FOOT,
                     "art-v3/creatures/skeleton_family_art.py", None if guardian else self.release)


def record_asset(manifest_path, asset_id, atlas, frame_rects, cell, foot, source, release=None, *, density=DENSITY):
    # Patch only this record to keep the existing registry and compact row formatting.
    raw = manifest_path.read_text()
    start = raw.index(f'    {{\n      "id": "{asset_id}"')
    end = raw.index("\n    }", start) + len("\n    }")
    asset = json.loads(raw[start:end])
    contents = atlas.read_bytes()
    asset.update(file=atlas.name,
                 cell_px=[cell * density, cell * density],
                 foot_y=foot * density,
                 texture_pixels_per_unit=density,
                 layout="Trimmed original-resolution cels in action, north/west/east/south, frame order",
                 frame_rects=frame_rects,
                 source_file=source,
                 sha256=hashlib.sha256(contents).hexdigest(),
                 size_bytes=len(contents))
    if release is not None:
        asset["projectile_release_px"] = release
    definition = "\n".join("    " + line for line in json.dumps(asset, indent=2, ensure_ascii=False).splitlines())
    rectangles = re.compile(r"\[\n(          \d+,\n){5}          \d+\n        \]")
    definition = rectangles.sub(lambda match: json.dumps(json.loads(match.group())), definition)
    manifest_path.write_text(raw[:start] + definition + raw[end:])


def build_family(destination=DESTINATION):
    assets = json.loads((destination / "manifest.json").read_text())["assets"]
    family = SkeletonFamilyArt()
    for asset in assets:
        if asset["id"] in ASSET_IDS:
            family.build(asset, destination)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--destination", type=Path, default=DESTINATION,
                        help="Asset directory containing the creature manifest")
    build_family(parser.parse_args().destination)
