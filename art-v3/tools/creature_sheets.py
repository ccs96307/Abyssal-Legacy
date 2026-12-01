#!/usr/bin/env python3
"""Deterministic, hand-authored pixel sprite sheets for Abyssal Legacy.

Layout for regular actors: each action is a row block in [N,W,E,S] direction
order; one 32x40 cell per frame; columns are frames. Short animations repeat the
last frame to four columns, so importers can use constant-width rows.
Guardian: same contract with 64x64 cells and six columns per action row.
No fonts, models, or third-party images are used.
"""
from __future__ import annotations
from pathlib import Path
from PIL import Image, ImageDraw, ImageChops
import hashlib, json

ROOT = Path(__file__).resolve().parents[1] / 'creatures'
OUT = ROOT / 'sheets'
PREVIEW = ROOT / 'preview'
OUT.mkdir(parents=True, exist_ok=True)
PREVIEW.mkdir(parents=True, exist_ok=True)
DIRS = ['north', 'west', 'east', 'south']
ACTIONS = {'idle':4, 'walk':4, 'attack':4, 'hit':2, 'death':4}

# Deliberate shared edge ramp; each creature has a distinct material/body ramp.
INK = '#10151d'; EDGE = '#25313b'; GOLD = '#f3cc72'; SPIRIT = '#6dd9c7'
PALETTES = {
 'goblin_archer': dict(shadow='#3c4936', skin='#7d9b55', skin_hi='#b1c47a', cloth='#594337', cloth_hi='#87604a', metal='#85948c', accent='#d4a257'),
 'goblin_captain': dict(shadow='#493b32', skin='#7f9854', skin_hi='#c5b974', cloth='#49332e', cloth_hi='#855246', metal='#a99c7b', accent='#e4ae57'),
 'cave_spider': dict(shadow='#22323d', body='#3e6471', body_hi='#719ba0', shell='#25333f', shell_hi='#678e93', accent='#69dfd0'),
 'skeleton_warrior': dict(shadow='#343a43', bone='#a9a58f', bone_hi='#e4d7b5', cloth='#4a3b48', cloth_hi='#766073', metal='#828b8c', accent='#efc36c'),
 'skeleton_archer': dict(shadow='#303743', bone='#a4a294', bone_hi='#ddd0ae', cloth='#394858', cloth_hi='#5d7280', metal='#828b8c', accent='#91b1bb'),
 'tomb_guardian': dict(shadow='#323142', bone='#817c89', bone_hi='#b7afad', cloth='#4a4056', cloth_hi='#71617b', metal='#65737d', accent='#d4b46d'),
 'giant_rat': dict(shadow='#43383b', body='#816268', body_hi='#b8877e', fur='#55454c', fur_hi='#997278', accent='#d57578'),
}

SPECIES = {
 'goblin_archer': {'name':'Goblin Archer','role':'ranged skirmisher','cell':[32,40], 'ramp':['#10151d','#3c4936','#7d9b55','#b1c47a','#594337','#d4a257']},
 'goblin_captain': {'name':'Goblin Captain','role':'elite commander','cell':[32,40], 'ramp':['#10151d','#493b32','#7f9854','#c5b974','#855246','#e4ae57']},
 'cave_spider': {'name':'Cave Spider','role':'pounce and poison','cell':[32,32], 'ramp':['#10151d','#22323d','#3e6471','#719ba0','#25333f','#69dfd0']},
 'skeleton_warrior': {'name':'Skeleton Warrior','role':'guard and sword strike','cell':[32,40], 'ramp':['#10151d','#343a43','#a9a58f','#e4d7b5','#4a3b48','#efc36c']},
 'skeleton_archer': {'name':'Skeleton Archer','role':'backstep and ranged shot','cell':[32,40], 'ramp':['#10151d','#303743','#a4a294','#ddd0ae','#394858','#91b1bb']},
 'tomb_guardian': {'name':'Undead Tomb Guardian','role':'heavy glaive and ward','cell':[32,40], 'ramp':['#10151d','#323142','#817c89','#b7afad','#4a4056','#d4b46d']},
 'giant_rat': {'name':'Giant Rat','role':'low rush and bite','cell':[32,32], 'ramp':['#10151d','#43383b','#816268','#b8877e','#55454c','#d57578']},
}

def col(p, name): return p.get(name, INK)

def outline_poly(d, pts, color): d.polygon(pts, fill=color)

