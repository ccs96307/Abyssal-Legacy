"""Pixel poses for a left-hand bow and right-hand draw."""

from PIL import Image, ImageDraw

Point = tuple[int, int]
Vector = tuple[float, float]
FACING = {"north": (0, -1), "west": (-1, 0), "east": (1, 0), "south": (0, 1)}
INK = "#251c25"
WOOD_SHADE = "#614039"
WOOD = "#9b643f"
WOOD_LIGHT = "#d5a265"
STRING = "#d6c6a2"

# Carrying the bow and aiming it are distinct poses. Nocking and aiming
# are the two windup cels, followed by release, follow-through, and lowering.
LIFT = (.55, 1, 1, 1, .6, .2)
PULL = (11, 16, 16, 17, 13, 10)
CARRY_GRIP = {"north": (-9, 8), "west": (-12, 7), "east": (13, 8), "south": (10, 8)}
AIM_GRIP = {"north": (-4, -10), "west": (-19, 1), "east": (20, 2), "south": (6, 13)}
REST_HAND = {"north": (5, 10), "west": (3, 9), "east": (-3, 9), "south": (-7, 10)}


def add(point: Point, offset: Point) -> Point:
    return point[0] + offset[0], point[1] + offset[1]


def move(point: Point, axis: Vector, amount: float) -> Point:
    return round(point[0] + axis[0] * amount), round(point[1] + axis[1] * amount)


def mix(first: Vector, second: Vector, amount: float) -> Vector:
    return (first[0] + (second[0] - first[0]) * amount,
            first[1] + (second[1] - first[1]) * amount)


def pixel(point: Vector) -> Point:
    return round(point[0]), round(point[1])


def bow_release_point(direction: str, grip: Point) -> Point:
    """The arrow rest is just above the closed left fingers."""
    return add(grip, (0, -2))


def archer_pose(direction: str, action: str, frame: int,
                right_shoulder: Point, left_shoulder: Point) -> tuple[Point, Point, Point, Point]:
    """Return right elbow, draw hand, left elbow and bow grip in native pixels."""
    axis = FACING[direction]
    side_view = direction in ("east", "west")
    carrying = add(left_shoulder, CARRY_GRIP[direction])
    right_hand = add(right_shoulder, REST_HAND[direction])
    if action == "walk":
        drift = (0, 2, 0, -2)[frame]
        carrying = move(carrying, axis, drift)
        right_hand = move(right_hand, axis, -drift)
    elif action == "hit":
        carrying = move(carrying, axis, -2)
        right_hand = add(right_hand, (0, -2))
    elif action == "attack":
        chest = pixel(mix(right_shoulder, left_shoulder, .5))
        carrying = pixel(mix(carrying, add(chest, AIM_GRIP[direction]), LIFT[frame]))
        rest = bow_release_point(direction, carrying)
        drawing_hand = move(rest, axis, -PULL[frame])
        right_hand = drawing_hand if frame < 4 else pixel(mix(right_hand, drawing_hand, LIFT[frame]))

    left_elbow = pixel(mix(left_shoulder, carrying, .52))
    right_elbow = pixel(mix(right_shoulder, right_hand, .48))
    if side_view:
        left_elbow = add(left_elbow, (0, 3 if action != "attack" else 1))
        right_elbow = add(right_elbow, (0, 3))
    else:
        outside = -1 if direction == "north" else 1
        left_elbow = add(left_elbow, (outside * 3, 1))
        right_elbow = add(right_elbow, (-outside * 3, 1))
    return right_elbow, right_hand, left_elbow, carrying


def draw_archer_weapon(canvas: Image.Image, direction: str, action: str, frame: int,
                       left_hand: Point, right_hand: Point):
    """Paint recurve limbs and the string around the grip shared by the hands."""
    draw = ImageDraw.Draw(canvas)
    attacking = action == "attack"
    lift = LIFT[frame] if attacking else 0
    sign = -1 if direction in ("north", "west") else 1
    forward = mix((sign, 0), FACING[direction], lift)
    limb_axis = mix((.17 * sign, 1), (-.88, .51), lift) if direction in ("north", "south") else (.10 * sign, 1)

    def bow_point(depth: float, span: float) -> Point:
        x = left_hand[0] + depth * forward[0] + span * limb_axis[0]
        y = left_hand[1] + depth * forward[1] + span * limb_axis[1]
        return round(x), round(y)

    # Recurved tips face back towards the target after each limb's main bend.
    # Offset the chord well behind the grip to preserve the open bow silhouette.
    limbs = [(-6, -15), (-9, -12), (-8, -9), (-4, -5), (0, 0),
             (-3, 5), (-7, 9), (-9, 12), (-6, 14)]
    curve = [bow_point(*key) for key in limbs]
    upper, lower = curve[0], curve[-1]
    chord = [upper, right_hand, lower] if attacking and frame < 2 else [upper, lower]
    draw.line(chord, fill=INK, width=2)
    draw.line(chord, fill=STRING)
    draw.line(curve, fill=INK, width=5, joint="curve")
    draw.line(curve, fill=WOOD_SHADE, width=3, joint="curve")
    draw.line(curve, fill=WOOD, width=2, joint="curve")
    draw.line([bow_point(depth + 1, span) for depth, span in limbs[:-1]], fill=WOOD_LIGHT)
    draw.line([bow_point(0, -3), bow_point(0, 3)], fill=WOOD_SHADE, width=4)
    draw.point(bow_point(1, -3), fill=WOOD_LIGHT)
    draw.point(bow_point(1, 3), fill=WOOD_LIGHT)

    # During windup one nocked shaft shares both the draw hand and arrow rest.
    # The live projectile takes over on the following cel.
    if attacking and frame < 2:
        tip = move(bow_release_point(direction, left_hand), FACING[direction], 4)
        draw.line([right_hand, tip], fill=INK, width=3)
        draw.line([right_hand, tip], fill="#e8d5ac")
        draw.point(tip, fill="#a8b8ba")
