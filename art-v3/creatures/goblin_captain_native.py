"""Crisp, compact four-way pixel animation for the Goblin Captain."""
from __future__ import annotations

from PIL import Image, ImageDraw

CELL = 128
FOOT = 96
DIRECTIONS = ("north", "west", "east", "south")
ACTION_ORDER = ("idle", "walk", "attack", "hit", "death", "charge", "recovery")
FRAME_COUNTS = {"idle": 2, "walk": 4, "attack": 5, "hit": 2, "death": 4, "charge": 3, "recovery": 2}

# A deliberately restrained palette, shared with the companion archer.
INK = "#28312c"
SHADOW = "#45623c"
SKIN_DARK = "#647e47"
SKIN = "#77914c"
SKIN_LIGHT = "#bacb81"
SKIN_HI = "#d0d99c"
LEATHER_DARK = "#49392f"
LEATHER = "#73513a"
LEATHER_LIGHT = "#a7794b"
RUST_DARK = "#663c37"
RUST = "#985144"
RUST_LIGHT = "#c27657"
IRON_DARK = "#454b48"
IRON = "#777d75"
IRON_LIGHT = "#b3b5a1"
GOLD = "#d4a257"
TOOTH = "#e2d2a4"


def _rect(draw: ImageDraw.ImageDraw, box: tuple[int, int, int, int], color: str) -> None:
    draw.rectangle(box, fill=color)


def _poly(draw: ImageDraw.ImageDraw, points: list[tuple[int, int]], color: str) -> None:
    draw.polygon(points, fill=color)


def _front_face(draw: ImageDraw.ImageDraw, direction: str, action: str, frame: int) -> None:
    """Small, broad goblin head with separated eye pixels and an angular jaw."""
    sway = (-1 if frame % 2 else 0) if action == "idle" else 0
    if action == "hit":
        sway = -1 if direction != "east" else 1
    x = 64 + sway

    # The ears grow from the skull outline, with one short gold cartilage notch.
    if direction in ("south", "north"):
        _poly(draw, [(x-11, 53), (x-20, 49), (x-17, 58), (x-10, 60)], INK)
        _poly(draw, [(x-17, 51), (x-12, 55), (x-14, 57)], SKIN)
        _poly(draw, [(x+11, 53), (x+20, 49), (x+17, 58), (x+10, 60)], INK)
        _poly(draw, [(x+17, 51), (x+12, 55), (x+14, 57)], SKIN_LIGHT)
        _rect(draw, (x+15, 53, x+16, 54), GOLD)
    else:
        sign = -1 if direction == "west" else 1
        _poly(draw, [(x+sign*7, 53), (x+sign*18, 49), (x+sign*16, 58), (x+sign*7, 60)], INK)
        _poly(draw, [(x+sign*15, 51), (x+sign*9, 55), (x+sign*12, 57)], SKIN)

    # Skull silhouette, cheek planes, and chin are one continuous shaded shape.
    _poly(draw, [(x-12, 48), (x-8, 45), (x+7, 45), (x+13, 50),
                 (x+13, 61), (x+8, 67), (x-6, 67), (x-13, 62), (x-14, 53)], INK)
    _poly(draw, [(x-10, 49), (x-7, 47), (x+7, 47), (x+10, 51),
                 (x+11, 60), (x+6, 65), (x-5, 65), (x-10, 61)], SKIN_DARK)
    _poly(draw, [(x-7, 49), (x+4, 48), (x+9, 51), (x+8, 59),
                 (x+4, 63), (x-4, 63), (x-8, 58)], SKIN)
    _rect(draw, (x-6, 51, x-2, 54), SKIN_LIGHT)

    # Eye placement respects the true side-facing silhouette.
    if direction == "south":
        # Deep sockets, pale eye whites and tiny amber irises make the face
        # read as a living goblin rather than a blank green mask.
        _rect(draw, (x-8, 54, x-3, 58), INK)
        _rect(draw, (x+3, 54, x+8, 58), INK)
        _rect(draw, (x-7, 55, x-4, 57), SKIN_HI)
        _rect(draw, (x+4, 55, x+7, 57), SKIN_HI)
        _rect(draw, (x-5, 55, x-4, 57), GOLD)
        _rect(draw, (x+4, 55, x+5, 57), GOLD)
        _rect(draw, (x-5, 56, x-5, 57), INK)
        _rect(draw, (x+5, 56, x+5, 57), INK)
        _poly(draw, [(x-3, 57), (x, 58), (x-2, 61), (x-4, 60)], SKIN_DARK)
        _rect(draw, (x-4, 62, x+4, 64), INK)
        _rect(draw, (x-3, 62, x-2, 63), TOOTH)
        _rect(draw, (x+2, 62, x+3, 63), TOOTH)
        _rect(draw, (x-9, 59, x-7, 62), SKIN_DARK)
        _rect(draw, (x+7, 59, x+9, 62), SKIN_DARK)
    elif direction == "north":
        _poly(draw, [(x-7, 55), (x, 53), (x+7, 55), (x+5, 60),
                     (x, 62), (x-5, 60)], SKIN_DARK)
        _rect(draw, (x-3, 57, x+3, 58), SHADOW)
        _rect(draw, (x-1, 58, x+1, 60), SKIN)
    else:
        sign = -1 if direction == "west" else 1
        eye_x = x + sign*7
        _poly(draw, [(x+sign*3, 54), (x+sign*10, 54), (x+sign*11, 57),
                     (x+sign*5, 58)], INK)
        _rect(draw, (eye_x, 55, eye_x, 55), GOLD)
        mouth_left, mouth_right = sorted((x+sign*5, x+sign*10))
        tooth_left, tooth_right = sorted((x+sign*7, x+sign*8))
        _rect(draw, (mouth_left, 61, mouth_right, 62), INK)
        _rect(draw, (tooth_left, 61, tooth_right, 62), TOOTH)


