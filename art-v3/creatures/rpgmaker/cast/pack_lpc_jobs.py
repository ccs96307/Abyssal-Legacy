#!/usr/bin/env python3
"""Pack six handcrafted occupation looks on the approved LPC human rig."""
from __future__ import annotations
import argparse
from pathlib import Path
import sys
from PIL import Image, ImageChops, ImageDraw
from lpc_breathing import inhale

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
ART = ROOT / "godot/Assets/Art"
RUNTIME = ART / "CharactersRpgMaker"
IDLE = ART / "SwordReference/lpc_idle.png"
WALK = ART / "SwordReference/lpc_walk.png"
CELL, ROWS = 128, 4
DISPLAY = {
    "smith": "SMITH · WOMAN", "farmer": "MILLER · FARMER",
    "apothecary": "APOTHECARY · WOMAN", "cook": "COOK · MAN",
    "mason": "MASON · WOMAN", "cartographer": "CARTOGRAPHER · MAN",
}
FILES = {name: f"job_{name}_lpc" for name in DISPLAY}
CONTACT = HERE / "lpc_jobs_contact.png"
SKIN = {(249,213,186),(228,164,124),(204,134,101),(250,236,231),(255,255,255)}
TUNIC = {(117,80,45),(112,67,37),(75,43,19),(154,111,55)}
PANTS = {(229,230,199),(196,181,159),(149,128,128)}

# Material ramps in shadow-to-light order.
PALETTES = {
 "smith": dict(coat=[(48,39,42),(91,53,48),(139,75,59),(185,113,79)], sleeve=[(61,49,47),(105,69,56),(150,94,68),(195,132,91)], pants=[(44,39,41),(69,58,53),(105,82,67)], skin=[(133,91,68),(190,136,99),(228,181,135),(248,215,171)], hair=[(54,38,34),(99,58,42),(153,86,54),(207,137,81)], shoes=[(40,34,34),(82,55,43),(130,83,52)], eye=(100,89,67), accent=(191,125,62)),
 "farmer": dict(coat=[(48,67,45),(70,92,52),(102,123,66),(148,151,83)], sleeve=[(59,75,48),(91,109,60),(130,137,78),(171,163,102)], pants=[(48,54,47),(80,77,59),(121,105,71)], skin=[(123,79,55),(180,120,78),(218,160,105),(244,193,133)], hair=[(45,33,29),(77,49,34),(129,78,45),(178,119,65)], shoes=[(43,35,30),(89,61,39),(134,93,50)], eye=(81,61,42), accent=(204,161,86)),
 "apothecary": dict(coat=[(30,62,57),(43,93,77),(66,125,96),(107,157,119)], sleeve=[(39,69,61),(62,103,81),(89,137,99),(131,169,120)], pants=[(43,57,50),(67,84,66),(105,118,79)], skin=[(142,91,71),(199,139,103),(232,180,135),(250,215,174)], hair=[(57,36,34),(102,53,44),(160,77,50),(203,122,76)], shoes=[(43,39,34),(81,62,43),(127,91,57)], eye=(85,91,64), accent=(194,161,79)),
 "cook": dict(coat=[(52,47,47),(96,76,65),(144,111,83),(190,153,111)], sleeve=[(64,55,48),(111,86,65),(160,124,88),(200,163,118)], pants=[(47,43,44),(78,67,59),(117,92,69)], skin=[(119,77,55),(179,119,79),(219,160,104),(244,193,136)], hair=[(40,30,28),(71,44,35),(111,68,45),(157,104,63)], shoes=[(42,35,33),(83,56,40),(131,86,49)], eye=(72,49,35), accent=(170,72,52)),
 "mason": dict(coat=[(83,73,56),(123,108,78),(164,145,104),(201,181,132)], sleeve=[(87,79,62),(131,116,83),(171,151,109),(211,188,143)], pants=[(53,54,47),(85,82,62),(127,110,76)], skin=[(134,86,65),(190,131,94),(226,174,126),(247,207,164)], hair=[(43,34,31),(75,53,42),(120,82,57),(169,121,76)], shoes=[(44,37,31),(85,62,39),(136,101,57)], eye=(72,59,47), accent=(156,112,72)),
 "cartographer": dict(coat=[(35,43,69),(48,62,94),(73,88,125),(111,126,154)], sleeve=[(43,50,72),(61,76,108),(93,109,139),(132,145,166)], pants=[(40,43,57),(65,66,81),(101,95,103)], skin=[(127,82,59),(183,124,86),(221,166,114),(246,202,151)], hair=[(40,31,30),(69,48,39),(112,77,52),(164,119,77)], shoes=[(41,35,33),(77,56,43),(125,87,54)], eye=(77,70,61), accent=(205,165,96)),
}

