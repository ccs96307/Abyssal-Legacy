"""Draw the Mimic's side end-board, jaws and rear hinge at native resolution."""

import math
from dataclasses import dataclass

from PIL import Image, ImageDraw

INK = "#241510"
GRAIN = ("#48291e", "#613724", "#7c4b2d", "#925c36", "#ad7346")
BRASS = ("#463022", "#755031", "#9d6d3b", "#c19051", "#deb478")
GUM = ("#2d1517", "#4a2020", "#703032", "#9d4d47")
IVORY = ("#9a7350", "#bf9b6c", "#e1c58e", "#fae4b0")
HINGE = (94, 66)


@dataclass(frozen=True)
class Pose:
    gape: int
    forward: int = 0
    lift: int = 0
    reach: float = 1
    step: int = 0
    alive: bool = True


POSES = {
    "active_idle": (Pose(3), Pose(5, lift=1), Pose(6, lift=1), Pose(4)),
    "walk": (Pose(16, step=-3), Pose(13, lift=1, step=-1), Pose(17, step=3), Pose(14, lift=1, step=1)),
    "charge": (Pose(6), Pose(19, -2), Pose(32, -4, -1), Pose(36, -5, -2)),
    # Rock back and lift the lid, thrust the end-board, then bring the
    # upper row down onto the lower row at the committed contact frame.
    "attack": (Pose(25, -4, -1), Pose(35, -2, 1), Pose(38, 3, 3, 1.05),
               Pose(19, 9, 2, 1.10), Pose(14, 5, 1, 1.05), Pose(16, 2)),
    "recovery": (Pose(18, 3), Pose(16, 1), Pose(14), Pose(10), Pose(7), Pose(5)),
    "hit": (Pose(12, -3, 1), Pose(7, 1)),
    "death": (Pose(27, -1), Pose(31, 1, -1), Pose(18, 1, -3),
              Pose(8, -1, -5, alive=False), Pose(3, 0, -7, alive=False), Pose(0, 0, -8, alive=False)),
}


class ProfilePaint:
    def __init__(self, draw, project):
        self.draw = draw
        self.project = project

    def shape(self, points, colour):
        self.draw.polygon([self.project(x, y) for x, y in points], fill=colour)

    def line(self, points, colour, width=1):
        self.draw.line([self.project(x, y) for x, y in points], fill=colour, width=width, joint="curve")

    def rivet(self, x, y):
        px, py = self.project(x, y)
        self.draw.ellipse((px - 2, py - 2, px + 2, py + 2), fill=BRASS[0])
        self.draw.rectangle((px - 1, py - 1, px + 1, py + 1), fill=BRASS[2])
        self.draw.point((px - 1, py - 1), fill=BRASS[4])