def draw_humanoid(kind, direction, action, frame, size=(32,40)):
    p=PALETTES[kind]; im=Image.new('RGBA',size,(0,0,0,0)); d=ImageDraw.Draw(im)
    w,h=size; cx=w//2
    phase=[0,1,0,-1][frame%4] if action=='idle' else ([0,-1,0,1][frame%4] if action=='walk' else 0)
    lean = [0,0,1,2][frame%4] if action=='attack' else ([0,0,-1,0][frame%4] if action=='hit' else 0)
    collapse = [0,3,6,9][frame%4] if action=='death' else 0
    lift = 1 if action=='attack' and frame in (1,2) else 0
    # Contact shadow stays under the feet through every animation.
    d.ellipse((cx-8, h-6, cx+8, h-3), fill=(11,15,20,110))
    if collapse >= 8:
        # Final silhouette is a fallen, still-readable remnant with material cue.
        d.ellipse((6,h-15,26,h-5), fill=col(p,'shadow'))
        d.line((9,h-12,23,h-8), fill=col(p,'cloth_hi'), width=2)
        d.rectangle((cx-2,h-16,cx+3,h-12), fill=col(p,'accent'))
        if frame==3:
            d.point((cx+5,h-18), fill=col(p,'accent'))
        return im
    shift = -lean if direction=='east' else (lean if direction=='west' else 0)
    cy = phase - collapse//3
    def R(box, fill):
        x1,y1,x2,y2=box; d.rectangle((x1+shift,y1+cy,x2+shift,y2+cy), fill=fill)
    def L(pts, fill, width=1):
        d.line([(x+shift,y+cy) for x,y in pts], fill=fill, width=width)
    if action=='hit' and frame==0:
        # Single clear ivory impact glint, not a noise cloud.
        d.point((3,18), fill='#f2dfb0'); d.point((27,15), fill='#f2dfb0')
    # Direction controls stance and facial visibility. N is the back of the head,
    # E/W are actual side profiles, not mirrored front-facing crops.
    north=direction=='north'; side=direction in ('east','west')
    if direction=='west':
        # Draw all major elements in east-facing coordinates, then flip once below.
        pass
    # Legs and shoes; walk gait alternates one readable foot forward.
    gait = ((frame % 4) in (1,2)) if action=='walk' else (action=='attack' and frame>=2)
    R((cx-6,27,cx-1,34), col(p,'shadow')); R((cx+1,27,cx+6,34), col(p,'shadow'))
    if gait:
        R((cx-7,30,cx-2,35), col(p,'cloth')); R((cx+2,26,cx+7,33), col(p,'cloth_hi'))
    else:
        R((cx-7,31,cx-1,35), col(p,'cloth_hi')); R((cx+1,29,cx+7,35), col(p,'cloth'))
    R((cx-8,34,cx-1,36), col(p,'shadow')); R((cx+1,34,cx+8,36), col(p,'shadow'))
    # Broad shoulder/torso silhouette.
    R((cx-9,18,cx+9,30), col(p,'shadow'))
    R((cx-8,19,cx+8,29), col(p,'cloth'))
    R((cx-7,20,cx+5,27), col(p,'cloth_hi'))
    R((cx-6,19,cx-4,28), col(p,'shadow'))
    R((cx+5,20,cx+7,26), col(p,'metal'))
    # Tailored edge and utility belt: a shared grounding detail, not random noise.
    R((cx-7,27,cx+7,28), col(p,'shadow')); R((cx-4,28,cx+4,29), col(p,'accent'))
    R((cx-1,27,cx+1,29), '#e9d7a2'); R((cx-8,19,cx-5,20), col(p,'metal'))
    R((cx+5,19,cx+8,20), col(p,'cloth_hi'))
    # Distinct species armor and chest motif.
    if kind=='goblin_archer':
        # Bent bow, quiver and diagonal harness make ranged role obvious.
        R((cx-10,18,cx-7,25), col(p,'skin')); R((cx+7,18,cx+10,25), col(p,'skin_hi'))
        L([(cx-7,21),(cx+2,24),(cx+7,22)], col(p,'accent'), 2)
        R((cx-5,19,cx-3,27), col(p,'shadow')); R((cx+1,20,cx+3,26), col(p,'accent'))
        # Quiver with fletched arrows on the back.
        R((cx+5,15,cx+9,22), col(p,'shadow')); R((cx+6,15,cx+8,20), col(p,'cloth_hi'))
        L([(cx+6,14),(cx+6,18),(cx+8,17)], '#d9cfad', 1)
        # Bow advances through a readable draw/release/recoil rather than a static prop.
        if action=='attack':
            bow=[(11,18,13,25),(10,18,15,25),(9,17,15,26),(11,18,14,25)][frame]
            bx1,by1,bx2,by2=bow
            L([(cx+bx1,by1),(cx+bx2,by1+2),(cx+bx2,by2-2),(cx+bx1,by2)], col(p,'accent'), 1)
            string_x=[cx+10,cx+8,cx+10,cx+12][frame]
            L([(cx+bx1,by1),(string_x,22),(cx+bx1,by2)], '#e4d5ae', 1)
            if frame==1: L([(cx+2,22),(cx+8,21),(cx+11,22)], '#e7e0c6',1)
            if frame==2: L([(cx+8,21),(cx+13,20)], '#f4d59c',1)
        else:
            L([(cx+11,18),(cx+13,20),(cx+13,25),(cx+11,27)], col(p,'accent'), 1)
            L([(cx+11,18),(cx+10,22),(cx+11,27)], '#dbc89b', 1)
    elif kind=='goblin_captain':
        R((cx-11,16,cx+11,24), col(p,'shadow')); R((cx-9,17,cx+9,22), col(p,'metal'))
        R((cx-8,18,cx+7,20), col(p,'accent')); R((cx-4,22,cx+4,27), col(p,'cloth_hi'))
        # Captain sash and oversized notched cleaver.
        L([(cx-6,20),(cx-1,24),(cx+3,28)], col(p,'accent'),2)
        R((cx-7,7,cx+7,13), col(p,'cloth_hi'))
        R((cx-8,6,cx-5,10), col(p,'accent')); R((cx+5,6,cx+8,10), col(p,'accent'))
        if action=='attack':
            cleaver=[(11,21,14,15),(10,19,14,11),(9,22,16,12),(10,25,15,19)][frame]
            gx,gy,bx,by=cleaver
            L([(cx+8,23),(cx+gx,gy),(cx+bx,by),(cx+bx+3,by+4),(cx+bx,by+7)], '#b6aea0',2)
            R((cx+6,22,cx+9,24), col(p,'accent'))
            if frame==2:L([(cx+bx,by),(cx+bx+4,by-2)], '#fff0ca',1)
        else:
            L([(cx+9,22),(cx+11,15),(cx+15,14),(cx+14,19),(cx+11,21)], '#b6aea0',2)
    elif kind=='skeleton_warrior':
        # Rib cage and shoulder plates.
        R((cx-6,20,cx+6,27), col(p,'bone'))
        for yy in (21,23,25): L([(cx-5,yy),(cx+5,yy)], col(p,'shadow'),1)
        R((cx-11,18,cx-7,23), col(p,'metal')); R((cx+7,18,cx+11,23), col(p,'metal'))
        R((cx-2,24,cx+2,27), col(p,'accent'))
        # Short straight sword and chipped buckler.
        if action=='attack':
            sword=[(10,21,12,12),(12,18,14,8),(11,15,17,7),(9,20,12,12)][frame]
            sx,sy,tx,ty=sword
            L([(cx+sx,sy),(cx+tx,ty)], '#ddd9c8',2)
            L([(cx+sx-2,sy+1),(cx+sx+3,sy-1)], col(p,'accent'),1)
            if frame==2:L([(cx+tx-1,ty+1),(cx+tx+2,ty-2)], '#fff0ca',1)
        else:
            L([(cx+9,20),(cx+11,16),(cx+12,11),(cx+14,8)], '#ddd9c8',2)
        R((cx+7,20,cx+10,22), col(p,'accent'))
        R((cx-14,21,cx-10,27), col(p,'shadow')); R((cx-13,22,cx-11,26), col(p,'metal'))
    elif kind=='skeleton_archer':
        R((cx-5,20,cx+5,26), col(p,'bone'))
        for yy in (21,23,25): L([(cx-4,yy),(cx+4,yy)], col(p,'shadow'),1)
        R((cx-8,18,cx-6,28), col(p,'cloth_hi')); R((cx+5,15,cx+9,23), col(p,'shadow'))
        if action=='attack':
            draw=[(10,17,12,27),(9,17,15,24),(11,18,17,21),(12,20,14,27)][frame]
            bx1,by1,bx2,by2=draw
            L([(cx+bx1,by1),(cx+bx2,by1+2),(cx+bx2+1,by2),(cx+bx1,by2)], col(p,'accent'),1)
            L([(cx+bx1,by1),(cx+bx1+1,22),(cx+bx1,by2)], '#ddd9c8',1)
            L([(cx+1,21),(cx+7,20),(cx+bx1,22)], col(p,'bone_hi'),1)
            if frame==2:L([(cx+bx1+3,21),(cx+bx1+9,20)], '#e9e4d2',1)
        else:
            L([(cx+10,17),(cx+13,19),(cx+14,23),(cx+12,27)], col(p,'accent'),1)
            L([(cx+10,17),(cx+11,22),(cx+12,27)], '#ddd9c8',1)
            L([(cx+1,21),(cx+7,20),(cx+10,22)], col(p,'bone_hi'),1)
    elif kind=='tomb_guardian':
        # Heavy stepped armor and a ribbed funerary mantle.
        R((cx-12,17,cx+12,28), col(p,'metal')); R((cx-10,18,cx+10,26), col(p,'cloth_hi'))
        R((cx-8,18,cx-5,24), col(p,'shadow')); R((cx+5,18,cx+8,24), col(p,'shadow'))
        R((cx-5,20,cx+5,28), col(p,'bone'))
        for yy in (21,23,25): L([(cx-4,yy),(cx+4,yy)], col(p,'shadow'),1)
        R((cx-3,22,cx+3,25), col(p,'accent'))
        # Broad glaive cycles from a high guard through a distinct thrust and recovery.
        glaive=[(9,26,12,11),(10,22,15,8),(10,24,19,17),(8,26,12,13)][frame] if action=='attack' else (9,28,14,8)
        gx,gy,tx,ty=glaive
        L([(cx+gx,gy),(cx+tx,ty)], '#c2b6a1',2)
        L([(cx+tx-3,ty+5),(cx+tx,ty),(cx+tx+3,ty+4),(cx+tx,ty+7)], col(p,'accent'),1)
        if action=='attack' and frame==2:L([(cx+tx,ty),(cx+tx+5,ty-2)],'#fff0ca',1)
    # Head silhouette, ears/hood/horns.
    if kind.startswith('goblin'):
        # Long asymmetric ears are a clear goblin read.
        R((cx-8,9,cx-2,14), col(p,'shadow')); R((cx+2,8,cx+9,14), col(p,'shadow'))
        R((cx-7,10,cx-2,12), col(p,'skin')); R((cx+3,9,cx+8,12), col(p,'skin_hi'))
        # Broad nose ridge, one bright eye, and a tiny tooth break keep the face legible at 2×.
        R((cx-2,11,cx+2,14), col(p,'skin_hi')); R((cx+2,11,cx+4,12), INK)
        R((cx+3,11,cx+3,11), '#f3df9a'); R((cx-1,15,cx+2,16), col(p,'shadow'))
        R((cx+1,15,cx+2,15), '#e9ddbd')
    elif kind.startswith('skeleton') or kind=='tomb_guardian':
        R((cx-7,7,cx+7,17), col(p,'shadow')); R((cx-6,8,cx+6,16), col(p,'bone'))
        R((cx-5,8,cx+4,11), col(p,'bone_hi')); R((cx-4,12,cx+4,14), col(p,'bone'))
        # Stable eye sockets and nasal notch.
        R((cx-4,11,cx-2,13), col(p,'shadow')); R((cx+2,11,cx+4,13), col(p,'shadow'))
        R((cx-1,13,cx+1,15), col(p,'shadow'))
        R((cx-3,15,cx+3,16), '#726c68')
        if kind=='skeleton_archer': R((cx-7,6,cx+7,8), col(p,'cloth_hi'))
        if kind=='tomb_guardian':
            R((cx-9,7,cx-6,12), col(p,'accent')); R((cx+6,6,cx+9,12), col(p,'accent'))
            R((cx-4,6,cx+4,8), col(p,'metal'))
    else:
        # Worn hood, one bright eye pair.
        R((cx-7,6,cx+7,17), col(p,'shadow')); R((cx-6,7,cx+6,15), col(p,'skin'))
        R((cx-6,7,cx+6,10), col(p,'skin_hi'))
        if direction=='south':
            R((cx-4,11,cx-2,13), INK); R((cx+2,11,cx+4,13), INK)
            R((cx+4,12,cx+5,12), col(p,'accent'))
        else:
            R((cx-3,11,cx+1,13), INK); R((cx+1,13,cx+3,14), col(p,'cloth_hi'))
    # Direction shading: only the back-facing layer on N, cheek on profile.
    if north:
        R((cx-4,9,cx+4,15), col(p,'shadow'))
        R((cx-3,9,cx+3,12), col(p,'cloth_hi'))
        if kind.startswith('skeleton') or kind=='tomb_guardian':
            R((cx-1,11,cx+1,14), col(p,'accent'))
    elif side:
        R((cx-1,11,cx+5,12), col(p,'accent'))
    # Hand-placed bevels and stitch marks follow the material planes, not random noise.
    if kind=='goblin_archer':
        L([(cx-7,19),(cx-4,20),(cx-2,22)], '#bd9667',1)
        L([(cx+6,22),(cx+8,24),(cx+7,27)], '#d0b67d',1)
        R((cx-5,25,cx-4,26), '#c89b61'); R((cx+2,24,cx+3,25), '#b0bf7a')
        if direction=='south': R((cx-2,11,cx-1,11), '#f3df9a')
    elif kind=='goblin_captain':
        # Medallion, torn mantle hem, and the cleaver's chipped steel face.
        R((cx-2,20,cx+2,22), '#d49a4d'); R((cx-1,20,cx+1,21), '#f0cf78')
        L([(cx-9,22),(cx-6,24),(cx-7,27)], '#c78a54',1)
        if action=='attack':
            L([(cx+12,13),(cx+14,14),(cx+13,17)], '#e4d5b7',1)
            if frame==2: d.point((cx+15,18), '#f9e7bf')
    elif kind=='skeleton_warrior':
        # Ivory bone planes alternate warm lit edges and cool sockets.
        L([(cx-5,21),(cx-3,20),(cx-1,21)], col(p,'bone_hi'),1)
        R((cx-4,23,cx-3,23), '#eee2c5'); R((cx+3,25,cx+4,25), '#eee2c5')
        L([(cx-12,23),(cx-12,26)], '#c2b28f',1)
        if action=='attack' and frame==2: d.point((cx+12,8), '#fff2cc')
    elif kind=='skeleton_archer':
        L([(cx-4,21),(cx-2,20),(cx,21)], col(p,'bone_hi'),1)
        R((cx-8,22,cx-7,25), '#8796a0')
        if action=='attack' and frame in (1,2): L([(cx+11,19),(cx+14,20)], '#f4e7c8',1)
    elif kind=='tomb_guardian':
        # Gilded funerary edge and a centered seal distinguish the heavy guard.
        L([(cx-10,23),(cx-9,26),(cx-7,28)], '#d8c17b',1)
        L([(cx+8,23),(cx+9,26),(cx+7,28)], '#d8c17b',1)
        R((cx-2,23,cx+2,24), '#f0d38c'); R((cx-1,24,cx+1,25), '#b79d62')
    elif kind=='skeleton_warrior' or kind=='skeleton_archer':
        pass
    if (kind.startswith('skeleton') or kind=='tomb_guardian') and direction=='south':
        R((cx-3,12,cx-3,12), '#d7b96c'); R((cx+3,12,cx+3,12), '#d7b96c')
    # Hit flash is a deliberate rim pulse, not a full opaque recolor.
    if action=='hit' and frame==1:
        d.line([(3,19),(3,29)], fill='#f4e4c0', width=1)
        d.point((28,20), fill='#f4e4c0')
    if action=='death' and frame==2:
        d.point((cx,h-12), fill=col(p,'accent'))
    if direction=='west': im=im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return im