def shade(rgb, ramp):
    return ramp[{(75,43,19):0,(112,67,37):1,(117,80,45):2,(154,111,55):3,
                 (204,134,101):0,(228,164,124):1,(249,213,186):2,(250,236,231):3,(255,255,255):3}[rgb]]

def hair_zone(x,y,row):
    if row == 3:
        return 47 <= y <= 67
    if y <= 54:
        return True
    return y <= 63 and ((x < 58) if row == 1 else (x > 69) if row == 2 else False)

def paint_inside(draw, image, mask, color):
    bounds = mask.getbbox()
    if bounds is None:
        return
    left, top, right, bottom = bounds
    alpha = image.getchannel("A")
    for y in range(top, bottom):
        for x in range(left, right):
            if mask.getpixel((x, y)) and alpha.getpixel((x, y)):
                draw.point((x, y), fill=color)


def alpha_line(draw, image, points, color, width=1):
    mask = Image.new("L", (CELL, CELL))
    ImageDraw.Draw(mask).line(points, fill=255, width=width)
    paint_inside(draw, image, mask, color)


def masked_poly(draw, image, points, color):
    mask = Image.new("L", (CELL, CELL))
    ImageDraw.Draw(mask).polygon(points, fill=255)
    paint_inside(draw, image, mask, color)


def tint(cell, job, row):
    p=PALETTES[job]
    out=cell.copy()
    pix=out.load()
    warm_jaw = row != 3 and job in ("smith", "apothecary", "mason")
    for y in range(CELL):
        for x in range(CELL):
            r,g,b,a=pix[x,y]
            if not a:
                continue
            rgb=(r,g,b)
            if warm_jaw and 55 <= x <= 74 and 63 <= y <= 67 and rgb == (153, 66, 60):
                pix[x, y] = (*p["skin"][1], a)
                continue
            if warm_jaw and 58 <= x <= 69 and y == 68 and rgb == (43, 28, 29):
                pix[x, y] = (*p["skin"][0], a)
                continue
            if rgb in ((87,206,228),(86,134,174)):
                pix[x,y]=(*p['eye'],a)
                continue
            if rgb==(42,60,73):
                pix[x,y]=(36,31,31,a)
                continue
            if y<=56 and hair_zone(x,y,row) and rgb in {(39,25,32),(153,66,60)}:
                pix[x,y]=(*(p['hair'][0 if rgb==(39,25,32) else 2]),a)
                continue
            if y<=68 and rgb in SKIN and hair_zone(x,y,row):
                pix[x,y]=(*shade(rgb,p['hair']),a)
                continue
            if 68<=y<=80 and abs(x-64)>=8 and rgb in SKIN:
                pix[x,y]=(*shade(rgb,p['sleeve']),a)
                continue
            if rgb in SKIN:
                idx={204:0,228:1,249:2,250:3,255:3}.get(r,1)
                pix[x,y]=(*(p['shoes'][max(0,min(2,idx-1))] if y>=88 else p['skin'][idx]),a)
                continue
            if 67<=y<=90 and rgb in TUNIC:
                pix[x,y]=(*shade(rgb,p['coat']),a)
                continue
            if 82<=y<=87 and rgb in PANTS:
                idx={(229,230,199):2,(196,181,159):1,(149,128,128):0}[rgb]
                pix[x,y]=(*p['pants'][idx],a)
    return out

