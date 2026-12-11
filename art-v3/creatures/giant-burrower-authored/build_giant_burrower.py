#!/usr/bin/env python3
"""Deterministic, authored-action Giant Burrower atlas builder.

The four directional anatomy keys are versioned beside this builder. The runtime
atlas derives crisp hard-alpha keys, then adds restrained pose motion and soil FX.
"""
from __future__ import annotations

import hashlib
import json
from collections import deque
from pathlib import Path

from PIL import Image, ImageDraw, ImageEnhance

ROOT = Path(__file__).resolve().parents[3]
SOURCE = Path(__file__).resolve().parent / "source/giant_burrower_generated_keys.png"
OUT = ROOT / "godot/Assets/Art/CreaturesV3/giant_burrower_actions.png"
MANIFEST = ROOT / "godot/Assets/Art/CreaturesV3/manifest.json"
CELL, FOOT_Y = 192, 142
DIRECTIONS = ("north", "west", "east", "south")
ORDER = ("idle", "walk", "charge", "attack", "recovery", "hit", "death")
SPECS = {
    "idle": (4, 5, True), "walk": (6, 10, True), "charge": (6, 12, False),
    "attack": (5, 19, False), "recovery": (5, 9, False), "hit": (3, 14, False),
    "death": (7, 9, False),
}
INK = (33, 30, 42, 255)
DARK_SOIL = (84, 61, 48, 255)
LIT_SOIL = (151, 109, 70, 255)


def find_main_component(tile: Image.Image) -> Image.Image:
    """Keep only the opaque connected monster, dropping detached generation debris."""
    tile = tile.convert("RGBA")
    w, h = tile.size
    raw = tile.getchannel("A").tobytes()
    # Seed from the nearest opaque pixel to the tile center.
    cx, cy = w // 2, h // 2
    candidates = []
    for radius in range(0, 65):
        for y in range(max(0, cy-radius), min(h, cy+radius+1)):
            for x in range(max(0, cx-radius), min(w, cx+radius+1)):
                if raw[y*w+x] >= 220 and max(abs(x-cx), abs(y-cy)) == radius:
                    candidates.append((x,y))
        if candidates:
            break
    if not candidates:
        raise RuntimeError("No creature found near sprite cell center")
    sx, sy = min(candidates, key=lambda p:(p[0]-cx)**2+(p[1]-cy)**2)
    seen = bytearray(w*h)
    q = deque([(sx,sy)])
    seen[sy*w+sx] = 1
    minx=maxx=sx; miny=maxy=sy
    points=[]
    while q:
        x,y=q.popleft(); points.append((x,y))
        minx=min(minx,x);maxx=max(maxx,x);miny=min(miny,y);maxy=max(maxy,y)
        for yy in range(max(0,y-1), min(h,y+2)):
            start=yy*w
            for xx in range(max(0,x-1), min(w,x+2)):
                idx=start+xx
                if not seen[idx] and raw[idx] >= 220:
                    seen[idx]=1; q.append((xx,yy))
    if len(points) < 800:
        raise RuntimeError(f"Sprite key component too small ({len(points)} px)")
    # Hard alpha rejects antialiased red/green fringe around the silhouette.
    src = tile.load()
    clean = Image.new("RGBA", (w,h), (0,0,0,0)); dst=clean.load()
    for x,y in points:
        r,g,b,_=src[x,y]
        dst[x,y]=(r,g,b,255)
    # Small padding is preserved around the ink outline.
    return clean.crop((max(0,minx-3),max(0,miny-3),min(w,maxx+4),min(h,maxy+4)))


