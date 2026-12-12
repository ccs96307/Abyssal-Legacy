"""Animate the full-resolution skeleton turnaround without changing world scale."""

import hashlib
import json
import math
import re
from dataclasses import dataclass

from PIL import Image, ImageDraw


# Author poses in the original game units and sample the actual source pixels.
DENSITY = 11
PANEL = 64 * DENSITY
ORIGIN = (32, 58)
COMBAT_MARGIN = 24
PADDING = 16
ATLAS_WIDTH = 5120
SOURCE_VIEWS = {
    # Crop range and centre of the grounded stance on the original turnaround.
    "south": (80, 560, 373),
    "east": (690, 1040, 823),
    "west": (1120, 1490, 1365),
    "north": (1610, 2100, 1800),
}

@dataclass(frozen=True)
class View:
    right_shoulder: tuple[int, int]
    left_shoulder: tuple[int, int]
    torso: tuple[tuple[int, int], ...]
    # Side views contain one clean near leg; the far leg shares its painting.
    legs: tuple[tuple[int, int], ...]


VIEWS = {
    "south": View((25, 27), (38, 27),
                  ((11, 7), (44, 7), (44, 29), (38, 31), (36, 37), (36, 43),
                   (34, 45), (31, 45), (29, 42), (26, 43), (26, 39),
                   (26, 33), (26, 29), (24, 26)), ((23, 31), (32, 40))),
    "east": View((28, 27), (34, 26),
                 ((22, 7), (41, 7), (41, 24), (36, 27), (36, 36), (34, 39),
                  (35, 44), (26, 45), (26, 41), (29, 36), (30, 29), (26, 26), (25, 23)),
                 ((26, 40),)),
    "west": View((29, 28), (36, 27),
                 ((21, 7), (41, 7), (41, 29), (36, 32), (33, 36), (34, 42), (33, 46),
                  (29, 45), (28, 41), (30, 34), (27, 33), (25, 26), (22, 24)),
                 ((24, 38),)),
    "north": View((37, 27), (25, 27),
                  ((22, 7), (41, 7), (41, 26), (37, 29), (38, 34), (37, 37),
                   (39, 42), (35, 44), (32, 46), (29, 43), (26, 42), (26, 35),
                   (27, 30), (22, 28)), ((23, 32), (33, 42))),
}



# Follow the original skirt edge so a shield point never rides along with a shin.
LEG_OUTLINES = {
    "south": (
        ((26, 44), (30.5, 44), (30.5, 50), (31.5, 53), (31.5, 58), (23, 58), (23, 53), (25.3, 51)),
        ((33.25, 44), (36.8, 44), (36.9, 46), (38.6, 49), (38.2, 51), (40.8, 54),
         (40.8, 58), (32, 58), (32, 53)),
    ),
    "north": (
        ((27.45, 44), (31.2, 44), (32.4, 50), (33, 54), (33, 58), (23, 58), (23, 54), (26.4, 51)),
        ((34.6, 44), (39.3, 44), (38.9, 50), (41.9, 54), (41.9, 58), (33, 58), (33, 52)),
    ),
    "east": (
        ((28.5, 44), (34.2, 44), (34.2, 50.75), (38.5, 53), (40, 56), (40, 58), (26, 58), (26, 51)),
    ),
    "west": (
        ((29, 44), (33.9, 44), (34.7, 46.8), (37.1, 50.5), (38, 54), (38, 58), (24, 58), (24, 54)),
    ),
}

# The direction of the steel after the crossguard in each original view.
# Stretch only this material, with the split hidden beneath the crossguard.
BLADE_LENGTH = 1.42
BLADE_AXES = {
    "south": ((19.85, 39.15), (10.15, 44.05)),
    "east": ((35.65, 39.22), (48.9, 40.8)),
    "west": ((24.25, 39.2), (14.3, 41.1)),
    "north": ((44.55, 40.12), (53.25, 44.8)),
}

# First cel is the catch, the next three absorb the weight, then the stance
# settles back into idle. The values drive the whole figure and the shield.
BRACE = (.66, 1.0, .92, .79, .41, .12)
GUARD_FRAMES = len(BRACE)
SHIELD_RECOIL = (0, 0, 1.02, .40, 0, 0)


