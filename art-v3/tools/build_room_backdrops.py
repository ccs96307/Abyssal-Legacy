#!/usr/bin/env python3
"""Hand-authored room plates for Abyssal Legacy. Source art is explicit Pillow cluster drawing.
480x270 logical pixels, exported at 2x nearest to a 960x540 Godot viewport. No source photo or concept is traced.
"""
from pathlib import Path
import json, hashlib
from PIL import Image, ImageDraw
ROOT=Path(__file__).resolve().parents[1]; OUT=ROOT/'environment'/'backgrounds'; W,H=480,270
# label, back, wall, floor, floor2, joint, glow, warm, stone, wall light, prop dark, prop, prop hi, second accent
P={
'00_entrance':('FLOOR 0 · Lantern Threshold','#121c25','#2a3b44','#354950','#415960','#22343c','#79c9c0','#d9a85e','#596a67','#798b80','#111c22','#697a73','#a5a98d','#9db5a5'),
'01_dungeon':('FLOOR 1 · Abandoned Cells','#111920','#26353e','#34454b','#43545a','#202f36','#67b6b1','#e09b55','#536368','#83908a','#11191f','#6c6e64','#9e9b83','#71938c'),
'02_goblin_hold':('FLOOR 2 · Goblin Occupation','#191e1b','#30342c','#434339','#515040','#2d3029','#98ae78','#d38549','#69543c','#908269','#1c211e','#75523a','#ad8152','#a95648'),
'03_gloom_cavern':('FLOOR 3 · Gloom Cavern','#0d1a27','#1b2e3e','#293f4d','#38515c','#1a2e3b','#6be0d2','#d3a177','#4b6472','#718c98','#101f2c','#328c91','#83d9cf','#a4eddf'),
'04_necropolis':('FLOOR 4 · Necropolis Reliquary','#191925','#292938','#393847','#484654','#282735','#7fbab3','#c3a36e','#615d6d','#928a97','#191925','#696575','#aaa0ab','#d4c08c'),
'05_abyss':('FLOOR 5 · Abyssal Seal','#111122','#23223b','#292942','#393451','#1c1b33','#6ed8d1','#c17ca6','#504c6b','#817a96','#121226','#493d65','#8975a8','#e69ac5')}

def c(s,a=255):
 s=s.lstrip('#'); return tuple(int(s[i:i+2],16) for i in (0,2,4))+(a,)
def glow(im,center,radius,color,alpha=50):
 ov=Image.new('RGBA',im.size,(0,0,0,0));d=ImageDraw.Draw(ov);x,y=center
 for i in range(8,0,-1):
  rx=radius*i//8; ry=radius*i//16; aa=int(alpha*(1-i/9)**1.35)
  d.ellipse((x-rx,y-ry,x+rx,y+ry),fill=c(color,aa))
 im.alpha_composite(ov)
def beam(im,points,color,alpha=28):
 ov=Image.new('RGBA',im.size,(0,0,0,0));ImageDraw.Draw(ov).polygon(points,fill=c(color,alpha));im.alpha_composite(ov)

def floor(im,p,kind=0):
 d=ImageDraw.Draw(im);d.rectangle((0,82,479,269),fill=p[3])
 # irregular, offset courses; hand-selected nonuniform spacing and bevels
 rows=[(89,[0,38,87,143,208,263,325,386,448]),(119,[0,52,104,166,225,287,343,411]),(151,[0,32,101,158,218,276,339,398,461]),(184,[0,63,121,183,238,301,371,432]),(218,[0,46,112,172,235,295,358,419,473]),(250,[0,57,129,197,256,327,397,454])]
 for yi,(y,xs) in enumerate(rows):
  d.line((0,y,479,y),fill=p[5],width=2)
  for x in xs:
   d.line((x,y+2,x,min(y+29,269)),fill=p[5],width=1)
   d.line((x+2,y+3,min(x+20,479),y+3),fill=p[4],width=1)
  # grouped abrasion clusters in selected stones; avoid uniform noise
  for j,x in enumerate(xs[1:-1]):
   if (j+yi+kind)%3==0:
    d.polygon([(x+8,y+9),(x+15,y+7),(x+20,y+11),(x+16,y+14),(x+9,y+13)],fill=p[4])
    d.line((x+9,y+9,x+14,y+8),fill=p[9],width=1)
 # lower foreground plane adds depth but leaves 3/4 of floor readable
 d.polygon([(0,249),(71,240),(146,250),(219,242),(294,250),(366,241),(430,249),(480,242),(480,270),(0,270)],fill='#1b252c' if kind<3 else '#15232b')
 d.line((1,249,69,241,143,250,217,243),fill=p[5],width=2)
