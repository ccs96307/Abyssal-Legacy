#!/usr/bin/env python3
"""Build original RPG Maker MV/MZ single-character charset and action charset.

The RPG Maker `$` single-character template is 3 patterns by 4 direction rows,
normally 48x48 cells. Direction order is down, left, right, up.
"""
from pathlib import Path
from PIL import Image, ImageDraw
import hashlib, json

ROOT = Path(__file__).resolve().parent
OUT = ROOT
RUNTIME = ROOT.parents[2] / "godot" / "Assets" / "Art" / "CharactersRpgMaker"
PREVIEW = ROOT / "preview"
W = H = 48
DIRECTIONS = ["down", "left", "right", "up"]

PAL = {
    "outline": "#11141d", "outline2": "#1c202b", "shadow": "#293343",
    "hair": "#273d91", "hair_hi": "#5c7bdf", "hair_lit": "#8bb1ff",
    "skin": "#d89b78", "skin_hi": "#f3c59c", "skin_shade": "#a96455",
    "cape": "#982c54", "cape_hi": "#df405f", "cape_light": "#ff7180",
    "cape_dark": "#5e2548", "cloth": "#148b91", "cloth_hi": "#4cdbcb",
    "armor": "#4a5360", "armor_hi": "#8996a0", "armor_lit": "#d0d2c6",
    "leather": "#624239", "leather_hi": "#a66c49", "gold": "#e9b94f",
    "gold_hi": "#fff0a3", "steel": "#9caec3", "steel_hi": "#ebf6f5",
    "steel_dark": "#53647a", "boot": "#332d38",
}

def col(k): return PAL.get(k, k)

class Canvas:
    def __init__(self, im): self.im=im; self.d=ImageDraw.Draw(im)
    def px(self,x,y,c): self.d.point((x,y),fill=col(c))
    def rect(self,box,c): self.d.rectangle(box,fill=col(c))
    def poly(self,pts,c): self.d.polygon(pts,fill=col(c))
    def line(self,pts,c,w=1): self.d.line(pts,fill=col(c),width=w)
    def ellipse(self,box,c): self.d.ellipse(box,fill=col(c))

def sword(c, direction, frame, xoff=0, yoff=0):
    """Three stable weapon poses; change arm orientation, keep sword geometry rigid."""
    # hilt and tip are intentionally distinct, with a fixed broad blade silhouette.
    poses = {
        "down": [((32,30),(40,24)), ((32,30),(40,17)), ((32,30),(38,21))],
        "up":   [((31,25),(37,19)), ((31,25),(38,12)), ((31,25),(37,17))],
        "left": [((19,28),(11,22)), ((19,28),(8,18)),  ((19,28),(12,20))],
        "right":[((29,28),(37,22)), ((29,28),(40,18)), ((29,28),(36,20))],
    }
    (hx,hy),(tx,ty)=poses[direction][frame]
    # Handle, guard, pommel.
    c.line([(hx,hy),(hx-1,hy+5)],"leather",3)
    c.line([(hx-2,hy+1),(hx+2,hy+1)],"gold",2)
    c.px(hx-1,hy+5,"gold_hi")
    # Fixed construction: dark edge, steel center and white bevel along direction.
    c.line([(hx,hy),(tx,ty)],"outline",6)
    c.line([(hx,hy),(tx,ty)],"steel_dark",4)
    c.line([(hx,hy-1),(tx,ty-1)],"steel",2)
    c.line([(hx+1,hy-1),(tx+1,ty-1)],"steel_hi",1)
    c.px(tx,ty,"steel_hi")