def load_keys() -> dict[tuple[str,int],Image.Image]:
    src=Image.open(SOURCE).convert("RGBA")
    keys={}
    for r,direction in enumerate(DIRECTIONS):
        for c in range(4):
            x0=round(c*src.width/4);x1=round((c+1)*src.width/4)
            y0=round(r*src.height/4);y1=round((r+1)*src.height/4)
            sprite=find_main_component(src.crop((x0,y0,x1,y1)))
            # Bring all poses to a stable player-relative footprint. Compact the
            # upswing slightly in width; preserve its taller read and every key's pitch.
            maxw,maxh=(128,116)
            scale=min(maxw/sprite.width,maxh/sprite.height)
            size=(max(1,round(sprite.width*scale)),max(1,round(sprite.height*scale)))
            sprite=sprite.resize(size,Image.Resampling.NEAREST)
            # Normalize the generated painterly key into discrete pixel clusters.
            # MEDIANCUT is deterministic and keeps the warm bevels / violet shell.
            rgb=sprite.convert("RGB").quantize(colors=40,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE).convert("RGB")
            rgb.putalpha(sprite.getchannel("A"))
            key=Image.new("RGBA",(CELL,CELL),(0,0,0,0))
            px=(CELL-size[0])//2
            py=FOOT_Y-size[1]
            key.alpha_composite(rgb,(px,py))
            keys[(direction,c)]=key
    return keys


def transform(im: Image.Image, *, dx=0, dy=0, sx=1.0, sy=1.0) -> Image.Image:
    # Pixel-locked nearest-neighbor transform around the planted foot anchor.
    tx = CELL/2 + dx - (CELL/2)/sx
    ty = FOOT_Y + dy - FOOT_Y/sy
    return im.transform(im.size,Image.Transform.AFFINE,(1/sx,0,tx,0,1/sy,ty),resample=Image.Resampling.NEAREST)


def dust(direction: str, frame: int, *, high=False) -> Image.Image:
    im=Image.new("RGBA",(CELL,CELL),(0,0,0,0));d=ImageDraw.Draw(im)
    # Directional asymmetric clods; these are eruption residue, not a generic aura.
    cx=CELL//2; y=FOOT_Y-2
    spread=(26,34,43,48)[min(frame,3)]
    if direction in ("west","east"):
        for i in range(5):
            x=cx+(-1 if i%2 else 1)*(spread-i*4)
            yy=y-8+(i%3)*3
            r=4+(i%2)*2
            d.ellipse((x-r,yy-r,x+r,yy+r),fill=DARK_SOIL,outline=INK,width=1)
            d.point((x-1,yy-2),fill=LIT_SOIL)
        d.line([(cx-38,y),(cx-18,y-8),(cx,y-1),(cx+18,y-9),(cx+39,y-2)],fill=LIT_SOIL,width=4)
    else:
        for i in range(6):
            x=cx+(-1 if i%2 else 1)*(spread-i*5)
            yy=y-5-(i%3)*4
            r=4+(i%3)
            d.ellipse((x-r,yy-r,x+r,yy+r),fill=DARK_SOIL,outline=INK,width=1)
            d.point((x-1,yy-2),fill=LIT_SOIL)
        d.line([(cx-42,y),(cx-22,y-10),(cx-8,y-2),(cx+9,y-9),(cx+25,y-2),(cx+42,y-7)],fill=LIT_SOIL,width=4)
    if high:
        d.polygon([(cx-3,y-5),(cx,y-14),(cx+5,y-7)],fill=LIT_SOIL,outline=INK)
    return im


