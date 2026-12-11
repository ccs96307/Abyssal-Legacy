"""Steel, bronze and carved ash accents for the shared skeleton anatomy."""

import math
from dataclasses import dataclass

from PIL import ImageDraw

from skeleton_warrior_art import add, pixels


INK = "#212127"
STEEL = ("#383943", "#53555f", "#676975", "#858892", "#a6a9af", "#c3c1bc")
BRONZE = ("#48332c", "#76513a", "#a06e43", "#bf935a", "#deb678")
WOOD = ("#3b2724", "#5d3d2e", "#80563b", "#a27048")
IVORY = ("#695646", "#a58a6a", "#d4bb96", "#f0dfba")
TEAL = ("#273b3f", "#356269", "#648e8a", "#8caca0")


def paint_polygon(draw, points, fill):
    draw.polygon([pixels(point) for point in points], fill=fill)


def paint_line(draw, points, fill, weight=.3):
    draw.line([pixels(point) for point in points], fill=fill, width=max(1, pixels((weight,))[0]))


def facet(draw, origin, points, fill, sign=1):
    paint_polygon(draw, [add(origin, (x * sign, y)) for x, y in points], fill)


def rivet(draw, point, radius=.55):
    x, y = point
    draw.ellipse(pixels((x-radius, y-radius, x+radius, y+radius)), fill=BRONZE[0])
    draw.ellipse(pixels((x-radius*.65, y-radius*.72, x+radius*.42, y+radius*.38)), fill=BRONZE[3])
    draw.point(pixels((x-.18, y-.25)), fill=BRONZE[4])


# Angles and reach are measured in the screen projection. Each contact
# follows the directional sweep while both hands stay on the same handle.
REST = {
    "south": ((32.2, 38.2), -22),
    "north": ((32.0, 35.5), -154),
    "east": ((34.4, 36.2), -54),
    "west": ((29.6, 36.2), -126),
}
SWEEP = {
    "south": ((-34, 1, -1), (-69, .5, -7), (-117, -2, -9), (151, -4, -4),
              (66, 1.8, 3), (44, 3.5, 3), (16, 2, 1), (-13, 0, 0)),
    "north": ((-154, 0, 0), (168, -1, -2), (127, 1, -2), (32, 3, -4),
              (-66, 2.6, -8), (-125, -3, -5), (-146, -2, -2), (-154, 0, 0)),
    "east": ((-61, 0, 0), (-101, -2, -6), (-133, -5, -8), (-91, -2, -6),
             (-7, 5, -2), (36, 5, 3), (13, 2, 2), (-37, 0, 0)),
    "west": ((-119, 0, 0), (-79, 2, -6), (-47, 5, -8), (-89, 2, -6),
             (-173, -5, -2), (144, -5, 3), (167, -2, 2), (-143, 0, 0)),
}


@dataclass(frozen=True)
class GlaivePose:
    grip: tuple[float, float]
    angle: float
    right: tuple[float, float]
    left: tuple[float, float]
    right_elbow: tuple[float, float]
    left_elbow: tuple[float, float]


def guardian_pose(facing, action, frame, center, right_shoulder, left_shoulder):
    rest_grip, rest_angle = REST[facing]
    grip = add(center, rest_grip)
    if action == "attack":
        angle, dx, dy = SWEEP[facing][frame]
        grip = add(grip, (dx, dy))
    elif action == "walk":
        angle = rest_angle + (0, 5, 0, -4)[frame]
        grip = add(grip, (0, (0, .35, 0, -.35)[frame]))
    elif action == "hit":
        angle = rest_angle + (-9, 4)[frame]
        grip = add(grip, (0, (-1.4, .6)[frame]))
    else:
        angle = rest_angle + (0, 1.4, 2.5, 1.4)[frame % 4]

    angle = math.radians(angle)
    u, v = math.cos(angle), math.sin(angle)
    right_distance = 3.8 if facing in ("west", "north") else -3.8
    right = add(grip, (u * right_distance, v * right_distance))
    left = add(grip, (-u * right_distance, -v * right_distance))

    def elbow(shoulder, hand, side):
        return (shoulder[0] * .59 + hand[0] * .41 + side * 2.0,
                shoulder[1] * .52 + hand[1] * .48 + 2.0)

    handed_side = 1 if facing == "north" else -1
    return GlaivePose(grip, angle, right, left, elbow(right_shoulder, right, handed_side),
                      elbow(left_shoulder, left, -handed_side))