def hair_styling(draw, im, job, row):
    p=PALETTES[job]
    h=p['hair']
    light=h[3]
    shadec=h[1]
    # Women receive profession-specific hair silhouettes outside the unchanged body rig.
    if job in ('smith','apothecary','mason'):
        if row==0:
            draw.polygon([(53,54),(54,49),(58,46),(64,45),(70,47),(74,51),(72,54),(68,52),(65,51),(61,53),(58,56)],fill=(*shadec,255))
            draw.line([(55,52),(58,48),(63,47),(68,49)],fill=(*light,255),width=2)
            if job=='smith':
                # Side braid and tied knot read as a dark, strong silhouette.
                draw.line([(54,54),(54,61),(56,67),(59,72)],fill=(*h[0],255),width=4)
                draw.line([(55,56),(56,61),(58,66),(60,70)],fill=(*light,255),width=2)
                draw.ellipse((69,49,74,54),fill=(*h[0],255),outline=(36,30,31,255))
            elif job=='apothecary':
                # Loose swept curtain ending in a low braid over one shoulder.
                draw.line([(54,53),(53,59),(55,65),(58,70),(60,75)],fill=(*h[0],255),width=4)
                draw.line([(55,54),(55,61),(57,67),(60,72)],fill=(*light,255),width=2)
                draw.line([(59,70),(62,74),(60,78)],fill=(*h[1],255),width=3)
            else:
                # Mason ties a short bandana over a close-cut bob and braid.
                draw.polygon([(53,51),(57,47),(63,46),(71,49),(73,54),(69,52),(64,53),(58,51)],fill=(167,128,76,255))
                draw.line([(56,51),(63,50),(70,51)],fill=(218,190,126,255),width=2)
                draw.line([(71,54),(72,60),(70,66),(67,71)],fill=(*h[0],255),width=3)
        elif row in (1,2):
            side=1 if row==1 else -1
            x=64+side*9
            draw.line([(x,51),(x+side,57),(x,64),(x+side,70)],fill=(*h[1],255),width=4)
            draw.line([(x,53),(x,60),(x+side,67)],fill=(*light,255),width=1)
        else:
            draw.polygon([(54,54),(58,49),(65,48),(72,52),(74,59),(71,66),(66,69),(59,66)],fill=(*h[1],255))
            draw.line([(56,54),(60,51),(67,52),(71,56)],fill=(*light,255),width=2)
            if job=='smith':
                draw.line([(59,64),(62,69),(65,75),(67,78)],fill=(*h[0],255),width=4)
            elif job=='apothecary':
                draw.line([(61,64),(64,69),(63,77)],fill=(*h[0],255),width=3)
            else:
                draw.line([(69,62),(69,68),(66,74)],fill=(167,128,76,255),width=3)
    if job=='cartographer':
        alpha_line(draw,im,[(56,52),(60,48),(67,48),(72,53)],h[0],2)

