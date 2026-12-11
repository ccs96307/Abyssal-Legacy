"""Deterministic, hand-clustered pixel atlas for the Harpy creature."""
from __future__ import annotations

import hashlib
import json
import math
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[3]
OUT = ROOT / "godot/Assets/Art/CreaturesV3"
SHEET = OUT / "harpy_actions.png"
MANIFEST = OUT / "manifest.json"
PREVIEW = ROOT / "release/reviews/20261211-harpy/harpy_contact.png"

CELL, FOOT = 128, 104
DIRECTIONS = ("north", "west", "east", "south")
ORDER = ("idle", "walk", "charge", "attack", "recovery", "hit", "death")
FRAMES = {"idle": 4, "walk": 6, "charge": 6, "attack": 7, "recovery": 5, "hit": 3, "death": 8}
FPS = {"idle": 5, "walk": 9, "charge": 7, "attack": 13, "recovery": 8, "hit": 12, "death": 7}

# A restrained hand-authored palette: cool dusk shadows, warm copper feathers,
# clean bone/skin lights and a small, readable amber eye accent.
INK="#222331"; SHADE="#343646"; COOL="#4f596b"; COOL_L="#77859a"
SKIN_D="#9e665c"; SKIN="#d8a18b"; SKIN_L="#f3c6a4"; SKIN_H="#ffe0bb"
PLUM_D="#542f48"; PLUM="#79445c"; PLUM_L="#a55a62"
RUST_D="#743f38"; RUST="#b65e42"; COPPER="#df8b54"; GOLD="#f2bd73"
SASH_D="#46374c"; SASH="#786078"; SASH_L="#ae8a9b"
LEG_D="#543e3c"; TALON="#d0a06d"; TALON_L="#f0c487"
WHITE="#fff0d6"


def poly(d, pts, fill, outline=INK, width=2):
    d.polygon(pts, fill=fill)
    if outline:
        d.line([*pts, pts[0]], fill=outline, width=width, joint="curve")


def line(d, pts, color, width=2):
    d.line(pts, fill=color, width=width, joint="curve")


