#!/usr/bin/env python3
"""Dress the approved LPC body, retaining its walk poses and foot anchor."""
from __future__ import annotations

import argparse
from pathlib import Path
import sys

from PIL import Image, ImageDraw
from lpc_breathing import inhale

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
ART = ROOT / "godot/Assets/Art"
RUNTIME = ART / "CharactersRpgMaker"
IDLE_SOURCE = ART / "SwordReference/lpc_idle.png"
WALK_SOURCE = ART / "SwordReference/lpc_walk.png"
PREVIEW = HERE / "lpc_humans_contact.png"
FACE_PREVIEW = HERE / "lpc_human_faces_contact.png"
CELL = 128
ROWS = 4
SKIN = {(249, 213, 186), (228, 164, 124), (204, 134, 101), (250, 236, 231), (255, 255, 255)}
TUNIC = {(117, 80, 45), (112, 67, 37), (75, 43, 19), (154, 111, 55)}
TROUSER = {(229, 230, 199), (196, 181, 159), (149, 128, 128)}
EYES = {(87, 206, 228)}

# Ordered from deepest shade through the brightest material highlight.
PALETTES = {
    "ilyra": {
        "coat": [(46, 60, 64), (61, 83, 88), (89, 116, 119), (138, 156, 151)],
        "sleeve": [(42, 57, 61), (61, 83, 88), (89, 116, 119), (138, 156, 151)],
        "pants": [(49, 44, 43), (75, 74, 76), (107, 109, 109)],
        "hair": [(133, 139, 142), (177, 183, 184), (218, 219, 213), (250, 246, 232)],
        "skin": [(137, 106, 91), (190, 154, 131), (228, 202, 174), (248, 230, 201)],
        "eye": (97, 91, 75), "eye_light": (151, 142, 113), "brow": (91, 80, 72),
        "nose": (188, 139, 116), "cheek": (213, 160, 142), "stubble": (130, 120, 113),
        "detail": (177, 131, 66), "detail_light": (224, 185, 103),
        "hair_accent": (226, 225, 207),
        "shoe": [(58, 50, 44), (91, 72, 55), (131, 106, 73)],
    },
    "mara": {
        "coat": [(93, 101, 91), (163, 160, 142), (222, 215, 192), (248, 237, 215)],
        "sleeve": [(131, 143, 128), (184, 190, 165), (226, 220, 196), (249, 239, 220)],
        "pants": [(42, 59, 53), (67, 88, 74), (108, 126, 101)],
        "hair": [(67, 36, 33), (97, 49, 39), (141, 71, 48), (186, 104, 65)],
        "skin": [(139, 87, 60), (194, 132, 91), (229, 176, 125), (248, 211, 164)],
        "eye": (86, 83, 54), "eye_light": (145, 132, 81), "brow": (94, 54, 43),
        "nose": (185, 111, 81), "cheek": (214, 141, 112), "stubble": (141, 91, 65),
        "veil": [(119, 119, 108), (177, 175, 157), (226, 220, 199), (250, 242, 221)],
        "detail": (48, 87, 80), "detail_light": (92, 136, 118),
        "hair_accent": (188, 110, 70),
        "shoe": [(43, 62, 56), (74, 92, 76), (115, 130, 101)],
    },
    "survivor": {
        "coat": [(35, 39, 51), (47, 58, 82), (70, 84, 111), (109, 122, 143)],
        "sleeve": [(39, 44, 59), (54, 66, 91), (80, 95, 120), (121, 132, 148)],
        "pants": [(44, 40, 39), (72, 65, 60), (104, 91, 78)],
        "hair": [(35, 29, 29), (57, 42, 36), (83, 59, 47), (119, 81, 57)],
        "skin": [(106, 68, 49), (160, 104, 73), (198, 145, 106), (224, 177, 133)],
        "eye": (63, 49, 37), "eye_light": (119, 87, 53), "brow": (51, 37, 32),
        "nose": (156, 91, 69), "cheek": (180, 104, 82), "stubble": (77, 58, 49),
        "detail": (115, 53, 39), "detail_light": (164, 78, 50),
        "hair_accent": (140, 84, 56),
        "shoe": [(41, 34, 34), (75, 55, 45), (121, 84, 57)],
    },
    "merchant": {
        "coat": [(49, 34, 40), (88, 52, 47), (140, 82, 58), (197, 128, 77)],
        "sleeve": [(49, 34, 40), (88, 52, 47), (140, 82, 58), (197, 128, 77)],
        "pants": [(43, 39, 40), (70, 60, 55), (108, 82, 67)],
        "hair": [(48, 37, 36), (79, 57, 47), (117, 83, 61), (163, 124, 87)],
        "skin": [(137, 76, 53), (189, 111, 76), (224, 153, 106), (246, 187, 137)],
        "eye": (74, 48, 32), "eye_light": (142, 91, 48), "brow": (73, 48, 37),
        "nose": (191, 110, 77), "cheek": (213, 122, 97), "stubble": (83, 56, 44),
        "detail": (168, 112, 58), "detail_light": (222, 169, 88),
        "hair_accent": (185, 146, 102),
        "shoe": [(56, 36, 34), (97, 57, 44), (150, 90, 57)],
    },
}