def wall(im,p,top=84):
 d=ImageDraw.Draw(im);d.rectangle((0,0,479,top),fill=p[2]);d.rectangle((0,0,479,5),fill=p[9])
 for y,starts in [(18,[8,59,117,181,244,306,369,432]),(40,[28,92,151,215,278,341,401,463]),(62,[6,69,134,196,258,321,386,449])]:
  d.line((0,y,479,y),fill=p[5],width=2)
  for x in starts:
   d.line((x,y+2,x,min(y+19,top-4)),fill=p[5],width=1);d.line((x+2,y+3,x+23,y+3),fill=p[9],width=1)
 d.rectangle((0,top-9,479,top+2),fill=p[8]);d.line((0,top-9,479,top-9),fill=p[9],width=2);d.line((0,top+2,479,top+2),fill=p[5],width=2)
def flame(d,x,y,p):
 d.rectangle((x-7,y+5,x+7,y+13),fill=p[10]);d.rectangle((x-4,y+1,x+4,y+9),fill=p[7]);d.line((x-3,y+2,x-3,y+7),fill=p[9],width=2)
 d.polygon([(x-5,y+2),(x-2,y-7),(x,y-11),(x+1,y-3),(x+5,y),(x+3,y+5),(x-3,y+5)],fill=p[7]);d.polygon([(x-1,y+1),(x,y-4),(x+3,y+1),(x+2,y+4),(x-1,y+4)],fill='#ffe5a0')
def crack(d,x,y,p):
 pts=[(x,y),(x+7,y+7),(x+4,y+15),(x+12,y+23),(x+9,y+32)];d.line(pts,fill=p[5],width=2);d.line([(a-1,b) for a,b in pts[:-1]],fill=p[9],width=1)
