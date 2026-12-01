#!/usr/bin/env python3
"""Hand-cleaned hero/NPC sprite sheets informed by original generated concepts.

All runtime art is authored as discrete pixel clusters, action-major rows, and
four cardinal directions. The raw concepts remain reference-only.
"""
from __future__ import annotations

from pathlib import Path
from PIL import Image, ImageDraw
import hashlib, json

ROOT = Path(__file__).resolve().parents[1] / "creatures"
OUT = ROOT / "sheets"
PREVIEW = ROOT / "preview"
CONCEPTS = ROOT / "concepts"
OUT.mkdir(parents=True, exist_ok=True)
PREVIEW.mkdir(parents=True, exist_ok=True)
DIRS = ["north", "west", "east", "south"]
ORDER = ["idle", "walk", "attack", "dodge", "hit", "death"]
COUNTS = {"idle": 4, "walk": 4, "attack": 4, "dodge": 4, "hit": 2, "death": 4}
W, H = 36, 48

PALETTES = {
    "wanderer_hero": {
        "ink": "#10151d", "shade": "#26303b", "armor": "#3d4551", "armor_hi": "#68747b",
        "skin": "#bb8064", "skin_hi": "#e0aa83", "hair": "#283c8d", "hair_hi": "#5375dc",
        "hood": "#293044", "hood_hi": "#55576f", "cloak": "#942d5a", "cloak_hi": "#df536c",
        "scarf": "#087f85", "scarf_hi": "#35d0bd", "leather": "#503d37", "leather_hi": "#a4774d",
        "steel": "#9ca9a4", "steel_hi": "#e2e0c9", "gold": "#d4a64c", "glow": "#70e1d0",
    },
    "sister_mara": {
        "ink": "#11141e", "shade": "#2c2938", "skin": "#85533f", "skin_hi": "#bd8061",
        "veil": "#c9bba0", "veil_hi": "#f0e5cb", "hair": "#26356f", "hair_hi": "#7788d9",
        "robe": "#543642", "robe_hi": "#9e3e68", "robe_lit": "#dd627c", "ivory": "#b9ad94",
        "ivory_hi": "#e5d7b7", "leather": "#423039", "leather_hi": "#735447", "staff": "#785a47",
        "gold": "#e1b64f", "glow": "#54e4d0", "metal": "#8d9a91",
    },
}


def poly(d: ImageDraw.ImageDraw, points, fill):
    d.polygon(points, fill=fill)


def rect(d: ImageDraw.ImageDraw, box, fill):
    d.rectangle(box, fill=fill)


def line(d: ImageDraw.ImageDraw, points, fill, width=1):
    d.line(points, fill=fill, width=width)