FILES = {
    "ilyra": "ilyra_lpc", "mara": "mara_lpc",
    "survivor": "survivor_lpc", "merchant": "merchant_lpc",
}
DISPLAY = {"ilyra": "KEEPER ILYRA", "mara": "SISTER MARA", "survivor": "SURVIVOR", "merchant": "TRADER"}


def fail(message: str) -> None:
    raise ValueError(message)


def cell_rect(col: int, row: int) -> tuple[int, int, int, int]:
    return col * CELL, row * CELL, (col + 1) * CELL, (row + 1) * CELL


def shade_for(rgb: tuple[int, int, int], palette: list[tuple[int, int, int]]) -> tuple[int, int, int]:
    order = {
        (75, 43, 19): 0, (112, 67, 37): 1, (117, 80, 45): 2, (154, 111, 55): 3,
        (204, 134, 101): 0, (228, 164, 124): 1, (249, 213, 186): 2,
        (250, 236, 231): 3, (255, 255, 255): 3,
    }
    return palette[order[rgb]]


def hair_zone(x: int, y: int, row: int, name: str) -> bool:
    center = {0: 64, 1: 64, 2: 63, 3: 64}[row]
    if row == 3:
        return 47 <= y <= 67
    if y <= 54:
        return True
    if row == 0:
        # Short bangs sit at the brow; the eyes remain visible below them.
        return y <= 57 and (x < center - 3 or x > center + 4)
    rear = x > center + 2 if row == 1 else x < center - 2
    return y <= 67 and rear


def apply_palette(cell: Image.Image, name: str, row: int) -> Image.Image:
    style = PALETTES[name]
    out = cell.copy()
    pixels = out.load()
    for y in range(CELL):
        for x in range(CELL):
            red, green, blue, alpha = pixels[x, y]
            if alpha == 0:
                continue
            rgb = (red, green, blue)
            if y <= 56 and hair_zone(x, y, row, name) and rgb in {(39, 25, 32), (153, 66, 60)}:
                shade = 0 if rgb == (39, 25, 32) else 2
                pixels[x, y] = (*style["hair"][shade], alpha)
                continue
            if name in ("ilyra", "mara") and row != 3 and 55 <= x <= 74 and 63 <= y <= 67 and rgb == (153, 66, 60):
                # Soften the source jaw's red edging under the cheeks.
                pixels[x, y] = (*style["skin"][1], alpha)
                continue
            if name in ("ilyra", "mara") and row != 3 and 58 <= x <= 69 and y == 68 and rgb == (43, 28, 29):
                pixels[x, y] = (*style["skin"][0], alpha)
                continue
            if name in ("ilyra", "mara") and 76 <= y <= 77 and 62 <= x <= 65 and rgb == (255, 255, 255):
                # Replace the inherited bright square buckle with a subdued
                # coat clasp so neither woman shares the hero's waist focal point.
                clasp = style.get("detail", style["coat"][1])
                pixels[x, y] = (*clasp, alpha)
                continue
            if rgb in EYES:
                pixels[x, y] = (*style["skin"][2], alpha)
                continue
            if rgb == (86, 134, 174):
                pixels[x, y] = (*style["skin"][1], alpha)
                continue
            if rgb == (42, 60, 73):
                pixels[x, y] = (*style["skin"][1], alpha)
                continue
            if y <= 68 and rgb in SKIN and hair_zone(x, y, row, name):
                if name == "mara" and ((row in (0, 3) and y <= 53) or (row in (1, 2) and y <= 52)):
                    pixels[x, y] = (*shade_for(rgb, style["veil"]), alpha)
                else:
                    pixels[x, y] = (*shade_for(rgb, style["hair"]), alpha)
                continue
            if 68 <= y <= 80 and abs(x - 64) >= 8 and rgb in SKIN:
                pixels[x, y] = (*shade_for(rgb, style["sleeve"]), alpha)
                continue
            if rgb in SKIN:
                shade = {204: 0, 228: 1, 249: 2, 250: 3, 255: 3}.get(red, 1)
                pixels[x, y] = (*style["skin"][shade], alpha)
                if y >= 88:
                    pixels[x, y] = (*style["shoe"][max(0, min(2, shade - 1))], alpha)
                continue
            if 67 <= y <= 90 and rgb in TUNIC:
                pixels[x, y] = (*shade_for(rgb, style["coat"]), alpha)
                continue
            if 82 <= y <= 87 and rgb in TROUSER:
                idx = {(229, 230, 199): 2, (196, 181, 159): 1, (149, 128, 128): 0}[rgb]
                pixels[x, y] = (*style["pants"][idx], alpha)

    draw = ImageDraw.Draw(out)
    if name == "ilyra":
        _ilyra_locks(draw, out, row, style)
        # The warm notebook sits inside the hip silhouette so it never changes
        # the approved LPC frame bounds.
        _book(draw, out, name, row, style)
        _collar_stitch(draw, style, row)
    elif name == "mara":
        # An ivory veil frames a visible auburn fringe and warm face.
        _veil_edge(draw, out, row, style)
        if row == 3:
            _veil_back(draw, out, style)
        _chest_sash(draw, out, row, style)
        _pouch(draw, out, row, style)
    elif name == "survivor":
        _scarf(draw, out, row, style)
        _bedroll(draw, out, row, style)
        _patch(draw, out, row, style)
    else:
        _merchant_cap(draw, out, row, style)
        _merchant_vest(draw, out, row, style)
        _pouch(draw, out, row, style)
        _mustache(draw, out, row, style)
    _face_features(draw, out, name, row, style)
    out.putalpha(cell.getchannel("A"))
    return out