def draw_spider(direction, action, frame):
    p=PALETTES['cave_spider']; size=(32,32); im=Image.new('RGBA',size,(0,0,0,0)); d=ImageDraw.Draw(im)
    cx=16; bob=([0,-1,0,1][frame%4] if action in ('idle','walk') else [0,1,2][frame] if action=='death' and frame<3 else 0)
    if action=='death' and frame>=3:
        d.ellipse((7,22,25,28), fill=p['shadow']); d.line((8,26,23,23),fill=p['body_hi'],width=2); return im
    d.ellipse((5,25,27,29), fill=(9,14,20,105))
    # Eight angular legs with distinct forelegs raised for attack and pounce.
    spread=[0,1,2,1][frame%4] if action in ('walk','attack') else 0
    for side in (-1,1):
        for i,y in enumerate((14,17,20,22)):
            sx=cx+side*4; knee=cx+side*(9+spread); foot=cx+side*(14+spread)
            lift=3 if action=='attack' and i in (0,1) else (1 if action=='walk' and (i+frame)%2==0 else 0)
            d.line((sx,y+bob,knee,y-2-lift+bob,foot,y+2-lift+bob), fill=INK,width=3)
            d.line((sx,y+bob,knee,y-2-lift+bob,foot,y+2-lift+bob), fill=p['body'],width=1)
            d.point((foot,y+2-lift+bob), fill=p['body_hi'])
    if action=='attack':
        # Pounce posture: front shell angles into the strike and forelegs frame the bite.
        d.polygon([(7,12),(12,7),(22,7),(27,12),(23,19),(9,19)], fill=INK)
        d.polygon([(9,12),(13,8),(21,8),(25,12),(22,17),(10,17)], fill=p['shell'])
        d.ellipse((12,8,20,16),fill=p['body_hi']); d.ellipse((14,9,18,15),fill=p['body'])
    else:
        d.polygon([(9,13),(12,8),(20,8),(24,13),(22,20),(10,20)], fill=INK)
        d.polygon([(11,13),(13,9),(19,9),(22,13),(20,18),(12,18)], fill=p['shell'])
        d.ellipse((13,9+bob,19,15+bob), fill=p['body_hi'])
    # Eight gem-like eyes, deliberately in two stable rows.
    for x in (12,15,18,21):
        d.point((x,12+bob), fill=p['accent']); d.point((x,15+bob), fill='#e9d6a0')
    # A mint poison sac marks the status effect, never confused with the red hit tell.
    d.rectangle((14,17+bob,18,18+bob),fill='#47c8bd')
    # Chitin plates overlap in stepped ridges; hard cyan catches only top edges.
    d.line((11,10+bob,14,8+bob,19,8+bob),fill=p['shell_hi'],width=1)
    d.line((12,16+bob,9,18+bob,7,22+bob),fill=p['body_hi'],width=1)
    d.polygon([(12,17+bob),(14,20+bob),(13,23+bob),(11,20+bob)],fill=INK)
    d.polygon([(20,17+bob),(18,20+bob),(19,23+bob),(21,20+bob)],fill=INK)
    d.point((14,20+bob),fill='#e4e6c9'); d.point((19,20+bob),fill='#e4e6c9')
    if action=='hit' and frame==0: d.line((5,7,8,5),fill='#f2e4c2',width=1)
    if direction=='north':
        # Face away: back plate texture and no forward-facing eye highlights.
        d.rectangle((13,9,19,16),fill=p['shell_hi'])
        for x in (12,15,18,21): d.point((x,12),fill=p['shell'])
    elif direction=='east':
        # Side-facing profile: narrow carapace, one forward eye row, hooked jaw.
        d.polygon([(11,10),(17,8),(21,11),(23,15),(20,19),(13,19)],fill=INK)
        d.polygon([(13,11),(17,9),(20,12),(21,15),(19,17),(14,17)],fill=p['shell_hi'])
        d.point((20,12),fill=p['accent']); d.point((21,15),fill='#e9d6a0')
        d.polygon([(19,16),(25,17),(22,20),(18,19)],fill=p['body'])
    elif direction=='west': im=im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return im

def draw_rat(direction, action, frame):
    p=PALETTES['giant_rat']; im=Image.new('RGBA',(32,32),(0,0,0,0)); d=ImageDraw.Draw(im)
    cx=15; bob=([0,-1,0,1][frame%4] if action in ('idle','walk') else [0,1,2][frame] if action=='death' and frame<3 else 0)
    if action=='death' and frame>=3:
        d.ellipse((6,17,25,27),fill=p['shadow']); d.line((7,24,20,20),fill=p['body_hi'],width=2); return im
    d.ellipse((4,25,27,28),fill=(9,14,20,105))
    # Tail is a planned S-curve made from clusters; it stays fixed to the rump.
    d.line((7,21,3,21,2,24,4,26,2,28),fill=INK,width=3)
    d.line((7,21,3,21,2,24,4,26,2,28),fill=p['accent'],width=1)
    bobY=bob
    # Low elongated quadruped body with layered fur patches.
    d.ellipse((5,14+bobY,25,25+bobY),fill=INK)
    d.ellipse((7,15+bobY,23,23+bobY),fill=p['fur'])
    d.ellipse((11,13+bobY,25,21+bobY),fill=p['body'])
    d.ellipse((13,14+bobY,23,18+bobY),fill=p['body_hi'])
    # Hind and fore paws shift opposite each other for a clear scurry.
    gait=2 if action=='walk' and frame in (1,2) else 0
    d.rectangle((7,21+bobY,11,27+bobY),fill=INK); d.rectangle((9,22+bobY+gait,11,26+bobY+gait),fill=p['fur_hi'])
    d.rectangle((19,20+bobY,23,27+bobY),fill=INK); d.rectangle((20,21+bobY-gait,22,26+bobY-gait),fill=p['body_hi'])
    # Head and cheek silhouette.
    d.ellipse((18,10+bobY,28,20+bobY),fill=INK); d.ellipse((19,11+bobY,27,18+bobY),fill=p['body'])
    d.polygon([(21,11+bobY),(21,7+bobY),(24,10+bobY)],fill=INK); d.polygon([(22,10+bobY),(22,8+bobY),(24,10+bobY)],fill=p['accent'])
    d.ellipse((25,14+bobY,30,17+bobY),fill=p['body_hi'])
    if direction=='south': d.point((25,13+bobY),fill=INK); d.point((27,14+bobY),fill='#f2dcab')
    else: d.point((25,13+bobY),fill=INK)
    d.point((29,16+bobY),fill=p['accent'])
    # Tufted fur, pink ear interior, whiskers, and incisors make its anatomy read at 2×.
    d.line((10,16+bobY,12,15+bobY,14,16+bobY),fill=p['fur_hi'],width=1)
    d.line((12,19+bobY,14,20+bobY,16,19+bobY),fill=p['body_hi'],width=1)
    d.point((23,10+bobY),fill='#d58a93'); d.line((27,16+bobY,31,15+bobY),fill='#d8b7a8',width=1)
    d.line((27,17+bobY,31,18+bobY),fill='#d8b7a8',width=1)
    # Bite windup: head lowers and incisors become visible before lunging.
    if action=='attack':
        if frame==0:
            d.point((27,13),fill='#f5e9d2'); d.line((25,19,29,19),fill=INK,width=1)
        elif frame==1:
            d.ellipse((21,15,30,21),fill=INK); d.ellipse((23,16,29,19),fill=p['body_hi'])
            d.line((28,18,29,21),fill='#f5e9d2',width=2)
        elif frame==2:
            d.ellipse((21,14,30,20),fill=INK); d.ellipse((23,15,29,18),fill=p['body_hi'])
            d.line((27,17,28,21),fill='#f5e9d2',width=2); d.line((25,18,26,21),fill='#f5e9d2',width=1)
        else:
            d.ellipse((22,12,29,18),fill=INK); d.ellipse((24,13,28,16),fill=p['body_hi'])
            d.line((25,15,29,13),fill=p['accent'],width=1)
    if action=='hit' and frame==0: d.point((20,8),fill='#f2e4c2')
    if direction=='east':
        # A true profile exposes the long muzzle and a single near eye.
        d.ellipse((19,11+bobY,29,19+bobY),fill=INK)
        d.ellipse((21,12+bobY,28,17+bobY),fill=p['body_hi'])
        d.polygon([(26,14+bobY),(31,16+bobY),(26,18+bobY)],fill=p['body'])
        d.point((25,13+bobY),fill='#f2dcab')
        d.line((27,18+bobY,30,19+bobY),fill=p['accent'],width=1)
    if direction=='west': im=im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    if direction=='north':
        # The lifted back and ears indicate away-facing movement without rotating the body.
        d.ellipse((18,11,27,18),fill=p['fur_hi']); d.point((22,15),fill=p['body'])
    return im

