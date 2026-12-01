"""Create the original anchored campfire base and eight hand-authored flame cels."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / "godot/Assets/Art/SunlitCamp/Firepit/firepit.png"
OUT = ROOT / "godot/Assets/Art/SunlitCamp/Firepit"
W, H, FRAMES = 95, 83, 8
NATIVE_W, NATIVE_H = 24, 21

# Pixel contours are deliberately chunky, with a fixed bed of coals and shifting
# tongues. Each outline and inset is authored independently for a readable loop.
SILHOUETTES = [
 [(28,54),(29,47),(32,43),(31,38),(35,35),(34,29),(39,25),(41,17),(45,23),(47,30),(51,25),(54,19),(56,28),(61,34),(64,41),(67,48),(67,54)],
 [(28,54),(28,48),(32,43),(34,37),(33,32),(38,27),(42,24),(44,16),(48,23),(49,30),(53,27),(57,22),(58,31),(63,37),(66,45),(67,54)],
 [(28,54),(29,47),(34,44),(33,38),(37,34),(38,27),(43,23),(45,18),(48,25),(50,32),(55,28),(58,23),(59,32),(64,39),(67,47),(66,54)],
 [(28,54),(29,48),(32,43),(35,38),(34,32),(40,28),(42,21),(46,17),(48,25),(51,31),(54,27),(58,22),(60,33),(64,39),(67,47),(66,54)],
 [(28,54),(28,48),(32,43),(31,37),(36,33),(39,28),(43,24),(44,17),(48,24),(49,31),(53,27),(57,21),(59,31),(64,38),(67,46),(67,54)],
 [(28,54),(29,48),(33,44),(33,39),(37,34),(36,29),(42,24),(46,18),(48,25),(51,32),(55,27),(57,22),(60,33),(64,40),(67,47),(66,54)],
 [(28,54),(28,48),(32,43),(34,37),(33,32),(39,27),(42,23),(45,17),(48,25),(50,32),(54,28),(58,23),(59,32),(64,39),(67,47),(67,54)],
 [(28,54),(29,47),(32,43),(31,38),(35,34),(39,28),(43,24),(45,17),(48,24),(49,31),(54,27),(57,21),(59,31),(64,39),(67,47),(66,54)],
]


def make_frame(i):
    im = Image.new("RGBA", (W,H), (0,0,0,0))
    d = ImageDraw.Draw(im)
    shape = SILHOUETTES[i]
    # Shift and stretch the upper contour on each beat while pinning its coals.
    # This makes each silhouette a clear pose, rather than a palette-only flicker.
    lean = (-3, -1, 2, 3, 1, -2, -3, 2)[i]
    lift = (0, 2, -1, 1, 3, 0, -2, 1)[i]
    shape = [(x + round(lean * max(0, 54-y) / 39), y + round(lift * max(0, 54-y) / 39)) for x,y in shape]
    # Ember-red lower rim adds contrast against the wood without a soft glow.
    d.polygon([(x,y+2) for x,y in shape], fill="#9d321f")
    d.polygon(shape, fill="#e84d20")
    # Orange body follows a slightly offset contour so the fire does not read as
    # a symmetric stack of nested triangles.
    orange = [(32,52),(33,45),(37,40),(37,34),(42,29),(45,24),(48,32),(52,35),(56,30),(60,37),(63,45),(64,52)]
    shift = (-1,0,1,0,1,-1,0,1)[i]
    d.polygon([(x+shift,y) for x,y in orange], fill="#ff9c21")
    # Golden heart is a compact, sharply stepped ribbon that subtly migrates.
    gold = [(37,52),(38,46),(42,42),(41,37),(46,33),(48,28),(51,35),(53,41),(57,37),(60,43),(61,52)]
    d.polygon([(x-shift,y) for x,y in gold], fill="#ffdc57")
    cores = [
      [(43,52),(43,47),(46,43),(45,39),(49,35),(51,41),(53,45),(55,41),(57,46),(57,52)],
      [(42,52),(43,47),(46,43),(47,38),(50,34),(52,40),(54,44),(56,41),(58,47),(58,52)],
      [(43,52),(44,47),(47,43),(46,39),(50,35),(52,42),(54,46),(56,42),(58,47),(58,52)],
      [(42,52),(43,47),(46,42),(47,37),(50,34),(52,41),(55,45),(57,41),(59,47),(59,52)],
    ]
    d.polygon(cores[i%4], fill="#fff0a0")
    # A few ember pixels lift off on different beats; no blur or particle shader.
    sparks = [[(38,25),(61,29)],[(42,22)],[(36,31),(62,27)],[(53,18)],[(39,27),(61,24)],[(44,20)],[(35,29),(58,27)],[(51,19),(63,34)]][i]
    for x,y in sparks:
        d.point((x,y), fill="#ffd452")
        if i % 2 == 0:
            d.point((x,y-1), fill="#ff9c21")
    return im


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    base = Image.open(SOURCE).convert("RGBA")
    # Remove the original flame's saturated high-red pixels above the ember bed;
    # keep the crossed logs, coals, and stones unchanged and precisely registered.
    for y in range(H):
        for x in range(W):
            r,g,b,a = base.getpixel((x,y))
            # Clear the original fire's whole central silhouette, including its
            # dark outline; leave the fuel logs and stone ring below and beside it.
            if (26 <= x <= 69 and y < 50) or (y < 55 and a and r > 235 and g < 215):
                base.putpixel((x,y),(0,0,0,0))
    base.resize((NATIVE_W, NATIVE_H), Image.Resampling.NEAREST).save(OUT / "firepit_base.png")
    sheet = Image.new("RGBA", (NATIVE_W*FRAMES,NATIVE_H), (0,0,0,0))
    for i in range(FRAMES):
        cel = make_frame(i).resize((NATIVE_W,NATIVE_H), Image.Resampling.NEAREST)
        sheet.alpha_composite(cel, (NATIVE_W*i,0))
    sheet.save(OUT / "flame_cels.png")
    # Convenient review sheet at 3x nearest-neighbor scale.
    preview = Image.new("RGBA", (W*4,H*2))
    for i in range(FRAMES):
        preview.alpha_composite(make_frame(i), ((i%4)*W,(i//4)*H))
    preview.resize((W*12,H*6), Image.Resampling.NEAREST).save(Path("/tmp/campfire_cels.png"))

if __name__ == "__main__": main()
