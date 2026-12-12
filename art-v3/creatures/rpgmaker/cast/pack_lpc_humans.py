#!/usr/bin/env python3
"""Dress the approved LPC body, retaining its walk poses and foot anchor."""
from __future__ import annotations

import argparse
import csv
import hashlib
from pathlib import Path
import sys

from PIL import Image, ImageDraw
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
ART = ROOT / "godot/Assets/Art"
RUNTIME = ART / "CharactersRpgMaker"
IDLE_SOURCE = ART / "SwordReference/lpc_idle.png"
PREVIEW = HERE / "lpc_humans_contact.png"
FACE_PREVIEW = HERE / "lpc_human_faces_contact.png"
SLEEP_PREVIEW = HERE / "lpc_human_sleep_contact.png"
SLEEP_FILES = {"ilyra": "ilyra_lpc_sleep.png", "mara": "mara_lpc_sleep.png"}
CELL = 128
ROWS = 4
FILES = {
    "ilyra": "ilyra_lpc", "mara": "mara_lpc",
    "survivor": "survivor_lpc", "merchant": "merchant_lpc",
}
DISPLAY = {"ilyra": "KEEPER ILYRA", "mara": "SISTER MARA", "survivor": "SURVIVOR", "merchant": "TRADER"}

# Exact ULPC wardrobe layers, composed in native 64px cels. The output uses
# 128px cells for the live NPC renderer, so each source cel sits at +32,+32;
# art pixels are never enlarged or filtered. Paths point at the pinned source
# set whose per-file authors/license/hash ledger lives beside the workshop.
WORKSHOP_SOURCE = ROOT / "art-v3/third-party/lpc-workshop/source"
WORKSHOP_LEDGER = ROOT / "art-v3/third-party/lpc-workshop/SELECTED_CREDITS.csv"
NAMED_LEDGER = HERE / "NPC_NAMED_LAYERS.csv"
SOURCE_ROWS = (2, 1, 3, 0)  # LPC order Up, Left, Down, Right -> game Down, Left, Right, Up.
NAMED_LAYERS = {
    "ilyra": [
        (5, "cape/tattered/bg", "ilyra_cloak"),
        (10, "body/bodies/female", "skin_ilyra"),
        (20, "legs/pants/thin", "pants_ilyra"),
        (25, "feet/boots/basic/thin", "boots_ilyra"),
        (35, "torso/clothes/longsleeve/longsleeve/female", "coat_ilyra"),
        (38, "torso/aprons/overalls/female", "overalls_ilyra"),
        (120, "hair/curly_short/adult", "hair_ilyra"),
        (100, "head/heads/human/female", "skin_ilyra"),
    ],
    "mara": [
        (5, "cape/tattered/bg", "cape_mara"),
        (10, "body/bodies/female", "skin_mara"),
        (20, "legs/pants/thin", "pants_mara"),
        (25, "feet/boots/basic/thin", "boots_mara"),
        (35, "torso/clothes/longsleeve/longsleeve/female", "linen_mara"),
        (120, "hair/curly_short/adult", "hair_mara"),
        (100, "head/heads/human/female", "skin_mara"),
        (110, "cape/tattered/fg", "cape_mara"),
    ],
    "survivor": [
        (5, "cape/tattered/bg", "cape_survivor"),
        (10, "body/bodies/male", "skin_survivor"),
        (20, "legs/pants/male", "pants_survivor"),
        (25, "feet/boots/basic/male", "boots_survivor"),
        (35, "torso/clothes/longsleeve/longsleeve/male", "coat_survivor"),
        (100, "head/heads/human/male", "skin_survivor"),
        (120, "hair/curly_short/adult", "hair_survivor"),
        (110, "cape/tattered/fg", "cape_survivor"),
    ],
    "merchant": [
        (10, "body/bodies/male", "skin_merchant"),
        (20, "legs/pants/male", "pants_merchant"),
        (25, "feet/boots/basic/male", "boots_merchant"),
        (35, "torso/clothes/longsleeve/longsleeve/male", "coat_merchant"),
        (38, "torso/aprons/overalls/male", "overalls_merchant"),
        (100, "head/heads/human/male", "skin_merchant"),
        (105, "beards/beard/trimmed", "hair_merchant"),
        (120, "hat/cloth/leather_cap/adult", "hat_merchant"),
    ],
}
_CLOTH = ("281820", "4d4a5d", "958080", "c4b59f", "e5e6c7", "ffffff")
_HAIR = ("260d14", "6a1108", "a42600", "bf4000", "e55600", "ff8a00")
_SKIN = ("cc8665", "e4a47c", "f9d5ba", "faece7")
_CURL_EXTRA = {"331313": 0, "442725": 1, "552b15": 2, "633a20": 3, "794117": 4, "72513c": 4}
_COLOR_SETS = {
    "hair_ilyra": ("34363c", "60666d", "8b949b", "b1bcc0", "e0e0dc", "faf1dc"),
    "hair_mara": ("241b20", "48252b", "733536", "a44b37", "d0784f", "ecac71"),
    "hair_survivor": ("211a1c", "352321", "573529", "784a31", "a66c40", "d29b56"),
    "hair_merchant": ("231b1a", "3c2420", "61352b", "884833", "bd744b", "e4aa6b"),
    "coat_ilyra": ("15272b", "21413f", "3a625d", "5f8179", "9bb0a7", "dfe1d1"),
    "overalls_ilyra": ("09131d", "0b1f25", "0b2b28", "134507", "1b5502", "d8ddd6"),
    "cape_ilyra": ("1c302d", "2c4943", "4a6a60", "779187", "b3c2b3", "e9e6d5"),
    "linen_mara": ("282323", "56464a", "867a70", "bbaa91", "e5dcc6", "fff2d8"),
    "cape_mara": ("202b29", "325447", "52735d", "859c78", "c0cfaa", "f2edd7"),
    "coat_survivor": ("171d26", "222e41", "31445d", "425a75", "667e94", "99a4a6"),
    "cape_survivor": ("1b2029", "26354a", "354d67", "536983", "8393a1", "c0c5bd"),
    "coat_merchant": ("2a1b1c", "4b3029", "7a4a37", "aa7048", "d39b63", "f1d09a"),
    "pants_ilyra": ("281820", "3c3431", "544a43", "766354", "a08769", "c8ad8a"),
    "boots_ilyra": ("281820", "2c3032", "454a4c", "686f70", "969b98", "c6c9bf"),
    "pants_mara": ("281820", "293b35", "3d5748", "5f795f", "8da078", "c4c9a7"),
    "boots_mara": ("281820", "263c35", "3b5747", "59745a", "82976e", "b3ba91"),
    "pants_survivor": ("281820", "332a29", "51423a", "715a48", "9a7a5a", "c1a17a"),
    "boots_survivor": ("281820", "2d2625", "49403a", "665649", "8b745e", "b09a79"),
    "pants_merchant": ("281820", "392927", "604233", "846047", "ad8058", "d2a775"),
    "boots_merchant": ("281820", "3a2925", "5b3e31", "7b553e", "a57754", "d0a06b"),
}
_OVERALL_FEMALE = {
    "09131d": "283642", "0b1f25": "344957", "0b2b28": "506b7b",
    "134507": "77909a", "1b5502": "adbdc1",
}
_OVERALL_MALE = {
    "11150b": "281c19", "2e403a": "4d3329", "315b49": "825136",
    "557e85": "b77a4c", "79979d": "e0b17c", "0b2b28": "382620",
}
_HAT_MERCHANT = {
    "180716": "17241b", "20102b": "30432b", "281e41": "49603b",
    "322d6a": "748055", "3c49ad": "a5a177", "466ac9": "cdbb87",
}
_SKIN_CAST = {
    "skin_ilyra": ("785d51", "b08b75", "d7b99f", "f5e7d0"),
    "skin_mara": ("704734", "a36c4e", "d29b75", "f1c59d"),
    "skin_survivor": ("55392d", "86583f", "b87f5c", "e1b18a"),
    "skin_merchant": ("704b3c", "a06b50", "cd9570", "f0c5a0"),
}


