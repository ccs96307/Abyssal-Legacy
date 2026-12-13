"""Paint fitted clothing from the visible fabric and limb pixels of each LPC cel."""
from functools import lru_cache
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw
from wardrobe_accessories import guard_landmarks

SOURCE = Path(__file__).resolve().parents[1] / "third-party/lpc-slash/source"
SOURCE_ROW = {"down": 2, "left": 1, "right": 3, "up": 0}
FABRIC = {
    (75, 43, 19): 0,
    (112, 67, 37): 1,
    (117, 80, 45): 2,
    (154, 111, 55): 3,
}
PANTS = {(255, 255, 255), (229, 230, 199), (196, 181, 159), (149, 128, 128), (77, 74, 93)}
SKIN = {
    (153, 66, 60): 0, (204, 134, 101): 1, (228, 164, 124): 2,
    (249, 213, 186): 3, (250, 236, 231): 4,
}

# Material steps retain the source sprites' folds and top-left light.
MAIL = ("#354458", "#4b6074", "#647c89", "#8fa6a4", "#bbcab8")
# Muted field-green with warm binding: clearly textile beside the cool steel,
# while staying in the original hero's earthy palette.
COAT = ("#303338", "#45494a", "#5c6159", "#777765", "#999276")
BOOTS = {
    "boots_pilgrim": ("#35242a", "#593b38", "#76503d", "#9b694e", "#c58c61"),
    "boots_traveler": ("#27272c", "#3f3e32", "#565647", "#777457", "#a49a6e"),
    "boots_bone": ("#323039", "#55505a", "#878075", "#b7ab92", "#e3caa4"),
    "boots_ridgewalker": ("#262626", "#4e3829", "#71543a", "#8d744d", "#c49a60"),
    "boots_forgeguard": ("#282936", "#4a4b5d", "#676e7e", "#949ca7", "#c0bba7"),
    "boots_runekeeper": ("#25213a", "#423558", "#63517c", "#87739d", "#dbb673"),
}
BOOT_RISE = {"boots_ridgewalker": 4, "boots_forgeguard": 5, "boots_runekeeper": 2, "boots_bone": 4}
BOOT_EDGE = {"boots_ridgewalker": "#a48451", "boots_forgeguard": "#c4a36b", "boots_runekeeper": "#d4ac66"}
GLOVE = ("#252630", "#34343b", "#49464a", "#66534a", "#8b6e58")
GLOVE_STYLES = {
    "gloves_ridgewalker": (("#29272a", "#44332a", "#624731", "#856247", "#b1845d"), 22, "#b39362"),
    "gloves_forgeguard": (("#292936", "#46485a", "#676e82", "#939eaf", "#c9ced4"), 28, "#bd9c65"),
    "gloves_runekeeper": (("#27203b", "#3c2e56", "#514273", "#716094", "#ad99c2"), 19, "#d8af69"),
}
DEFAULT_GLOVE = (GLOVE, 20, None)

# Visible knuckles on each unarmed slash cel. The coordinates track the skin,
# including the raised lead arm and the frames where it passes behind the torso.
SLASH_HANDS = {
    "down": (
        ((52, 79), (75, 79)), ((53, 78), (68, 78)), ((53, 80), (59, 79)),
        ((55, 79), (71, 78)), ((55, 79), (84, 75)), ((55, 79), (86, 72)),
    ),
    "left": (
        ((56, 78), (70, 79)), ((52, 80), (70, 80)), ((55, 78), (72, 79)),
        ((46, 76), (73, 79)), ((43, 66), (72, 79)), ((46, 65), (72, 79)),
    ),
    "up": (
        ((52, 79), (75, 79)), ((54, 80), (74, 75)), ((55, 80),),
        ((54, 79), (75, 71)), ((53, 79), (82, 63)), ((53, 79), (86, 67)),
    ),
}
SLASH_HANDS["right"] = tuple(tuple((127 - x, y) for x, y in keys) for keys in SLASH_HANDS["left"])