def paint_base(paint):
    # The end-board is the whole visible base in profile. Its front is the
    # left edge of this drawing, with the back hinge on the far right.
    paint.shape(((-64, -5), (-50, -3), (-24, -2), (1, -4), (4, -1), (4, 19),
                 (1, 23), (-10, 25), (-55, 26), (-64, 23), (-68, 19), (-68, 2)), INK)
    paint.shape(((-65, -3), (-51, 0), (-23, 1), (1, -2), (2, 2),
                 (2, 18), (-3, 21), (-10, 23), (-55, 24), (-64, 21), (-66, 18), (-66, 2)), GRAIN[1])
    paint.shape(((-65, 0), (-54, 3), (-22, 4), (1, 1), (1, 6),
                 (-17, 9), (-39, 8), (-61, 9), (-65, 6)), GRAIN[2])
    paint.shape(((-65, 12), (-46, 10), (-35, 12), (-15, 11), (2, 9), (2, 13),
                 (-19, 16), (-39, 15), (-63, 17)), GRAIN[2])
    paint.shape(((-63, 17), (-37, 15), (-25, 17), (-8, 16), (2, 13), (2, 18),
                 (-9, 23), (-55, 24), (-63, 22)), GRAIN[0])
    paint.line(((-63, 5), (-52, 5), (-44, 6), (-25, 5), (-10, 6), (-2, 4)), GRAIN[0], 2)
    paint.line(((-63, 13), (-49, 11), (-34, 13), (-21, 12), (-7, 13), (-2, 11)), GRAIN[0], 2)
    paint.line(((-61, 7), (-53, 7), (-45, 8), (-29, 8), (-24, 7)), GRAIN[3])
    paint.line(((-53, 16), (-39, 15), (-33, 17), (-17, 16), (-11, 15)), GRAIN[3])
    paint.line(((-60, 20), (-45, 21), (-37, 19), (-30, 19)), GRAIN[1])
    # The curl of the grain breaks up the uninterrupted timber side.
    paint.line(((-43, 11), (-39, 9), (-34, 9), (-30, 11), (-34, 12), (-39, 12), (-43, 11)), GRAIN[0])
    paint.line(((-38, 10), (-35, 10), (-34, 11)), GRAIN[3])
    paint.shape(((-65, -5), (-55, -2), (-32, 0), (-13, -1), (1, -4), (3, -1),
                 (-1, 3), (-29, 6), (-56, 4), (-65, 1)), BRASS[1])
    paint.line(((-64, -3), (-54, 0), (-31, 2), (-10, 0), (0, -2)), BRASS[3], 2)
    paint.line(((-62, -3), (-56, -2), (-50, -1)), BRASS[4])
    for x in (-58, -8):
        paint.shape(((x - 3, 2), (x + 3, 3), (x + 3, 23), (x - 2, 24), (x - 4, 21)), BRASS[0])
        paint.shape(((x - 2, 3), (x + 1, 4), (x + 1, 21), (x - 2, 22), (x - 3, 20)), BRASS[2])
        paint.line(((x - 2, 5), (x - 2, 16), (x - 1, 20)), BRASS[3])
        paint.rivet(x - 1, 7)
        paint.rivet(x - 1, 19)
    paint.line(((-58, 24), (-18, 24), (-8, 22)), GRAIN[0], 2)


def paint_lid(paint):
    # The arched end of the lid rotates as one piece about the rear pin.
    # Its bottom edge is a single side jaw pointing left in every open cel.
    paint.shape(((-66, -1), (-65, -11), (-60, -19), (-49, -24), (-33, -26),
                 (-17, -23), (-6, -17), (2, -8), (3, -1), (-2, 4), (-23, 4),
                 (-40, 3), (-57, 1), (-64, 3)), INK)
    paint.shape(((-64, -2), (-63, -10), (-58, -17), (-48, -22), (-32, -24),
                 (-18, -21), (-7, -15), (0, -7), (1, -1), (-3, 2), (-22, 2),
                 (-44, 1), (-57, -1), (-63, 1)), GRAIN[1])
    paint.shape(((-63, -9), (-58, -16), (-48, -21), (-32, -23), (-17, -20),
                 (-8, -14), (-13, -12), (-27, -15), (-48, -14), (-59, -9)), GRAIN[3])
    paint.shape(((-61, -7), (-50, -12), (-37, -14), (-22, -13), (-9, -11), (-3, -6),
                 (-11, -3), (-27, -6), (-49, -5), (-58, -2)), GRAIN[2])
    paint.line(((-62, -9), (-50, -14), (-40, -16), (-24, -15), (-11, -12), (-3, -7)), GRAIN[0], 2)
    paint.line(((-58, -6), (-46, -9), (-37, -10), (-30, -9), (-21, -9), (-11, -7)), GRAIN[3])
    paint.line(((-58, -17), (-50, -21), (-37, -23), (-29, -22), (-22, -21)), GRAIN[4])
    paint.line(((-49, -4), (-41, -5), (-31, -4), (-29, -5), (-20, -4)), GRAIN[0])
    paint.line(((-61, -3), (-47, -1), (-23, 0), (-9, -1), (-2, -3)), BRASS[0], 3)
    paint.line(((-61, -3), (-48, -2), (-26, -1), (-14, -2), (-7, -3)), BRASS[2])
    for strap in (
        ((-59, -18), (-53, -20), (-53, -16), (-55, -12), (-56, -5), (-55, 1), (-61, 0), (-61, -8)),
        ((-18, -22), (-12, -19), (-11, -15), (-11, -8), (-10, 0), (-16, 1), (-17, -8), (-16, -15)),
    ):
        paint.shape(strap, BRASS[0])
        paint.line((strap[0], strap[-1], strap[-2]), BRASS[2], 2)
        paint.line((strap[1], strap[2], strap[3], strap[4]), BRASS[3], 2)
        paint.line((strap[1], strap[2]), BRASS[4])
        paint.rivet(*strap[4])


