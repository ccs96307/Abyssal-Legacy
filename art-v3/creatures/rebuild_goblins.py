from PIL import Image, ImageDraw
from pathlib import Path
from collections import deque
project=Path(__file__).resolve().parents[2]
root=project/'godot/Assets/Art/SwordReference'
out=project/'godot/Assets/Art/CreaturesV3'
CELL=128; FOOT=96; BODY_SCALE=1.20
# Rebuilds the Goblin Archer/Captain atlases from registered LPC source cels.
# LPC source credit/license is preserved in godot/Assets/Art/SwordReference/LPC_CREDITS.txt.
# LPC row mapping (registered sheets): south, west, east, north.
DIRS=[('north',3),('west',1),('east',2),('south',0)]
sheets={n:Image.open(root/n).convert('RGBA') for n in ['lpc_idle.png','lpc_walk.png','lpc_thrust_attack.png','slash_attack.png','lpc_unarmed_attack.png']}

def lpc_cell(name,frame,row):
 im=sheets[name]; return im.crop((frame*128,row*128,(frame+1)*128,(row+1)*128))
def recolor(im,archer):
 px=im.load(); W,H=im.size
 # Include the LPC skin's pale highlight pixels by growing only from warm skin pixels.
 # This avoids colorizing disconnected white cloth or other bright details.
 skin=set(); frontier=deque()
 for y in range(H):
  for x in range(W):
   r,g,b,a=px[x,y]
   if a and r>145 and g>75 and r>g*1.13 and r>b*1.16:
    skin.add((x,y)); frontier.append((x,y))
 while frontier:
  x,y=frontier.popleft()
  for nx,ny in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)):
   if (nx,ny) in skin or not (0<=nx<W and 0<=ny<H): continue
   r,g,b,a=px[nx,ny]
   if a and r>200 and g>155 and b>125 and r-g<65 and g-b<85:
    skin.add((nx,ny)); frontier.append((nx,ny))
 for y in range(H):
  for x in range(W):
   r,g,b,a=px[x,y]
   if a==0: continue
   # preserve cel's luminance and shading while replacing skin hue; pixel mask follows source LPC flesh colors
   if (x,y) in skin:
    lum=(r+g+b)//3
    shades=((53,91,47),(101,148,70),(153,185,98),(193,210,143)) if archer else ((65,89,42),(119,146,59),(173,184,82),(207,211,123))
    # source shading classes, preserve high-frequency highlight pattern
    if lum<130: c=shades[0]
    elif lum<174: c=shades[1]
    elif lum<208: c=shades[2]
    else: c=shades[3]
    px[x,y]=(*c,a)
   # convert blue eyes to bright amber/rose goblin eyes
   elif b>r*1.10 and b>g*1.05 and g>65 and r<140:
    px[x,y]=((229,183,79) if archer else (243,132,68))+(a,)
   # costume brown recolor: forest leather/cloth vs captain oxblood armor
   elif r>g*1.14 and g>35 and r<160 and b<115:
    if archer: px[x,y]=(int(r*.55),int(g*.94),int(b*.66),a)
    else: px[x,y]=(int(r*.82),int(g*.58),int(b*.58),a)
 return im

def lean_upper(src,direction,recover=False):
 """Repose LPC torso/arms/head while leaving both leg cels and the foot line intact."""
 src=src.copy()
 upper=src.crop((0,0,128,78))
 if direction in ('east','west'):
  # Shoulder and head roll forward from a fixed hip pivot; no scaling or resampling blur.
  amount=(-0.16 if direction=='west' else 0.16)
  if recover: amount *= -0.38
  b=amount; c=-b*72
  upper=upper.transform((128,78),Image.Transform.AFFINE,(1,b,c,0,1,0),resample=Image.Resampling.NEAREST)
 else:
  # Forward/back pitch in the view axis for front and rear poses.
  shift=(3 if direction=='south' else -3)
  if recover: shift=-1 if direction=='south' else 1
  upper=upper.transform((128,78),Image.Transform.AFFINE,(1,0,0,0,1,-shift),resample=Image.Resampling.NEAREST)
 posed=Image.new('RGBA',(128,128),(0,0,0,0))
 posed.alpha_composite(src.crop((0,74,128,128)),(0,74))
 posed.alpha_composite(upper,(0,0))
 return posed