def body_frame(direction, pattern, attack=False):
    im=Image.new("RGBA",(W,H),(0,0,0,0)); c=Canvas(im)
    # Three RPG Maker patterns: standing step, left step, right step. Attack sheet uses windup/swing/recover.
    sway = [0,-1,1][pattern]
    bob = [0,1,1][pattern] if not attack else [0,-1,0][pattern]
    cx=24; y=bob
    # Short contact shadow; boots grounded at the bottom edge of the cell.
    c.ellipse((12,43,35,47),"outline2")
    step=[0,-2,2][pattern] if not attack else [0,-1,0][pattern]
    # Back foot / legs with two-head proportions (head ~21px, body ~18px).
    c.poly([(16+step,34+y),(22+step,34+y),(21+step,40),(14+step,42),(12+step,39)],"shadow")
    c.poly([(26-step,34+y),(32-step,34+y),(34-step,39),(30-step,42),(25-step,40)],"leather")
    c.rect((12+step,40,20+step,44),"boot"); c.rect((25-step,40,34-step,44),"boot")
    c.rect((13+step,40,18+step,41),"leather_hi"); c.rect((27-step,40,32-step,41),"gold")
    # Magenta mantle frames the small armored torso and remains readable from every side.
    cape_drift = -sway if direction=="left" else (sway if direction=="right" else 0)
    x=cape_drift
    c.poly([(10+x,20+y),(15+x,17+y),(20+x,19+y),(25+x,17+y),(34+x,20+y),
            (37+x,28+y),(35+x,36+y),(30+x,38+y),(25+x,35+y),(21+x,39+y),
            (15+x,36+y),(11+x,31+y)],"cape_dark")
    c.poly([(12+x,21+y),(17+x,19+y),(21+x,21+y),(24+x,27+y),(21+x,34+y),
            (16+x,36+y),(12+x,32+y)],"cape")
    c.poly([(28+x,20+y),(33+x,21+y),(35+x,27+y),(33+x,32+y),(29+x,35+y),
            (25+x,31+y),(27+x,25+y)],"cape_hi")
    c.line([(13+x,26+y),(14+x,31+y),(18+x,34+y)],"cape_light",2)
    c.line([(29+x,24+y),(32+x,27+y),(31+x,31+y)],"cape_light",1)
    # Chest and belt panels. Side profiles compress the torso toward the leading side.
    if direction in ("left","right"):
        torso_x = 17 if direction=="left" else 20
        c.poly([(torso_x,21+y),(torso_x+7,20+y),(torso_x+10,24+y),
                (torso_x+9,33+y),(torso_x+3,35+y),(torso_x,30+y)],"armor")
        c.poly([(torso_x+2,22+y),(torso_x+7,22+y),(torso_x+8,27+y),
                (torso_x+5,30+y),(torso_x+2,28+y)],"armor_hi")
        c.rect((torso_x+1,30+y,torso_x+8,32+y),"leather")
        c.rect((torso_x+4,30+y,torso_x+6,33+y),"gold")
        c.rect((torso_x+1,23+y,torso_x+2,26+y),"steel_hi")
    else:
        c.poly([(15,21+y),(20,19+y),(28,20+y),(32,24+y),(31,33+y),
                (27,36+y),(18,35+y),(14,31+y)],"armor")
        c.poly([(17,22+y),(21,21+y),(27,22+y),(29,27+y),(26,30+y),
                (19,30+y),(16,27+y)],"armor_hi")
        c.line([(18,23+y),(21,28+y),(27,31+y)],"armor_lit",2)
        c.rect((15,31+y,31,33+y),"leather")
        c.rect((22,30+y,26,34+y),"gold")
        c.rect((23,31+y,24,32+y),"gold_hi")
    # Teal sash and gold lantern jewel form stable identification marks.
    c.poly([(27,25+y),(31,27+y),(30,32+y),(27,34+y),(25,31+y)],"cloth")
    c.line([(27,27+y),(29,29+y),(28,32+y)],"cloth_hi",1)
    c.rect((28,30+y,31,34+y),"gold"); c.rect((29,31+y,30,33+y),"cloth_hi")
    # Direction-specific head and hair. Profiles are authored independently, never flipped.
    hy=4+y
    if direction=="down":
        c.poly([(12,hy+7),(15,hy+2),(21,hy),(29,hy+1),(34,hy+5),(35,hy+13),
                (32,hy+19),(27,hy+22),(18,hy+21),(13,hy+17),(11,hy+12)],"outline")
        c.poly([(14,hy+6),(18,hy+2),(26,hy+2),(32,hy+5),(33,hy+12),
                (31,hy+17),(27,hy+20),(19,hy+20),(15,hy+16)],"skin")
        c.poly([(12,hy+10),(13,hy+4),(18,hy+1),(26,hy),(33,hy+4),(35,hy+9),
                (30,hy+8),(27,hy+6),(22,hy+9),(18,hy+7),(16,hy+11)],"hair")
        c.line([(15,hy+5),(19,hy+2),(25,hy+2)],"hair_hi",2)
        c.line([(16,hy+6),(20,hy+5)],"hair_lit",1)
        # Two independently placed eyes, nose and scar to keep facial landmarks stable.
        c.rect((19,hy+11,20,hy+12),"outline"); c.rect((27,hy+11,28,hy+12),"outline")
        c.px(20,hy+11,"steel_hi"); c.px(28,hy+11,"steel_hi")
        c.px(24,hy+14,"skin_shade"); c.line([(22,hy+17),(25,hy+17)],"skin_shade")
        c.rect((31,hy+7,33,hy+9),"gold")
    elif direction=="up":
        c.poly([(12,hy+7),(16,hy+2),(25,hy),(32,hy+3),(35,hy+9),(34,hy+17),
                (29,hy+21),(18,hy+20),(13,hy+16)],"outline")
        c.poly([(14,hy+7),(17,hy+3),(25,hy+2),(31,hy+5),(33,hy+10),
                (30,hy+16),(27,hy+19),(18,hy+18),(14,hy+14)],"hair")
        c.poly([(16,hy+11),(18,hy+7),(25,hy+8),(30,hy+11),(29,hy+16),
                (25,hy+19),(19,hy+17)],"hair_hi")
        c.line([(17,hy+8),(21,hy+5),(27,hy+6)],"hair_lit",2)
        # Hood clasp and back braids, no exposed face on the up row.
        c.rect((20,hy+16,27,hy+18),"cape_dark")
        c.rect((23,hy+17,25,hy+18),"gold")
        c.line([(14,hy+10),(12,hy+16),(15,hy+18)],"hair")
        c.line([(32,hy+10),(35,hy+15),(32,hy+18)],"hair")
    elif direction=="left":
        c.poly([(14,hy+8),(18,hy+2),(26,hy),(32,hy+4),(33,hy+11),
                (31,hy+18),(26,hy+21),(18,hy+19),(14,hy+14)],"outline")
        c.poly([(16,hy+8),(20,hy+3),(27,hy+3),(31,hy+7),(31,hy+13),
                (28,hy+18),(21,hy+18),(17,hy+14)],"skin")
        c.poly([(13,hy+10),(14,hy+5),(19,hy+1),(27,hy+1),(33,hy+6),
                (32,hy+10),(27,hy+7),(22,hy+9),(18,hy+7),(17,hy+12)],"hair")
        c.line([(16,hy+6),(20,hy+3),(26,hy+3)],"hair_hi",2)
        c.px(19,hy+11,"outline"); c.px(19,hy+10,"steel_hi")
        c.poly([(15,hy+12),(18,hy+13),(20,hy+15),(17,hy+16),(14,hy+15)],"skin_hi")
        c.rect((30,hy+7,33,hy+9),"gold")
    else:  # right: separate contours/eye/nose are authored in this orientation.
        c.poly([(15,hy+4),(21,hy),(29,hy+2),(34,hy+8),(34,hy+14),
                (30,hy+20),(22,hy+21),(17,hy+18),(14,hy+11)],"outline")
        c.poly([(17,hy+7),(21,hy+3),(28,hy+3),(32,hy+8),(31,hy+14),
                (27,hy+18),(20,hy+18),(17,hy+13)],"skin")
        c.poly([(14,hy+6),(20,hy+1),(28,hy+1),(33,hy+5),(35,hy+10),
                (30,hy+12),(28,hy+7),(23,hy+9),(18,hy+7),(17,hy+12)],"hair")
        c.line([(21,hy+3),(27,hy+2),(31,hy+5)],"hair_hi",2)
        c.px(28,hy+11,"outline"); c.px(28,hy+10,"steel_hi")
        c.poly([(30,hy+12),(33,hy+13),(34,hy+15),(31,hy+16),(29,hy+15)],"skin_hi")
        c.rect((13,hy+7,16,hy+9),"gold")
    # Backpack/mantle details are consistent; direction carries a visible sign.
    if direction=="up":
        c.poly([(10,24+y),(14,22+y),(17,26+y),(16,32+y),(12,33+y)],"leather")
        c.rect((11,25+y,15,27+y),"leather_hi")
    # Arm and sword. Arms are placed after torso, before sword, with a fixed grip.
    if direction=="down":
        c.poly([(29,25+y),(34,27+y),(35,32+y),(31,34+y),(28,31+y)],"skin")
        c.rect((30,27+y,33,29+y),"skin_hi")
    elif direction=="left":
        c.poly([(17,26+y),(13,28+y),(12,32+y),(16,34+y),(19,31+y)],"skin")
    elif direction=="right":
        c.poly([(29,26+y),(34,27+y),(36,31+y),(33,34+y),(29,31+y)],"skin")
    else:
        c.poly([(29,26+y),(34,27+y),(35,32+y),(31,34+y),(28,31+y)],"skin")
    if attack:
        sword(c,direction,pattern)
        if pattern==1:
            # Slash accent follows the attack direction while remaining behind blade.
            arcs={"down":[(36,22),(41,27),(40,34)],"up":[(38,20),(42,14),(40,8)],
                  "left":[(14,20),(8,18),(5,22)],"right":[(35,20),(41,18),(44,22)]}
            c.line(arcs[direction],"cloth",3); c.line(arcs[direction][1:],"cloth_hi",1)
    else:
        # Sword is at rest, a clean, fixed silhouette beside the scabbard.
        sword(c,direction,0)
    return im

