"""Clean, compact native-pixel Goblin Archer cells for the creature atlas."""
from __future__ import annotations

from PIL import Image, ImageDraw

CELL = 128
FOOT_Y = 96

# LPC rows are south, west, east, north. Values are pixels from cel top-left.
RELEASE_POINTS = {
    "north": (59, 72),
    "west": (45, 72),
    "east": (83, 72),
    "south": (74, 72),
}


def _body(direction: str, action: str, frame: int) -> Image.Image:
    image = Image.new("RGBA", (CELL, CELL))
    draw = ImageDraw.Draw(image)
    ink = (38, 43, 34, 255)
    shade = (70, 91, 49, 255)
    skin = (128, 151, 80, 255)
    skin_light = (184, 197, 122, 255)
    skin_shadow = (77, 111, 62, 255)
    hood = (48, 65, 43, 255)
    hood_light = (88, 112, 61, 255)
    cloth = (71, 92, 53, 255)
    cloth_lit = (111, 124, 67, 255)
    leather = (84, 58, 39, 255)
    leather_lit = (145, 102, 59, 255)
    gold = (207, 167, 81, 255)
    walking = action == "walk"
    gait = ((0, 0, 0, 0), (2, -1, -1, 0), (1, 0, 0, -1), (-1, 0, 2, -1))[frame % 4] if walking else (0, 0, 0, 0)
    left_dx, left_dy, right_dx, right_dy = gait
    recoil = 1 if action == "hit" else 0
    hood_shift = (1 if frame % 2 else 0) if walking else (1 if action in ("attack", "charge") and frame > 0 else 0)
    lean = 1 if action in ("attack", "charge") and frame in (1, 2) else -1 if action == "hit" else 0

    # Four authored cardinal silhouettes share one planted baseline. Every edge is
    # drawn on the 128px cel grid with stepped whole pixels and no resampling.
    if direction in ("south", "north"):
        draw.polygon([(60, 55 + hood_shift), (61, 53 + hood_shift), (68, 53 + hood_shift),
                      (72, 57 + hood_shift), (72, 63), (69, 68), (59, 68), (56, 64),
                      (56, 58 + hood_shift)], fill=ink)
        draw.polygon([(60, 56 + hood_shift), (62, 54 + hood_shift), (67, 54 + hood_shift),
                      (71, 58 + hood_shift), (71, 63), (68, 66), (60, 66),
                      (57, 63), (57, 58 + hood_shift)], fill=hood)
        draw.line([(60, 56 + hood_shift), (63, 55 + hood_shift), (68, 56 + hood_shift)], fill=hood_light, width=1)
        draw.point((61, 55 + hood_shift), fill=(154, 157, 93, 255))
        draw.line([(58, 61), (59, 65)], fill=shade, width=1)
        draw.line([(70, 61), (69, 65)], fill=shade, width=1)
        if direction == "south":
            draw.polygon([(59, 59), (69, 59), (69, 64), (66, 67), (60, 65)], fill=skin)
            draw.point((60, 60), fill=skin_light)
            draw.point((67, 60), fill=skin_light)
            draw.point((61, 62), fill=(238, 190, 79, 255))
            draw.point((67, 62), fill=(238, 190, 79, 255))
            draw.point((62, 62), fill=ink)
            draw.point((68, 62), fill=ink)
            draw.line([(64, 63), (65, 65)], fill=skin_shadow, width=1)
            draw.line([(62, 66), (66, 66)], fill=ink, width=1)
        else:
            draw.polygon([(59, 58), (69, 58), (69, 66), (67, 68), (60, 67)], fill=shade)
            draw.line([(60, 60), (64, 64), (69, 60)], fill=hood_light, width=1)
            draw.point((64, 61), fill=(144, 130, 81, 255))
    else:
        profile = Image.new("RGBA", (CELL, CELL))
        face = ImageDraw.Draw(profile)
        face.polygon([(61, 55), (67, 53), (71, 56), (73, 60), (72, 65),
                      (68, 68), (59, 67), (56, 64), (57, 58)], fill=ink)
        face.polygon([(61, 56), (67, 54), (70, 57), (72, 60), (71, 64),
                      (67, 66), (60, 66), (57, 63), (58, 58)], fill=hood)
        face.line([(60, 56), (64, 55), (68, 56)], fill=hood_light, width=1)
        face.point((61, 55), fill=(154, 157, 93, 255))
        face.polygon([(63, 59), (69, 59), (73, 61), (72, 64), (67, 67), (61, 65)], fill=skin)
        face.point((63, 60), fill=skin_light)
        face.point((68, 61), fill=(238, 190, 79, 255))
        face.point((69, 61), fill=ink)
        face.line([(70, 63), (73, 64)], fill=skin_shadow, width=1)
        face.point((70, 64), fill=skin_light)
        if direction == "west":
            profile = profile.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        image.alpha_composite(profile, (0, hood_shift))

    # Short pointed ears stay in proportion to the small hooded head.
    if direction == "south":
        draw.polygon([(57, 60), (52, 58), (54, 64), (58, 65)], fill=ink)
        draw.polygon([(56, 61), (54, 60), (55, 63)], fill=skin)
        draw.polygon([(71, 60), (76, 58), (74, 64), (70, 65)], fill=ink)
        draw.polygon([(72, 61), (74, 60), (73, 63)], fill=skin)
    elif direction == "north":
        draw.polygon([(57, 60), (52, 58), (54, 64), (58, 65)], fill=ink)
        draw.polygon([(56, 61), (54, 60), (55, 63)], fill=shade)
        draw.polygon([(71, 60), (76, 58), (74, 64), (70, 65)], fill=ink)
        draw.polygon([(72, 61), (74, 60), (73, 63)], fill=shade)
    else:
        x = 54 if direction == "east" else 74
        sign = -1 if direction == "east" else 1
        draw.polygon([(x - sign * 2, 60), (x, 57), (x + sign * 1, 63), (x - sign * 2, 64)], fill=ink)
        draw.point((x, 59), fill=skin_light)

    # Broad enough shoulders to read as a small archer, narrow waist and separate
    # boots keep the family near the player's scale at default gameplay zoom.
    draw.polygon([(59 + lean, 68), (69 + lean, 68), (73 + lean, 72), (72 + lean, 82), (68 + lean, 84),
                  (59 + lean, 83), (56 + lean, 80), (56 + lean, 72)], fill=ink)
    draw.polygon([(60 + lean, 69), (68 + lean, 69), (71 + lean, 72), (70 + lean, 81), (67 + lean, 82),
                  (60 + lean, 82), (58 + lean, 79), (58 + lean, 73)], fill=cloth)
    draw.line([(60 + lean, 71), (60 + lean, 78)], fill=cloth_lit, width=1)
    draw.line([(60 + lean, 75), (68 + lean, 75)], fill=skin_shadow, width=1)
    draw.line([(69 + lean, 72), (68 + lean, 79)], fill=shade, width=1)
    # Leather crossing strap and small arrowhead-shaped clasp.
    if direction in ("south", "north"):
        draw.line([(60, 71), (68, 78)], fill=leather, width=2)
        draw.line([(60, 71), (66, 77)], fill=leather_lit, width=1)
    else:
        draw.line([(61, 71), (68, 78)], fill=leather, width=2)
        draw.line([(61, 71), (66, 76)], fill=leather_lit, width=1)
    draw.line([(59 + lean, 81), (69 + lean, 81)], fill=(55, 43, 34, 255), width=2)
    draw.point((64 + lean, 81), fill=gold)
    draw.point((65 + lean, 81), fill=(239, 205, 122, 255))

    arm_offset = recoil
    # Broad sleeves/cuffs make the arms read as cloth and flesh, not thin rods.
    draw.polygon([(57, 71 + arm_offset), (60, 71 + arm_offset), (60, 75 + arm_offset), (57, 77 + arm_offset), (54, 76 + arm_offset)], fill=ink)
    draw.polygon([(58, 72 + arm_offset), (59, 72 + arm_offset), (59, 75 + arm_offset), (56, 76 + arm_offset)], fill=cloth_lit)
    draw.line([(56, 76 + arm_offset), (57, 79)], fill=skin, width=2)
    draw.polygon([(68, 71 + arm_offset), (71, 71 + arm_offset), (74, 75 + arm_offset), (72, 77 + arm_offset), (69, 75 + arm_offset)], fill=ink)
    draw.polygon([(69, 72 + arm_offset), (70, 72 + arm_offset), (73, 75 + arm_offset), (71, 76 + arm_offset)], fill=cloth_lit)
    draw.line([(72, 76 + arm_offset), (71, 79)], fill=skin, width=2)

    for hip_x, dy, shoe_x in ((61, left_dy, 60 + left_dx), (67, right_dy, 68 + right_dx)):
        knee_y = 89 + dy
        ankle_y = 92 + dy
        draw.line([(hip_x + lean, 83), (shoe_x, knee_y), (shoe_x, ankle_y)], fill=ink, width=4)
        draw.line([(hip_x + lean, 84), (shoe_x, knee_y), (shoe_x, ankle_y - 1)], fill=skin_shadow, width=2)
        # Worn leather boots have a 5px sole cluster and dark bottom edge.
        shoe_y = 94 + dy
        draw.polygon([(shoe_x - 3, shoe_y - 1), (shoe_x + 2, shoe_y - 1), (shoe_x + 3, shoe_y),
                      (shoe_x + 2, shoe_y + 1), (shoe_x - 3, shoe_y + 1)], fill=ink)
        draw.line([(shoe_x - 2, shoe_y - 1), (shoe_x + 1, shoe_y - 1)], fill=leather_lit, width=1)
        draw.line([(shoe_x - 2, shoe_y + 1), (shoe_x + 2, shoe_y + 1)], fill=(28, 31, 28, 255), width=1)

    if action == "hit":
        draw.line([(58, 70), (67, 68)], fill=gold, width=1)
    if action in ("attack", "charge", "recovery"):
        draw.line([(64, 69), (64, 73)], fill=skin_shadow, width=1)
    return image


