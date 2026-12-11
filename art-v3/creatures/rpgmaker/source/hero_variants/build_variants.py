#!/usr/bin/env python3
"""Fit original hero portraits and clothing to every active LPC combat cel."""

from __future__ import annotations

import argparse
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[4]
sys.path.insert(0, str(PROJECT / "art-v3/hero-gear"))
from pack_hero_gear import components, pose_measure, source_cell, weapon_occlusion
from wardrobe_clothing import FABRIC, SKIN, SLASH_HANDS, footwear, pixels_in_body, source_pose

ART = PROJECT / "godot/Assets/Art/SwordReference"
OUTPUT = ART / "HeroVariants"
CELL = 128
DIRECTIONS = ("down", "left", "right", "up")
BASE_SHEETS = {
    "idle": "lpc_idle.png",
    "walk": "lpc_walk.png",
    "attack": "lpc_unarmed_attack.png",
    "dodge": "lpc_roll.png",
}
WEAPONS = ("slash", "dagger", "greatsword", "staff")
HEAD_LAYER = "head/heads/human/male"
TORSO_LAYER = "torso/armour/leather/male"
PANTS_LAYER = "legs/pants/male"
BODY_LAYER = "body/bodies/male"
ROLL_NEUTRAL = {0: 0, 10: 1, 11: 0}
ROLL_TUCK = {
    "down": (("down", 0), ("up", 0), ("left", -78), ("up", 145), ("up", 180),
             ("right", 37), ("left", -12), ("up", -20), ("down", 0)),
    "left": (("left", -23), ("up", -68), ("left", -96), ("up", -145), ("up", -180),
             ("right", 23), ("left", -36), ("left", -22), ("left", -12)),
    "right": (("right", 23), ("up", 68), ("right", 96), ("up", 145), ("up", 180),
              ("left", -23), ("right", 36), ("right", 22), ("right", 12)),
    "up": (("up", 3), ("up", 0), ("up", 50), ("up", 145), ("up", 180),
           ("up", 49), ("up", 27), ("up", 12), ("up", 6)),
}
# In these tucked poses the arms merge with the skull in the old palette.
ROLL_SKULL_BOUNDS = {
    ("down", 3): (47, 67, 66, 85), ("down", 8): (51, 55, 73, 76),
    ("right", 1): (62, 53, 81, 72), ("up", 4): (71, 72, 81, 91),
    ("up", 5): (55, 85, 71, 94),
}


@dataclass(frozen=True)
class Costume:
    ink: str
    skin: tuple[str, ...]
    cloth: tuple[str, ...]
    linen: tuple[str, ...]
    leg: tuple[str, ...]
    boot: tuple[str, ...]
    trim: tuple[str, ...]
    torso_crop: tuple[float, float, float, float]
    # Cut below the chin and nape without taking a piece of either shoulder.
    head_borders: tuple[tuple[tuple[float, float], ...], ...]


