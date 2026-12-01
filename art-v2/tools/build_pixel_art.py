#!/usr/bin/env python3
"""Reproducible hand-authored pixel asset pipeline. Requires Pillow only."""
from PIL import Image, ImageDraw
from pathlib import Path
import json, hashlib
ROOT=Path(__file__).resolve().parents[1]
for d in ['sprites','tiles','icons','portraits','fx','ui']: (ROOT/d).mkdir(parents=True,exist_ok=True)
# Color ramps: darkest outline, deep shade, material shadow, midtone, light, highlight.
P={
 'ink':'#101824','outline':'#1b2633','leather':'#563c37','leather2':'#795347','cloth':'#31545a','cloth2':'#467b78','cloth3':'#74b7a0','skin':'#d4a27f','skinHi':'#f0c29a','gold':'#f3cc72','steel':'#829ca0','steelHi':'#d5ded0','red':'#c55f66','teal':'#6dd9c7','shadow':'#18232e'}
BIOMES=[
 ('entrance',['#29343a','#35454a','#496064','#647674','#8c9a89','#c2b88f'], '#bd9760'),
 ('dungeon',['#222b35','#303c45','#43535a','#61716e','#9b9a83','#d2b979'], '#d2a55d'),
 ('goblin',['#26302d','#34443a','#4c5d47','#6f7851','#a08b5c','#d0b57a'], '#c98d56'),
 ('cavern',['#1e2d3a','#293b4d','#38566a','#4f7880','#7eaba0','#c2d7a0'], '#72cfbb'),
 ('crypt',['#272735','#373947','#4d5160','#73727b','#a59b91','#dfc68b'], '#dbc985'),
 ('abyss',['#1a1830','#292447','#413467','#60488a','#9470ad','#e0a9b5'], '#f0adcc')]

def poly(d,pts,c): d.polygon(pts,fill=c)
def rect(d,box,c): d.rectangle(box,fill=c)
def outlined_shape(d,pts,outline,fill): d.polygon(pts,fill=outline); d.polygon([(x+1,y+1) for x,y in pts],fill=fill)
def px(d,pts,c):
 for x,y in pts:d.point((x,y),fill=c)

def hero_frame(direction,frame):
 im=Image.new('RGBA',(32,40),(0,0,0,0));d=ImageDraw.Draw(im)
 bob=[0,-1,0,1][frame]; step=[0,1,0,-1][frame]
 d.ellipse((6,34,26,38),fill='#0b1118a0')
 # boots and trouser silhouette
 for x,yoff in [(10,step),(19,-step)]:
  rect(d,(x-2,30+bob+yoff,x+2,35+bob+yoff),P['outline']);rect(d,(x-1,32+bob+yoff,x+2,34+bob+yoff),P['leather2'])
 # cloak outer silhouette, tailored split hem
 poly(d,[(10,16+bob),(21,16+bob),(25,29+bob),(23,33+bob),(17,30+bob),(9,33+bob),(7,29+bob)],P['outline'])
 poly(d,[(11,17+bob),(20,17+bob),(23,28+bob),(21,30+bob),(17,28+bob),(10,31+bob),(9,28+bob)],P['cloth'])
 poly(d,[(12,19+bob),(15,18+bob),(15,28+bob),(11,29+bob)],P['cloth2'])
 px(d,[(19,20+bob),(19,21+bob),(20,22+bob),(20,23+bob),(18,27+bob),(13,29+bob)],P['cloth3'])
 # hood / head face orientation
 if direction=='up':
  poly(d,[(10,8+bob),(13,4+bob),(19,4+bob),(22,8+bob),(21,16+bob),(11,16+bob)],P['outline'])
  poly(d,[(12,8+bob),(14,6+bob),(18,6+bob),(20,9+bob),(20,15+bob),(12,15+bob)],P['cloth2'])
  rect(d,(14,8+bob,18,10+bob),P['cloth3']);rect(d,(13,12+bob,19,13+bob),P['cloth'])
 else:
  poly(d,[(9,9+bob),(11,5+bob),(14,3+bob),(19,4+bob),(22,8+bob),(22,16+bob),(10,16+bob)],P['outline'])
  poly(d,[(11,9+bob),(13,6+bob),(18,6+bob),(20,9+bob),(20,14+bob),(11,14+bob)],P['skin'])
  rect(d,(13,8+bob,18,9+bob),P['skinHi'])
  if direction=='down':
   poly(d,[(10,8+bob),(12,4+bob),(17,3+bob),(21,6+bob),(20,9+bob),(16,7+bob),(12,9+bob)],P['outline']);rect(d,(13,5+bob,17,6+bob),P['leather2']);rect(d,(11,8+bob,12,9+bob),P['gold'])
   rect(d,(13,10+bob,14,11+bob),P['ink']);rect(d,(18,10+bob,19,11+bob),P['ink'])
  else:
   # side-facing fringe
   poly(d,[(10,9+bob),(12,4+bob),(17,4+bob),(20,7+bob),(16,8+bob),(14,10+bob)],P['outline']);rect(d,(14,9+bob,15,10+bob),P['ink'])
 # shoulder guard and chest clasp
 rect(d,(9,17+bob,12,21+bob),P['leather2']);rect(d,(11,18+bob,12,19+bob),P['gold'])
 rect(d,(15,20+bob,17,22+bob),P['gold']);rect(d,(16,20+bob,16,21+bob),P['steelHi'])
 # sword and arm orientation is deliberately directional, not mirrored palette swaps
 if direction=='down':
  rect(d,(23,20+bob,25,25+bob),P['leather']);rect(d,(24,17+bob,25,21+bob),P['steel']);rect(d,(24,15+bob,25,16+bob),P['steelHi'])
 elif direction=='right':
  rect(d,(22,20+bob,25,22+bob),P['leather']);rect(d,(24,17+bob,25,21+bob),P['steel']);rect(d,(24,15+bob,25,16+bob),P['steelHi'])
 elif direction=='left':
  rect(d,(6,20+bob,9,22+bob),P['leather']);rect(d,(6,17+bob,7,21+bob),P['steel']);rect(d,(6,15+bob,7,16+bob),P['steelHi'])
 # cape clasp rune
 px(d,[(17,23+bob),(18,24+bob),(17,25+bob),(16,24+bob)],P['teal'])
 return im