@dataclass(frozen=True)
class GuardPose:
    sword_elbow: tuple[float, float]
    sword_hand: tuple[float, float]
    sword_angle: float
    shield_elbow: tuple[float, float]
    shield_hand: tuple[float, float]
    shield_center: tuple[float, float]
    shield_angle: float
    shield_width: float
    rib_shift: tuple[float, float]


# Screen-space end poses measured from the original figure, with the sword
# always on its right. Intermediate cels follow the hand and forearm together.
GUARD_START = {
    "south": GuardPose((22, 32), (20.45, 37.2), 151, (38.45, 31.5), (41.4, 35.9), (40.2, 36.75), 0, 1, (0, 0)),
    "north": GuardPose((40, 32), (43.4, 37.2), 32, (25.0, 31), (22.6, 35.1), (22.15, 37), .04, .63, (0, 0)),
    "east": GuardPose((27.25, 32), (30.8, 39.52), 11, (35.0, 29.9), (37.6, 33.3), (37.1, 33.9), -.05, .57, (0, 0)),
    "west": GuardPose((31.1, 32.2), (27.8, 37.7), 169, (35.5, 31), (33.6, 36.6), (34.7, 36.8), -.04, .94, (0, 0)),
}
GUARD_SET = {
    "south": GuardPose((22.0, 31.55), (19.65, 34.9), 174, (39.1, 30.55), (33.6, 31.2), (35.0, 30.7), .12, 1.12, (.25, 1.45)),
    "north": GuardPose((41.2, 30.95), (44.2, 33.15), 4, (22.35, 24.85), (19.7, 20.05), (21.35, 23.7), -.29, .76, (-.1, 1.12)),
    "east": GuardPose((26.0, 31.55), (30.6, 34.65), -8, (38.85, 29.8), (44.6, 29.3), (43.0, 29.8), .24, .79, (1.42, 1.34)),
    "west": GuardPose((30.6, 31.15), (25.1, 34.7), 187, (30.43, 30.1), (25.55, 29.53), (26.85, 29.60), -.23, .79, (-1.42, 1.34)),
}


PAULDRON = {
    "south": ((37, 21.5), (41.5, 22), (44, 25), (44, 28.1), (41, 29.1), (37, 28.6), (35, 27)),
    "west": ((32.5, 22), (36.0, 22), (39.5, 24), (40, 28), (37, 29.2), (32, 28)),
    "north": ((23.5, 21.7), (27, 22.2), (30, 24), (30, 27.4), (27, 29), (21, 28.9), (21, 25)),
}


def pixels(values):
    return tuple(round(value * DENSITY) for value in values)


def add(a, b):
    return a[0] + b[0], a[1] + b[1]


def source_views(master):
    result = {}
    for facing, (left, right, stance) in SOURCE_VIEWS.items():
        panel = master.crop((left, 70, right, 660))
        alpha = panel.getchannel("A")
        bounds = alpha.point(lambda a: 255 if a >= 128 else 0).getbbox()
        # Retain the original painted RGB and coverage. Trim faint isolated
        # alpha outside the silhouette before registration, without resampling.
        panel.putalpha(alpha.point(lambda a: 0 if a < 16 else a))
        panel = panel.crop(bounds)
        layer = Image.new("RGBA", (PANEL, PANEL))
        layer.alpha_composite(panel, (ORIGIN[0] * DENSITY - (stance - left - bounds[0]),
                                      ORIGIN[1] * DENSITY - panel.height))
        result[facing] = layer
    return result


def extract(source, points):
    mask = Image.new("L", source.size)
    ImageDraw.Draw(mask).polygon([pixels(point) for point in points], fill=255)
    layer = Image.new("RGBA", source.size)
    layer.paste(source, mask=mask)
    return layer