def _helmet(draw: ImageDraw.ImageDraw, direction: str, action: str, frame: int) -> None:
    """Compact domed steel cap with a curved rim and short rust crest."""
    bob = 1 if action == "idle" and frame == 1 else 0
    # Head is composited five pixels lower; keep the visor above the eyes.
    y = 43 + bob
    if direction in ("north", "south"):
        _poly(draw, [(50,y+8),(52,y+5),(56,y+2),(61,y),(67,y),(72,y+2),
                     (76,y+5),(78,y+8),(75,y+10),(54,y+10)], INK)
        _poly(draw, [(53,y+8),(55,y+5),(59,y+3),(64,y+2),(68,y+2),
                     (72,y+4),(75,y+7),(74,y+9),(56,y+9)], IRON_DARK)
        # One curved lit plane follows the crown instead of a pair of flat bars.
        _poly(draw, [(55,y+6),(57,y+4),(60,y+2),(63,y+1),(66,y+2),
                     (69,y+4),(72,y+7),(68,y+6),(65,y+5),(62,y+4),
                     (59,y+5),(57,y+7)], IRON_LIGHT)
        _poly(draw, [(51,y+8),(56,y+8),(62,y+9),(69,y+8),(76,y+8),
                     (74,y+10),(68,y+10),(62,y+10),(56,y+10)], IRON)
        _poly(draw, [(53,y+9),(58,y+9),(63,y+10),(70,y+9),(75,y+9),
                     (71,y+10),(65,y+10),(59,y+10)], IRON_DARK)
        _rect(draw, (62,y+8,64,y+9), GOLD)
    else:
        sign = -1 if direction == "west" else 1
        _poly(draw, [(53,y+8),(55,y+5),(59,y+2),(64,y),(69,y),(74,y+3),
                     (77,y+7),(76,y+10),(57,y+10)], INK)
        _poly(draw, [(56,y+8),(58,y+5),(62,y+3),(66,y+2),(70,y+3),
                     (74,y+6),(74,y+9),(59,y+9)], IRON_DARK)
        _poly(draw, [(58,y+6),(60,y+4),(63,y+2),(66,y+2),(69,y+3),
                     (72,y+6),(68,y+5),(65,y+4),(62,y+4),(60,y+6)], IRON_LIGHT)
        _poly(draw, [(54,y+8),(59,y+8),(65,y+9),(72,y+8),(76,y+8),
                     (74,y+10),(68,y+10),(62,y+10),(57,y+10)], IRON)
        _poly(draw, [(55,y+9),(60,y+9),(66,y+10),(73,y+9),(75,y+9),
                     (71,y+10),(65,y+10),(60,y+10)], IRON_DARK)
        _rect(draw,(63,y+8,65,y+9),GOLD)
        _rect(draw,(70 if sign > 0 else 58,y+6,71 if sign > 0 else 59,y+7),RUST_DARK)
    if direction != "north":
        # Short diagonal crest, tapered and shaded rather than a bright bar.
        _poly(draw, [(61,y+3),(64,y),(68,y+1),(71,y+4),
                     (68,y+3),(65,y+3),(63,y+6)], RUST_DARK)
        _poly(draw, [(64,y+1),(67,y+1),(69,y+3),(66,y+2)], RUST_LIGHT)


