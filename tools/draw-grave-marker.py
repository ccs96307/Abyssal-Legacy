"""Draw the original pixel-art grave marker used by world props."""
from pathlib import Path
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[1]
image = Image.new("RGBA", (48, 48))
draw = ImageDraw.Draw(image)
def polygon(points, color):
    draw.polygon(points, fill=color)
def line(points, color):
    draw.line(points, fill=color)
# Low stone plinth, with a recessed upright slab.
polygon([(5,38),(13,34),(35,34),(43,38),(43,42),(36,45),(11,45),(5,42)], "#303740")
polygon([(6,38),(14,35),(35,35),(41,38),(34,41),(12,41)], "#727e87")
polygon([(12,41),(34,41),(41,38),(41,41),(34,44),(12,44)], "#4b5661")
polygon([(14,37),(14,14),(19,8),(29,8),(35,14),(35,37),(30,39),(18,39)], "#303740")
polygon([(16,36),(16,15),(20,10),(28,10),(32,15),(32,36),(28,38),(18,38)], "#78838b")
polygon([(28,10),(33,15),(33,36),(29,38),(29,16)], "#4e5963")
line([(17,32),(17,16),(21,11),(27,11)], "#a5afb0")
# Carved funerary cross and inscription grooves.
polygon([(22,16),(25,16),(25,20),(28,20),(28,23),(25,23),(25,29),(22,29),(22,23),(19,23),(19,20),(22,20)], "#46515b")
line([(23,17),(23,21),(20,21)], "#a1a9aa")
line([(19,32),(27,32)], "#525d66")
line([(20,34),(25,34)], "#525d66")
line([(8,40),(11,41)], "#a0a4a0")
path = root / "godot/Assets/Art/Landmarks/GraveMarker.png"
image.save(path)