def _inside(image: Image.Image, x: int, y: int) -> bool:
    return 0 <= x < CELL and 0 <= y < CELL and image.getpixel((x, y))[3] != 0


def _face_features(draw, image, name, row, style):
    if row == 3:
        return
    head_x = [x for y in range(48, 68) for x in range(CELL) if _inside(image, x, y)]
    center = round((min(head_x) + max(head_x)) / 2) if head_x else 64
    if row == 0:
        eye_a, eye_b = center - 5, center + 5
        brow_y = 59
        if name == "ilyra":
            # Quiet, narrow grey-brown eyes and one slightly raised brow.
            for ex in (center - 4, center + 4):
                draw.line([(ex - 1, 61), (ex, 61), (ex + 1, 62)], fill=(249, 230, 204), width=1)
                draw.point((ex, 62), fill=style["eye"])
            draw.line([(center - 7, 59), (center - 5, 58), (center - 3, 59)], fill=style["brow"], width=1)
            draw.line([(center + 3, 60), (center + 5, 59), (center + 7, 60)], fill=style["brow"], width=1)
            draw.line([(center - 1, 63), (center, 64)], fill=style["nose"], width=1)
            draw.point((center + 1, 64), fill=(244, 218, 188))
            draw.line([(center - 1, 66), (center + 1, 66)], fill=(170, 125, 112), width=1)
        elif name == "mara":
            # Rounder eyes and gently arched brows give Mara a softer face.
            for ex in (center - 5, center + 5):
                draw.point((ex - 1, 61), fill=(249, 234, 209))
                draw.point((ex, 61), fill=(249, 234, 209))
                draw.point((ex, 62), fill=style["eye_light"])
                draw.point((ex + 1, 62), fill=style["eye"])
            draw.line([(center - 7, 59), (center - 5, 58), (center - 3, 59)], fill=style["brow"], width=1)
            draw.line([(center + 3, 59), (center + 5, 58), (center + 7, 59)], fill=style["brow"], width=1)
            draw.point((center, 63), fill=style["nose"])
            draw.point((center + 1, 64), fill=(248, 215, 170))
            draw.line([(center - 1, 66), (center + 1, 66)], fill=(166, 99, 74), width=1)
            draw.point((center - 7, 65), fill=style["cheek"])
            draw.point((center + 7, 65), fill=style["cheek"])
        elif name == "survivor":
            # A narrower, low-set stare under a strong broken brow.
            for ex in (center - 4, center + 4):
                draw.line([(ex - 1, 62), (ex, 62), (ex + 1, 63)], fill=style["eye"], width=1)
            draw.line([(eye_a - 1, brow_y), (eye_a + 2, brow_y - 1)], fill=style["brow"], width=2)
            draw.line([(eye_b - 2, brow_y - 1), (eye_b + 1, brow_y)], fill=style["brow"], width=2)
            draw.line([(center - 1, 62), (center + 1, 64)], fill=style["nose"], width=2)
            for x, y in [(center - 7, 65), (center - 5, 66), (center - 3, 67),
                         (center + 4, 67), (center + 6, 66), (center + 8, 65)]:
                draw.point((x, y), fill=style["stubble"])
            draw.line([(eye_a - 4, 60), (eye_a - 2, 61)], fill=style["detail"], width=1)
            draw.point((center, 67), fill=(89, 57, 47))
        else:
            # Group the cheek and brow into readable planes. The short
            # moustache has one connected shape, clear of the eye whites.
            skin = style["skin"]
            draw.rectangle((center - 8, 58, center + 8, 65), fill=skin[2])
            draw.rectangle((center - 7, 64, center + 7, 66), fill=skin[1])
            for ex in (center - 5, center + 5):
                draw.line([(ex - 2, 59), (ex + 2, 59)], fill=style["brow"], width=1)
                draw.rectangle((ex - 1, 61, ex + 1, 62), fill=(250, 225, 193))
                draw.line([(ex, 61), (ex, 62)], fill=style["eye"], width=1)
            draw.point((center, 63), fill=skin[3])
            draw.line([(center - 3, 65), (center - 1, 64), (center + 1, 64), (center + 3, 65)],
                      fill=style["stubble"], width=1)
            draw.line([(center - 2, 67), (center + 2, 67)], fill=style["stubble"], width=1)
        return

    # Profile views keep one expressive eye, nose bridge and mouth visible.
    front = -1 if row == 1 else 1
    eye_x = center + (front * 2)
    nose_x = center + (front * 8)
    draw.line([(eye_x - 1, 59), (eye_x, 58), (eye_x + 2, 59)], fill=style["brow"], width=1)
    draw.point((eye_x, 61), fill=(249, 239, 220))
    draw.point((eye_x, 62), fill=style["eye"])
    draw.point((eye_x, 63), fill=(42, 33, 31))
    draw.point((nose_x, 63), fill=style["nose"])
    draw.point((nose_x + front, 64), fill=(249, 207, 164))
    if name == "ilyra":
        draw.point((center + front * 4, 66), fill=(170, 125, 112))
        draw.point((center - front * 7, 63), fill=style["stubble"])
    elif name == "mara":
        draw.line([(center + front * 3, 65), (center + front * 4, 65)], fill=(166, 99, 74), width=1)
        draw.point((center + front * 6, 65), fill=style["cheek"])
    elif name == "survivor":
        draw.line([(eye_x - 2, 58), (eye_x + 1, 57)], fill=style["brow"], width=2)
        for x, y in [(center + front * 4, 66), (center + front * 6, 67), (center + front * 8, 66)]:
            draw.point((x, y), fill=style["stubble"])
        draw.point((center - front * 5, 63), fill=style["stubble"])
    else:
        draw.line([(eye_x - 2, 58), (eye_x + 1, 57)], fill=style["brow"], width=2)
        draw.line([(nose_x - front * 1, 65), (nose_x + front * 2, 65)], fill=style["stubble"], width=2)
        for x, y in [(center + front * 3, 66), (center + front * 5, 67), (center + front * 7, 66)]:
            draw.point((x, y), fill=style["stubble"])