def _torso(draw: ImageDraw.ImageDraw, direction: str, action: str, frame: int) -> None:
    walk = action == "walk"
    stride = (1 if frame in (1, 2) else -1) if walk else 0
    brace = action == "charge" and frame == 1
    hit = action == "hit" and frame == 0

    # Short waist and compact cuirass keep the Captain subordinate to the hero.
    _poly(draw, [(52,66),(57,62),(62,63),(68,62),(74,66),(75,73),
                 (73,78),(76,82),(70,84),(65,82),(61,84),(55,82),
                 (52,78),(54,73)], INK)
    _poly(draw, [(54,67),(58,64),(62,65),(68,64),(72,67),(73,73),
                 (71,78),(73,81),(69,82),(65,80),(61,82),(56,80),
                 (54,77),(56,73)], RUST_DARK)
    _poly(draw, [(56,67),(59,65),(62,66),(68,65),(71,68),(71,73),
                 (69,77),(71,80),(68,80),(65,78),(62,80),(57,78),
                 (56,76),(58,72)], RUST)
    # A shaped shoulder yoke flows into a ragged hem along the folded coat.
    _poly(draw, [(56,68),(60,66),(64,68),(68,66),(70,69),
                 (66,72),(62,71),(59,73),(57,71)], RUST_LIGHT)
    _poly(draw, [(58,73),(62,72),(66,73),(69,76),(68,79),
                 (65,78),(63,80),(60,78),(57,79),(57,76)], RUST_DARK)
    _poly(draw, [(59,74),(63,73),(67,75),(68,77),(65,76),
                 (63,78),(60,77)], RUST)
    _poly(draw, [(56,80),(61,81),(64,79),(67,81),(70,80),
                 (73,82),(69,84),(65,82),(61,84),(56,82)], RUST_DARK)
    _poly(draw, [(58,80),(61,82),(64,80),(67,82),(70,81)], RUST_LIGHT)
    _poly(draw, [(60,70),(68,76),(66,78),(58,72)], LEATHER_DARK)
    _poly(draw, [(61,70),(67,76),(66,77),(60,72)], LEATHER_LIGHT)
    _rect(draw, (61, 72, 66, 73), GOLD)
    _rect(draw, (63, 72, 64, 74), LEATHER_LIGHT)

    if direction == "south":
        # Crossed leather sash remains legible across the red officer's coat.
        _poly(draw, [(57, 66), (60, 65), (69, 75), (67, 77)], LEATHER_DARK)
        _poly(draw, [(58, 66), (60, 66), (68, 75), (66, 76)], LEATHER_LIGHT)
        _rect(draw, (59, 69, 67, 70), RUST_LIGHT)
    elif direction == "north":
        _rect(draw, (58, 65, 69, 67), LEATHER_DARK)
        _rect(draw, (60, 69, 67, 71), RUST_DARK)
        _rect(draw, (62, 73, 65, 75), LEATHER_LIGHT)
    else:
        sign = -1 if direction == "west" else 1
        _poly(draw, [(58, 66), (66, 65), (70, 68), (68, 75), (59, 76)], RUST)
        _poly(draw, [(59, 66), (64, 65), (65, 71), (61, 74)], LEATHER_DARK)
        _rect(draw, (65, 72, 68, 73), GOLD)

    # One layered iron pauldron, attached over the arm's shoulder.
    if direction in ("south", "north"):
        _poly(draw, [(67,64),(71,62),(75,65),(78,69),(75,72),
                     (71,71),(68,69),(65,67)], INK)
        _poly(draw, [(68,65),(71,64),(74,66),(76,69),(74,70),
                     (71,69),(68,68)], IRON_DARK)
        _poly(draw, [(69,65),(72,65),(74,67),(72,67),(70,66)], IRON_LIGHT)
        _rect(draw, (73,68,75,69), GOLD)
    else:
        side_x = 70 if direction == "east" else 54
        _poly(draw, [(side_x-3, 64), (side_x+3, 63), (side_x+6, 67),
                     (side_x+4, 71), (side_x-2, 70)], INK)
        _poly(draw, [(side_x-2, 65), (side_x+2, 64), (side_x+4, 67),
                     (side_x+2, 69), (side_x-1, 68)], IRON)
        _rect(draw, (side_x-1, 65, side_x+1, 65), IRON_LIGHT)

    # Skin sleeves are rimmed by the leather bracer, not scattered highlight pixels.
    if direction in ("north", "south"):
        arms = [(49, 66, 54, 77), (73, 68, 78, 78)]
    elif direction == "east":
        arms = [(55, 67, 60, 78), (72, 68, 79, 77)]
    else:
        arms = [(48, 68, 55, 77), (67, 67, 72, 78)]
    for index, box in enumerate(arms):
        x1, y1, x2, y2 = box
        shift = (stride if index == 0 else -stride) * (1 if direction in ("north", "south") else 0)
        if brace and index == 1:
            y1 -= 2
        if hit and index == 1:
            x1 += -1 if direction != "west" else 1
            y1 -= 2
        _rect(draw, (x1+shift, y1, x2+shift, y2), INK)
        _rect(draw, (x1+1+shift, y1, x2-1+shift, y2-2), SKIN_DARK)
        _rect(draw, (x1+2+shift, y1+1, x2-2+shift, y2-4), SKIN)
        _rect(draw, (x1+1+shift, y2-4, x2-1+shift, y2-2), LEATHER_DARK)
        _rect(draw, (x1+2+shift, y2-4, x2-2+shift, y2-4), GOLD)
        _rect(draw, (x1+2+shift, y1+1, x1+2+shift, y1+2), SKIN_LIGHT)
        # Tiny squared fingers indicate a real hand gripping the sword hilt.
        _rect(draw, (x1+1+shift, y2-1, x2-1+shift, y2), SKIN_DARK)

    # Re-layer the metal over the sleeve so the Captain's plated shoulder is
    # visible as fitted armor rather than disappearing beneath the arm.
    if direction in ("north", "south"):
        _poly(draw, [(66,66),(68,63),(72,62),(76,65),(78,69),
                     (76,72),(72,71),(68,69)], IRON_DARK)
        _poly(draw, [(68,66),(70,64),(73,64),(76,67),(76,69),
                     (73,70),(70,68)], IRON)
        _poly(draw, [(69,66),(71,64),(73,65),(74,67),(72,67)], IRON_LIGHT)
        _rect(draw, (73,68,74,69), GOLD)
    else:
        side_x = 70 if direction == "east" else 54
        _poly(draw, [(side_x-3,65),(side_x,63),(side_x+4,65),
                     (side_x+5,69),(side_x+2,72),(side_x-2,70)], IRON_DARK)
        _poly(draw, [(side_x-1,65),(side_x+2,65),(side_x+4,68),
                     (side_x+2,70),(side_x-1,68)], IRON)
        _poly(draw, [(side_x,65),(side_x+2,65),(side_x+3,67),
                     (side_x+1,67)], IRON_LIGHT)
        _rect(draw, (side_x+1,68,side_x+2,69), GOLD)