def paint_teeth(paint, row, downward):
    sign = 1 if downward else -1
    for x, root, height, width in row:
        tip = x + (1 if downward else 2)
        paint.shape(((x - width, root - sign), (x + width, root), (tip + 1, root + sign * (height - 2)),
                     (tip, root + sign * height), (x - 1, root + sign * (height - 2))), GUM[0])
        paint.shape(((x - width + 1, root), (x + width - 1, root + sign), (tip, root + sign * (height - 1)),
                     (x, root + sign * (height - 2))), IVORY[1])
        paint.line(((x - 1, root + sign), (tip, root + sign * (height - 2))), IVORY[2])


def draw_profile(action, frame, direction, cell_size):
    pose = POSES[action][frame]
    cell = Image.new("RGBA", (cell_size, cell_size))
    draw = ImageDraw.Draw(cell)
    hinge_x = HINGE[0] - pose.forward
    hinge_y = HINGE[1] - pose.lift
    angle = math.radians(pose.gape)
    sine, cosine = math.sin(angle), math.cos(angle)

    def project(x, y):
        return round(hinge_x + x), round(hinge_y + y)

    def lower_point(x, y):
        return project(x * pose.reach, y)

    def lid_point(x, y):
        x *= pose.reach
        return project(x * cosine - y * sine, x * sine + y * cosine)

    base = ProfilePaint(draw, lower_point)
    lid = ProfilePaint(draw, lid_point)
    if action == "walk":
        for x, stride in ((-48, pose.step), (-17, -pose.step)):
            base.shape(((x-5, 19), (x+4, 20), (x+5+stride, 26), (x+4+stride, 30+pose.lift),
                        (x-5+stride, 30+pose.lift), (x-5+stride, 27)), INK)
            base.line(((x-2, 22), (x+1+stride, 27), (x-2+stride, 29+pose.lift)), GRAIN[3], 2)
    if pose.gape > 7:
        # The small triangular cheek originates at the live hinge. The
        # empty wedge in front opens toward the target rather than the camera.
        upper_cheek = lid_point(-30, 3)
        lower_cheek = lower_point(-36, -1)
        cheek = [upper_cheek, lid_point(-20, 4), project(-2, -4), project(4, 3),
                 lower_point(-17, 5), lower_cheek, lower_point(-32, -7)]
        draw.polygon(cheek, fill=GUM[0], outline=INK)
        draw.line([upper_cheek, lower_point(-28, -6), lower_point(-29, -1)], fill=GUM[2], width=2)
        draw.line([lid_point(-19, 4), lower_point(-17, 4)], fill=GUM[1], width=2)
    if pose.gape >= 11:
        paint_teeth(base, ((-59, -3, 8, 3), (-50, -1, 7, 2), (-42, 0, 6, 2),
                           (-34, 1, 5, 2), (-26, 1, 4, 2)), False)
        paint_teeth(lid, ((-59, 0, 8, 3), (-50, 1, 7, 2), (-42, 2, 6, 2),
                          (-34, 3, 4, 2), (-26, 3, 4, 2)), True)
    paint_base(base)
    paint_lid(lid)
    if pose.alive:
        # Only the eye on the visible cheek is drawn in a profile.
        eye = lid_point(-45, -3)
        draw.ellipse((eye[0]-4, eye[1]-2, eye[0]+4, eye[1]+2), fill="#37191a")
        draw.line((eye[0]-2, eye[1], eye[0]+2, eye[1]), fill=GUM[3], width=2)
        draw.point((eye[0], eye[1]), fill="#f1a367" if frame % 2 else "#ffd296")
    base.shape(((-5, -3), (2, -6), (6, -4), (7, 3), (3, 8), (-4, 6), (-7, 2)), INK)
    base.shape(((-4, -2), (2, -4), (4, -3), (5, 3), (2, 6), (-3, 5), (-5, 2)), BRASS[2])
    base.line(((-3, -2), (1, -3), (3, -2)), BRASS[4])
    base.rivet(0, 1)
    if direction == "east":
        return cell.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return cell