def fail(message: str) -> None:
    raise ValueError(message)


def cell_rect(col: int, row: int) -> tuple[int, int, int, int]:
    return col * CELL, row * CELL, (col + 1) * CELL, (row + 1) * CELL


def _layer_source(path: str, motion: str) -> Path:
    if path == "hat/cloth/leather_cap/adult":
        return WORKSHOP_SOURCE / path / motion / "navy.png"
    if path == "torso/aprons/overalls/female":
        return WORKSHOP_SOURCE / path / motion / "forest.png"
    if path == "torso/aprons/overalls/male":
        return WORKSHOP_SOURCE / path / motion / "bluegray.png"
    return WORKSHOP_SOURCE / path / f"{motion}.png"


def _recolor_native_layer(image: Image.Image, path: str, palette: str) -> Image.Image:
    """Apply clean LPC palette variants without changing any source pixels."""
    color_set = _COLOR_SETS.get(palette)
    if color_set and (path.startswith("hair/") or path.startswith("beards/")):
        mapping = dict(zip(_HAIR, color_set))
        mapping.update({source: color_set[index] for source, index in _CURL_EXTRA.items()})
    elif color_set and path.startswith(("torso/clothes/", "legs/", "feet/boots/")):
        mapping = dict(zip(_CLOTH, color_set))
    elif color_set and path.startswith("cape/"):
        mapping = dict(zip(_CLOTH, color_set))
    elif palette in _SKIN_CAST:
        mapping = dict(zip(_SKIN, _SKIN_CAST[palette]))
    elif palette == "overalls_ilyra":
        mapping = _OVERALL_FEMALE
    elif palette == "overalls_merchant":
        mapping = _OVERALL_MALE
    elif palette == "hat_merchant":
        mapping = _HAT_MERCHANT
    else:
        return image
    replacements = {tuple(bytes.fromhex(source)): tuple(bytes.fromhex(target)) for source, target in mapping.items()}
    pixels = bytearray(image.tobytes())
    for index in range(0, len(pixels), 4):
        if pixels[index + 3]:
            replacement = replacements.get(tuple(pixels[index:index + 3]))
            if replacement:
                pixels[index:index + 3] = bytes(replacement)
    return Image.frombytes("RGBA", image.size, bytes(pixels))