def _line(draw: ImageDraw.ImageDraw, image: Image.Image, points, color, width=1) -> None:
    # Mask every ornament to the approved LPC silhouette. Native alpha bounds,
    # ground contact, and frame geometry therefore remain byte-identical.
    mask = Image.new("L", (CELL, CELL), 0)
    ImageDraw.Draw(mask).line(points, fill=255, width=width)
    alpha = image.getchannel("A")
    mask = Image.eval(mask, lambda value: value)
    for y in range(CELL):
        for x in range(CELL):
            if mask.getpixel((x, y)) and alpha.getpixel((x, y)):
                draw.point((x, y), fill=color)


def _masked_polygon(draw: ImageDraw.ImageDraw, image: Image.Image, points, color) -> None:
    mask = Image.new("L", (CELL, CELL), 0)
    ImageDraw.Draw(mask).polygon(points, fill=255)
    alpha = image.getchannel("A")
    for y in range(CELL):
        for x in range(CELL):
            if mask.getpixel((x, y)) and alpha.getpixel((x, y)):
                draw.point((x, y), fill=color)


def _ilyra_locks(draw, image, row, style):
    dark, shadow, silver, light = style["hair"]
    if row == 0:
        # A broad pearl cap follows the source hair shape, swept off-center into
        # one cheek-framing curtain and one short tucked temple.
        _masked_polygon(draw, image,
            [(54, 54), (54, 50), (58, 47), (63, 45), (68, 47), (73, 51),
             (74, 54), (70, 57), (67, 54), (63, 53), (60, 55), (57, 57)], shadow)
        _masked_polygon(draw, image,
            [(57, 51), (59, 48), (63, 47), (67, 49), (64, 50), (61, 52)], light)
        _masked_polygon(draw, image,
            [(61, 52), (64, 50), (68, 51), (71, 54), (67, 53), (64, 54)], silver)
        _line(draw, image, [(62, 47), (65, 48), (68, 50)], (151, 156, 155), 2)
        _masked_polygon(draw, image,
            [(54, 53), (57, 52), (58, 57), (57, 62), (58, 67), (60, 71),
             (61, 75), (59, 77), (57, 73), (55, 67), (54, 61)], silver)
        _line(draw, image, [(55, 54), (55, 61), (56, 67), (58, 72), (59, 76)], light, 2)
        _line(draw, image, [(57, 55), (57, 61), (58, 67), (59, 71)], (197, 201, 195), 1)
        _line(draw, image, [(70, 54), (72, 57), (71, 61), (72, 64)], shadow, 2)
    elif row in (1, 2):
        side = 1 if row == 1 else -1
        x = 64 + side * 8
        _line(draw, image, [(x, 50), (x + side, 56), (x + side, 64),
                            (x + side * 2, 72), (x + side, 80)], dark, 4)
        _line(draw, image, [(x - side, 53), (x, 60), (x, 68), (x + side, 74)], silver, 2)
        _line(draw, image, [(x, 56), (x + side, 63), (x + side, 70)], light, 1)
    else:
        # Long silver hair joins into a small gathered braid down to the shoulder blades.
        draw.polygon([(54, 54), (57, 48), (63, 46), (70, 49), (75, 55),
                      (74, 66), (71, 73), (66, 77), (59, 73), (55, 66)], fill=shadow)
        _line(draw, image, [(55, 54), (58, 51), (62, 50), (68, 52), (72, 57)], silver, 3)
        _line(draw, image, [(56, 58), (58, 65), (61, 71), (62, 73)], dark, 3)
        _line(draw, image, [(57, 57), (59, 63), (62, 69)], light, 1)
        _line(draw, image, [(71, 57), (70, 64), (67, 70)], dark, 3)
        _line(draw, image, [(69, 57), (68, 63), (66, 68)], silver, 2)
        # A broad, unmistakable woven plait is centered over the upper back.
        _line(draw, image, [(61, 69), (67, 83)], dark, 5)
        for braid_y in (69, 72, 75, 78, 81):
            _line(draw, image, [(61, braid_y), (66, braid_y + 2)], silver, 2)
            _line(draw, image, [(66, braid_y), (61, braid_y + 2)], light if braid_y % 2 else shadow, 1)