COSTUMES = {
    "ranger": Costume("#231923",
        ("#814031", "#aa6546", "#c78455", "#eba36e", "#ffc994"),
        ("#162b2d", "#24413e", "#365950", "#537669"),
        ("#2f3330", "#604e40", "#9a8468", "#c8b291", "#e9d6ad"),
        ("#272330", "#392e33", "#544436", "#68523f", "#8d7058"),
        ("#252128", "#3b2b28", "#504039", "#695343", "#91775e"),
        ("#683b31", "#a4723f", "#c9a267"),
        (.26, .300, .75, .545),
        (((.99, .295), (.85, .323), (.70, .310), (.60, .340), (.40, .340), (.25, .322), (0, .310)),
         ((1, .377), (.79, .375), (.65, .344), (.53, .316), (.25, .331), (0, .324)),
         ((1, .329), (.70, .334), (.48, .316), (.36, .345), (.17, .377), (0, .369)),
         ((1, .300), (.70, .330), (.59, .392), (.42, .389), (.32, .324), (0, .300)))),
    "knight": Costume("#231920",
        ("#794337", "#a46648", "#bc845c", "#e1a575", "#f3c59c"),
        ("#361d24", "#58262a", "#813b35", "#a75944"),
        ("#3e282b", "#70584b", "#998068", "#c6aa8b", "#e7d6b7"),
        ("#29222b", "#392d32", "#4c3d3e", "#68504b", "#85685a"),
        ("#241d23", "#38282c", "#513638", "#6d4c43", "#966e58"),
        ("#654034", "#ab7950", "#d1ac6c"),
        (.26, .274, .74, .555),
        (((.99, .251), (.75, .264), (.65, .284), (.59, .310), (.40, .310), (.32, .280), (0, .250)),
         ((1, .278), (.81, .281), (.68, .304), (.44, .319), (.25, .312), (0, .312)),
         ((1, .310), (.69, .312), (.55, .310), (.31, .272), (0, .258)),
         ((1, .254), (.76, .262), (.65, .276), (.35, .276), (.24, .253), (0, .249)))),
}
PANT_SHADES = {
    (77, 74, 93): 0, (149, 128, 128): 1, (196, 181, 159): 2, (229, 230, 199): 3, (255, 255, 255): 4,
}
BOOT_SOURCE = {
    (39, 39, 44): 0, (63, 62, 50): 1, (86, 86, 71): 2, (119, 116, 87): 3, (164, 154, 110): 4,
}
SOLID_SHADE = {(251, 226, 205): 4, (255, 255, 255): 4, **SKIN}
EYES = {(87, 206, 228), (86, 134, 174), (42, 60, 73)}


@lru_cache
def rgba(hex_code: str) -> tuple[int, int, int, int]:
    return tuple(bytes.fromhex(hex_code[1:])) + (255,)


def window(image: Image.Image, box: tuple[float, float, float, float]) -> Image.Image:
    return image.crop(tuple(round(n * size) for n, size in zip(box, image.size * 2)))


