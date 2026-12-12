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
    """Draw a compact, direction-specific cap or coif shell."""
    im=blank(); d=ImageDraw.Draw(im)
    if direction=='down':
        # Keep the equipment on the scalp. The old shell extended over the
        # whole face and neck, making the hero read as a floating metal mask.
        if material == 'iron':
            d.polygon([(51,59),(51,53),(54,48),(59,45),(64,44),(69,45),(74,49),(77,54),(77,59),(73,58),(70,56),(64,55),(58,56),(55,59)],fill=INK)
            d.polygon([(53,57),(53,53),(57,49),(60,47),(64,46),(68,47),(72,50),(75,54),(75,57),(71,56),(67,54),(62,54),(57,55)],fill=IRON)
            d.polygon([(55,53),(59,49),(63,47),(67,48),(71,51),(73,54),(68,52),(63,51),(59,52)],fill=IRON_L)
            d.line([(58,50),(62,48),(65,48)],fill=IRON_H)
            # A narrow brow band and a pair of small, independent cheek guards.
            d.line([(53,57),(59,55),(68,55),(75,57)],fill=INK)
            d.line([(54,56),(60,54),(68,54),(74,56)],fill=IRON_H)
            d.polygon([(53,56),(56,56),(57,62),(55,64),(52,61)],fill=INK)
            d.line([(54,57),(55,61)],fill=IRON_L)
            d.polygon([(72,56),(76,57),(76,61),(74,64),(72,61)],fill=INK)
            d.line([(73,57),(74,61)],fill=IRON_L)
            d.point((64,52),fill=GOLD)
            return im
        # A cloth hood has a soft crown and a bound face opening; the opening
        # leaves the original eyes, nose and cheeks fully visible.
        d.polygon([(49,62),(50,54),(53,48),(58,44),(64,42),(71,44),(76,49),(79,56),(79,63),(75,68),(70,70),(58,70),(53,67)],fill=INK)
        d.polygon([(52,61),(52,54),(56,49),(60,46),(64,45),(69,46),(73,50),(76,56),(76,62),(72,66),(68,68),(59,68),(55,65)],fill=LEATHER)
        d.polygon([(54,54),(58,49),(62,47),(66,47),(70,49),(73,53),(68,51),(63,50),(58,51)],fill=LEATHER_L)
        d.line([(57,50),(61,48),(65,48)],fill=LEATHER_H)
        # Face aperture, shaped to the LPC brow and cheek pixels.
        alpha=im.getchannel('A'); cut=ImageDraw.Draw(alpha)
        cut.polygon([(56,57),(60,55),(68,55),(72,58),(72,62),(69,66),(65,67),(59,66),(56,63)],fill=0)
        im.putalpha(alpha)
        d=ImageDraw.Draw(im)
        d.line([(55,57),(60,54),(68,54),(73,57)],fill=LEATHER_H)
        d.line([(56,64),(60,67),(66,68),(70,65)],fill=LEATHER_L)
        # Short side flaps finish at the jaw rather than covering the neck.
        d.line([(53,59),(54,63),(56,65)],fill=LEATHER_D)
        d.line([(75,59),(74,63),(72,65)],fill=LEATHER_D)
        return im
    if direction=='up':
        if material == 'iron':
            d.polygon([(50,61),(51,53),(55,47),(60,44),(64,43),(69,45),(74,49),(78,56),(78,62),(74,61),(70,57),(64,56),(58,57),(54,61)],fill=INK)
            d.polygon([(52,59),(53,53),(57,49),(61,46),(64,45),(68,47),(73,51),(76,57),(76,59),(71,57),(66,55),(61,55),(56,57)],fill=IRON)
            d.polygon([(55,53),(59,49),(63,47),(67,48),(72,52),(73,55),(68,53),(63,52),(59,53)],fill=IRON_L)
            d.line([(58,50),(62,48),(65,48)],fill=IRON_H)
            d.line([(53,59),(59,56),(68,56),(75,60)],fill=INK)
            d.line([(54,58),(60,55),(68,55),(74,59)],fill=IRON_H)
            d.line([(64,48),(64,54)],fill=GOLD)
            d.polygon([(52,58),(55,57),(56,64),(53,66),(51,62)],fill=INK)
            d.polygon([(72,57),(76,59),(77,63),(74,66),(72,63)],fill=INK)
            d.line([(53,59),(54,63)],fill=IRON_L);d.line([(74,60),(75,63)],fill=IRON_L)
            return im
        d.polygon([(49,62),(50,54),(54,48),(59,44),(64,42),(70,44),(76,49),(79,56),(79,64),(75,68),(69,70),(58,69),(53,66)],fill=INK)
        d.polygon([(52,60),(53,54),(57,49),(61,46),(65,45),(69,47),(74,51),(76,57),(76,63),(72,66),(68,68),(59,67),(55,64)],fill=LEATHER)
        d.polygon([(55,53),(59,49),(63,47),(67,48),(72,52),(73,55),(68,53),(63,52),(59,53)],fill=LEATHER_L)
        d.line([(58,50),(62,48),(66,48)],fill=LEATHER_H)
        d.line([(64,48),(64,65)],fill=LEATHER_D)
        d.line([(53,61),(56,63),(56,66)],fill=LEATHER_D);d.line([(75,61),(73,64),(72,66)],fill=LEATHER_D)
        return im
    if direction in ('left','right'):
        # A compact side profile: crown, brow band and one ear/cheek flap.
        # Right-facing cels use the exact mirror of this authored left profile.
        if material == 'iron':
            d.polygon([(50,60),(51,53),(55,47),(60,44),(66,43),(72,46),(76,51),(79,57),(78,62),(74,61),(70,57),(64,55),(58,56),(54,60)],fill=INK)
            d.polygon([(52,58),(53,53),(57,48),(61,46),(66,45),(71,48),(75,53),(77,58),(74,58),(70,55),(64,53),(58,54),(55,58)],fill=IRON)
            d.polygon([(55,53),(59,49),(63,47),(67,47),(72,50),(74,54),(69,52),(64,50),(60,51)],fill=IRON_L)
            d.line([(58,50),(62,48),(66,48)],fill=IRON_H)
            # The brow brim follows the profile eye line. The exposed eye stays clear.
            d.polygon([(53,56),(59,54),(68,54),(74,57),(76,60),(74,61),(70,58),(64,56),(58,57),(54,59)],fill=INK)
            d.line([(54,55),(60,53),(68,53),(73,56)],fill=IRON_H)
            d.polygon([(73,54),(77,56),(79,60),(77,64),(73,66),(71,62)],fill=INK)
            d.line([(74,57),(77,60),(76,62)],fill=IRON_L)
            d.point((63,51),fill=GOLD)
            return im
        d.polygon([(49,62),(50,54),(54,47),(60,43),(66,42),(72,45),(77,51),(80,58),(79,64),(75,68),(69,70),(58,68),(53,65)],fill=INK)
        d.polygon([(52,60),(53,54),(57,49),(62,46),(66,45),(71,48),(75,53),(77,59),(76,63),(72,66),(68,68),(59,66),(55,63)],fill=LEATHER)
        d.polygon([(55,53),(60,48),(64,46),(68,47),(73,51),(75,55),(69,52),(64,50),(59,51)],fill=LEATHER_L)
        d.line([(59,49),(63,47),(67,47)],fill=LEATHER_H)
        # Profile opening exposes eye and cheek while a sewn edge frames them.
        alpha=im.getchannel('A');cut=ImageDraw.Draw(alpha)
        cut.polygon([(56,57),(60,54),(67,54),(72,57),(73,60),(70,64),(66,66),(60,65),(56,62)],fill=0)
        im.putalpha(alpha);d=ImageDraw.Draw(im)
        d.line([(55,57),(60,53),(68,53),(73,56)],fill=LEATHER_H)
        d.line([(56,63),(60,66),(66,67),(70,64)],fill=LEATHER_L)
        d.line([(74,56),(77,59),(76,63),(73,65)],fill=LEATHER_D)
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
    if not rear_tuck:
        # Skull measured from the original LPC eyes is roughly 18px wide.
        # Fit the authored cap/coif to that scale instead of the old 26–30px
        # shell, which read as an oversized mask at native game zoom.
        bbox=local.getbbox(); fx=.78; fy=.86
        fitted=local.crop(bbox).resize((max(1,round((bbox[2]-bbox[0])*fx)),
                                        max(1,round((bbox[3]-bbox[1])*fy))),Image.Resampling.NEAREST)
        compact=blank(); sx,sy=source
        compact.alpha_composite(fitted,(round(sx+(bbox[0]-sx)*fx),round(sy+(bbox[1]-sy)*fy)))
        local=compact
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
    fitted = local.transform((SIZE,SIZE),Image.Transform.AFFINE,
        (co,si,sx-co*tx-si*ty,-si,co,sy+si*tx-co*ty),resample=Image.Resampling.NEAREST)
    # Preserve the original eye pixels exactly. The open helm brow may touch
    # the eyelid at LPC scale, so punch the pupils through after registration.
    alpha = fitted.getchannel('A'); ap = alpha.load()
    for x,y in _eye_pixels(body_cell): ap[x,y] = 0
    fitted.putalpha(alpha)
    bbox=fitted.getbbox()
    if bbox:
        center=((bbox[0]+bbox[2])/2,(bbox[1]+bbox[3])/2)
        drift=((center[0]-target[0])**2+(center[1]-target[1])**2)**0.5
        if drift>8:
            raise ValueError(f'{name} head fit drifted {drift:.1f}px in {action}/{direction}/{frame}')
    return fitted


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