def _add_bow(image: Image.Image, direction: str, phase: int) -> None:
    """Paint the bow in the same extended hand in every pose."""
    draw = ImageDraw.Draw(image)
    ink = (38, 43, 34, 255)
    cuff = (80, 103, 57, 255)
    skin = (149, 177, 102, 255)
    wood = (127, 81, 46, 255)
    polished = (191, 144, 78, 255)
    string = (214, 198, 157, 255)
    shaft = (176, 135, 81, 255)
    tip = (235, 224, 184, 255)
    profile = direction in ("east", "west")
    side = 1 if direction in ("east", "south") else -1
    shoulder = (64 + side * 6, 71)
    resting = phase < 0 or phase >= 4
    grip_x, grip_y = RELEASE_POINTS[direction]
    if resting:
        grip_x -= side * 4
        grip_y += 4
    grip = (grip_x, grip_y)
    elbow = (64 + side * 9, grip_y + (1 if resting else -1))
    # The cuff and fingertips continue the contour of the forearm into the stave.
    draw.line([shoulder, elbow, grip], fill=ink, width=5)
    draw.line([shoulder, elbow], fill=cuff, width=2)
    draw.line([elbow, grip], fill=skin, width=2)

    bend = 4 if profile else 2
    upper = (grip_x - side * bend, grip_y - 12)
    lower = (grip_x - side * bend, grip_y + 11)
    stave = [upper, (grip_x - side, grip_y - 7), grip,
             (grip_x - side, grip_y + 7), lower]
    draw.line(stave, fill=ink, width=4)
    draw.line(stave, fill=wood, width=2)
    draw.line(stave[0:3], fill=polished, width=1)

    if resting or phase >= 2:
        draw.line([upper, lower], fill=string)
    else:
        nock = (grip_x - side * (9 if phase == 0 else 15), grip_y)
        if not profile:
            nock = (grip_x + side * (3 if phase == 0 else 5), grip_y + 3)
        draw.line([upper, nock, lower], fill=string)
        if profile:
            arrow_tip = (grip_x + side * 10, grip_y)
            arrow_head = [arrow_tip, (arrow_tip[0] - side * 4, grip_y - 2),
                          (arrow_tip[0] - side * 4, grip_y + 2)]
        else:
            outward = 1 if direction == "south" else -1
            arrow_tip = (grip_x, grip_y + outward * 13)
            arrow_head = [arrow_tip, (grip_x - 2, arrow_tip[1] - outward * 4),
                          (grip_x + 2, arrow_tip[1] - outward * 4)]
        draw.line([nock, grip, arrow_tip], fill=shaft)
        draw.polygon(arrow_head, fill=tip)
        rear_shoulder = (64 - side * 5, 71)
        draw.line([rear_shoulder, (rear_shoulder[0], 75), nock], fill=ink, width=3)
        draw.line([(rear_shoulder[0], 75), nock], fill=cuff, width=1)
        draw.point(nock, fill=skin)

    draw.rectangle((grip_x - 1, grip_y - 1, grip_x + 1, grip_y + 1), fill=ink)
    draw.line([(grip_x, grip_y - 1), (grip_x + side, grip_y)], fill=skin)