def _source_layer_cell(path: str, palette: str, motion: str, frame: int, source_row: int) -> Image.Image:
    source = _layer_source(path, motion)
    if not source.is_file():
        fail(f"Missing pinned LPC layer {source}")
    with Image.open(source) as image:
        layer = image.convert("RGBA")
    cell = layer.height // ROWS
    if cell != 64 or layer.height != cell * ROWS or layer.width % cell:
        fail(f"Expected native 64px ULPC cels in {source}: {layer.size}")
    if frame >= layer.width // cell:
        fail(f"Not enough source cels in {source} for frame {frame}")
    layer = _recolor_native_layer(layer, path, palette)
    x, y = frame * cell, source_row * cell
    return layer.crop((x, y, x + cell, y + cell))


def _put_if_opaque(draw: ImageDraw.ImageDraw, image: Image.Image, x: int, y: int, color) -> None:
    if 0 <= x < CELL and 0 <= y < CELL and image.getpixel((x, y))[3]:
        draw.point((x, y), fill=color)


def _decorate_named(cell: Image.Image, name: str, row: int) -> Image.Image:
    """Small cast-specific fittings, drawn on native pixels over LPC layers."""
    draw = ImageDraw.Draw(cell)
    if name == "ilyra":
        _ilyra_flowing_hair(draw, cell, row)
        # Field journal: oxblood binding, cream page edge and brass clasp.
        x = 72 if row in (0, 3) else (68 if row == 1 else 56)
        for dx, dy, color in ((0, 0, (48, 35, 33)), (1, 1, (126, 75, 48)),
                              (2, 2, (182, 124, 68)), (1, 3, (141, 92, 51)),
                              (3, 2, (231, 205, 153)), (2, 4, (85, 56, 41))):
            _put_if_opaque(draw, cell, x + dx, 82 + dy, color)
        _put_if_opaque(draw, cell, x + 2, 84, (246, 222, 171))
    elif name == "mara":
        if row == 0:
            _mara_veil(draw, cell)
            # A clear gold sun-cross brooch at the throat.
            for point in ((64, 76), (64, 77), (64, 78), (63, 77), (65, 77)):
                _put_if_opaque(draw, cell, *point, (226, 188, 100))
        elif row in (1, 2):
            _mara_profile_veil(draw, cell, row)
        else:
            _mara_back_veil(draw, cell)
            # Two tidy, brighter folds sit over the mantle's base shade.
            for x, y, color in ((57, 51, (240, 231, 207)), (59, 54, (252, 245, 226)),
                                (58, 58, (225, 216, 196)), (60, 62, (245, 236, 215)),
                                (61, 67, (224, 216, 198)), (70, 52, (238, 229, 207)),
                                (69, 57, (253, 245, 226)), (68, 62, (222, 214, 195)),
                                (67, 67, (244, 235, 214))):
                _put_if_opaque(draw, cell, x, y, color)
    elif name == "survivor":
        if row in (0, 3):
            # Rust scarf, twin pack straps and a tied roll read as travel gear.
            for x, y, color in ((58, 68, (113, 48, 39)), (60, 69, (155, 67, 48)),
                                (62, 70, (177, 84, 57)), (65, 70, (155, 67, 48)),
                                (68, 69, (113, 48, 39))):
                _put_if_opaque(draw, cell, x, y, color)
            for y in (74, 77, 80, 83):
                _put_if_opaque(draw, cell, 58, y, (66, 49, 43))
                _put_if_opaque(draw, cell, 70, y, (66, 49, 43))
            for x in range(59, 70):
                _put_if_opaque(draw, cell, x, 69, (128, 54, 43))
                _put_if_opaque(draw, cell, x, 70, (159, 68, 49))
            for x in (60, 65, 69):
                _put_if_opaque(draw, cell, x, 69, (197, 105, 72))
            _put_if_opaque(draw, cell, 64, 80, (199, 153, 88))
        elif row in (1, 2):
            toward = -1 if row == 1 else 1
            _put_if_opaque(draw, cell, 64 + toward * 3, 69, (160, 69, 49))
            for y in (75, 78, 81):
                _put_if_opaque(draw, cell, 64 - toward * 5, y, (63, 48, 42))
        else:
            # The roll is deliberately separate from the cape's broad back.
            for x, y, color in ((58, 72, (91, 65, 51)), (60, 71, (148, 103, 68)),
                                (63, 71, (178, 129, 79)), (66, 72, (133, 91, 61)),
                                (68, 74, (77, 58, 48))):
                _put_if_opaque(draw, cell, x, y, color)
    else:
        # Neat merchant waistcoat seams and bright coin-purse clasp.
        if row in (0, 3):
            for y in (74, 77, 80, 83):
                _put_if_opaque(draw, cell, 63, y, (241, 191, 104))
                _put_if_opaque(draw, cell, 66, y, (101, 59, 42))
            purse_x = 72
        else:
            purse_x = 68 if row == 1 else 56
        for x, y, color in ((purse_x, 84, (54, 36, 31)), (purse_x + 1, 85, (143, 88, 48)),
                            (purse_x + 2, 85, (206, 143, 69)), (purse_x + 1, 86, (166, 103, 55)),
                            (purse_x + 2, 86, (245, 196, 103))):
            _put_if_opaque(draw, cell, x, y, color)
    return cell