def goblin_frame(direction,frame):
 im=Image.new('RGBA',(32,36),(0,0,0,0));d=ImageDraw.Draw(im);bob=[0,-1,0,1][frame];leg=[0,1,0,-1][frame]
 d.ellipse((5,31,27,35),fill='#0a1113a0')
 rect(d,(9,27+bob,14,32+bob+leg),P['outline']);rect(d,(18,27+bob,23,32+bob-leg),P['outline']);rect(d,(8,31+bob+leg,14,33+bob+leg),P['leather2']);rect(d,(18,31+bob-leg,24,33+bob-leg),P['leather2'])
 poly(d,[(8,16+bob),(23,15+bob),(26,27+bob),(21,30+bob),(9,29+bob),(6,24+bob)],P['outline'])
 poly(d,[(10,17+bob),(21,17+bob),(23,25+bob),(19,27+bob),(10,26+bob),(8,23+bob)],'#688857')
 rect(d,(11,21+bob,20,26+bob),P['leather']);rect(d,(13,21+bob,18,22+bob),P['leather2']);rect(d,(14,23+bob,16,24+bob),P['gold'])
 # oversized head/ears
 poly(d,[(8,9+bob),(3,5+bob),(10,6+bob),(12,3+bob),(20,4+bob),(24,8+bob),(29,6+bob),(24,12+bob),(23,17+bob),(10,17+bob)],P['outline'])
 poly(d,[(9,9+bob),(7,7+bob),(11,8+bob),(13,5+bob),(19,5+bob),(23,9+bob),(22,15+bob),(11,15+bob)],'#91ac66')
 rect(d,(12,10+bob,13,11+bob),P['ink']);rect(d,(18,10+bob,19,11+bob),P['ink']);rect(d,(11,9+bob,13,9+bob),P['gold']);rect(d,(17,9+bob,19,9+bob),P['gold']);rect(d,(14,13+bob,17,14+bob),'#526c45')
 # jagged shoulder fur
 px(d,[(8,17+bob),(9,16+bob),(10,18+bob),(11,17+bob),(12,19+bob),(21,18+bob),(22,16+bob),(24,18+bob)],'#b89659')
 # crude hooked blade
 rect(d,(25,19+bob,26,26+bob),P['leather']);rect(d,(26,16+bob,27,20+bob),P['steel']);rect(d,(26,14+bob,28,16+bob),P['steelHi'])
 return im

