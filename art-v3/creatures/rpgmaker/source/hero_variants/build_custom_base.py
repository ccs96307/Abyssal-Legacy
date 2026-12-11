#!/usr/bin/env python3
"""Articulate the native turnaround and pack trimmed lossless player animation cels."""

from __future__ import annotations

import argparse
from dataclasses import dataclass
import json
from math import atan2, cos, hypot, pi, sin
from pathlib import Path
import sys
from collections.abc import Iterator
from tempfile import TemporaryDirectory

from PIL import Image, ImageChops, ImageDraw, ImageEnhance

from build_variants import ART, BASE_SHEETS, DIRECTIONS, HERE, OUTPUT, Artist, clean_turnaround
from pack_hero_gear import pose_measure, source_cell
from wardrobe_clothing import SLASH_HANDS

sys.path.insert(0, str(ART.parents[3] / "art-v3/third-party/lpc-slash"))
from extract import ROWS, SOURCE
from pack_weapon_variants import AXES, GRIPS, broaden, scale_at_grip, staff_at_grip

# The source stands 564 pixels tall. Its original pixels align to the existing
# 47-world-pixel silhouette at this density, without resampling the neutral art.
DENSITY = 12
CANVAS = 128 * DENSITY
ATLAS_WIDTH = 2048
PADDING = 4
Point = tuple[float, float]
Polygon = tuple[tuple[int, int], ...]

# Coordinates are in the clean, cropped source panels. Overlapping cuts match
# the original shading across each elbow, knee and neckline.
FRONT_HEAD = ((0, 0), (222, 0), (222, 156), (137, 157), (137, 175), (84, 175), (84, 157), (0, 156))
FRONT_TRUNK = ((87, 158), (136, 158), (139, 170), (167, 183), (171, 209), (160, 250),
               (166, 291), (180, 323), (177, 348), (46, 348), (42, 328), (58, 284),
               (56, 247), (49, 211), (50, 183), (85, 169))
FRONT_ARMS = (
    ((47, 173), (70, 177), (72, 206), (63, 238), (56, 262), (48, 291),
     (47, 319), (50, 356), (0, 372), (0, 300), (23, 232), (27, 188)),
    ((152, 177), (190, 176), (195, 225), (218, 262), (222, 301), (222, 367),
     (176, 368), (173, 332), (173, 308), (163, 279), (156, 242), (152, 220)),
)
FRONT_LEGS = (
    ((57, 302), (113, 312), (108, 367), (100, 394), (93, 425), (96, 468),
     (87, 518), (77, 565), (0, 565), (0, 524), (24, 471), (28, 419), (31, 368), (44, 336)),
    ((109, 308), (167, 305), (183, 336), (187, 368), (204, 399), (202, 448), (222, 564),
     (139, 564), (127, 520), (129, 463), (132, 421), (123, 385), (111, 368)),
)
LEFT_HEAD = ((0, 0), (152, 0), (152, 140), (106, 142), (104, 179), (70, 179), (69, 151), (0, 157))
LEFT_TRUNK = ((71, 153), (101, 152), (102, 174), (123, 182), (120, 233),
              (105, 256), (104, 316), (112, 350), (20, 350), (18, 297),
              (18, 268), (0, 235), (3, 213), (56, 172))
LEFT_ARM = ((79, 172), (123, 177), (127, 205), (127, 317), (120, 361),
            (59, 361), (58, 314), (75, 283), (76, 251), (64, 228), (63, 198))
LEFT_LEG = ((53, 310), (115, 311), (117, 385), (104, 424), (126, 466),
            (121, 522), (115, 564), (4, 564), (2, 544), (45, 518),
            (56, 473), (57, 438), (40, 383), (36, 340))


def mirror(points: Polygon, width: int) -> Polygon:
    return tuple((width - x, y) for x, y in points)


def add(a: Point, b: Point) -> Point:
    return a[0] + b[0], a[1] + b[1]


def difference(a: Point, b: Point) -> Point:
    return a[0] - b[0], a[1] - b[1]


def times(a: Point, scale: float) -> Point:
    return a[0] * scale, a[1] * scale


def mix(a: Point, b: Point, t: float) -> Point:
    return add(a, times(difference(b, a), t))


def perpendicular(p: Point) -> Point:
    return -p[1], p[0]