def _book(draw, image, name, row, style) -> None:
    x = 72 if row in (0, 3) else 67 if row == 1 else 57
    y = 83
    for yy, xx0, xx1, color in [
        (y, x, x + 4, (43, 33, 31)), (y + 1, x - 1, x + 4, style["detail"]),
        (y + 2, x - 1, x + 4, style["detail_light"]), (y + 3, x - 1, x + 4, style["detail"]),
        (y + 4, x, x + 4, (67, 44, 31)), (y + 2, x, x + 1, (235, 218, 177)),
    ]:
        for xx in range(xx0, xx1):
            if _inside(image, xx, yy): draw.point((xx, yy), fill=color)


def _collar_stitch(draw, style, row):
    if row in (0, 3):
        draw.line([(59, 68), (63, 71), (68, 68)], fill=(46, 60, 64), width=2)
        draw.point((64, 69), fill=style["detail_light"])
    else:
        draw.line([(61, 68), (65, 72)], fill=(46, 60, 64), width=1)


def _veil_edge(draw, image, row, style):
    if row == 0:
        for pts in [[(55, 54), (54, 60), (57, 66)], [(73, 54), (75, 60), (72, 66)]]:
            _line(draw, image, pts, style["veil"][0], 3)
        draw.line([(56, 53), (59, 50), (66, 50), (71, 53)], fill=style["veil"][3], width=2)
        draw.line([(60, 54), (63, 56), (67, 54)], fill=style["hair"][2], width=2)
        draw.point((56, 57), fill=style["veil"][3])
    elif row in (1, 2):
        back_x = 71 if row == 1 else 56
        _line(draw, image, [(back_x, 51), (back_x + (1 if row == 1 else -1), 59),
                            (back_x, 66), (back_x - (1 if row == 1 else -1), 70)], style["veil"][1], 2)
        draw.point((back_x, 52), fill=style["veil"][3])
    else:
        _line(draw, image, [(56, 54), (59, 51), (68, 51), (72, 54)], style["veil"][2], 3)
        _line(draw, image, [(56, 58), (57, 66), (63, 69)], style["veil"][0], 2)
        _line(draw, image, [(72, 58), (71, 66), (65, 69)], style["veil"][0], 2)