def generate_creature(kind):
    spec=SPECIES[kind]; cw,ch=spec['cell']; actions=list(ACTIONS); frames_per=4
    sheet=Image.new('RGBA',(cw*frames_per,ch*len(actions)*4),(0,0,0,0))
    for ai,action in enumerate(actions):
        count=ACTIONS[action]
        for di,direction in enumerate(DIRS):
            for fi in range(frames_per):
                frame=min(fi,count-1)
                if kind=='cave_spider': cell=draw_spider(direction,action,frame)
                elif kind=='giant_rat': cell=draw_rat(direction,action,frame)
                else: cell=draw_humanoid(kind,direction,action,frame,(cw,ch))
                sheet.alpha_composite(cell,(fi*cw,(ai*4+di)*ch))
    return sheet

BOSS_ACTIONS={'idle':4,'telegraph':4,'melee':4,'slam':4,'rift':5,'hit':3,'phase_shift':6,'recovery':4,'death':6}
BOSS_P={'body':'#413951','body_hi':'#76658c','plate':'#2d3141','plate_hi':'#9e91aa','gold':'#d9ac69','core':'#cf62b7','core_hi':'#ffa3df','rift':'#735bd8','ink':'#100f1c'}

def draw_guardian_death(direction, frame):
    # A dedicated six-pose collapse keeps the final remains visible instead of leaving a floating core.
    p=BOSS_P; im=Image.new('RGBA',(64,64),(0,0,0,0)); d=ImageDraw.Draw(im)
    if frame==0:
        im=draw_guardian(direction,'idle',0); d=ImageDraw.Draw(im)
        d.line((25,28,29,32,27,37),fill='#fff1d3',width=2); d.point((39,27),fill=p['core_hi'])
        return im
    d.ellipse((7,52,57,61),fill=(10,9,18,115))
    if frame==1:
        # Stagger: shoulders sink, one knee folds, hands search for balance.
        d.polygon([(17,27),(24,22),(41,23),(49,30),(46,45),(39,51),(22,49),(15,41)],fill=p['ink'])
        d.polygon([(20,29),(26,25),(39,26),(45,31),(43,43),(37,47),(24,46),(19,40)],fill=p['body'])
        d.line((20,30,13,38,18,45),fill=p['ink'],width=6);d.line((20,30,13,38,18,45),fill=p['plate_hi'],width=3)
        d.line((43,30,52,37,50,44),fill=p['ink'],width=6);d.line((43,30,52,37,50,44),fill=p['plate_hi'],width=3)
        d.polygon([(22,42),(31,40),(34,50),(23,54)],fill=p['plate_hi']);d.polygon([(35,41),(43,43),(45,54),(35,52)],fill=p['plate'])
        d.ellipse((26,29,38,42),fill=p['ink']);d.ellipse((28,31,36,40),fill=p['gold']);d.polygon([(32,32),(35,35),(32,39),(29,36)],fill=p['core_hi'])
        d.polygon([(20,25),(24,19),(28,24),(33,20),(38,24),(44,21),(47,28)],fill=p['body_hi'])
        d.point((19,24),fill=p['gold']);d.point((45,22),fill=p['gold'])
    elif frame==2:
        # Forward collapse, torso rotated into the fall, one gauntlet reaching outward.
        d.polygon([(10,34),(20,27),(39,30),(53,39),(52,49),(43,56),(19,53),(9,45)],fill=p['ink'])
        d.polygon([(14,35),(22,30),(39,33),(48,40),(47,47),(40,52),(21,49),(14,43)],fill=p['body'])
        d.polygon([(13,35),(21,30),(34,33),(26,38),(18,43)],fill=p['plate_hi'])
        d.line((13,40,6,45,12,50),fill=p['ink'],width=7);d.line((13,40,6,45,12,50),fill=p['plate_hi'],width=3)
        d.line((46,40,56,44,60,42),fill=p['ink'],width=7);d.line((46,40,56,44,60,42),fill=p['plate_hi'],width=3)
        d.ellipse((29,36,41,48),fill=p['ink']);d.ellipse((31,38,39,46),fill=p['core']);d.line((32,40,36,44),fill=p['core_hi'],width=2)
        d.polygon([(17,33),(20,27),(25,30),(31,25),(35,31),(32,36),(24,38)],fill=p['body_hi'])
        d.polygon([(20,31),(17,26),(13,21),(20,24),(24,29)],fill=p['gold'])
    elif frame in (3,4):
        # Sideways wreck with recognizable shoulder slabs, mask and dim heart still attached.
        d.polygon([(7,43),(15,35),(29,36),(40,39),(53,42),(59,50),(51,56),(20,57),(9,53)],fill=p['ink'])
        d.polygon([(11,43),(18,38),(29,39),(40,42),(51,44),(55,49),(49,53),(21,54),(13,51)],fill=p['body'])
        d.polygon([(12,42),(18,37),(26,39),(22,44),(15,47)],fill=p['plate_hi'])
        d.polygon([(35,40),(43,37),(52,42),(51,49),(43,51),(38,46)],fill=p['plate'])
        d.line((12,48,5,51,10,55),fill=p['ink'],width=6);d.line((12,48,5,51,10,55),fill=p['plate_hi'],width=3)
        d.line((49,46,58,43,61,48),fill=p['ink'],width=6);d.line((49,46,58,43,61,48),fill=p['plate_hi'],width=3)
        d.polygon([(22,37),(25,30),(30,34),(35,33),(39,39),(34,43),(26,43)],fill=p['body_hi'])
        d.rectangle((27,36,33,39),fill=p['ink']);d.point((29,37),fill='#d25675')
        d.polygon([(28,43),(33,40),(38,42),(39,47),(34,50),(29,48)],fill=p['ink'])
        d.polygon([(30,44),(33,42),(36,44),(36,47),(33,48)],fill='#5d4563' if frame==4 else p['core'])
        # Broken horn shards remain on the ground beside the helm.
        d.polygon([(18,39),(14,33),(20,35)],fill=p['gold']);d.polygon([(41,39),(47,35),(44,42)],fill=p['rift'])
        if frame==4:
            d.point((30,45),fill=p['core_hi']);d.point((8,47),fill=p['gold'])
    else:
        # Final still corpse: fractured helm and plated shell remain; no free-floating heart.
        d.polygon([(9,45),(17,39),(29,41),(39,40),(52,44),(57,51),(51,57),(17,57),(8,53)],fill=p['ink'])
        d.polygon([(13,46),(19,42),(28,43),(37,42),(49,46),(52,51),(47,54),(18,54),(12,51)],fill='#352d40')
        d.polygon([(25,42),(29,36),(35,40),(41,37),(46,43),(39,47),(30,47)],fill=p['plate_hi'])
        d.rectangle((31,42,35,44),fill=p['ink']);d.point((33,43),fill='#57334d')
        d.ellipse((29,47,35,51),fill='#442d43');d.line((16,49,24,47),fill=p['gold'],width=1)
        d.line((10,52,5,56),fill=p['plate_hi'],width=2);d.line((53,50,59,54),fill=p['plate_hi'],width=2)
        d.point((24,40),fill=p['gold']);d.point((45,42),fill=p['rift'])
    if direction=='west': im=im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    elif direction=='north':
        # Rear-facing corpse has a plated ridge rather than eye slits.
        ImageDraw.Draw(im).line((29,41,34,48),fill=p['gold'],width=1)
    return im