def _legs(draw: ImageDraw.ImageDraw, action: str, frame: int, direction: str) -> None:
    stride = (2, 1, -1, -2)[frame] if action == "walk" else 0
    crouch = 2 if action == "charge" and frame == 1 else 1 if action == "charge" and frame == 0 else 0
    if action == "attack":
        stride = (-2, -1, 0, 1, 2)[frame]
    if direction in ("north", "south"):
        positions = ((55-stride, 78+crouch), (67+stride, 78+crouch))
    elif direction == "east":
        positions = ((58-stride, 79+crouch), (66+stride, 78+crouch))
    else:
        positions = ((58+stride, 78+crouch), (66-stride, 79+crouch))
    for index, (x, y) in enumerate(positions):
        x2 = x + (6 if direction in ("east", "west") else 7)
        knee = y + (6 if crouch else 8)
        shoe_y = knee + (4 if crouch else 6)
        _rect(draw, (x, y, x2, shoe_y), INK)
        _rect(draw, (x+1, y, x2-1, knee), LEATHER_DARK)
        _rect(draw, (x+2, y+1, x2-2, knee-2), LEATHER)
        _rect(draw, (x+1, knee-1, x2-1, knee+1), IRON_DARK)
        _rect(draw, (x+2, knee, x2-2, knee), IRON_LIGHT)
        _rect(draw, (x-1, shoe_y-1, x2+2, 95), INK)
        _rect(draw, (x, shoe_y-1, x2+1, 93), IRON_DARK)
        _rect(draw, (x+1, shoe_y-2, x2, shoe_y-2), IRON)
        _rect(draw, (x+1, 94, x2, 94), LEATHER_LIGHT)