def slash_grip_mask(direction, frame):
    """Only the core knuckles can appear over the weapon's grip."""
    mask = Image.new("L", (128, 128))
    ink = ImageDraw.Draw(mask)
    for x, y in SLASH_HANDS[direction][frame]:
        ink.ellipse((x - 2, y - 2, x + 2, y + 2), fill=255)
    return mask

# Visible feet on the tucked, inverted, and planted roll keys, in 128px cel coordinates.
# The side keys are mirror pairs. A hidden foot has no key or replacement pixels.
ROLL_FEET = {
    "down": (
        ((58, 89), (69, 84)), ((61, 89), (69, 86)), ((75, 66),),
        ((59, 67), (71, 69)), ((56, 55), (70, 54)), ((54, 87), (65, 83)),
        ((73, 89), (60, 88)), ((52, 89), (67, 84)), ((56, 90), (74, 90)),
    ),
    "left": (
        ((55, 89), (77, 86)), ((76, 85),), ((78, 66),),
        ((61, 66), (71, 69)), ((62, 54), (76, 60)), ((46, 73), (57, 81)),
        ((71, 87), (78, 87)), ((62, 90), (76, 87)), ((57, 91), (76, 89)),
    ),
    "up": (
        ((58, 89), (69, 85)), ((62, 87),), ((51, 72),),
        ((57, 65), (69, 66)), ((57, 55), (70, 55)), ((61, 88),),
        ((57, 89),), ((61, 89), (73, 83)), ((56, 91), (72, 91)),
    ),
}
ROLL_FEET["right"] = tuple(tuple((127 - x, y) for x, y in keys) for keys in ROLL_FEET["left"])


@lru_cache
def source_sheet(part, action):
    return Image.open(SOURCE / part / f"{action}.png").convert("RGBA")


def source_pose(part, direction, action, frame):
    sheet = source_sheet(part, "slash" if action == "attack" else action)
    x, y = frame * 64, SOURCE_ROW[direction] * 64
    cell = Image.new("RGBA", (128, 128))
    cell.paste(sheet.crop((x, y, x + 64, y + 64)), (32, 32))
    return cell


def pixels_in_body(body):
    x0, y0, x1, y1 = body.getbbox()
    return [(x, y, body.getpixel((x, y))) for y in range(y0, y1) for x in range(x0, x1)
            if body.getpixel((x, y))[3]]


def armor(name, direction, body, info, action, frame):
    """Use the original tailored torso, with new metal and textile pixel clusters."""
    overlay = Image.new("RGBA", body.size)
    source = None if action == "dodge" else source_pose("torso/armour/leather/male", direction, action, frame)
    cx, cy = info["torso"]
    dx, dy = info["spine"] if action == "dodge" else (0, 1)
    material = MAIL if name == "chest_plate" else COAT
    fabric = []
    for x, y, rgba in pixels_in_body(body):
        if rgba[:3] not in FABRIC:
            continue
        if source is not None and source.getpixel((x, y)) != rgba:
            continue
        u = (x - cx) * dy - (y - cy) * dx
        v = (x - cx) * dx + (y - cy) * dy
        fabric.append((x, y, round(u), round(v), FABRIC[rgba[:3]]))

    for x, y, u, v, tone in fabric:
        # The sectional lines start at the shoulder, taper in at the waist,
        # and break at the original belt and its buckle.
        if name == "chest_plate":
            # Contoured breastplate: an inset center panel, sloped side plates,
            # and two broken articulation seams follow the actual torso axis.
            # The four-pixel source torso is small, so each cluster has a clear
            # silhouette at native scale without painting outside the LPC body.
            panel_edge = abs(u) == 6 - max(0, v - 1) // 2
            if panel_edge:
                tone = 0
            elif abs(u) <= 2 and -1 <= v <= 2:
                tone = min(4, tone + (1 if (u == 0 or v == 0) else 0))
            elif abs(u) >= 4:
                tone = max(0, tone - 1)
            if v == 1 and abs(u) <= 4:
                tone = max(0, tone - 1)
            if v == 2 and abs(u) <= 3:
                tone = min(4, tone + (1 if abs(u) <= 1 else 0))
            if v >= 3:
                tone = max(0, tone - 1)
            # Small rivets sit on the shoulder line and remain legible in all
            # facings; avoid a centered emblem on the back-facing cels.
            if abs(u) in (4, 5) and v == -1 and tone >= 2 and direction != "up":
                tone = 4
        else:
            # Quilted brigandine: offset, alternating stitch bars make the
            # textile read as articulated layered cloth instead of recolored
            # plain tunic. Seams bend with each cel's torso axis.
            opening = -3 if direction == "left" else 3 if direction == "right" else 0
            if (u == opening and v >= -1) or v + abs(u - opening) // 4 == -3:
                overlay.putpixel((x, y), (179, 152, 103, 255) if v % 3 == 0 else (39, 25, 32, 255))
                continue
            row = v + ((1 if direction in ("left", "up") else 0))
            if (u + row) % 3 == 0 and v >= -2:
                tone = min(4, tone + 1)
            elif (u - row) % 4 == 0 and v >= 0:
                tone = max(0, tone - 1)
            # Reinforced shoulder and hem binding breaks the quilt rhythm.
            if abs(u) >= 6 and v <= 1:
                tone = max(0, tone - 1)
            if v >= 3:
                tone = max(0, tone - 1)
        overlay.putpixel((x, y), rgba_color(material[tone]))
    return overlay


