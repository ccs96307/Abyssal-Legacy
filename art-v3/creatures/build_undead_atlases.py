#!/usr/bin/env python3
"""Original 128px undead animation atlases, authored as pixel clusters with Pillow."""
from __future__ import annotations
from pathlib import Path
from PIL import Image, ImageDraw
import json, hashlib

ROOT = Path(__file__).resolve().parent
OUT = ROOT / 'undead-authored'
PREVIEW = OUT / 'preview'
OUT.mkdir(parents=True, exist_ok=True)
PREVIEW.mkdir(parents=True, exist_ok=True)
CELL = 128
BASE = 96
SPRITE_SCALE = 0.63
DIRS = ('north', 'west', 'east', 'south')
ACTIONS = ('idle', 'walk', 'attack', 'hit', 'death')
INK = '#151b25'
EDGE = '#28313b'
BONE_SHADOW = '#756f69'
BONE = '#c7bea9'
BONE_LIGHT = '#e7ddc5'
BONE_HI = '#fff1d3'
IRON = '#606c75'
IRON_LIGHT = '#aab3b4'
LEATHER = '#503d3e'
LEATHER_LIGHT = '#80605a'
GOLD = '#d0a85b'
BLUE = '#8eb5c4'

def mixpt(a, b, t):
    return (round(a[0] + (b[0]-a[0])*t), round(a[1] + (b[1]-a[1])*t))

def point(d, x, y, color):
    d.point((round(x), round(y)), fill=color)

def ellipse(d, box, fill, outline=None, width=1):
    d.ellipse(tuple(round(v) for v in box), fill=fill, outline=outline, width=width)

def polygon(d, pts, fill):
    d.polygon([(round(x),round(y)) for x,y in pts], fill=fill)

def line(d, pts, fill, width=1):
    d.line([(round(x),round(y)) for x,y in pts], fill=fill, width=width, joint='curve')

def T(p, direction):
    """Convert body-space (lateral, height-from-baseline) into a distinct cardinal view."""
    u, h = p
    # Profiles compress shoulder span while keeping the front/back arm relationship readable.
    profile = direction in ('west', 'east')
    u *= 0.62 if profile else 1.0
    if direction == 'east': return (64 + u, BASE - h)
    if direction == 'west': return (64 - u, BASE - h)
    if direction == 'north': return (64 - u, BASE - h)
    return (64 + u, BASE - h)