def _sword(draw: ImageDraw.ImageDraw, direction: str, action: str, frame: int) -> None:
    if action == "death" and frame >= 3:
        return
    side = -1 if direction == "west" else 1
    if action == "attack":
        # Five clear beats. The impact frame extends a clean steel blade through the target.
        poses = {
            "south": [(-1, 73, -55), (2, 68, -35), (9, 65, 0), (15, 68, 42), (7, 72, 18)],
            "north": [(1, 73, 235), (2, 68, 215), (-7, 65, 180), (-14, 68, 138), (-6, 72, 162)],
            "east": [(1, 73, 145), (3, 68, 165), (10, 65, 0), (17, 68, 35), (7, 72, 8)],
            "west": [(-1, 73, 35), (-3, 68, 15), (-10, 65, 180), (-17, 68, 145), (-7, 72, 172)],
        }
        hx, hy, angle = poses[direction][frame]
        _draw_blade(draw, 64+hx, hy, angle, 22)
        return
    if action == "charge":
        # The shoulder drives ahead while the sword stays cocked at the rear hip.
        if direction == "east": hx, hy, angle = 57, 72, 145 if frame == 0 else 5 if frame == 1 else 0
        elif direction == "west": hx, hy, angle = 71, 72, 35 if frame == 0 else 175 if frame == 1 else 180
        elif direction == "north": hx, hy, angle = 72, 72, 215 if frame < 2 else 180
        else: hx, hy, angle = 56, 73, 325 if frame < 2 else 350
        _draw_blade(draw, hx, hy, angle, 26)
        return
    if direction == "south":
        hx, hy, angle = 75, 73, 45
    elif direction == "north":
        hx, hy, angle = 53, 74, 180
    elif direction == "east":
        hx, hy, angle = 77, 74, 0
    else:
        hx, hy, angle = 51, 74, 180
    if action == "walk":
        hy += (frame % 2)
        angle += (3, -4, 4, -3)[frame]
    if action == "hit":
        hx -= side * (2 + frame)
        hy += frame
    if action == "recovery":
        angle += 4 if frame == 0 else -2
    _draw_blade(draw, hx, hy, angle, 25)