def slime_frame(frame):
 im=Image.new('RGBA',(32,24),(0,0,0,0));d=ImageDraw.Draw(im);squash=[0,2,1,-1][frame];d.ellipse((3,20,29,23),fill='#0b121888')
 poly(d,[(4,18),(5,13-squash),(9,8-squash),(13,5-squash),(19,6-squash),(25,11-squash),(28,18),(26,20),(6,20)],P['outline'])
 poly(d,[(6,18),(7,13-squash),(11,9-squash),(14,7-squash),(19,8-squash),(24,12-squash),(26,18),(24,19),(8,19)],'#397c7a')
 poly(d,[(8,15-squash),(11,10-squash),(15,8-squash),(18,9-squash),(14,12-squash),(12,16-squash)],'#69b7a2')
 px(d,[(10,12-squash),(11,11-squash),(12,11-squash),(20,12-squash),(21,13-squash),(20,15-squash),(19,15-squash)],'#a8ead0')
 # eyes
 rect(d,(12,15-squash,13,16-squash),P['ink']);rect(d,(19,15-squash,20,16-squash),P['ink'])
 rect(d,(12,14-squash,12,14-squash),P['gold']);rect(d,(19,14-squash,19,14-squash),P['gold'])
 return im

def boss_frame(frame):
 im=Image.new('RGBA',(64,64),(0,0,0,0));d=ImageDraw.Draw(im);pulse=[0,1,0,-1][frame];d.ellipse((7,56,57,61),fill='#090a168c')
 # rear crown / horns
 poly(d,[(17,22),(7,8),(18,15),(22,5),(29,16),(37,5),(40,17),(53,9),(46,26)],P['outline'])
 poly(d,[(17,21),(11,12),(19,18),(23,9),(29,19),(37,9),(40,20),(49,13),(44,27)],'#66538a')
 # floating shoulder shards
 for x,y in [(5,28),(51,24),(8,42),(54,39)]:
  poly(d,[(x,y),(x+4,y-4),(x+8,y),(x+5,y+7),(x+1,y+5)],P['outline']);poly(d,[(x+2,y),(x+4,y-2),(x+6,y),(x+4,y+4)],'#a870a9')
 # massive torso silhouette
 poly(d,[(18,20),(27,18),(36,20),(44,28),(48,44),(43,54),(35,58),(22,57),(14,51),(12,41),(14,29)],P['outline'])
 poly(d,[(20,23),(27,21),(35,23),(41,30),(44,43),(39,51),(34,54),(23,53),(17,48),(16,39),(18,30)],'#584277')
 poly(d,[(20,27),(26,24),(29,28),(26,37),(24,46),(19,46),(18,39)],'#80609c')
 poly(d,[(37,29),(41,36),(40,47),(35,51),(32,43),(35,35)],'#352a59')
 # segmented armor, etched gold lines
 poly(d,[(16,29),(23,25),(27,30),(23,37),(16,35)],'#b18362');rect(d,(18,29,22,31),'#d6b080');rect(d,(18,33,21,34),P['gold'])
 poly(d,[(40,30),(45,36),(41,43),(36,38)],'#a47b65');rect(d,(40,34,42,37),P['gold'])
 # core and concentric facets
 cx=31;cy=39+pulse
 poly(d,[(cx,28),(cx+8,34),(cx+7,44),(cx,50),(cx-7,44),(cx-8,34)],P['outline'])
 poly(d,[(cx,30),(cx+6,35),(cx+5,43),(cx,47),(cx-5,43),(cx-6,35)],'#d16f9b')
 poly(d,[(cx,33),(cx+3,36),(cx+3,41),(cx,44),(cx-3,41),(cx-3,36)],'#f4c18d')
 px(d,[(cx,35),(cx+1,37),(cx,40),(cx-1,38)],'#fff0cf')
 # faceplate and burning eyes
 poly(d,[(23,21),(29,18),(36,21),(38,29),(33,33),(25,31),(21,27)],P['outline'])
 poly(d,[(25,22),(29,20),(35,22),(36,27),(32,30),(26,29),(23,26)],'#40335f')
 rect(d,(26,24,28,25),P['teal']);rect(d,(33,24,35,25),P['teal']);rect(d,(27,24,27,24),'#eefff0');rect(d,(34,24,34,24),'#eefff0')
 # floor-reaching tattered mantle
 poly(d,[(19,49),(24,51),(23,58),(18,60),(19,55),(14,59),(15,52)],'#3b2b59');poly(d,[(39,49),(35,53),(36,60),(41,58),(40,54),(47,58),(44,51)],'#3b2b59')
 return im