def draw_glaive(canvas, pose):
    draw = ImageDraw.Draw(canvas)
    ux, uy = math.cos(pose.angle), math.sin(pose.angle)

    def axis(point):
        x, y = point
        return add(pose.grip, (x * ux - y * uy, x * uy + y * ux))

    def blade(fill, *points):
        paint_polygon(draw, [axis(point) for point in points], fill)

    def edge(fill, weight, *points):
        paint_line(draw, [axis(point) for point in points], fill, weight)

    blade(INK, (-19, -1.4), (11, -1.25), (12, 1.2), (-19, 1.35), (-20.1, 0))
    blade(WOOD[1], (-19.1, -.89), (11.3, -.8), (11, .85), (-19.1, .85))
    edge(WOOD[3], .29, (-18.6, -.54), (-7.1, -.55), (-5.7, -.32), (11, -.59))
    edge(WOOD[0], .36, (-18.6, .58), (-7, .46), (3, .65), (10.5, .5))

    blade(INK, (-20.1, -1.45), (-16.8, -1.45), (-16.6, 1.5), (-20.1, 1.5), (-20.85, 0))
    blade(BRONZE[1], (-20.1, -.96), (-17.15, -.94), (-17.15, .97), (-20.1, 1.01), (-20.45, 0))
    edge(BRONZE[3], .32, (-20.1, -.77), (-17.4, -.78))
    for x in (-8.1, -6.9, -5.7, -4.5, -3.3, -2.1, -.9, .3, 1.5, 2.7, 3.9, 5.1, 6.3, 7.5):
        edge(WOOD[0], .44, (x-.28, -.8), (x+.33, .65))
        edge(WOOD[3], .22, (x+.13, -.79), (x+.5, .18))

    blade(INK, (9.6, -2), (13.2, -2.1), (13.2, 2.05), (9.6, 2.1))
    blade(BRONZE[1], (10, -1.57), (13.4, -1.6), (13.4, 1.65), (10, 1.6))
    edge(BRONZE[4], .4, (10.3, -1.28), (13.4, -1.26))
    edge(BRONZE[3], .5, (11.35, -1.5), (11.35, 1.3))

    blade(INK, (12.8, -1.9), (16.8, -3.8), (20.1, -4.3), (28.7, -2.2),
          (25.2, -.9), (23.7, 1.5), (19.8, 3.1), (15.7, 2.7), (12.7, 1.6))
    blade(STEEL[0], (13.15, -1.61), (16.95, -3.4), (20.09, -3.85), (27.85, -2.24),
          (24.85, -1.05), (23.43, 1.19), (19.77, 2.66), (15.82, 2.27), (13.13, 1.21))
    blade(STEEL[2], (14.16, -1.38), (17.31, -2.64), (20.1, -2.76), (25.9, -2.05),
          (24.1, -.95), (20.25, -.31), (17.2, .71), (14.22, .86))
    blade(STEEL[3], (17.03, -2.75), (20.1, -3.57), (27.42, -2.21), (24.55, -1.79),
          (20.05, -2.22), (17.19, -1.93))
    blade(STEEL[1], (15.88, 1.27), (20.27, -.31), (24.85, -1.05),
          (23.1, 1.09), (19.78, 2.59), (16.1, 2.12))
    edge(STEEL[5], .34, (16.91, -3.22), (19.82, -3.63), (22.28, -3.22), (23.67, -2.88))
    edge(STEEL[4], .36, (19.28, 2.33), (21.26, 1.72), (23.1, .98), (24.55, -.76))
    blade(STEEL[4], (18.68, -1.41), (22.1, -2.02), (24.11, -1.87), (21.13, -1.25), (18.08, -.69))
    for x, y in ((16.0, .47), (18.04, .63), (21.07, -.42)):
        blade(BRONZE[2], (x-.29, y), (x, y-.38), (x+.33, y-.09), (x+.06, y+.24))


def draw_guardian_grip(canvas, center, angle, dim=False):
    draw = ImageDraw.Draw(canvas)
    u, v = math.cos(angle), math.sin(angle)

    def knuckle(x, y):
        return add(center, (x*u-y*v, x*v+y*u))

    paint_polygon(draw, [knuckle(x, y) for x, y in ((-1.69, -.94), (-.9, -1.74), (.87, -1.64),
                  (1.46, -.64), (1.38, .82), (.75, 1.53), (-.94, 1.25), (-1.7, .44))], INK)
    paint_polygon(draw, [knuckle(x, y) for x, y in ((-1.31, -.81), (-.76, -1.35), (.77, -1.28),
                  (1.06, -.58), (1.04, .72), (.55, 1.18), (-.62, .88), (-1.26, .43))], IVORY[1 if dim else 2])
    for x in (-.7, .03, .65):
        paint_line(draw, [knuckle(x, -.96), knuckle(x+.06, -.48), knuckle(x-.03, .2)],
                   IVORY[2 if dim else 3], .33)
        paint_line(draw, [knuckle(x-.24, .45), knuckle(x+.18, .64)], IVORY[0], .2)