def _ilyra_flowing_hair(draw: ImageDraw.ImageDraw, image: Image.Image, row: int) -> None:
    """Silver hair combed into loose, shoulder-length waves over the LPC cut."""
    shadow, strand, shine = (54, 61, 66), (174, 185, 188), (240, 240, 226)
    if row == 0:
        for x, y, color in ((57, 53, shadow), (59, 52, strand), (61, 52, shine),
                            (63, 53, strand), (66, 53, shine), (68, 54, strand),
                            (55, 57, shadow), (56, 59, strand), (56, 62, shine),
                            (55, 65, strand), (56, 68, shine), (57, 71, shadow),
                            (58, 74, strand), (72, 57, strand), (73, 60, shine),
                            (72, 63, strand), (71, 66, shine), (70, 69, shadow),
                            (69, 72, strand)):
            _put_if_opaque(draw, image, x, y, color)
        _line(draw, image, [(55, 56), (54, 60), (54, 64), (56, 68), (58, 72), (60, 75)], shadow, 2)
        _line(draw, image, [(56, 58), (56, 62), (57, 66), (59, 70), (60, 73)], shine, 1)
        _line(draw, image, [(72, 57), (73, 61), (72, 65), (71, 69), (69, 73)], shadow, 2)
        _line(draw, image, [(71, 59), (71, 63), (70, 67), (68, 71)], strand, 1)
    elif row in (1, 2):
        back = 70 if row == 1 else 57
        for offset, color in ((0, shadow), (1, strand), (2, shine)):
            for y in (55, 59, 63, 67, 71, 75, 78):
                _put_if_opaque(draw, image, back + offset, y, color)
    else:
        # Locks sweep from a center part and fall in three tapered waves.
        for x, y, color in ((56, 51, shine), (59, 50, strand), (62, 51, shadow),
                            (66, 50, shine), (70, 52, strand), (57, 55, strand),
                            (60, 57, shine), (64, 56, strand), (69, 57, shadow),
                            (57, 61, shadow), (59, 63, strand), (62, 65, shine),
                            (66, 65, strand), (70, 63, shadow), (56, 69, strand),
                            (58, 72, shadow), (60, 75, strand), (64, 74, shine),
                            (68, 75, shadow), (71, 70, shine), (72, 67, strand),
                            (61, 78, strand), (65, 77, shine), (69, 79, shadow)):
            _put_if_opaque(draw, image, x, y, color)
        _line(draw, image, [(55, 52), (54, 56), (55, 60), (57, 64), (58, 69), (60, 73), (62, 78)], shadow, 2)
        _line(draw, image, [(57, 53), (56, 58), (58, 63), (60, 67), (61, 72), (64, 76)], shine, 1)
        _line(draw, image, [(71, 52), (73, 56), (72, 61), (70, 65), (69, 70), (67, 75)], shadow, 2)
        _line(draw, image, [(69, 55), (70, 59), (68, 64), (67, 69), (65, 74)], strand, 1)