def export_sheet(name,frames,cols,rows,cell):
 sheet=Image.new('RGBA',(cols*cell[0],rows*cell[1]),(0,0,0,0))
 for i,im in enumerate(frames):sheet.alpha_composite(im,((i%cols)*cell[0],(i//cols)*cell[1]))
 sheet.save(ROOT/'sprites'/f'{name}_sheet.png',optimize=True)
 frames[0].save(ROOT/'sprites'/f'{name}.png',optimize=True)
 return sheet
# Hero, goblin and guardian directional/walk loops. Animated and palette-consistent.
hero_frames=[hero_frame(d,f) for d in ['down','left','right','up'] for f in range(4)]
export_sheet('wanderer',hero_frames,4,4,(32,40))
gob_frames=[goblin_frame(d,f) for d in ['down','left','right','up'] for f in range(4)]
export_sheet('goblin',gob_frames,4,4,(32,36))
slime_frames=[slime_frame(i) for i in range(4)]
export_sheet('slime',slime_frames,4,1,(32,24))
boss_frames=[boss_frame(i) for i in range(4)]
export_sheet('abyss_guardian',boss_frames,4,1,(64,64))
# A quiet archivist cleric portrait / on-map sprite, also four frame walk sheet.
def priest_frame(direction,frame):
 im=Image.new('RGBA',(32,40),(0,0,0,0));d=ImageDraw.Draw(im);b=[0,-1,0,1][frame]
 d.ellipse((7,35,25,38),fill='#0b1118a0');poly(d,[(10,16+b),(21,16+b),(25,33+b),(7,33+b)],P['outline']);poly(d,[(12,18+b),(19,18+b),(22,30+b),(10,30+b)],'#e1d5b7');poly(d,[(15,20+b),(17,20+b),(18,30+b),(14,30+b)],'#b4a274');rect(d,(11,21+b,12,26+b),P['gold']);rect(d,(20,22+b,21,27+b),P['gold'])
 poly(d,[(10,8+b),(12,4+b),(19,4+b),(22,8+b),(21,15+b),(11,15+b)],P['outline']);rect(d,(12,7+b,20,13+b),'#b98263');rect(d,(14,9+b,18,10+b),P['skinHi']);rect(d,(14,11+b,14,11+b),P['ink']);rect(d,(18,11+b,18,11+b),P['ink']);poly(d,[(10,8+b),(12,4+b),(19,4+b),(22,8+b),(18,7+b),(14,8+b)],'#ded2b8');rect(d,(14,5+b,18,6+b),P['gold']);rect(d,(15,23+b,17,25+b),P['teal']);return im
priest=[priest_frame(d,f) for d in ['down','left','right','up'] for f in range(4)];export_sheet('cleric',priest,4,4,(32,40))
# Pixel-icon production, consistent high-contrast outlines and controlled ramps.
def icon_sword():
 im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im);poly(d,[(15,2),(19,2),(13,13),(10,12)],P['outline']);poly(d,[(16,3),(18,3),(12,12),(11,11)],P['steelHi']);rect(d,(7,14,13,15),P['gold']);rect(d,(9,13,11,19),P['leather2']);rect(d,(7,18,13,20),P['outline']);rect(d,(8,18,12,19),P['leather']);return im

def icon_potion():
 im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im);rect(d,(9,3,15,6),P['outline']);rect(d,(10,2,14,4),P['gold']);poly(d,[(9,6),(15,6),(16,9),(19,12),(19,20),(5,20),(5,12),(8,9)],P['outline']);poly(d,[(10,7),(14,7),(14,10),(17,13),(17,18),(7,18),(7,13),(10,10)],'#a7465d');rect(d,(8,14,14,16),'#e77578');rect(d,(9,12,11,13),'#f7bd96');rect(d,(13,10,14,12),P['steelHi']);return im

def icon_grave():
 im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im);rect(d,(3,18,21,21),P['outline']);rect(d,(5,17,19,19),'#58626a');poly(d,[(7,17),(7,7),(9,4),(15,4),(17,7),(17,17)],P['outline']);poly(d,[(8,16),(8,8),(10,6),(14,6),(16,8),(16,16)],'#7d8281');rect(d,(11,8,12,13),P['gold']);rect(d,(9,10,14,11),P['gold']);rect(d,(11,16,13,17),P['outline']);return im

