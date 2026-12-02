#!/usr/bin/env python3
"""Crop the selected ImageGen masters into game-scale paint and prop textures."""

from argparse import ArgumentParser
from pathlib import Path

from PIL import Image, ImageEnhance, ImageOps

ROOT = Path(__file__).resolve().parents[2]
RUNTIME = ROOT / "godot/Assets/Art/ProceduralTown"
ARCHITECTURE = (
    ("roof_slate", 92), ("roof_terracotta", 83), ("roof_shingle", 84),
    ("wall_timber", 54), ("wall_stone", 41), ("wall_plaster", 49),
)
GROUND = (
    ("ground_grass", 92), ("ground_woodland", 105), ("water", 128),
    ("road_ashlar", 52), ("road_cobble", 66), ("plaza_stone", 83),
)
DETAILS = (
    ("door", (24, 34)), ("window", (30, 35)), ("chimney", (26, 35)), ("crest", (23, 23)),
    ("awning", (36, 26)), ("flower_window", (27, 32)), ("gable", (40, 31)), ("ivy", (31, 28)),
)
PROPS = (
    ("tree", (0, 0, 465, 428), (88, 88)),
    ("tree_small", (465, 0, 895, 430), (76, 73)),
    ("fountain", (915, 0, 1325, 423), (73, 77)),
    ("planter", (1330, 0, 1774, 427), (38, 37)),
    ("market_stall", (0, 441, 465, 887), (46, 44)),
    ("barrels", (472, 441, 895, 887), (39, 35)),
    ("street_lamp", (950, 429, 1298, 887), (18, 54)),
    ("flower_bed", (1320, 470, 1774, 887), (38, 26)),
)
ROOF_FORMS = (
    ("roof_dormer", (25, 0, 754, 581), (82, 66)),
    ("roof_turret", (838, 0, 1215, 594), (47, 76)),
    ("roof_cross_gable", (0, 590, 704, 1227), (90, 82)),
    ("roof_bay", (712, 607, 1269, 1227), (73, 82)),
)

def materials(atlas, entries):
    for index, (name, size) in enumerate(entries):
        x, y = index % 3 * 512, index // 3 * 512
        material = atlas.crop((x + 2, y + 2, x + 510, y + 510)).convert("RGB")
        yield name, material.resize((size, size), Image.Resampling.LANCZOS)

def packed_sprite(atlas, box, size):
    scan = atlas.crop(box).convert("RGBA")
    alpha = scan.getchannel("A")
    if not alpha.point(lambda byte: 255 if byte >= 152 else 0).getbbox() or alpha.getextrema()[0] != 0:
        raise ValueError(f"Sprite must have a transparent background: {box}")
    scan = scan.crop(alpha.point(lambda byte: 255 if byte >= 152 else 0).getbbox())
    scan.thumbnail(size, Image.Resampling.LANCZOS)
    # Discard faint halo pixels left by reduction, preserving material and silhouette pixels.
    scan.putalpha(scan.getchannel("A").point(lambda byte: byte if byte >= 96 else 0))
    return scan.crop(scan.getchannel("A").getbbox())

def pack(source):
    arch = Image.open(source / "architecture.png")
    ground = Image.open(source / "ground.png")
    details = Image.open(source / "details.png")
    props = Image.open(source / "street-props.png")
    roof_forms = Image.open(source / "roof-forms.png")
    output = dict(materials(arch, ARCHITECTURE))
    output.update(materials(ground, GROUND))
    plaza = ImageEnhance.Color(output["plaza_stone"]).enhance(.72)
    output["plaza_stone"] = ImageEnhance.Contrast(plaza).enhance(.79)
    output["road_gravel"] = ImageEnhance.Brightness(
        ImageOps.colorize(ImageOps.grayscale(output["road_cobble"]), "#46382f", "#bca77a")
    ).enhance(.97)
    for index, (name, size) in enumerate(DETAILS):
        x, y = index % 4, index // 4
        box = (x * details.width // 4, y * details.height // 2,
               (x + 1) * details.width // 4, (y + 1) * details.height // 2)
        output[name] = packed_sprite(details, box, size)
    for name, box, size in PROPS:
        output[name] = packed_sprite(props, box, size)
    for name, box, size in ROOF_FORMS:
        output[name] = packed_sprite(roof_forms, box, size)
    return output

def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT / "release/art-sources/procedural-town")
    args = parser.parse_args()
    RUNTIME.mkdir(parents=True, exist_ok=True)
    for name, image in pack(args.source).items():
        image.save(RUNTIME / f"{name}.png", optimize=True)

if __name__ == "__main__":
    main()
