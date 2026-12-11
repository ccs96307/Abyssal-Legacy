"""Paint the original four-footed Basilisk action atlas and petrification icon."""
from __future__ import annotations
import hashlib, json
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[3]
OUT = ROOT / "godot/Assets/Art/CreaturesV3/basilisk_actions.png"
ICON = ROOT / "godot/Assets/Art/Icons/Runes/petrified.png"
MANIFEST = ROOT / "godot/Assets/Art/CreaturesV3/manifest.json"
REVIEW = ROOT / "release/reviews/20261211-basilisk/basilisk_contact.png"
CELL, FOOT = 128, 96
DIRS = ["north", "west", "east", "south"]
ORDER = ["idle", "walk", "charge", "attack", "recovery", "hit", "death"]
COUNTS = {"idle":3,"walk":6,"charge":5,"attack":6,"recovery":4,"hit":2,"death":6}
FPS = {"idle":5,"walk":9,"charge":6.0,"attack":12,"recovery":9,"hit":10,"death":7}
# Moss-dark scale palette with cool emerald plates, ochre mineral crown, and weathered belly.
INK=(17,28,25,255); DEEP=(25,48,39,255); SHADE=(35,70,51,255); BASE=(47,94,59,255)
MID=(68,126,69,255); LIT=(101,157,79,255); GLINT=(155,185,103,255)
BELLY=(128,112,75,255); BELLYHI=(164,146,99,255); OCHRE=(157,105,42,255); GOLD=(207,153,62,255)
EYE=(247,194,73,255); JADE=(121,237,153,255); STONE=(129,137,111,255)

def poly(d, pts, fill, outline=INK, width=2):
    d.polygon(pts, fill=fill)
    if outline: d.line(pts+[pts[0]], fill=outline, width=width, joint="curve")