def draw_pose(keys, action: str, direction: str, frame: int) -> Image.Image:
    base=keys[(direction,0)]
    coil=keys[(direction,1)]
    rise=keys[(direction,2)]
    corpse=keys[(direction,3)]
    # Motion shifts track along the body's local axis, never distort the pixel silhouette.
    side = -1 if direction=="west" else 1
    if direction in ("north","south"):
        axis=lambda amount:(0,amount)
    else:
        axis=lambda amount:(side*amount,0)
    if action=="idle":
        return transform(base,dy=(0,-1,0,1)[frame])
    if action=="walk":
        # Body undulates as the rear segments push forward, with a visible low
        # squash/stretch beat rather than a humanoid bob or a static glide.
        shifts=(0,4,2,-1,-4,-2)[frame]
        squeeze=(1.0,.96,1.03,1.0,.96,1.03)[frame]
        out=transform(base,dx=axis(shifts)[0],dy=axis(shifts)[1],
                      sx=squeeze if direction in ("north","south") else 1.0,
                      sy=1.0 if direction in ("north","south") else squeeze)
        return out
    if action=="charge":
        if frame==0: return transform(base,dy=1)
        if frame==1: return transform(base,dy=3,sy=.95)
        return transform(coil,dy=(8,5,3,2,4)[frame-1],sx=(1.05,1.08,1.08,1.05,1.02)[frame-1],sy=(.90,.86,.84,.85,.91)[frame-1])
    if action=="attack":
        if frame==0: return transform(coil,dy=5,sx=1.04,sy=.86)
        if frame==1: return transform(coil,dy=15,sx=1.07,sy=.58)
        if frame==2:
            out=dust(direction,frame,high=True)
            # Last raised crest plate drops beneath the surface.
            d=ImageDraw.Draw(out);cx=CELL//2
            d.polygon([(cx-12,FOOT_Y-4),(cx-4,FOOT_Y-17),(cx+10,FOOT_Y-12),(cx+16,FOOT_Y-2)],fill=(79,61,71,255),outline=INK)
            return out
        return dust(direction,frame)
    if action=="recovery":
        if frame==0: return Image.alpha_composite(dust(direction,0,high=True),transform(rise,dy=17,sy=.78))
        if frame==1: return Image.alpha_composite(dust(direction,1,high=True),transform(rise,dy=7,sy=.91))
        if frame==2: return transform(rise,dy=-2)
        if frame==3: return transform(rise,dy=2,sy=.98)
        return transform(coil,dy=4,sx=.98)
    if action=="hit":
        dx=(-4,3,-1)[frame]
        return transform(base,dx=axis(dx)[0],dy=(1,0,2)[frame])
    if action=="death":
        if frame==0: return transform(base,dy=1)
        if frame==1: return transform(coil,dy=5,sy=.90)
        if frame==2: return transform(corpse,dy=3)
        if frame==3: return transform(corpse,dy=5,sx=1.03,sy=.96)
        if frame==4: return transform(corpse,dy=7,sx=1.05,sy=.92)
        if frame==5: return transform(corpse,dy=9,sx=1.06,sy=.90)
        # Final frame is a slumped dark shell. Preserve shape, mute the highlights.
        out=transform(corpse,dy=9,sx=1.06,sy=.90)
        rgb=ImageEnhance.Brightness(out.convert("RGB")).enhance(.62)
        rgb.putalpha(out.getchannel("A"))
        return rgb
    raise KeyError(action)


def build():
    keys=load_keys(); max_frames=max(v[0] for v in SPECS.values())
    atlas=Image.new("RGBA",(max_frames*CELL,len(ORDER)*len(DIRECTIONS)*CELL),(0,0,0,0))
    row=0
    for action in ORDER:
        count=SPECS[action][0]
        for direction in DIRECTIONS:
            for frame in range(count):
                cel=draw_pose(keys,action,direction,frame)
                bbox=cel.getchannel("A").getbbox()
                if bbox and (bbox[0]<5 or bbox[1]<5 or bbox[2]>CELL-5 or bbox[3]>CELL-5):
                    raise RuntimeError(f"clipped {action}/{direction}/{frame}: {bbox}")
                atlas.alpha_composite(cel,(frame*CELL,row*CELL))
            row+=1
    OUT.parent.mkdir(parents=True,exist_ok=True);atlas.save(OUT,optimize=True)
    digest=hashlib.sha256(OUT.read_bytes()).hexdigest()
    m=json.loads(MANIFEST.read_text())
    m["assets"]=[x for x in m["assets"] if x.get("id")!="giant_burrower"]
    actions={name:{"frames":n,"fps":fps,"loop":loop} for name,(n,fps,loop) in SPECS.items()}
    actions["attack"]["impact_frame"]=0
    actions["charge"]["impact_frame"]=4
    m["assets"].append({
        "id":"giant_burrower","name":"穴居巨蟲","role":"coiling ambush predator",
        "file":OUT.name,"cell_px":[CELL,CELL],
        "layout":"192px action-major cels; north, west, east, south; foot line at y=142",
        "actions":actions,"action_order":list(ORDER),"foot_y":FOOT_Y,
        "texture_pixels_per_unit":2.4,
        "source_file":"art-v3/creatures/giant-burrower-authored/build_giant_burrower.py",
        "sha256":digest,"size_bytes":OUT.stat().st_size})
    MANIFEST.write_text(json.dumps(m,ensure_ascii=False,indent=2)+"\n")
    print(json.dumps({"size":atlas.size,"sha256":digest,"bytes":OUT.stat().st_size}))


if __name__=="__main__": build()