def limb(d, a, b, color=BONE, width=5, highlight=True):
    """Dark socketed bone with a warm core and a one-pixel lit edge."""
    A, B = T(a, d.direction), T(b, d.direction)
    line(d.draw, [A, B], INK, width + 3)
    line(d.draw, [A, B], BONE_SHADOW, width + 1)
    line(d.draw, [A, B], color, width - 1)
    if highlight:
        p = mixpt(A, B, .28)
        q = mixpt(A, B, .72)
        line(d.draw, [p, q], BONE_LIGHT, max(1, width // 4))
    ellipse(d.draw, (A[0]-width/2-1, A[1]-width/2-1, A[0]+width/2+1, A[1]+width/2+1), BONE_SHADOW, INK, 1)
    ellipse(d.draw, (B[0]-width/2-1, B[1]-width/2-1, B[0]+width/2+1, B[1]+width/2+1), BONE_SHADOW, INK, 1)
    ellipse(d.draw, (A[0]-width/2, A[1]-width/2, A[0]+width/2, A[1]+width/2), color)
    ellipse(d.draw, (B[0]-width/2, B[1]-width/2, B[0]+width/2, B[1]+width/2), color)

def capsule(d, p, rx, ry, fill, outline=INK):
    x,y=T(p,d.direction)
    ellipse(d.draw,(x-rx-2,y-ry-2,x+rx+2,y+ry+2),outline)
    ellipse(d.draw,(x-rx,y-ry,x+rx,y+ry),fill)

class Canvas:
    def __init__(self, im, direction):
        self.im=im; self.draw=ImageDraw.Draw(im); self.direction=direction

def sword(canvas, grip, angle, guardian=False):
    """Straight bone-handled sword / tomb glaive attached to the wrist pivot."""
    d=canvas.draw; g=T(grip,canvas.direction)
    length=29 if not guardian else 41
    # Direction in body-space coordinates; angle measured from local forward.
    import math
    heading={'south':0,'north':180,'east':90,'west':-90}[canvas.direction]
    angle += heading
    side=math.sin(math.radians(angle)); forward=math.cos(math.radians(angle))
    tip_body=(grip[0]+side*length,grip[1]+forward*length)
    tip=T(tip_body,canvas.direction)
    # blade outline and steel facets
    line(d,[g,tip],INK,7 if guardian else 6)
    line(d,[g,tip],IRON,4 if guardian else 3)
    line(d,[mixpt(g,tip,.18),mixpt(g,tip,.94)],IRON_LIGHT,1)
    # short guard, leather grip, ivory pommel
    vx=tip[0]-g[0]; vy=tip[1]-g[1]; mag=max(1,(vx*vx+vy*vy)**.5); nx=-vy/mag; ny=vx/mag
    guard=(g[0]-vx/mag*5,g[1]-vy/mag*5)
    line(d,[(guard[0]-nx*7,guard[1]-ny*7),(guard[0]+nx*7,guard[1]+ny*7)],INK,5)
    line(d,[(guard[0]-nx*6,guard[1]-ny*6),(guard[0]+nx*6,guard[1]+ny*6)],GOLD,2)
    pom=(g[0]-vx/mag*11,g[1]-vy/mag*11)
    line(d,[pom,guard],INK,5); line(d,[pom,guard],LEATHER_LIGHT,2)
    point(d,*pom,BONE_HI)

def bow(canvas, grip, draw, release=False, show_arrow=True, direction_index=0):
    """Long ash bow, bone nocks and taut string; drawn/released by the linked hand."""
    d=canvas.draw
    # The bow limbs lie across the target line; the arrow and string stay tied to the grip.
    aim={'north':(0,-1),'west':(-1,0),'east':(1,0),'south':(0,1)}[canvas.direction]
    perp=(-aim[1],aim[0]); center=T(grip,canvas.direction)
    A=(center[0]+perp[0]*17,center[1]+perp[1]*17)
    B=(center[0]-perp[0]*17,center[1]-perp[1]*17)
    C=(center[0]+aim[0]*8,center[1]+aim[1]*8)
    line(d,[A,C,B],INK,5); line(d,[A,C,B],LEATHER_LIGHT,2); line(d,[A,mixpt(A,C,.5),B],BONE_LIGHT,1)
    # bowstring pulls to the drawing hand, releases forward in frame two
    pull=T(draw,canvas.direction)
    if release:
        pull=(center[0]-aim[0]*9,center[1]-aim[1]*9)
    line(d,[A,pull,B],INK,2); line(d,[A,pull,B],BONE_HI,1)
    # arrow rests along bowstring and extends toward the target on release
    arr_end=(center[0]+aim[0]*(38 if release else 24),center[1]+aim[1]*(38 if release else 24))
    start=(center[0]-aim[0]*8,center[1]-aim[1]*8)
    if show_arrow:
        line(d,[start,arr_end],INK,3); line(d,[start,arr_end],BONE_LIGHT,1)
        point(d,*arr_end,GOLD)

def scale_about_baseline(im, scale=SPRITE_SCALE):
    """Fit the authored high-resolution pose to hero-native pixel height without moving the feet."""
    ox=CELL/2-(CELL/2)/scale
    oy=BASE-BASE/scale
    return im.transform((CELL,CELL),Image.Transform.AFFINE,(1/scale,0,ox,0,1/scale,oy),resample=Image.Resampling.NEAREST)

def skeleton_frame(kind, direction, action, frame):
    im=Image.new('RGBA',(CELL,CELL),(0,0,0,0)); c=Canvas(im,direction); d=c.draw
    guardian=kind=='tomb_guardian'; archer=kind=='skeleton_archer'
    # Consistent grounded contact shadow.
    ellipse(d,(49,91,79 if not guardian else 86,99),(9,12,18,105))
    # Animation timing: attack has anticipatory recoil, committed swing/release, and follow-through.
    nframes=6 if not guardian else 8
    swing=[-8,-34,-58,-72,-30,22,56,18][frame%8] if not guardian else [-8,-34,-58,-72,-30,22,56,18][frame%8]
    if archer: swing=[0,0,0,0,0,0][frame%6]
    walk=[0,1,0,-1][frame%4] if action=='walk' else 0
    idle=[0,1,0,-1][frame%4] if action=='idle' else 0
    recoil= [0,-2,-1,2,1,0][frame%6] if action=='attack' else 0
    lean=(recoil if direction in ('east','south') else -recoil)
    if action=='hit': lean=(-2 if frame==0 else 2)
    drop=[0,2,8,13][frame%4] if action=='death' else 0
    charge_crouch=[0,-4,-12,-13,-7,0][frame%6] if action=='charge' else 0
    charge_drive=[0,8,14,16,7,0][frame%6] if action=='charge' else 0
    charge_plant=[0,1,4,4,2,0][frame%6] if action=='charge' else 0
    bob=walk+idle-drop
    # Big class has wider bones, extra layered plate and a larger command mantle.
    width=1.22 if guardian else 1.0
    def P(x,h):
        crouch=charge_crouch*max(0,min(1,(h-3)/23))
        drive=charge_drive*max(0,min(1,(h-22)/43))
        h += crouch
        if direction=='east': x += drive
        elif direction=='west': x -= drive
        elif direction=='north': h += drive
        elif direction=='south': h -= drive
        return (x*width+lean,h+bob)
    # Feet/legs use articulated segments and alternating gait.
    foot_l=P(-8-charge_plant+(3 if action=='walk' and frame%4==1 else 0),3)
    foot_r=P(8+charge_plant+(-3 if action=='walk' and frame%4==1 else 0),3)
    knee_l=P(-7-charge_plant*.5,17+(3 if action=='walk' and frame%4==1 else 0))
    knee_r=P(7+charge_plant*.5,17+(-3 if action=='walk' and frame%4==1 else 0))
    hip_l=P(-5,25); hip_r=P(5,25)
    limb(c,hip_l,knee_l, width=7 if guardian else 6)
    limb(c,knee_l,foot_l, width=6 if guardian else 5)
    limb(c,hip_r,knee_r, width=7 if guardian else 6)
    limb(c,knee_r,foot_r, width=6 if guardian else 5)
    # Heavy greaves/ankle wraps. Feet resolve exactly to y=96 in every standing direction.
    for p in (foot_l,foot_r):
        x,y=T(p,direction); capsule(c,p,7 if guardian else 5,3,IRON)
        line(d,[(x-4,y-1),(x+3,y-1)],IRON_LIGHT,1)
    # Pelvis, vertebrae and rib cage constructed as discrete bones rather than a solid body.
    capsule(c,P(0,28),10 if guardian else 8,5,IRON if guardian else LEATHER)
    # Spine with bronze/iron vertebrae visible through the ribs.
    for h in (34,38,42,46):
        q=T(P(0,h),direction); capsule(c,P(0,h),2,2,GOLD if guardian and h==42 else BONE_SHADOW)
    # Shoulder girdle and ribs. Side directions receive narrow, depth-staggered bones.
    shoulder_l=P(-10,50); shoulder_r=P(10,50)
    sternum=P(0,48)
    limb(c,shoulder_l,shoulder_r,IRON_LIGHT,7 if guardian else 5,False)
    for h,span in ((47,8),(42,10),(37,10),(32,8)):
        y=h+bob; s=span*width*(.66 if direction in ('west','east') else 1)
        left=T((-s,y),direction); right=T((s,y),direction)
        center=T((0,y),direction)
        # Curved paired ribs taper toward the spine; high contrast dark negative spaces remain.
        line(d,[left,mixpt(left,center,.35),center],INK,5 if guardian else 4)
        line(d,[left,mixpt(left,center,.35),center],BONE,2)
        line(d,[center,mixpt(center,right,.65),right],INK,5 if guardian else 4)
        line(d,[center,mixpt(center,right,.65),right],BONE_LIGHT,2)
        point(d,*left,BONE_HI)
    # Sternum and collarbones.
    limb(c,sternum,P(0,31),BONE_LIGHT,5,True)
    # armor features
    if guardian:
        # layered funerary mantle panels around the open ribcage, not hiding the anatomy
        for side in (-1,1):
            x=side*14*width
            pts=[P(x,51),P(x+side*9,47),P(x+side*10,31),P(x+side*6,25),P(x+side*4,37)]
            polygon(d,[T(q,direction) for q in pts],INK)
            inner=[P(x+side*2,47),P(x+side*7,44),P(x+side*7,32),P(x+side*4,29),P(x+side*3,38)]
            polygon(d,[T(q,direction) for q in inner],LEATHER)
            line(d,[T(P(x+side*3,43),direction),T(P(x+side*5,35),direction)],GOLD,1)
        # broad pauldrons
        for p in (P(-12,49),P(12,49)):
            capsule(c,p,8,6,IRON); x,y=T(p,direction); line(d,[(x-4,y-2),(x+3,y-4)],IRON_LIGHT,2)
    elif not archer:
        # old split tabard and one chipped shoulder plate
        for side in (-1,1):
            line(d,[T(P(side*8,40),direction),T(P(side*7,31),direction),T(P(side*4,27),direction)],LEATHER,4)
        capsule(c,P(-12,49),5,4,IRON)
    else:
        # ragged short shoulder cowl, exposed clavicle, quiver on rear plane
        for side in (-1,1):
            line(d,[T(P(side*10,48),direction),T(P(side*8,40),direction),T(P(side*6,38),direction)],BLUE,4)
        if direction in ('north','west'):
            # quiver and three distinct fletched shafts across the back
            q=T(P(-12,38),direction); capsule(c,P(-12,38),4,9,LEATHER)
            x,y=q
            for off in (-3,0,3):
                line(d,[(x+off,y-8),(x+off,y+2)],BONE_LIGHT,1)
                line(d,[(x+off-1,y-8),(x+off+1,y-8)],GOLD,1)
    # Skull: separate cranium, cheekbones, jaw; rear cranium uses a suture ridge, no eyes.
    skull_center=P(0,61 if not guardian else 66)
    sx,sy=T(skull_center,direction)
    rx=(10 if not guardian else 12)*(0.72 if direction in ('west','east') else 1)
    ry=11 if not guardian else 13
    ellipse(d,(sx-rx-2,sy-ry-2,sx+rx+2,sy+ry+2),INK)
    ellipse(d,(sx-rx,sy-ry,sx+rx,sy+ry),BONE_SHADOW)
    ellipse(d,(sx-rx+2,sy-ry+1,sx+rx-1,sy+ry-2),BONE_LIGHT)
    # brow ridge, eye sockets and nasal cavity; views differ in profile/back detail.
    if direction=='south':
        ellipse(d,(sx-rx+2,sy-2,sx-2,sy+4),INK); ellipse(d,(sx+2,sy-2,sx+rx-2,sy+4),INK)
        point(d,sx-rx+4,sy-1,BLUE if archer else GOLD); point(d,sx+rx-4,sy-1,BLUE if archer else GOLD)
        polygon(d,[(sx-2,sy+1),(sx+2,sy+1),(sx,sy+6)],BONE_SHADOW)
        line(d,[(sx-rx+3,sy+7),(sx-rx+6,sy+10),(sx+rx-5,sy+10),(sx+rx-3,sy+7)],INK,2)
        for xx in range(-5,6,3): line(d,[(sx+xx,sy+8),(sx+xx,sy+10)],BONE_HI,1)
    elif direction=='north':
        line(d,[(sx,sy-ry+2),(sx-2,sy-3),(sx+2,sy+3),(sx,sy+ry-3)],BONE_SHADOW,2)
        line(d,[(sx-5,sy-ry+5),(sx,sy-ry+3),(sx+5,sy-ry+5)],BONE_HI,1)
        # exposed rear jaw hinge and occipital plate
        capsule(c,P(0,53),7,3,IRON if guardian else BONE_SHADOW)
    else:
        # profile socket and cheek plane, an actual side silhouette instead of flipped frontal eyes
        eye=T((1,63),direction); ellipse(d,(eye[0]-2,eye[1]-2,eye[0]+2,eye[1]+2),INK)
        point(d,eye[0],eye[1],BLUE if archer else GOLD)
        line(d,[T(P(1,68),direction),T(P(2,64),direction),T(P(1,61),direction)],BONE_HI,1)
        line(d,[T(P(-4,55),direction),T(P(0,53),direction),T(P(4,55),direction)],INK,2)
    # Distinct crowns/hood edges
    if guardian:
        for side,peak in ((-1,1),(1,0)):
            horn=[T(P(side*8,73),direction),T(P(side*11,80+peak*2),direction),T(P(side*8,76),direction),T(P(side*4,74),direction)]
            polygon(d,horn,GOLD); line(d,[horn[0],horn[1]],BONE_HI,1)
        # seal hanging over breastbone
        polygon(d,[T(P(0,40),direction),T(P(4,35),direction),T(P(0,29),direction),T(P(-4,35),direction)],GOLD)
        point(d,*T(P(0,35),direction),'#e8d3a0')
    elif archer:
        # simple ribbed leather brow wrap, framed with bone not a full human hood
        line(d,[T(P(-9,66),direction),T(P(-7,72),direction),T(P(0,75),direction),T(P(7,72),direction),T(P(9,66),direction)],LEATHER,3)
        for x in (-4,0,4): point(d,*T(P(x,72),direction),BLUE)
    else:
        # broken circlet and asymmetrical cheek guard
        line(d,[T(P(-9,68),direction),T(P(-7,74),direction),T(P(-2,76),direction)],GOLD,2)
        line(d,[T(P(4,76),direction),T(P(8,73),direction)],GOLD,2)
    # arms articulated at shoulder, elbow, wrist. Left is buckler for warrior, bow hand for archer.
    l_sh=P(-10,49); r_sh=P(10,49)
    left_el=P(-17,39); right_el=P(17,40)
    left_wr=P(-18,30); right_wr=P(19,31)
    if action=='walk':
        left_el=P(-17,41+walk*2); right_el=P(17,41-walk*2)
        left_wr=P(-19,34+walk*3); right_wr=P(19,34-walk*3)
    if action=='attack':
        if archer:
            # aiming arm points toward bow; drawing hand cycles back then releases
            left_el=P(-16,42); left_wr=P(-20,38)
            drawpull=[0,7,12,2,-5,-7][frame%6]
            right_el=P(17+drawpull*.35,42); right_wr=P(19+drawpull,43)
        else:
            # lifting shoulder and elbow follow the blade's windup / arc / committed cut
            el_h=[45,56,62,59,52,43,40,43][frame%8]
            wr_h=[38,55,67,65,52,38,31,36][frame%8]
            right_el=P(16,el_h)
            right_wr=P(18,wr_h)
            left_el=P(-16,41); left_wr=P(-19,34)
    elif action=='charge':
        # Shield arm reaches into the charge while the weapon stays low behind the shoulder.
        left_el=P(-18,58); left_wr=P(-22,65)
        right_el=P(18,38); right_wr=P(22,29)
    elif action=='hit':
        left_el=P(-13,42); right_el=P(13,42); left_wr=P(-10,36); right_wr=P(10,36)
    elif action=='death':
        fall=frame*3
        left_el=P(-15,40-fall*.2); right_el=P(15,40-fall*.3); left_wr=P(-21,32-fall*.3); right_wr=P(21,32-fall*.3)
    limb(c,l_sh,left_el,width=7 if guardian else 5)
    limb(c,left_el,left_wr,width=6 if guardian else 4)
    limb(c,r_sh,right_el,width=7 if guardian else 5)
    limb(c,right_el,right_wr,width=6 if guardian else 4)
    for p in (left_wr,right_wr): capsule(c,p,3,3,BONE_LIGHT)
    # Held equipment; all points share wrist pivots. Attack impact/release timing is data-defined below.
    if archer:
        if action=='attack':
            pull=[0,7,12,2,-5,-7][frame%6]
            bow(c,left_wr,(right_wr[0],right_wr[1]+pull),release=frame==2,show_arrow=frame<2,direction_index=DIRS.index(direction))
        else:
            bow(c,left_wr,right_wr,direction_index=DIRS.index(direction))
        # quiver belt across pelvis and a handful of arrow tips read from south/profile views
        line(d,[T(P(-8,27),direction),T(P(8,27),direction)],LEATHER_LIGHT,2)
        for off in (-5,-2,1): line(d,[T(P(off,29),direction),T(P(off+2,35),direction)],BONE,1)
    elif guardian:
        angle=([-8,-34,-58,-72,-30,22,56,18][frame%8] if action=='attack' else -15)
        sword(c,right_wr,angle,guardian=True)
        # rectangular ward buckler with etched funerary lines on left arm
        shield=T(P(-21,34),direction); x,y=shield
        polygon(d,[(x-7,y-9),(x+5,y-8),(x+9,y-2),(x+6,y+9),(x-5,y+11),(x-10,y+4)],INK)
        polygon(d,[(x-5,y-7),(x+4,y-6),(x+6,y-1),(x+4,y+7),(x-4,y+8),(x-7,y+3)],IRON)
        line(d,[(x,y-5),(x+1,y+5)],GOLD,1)
    else:
        if action=='charge': angle=132
        elif action=='attack': angle=swing
        elif direction in ('south','east'): angle=-12
        else: angle=12
        sword(c,right_wr,angle)
        # chipped, oval scavenged buckler bound to the left hand
        center=T(left_wr,direction); x,y=center
        if action=='charge':
            polygon(d,[(x-10,y-14),(x+7,y-13),(x+12,y-5),(x+10,y+10),(x-5,y+14),(x-12,y+5)],INK)
            polygon(d,[(x-8,y-11),(x+5,y-10),(x+9,y-4),(x+7,y+7),(x-4,y+10),(x-9,y+4)],IRON)
            line(d,[(x-1,y-8),(x+2,y+7)],GOLD,2)
            line(d,[(x-6,y-3),(x+5,y-1)],IRON_LIGHT,1)
        else:
            ellipse(d,(x-8,y-9,x+8,y+8),INK); ellipse(d,(x-6,y-7,x+6,y+6),IRON)
            line(d,[(x-4,y-2),(x+3,y+1),(x-2,y+5)],IRON_LIGHT,1)
    # Hit spark is attached to the shoulder side, not floating arbitrarily.
    if action=='hit' and frame==0:
        q=T(P(-14,53),direction); x,y=q
        for dx,dy in ((-4,0),(4,1),(0,-4),(2,4)): line(d,[(x+dx,y+dy),(x+dx*1.7,y+dy*1.7)],BONE_HI,1)
    # Death states progressively collapse the rig; frame 3 becomes a grounded heap.
    if action=='death' and frame>=2:
        # add fractured loose pieces at the feet, all kept within the grounded footprint
        q=T(P(-21,9),direction); point(d,*q,GOLD if guardian else BONE_LIGHT)
        q=T(P(20,14),direction); line(d,[q,(q[0]+3,q[1]+2)],IRON_LIGHT,2)
    if action == 'death' and guardian:
        # The guardian finishes on its side instead of remaining a standing silhouette.
        # Rotate around the pelvis and lower the pose to the same ground-contact plane.
        angles = (0, 20, 46, 62)
        angle = angles[frame % len(angles)]
        if direction in ('north', 'west'):
            angle = -angle
        if angle:
            im = im.rotate(angle, resample=Image.Resampling.NEAREST, center=(64, 70), expand=False)
            im = im.transform((CELL, CELL), Image.Transform.AFFINE,
                              (1, 0, 0, 0, 1, -10), resample=Image.Resampling.NEAREST)
        # Rebuild a wide, low contact shadow beneath the fallen plate and bones.
        shade = Image.new('RGBA', (CELL, CELL), (0,0,0,0))
        sd = ImageDraw.Draw(shade)
        ellipse(sd, (34, 87, 96, 100), (9, 12, 18, 92))
        im.alpha_composite(shade)
    return scale_about_baseline(im, scale=0.82 if guardian else SPRITE_SCALE)

def build_asset(kind):
    if kind=='tomb_guardian': counts={'idle':4,'walk':4,'attack':8,'hit':2,'death':4}; fps={'idle':4,'walk':6,'attack':11,'hit':9,'death':5}
    elif kind=='skeleton_warrior': counts={'idle':4,'walk':4,'attack':8,'charge':6,'hit':2,'death':4}; fps={'idle':4,'walk':7,'attack':12,'charge':9,'hit':10,'death':6}
    else: counts={'idle':4,'walk':4,'attack':6,'hit':2,'death':4}; fps={'idle':4,'walk':7,'attack':12,'hit':10,'death':6}
    actions=tuple(counts)
    cols=max(counts.values()); sheet=Image.new('RGBA',(cols*CELL,len(actions)*4*CELL),(0,0,0,0))
    posemap={}
    for ai,action in enumerate(actions):
        for di,direction in enumerate(DIRS):
            row=ai*4+di
            poses=[]
            for frame in range(counts[action]):
                im=skeleton_frame(kind,direction,action,frame)
                # each consecutive motion frame occupies a column in a shared action row
                sheet.alpha_composite(im,(frame*CELL,row*CELL))
                poses.append(im)
            posemap[(action,direction)]=poses
    filename=f'{kind}_128_actions.png'; path=OUT/filename; sheet.save(path,optimize=True)
    return path,posemap,counts,fps

def main():
    specs=[]; charge_poses=None; preview=Image.new('RGBA',(8*CELL,8*CELL),(20,24,32,255)); pd=ImageDraw.Draw(preview)
    fourway=Image.new('RGBA',(8*CELL,12*CELL),(20,24,32,255)); fd=ImageDraw.Draw(fourway)
    for ai,kind in enumerate(('skeleton_warrior','skeleton_archer','tomb_guardian')):
        path,poses,counts,fps=build_asset(kind)
        if kind=='skeleton_warrior': charge_poses=poses
        # Show the complete attack progression facing south, plus each directional view.
        attack=poses[('attack','south')]
        start=ai*2*CELL
        for f,im in enumerate(attack): preview.alpha_composite(im,(f*CELL,start))
        pd.text((5,start+3),kind.replace('_',' ').upper(),fill='#f0d485')
        for di,direction in enumerate(DIRS):
            y=(ai*4+di)*CELL
            fd.text((3,y+2),direction.upper(),fill='#91b8c9')
            for fi,im in enumerate(poses[('attack',direction)]):
                fourway.alpha_composite(im,(fi*CELL,y))
        (PREVIEW/f'{kind}_attack_south.png').parent.mkdir(exist_ok=True,parents=True)
        strip=Image.new('RGBA',(len(attack)*CELL,CELL),(20,24,32,255))
        for i,im in enumerate(attack): strip.alpha_composite(im,(i*CELL,0))
        strip.save(PREVIEW/f'{kind}_attack_south.png')
        specs.append({'id':kind,'name':{'skeleton_warrior':'Skeleton Warrior','skeleton_archer':'Skeleton Archer','tomb_guardian':'Tomb Guardian'}[kind],
          'source_file':f'undead-authored/{path.name}','runtime_file':f'Assets/Art/CreaturesV3/{kind}_128_actions.png',
          'cell_px':[128,128],'baseline_y':BASE,'direction_order':list(DIRS),'action_order':list(counts),
          'actions':{a:{'frames':counts[a],'fps':fps[a],'loop':a in ('idle','walk')} for a in counts},
          'attack_events':({'release_frame':2,'impact_frame':2} if kind=='skeleton_archer' else {'impact_frame':4}),
          **({'charge_events':{'contact_frame':3}} if kind=='skeleton_warrior' else {}),
          'pixel_density_relative_to_hero':1.5,'sha256':hashlib.sha256(path.read_bytes()).hexdigest()})
    preview.save(PREVIEW/'undead_attack_contact.png')
    fourway.save(PREVIEW/'undead_4way_attack_review.png')
    (OUT/'asset_definitions.json').write_text(json.dumps({'generator':'build_undead_atlases.py','source_kind':'Original Pillow-authored pixel clusters; no external images or model output embedded.','assets':specs},indent=2)+'\n')
    # Charge-only source preview for final integration and timing review.
    charge=Image.new('RGBA',(6*CELL,4*CELL),(20,24,32,255)); cd=ImageDraw.Draw(charge)
    for di,direction in enumerate(DIRS):
        cd.text((3,di*CELL+2),direction.upper(),fill='#91b8c9')
        for fi,im in enumerate(charge_poses.get(('charge',direction),[]) if charge_poses else []):
            charge.alpha_composite(im,(fi*CELL,di*CELL))
    charge.save(PREVIEW/'skeleton_warrior_charge_4way.png')

if __name__=='__main__': main()
