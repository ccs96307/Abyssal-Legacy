"""Generate the original four-direction Cave Troll action atlas and source contact sheet."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[3]
ATLAS = ROOT / "godot/Assets/Art/CreaturesV3/cave_troll_actions.png"
MANIFEST = ROOT / "godot/Assets/Art/CreaturesV3/manifest.json"
CONTACT = ROOT / "release/reviews/20261211-cave-troll/cave_troll_contact.png"
CELL = 160
FOOT_Y = 112
DIRECTIONS = ["north", "west", "east", "south"]
ACTIONS = ["idle", "walk", "attack", "mend", "recovery", "hit", "death"]
FRAMES = {"idle": 4, "walk": 6, "attack": 8, "mend": 8, "recovery": 6, "hit": 3, "death": 8}
FPS = {"idle": 4.5, "walk": 8, "attack": 12, "mend": 8, "recovery": 8, "hit": 12, "death": 7}

# High-contrast forest palette with clean outlines, warm leather and jade healing light.
INK = (24, 30, 24, 255)
DARK = (39, 54, 35, 255)
SHADOW = (54, 77, 45, 255)
SKIN = (82, 111, 54, 255)
MID = (113, 143, 66, 255)
LIGHT = (154, 177, 84, 255)
HIGHLIGHT = (194, 205, 119, 255)
BELLY = (130, 128, 83, 255)
BELLY_LIGHT = (165, 157, 105, 255)
LEATHER = (103, 62, 39, 255)
LEATHER_LIGHT = (153, 97, 49, 255)
LEATHER_HI = (190, 132, 67, 255)
METAL = (101, 111, 103, 255)
METAL_LIGHT = (160, 167, 148, 255)
CLUB_DARK = (71, 47, 29, 255)
CLUB = (120, 76, 39, 255)
CLUB_LIGHT = (171, 119, 61, 255)
JADE = (101, 230, 158, 255)
JADE_LIGHT = (185, 255, 207, 255)

def poly(draw, points, fill, outline=INK, width=2):
    draw.polygon(points, fill=fill)
    if outline:
        draw.line(points + [points[0]], fill=outline, width=width, joint="curve")

def line(draw, points, fill, width=2):
    draw.line(points, fill=fill, width=width, joint="curve")

def limb(draw, points, width, base=SKIN, light=MID):
    line(draw, points, INK, width + 4)
    line(draw, points, base, width)
    # Compact highlights follow the top edge of the arm/leg.
    if len(points) >= 2:
        p0, p1 = points[0], points[1]
        line(draw, [p0, p1], light, max(1, width // 3))

def draw_club(draw, hand, direction, swing):
    """A single continuous, tightly gripped knotted club, animated through the action."""
    hx, hy = hand
    # Club direction and length by pose. Coordinates refer to the hand's point.
    if swing == "overhead":
        end = (hx + 19, hy - 39)
        joint = (hx + 11, hy - 22)
    elif swing == "impact":
        vectors = {
            "south": (2, 23), "north": (-2, -23), "east": (23, 4), "west": (-23, 4)
        }
        vx, vy = vectors[direction]
        end = (hx + vx, hy + vy)
        joint = (hx + int(vx * .56), hy + int(vy * .56))
    elif swing == "follow":
        vectors = {
            "south": (31, 15), "north": (-31, 15), "east": (-19, 22), "west": (19, 22)
        }
        vx, vy = vectors[direction]
        end = (hx + vx, hy + vy)
        joint = (hx + int(vx * .6), hy + int(vy * .6))
    elif swing == "rest":
        vectors = {
            "south": (19, 15), "north": (-19, 15), "east": (-20, 14), "west": (20, 14)
        }
        vx, vy = vectors[direction]
        end = (hx + vx, hy + vy)
        joint = (hx + int(vx * .58), hy + int(vy * .58))
    else:
        # Idle club held diagonally beside the torso.
        vectors = {"south": (25, 16), "north": (-25, 16), "east": (-24, 8), "west": (24, 8)}
        vx, vy = vectors[direction]
        end = (hx + vx, hy + vy)
        joint = (hx + int(vx * .55), hy + int(vy * .55))

    # Stick from hand to head; broad knotted head is not a separate, floating prop.
    line(draw, [hand, joint, end], CLUB_DARK, 12)
    line(draw, [hand, joint, end], CLUB, 8)
    line(draw, [hand, joint, end], CLUB_LIGHT, 2)
    ex, ey = end
    # A double knot wraps the striking end, with stepped wood facets.
    ax, ay = joint
    vx, vy = ex - ax, ey - ay
    length = max(1, (vx * vx + vy * vy) ** .5)
    px, py = -vy / length, vx / length
    head = [(round(ex + px * 8), round(ey + py * 8)),
            (round(ex + vx * .22 + px * 11), round(ey + vy * .22 + py * 11)),
            (round(ex + vx * .22 - px * 11), round(ey + vy * .22 - py * 11)),
            (round(ex - px * 8), round(ey - py * 8)),
            (round(ex - vx * .17 - px * 10), round(ey - vy * .17 - py * 10)),
            (round(ex - vx * .17 + px * 10), round(ey - vy * .17 + py * 10))]
    poly(draw, head, CLUB, CLUB_DARK, 3)
    # Bark patches, a broken twig and wrapped leather below the head.
    for t, color in ((.22, CLUB_LIGHT), (.58, CLUB_DARK)):
        x, y = round(ax + vx * t), round(ay + vy * t)
        line(draw, [(x - round(px * 4), y - round(py * 4)),
                    (x + round(px * 4), y + round(py * 4))], LEATHER_LIGHT, 3)
    line(draw, [(round(ex - px * 3), round(ey - py * 3)),
                (round(ex - vx * .2 + px * 3), round(ey - vy * .2 + py * 3))], CLUB_LIGHT, 2)
    twig = (ex + round(px * 8), ey + round(py * 8))
    line(draw, [twig, (twig[0] + round(px * 6), twig[1] + round(py * 6))], CLUB_LIGHT, 2)

def pose(action: str, frame: int, direction: str) -> Image.Image:
    image = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    d = ImageDraw.Draw(image)
    side = direction in ("east", "west")
    facing = 1 if direction in ("east", "south") else -1
    stride = [0, 2, 3, 0, -3, -2][frame % 6] if action == "walk" else 0
    bob = [0, -1, -2, -1][frame % 4] if action == "idle" else 0
    torso_shift = 0
    club_mode = "idle"
    kneel = 0
    damage_shift = 0
    if action == "attack":
        club_mode = "overhead" if frame <= 2 else "impact" if frame == 3 else "follow" if frame <= 5 else "rest"
        bob = [-2, -4, -6, -2, 1, 2, 0, 0][frame]
        torso_shift = [0, -1, -3, 1, 3, 2, 0, 0][frame]
    elif action == "mend":
        kneel = [0, 3, 7, 11, 13, 13, 9, 4][frame]
        bob = 0
        club_mode = "rest"
    elif action == "recovery":
        kneel = [7, 6, 4, 2, 1, 0][frame]
        club_mode = "rest"
    elif action == "hit":
        damage_shift = [-3, 3, 1][frame]
        bob = [-2, 1, 0][frame]
    elif action == "death":
        kneel = [0, 4, 10, 17, 23, 25, 27, 29][frame]
        torso_shift = [0, 2, 5, 7, 8, 6, 4, 2][frame]
        club_mode = "rest"

    cx = 80 + stride + damage_shift + torso_shift
    top = 32 + bob + kneel
    # Place the heavy silhouette on a consistent foot line for all directions.
    # Back views carry the same height, with a broad nape and clear shoulder mass.
    hips_y = 87 + bob + kneel
    feet_y = FOOT_Y
    if action == "attack" and frame in (1, 2):
        # The overhead wind-up raises the shoulder and club while both feet stay rooted.
        top -= 4 if frame == 2 else 2

    # Legs: far pair first, near pair second, alternating gait and planted stance.
    leg_base_y = hips_y - 2
    if side:
        rear_x = cx - facing * 15
        near_x = cx + facing * 14
        legs = [(rear_x, True, -stride), (near_x, False, stride)]
        for hip_x, far, phase in legs:
            lift = 0 if action != "walk" else max(0, [0, 1, 2, 0, 1, 0][(frame + (2 if phase > 0 else 0)) % 6])
            knee_x = hip_x + (3 * facing if not far else -2 * facing) + phase
            knee_y = leg_base_y + 13 - lift + (2 if far else 0)
            ankle_x = knee_x + facing * (5 if not far else -3) + phase
            foot_y = feet_y - lift
            col = DARK if far else SHADOW
            limb(d, [(hip_x, leg_base_y), (knee_x, knee_y), (ankle_x, foot_y - 9)],
                 14 if not far else 12, col, MID if not far else SHADOW)
            toe = ankle_x + facing * 10
            line(d, [(ankle_x, foot_y - 2), (toe, foot_y)], INK, 10)
            line(d, [(ankle_x, foot_y - 2), (toe - facing * 1, foot_y - 1)],
                 MID if not far else SHADOW, 5)
            d.point((toe - facing * 2, foot_y - 1), fill=HIGHLIGHT)
    else:
        # Two massive legs, offset in depth; the rear-facing view mirrors the stride.
        for sx, far in [(-1, True), (1, False)]:
            phase = stride * sx * (-1 if far else 1)
            hip_x = cx + sx * (15 if far else 19)
            knee_x = hip_x + sx * 4 + phase
            knee_y = leg_base_y + 13 + (3 if far else 0) - (2 if action == "walk" and (frame + sx) % 3 == 1 else 0)
            ankle_x = knee_x + sx * 2 + phase
            foot_y = feet_y - (1 if action == "walk" and (frame + sx * 2) % 3 == 1 else 0)
            limb(d, [(hip_x, leg_base_y), (knee_x, knee_y), (ankle_x, foot_y - 9)],
                 14 if not far else 12, DARK if far else SHADOW, SHADOW if far else MID)
            line(d, [(ankle_x, foot_y - 2), (ankle_x + sx * 10, foot_y)],
                 INK, 10)
            line(d, [(ankle_x, foot_y - 2), (ankle_x + sx * 7, foot_y - 1)],
                 MID if not far else SHADOW, 5)
            d.point((ankle_x + sx * 6, foot_y - 1), fill=HIGHLIGHT)

    # The thick, bowed torso broadens into a sloped shoulder hump.
    body_y = 59 + bob + kneel
    if side:
        torso = [(cx - 26, top + 13), (cx - 22, top + 5), (cx - 12, top + 1),
                 (cx + 10, top + 2), (cx + 23, top + 9), (cx + 26, body_y + 16),
                 (cx + 18, hips_y), (cx - 19, hips_y - 1), (cx - 26, body_y + 13)]
        poly(d, torso, SKIN)
        poly(d, [(cx - 21, top + 14), (cx - 15, top + 8), (cx + 5, top + 7),
                 (cx + 15, top + 13), (cx + 16, body_y + 6), (cx + 2, body_y + 12),
                 (cx - 15, body_y + 7)], MID, None)
        # Pale belly plane and ribs make the torso read as anatomy, not a rounded rock.
        poly(d, [(cx - 12, body_y + 6), (cx + 12, body_y + 10),
                 (cx + 12, hips_y - 4), (cx - 9, hips_y - 2)], BELLY, INK, 1)
        for row, y in enumerate((body_y + 13, body_y + 20, body_y + 27)):
            line(d, [(cx - 8, y), (cx + 8, y + 2)], BELLY_LIGHT if row == 0 else SHADOW, 2)
        # Clear muscle groups, scars, moss and raised wart plates.
        poly(d, [(cx-22,top+13),(cx-18,top+6),(cx-10,top+4),(cx-3,top+10),
                 (cx-8,body_y+9),(cx-19,body_y+12)], MID, INK, 1)
        poly(d, [(cx+8,top+12),(cx+15,top+6),(cx+22,top+11),(cx+21,body_y+10),
                 (cx+12,body_y+13)], SHADOW, INK, 1)
        line(d,[(cx-18,top+14),(cx-12,top+9),(cx-6,top+10)],LIGHT,2)
        line(d,[(cx-10,body_y+16),(cx-2,body_y+19)],BELLY_LIGHT,2)
        for x,y,radius in [(-20,top+5,3),(-10,top+1,2),(12,top+4,3),(22,top+11,2),(-8,body_y+8,2)]:
            d.ellipse((cx+x-radius,y-radius,cx+x+radius,y+radius),fill=MID if x<0 else DARK,outline=INK,width=1)
            d.point((cx+x-1,y-radius+1),fill=HIGHLIGHT)
        line(d, [(cx + 11, top + 23), (cx + 4, top + 29), (cx + 10, top + 34)], HIGHLIGHT, 2)
        shoulder_left = (cx - 23, top + 15)
        shoulder_right = (cx + 22, top + 17)
        head_x, head_y = cx + facing * 17, top + 8
    else:
        shoulder_half = 33 if direction == "south" else 31
        torso = [(cx - shoulder_half + 4, top + 12), (cx - shoulder_half + 10, top + 4),
                 (cx - 17, top), (cx + 15, top + 1), (cx + shoulder_half - 9, top + 9),
                 (cx + shoulder_half, body_y + 17), (cx + 24, hips_y),
                 (cx - 24, hips_y), (cx - shoulder_half, body_y + 17)]
        poly(d, torso, SKIN)
        if direction == "north":
            # A back view has a different anatomy read: broad trapezius, paired
            # scapulae and a deep spine groove. This prevents the rear atlas row
            # from looking like the same chest with its eyes removed.
            poly(d, [(cx-29,top+12),(cx-19,top+5),(cx-7,top+8),(cx-2,body_y+14),
                     (cx-12,body_y+22),(cx-25,body_y+17)], MID, INK, 2)
            poly(d, [(cx+29,top+12),(cx+19,top+5),(cx+7,top+8),(cx+2,body_y+14),
                     (cx+12,body_y+22),(cx+25,body_y+17)], SHADOW, INK, 2)
            poly(d, [(cx-7,top+6),(cx,top+2),(cx+7,top+7),(cx+11,body_y+20),
                     (cx,body_y+27),(cx-11,body_y+20)], SKIN, INK, 1)
            line(d, [(cx,top+8),(cx-1,body_y+22),(cx,hips_y-7)], DARK, 3)
            line(d, [(cx-22,top+14),(cx-14,top+11),(cx-8,body_y+11)], LIGHT, 2)
            line(d, [(cx+22,top+14),(cx+14,top+11),(cx+8,body_y+11)], MID, 2)
            # Moss and healed marks are grouped along the shoulder ridge.
            for x,y in [(-22,top+8),(-18,top+6),(-14,top+8),(19,top+7),(23,top+10)]:
                d.ellipse((cx+x-2,y-2,cx+x+2,y+2), fill=LIGHT if x < 0 else DARK, outline=INK)
        else:
            # Rounded pectoral masses and separate highlights model an organic barrel chest.
            poly(d, [(cx-29,top+15),(cx-24,top+8),(cx-15,top+5),(cx-6,top+9),
                 (cx-4,body_y+13),(cx-10,body_y+20),(cx-22,body_y+18),(cx-29,body_y+14)], MID, INK, 2)
            poly(d, [(cx+5,top+10),(cx+14,top+5),(cx+23,top+9),(cx+29,top+17),
                 (cx+24,body_y+17),(cx+16,body_y+20),(cx+8,body_y+15)], SKIN, INK, 2)
            poly(d,[(cx-23,top+12),(cx-17,top+9),(cx-11,top+11),(cx-8,body_y+8),
                (cx-16,body_y+13),(cx-23,body_y+15)],LIGHT,None)
            poly(d,[(cx+11,top+11),(cx+17,top+9),(cx+24,top+14),(cx+21,body_y+13),
                (cx+15,body_y+15),(cx+10,body_y+12)],MID,None)
            poly(d, [(cx-18,body_y+15),(cx+18,body_y+15),(cx+20,hips_y-2),
                 (cx+10,hips_y+2),(cx-9,hips_y+2),(cx-19,hips_y-2)], BELLY, INK, 1)
            # Rounded abdominal masses, offset highlights and deep center seam.
            for y, half in ((body_y+19,13),(body_y+27,12),(body_y+34,9)):
                line(d,[(cx-half,y),(cx-4,y+1)],BELLY_LIGHT,2)
                line(d,[(cx+3,y+1),(cx+half,y)],BELLY_LIGHT,2)
            line(d,[(cx,body_y+17),(cx-1,hips_y-4)],SHADOW,1)
            # Healed scars and moss clusters are grouped into small irregular patches.
            line(d, [(cx + 9, top + 16), (cx + 5, top + 21), (cx + 10, top + 25)], HIGHLIGHT, 2)
            for x,y in [(-23,top+11),(-20,top+14),(-16,top+13),(20,top+22),(23,top+24),(17,top+26)]:
                d.ellipse((cx+x-2,y-2,cx+x+2,y+2),fill=LIGHT if x<0 else SHADOW,outline=INK,width=1)
        # Raised warts on the shoulder ridge cast a small dark lower edge.
        for x,y,r in [(-25,top+4,3),(-10,top-1,2),(13,top+2,3),(27,top+8,2)]:
            d.ellipse((cx+x-r,y-r,cx+x+r,y+r),fill=MID,outline=INK,width=1)
            d.point((cx+x-1,y-r+1),fill=HIGHLIGHT)
        shoulder_left = (cx - shoulder_half + 7, top + 15)
        shoulder_right = (cx + shoulder_half - 7, top + 15)
        head_x, head_y = cx, top + 3

    # Far arm hangs behind the shoulder with a visible elbow and wrist.
    far_hand = (round(cx - facing * 31), body_y + 25)
    limb(d, [(shoulder_left[0], shoulder_left[1]), (shoulder_left[0] - facing * 6, body_y + 12),
             (far_hand[0], far_hand[1])], 14, DARK, SHADOW)
    d.ellipse((far_hand[0]-7,far_hand[1]-6,far_hand[0]+7,far_hand[1]+8),
              fill=SHADOW,outline=INK,width=2)

    # Near bicep, elbow and forearm form one heavy arm that can carry the club.
    near_hand = (round(cx + facing * 29), body_y + 26)
    elbow = (round(cx + facing * 34), body_y + 12)
    d.ellipse((shoulder_right[0]-13,shoulder_right[1]-9,shoulder_right[0]+13,shoulder_right[1]+18),
              fill=SKIN,outline=INK,width=3)
    poly(d, [(shoulder_right[0]-5,shoulder_right[1]-5),(shoulder_right[0]+7,shoulder_right[1]-3),
             (elbow[0]+5,elbow[1]+1),(elbow[0]+6,elbow[1]+11),
             (near_hand[0]+5,near_hand[1]+3),(near_hand[0]-5,near_hand[1]+9),
             (elbow[0]-4,elbow[1]+14)], MID, INK, 2)
    line(d,[(shoulder_right[0]-7,shoulder_right[1]),(elbow[0]-3,elbow[1]+4)],LIGHT,3)
    d.ellipse((elbow[0]-8,elbow[1]-7,elbow[0]+8,elbow[1]+8),fill=SKIN,outline=INK,width=2)
    d.ellipse((near_hand[0]-8,near_hand[1]-5,near_hand[0]+8,near_hand[1]+10),
              fill=MID,outline=INK,width=2)
    for offset in (-5, 0, 5):
        line(d, [(near_hand[0]+offset,near_hand[1]+4),
                 (near_hand[0]+offset+facing,near_hand[1]+10)], INK, 2)
    # Three small stone nodules on the upper arm keep the skin organic.
    for offset in (-7, 1, 7):
        d.ellipse((shoulder_right[0]+offset-2,shoulder_right[1]+2,
                   shoulder_right[0]+offset+2,shoulder_right[1]+6),
                  fill=LIGHT if offset <= 0 else SHADOW,outline=INK,width=1)

    # Leather belt, stitched seam, buckle, and two uneven hanging cloth panels.
    belt_y = hips_y - 6
    d.rectangle((cx - 23, belt_y, cx + 23, belt_y + 8), fill=LEATHER, outline=INK, width=2)
    line(d, [(cx - 20, belt_y + 2), (cx + 20, belt_y + 2)], LEATHER_LIGHT, 2)
    poly(d, [(cx - 4, belt_y), (cx + 5, belt_y), (cx + 6, belt_y + 7),
             (cx - 4, belt_y + 7)], METAL, INK, 1)
    d.rectangle((cx - 1, belt_y + 2, cx + 2, belt_y + 5), fill=LEATHER_HI)
    # Belt-end notches and contrast stitches.
    for x in (cx - 16, cx - 10, cx + 10, cx + 16):
        d.point((x, belt_y + 5), fill=LEATHER_HI)
    poly(d, [(cx - 18, belt_y + 9), (cx - 7, belt_y + 10), (cx - 11, feet_y - 20),
             (cx - 19, feet_y - 16)], LEATHER, INK, 1)
    poly(d, [(cx - 3, belt_y + 9), (cx + 9, belt_y + 9), (cx + 14, feet_y - 18),
             (cx + 3, feet_y - 19)], LEATHER_LIGHT, INK, 1)
    line(d, [(cx - 16, belt_y + 12), (cx - 12, belt_y + 21)], LEATHER_HI, 1)
    line(d, [(cx + 2, belt_y + 13), (cx + 7, belt_y + 21)], LEATHER_HI, 1)

    # Head sits low between the hunched shoulders. Two slabby brows and small eyes.
    head_w = 25 if side else 24
    if action == "death":
        head_y = min(head_y + kneel // 3, feet_y - 33)
    # Squared forehead, heavy cheek shelves and an undercut jaw make the face read as a troll.
    poly(d, [(head_x-19,head_y+4),(head_x-12,head_y-2),(head_x+12,head_y-2),
             (head_x+20,head_y+5),(head_x+22,head_y+16),(head_x+16,head_y+24),
             (head_x+8,head_y+27),(head_x-10,head_y+26),(head_x-19,head_y+19)],
         SKIN,INK,3)
    poly(d,[(head_x-17,head_y+7),(head_x-9,head_y+2),(head_x+7,head_y+1),
            (head_x+15,head_y+5),(head_x+13,head_y+12),(head_x+1,head_y+14),
            (head_x-12,head_y+12)],MID,None)
    line(d,[(head_x-18,head_y+15),(head_x-12,head_y+21)],LIGHT,2)
    # The brow is substantial and friendly rather than grotesquely humanoid.
    if direction == "south":
        line(d, [(head_x - 19, head_y + 10), (head_x - 3, head_y + 8)], DARK, 5)
        line(d, [(head_x + 3, head_y + 8), (head_x + 19, head_y + 10)], DARK, 5)
        d.rectangle((head_x - 13, head_y + 12, head_x - 8, head_y + 17), fill=HIGHLIGHT)
        d.rectangle((head_x + 8, head_y + 12, head_x + 13, head_y + 17), fill=HIGHLIGHT)
        d.point((head_x-10,head_y+14),fill=INK)
        d.point((head_x+10,head_y+14),fill=INK)
        # Broad nose, lower jaw and pale protruding tusks establish the classic troll silhouette.
        poly(d, [(head_x-7,head_y+15),(head_x+7,head_y+15),(head_x+9,head_y+19),
                 (head_x+4,head_y+22),(head_x-5,head_y+21),(head_x-9,head_y+18)],SHADOW,INK,1)
        line(d,[(head_x-9,head_y+22),(head_x+9,head_y+22)],INK,2)
        poly(d,[(head_x-10,head_y+20),(head_x-6,head_y+21),(head_x-5,head_y+28),
                (head_x-9,head_y+25)],HIGHLIGHT,INK,1)
        poly(d,[(head_x+6,head_y+21),(head_x+10,head_y+20),(head_x+9,head_y+25),
                (head_x+5,head_y+28)],HIGHLIGHT,INK,1)
    elif direction == "north":
        poly(d, [(head_x - 19, head_y + 8), (head_x - 9, head_y + 1),
                 (head_x + 9, head_y + 1), (head_x + 19, head_y + 8),
                 (head_x + 17, head_y + 19), (head_x + 9, head_y + 24),
                 (head_x - 12, head_y + 23), (head_x - 19, head_y + 15)], DARK, INK, 1)
        d.ellipse((head_x - 9, head_y + 7, head_x - 4, head_y + 12), fill=LIGHT, outline=INK)
        d.ellipse((head_x + 4, head_y + 7, head_x + 9, head_y + 12), fill=LIGHT, outline=INK)
    elif side:
        ex = head_x + (5 if direction == "east" else -5)
        line(d, [(ex - 9, head_y + 10), (ex + 7, head_y + 9)], DARK, 5)
        d.rectangle((ex - 1, head_y + 12, ex + 3, head_y + 16), fill=HIGHLIGHT)
        poly(d,[(head_x+facing*17,head_y+16),(head_x+facing*25,head_y+17),
                (head_x+facing*19,head_y+22)],SHADOW,INK,1)
        poly(d,[(head_x+facing*15,head_y+20),(head_x+facing*19,head_y+21),
                (head_x+facing*20,head_y+27)],HIGHLIGHT,INK,1)
    # Ear ridges/stone wart crown.
    d.ellipse((head_x - head_w + 1, head_y + 10, head_x - head_w + 9, head_y + 20),
              fill=SHADOW, outline=INK, width=1)
    d.ellipse((head_x + head_w - 9, head_y + 10, head_x + head_w - 1, head_y + 20),
              fill=MID, outline=INK, width=1)
    poly(d, [(head_x - 13, head_y + 1), (head_x - 10, head_y - 7),
             (head_x - 5, head_y - 1), (head_x, head_y - 10),
             (head_x + 5, head_y - 1), (head_x + 10, head_y - 8),
             (head_x + 15, head_y + 2)], MID, INK, 2)
    line(d, [(head_x - 7, head_y - 1), (head_x - 5, head_y - 5)], HIGHLIGHT, 2)
    # Moss flecks are arranged as small clusters, not random texture.
    for dx, dy in [(-14, -1), (-12, 1), (14, 0), (12, 2)]:
        d.point((head_x + dx, head_y + dy), fill=LIGHT if dx < 0 else SHADOW)

    # The near hand and club overlap on purpose, keeping the thumb visibly wrapped around the grip.
    if action == "mend":
        club_mode = "rest"
    if action == "death" and frame >= 4:
        club_mode = "rest"
        club_hand = (cx + facing * 30, body_y + 27)
    elif action == "attack" and frame <= 2:
        club_hand = (cx + facing * 23, top + 27)
    else:
        club_hand = (cx + facing * 27, body_y + 24)
    draw_club(d, club_hand, direction, club_mode)
    # An open curled hand over the wounded ribs emits a few upward jade motes.
    if action == "mend":
        palm = (cx - facing * 5, body_y + 22)
        d.ellipse((palm[0] - 7, palm[1] - 4, palm[0] + 7, palm[1] + 5),
                  fill=JADE, outline=INK, width=2)
        d.ellipse((palm[0] - 3, palm[1] - 2, palm[0] + 3, palm[1] + 2), fill=JADE_LIGHT)
        if frame >= 3:
            for n in range(min(frame - 2, 3)):
                x = palm[0] + [-8, 2, 10][n]
                y = palm[1] - 9 - ((frame + n) % 3) * 3
                poly(d, [(x, y + 3), (x + 2, y), (x + 4, y + 3)], JADE_LIGHT, JADE, 1)
    if action == "hit":
        line(d, [(cx - 38, body_y + 2), (cx - 34, body_y - 2)], HIGHLIGHT, 2)
        line(d, [(cx + 35, body_y + 8), (cx + 40, body_y + 4)], HIGHLIGHT, 2)
    if action == "death" and frame >= 5:
        d.ellipse((cx - 38, feet_y - 7, cx + 39, feet_y + 1), fill=(31, 36, 25, 170))

    if action == "death" and frame >= 4:
        # The late death beats tip the whole silhouette onto the ground. Rotate
        # around the planted foot line so the collapse reads as a fall, not a squat.
        fall = (46, 64, 78, 82)[frame - 4]
        if direction == "north":
            fall = -fall
        elif direction == "west":
            fall = -fall
        image = image.rotate(fall, resample=Image.Resampling.NEAREST,
                             center=(80, FOOT_Y - 3), expand=False)
    return image

def main():
    rows = []
    for action in ACTIONS:
        for direction in DIRECTIONS:
            cels = [pose(action, frame, direction) for frame in range(FRAMES[action])]
            while len(cels) < 8:
                cels.append(cels[-1].copy())
            rows.append(cels)
    atlas = Image.new("RGBA", (CELL * 8, CELL * len(rows)), (0, 0, 0, 0))
    for row_index, row in enumerate(rows):
        for frame_index, cel in enumerate(row):
            atlas.alpha_composite(cel, (frame_index * CELL, row_index * CELL))
    ATLAS.parent.mkdir(parents=True, exist_ok=True)
    CONTACT.parent.mkdir(parents=True, exist_ok=True)
    atlas.save(ATLAS, optimize=True)
    # Clear, readable contact strip: frame chosen to expose each action's visual beat.
    contact = Image.new("RGBA", (CELL * 4, CELL * len(ACTIONS)), (16, 20, 18, 255))
    preview_frames = {"idle": 0, "walk": 2, "attack": 3, "mend": 5, "recovery": 1, "hit": 0, "death": 6}
    for action_index, action in enumerate(ACTIONS):
        for direction_index, direction in enumerate(DIRECTIONS):
            cel = pose(action, preview_frames[action], direction)
            contact.alpha_composite(cel, (direction_index * CELL, action_index * CELL))
    contact.save(CONTACT, optimize=True)

    actions = {
        action: {
            "frames": FRAMES[action],
            "fps": FPS[action],
            "loop": action == "idle" or action == "walk",
            **({"impact_frame": 3} if action == "attack" else {}),
            **({"impact_frame": 5} if action == "mend" else {}),
        }
        for action in ACTIONS
    }
    asset = {
        "id": "cave_troll",
        "name": "Cave Troll",
        "role": "regenerating club brute",
        "file": ATLAS.name,
        "cell_px": [CELL, CELL],
        "layout": "160px action-major cels; north, west, east, south; foot line at y=112; 8 frame columns with held terminal cels",
        "texture_pixels_per_unit": 1.8,
        "direction_order": DIRECTIONS,
        "actions": actions,
        "action_order": ACTIONS,
        "foot_y": FOOT_Y,
        "source_file": Path(__file__).resolve().relative_to(ROOT).as_posix(),
        "sha256": hashlib.sha256(ATLAS.read_bytes()).hexdigest(),
        "size_bytes": ATLAS.stat().st_size,
    }
    text = MANIFEST.read_text(encoding="utf-8")
    # Preserve Godot's existing pretty-print and the indentation of every other asset.
    key = text.index('"assets"')
    arr_start = text.index("[", key)
    decoder = json.JSONDecoder()
    pos = arr_start + 1
    last_end = pos
    old_span = None
    while pos < len(text):
        while pos < len(text) and text[pos].isspace():
            pos += 1
        if text[pos] == "]":
            break
        begin = pos
        item, end = decoder.raw_decode(text, pos)
        if item.get("id") == "cave_troll":
            old_span = (begin, end)
        last_end, pos = end, end
        while pos < len(text) and text[pos].isspace():
            pos += 1
        if text[pos] == ",":
            pos += 1
    block = json.dumps(asset, indent=2).replace("\n", "\n    ")
    if old_span:
        a, b = old_span
        text = text[:a] + block + text[b:]
    else:
        text = text[:last_end] + ",\n    " + block + text[last_end:]
    MANIFEST.write_text(text, encoding="utf-8")
    print(f"Built {ATLAS} ({atlas.width}x{atlas.height}) and contact sheet {CONTACT}")

if __name__ == "__main__":
    main()