def profession(draw, im, job, row):
    dark=(39,31,31)
    p=PALETTES[job]
    accent=p['accent']
    # Belt and apron work use the original torso space, so the approved figure silhouette remains fixed.
    if job=='smith':
        # Heavy split leather apron, stitched bib, hammer and tongs at the hip.
        masked_poly(draw,im,[(57,69),(70,69),(73,76),(71,88),(56,88),(54,77)],(70,42,37))
        masked_poly(draw,im,[(59,71),(68,71),(70,78),(68,85),(58,85)],(117,70,49))
        alpha_line(draw,im,[(58,72),(62,74),(69,71)],(190,127,72),1)
        alpha_line(draw,im,[(63,75),(63,84)],(158,100,61),1)
        x=76 if row in (0,1) else 52
        draw.line([(x,76),(x+1,86)],fill=(72,48,36,255),width=3)
        draw.polygon([(x-3,75),(x-2,73),(x+3,73),(x+4,76),(x+2,78),(x-3,77)],fill=(66,69,70,255),outline=(32,31,30,255))
        draw.line([(x+1,80),(x+4,83),(x+2,87)],fill=(172,178,176,255),width=2)
    elif job=='farmer':
        # Broad straw hat, rolled sleeves, and a tied grain sack.
        if row in (0,3):
            draw.ellipse((51,44,77,54),fill=(89,65,36),outline=dark,width=1)
            draw.ellipse((55,43,73,51),fill=(202,164,83),outline=(112,82,45),width=1)
            alpha_line(draw,im,[(57,47),(63,45),(69,46)],(226,194,116),2)
        elif row in (1,2):
            draw.ellipse((57,45,75,53),fill=(89,65,36),outline=dark,width=1)
            draw.ellipse((61,44,73,50),fill=(202,164,83),outline=(112,82,45),width=1)
        # sack over the far hip, marked with a tied mouth and grain seam.
        x=73 if row in (0,1) else 53
        masked_poly(draw,im,[(x,73),(x+6,74),(x+7,83),(x+4,87),(x-1,84)],(128,92,48))
        alpha_line(draw,im,[(x,75),(x+4,75),(x+5,77)],(204,166,91),2)
        alpha_line(draw,im,[(x+1,79),(x+4,82),(x+2,84)],(163,121,61),1)
    elif job=='apothecary':
        # Long green coat lapels with glass vials at the belt.
        alpha_line(draw,im,[(56,68),(60,74),(64,79),(69,70)],(31,65,55),3)
        alpha_line(draw,im,[(58,69),(62,75),(64,78)],(121,168,116),1)
        x=75 if row in (0,1) else 50
        draw.rectangle((x,78,x+4,86),fill=(36,43,37,255),outline=(28,31,30,255))
        draw.rectangle((x+1,80,x+3,85),fill=(98,172,132,255))
        draw.line([(x+1,81),(x+2,83),(x+3,84)],fill=(197,222,158,255),width=1)
        draw.rectangle((x+1,76,x+3,78),fill=(186,147,79,255))
        alpha_line(draw,im,[(60,84),(63,81),(65,83)],(214,195,126),1)
    elif job=='cook':
        # White apron and cook's cap; ladle hangs at the waist.
        if row in (0,3):
            draw.polygon([(55,52),(55,47),(58,45),(58,42),(61,40),(67,40),(70,42),(71,47),(74,50),(73,53)],fill=(248,244,227,255),outline=(43,42,41,255))
            draw.polygon([(59,46),(59,42),(62,41),(66,41),(69,43),(69,48)],fill=(229,226,214,255))
            draw.line([(56,51),(72,51)],fill=(163,160,149,255),width=2)
        else:
            draw.polygon([(58,51),(59,45),(62,41),(67,41),(71,44),(73,50)],fill=(247,241,223,255),outline=(43,42,41,255))
            draw.line([(60,50),(71,50)],fill=(163,160,149,255),width=2)
        masked_poly(draw,im,[(58,72),(70,72),(72,86),(57,86)],(237,228,204))
        alpha_line(draw,im,[(59,74),(68,74)],(183,166,137),1)
        alpha_line(draw,im,[(62,76),(62,84)],(198,182,152),1)
        x=78 if row in (0,1) else 50
        draw.line([(x,76),(x,86)],fill=(132,96,56,255),width=2)
        draw.ellipse((x-2,73,x+2,77),fill=(192,194,183,255),outline=(44,42,39,255))
        draw.point((x-1,74),fill=(235,235,219,255))
    elif job=='mason':
        # Canvas apron, reinforced gloves and chisel/stone pouch.
        masked_poly(draw,im,[(56,70),(71,70),(73,87),(55,87)],(143,128,93))
        masked_poly(draw,im,[(59,73),(68,73),(69,85),(58,85)],(184,165,117))
        alpha_line(draw,im,[(59,74),(68,74)],(215,198,152),1)
        alpha_line(draw,im,[(62,75),(62,84)],(117,106,81),1)
        # gloves sit at wrists; work belt carries a chisel and stone chip pouch.
        for x in (51,74):
            draw.rectangle((x,77,x+3,81),fill=(97,80,56),outline=dark)
        x=76 if row in (0,1) else 52
        draw.line([(x,74),(x,86)],fill=(92,98,94,255),width=3)
        draw.polygon([(x-3,74),(x-2,72),(x+2,72),(x+3,75),(x+1,77),(x-3,76)],fill=(202,205,190,255),outline=(56,56,52,255))
        masked_poly(draw,im,[(x+2,81),(x+7,81),(x+6,86),(x+2,87)],(93,72,49))
    elif job=='cartographer':
        # Travel cape, map case and a rolled chart crossing the chest.
        if row==3:
            masked_poly(draw,im,[(53,54),(58,50),(70,50),(76,56),(73,78),(69,84),(58,82),(54,72)],(39,49,79))
            alpha_line(draw,im,[(57,56),(58,74),(62,81)],(80,98,137),2)
            alpha_line(draw,im,[(71,55),(70,72),(67,81)],(27,35,60),2)
        alpha_line(draw,im,[(56,70),(61,75),(69,82)],(165,111,61),4)
        alpha_line(draw,im,[(57,70),(62,74),(70,80)],(224,190,127),2)
        # rolled map case at opposite hip
        x=73 if row in (0,1) else 53
        alpha_line(draw,im,[(x,78),(x,86)],(159,119,67),4)
        alpha_line(draw,im,[(x-1,78),(x+1,78)],(228,208,157),2)
        if row in (0,3):
            alpha_line(draw,im,[(59,71),(65,67),(70,71)],(211,184,123),1)

