#!/usr/bin/env python3
"""Deterministic, hand-authored 16px environment and prop atlases for Abyssal Legacy.
Every pixel is placed by explicit drawing rules; no external images/models are used.
"""
from pathlib import Path
import hashlib, json
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'environment' / 'atlases'
PALETTES = {
 '00_entrance': dict(label='ENTRANCE · lantern threshold', floor='#34444a', floor2='#3d5052', grout='#263338', wall='#56615d', face='#384549', dark='#1a2329', edge='#778274', warm='#d2a75f', glow='#e8d58e', cool='#719a91', metal='#6f7973', dirt='#786954'),
 '01_dungeon': dict(label='FLOOR 1 · abandoned cells', floor='#354448', floor2='#405052', grout='#283538', wall='#64706a', face='#465052', dark='#1b2529', edge='#818578', warm='#de9b52', glow='#f2c879', cool='#5b837d', metal='#737d79', dirt='#867761'),
 '02_goblin_hold': dict(label='FLOOR 2 · occupied warrens', floor='#41433a', floor2='#4a4a3d', grout='#30322d', wall='#606155', face='#45463d', dark='#20231f', edge='#7d785e', warm='#d8894a', glow='#f0b863', cool='#7d8b66', metal='#777365', dirt='#806344'),
 '03_gloom_cavern': dict(label='FLOOR 3 · bioluminescent grotto', floor='#283d4d', floor2='#304958', grout='#21323e', wall='#516271', face='#364854', dark='#182832', edge='#708698', warm='#d19968', glow='#8be0ce', cool='#55bdb2', metal='#72858a', dirt='#606978'),
 '04_necropolis': dict(label='FLOOR 4 · reliquary of the dead', floor='#3b3947', floor2='#464352', grout='#2c2b39', wall='#686476', face='#4a4858', dark='#211f2e', edge='#8b8392', warm='#c6a76a', glow='#f0d492', cool='#8b86a7', metal='#85828c', dirt='#79718a'),
 '05_abyss': dict(label='FLOOR 5 · the abyssal seal', floor='#292a43', floor2='#32304e', grout='#201f35', wall='#59566f', face='#3d3a59', dark='#151527', edge='#827b9c', warm='#de8fa8', glow='#ffb0cf', cool='#8b8ee1', metal='#757394', dirt='#695876'),
}

def color(c, a=255):
    c=c.lstrip('#'); r,g,b=tuple(int(c[i:i+2],16) for i in (0,2,4)); return (r,g,b,a)