def _legacy_pose(action, f, direction):
    im=Image.new("RGBA",(CELL,CELL)); d=ImageDraw.Draw(im)
    step=[0,-1,0,1,0,-1][f%6] if action=="walk" else 0
    bob=([0,-1,0][f%3] if action=="idle" else [1,0,-1,-2,-2][f] if action=="charge" else [-1,-3,-2,0,1,0][f] if action=="attack" else [1,0,-1,0][f] if action=="recovery" else 0)
    if action=="hit": step = -3 if f==0 else 2
    if action=="death": bob += [0,1,3,5,7,8][f]
    cx=64+step
    # A tightly curled, tapering tail follows the rump; side profiles trail behind the facing.
    side=direction in ("west","east"); face_right=direction=="east"
    tail_sign=1 if (direction in ("north","west")) else -1
    if side:
        # Side tail sweeps behind the haunch then hooks upward into a mineral tip.
        s=-1 if face_right else 1
        d.line([(cx+s*19,65+bob),(cx+s*31,69+bob),(cx+s*39,64+bob),(cx+s*39,57+bob),(cx+s*34,55+bob)],fill=INK,width=9,joint="curve")
        d.line([(cx+s*20,64+bob),(cx+s*30,67+bob),(cx+s*37,63+bob),(cx+s*37,58+bob)],fill=BASE,width=5,joint="curve")
        poly(d,[(cx+s*32,56+bob),(cx+s*37,54+bob),(cx+s*40,57+bob),(cx+s*36,60+bob)],LIT,None)
    else:
        # Rear-facing tail arcs visibly around one flank, maintaining a compact silhouette.
        d.line([(cx+tail_sign*8,66+bob),(cx+tail_sign*20,71+bob),(cx+tail_sign*29,69+bob),(cx+tail_sign*34,62+bob),(cx+tail_sign*31,57+bob)],fill=INK,width=8,joint="curve")
        d.line([(cx+tail_sign*9,65+bob),(cx+tail_sign*20,69+bob),(cx+tail_sign*28,67+bob),(cx+tail_sign*32,62+bob)],fill=BASE,width=4,joint="curve")
        d.line((cx+tail_sign*30,61+bob,cx+tail_sign*33,58+bob),fill=GLINT,width=2)
    # Legs are layered behind the long low torso, four articulated limbs in head-on views.
    if side:
        # Four distinct profile legs: far hind/fore, then the closer pair, with
        # independent joints and separated hooked toes visible beneath the belly.
        facing=1 if face_right else -1
        for li,(hx,far) in enumerate([(-13,True),(10,True),(-9,False),(15,False)]):
            x=cx+hx; col=DEEP if far else SHADE
            if action=="walk":
                stride=[-2,0,2,1,0,-1][f%6] * (1 if li in (0,3) else -1)
                lift=[0,1,2,1,0,0][f%6] if (li in (0,3)) else [0,0,1,2,1,0][f%6]
            else: stride=lift=0
            knee=x + (2*facing if hx>0 else -2*facing) + stride//2
            footx=knee + (4*facing if hx>0 else -3*facing) + stride
            ylift=2 if far else 0
            d.line([(x,65+bob+ylift),(knee,76+bob+ylift-lift//2),(footx,87-lift)],fill=INK,width=8 if not far else 7,joint="curve")
            d.line([(x,65+bob+ylift),(knee,76+bob+ylift-lift//2),(footx,86-lift)],fill=col,width=5 if not far else 4,joint="curve")
            d.point((knee,76+bob+ylift-lift//2),fill=MID if not far else BASE)
            toe=footx+facing*6
            d.line((footx,86-lift,toe,88-lift),fill=INK,width=5)
            d.line((footx+facing,86-lift,toe-facing,87-lift),fill=GLINT if not far else MID,width=2)
            d.line((toe-facing,87-lift,toe,89-lift),fill=(213,194,132,255),width=1)
    else:
        for sx in (-1,1):
            for far in (True,False):
                hipx=cx+sx*(11 if far else 14); hy=65+bob+(2 if far else 0)
                diag=(sx<0)==far
                if action=="walk":
                    stride=[-2,0,2,1,0,-1][f%6] * (1 if diag else -1)
                    lift=([0,1,2,1,0,0] if diag else [0,0,1,2,1,0])[f%6]
                else: stride=lift=0
                knee_x=hipx+sx*(3 if far else 5)+stride//2; knee_y=76+bob+(1 if far else 0)-lift//2
                footx=knee_x+sx*2+stride; fy=88-lift
                col=DEEP if far else SHADE
                d.line([(hipx,hy),(knee_x,knee_y),(footx,fy)],fill=INK,width=8,joint="curve")
                d.line([(hipx,hy),(knee_x,knee_y),(footx,fy-1)],fill=col,width=5,joint="curve")
                d.line((footx,fy-1,footx+sx*5,fy+1),fill=INK,width=5)
                d.line((footx,fy-1,footx+sx*4,fy),fill=GLINT,width=1)
                d.point((knee_x, knee_y),fill=MID)
    # Ribcage and shoulder mass; side view is truly elongated, top-down views are deep.
    if side:
        torso=[(cx-23,55+bob),(cx-17,49+bob),(cx+8,47+bob),(cx+19,53+bob),(cx+18,67+bob),(cx+9,73+bob),(cx-16,72+bob),(cx-24,64+bob)]
        poly(d,torso,BASE)
        poly(d,[(cx-20,55+bob),(cx-14,51+bob),(cx+3,50+bob),(cx+7,57+bob),(cx-1,61+bob),(cx-16,60+bob)],MID,None)
        poly(d,[(cx-17,64+bob),(cx+11,63+bob),(cx+14,68+bob),(cx+6,72+bob),(cx-12,70+bob)],BELLY,None)
        for x,y,w in [(-18,57,4),(-13,53,5),(-7,57,4),(-2,53,5),(4,56,4),(9,59,4),(-12,62,4),(0,62,4)]:
            d.polygon([(cx+x,y+bob),(cx+x+1,y-2+bob),(cx+x+w,y-1+bob),(cx+x+w+1,y+1+bob),(cx+x+w-2,y+3+bob),(cx+x+1,y+2+bob)],fill=(LIT if (x%3==0) else MID))
            d.point((cx+x+1,y+bob),fill=GLINT if x%2==0 else BASE)
        d.line((cx-15,65+bob,cx+8,66+bob),fill=BELLYHI,width=2)
    else:
        half=17 if direction=="south" else 15
        poly(d,[(cx-half,52+bob),(cx-half+4,47+bob),(cx-6,45+bob),(cx+7,46+bob),(cx+half,51+bob),(cx+half-2,68+bob),(cx+8,74+bob),(cx-9,74+bob),(cx-half,67+bob)],BASE)
        poly(d,[(cx-half+3,53+bob),(cx-7,49+bob),(cx-2,55+bob),(cx-5,65+bob),(cx-half+2,63+bob)],MID,None)
        poly(d,[(cx+4,49+bob),(cx+half-3,54+bob),(cx+half-5,64+bob),(cx+6,62+bob)],SHADE,None)
        poly(d,[(cx-9,64+bob),(cx+9,64+bob),(cx+8,71+bob),(cx,73+bob),(cx-8,70+bob)],BELLY,None)
        d.line((cx-5,67+bob,cx+5,68+bob),fill=BELLYHI,width=2)
        # scales: small stepped plates with consistent nearest-sampled cluster shapes
        for px,py in [(-10,54),(-4,51),(3,51),(9,55),(-7,59),(1,58),(7,61)]:
            x=cx+px; y=py+bob
            d.polygon([(x,y),(x+3,y-2),(x+6,y),(x+4,y+3),(x+1,y+3)],fill=LIT if px<4 else MID)
            d.point((x+1,y),fill=GLINT)
    # Crown and head: mineral bossing, broad skull, tapered snout, and focused slit eyes.
    hy=39+bob
    if side:
        # far crown point, brow, long jaw, and nostril all face the viewing direction
        fsign=1 if face_right else -1
        poly(d,[(cx-9,hy-6),(cx+2,hy-8),(cx+10,hy-4),(cx+13,hy+1),(cx+20,hy+4),(cx+17,hy+8),(cx+5,hy+10),(cx-5,hy+7),(cx-12,hy+2)],MID)
        poly(d,[(cx+fsign*8,hy+1),(cx+fsign*18,hy+4),(cx+fsign*14,hy+7),(cx+fsign*5,hy+6)],BASE,None)
        d.polygon([(cx+fsign*15,hy+2),(cx+fsign*18,hy+3),(cx+fsign*16,hy+4)],fill=INK)
        ex=cx+fsign*5
        if direction!="north":
            d.rectangle((ex-2,hy-2,ex+2,hy+1),fill=DEEP); d.line((ex-1,hy,ex+1,hy),fill=EYE,width=2); d.point((ex,hy),fill=(255,245,173,255))
        crown=[(cx-8,hy-4),(cx-15,hy-13),(cx-6,hy-11),(cx-2,hy-7),(cx+3,hy-16),(cx+7,hy-8),(cx+13,hy-7),(cx+9,hy-2)]
    else:
        poly(d,[(cx-12,hy-5),(cx-7,hy-10),(cx+5,hy-10),(cx+12,hy-4),(cx+11,hy+3),(cx+6,hy+8),(cx-6,hy+8),(cx-12,hy+3)],MID)
        # broad jaw and short snout; rear view keeps neck plates rather than facial features
        if direction=="south":
            poly(d,[(cx-7,hy+1),(cx+7,hy+1),(cx+5,hy+8),(cx,hy+11),(cx-5,hy+8)],BASE,None)
            for ex in (cx-6,cx+6):
                d.rectangle((ex-2,hy-2,ex+2,hy+1),fill=DEEP); d.line((ex-1,hy,ex+1,hy),fill=EYE,width=2); d.point((ex,hy),fill=(255,245,173,255))
        else:
            poly(d,[(cx-8,hy-3),(cx+8,hy-3),(cx+6,hy+5),(cx,hy+7),(cx-6,hy+5)],DEEP,None)
            d.line((cx-5,hy-1,cx+5,hy-1),fill=SHADE,width=2)
        crown=[(cx-10,hy-5),(cx-15,hy-13),(cx-7,hy-11),(cx-3,hy-8),(cx,hy-16),(cx+4,hy-9),(cx+10,hy-11),(cx+14,hy-5),(cx+8,hy-3)]
    poly(d,crown,OCHRE)
    d.polygon([(cx-7,hy-7),(cx-12,hy-12),(cx-7,hy-10),(cx-3,hy-7)],fill=GOLD)
    d.polygon([(cx+1,hy-9),(cx,hy-14),(cx+3,hy-10)],fill=GOLD)
    d.line((cx-3,hy-6,cx+4,hy-7),fill=(230,185,101,255),width=2)
    # Charge holds the compressed head and brightens eyes over ~0.8 s; no early impact cel.
    if action=="charge" and direction!="north":
        if side:
            ex=cx+(5 if face_right else -5); d.line((ex-2,hy,ex+2,hy),fill=JADE,width=3)
            d.point((ex,hy),fill=(220,255,186,255))
        else:
            for ex in (cx-6,cx+6): d.line((ex-2,hy,ex+2,hy),fill=JADE,width=3); d.point((ex,hy),fill=(220,255,186,255))
    if action=="attack":
        # Release is a tight eye-local flash; the world-projected gaze cone is
        # rendered by combat presentation so it can follow aim and respect cover.
        if f==0:
            if direction=="north":
                fx,fy=cx,hy-1
            elif side:
                fx,fy=cx+((5 if face_right else -5)),hy
            else:
                fx,fy=cx,hy
            d.rectangle((fx-4,fy-3,fx+4,fy+3),fill=(27,85,58,255))
            d.line((fx-3,fy,fx+3,fy),fill=JADE,width=3)
            d.point((fx,fy),fill=(226,255,198,255))
            d.point((fx-4,fy-3),fill=(175,255,192,255))
        else:
            if direction=="north": fx,fy=cx,hy-1
            elif side: fx,fy=cx+(5 if face_right else -5),hy
            else: fx,fy=cx,hy
            d.point((fx,fy),fill=JADE)
    if action=="hit":
        d.line((cx-18,52+bob,cx-22,47+bob),fill=GLINT,width=2); d.line((cx+17,58+bob,cx+22,53+bob),fill=GLINT,width=2)
    if action=="recovery":
        for sx in (-1,1): d.polygon([(cx+sx*24,88),(cx+sx*28,85),(cx+sx*30,90)],fill=STONE)
    if action=="death":
        for i in range(max(1,f-1)):
            x=cx-12+i*10; y=87-(i%2)*3
            d.polygon([(x,y),(x+4,y-5),(x+9,y)],fill=STONE,outline=INK)
    return im


def pose(action, f, direction):
    """Low, four-footed basilisk with a long tail and readable attack phases."""
    im = Image.new("RGBA", (CELL, CELL)); d = ImageDraw.Draw(im)
    side = direction in ("west", "east")
    flip = direction == "west"
    facing = 1 if direction in ("east", "south") else -1
    idle_bob = (0, -1, 0)[f % 3]
    walk_bob = (0, -1, 0, 1, 0, -1)[f % 6]
    bob_frames = {"idle": (idle_bob,), "walk": (walk_bob,), "charge": (1, 2, 3, 2, 0),
                  "attack": (1, 0, -2, -2, -1, 0), "recovery": (1, 0, -1, 0),
                  "hit": (1, -1), "death": (0, 2, 4, 7, 9, 10)}
    bob = bob_frames[action][f % len(bob_frames[action])]
    if action == "death" and f >= 3:
        # A genuine collapse: belly turns sideways, legs slacken, crest breaks apart.
        d.ellipse((23, 91, 105, 102), fill=(11, 18, 15, 105))
        poly(d, [(27, 78+bob),(36,68+bob),(57,64+bob),(83,68+bob),(96,76+bob),
                 (92,88+bob),(68,93+bob),(43,90+bob),(30,86+bob)], DEEP)
        poly(d, [(34,77+bob),(45,70+bob),(66,70+bob),(84,75+bob),(85,84+bob),
                 (68,89+bob),(45,86+bob)], BASE, None)
        d.line((30,80+bob,18,85+bob,10,82+bob), fill=INK, width=8, joint="curve")
        d.line((30,80+bob,18,84+bob,10,82+bob), fill=SHADE, width=4, joint="curve")
        for x,y in ((42,88),(58,90),(78,88),(91,84)):
            d.line((x,y,x-4,y+7,x-10,y+8), fill=INK, width=7, joint="curve")
            d.line((x,y,x-4,y+6,x-10,y+7), fill=DEEP, width=4, joint="curve")
        for i in range(max(1, f-2)):
            x=47+i*12; d.polygon([(x,71),(x+5,64),(x+9,72)], fill=STONE, outline=INK)
        d.ellipse((76,72,80,76), fill=EYE)
        return im

    # Ground shadow and a tapering tail, both visible beneath the low torso.
    d.ellipse((22,91,105,101), fill=(11,18,15,90))
    tail_y = 73 + bob
    if side:
        tail_dir = -facing
        tail_pts=[(52,tail_y),(42,tail_y+5),(31,tail_y+9),(20,tail_y+8),(13,tail_y+2),(11,tail_y-3)]
        d.line(tail_pts, fill=INK, width=12, joint="curve")
        d.line(tail_pts[:-1], fill=BASE, width=8, joint="curve")
        d.line((42,tail_y+5,31,tail_y+8,21,tail_y+7), fill=MID, width=3)
        poly(d,[(11,tail_y-4),(7,tail_y-9),(15,tail_y-6),(18,tail_y-1)],LIT,None)
    else:
        if direction == "south":
            d.line((64,65+bob,64,59+bob,58,53+bob,51,52+bob),fill=INK,width=11,joint="curve")
            d.line((64,65+bob,64,59+bob,58,54+bob,52,53+bob),fill=BASE,width=7,joint="curve")
        else:
            d.line((64,tail_y,64,tail_y+7,70,tail_y+13,77,tail_y+11),fill=INK,width=11,joint="curve")
            d.line((64,tail_y,64,tail_y+7,70,tail_y+12,76,tail_y+10),fill=BASE,width=7,joint="curve")
    # Four independently articulated legs. Walk alternates diagonal pairs; attack
    # raises the near foreleg as the neck snaps forward, then plants on recovery.
    stride = (-3,-1,2,3,1,-2)[f%6] if action=="walk" else 0
    for i,(hip,far) in enumerate(((40,True),(77,True),(34,False),(81,False))):
        phase=(f+i*2)%6
        lift=(0,1,2,1,0,0)[phase] if action=="walk" else 0
        if action=="charge": lift=0
        if action=="attack" and i>=2: lift=(0,1,3,2,0,0)[f]
        if action=="hit" and not far: lift=2 if f==0 else 0
        if side:
            x=hip; dx=(stride if i%2==0 else -stride)//2
            knee=x+(7 if hip<60 else -6)+dx; footx=knee+(5 if hip<60 else -4)+dx
            hy=74+bob+(2 if far else 0); ky=82+bob-lift; fy=92-lift+(2 if far else 0)
            shade=DEEP if far else SHADE
            d.line((x,hy,knee,ky,footx,fy),fill=INK,width=10 if not far else 8,joint="curve")
            d.line((x,hy,knee,ky,footx,fy-1),fill=shade,width=6 if not far else 4,joint="curve")
            d.ellipse((knee-3,ky-3,knee+3,ky+3),fill=MID if not far else BASE,outline=INK)
            d.line((footx,fy,footx+4,fy+1),fill=INK,width=6)
            d.line((footx,fy-1,footx+3,fy),fill=GLINT if not far else MID,width=2)
        else:
            sx=-1 if i in (0,2) else 1
            is_fore = i >= 2
            x=64+sx*(15 if is_fore else 12)
            dx=(stride if (i+f)%2==0 else -stride//2)
            knee=x+sx*(4 if far else 7)+dx; footx=knee+sx*3+dx
            hy=(65 if is_fore else 77)+bob+(2 if far else 0)
            ky=(73 if is_fore else 86)+bob-lift
            fy=(83 if is_fore else 94)-lift+(1 if far else 0)
            shade=DEEP if far else SHADE
            d.line((x,hy,knee,ky,footx,fy),fill=INK,width=9 if not far else 7,joint="curve")
            d.line((x,hy,knee,ky,footx,fy-1),fill=shade,width=5 if not far else 4,joint="curve")
            d.ellipse((knee-3,ky-3,knee+3,ky+3),fill=MID if not far else BASE,outline=INK)
            d.line((footx,fy,footx+sx*5,fy+1),fill=INK,width=5)
            d.line((footx,fy-1,footx+sx*4,fy),fill=GLINT if not far else MID,width=2)

    # Elongated ribcage, plated back, pale throat and belly. The horizontal
    # silhouette separates the species from an upright frog or humanoid.
    if side:
        body=[(30,65+bob),(36,57+bob),(48,53+bob),(75,55+bob),(88,62+bob),
              (89,75+bob),(81,82+bob),(48,83+bob),(34,77+bob)]
        poly(d,body,BASE)
        poly(d,[(35,66+bob),(41,59+bob),(54,57+bob),(62,61+bob),(56,68+bob),
                (42,71+bob)],MID,None)
        poly(d,[(51,72+bob),(79,68+bob),(85,73+bob),(80,80+bob),(55,81+bob),(44,77+bob)],BELLY,None)
        d.line((53,75+bob,77,74+bob),fill=BELLYHI,width=3)
        # Large separated osteoderm plates, each with a clean highlight ridge.
        for x,y,w in ((40,59,9),(51,55,10),(63,56,10),(75,59,9),(48,65,8),(62,64,9),(74,66,7)):
            poly(d,[(x,y+bob),(x+3,y-4+bob),(x+w,y-2+bob),(x+w-1,y+4+bob),(x+3,y+5+bob)],LIT if x in (51,63) else MID,None)
            d.line((x+2,y-1+bob,x+5,y-3+bob,x+w-2,y-1+bob),fill=GLINT,width=2)
            d.point((x+w-2,y+2+bob),fill=DEEP)
    else:
        half=22 if direction=="south" else 19
        poly(d,[(64-half,62+bob),(64-16,55+bob),(64,52+bob),(64+16,55+bob),
                (64+half,62+bob),(64+half-2,77+bob),(64+12,84+bob),(64-12,84+bob),(64-half+2,77+bob)],BASE)
        if direction == "north":
            # Rear-facing view shows a continuous armored back, never the pale
            # throat/underbelly. A segmented dorsal ridge also makes orientation
            # immediately readable even with no face visible.
            poly(d,[(64-13,70+bob),(64+13,70+bob),(64+10,81+bob),(64,84+bob),(64-10,81+bob)],SHADE,None)
            for yy,span in ((72,8),(76,10),(80,7)):
                d.line((64-span,yy+bob,64,yy+2+bob,64+span,yy+bob),fill=MID,width=3)
                d.line((64-span+2,yy-1+bob,64,yy+1+bob,64+span-2,yy-1+bob),fill=GLINT,width=1)
        else:
            poly(d,[(64-12,71+bob),(64+12,71+bob),(64+10,81+bob),(64,84+bob),(64-10,81+bob)],BELLY,None)
        for x,y in ((46,62),(54,57),(62,55),(70,57),(78,62),(50,68),(58,65),(66,65),(74,68)):
            poly(d,[(x,y+bob),(x+3,y-4+bob),(x+8,y-2+bob),(x+7,y+3+bob),(x+2,y+4+bob)],LIT if x%3 else MID,None)
            d.line((x+2,y-1+bob,x+5,y-3+bob,x+8,y-1+bob),fill=GLINT,width=1)
        if direction != "north":
            for yy in (74,78): d.line((58,yy+bob,64,yy+2+bob,70,yy+bob),fill=BELLYHI,width=2)
        # Near forelegs sit visibly over the shoulder plates so the frontal
        # silhouette reads as a four-footed animal rather than a torso with arms.
        for sx in (-1,1):
            lift=(0,1,2,1,0,0)[(f+(0 if sx<0 else 3))%6] if action=="walk" else 0
            if action=="attack" and f in (1,2,3): lift=(1,3,2)[f-1]
            x0=64+sx*17; knee=64+sx*23; foot=64+sx*26
            d.line((x0,64+bob,knee,71+bob-lift,foot,79-lift),fill=INK,width=10,joint="curve")
            d.line((x0,64+bob,knee,71+bob-lift,foot,78-lift),fill=SHADE,width=6,joint="curve")
            d.ellipse((knee-3,68+bob-lift,knee+3,74+bob-lift),fill=MID,outline=INK)
            d.line((foot,78-lift,foot+sx*5,79-lift),fill=INK,width=6)
            d.line((foot,77-lift,foot+sx*4,78-lift),fill=GLINT,width=2)

    # Head sits low in front of the shoulder, with a wedge snout and horns that
    # sweep backward. Lateral eyes are amber slits; frontal views show paired eyes.
    head_y=51+bob-(2 if action=="charge" else 0)
    if side:
        fsgn=facing
        poly(d,[(70,head_y-5),(78,head_y-9),(85,head_y-6),(88,head_y-1),
                (97,head_y+2),(105,head_y+6),(101,head_y+11),(88,head_y+13),
                (78,head_y+9),(72,head_y+5)],MID)
        poly(d,[(86,head_y+5),(103,head_y+6),(101,head_y+10),(87,head_y+11),(80,head_y+8)],BASE,None)
        d.line((90,head_y+10,101,head_y+10),fill=DEEP,width=2)
        eye_x=85 if fsgn>0 else 79
        d.rectangle((eye_x-2,head_y-2,eye_x+3,head_y+2),fill=DEEP)
        d.line((eye_x,head_y-1,eye_x+2,head_y-1),fill=EYE,width=2)
        d.point((eye_x+1,head_y-1),fill=(255,245,173,255))
        d.point((101 if fsgn>0 else 77,head_y+5),fill=INK)
        # paired swept-back brow horns
        poly(d,[(77,head_y-5),(72,head_y-13),(79,head_y-11),(84,head_y-7)],OCHRE)
        poly(d,[(81,head_y-7),(82,head_y-16),(88,head_y-9),(88,head_y-5)],GOLD)
        d.line((74,head_y-11,78,head_y-8),fill=(237,190,105,255),width=2)
    else:
        poly(d,[(49,head_y-5),(54,head_y-11),(74,head_y-11),(79,head_y-5),
                (77,head_y+6),(70,head_y+12),(58,head_y+12),(50,head_y+6)],MID)
        if direction=="south":
            poly(d,[(55,head_y+1),(73,head_y+1),(71,head_y+10),(68,head_y+15),
                    (64,head_y+17),(60,head_y+15),(57,head_y+10)],BASE,None)
            for ex in (56,72):
                poly(d,[(ex-4,head_y-2),(ex-2,head_y-5),(ex+3,head_y-4),
                        (ex+4,head_y),(ex+1,head_y+2),(ex-3,head_y+1)],DEEP,None)
                d.line((ex-1,head_y-1,ex+2,head_y-1),fill=EYE,width=2)
                d.point((ex+1,head_y-1),fill=(255,245,173,255))
            d.polygon([(61,head_y+7),(67,head_y+7),(66,head_y+12),(64,head_y+14),(62,head_y+12)],fill=MID)
            d.point((61,head_y+10),fill=INK); d.point((67,head_y+10),fill=INK)
            d.line((60,head_y+15,64,head_y+16,68,head_y+15),fill=INK,width=2)
        else:
            poly(d,[(56,head_y-4),(72,head_y-4),(69,head_y+8),(64,head_y+11),(59,head_y+8)],DEEP,None)
            d.line((58,head_y-2,70,head_y-2),fill=SHADE,width=2)
        poly(d,[(55,head_y-6),(49,head_y-14),(58,head_y-11),(62,head_y-7)],OCHRE)
        poly(d,[(67,head_y-7),(70,head_y-15),(76,head_y-11),(72,head_y-5)],GOLD)
        d.line((52,head_y-12,57,head_y-8),fill=(237,190,105,255),width=2)

    # Readable attack cycle: lowered stalking windup, eye flare at impact,
    # then neck recoil. Charge is a separate full-body compression and launch.
    if action=="charge":
        if f<3: d.line((18,80+bob,24,79+bob,28,78+bob),fill=MID,width=3)
        if f>=2 and direction != "north":
            for ex in ((85,) if side else (56,72)):
                d.line((ex-3,head_y,ex+3,head_y),fill=JADE,width=3)
                d.point((ex,head_y),fill=(220,255,186,255))
    elif action=="attack" and direction != "north":
        eye_pos=(85,head_y) if side else (56,head_y)
        if f==2:
            d.ellipse((eye_pos[0]-7,eye_pos[1]-7,eye_pos[0]+7,eye_pos[1]+7),fill=(27,85,58,255))
            d.line((eye_pos[0]-4,eye_pos[1],eye_pos[0]+4,eye_pos[1]),fill=JADE,width=3)
            d.point(eye_pos,fill=(226,255,198,255))
        elif f==3:
            d.line((eye_pos[0]-2,eye_pos[1],eye_pos[0]+2,eye_pos[1]),fill=JADE,width=2)
    elif action=="hit" and f==0:
        d.line((38,55,32,50,28,51),fill=GLINT,width=3)
        d.line((88,61,94,56,98,58),fill=GLINT,width=3)
    elif action=="recovery":
        d.line((26,93,20,96,17,94),fill=STONE,width=3)
    if flip: im=im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return im

def make_icon():
    # 24px status badge: dark basalt disc, pale faceted lizard silhouette, jade fissure.
    im=Image.new("RGBA",(24,24)); d=ImageDraw.Draw(im)
    d.ellipse((1,1,22,22),fill=(24,37,34,255),outline=(7,15,14,255),width=2)
    d.ellipse((3,3,20,20),outline=(133,153,132,255),width=1)
    d.polygon([(5,13),(7,10),(11,9),(14,10),(17,9),(20,11),(18,13),(16,14),(12,14),(10,16),(8,16),(7,18),(5,17),(6,15)],fill=(165,176,151,255),outline=(20,30,27,255))
    d.polygon([(14,10),(17,7),(19,9),(18,12)],fill=(183,190,163,255))
    for x in (7,10,14): d.line((x,14,x-1,17),fill=(96,110,99,255),width=1)
    d.line((11,11,13,12,12,14),fill=(99,231,146,255),width=2)
    d.point((19,17),fill=(99,231,146,255))
    ICON.parent.mkdir(parents=True,exist_ok=True); im.save(ICON,optimize=True)

def append_manifest(definition):
    text=MANIFEST.read_text(encoding="utf-8")
    key=text.index('"assets"')
    start=text.index("[",key)
    decoder=json.JSONDecoder()
    pos=start+1; last_end=pos; own_span=None
    while pos<len(text):
        while pos<len(text) and text[pos].isspace(): pos+=1
        if text[pos]=="]": break
        item_start=pos
        item,item_end=decoder.raw_decode(text,pos)
        if isinstance(item,dict) and item.get("id")==definition["id"]: own_span=(item_start,item_end)
        last_end=item_end; pos=item_end
        while pos<len(text) and text[pos].isspace(): pos+=1
        if text[pos]==",": pos+=1
    block=json.dumps(definition,indent=2).replace("\n","\n    ")
    if own_span:
        a,b=own_span; text=text[:a]+block+text[b:]
    else:
        text=text[:last_end]+",\n    "+block+text[last_end:]
    MANIFEST.write_text(text,encoding="utf-8")

def main():
    rows=[]
    for action in ORDER:
        for direction in DIRS:
            row=[pose(action,f,direction) for f in range(COUNTS[action])]
            while len(row)<8: row.append(row[-1].copy())
            rows.append(row)
    sheet=Image.new("RGBA",(CELL*8,CELL*len(rows)))
    for y,row in enumerate(rows):
        for x,cel in enumerate(row): sheet.alpha_composite(cel,(x*CELL,y*CELL))
    OUT.parent.mkdir(parents=True,exist_ok=True); sheet.save(OUT,optimize=True)
    contact=Image.new("RGBA",(CELL*4,CELL*len(ORDER)))
    for ri,action in enumerate(ORDER):
        fi={"charge":4,"attack":0}.get(action,COUNTS[action]-1)
        for ci,direction in enumerate(DIRS): contact.alpha_composite(pose(action,fi,direction),(ci*CELL,ri*CELL))
    REVIEW.parent.mkdir(parents=True,exist_ok=True); contact.save(REVIEW,optimize=True); make_icon()
    definition={"id":"basilisk","name":"Basilisk","role":"petrifying gaze hunter","file":OUT.name,"cell_px":[CELL,CELL],"layout":"128px action-major cels; north, west, east, south; foot line at y=96; 8 frame columns with held terminal cels","texture_pixels_per_unit":1.65,"direction_order":DIRS,"actions":{"idle":{"frames":3,"fps":FPS["idle"],"loop":True},"walk":{"frames":6,"fps":FPS["walk"],"loop":True},"charge":{"frames":5,"fps":FPS["charge"],"loop":False,"impact_frame":4},"attack":{"frames":6,"fps":FPS["attack"],"loop":False,"impact_frame":2},"recovery":{"frames":4,"fps":FPS["recovery"],"loop":False},"hit":{"frames":2,"fps":FPS["hit"],"loop":False},"death":{"frames":6,"fps":FPS["death"],"loop":False}},"action_order":ORDER,"foot_y":FOOT,"source_file":Path(__file__).resolve().relative_to(ROOT).as_posix(),"sha256":hashlib.sha256(OUT.read_bytes()).hexdigest(),"size_bytes":OUT.stat().st_size}
    append_manifest(definition)
    print(f"Built {OUT} ({sheet.width}x{sheet.height}) and {ICON}")
if __name__=="__main__": main()