def _draw_blade(draw: ImageDraw.ImageDraw, hx: int, hy: int, degrees: float, length: int) -> None:
    """Broad, tapered steel blade with two readable planes and a fitted hilt."""
    import math
    radians = math.radians(degrees)
    ux, uy = math.cos(radians), math.sin(radians)
    px, py = -uy, ux
    tip = (round(hx + ux*length), round(hy + uy*length))
    def at(distance: int, offset: int = 0) -> tuple[int, int]:
        return round(hx+ux*distance+px*offset), round(hy+uy*distance+py*offset)
    # Wider forte at the guard, narrowing gradually to a sharp point.
    outline = [at(3,3), at(8,3), at(length-5,2), tip,
               at(length-4,-1), at(9,-2), at(4,-2)]
    _poly(draw, outline, INK)
    _poly(draw, [at(5,2), at(8,2), at(length-5,1), tip,
                 at(length-4,-1), at(9,-1)], IRON_LIGHT)
    _poly(draw, [at(7,0), at(length-6,0), tip,
                 at(length-4,-1), at(9,-1)], IRON)
    _poly(draw, [at(8,2), at(length-6,1), tip,
                 at(length-5,0)], "#d4d7c6")
    # Guard and wrapped grip share the blade origin.
    gx, gy = round(hx + ux*4), round(hy + uy*4)
    _poly(draw, [(gx-4,gy-1),(gx-2,gy-2),(gx+3,gy-1),
                 (gx+4,gy),(gx+2,gy+2),(gx-3,gy+1)], GOLD)
    _rect(draw, (hx-2, hy-1, hx+1, hy+5), LEATHER_DARK)
    _rect(draw, (hx-1, hy, hx, hy+3), LEATHER_LIGHT)


def render_frame(direction: str, action: str, frame: int) -> Image.Image:
    """Return a single 128px cel with compact standing size and soles at y=96."""
    if direction not in DIRECTIONS or action not in FRAME_COUNTS:
        raise ValueError(f"Unknown captain pose: {direction}/{action}")
    frame = max(0, min(int(frame), FRAME_COUNTS[action] - 1))
    cel = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))

    if action == "death":
        pose = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
        if frame == 0:
            _draw_living(pose, direction, "hit", 0)
            _rect(ImageDraw.Draw(pose), (57, 65, 71, 67), RUST_LIGHT)
        else:
            _draw_fall(pose, direction, frame)
        return pose

    _draw_living(cel, direction, action, frame)
    return cel


