#!/usr/bin/env python3
"""Shared-contour LPC helmet/coif overlays with a stable skull-local anchor.

Public API: headwear(name, direction, body_cell, info, action, frame=None).
Names are ``cap_iron`` and ``hood_leather``; each result is a transparent 128px
cell. Their outside contours are shared so both items fit the same LPC skull.
"""
from math import pi
from pathlib import Path
from PIL import Image, ImageDraw

SIZE=128
DIRECTIONS=('down','left','right','up')
BASE_HEAD={'down':(64,57),'left':(64,57),'right':(63,57),'up':(64,58)}
# Baseline eyes; pose_measure uses these pixels as its reported head point when present.
POSE_EYE={'down':(63.5,61.0),'left':(62.5,61.0),'right':(64.5,61.0)}
SKIN={(249,213,186),(228,164,124),(204,134,101),(250,236,231),(255,255,255)}
EYES={(87,206,228)}
INK=(39,25,32,255); INK2=(43,28,29,255)
# Shared warm/cool lighting levels, top-left highlight and lower-right shadow.
IRON_D=(77,74,93,255); IRON=(149,128,128,255); IRON_L=(196,181,159,255); IRON_H=(229,230,199,255)
LEATHER_D=(75,43,19,255); LEATHER=(112,67,37,255); LEATHER_L=(117,80,45,255); LEATHER_H=(154,102,59,255)
GOLD=(154,111,55,255)


def blank(): return Image.new('RGBA',(SIZE,SIZE),(0,0,0,0))
def mirror(im): return im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)