def _mara_veil(draw: ImageDraw.ImageDraw, image: Image.Image) -> None:
    """Ivory veil covers the crown, leaving a short auburn fringe visible."""
    points = [(56, 54), (56, 51), (58, 49), (60, 48), (64, 47), (68, 48),
              (71, 50), (73, 53), (72, 55), (69, 53), (66, 52), (62, 53), (59, 55)]
    mask = Image.new("L", (CELL, CELL), 0)
    ImageDraw.Draw(mask).polygon(points, fill=255)
    pixels, mask_pixels = image.load(), mask.load()
    for y in range(CELL):
        for x in range(CELL):
            if mask_pixels[x, y] and pixels[x, y][3]:
                pixels[x, y] = (240, 231, 207, pixels[x, y][3])
    for x, y, color in ((57, 52, (252, 245, 226)), (60, 49, (253, 247, 230)),
                        (64, 48, (255, 250, 237)), (69, 50, (235, 224, 201)),
                        (56, 55, (207, 199, 183)), (58, 55, (185, 104, 69)),
                        (61, 55, (161, 81, 55)), (67, 55, (176, 94, 64))):
        _put_if_opaque(draw, image, x, y, color)
    for x, y in ((55, 56), (56, 59), (57, 62), (71, 56), (72, 59), (71, 62)):
        _put_if_opaque(draw, image, x, y, (215, 207, 188))