def face_identity(draw, im, job, row):
    p=PALETTES[job]
    skin=p['skin']
    brow=p['hair'][0]
    eye=p['eye']
    if row==3:
        return
    # Paint over the source cyan eye marks, then give each occupation its own
    # eye spacing, lid angle, cheek width, and nose shape.
    base=skin[2]
    if row==0:
        for x,y in ((58,61),(61,61),(66,61),(69,61),(60,62),(67,62),(59,63),(60,63),(67,63),(68,63)):
            draw.point((x,y),fill=(*base,255))
        if job=='smith':
            draw.line([(58,59),(60,58),(62,59)],fill=(*brow,255),width=1)
            draw.line([(66,60),(68,59),(70,60)],fill=(*brow,255),width=1)
            draw.line([(59,61),(60,61),(61,62)],fill=(*skin[3],255),width=1)
            draw.point((60,62),fill=(*eye,255))
            draw.line([(67,62),(68,61),(69,61)],fill=(*skin[3],255),width=1)
            draw.point((68,62),fill=(*eye,255))
            draw.point((64,64),fill=(*skin[1],255))
            draw.line([(63, 66), (65, 66)], fill=(155, 104, 84, 255))
        elif job=='farmer':
            draw.line([(57,59),(60,58),(63,59)],fill=(*brow,255),width=2)
            draw.line([(66,59),(69,58),(72,59)],fill=(*brow,255),width=2)
            for x in (59,69):
                draw.line([(x-1,61),(x,61),(x+1,62)],fill=(*skin[3],255),width=1)
                draw.point((x,62),fill=(*eye,255))
            draw.line([(62,63),(64,64),(66,63)],fill=(*skin[1],255),width=2)
            draw.line([(62,67),(64,66),(67,67)],fill=(*p['hair'][1],255),width=1)
            draw.point((53,63),fill=(*skin[1],255))
            draw.point((75,63),fill=(*skin[1],255))
        elif job=='apothecary':
            draw.line([(58,59),(60,58),(62,59)],fill=(*brow,255),width=1)
            draw.line([(67,59),(69,58),(71,59)],fill=(*brow,255),width=1)
            for x in (60,69):
                draw.line([(x-1,60),(x,60),(x+1,61)],fill=(*skin[3],255),width=1)
                draw.point((x,61),fill=(*eye,255))
            draw.line([(63,63),(64,64)],fill=(*skin[1],255),width=1)
            draw.point((65,64),fill=(*skin[3],255))
            draw.line([(64, 66), (65, 66)], fill=(168, 105, 88, 255))
        elif job=='cook':
            draw.line([(58,60),(60,59),(62,60)],fill=(*brow,255),width=1)
            draw.line([(66,60),(68,59),(70,60)],fill=(*brow,255),width=1)
            for x in (60,68):
                draw.point((x-1,62),fill=(*skin[3],255))
                draw.point((x,62),fill=(*eye,255))
            draw.line([(62,63),(64,64),(66,63)],fill=(*skin[1],255),width=1)
            draw.line([(62,67),(64,68),(66,67)],fill=(*p['hair'][1],255),width=1)
            draw.point((56,65),fill=(*skin[1],255))
            draw.point((72,65),fill=(*skin[1],255))
        elif job=='mason':
            draw.line([(57,59),(60,58),(62,59)],fill=(*brow,255),width=2)
            draw.line([(67,60),(69,59),(71,60)],fill=(*brow,255),width=1)
            draw.line([(59,61),(60,61),(61,62)],fill=(*skin[3],255),width=1)
            draw.point((60,62),fill=(*eye,255))
            draw.line([(68,61),(69,61)],fill=(*skin[3],255),width=1)
            draw.point((69,62),fill=(*eye,255))
            draw.point((64,64),fill=(*skin[1],255))
            draw.line([(63, 66), (65, 66)], fill=(152, 101, 77, 255))
            draw.line([(56,61),(58,60)],fill=(*p['accent'],255),width=1)
        else:
            draw.line([(56,60),(59,58),(62,59)],fill=(*brow,255),width=1)
            draw.line([(67,58),(70,59),(72,60)],fill=(*brow,255),width=1)
            for x in (58,70):
                draw.line([(x-1,61),(x,60),(x+1,61)],fill=(*skin[3],255),width=1)
                draw.point((x,62),fill=(*eye,255))
            draw.line([(63,62),(65,64),(66,65)],fill=(*skin[1],255),width=2)
            draw.line([(62,67),(64,66),(67,67)],fill=(*p['hair'][0],255),width=1)
    else:
        # Profile row 1 faces left and row 2 faces right.
        sign=-1 if row==1 else 1
        ex=64+sign*2
        nx=64+sign*7
        originals=((62,61),(63,61),(60,62),(60,63),(61,63)) if row==1 else ((64,61),(65,61),(67,62),(66,63),(67,63))
        for x,y in originals:
            draw.point((x,y),fill=(*base,255))
        shift={'smith':-1,'farmer':1,'apothecary':-2,'cook':1,'mason':0,'cartographer':2}[job]
        ex+=shift
        draw.line([(ex-1,59),(ex,58),(ex+2,59)],fill=(*brow,255),width=1 if job in ('apothecary','smith') else 2)
        draw.point((ex,61),fill=(*skin[3],255))
        draw.point((ex,62),fill=(*eye,255))
        if im.getpixel((nx,63))[3]:
            draw.line([(64+sign*4,62),(nx,63)],fill=(*skin[1],255),width=1)
        if job in ('farmer','cook'):
            draw.line([(ex,65),(nx,66)],fill=(*p['hair'][1],255),width=1)
        elif job=='mason':
            draw.point((ex+sign*2,60),fill=(*p['accent'],255))
        elif job=='cartographer':
            draw.line([(ex+sign*2,58),(ex+sign*3,59)],fill=(*p['hair'][0],255),width=1)
        else:
            draw.line([(ex,66),(nx,66)],fill=(*skin[1],255),width=1)