def make_tile(p, x, y, kind, variant=0, biome=''):
    im=Image.new('RGBA',(16,16),(0,0,0,0)); d=ImageDraw.Draw(im)
    floor=p['floor']; floor2=p['floor2']; grout=p['grout']; wall=p['wall']; face=p['face']; dark=p['dark']; edge=p['edge']; warm=p['warm']; glow=p['glow']; cool=p['cool']; metal=p['metal']; dirt=p['dirt']
    def R(box,c): d.rectangle(box,fill=c)
    def P(points,c): d.polygon(points,fill=c)
    def L(points,c,w=1): d.line(points,fill=c,width=w)
    def shadow(): R((2,12,13,14),color('#111820',125)); R((3,12,12,13),color('#111820',65))
    def floorbase():
        R((0,0,15,15),floor)
        # Deliberate top-down flagstone joints with a subpixel-shift rhythm.
        R((0,0,15,0),grout); R((0,0,0,15),grout)
        if variant%2==0: R((7,1,7,7),grout); R((1,8,15,8),grout); R((11,9,11,15),grout)
        else: R((1,6,15,6),grout); R((5,1,5,5),grout); R((12,7,12,15),grout)
        R((2,2,5,2),floor2); R((9,10,13,10),floor2)
        # Slight highlight on one upper tile edge keeps the perspective readable.
        if variant%3==0: R((2,1,5,1),color(edge,105))
        # Hand-placed, stepped material clusters: upper-left plane light, lower-right edge shade.
        clusters=[(2,4),(9,3),(4,11),(11,12),(6,2),(1,9),(10,6),(5,6)]
        cx,cy=clusters[variant%len(clusters)]
        P([(cx,cy),(cx+2,cy),(cx+3,cy+1),(cx+2,cy+2),(cx,cy+1)],color(floor2,180))
        R((cx,cy,cx+1,cy),color(edge,150)); R((cx+2,cy+2,cx+3,cy+2),color(grout,190))
        # One broad worn patch on alternating tiles adds grouped surface texture, not pixel noise.
        if variant%3==1:
            P([(3,10),(5,9),(7,10),(6,12),(4,12)],color(floor2,135)); R((4,10,5,10),color(edge,135))
        elif variant%3==2:
            P([(10,2),(13,3),(12,5),(10,4)],color(grout,150)); R((11,3,12,3),color(edge,120))
    def pedestal(cx=8):
        shadow(); P([(cx-5,9),(cx,6),(cx+5,9),(cx,12)],dark)
        P([(cx-4,8),(cx,6),(cx+4,8),(cx,10)],face)
        L([(cx-4,8),(cx,6),(cx+4,8)],edge)
    def torch(x=8,y=4):
        R((x-2,y+3,x+2,y+8),dark); R((x-1,y+4,x+1,y+7),dirt); R((x-1,y+4,x,y+6),warm)
        R((x-1,y,x,y+3),glow); R((x-2,y+2,x-2,y+3),warm); R((x+1,y+1,x+1,y+3),warm)
        R((x-1,y-1,x,y-1),color(glow,160))
    def crate(x=3,y=5,sz=9):
        shadow(); R((x,y,x+sz-1,y+sz-1),dark); R((x+1,y+1,x+sz-2,y+sz-2),dirt)
        R((x+1,y+1,x+sz-2,y+2),color(edge,150)); R((x+1,y+sz-2,x+sz-2,y+sz-2),color('#352e28'))
        L([(x+2,y+sz-2),(x+sz-2,y+2)],color('#43352d')); L([(x+2,y+2),(x+sz-2,y+sz-2)],color('#b58c5a'))
        R((x+sz//2,y+1,x+sz//2,y+sz-2),color('#4b382c'))
    def arch(cx=8,stone=None):
        stone=stone or wall; shadow(); R((cx-6,4,cx-3,13),dark); R((cx+3,4,cx+6,13),dark)
        R((cx-5,4,cx-4,12),stone); R((cx+4,4,cx+5,12),stone)
        P([(cx-6,5),(cx-5,2),(cx-2,0),(cx+2,0),(cx+5,2),(cx+6,5)],stone)
        L([(cx-5,4),(cx-3,2),(cx,1),(cx+3,2),(cx+5,4)],edge)
        R((cx-2,5,cx+2,14),dark); R((cx-1,5,cx+1,14),color(cool,105))
        R((cx-6,13,cx-3,14),face); R((cx+3,13,cx+6,14),face)
    def bars(x=4,y=3,h=11):
        R((x,y,x+8,y+1),metal); R((x,y+h-1,x+8,y+h),dark)
        for xx in (x+1,x+3,x+5,x+7): R((xx,y+2,xx,y+h-2),dark); R((xx,y+2,xx,y+h-3),edge)
        R((x+3,y+7,x+5,y+8),warm)
    def flag():
        shadow(); R((7,2,8,13),dark); R((7,3,7,11),metal); P([(8,2),(13,3),(12,7),(8,6)],color(cool)); P([(8,2),(13,3),(12,4),(8,4)],edge); R((8,13,10,13),dirt)
        P([(9,5),(10,4),(11,5),(10,6)],warm)
    def campfire():
        shadow(); P([(3,10),(5,8),(11,8),(13,10),(12,12),(4,12)],dark); R((5,10,11,11),dirt)
        L([(5,10),(9,8),(12,10)],color('#503a2b'),2); L([(5,9),(10,11)],color('#5e4632'),2)
        P([(7,9),(7,6),(8,4),(9,7),(10,8),(9,10)],warm); P([(8,8),(8,6),(9,7),(9,9)],glow)
        R((8,3,8,3),color(glow,180)); R((6,5,6,5),color(warm,180))
    def fungi():
        shadow(); P([(2,8),(3,6),(5,7),(6,9),(4,10)],color(cool,55)); P([(10,5),(12,4),(14,6),(13,8),(11,8)],color(cool,65))
        R((7,8,8,12),dark); R((8,8,9,12),cool); P([(4,7),(5,4),(7,3),(10,4),(12,7),(11,9),(5,9)],dark)
        P([(5,6),(6,4),(8,4),(9,5),(11,6),(10,8),(6,8)],cool); R((6,5,7,5),glow); R((9,6,10,6),color(glow,190)); R((7,7,7,7),color('#e7fff0')); R((5,8,6,8),color('#469c9a'))
        R((7,10,8,10),edge)
    def crystal():
        shadow(); P([(2,7),(4,5),(5,7),(4,9)],color(cool,55)); P([(11,5),(13,4),(14,6),(13,8)],color(cool,65)); P([(8,2),(11,6),(10,12),(8,14),(5,11),(5,7)],dark); P([(8,3),(10,6),(9,11),(8,13),(6,10),(6,7)],cool); P([(8,3),(9,6),(8,10),(7,7)],glow); R((10,7,10,9),color(cool,190)); R((6,9,6,10),color('#a7fff1'))
    def web():
        L([(1,1),(14,1),(14,14)],edge); L([(1,1),(14,14)],color(edge,180)); L([(1,1),(6,14)],color(edge,160)); L([(1,5),(14,10)],color(edge,140)); L([(4,2),(12,3),(14,7)],color(edge,190)); R((13,13,14,14),color(glow,160))
    def urn():
        shadow(); R((6,4,9,4),edge); P([(5,5),(10,5),(11,8),(10,11),(9,13),(6,13),(5,11),(4,8)],dark); P([(6,6),(9,6),(10,8),(9,11),(8,12),(6,11),(5,8)],face); R((6,6,8,6),edge); R((5,8,5,9),color(cool,160)); R((6,13,9,13),dark)
    def sarcophagus():
        shadow(); P([(8,2),(12,5),(12,11),(8,14),(3,11),(3,5)],dark); P([(8,3),(11,5),(11,10),(8,13),(4,10),(4,5)],face); L([(8,3),(8,12)],edge); R((6,6,10,7),color(warm)); R((7,9,9,10),color('#d7caa7')); R((3,5,12,5),edge)
    def altar():
        shadow(); P([(2,10),(8,7),(14,10),(8,13)],dark); P([(3,9),(8,6),(13,9),(8,11)],face); R((5,5,10,7),metal); R((6,4,9,4),warm); P([(7,6),(8,3),(9,6)],glow); R((7,13,9,13),dark)
    def statue():
        shadow(); R((4,11,12,13),dark); R((5,10,11,12),face); P([(8,2),(11,4),(10,7),(12,10),(4,10),(6,7),(5,4)],dark); P([(8,3),(10,5),(9,7),(11,9),(5,9),(7,7),(6,5)],edge); R((7,5,9,5),color(warm)); R((7,8,8,9),face)
    def obelisk():
        shadow(); P([(8,1),(12,5),(11,12),(8,15),(4,12),(3,5)],dark); P([(8,2),(11,5),(10,11),(8,13),(5,11),(4,5)],face); P([(8,2),(9,5),(8,11),(6,10),(6,5)],color(cool)); R((9,6,10,8),glow); R((6,13,10,13),warm)
    def rift():
        shadow(); P([(2,12),(6,9),(4,5),(8,1),(12,4),(10,8),(14,11),(9,14)],dark); L([(3,11),(6,9),(5,6),(8,2),(11,5),(9,8),(12,11),(8,13),(4,12)],color(cool),2); L([(5,10),(7,8),(6,6),(8,4),(9,6),(8,8),(10,11)],glow); R((8,0,8,1),color(glow,200))
    def sigil():
        shadow(); d.ellipse((3,3,12,12),outline=color(cool),width=1); d.ellipse((5,5,10,10),outline=color(glow),width=1); P([(8,1),(9,7),(15,8),(9,9),(8,15),(7,9),(1,8),(7,7)],color(warm)); R((7,7,8,8),glow)
    def pillar():
        shadow(); P([(4,5),(8,2),(12,5),(12,10),(8,13),(4,10)],dark); P([(5,5),(8,3),(11,5),(11,9),(8,11),(5,9)],wall); L([(5,5),(8,3),(11,5)],edge); R((6,6,6,9),face); R((10,6,10,9),color(dark,230)); R((5,11,11,12),dark); R((4,4,12,4),edge)
    def roots():
        L([(2,15),(4,11),(3,8),(6,5),(5,1)],dark,2); L([(4,12),(8,10),(9,6),(13,3)],cool,2); R((5,4,6,5),edge); R((11,4,12,5),color(glow,160))
    def water():
        R((0,0,15,15),floor); P([(0,6),(3,5),(6,7),(9,5),(12,7),(15,6),(15,15),(0,15)],dark); P([(0,8),(3,7),(7,9),(10,7),(15,9),(15,14),(0,14)],cool); L([(2,10),(4,10),(5,11)],glow); L([(10,12),(13,12)],color(glow,190)); L([(1,8),(3,8)],color('#d3fff6',220)); R((7,4,7,4),color(glow,180)); R((11,10,12,10),color('#4be0d0',160))
    def weaponrack():
        shadow(); R((3,6,12,7),dirt); R((4,7,5,12),dark); R((10,7,11,12),dark); R((3,12,12,13),edge); L([(5,5),(7,2),(8,4),(7,7)],metal,1); L([(8,5),(10,2),(11,4),(10,7)],warm,1); R((6,4,6,5),dark); R((9,4,9,5),dark)
    def barricade():
        shadow(); R((2,7,13,12),dark); P([(3,7),(5,4),(6,7),(9,5),(10,8),(13,6),(13,11),(3,11)],dirt); L([(3,8),(12,8)],edge); L([(5,5),(5,11)],color('#49372d')); L([(10,6),(10,11)],color('#49372d')); R((6,8,7,9),warm)
    def cell_door():
        shadow(); R((3,2,12,14),dark); R((4,3,11,13),face); R((5,4,10,13),dark); bars(5,4,9); R((11,7,12,9),warm); R((3,13,12,14),edge)
    def chest():
        shadow(); P([(3,6),(5,4),(11,4),(13,6),(13,12),(3,12)],dark); R((4,6,12,11),dirt); R((4,6,12,7),warm); R((4,8,12,8),color('#49382e')); R((7,8,8,9),glow); R((5,10,11,10),edge); R((3,12,13,13),dark)
    def rune():
        floorbase(); L([(8,2),(11,6),(8,8),(5,6),(8,2)],color(cool,195)); L([(8,5),(8,12)],color(glow,210)); L([(5,9),(11,9)],color(cool,190)); R((7,7,8,8),glow)
    def entrance_mosaic():
        R((0,0,15,15),grout); R((1,1,14,14),floor); R((2,2,13,13),floor2); R((3,3,12,12),floor)
        L([(1,1),(14,1),(14,14),(1,14),(1,1)],warm); L([(3,3),(12,3),(12,12),(3,12),(3,3)],edge)
        P([(8,4),(11,8),(8,12),(5,8)],dark); P([(8,5),(10,8),(8,11),(6,8)],warm); R((7,7,8,8),glow)
    def entrance_step():
        R((0,0,15,15),dark); R((1,2,14,6),wall); R((0,6,15,10),face); R((1,10,14,14),wall)
        R((1,2,14,2),edge); R((0,6,15,6),edge); R((1,10,14,10),edge); R((0,14,15,15),dark)
        for xx in (3,7,11): R((xx,3,xx,5),color('#26343a')); R((xx,7,xx+2,9),color('#2b3b40')); R((xx,11,xx+1,13),color('#26343a'))
    def carved_wall():
        R((0,0,15,15),face); R((0,0,15,2),wall); R((0,2,15,3),edge); R((0,12,15,15),dark)
        L([(2,6),(4,4),(6,6),(8,4),(10,6),(12,4),(14,6)],color(edge,190)); L([(2,9),(4,7),(6,9),(8,7),(10,9),(12,7),(14,9)],color(warm,125))
        for xx in (3,8,13): R((xx,5,xx,8),dark); R((xx,5,xx,6),edge)
    def timber_floor():
        R((0,0,15,15),dark)
        for yy in (1,5,9,13):
            R((0,yy,15,yy+2),dirt); R((0,yy,15,yy),color(edge,145)); R((0,yy+2,15,yy+2),color('#372e29'))
        for xx,yy in ((4,2),(12,6),(6,10),(14,14)): R((xx,yy,xx,yy),warm)
        R((0,8,2,8),dark); R((13,12,15,12),dark); L([(7,6),(9,7),(10,6)],color('#be9a64'))
    def debris_floor():
        floorbase(); shadow(); L([(2,11),(7,8),(10,9),(14,5)],color('#8d7350'),2); L([(2,12),(7,9)],color('#4c3c30')); R((4,7,5,7),warm); R((12,11,13,11),dirt)
    def timber_wall():
        R((0,0,15,15),dark); R((0,0,15,2),dirt); R((0,3,15,12),color('#624832')); R((0,13,15,15),dark)
        for xx in (1,6,11): R((xx,3,xx+2,12),color('#815e3e')); R((xx,3,xx,11),edge); R((xx+2,3,xx+2,12),color('#49382c'))
        R((0,6,15,7),color('#392f28')); R((0,10,15,10),color('#362d27')); R((3,5,4,6),warm); R((13,9,14,10),warm)
    def palisade():
        R((0,0,15,15),dark); P([(0,8),(2,2),(5,8),(7,1),(10,8),(13,2),(15,8),(15,14),(0,14)],color('#634630'))
        L([(2,4),(3,8),(5,8)],edge); L([(7,3),(8,8),(10,8)],color('#9a7148')); L([(13,4),(13,8),(15,8)],edge)
        R((0,9,15,10),color('#382b24')); R((3,11,12,12),dirt); R((5,11,5,13),dark); R((10,11,10,13),dark)
    def cave_floor():
        R((0,0,15,15),dark); P([(0,1),(4,0),(7,2),(11,1),(15,4),(14,9),(15,14),(10,15),(6,13),(1,15),(0,10)],floor)
        P([(2,3),(5,2),(8,4),(7,7),(4,8),(1,6)],floor2); P([(10,9),(13,6),(15,8),(14,12),(10,14),(8,12)],color(cool,155))
        L([(3,1),(4,4),(2,6)],edge); R((5,9,6,10),cool); R((12,4,12,4),glow)
    def cave_wall():
        R((0,0,15,15),dark); P([(0,0),(4,1),(6,0),(10,2),(13,0),(15,3),(14,7),(16,8),(15,15),(0,15),(1,11),(0,7)],face)
        P([(0,0),(3,1),(6,0),(8,3),(6,5),(2,4),(0,6)],wall); L([(1,7),(5,6),(8,8),(11,6),(14,7)],edge); L([(2,12),(5,10),(8,12),(11,10),(14,11)],color('#718391'))
        R((4,3,5,4),cool); R((12,4,13,5),glow); R((0,14,15,15),dark)
    def cave_rubble():
        cave_floor(); P([(2,10),(3,8),(5,8),(6,10),(5,12),(3,13)],face); P([(10,4),(12,2),(14,4),(13,7),(11,7)],wall); R((4,9,4,9),edge); R((12,4,12,4),cool)
    def crypt_floor():
        R((0,0,15,15),grout)
        for yy in (1,8):
            for xx in (1,8):
                R((xx,yy,xx+6,yy+6),floor); R((xx,yy,xx+6,yy),edge); R((xx,yy,xx,yy+6),color(edge,145)); R((xx+5,yy+1,xx+6,yy+5),dark); R((xx+1,yy+5,xx+5,yy+6),dark)
        R((4,4,5,4),cool); R((11,11,12,11),warm)
    def crypt_wall():
        R((0,0,15,15),dark); R((0,0,15,14),face); R((0,0,15,2),wall); R((0,13,15,15),dark)
        for yy in (4,8,12): R((0,yy,15,yy),color('#302e3a')); R((1,yy-1,14,yy-1),color(edge,160))
        R((3,3,5,10),wall); R((10,3,12,10),wall); P([(4,4),(6,2),(9,2),(11,4),(10,5),(5,5)],color(cool,100))
        R((7,6,8,9),warm); R((7,6,8,6),glow)
    def crypt_pier():
        shadow(); R((3,3,12,12),dark); R((4,4,11,11),face); R((4,4,11,5),edge); R((5,6,10,10),wall); R((6,6,6,10),color('#aaa1ad',150)); R((3,11,12,13),dark); R((2,3,13,4),edge); R((5,7,10,8),color(cool,130))
    def abyss_floor():
        R((0,0,15,15),dark); R((1,1,14,14),floor); R((2,2,13,13),color(floor2,170))
        L([(0,12),(3,10),(5,11),(7,8),(8,5),(10,4),(11,1)],color(cool,220),2); L([(7,8),(9,9),(12,8),(15,10)],color(warm,205)); L([(7,8),(6,5),(4,4)],color(cool,180))
        R((7,7,8,8),glow); R((3,3,3,3),color(glow,180)); R((12,12,13,12),color(cool,190))
    def abyss_wall():
        R((0,0,15,15),dark); P([(0,0),(6,0),(7,3),(10,1),(15,4),(14,7),(16,8),(13,11),(15,15),(0,15),(2,11),(0,8)],face)
        P([(0,0),(4,1),(6,4),(4,6),(1,5)],wall); L([(2,9),(5,7),(7,9),(8,13)],color(cool,220),2); L([(11,1),(9,4),(11,6),(14,7)],color(warm,170)); R((0,14,15,15),dark)
    def abyss_panel():
        R((0,0,15,15),dark); P([(1,0),(14,0),(15,3),(12,5),(14,7),(12,10),(14,15),(1,15),(2,11),(0,8),(2,4)],face)
        L([(1,2),(5,2),(7,4),(10,3),(14,4)],edge); L([(2,12),(6,10),(8,12),(13,11)],color(cool,185)); R((5,5,10,8),dark); R((6,5,9,7),color(cool,110)); R((7,5,8,7),glow)

    # Cell canvas convention: first eight columns carry floor/wall modules; last eight are biome props.
    if kind=='floor': floorbase()
    elif kind=='cracked_floor':
        floorbase(); L([(5,2),(6,5),(4,7),(7,9),(6,13)],color(edge,200)); L([(6,5),(10,4)],color(edge,170)); R((4,6,4,6),warm)
    elif kind=='moss_floor':
        floorbase(); P([(1,12),(2,9),(4,10),(6,8),(8,10),(11,8),(14,10),(14,14),(1,14)],color(cool,170)); R((4,10,5,10),edge)
    elif kind=='entrance_mosaic': entrance_mosaic()
    elif kind=='entrance_step': entrance_step()
    elif kind=='carved_wall': carved_wall()
    elif kind=='timber_floor': timber_floor()
    elif kind=='debris_floor': debris_floor()
    elif kind=='timber_wall': timber_wall()
    elif kind=='palisade': palisade()
    elif kind=='cave_floor': cave_floor()
    elif kind=='cave_wall': cave_wall()
    elif kind=='cave_rubble': cave_rubble()
    elif kind=='crypt_floor': crypt_floor()
    elif kind=='crypt_wall': crypt_wall()
    elif kind=='crypt_pier': crypt_pier()
    elif kind=='abyss_floor': abyss_floor()
    elif kind=='abyss_wall': abyss_wall()
    elif kind=='abyss_panel': abyss_panel()
    elif kind=='wall_cap':
        R((0,0,15,15),dark); R((0,0,15,9),wall); R((0,0,15,1),edge); R((0,8,15,9),face); R((7,0,7,5),grout); R((3,4,5,4),edge); R((10,6,13,6),color(edge,170)); R((1,10,14,15),face); R((1,10,14,10),wall)
        P([(1,2),(4,2),(5,3),(4,5),(2,5)],color('#b4b6a4',115)); R((2,3,3,3),color(glow,95)); P([(9,2),(12,2),(14,4),(12,5),(10,4)],color(dark,95))
    elif kind=='wall_face':
        R((0,0,15,15),face); R((0,0,15,1),wall); R((0,3,15,3),dark); R((0,11,15,11),dark); R((5,1,5,3),grout); R((11,3,11,10),grout); R((2,6,7,6),color(edge,145)); R((2,12,4,12),color(edge,135))
        P([(1,4),(4,4),(6,5),(5,8),(2,8)],color(wall,150)); R((2,5,4,5),color(edge,155)); R((3,7,5,7),color(dark,170))
        P([(7,5),(10,4),(10,9),(8,10),(7,8)],color('#141d24',90)); R((8,5,9,5),color(edge,105)); R((13,8,14,8),color(edge,175))
    elif kind=='corner':
        R((0,0,15,15),dark); R((0,0,15,7),wall); R((0,0,15,1),edge); R((0,7,15,8),face); R((8,8,15,15),face); R((7,8,8,15),dark); R((10,9,14,9),edge)
    elif kind=='arch': arch()
    elif kind=='column': pillar()
    elif kind=='torch': torch()
    elif kind=='crate': crate()
    elif kind=='chest': chest()
    elif kind=='bars': bars()
    elif kind=='cell_door': cell_door()
    elif kind=='flag': flag()
    elif kind=='campfire': campfire()
    elif kind=='weaponrack': weaponrack()
    elif kind=='barricade': barricade()
    elif kind=='fungi': fungi()
    elif kind=='crystal': crystal()
    elif kind=='web': web()
    elif kind=='water': water()
    elif kind=='roots': roots()
    elif kind=='sarcophagus': sarcophagus()
    elif kind=='urn': urn()
    elif kind=='altar': altar()
    elif kind=='statue': statue()
    elif kind=='obelisk': obelisk()
    elif kind=='rift': rift()
    elif kind=='sigil': sigil()
    elif kind=='sealed_gate': arch(stone=wall); R((5,6,10,12),dark); R((6,6,9,11),color(cool,145)); R((7,5,8,12),glow); R((3,10,4,10),warm); R((11,10,12,10),warm)
    elif kind=='sconce': torch(x=8,y=5); R((5,8,10,10),dark); R((6,8,9,9),metal)
    else: floorbase()
    return im



STRUCT_ROWS={
 '00_entrance':[
  ['entrance_step','entrance_mosaic','floor','rune','cracked_floor','floor','entrance_mosaic','floor','carved_wall','wall_face','corner','arch','column','sconce','sealed_gate','statue'],
  ['entrance_step','floor','entrance_mosaic','floor','rune','floor','cracked_floor','floor','wall_cap','carved_wall','corner','column','arch','torch','urn','pillar'],
  ['wall_cap','carved_wall','corner','wall_face','carved_wall','wall_cap','corner','wall_face','arch','column','sconce','sealed_gate','statue','arch','rune','sconce'],
  ['entrance_step','entrance_mosaic','floor','cracked_floor','floor','rune','floor','entrance_mosaic','carved_wall','wall_face','corner','arch','pillar','urn','altar','sealed_gate']],
 '01_dungeon':[
  ['floor','cracked_floor','floor','moss_floor','rune','floor','cracked_floor','floor','wall_cap','wall_face','corner','cell_door','bars','torch','crate','chest'],
  ['floor','floor','cracked_floor','floor','moss_floor','floor','rune','floor','wall_face','wall_cap','corner','bars','cell_door','sconce','crate','floor'],
  ['wall_cap','wall_face','corner','wall_cap','wall_face','corner','wall_cap','wall_face','cell_door','bars','sconce','torch','crate','chest','bars','cell_door'],
  ['floor','cracked_floor','moss_floor','floor','rune','floor','moss_floor','floor','wall_face','wall_cap','corner','cell_door','bars','torch','chest','crate']],
 '02_goblin_hold':[
  ['timber_floor','debris_floor','floor','timber_floor','cracked_floor','debris_floor','timber_floor','floor','timber_wall','palisade','corner','barricade','flag','weaponrack','campfire','crate'],
  ['debris_floor','timber_floor','moss_floor','timber_floor','debris_floor','floor','timber_floor','floor','palisade','timber_wall','corner','crate','barricade','flag','weaponrack','campfire'],
  ['timber_wall','palisade','corner','timber_wall','palisade','corner','timber_wall','palisade','palisade','barricade','timber_wall','weaponrack','flag','crate','campfire','chest'],
  ['timber_floor','debris_floor','timber_floor','floor','debris_floor','moss_floor','timber_floor','floor','palisade','timber_wall','corner','barricade','crate','weaponrack','flag','campfire']],
 '03_gloom_cavern':[
  ['cave_floor','cave_rubble','water','moss_floor','cave_floor','cave_rubble','water','floor','cave_wall','cave_wall','corner','crystal','fungi','web','roots','water'],
  ['cave_rubble','cave_floor','cave_floor','water','cave_rubble','moss_floor','cave_floor','water','cave_wall','corner','cave_wall','fungi','crystal','roots','web','water'],
  ['cave_wall','cave_wall','corner','cave_wall','cave_wall','corner','cave_wall','cave_wall','cave_rubble','cave_wall','corner','water','crystal','fungi','web','roots'],
  ['water','cave_floor','cave_rubble','cave_floor','water','moss_floor','cave_floor','cave_rubble','cave_wall','corner','cave_wall','fungi','roots','crystal','water','web']],
 '04_necropolis':[
  ['crypt_floor','crypt_floor','floor','rune','crypt_floor','cracked_floor','crypt_floor','floor','crypt_wall','crypt_pier','corner','sarcophagus','urn','altar','statue','torch'],
  ['floor','crypt_floor','rune','crypt_floor','floor','crypt_floor','cracked_floor','crypt_floor','crypt_pier','crypt_wall','corner','urn','sarcophagus','statue','altar','pillar'],
  ['crypt_wall','crypt_pier','corner','crypt_wall','crypt_pier','corner','crypt_wall','crypt_wall','crypt_pier','crypt_pier','crypt_wall','statue','sarcophagus','urn','altar','torch'],
  ['crypt_floor','floor','crypt_floor','rune','crypt_floor','floor','moss_floor','crypt_floor','crypt_pier','crypt_wall','corner','altar','torch','urn','sarcophagus','statue']],
 '05_abyss':[
  ['abyss_floor','rift','sigil','abyss_floor','floor','abyss_floor','rift','sigil','abyss_wall','abyss_panel','corner','obelisk','rift','sigil','sealed_gate','pillar'],
  ['rift','abyss_floor','abyss_floor','sigil','rift','floor','abyss_floor','rift','abyss_panel','abyss_wall','corner','rift','obelisk','sigil','pillar','sealed_gate'],
  ['abyss_wall','abyss_panel','corner','abyss_wall','abyss_panel','corner','abyss_wall','abyss_wall','obelisk','pillar','sealed_gate','rift','sigil','obelisk','rift','pillar'],
  ['abyss_floor','rift','abyss_floor','sigil','rift','abyss_floor','floor','rift','abyss_panel','abyss_wall','corner','sigil','rift','pillar','obelisk','sealed_gate']],
}
BIOME_ROWS={
 '00_entrance':[
  ['floor','rune','floor','moss_floor','arch','column','sconce','sealed_gate','arch','column','sconce','sealed_gate','urn','statue','chest','pillar'],
  ['cracked_floor','floor','rune','floor','arch','arch','column','torch','sealed_gate','column','torch','sconce','rune','urn','altar','chest'],
  ['floor','moss_floor','floor','rune','column','sconce','arch','sealed_gate','statue','chest','urn','pillar','torch','altar','arch','column'],
  ['floor','floor','rune','cracked_floor','sconce','column','pillar','arch','sealed_gate','urn','statue','altar','chest','torch','rune','pillar']],
 '01_dungeon':[
  ['cell_door','bars','torch','crate','chest','sconce','cell_door','bars','crate','torch','chest','cell_door','bars','wall_face','corner','sconce'],
  ['floor','cracked_floor','floor','crate','chest','torch','bars','cell_door','crate','cell_door','bars','torch','chest','floor','moss_floor','crate'],
  ['cell_door','bars','wall_cap','wall_face','sconce','torch','crate','chest','cell_door','bars','corner','wall_face','crate','torch','cell_door','bars'],
  ['floor','cracked_floor','moss_floor','wall_face','corner','cell_door','bars','crate','chest','torch','sconce','floor','rune','wall_cap','bars','cell_door']],
 '02_goblin_hold':[
  ['barricade','flag','weaponrack','campfire','crate','chest','barricade','flag','campfire','weaponrack','crate','barricade','flag','torch','bars','chest'],
  ['floor','moss_floor','cracked_floor','crate','barricade','flag','campfire','weaponrack','crate','torch','flag','barricade','floor','moss_floor','campfire','crate'],
  ['weaponrack','barricade','flag','campfire','crate','chest','weaponrack','flag','barricade','crate','campfire','bars','cell_door','crate','weaponrack','flag'],
  ['floor','cracked_floor','moss_floor','campfire','weaponrack','barricade','flag','crate','chest','torch','bars','floor','crate','flag','barricade','weaponrack']],
 '03_gloom_cavern':[
  ['water','water','floor','moss_floor','crystal','fungi','web','roots','water','crystal','fungi','web','roots','crystal','fungi','water'],
  ['floor','water','cracked_floor','roots','fungi','crystal','water','web','fungi','roots','crystal','water','moss_floor','fungi','web','roots'],
  ['crystal','fungi','web','roots','water','crystal','fungi','water','web','roots','crystal','fungi','water','roots','web','crystal'],
  ['water','roots','moss_floor','crystal','fungi','web','water','roots','fungi','crystal','web','water','roots','crystal','fungi','water']],
 '04_necropolis':[
  ['sarcophagus','urn','altar','statue','torch','pillar','sarcophagus','urn','altar','statue','chest','torch','pillar','sarcophagus','urn','altar'],
  ['floor','rune','cracked_floor','wall_face','sarcophagus','urn','altar','statue','torch','urn','sarcophagus','altar','statue','rune','pillar','chest'],
  ['statue','pillar','sarcophagus','urn','altar','wall_cap','wall_face','corner','sarcophagus','altar','urn','statue','torch','rune','pillar','altar'],
  ['floor','moss_floor','rune','cracked_floor','urn','sarcophagus','pillar','statue','altar','torch','chest','wall_face','corner','sarcophagus','rune','urn']],
 '05_abyss':[
  ['obelisk','rift','sigil','pillar','sealed_gate','rift','obelisk','sigil','pillar','rift','sealed_gate','obelisk','sigil','rift','pillar','sealed_gate'],
  ['rift','floor','sigil','floor','rune','rift','obelisk','floor','sigil','rift','floor','sealed_gate','rift','sigil','floor','obelisk'],
  ['obelisk','sigil','rift','sealed_gate','pillar','rune','obelisk','rift','sigil','pillar','sealed_gate','rift','obelisk','sigil','rift','pillar'],
  ['floor','rift','rune','sigil','obelisk','pillar','sealed_gate','rift','sigil','obelisk','rift','pillar','sealed_gate','rune','sigil','rift']],
}

def rows_for(name):
    return STRUCT_ROWS[name] + BIOME_ROWS[name]

def atlas_for(name,p):
    cols=16; rows=8; atlas=Image.new('RGBA',(cols*16,rows*16),(0,0,0,0))
    kinds=rows_for(name)
    for y,row in enumerate(kinds):
        for x,kind in enumerate(row):
            tile=make_tile(p,x,y,kind,variant=x+y*cols,biome=name)
            atlas.alpha_composite(tile,(x*16,y*16))
    return atlas

def main():
    OUT.mkdir(parents=True,exist_ok=True)
    manifest={'schema':'abyssal-environment-v3','source':'explicit Pillow pixel primitives; deterministic; no external sources','tile_size':[16,16],'atlas_grid':[16,8],'atlases':[]}
    thumbs=[]
    for name,p in PALETTES.items():
        img=atlas_for(name,p); path=OUT/f'{name}_environment.png'; img.save(path,optimize=False)
        digest=hashlib.sha256(path.read_bytes()).hexdigest()
        tile_map=[[{'x':x,'y':y,'kind':kind} for x,kind in enumerate(row)] for y,row in enumerate(rows_for(name))]
        manifest['atlases'].append({'id':name,'label':p['label'],'file':str(path.relative_to(ROOT)),'dimensions':list(img.size),'mode':img.mode,'sha256':digest,'cell':{'width':16,'height':16,'columns':16,'rows':8},'terrain_columns':'0-7','wall_modules_columns':'8-10','landmark_and_prop_columns':'11-15','tile_index_map':tile_map})
        thumb=img.resize((img.width*2,img.height*2),Image.Resampling.NEAREST)
        thumbs.append((p['label'],thumb))
    manifest['atlases'].sort(key=lambda a:a['id'])
    (ROOT/'environment'/'asset_manifest.json').write_text(json.dumps(manifest,indent=2,ensure_ascii=False)+'\n')
    sheet=Image.new('RGB',(1030,6*305),(15,22,31)); sd=ImageDraw.Draw(sheet)
    for i,(label,thumb) in enumerate(thumbs):
        y=i*305; sd.text((20,y+10),label,fill='#e7d398'); sheet.paste(thumb,(20,y+35),thumb)
    preview=ROOT/'environment'/'environment_contact_sheet.png'; sheet.save(preview)
    close_ids=['00_entrance','03_gloom_cavern','05_abyss']
    close=Image.new('RGB',(792,len(close_ids)*420),(15,22,31)); cd=ImageDraw.Draw(close)
    for i,name in enumerate(close_ids):
        atlas=Image.open(OUT/f'{name}_environment.png').convert('RGBA').resize((768,384),Image.Resampling.NEAREST)
        y=i*420; cd.text((12,y+7),PALETTES[name]['label'],fill='#e7d398'); close.paste(atlas,(12,y+31),atlas)
    close_path=ROOT/'environment'/'environment_closeup_review.png'; close.save(close_path)
    print(f'Built {len(thumbs)} atlases ({len(thumbs)*16*8} tiles) to {OUT}')
    print(f'Contact sheet: {preview}')
    print(f'3x cluster review: {close_path}')
if __name__=='__main__': main()