def _mara_profile_veil(draw: ImageDraw.ImageDraw, image: Image.Image, row: int) -> None:
    mirror = lambda x: 127 - x if row == 2 else x
    # Crown edge follows the scalp instead of reading as a bright hair clip.
    points = [(57, 54), (58, 51), (61, 49), (65, 48), (69, 49),
              (72, 52), (71, 54), (68, 52), (64, 51), (60, 53)]
    mask = Image.new("L", (CELL, CELL), 0)
    ImageDraw.Draw(mask).polygon([(mirror(x), y) for x, y in points], fill=255)
    pixels, mask_pixels = image.load(), mask.load()
    for y in range(CELL):
        for x in range(CELL):
            if mask_pixels[x, y] and pixels[x, y][3]:
                pixels[x, y] = (240, 231, 207, pixels[x, y][3])
    rim = [(57, 54), (58, 51), (61, 49), (65, 48), (69, 49), (72, 52)]
    _line(draw, image, [(mirror(x), y) for x, y in rim], (184, 174, 153), 1)
    # A slim mantle edge turns behind the ear and follows the neck. The fringe
    # stays auburn at the forehead so both profiles retain Mara's identity.
    tail = [(72, 53), (73, 56), (73, 60), (72, 63), (71, 66), (70, 68)]
    _line(draw, image, [(mirror(x), y) for x, y in tail], (240, 231, 207), 1)
    _line(draw, image, [(mirror(x), y) for x, y in [(73, 57), (72, 61), (71, 65)]], (214, 205, 186), 1)
    for x, y, color in ((58, 54, (185, 104, 69)), (60, 55, (161, 81, 55)),
                        (62, 55, (185, 104, 69)), (64, 54, (161, 81, 55))):
        _put_if_opaque(draw, image, mirror(x), y, color)


def _mara_back_veil(draw: ImageDraw.ImageDraw, image: Image.Image) -> None:
    points = [(56, 49), (60, 47), (68, 48), (73, 52), (75, 60),
              (73, 67), (69, 72), (59, 72), (55, 66), (53, 58)]
    mask = Image.new("L", (CELL, CELL), 0)
    ImageDraw.Draw(mask).polygon(points, fill=255)
    pixels, mask_pixels = image.load(), mask.load()
    for y in range(CELL):
        for x in range(CELL):
            if mask_pixels[x, y] and pixels[x, y][3]:
                pixels[x, y] = (226, 220, 202, pixels[x, y][3])
    for x, y, color in ((57, 52, (252, 245, 226)), (58, 57, (242, 234, 213)),
                        (59, 62, (253, 247, 230)), (60, 67, (216, 207, 188)),
                        (63, 70, (244, 236, 215)), (69, 55, (213, 204, 185)),
                        (68, 60, (251, 244, 225)), (67, 65, (217, 208, 189)),
                        (66, 70, (250, 243, 224))):
        _put_if_opaque(draw, image, x, y, color)
    fold = (194, 186, 169)
    light_fold = (249, 242, 222)
    _line(draw, image, [(56, 55), (57, 60), (59, 65), (61, 70)], fold, 2)
    _line(draw, image, [(59, 53), (60, 58), (62, 63), (63, 68)], light_fold, 1)
    _line(draw, image, [(72, 56), (70, 61), (69, 66), (66, 71)], fold, 2)
    _line(draw, image, [(69, 54), (68, 59), (66, 64), (65, 69)], light_fold, 1)


def _native_lpc_atlas(name: str, motion: str) -> Image.Image:
    count = 2 if motion == "idle" else 9
    atlas = Image.new("RGBA", (count * CELL, ROWS * CELL), (0, 0, 0, 0))
    layers = sorted(NAMED_LAYERS[name], key=lambda layer: layer[0])
    for row, source_row in enumerate(SOURCE_ROWS):
        for frame in range(count):
            native = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
            for _z, path, palette in layers:
                native.alpha_composite(_source_layer_cell(path, palette, motion, frame, source_row))
            # Central 128 of the 192px workshop frame, preserving all 64px
            # LPC art pixels and exactly matching the existing hero's anchor.
            live_cell = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
            live_cell.alpha_composite(native, (32, 32))
            _decorate_named(live_cell, name, row)
            atlas.alpha_composite(live_cell, (frame * CELL, row * CELL))
    return atlas


