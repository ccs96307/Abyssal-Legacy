"""Draw the original amber cave slime action sheet as clustered pixel art."""
from pathlib import Path
import json
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[3]
OUT = ROOT / "godot/Assets/Art/CreaturesV3/amber_slime_actions.png"
PREVIEW = ROOT / "release/reviews/20261211-amber-slime/amber_slime_contact.png"
MANIFEST = ROOT / "godot/Assets/Art/CreaturesV3/manifest.json"
CELL = 128
BASE = 96
DIRS = ["north", "west", "east", "south"]
ORDER = ["idle", "walk", "charge", "attack", "recovery", "hit", "death"]
COUNTS = {"idle": 4, "walk": 4, "charge": 4, "attack": 4, "recovery": 4, "hit": 2, "death": 6}

# Deep honey shadow, amber gel, molten gold, and pale mineral glints.
INK=(43,24,23,255); SHADOW=(86,39,22,255); DEEP=(128,57,20,255)
BODY=(183,82,18,255); GOLD=(224,126,25,255); LIGHT=(255,181,53,255)
GLINT=(255,225,133,255); CORE=(255,207,75,255); COREHI=(255,244,174,255)

def poly(d, pts, color): d.polygon(pts, fill=color)

def pose(action, frame, direction):
    im=Image.new("RGBA",(CELL,CELL)); d=ImageDraw.Draw(im)
    # Action silhouettes are explicitly anchored to the same floor line. Width/height
    # changes are bodily deformation, not a moving baseline.
    if action=="attack": sx,sy=((1.08,.78),(1.28,.62),(1.20,.66),(1.08,.73))[frame]
    elif action=="charge": sx,sy=(.82+.14*frame),(.88+.10*frame)
    elif action=="recovery": sx,sy=(1.20-.06*frame),(.68+.07*frame)
    elif action=="death": sx,sy=(1.04+.12*frame),(.98-.09*frame)
    elif action=="hit": sx,sy=((.90,.92),(1.0,.96))[frame]
    elif action=="walk": sx,sy=1.0,(.96 if frame%2==0 else 1.03)
    else:
        # A slow, four-beat gel settling cycle gives idle a visible living pulse
        # while keeping the foot line anchored and avoiding a machine-like scale blink.
        sx,sy=((1.0,.99),(1.02,.97),(.99,1.03),(1.01,1.04))[frame%4]
    cx=64 + ((-2,1,2,-1)[frame%4] if action=="walk" else (-2 if action=="hit" and frame==0 else 2 if action=="hit" else 0))
    w=round(44*sx); h=round(49*sy)
    bottom=BASE
    top=bottom-h
    # A softly asymmetric domed blob with a broad, weighted foot.
    pts=[(cx-w//2+4, bottom-2),(cx-w//2, bottom-8),(cx-w//2+2,top+17),
         (cx-w//2+7,top+7),(cx-8,top),(cx+7,top+1),(cx+w//2-6,top+8),
         (cx+w//2,top+20),(cx+w//2-1,bottom-8),(cx+w//2-6,bottom-2)]
    poly(d,pts,INK)
    inner=[(cx-w//2+3,bottom-5),(cx-w//2+4,top+19),(cx-w//2+9,top+9),
           (cx-8,top+3),(cx+6,top+4),(cx+w//2-8,top+11),
           (cx+w//2-4,top+22),(cx+w//2-5,bottom-6)]
    poly(d,inner,SHADOW)
    # Translucent body planes; the crescent edges and lower pool make it read as gel.
    poly(d,[(cx-16,top+9),(cx-7,top+4),(cx+5,top+5),(cx+12,top+11),
            (cx+8,top+19),(cx-2,top+17),(cx-10,top+23)],DEEP)
    poly(d,[(cx-w//2+5,top+25),(cx-12,top+21),(cx-7,bottom-10),
            (cx-w//2+9,bottom-7)],BODY)
    poly(d,[(cx+3,top+21),(cx+w//2-7,top+27),(cx+w//2-8,bottom-9),
            (cx+6,bottom-8)],GOLD)
    poly(d,[(cx-w//2+7,bottom-10),(cx-8,bottom-6),(cx+8,bottom-8),
            (cx+w//2-8,bottom-11),(cx+w//2-9,bottom-5),(cx-w//2+8,bottom-4)],DEEP)
    # Broken highlight strips, deliberate pixel steps rather than smooth gradients.
    poly(d,[(cx-15,top+14),(cx-12,top+10),(cx-9,top+11),(cx-12,top+18),
            (cx-14,top+27),(cx-17,top+31)],LIGHT)
    d.rectangle((cx-11,top+10,cx-9,top+12),fill=GLINT)
    d.rectangle((cx-18,top+33,cx-17,top+38),fill=GOLD)
    d.rectangle((cx+13,bottom-17,cx+17,bottom-12),fill=LIGHT)
    # Bright mineral heart with angular amber facets; pulses and intensifies while charging.
    core_scale=(.94,1.0,1.08,1.0)[frame%4] if action=="idle" else 1.0
    core_scale += ((frame/3)*.32 if action=="charge" else (max(0,1-frame/3)*.14 if action=="recovery" else 0))
    if action=="attack": core_scale=(.92,.68,.76,.86)[frame]
    if action=="death": core_scale=max(.2,1-frame*.16)
    cw=max(6,round(12*core_scale)); ch=max(8,round(16*core_scale))
    cy=top+round(h*.56)
    if direction=="north": cy-=1
    crystal=[(cx,cy-ch//2),(cx+cw//2,cy-2),(cx+cw//2-1,cy+ch//2-2),(cx-1,cy+ch//2),(cx-cw//2,cy+2)]
    poly(d,crystal,(226,117,22,255) if action!="death" else (124,62,27,255))
    poly(d,[(cx,cy-ch//2+2),(cx+cw//2-2,cy-2),(cx,cy+1),(cx-1,cy+ch//2-3),(cx-cw//2+2,cy+2)],CORE if core_scale>.35 else DEEP)
    d.line((cx-1,cy-ch//2+3,cx-1,cy-1),fill=COREHI if core_scale>.75 else LIGHT,width=1)
    d.point((cx+cw//2-2,cy-2),fill=GLINT if core_scale>1 else LIGHT)
    # Suspended ore chips and bubbles inside the translucent shell.
    for ox,oy,c in [(-12,top+31,GOLD),(12,top+22,GLINT),(-8,bottom-18,LIGHT),(13,bottom-25,BODY)]:
        d.rectangle((cx+ox,oy,cx+ox+2,oy+2),fill=c)
    # Facing and action-specific eyes. North exposes a glossy back and mineral streaks.
    if direction!="north" and action!="death":
        if direction=="south": eyes=[(cx-8,top+23),(cx+8,top+23)]
        elif direction=="west": eyes=[(cx-11,top+24),(cx+1,top+22)]
        else: eyes=[(cx-1,top+22),(cx+11,top+24)]
        eye_color=(39,24,24,255) if action!="hit" else (80,36,25,255)
        for ex,ey in eyes:
            d.rectangle((ex-2,ey-1,ex+2,ey+3),fill=eye_color)
            d.point((ex-1,ey),fill=(255,239,202,255))
            d.point((ex-2,ey-1),fill=GLINT)
        if action=="charge":
            d.line((cx-12,top+19,cx-7,top+17,cx-2,top+19),fill=LIGHT,width=1)
            d.line((cx+2,top+19,cx+7,top+17,cx+12,top+19),fill=LIGHT,width=1)
        elif action=="attack":
            d.line((cx-9,top+30,cx,top+32,cx+9,top+30),fill=INK,width=2)
        elif action=="hit":
            d.line((cx-13,top+17,cx-7,top+19),fill=GLINT,width=1)
            d.line((cx+7,top+19,cx+13,top+17),fill=GLINT,width=1)
    else:
        d.line((cx-12,top+23,cx-4,top+20,cx+5,top+22,cx+12,top+18),fill=GOLD,width=2)
    # Tell: gold light blooms through the body for every charge frame, at max in frame 3.
    if action=="charge":
        amt=frame+1
        for k in range(amt):
            yy=cy-ch//2-2-k*3
            d.point((cx+(k%2)*2-1,yy),fill=COREHI if frame>=2 else LIGHT)
        d.line((cx-10,top+7,cx-6,top+5),fill=LIGHT,width=1)
        d.line((cx+7,top+5,cx+11,top+7),fill=LIGHT,width=1)
    if action=="attack" and frame==1:
        # Impact splash fingers trail from the compressed gel silhouette.
        for q in (-1,1):
            d.line((cx+q*(w//2-2),bottom-8,cx+q*(w//2+4),bottom-12),fill=LIGHT,width=2)
    if action=="death":
        # Melt into an anchored puddle; core collapses with the body.
        d.line((cx-w//2+7,bottom-3,cx+w//2-6,bottom-3),fill=BODY,width=2)
    return im

def main():
    # Blocks are action-major; each direction occupies a row of frames.
    sheet = Image.new("RGBA", (CELL * max(COUNTS.values()), CELL * len(ORDER) * len(DIRS)))
    y = 0
    for action in ORDER:
        for direction in DIRS:
            for frame in range(COUNTS[action]):
                sheet.alpha_composite(pose(action, frame, direction), (frame * CELL, y))
            y += CELL
    OUT.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(OUT)

    contact = Image.new("RGBA", (CELL * len(DIRS), CELL * len(ORDER)))
    for row, action in enumerate(ORDER):
        frame = {"charge": 2, "attack": 1}.get(action, COUNTS[action] - 1)
        for column, direction in enumerate(DIRS):
            contact.alpha_composite(pose(action, frame, direction), (column * CELL, row * CELL))
    PREVIEW.parent.mkdir(parents=True, exist_ok=True)
    contact.save(PREVIEW)

    # Append exactly one asset definition without parsing/reserializing existing manifest entries.
    definition = {
        "id": "amber_slime",
        "name": "Amber Slime",
        "role": "mineral-core cave ambusher",
        "file": OUT.name,
        "cell_px": [CELL, CELL],
        "layout": "128px action-major cels; north, west, east, south; foot line at y=96",
        "texture_pixels_per_unit": 1.5,
        "direction_order": DIRS,
        "actions": {
            "idle": {"frames": COUNTS["idle"], "fps": 5, "loop": True},
            "walk": {"frames": COUNTS["walk"], "fps": 8, "loop": True},
            "charge": {"frames": COUNTS["charge"], "fps": 4.7, "loop": False, "impact_frame": 3},
            "attack": {"frames": COUNTS["attack"], "fps": 6.5, "loop": False, "impact_frame": 1},
            "recovery": {"frames": COUNTS["recovery"], "fps": 8, "loop": False},
            "hit": {"frames": COUNTS["hit"], "fps": 10, "loop": False},
            "death": {"frames": COUNTS["death"], "fps": 7, "loop": False},
        },
        "action_order": ORDER,
        "foot_y": BASE,
        "source_file": Path(__file__).resolve().relative_to(ROOT).as_posix(),
    }
    text = MANIFEST.read_text(encoding="utf-8")
    if '"id": "amber_slime"' in text:
        return
    closing = "\n  ]\n}"
    index = text.rfind(closing)
    if index < 0:
        raise RuntimeError("Manifest closing structure not found")
    entry = "\n".join("    " + line for line in json.dumps(definition, indent=2).splitlines())
    MANIFEST.write_text(text[:index] + ",\n" + entry + text[index:], encoding="utf-8")


if __name__ == "__main__":
    main()