def hero_frame(kind: str, direction: str, action: str, frame: int) -> Image.Image:
    p = PALETTES[kind]
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx = W // 2
    side = direction in ("east", "west")
    north = direction == "north"
    west = direction == "west"
    death = action == "death"
    walkstep = (-1, 1, 1, -1)[frame % 4] if action == "walk" else 0
    bob = (0, -1, 0, 1)[frame % 4] if action in ("idle", "walk") else 0
    lean = ((0, -2, 2, 0)[frame % 4] if action == "attack" else
            (0, -1, -2, 0)[frame % 4] if action == "dodge" else
            (0, 2)[frame % 2] if action == "hit" else 0)
    dy = bob + (2 if death and frame in (1, 2) else 0)
    dx = -lean if direction == "east" else (lean if west else 0)

    def R(box, color):
        x1, y1, x2, y2 = box
        d.rectangle((x1 + dx, y1 + dy, x2 + dx, y2 + dy), fill=color)
    def P(points, color):
        poly(d, [(x + dx, y + dy) for x, y in points], color)
    def L(points, color, width=1):
        line(d, [(x + dx, y + dy) for x, y in points], color, width)

    # Stable contact shadow and boots. A falling frame keeps the shadow under the body.
    d.ellipse((10, 42, 27, 46), fill=(7, 11, 16, 115))
    if death and frame >= 3:
        P([(5, 38), (9, 32), (18, 31), (26, 34), (30, 40), (26, 44), (11, 44)], p["shade"])
        if kind == "wanderer_hero":
            P([(7, 36), (13, 31), (24, 34), (28, 39), (23, 41), (12, 40)], p["cloak"])
            L([(14, 37), (22, 39), (27, 38)], p["scarf_hi"], 2)
            R((21, 35, 28, 37), p["steel"])
        else:
            P([(8, 36), (12, 31), (24, 33), (29, 40), (23, 43), (11, 41)], p["robe"])
            L([(12, 37), (19, 39), (27, 39)], p["ivory_hi"], 2)
            R((24, 34, 31, 36), p["staff"])
        return im

    gait_left = walkstep < 0
    if action == "dodge":
        gait_left = frame in (1, 2)
    leg_y = 33 + (1 if death and frame >= 2 else 0)
    # Boots and gait are distinct at game scale rather than cycling the same stance.
    if gait_left:
        P([(11, leg_y), (17, leg_y), (16, 39), (12, 40)], p["leather"] if kind == "wanderer_hero" else p["leather"])
        P([(20, leg_y), (25, leg_y), (28, 37), (25, 40), (20, 39)], p["shade"])
        R((10, 39, 16, 42), p["leather_hi"]); R((23, 38, 29, 41), p["leather"])
    else:
        P([(10, leg_y), (16, leg_y), (14, 38), (9, 40)], p["shade"])
        P([(20, leg_y), (26, leg_y), (26, 39), (22, 40)], p["leather"])
        R((8, 39, 15, 42), p["leather"]); R((21, 39, 28, 42), p["leather_hi"])
    R((9, 41, 16, 43), p["ink"]); R((21, 41, 29, 43), p["ink"])
    R((11, 41, 14, 41), p["gold"]); R((24, 41, 27, 41), p["gold"])

    if kind == "wanderer_hero":
        # Torn hooded mantle, separated lining, cross-belt and short-sword scabbard.
        P([(6, 16), (10, 13), (15, 14), (18, 17), (23, 14), (28, 16), (31, 24), (30, 31), (27, 35), (24, 33), (21, 37), (17, 34), (13, 37), (9, 34), (6, 29), (5, 22)], p["cloak"])
        # Broad split mantle gives a stronger read at game scale. Layered inner
        # reds and stitched notches are placed as clusters, not a flat fill.
        P([(7, 21), (10, 18), (14, 19), (16, 25), (14, 32), (10, 34), (7, 30)], p["cloak_hi"])
        P([(23, 19), (28, 19), (30, 25), (28, 31), (25, 34), (22, 30)], p["scarf"])
        L([(7, 27), (9, 31), (12, 33)], p["scarf_hi"])
        L([(24, 29), (27, 32), (29, 29)], p["cloak_hi"])
        R((8, 33, 10, 35), p["scarf"]); R((12, 35, 13, 37), p["cloak_hi"])
        R((23, 34, 25, 36), p["scarf_hi"]); R((27, 32, 28, 34), p["cloak_hi"])
        P([(9, 20), (13, 16), (16, 18), (18, 26), (16, 32), (12, 31), (9, 27)], p["hood"])
        P([(24, 19), (27, 20), (27, 28), (24, 32), (21, 30), (22, 24)], p["hood_hi"])
        # Hand-picked torn hem and edge-light pixel clusters.
        L([(9, 26), (10, 30), (13, 32), (15, 30)], p["cloak_hi"])
        L([(23, 25), (25, 29), (24, 32)], p["cloak_hi"])
        R((11, 31, 12, 33), p["scarf"]); R((16, 32, 17, 34), p["scarf_hi"])
        P([(12, 18), (15, 16), (22, 17), (25, 21), (24, 30), (20, 33), (14, 31), (11, 26)], p["armor"])
        P([(13, 20), (17, 18), (22, 20), (23, 26), (20, 30), (14, 28)], p["armor_hi"])
        # Plate bevels, stitching, rib seam and leather harness.
        L([(13, 21), (16, 20), (19, 21), (21, 24)], p["steel"])
        L([(14, 24), (17, 23), (20, 24)], p["shade"])
        L([(13, 18), (16, 24), (21, 29)], p["leather_hi"], 2)
        R((11, 27, 25, 29), p["leather"]); R((16, 27, 20, 30), p["gold"])
        R((17, 28, 19, 29), p["steel_hi"])
        R((9, 24, 11, 29), p["leather"]); R((10, 24, 11, 25), p["gold"])
        R((24, 19, 27, 24), p["leather"]); R((25, 19, 27, 21), p["leather_hi"])
        # Lantern glow is a keyed warm cluster that remains readable in all directions.
        R((22, 27, 25, 31), p["gold"]); R((23, 28, 24, 30), p["glow"])
        d.point((25, 27), p["gold"]); d.point((26, 30), p["glow"])
        # Hood/head directions: back shows seams and bedroll; profiles show one eye.
        P([(10, 7), (14, 3), (22, 3), (27, 7), (27, 15), (23, 20), (14, 19), (9, 14)], p["ink"])
        P([(11, 7), (15, 4), (22, 4), (26, 8), (25, 15), (21, 18), (14, 17), (10, 13)], p["hood"])
        # Cobalt fringe, hood piping and cheek light build fine pixel clusters.
        P([(13, 7), (16, 5), (21, 6), (22, 8), (19, 8), (17, 10), (14, 9)], p["hair"])
        R((15, 6, 17, 6), p["hair_hi"]); R((18, 7, 20, 7), p["hair_hi"])
        L([(11, 8), (12, 6), (15, 4)], p["hood_hi"])
        R((23, 9, 24, 10), p["gold"]); R((24, 10, 25, 11), p["scarf_hi"])
        P([(14, 8), (17, 7), (21, 8), (23, 12), (20, 17), (15, 15), (13, 12)], p["skin"] if not north else p["hood_hi"])
        if north:
            P([(9, 8), (12, 4), (25, 4), (29, 9), (28, 15), (24, 13), (23, 8), (14, 9)], p["hood"])
            L([(13, 10), (17, 12), (22, 10)], p["hood_hi"])
            R((16, 9, 19, 10), p["scarf"])
            P([(22, 5), (28, 6), (31, 12), (27, 17), (23, 14)], p["leather"])
            R((25, 5, 29, 7), p["leather_hi"]); R((26, 7, 30, 8), p["gold"])
        elif side:
            P([(19, 8), (23, 8), (24, 12), (21, 15), (17, 14), (18, 11)], p["skin_hi"])
            R((21, 10, 22, 11), p["ink"]); R((20, 10, 20, 10), p["steel_hi"])
            R((16, 6, 23, 8), p["hair"]); R((18, 6, 22, 6), p["hair_hi"])
        else:
            R((15, 10, 16, 11), p["ink"]); R((21, 10, 22, 11), p["ink"])
            R((15, 10, 15, 10), p["steel_hi"]); R((22, 10, 22, 10), p["steel_hi"])
            L([(17, 14), (19, 15), (21, 14)], p["scarf"])
            P([(13, 8), (15, 5), (19, 6), (20, 9), (17, 8)], p["hair"])
        # Short sword: broad bright blade, dark bevel, crossguard and gold pommel.
        # The attack travels through distinct wind-up, sweep, extension, recovery.
        if action == "attack":
            if north:
                blade = [((24, 24), (28, 20)), ((23, 23), (28, 15)), ((22, 22), (27, 8)), ((24, 24), (28, 19))][frame]
            elif side:
                blade = [((24, 25), (30, 20)), ((24, 25), (32, 15)), ((23, 25), (33, 10)), ((24, 25), (30, 19))][frame]
            else:
                blade = [((24, 25), (29, 22)), ((24, 25), (31, 18)), ((23, 25), (32, 14)), ((24, 25), (29, 21))][frame]
            (sx, sy), (ex, ey) = blade
            line(d, [(sx + dx, sy + dy), (ex + dx, ey + dy)], p["ink"], 6)
            line(d, [(sx + dx, sy + dy), (ex + dx, ey + dy)], p["steel"], 4)
            line(d, [(sx + dx, sy - 1 + dy), (ex + dx, ey - 1 + dy)], p["steel_hi"])
            line(d, [(sx - 2 + dx, sy + 2 + dy), (sx + 2 + dx, sy - 2 + dy)], p["gold"], 3)
            R((sx + dx - 2, sy + dy + 1, sx + dx, sy + dy + 3), p["leather_hi"])
            if frame == 2:
                # A broad two-tone slash flare reinforces the committed hit at
                # 1x/2x while leaving the weapon edge crisp and readable.
                line(d, [(ex - 5, ey + 5), (ex - 1, ey + 2), (ex + 4, ey + 1)], p["scarf"], 3)
                line(d, [(ex - 3, ey + 4), (ex + 1, ey + 2), (ex + 5, ey + 2)], p["scarf_hi"])
        elif action == "dodge":
            sword_y = [23, 20, 17, 22][frame]
            if side: sword_y += 2
            line(d, [(23 + dx, 27 + dy), (27 + dx, sword_y), (30 + dx, sword_y - 4)], p["steel"], 2)
            if frame in (1, 2): line(d, [(8, 36), (4, 39), (2, 39)], p["glow"])
        else:
            line(d, [(25 + dx, 24 + dy), (29 + dx, 20 + dy), (31 + dx, 16 + dy)], p["steel"], 2)
            line(d, [(25 + dx, 24 + dy), (28 + dx, 24 + dy)], p["gold"], 2)
    else:
        # Mara's layered field-vestment, hood veil, front stole and reliquary medallion.
        P([(8, 17), (12, 13), (17, 15), (20, 17), (24, 14), (28, 18), (29, 32), (25, 39), (19, 37), (14, 40), (8, 35), (7, 25)], p["robe"])
        P([(10, 20), (15, 17), (18, 19), (17, 33), (12, 35), (9, 30)], p["robe_hi"])
        P([(22, 19), (26, 18), (27, 31), (24, 36), (21, 33)], p["ivory"])
        P([(14, 20), (20, 18), (24, 21), (23, 35), (19, 39), (14, 36)], p["ivory_hi"])
        # Teal stitched stole and embroidered cross marks placed as clear clusters.
        L([(14, 20), (16, 27), (19, 35)], p["glow"], 1)
        L([(23, 21), (21, 28), (21, 34)], p["metal"], 1)
        R((15, 25, 16, 25), p["gold"]); R((19, 29, 20, 30), p["glow"])
        R((12, 31, 13, 32), p["ivory_hi"]); R((26, 30, 27, 31), p["gold"])
        # Braided silver hair and practical ash satchel.
        P([(24, 16), (28, 20), (27, 24), (25, 29), (23, 27), (25, 22)], p["hair"])
        L([(25, 18), (27, 21), (25, 24), (25, 27)], p["hair_hi"], 2)
        R((8, 26, 11, 31), p["leather"]); R((8, 26, 11, 27), p["gold"])
        R((17, 24, 21, 28), p["gold"]); R((18, 25, 20, 27), p["glow"])
        R((18, 26, 19, 26), p["ivory_hi"])
        # Veil/head, with visible face only when front or profile-facing.
        P([(10, 5), (14, 3), (22, 3), (27, 8), (26, 18), (22, 21), (13, 20), (9, 15)], p["ink"])
        P([(11, 7), (15, 4), (22, 4), (26, 8), (25, 15), (21, 19), (14, 18), (10, 14)], p["veil"])
        if north:
            P([(9, 7), (14, 3), (24, 4), (28, 9), (26, 17), (23, 14), (22, 9), (13, 10)], p["veil"])
            L([(12, 9), (16, 11), (21, 9)], p["glow"])
            P([(13, 9), (18, 7), (23, 10), (21, 17), (15, 17)], p["hair"])
            L([(15, 11), (17, 15), (20, 12)], p["hair_hi"])
        else:
            P([(13, 8), (17, 6), (22, 7), (24, 11), (21, 17), (15, 17), (12, 13)], p["skin"])
            P([(14, 6), (17, 5), (22, 6), (24, 9), (21, 10), (16, 8)], p["hair"])
            L([(15, 7), (19, 6), (22, 7)], p["hair_hi"], 2)
            if side:
                R((20, 10, 21, 11), p["ink"]); R((21, 10, 21, 10), p["ivory_hi"])
            else:
                R((15, 10, 16, 11), p["ink"]); R((21, 10, 22, 11), p["ink"])
                R((15, 10, 15, 10), p["ivory_hi"]); R((22, 10, 22, 10), p["ivory_hi"])
                L([(17, 14), (19, 15), (21, 14)], p["robe"])
        # Lantern staff, changing from guarded to clear heal/strike sweep.
        staff_top = [(29, 8), (30, 5), (31, 2), (29, 8)][frame] if action == "attack" else 8
        if action == "attack":
            coords = [(29, 36, 29, 12), (27, 33, 31, 8), (24, 29, 33, 7), (29, 36, 29, 12)][frame]
            x1, y1, x2, y2 = coords
            line(d, [(x1 + dx, y1 + dy), (x2 + dx, y2 + dy)], p["staff"], 3)
            R((x2 - 2, y2 - 5, x2 + 2, y2), p["gold"])
            R((x2 - 1, y2 - 4, x2 + 1, y2 - 2), p["glow"])
            if frame == 2: line(d, [(22, 23), (26, 19), (31, 18)], p["glow"])
        elif action == "dodge":
            line(d, [(30 + dx, 39 + dy), (27 + dx, 27 + dy), (staff_top + 21 + dx, 9 + dy)], p["staff"], 3)
            d.point((28 + dx, 7 + dy), p["glow"])
        else:
            line(d, [(29 + dx, 39 + dy), (29 + dx, 12 + dy)], p["staff"], 3)
            R((27 + dx, 8 + dy, 31 + dx, 11 + dy), p["gold"])
            R((28 + dx, 8 + dy, 30 + dx, 9 + dy), p["glow"])
        R((26, 39, 31, 41), p["leather"]); R((27, 39, 30, 40), p["gold"])

    if action == "hit":
        # Two warm/cool sparks at the impact edge; body leans with a readable hit pose.
        d.point((5, 21), p["ivory_hi"] if kind == "sister_mara" else p["steel_hi"])
        d.point((7, 19), p["gold"])
        d.point((29, 20), p["glow"])
    if action == "death" and frame == 2:
        d.point((cx, 36), p["glow"] if kind == "sister_mara" else p["gold"])

    if west:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return im