@dataclass(frozen=True)
class Part:
    image: Image.Image
    pivot: tuple[float, float]

    @classmethod
    def crop(cls, source, outline, pivot):
        layer = extract(source, outline)
        bounds = layer.getbbox()
        return cls(layer.crop(bounds), (pivot[0] * DENSITY - bounds[0], pivot[1] * DENSITY - bounds[1]))

    def place(self, canvas, point, angle=0, scale=(1, 1), basis=0):
        if angle == 0 and scale == (1, 1) and basis == 0:
            x, y = pixels(point)
            canvas.alpha_composite(self.image, (round(x - self.pivot[0]), round(y - self.pivot[1])))
            return

        center = pixels(point)
        cosine, sine = math.cos(angle), math.sin(angle)
        cx, cy = math.cos(basis), math.sin(basis)
        sx, sy = scale
        # Scale limb length along the painted shaft, then rotate it into the
        # animated joint. Scaling in image X would separate the wrist on bent poses.
        a = cosine * sx * cx + sine * sy * cy
        b = cosine * sx * cy - sine * sy * cx
        c = sine * sx * cx - cosine * sy * cy
        d = sine * sx * cy + cosine * sy * cx
        px, py = self.pivot
        corners = [
            (center[0] + a * (x - px) + b * (y - py),
             center[1] + c * (x - px) + d * (y - py))
            for x in (0, self.image.width) for y in (0, self.image.height)
        ]
        left = math.floor(min(x for x, _ in corners))
        top = math.floor(min(y for _, y in corners))
        width = math.ceil(max(x for x, _ in corners)) - left
        height = math.ceil(max(y for _, y in corners)) - top
        dx, dy = left - center[0], top - center[1]
        det = a * d - b * c
        inverse = (d / det, -b / det, px + (d * dx - b * dy) / det,
                   -c / det, a / det, py + (-c * dx + a * dy) / det)
        patch = self.image.transform((width, height), Image.Transform.AFFINE, inverse, Image.Resampling.NEAREST)
        canvas.alpha_composite(patch, (left, top))


def lengthen_blade(source, root, tip):
    dx, dy = tip[0] - root[0], tip[1] - root[1]
    length = math.hypot(dx, dy)
    axis = (dx / length, dy / length)
    normal = (-axis[1], axis[0])
    angle = math.atan2(axis[1], axis[0])

    def at(along, across):
        return (root[0] + axis[0] * along + normal[0] * across,
                root[1] + axis[1] * along + normal[1] * across)

    outline = (at(-.45, -3.15), at(length + 2.1, -3.15),
               at(length + 2.1, 3.15), at(-.45, 3.15))
    blade = Part.crop(source, outline, root)
    white = Image.new("L", source.size)
    ImageDraw.Draw(white).polygon([pixels(point) for point in outline], fill=255)
    result = source.copy()
    result.paste((0, 0, 0, 0), mask=white)
    blade.place(result, root, angle, (BLADE_LENGTH, 1), angle)
    return result


def mix(start, finish, factor):
    if isinstance(start, tuple):
        return tuple(mix(a, b, factor) for a, b in zip(start, finish))
    return start + (finish - start) * factor


@dataclass(frozen=True)
class Bone:
    paint: Part
    angle: float
    length: float

    @classmethod
    def crop(cls, source, outline, start, end):
        dx, dy = end[0] - start[0], end[1] - start[1]
        return cls(Part.crop(source, outline, start), math.atan2(dy, dx), math.hypot(dx, dy))

    def place(self, canvas, start, end):
        dx, dy = end[0] - start[0], end[1] - start[1]
        length = math.hypot(dx, dy)
        self.paint.place(canvas, start, math.atan2(dy, dx),
                         (max(.42, length / self.length), 1), self.angle)