def transform(src,archer,dirn,kind,frame):
 if not archer and kind=='charge' and frame==1:
  src=lean_upper(src,dirn)
 elif not archer and kind=='charge' and frame==2:
  src=lean_upper(src,dirn,recover=True)
 src=recolor(src,archer)
 # Scale registered hero cels to the same 1.5x game silhouette. Keep source anchor at foot position.
 # Reposition whole transparent cel around hero center and LPC baseline.
 canvas=Image.new('RGBA',(128,128),(0,0,0,0))
 # Keep the LPC silhouette at native pixel size; its native feet at y94 align to atlas baseline y96.
 canvas.alpha_composite(src,(0,2))
 # The ornaments were authored in the earlier 1.5x review coordinate space. Render them as one
 # transparent overlay, then reduce that layer around the same foot anchor so its pixel scale matches LPC.
 overlay=Image.new('RGBA',(128,128),(0,0,0,0))
 d=ImageDraw.Draw(overlay)
 green=(101,148,70,255) if archer else (119,146,59,255)
 shade=(53,91,47,255) if archer else (65,89,42,255)
 lite=(153,185,98,255) if archer else (173,184,82,255)
 # Pointed goblin ears, contour-highlighted; differ by direction and remain separate from hero's skull silhouette.
 if dirn in ('south','north'):
  d.polygon([(47,35),(37,29),(41,43),(51,47)],fill=shade); d.polygon([(41,32),(46,38),(43,40)],fill=lite)
  d.polygon([(80,35),(91,29),(87,43),(77,47)],fill=green); d.polygon([(88,32),(82,38),(85,40)],fill=lite)
 elif dirn=='east':
  d.polygon([(57,35),(47,29),(52,43),(61,47)],fill=shade); d.polygon([(52,33),(57,39),(54,41)],fill=lite)
  d.polygon([(77,36),(88,34),(82,45),(75,46)],fill=green)
 else:
  d.polygon([(71,35),(81,29),(76,43),(67,47)],fill=shade); d.polygon([(76,33),(71,39),(74,41)],fill=lite)
  d.polygon([(51,36),(40,34),(46,45),(53,46)],fill=green)
 # Archetype headgear and identity, integrated into source contours.
 if archer:
  if dirn == 'north':
   # Back view: cover the LPC skin patch with the hood's shaded nape, seam and collar.
   d.polygon([(50,32),(55,25),(72,25),(79,32),(77,42),(72,47),(56,47),(51,42)],fill=(35,48,37,255))
   d.polygon([(54,32),(58,28),(69,28),(74,32),(73,40),(68,44),(58,44),(54,40)],fill=(66,86,50,255))
   d.line([(64,29),(63,39),(64,43)],fill=(40,57,41,255),width=2)
   d.line([(56,43),(71,43)],fill=(113,126,72,255),width=2)
   d.line([(55,46),(72,46)],fill=(74,52,37,255),width=3)
  else:
   # stitched olive hood and front-facing gold brow, compact around the face.
   d.polygon([(50,32),(55,25),(72,25),(79,32),(76,37),(53,37)],fill=(51,70,44,255))
   d.line([(54,33),(75,33)],fill=(185,146,65,255),width=2)
   eye_x = 55 if dirn == 'west' else 74 if dirn == 'east' else None
   if eye_x is None:
    d.point((55,35),fill=(232,193,85,255)); d.point((74,35),fill=(232,193,85,255))
   else:
    d.point((eye_x,35),fill=(232,193,85,255))
 else:
  if dirn == 'north':
   # Dull steel back cap and dark leather nape strap; no front visor or plume from behind.
   d.polygon([(51,32),(55,25),(73,25),(78,32),(77,41),(73,46),(56,46),(51,41)],fill=(60,67,65,255))
   d.polygon([(54,32),(58,28),(70,28),(75,32),(74,39),(69,43),(57,43),(54,39)],fill=(112,119,112,255))
   d.line([(64,29),(63,39)],fill=(73,79,74,255),width=2)
   d.point((57,35),fill=(155,154,132,255)); d.point((71,35),fill=(155,154,132,255))
   d.rectangle((54,43,74,46),fill=(72,42,37,255))
  else:
   # scarlet officer plume over a battered steel cap, modeled with pixel clusters.
   d.polygon([(51,34),(55,27),(73,27),(78,34),(75,38),(54,38)],fill=(129,136,127,255))
   d.line([(55,33),(74,33)],fill=(191,177,126,255),width=2)
   d.polygon([(61,29),(65,20),(69,29)],fill=(163,67,49,255)); d.line([(65,22),(65,28)],fill=(230,151,93,255))
 # Native gear overlays follow body's 1.5x frame coordinates.
 if archer and kind!='death':
  # back quiver readable in side/rear views
  if dirn in ('north','west','east'):
   x=77 if dirn!='west' else 47
   d.rounded_rectangle((x,51,x+7,70),radius=2,fill=(82,53,38,255),outline=(145,108,58,255))
   for i in range(3): d.line((x+1+i*2,50,x+1+i*2,43),fill=(191,157,91,255),width=1)
  # Resting bow visible when not actively drawing.
  if kind!='attack':
   x=84 if dirn in ('south','east') else 42
   d.line([(x,57),(x+5,65),(x+5,79),(x,88)],fill=(133,83,39,255),width=3)
   d.line([(x,57),(x-1,72),(x,88)],fill=(218,191,132,255),width=1)
 if not archer:
  # restrained steel shoulder/forearm plates on top of the registered garment.
  d.polygon([(45,51),(54,49),(58,55),(55,61),(47,60)],fill=(126,133,126,255))
  d.line([(47,52),(54,51),(56,54)],fill=(205,194,151,255),width=1)
  if kind=='charge' and frame==1:
   # A connected steel shoulder cap and outlined strap sit on the forward side of the braced pose.
   if dirn=='east':
    d.line([(65,61),(77,61)],fill=(56,61,58,255),width=5)
    d.line([(66,60),(77,60)],fill=(145,150,135,255),width=3)
    d.line([(68,58),(75,58)],fill=(205,194,151,255),width=1)
   elif dirn=='west':
    d.line([(63,61),(51,61)],fill=(56,61,58,255),width=5)
    d.line([(63,60),(51,60)],fill=(145,150,135,255),width=3)
    d.line([(61,58),(53,58)],fill=(205,194,151,255),width=1)
  if kind=='charge' and frame==2:
   # A few grit pixels at the rear boot sell the planted recovery while keeping feet on y=96.
   if dirn=='east': d.point((49,94),fill=(177,143,83,255)); d.point((52,91),fill=(177,143,83,255))
   elif dirn=='west': d.point((79,94),fill=(177,143,83,255)); d.point((76,91),fill=(177,143,83,255))
   elif dirn=='north': d.point((49,94),fill=(177,143,83,255)); d.point((78,93),fill=(177,143,83,255))
   else: d.point((49,94),fill=(177,143,83,255)); d.point((78,93),fill=(177,143,83,255))
 if archer and kind=='attack':
  # Bow points along facing axis for all four views; phases are true draw/release/follow-through.
  # E/W are side profiles, N/S are vertically foreshortened toward the target.
  if dirn in ('east','west'):
   sign=1 if dirn=='east' else -1
   bx=64+sign*19
   # Draw the leading arm back to the shoulder before placing the bow over its grip.
   # This replaces the disconnected stock hand with a visible, anatomically linked pose.
   shoulder=(64+sign*7,52); elbow=(64+sign*12,58); wrist=(bx-sign*2,65)
   d.line([shoulder,elbow,wrist],fill=(37,43,34,255),width=7)
   d.line([shoulder,elbow,wrist],fill=(53,91,47,255),width=5)
   d.line([(shoulder[0],shoulder[1]-1),(elbow[0],elbow[1]-1),(wrist[0],wrist[1]-1)],fill=(153,185,98,255),width=1)
   # bow limb and taut string stay immediately beside the front hand in both profiles
   d.line([(bx,43),(bx+sign*6,51),(bx+sign*7,65),(bx+sign*6,79),(bx,88)],fill=(143,91,43,255),width=3)
   d.line([(bx,43),(bx-sign,65),(bx,88)],fill=(225,199,139,255),width=1)
   if frame<2:
    dx=64+sign*([12,6][frame])
   elif frame==2:
    dx=64+sign*4
   else:
    dx=64+sign*([7,10][frame-3])
   d.line([(bx,43),(dx,65),(bx,88)],fill=(226,216,183,255),width=1)
   d.line([(64+sign*7,52),(64+sign*10,57),(dx,64)],fill=(37,43,34,255),width=6)
   d.line([(64+sign*7,52),(64+sign*10,57),(dx,64)],fill=(101,148,70,255),width=3)
   if frame < 2:
    d.line([(bx-sign*6,65),(bx+sign*17,65)],fill=(190,157,91,255),width=2)
    d.polygon([(bx+sign*18,65),(bx+sign*14,62),(bx+sign*14,68)],fill=(232,203,133,255))
   # Palm wraps the bow at the front grip, keeping a clear contact point in every draw/release phase.
   d.rounded_rectangle((wrist[0]-2,wrist[1]-3,wrist[0]+2,wrist[1]+3),radius=1,fill=(101,148,70,255),outline=(37,43,34,255))
  else:
   # Top/bottom aiming silhouette: narrow bow is upright, string pulled laterally toward camera.
   bx=64; top=35 if dirn=='north' else 89; bot=89 if dirn=='north' else 35
   d.line([(bx,top),(57,47 if dirn=='north' else 77),(56,65),(57,82 if dirn=='north' else 48),(bx,bot)],fill=(143,91,43,255),width=3)
   d.line([(bx,top),(bx+1,65),(bx,bot)],fill=(225,199,139,255),width=1)
   # diagonal grip and aim axis tell viewer arrow is directed into/out of screen
   pull=[0,5,9,4,0][frame]
   d.line([(bx,top),(bx+pull,65),(bx,bot)],fill=(226,216,183,255),width=1)
   d.line([(bx-3,65),(bx+4,65)],fill=green,width=4)
   if frame < 2:
    if dirn=='north': d.polygon([(64,22),(60,29),(68,29)],fill=(232,203,133,255))
    else: d.polygon([(64,106),(60,99),(68,99)],fill=(232,203,133,255))
 # Physical attack effects use side-oriented arcs from registered slash cells for captain only.
 # Lean captain head/armor details together with the body at charge frame 1; legs/belt stay planted.
 if not archer and kind=='charge' and frame==1:
  upper=overlay.crop((0,0,128,106))
  if dirn in ('east','west'):
   b=(-0.105 if dirn=='west' else 0.105)
   upper=upper.transform((128,106),Image.Transform.AFFINE,(1,b,-b*105,0,1,0),resample=Image.Resampling.NEAREST)
  else:
   dy=4 if dirn=='south' else -4
   upper=upper.transform((128,106),Image.Transform.AFFINE,(1,0,0,0,1,-dy),resample=Image.Resampling.NEAREST)
  posed=Image.new('RGBA',(128,128),(0,0,0,0))
  posed.alpha_composite(overlay.crop((0,103,128,128)),(0,103))
  posed.alpha_composite(upper,(0,0))
  overlay=posed
 # Keep the hood, ears, gear and body on one enlarged pixel grid. The foot line
 # stays fixed so the goblin reads near the hero's height at gameplay zoom.
 overlay=overlay.resize((85,85),Image.Resampling.NEAREST)
 canvas.alpha_composite(overlay,(21,32))
 if kind == 'death':
  angle = 0 if frame == 0 else (45 if dirn in ('south','east') else -45) if frame == 1 else (72 if frame == 2 else 88) * (1 if dirn in ('south','east') else -1)
  if angle:
   canvas=canvas.rotate(angle,resample=Image.Resampling.NEAREST,center=(64,82),expand=False)
   if not archer and frame == 3:
    # The sword leaves the hand in the final fall and lands on the same floor plane.
    drop=ImageDraw.Draw(canvas)
    x=40 if angle>0 else 84
    drop.line([(x,97),(x+17,95)],fill=(47,38,35,255),width=4)
    drop.line([(x+1,96),(x+16,94)],fill=(165,174,173,255),width=2)
 scale=BODY_SCALE
 return canvas.transform((128,128),Image.Transform.AFFINE,
  (1/scale,0,64-64/scale,0,1/scale,FOOT-FOOT/scale),resample=Image.Resampling.NEAREST)