def _veil_back(draw, image, style):
    # Full cream back veil falls from the crown to the shoulder blades, with
    # two shaded folds. Keeping it inside alpha preserves hero silhouette pixels.
    draw.polygon([(56, 53), (57, 49), (61, 47), (69, 48), (74, 53),
                  (75, 64), (73, 72), (70, 80), (66, 83), (59, 81),
                  (55, 75), (53, 65)], fill=style["veil"][2])
    _line(draw, image, [(57, 53), (59, 59), (58, 67), (61, 75), (60, 80)], style["veil"][3], 2)
    _line(draw, image, [(70, 54), (69, 61), (72, 68), (69, 77), (67, 81)], style["veil"][0], 2)
    _line(draw, image, [(63, 54), (64, 61), (62, 68), (65, 76), (64, 81)], style["veil"][1], 1)
    draw.point((59, 55), fill=style["veil"][3])
    draw.point((68, 58), fill=style["veil"][1])


def _chest_sash(draw, image, row, style):
    if row in (0, 3):
        _line(draw, image, [(58, 71), (61, 76), (64, 82), (68, 87)], style["detail"], 3)
        _line(draw, image, [(59, 71), (62, 76), (65, 82), (69, 87)], style["detail_light"], 1)
        draw.point((64, 78), fill=(238, 219, 187))
    else:
        draw.line([(64, 72), (66, 78), (64, 84)], fill=style["detail"], width=2)


def _pouch(draw, image, row, style):
    x = 70 if row in (0, 3) else 67 if row == 1 else 57
    for yy, xx0, xx1, color in [
        (84, x, x + 4, (43, 31, 28)), (85, x - 1, x + 4, style["detail"]),
        (86, x - 1, x + 4, style["detail_light"]), (87, x - 1, x + 4, style["detail"]),
        (88, x, x + 3, (72, 48, 37)),
    ]:
        for xx in range(xx0, xx1):
            if _inside(image, xx, yy): draw.point((xx, yy), fill=color)


def _scarf(draw, image, row, style):
    if row in (0, 3):
        _line(draw, image, [(55, 66), (60, 70), (68, 70), (73, 66)], style["detail"], 4)
        _line(draw, image, [(57, 67), (62, 71), (69, 70)], style["detail_light"], 1)
        _line(draw, image, [(68, 70), (72, 74), (71, 78)], style["detail"], 2)
    else:
        _line(draw, image, [(58, 67), (63, 70), (68, 69)], style["detail"], 3)
        _line(draw, image, [(68, 69), (72, 74)], style["detail_light"], 1)


def _bedroll(draw, image, row, style):
    if row == 0:
        _line(draw, image, [(72, 68), (76, 71), (77, 79), (73, 83)], (37, 32, 31), 3)
        _line(draw, image, [(73, 70), (76, 73), (75, 79)], (143, 102, 69), 2)
        draw.point((75, 73), fill=(190, 163, 119))
    elif row == 1:
        _line(draw, image, [(68, 68), (72, 71), (73, 78), (70, 82)], (37, 32, 31), 3)
        _line(draw, image, [(69, 70), (72, 75), (71, 79)], (143, 102, 69), 2)
    elif row == 2:
        _line(draw, image, [(56, 68), (53, 72), (54, 79), (58, 82)], (37, 32, 31), 3)
        _line(draw, image, [(56, 70), (54, 75), (56, 79)], (143, 102, 69), 2)
    else:
        _line(draw, image, [(53, 68), (57, 66), (70, 67), (76, 71), (74, 79)], (37, 32, 31), 3)
        _line(draw, image, [(55, 69), (61, 68), (68, 70), (73, 73)], (143, 102, 69), 2)