def make_cell(source, job, row):
    image = tint(source, job, row)
    draw = ImageDraw.Draw(image)
    hair_styling(draw, image, job, row)
    profession(draw, image, job, row)
    face_identity(draw, image, job, row)
    return image


def dress(source, name):
    if source.height != CELL * ROWS or source.width % CELL:
        raise ValueError(f"Unexpected rig size {source.size}")

    result = Image.new("RGBA", source.size)
    for row in range(ROWS):
        for column in range(source.width // CELL):
            x, y = column * CELL, row * CELL
            original = source.crop((x, y, x + CELL, y + CELL))
            cel = make_cell(original, name, row)
            difference = ImageChops.difference(cel.getchannel("A"), original.getchannel("A")).getbbox()
            # Allow hats, hair and tools to change the silhouette above the unchanged foot poses.
            if difference:
                left, top, right, bottom = difference
                if left < 44 or right > 86 or top < 40 or bottom > 88:
                    raise ValueError(f"{name}: silhouette drift at row {row}, frame {column} ({difference})")
            result.alpha_composite(cel, (x, y))
    return result


def build():
    idle = Image.open(IDLE).convert("RGBA")
    walk = Image.open(WALK).convert("RGBA")
    result = {}
    for name in FILES:
        idle_sheet = dress(idle, name)
        for row in range(ROWS):
            top = row * CELL
            idle_sheet.paste(inhale(idle_sheet.crop((0, top, CELL, top + CELL))), (CELL, top))
        result[name] = idle_sheet, dress(walk, name)
    return result


def contact(atlases):
    names=['hero',*FILES]
    scale=4
    gap=8
    label=22
    crop=(44,40,86,97)
    cw,ch=crop[2]-crop[0],crop[3]-crop[1]
    image=Image.new('RGBA',(gap+len(names)*(cw*scale+gap),label+ROWS*(ch*scale+gap)),(27,25,26,255))
    draw=ImageDraw.Draw(image)
    hero=Image.open(IDLE).convert('RGBA')
    for i,name in enumerate(names):
        x=gap+i*(cw*scale+gap)
        draw.text((x,5),'APPROVED HERO' if name=='hero' else DISPLAY[name],fill=(241,225,190,255))
        sheet=hero if name=='hero' else atlases[name][0]
        for row in range(ROWS):
            card=sheet.crop((crop[0],row*CELL+crop[1],crop[2],row*CELL+crop[3]))
            image.alpha_composite(card.resize((cw*scale,ch*scale),Image.Resampling.NEAREST),(x,label+row*(ch*scale+gap)))
    return image

def check(atlases):
    for name, (idle, walk) in atlases.items():
        if idle.size != (2 * CELL, ROWS * CELL) or walk.size != (9 * CELL, ROWS * CELL):
            raise ValueError(f"{name}: atlas geometry drift")
        for suffix, expected in (("idle", idle), ("walk", walk)):
            path = RUNTIME / f"{FILES[name]}_{suffix}.png"
            actual = Image.open(path).convert("RGBA")
            if actual.size != expected.size or actual.tobytes() != expected.tobytes():
                raise ValueError(f"{path.name} differs from deterministic rebuild")

    if Image.open(CONTACT).convert("RGBA").tobytes() != contact(atlases).tobytes():
        raise ValueError(f"{CONTACT.name} is out of date")
    print("LPC jobs check passed: six occupations, 128px rig, exact feet and 2 idle + 9 walk cels.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    try:
        atlases = build()
        if not options.check:
            RUNTIME.mkdir(parents=True, exist_ok=True)
            for name, (idle, walk) in atlases.items():
                idle.save(RUNTIME / f"{FILES[name]}_idle.png", optimize=True)
                walk.save(RUNTIME / f"{FILES[name]}_walk.png", optimize=True)
            contact(atlases).save(CONTACT, optimize=True)
        check(atlases)
    except (OSError, ValueError) as error:
        print(f"Job art error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