def icon_portal():
 im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im);d.ellipse((4,2,20,22),outline=P['outline'],width=3);d.ellipse((7,4,17,20),outline=P['teal'],width=2);poly(d,[(12,6),(15,10),(13,13),(16,17),(11,19),(8,14),(11,11)],'#514d94');rect(d,(10,11,12,13),'#ccf3dc');return im

def icon_armor():
 im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im);poly(d,[(7,4),(10,2),(14,2),(17,4),(21,5),(19,11),(17,13),(18,20),(12,22),(6,20),(7,13),(5,11),(3,5)],P['outline']);poly(d,[(8,5),(11,4),(13,4),(16,5),(18,7),(17,10),(15,12),(16,18),(12,20),(8,18),(9,12),(7,10),(6,7)],'#456d70');rect(d,(11,5,13,17),P['gold']);rect(d,(9,8,10,10),P['teal']);return im

def icon_relic():
 im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im);poly(d,[(12,2),(18,8),(17,15),(12,22),(7,15),(6,8)],P['outline']);poly(d,[(12,4),(16,9),(15,14),(12,19),(9,14),(8,9)],'#bd925a');poly(d,[(12,6),(14,10),(12,14),(10,10)],P['gold']);rect(d,(11,9,13,11),P['steelHi']);return im

def icon_heart():
 im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im);poly(d,[(12,21),(3,12),(3,7),(6,4),(10,4),(12,7),(15,4),(19,4),(22,8),(21,12)],P['outline']);poly(d,[(12,18),(5,11),(5,8),(7,6),(10,6),(12,9),(15,6),(18,6),(20,9),(19,11)],'#cf626e');rect(d,(7,7,9,8),'#f5c4aa');rect(d,(13,6,14,7),'#f3d9c2');return im
for name,fn in [('sword',icon_sword),('potion',icon_potion),('grave',icon_grave),('portal',icon_portal),('armor',icon_armor),('relic',icon_relic),('heart',icon_heart)]:
 img=fn();img.save(ROOT/'icons'/f'{name}.png',optimize=True)
# UI panels are isolated source textures, not screenshots; nine-slice friendly 24x24.
def panel_texture():
 im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im);rect(d,(0,0,23,23),'#111c27');rect(d,(1,1,22,22),'#202d38');rect(d,(2,2,21,21),'#17232e');rect(d,(0,0,23,1),'#536b6b');rect(d,(0,22,23,23),'#0d141d');rect(d,(0,0,1,23),'#536b6b');rect(d,(22,0,23,23),'#0d141d');px(d,[(2,2),(3,2),(2,3),(20,2),(21,2),(21,3),(2,20),(2,21),(3,21),(20,21),(21,20)],'#c5a669');return im