def make_sheet(kind: str) -> Image.Image:
    sheet = Image.new("RGBA", (W * 4, H * len(ORDER) * 4), (0, 0, 0, 0))
    for aidx, action in enumerate(ORDER):
        count = COUNTS[action]
        for didx, direction in enumerate(DIRS):
            row = aidx * 4 + didx
            for frame in range(4):
                actual = min(frame, count - 1)
                sprite = hero_frame(kind, direction, action, actual)
                sheet.alpha_composite(sprite, (frame * W, row * H))
    return sheet


def write_contact(kind: str, sheet: Image.Image, out_path: Path):
    # 2× game-scale sprites in a 3-action-column contact sheet, with every
    # direction as one row and all four animation cels visible left-to-right.
    sw, sh = 1080, 1010
    canvas = Image.new("RGB", (sw, sh), "#10141c")
    d = ImageDraw.Draw(canvas)
    title = "WANDERER" if kind == "wanderer_hero" else "SISTER MARA"
    d.text((24, 16), f"{title} · 2X IN-GAME SIZE / ACTION CONTACT", fill="#e5cf8a")
    for aidx, action in enumerate(ORDER):
        x0 = 18 + (aidx % 3) * 352
        y0 = 54 + (aidx // 3) * 470
        d.text((x0, y0), action.upper(), fill="#b6c6be")
        for didx, direction in enumerate(DIRS):
            y = y0 + 26 + didx * 104
            d.text((x0, y + 38), direction[0].upper(), fill="#a1b3ac")
            for frame_idx in range(4):
                cell = sheet.crop(((frame_idx * W), ((aidx * 4 + didx) * H), ((frame_idx + 1) * W), ((aidx * 4 + didx + 1) * H)))
                enlarged = cell.resize((W * 2, H * 2), Image.Resampling.NEAREST)
                ox = x0 + 30 + frame_idx * 78
                checker = Image.new("RGB", enlarged.size, "#1a2029")
                bd = ImageDraw.Draw(checker)
                for yy in range(0, enlarged.height, 12):
                    for xx in range(0, enlarged.width, 12):
                        if ((xx // 12) + (yy // 12)) % 2: bd.rectangle((xx, yy, xx + 11, yy + 11), fill="#202733")
                canvas.paste(checker, (ox, y))
                canvas.paste(enlarged, (ox, y), enlarged)
    canvas.save(out_path)


def manifest_asset(kind: str):
    is_hero = kind == "wanderer_hero"
    name = "Wanderer" if is_hero else "Sister Mara"
    file = f"{kind}_actions.png"
    return {
        "id": kind, "name": name, "role": "player character" if is_hero else "settlement cleric",
        "file": file, "cell_px": [W, H],
        "layout": "action-major blocks; directions north, west, east, south; frames left-to-right; 4-column hold for short actions",
        "action_order": ORDER,
        "actions": {
            "idle": {"frames": 4, "fps": 5, "loop": True},
            "walk": {"frames": 4, "fps": 8, "loop": True},
            "attack": {"frames": 4, "fps": 12, "loop": False},
            "dodge": {"frames": 4, "fps": 14, "loop": False},
            "hit": {"frames": 2, "fps": 10, "loop": False},
            "death": {"frames": 4, "fps": 6, "loop": False},
        },
        "palette": list(PALETTES[kind].values()),
        "concept_source": f"concepts/{'wanderer_concept_raw.png' if is_hero else 'sister_mara_concept_raw.png'}",
        "runtime_art_note": "Source concept is reference-only; runtime sheet is deterministic discrete pixel-cluster art. v1.2 adds cobalt hair, a split crimson/magenta mantle, teal/gold accents, stronger silhouette clusters, and broader readable sword sweeps.",
    }


def main():
    manifest_path = ROOT / "manifest.json"
    manifest = json.loads(manifest_path.read_text())
    for asset in manifest["assets"]:
        # Preserve the artwork's original row contract explicitly. Some older
        # entries relied on JSON key order, which the runtime player must not guess.
        asset.setdefault("action_order", list(asset["actions"].keys()))
    existing = {a["id"] for a in manifest["assets"]}
    for kind in ("wanderer_hero", "sister_mara"):
        sheet = make_sheet(kind)
        sheet.save(OUT / f"{kind}_actions.png")
        write_contact(kind, sheet, PREVIEW / f"{kind}_action_contact.png")
        generated = manifest_asset(kind)
        if kind not in existing:
            manifest["assets"].append(generated)
        else:
            # Keep source manifest art metadata synchronized with deterministic art.
            asset = next(a for a in manifest["assets"] if a["id"] == kind)
            for key in ("name", "role", "file", "cell_px", "layout", "action_order", "actions", "palette", "concept_source", "runtime_art_note"):
                asset[key] = generated[key]
            generated = asset
        art_path = OUT / f"{kind}_actions.png"
        generated["sha256"] = hashlib.sha256(art_path.read_bytes()).hexdigest()
        generated["size_bytes"] = art_path.stat().st_size
    manifest["title"] = "Abyssal Legacy original creature and hero animation pack v1.2"
    manifest_path.write_text(json.dumps(manifest, indent=2) + "\n")
    # Runtime manifest stores only the required runtime keys for portability.
    runtime = {
        "title": manifest["title"], "direction_order": DIRS,
        "assets": [{k: a[k] for k in ("id", "name", "role", "file", "cell_px", "layout", "actions", "action_order") if k in a} for a in manifest["assets"]],
    }
    (Path(__file__).resolve().parents[2] / "godot" / "Assets" / "Art" / "CreaturesV3" / "manifest.json").write_text(json.dumps(runtime, indent=2) + "\n")
    # Only copy the two new sheets; never overwrite the existing creature pack.
    dest = Path(__file__).resolve().parents[2] / "godot" / "Assets" / "Art" / "CreaturesV3"
    for kind in ("wanderer_hero", "sister_mara"):
        (dest / f"{kind}_actions.png").write_bytes((OUT / f"{kind}_actions.png").read_bytes())
    for kind in ("wanderer_hero", "sister_mara"):
        path = OUT / f"{kind}_actions.png"
        print(path.name, Image.open(path).size, hashlib.sha256(path.read_bytes()).hexdigest())


if __name__ == "__main__":
    main()