@lru_cache
def rgba_color(hex_code):
    return tuple(bytes.fromhex(hex_code[1:])) + (255,)


def boot_tone(rgba):
    if rgba[:3] in SKIN:
        return SKIN[rgba[:3]]
    return 0 if rgba[0] == 77 else 2 if rgba[0] <= 196 else 3


def footwear(name, direction, body, action, frame):
    visible = pixels_in_body(body)
    overlay = Image.new("RGBA", body.size)
    palette = BOOTS[name]
    if action == "dodge" and 0 < frame < 10:
        feet = ROLL_FEET[direction][frame - 1]
        reach = 28 if name == "boots_pilgrim" else 54
        for x, y, rgba in visible:
            if rgba[:3] not in SKIN and rgba[:3] not in PANTS:
                continue
            if any((x - ox) ** 2 + (y - oy) ** 2 <= reach for ox, oy in feet):
                overlay.putpixel((x, y), rgba_color(palette[boot_tone(rgba)]))
        return overlay

    source = source_pose("legs/pants/male", direction, "idle" if action == "dodge" else action,
                         (1 if frame == 10 else 0) if action == "dodge" else frame)
    pants = {(x, y) for x, y, rgba in visible
             if rgba[:3] in PANTS and source.getpixel((x, y)) == rgba}
    ends = {}
    for x, y in pants:
        ends[x] = max(y, ends.get(x, 0))

    for x, y, rgba in visible:
        if rgba[:3] in SKIN:
            cuff = max((ends.get(xx, 0) for xx in range(x - 2, x + 3)), default=0)
            if cuff and 0 < y - cuff <= 8:
                overlay.putpixel((x, y), rgba_color(palette[boot_tone(rgba)]))
        elif (x, y) in pants and name != "boots_pilgrim":
            rise = ends[x] - y
            if rise <= BOOT_RISE.get(name, 3):
                tone = boot_tone(rgba)
                edge = BOOT_EDGE.get(name)
                color = edge if edge and rise == BOOT_RISE[name] and tone >= 2 else palette[4 if rise == 2 and tone == 3 else tone]
                overlay.putpixel((x, y), rgba_color(color))
    return overlay