def rotate(p: Point, angle: float) -> Point:
    return p[0] * cos(angle) - p[1] * sin(angle), p[0] * sin(angle) + p[1] * cos(angle)


def unit(p: Point) -> Point:
    return times(p, 1 / max(0.01, hypot(*p)))


def on_canvas(p: Point) -> Point:
    return times(p, DENSITY)


def cut(art: Image.Image, polygon: Polygon) -> Image.Image:
    mask = Image.new("L", art.size)
    ImageDraw.Draw(mask).polygon(polygon, fill=255)
    part = art.copy()
    part.putalpha(ImageChops.multiply(art.getchannel("A"), mask))
    return part


def dim(art: Image.Image, amount: float) -> Image.Image:
    rgb = ImageEnhance.Brightness(art.convert("RGB")).enhance(amount).convert("RGBA")
    rgb.putalpha(art.getchannel("A"))
    return rgb


def shirt_under_arm(art: Image.Image, reverse: bool) -> Image.Image:
    # Profile turnaround hides the shirt and shorts under its resting arm.
    # Extend the existing cloth behind that arm before separating the parts.
    # Only generated movement frames use this pose backing.
    width, height = art.size
    normalized = art.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if reverse else art
    result = normalized.copy()
    transition = (
        (178, 81, 105), (191, 72, 108), (205, 59, 105), (222, 58, 105),
        (240, 67, 104), (256, 71, 101), (272, 70, 99), (287, 69, 101),
        (303, 73, 107), (316, 69, 110), (331, 58, 112), (346, 59, 111),
        (357, 64, 108), (369, 70, 106), (378, 104, 107),
    )
    for (top, edge, back), (bottom, next_edge, next_back) in zip(transition, transition[1:]):
        for y in range(top, min(height, bottom)):
            ratio = (y - top) / (bottom - top)
            start = round(edge + (next_edge - edge) * ratio)
            end = round(back + (next_back - back) * ratio)
            for x in range(start, width):
                if x > end:
                    result.putpixel((x, y), (0, 0, 0, 0))
                    continue
                paint = normalized.getpixel((max(24, start - 4 - (x - start) // 2), y))
                shade = .39 if x >= end - 3 else .72 + .25 * (end - x) / max(1, end - start)
                result.putpixel((x, y), tuple(round(channel * shade) for channel in paint[:3]) + (paint[3],))
    return result.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if reverse else result


@dataclass(frozen=True)
class Bone:
    image: Image.Image
    start: Point
    end: Point

    def paint(self, canvas: Image.Image, start: Point, end: Point, width_scale=1.0) -> None:
        old = difference(self.end, self.start)
        new = difference(end, start)
        if hypot(*new) < 1:
            return
        old_axis = unit(old)
        old_right = perpendicular(old_axis)
        new_axis = unit(new)
        new_right = perpendicular(new_axis)
        stretch = hypot(*new) / hypot(*old)

        def place(point: Point) -> Point:
            dx, dy = difference(point, self.start)
            along = dx * old_axis[0] + dy * old_axis[1]
            across = dx * old_right[0] + dy * old_right[1]
            return add(start, add(times(new_axis, along * stretch), times(new_right, across * width_scale)))

        x0, y0, x1, y1 = self.image.getbbox()
        corners = tuple(place(corner) for corner in ((x0, y0), (x0, y1), (x1, y0), (x1, y1)))
        left = max(0, int(min(p[0] for p in corners)) - 1)
        top = max(0, int(min(p[1] for p in corners)) - 1)
        right = min(CANVAS, int(max(p[0] for p in corners)) + 2)
        bottom = min(CANVAS, int(max(p[1] for p in corners)) + 2)
        if left >= right or top >= bottom:
            return
        stretch_x, stretch_y = times(new_axis, 1 / stretch), times(new_right, 1 / width_scale)
        a = old_axis[0] * stretch_x[0] + old_right[0] * stretch_y[0]
        b = old_axis[0] * stretch_x[1] + old_right[0] * stretch_y[1]
        d = old_axis[1] * stretch_x[0] + old_right[1] * stretch_y[0]
        e = old_axis[1] * stretch_x[1] + old_right[1] * stretch_y[1]
        dx, dy = difference((left, top), start)
        affine = (a, b, self.start[0] + a * dx + b * dy, d, e, self.start[1] + d * dx + e * dy)
        pixels = self.image.transform((right - left, bottom - top), Image.Transform.AFFINE, affine,
                                      resample=Image.Resampling.NEAREST)
        canvas.alpha_composite(pixels, (left, top))


def trapezoid_paint(canvas: Image.Image, source: Image.Image, uv: tuple[Point, ...],
                    xy: tuple[Point, ...], offset: Point) -> None:
    # Both triangles share one common edge. Sampling the untouched source at
    # native density lets a joint bend without seams between detached pieces.
    for indices in ((0, 1, 2), (1, 3, 2)):
        points = tuple(xy[i] for i in indices)
        texels = tuple(uv[i] for i in indices)
        x0, y0 = points[0]
        ax, ay = difference(points[1], points[0])
        bx, by = difference(points[2], points[0])
        cross = ax * by - ay * bx
        if cross <= .1:
            continue
        left = max(0, int(min(x for x, _ in points) - offset[0]))
        top = max(0, int(min(y for _, y in points) - offset[1]))
        right = min(canvas.width, int(max(x for x, _ in points) - offset[0]) + 2)
        bottom = min(canvas.height, int(max(y for _, y in points) - offset[1]) + 2)
        if left >= right or top >= bottom:
            continue
        ua, va = difference(texels[1], texels[0])
        ub, vb = difference(texels[2], texels[0])
        a = (by * ua - ay * ub) / cross
        b = (ax * ub - bx * ua) / cross
        d = (by * va - ay * vb) / cross
        e = (ax * vb - bx * va) / cross
        dx, dy = add(difference((left, top), (x0, y0)), offset)
        affine = (a, b, texels[0][0] + a * dx + b * dy, d, e, texels[0][1] + d * dx + e * dy)
        tile = source.transform((right - left, bottom - top), Image.Transform.AFFINE, affine,
                                resample=Image.Resampling.NEAREST)
        mask = Image.new("L", tile.size)
        origin = add((left, top), offset)
        ImageDraw.Draw(mask).polygon([tuple(round(v) for v in difference(point, origin)) for point in points], fill=255)
        canvas.paste(tile, (left, top), mask)


@dataclass(frozen=True)
class Limb:
    image: Image.Image
    root: Point
    joint: Point
    tip: Point

    def paint(self, canvas: Image.Image, start: Point, joint: Point, tip: Point,
              extremity_angle: float | None = None) -> None:
        wrist = mix(self.joint, self.tip, .78)
        axis = difference(self.tip, wrist)
        if extremity_angle is None:
            target_axis = difference(tip, joint)
            extremity_angle = atan2(target_axis[1], target_axis[0]) - atan2(axis[1], axis[0])
        old = (self.root, self.joint, wrist, self.tip)
        new = (start, joint, difference(tip, rotate(axis, extremity_angle)), tip)
        directions = [unit(difference(b, a)) for a, b in zip(new, new[1:])]
        changes = []
        for index, (source_start, source_end) in enumerate(zip(old, old[1:])):
            dx, dy = difference(source_end, source_start)
            vx, vy = directions[index]
            changes.append(atan2(vy, vx) - atan2(dy, dx))
        x0, y0, x1, y1 = self.image.getbbox()
        heights = sorted({y0, y1, *range(y0 + 16, y1, 16),
                          *(int(p[1]) for p in old if y0 < p[1] < y1)})
        texture_rows, screen_rows = [], []
        for y in heights:
            segment = 0 if y < old[1][1] else (1 if y < old[2][1] else 2)
            span = old[segment + 1][1] - old[segment][1]
            t = (y - old[segment][1]) / span
            u = mix(old[segment], old[segment + 1], t)[0]
            center = mix(new[segment], new[segment + 1], t)
            blend = changes[segment]
            direction = directions[segment]
            for joint_index, sign, neighbour in ((segment, 1, segment - 1), (segment + 1, -1, segment + 1)):
                if 0 <= neighbour < 3 and abs(y - old[joint_index][1]) < 26:
                    fraction = .5 * (1 - abs(y - old[joint_index][1]) / 26)
                    difference_angle = (changes[neighbour] - blend + pi) % (2 * pi) - pi
                    blend += difference_angle * fraction
                    normal = mix(direction, directions[neighbour], fraction)
                    if hypot(*normal) > .15:
                        # Pull sharp angles toward the centre of the bend, to
                        # keep the cross sections monotone without hard joins.
                        center = add(center, times(perpendicular(unit(normal)), sign * fraction * 3))
            spread = self.image.crop((x0, max(y0, y - 16), x1, min(y1, y + 17))).getbbox()
            left = x0 + spread[0] - 2 if spread else x0
            right = x0 + spread[2] + 2 if spread else x1
            texture_rows.append(((left, y), (right, y)))
            screen_rows.append(tuple(add(center, rotate((x - u, 0), blend)) for x in (left, right)))
        minimum = tuple(max(0, int(min(p[i] for row in screen_rows for p in row)) - 2) for i in (0, 1))
        maximum = tuple(min(CANVAS, int(max(p[i] for row in screen_rows for p in row)) + 2) for i in (0, 1))
        size = tuple(round(n) for n in difference(maximum, minimum))
        if min(size) < 1:
            return
        posed = Image.new("RGBA", size)
        for index in range(len(texture_rows) - 1):
            trapezoid_paint(posed, self.image, texture_rows[index] + texture_rows[index + 1],
                           screen_rows[index] + screen_rows[index + 1], minimum)
        canvas.alpha_composite(posed, minimum)


def limb(art: Image.Image, polygon: Polygon, joints: tuple[Point, Point, Point], dark=1.0) -> Limb:
    source = cut(art, polygon)
    if dark < 1:
        source = dim(source, dark)
    return Limb(source, *joints)


class Figure:
    def __init__(self, art: Image.Image, direction: str):
        self.art = art
        self.direction = direction
        self.origin = (64 * DENSITY - art.width // 2, 94 * DENSITY - art.height)
        self.profile = direction in ("left", "right")
        if self.profile:
            self.set_profile()
        else:
            self.set_front()

    def at(self, point: Point) -> Point:
        return add(self.origin, point)

    def set_profile(self) -> None:
        def adjust(point: Point) -> Point:
            x, y = point
            return (self.art.width - x, y) if self.direction == "right" else point

        def polygon(points: Polygon) -> Polygon:
            return mirror(points, self.art.width) if self.direction == "right" else points

        self.head = Bone(cut(self.art, polygon(LEFT_HEAD)), adjust((82, 154)), adjust((78, 62)))
        covered = shirt_under_arm(self.art, self.direction == "right")
        self.trunk = Bone(cut(covered, polygon(LEFT_TRUNK)), adjust((76, 172)), adjust((63, 321)))
        self.core = adjust((70, 263))
        near_arm = ((90, 195), (99, 251), (91, 344))
        near_leg = ((77, 318), (81, 417), (64, 550))
        far_arm = ((70, 197), (72, 251), (61, 342))
        far_leg = ((61, 320), (61, 420), (45, 550))
        self.arms = (limb(self.art, polygon(LEFT_ARM), tuple(map(adjust, far_arm)), 0.77),
                     limb(self.art, polygon(LEFT_ARM), tuple(map(adjust, near_arm))))
        self.legs = (limb(covered, polygon(LEFT_LEG), tuple(map(adjust, far_leg)), 0.80),
                     limb(covered, polygon(LEFT_LEG), tuple(map(adjust, near_leg))))

    def set_front(self) -> None:
        face = self.direction == "down"
        self.head = Bone(cut(self.art, FRONT_HEAD), (110, 154 if face else 145), (110, 62))
        self.trunk = Bone(cut(self.art, FRONT_TRUNK), (111, 171), (111, 320))
        self.core = (111, 260)
        self.arms = (
            limb(self.art, FRONT_ARMS[0], ((57, 192), (47, 249), (22, 343))),
            limb(self.art, FRONT_ARMS[1], ((164, 193), (178, 249), (200, 344))),
        )
        self.legs = (
            limb(self.art, FRONT_LEGS[0], ((76, 319), (67, 424), (48, 548))),
            limb(self.art, FRONT_LEGS[1], ((146, 320), (152, 423), (176, 549))),
        )

    def neutral(self) -> Image.Image:
        canvas = Image.new("RGBA", (CANVAS, CANVAS))
        canvas.alpha_composite(self.art, tuple(map(round, self.origin)))
        return canvas

    def render(self, offset: Point = (0, 0), angle: float = 0, compress: float = 1,
               hands: tuple[Point, Point] | None = None, feet: tuple[Point, Point] | None = None,
               *, head_neck: Point | None = None, attack_lead: int | None = None,
               arm_bends: tuple[Point, Point] | None = None,
               leg_bends: tuple[Point, Point] | None = None
               ) -> tuple[Image.Image, Image.Image | None]:
        target = Image.new("RGBA", (CANVAS, CANVAS))
        base = add(self.at(self.core), offset)

        def core(p: Point) -> Point:
            x, y = difference(p, self.core)
            return add(base, rotate((x, y * compress), angle))

        def paint_leg(index: int) -> None:
            leg = self.legs[index]
            root = core(leg.root)
            joint = core(leg.joint)
            tip = feet[index] if feet else core(leg.tip)
            joint = add(joint, times(difference(tip, core(leg.tip)), 0.48))
            if leg_bends:
                joint = leg_bends[index]
            leg.paint(target, root, joint, tip, angle if leg_bends else 0)

        def paint_arm(surface: Image.Image, index: int) -> None:
            arm = self.arms[index]
            shoulder = core(arm.root)
            hand = hands[index] if hands else core(arm.tip)
            swing = difference(hand, core(arm.tip))
            elbow = add(core(arm.joint), times(swing, 0.37))
            if attack_lead == index:
                # Keep an extended forearm and a readable elbow bend even
                # when the knuckles cross the body or are tucked under it.
                outward = -1 if index == 0 else 1
                if self.profile:
                    outward = -1 if self.direction == "left" else 1
                bend = outward * (20 if attack_lead == index and hypot(*swing) > 70 else 11)
                elbow = add(mix(shoulder, hand, 0.46),
                            times(perpendicular(unit(difference(hand, shoulder))), bend))
            if arm_bends:
                elbow = arm_bends[index]
            arm.paint(surface, shoulder, elbow, hand)

        if self.profile and attack_lead != 0:
            paint_arm(target, 0)
        paint_leg(0)
        paint_leg(1)
        self.trunk.paint(target, core(self.trunk.start), core(self.trunk.end))
        if not self.profile and attack_lead != 0:
            paint_arm(target, 0)
        if attack_lead != 1:
            paint_arm(target, 1)
        neck = head_neck if head_neck is not None else core(self.head.start)
        head_endpoint = add(neck, rotate(difference(self.head.end, self.head.start), angle))
        self.head.paint(target, neck, head_endpoint)
        foreground = None
        if attack_lead is not None:
            foreground = Image.new("RGBA", (CANVAS, CANVAS))
            paint_arm(foreground, attack_lead)
            target.alpha_composite(foreground)
        return target, foreground


def idle(figure: Figure, frame: int) -> Image.Image:
    if frame == 0:
        return figure.neutral()
    paws = tuple(figure.at(part.tip) for part in figure.legs)
    hands = tuple(add(figure.at(part.tip), (0, -4)) for part in figure.arms)
    return figure.render(offset=(0, -10), feet=paws, hands=hands)[0]


def walking(figure: Figure, frame: int) -> Image.Image:
    if frame == 0:
        return figure.neutral()
    phase = (frame - 1) * pi / 4
    profile = figure.profile
    swing = sin(phase)
    front_stride = 25 * swing if figure.direction == "down" else -25 * swing
    side_stride = (-1 if figure.direction == "left" else 1) * 62 * swing
    pedal = []
    fists = []
    for index, (arm, leg) in enumerate(zip(figure.arms, figure.legs)):
        sign = -1 if index == 0 else 1
        stride = side_stride * sign if profile else -(1.0 - abs(swing)) * sign * 13
        lift = -max(0, sign * cos(phase)) * (20 if profile else 25)
        pedal.append(add(figure.at(leg.tip), (stride, lift + (0 if profile else front_stride * sign * .50))))
        fists.append(add(figure.at(arm.tip), (-sign * side_stride * .60 if profile else 4 * abs(swing) * sign,
                                             -sign * front_stride * .85 if not profile else -abs(swing) * 10)))
    body_offset = (2 * swing, 9 * abs(swing) - 5)
    return figure.render(offset=body_offset, angle=0.014 * swing, feet=tuple(pedal), hands=tuple(fists))[0]


# The blade grip lands on the same gameplay hand anchors and frame timings.
# Left-facing uses the extended far hand. Other directions use the near/right.
def attack(figure: Figure, motion: Image.Image, frame: int) -> tuple[Image.Image, Image.Image]:
    direction = figure.direction
    pose = pose_measure(motion, direction, "attack")
    keys = SLASH_HANDS[direction][frame]
    lead = 0 if direction == "left" else 1
    if len(keys) == 1:
        keys = (keys[0], (72, 70))
    if direction == "right":
        keys = tuple(reversed(keys))
    keys = list(keys)
    grip = GRIPS[ROWS[DIRECTIONS.index(direction)]][frame]
    keys[lead] = grip
    palms = tuple(on_canvas((x + .5, y + .5)) for x, y in keys)
    chest_delta = difference(pose["torso"], (63.5, 71.5) if not figure.profile else
                              ((61.7, 72.0) if direction == "left" else (65.2, 72.0)))
    angle = {"down": (0, .05, .17, -.06, -.14, -.12),
             "up": (0, -.05, .06, -.06, -.12, -.15),
             "left": (0, -.11, -.09, .09, .13, .10),
             "right": (0, .11, .09, -.09, -.13, -.10)}[direction][frame]
    feet = tuple(add(figure.at(foot.tip), (chest_delta[0] * (5 if n == 0 else 3),
                                          max(-3, min(9, chest_delta[1] * 3)))) for n, foot in enumerate(figure.legs))
    body, fist = figure.render(offset=on_canvas(chest_delta), angle=angle, feet=feet, hands=palms,
                               attack_lead=lead)
    return body, fist


# First reach, shoulder tuck, contact, turnover and both recovery poses.
# Left/right rotate the same amount around the forward shoulder.
ROLL_ANGLE = {
    "down": (0, -.08, -.32, -1.17, -2.11, -3.14, .98, .35, .17, .06),
    "left": (0, -.27, -.66, -1.34, -2.14, -2.83, -3.92, .88, .54, .18),
    "right": (0, .27, .66, 1.34, 2.14, 2.83, 3.92, -.88, -.54, -.18),
    "up": (0, .09, .36, 1.21, 2.14, 3.14, -.98, -.35, -.17, -.06),
}
ROLL_DEPTH = (1, .85, .72, .64, .68, .72, .68, .71, .79, .87)
ROLL_FOLD = (0, .49, .84, 1, 1, .98, .95, .80, .63, .38)


def dodge(figures: dict[str, Figure], figure: Figure, motion: Image.Image, frame: int) -> Image.Image:
    if frame in (0, 10, 11):
        return idle(figure, 1 if frame == 10 else 0)
    direction = figure.direction
    angle = ROLL_ANGLE[direction][frame]
    depth = ROLL_DEPTH[frame]
    fold = ROLL_FOLD[frame]
    skull = Artist.skull_bounds(motion, direction, frame)
    head_center = on_canvas(((skull[0] + skull[2]) / 2, (skull[1] + skull[3]) / 2))
    if direction == "down" and 3 <= frame <= 6:
        figure = figures["left" if frame <= 5 else "right"]
    if direction == "up" and 3 <= frame <= 6:
        figure = figures["right" if frame <= 5 else "left"]
    neck = add(head_center, rotate((0, 72), angle))
    core_position = add(neck, rotate((0, 97 * depth), angle))
    shift = difference(core_position, figure.at(figure.core))

    def bend_position(neutral: Point, tucked: Point) -> Point:
        relative = difference(neutral, figure.core)
        return add(core_position, rotate(mix(relative, tucked, fold), angle))

    knees, feet, elbows, hands = [], [], [], []
    for index, (leg, arm) in enumerate(zip(figure.legs, figure.arms)):
        side = -1 if index == 0 else 1
        forward = -1 if figure.direction == "left" else 1
        stagger = side if figure.profile else 0
        knee_x = forward * (93 + stagger * 16) if figure.profile else 49 * side
        elbow_x = forward * (78 + stagger * 13) if figure.profile else 75 * side
        knees.append(bend_position(leg.joint, (knee_x, 88 + stagger * 13)))
        feet.append(bend_position(leg.tip, (knee_x * .51, 144 + stagger * 20)))
        elbows.append(bend_position(arm.joint, (elbow_x, -4 + stagger * 12)))
        hands.append(bend_position(arm.tip, (knee_x * .81, 60 + stagger * 12)))

    body, _ = figure.render(offset=shift, angle=angle, compress=depth, hands=tuple(hands), feet=tuple(feet),
                            head_neck=neck, arm_bends=tuple(elbows), leg_bends=tuple(knees))
    # The contact point transfers smoothly from the feet to shoulder and back.
    # Lock its floor line so neither extremity can dip below the player shadow.
    placed = Image.new("RGBA", (CANVAS, CANVAS))
    left, top, right, bottom = body.getbbox()
    placed.alpha_composite(body.crop((left, top, right, bottom)), (left, 94 * DENSITY - (bottom - top)))
    return placed


@dataclass(frozen=True)
class Cel:
    image: Image.Image
    offset: tuple[int, int]
    mask: Image.Image | None = None

    @classmethod
    def trim(cls, canvas: Image.Image, mask: Image.Image | None = None) -> Cel:
        rect = canvas.getbbox()
        return cls(canvas.crop(rect), rect[:2], mask.crop(rect) if mask else None)


def pack(cels: dict[str, list[Cel]], size: int = ATLAS_WIDTH) -> tuple[Image.Image, dict, Image.Image | None]:
    """Pack shelves with transparent gutters and retain canonical cel margins."""
    x = y = PADDING
    row_height = 0
    records = {}
    pending = []
    for clip, frames in cels.items():
        records[clip] = []
        for frame in frames:
            w, h = frame.image.size
            if x + w + PADDING > size:
                x, y = PADDING, y + row_height + PADDING
                row_height = 0
            records[clip].append([x, y, w, h, *frame.offset])
            pending.append((x, y, frame))
            x += w + PADDING
            row_height = max(row_height, h)
    height = y + row_height + PADDING
    if height > 8192:
        raise ValueError(f"Atlas {size}×{height} exceeds the compatibility renderer texture limit")
    art = Image.new("RGBA", (size, height))
    blade = Image.new("L", art.size) if pending[0][2].mask is not None else None
    for x, y, frame in pending:
        art.paste(frame.image, (x, y))
        if blade is not None:
            blade.paste(frame.mask, (x, y))
    return art, dict(cell_size=CANVAS, animations=records), blade


def weapon_cel(canvas: Image.Image, forearm: Image.Image, name: str, source_row: int, index: int,
               behind: Image.Image, foreground: Image.Image, blade: Image.Image) -> Cel:
    grip = GRIPS[source_row][index]
    distance = DENSITY
    if name == "staff":
        staff, blade = staff_at_grip(grip, AXES[source_row][index])
        if behind.getbbox() is not None and foreground.getbbox() is None:
            behind, foreground = staff, Image.new("RGBA", staff.size)
        else:
            behind, foreground = Image.new("RGBA", staff.size), staff
    elif name != "slash":
        scale = .60 if name == "dagger" else 1.16
        behind, foreground = (scale_at_grip(p, grip, scale) for p in (behind, foreground))
        if name == "greatsword":
            behind, foreground = broaden(behind), broaden(foreground)

    def native(weapon: Image.Image) -> Image.Image:
        return weapon.resize(canvas.size, Image.Resampling.NEAREST)

    under = native(behind)
    above = native(foreground)
    result = under.copy()
    result.alpha_composite(canvas)
    result.alpha_composite(above)
    x, y = ((coordinate + .5) * distance for coordinate in grip)
    if name != "staff":
        # The legacy painted blade sometimes began beyond its old palm. Paint
        # the intervening tang and leather grip at this density so the new
        # articulated hand stays attached through the entire swing.
        alpha = ImageChops.lighter(behind.getchannel("A"), foreground.getchannel("A"))
        sx, sy = grip
        near = [(u, v) for u in range(max(0, sx - 9), min(128, sx + 10))
                for v in range(max(0, sy - 9), min(128, sy + 10)) if alpha.getpixel((u, v))]
        if near:
            nearest = min(near, key=lambda p: (p[0] - sx) ** 2 + (p[1] - sy) ** 2)
            tip = on_canvas((nearest[0] + .5, nearest[1] + .5))
            axis = unit(difference(tip, (x, y)))
            tail = difference((x, y), times(axis, 18))
            ink = ImageDraw.Draw(result)
            ink.line((tail, tip), fill="#2a2029", width=19)
            ink.line((tail, tip), fill="#694b3e", width=11)
            if nearest != grip:
                for share in (.20, .55, .80):
                    center = mix(tail, tip, share)
                    span = times(perpendicular(axis), 5)
                    ink.line((difference(center, span), add(center, span)), fill="#99733c", width=3)
    close = Image.new("L", canvas.size)
    radius = 2.25 * distance
    ImageDraw.Draw(close).ellipse((x - radius, y - radius, x + radius, y + radius), fill=255)
    grip_alpha = ImageChops.multiply(forearm.getchannel("A"), close)
    fingers = forearm.copy()
    fingers.putalpha(grip_alpha)
    result.alpha_composite(fingers)
    # Palette changes only target visible blade pixels, never the knuckles.
    dye = native(blade).getchannel("A")
    visible_weapon = ImageChops.lighter(above.getchannel("A"),
                                        ImageChops.subtract(under.getchannel("A"), canvas.getchannel("A")))
    dye = ImageChops.multiply(dye, visible_weapon)
    dye = ImageChops.subtract(dye, grip_alpha)
    return Cel.trim(result, dye)


def build() -> Iterator[tuple[str, Image.Image, dict | None, Image.Image | None]]:
    poses = clean_turnaround(HERE / "custom_base_turnaround.png")
    figures = {direction: Figure(art, direction) for direction, art in zip(DIRECTIONS, poses)}
    originals = {name: Image.open(ART / path).convert("RGBA") for name, path in BASE_SHEETS.items()}
    strikes = ("slash", "dagger", "greatsword", "staff")
    behind = Image.open(SOURCE / "lpc-back.png").convert("RGBA")
    foreground = Image.open(SOURCE / "lpc-sword.png").convert("RGBA")
    masks = {name: Image.open(ART / f"{name}_blade_mask.png").convert("RGBA") for name in strikes}
    for action, path in BASE_SHEETS.items():
        source = originals[action]
        clips: dict[str, list[Cel]] = {}
        weapons = {name: {} for name in strikes}
        for row, direction in enumerate(DIRECTIONS):
            figure = figures[direction]
            key = f"{'unarmed' if action == 'attack' else action}_{direction}"
            clips[key] = []
            if action == "attack":
                for name in strikes:
                    weapons[name][f"attack_{direction}"] = []
            for index in range(source.width // 128):
                old = source_cell(source, index, row)
                if action == "idle":
                    pose = idle(figure, index)
                elif action == "walk":
                    pose = walking(figure, index)
                elif action == "dodge":
                    pose = dodge(figures, figure, old, index)
                else:
                    pose, forearm = attack(figure, old, index)
                    back = source_cell(behind, index, ROWS[row])
                    front = source_cell(foreground, index, ROWS[row])
                    for name in strikes:
                        blade = source_cell(masks[name], index, row)
                        weapons[name][f"attack_{direction}"].append(
                            weapon_cel(pose, forearm, name, ROWS[row], index, back, front, blade))
                clips[key].append(Cel.trim(pose))
        yield path, *pack(clips)
        for name, frames in weapons.items():
            if frames:
                yield f"{name}_attack.png", *pack(frames)
    yield "portrait.png", poses[0], None, None


def write_all(output: Path) -> None:
    output.mkdir(parents=True, exist_ok=True)
    for name, art, meta, mask in build():
        path = output / name
        art.save(path)
        if meta is not None:
            path.with_suffix(".json").write_text(json.dumps(meta, separators=(",", ":")) + "\n", encoding="utf-8")
        if mask is not None:
            rgba = Image.new("RGBA", mask.size, (255, 255, 255, 0))
            rgba.putalpha(mask)
            rgba.save(output / name.replace("attack", "blade_mask"))
        print(f"{name} {art.width}×{art.height}", flush=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Check generated PNG pixels and metadata")
    parser.add_argument("--output", type=Path, default=OUTPUT / "custom_base")
    args = parser.parse_args()
    if args.check:
        with TemporaryDirectory() as staging:
            target = Path(staging)
            write_all(target)
            for generated in sorted(target.iterdir()):
                committed = args.output / generated.name
                if generated.suffix == ".png":
                    identical = Image.open(generated).tobytes() == Image.open(committed).tobytes()
                else:
                    identical = generated.read_bytes() == committed.read_bytes()
                if not identical:
                    raise SystemExit(f"Output differs: {committed}")
    else:
        write_all(args.output)


if __name__ == "__main__":
    main()