class WarriorArt:
    def __init__(self, master):
        self.views = source_views(master)
        front = self.views["south"]
        west = self.views["west"]
        self.views = {name: lengthen_blade(view, *BLADE_AXES[name]) for name, view in self.views.items()}
        self.chests = {facing: extract(self.views[facing], view.torso) for facing, view in VIEWS.items()}
        self.pauldrons = {facing: extract(self.views[facing], outline) for facing, outline in PAULDRON.items()}
        self.leg_paints = {facing: [extract(self.views[facing], outline) for outline in outlines]
                           for facing, outlines in LEG_OUTLINES.items()}
        self.upper_arm = Bone.crop(front,
            ((22.05, 24.2), (25.5, 23.1), (27.45, 24.55), (27.0, 26.4),
             (25.65, 28.0), (25.25, 30.4), (23.15, 32.6), (20.35, 33.15),
             (19.3, 31.86), (21.55, 29.15), (22.4, 26.8)), (25, 26.2), (21.6, 32.3))
        self.forearm = Bone.crop(front,
            ((20.4, 30.4), (23.6, 31.1), (22.5, 33.5), (22.02, 35.4),
             (21.42, 36.93), (19.6, 37.1), (18.64, 35.65), (19.59, 33)), (21.6, 32.3), (20.6, 36.5))
        # The gripping fingers, leather tang, guard and blade are one rigid
        # piece cut from the original profile. All four turn with the wrist.
        self.sword = Part.crop(self.views["east"],
            ((24.6, 37.5), (26.5, 36.1), (28.0, 36.2), (29.1, 36.9),
             (31.05, 37.01), (33.3, 36.1), (34.8, 35.2), (35.93, 35.6),
             (36.5, 36.8), (55.8, 38.5), (57.0, 43.7), (36.0, 43.0), (35.4, 43.06), (33.3, 43.21),
             (33.1, 41.1), (31.03, 41.8), (28.5, 41.7), (28.0, 40.95),
             (24.5, 40.95), (23.8, 39.3)), (30.8, 39.52))
        front_shield = ((34.25, 33.0), (34.6, 32.1), (37.2, 31.1), (39.7, 30),
                        (44.7, 31.9), (45.0, 34.5), (44.7, 37.95), (43.6, 42.4),
                        (40.3, 45.28), (38.0, 44.17), (36.1, 41.8), (34.65, 40.2))
        west_shield = ((28.9, 32.4), (34.1, 30.7), (39.1, 31.4), (40.1, 33.6),
                       (39.1, 38.7), (38.3, 42.33), (34.55, 45.3), (32.2, 44.22),
                       (29.15, 39.8))
        front_panel = Part.crop(front, front_shield, (40.2, 36.75))
        self.rear_shield = self.shield_back(front_panel, straps=False)
        self.shields = {
            "south": front_panel,
            "west": Part.crop(west, west_shield, (34.7, 36.8)),
            "east": front_panel,
            "north": self.shield_back(front_panel),
        }

    @staticmethod
    def shield_back(front, straps=True):
        # Replace the face of the boss with timber from the same shield.
        back = front.image.copy()
        x, y = (round(v) for v in front.pivot)
        across = DENSITY * 2
        timber = back.crop((x - across, y - across * 2, x + across, y - across // 2))
        back.paste(timber, (x - across, y - across // 2))
        draw = ImageDraw.Draw(back)
        for dy in (-1.45, 1.65) if straps else ():
            points = [(x + dx * DENSITY, y + (dy + offset) * DENSITY)
                      for dx, offset in ((-3.2, -.15), (-1.7, .2), (2.0, -.1))]
            draw.line(points, fill="#2a2121", width=10)
            draw.line([(a, b - 2) for a, b in points], fill="#806449", width=4)
        return Part(back, front.pivot)

    def neutral(self, facing, action, frame):
        source = self.views[facing]
        if action == "idle":
            # Preserve the authored resting cel, then ease the upper body through a
            # restrained 0 / .45 / .75 / .45 effective-pixel breath. Feet stay planted.
            if frame == 0:
                return source
            breath = (0, .45, .75, .45)[frame % 4]
            lift_px = round(breath * DENSITY)
            layer = feet(self.leg_paints[facing], VIEWS[facing], 0, False)
            upper = source.crop((0, 0, PANEL, 46 * DENSITY))
            layer.alpha_composite(upper, (0, -lift_px))
            return layer
        stride = (3, 1, -3, -1)[frame] if action == "walk" else 0
        lift = (-1, 0, -1, 0)[frame] if action == "walk" else 0
        layer = feet(self.leg_paints[facing], VIEWS[facing], stride, action == "walk")
        layer.alpha_composite(source.crop((0, 0, PANEL, 46 * DENSITY)), pixels((0, lift)))
        return layer

    def combat(self, facing, action, frame, center, pose):
        size = PANEL + 2 * COMBAT_MARGIN * DENSITY
        layer = Image.new("RGBA", (size, size))
        view = VIEWS[facing]
        margin = (COMBAT_MARGIN, COMBAT_MARGIN)
        layer.alpha_composite(feet(self.leg_paints[facing], view, 0, False), pixels(margin))
        center = add(center, margin)
        right, left = add(view.right_shoulder, center), add(view.left_shoulder, center)
        re, rh, le, lh, angle, reach = pose(facing, action, frame, right, left)
        sword_foreground = facing in ("south", "east") or (facing == "west" and action == "attack" and frame == 4)
        shield_foreground = facing != "east"
        if not sword_foreground:
            self.draw_sword_arm(layer, right, re, rh, angle, reach)
        if not shield_foreground:
            self.draw_arm(layer, left, le, lh)
            self.draw_shield(layer, facing, lh)
        layer.alpha_composite(self.chests[facing], pixels(center))
        if sword_foreground:
            self.draw_sword_arm(layer, right, re, rh, angle, reach)
        if shield_foreground:
            self.draw_arm(layer, left, le, lh)
        if facing in self.pauldrons:
            layer.alpha_composite(self.pauldrons[facing], pixels(center))
        if shield_foreground:
            self.draw_shield(layer, facing, lh)
        return layer

    def draw_arm(self, canvas, shoulder, elbow, wrist):
        self.upper_arm.place(canvas, shoulder, elbow)
        self.forearm.place(canvas, elbow, wrist)

    def draw_sword_arm(self, canvas, shoulder, elbow, grip, angle, reach):
        self.draw_arm(canvas, shoulder, elbow, grip)
        self.sword.place(canvas, grip, math.radians(angle - 4.5), (1 + (reach - 18.5) / 30, 1))

    def draw_shield(self, canvas, facing, grip):
        width = {"north": .81, "west": 1., "east": .61, "south": 1.}[facing]
        self.shields[facing].place(canvas, grip, scale=(width, 1))

    def brace(self, facing, frame):
        t, recoil = BRACE[frame], SHIELD_RECOIL[frame]
        start, finish = GUARD_START[facing], GUARD_SET[facing]
        view = VIEWS[facing]
        offset = pixels((COMBAT_MARGIN, COMBAT_MARGIN))
        margin = (COMBAT_MARGIN, COMBAT_MARGIN)
        size = PANEL + 2 * offset[0]
        layer = Image.new("RGBA", (size, size))
        layer.alpha_composite(feet(self.leg_paints[facing], view, 0, False, t, facing), offset)

        lean = add(mix(start.rib_shift, finish.rib_shift, t), (0, recoil * .34))
        chest = add(lean, margin)
        sword_elbow = add(mix(start.sword_elbow, finish.sword_elbow, t), chest)
        sword_hand = add(mix(start.sword_hand, finish.sword_hand, t), chest)
        sword_angle = mix(start.sword_angle, finish.sword_angle, t)
        hold = {"north": (0, recoil), "south": (0, -recoil),
                "east": (-recoil, 0), "west": (recoil, 0)}[facing]
        shield_elbow = add(add(mix(start.shield_elbow, finish.shield_elbow, t), chest), mix((0, 0), hold, .45))
        shield_hand = add(add(mix(start.shield_hand, finish.shield_hand, t), chest), hold)
        shield_center = add(add(mix(start.shield_center, finish.shield_center, t), chest), hold)
        turn = mix(start.shield_angle, finish.shield_angle, t)
        turn += math.copysign(recoil * .08, finish.shield_angle)
        width = mix(start.shield_width, finish.shield_width, t)

        if facing == "west":
            self.draw_sword_arm(layer, add(view.right_shoulder, chest), sword_elbow, sword_hand, sword_angle, 18.5)
        layer.alpha_composite(self.chests[facing], pixels(chest))
        if facing != "west":
            self.draw_sword_arm(layer, add(view.right_shoulder, chest), sword_elbow, sword_hand, sword_angle, 18.5)

        inner_shield_visible = facing in ("north", "east")
        self.upper_arm.place(layer, add(view.left_shoulder, chest), shield_elbow)
        if not inner_shield_visible:
            self.forearm.place(layer, shield_elbow, shield_hand)
        if facing in self.pauldrons:
            layer.alpha_composite(self.pauldrons[facing], pixels(chest))

        # Finish the shield over the shoulder armor. On an inside view the
        # forearm and its straps still sit on the viewer's side of the board.
        if inner_shield_visible:
            self.rear_shield.place(layer, shield_center, turn, (width, 1))
            self.forearm.place(layer, shield_elbow, shield_hand)
            draw_enarmes(layer, shield_elbow, shield_hand)
        else:
            self.shields[facing].place(layer, shield_center, turn, (width, 1))
        return layer

    def frame(self, facing, action, frame, cell, foot_y, torso_position, warrior_pose):
        canvas = Image.new("RGBA", (cell, cell))
        if action == "death":
            draw_fall(self.views[facing], facing, frame, canvas, foot_y)
            return canvas
        origin = (cell // 2 - ORIGIN[0] * DENSITY, foot_y - ORIGIN[1] * DENSITY)
        if action in ("idle", "walk"):
            layer = self.neutral(facing, action, frame)
        else:
            if action == "guard":
                layer = self.brace(facing, frame)
            else:
                x, y = torso_position(facing, action, frame)
                layer = self.combat(facing, action, frame, (x - 64, y - 66), warrior_pose)
            origin = add(origin, pixels((-COMBAT_MARGIN, -COMBAT_MARGIN)))
        canvas.alpha_composite(layer, origin)
        return canvas


def draw_enarmes(layer, elbow, hand):
    # Rear views show the leather loops following the arm on the inside.
    dx, dy = hand[0] - elbow[0], hand[1] - elbow[1]
    ux, uy = dx / math.hypot(dx, dy), dy / math.hypot(dx, dy)
    draw = ImageDraw.Draw(layer)
    for along in (.52, .86):
        center = mix(elbow, hand, along)
        points = [pixels(add(center, (-uy * side, ux * side))) for side in (-1.13, 1.13)]
        draw.line(points, fill="#31271f", width=8)
        draw.line([pixels(add(center, (ux * .16 - uy * side, uy * .16 + ux * side)))
                   for side in (-.95, .95)], fill="#87634a", width=4)


def feet(paint, view, stride, walk, brace=0, facing="south"):
    layer = Image.new("RGBA", (PANEL, PANEL))
    profile = len(view.legs) == 1
    for index, (start, stop) in enumerate(view.legs):
        dy = stride * (-1 if index else 1)
        foot = paint[index].crop(pixels((start, 44, stop + 1, 58)))
        if profile and walk:
            shade = Image.new("RGBA", foot.size, "#342f37")
            shade.putalpha(foot.getchannel("A").point(lambda a: a * 135 // 255))
            far = Image.alpha_composite(foot, shade)
            layer.alpha_composite(far, pixels((start - stride, 43 - max(0, -dy))))
        dx = stride if profile else 0
        if brace:
            # Shorten the shins about the boot cuff by a few pixels, then keep
            # the entire boots on their original contact row.
            cuff = 7 * DENSITY
            shin = foot.crop((0, 0, foot.width, cuff))
            length = round(cuff * (1 - .17 * brace))
            shin = shin.resize((foot.width, length), Image.Resampling.NEAREST)
            adjusted = Image.new("RGBA", foot.size)
            adjusted.alpha_composite(shin, (0, cuff - length))
            adjusted.alpha_composite(foot.crop((0, cuff, foot.width, foot.height)), (0, cuff))
            if profile:
                shade = Image.new("RGBA", foot.size, "#342f37")
                shade.putalpha(adjusted.getchannel("A").point(lambda a: a * 135 // 255))
                far = Image.alpha_composite(adjusted, shade)
                direction = 1 if facing == "east" else -1
                layer.alpha_composite(far, pixels((start - direction * brace * 2.25, 43)))
                dx = direction * brace * 1.4
            else:
                dx = (-1 if index == 0 else 1) * brace * 1.42
            foot = adjusted
        layer.alpha_composite(foot, pixels((start + dx, 44 - max(0, dy))))
    return layer


def draw_fall(source, facing, frame, canvas, foot_y):
    side = 1 if facing == "east" else -1
    fall = source.crop(source.getbbox()).rotate(side * (12, 38, 74, 90)[frame],
                                                Image.Resampling.NEAREST, expand=True)
    fall = fall.crop(fall.getbbox())
    x = canvas.width // 2 - fall.width // 2 - side * (0, 4, 8, 11)[frame] * DENSITY
    canvas.alpha_composite(fall, (x, foot_y - fall.height))


def pack_cels(output, cels, *, atlas_width=ATLAS_WIDTH, padding=PADDING):
    """Store each distinct cel once, preserving its offset on the shared logical grid."""
    unique = {}
    ordered = []
    for cel in cels:
        bounds = cel.getbbox()
        if not bounds:
            raise ValueError(f"Empty animation cel in {output.name}")
        piece = cel.crop(bounds)
        key = (piece.size, hashlib.sha256(piece.tobytes()).digest())
        unique.setdefault(key, piece)
        ordered.append((key, bounds[0], bounds[1]))

    # Fill shelves in height order and store only each occupied rectangle.
    # Gutters isolate neighbours as the anti-aliased mip levels get smaller.
    shelves = []
    located = {}
    height = 0
    for key, piece in sorted(unique.items(), key=lambda item: (-item[1].height, -item[1].width)):
        width, tall = piece.width + 2 * padding, piece.height + 2 * padding
        open_shelves = [shelf for shelf in shelves if shelf[0] + width <= atlas_width and tall <= shelf[2]]
        if open_shelves:
            shelf = max(open_shelves, key=lambda row: row[0])
        else:
            shelf = [0, height, tall]
            shelves.append(shelf)
            height += tall
        located[key] = (shelf[0] + padding, shelf[1] + padding, piece.width, piece.height)
        shelf[0] += width
    width = max(shelf[0] for shelf in shelves)
    if max(width, height) > 8192:
        raise ValueError(f"Atlas {output.name}: {width} × {height} exceeds the texture budget.")
    atlas = Image.new("RGBA", (width, height))
    for key, piece in unique.items():
        atlas.alpha_composite(piece, located[key][:2])
    atlas.save(output, optimize=True)

    print(f"{output.name}: {width} × {height}, {len(unique)} drawings, {len(ordered)} cels")
    return [[*located[key], x, y] for key, x, y in ordered]


def build_warrior(source, actions, directions, output, cell, foot_y, torso_position, warrior_pose):
    warrior = WarriorArt(source)
    cel_size, foot_line = cell * DENSITY, foot_y * DENSITY
    atlas_path = output / "skeleton_warrior_actions.png"
    cels = (warrior.frame(facing, action, frame, cel_size, foot_line, torso_position, warrior_pose)
            for action, frames in actions.items() for facing in directions for frame in range(frames))
    frame_rects = pack_cels(atlas_path, cels)
    manifest_path = output / "manifest.json"
    manifest = json.loads(manifest_path.read_text())
    asset = next(entry for entry in manifest["assets"] if entry["id"] == "skeleton_warrior")
    asset.update(
        file="skeleton_warrior_actions.png",
        cell_px=[cel_size, cel_size],
        layout="Trimmed original-resolution cels in action, north/west/east/south, frame order",
        foot_y=foot_line,
        texture_pixels_per_unit=DENSITY,
        frame_rects=frame_rects,
    )
    asset["actions"]["guard"].update(frames=GUARD_FRAMES, fps=25)
    readable = json.dumps(manifest, indent=2, ensure_ascii=False)
    # Keep each packed rectangle on one line in the reviewed manifest.
    lines = re.compile(r"\[\n(          \d+,\n){5}          \d+\n        \]")
    readable = lines.sub(lambda match: json.dumps(json.loads(match.group())), readable)
    manifest_path.write_text(readable + "\n")