def _patch(draw, image, row, style):
    # Small, neatly darned rectangle on the survivor's upper sleeve.
    x = 52 if row in (0, 3) else 58 if row == 1 else 69
    for yy in range(76, 80):
        for xx in range(x, x + 4):
            if _inside(image, xx, yy):
                draw.point((xx, yy), fill=style["coat"][2 if (xx + yy) % 3 else 1])
    _line(draw, image, [(x, 76), (x + 3, 79)], (151, 123, 92), 1)


def _merchant_cap(draw, image, row, style):
    if row == 0:
        _line(draw, image, [(54, 52), (57, 47), (64, 45), (71, 48), (75, 53)], (41, 31, 34), 3)
        _line(draw, image, [(56, 51), (61, 47), (68, 48), (73, 52)], (55, 78, 67), 3)
        _line(draw, image, [(55, 54), (64, 55), (74, 53)], (177, 130, 75), 1)
    elif row == 1:
        _line(draw, image, [(60, 51), (64, 47), (70, 49), (73, 53)], (41, 31, 34), 3)
        draw.point((70, 49), fill=(185, 146, 102))
    elif row == 2:
        _line(draw, image, [(55, 53), (58, 48), (64, 47), (70, 50)], (41, 31, 34), 3)
        draw.point((57, 50), fill=(185, 146, 102))
    else:
        _line(draw, image, [(53, 53), (56, 48), (64, 46), (72, 49), (76, 53)], (41, 31, 34), 3)
        _line(draw, image, [(56, 52), (63, 49), (71, 51)], (55, 78, 67), 3)


def _merchant_vest(draw, image, row, style):
    if row in (0, 3):
        _line(draw, image, [(59, 69), (62, 74), (63, 81), (61, 88)], (44, 35, 38), 2)
        _line(draw, image, [(68, 69), (66, 76), (67, 85), (70, 88)], (182, 137, 78), 2)
        draw.rectangle((63, 76, 65, 79), fill=(210, 166, 93))
    else:
        _line(draw, image, [(62, 70), (65, 77), (64, 87)], (182, 137, 78), 2)


def _mustache(draw, image, row, style):
    if row == 0:
        draw.line([(60, 63), (62, 64), (64, 63), (66, 64), (68, 63)], fill=(61, 42, 34), width=2)
    elif row in (1, 2):
        x = 59 if row == 1 else 68
        draw.line([(x, 63), (x + (1 if row == 1 else -1), 64)], fill=(61, 42, 34), width=1)