def main():
    RUNTIME.mkdir(parents=True,exist_ok=True); PREVIEW.mkdir(parents=True,exist_ok=True)
    walk=Image.new("RGBA",(W*3,H*4),(0,0,0,0))
    attack=Image.new("RGBA",(W*3,H*4),(0,0,0,0))
    for row,direction in enumerate(DIRECTIONS):
        for pattern in range(3):
            walk.paste(body_frame(direction,pattern,False),(pattern*W,row*H))
            attack.paste(body_frame(direction,pattern,True),(pattern*W,row*H))
    walk_path=OUT/"$Wanderer.png"; attack_path=OUT/"$Wanderer_Attack.png"
    walk.save(walk_path); attack.save(attack_path)
    (RUNTIME/"$Wanderer.png").write_bytes(walk_path.read_bytes())
    (RUNTIME/"$Wanderer_Attack.png").write_bytes(attack_path.read_bytes())
    # Labelled nearest-neighbour contact sheets: 4 directions x 3 standard patterns.
    for name,sheet in [("walk",walk),("attack",attack)]:
        canvas=Image.new("RGBA",(3*W*4+80,4*H*4+60),(18,22,30,255))
        d=ImageDraw.Draw(canvas)
        for row,direction in enumerate(DIRECTIONS):
            d.text((4,15+row*H*4),direction.upper(),fill="#e6cf88")
            for coln in range(3):
                cell=sheet.crop((coln*W,row*H,(coln+1)*W,(row+1)*H)).resize((W*4,H*4),Image.Resampling.NEAREST)
                canvas.alpha_composite(cell,(74+coln*W*4,12+row*H*4))
        canvas.save(PREVIEW/f"wanderer_rpgmaker_{name}_contact.png")
    info={"format":"RPG Maker MV/MZ single-character charset ($ prefix)",
          "frame_size":[48,48],"sheet_size":[144,192],"columns":3,
          "pattern_order":["left_step","standing","right_step"],
          "direction_rows":DIRECTIONS,
          "attack_sheet":"$Wanderer_Attack.png","walk_sheet":"$Wanderer.png",
          "walk_sha256":hashlib.sha256(walk_path.read_bytes()).hexdigest(),
          "attack_sha256":hashlib.sha256(attack_path.read_bytes()).hexdigest(),
          "note":"Each view is drawn independently; no left/right mirroring is used. Attack keeps the sword built from the same edge/core/guard pixel geometry in every frame."}
    (OUT/"rpgmaker_manifest.json").write_text(json.dumps(info,indent=2)+"\n")
    (RUNTIME/"rpgmaker_manifest.json").write_text(json.dumps(info,indent=2)+"\n")
    print(json.dumps(info,indent=2))

if __name__=="__main__": main()
