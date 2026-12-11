"""Deterministically paint the Stone Gargoyle's original pixel action atlas."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[3]
OUTPUT = ROOT / "godot/Assets/Art/CreaturesV3/stone_gargoyle_actions.png"
MANIFEST = ROOT / "godot/Assets/Art/CreaturesV3/manifest.json"
REVIEW = ROOT / "release/reviews/20261211-stone-gargoyle/stone_gargoyle_raw_montage.png"
CELL = 128
FOOT = 96
DIRECTIONS = ["north", "west", "east", "south"]
ORDER = ["idle", "walk", "charge", "attack", "recovery", "hit", "death"]
COUNTS = {"idle": 3, "walk": 6, "charge": 5, "attack": 8, "recovery": 7, "hit": 2, "death": 7}
FPS = {"idle": 5, "walk": 9, "charge": 11.11, "attack": 12.9, "recovery": 10.77, "hit": 10, "death": 8}
INK = (23, 25, 31, 255)
STONE = (70, 76, 84, 255)
MID = (103, 110, 117, 255)
LIT = (147, 150, 145, 255)
EDGE = (188, 184, 165, 255)
SHADE = (46, 51, 60, 255)
DEEP = (32, 38, 48, 255)
EYE = (240, 151, 70, 255)


def polygon(d: ImageDraw.ImageDraw, points, fill, outline=INK, width=2):
    d.polygon(points, fill=fill)
    if outline:
        d.line(points + [points[0]], fill=outline, width=width, joint="curve")


def wing(d, side: int, spread: int, flap: int, direction: str):
    """Membranous carved wing, drawn behind the shoulder and torso."""
    shoulder = 57 if side < 0 else 71
    extent = 43 + spread
    if direction == "north":
        top = 23 + flap
        points = [(shoulder, 49), (shoulder + side * 10, 32 + flap),
                  (64 + side * extent, top), (64 + side * (extent + 1), 47 + flap),
                  (64 + side * (extent - 7), 53 + flap), (64 + side * (extent - 12), 67 + flap),
                  (64 + side * (extent - 22), 55 + flap), (64 + side * (extent - 28), 72 + flap),
                  (64 + side * (extent - 39), 61 + flap), (shoulder + side * 8, 70)]
    elif direction in ("west", "east"):
        top = 26 + flap
        points = [(shoulder, 47), (shoulder + side * 10, 31 + flap),
                  (64 + side * extent, top), (64 + side * (extent + 1), 49 + flap),
                  (64 + side * (extent - 7), 54 + flap), (64 + side * (extent - 12), 68 + flap),
                  (64 + side * (extent - 22), 56 + flap), (64 + side * (extent - 28), 73 + flap),
                  (64 + side * (extent - 39), 62 + flap), (shoulder + side * 8, 74)]
    else:
        top = 23 + flap
        points = [(shoulder, 50), (shoulder + side * 10, 31 + flap),
                  (64 + side * extent, top), (64 + side * (extent + 1), 49 + flap),
                  (64 + side * (extent - 7), 55 + flap), (64 + side * (extent - 12), 69 + flap),
                  (64 + side * (extent - 22), 57 + flap), (64 + side * (extent - 28), 74 + flap),
                  (64 + side * (extent - 39), 63 + flap), (shoulder + side * 8, 71)]
    # Folded cels narrow the span while leaving the scalloped tips unmistakable.
    if spread < 0:
        points = [(64 + (x - 64) * .72, y) for x, y in points]
    fill = (79, 83, 91, 255) if side < 0 else (63, 69, 78, 255)
    polygon(d, points, fill, INK, 3)
    # Separate the stretched membrane into cooler shadow and warmer stone-lit
    # panels. These broad shapes survive at game scale, unlike pixel noise.
    root = (shoulder, 55)
    panel_mid = points[6]
    d.polygon([root, points[4], panel_mid,
               (int((root[0]+panel_mid[0])/2), int((root[1]+panel_mid[1])/2))], fill=(55,61,73,255))
    d.polygon([root, panel_mid, points[8], points[9]], fill=(91,94,98,255))
    # Three raised ribs branch from the shoulder; dark grooves between them
    # form separate scalloped recesses that read as a bat wing at game scale.
    for end in (points[4], points[6], points[8]):
        d.line((root[0], root[1] + 4, end[0], end[1]), fill=(39, 44, 53, 255), width=4)
        d.line((root[0], root[1] + 3, end[0], end[1] - 1), fill=(151, 153, 146, 255), width=2)
        bx = int(root[0] + (end[0] - root[0]) * .68)
        by = int(root[1] + (end[1] - root[1]) * .68)
        d.line((bx, by, bx + side * 4, by + 3), fill=(106, 112, 118, 255), width=2)
    # Raised scallops catch pale light; these are deliberately stepped strokes.
    d.line((points[2][0], points[2][1], points[3][0], points[3][1]), fill=EDGE, width=2)
    for a, b in ((3, 4), (5, 6), (7, 8), (8, 9)):
        d.line((points[a][0], points[a][1], points[b][0], points[b][1]), fill=(124, 130, 132, 255), width=2)
    d.line((points[2][0],points[2][1],points[2][0]+side*5,points[2][1]-3),fill=EDGE,width=2)
    d.line((points[6][0],points[6][1],points[6][0]+side*3,points[6][1]+3),fill=SHADE,width=2)


def body(action, frame, direction, xshift, yshift):
    im = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    airborne = action == "attack"
    spread = {"idle": -10, "walk": -7, "charge": -12, "attack": 6, "recovery": -4, "hit": -8, "death": -15}[action]
    if action == "attack":
        # The movement controller raises the sprite; cel beat cycles open and tuck.
        beat = [-9, -3, 5, 9, 4, -4, -9, -4][frame]
    elif action == "charge":
        beat = [4, 1, -3, -7, -9][frame]
        spread = [-19, -15, -10, -4, 0][frame]
        beat += [9, 7, 4, 1, 0][frame]
    elif action == "recovery":
        beat = [-1, 2, 6, 8, 6, 3, 0][frame]
    elif action == "walk":
        beat = [-4, -1, 3, 5, 2, -2][frame]
    else:
        beat = [0, -1, 1][frame % 3]
    if action == "hit":
        xshift += (-3 if frame == 0 else 2)
        beat += (2 if frame == 0 else -1)
    if action == "death":
        # Collapse from the knees, leaving a readable ring of broken carved stone.
        xshift += [0, -1, 1, 2, 3, 3, 3][frame]
        # The later cels shrink toward the planted feet in build(), so keep the
        # underlying pose on the shared contact line throughout the fall.
        yshift = 0
        beat += [0, 2, 3, 4, 4, 3, 2][frame]

    # Wings: for side views the far wing sits higher and tucks behind the near one.
    # Near and far membranes flex on offset beats so the silhouette does not
    # feel like two copies of a flat sprite attached to the back.
    if action == "walk":
        far_flap = (-3, -1, 2, 4, 2, -2)[frame]
        near_flap = (-1, 1, 4, 3, 0, -3)[frame]
    elif action == "idle":
        far_flap = (0, -2, 0)[frame]
        near_flap = (1, -1, 2)[frame]
    else:
        far_flap = near_flap = beat
    wing(d, -1, spread - 5, far_flap, direction)
    wing(d, 1, spread, near_flap, direction)
    # Wing shoulder armor overlaps the membrane roots.
    for sx in (48, 80):
        polygon(d, [(sx-7, 47+beat), (sx-5, 39+beat), (sx+3, 37+beat),
                    (sx+9, 44+beat), (sx+5, 54+beat), (sx-3, 56+beat)], MID)
        d.line((sx-3, 42+beat, sx+4, 46+beat), fill=LIT, width=2)

    # Side directions use a half-turn to give head, chest, and near wing correct order.
    side = direction in ("west", "east")
    flip = direction == "east"
    cx = 64 + xshift
    torso_y = 59 + beat + yshift
    # Shattered slate tail points behind; no tail crosses the foot contact line.
    tail_dir = -1
    tail_lash = ([0, 1, 2, 1, 0, -1][frame] if action == "walk" else
                 [-2, -1, 0, 2, 3, 2, 0, -1][frame] if action == "attack" else
                 [0, -1, 1, 0, -1][frame] if action == "charge" else 0)
    polygon(d, [(cx+tail_dir*13, 65+beat+yshift), (cx+tail_dir*31, 75+beat+yshift+tail_lash),
                (cx+tail_dir*20, 78+beat+yshift+tail_lash), (cx+tail_dir*8, 71+beat+yshift)], SHADE, INK, 2)
    d.line((cx-18,73+beat+yshift+tail_lash,cx-29,77+beat+yshift+tail_lash),fill=MID,width=2)

    # Torso and stone breastplate, built from large facets rather than smooth shading.
    if side:
        polygon(d, [(cx-9, 50+beat+yshift), (cx+7, 47+beat+yshift),
                    (cx+17, 56+beat+yshift), (cx+13, 75+beat+yshift),
                    (cx+4, 83+beat+yshift), (cx-11, 72+beat+yshift)], STONE)
        polygon(d, [(cx+2, 52+beat+yshift), (cx+15, 57+beat+yshift),
                    (cx+10, 69+beat+yshift), (cx+1, 72+beat+yshift)], MID, None)
        d.line((cx+3, 54+beat+yshift, cx+12, 59+beat+yshift), fill=LIT, width=2)
        polygon(d,[(cx-7,59+beat+yshift),(cx-1,56+beat+yshift),(cx+4,60+beat+yshift),
                   (cx+1,65+beat+yshift),(cx-5,64+beat+yshift)],SHADE,None)
        d.line((cx-6,59+beat+yshift,cx-2,57+beat+yshift,cx+1,60+beat+yshift),fill=EDGE,width=2)
    else:
        polygon(d, [(cx-15, 51+beat+yshift), (cx-8, 46+beat+yshift),
                    (cx+9, 46+beat+yshift), (cx+16, 52+beat+yshift),
                    (cx+12, 76+beat+yshift), (cx+5, 83+beat+yshift),
                    (cx-7, 82+beat+yshift), (cx-15, 74+beat+yshift)], STONE)
        polygon(d, [(cx-12, 54+beat+yshift), (cx-5, 50+beat+yshift),
                    (cx-1, 59+beat+yshift), (cx-4, 73+beat+yshift),
                    (cx-11, 70+beat+yshift)], MID, None)
        polygon(d, [(cx+8, 50+beat+yshift), (cx+14, 55+beat+yshift),
                    (cx+10, 71+beat+yshift), (cx+3, 75+beat+yshift),
                    (cx+2, 60+beat+yshift)], SHADE, None)
        d.line((cx-9, 53+beat+yshift, cx-4, 57+beat+yshift), fill=LIT, width=2)
        d.line((cx+3, 50+beat+yshift, cx+10, 54+beat+yshift), fill=(129, 134, 136, 255), width=2)
        d.polygon([(cx-2,58+beat+yshift),(cx+1,54+beat+yshift),(cx+5,57+beat+yshift),(cx+4,64+beat+yshift)],fill=SHADE)
        d.line((cx-3,55+beat+yshift,cx-1,60+beat+yshift,cx+2,63+beat+yshift),fill=LIT,width=2)
        d.line((cx+7,65+beat+yshift,cx+3,69+beat+yshift,cx+6,73+beat+yshift),fill=DEEP,width=2)
    # Shoulder and arms, with one hand forward in profile.
    if side:
        polygon(d, [(cx-3, 52+beat+yshift), (cx+7, 49+beat+yshift),
                    (cx+14, 55+beat+yshift), (cx+11, 61+beat+yshift),
                    (cx+2, 61+beat+yshift)], MID)
        reach = (0, 1, 4, 8, 10, 7, 3, 0)[frame] if action == "attack" else 0
        elbow = (0, 1, 2, 1, 0, -1)[frame] if action == "walk" else 0
        hand_y = 70 + beat + yshift - (4 if action == "attack" and frame in (3,4) else 0)
        polygon(d, [(cx+9, 57+beat+yshift), (cx+19, 61+beat+yshift),
                    (cx+20+reach, hand_y+elbow), (cx+13+reach, hand_y+2+elbow),
                    (cx+8, 64+beat+yshift)], STONE)
        d.line((cx+14, 63+beat+yshift, cx+18+reach, 68+beat+yshift+elbow), fill=LIT, width=2)
        claw_x=cx+19+reach
        d.line((claw_x,hand_y+elbow,claw_x+5,hand_y-2+elbow,claw_x+8,hand_y-1+elbow),fill=INK,width=3)
        d.line((claw_x,hand_y+1+elbow,claw_x+5,hand_y+1+elbow,claw_x+8,hand_y+3+elbow),fill=EDGE,width=2)
        d.line((claw_x,hand_y+3+elbow,claw_x+4,hand_y+5+elbow,claw_x+7,hand_y+5+elbow),fill=LIT,width=2)
    else:
        for sx, sg in ((cx-14, -1), (cx+14, 1)):
            polygon(d, [(sx-5, 52+beat+yshift), (sx+4, 49+beat+yshift),
                        (sx+9, 56+beat+yshift), (sx+7, 62+beat+yshift),
                        (sx-1, 61+beat+yshift)], MID)
            walk_phase = (frame + (1 if sg > 0 else 0)) % 6
            elbow_y = 64 + (2 if (action == "walk" and walk_phase in (2,3)) else 0)
            arm_reach = (0, 1, 3, 7, 9, 6, 2, 0)[frame] if action == "attack" else 0
            hand_x = sx + (sg*arm_reach if action == "attack" else 0)
            hand_drop = -4 if action == "attack" and frame in (3,4) else 0
            polygon(d, [(sx-2, 58+beat+yshift), (sx+6, 60+beat+yshift),
                        (hand_x+7, elbow_y+8+beat+yshift+hand_drop), (hand_x+1, 72+beat+yshift+hand_drop),
                        (hand_x-5, 68+beat+yshift+hand_drop)], STONE)
            d.line((sx+1, 61+beat+yshift, hand_x+4, 66+beat+yshift+hand_drop), fill=LIT, width=2)
            # Long talons split into stair-stepped claws.
            d.line((hand_x+2, 68+beat+yshift+hand_drop, hand_x+5, 74+beat+yshift+hand_drop, hand_x+8, 75+beat+yshift+hand_drop), fill=EDGE, width=2)
            d.line((hand_x-1, 69+beat+yshift+hand_drop, hand_x, 75+beat+yshift+hand_drop), fill=LIT, width=2)

    # Head is a compact crowned gargoyle mask, with side profile snout / rear helm.
    hy = 35 + beat + yshift
    if side:
        polygon(d, [(cx-4, hy-5), (cx+6, hy-8), (cx+14, hy-3),
                    (cx+17, hy+4), (cx+12, hy+11), (cx+1, hy+12),
                    (cx-7, hy+5)], MID)
        polygon(d, [(cx+8, hy+1), (cx+19, hy+4), (cx+14, hy+9),
                    (cx+5, hy+8)], STONE)
        # Horns swept back from the brow.
        polygon(d, [(cx-4, hy-2), (cx-12, hy-9), (cx-9, hy+1)], LIT, INK, 2)
        polygon(d, [(cx+2, hy-6), (cx+3, hy-14), (cx+9, hy-5)], MID, INK, 2)
        eye_x = cx+6
    else:
        polygon(d, [(cx-11, hy-7), (cx-4, hy-11), (cx+5, hy-10),
                    (cx+12, hy-4), (cx+10, hy+7), (cx+4, hy+13),
                    (cx-5, hy+12), (cx-12, hy+5)], MID)
        # twin chipped crown horns, asymmetrically stepped
        polygon(d, [(cx-10, hy-2), (cx-17, hy-11), (cx-14, hy+1)], LIT, INK, 2)
        polygon(d, [(cx+5, hy-6), (cx+12, hy-15), (cx+12, hy-3)], MID, INK, 2)
        d.line((cx-8, hy-6, cx-3, hy-8), fill=EDGE, width=2)
        eye_x = cx
    # Forehead ridge and brow shadow.
    if direction == "north":
        # rear-facing skull plates, pointed crown visible without face glow
        d.polygon([(cx-9, hy-3), (cx-4, hy-8), (cx+5, hy-8), (cx+10, hy-2), (cx+8, hy+9), (cx-7, hy+9)], fill=SHADE)
        d.line((cx-5, hy-4, cx+4, hy-4), fill=(129, 134, 136, 255), width=2)
    else:
        # Face inset, brow, short snout, and lit amber eye sockets.
        d.polygon([(cx-7, hy+1), (cx+7, hy+1), (cx+5, hy+9),
                   (cx, hy+12), (cx-5, hy+8)], fill=DEEP)
        if side:
            d.rectangle((eye_x-1, hy-2, eye_x+4, hy+2), fill=DEEP)
            d.rectangle((eye_x, hy-1, eye_x+3, hy+1), fill=(147, 69, 34, 255))
            d.line((eye_x,hy,eye_x+2,hy),fill=EYE,width=2)
            d.point((eye_x+1, hy), fill=(255,220,131,255))
            d.line((cx+6, hy+6, cx+13, hy+6), fill=(180, 167, 143, 255), width=2)
        else:
            for ex in (cx-6, cx+6):
                d.rectangle((ex-3, hy-2, ex+3, hy+3), fill=DEEP)
                d.rectangle((ex-2, hy-1, ex+2, hy+2), fill=(147, 69, 34, 255))
                d.line((ex-1,hy,ex+1,hy),fill=EYE,width=2)
                d.point((ex, hy), fill=(255,220,131,255))
            d.line((cx-2, hy+7, cx+2, hy+7), fill=(187, 172, 145, 255), width=2)

    # Hip plates, planted clawed feet. Air attack tucks both legs while flight-height
    # is supplied by the combat renderer; recovery drives both soles hard onto y=96.
    hip = 76 + beat + yshift
    if side:
        if airborne:
            polygon(d, [(cx-2, hip-1), (cx+9, hip), (cx+7, hip+9), (cx-1, hip+8)], SHADE)
            polygon(d, [(cx+3, hip+7), (cx+12, hip+9), (cx+15, hip+15), (cx+5, hip+15)], STONE)
            d.line((cx+6, hip+13, cx+15, hip+15), fill=EDGE, width=2)
        else:
            step=(0,2,4,2,0,-2)[frame] if action=="walk" else 0
            lift=(0,1,3,2,0,0)[frame] if action=="walk" else 0
            polygon(d, [(cx-5+step, hip-2), (cx+7+step, hip-1), (cx+9+step, hip+10),
                        (cx+3+step, FOOT-9-lift), (cx-6+step, FOOT-7-lift), (cx-10+step, hip+6)], STONE)
            d.line((cx-3+step, hip+4, cx+4+step, hip+7), fill=LIT, width=2)
            d.line((cx-7+step, FOOT-5-lift, cx+5+step, FOOT-4-lift, cx+11+step, FOOT-1-lift), fill=EDGE, width=3)
            d.line((cx+6+step, FOOT-2-lift, cx+12+step, FOOT-1-lift), fill=INK, width=2)
    else:
        for leg_index, sx in enumerate((cx-8, cx+5)):
            walk_phase=(frame+(0 if leg_index==0 else 3))%6
            leg_dx=(-2,0,3,4,1,-2)[walk_phase] if action=="walk" else 0
            leg_lift=(0,1,3,2,0,0)[walk_phase] if action=="walk" else 0
            if airborne:
                polygon(d, [(sx-1+leg_dx, hip), (sx+8+leg_dx, hip+1), (sx+7+leg_dx, hip+8), (sx+leg_dx, hip+9)], SHADE)
                polygon(d, [(sx+leg_dx, hip+7), (sx+8+leg_dx, hip+8), (sx+10+leg_dx, hip+14), (sx+2+leg_dx, hip+14)], STONE)
                d.line((sx+4+leg_dx, hip+13, sx+10+leg_dx, hip+14), fill=EDGE, width=2)
            else:
                polygon(d, [(sx-3+leg_dx, hip-2), (sx+7+leg_dx, hip-1), (sx+8+leg_dx, FOOT-8-leg_lift),
                            (sx+1+leg_dx, FOOT-5-leg_lift), (sx-5+leg_dx, FOOT-7-leg_lift)], STONE)
                d.line((sx-1+leg_dx, hip+2, sx+5+leg_dx, hip+5), fill=LIT, width=2)
                d.line((sx-5+leg_dx, FOOT-5-leg_lift, sx+6+leg_dx, FOOT-4-leg_lift, sx+11+leg_dx, FOOT-1-leg_lift), fill=EDGE, width=3)
                d.line((sx+6+leg_dx, FOOT-2-leg_lift, sx+12+leg_dx, FOOT-1-leg_lift), fill=INK, width=2)

    if action == "charge":
        # Crouched takeoff: low silhouette first, then wings peel open overhead.
        if frame < 3:
            d.line((cx-26, FOOT-4, cx-16, FOOT-3), fill=(110, 112, 116, 255), width=2)
        if frame >= 2:
            d.line((cx+19, 48+beat+yshift, cx+29, 44+beat+yshift), fill=LIT, width=2)
    if action == "recovery":
        # impact chips kick out from the replanted feet; they vanish on the last cels.
        if frame < 3:
            for side_sign in (-1, 1):
                px = cx + side_sign * (20 + frame * 2)
                py = FOOT - 5 - frame
                d.polygon([(px, py), (px+side_sign*4, py-2), (px+side_sign*2, py+2)], fill=MID)
    if action in ("hit", "death"):
        for j in range(1 if action == "hit" else frame, (3 if action == "hit" else 4)):
            side_sign = -1 if (j + frame) % 2 else 1
            px = cx + side_sign * (22 + j*3)
            py = 46 + j*9 + (frame % 2)
            if action == "hit" or frame < 6:
                d.polygon([(px, py), (px+side_sign*3, py-2), (px+side_sign*2, py+2)], fill=(137, 145, 148, 255))
    # Death ends as a low pile of recognizable slate fragments.
    if action == "death" and frame >= 4:
        for i in range(frame - 3):
            px = cx - 16 + i*11
            py = FOOT - 5 - (i % 2) * 3
            d.polygon([(px, py), (px+5, py-5-(i%2)*2), (px+10, py)], fill=(76+i*6, 81+i*5, 88+i*4, 255), outline=INK)
    # Remove the hard frame above the foot line by ensuring every grounded foot rests
    # exactly on the common contact row. Transparent above the baseline is intentional.
    if action != "attack":
        d.line((cx-10, FOOT, cx+12, FOOT), fill=INK, width=1)
    return im


def orient(image, direction, action):
    # Authored profile faces east; mirror west so snout and tail follow the facing.
    if direction == "west":
        return image.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return image


def build():
    rows = []
    for action in ORDER:
        for direction in DIRECTIONS:
            row = []
            for frame in range(COUNTS[action]):
                cel = body(action, frame, direction, 0, 0)
                if action == "death" and frame >= 3:
                    scale = (0.88, 0.76, 0.64, 0.52)[frame - 3]
                    h = round(FOOT * scale)
                    w = round(CELL * scale)
                    reduced = cel.crop((0, 0, CELL, FOOT + 1)).resize((w, h), Image.Resampling.NEAREST)
                    pile = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
                    pile.alpha_composite(reduced, ((CELL - w) // 2, FOOT - h))
                    cel = pile
                row.append(orient(cel, direction, action))
            # 8-wide atlas contract; hold the final pose in remaining columns.
            while len(row) < 8:
                row.append(row[-1].copy())
            rows.append(row)
    sheet = Image.new("RGBA", (CELL*8, CELL*len(rows)), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, cel in enumerate(row):
            sheet.alpha_composite(cel, (x*CELL, y*CELL))
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(OUTPUT, optimize=True)
    # Unscaled, labeled action/direction raw montage lives in the requested review folder.
    # Use one atlas cell per pose; avoid adding display labels to the raw artwork itself.
    sheet.save(REVIEW, optimize=True)
    digest = hashlib.sha256(OUTPUT.read_bytes()).hexdigest()
    definition = {
        "id": "stone_gargoyle",
        "name": "Stone Gargoyle",
        "role": "winged stone sentinel",
        "file": "stone_gargoyle_actions.png",
        "cell_px": [CELL, CELL],
        "layout": "128px action-major cels; north, west, east, south; foot line at y=96; 8 frame columns with held terminal cels",
        "texture_pixels_per_unit": 1.6,
        "direction_order": DIRECTIONS,
        "actions": {
            "idle": {"frames": 3, "fps": FPS["idle"], "loop": True},
            "walk": {"frames": 6, "fps": FPS["walk"], "loop": True},
            "charge": {"frames": 5, "fps": FPS["charge"], "loop": False, "impact_frame": 4},
            "attack": {"frames": 8, "fps": FPS["attack"], "loop": False, "impact_frame": 4},
            "recovery": {"frames": 7, "fps": FPS["recovery"], "loop": False},
            "hit": {"frames": 2, "fps": FPS["hit"], "loop": False},
            "death": {"frames": 7, "fps": FPS["death"], "loop": False},
        },
        "action_order": ORDER,
        "foot_y": FOOT,
        "source_file": "art-v3/creatures/stone-gargoyle-authored/build_stone_gargoyle.py",
        "sha256": digest,
        "size_bytes": OUTPUT.stat().st_size,
    }
    # Patch only our own array item. Re-serializing the whole manifest would churn
    # unrelated formatting and hand-authored metadata on every build.
    manifest_text = MANIFEST.read_text()
    assets_key = manifest_text.index('"assets"')
    array_start = manifest_text.index("[", assets_key)
    decoder = json.JSONDecoder()
    pos = array_start + 1
    last_end = pos
    own_span = None
    while pos < len(manifest_text):
        while pos < len(manifest_text) and manifest_text[pos].isspace():
            pos += 1
        if manifest_text[pos] == "]":
            break
        item_start = pos
        item, item_end = decoder.raw_decode(manifest_text, pos)
        if isinstance(item, dict) and item.get("id") == definition["id"]:
            own_span = (item_start, item_end)
        last_end = item_end
        pos = item_end
        while pos < len(manifest_text) and manifest_text[pos].isspace():
            pos += 1
        if manifest_text[pos] == ",":
            pos += 1
    block = json.dumps(definition, indent=2).replace("\n", "\n    ")
    if own_span:
        a, b = own_span
        manifest_text = manifest_text[:a] + block + manifest_text[b:]
    else:
        manifest_text = manifest_text[:last_end] + ",\n    " + block + manifest_text[last_end:]
    MANIFEST.write_text(manifest_text)
    print(f"Built {OUTPUT} ({sheet.width}x{sheet.height}), SHA256 {digest}")
    print(f"Review montage: {REVIEW}")


if __name__ == "__main__":
    build()
