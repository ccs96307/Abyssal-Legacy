"""Quarter profile: project the chest's depth independently of the jaw face."""
from PIL import Image, ImageDraw

# Shape is authored on the original 82px-wide open pose; front jaw and brass
# rims are still sampled from the asset rather than invented a second time.
FACE_X_LEFT, FACE_X_RIGHT = 36, 92
FACE_CENTER_X = (FACE_X_LEFT + FACE_X_RIGHT) / 2
SIDE_DEPTH = 24
FOOT_LINE = 96


def side_profile(front, direction, *, scale, offset_x, offset_y):
    cell = Image.new("RGBA", front.size)
    draw = ImageDraw.Draw(cell)
    side = -1 if direction == "east" else 1
    squash = .67
    facing_axis = 64 - side * 6.5

    def project(x, y, depth):
        # Depth recedes upward about a quarter as far as it recedes sideways.
        return (round(facing_axis + (x - FACE_CENTER_X) * squash * scale +
                      side * (depth * SIDE_DEPTH * scale - offset_x)),
                round(FOOT_LINE + (y - FOOT_LINE - depth * 8) * scale + offset_y))

    edge_x = FACE_X_LEFT if direction == "east" else FACE_X_RIGHT

    def panel(colour, points, lid=False):
        inset = -2.1 if lid else 0
        draw.polygon([project(edge_x + (dx + inset) * side, y, depth) for dx, y, depth in points], fill=colour)

    def seams(colour, points, lid=False, width=1):
        inset = -2.1 if lid else 0
        draw.line([project(edge_x + (dx + inset) * side, y, depth) for dx, y, depth in points],
                  fill=colour, width=max(1, round(width*scale)))

    ink = "#291916"
    base = 80.7
    sill = 62.25
    back = 54.2
    # The inside wall and recessed hinge sit behind the open side of the maw.
    # The face and cheek cover their edges, so dungeon tiles never show through.
    panel("#2b1918", [(-1.6, 40.4, 0), (0, 41.1, .25), (0, 46.5, .65),
                      (0, 49.6, .98), (0, back + 1, 1), (0, sill + .4, 0)])
    panel("#3c2620", [(-.85, 44.7, .34), (0, 46.5, .64), (0, 50.8, .98),
                      (0, 52.3, .98), (0, 48.8, .65), (0, 47.4, .34)])
    # Near cheek continues from the front rim to the rear hinge. This plane
    # never covers the front aperture and tracks the base during the lunge.
    panel(ink, [(0,sill,0), (0,back,1), (0,base-7,1), (0,base,0)])
    panel("#603a28", [(0,sill+.8,.03),(0,back+.8,.96),(0,base-7.85,.96),(0,base-.79,.03)])
    for y, color in ((64.4,"#6e442d"), (67.5,"#4c2c24"), (70.1,"#774a31"),
                     (73.1,"#6f402c"), (76.2,"#4d2d23"), (78.1,"#835135")):
        seams(color, [(0,y,.03),(0,y+.6,.38),(0,y-.3,.64),(0,y+.2,.97)], width=1.6)
    seams("#ad773b", [(0,sill+.15,.01),(0,back-.25,.98)], width=1.3)
    seams("#563122", [(0,sill+2.5,.01),(0,back+2.2,.98)], width=1.0)
    for depth in (.13,.82):
        seams("#39261e", [(0,sill+2.4,depth),(0,base-.75,depth)], width=3.7)
        seams("#a06a35", [(0,sill+2.6,depth),(0,base-2,depth)], width=2.1)
        seams("#bb8549", [(0,sill+3.0,depth-.022),(0,base-3,depth-.022)], width=.7)
    # Interior lining ties each visible hinge, corner and rim into the dark
    # cavity. Draw the lid side separately so opening the maw exposes depth.
    cap_y = 35.7
    hinge_y = 52.0
    crest = cap_y - 8.6
    panel(ink, [(0, cap_y-3.8, 0), (-1.0, crest+.7, .23), (-.8, crest, .46),
                (0, crest+3, .73), (0, cap_y+1.9, .94), (0, hinge_y, 1),
                (0, cap_y+9.6, .24), (0, cap_y+6, 0)], lid=True)
    panel("#65412e", [(0, cap_y-2.7, .01), (-.8, crest+1.65, .23), (-.6, crest+1, .46),
                      (0, crest+4, .72), (0, cap_y+2.8, .92), (0, hinge_y-1.35, .96),
                      (0, cap_y+8.1, .24), (0, cap_y+4.8, .03)], lid=True)
    panel("#3e281f", [(0, cap_y+4.6, .04), (0, cap_y+4.2, .28), (0, cap_y+5.6, .54),
                      (0, hinge_y-2.95, .87), (0, hinge_y-1.1, .96), (0, cap_y+8.4, .24)], lid=True)
    seams("#805437", [(0,cap_y-2.1,.04),(-.6,crest+2.2,.23),(-.6,crest+1.9,.43),
                      (0,crest+4.33,.69),(0,cap_y+3.15,.91)], True, 1.38)
    seams("#8b5c37", [(0,cap_y+3,.04),(0,cap_y+2.3,.30),(0,cap_y+4.85,.68),(0,hinge_y-1.9,.96)], True, 1.0)
    seams("#4a3023", [(0,cap_y+1.82,.07),(0,cap_y+1.17,.29),(0,cap_y+3.55,.68),(0,hinge_y-3.2,.9)], True, .83)
    for depth in (.24, .74):
        upper = crest+1.7 if depth < .5 else crest+4.2
        lower = cap_y+7.0 if depth < .5 else cap_y+12.2
        seams("#41291d", [(0,upper,depth),(0,lower,depth)], True, 3.05)
        seams("#9b6936", [(0,upper,depth),(0,lower-.6,depth)], True, 1.73)
        seams("#bc8649", [(0,upper+.8,depth-.014),(0,lower-1.6,depth-.014)], True, .62)
    # Hinge hardware bridges the side of the lid and the back rim while the
    # jaw opens. Its darkest edge separates it from the interior teeth.
    panel("#2a1a16", [(-.7,49.7,.947),(0,49.5,1.016),(0,56.1,1.008),(-.4,56.7,.945)])
    seams("#a4743d", [(0,51.1,.956),(0,55.0,.956)], width=1.7)
    # Warp only the front surface, including the already joined jaws, to the
    # shared side-panel corner. This keeps the tooth roots on their lip.
    original_x = 64 + offset_x
    new_x = facing_axis - side * offset_x
    warped = front.transform(front.size, Image.Transform.AFFINE,
                             (1/squash, 0, original_x - new_x/squash, 0, 1, 0),
                             resample=Image.Resampling.NEAREST)
    cell.alpha_composite(warped)
    return cell