def draw_guardian_pauldron(canvas, shoulder, side, far=False):
    draw = ImageDraw.Draw(canvas)
    origin = add(shoulder, (side * 1.10, -.82))
    outline = ((-2.7, -2.9), (.1, -4.11), (3.25, -3.25), (5.25, -1.88), (5.95, .29),
               (5.05, 2.58), (3.68, 3.62), (.12, 3.1), (-2.73, 1.74))
    facet(draw, origin, outline, INK, side)
    facet(draw, origin, ((-2.31, -2.55), (.1, -3.7), (3.1, -2.88), (4.93, -1.61),
                         (5.53, .25), (4.83, 2.31), (3.59, 3.2), (.25, 2.75), (-2.31, 1.51)),
          BRONZE[1], side)
    facet(draw, origin, ((-1.97, -2.14), (.2, -3.13), (2.86, -2.37), (4.33, -1.22),
                         (4.96, .38), (4.39, 1.89), (3.4, 2.55), (.37, 2.21), (-1.97, 1.16)),
          STEEL[1 if far else 2], side)
    facet(draw, origin, ((-1.41, -1.99), (.1, -2.8), (2.76, -2.14), (3.31, -1.71),
                         (2.91, -.1), (.52, -.64), (-1.6, .2)), STEEL[2 if far else 3], side)
    facet(draw, origin, ((2.91, -.1), (3.31, -1.71), (4.33, -1.22),
                         (4.96, .38), (4.39, 1.89), (3.4, 2.55), (1.8, 2.4)),
          STEEL[0 if far else 1], side)
    facet(draw, origin, ((-1.84, -2.11), (.11, -2.94), (1.55, -2.59), (.04, -2.4),
                         (-.49, -2.05), (-1.53, -1.86)), STEEL[3 if far else 4], side)
    for dx, dy in ((.3, -.72), (3.6, .75)):
        rivet(draw, add(origin, (dx*side, dy)), .56)


def draw_guardian_circlet(canvas, facing, center):
    draw = ImageDraw.Draw(canvas)
    band = {
        "south": ((26.17, 15.48), (28.35, 14.82), (30.78, 15.05), (32.36, 13.98),
                  (34.1, 15.05), (37.43, 15.06), (38.24, 15.58)),
        "north": ((27.1, 15.95), (30.1, 15.4), (34.8, 15.37), (38.2, 15.93)),
        "east": ((26.73, 15.47), (30.41, 15.2), (33.99, 15.91), (37.59, 16.25)),
        "west": ((26.16, 15.98), (29.76, 15.66), (33.12, 15.12), (36.14, 15.49)),
    }[facing]
    points = [add(center, point) for point in band]
    paint_line(draw, points, INK, 1.81)
    paint_line(draw, points, BRONZE[1], 1.31)
    paint_line(draw, [add(point, (0, -.31)) for point in points], BRONZE[3], .42)
    if facing == "south":
        origin = add(center, (32.4, 15.03))
        facet(draw, origin, ((0, -1.54), (1.45, 0), (0, 1.45), (-1.45, 0)), BRONZE[0])
        facet(draw, origin, ((0, -1.14), (.94, 0), (0, .94), (-.94, 0)), TEAL[1])
        facet(draw, origin, ((0, -.84), (.1, .21), (-.67, -.01)), TEAL[3])


def draw_tomb_ward(canvas, facing, center):
    draw = ImageDraw.Draw(canvas)
    if facing == "north":
        # The back shows the two leather straps without duplicating the medallion.
        for a, b in (((28.4, 25.8), (34.3, 32.1)), ((35.9, 25.8), (29.9, 32.3))):
            strap = [add(center, a), add(center, b)]
            paint_line(draw, strap, INK, 1.1)
            paint_line(draw, strap, BRONZE[1], .66)
        return

    sign = -1 if facing == "west" else 1
    anchor = {"south": (31.8, 31.6), "east": (34.7, 31.3), "west": (27.25, 31.3)}[facing]
    origin = add(center, anchor)
    width = 1 if facing == "south" else .58
    chain = [add(origin, (x * width * sign, y)) for x, y in ((-3.9, -7.0), (-2.1, -4.0),
                                                            (0, -1.8), (2.2, -4.1), (3.8, -7.0))]
    paint_line(draw, chain, INK, .76)
    paint_line(draw, chain, BRONZE[3], .30)

    def emblem(points, color):
        facet(draw, origin, [(x * width, y) for x, y in points], color, sign)

    emblem(((-2.85, -1.76), (0, -3.0), (2.85, -1.76), (2.35, 1.32),
            (0, 3.15), (-2.35, 1.32)), INK)
    emblem(((-2.3, -1.40), (0, -2.45), (2.29, -1.4), (1.96, 1.1),
            (0, 2.56), (-1.91, 1.12)), BRONZE[2])
    emblem(((-1.68, -.95), (0, -1.78), (1.68, -.95), (1.45, .84),
            (0, 1.84), (-1.42, .84)), STEEL[1])
    emblem(((0, -1.16), (.95, 0), (0, 1.15), (-.95, 0)), TEAL[2])
    emblem(((0, -.93), (.28, -.14), (-.56, .07)), TEAL[3])