def draw_guardian(direction, action, frame):
    if action=='death': return draw_guardian_death(direction,frame)
    W=H=64; p=BOSS_P; im=Image.new('RGBA',(W,H),(0,0,0,0)); d=ImageDraw.Draw(im); cx=32
    # Lightless halo on all frames; phases change core/rune value, not exposure.
    alpha=48 if action not in ('slam','rift','phase_shift') else 76
    d.ellipse((10,55,54,61),fill=(12,10,22,alpha))
    pulse=[0,1,2,1,0,-1][frame%6]
    phase2=action=='phase_shift' or (action in ('slam','rift','melee') and frame>1)
    if action=='death' and frame>=5:
        d.polygon([(8,48),(15,39),(25,42),(36,37),(49,43),(57,49),(52,56),(13,56)],fill=p['ink'])
        d.ellipse((25,44,39,52),fill='#45273e'); d.ellipse((29,45,35,50),fill='#6f4370'); return im
    # Guardian stance changes per telegraph; telegraph sinks while slams raise both crown arms.
    crouch=([5,6,4,2][frame] if action=='telegraph' else [4,6,3,1][frame] if action=='slam' else [0,1,2,3,4,5][min(frame,5)] if action=='death' else [0,1,1,0][frame] if action=='recovery' else 0)
    lean=([0,2,5,8][frame] if action=='melee' else [0,1,2,1,-1][frame] if action=='rift' else 0)
    cy=pulse-crouch
    if direction=='west': lean=-lean
    # Drowned mantle silhouette: layered torn cloth remains readable behind armor.
    d.polygon([(15+lean,28+cy),(9+lean,31+cy),(6+lean,42+cy),(10+lean,54),(15+lean,50),(17+lean,58),(23+lean,49),(27+lean,43)],fill='#172d38')
    d.polygon([(42+lean,27+cy),(50+lean,30+cy),(57+lean,40+cy),(55+lean,51),(51+lean,47),(47+lean,57),(42+lean,48),(38+lean,42)],fill='#193743')
    d.line((13+lean,33+cy,9+lean,43+cy,12+lean,49),fill='#42aeb3',width=1)
    d.line((48+lean,33+cy,54+lean,42+cy,52+lean,48),fill='#42aeb3',width=1)
    # The idle sword is a hooked crescent with a pink fissure; this locks the boss identity.
    d.line((20+lean,34+cy,15+lean,42+cy,11+lean,50),fill=p['ink'],width=5)
    d.line((20+lean,34+cy,15+lean,42+cy,11+lean,50),fill=p['gold'],width=2)
    d.polygon([(10+lean,42+cy),(5+lean,46+cy),(3+lean,54),(9+lean,52),(14+lean,47+cy),(12+lean,51),(8+lean,54),(3+lean,55),(5+lean,49+cy)],fill='#d7c39f')
    d.line((6+lean,49+cy,10+lean,47+cy,12+lean,44+cy),fill='#e76da7',width=1)
    # Crown / backward horns. Three distinct tapering steps stay legible at 2x.
    d.polygon([(11+lean,26+cy),(8+lean,17+cy),(4+lean,9+cy),(12+lean,12+cy),(18+lean,19+cy),(24+lean,15+cy),(30+lean,21+cy),(35+lean,15+cy),(43+lean,19+cy),(51+lean,12+cy),(57+lean,8+cy),(54+lean,20+cy),(50+lean,29+cy)],fill=p['ink'])
    d.polygon([(13+lean,25+cy),(11+lean,17+cy),(7+lean,11+cy),(14+lean,14+cy),(19+lean,21+cy),(25+lean,17+cy),(31+lean,23+cy),(36+lean,17+cy),(43+lean,21+cy),(51+lean,14+cy),(54+lean,11+cy),(51+lean,21+cy),(48+lean,28+cy)],fill=p['body_hi'])
    # Broken bone-white eclipse prongs are distinct from the dark shoulders.
    d.polygon([(14+lean,17+cy),(11+lean,10+cy),(13+lean,3+cy),(18+lean,14+cy)],fill='#d8c8ad')
    d.polygon([(20+lean,20+cy),(22+lean,11+cy),(27+lean,7+cy),(25+lean,18+cy)],fill='#e3d3b6')
    d.polygon([(38+lean,18+cy),(41+lean,8+cy),(45+lean,4+cy),(44+lean,16+cy)],fill='#d8c8ad')
    d.polygon([(48+lean,18+cy),(54+lean,10+cy),(59+lean,8+cy),(53+lean,20+cy)],fill='#c9b99f')
    d.line((13+lean,5+cy,15+lean,14+cy),fill='#5fd7d3',width=1)
    d.line((43+lean,6+cy,43+lean,15+cy),fill='#5fd7d3',width=1)
    # Leg/greave base and contact points.
    d.rectangle((18+lean,41+cy,28+lean,54),fill=p['ink']);d.rectangle((36+lean,40+cy,46+lean,54),fill=p['ink'])
    d.rectangle((20+lean,43+cy,27+lean,53),fill=p['plate']);d.rectangle((37+lean,42+cy,44+lean,53),fill=p['plate_hi'])
    d.rectangle((15+lean,52+cy,29+lean,57),fill=p['ink']);d.rectangle((35+lean,52+cy,50+lean,57),fill=p['ink'])
    d.rectangle((16+lean,53+cy,27+lean,55),fill=p['gold']);d.rectangle((38+lean,53+cy,49+lean,55),fill=p['gold'])
    # Torso: stepped segmented armor with readable bright central aperture.
    d.polygon([(19+lean,22+cy),(27+lean,18+cy),(37+lean,18+cy),(46+lean,23+cy),(48+lean,42+cy),(41+lean,49+cy),(21+lean,47+cy),(15+lean,41+cy)],fill=p['ink'])
    d.polygon([(21+lean,23+cy),(28+lean,20+cy),(37+lean,20+cy),(44+lean,24+cy),(45+lean,40+cy),(39+lean,46+cy),(23+lean,44+cy),(18+lean,40+cy)],fill=p['body'])
    d.polygon([(21+lean,23+cy),(28+lean,21+cy),(36+lean,21+cy),(31+lean,26+cy),(24+lean,27+cy)],fill=p['body_hi'])
    # Chiseled plate bevels and runic seams use small, deliberate light clusters.
    d.line((20+lean,27+cy,25+lean,24+cy,29+lean,25+cy),fill='#b7a4b4',width=1)
    d.line((42+lean,27+cy,39+lean,24+cy,36+lean,25+cy),fill='#b7a4b4',width=1)
    d.line((20+lean,36+cy,24+lean,39+cy,22+lean,43+cy),fill='#58bac0',width=1)
    d.line((44+lean,36+cy,40+lean,39+cy,42+lean,43+cy),fill='#58bac0',width=1)
    # Shoulder plates and hovering shards; their positions articulate telegraph/phase.
    for side in (-1,1):
        sx=cx+side*15+lean
        lift=5 if action=='slam' and frame<2 else (3 if action=='phase_shift' and frame>=2 else 0)
        d.polygon([(sx-8,25+cy-lift),(sx-6,19+cy-lift),(sx+4,18+cy-lift),(sx+9,25+cy),(sx+6,33+cy),(sx-5,31+cy)],fill=p['ink'])
        d.polygon([(sx-6,25+cy-lift),(sx-4,21+cy-lift),(sx+3,20+cy-lift),(sx+6,26+cy),(sx+4,30+cy),(sx-4,29+cy)],fill=p['plate_hi'])
        d.polygon([(sx-2,17+cy-lift),(sx+2,12+cy-lift),(sx+6,18+cy-lift),(sx+2,24+cy-lift)],fill=p['rift'] if phase2 else p['gold'])
        # Chiseled corner runes and a cool metal bevel give each shoulder a carved plane.
        d.line((sx-4,23+cy-lift,sx+2,22+cy-lift,sx+4,25+cy-lift),fill=p['gold'],width=1)
        d.point((sx-3,27+cy),fill=p['body_hi'])
    # Original eclipse helm: split mask and deep eyes, separate from the heart core.
    d.polygon([(27+lean,14+cy),(31+lean,12+cy),(37+lean,14+cy),(39+lean,21+cy),(35+lean,26+cy),(28+lean,25+cy),(25+lean,20+cy)],fill=p['ink'])
    d.polygon([(28+lean,15+cy),(31+lean,14+cy),(36+lean,15+cy),(37+lean,20+cy),(34+lean,24+cy),(29+lean,23+cy),(27+lean,20+cy)],fill=p['plate_hi'])
    d.rectangle((28+lean,18+cy,30+lean,19+cy),fill='#d25675')
    d.rectangle((35+lean,18+cy,37+lean,19+cy),fill='#d25675')
    d.polygon([(31+lean,19+cy),(34+lean,19+cy),(33+lean,23+cy)],fill=p['ink'])
    d.line((29+lean,22+cy,31+lean,24+cy,34+lean,24+cy,36+lean,22+cy),fill=p['gold'],width=1)
    d.line((27+lean,17+cy,29+lean,15+cy),fill='#fff0d6',width=1)
    # Etched plate seams and hanging ward-seals articulate the torso plane.
    d.line((21+lean,32+cy,24+lean,35+cy,22+lean,39+cy),fill=p['plate_hi'],width=1)
    d.line((43+lean,32+cy,40+lean,35+cy,42+lean,39+cy),fill=p['plate_hi'],width=1)
    d.rectangle((17+lean,38+cy,19+lean,42+cy),fill=p['rift'] if phase2 else p['gold'])
    d.rectangle((45+lean,38+cy,47+lean,42+cy),fill=p['rift'] if phase2 else p['gold'])
    # Core ring is stable in silhouette; attack state changes its spokes.
    d.polygon([(32+lean,24+cy),(40+lean,29+cy),(40+lean,38+cy),(32+lean,43+cy),(24+lean,38+cy),(24+lean,29+cy)],fill=p['ink'])
    d.polygon([(32+lean,26+cy),(38+lean,30+cy),(38+lean,37+cy),(32+lean,41+cy),(26+lean,37+cy),(26+lean,30+cy)],fill=p['gold'])
    d.polygon([(32+lean,28+cy),(36+lean,31+cy),(36+lean,36+cy),(32+lean,39+cy),(28+lean,36+cy),(28+lean,31+cy)],fill=p['core'])
    d.polygon([(32+lean,29+cy),(34+lean,31+cy),(34+lean,35+cy),(32+lean,37+cy),(30+lean,35+cy),(30+lean,31+cy)],fill=p['core_hi'])
    d.line((27+lean,32+cy,29+lean,31+cy),fill='#fff0d6',width=1)
    # Hanging burial seals: one moon mark, one fractured rune, both cloth-colored.
    d.polygon([(19+lean,41+cy),(23+lean,42+cy),(22+lean,53),(18+lean,51)],fill='#526275')
    d.line((20+lean,44+cy,21+lean,46+cy,19+lean,47+cy),fill='#e3d3b6',width=1)
    d.polygon([(41+lean,42+cy),(45+lean,41+cy),(46+lean,50),(42+lean,53)],fill='#3b384c')
    d.line((43+lean,44+cy,45+lean,46+cy,42+lean,48+cy),fill='#e3d3b6',width=1)
    if action=='telegraph':
        # Deep crouch, elbows pulled in, clenched claws and a contracting core.
        # This is a distinct safe-space warning pose before either attack.
        arms=[(25,31,18,38),(25,31,21,35),(25,31,24,34),(25,31,26,33)]
        for side in (-1,1):
            ax,ay,bx,by=arms[frame]; ax=cx+side*(cx-ax); bx=cx+side*(cx-bx)
            d.line((ax,ay+cy,bx,by+cy),fill=p['ink'],width=8)
            d.line((ax,ay+cy,bx,by+cy),fill=p['plate_hi'],width=4)
            d.rectangle((bx-3,by+cy-3,bx+3,by+cy+2),fill=p['ink'])
            d.rectangle((bx-2,by+cy-2,bx+2,by+cy),fill=p['gold'])
        d.ellipse((21,22+cy,43,45+cy),outline=p['core_hi'],width=1+frame//2)
        d.line((22,20+cy,27,25+cy),fill='#fff1d3',width=2)
        d.line((42,20+cy,37,25+cy),fill='#fff1d3',width=2)
        # Four increasing tell embers above the crown.
        for i in range(frame+1): d.point((cx-3+i*2,5+cy-(i%2)),fill=p['core_hi'])
    elif action=='slam':
        # Frames 0–1 lift both gauntlets overhead; 2–3 drive them into the floor.
        if frame<2:
            lift_points=[(14,17,19,25),(10,9,20,20)]
            for side in (-1,1):
                fx,fy,ex,ey=lift_points[frame]; fx=cx+side*(cx-fx); ex=cx+side*(cx-ex)
                d.polygon([(cx+side*14,30+cy),(cx+side*19,25+cy),(ex,ey+cy),(fx,fy+cy),(fx+side*5,fy+cy+1),(ex+side*3,ey+cy+5)],fill=p['ink'])
                d.line((cx+side*15,29+cy,ex,ey+cy,fx,fy+cy),fill=p['plate_hi'],width=4)
                d.rectangle((fx-4,fy+cy-4,fx+4,fy+cy+2),fill=p['ink'])
                d.rectangle((fx-3,fy+cy-3,fx+3,fy+cy),fill=p['gold'])
        else:
            # Hammered-down shoulders make the strike silhouette collapse visibly.
            for side in (-1,1):
                sx=cx+side*(18 if frame==2 else 23)
                d.polygon([(cx+side*12,29+cy),(cx+side*19,25+cy),(sx,46),(sx+side*4,54),(sx-side*4,54),(sx-side*2,43)],fill=p['ink'])
                d.line((cx+side*14,30+cy,sx,49),fill=p['plate_hi'],width=4)
                d.rectangle((sx-5,48,sx+5,57),fill=p['gold'] if frame==3 else p['plate_hi'])
            radius=[0,0,10,18][frame]
            if radius:d.ellipse((cx-radius,56-radius//4,cx+radius,60+radius//4),outline=p['gold'] if frame==2 else p['rift'],width=2)
            d.ellipse((5,51,59,62),outline=p['core'],width=1 if frame==2 else 2)
    elif action=='rift':
        # Side-channel: torso turns, left arm braces, right arm raises a growing rift bolt.
        arm_end=[47,51,55,58,60][frame]; arm_y=[31,28,25,22,20][frame]
        d.polygon([(39+lean,29+cy),(46+lean,25+cy),(arm_end,arm_y-3),(arm_end,arm_y+4),(45+lean,34+cy)],fill=p['ink'])
        d.line((41+lean,30+cy,arm_end,arm_y),fill=p['plate_hi'],width=4)
        d.line((23,32+cy,18,38+cy,17,42+cy),fill=p['ink'],width=6)
        d.line((23,32+cy,18,38+cy,17,42+cy),fill=p['body_hi'],width=3)
        rad=[2,3,4,5,6][frame]
        d.ellipse((arm_end-rad,arm_y-rad,arm_end+rad,arm_y+rad),fill=p['rift'],outline=p['core_hi'],width=1)
        d.ellipse((arm_end-rad//2,arm_y-rad//2,arm_end+rad//2,arm_y+rad//2),fill=p['core_hi'])
        d.line((arm_end+2,arm_y,62,arm_y-4),fill=p['core'],width=1+frame//3)
    elif action=='melee':
        # A great hooked blade sweeps through five readable positions; the body lunges into it.
        swing=[(42,34,48,29,52,25),(43,32,51,27,56,22),(45,30,54,25,61,20),(48,29,57,24,63,20)][frame]
        ax,ay,hx,hy,ex,ey=swing
        d.polygon([(38+lean,29+cy),(ax,ay+cy+4),(hx,hy+cy),(ex,ey+cy),(ex-1,ey+6+cy),(hx-4,hy+6+cy),(41+lean,36+cy)],fill=p['ink'])
        d.line((40+lean,31+cy,ax,ay+cy,hx,hy+cy),fill=p['plate_hi'],width=3)
        d.line((hx,hy+cy,ex,ey+cy),fill=p['gold'],width=3)
        d.line((ex,ey+cy,ex-3,ey+8+cy),fill='#e9d8c1',width=2)
        if frame>=1:d.arc((18+frame,15+cy,62+frame,55+cy),205,335,fill=p['core_hi'],width=2+frame//2)
    elif action=='phase_shift':
        # Crown opens, shoulders lift, and an expanding cracked ward marks the phase.
        opening=frame
        d.line((22,25+cy,26,29+cy,23,34+cy),fill='#fff1d3',width=2)
        d.line((42,25+cy,39,29+cy,42,34+cy),fill='#fff1d3',width=2)
        d.ellipse((12-opening,17-opening+cy,52+opening,50+opening+cy),outline=p['rift'],width=2)
        d.ellipse((21,22+cy,43,45+cy),outline=p['core_hi'],width=1+opening//3)
        d.ellipse((22-opening,23-opening+cy,42+opening,44+opening+cy),outline=p['core'],width=1)
        if frame>=2:
            spread=frame-1
            for side in (-1,1):
                d.polygon([(cx+side*18,25+cy),(cx+side*(22+spread),18+cy),(cx+side*(29+spread),11+cy),(cx+side*(25+spread),23+cy)],fill=p['rift'])
            for i in range(frame): d.line((cx-3+i*2,8+cy,cx-5+i*2,2),fill=p['core_hi'],width=1)
    elif action=='hit':
        # Armor recoils opposite hit direction, with a broken shoulder plate and bright core crack.
        recoil=[0,2,4][frame]
        d.polygon([(14-recoil,22+cy),(20-recoil,19+cy),(23-recoil,27+cy),(17-recoil,31+cy)],fill=p['plate_hi'])
        d.line((22,25+cy,26,29+cy,23,34+cy),fill='#fff1d3',width=2)
        d.point((51,20+cy),fill='#fff1d3'); d.line((29,28+cy,34,34+cy,30,39+cy),fill=p['core_hi'],width=2)
        d.ellipse((14-recoil,18+cy,50,49+cy),outline=p['core_hi'],width=1+frame)
    elif action=='recovery':
        # Armor droops further through the punish window; both arms hang clear of core.
        droop=[0,2,4,5][frame]
        for side in (-1,1):
            sx=cx+side*(13+frame)
            d.polygon([(cx+side*12,30+cy),(cx+side*18,29+cy),(sx,42+cy+droop),(sx-side*3,47+cy+droop),(sx-side*6,43+cy+droop)],fill=p['ink'])
            d.line((cx+side*14,31+cy,sx,43+cy+droop),fill=p['plate_hi'],width=3)
        d.ellipse((28,31+cy,36,38+cy),fill='#804879' if frame<3 else '#503653')
        d.line((20,48+cy,44,48+cy),fill=p['body_hi'],width=2)
    if action=='death':
        # Progressive fall: each frame lowers posture/core; last frame is a clear body remnant.
        fall=[0,2,5,8,11,13][frame]
        if frame>=1:
            d.polygon([(15,39+fall),(23,35+fall),(43,38+fall),(52,45+fall),(46,54),(16,54)],fill=p['ink'])
            d.ellipse((27,42+fall//2,38,51),fill=p['core'] if frame<4 else '#5d4563')
            d.line((12,48,52,48),fill=p['plate_hi'],width=2)
            if frame>=4:d.ellipse((30,45,35,49),fill='#372a3e')
    if direction=='north':
        # Rear armor ridges replace core-facing front details without flipping the feet.
        d.rectangle((28,28+cy,36,38+cy),fill=p['plate_hi'])
        d.line((30,29+cy,34,37+cy),fill=p['gold'],width=1)
    elif direction=='east':
        # Side-facing split eclipse mask: one eye and projecting jaw plane.
        d.polygon([(31+lean,14+cy),(38+lean,13+cy),(43+lean,17+cy),(44+lean,21+cy),(38+lean,25+cy),(31+lean,23+cy)],fill=p['ink'])
        d.polygon([(33+lean,15+cy),(38+lean,15+cy),(41+lean,18+cy),(41+lean,20+cy),(37+lean,23+cy),(33+lean,22+cy)],fill=p['plate_hi'])
        d.rectangle((39+lean,18+cy,41+lean,19+cy),fill='#d25675')
        d.polygon([(38+lean,22+cy),(44+lean,23+cy),(41+lean,26+cy),(36+lean,24+cy)],fill=p['gold'])
    elif direction=='west':
        im=im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return im

def generate_guardian():
    actions=list(BOSS_ACTIONS); cols=max(BOSS_ACTIONS.values()); cell=64
    sheet=Image.new('RGBA',(cell*cols,cell*len(actions)*4),(0,0,0,0))
    for ai,action in enumerate(actions):
        count=BOSS_ACTIONS[action]
        for di,direction in enumerate(DIRS):
            for fi in range(cols):
                frame=min(fi,count-1)
                cell_im=draw_guardian(direction,action,frame)
                sheet.alpha_composite(cell_im,(fi*cell,(ai*4+di)*cell))
    return sheet

def validate_sheet(path, spec, action_counts, cell, dirs=DIRS):
    im=Image.open(path).convert('RGBA')
    cw,ch=cell
    assert im.width % cw==0 and im.height % ch==0, f'{path}: non-cell-aligned'
    assert im.width//cw>=max(action_counts.values()), f'{path}: missing frame columns'
    assert im.height//ch==len(action_counts)*len(dirs), f'{path}: missing action/direction rows'
    # Require the whole actor be visible and connected enough (only intentional shadow/particles may detach).
    alpha=im.getchannel('A')
    assert alpha.getbbox() is not None
    # Every used frame must have actor pixels, and each adjacent pose must change.
    frame_images={}
    for ai, action in enumerate(action_counts):
        frame_images[action]=[]
        for fi in range(action_counts[action]):
            for di,direction in enumerate(dirs):
                crop=im.crop((fi*cw,(ai*len(dirs)+di)*ch,(fi+1)*cw,(ai*len(dirs)+di+1)*ch))
                assert crop.getchannel('A').getbbox() is not None, f'{path}: empty {action}/{direction}/{fi}'
                if di==len(dirs)-1: frame_images[action].append(crop)
            if fi:
                for di,direction in enumerate(dirs):
                    before=im.crop(((fi-1)*cw,(ai*len(dirs)+di)*ch,fi*cw,(ai*len(dirs)+di+1)*ch))
                    after=im.crop((fi*cw,(ai*len(dirs)+di)*ch,(fi+1)*cw,(ai*len(dirs)+di+1)*ch))
                    assert ImageChops.difference(before.convert('RGB'),after.convert('RGB')).getbbox(), f'{path}: repeated adjacent frame in {action}/{direction}'
    # Cardinal facings should change silhouette on locomotion and combat rows.
    for action in list(action_counts)[:3]:
        ai=list(action_counts).index(action)
        fronts=[]
        for di in range(len(dirs)):
            fronts.append(im.crop((0,(ai*len(dirs)+di)*ch,cw,(ai*len(dirs)+di+1)*ch)).convert('RGB'))
        for i in range(len(fronts)):
            for j in range(i+1,len(fronts)):
                assert ImageChops.difference(fronts[i],fronts[j]).getbbox(), f'{path}: {action} has indistinct {dirs[i]}/{dirs[j]} facings'
    return im

def main():
    assets=[]; previews=[]
    for kind,spec in SPECIES.items():
        path=OUT/f'{kind}_actions.png'; im=generate_creature(kind); im.save(path,optimize=False)
        validate_sheet(path,spec,ACTIONS,tuple(spec['cell']))
        assets.append({'id':kind,'name':spec['name'],'role':spec['role'],'file':str(path.relative_to(ROOT)),'cell_px':spec['cell'],'layout':'action-major rows; directions north, west, east, south within each action; frames left-to-right; short actions hold final frame to 4 columns','actions':{k:{'frames':v,'fps':({'idle':5,'walk':7,'attack':12,'hit':10,'death':6}[k]),'loop':k in ('idle','walk')} for k,v in ACTIONS.items()},'palette':spec['ramp'],'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'size_bytes':path.stat().st_size})
        # Visual candidate: south-facing idle, south attack, and east walk thumbnails.
        cw,ch=spec['cell']; base=Image.new('RGBA',(cw*3,ch),(19,25,33,255))
        base.alpha_composite(im.crop((0,3*ch,cw,4*ch)),(0,0))
        base.alpha_composite(im.crop((0,(2*4+3)*ch,cw,(2*4+4)*ch)),(cw,0))
        base.alpha_composite(im.crop((cw,(1*4+2)*ch,cw*2,(1*4+3)*ch)),(cw*2,0))
        previews.append((spec['name'],base))
    boss_path=OUT/'abyssal_guardian_actions.png'; boss=generate_guardian();boss.save(boss_path,optimize=False)
    validate_sheet(boss_path,{},BOSS_ACTIONS,(64,64))
    assets.append({'id':'abyssal_guardian','name':'Abyssal Guardian','role':'multi-phase arena boss','file':str(boss_path.relative_to(ROOT)),'cell_px':[64,64],'layout':'action-major rows; directions north, west, east, south within each action; frames left-to-right; short actions hold final frame to 6 columns','actions':{k:{'frames':v,'fps':({'idle':5,'telegraph':8,'melee':12,'slam':9,'rift':9,'hit':10,'phase_shift':6,'recovery':6,'death':7}[k]),'loop':k in ('idle','recovery')} for k,v in BOSS_ACTIONS.items()},'sha256':hashlib.sha256(boss_path.read_bytes()).hexdigest(),'size_bytes':boss_path.stat().st_size,'art_notes':'64×64 broad horned silhouette, segmented tomb-metal shoulders, central faceted core; attack states have unique arm/crown geometry; attack timings still require playtest alignment.'})
    # Contact sheet shows idle / attack / direction pose for each creature and boss action landmarks.
    thumb_w=160; thumb_h=200; gap=16; cols=4; rows=(len(previews)+1+cols-1)//cols
    sheet=Image.new('RGB',(cols*thumb_w+(cols+1)*gap,rows*(thumb_h+32)+(rows+1)*gap),(19,24,32)); d=ImageDraw.Draw(sheet)
    for i,(name,src) in enumerate(previews):
        x=gap+(i%cols)*(thumb_w+gap); y=gap+(i//cols)*(thumb_h+32+gap)
        enlarged=src.resize((144,60),Image.Resampling.NEAREST);sheet.paste(enlarged,(x+8,y+20),enlarged)
        d.text((x+4,y+4),name.upper(),fill='#f3cc72')
        d.text((x+4,y+94),'IDLE / ATTACK / EAST WALK',fill='#9cb1ba')
    # Boss stills: idle, tell, melee, slam, rift, phase, recover, death.
    boss_labels=list(BOSS_ACTIONS)
    boss_img=Image.new('RGBA',(64*len(boss_labels),64),(18,19,31,255))
    for i,a in enumerate(boss_labels):
        ai=boss_labels.index(a); boss_img.alpha_composite(boss.crop((0,(ai*4+3)*64,64,(ai*4+4)*64)),(i*64,0))
    bthumb=boss_img.resize((thumb_w-16,96),Image.Resampling.NEAREST)
    x=gap+(len(previews)%cols)*(thumb_w+gap);y=gap+(len(previews)//cols)*(thumb_h+32+gap)
    sheet.paste(bthumb,(x+8,y+20),bthumb);d.text((x+4,y+4),'GUARDIAN · 9 ACTIONS',fill='#f3cc72');d.text((x+4,y+124),'SEE LABELED STATE REVIEW',fill='#9cb1ba')
    contact=PREVIEW/'creature_action_contact.png';sheet.save(contact,optimize=False)
    # 3x review grid: every action gets a labeled panel with three progressive cells.
    # The compact 3×3 layout avoids shrinking the animation into one unreadable strip.
    states=list(BOSS_ACTIONS); panel_w=64*3; panel_h=80; per_row=3
    state_src=Image.new('RGBA',(panel_w*per_row,panel_h*3),(18,19,31,255)); sd=ImageDraw.Draw(state_src)
    for ai,state in enumerate(states):
        panel_x=(ai%per_row)*panel_w; panel_y=(ai//per_row)*panel_h
        sd.text((panel_x+3,panel_y+3),state.upper().replace('_',' '),fill='#f3cc72')
        n=BOSS_ACTIONS[state]; frames=sorted(set([0,max(0,(n-1)//2),n-1]))
        for si,fi in enumerate(frames):
            cell=boss.crop((fi*64,(ai*4+3)*64,(fi+1)*64,(ai*4+4)*64))
            state_src.alpha_composite(cell,(panel_x+si*64,panel_y+16))
        # Small divider line makes pose changes easier to compare at pixel scale.
        sd.line((panel_x,panel_y+79,panel_x+panel_w-1,panel_y+79),fill='#364450',width=1)
    state_zoom=state_src.resize((state_src.width*3,state_src.height*3),Image.Resampling.NEAREST)
    state_zoom.save(PREVIEW/'guardian_states_3x.png',optimize=False)
    # Art-direction handoff: generated concept beside manually redrawn runtime pixels.
    concept_path=ROOT/'concepts'/'abyssal_guardian_pixel_concept_raw.png'
    if concept_path.exists():
        concept=Image.open(concept_path).convert('RGB').crop((95,12,1118,1208))
        concept.thumbnail((380,470),Image.Resampling.LANCZOS)
        runtime=boss.crop((0,3*64,64,4*64)).resize((320,320),Image.Resampling.NEAREST).convert('RGB')
        review=Image.new('RGB',(1040,1040),(16,18,29)); rd=ImageDraw.Draw(review)
        rd.text((24,18),'GENERATED CONCEPT',fill='#f3cc72')
        rd.text((440,18),'CLEANED RUNTIME · 5X',fill='#f3cc72')
        rd.text((24,50),'raw source',fill='#9cb1ba')
        review.paste(concept,(24,80))
        review.paste(runtime,(440,80))
        rd.text((440,420),'64×64 native cell · 3/4 view · coherent palette',fill='#9cb1ba')
        rd.text((24,570),'ANIMATION STATE REVIEW · 3×',fill='#f3cc72')
        state_thumb=state_zoom.resize((980,408),Image.Resampling.NEAREST)
        review.paste(state_thumb,(24,600))
        review.save(PREVIEW/'guardian_concept_cleanup_review.png',optimize=False)
        native=boss.crop((0,3*64,64,4*64)).convert('RGBA')
        scale=Image.new('RGB',(1040,470),(16,18,29)); z=ImageDraw.Draw(scale)
        z.text((24,18),'GUARDIAN SCALE CHECK',fill='#f3cc72')
        z.text((24,52),'64px source',fill='#9cb1ba')
        z.text((250,52),'Godot Camera2x · 128px on screen',fill='#9cb1ba')
        z.text((610,52),'4× pixel closeup',fill='#9cb1ba')
        for x,mul in ((24,1),(250,2),(610,4)):
            sprite=native.resize((64*mul,64*mul),Image.Resampling.NEAREST)
            scale.paste(sprite.convert('RGB'),(x,92))
        z.text((24,370),'64×64 frame · project Player camera zoom is 2×',fill='#9cb1ba')
        scale.save(PREVIEW/'guardian_scale_review.png',optimize=False)
    # Enemy roster at actual 2× camera scale: front idle and active strike side-by-side.
    tile=Image.new('RGB',(704,492),(16,18,29)); td=ImageDraw.Draw(tile)
    td.text((16,10),'ENEMY ROSTER · IDLE + ATTACK · GODOT CAMERA 2×',fill='#f3cc72')
    roster=list(SPECIES)
    for idx,kind in enumerate(roster):
        spec=SPECIES[kind]; cw,ch=spec['cell']; ai_idle=list(ACTIONS).index('idle'); ai_attack=list(ACTIONS).index('attack')
        row=idx//4; col_idx=idx%4; x=16+col_idx*172; y=38+row*222
        td.text((x,y),spec['name'].upper(),fill='#9cb1ba')
        asset=generate_creature(kind)
        idle=asset.crop((0,(ai_idle*4+3)*ch,cw,(ai_idle*4+4)*ch)).resize((cw*2,ch*2),Image.Resampling.NEAREST)
        attack=asset.crop((cw*2,(ai_attack*4+3)*ch,cw*3,(ai_attack*4+4)*ch)).resize((cw*2,ch*2),Image.Resampling.NEAREST)
        tile.paste(idle.convert('RGB'),(x,y+22));tile.paste(attack.convert('RGB'),(x+cw*2+8,y+22))
    tile.save(PREVIEW/'enemy_scale_review.png',optimize=False)
    # Explicitly assert attack-state silhouettes differ from idle, not just their labels.
    boss_rows={name:i for i,name in enumerate(BOSS_ACTIONS)}
    baseline=boss.crop((0,(boss_rows['idle']*4+3)*64,64,(boss_rows['idle']*4+4)*64))
    for name in ('telegraph','melee','slam','rift','hit','phase_shift','recovery','death'):
        frame_index=BOSS_ACTIONS[name]-1 if name=='death' else 0
        state=boss.crop((frame_index*64,(boss_rows[name]*4+3)*64,(frame_index+1)*64,(boss_rows[name]*4+4)*64))
        assert ImageChops.difference(baseline.convert('RGB'),state.convert('RGB')).getbbox(), f'Guardian state {name} is visually identical to idle.'
    manifest={'title':'Abyssal Legacy original creature animation pack v1','source':'art-v3/tools/creature_sheets.py','generator':'Python + Pillow, explicit pixel clusters, deterministic; no third-party runtime art/model/font','direction_order':DIRS,'frame_contract':'All cells use top-down 3/4 stance with foot contact at cell base. Animation rows are action-major then direction; frame columns run left-to-right. Nearest-neighbor only.','iteration_notes':['Candidate 0 used identical face/front poses and was rejected because cardinal direction changes were visually ambiguous.','Candidate 1 added a back-view head/armor treatment, handed weapon cues and consistent contact shadows.','Final creature set uses role-specific props and silhouette cues rather than palette-only variants; a generated seven-enemy lineup informed material highlights and compact prop readability, then each runtime frame was hand-cleaned with deterministic pixel clusters.','Guardian Candidate 1 is preserved as a fallback sheet. A new original generated pixel-concept informed the eclipse mask, broken ivory crown prongs, cyan-rimmed drowned mantle, faceted pink heart, and hooked crescent sword. Those motifs were manually redrawn as discrete Pillow pixel clusters; the raw generated concept is not embedded into runtime frames.','Guardian action poses use distinct hand-cleaned overlays for tells, melee, slam, rift, hit, phase shift, recovery, and death; labeled 3× progression and 2× in-game camera reviews are generated.'],'concept_sources':[{'file':'concepts/abyssal_guardian_pixel_concept_raw.png','type':'original generated design reference','runtime_use':'visual reference only; not embedded in runtime sheets'},{'file':'concepts/enemy_roster_pixel_concept_raw.png','type':'original generated seven-enemy lineup reference','runtime_use':'visual reference only; not embedded in runtime sheets'},{'file':'concepts/abyssal_guardian_concept_raw.png','type':'original generated exploratory concept','runtime_use':'exploration only'}],'fallbacks':['sheets/abyssal_guardian_actions_fallback_v1.png','preview/guardian_states_fallback_v1_3x.png'],'assets':assets,'review_previews':[str(contact.relative_to(ROOT)),str((PREVIEW/'guardian_states_3x.png').relative_to(ROOT)),str((PREVIEW/'guardian_concept_cleanup_review.png').relative_to(ROOT)),str((PREVIEW/'guardian_scale_review.png').relative_to(ROOT)),str((PREVIEW/'enemy_scale_review.png').relative_to(ROOT))],'validation':{'cell_alignment':'checked','expected_action_direction_rows':'checked','nonempty_actor_pixels':'checked for every used frame/direction','distinct_cardinal_facing':'checked for idle, walk, attack rows','progressive_frame_difference':'checked for every adjacent used frame and direction','sha256':'recorded after deterministic generation'},'remaining_gaps':['No integration into Godot scenes yet.','No gameplay-scale animation playback or independent final art review yet.','Player sprite/action sheet and weapon attachment pass are absent.','No individual slime attack/hit/death redesign; existing art-v2 slime pulse remains.','Goblin Warrior/Spearman/Shaman and palette variants; spider hatchling/queen/web/climb; skeleton brute/shield elite; alternate Tomb Guardian and Giant Rat variants are absent.','Enemy sheets do not include separate stun or telegraph/recovery animations; those are Guardian-only actions.','Guardian hit/death timing, layering, and independent art approval still need in-game review.']}
    (ROOT/'manifest.json').write_text(json.dumps(manifest,indent=2,ensure_ascii=False)+'\n')
    print(f'Generated and validated {len(assets)} actor sheets ({sum(p.stat().st_size for p in OUT.glob("*.png")):,} bytes).')
    print(contact)

if __name__=='__main__': main()