panel_texture().save(ROOT/'ui'/'panel.png')
# Themed 12x8 atlas: 16px cells. Columns: floor, scored floor, rubble, rune floor,
# wall cap, wall face, corner, pillar, torch, fungus/roots, grave marker, altar/portal socket.
def tile_for(col,row,f):
 name,pal,accent=BIOMES[f]; ink,deep,mid,light,hi,glow=pal
 im=Image.new('RGBA',(16,16));d=ImageDraw.Draw(im);R=lambda box,c:rect(d,box,c)
 if col<=3:
  R((0,0,15,15),deep if col in [0,2] else mid)
  # mottled stone and perspective bevel accents
  seed=(row*37+col*13+f*11)%13
  for (x,y), color in [((2+seed%4,2+seed%3),light),((10+seed%3,3+seed%4),deep),((4,11+seed%3),hi if col==3 else light),((12,12),deep)]:R((x,y,x,y),color)
  if col==1:
   R((3,3,12,12),mid);R((4,4,11,11),deep);R((5,5,10,10),mid);R((7,5,8,10),light)
  if col==2:
   poly(d,[(3,11),(5,7),(8,8),(9,12),(6,13)],ink);R((11,5,13,7),light)
  if col==3:
   poly(d,[(8,3),(12,7),(8,12),(4,7)],accent);poly(d,[(8,5),(10,7),(8,10),(6,7)],glow);R((7,6,8,8),'#fff0cf')
 elif col in [4,5,6]:
  R((0,0,15,15),ink);R((1,1,14,14),deep);R((2,2,13,7),mid);R((2,8,13,13),deep)
  R((1,1,14,2),light);R((2,3,13,3),hi);R((3,4,5,6),mid);R((7,4,8,7),deep);R((11,4,13,6),light)
  R((2,8,13,9),mid);R((2,14,13,14),ink)
  if col==5:
   poly(d,[(4,6),(6,8),(5,11),(3,12),(4,9)],light);R((10,10,12,12),mid)
  if col==6:
   poly(d,[(1,1),(5,1),(5,5),(2,5),(2,14),(1,14)],light);R((3,3,5,4),hi)
 elif col==7:
  R((2,0,13,15),ink);R((3,0,12,14),mid);R((4,1,11,13),light);R((5,2,10,12),deep);R((6,4,9,11),mid);R((4,14,11,15),hi)
 elif col==8:
  # animated-feeling torch still: base frame, glow pixels
  R((4,4,11,14),ink);R((5,8,10,14),leather if False else '#694b3d');R((6,5,9,9),accent);R((7,3,8,5),glow);R((6,6,6,7),'#fff0cf');R((3,3,4,5),accent);R((11,2,12,4),accent)
 elif col==9:
  if f==3:
   poly(d,[(3,15),(4,9),(6,6),(7,11),(9,7),(10,12),(13,5),(12,15)],ink);R((6,8,7,10),glow);R((10,10,11,11),light)
  else:
   poly(d,[(2,15),(3,10),(5,8),(6,13),(8,6),(9,12),(12,9),(14,15)],ink);R((5,10,6,12),accent);R((9,8,10,10),light);R((12,11,13,13),hi)
 elif col==10:
  R((2,2,13,14),ink);R((4,4,11,13),mid);R((5,3,10,4),light);R((6,7,9,11),accent);R((7,6,8,11),hi);R((5,14,10,15),ink)
 elif col==11:
  R((2,7,13,14),ink);R((3,6,12,12),mid);R((4,5,11,7),hi);R((5,3,10,5),accent);R((7,1,8,4),glow);R((7,8,8,11),deep)
 return im
manifest={'sheet_cell_px':[16,16],'atlas_grid':[12,8],'columns':['floor','etched_floor','debris_floor','rune_floor','wall_cap','wall_face','corner','pillar','torch','growth','grave','altar_or_portal_socket'],'biomes':[]}
for f,(name,pal,accent) in enumerate(BIOMES):
 atlas=Image.new('RGBA',(12*16,8*16),(0,0,0,0))
 for r in range(8):
  for c in range(12):atlas.alpha_composite(tile_for(c,r,f),(c*16,r*16))
 atlas.save(ROOT/'tiles'/f'{f:02d}_{name}_tiles.png',optimize=True)
 manifest['biomes'].append({'floor':f,'id':name,'atlas':f'tiles/{f:02d}_{name}_tiles.png','palette':pal,'accent':accent,'cols':manifest['columns']})
# Atlas for VFX: slash, damage sparks, dodge ghost, burst; frames left-to-right.
def fx_frame(kind,i):
 im=Image.new('RGBA',(32,32));d=ImageDraw.Draw(im)
 if kind=='slash':
  # successive crescent cuts across a directional arc
  starts=[(5,22,19,7),(7,19,22,5),(10,17,25,6),(13,15,27,9),(16,14,28,12)]
  raw=starts[i];box=(min(raw[0],raw[2]),min(raw[1],raw[3]),max(raw[0],raw[2]),max(raw[1],raw[3]));d.arc(box,200,335,fill='#a6eee0',width=3);d.arc((box[0]-2,box[1]-2,box[2]+1,box[3]+1),200,335,fill='#fff0c3',width=1)
  for x,y in [(10+i*2,21-i),(14+i*2,23-i),(18+i,17-i)]:d.point((x%31,y%31),fill='#f4d481')
 elif kind=='impact':
  cx=cy=16;Rays=[(1,0),(0,1),(-1,0),(0,-1),(1,1),(-1,1),(1,-1),(-1,-1)]
  for dx,dy in Rays:
   ln=3+i
   for s in range(1,ln):d.point((cx+dx*s,cy+dy*s),fill=['#fff3c7','#f3cc72','#e48a72','#bd648d'][i])
  d.point((cx,cy),fill='#fffaf0')
 elif kind=='dodge':
  alpha=max(20,175-i*38);col=(92,213,198,alpha);poly(d,[(4,17),(9,8-i),(20,6-i),(27,11),(24,20),(17,25),(8,23)],col)
  d.ellipse((11,9-i,19,17-i),fill=(235,201,144,alpha))
 return im