def _draw_living(cel: Image.Image, direction: str, action: str, frame: int) -> None:
    _legs(ImageDraw.Draw(cel), action, frame, direction)
    upper = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    draw = ImageDraw.Draw(upper)
    _torso(draw, direction, action, frame)
    head = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    head_draw = ImageDraw.Draw(head)
    _front_face(head_draw, direction, action, frame)
    _helmet(head_draw, direction, action, frame)
    _sword(draw, direction, action, frame)
    upper.alpha_composite(head, (0, 5))
    if action == "charge" and frame == 1:
        # Shift whole source rows toward the leading shoulder. Axial poses
        # move the painted upper body as a unit, with bent knees below it.
        leaning = Image.new("RGBA", (CELL, CELL))
        side = 1 if direction == "east" else -1
        if direction in ("east", "west"):
            for y in range(48, 89):
                shift = side * max(0, (80 - y) // 4)
                leaning.alpha_composite(upper.crop((0, y, CELL, y + 1)), (shift, y))
        else:
            leaning.alpha_composite(upper, (0, 3 if direction == "south" else -2))
        upper = leaning
    cel.alpha_composite(upper)


def _draw_fall(cel: Image.Image, direction: str, frame: int) -> None:
    """Paint the collapse in separate contact poses on the native pixel grid."""
    if frame == 1:
        _draw_living(cel, direction, "charge", 1)
        draw = ImageDraw.Draw(cel)
        x = 67 if direction in ("south", "east") else 60
        _poly(draw, [(x - 4, 83), (x + 4, 83), (x + 7, 92), (x + 4, 95),
                     (x - 3, 95), (x - 5, 91)], INK)
        _poly(draw, [(x - 2, 86), (x + 3, 85), (x + 5, 91),
                     (x + 1, 93), (x - 2, 91)], IRON)
        draw.line([(x - 1, 87), (x + 2, 87)], fill=IRON_LIGHT)
        return

    draw = ImageDraw.Draw(cel)
    side = 1 if direction in ("east", "south") else -1
    lowered = 8 if frame == 3 else 0

    def paint(points, color):
        _poly(draw, [(64 + side * x, y) for x, y in points], color)

    paint([(-22, 84), (-10, 83), (-5, 90), (-12, 94), (-25, 95),
           (-29, 92), (-27, 87)], INK)
    paint([(-23, 86), (-14, 86), (-10, 89), (-15, 92), (-24, 93)], LEATHER)
    paint([(-28, 87), (-23, 85), (-21, 88), (-24, 92), (-28, 92)], IRON_DARK)
    paint([(-28, 89), (-24, 88), (-24, 90), (-28, 91)], IRON_LIGHT)

    chest_y = 76 + lowered // 2
    paint([(-14, 82), (-5, chest_y + 1), (8, chest_y), (15, chest_y + 6),
           (14, 92), (2, 95), (-11, 94), (-16, 89)], INK)
    paint([(-12, 83), (-4, chest_y + 3), (8, chest_y + 2), (12, chest_y + 6),
           (10, 91), (0, 93), (-10, 92), (-13, 88)], RUST_DARK)
    paint([(-8, 84), (-2, chest_y + 3), (7, chest_y + 4), (10, chest_y + 8),
           (5, 89), (-2, 90), (-10, 88)], RUST)
    draw.line([(64 - side * 9, 87), (64 + side * 5, chest_y + 5)], fill=LEATHER_LIGHT, width=2)
    paint([(4, chest_y + 4), (10, chest_y + 2), (14, chest_y + 6),
           (11, chest_y + 10), (5, chest_y + 9)], IRON_DARK)
    draw.line([(64 + side * 6, chest_y + 5), (64 + side * 10, chest_y + 4)], fill=IRON_LIGHT, width=2)

    head_y = 72 + lowered
    paint([(10, head_y + 3), (14, head_y), (23, head_y), (28, head_y + 3),
           (29, head_y + 9), (25, head_y + 13), (17, head_y + 13), (11, head_y + 9)], INK)
    paint([(13, head_y + 3), (17, head_y + 1), (23, head_y + 1), (27, head_y + 4),
           (26, head_y + 6), (15, head_y + 6)], IRON)
    draw.line([(64 + side * 17, head_y + 2), (64 + side * 23, head_y + 2)], fill=IRON_LIGHT)
    paint([(15, head_y + 7), (26, head_y + 7), (26, head_y + 10),
           (22, head_y + 12), (17, head_y + 11)], SKIN)
    draw.line([(64 + side * 21, head_y + 9), (64 + side * 24, head_y + 9)], fill=INK)
    paint([(12, head_y + 6), (8, head_y + 3), (9, head_y + 9), (14, head_y + 10)], SKIN_DARK)
    _draw_blade(draw, 64 + side * 5, 92 if frame == 3 else 91,
                180 if side > 0 else 0, 22)