def clean_turnaround(path: Path) -> list[Image.Image]:
    artwork = Image.open(path).convert("RGBA")
    result = []
    for i in range(4):
        left, right = [index * artwork.width // 4 for index in (i, i + 1)]
        panel = artwork.crop((left, 44, right, artwork.height - 42))
        # The pose occupies one connected component. Drop isolated generation
        # specks and preserve the original alpha for the selected drawing.
        largest = components(panel, lambda c: c[3] >= 128)[0]
        mask = Image.new("L", panel.size)
        for x, y in largest["points"]:
            mask.putpixel((x, y), 255)
        panel.putalpha(ImageChops.multiply(panel.getchannel("A"), mask))
        result.append(panel.crop(largest["bbox"]))
    return result


def pixel_image(image: Image.Image, size: tuple[int, int], colors=60) -> Image.Image:
    # Integrate the painted clusters into the game grid, without dithering or
    # semitransparent halos around the silhouette.
    scaled = image.resize(size, Image.Resampling.LANCZOS)
    alpha = scaled.getchannel("A").point(lambda value: 255 if value >= 114 else 0)
    rgb = scaled.convert("RGB").quantize(colors=colors, dither=Image.Dither.NONE).convert("RGBA")
    rgb.putalpha(alpha)
    return rgb


def extract_head(panel: Image.Image, border: tuple[tuple[float, float], ...]) -> Image.Image:
    width, height = panel.size
    mask = Image.new("L", panel.size)
    points = [(0, 0), (width, 0), *[(round(x * width), round(y * height)) for x, y in border]]
    ImageDraw.Draw(mask).polygon(points, fill=255)
    head = panel.copy()
    head.putalpha(ImageChops.multiply(panel.getchannel("A"), mask))
    return head.crop(head.getbbox())


class Artist:
    def __init__(self, style: str):
        self.style = style
        self.costume = COSTUMES[style]
        self.panels = clean_turnaround(HERE / f"{style}_turnaround.png")
        self.heads = dict(zip(DIRECTIONS, (extract_head(panel, border)
                          for panel, border in zip(self.panels, self.costume.head_borders))))
        self.torsos = {direction: pixel_image(window(panel, self.costume.torso_crop), (28, 29), 48)
                       for direction, panel in zip(DIRECTIONS, self.panels)}

    def set_boots(self, target, body, action, direction, frame):
        overlay = footwear("boots_traveler", direction, body, action, frame)
        original = target.load()
        for x, y, color in pixels_in_body(overlay):
            tone = BOOT_SOURCE.get(color[:3], 0)
            original[x, y] = rgba(self.costume.boot[tone])
        return overlay.getchannel("A")

    def wear_clothing(self, body, direction, action, frame):
        costume = self.costume
        target = body.copy()
        pixels = target.load()
        boots = self.set_boots(target, body, action, direction, frame)
        is_roll = action == "dodge" and frame not in ROLL_NEUTRAL
        if action == "dodge" and not is_roll:
            action, frame = "idle", ROLL_NEUTRAL[frame]
        fabric = source_pose(TORSO_LAYER, direction, action, frame) if not is_roll else None
        pants = source_pose(PANTS_LAYER, direction, action, frame) if not is_roll else None
        visible = pixels_in_body(body)
        cloth_points = [(x, y, FABRIC[p[:3]]) for x, y, p in visible
                        if p[:3] in FABRIC and (fabric is None or fabric.getpixel((x, y)) == p)]
        if cloth_points:
            self.paint_torso(target, cloth_points, body, direction, is_roll)
        for x, y, color in visible:
            if boots.getpixel((x, y)):
                continue
            key = color[:3]
            if key in SOLID_SHADE and key != (255, 255, 255):
                pixels[x, y] = rgba(costume.skin[SOLID_SHADE[key]])
            if key in PANT_SHADES and (pants is not None and pants.getpixel((x, y)) == color
                                       or is_roll and key != (255, 255, 255)):
                pixels[x, y] = rgba(costume.leg[PANT_SHADES[key]])
        if is_roll:
            cloth_mask = Image.new("L", body.size)
            for x, y, _ in cloth_points:
                cloth_mask.putpixel((x, y), 255)
            sleeve = cloth_mask.filter(ImageFilter.MaxFilter(9))
            weave = cloth_mask.filter(ImageFilter.MaxFilter(5))
            skull = self.skull_bounds(body, direction, frame)
            for x, y, color in visible:
                if (color[:3] in SKIN and sleeve.getpixel((x, y)) and not boots.getpixel((x, y))
                        and not (skull[0] <= x < skull[2] and skull[1] <= y < skull[3])):
                    tone = SKIN[color[:3]]
                    material = costume.cloth if weave.getpixel((x, y)) else costume.linen
                    pixels[x, y] = rgba(material[min(tone, len(material) - 1)])
        else:
            self.paint_sleeves(target, body, direction, action, frame, boots)
            if cloth_points:
                buckle = max(y for _, y, _ in cloth_points) - 2
                for x, y, color in visible:
                    if 56 <= x < 73 and buckle - 1 <= y <= buckle + 4 and color[:3] == (255, 255, 255):
                        pixels[x, y] = rgba(costume.trim[2] if self.style == "knight" else "#b5aba1")
        return target

    def paint_torso(self, target, cloth_points, body, direction, is_roll):
        texture = self.torsos[direction]
        width, height = texture.size
        if is_roll:
            pose = pose_measure(body, direction, "dodge")
            dx, dy = pose["spine"]
        else:
            dx, dy = 0.0, 1.0
        points = [(x, y, x * dy - y * dx, x * dx + y * dy, tone)
                  for x, y, tone in cloth_points]
        u0, u1 = min(p[2] for p in points), max(p[2] for p in points)
        v0, v1 = min(p[3] for p in points), max(p[3] for p in points)
        for x, y, u, v, tone in points:
            sx = round((u - u0) * (width - 1) / max(1, u1 - u0))
            sy = round((v - v0) * (height - 1) / max(1, v1 - v0))
            sample = texture.getpixel((sx, sy))
            if sample[3] < 128 or tone == 0:
                paint = rgba(self.costume.cloth[tone])
            else:
                # Bend the painted lapels and fastenings into the same
                # foreshortened torso while retaining the pose's shadow.
                paint = tuple(round(n * (.77 + tone * .075)) for n in sample[:3]) + (255,)
            target.putpixel((x, y), paint)

    def paint_sleeves(self, target, body, direction, action, frame, boots):
        head = source_pose(HEAD_LAYER, direction, action, frame)
        arms = source_pose(BODY_LAYER, direction, action, frame)
        info = pose_measure(body, direction, action)
        if action == "attack":
            # The same knuckle keys register the frames of the equipped gloves.
            hands = SLASH_HANDS[direction][frame]
        else:
            hands = []
            for hx, hy in info["hands"].values():
                reach = [y for x, y, color in pixels_in_body(arms)
                         if abs(x - hx) <= 3 and hy <= y <= hy + 8 and color[:3] in SKIN]
                hands.append((hx, max(reach) - 1 if reach else hy))
        for x, y, color in pixels_in_body(arms):
            if (color[:3] not in SKIN or head.getpixel((x, y))[3] or boots.getpixel((x, y))
                    or body.getpixel((x, y)) != color or not hands):
                continue
            distance = min((x - hx) ** 2 + (y - hy) ** 2 for hx, hy in hands)
            if distance > 18:
                tone = SKIN[color[:3]]
                if distance < 42:
                    new = self.costume.linen[tone]
                else:
                    new = self.costume.cloth[min(3, tone)]
                target.putpixel((x, y), rgba(new))

    def stand_head(self, target, body, direction, action, frame):
        old = source_pose(HEAD_LAYER, direction, action, frame)
        box = old.getbbox()
        width, height = box[2] - box[0], box[3] - box[1]
        # Narrower face and real straight-sided hair silhouettes. Place the
        # chin on the established collar so all helmet and sword anchors fit.
        head_width = width + (1 if self.style == "ranger" and direction in ("left", "right") else -1)
        portrait = pixel_image(self.heads[direction], (head_width, height - 1))
        removal = Image.new("L", body.size)
        for x, y, px in pixels_in_body(old):
            if body.getpixel((x, y)) == px:
                removal.putpixel((x, y), 255)
        target.paste((0, 0, 0, 0), mask=removal)
        # The new neckline follows the previous chin; preserve adjacent arms.
        left = (box[0] + box[2] - portrait.width) // 2
        top = box[3] - portrait.height
        target.alpha_composite(portrait, (left, top))

    @staticmethod
    def skull_bounds(body, direction, frame):
        if (direction, frame) in ROLL_SKULL_BOUNDS:
            return ROLL_SKULL_BOUNDS[direction, frame]
        candidates = components(body, lambda p: p[3] > 0 and p[:3] in SOLID_SHADE
                                and p[:3] not in ((153, 66, 60), (255, 255, 255)))
        if not candidates:
            raise ValueError(f"No head at {direction} roll {frame}")
        return candidates[0]["bbox"]

    def tucked_head(self, target, body, direction, frame):
        box = self.skull_bounds(body, direction, frame)
        view, angle = ROLL_TUCK[direction][frame - 1]
        head = self.heads[view].rotate(angle, expand=True, resample=Image.Resampling.BICUBIC)
        head = head.crop(head.getbbox())
        # The roll keys expose a cropped skull between touching arms and knees.
        # Keep their silhouette and occluding gear pixel-accurate to the body.
        head = pixel_image(head, (box[2] - box[0], box[3] - box[1]))
        mask = Image.new("L", body.size)
        for x, y, original in pixels_in_body(body):
            if box[0] <= x < box[2] and box[1] <= y < box[3] and original[:3] in SOLID_SHADE.keys() | EYES:
                mask.putpixel((x, y), 255)
        swatch = rgba(self.costume.cloth[0]) if self.style == "ranger" else rgba("#594348")
        for x, y, original in pixels_in_body(body):
            if mask.getpixel((x, y)):
                sample = head.getpixel((x - box[0], y - box[1]))
                target.putpixel((x, y), sample if sample[3] else swatch)

    def coat_hem(self, target, body, direction, action, frame):
        # The fabric extends from the waist behind the legs. A short animated
        # split follows the old pose without moving either boot or weapon.
        hem = Image.new("RGBA", body.size)
        draw = ImageDraw.Draw(hem)
        cx, cy = pose_measure(body, direction, action)["torso"]
        spread = 9 if direction in ("down", "up") else 6
        length = 9 if self.style == "ranger" else 6
        swing = (0, 1, 2, 1, 0, -1, -2, -1, 0)[frame] if action == "walk" else 0
        for side in (-1, 1):
            def point(x, y):
                return (round(cx + side * x + swing * max(0, y - 6) / length), round(cy + y))

            far = (spread + 1, 8 + length)
            draw.polygon([point(*p) for p in ((2, 6), (spread - 1, 5), far,
                                              (spread - 2, 11 + length), (3, 9 + length))],
                         fill=rgba(self.costume.ink))
            draw.polygon([point(*p) for p in ((3, 6), (spread - 2, 6), (spread, 8 + length),
                                              (spread - 3, 10 + length), (4, 9 + length))],
                         fill=rgba(self.costume.cloth[1 if side == -1 else 2]))
            draw.line([point(*p) for p in ((spread - 2, 8), (spread, 8 + length), (spread - 3, 10 + length))],
                      fill=rgba(self.costume.trim[1]))
        hem.alpha_composite(target)
        return hem

    def cel(self, body, direction, action, frame):
        target = self.wear_clothing(body, direction, action, frame)
        if action == "dodge" and frame not in ROLL_NEUTRAL:
            self.tucked_head(target, body, direction, frame)
        else:
            body_action, body_frame = ("idle", ROLL_NEUTRAL[frame]) if action == "dodge" else (action, frame)
            self.stand_head(target, body, direction, body_action, body_frame)
            target = self.coat_hem(target, body, direction, body_action, body_frame)
        return target


def build(style):
    artist = Artist(style)
    result = {}
    for action, filename in BASE_SHEETS.items():
        source = Image.open(ART / filename).convert("RGBA")
        sheet = Image.new("RGBA", source.size)
        for row, direction in enumerate(DIRECTIONS):
            for column in range(source.width // CELL):
                body = source_cell(source, column, row)
                design = artist.cel(body, direction, action, column)
                sheet.alpha_composite(design, (column * CELL, row * CELL))
        result[filename] = sheet
    bare = Image.open(ART / BASE_SHEETS["attack"]).convert("RGBA")
    for kind in WEAPONS:
        name = f"{kind}_attack.png"
        original = Image.open(ART / name).convert("RGBA")
        sheet = result[BASE_SHEETS["attack"]].copy()
        # Weapon, trail and foreground grip are the active game pixels. The
        # old body remains available as the exact occlusion reference.
        weapon = ImageChops.invert(weapon_occlusion(original, bare))
        sheet.paste(original, mask=weapon)
        result[name] = sheet
    result["portrait.png"] = pixel_image(artist.panels[0], (70, 158) if style == "ranger" else (80, 158), 130)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Check exact correspondence with the packed atlases")
    args = parser.parse_args()
    for style in COSTUMES:
        target = OUTPUT / style
        if not args.check:
            target.mkdir(exist_ok=True, parents=True)
        for name, image in build(style).items():
            path = target / name
            if args.check:
                if image.tobytes() != Image.open(path).convert("RGBA").tobytes():
                    raise SystemExit(f"Mismatched hero atlas {path}")
            else:
                image.save(path, optimize=True)
        print(f"{style}: four directional sheets for all existing actions and weapon types")


if __name__ == "__main__":
    main()