def arch(d,x,y,p,span=84):
 # stepped 3/4 masonry arch, dark opening and lintel stones
 d.rectangle((x-span//2,y+27,x-span//2+13,y+91),fill=p[10]);d.rectangle((x+span//2-13,y+27,x+span//2,y+91),fill=p[10])
 d.pieslice((x-span//2,y-14,x+span//2,y+span),180,360,fill=p[8],outline=p[9],width=3)
 d.rectangle((x-span//2,y+span//2-14,x-24,y+91),fill=p[8]);d.rectangle((x+24,y+span//2-14,x+span//2,y+91),fill=p[8])
 d.pieslice((x-27,y-5,x+27,y+49),180,360,fill=p[10],outline=p[9],width=2);d.rectangle((x-27,y+22,x+27,y+91),fill=p[10])
 d.line((x-span//2+5,y+26,x-span//2+5,y+87),fill=p[9],width=2);d.line((x+span//2-5,y+26,x+span//2-5,y+87),fill=p[5],width=2)
 for xx in range(x-span//2+12,x+span//2-8,15):d.line((xx,y+12,xx,y+19),fill=p[5],width=2)
 d.polygon([(x-8,y-10),(x,y-18),(x+8,y-10),(x+5,y),(x-5,y)],fill=p[7]);d.rectangle((x-1,y-8,x+1,y-3),fill=p[6])
def make_room(name,p):
 im=Image.new('RGBA',(480,270),p[1]);d=ImageDraw.Draw(im)
 # background atmospheric gradient, then room-specific back-plane
 for y in range(0,270,3):
  k=y/270; base=tuple(int(int(p[1][i:i+2],16)*(1-k*.22)+int(p[2][i:i+2],16)*k*.22) for i in (1,3,5));d.rectangle((0,y,479,y+2),fill=base)
 if name!='03_gloom_cavern':wall(im,p,84)
 floor(im,p,int(name[:2]))
 # top and side occlusion create a clear center runway
 d.polygon([(0,0),(24,0),(42,35),(50,83),(0,88)],fill=p[2]);d.polygon([(479,0),(455,0),(438,37),(430,83),(479,88)],fill=p[2])
 # room-specific art follows below; all silhouettes stay on perimeter or back plane.
 if name=='00_entrance':
  arch(d,240,17,p,184)
  # carved gate leaf and brass ribs
  d.polygon([(166,70),(240,48),(314,70),(309,110),(171,110)],fill='#152530');d.polygon([(174,73),(240,55),(306,73),(302,106),(178,106)],fill='#223740')
  for x in (185,199,281,295):d.line((x,70,x,108),fill=p[7],width=3);d.line((x+2,73,x+2,105),fill=p[4],width=1)
  d.rectangle((237,72,243,107),fill=p[10]);d.rectangle((239,81,241,102),fill=p[6])
  for x in (96,382):
   d.rectangle((x-22,33,x+22,118),fill=p[10]);d.rectangle((x-17,37,x+17,114),fill=p[8]);d.rectangle((x-23,34,x+23,43),fill=p[9]);d.rectangle((x-20,103,x+20,113),fill=p[9])
   d.polygon([(x,55),(x+9,72),(x,89),(x-9,72)],fill=p[7]);d.polygon([(x,62),(x+4,72),(x,81),(x-4,72)],fill=p[6])
  for i in range(6):
   y=82+i*15;ind=50-i*7;d.rectangle((ind,y,479-ind,y+15),fill='#293940');d.rectangle((ind,y,479-ind,y+5),fill='#4b5b5c');d.line((ind+2,y+1,478-ind,y+1),fill=p[9],width=1)
  flame(d,143,76,p);flame(d,337,76,p)
  for x,y in ((36,145),(432,140),(81,208),(386,201),(118,183),(352,222)):crack(d,x,y,p)
  glow(im,(240,94),175,p[6],35);glow(im,(143,70),65,p[7],25);glow(im,(337,70),65,p[7],25)
 elif name=='01_dungeon':
  # recessed cell bay with battered frame and hand-set iron bars
  d.rectangle((22,15,157,115),fill=p[10]);d.rectangle((29,20,150,110),fill=p[8]);d.rectangle((38,27,141,104),fill='#172229');d.rectangle((42,31,137,99),fill='#202c30')
  for x in range(47,140,15):d.rectangle((x,32,x+3,98),fill='#111b20');d.line((x+1,34,x+1,94),fill='#9b9b83',width=1)
  d.rectangle((35,100,145,108),fill=p[9]);d.ellipse((84,43,96,55),outline=p[9],width=2);d.line((90,54,90,75),fill='#89918b',width=2)
  for x in (9,162,316,437):
   d.rectangle((x,25,x+39,83),fill=p[8]);d.rectangle((x+4,30,x+35,79),fill=p[2]);d.line((x+5,42,x+34,42),fill=p[5],width=2);d.line((x+20,43,x+20,61),fill=p[5],width=2);d.line((x+9,67,x+27,61,x+33,72),fill='#1d292d',width=2)
  flame(d,193,48,p);flame(d,390,48,p)
  # wall seep marks and margin puddles
  for x,y in ((70,113),(83,119),(395,110),(405,117),(31,162),(445,163)): d.polygon([(x,y),(x+11,y+3),(x+18,y+10),(x+6,y+11)],fill='#27474d')
  for x,y,w in ((8,153,69),(406,152,61)):
   d.polygon([(x,y+9),(x+16,y),(x+w-9,y+3),(x+w,y+14),(x+w-12,y+22),(x+12,y+20)],fill='#17343e');d.line((x+11,y+7,x+35,y+4,x+49,y+8),fill='#79aca4',width=2)
  d.rectangle((102,187,147,222),fill=p[10]);d.rectangle((106,184,143,214),fill='#705238');d.line((108,188,139,209),fill='#b28b55',width=2);d.line((108,209,140,188),fill='#322a23',width=2)
  for x,y in ((86,230),(120,233),(353,216),(394,225)):d.line((x,y,x+23,y-5),fill='#8b714f',width=3)
  glow(im,(193,60),72,p[7],30);glow(im,(391,61),68,p[7],27)
 elif name=='02_goblin_hold':
  # old wall is partly occluded by an inhabited, pieced-together timber palisade
  for x,h in ((17,58),(39,53),(69,67),(397,55),(426,68),(456,53)):
   d.polygon([(x,83-h),(x+7,75-h),(x+14,83-h),(x+14,90),(x,90)],fill='#30231e');d.polygon([(x+2,81-h),(x+7,77-h),(x+12,81-h),(x+12,88),(x+2,88)],fill=p[11]);d.line((x+4,80-h,x+4,85),fill=p[12],width=2)
  d.line((22,42,88,80),fill='#39281f',width=9);d.line((25,42,88,74),fill=p[12],width=2);d.line((12,77,80,39),fill='#3c291f',width=8);d.line((16,73,76,41),fill=p[12],width=2)
  d.rectangle((81,25,86,84),fill='#483225');d.line((83,26,83,78),fill='#ad8658',width=1);d.polygon([(86,28),(132,33),(120,58),(86,51)],fill=p[13]);d.polygon([(92,36),(100,39),(95,46),(103,45),(110,40),(115,50)],fill=p[12])
  # forge fire, ringed charcoal, weapon rack and scuffed crates occupy outer edge
  d.ellipse((333,138,445,179),fill='#28251e');d.ellipse((340,136,438,170),fill=p[8]);d.ellipse((351,140,427,163),fill='#33261f')
  d.polygon([(376,158),(371,143),(382,126),(390,143),(402,151),(396,161)],fill=p[7]);d.polygon([(383,154),(384,141),(390,136),(395,153)],fill='#ffd079')
  for x in (363,385,408,427):d.line((x,121,x+3,87),fill='#302d26',width=4);d.polygon([(x-6,89),(x+1,77),(x+7,89),(x+2,94)],fill='#78735f');d.line((x-3,88,x+2,82),fill=p[12],width=1)
  for x,y in ((23,175),(76,193),(431,190)):
   d.rectangle((x,y+9,x+39,y+34),fill='#36291f');d.rectangle((x+3,y+3,x+36,y+28),fill=p[11]);d.line((x+4,y+5,x+35,y+5),fill=p[12],width=2);d.rectangle((x+17,y+12,x+23,y+20),fill='#77715d');d.rectangle((x+19,y+14,x+21,y+18),fill=p[7])
  for x,y in ((110,136),(127,143),(302,133),(289,141),(65,227),(403,232)):
   d.ellipse((x,y,x+8,y+4),fill='#27241f');d.ellipse((x+9,y+4,x+13,y+7),fill='#27241f')
  glow(im,(385,150),100,p[7],39);glow(im,(107,45),56,p[13],15)
 elif name=='03_gloom_cavern':
  # scalloped roof silhouette and irregular flank shelves make an organic cave, not a recolored dungeon.
  d.polygon([(0,0),(479,0),(479,46),(450,42),(430,65),(401,47),(378,71),(353,49),(329,74),(301,48),(278,71),(247,54),(220,77),(194,51),(170,69),(143,46),(118,66),(89,46),(61,69),(35,49),(17,67),(0,55)],fill=p[2])
  for x,y,w in ((11,22,63),(81,14,73),(166,28,53),(232,13,64),(323,22,68),(411,17,58)):
   d.polygon([(x,y),(x+w,y),(x+w-7,y+10),(x+w-15,y+10),(x+w-22,y+21),(x+w-31,y+16),(x+w-39,y+26),(x+9,y+20)],fill='#253b4b');d.line((x+5,y+2,x+w-8,y+2),fill=p[9],width=2);d.line((x+w-24,y+13,x+w-37,y+23),fill=p[5],width=2)
  # side pools, stepped banks, crystal growth and large shelf-like basalt planes
  for pts in [[(0,137),(18,127),(55,132),(78,145),(68,166),(37,171),(12,163)],[(407,130),(440,119),(472,133),(480,150),(460,170),(426,164),(411,149)]]:
   d.polygon(pts,fill='#112f3b');d.polygon([(x+3,y+8) for x,y in pts],fill='#1c6471');d.line([(x+8,y+4) for x,y in pts[:4]],fill='#57c9bd',width=2)
  # faceted mineral spikes, with dark edge, cyan mid plane, mint key light
  def spike(x,y,h,col):
   d.polygon([(x,y+h),(x+3,y+7),(x+8,y),(x+15,y+5),(x+18,y+h),(x+10,y+h+4)],fill='#102b3a');d.polygon([(x+3,y+h),(x+6,y+8),(x+9,y+3),(x+12,y+9),(x+14,y+h)],fill=col);d.line((x+6,y+h-3,x+8,y+8),fill=p[12],width=2);d.rectangle((x+8,y+3,x+9,y+7),fill='#ddfff0')
  for x,y,h,col in ((28,116,35,p[6]),(61,139,26,p[13]),(418,116,39,p[6]),(448,140,29,p[13]),(114,79,22,p[13]),(355,83,24,p[6])):spike(x,y,h,col)
  # shelf fungi with clear stems, cap bands, underside gills and tiny spore glints
  for x,y in ((96,101),(127,117),(378,100),(346,117),(35,184),(447,183)):
   d.rectangle((x+7,y+7,x+11,y+23),fill='#35747a');d.line((x+8,y+9,x+8,y+20),fill='#8ddcc9',width=1);d.polygon([(x,y+9),(x+3,y+3),(x+8,y),(x+14,y+2),(x+19,y+9),(x+16,y+12),(x+3,y+12)],fill='#163746');d.polygon([(x+3,y+8),(x+5,y+4),(x+9,y+3),(x+14,y+5),(x+16,y+8)],fill=p[11]);d.line((x+4,y+10,x+14,y+10),fill=p[12],width=1);d.rectangle((x+6,y+5,x+8,y+6),fill='#e2fff5');d.rectangle((x+13,y+7,x+14,y+7),fill='#e2fff5')
  # deliberate shaft of reflected water light through dust; center remains traversable
  glow(im,(237,124),205,p[6],45);glow(im,(59,151),87,p[6],27);glow(im,(434,149),90,p[6],25)
  beam(im,[(192,0),(220,0),(180,111),(113,144)],p[6],24);beam(im,[(312,0),(337,0),(390,129),(332,153)],p[6],20)
 elif name=='04_necropolis':
  # formally measured crypt bay with paired piers and deep nave
  d.polygon([(0,0),(100,0),(117,96),(0,101)],fill='#222331');d.polygon([(480,0),(380,0),(362,96),(480,101)],fill='#222331')
  for x in (75,142,338,405):
   d.rectangle((x-21,21,x+21,109),fill='#1a1927');d.rectangle((x-15,28,x+15,103),fill=p[8]);d.rectangle((x-23,22,x+23,32),fill=p[9]);d.rectangle((x-19,97,x+19,107),fill=p[9]);d.line((x-8,39,x-8,86),fill='#a39aa8',width=2);d.line((x+8,39,x+8,84),fill='#292736',width=2);d.polygon([(x,48),(x+7,61),(x,73),(x-7,61)],fill='#8f8069');d.rectangle((x-1,59,x+1,63),fill='#f0d394')
  # side sarcophagi, hand-detailed lids and unique seal emblems
  def tomb(x,y,w):
   d.polygon([(x,y+13),(x+11,y),(x+w-8,y),(x+w,y+12),(x+w-5,y+39),(x+5,y+39)],fill='#242432');d.polygon([(x+4,y+11),(x+12,y+3),(x+w-10,y+3),(x+w-4,y+11),(x+w-8,y+20),(x+7,y+20)],fill='#6a6574');d.line((x+13,y+5,x+w-13,y+5),fill='#c0b0a4',width=2);d.rectangle((x+10,y+21,x+w-10,y+34),fill='#484653');d.rectangle((x+15,y+24,x+w-15,y+31),fill='#252a36');d.polygon([(x+w//2,y+22),(x+w//2+7,y+27),(x+w//2,y+33),(x+w//2-7,y+27)],fill='#b09970');d.rectangle((x+w//2-1,y+26,x+w//2+1,y+29),fill='#f3d797')
   for bx in (x+3,x+w-7):d.rectangle((bx,y+35,bx+4,y+42),fill='#918b95')
  tomb(15,139,65);tomb(92,190,59);tomb(402,140,63);tomb(339,191,61)
  d.rectangle((208,72,272,108),fill='#272634');d.rectangle((213,68,267,99),fill='#595564');d.rectangle((218,65,262,74),fill='#8f8995');d.polygon([(240,67),(250,84),(240,98),(230,84)],fill='#a99a78');d.rectangle((238,81,242,87),fill='#f2da9c')
  for x in (111,369):flame(d,x,74,p)
  glow(im,(240,89),145,p[6],28);glow(im,(111,76),55,p[7],20);glow(im,(369,76),55,p[7],20)
 elif name=='05_abyss':
  # wall fractures toward a void; silhouette chunks are offset and broken instead of a regular arch
  d.polygon([(0,0),(135,0),(155,21),(143,47),(166,70),(148,95),(0,92)],fill='#22213a');d.polygon([(480,0),(345,0),(326,20),(340,45),(315,72),(333,95),(480,92)],fill='#22213a')
  for x,y,w in ((8,14,46),(62,27,54),(5,62,69),(379,18,56),(414,55,51),(365,72,84)):
   d.polygon([(x,y),(x+w,y),(x+w-8,y+17),(x+w-21,y+16),(x+w-25,y+27),(x+2,y+27)],fill='#393650');d.line((x+2,y+3,x+w-8,y+3),fill='#827a96',width=2);crack(d,x+w//2,y+7,p)
  # jagged rift: deep shadow, violet edge and a narrow cyan-white energy fracture
  d.polygon([(211,3),(237,17),(224,36),(248,54),(230,74),(251,94),(231,113),(250,132),(228,151),(253,170),(235,185),(245,207),(217,220),(196,206),(208,189),(187,171),(207,152),(191,131),(211,110),(195,90),(217,70),(201,51),(220,31)],fill='#111020')
  d.polygon([(219,12),(231,26),(216,43),(238,58),(222,76),(241,96),(223,115),(240,132),(220,151),(245,168),(226,181),(234,201),(214,209),(207,192),(220,173),(203,153),(219,134),(201,114),(220,95),(205,74),(224,56),(210,40),(226,24)],fill='#49325f')
  pts=[(226,25),(215,42),(231,58),(218,76),(235,95),(217,115),(234,132),(214,152),(236,169),(219,182),(226,196)];d.line(pts,fill='#aa68c4',width=3);d.line([(x-2,y) for x,y in pts],fill='#67c8cf',width=1);d.line([(216,45),(207,52),(201,59)],fill='#e5aad9',width=2);d.line([(221,115),(232,121),(239,128)],fill='#e5aad9',width=2)
  # side plinths and broken standing stones frame an open boss arena; central floor is not cluttered
  for x,y,h in ((34,131,71),(85,166,49),(356,134,73),(420,173,50)):
   d.polygon([(x,y+h),(x+5,y+10),(x+11,y),(x+23,y+7),(x+27,y+h)],fill='#25223f');d.polygon([(x+4,y+h-4),(x+8,y+13),(x+13,y+5),(x+21,y+11),(x+23,y+h-4)],fill='#494361');d.line((x+9,y+18,x+9,y+h-9),fill='#85799d',width=2);d.line((x+21,y+20,x+19,y+h-12),fill='#302b48',width=2);d.rectangle((x-4,y+h-2,x+31,y+h+5),fill='#413954');d.line((x-3,y+h-1,x+30,y+h-1),fill='#827493',width=2)
  d.arc((132,95,348,250),198,338,fill='#5e4775',width=3);d.arc((147,107,333,233),205,330,fill='#9a61b2',width=2)
  for x,y in ((164,171),(199,188),(280,184),(318,164),(157,151),(329,140)):
   d.polygon([(x,y-5),(x+3,y),(x,y+5),(x-3,y)],fill='#a679bf');d.rectangle((x-1,y-1,x+1,y+1),fill='#efb4d5')
  glow(im,(224,104),170,p[6],35);glow(im,(220,129),90,'#cc76cf',35);beam(im,[(207,0),(225,0),(181,157),(145,183)],p[6],19);beam(im,[(231,0),(249,0),(307,151),(270,178)],'#d78abd',11)
 # final floor edge texture, cracks and contact patches outside the central lane
 for x,y in ((39,204),(433,202),(95,232),(389,229)): crack(d,x,y,p)
 return im

def main():
 OUT.mkdir(parents=True,exist_ok=True);manifest={'schema':'abyssal-room-backdrops-v1','source':'hand-authored Pillow pixel illustration; no external source imagery is embedded in runtime assets','canvas':[960,540],'source_canvas':[480,270],'scale':'2x nearest neighbor','files':[]};thumb=[]
 for name,p in P.items():
  im=make_room(name,p);dest=OUT/f'{name}_room.png';im.resize((960,540),Image.Resampling.NEAREST).save(dest)
  manifest['files'].append({'id':name,'label':p[0],'file':str(dest.relative_to(ROOT)),'size':[960,540],'sha256':hashlib.sha256(dest.read_bytes()).hexdigest(),'mode':'RGBA','description':'Original layered room composition: rear architectural plane, open center lane, distinctive foreground/side props, material clusters and restrained light pools.'})
  thumb.append((p[0],im.convert('RGB')))
 (OUT/'room_manifest.json').write_text(json.dumps(manifest,indent=2,ensure_ascii=False)+'\n')
 sheet=Image.new('RGB',(1440,588),(12,18,25));d=ImageDraw.Draw(sheet)
 for i,(label,im) in enumerate(thumb):
  x=(i%3)*480;y=(i//3)*294+24;d.rectangle((x,y-24,x+479,y),fill='#111a25');d.text((x+10,y-19),label,fill='#e9d397');sheet.paste(im,(x,y))
 sheet.save(OUT/'room_contact_sheet.png')
 print(f'Generated {len(thumb)} original room backdrops at 960x540 in {OUT}')
if __name__=='__main__':main()