def dress_atlas(source: Image.Image, name: str) -> Image.Image:
    if source.height != CELL * ROWS or source.width % CELL:
        fail(f"{name}: unexpected LPC sheet dimensions {source.size}")
    result = Image.new("RGBA", source.size, (0, 0, 0, 0))
    for row in range(ROWS):
        for col in range(source.width // CELL):
            original = source.crop(cell_rect(col, row))
            edited = apply_palette(original, name, row)
            if edited.getchannel("A").tobytes() != original.getchannel("A").tobytes():
                fail(f"{name}: costume changed the hero silhouette at row={row} col={col}")
            result.alpha_composite(edited, (col * CELL, row * CELL))
    return result


def build_all() -> dict[str, tuple[Image.Image, Image.Image]]:
    idle = Image.open(IDLE_SOURCE).convert("RGBA")
    walk = Image.open(WALK_SOURCE).convert("RGBA")
    result = {}
    for name in FILES:
        idle_sheet = dress_atlas(idle, name)
        for row in range(ROWS):
            idle_sheet.paste(inhale(idle_sheet.crop(cell_rect(0, row))), (CELL, row * CELL))
        result[name] = idle_sheet, dress_atlas(walk, name)
    return result


def build_contact(atlases: dict[str, tuple[Image.Image, Image.Image]]) -> Image.Image:
    scale, gap, label_h = 2, 12, 28
    keys = ["ilyra", "mara", "survivor", "merchant"]
    panel_w, panel_h = 11 * CELL * scale, ROWS * CELL * scale
    image = Image.new("RGBA", (gap + len(keys) * (panel_w + gap), label_h + panel_h + gap), (26, 24, 26, 255))
    draw = ImageDraw.Draw(image)
    for i, name in enumerate(keys):
        x = gap + i * (panel_w + gap)
        draw.text((x, 8), f"{DISPLAY[name]} · LPC LOCKED CELLS", fill=(239, 226, 190, 255))
        idle, walk = atlases[name]
        for row in range(ROWS):
            for col in range(11):
                sheet = idle if col < 2 else walk
                source_col = col if col < 2 else col - 2
                frame = sheet.crop(cell_rect(source_col, row)).resize((CELL * scale, CELL * scale), Image.Resampling.NEAREST)
                image.alpha_composite(frame, (x + col * CELL * scale, label_h + row * CELL * scale))
    return image


def build_face_contact(atlases: dict[str, tuple[Image.Image, Image.Image]]) -> Image.Image:
    """Small 2× comparison: hero plus each NPC, rows down/left/right/up."""
    scale, gap, label_h = 2, 10, 24
    keys = ["hero", "ilyra", "mara", "survivor", "merchant"]
    width = gap + len(keys) * (CELL * scale + gap)
    height = label_h + ROWS * CELL * scale + gap
    image = Image.new("RGBA", (width, height), (26, 24, 26, 255))
    draw = ImageDraw.Draw(image)
    base = Image.open(IDLE_SOURCE).convert("RGBA")
    for i, name in enumerate(keys):
        x = gap + i * (CELL * scale + gap)
        draw.text((x, 6), "APPROVED HERO" if name == "hero" else DISPLAY[name], fill=(239, 226, 190, 255))
        sheet = base if name == "hero" else atlases[name][0]
        for row in range(ROWS):
            cell = sheet.crop(cell_rect(0, row)).resize((CELL * scale, CELL * scale), Image.Resampling.NEAREST)
            image.alpha_composite(cell, (x, label_h + row * CELL * scale))
    return image


def check(atlases: dict[str, tuple[Image.Image, Image.Image]]) -> None:
    for name, (idle, walk) in atlases.items():
        for suffix, expected, source_path in (("idle", idle, IDLE_SOURCE), ("walk", walk, WALK_SOURCE)):
            output = RUNTIME / f"{FILES[name]}_{suffix}.png"
            if not output.is_file(): fail(f"missing {output}")
            actual = Image.open(output).convert("RGBA")
            if actual.size != expected.size or actual.tobytes() != expected.tobytes():
                fail(f"{output.name} differs from deterministic rebuild")
            original = Image.open(source_path).convert("RGBA")
            for row in range(ROWS):
                for col in range(expected.width // CELL):
                    source_pose = original.crop(cell_rect(col, row))
                    if suffix == "idle" and col == 1:
                        source_pose = inhale(original.crop(cell_rect(0, row)))
                    if actual.crop(cell_rect(col, row)).getchannel("A").tobytes() != source_pose.getchannel("A").tobytes():
                        fail(f"{output.name}: LPC silhouette mismatch at row={row}, frame={col}")
        if idle.size != (2 * CELL, ROWS * CELL) or walk.size != (9 * CELL, ROWS * CELL):
            fail(f"{name}: idle/walk cell count drift")
    contact = build_contact(atlases)
    if not PREVIEW.is_file() or Image.open(PREVIEW).convert("RGBA").tobytes() != contact.tobytes():
        fail("lpc_humans_contact.png missing or stale")
    faces = build_face_contact(atlases)
    if not FACE_PREVIEW.is_file() or Image.open(FACE_PREVIEW).convert("RGBA").tobytes() != faces.tobytes():
        fail("lpc_human_faces_contact.png missing or stale")
    print("Human NPC LPC check passed: 4 cast sheets, 128px LPC cells, planted feet, 2 idle + 9 walk frames.")


def pack(atlases: dict[str, tuple[Image.Image, Image.Image]]) -> None:
    RUNTIME.mkdir(parents=True, exist_ok=True)
    for name, (idle, walk) in atlases.items():
        idle.save(RUNTIME / f"{FILES[name]}_idle.png", optimize=True)
        walk.save(RUNTIME / f"{FILES[name]}_walk.png", optimize=True)
    build_contact(atlases).save(PREVIEW, optimize=True)
    build_face_contact(atlases).save(FACE_PREVIEW, optimize=True)
    check(atlases)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    try:
        atlases = build_all()
        if args.check: check(atlases)
        else: pack(atlases)
    except (OSError, ValueError) as error:
        print(f"human art error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