def _front_shell(material, direction):
    """Front/profile skull shell. Same silhouette and contour for both materials."""
    dark,mid,light,shine=(IRON_D,IRON,IRON_L,IRON_H) if material=='iron' else (LEATHER_D,LEATHER,LEATHER_L,LEATHER_H)
    im=blank(); d=ImageDraw.Draw(im)
    if direction=='down':
        # One domed shell follows the LPC bald head from crown around the ears and jaw.
        d.polygon([(51,64),(51,57),(52,52),(55,48),(59,45),(64,44),(69,45),(73,48),(76,52),(77,57),(77,64),(74,69),(70,71),(58,71),(54,68)],fill=INK)
        d.polygon([(53,62),(53,56),(54,52),(57,49),(60,47),(64,46),(68,47),(72,49),(74,53),(75,57),(75,63),(72,67),(69,69),(59,69),(56,67)],fill=mid)
        d.polygon([(55,55),(57,51),(61,48),(64,47),(68,48),(71,50),(73,54),(69,52),(64,51),(59,52)],fill=light)
        d.line([(57,51),(61,48),(64,47),(67,48)],fill=shine)
        # Ear cups and jaw edges use the same facets on metal and leather.
        d.polygon([(52,57),(55,56),(56,63),(54,66),(52,63)],fill=dark)
        d.polygon([(73,56),(76,57),(76,63),(74,66),(72,63)],fill=dark)
        d.line([(53,62),(54,64)],fill=light); d.line([(74,64),(75,62)],fill=light)
        if material=='iron':
            # Closed face guard; narrow eye slit, cheek plates, and center ridge.
            d.polygon([(56,56),(72,56),(73,63),(69,68),(59,68),(55,63)],fill=dark)
            d.polygon([(57,58),(71,58),(70,63),(68,66),(60,66),(57,63)],fill=IRON_D)
            d.line([(59,59),(69,59)],fill=INK)
            d.line([(60,60),(68,60)],fill=IRON_H)
            d.line([(64,58),(64,66)],fill=IRON)
            d.polygon([(56,60),(59,61),(60,64),(58,66),(56,64)],fill=IRON)
            d.polygon([(57,62),(59,62),(59,64),(57,64)],fill=IRON_L)
            d.polygon([(68,61),(72,60),(71,64),(69,66),(67,64)],fill=IRON_D)
            d.line([(58,67),(69,67)],fill=INK)
            d.line([(59,66),(68,66)],fill=IRON)
            d.point((64,63),fill=GOLD)
        else:
            # Coif leaves a tight oval window: eyes and upper cheeks remain visible.
            d.polygon([(56,56),(72,56),(73,62),(70,67),(67,69),(60,69),(56,66),(54,62)],fill=dark)
            d.polygon([(58,57),(70,57),(71,61),(69,65),(66,67),(61,67),(58,65),(56,61)],fill=(0,0,0,0))
            # Draw transparent opening by punching it out from the image mask below.
            # A warm cloth binding around the opening keeps the face aperture narrow.
            d.line([(56,60),(58,58),(70,58),(72,60)],fill=light)
            d.line([(57,64),(60,67),(67,67),(70,64)],fill=LEATHER_L)
            d.line([(55,54),(60,52),(68,52),(74,55)],fill=LEATHER_H)
            # Rebuild alpha of the face opening so the original LPC skin/eyes show through.
            alpha=im.getchannel('A'); cut=ImageDraw.Draw(alpha); cut.polygon([(58,59),(70,59),(70,62),(68,65),(66,66),(61,66),(58,64),(57,61)],fill=0); im.putalpha(alpha)
    elif direction=='up':
        d.polygon([(50,63),(51,55),(54,50),(58,46),(64,44),(70,46),(74,50),(77,56),(78,63),(76,68),(71,72),(57,72),(52,68)],fill=INK)
        d.polygon([(52,62),(53,56),(56,51),(60,48),(64,47),(69,48),(73,52),(75,57),(76,63),(73,67),(69,70),(58,70),(54,67)],fill=mid)
        d.polygon([(55,56),(57,52),(61,49),(64,48),(69,49),(72,52),(74,57),(70,55),(67,53),(60,53)],fill=light)
        d.line([(57,52),(61,49),(64,48),(68,49)],fill=shine)
        # Back seam and neck overlap are integrated into the same outline.
        d.line([(64,50),(64,68)],fill=GOLD if material=='iron' else LEATHER_D)
        d.polygon([(53,60),(56,59),(57,66),(54,68),(52,65)],fill=dark)
        d.polygon([(72,59),(76,60),(76,65),(73,68),(71,66)],fill=dark)
        d.polygon([(57,66),(60,69),(68,69),(72,66),(70,71),(58,71),(55,69)],fill=dark)
        if material=='iron':
            d.polygon([(56,56),(72,56),(73,64),(69,68),(59,68),(55,64)],fill=IRON_D)
            d.line([(58,58),(70,58)],fill=IRON_L); d.line([(64,57),(64,67)],fill=GOLD)
            d.polygon([(56,61),(60,60),(62,64),(59,67),(56,65)],fill=IRON)
            d.polygon([(68,60),(73,61),(72,65),(69,67),(66,64)],fill=IRON_D)
            d.line([(59,68),(69,68)],fill=INK)
        else:
            d.line([(57,58),(61,57),(68,57),(72,59)],fill=LEATHER_L)
            d.line([(58,65),(61,67),(68,67),(71,65)],fill=LEATHER_H)
            d.point((58,62),fill=LEATHER_H); d.point((70,62),fill=LEATHER_H)
    else: # side profiles
        # Direction is left-facing here; right uses exact mirror.
        d.polygon([(52,64),(52,57),(53,52),(56,48),(60,45),(66,44),(71,46),(75,50),(77,55),(78,61),(76,66),(72,70),(59,71),(54,68)],fill=INK)
        d.polygon([(54,62),(54,56),(56,52),(59,48),(63,47),(67,47),(72,50),(74,54),(76,59),(75,63),(72,67),(69,69),(59,69),(56,66)],fill=mid)
        d.polygon([(56,55),(58,51),(62,48),(66,47),(70,49),(73,52),(74,56),(70,53),(66,51),(61,52)],fill=light)
        d.line([(58,51),(62,48),(66,47),(69,48)],fill=shine)
        # Brow/ear guards stop before the eye position, then join the cheek guard.
        d.polygon([(72,53),(76,54),(78,59),(77,64),(73,67),(70,63)],fill=dark)
        d.polygon([(53,57),(56,56),(57,63),(55,66),(52,63)],fill=dark)
        d.line([(54,62),(55,64)],fill=light)
        if material=='iron':
            # Closed profile faceplate with a small eye slit at the original LPC eye.
            d.polygon([(55,56),(70,55),(74,59),(73,64),(69,68),(59,68),(55,64)],fill=dark)
            d.polygon([(56,58),(68,57),(71,60),(70,64),(67,66),(60,66),(56,63)],fill=IRON_D)
            d.line([(56,59),(62,58)],fill=INK); d.line([(57,60),(62,59)],fill=IRON_H)
            d.line([(64,58),(64,65)],fill=IRON)
            d.polygon([(56,60),(60,60),(61,63),(59,66),(56,64)],fill=IRON)
            d.line([(57,62),(59,62)],fill=IRON_L)
            d.polygon([(65,60),(70,59),(69,64),(66,66),(64,63)],fill=IRON_D)
            d.line([(58,67),(69,67)],fill=INK)
            d.line([(59,66),(68,66)],fill=IRON)
        else:
            d.polygon([(55,56),(70,55),(74,59),(73,64),(69,68),(59,68),(55,64)],fill=dark)
            d.polygon([(56,58),(67,57),(70,60),(69,63),(66,66),(60,66),(57,63)],fill=(0,0,0,0))
            d.line([(56,59),(59,57),(68,57),(72,59)],fill=light)
            d.line([(57,64),(60,67),(66,67),(70,64)],fill=LEATHER_L)
            d.point((57,62),fill=LEATHER_H); d.point((69,62),fill=LEATHER_H)
            alpha=im.getchannel('A'); cut=ImageDraw.Draw(alpha); cut.polygon([(57,59),(66,58),(68,60),(68,62),(65,65),(60,65),(57,63)],fill=0); im.putalpha(alpha)
    return im