def gloves(body, info, feet_overlay, action, direction, frame, style=DEFAULT_GLOVE):
    overlay = Image.new("RGBA", body.size)
    palette, reach_squared, edge = style
    face = source_pose("head/heads/human/male", direction, "attack", frame) if action == "attack" else None
    skin = [(x, y, rgba) for x, y, rgba in pixels_in_body(body)
            if rgba[:3] in SKIN and not feet_overlay.getpixel((x, y))[3]
            and (face is None or not face.getpixel((x, y))[3])]
    head_x, head_y = info["head"]
    hands = SLASH_HANDS[direction][frame] if action == "attack" else info["hands"].values()
    for hand_x, hand_y in hands:
        # Arms hanging alongside the torso have their knuckles below the
        # estimated wrist. Outstretched strikes and roll cels use the wrist key.
        if action in ("idle", "walk"):
            reach = [y for x, y, _ in skin if abs(x - hand_x) <= 3 and hand_y <= y <= hand_y + 8]
            if reach:
                hand_y = max(reach) - 1
        for x, y, rgba in skin:
            if action != "attack" and (x - head_x) ** 2 + (y - head_y) ** 2 < 72:
                continue
            if (x - hand_x) ** 2 + (y - hand_y) ** 2 <= reach_squared:
                tone = SKIN[rgba[:3]]
                if action == "attack" and y == hand_y - 2 and tone >= 2:
                    tone = min(tone + 1, 4)
                color = edge if edge and y == round(hand_y) - 2 and tone >= 2 else palette[tone]
                overlay.putpixel((x, y), rgba_color(color))
    return overlay


def fitted_clothing(name, direction, body, info, action, frame):
    if name.startswith("chest_"):
        return armor(name, direction, body, info, action, frame)
    if name.startswith("boots_"):
        return footwear(name, direction, body, action, frame)
    return gloves(body, info, footwear("boots_pilgrim", direction, body, action, frame), action, direction, frame,
                  GLOVE_STYLES.get(name, DEFAULT_GLOVE))


def clip_guard_overlay(overlay, keep_mask):
    """Remove clothing over the original arm after the guard arm is raised.

    The shield packer supplies its per-cel mask: white retains the fitted
    overlay and black removes the old arm and glove. It is already aligned to
    the same 128px cell, so this operation preserves the source pose exactly.
    """
    alpha = ImageChops.multiply(overlay.getchannel("A"), keep_mask.convert("L"))
    result = overlay.copy()
    result.putalpha(alpha)
    return result


def guard_clothing(name, direction, body, info, action, frame, keep_mask, raised):
    """Fit a guard/guardwalk clothing cel and clip its replaced old arm.

    ``action`` is the source action (``idle`` or ``walk``); ``body`` and
    ``keep_mask`` are the matching guard cel and per-cel white-keep mask. For
    a raised pose, the glove is also fitted to the new raised hand after the
    old glove has been clipped away.
    """
    overlay = clip_guard_overlay(
        fitted_clothing(name, direction, body, info, action, frame), keep_mask)
    if not name.startswith("gloves_") or not raised:
        return overlay

    palette, _, edge = GLOVE_STYLES.get(name, DEFAULT_GLOVE)
    _, _, wrist, _ = guard_landmarks(info, direction)
    px = body.load()
    mask = keep_mask.convert("L").load()
    ink = ImageDraw.Draw(overlay)
    cx, cy = round(wrist[0]), round(wrist[1])
    # Compact articulated glove: dark palm, lighter knuckle pixels and a
    # one-pixel cuff. Only original skin pixels are recolored.
    for y in range(max(0, cy - 3), min(body.height, cy + 4)):
        for x in range(max(0, cx - 3), min(body.width, cx + 4)):
            rgba = px[x, y]
            if not mask[x, y] or rgba[3] == 0 or rgba[:3] not in SKIN:
                continue
            distance = (x - wrist[0]) ** 2 + (y - wrist[1]) ** 2
            if distance <= 9:
                tone = SKIN[rgba[:3]]
                color = palette[min(3, tone + (1 if x < cx and y < cy else 0))]
                overlay.putpixel((x, y), rgba_color(color))
    # A narrow cuff sits just above the palm along the torso axis.
    cuff = (round(wrist[0] - info.get("spine", (0, 1))[0] * 2),
            round(wrist[1] - info.get("spine", (0, 1))[1] * 2))
    for x, y in ((cuff[0], cuff[1]), (cuff[0] + 1, cuff[1]), (cuff[0] - 1, cuff[1])):
        if 0 <= x < body.width and 0 <= y < body.height and mask[x, y] and px[x, y][3]:
            ink.point((x, y), fill=rgba_color(edge or palette[0]))
    return overlay