def _credit_rows() -> list[dict[str, str]]:
    with WORKSHOP_LEDGER.open(encoding="utf-8", newline="") as stream:
        master = {row["source_png"]: row for row in csv.DictReader(stream)}
    rows: list[dict[str, str]] = []
    for name, layers in NAMED_LAYERS.items():
        for _z, directory, _palette in layers:
            for motion in ("idle", "walk"):
                source = _layer_source(directory, motion)
                rel = source.relative_to(WORKSHOP_SOURCE).as_posix()
                ledger_row = master.get(rel)
                if not ledger_row:
                    fail(f"No licensed LPC credit for named NPC source layer {rel}")
                row = {key: ledger_row[key] for key in ("authors", "selected_license", "upstream_licenses", "original_urls", "upstream_source_url", "upstream_notes", "sha256")}
                rows.append({"character": name, "source_png": rel, **row})
    unique = {(row["character"], row["source_png"]): row for row in rows}
    return [unique[key] for key in sorted(unique)]


def _write_or_check_credits(*, check_only: bool) -> None:
    rows = _credit_rows()
    fields = ("character", "source_png", "authors", "selected_license", "upstream_licenses",
              "original_urls", "upstream_source_url", "upstream_notes", "sha256")
    if not check_only:
        with NAMED_LEDGER.open("w", encoding="utf-8", newline="") as stream:
            writer = csv.DictWriter(stream, fieldnames=fields, lineterminator="\n")
            writer.writeheader()
            writer.writerows(rows)
        return
    if not NAMED_LEDGER.is_file():
        fail(f"Missing named NPC source credit ledger: {NAMED_LEDGER}")
    with NAMED_LEDGER.open(encoding="utf-8", newline="") as stream:
        actual = list(csv.DictReader(stream))
    if actual != rows:
        fail("NPC_NAMED_LAYERS.csv differs from selected LPC source attribution")
    for row in rows:
        source = WORKSHOP_SOURCE / row["source_png"]
        if hashlib.sha256(source.read_bytes()).hexdigest() != row["sha256"]:
            fail(f"LPC source hash differs for {row['source_png']}")


def _inside(image: Image.Image, x: int, y: int) -> bool:
    return 0 <= x < CELL and 0 <= y < CELL and image.getpixel((x, y))[3] != 0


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


def build_all() -> dict[str, tuple[Image.Image, Image.Image]]:
    result = {}
    for name in FILES:
        result[name] = _native_lpc_atlas(name, "idle"), _native_lpc_atlas(name, "walk")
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


def build_sleep_portrait(sheet: Image.Image, name: str) -> Image.Image:
    """44x34 head crop on the same fixed anchor used by village beds."""
    frame = sheet.crop(cell_rect(0, 0))
    draw = ImageDraw.Draw(frame)
    skin_mid = tuple(bytes.fromhex(_SKIN_CAST[f"skin_{name}"][1]))
    lid = (82, 59, 54)
    # Native LPC eye clusters are at x58..61 and x66..69, y61..63. Replace
    # every white, cyan, blue and pupil pixel before drawing the closed lids.
    for x0, x1 in ((58, 62), (66, 70)):
        draw.rectangle((x0, 61, x1 - 1, 63), fill=skin_mid)
    draw.line([(58, 62), (59, 61), (60, 61), (61, 62)], fill=lid, width=1)
    draw.line([(66, 62), (67, 61), (68, 61), (69, 62)], fill=lid, width=1)
    draw.point((59, 62), fill=(164, 116, 95) if name == "ilyra" else (153, 98, 78))
    draw.point((68, 62), fill=(164, 116, 95) if name == "ilyra" else (153, 98, 78))
    draw.point((64, 63), fill=(188, 139, 113) if name == "ilyra" else (177, 121, 95))
    # Left/top inclusive, right/bottom exclusive: 44 x 34, center (64,57).
    return frame.crop((42, 40, 86, 74))