fxmeta={}
for kind,count in [('slash',5),('impact',4),('dodge',4)]:
 fs=[fx_frame(kind,i) for i in range(count)];sheet=Image.new('RGBA',(count*32,32));
 for i,im in enumerate(fs):sheet.alpha_composite(im,(i*32,0))
 sheet.save(ROOT/'fx'/f'{kind}_sheet.png',optimize=True);fxmeta[kind]={'file':f'fx/{kind}_sheet.png','frames':count,'cell_px':[32,32],'fps':18}
# Palette/production metadata; SHA256 tracks binary outputs.
animations={'wanderer':{'file':'sprites/wanderer_sheet.png','cell_px':[32,40],'rows':['down','left','right','up'],'frames_per_direction':4,'fps':8,'loop':'walk'},'goblin':{'file':'sprites/goblin_sheet.png','cell_px':[32,36],'rows':['down','left','right','up'],'frames_per_direction':4,'fps':7,'loop':'walk'},'slime':{'file':'sprites/slime_sheet.png','cell_px':[32,24],'frames':4,'fps':6,'loop':'idle'},'abyss_guardian':{'file':'sprites/abyss_guardian_sheet.png','cell_px':[64,64],'frames':4,'fps':5,'loop':'idle/pulse'},'cleric':{'file':'sprites/cleric_sheet.png','cell_px':[32,40],'rows':['down','left','right','up'],'frames_per_direction':4,'fps':6,'loop':'walk'}}
files=[]
for f in sorted(ROOT.rglob('*.png')):
 b=f.read_bytes();im=Image.open(f);files.append({'path':str(f.relative_to(ROOT)),'size_px':list(im.size),'mode':im.mode,'sha256':hashlib.sha256(b).hexdigest()})
runtime_mapping={'sprites/wanderer_sheet.png':'Assets/Art/Characters/wanderer_sheet.png','sprites/goblin_sheet.png':'Assets/Art/Creatures/goblin_sheet.png','sprites/slime_sheet.png':'Assets/Art/Creatures/slime_sheet.png','sprites/abyss_guardian_sheet.png':'Assets/Art/Creatures/abyss_guardian_sheet.png','sprites/cleric_sheet.png':'Assets/Art/Characters/cleric_sheet.png','tiles/00_entrance_tiles.png':'Assets/Art/Tiles/00_entrance_tiles.png','tiles/01_dungeon_tiles.png':'Assets/Art/Tiles/01_dungeon_tiles.png','tiles/02_goblin_tiles.png':'Assets/Art/Tiles/02_goblin_tiles.png','tiles/03_cavern_tiles.png':'Assets/Art/Tiles/03_cavern_tiles.png','tiles/04_crypt_tiles.png':'Assets/Art/Tiles/04_crypt_tiles.png','tiles/05_abyss_tiles.png':'Assets/Art/Tiles/05_abyss_tiles.png','icons/sword.png':'Assets/Art/Icons/sword.png','icons/potion.png':'Assets/Art/Icons/potion.png','icons/grave.png':'Assets/Art/Icons/grave.png','icons/portal.png':'Assets/Art/Icons/portal.png','icons/armor.png':'Assets/Art/Icons/armor.png','icons/relic.png':'Assets/Art/Icons/relic.png','icons/heart.png':'Assets/Art/Icons/heart.png','fx/slash_sheet.png':'Assets/Art/FX/slash_sheet.png','fx/impact_sheet.png':'Assets/Art/FX/impact_sheet.png','fx/dodge_sheet.png':'Assets/Art/FX/dodge_sheet.png','ui/panel.png':'Assets/Art/UI/panel.png'}
report={'generator':'art-v2/tools/build_pixel_art.py','version':'1.0','godot_runtime_mapping':runtime_mapping,'generator_dependencies':['Python 3','Pillow'],'runtime_dependencies':[],'source_kind':'Original deterministic hand-authored pixel rendering with Pillow primitives; no model checkpoints, external art, or licensed third-party assets.','palette':P,'animations':animations,'vfx':fxmeta,'files':files,'tilesets':manifest}
(ROOT/'asset_manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
print(f'Generated {len(files)} PNG assets under {ROOT}')