def _shell(name,direction):
    material='iron' if name=='cap_iron' else 'leather'
    if direction=='right': return mirror(_front_shell(material,'left'))
    return _front_shell(material,direction)


def _eye_pixels(body_cell):
    return [(x,y) for y in range(SIZE) for x in range(SIZE)
            if (lambda q:q[3]>0 and q[:3] in EYES)(body_cell.getpixel((x,y)))]


def _head_target(direction,body_cell,info,action,frame):
    # Pose metadata reports eye centroids when LPC eye pixels exist, otherwise
    # the head-skin component center. Convert only the eye case to scalp center.
    eyes=_eye_pixels(body_cell)
    if eyes and direction in POSE_EYE:
        hx,hy=info.get('head',BASE_HEAD[direction])
        hx+=BASE_HEAD[direction][0]-POSE_EYE[direction][0]
        hy+=BASE_HEAD[direction][1]-POSE_EYE[direction][1]
        return hx,hy
    if action=='dodge' and frame==5:
        # All four frame-5 poses have no visible eye pixels: use the rear skull
        # shell. The up row's largest skin island is an arm, so use its skull
        # oval below the belt instead of the detector's center.
        return {'down':(62.8,85.3),'left':(54.9,84.3),'right':(71.0,84.1),'up':(62.3,89.4)}[direction]
    return info.get('head',BASE_HEAD[direction])


def headwear(name,direction,body_cell,info,action,frame=None):
    """Return headwear overlay fitted to the native head in this exact cel.

    The iron helm is closed with a narrow dark eye slit. The leather coif shares
    the identical outside contour but keeps a narrow transparent face opening.
    ``frame`` is the zero-based action cel; it selects the known inverted rear
    roll pose without using the torso axis as a proxy for head orientation.
    """
    if name not in ('cap_iron','hood_leather'): raise ValueError(f'unsupported headwear: {name}')
    if direction not in DIRECTIONS: raise ValueError(f'unknown direction: {direction}')
    rear_tuck=action=='dodge' and frame==5
    local=_shell(name,'up' if rear_tuck else direction)
    source=BASE_HEAD['up'] if rear_tuck else BASE_HEAD[direction]
    target=_head_target(direction,body_cell,info,action,frame)
    theta=pi if rear_tuck else 0.0
    if rear_tuck:
        # Rear skull is foreshortened in this inverted pose. Flatten shell
        # vertically while preserving width and pixel clusters.
        bbox=local.getbbox(); fx=.78; fy=.48
        scaled=local.crop(bbox).resize((max(1,round((bbox[2]-bbox[0])*fx)),max(1,round((bbox[3]-bbox[1])*fy))),Image.Resampling.NEAREST)
        compact=Image.new('RGBA',(SIZE,SIZE),(0,0,0,0))
        compact.alpha_composite(scaled,(round(source[0]+(bbox[0]-source[0])*fx),round(source[1]+(bbox[1]-source[1])*fy)))
        local=compact
    co,si=1,0
    if theta:
        co,si=-1,0
    sx,sy=source; tx,ty=target
    # Inverse nearest-neighbor map rotates the authored skull contour around the anchor.
    return local.transform((SIZE,SIZE),Image.Transform.AFFINE,
        (co,si,sx-co*tx-si*ty,-si,co,sy+si*tx-co*ty),resample=Image.Resampling.NEAREST)