def build_sleep_contact(atlases: dict[str, tuple[Image.Image, Image.Image]]) -> Image.Image:
    scale, gap, title_h = 4, 14, 26
    names = ("ilyra", "mara")
    width = gap + len(names) * (44 * scale + gap)
    height = title_h + 34 * scale + gap
    image = Image.new("RGBA", (width, height), (26, 24, 26, 255))
    draw = ImageDraw.Draw(image)
    for index, name in enumerate(names):
        x = gap + index * (44 * scale + gap)
        draw.text((x, 7), f"{DISPLAY[name]} · RESTING", fill=(239, 226, 190, 255))
        portrait = build_sleep_portrait(atlases[name][0], name)
        image.alpha_composite(portrait.resize((44 * scale, 34 * scale), Image.Resampling.NEAREST), (x, title_h))
    return image


def check(atlases: dict[str, tuple[Image.Image, Image.Image]]) -> None:
    for name, (idle, walk) in atlases.items():
        for suffix, expected in (("idle", idle), ("walk", walk)):
            output = RUNTIME / f"{FILES[name]}_{suffix}.png"
            if not output.is_file(): fail(f"missing {output}")
            actual = Image.open(output).convert("RGBA")
            if actual.size != expected.size or actual.tobytes() != expected.tobytes():
                fail(f"{output.name} differs from deterministic rebuild")
            for row in range(ROWS):
                for col in range(expected.width // CELL):
                    bounds = actual.crop(cell_rect(col, row)).getchannel("A").getbbox()
                    if bounds is None:
                        fail(f"{output.name}: empty direction={row}, frame={col}")
                    left, top, right, bottom = bounds
                    if not 90 <= bottom <= 97 or abs((left + right) / 2 - 64) > 8:
                        fail(f"{output.name}: foot anchor or scale drift at row={row}, frame={col}: {bounds}")
        if idle.size != (2 * CELL, ROWS * CELL) or walk.size != (9 * CELL, ROWS * CELL):
            fail(f"{name}: idle/walk cell count drift")
    contact = build_contact(atlases)
    if not PREVIEW.is_file() or Image.open(PREVIEW).convert("RGBA").tobytes() != contact.tobytes():
        fail("lpc_humans_contact.png missing or stale")
    faces = build_face_contact(atlases)
    if not FACE_PREVIEW.is_file() or Image.open(FACE_PREVIEW).convert("RGBA").tobytes() != faces.tobytes():
        fail("lpc_human_faces_contact.png missing or stale")
    sleep_contact = build_sleep_contact(atlases)
    if not SLEEP_PREVIEW.is_file() or Image.open(SLEEP_PREVIEW).convert("RGBA").tobytes() != sleep_contact.tobytes():
        fail("lpc_human_sleep_contact.png missing or stale")
    for name, filename in SLEEP_FILES.items():
        output = RUNTIME / filename
        expected = build_sleep_portrait(atlases[name][0], name)
        if not output.is_file(): fail(f"missing {output}")
        actual = Image.open(output).convert("RGBA")
        if actual.size != (44, 34) or actual.tobytes() != expected.tobytes():
            fail(f"{filename} differs from deterministic 44x34 closed-eye portrait")
    _write_or_check_credits(check_only=True)
    print("Human NPC LPC check passed: 4 cast sheets, 128px LPC cells, planted feet, 2 idle + 9 walk frames.")


def pack(atlases: dict[str, tuple[Image.Image, Image.Image]]) -> None:
    RUNTIME.mkdir(parents=True, exist_ok=True)
    for name, (idle, walk) in atlases.items():
        idle.save(RUNTIME / f"{FILES[name]}_idle.png", optimize=True)
        walk.save(RUNTIME / f"{FILES[name]}_walk.png", optimize=True)
    _write_or_check_credits(check_only=False)
    build_contact(atlases).save(PREVIEW, optimize=True)
    build_face_contact(atlases).save(FACE_PREVIEW, optimize=True)
    build_sleep_contact(atlases).save(SLEEP_PREVIEW, optimize=True)
    for name, filename in SLEEP_FILES.items():
        build_sleep_portrait(atlases[name][0], name).save(RUNTIME / filename, optimize=True)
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