def get(src,frame,row,archer,dirn,kind,pose_frame):
 return transform(lpc_cell(src,frame,row),archer,dirn,kind,pose_frame)

def create(name,archer):
 actions=['idle','walk','attack','hit','death','charge','recovery']
 counts={'idle':2,'walk':4,'attack':5,'hit':2,'death':4,'charge':3,'recovery':2}
 sheet=Image.new('RGBA',(640,128*28),(0,0,0,0))
 for ai,a in enumerate(actions):
  for di,(direction,row) in enumerate(DIRS):
   for f in range(counts[a]):
    if a=='idle': src,fr='lpc_idle.png',f
    elif a=='walk': src,fr='lpc_walk.png',[0,2,4,6][f]
    elif a=='attack': src,fr=('lpc_unarmed_attack.png' if archer else 'slash_attack.png'), ([0,1,2,3,4][f] if archer else [0,1,3,4,5][f])
    elif a=='hit': src,fr='lpc_unarmed_attack.png',[0,1][f]
    elif a=='death': src,fr='lpc_idle.png',0
    elif a=='charge':
     if archer: src,fr='lpc_walk.png',[1,3,5][f]
     else: src,fr=('lpc_idle.png',[0,0,1][f])
    else: src,fr=('lpc_unarmed_attack.png' if archer else 'slash_attack.png'),[3,4][f]
    cell=get(src,fr,row,archer,direction,a,f)
    # Slash weapon/arc travels with authentic registered LPC cel; custom bow overlays face every direction.
    # Source crop itself is scaled 1.5x and anchored exactly at y=96.
    sheet.alpha_composite(cell,(f*128,(ai*4+di)*128))
 sheet.save(out/(name+'_actions.png'),optimize=True)
create('goblin_archer',True); create('goblin_captain',False)