def contact_sheet():
    """Review the shared helmet/coif against all four facings and all roll cels."""
    import sys
    sys.path.insert(0,str(Path(__file__).parent))
    import pack_hero_gear as pack
    base=Path(__file__).resolve().parents[2]/'godot/Assets/Art/SwordReference'
    idle=Image.open(base/'lpc_idle.png').convert('RGBA'); roll=Image.open(base/'lpc_roll.png').convert('RGBA')
    scale=3; crop=(38,34,90,103); cw=(crop[2]-crop[0])*scale; ch=(crop[3]-crop[1])*scale
    pad=8; header=18; cols=12; rows=4
    out=Image.new('RGBA',(pad+cols*(2*cw+pad),pad+rows*(ch+header+pad)),(34,36,42,255)); draw=ImageDraw.Draw(out)
    for row,direction in enumerate(pack.DIRECTIONS):
        for frame in range(12):
            body=pack.source_cell(roll,frame,row); info=pack.pose_measure(body,direction,'dodge')
            for side,name in enumerate(('cap_iron','hood_leather')):
                over=headwear(name,direction,body,info,'dodge',frame=frame)
                composite=body.copy();composite.alpha_composite(over)
                x=pad+frame*(2*cw+pad)+side*cw;y=pad+row*(ch+header+pad)
                draw.text((x,y),f'{direction} {frame} · {"IRON" if side==0 else "COIF"}',fill=(232,224,208,255))
                composite=composite.crop(crop).resize((cw,ch),Image.Resampling.NEAREST)
                out.alpha_composite(composite,(x,y+header))
    # Append a compact four-facing idle check beneath roll rows.
    for row,direction in enumerate(pack.DIRECTIONS):
        body=pack.source_cell(idle,0,row); info=pack.pose_measure(body,direction,'idle')
        # Reserved as a separate adjacent file to keep all-roll QA legible.
    return out


def idle_contact():
    import sys
    sys.path.insert(0,str(Path(__file__).parent))
    import pack_hero_gear as pack
    base=Path(__file__).resolve().parents[2]/'godot/Assets/Art/SwordReference'
    idle=Image.open(base/'lpc_idle.png').convert('RGBA'); scale=6; crop=(38,34,90,103);cw=52*scale;ch=69*scale;pad=12
    out=Image.new('RGBA',(pad+2*(cw+pad),pad+4*(ch+28+pad)),(34,36,42,255));draw=ImageDraw.Draw(out)
    for row,direction in enumerate(pack.DIRECTIONS):
        body=pack.source_cell(idle,0,row);info=pack.pose_measure(body,direction,'idle')
        for side,name in enumerate(('cap_iron','hood_leather')):
            o=headwear(name,direction,body,info,'idle'); c=body.copy();c.alpha_composite(o)
            x=pad+side*(cw+pad);y=pad+row*(ch+28+pad);draw.text((x,y),f'{direction} · {name}',fill=(232,224,208,255))
            out.alpha_composite(c.crop(crop).resize((cw,ch),Image.Resampling.NEAREST),(x,y+28))
    return out


if __name__=='__main__':
    target=Path(__file__).parent/'preview';target.mkdir(parents=True,exist_ok=True)
    contact_sheet().save(target/'wardrobe_head_contact.png')
    idle_contact().save(target/'wardrobe_head_idle_contact.png')
    print(target/'wardrobe_head_contact.png')
    print(target/'wardrobe_head_idle_contact.png')