def _fall(image: Image.Image, frame: int, direction: str) -> Image.Image:
    """Draw a compact prone silhouette; no rotated/resampled body crop."""
    if frame == 0:
        return image
    out = Image.new("RGBA", (CELL, CELL))
    d = ImageDraw.Draw(out)
    ink=(38,43,34,255); hood=(48,65,43,255); cloth=(71,92,53,255)
    cloth_lit=(111,124,67,255); skin=(128,151,80,255); light=(184,197,122,255)
    leather=(84,58,39,255); bow=(85,55,35,255)
    # Frame 1 is the final stagger before the ground fall.
    if frame == 1:
        out.alpha_composite(image)
        d=ImageDraw.Draw(out)
        d.line([(56,82),(61,88),(67,89)],fill=ink,width=4)
        d.line([(72,80),(70,86),(66,89)],fill=ink,width=4)
        return out
    # Lie with the head toward the facing side. Shared shape means the death
    # remains legible in all directions while the face and gear stay crisp.
    head_right = direction in ("east", "south")
    if head_right:
        head = (73, 76)
        head_pts=[(73,77),(76,73),(82,73),(86,77),(85,82),(81,85),(76,84),(73,81)]
        torso=[(51,77),(57,73),(70,74),(76,78),(75,84),(69,87),(56,85),(50,82)]
        legs=[(52,82),(56,84),(49,87),(42,87),(41,84),(47,82)]
        boots=[(40,84),(46,84),(47,87),(43,89),(37,88),(37,86)]
        bow_pts=[(46,74),(43,78),(42,82),(44,86)]
    else:
        head = (55, 76)
        head_pts=[(55,77),(52,73),(46,73),(42,77),(43,82),(47,85),(52,84),(55,81)]
        torso=[(77,77),(71,73),(58,74),(52,78),(53,84),(59,87),(72,85),(78,82)]
        legs=[(76,82),(72,84),(79,87),(86,87),(87,84),(81,82)]
        boots=[(88,84),(82,84),(81,87),(85,89),(91,88),(91,86)]
        bow_pts=[(82,74),(85,78),(86,82),(84,86)]
    d.polygon(torso,fill=ink);d.polygon([(x,y-1) for x,y in torso[1:-1]],fill=cloth)
    d.line([(55 if head_right else 73,77),(67 if head_right else 61,84)],fill=leather,width=2)
    d.line([(58 if head_right else 70,78),(70 if head_right else 58,78)],fill=cloth_lit,width=1)
    d.polygon(legs,fill=ink);d.line(legs[:3],fill=skin,width=2)
    d.polygon(boots,fill=ink);d.line(boots[:2],fill=leather,width=2)
    d.polygon(head_pts,fill=ink)
    inner=[(x+(1 if x<64 else -1),y+1) for x,y in head_pts[1:-1]]
    d.polygon(inner,fill=hood)
    if head_right:
        d.polygon([(77,77),(83,77),(84,81),(81,83),(77,82)],fill=skin)
        d.point((82,79),fill=(238,190,79,255));d.point((83,79),fill=ink)
    else:
        d.polygon([(47,77),(41,77),(40,81),(43,83),(47,82)],fill=skin)
        d.point((42,79),fill=(238,190,79,255));d.point((41,79),fill=ink)
    d.line(bow_pts,fill=ink,width=3);d.line(bow_pts[1:3],fill=bow,width=1)
    if frame >= 3:
        d.point((head[0],head[1]+7),fill=(39,38,31,255))
    return out

