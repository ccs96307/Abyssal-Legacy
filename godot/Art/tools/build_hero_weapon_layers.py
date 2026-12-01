#!/usr/bin/env python3
"""Split the hand-painted wanderer blades into optional, frame-aligned layers.

Polygons are authored in local 48x48 cell coordinates after inspecting every
walk/attack pattern and cardinal row. The source artist pixels are copied into
the weapon layer; the matching pixels are cleared from the base charset.
"""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2] / "Assets/Art/CharactersRpgMaker"

# (row, column): polygon vertices in source-pixel coordinates within a 48px cell.
WALK = {
    (0,0): [(10,31),(13,30),(17,33),(15,36),(11,40),(8,39),(9,36)],
    (0,1): [(10,31),(13,30),(17,33),(15,37),(11,40),(8,39),(9,36)],
    (0,2): [(10,31),(13,30),(17,33),(15,37),(11,40),(8,39),(9,36)],
    (1,0): [(10,28),(14,28),(19,31),(17,35),(13,38),(10,36)],
    (1,1): [(10,28),(14,28),(19,31),(17,35),(13,38),(10,36)],
    (1,2): [(10,28),(14,28),(19,31),(17,35),(13,38),(10,36)],
    (2,0): [(26,30),(32,29),(37,32),(35,36),(30,37),(26,34)],
    (2,1): [(26,30),(32,29),(37,32),(35,36),(30,37),(26,34)],
    (2,2): [(26,30),(32,29),(37,32),(35,36),(30,37),(26,34)],
    (3,0): [(30,31),(34,31),(37,35),(34,38),(30,37)],
    (3,1): [(30,31),(34,31),(37,35),(34,38),(30,37)],
    (3,2): [(30,31),(34,31),(37,35),(34,38),(30,37)],
}
ATTACK = {
    (0,0): [(11,10),(15,9),(18,13),(17,18),(14,19),(11,16)],
    (0,1): [(24,33),(28,32),(31,36),(31,43),(28,45),(25,40)],
    (0,2): [(7,30),(11,29),(14,33),(13,39),(9,41),(6,37)],
    (1,0): [(22,5),(27,4),(31,7),(30,12),(26,14),(22,10)],
    (1,1): [(0,21),(8,21),(11,22),(12,25),(8,26),(0,25)],
    (1,2): [(8,30),(13,29),(17,33),(16,39),(12,40),(8,36)],
    (2,0): [(11,7),(16,6),(20,10),(19,15),(15,16),(11,12)],
    (2,1): [(33,18),(43,18),(47,20),(47,23),(42,24),(33,22)],
    (2,2): [(35,30),(42,29),(46,33),(46,38),(42,39),(36,35)],
    (3,0): [(34,16),(39,16),(41,20),(39,24),(35,23),(33,20)],
    (3,1): [(29,3),(34,2),(36,7),(35,12),(31,13),(29,8)],
    (3,2): [(32,30),(38,29),(42,34),(41,39),(37,40),(32,35)],
}

def split(source_name: str, stem: str, masks: dict[tuple[int,int], list[tuple[int,int]]]) -> None:
    src = Image.open(ROOT / source_name).convert("RGBA")
    base = src.copy()
    blade = Image.new("RGBA", src.size, (0,0,0,0))
    for (row, col), points in masks.items():
        x0, y0 = col * 48, row * 48
        global_points = [(x0 + x, y0 + y) for x, y in points]
        cell_mask = Image.new("L", (48,48), 0)
        ImageDraw.Draw(cell_mask).polygon(points, fill=255)
        src_cell = src.crop((x0, y0, x0 + 48, y0 + 48))
        layer = Image.new("RGBA", (48,48), (0,0,0,0))
        layer.paste(src_cell, (0,0), cell_mask)
        blade.alpha_composite(layer, (x0,y0))
        ImageDraw.Draw(base).polygon(global_points, fill=(0,0,0,0))
    if stem == "$Wanderer_Attack":
        # The authored attack source has a few detached dark/gray pixels outside
        # the body silhouette. Clear these after splitting the blade so they do
        # not survive as floating remnants in the weapon-free animation sheet.
        attack_floaters = {
            (1,0): [(40,23),(41,24),(42,22)],
            (1,1): [(11,26)],
            (1,2): [(9,38)],
            (2,1): [(25,45),(26,44)],
        }
        pixels = base.load()
        for (row,col), points in attack_floaters.items():
            for x,y in points:
                pixels[col * 48 + x, row * 48 + y] = (0,0,0,0)
    base.save(ROOT / f"{stem}_no_weapon.png")
    blade.save(ROOT / f"{stem}_weapon_mask.png")

split("$Wanderer.png", "$Wanderer", WALK)
split("$Wanderer_Attack.png", "$Wanderer_Attack", ATTACK)