def feather(d, pts, base, light, edge=INK):
    poly(d, pts, base, edge, 2)
    # One broad highlight plane gives each feather a clean, graphic overlap.
    if len(pts) >= 4:
        a, b, c = pts[0], pts[1], pts[-2]
        poly(d, [a, b, ((b[0]+c[0])//2, (b[1]+c[1])//2), ((a[0]+c[0])//2, (a[1]+c[1])//2)], light, None)


def wing(d, x, y, side, opened, beat=0, folded=False, hit=False, dying=0):
    """Layered pinion rooted behind the shoulder, with readable primaries."""
    s=side
    if dying >= 5:
        # Broken, feathered wing collapses in a different silhouette.
        span=26 if dying < 7 else 19
        poly(d,[(x,y),(x+s*13,y-9),(x+s*span,y-7),(x+s*(span+4),y+3),(x+s*19,y+9),(x+s*8,y+8)],PLUM_D,INK)
        feather(d,[(x+s*9,y+4),(x+s*16,y+2),(x+s*18,y+17),(x+s*14,y+23)],RUST_D,RUST)
        return
    if opened:
        reach=36 + (2 if beat in (1,2) else 0)
        lift=15 if beat in (0,1) else 5
        # Back arm/leading spar, broad upper covert fan.
        poly(d,[(x,y+4),(x+s*12,y-11-lift//3),(x+s*reach,y-23-lift),(x+s*(reach-3),y-13-lift),(x+s*24,y+2),(x+s*13,y+11)],PLUM_D,INK)
        poly(d,[(x+s*7,y+1),(x+s*20,y-13-lift//3),(x+s*(reach-5),y-20-lift),(x+s*34,y-10-lift//2),(x+s*20,y+4)],PLUM,INK)
        line(d,[(x+s*13,y-1),(x+s*(reach-7),y-18-lift)],SASH_L,2)
        # Five separated primaries fan beyond the arm and remain inside the 128px cel.
        tips=[(reach-5,-19-lift),(reach+3,-8-lift),(reach+7,4-lift),(reach+5,16-lift),(reach-2,26-lift)]
        root=(x+s*19,y+1)
        for i,(tx,ty) in enumerate(tips):
            feather(d,[root,(x+s*(26+i*2),y-5+i*6),(x+s*tx,y+ty),(x+s*(tx-8),y+ty+5),(x+s*(17+i),y+9+i*5)],
                    [RUST,RUST_D,PLUM,PLUM_D,RUST][i], [COPPER,RUST,PLUM_L,PLUM,RUST][i])
        # Tips and flight vanes give an unmistakable outstretched bird-wing contour.
        for i,(tx,ty) in enumerate(tips[:4]):
            line(d,[(x+s*(22+i*2),y+3+i*4),(x+s*(tx-3),y+ty+2)],COPPER if i<2 else PLUM_L,1)
    else:
        # Folded pinions fan behind the arms. Individual pointed feathers remain
        # separated so the silhouette reads as plumage rather than gloves.
        flap = (-2, 1, 4, 1, -2, -3)[beat % 6] if beat and not folded else 0
        y += flap
        poly(d, [(x,y+4),(x+s*5,y-7),(x+s*13,y-10),(x+s*17,y-5),
                 (x+s*12,y+2),(x+s*4,y+10)], PLUM_D, INK)
        # Four distinct coverts and primaries angle outward and down from the wing root.
        fan = [
            ([(3,1),(12,-8),(21,-7),(17,-1),(8,5)], PLUM, PLUM_L),
            ([(5,4),(15,-1),(25,0),(21,6),(10,10)], RUST, COPPER),
            ([(7,7),(18,6),(26,12),(21,18),(12,14)], RUST_D, RUST),
            ([(6,10),(15,14),(21,22),(15,25),(9,18)], PLUM_D, PLUM_L),
        ]
        beat_tip = flap if not folded else 0
        for points, base, light in fan:
            feather(d, [(x+s*px, y+py+beat_tip) for px,py in points], base, light)
        # Shoulder covert overlaps the pinion root without covering the feather edges.
        poly(d, [(x-2,y-2),(x+s*4,y-11),(x+s*11,y-9),(x+s*14,y-2),
                 (x+s*9,y+3),(x+s*2,y+4)], PLUM_L, INK)
        line(d, [(x+s*3,y-1),(x+s*9,y-6),(x+s*13,y-4)], COPPER, 2)


def head(d, x, y, direction, turn=0, hurt=False):
    # Feathered swept crest, anatomically distinct from a human hairstyle.
    crest=RUST if not hurt else RUST_D
    if direction=="north":
        # Rear head with a continuous skull/nape and layered crest.
        poly(d,[(x-12,y-3),(x-14,y-11),(x-10,y-19),(x-4,y-22),(x+5,y-22),(x+12,y-17),(x+14,y-8),(x+10,y+1),(x,y+5),(x-9,y+1)],SKIN_D,INK)
        poly(d,[(x-9,y-11),(x-7,y-17),(x-2,y-19),(x+5,y-18),(x+10,y-12),(x+7,y-5),(x,y-2),(x-6,y-4)],SKIN_L,None)
        poly(d,[(x-10,y),(x-8,y+7),(x,y+11),(x+9,y+6),(x+10,y)],PLUM_D,INK)
        line(d,[(x-4,y+1),(x-3,y+6)],RUST,2); line(d,[(x+4,y+1),(x+3,y+6)],COPPER,2)
        poly(d,[(x-10,y-14),(x-14,y-21),(x-7,y-18),(x-4,y-25),(x+1,y-21),(x+10,y-24),(x+13,y-17),(x+6,y-19),(x,y-15)],PLUM_D,INK)
        poly(d,[(x-5,y-20),(x-3,y-25),(x+2,y-23),(x+1,y-19)],COPPER,None)
    elif direction in ("east","west"):
        s=1 if direction=="east" else -1
        # True mirrored profile, facing the direction named by the row.
        poly(d,[(x-s*7,y+2),(x-s*12,y-5),(x-s*12,y-13),(x-s*6,y-21),(x+s*4,y-22),(x+s*11,y-16),(x+s*13,y-8),(x+s*8,y+2),(x,y+5)],SKIN,INK)
        poly(d,[(x-s*7,y-12),(x-s*4,y-18),(x+s*3,y-19),(x+s*9,y-14),(x+s*4,y-14),(x-s*1,y-10)],SKIN_L,None)
        eye=x+s*5
        poly(d,[(eye-s*3,y-10),(eye,y-12),(eye+s*3,y-10),(eye+s*2,y-7),(eye-s*2,y-7)],INK,None)
        d.point((eye+s,y-9),fill=GOLD)
        line(d,[(eye-s*2,y-13),(eye+s*2,y-13)],PLUM_D,2)
        poly(d,[(x+s*8,y-5),(x+s*16,y-2),(x+s*10,y+2),(x+s*6,y+1)],GOLD,INK,1)
        poly(d,[(x-s*7,y-16),(x-s*12,y-23),(x-s*3,y-20),(x+s*1,y-25),(x+s*10,y-20),(x+s*3,y-18)],PLUM_D,INK)
        poly(d,[(x-s*3,y-21),(x+s*2,y-25),(x+s*6,y-22)],COPPER,None)
        poly(d,[(x-s*9,y-1),(x-s*15,y-4),(x-s*11,y+3)],RUST,None)
        return
    else:
        # South-facing frontal face with paired eyes and small hooked beak.
        poly(d,[(x-12,y-5),(x-13,y-13),(x-8,y-20),(x,y-23),(x+9,y-20),(x+14,y-13),(x+13,y-4),(x+8,y+2),(x,y+5),(x-8,y+2)],SKIN,INK)
        poly(d,[(x-9,y-13),(x-6,y-18),(x,y-20),(x+7,y-18),(x+10,y-13),(x+7,y-10),(x-7,y-10)],SKIN_L,None)
        for s in (-1,1):
            ex=x+s*5
            poly(d,[(ex-3,y-10),(ex,y-12),(ex+3,y-10),(ex+2,y-7),(ex-2,y-7)],INK,None)
            d.point((ex,y-9),fill=GOLD); d.point((ex+1,y-9),fill=INK)
            line(d,[(ex-3,y-13),(ex+2,y-14)],SKIN_D,1)
        poly(d,[(x-2,y-4),(x+1,y-4),(x+2,y+1),(x-1,y+2)],SKIN_D,None)
        poly(d,[(x-2,y+1),(x+2,y+1),(x+5,y+4),(x,y+7),(x-4,y+4)],GOLD,INK,1)
        d.point((x+1,y+3),fill=COPPER)
        poly(d,[(x-9,y-15),(x-12,y-22),(x-5,y-20),(x-1,y-24),(x+3,y-20),(x+11,y-22),(x+9,y-14)],PLUM_D,INK)
        poly(d,[(x-4,y-19),(x-2,y-24),(x+2,y-21)],COPPER,None)
        poly(d,[(x+5,y-18),(x+11,y-23),(x+12,y-19)],RUST,None)
        return


def body(d, x, foot, direction, action, frame, sign, lean=0, hurt=False):
    # Shoulder-height humanoid torso, flight-scaled without dwarfing the hero.
    bob={"idle":[0,-1,0,1],"walk":[0,-1,1,0,-1,1],"charge":[0,-1,-2,-3,-2,-1],
         "attack":[0,-3,-2,1,3,1,0],"recovery":[2,3,2,1,0],"hit":[0,2,1],"death":[0,1,3,5,7,8,9,9]}[action][frame]
    cy=foot-57+bob
    x+=lean
    if action=="death" and frame>=5:
        # Final death beats: bird-woman falls onto her side at the same floor anchor,
        # wings splayed across the ground and face tucked against the shoulder.
        wy=foot-18
        for s in (-1,1):
            poly(d,[(x+s*8,wy-7),(x+s*20,wy-13),(x+s*39,wy-8),(x+s*43,wy),(x+s*37,wy+6),(x+s*18,wy+4)],PLUM_D,INK)
            poly(d,[(x+s*13,wy-5),(x+s*25,wy-10),(x+s*38,wy-5),(x+s*29,wy-1)],PLUM,INK)
            for k in range(3):
                feather(d,[(x+s*(16+k*3),wy-2+k*2),(x+s*(25+k*2),wy-8+k*2),
                           (x+s*(42-k*2),wy-2+k*2),(x+s*(37-k),wy+4+k*2),(x+s*(20+k),wy+3+k*2)],
                        [RUST,PLUM,RUST_D][k],[COPPER,PLUM_L,RUST][k])
        # Sideways torso, tucked sash and bent legs form one grounded silhouette.
        poly(d,[(x-18,foot-30),(x-8,foot-34),(x+11,foot-29),(x+20,foot-20),(x+15,foot-10),(x-7,foot-9),(x-21,foot-17)],PLUM_D,INK)
        poly(d,[(x-10,foot-28),(x+5,foot-26),(x+11,foot-20),(x-4,foot-16),(x-16,foot-20)],RUST,INK)
        line(d,[(x-8,foot-26),(x-1,foot-22),(x+6,foot-21)],COPPER,3)
        poly(d,[(x-7,foot-16),(x+11,foot-17),(x+13,foot-12),(x+5,foot-9),(x-10,foot-10)],SASH_D,INK)
        line(d,[(x-5,foot-15),(x+8,foot-15)],SASH_L,2)
        # Neck/head overlap is deliberate: the cheek rests against the upper mantle.
        head(d,x-13,foot-24,direction,turn=lean,hurt=False)
        poly(d,[(x+6,foot-15),(x+17,foot-14),(x+24,foot-8),(x+22,foot-4),(x+12,foot-6),(x+1,foot-9)],LEG_D,INK)
        line(d,[(x+12,foot-10),(x+19,foot-7)],TALON,3)
        poly(d,[(x+20,foot-7),(x+31,foot-5),(x+32,foot-2),(x+26,foot-1),(x+18,foot-3)],TALON,INK,1)
        return
    # Feather mantle and shoulder silhouette, wings behind body.
    openwing=action=="attack" and frame in (0,1,2,3)
    charge=action=="charge"
    down=frame if action=="death" else 0
    wing(d,x-8,cy-3,-1,openwing,frame,folded=charge,hit=hurt,dying=down)
    wing(d,x+8,cy-3,1,openwing,frame,folded=charge,hit=hurt,dying=down)

    # Neck/shoulder collar: warm feather points frame the pale face.
    poly(d,[(x-9,cy-22),(x-6,cy-29),(x+6,cy-29),(x+10,cy-21),(x+8,cy-15),(x-8,cy-15)],SKIN_D,INK)
    poly(d,[(x-8,cy-23),(x-5,cy-29),(x+4,cy-29),(x+7,cy-22)],SKIN_L,None)
    # North presents a feathered back; the copper breast is reserved for south/side views.
    poly(d,[(x-12,cy-19),(x-19,cy-15),(x-17,cy-5),(x-14,cy+4),(x+13,cy+4),(x+18,cy-7),(x+15,cy-16),(x+8,cy-20)],PLUM_D,INK)
    if direction=="north":
        poly(d,[(x-9,cy-17),(x-12,cy-10),(x-8,cy-2),(x,cy+2),(x+8,cy-2),(x+12,cy-10),(x+7,cy-17),(x,cy-19)],PLUM,INK)
        for side in (-1,1):
            for k in range(3):
                feather(d,[(x+side*3,cy-15+k*5),(x+side*9,cy-17+k*5),(x+side*13,cy-12+k*5),(x+side*7,cy-9+k*5)],
                        PLUM_D if k<2 else RUST_D,PLUM_L if k<2 else RUST)
        line(d,[(x,cy-16),(x,cy-2)],SASH_L,2)
    else:
        poly(d,[(x-9,cy-17),(x-14,cy-12),(x-12,cy-4),(x-5,cy+1),(x+4,cy+2),(x+11,cy-4),(x+9,cy-14),(x+5,cy-18)],RUST,INK)
        poly(d,[(x-7,cy-15),(x-3,cy-17),(x+1,cy-8),(x+5,cy-14),(x+8,cy-11),(x+3,cy-2),(x-4,cy-3)],COPPER,None)
        line(d,[(x-8,cy-12),(x-4,cy-6),(x,cy-4)],GOLD,2)
    # Bent arms tuck across sternum; action poses extend in the flight strike.
    if action=="attack" and frame in (1,2):
        poly(d,[(x-14,cy-15),(x-24,cy-9),(x-30,cy-1),(x-25,cy+3),(x-17,cy-4),(x-9,cy-10)],SKIN_D,INK)
        line(d,[(x-23,cy-8),(x-17,cy-8),(x-12,cy-12)],SKIN_L,3)
        poly(d,[(x+14,cy-14),(x+21,cy-7),(x+26,cy+1),(x+21,cy+4),(x+14,cy-3),(x+8,cy-10)],SKIN,INK)
    else:
        poly(d,[(x-14,cy-15),(x-21,cy-10),(x-22,cy-1),(x-17,cy+3),(x-11,cy-5),(x-7,cy-10)],SKIN_D,INK)
        poly(d,[(x-18,cy-10),(x-19,cy-3),(x-16,cy),(x-13,cy-7)],SKIN_L,None)
        poly(d,[(x+13,cy-15),(x+20,cy-10),(x+20,cy-1),(x+15,cy+3),(x+10,cy-5),(x+7,cy-10)],SKIN,INK)
        poly(d,[(x+15,cy-11),(x+17,cy-3),(x+14,cy)],SKIN_H,None)
    # Layered belt and weathered sash tied tight to body; no loose ground-level cloth.
    poly(d,[(x-13,cy+1),(x+13,cy+1),(x+15,cy+8),(x+8,cy+11),(x-10,cy+10),(x-15,cy+6)],SASH_D,INK)
    poly(d,[(x-12,cy+2),(x+11,cy+2),(x+12,cy+5),(x-10,cy+5)],SASH_L,None)
    poly(d,[(x-2,cy+2),(x+3,cy+2),(x+4,cy+7),(x-1,cy+7)],COPPER,INK,1)
    # Tucked split flight sash ends stop above thigh joint.
    poly(d,[(x-9,cy+8),(x-6,cy+8),(x-8,cy+16),(x-12,cy+14)],PLUM,INK,1)
    poly(d,[(x+6,cy+8),(x+10,cy+8),(x+12,cy+14),(x+7,cy+16)],PLUM_D,INK,1)

    # Raptor thighs, scaled shanks and hooked talons with stable grounded footline.
    stride=0
    if action=="walk": stride=[-4,-2,2,4,1,-2][frame]
    elif action=="attack" and frame in (2,3): stride=4
    elif action=="recovery": stride=[3,2,1,0,0][frame]
    elif action=="hit": stride=[-2,2,0][frame]
    # Keep the face attached to the nape through the fall; final frames tuck it toward the body.
    hx=x-6 if action=="death" and frame>=4 else x
    hy=cy-10 if action=="death" and frame>=4 else cy-17
    head(d,hx,hy,direction,turn=lean,hurt=hurt)
    if hurt:
        line(d,[(x-8,cy-27),(x-4,cy-22)],WHITE,1)
        line(d,[(x-10,cy-20),(x-6,cy-16)],SKIN_H,1)
    if action=="death" and frame>=4:
        # Sideways fold with legs tucked; keep fragments contained and grounded.
        poly(d,[(x-14,cy+9),(x-3,cy+8),(x+9,cy+13),(x+14,cy+21),(x+8,cy+24),(x-9,cy+20)],LEG_D,INK)
        line(d,[(x-10,cy+13),(x-2,cy+16)],TALON,3)
        poly(d,[(x+8,cy+20),(x+18,cy+23),(x+19,cy+27),(x+14,cy+27)],TALON,INK,1)
        return
    for idx,s in enumerate((-1,1)):
        lx=x+s*7+(stride if idx==0 else -stride)
        top=cy+9
        poly(d,[(lx-5,top),(lx+4,top),(lx+7,top+8),(lx+4,top+13),(lx-5,top+11),(lx-7,top+5)],SKIN_D if idx==0 else SKIN,INK)
        poly(d,[(lx-4,top+10),(lx+4,top+12),(lx+3,top+22),(lx+1,top+29),(lx-4,top+27),(lx-5,top+19)],LEG_D,INK)
        line(d,[(lx-2,top+15),(lx-1,top+25)],TALON,2)
        poly(d,[(lx-7,top+25),(lx+2,top+26),(lx+7,top+29),(lx+8,top+33),(lx+4,top+35),(lx-10,top+34),(lx-14,top+31)],TALON,INK)
        for toe in range(3):
            tx=lx-10+toe*6
            poly(d,[(tx,top+31),(tx+4,top+31),(tx+5,top+34),(tx+2,top+37),(tx-1,top+35)],TALON_L if toe==1 else TALON,INK,1)
            d.point((tx+2,top+36),fill=INK)



def draw_frame(action, frame, direction):
    im=Image.new("RGBA",(CELL,CELL),(0,0,0,0)); d=ImageDraw.Draw(im)
    # Foot shadow stays restrained and fixed to the actual collision footprint.
    d.ellipse((42,FOOT-3,86,FOOT+3),fill=(20,25,37,72))
    sign=-1 if direction=="west" else 1
    lean=0
    if action=="attack": lean=[-2,2,6,5,1,-2,0][frame]*sign
    elif action=="hit": lean=[-4,4,0][frame]
    elif action=="death": lean=-min(frame,6)//2
    body(d,64,FOOT,direction,action,frame,sign,lean=lean,hurt=action=="hit")
    # Charged pinion glints and release feather cue at the exact lunge start.
    if action=="charge" and frame>=3:
        for side in (-1,1):
            d.point((64+side*(28+frame),32-frame%2),fill=GOLD)
            d.point((64+side*(24+frame),35),fill=COPPER)
    if action=="attack" and frame==0:
        # A clipped-range of two flight feathers defines the beak/wing snap without FX noise.
        if direction in ("south","east","west"):
            s=1 if direction=="south" or direction=="east" else -1
            px=64+s*28
            feather(d,[(px,51),(px+s*11,47),(px+s*20,43),(px+s*18,49),(px+s*7,55)],GOLD,WHITE,INK)
    return im


def write_manifest(definition):
    """Replace only this creature's manifest entry; preserve all unrelated bytes."""
    content=MANIFEST.read_text()
    start=content.index("[",content.index('"assets"'))
    decoder=json.JSONDecoder(); index=start+1; previous=index; span=None
    while index<len(content):
        while content[index].isspace(): index+=1
        if content[index]=="]": break
        item,end=decoder.raw_decode(content,index)
        if item["id"]==definition["id"]: span=(index,end)
        previous=index=end
        while content[index].isspace(): index+=1
        if content[index]==",": index+=1
    block=json.dumps(definition,ensure_ascii=False,indent=2).replace("\n","\n    ")
    if span is None: content=content[:previous]+",\n    "+block+content[previous:]
    else:
        a,b=span; content=content[:a]+block+content[b:]
    MANIFEST.write_text(content)


def main():
    rows=len(ORDER)*len(DIRECTIONS)
    atlas=Image.new("RGBA",(CELL*8,CELL*rows),(0,0,0,0))
    for ai,action in enumerate(ORDER):
        for di,direction in enumerate(DIRECTIONS):
            row=ai*len(DIRECTIONS)+di
            for frame in range(8):
                src=min(frame,FRAMES[action]-1)
                cel=draw_frame(action,src,direction)
                x0,y0,x1,y1=cel.getbbox()
                assert min(x0,y0,CELL-x1,CELL-y1)>0,(action,direction,frame,(x0,y0,x1,y1))
                atlas.alpha_composite(cel,(frame*CELL,row*CELL))
    OUT.mkdir(parents=True,exist_ok=True); SHEET.parent.mkdir(parents=True,exist_ok=True)
    atlas.save(SHEET,optimize=True)
    # Reviewer contact: 7 actions x 4 directions, representative first/impact/last frames.
    thumbs=[]
    for action in ORDER:
        for direction in DIRECTIONS:
            for f in (0, min(FRAMES[action]-1, 2), FRAMES[action]-1):
                thumbs.append((action,direction,f,draw_frame(action,f,direction)))
    scale=2; pad=8; label_h=16; cols=6; tw=CELL*scale; th=CELL*scale+label_h
    rows_preview=math.ceil(len(thumbs)/cols)
    sheet=Image.new("RGB",(cols*(tw+pad)+pad,rows_preview*(th+pad)+pad),(37,39,49))
    sd=ImageDraw.Draw(sheet)
    for i,(a,di,f,img) in enumerate(thumbs):
        xx=pad+(i%cols)*(tw+pad); yy=pad+(i//cols)*(th+pad)
        # nearest-neighbor preserves the source pixel clusters for review.
        sheet.paste(img.resize((tw,tw),Image.Resampling.NEAREST),(xx,yy),img.resize((tw,tw),Image.Resampling.NEAREST))
        sd.text((xx+2,yy+tw+1),f"{a} / {di} / {f}",fill=(235,220,188))
    PREVIEW.parent.mkdir(parents=True,exist_ok=True); sheet.save(PREVIEW)

    digest=hashlib.sha256(SHEET.read_bytes()).hexdigest()
    write_manifest({
        "id":"harpy","name":"Harpy","role":"pinion duelist / returning feather hunter",
        "file":"harpy_actions.png","cell_px":[CELL,CELL],
        "layout":"128px action-major cels; north, west, east, south; grounded foot line y=104; 8 frame columns with held terminal cels",
        "texture_pixels_per_unit":1.65,"direction_order":list(DIRECTIONS),
        "actions":{
            "idle":{"frames":FRAMES["idle"],"fps":FPS["idle"],"loop":True},
            "walk":{"frames":FRAMES["walk"],"fps":FPS["walk"],"loop":True},
            "charge":{"frames":FRAMES["charge"],"fps":FPS["charge"],"loop":False,"impact_frame":5},
            "attack":{"frames":FRAMES["attack"],"fps":FPS["attack"],"loop":False,"impact_frame":0},
            "recovery":{"frames":FRAMES["recovery"],"fps":FPS["recovery"],"loop":False},
            "hit":{"frames":FRAMES["hit"],"fps":FPS["hit"],"loop":False},
            "death":{"frames":FRAMES["death"],"fps":FPS["death"],"loop":False},
        },
        "action_order":list(ORDER),"foot_y":FOOT,
        "source_file":"art-v3/creatures/harpy-authored/build_harpy.py",
        "sha256":digest,"size_bytes":SHEET.stat().st_size
    })
    print(f"wrote {SHEET} {atlas.size} sha256={digest}")
    print(f"preview {PREVIEW} {sheet.size}")


if __name__=="__main__": main()