def render_frame(direction: str, action: str, frame: int) -> Image.Image:
    """Render one 128px action cel. Feet land on row 96 in every standing action."""
    if direction not in {"north", "south", "east", "west"}:
        raise ValueError(f"Unknown cardinal direction: {direction}")
    if action not in {"idle", "walk", "attack", "hit", "death", "charge", "recovery"}:
        raise ValueError(f"Unknown goblin action: {action}")
    counts = {"idle": 2, "walk": 4, "attack": 5, "hit": 2, "death": 4, "charge": 3, "recovery": 2}
    frame = max(0, min(frame, counts[action] - 1))
    image = _body(direction, action, frame)
    if direction in ("north", "south"):
        # Visible slung quiver sits behind the shoulders in both axial views.
        draw = ImageDraw.Draw(image)
        draw.rounded_rectangle((69, 67, 73, 79), radius=1, fill=(64, 47, 34, 255), outline=(37, 50, 35, 255))
        draw.line([(70, 67), (70, 63)], fill=(188, 151, 83, 255), width=1)
        draw.point((72, 64), fill=(212, 189, 127, 255))
    if action == "attack":
        _add_bow(image, direction, frame)
    elif action == "charge":
        _add_bow(image, direction, min(frame, 1))
    elif action == "recovery":
        _add_bow(image, direction, (3 + frame) % 5)
    elif action in {"idle", "walk", "hit"}:
        _add_bow(image, direction, -1)
    if action == "death":
        image = _fall(image, frame, direction)
    return image
