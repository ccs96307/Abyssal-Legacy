#!/usr/bin/env python3
"""Pack fitted LPC wardrobe art in the active character's original cel coordinates."""
import argparse
import json
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageOps

from wardrobe_accessories import SLASH_OFFHAND, carried_shield_layers, guard_body_pose, guard_shield, guard_shield_layers
from wardrobe_clothing import SLASH_HANDS, clip_guard_overlay, fitted_clothing, guard_clothing, slash_grip_mask
from wardrobe_head import headwear
from wardrobe_collection_head import collection_head
from wardrobe_collection_torsos import collection_torso
from wardrobe_collection_tailoring import tailoring

PROJECT = Path(__file__).resolve().parents[2]
OUT = PROJECT / "godot/Assets/Art/SwordReference/GearModules"
PREVIEW = Path(__file__).resolve().parent / "preview/hero_gear_contact.png"
COLLECTION_ICONS = PROJECT / "godot/Assets/Art/Interface/Gear/Wearables"
DIRECTIONS = ("down", "left", "right", "up")
ACTION_SHEETS = {
    "idle": "lpc_idle.png", "walk": "lpc_walk.png",
    "attack": "lpc_unarmed_attack.png", "dodge": "lpc_roll.png",
}
WEAPON_SHEETS = {
    "sword": "slash_attack.png", "dagger": "dagger_attack.png",
    "staff": "staff_attack.png", "greatsword": "greatsword_attack.png",
}
ONE_HAND_SHEETS = ("slash_attack.png", "slash_blade_mask.png", "dagger_attack.png",
                   "dagger_blade_mask.png", "lpc_unarmed_attack.png")
PARTS = {
    "chest_plate": "chest", "chest_brigandine": "chest",
    "cap_iron": "head", "hood_leather": "head",
    "boots_traveler": "feet", "boots_pilgrim": "feet", "boots_bone": "feet",
    "gloves_leather": "hands", "shield_aegis": "offhand",
}
COLLECTION_PARTS = {
    "hood_ridgewalker": "head", "helm_forgeguard": "head", "hat_runekeeper": "head",
    **{f"chest_{name}": "chest" for name in ("ridgewalker", "forgeguard", "runekeeper")},
    **{f"gloves_{name}": "hands" for name in ("ridgewalker", "forgeguard", "runekeeper")},
    **{f"boots_{name}": "feet" for name in ("ridgewalker", "forgeguard", "runekeeper")},
}
PARTS.update(COLLECTION_PARTS)
FIT_INSIDE_BODY = {"chest", "feet", "hands"}
SKIN_RGB = {(249, 213, 186), (228, 164, 124), (204, 134, 101), (250, 236, 231), (255, 255, 255)}
TORSO_RGB = {(112, 67, 37), (117, 80, 45), (75, 43, 19)}
EYE_RGB = {(87, 206, 228)}
BASE_HEAD = {"down": (64, 57), "left": (64, 57), "right": (63, 57), "up": (64, 58)}


def source_cell(sheet, frame, direction_row):
    return sheet.crop((frame * 128, direction_row * 128, (frame + 1) * 128, (direction_row + 1) * 128))


def components(cell, predicate):
 px=cell.load(); w,h=cell.size; active=bytearray(w*h)
 for y in range(h):
  for x in range(w): active[y*w+x]=int(predicate(px[x,y]))
 seen=bytearray(w*h); result=[]
 for start,on in enumerate(active):
  if not on or seen[start]: continue
  stack=[start]; seen[start]=1; points=[]; sx=sy=0; x0=w;y0=h;x1=y1=0
  while stack:
   j=stack.pop();x=j%w;y=j//w;points.append((x,y));sx+=x;sy+=y;x0=min(x0,x);y0=min(y0,y);x1=max(x1,x+1);y1=max(y1,y+1)
   for yy in range(max(0,y-1),min(h,y+2)):
    for xx in range(max(0,x-1),min(w,x+2)):
     k=yy*w+xx
     if active[k] and not seen[k]:seen[k]=1;stack.append(k)
  result.append({'area':len(points),'center':(sx/len(points),sy/len(points)),'bbox':(x0,y0,x1,y1),'points':points})
 return sorted(result,key=lambda c:c['area'],reverse=True)

def pose_measure(cell, direction, action):
 skin=components(cell,lambda p:p[3]>0 and p[:3] in SKIN_RGB)
 head=skin[0] if skin else {'center':BASE_HEAD[direction],'area':0,'bbox':(52,48,76,66),'points':[]}
 hx,hy=head['center']
 # Eyes disambiguate the bald head when a roll pose brings an arm close to the skull.
 eye_pts=[]
 for y in range(128):
  for x in range(128):
   if cell.getpixel((x,y))[3] and cell.getpixel((x,y))[:3] in EYE_RGB: eye_pts.append((x,y))
 if eye_pts: hx=sum(x for x,y in eye_pts)/len(eye_pts); hy=sum(y for x,y in eye_pts)/len(eye_pts)
 torso_comps=components(cell,lambda p:p[3]>0 and p[:3] in TORSO_RGB)
 torso=torso_comps[0] if torso_comps else None
 if torso and torso['area']>=14:
  tx,ty=torso['center']
 else: tx,ty=hx,hy+14
 dx=tx-hx;dy=ty-hy; length=max(1.0,(dx*dx+dy*dy)**0.5)
 sx=dx/length;sy=dy/length
 # Reference LPC torso axis points down. The perpendicular's positive side is screen-left.
 perp=(-sy,sx)
 hand_pixels=[pt for comp in skin[1:] for pt in comp['points']]
 hand_candidates=[]; foot_candidates=[]
 for x,y in hand_pixels:
  rx=x-hx;ry=y-hy;along=rx*sx+ry*sy;lateral=rx*perp[0]+ry*perp[1]
  if 5<=along<=28 and abs(lateral)>=4: hand_candidates.append((x,y,along,lateral))
  if along>22: foot_candidates.append((x,y,along,lateral))
 hands={}
 for sign in (1,-1):
  choices=[c for c in hand_candidates if (1 if c[3]>=0 else -1)==sign]
  if choices:
   # Distal-most pixels on each arm keep gloves on the actual hand instead of the upper-arm center.
   extreme=max(sign*c[3] for c in choices)
   core=[c for c in choices if sign*c[3]>=extreme-2 and 7<=c[2]<=27]
   if core: hands[sign]=(sum(c[0] for c in core)/len(core),sum(c[1] for c in core)/len(core))
 # Use farthest skin pixels along the head-to-torso axis for each foot. This splits touching legs by side.
 feet={}
 if foot_candidates:
  maxalong=max(c[2] for c in foot_candidates)
  for sign in (1,-1):
   choices=[c for c in foot_candidates if c[2]>=maxalong-5 and (1 if c[3]>=0 else -1)==sign]
   if choices: feet[sign]=(sum(c[0] for c in choices)/len(choices),sum(c[1] for c in choices)/len(choices))
 if not feet and action!='dodge':
  # Fall back to exact idle limb centers shifted with the head's motion.
  hx0,hy0=BASE_HEAD[direction];delta=(hx-hx0,hy-hy0)
  feet={1:(57+delta[0],90+delta[1]),-1:(71+delta[0],90+delta[1])}
 if not hands and action!='dodge':
  hx0,hy0=BASE_HEAD[direction];delta=(hx-hx0,hy-hy0)
  if direction in ('down','up'): hands={1:(52+delta[0],75+delta[1]),-1:(76+delta[0],75+delta[1])}
  elif direction=='left': hands={-1:(73+delta[0],75+delta[1])}
  else: hands={1:(55+delta[0],75+delta[1])}
 return {'head':(hx,hy),'torso':(tx,ty),'spine':(sx,sy),'perp':perp,'hands':hands,'feet':feet}

def load(name):
    return Image.open(OUT.parent / name).convert("RGBA")


def fitted_piece(name, slot, direction, body, info, action, frame):
    if name in COLLECTION_PARTS:
        if slot == "head":
            return collection_head(name, direction, body, info, action, frame)
        if slot == "chest":
            torso = collection_torso(name, direction, body, info, action, frame)
            return tailoring(name, direction, body, info, action, frame, torso)
    if slot == "head":
        return headwear(name, direction, body, info, action, frame)
    return fitted_clothing(name, direction, body, info, action, frame)


def weapon_occlusion(armed, unarmed):
    """Return white where gear may show without painting over a visible weapon pixel."""
    diff = ImageChops.difference(armed, unarmed).split()
    changed = ImageChops.lighter(ImageChops.lighter(diff[0], diff[1]), ImageChops.lighter(diff[2], diff[3]))
    occupied = ImageChops.multiply(changed.point(lambda n: 255 if n else 0), armed.getchannel("A").point(lambda n: 255 if n > 8 else 0))
    return ImageChops.invert(occupied)


def fit_one_hand_attack(sheet):
    """Keep the same striking arm through the rear follow-through."""
    output = sheet.copy()
    row = DIRECTIONS.index("up")
    for frame in (4, 5):
        output.paste(ImageOps.mirror(source_cell(sheet, frame, row)), (frame * 128, row * 128))
    return output


def generate_all():
    sources = {action: load(filename) for action, filename in ACTION_SHEETS.items()}
    weapon_masks = {kind: weapon_occlusion(load(path), sources["attack"]) for kind, path in WEAPON_SHEETS.items()}
    generated = {OUT / "shield_aegis_fallback.png": guard_shield()}
    assets = {}
    for name, slot in PARTS.items():
        paths = {}
        for action, sheet in sources.items():
            path = OUT / f"{name}_{action}.png"
            generated[path] = Image.new("RGBA", sheet.size)
            paths[action] = str(path.relative_to(PROJECT))
        if slot != "offhand":
            for action in ("guard", "guardwalk"):
                path = OUT / f"{name}_{action}.png"
                width = 2 * 128 if action == "guard" else sources["walk"].width
                generated[path] = Image.new("RGBA", (width, sources["walk"].height))
                paths[action] = str(path.relative_to(PROJECT))
        asset = {"slot": slot, "action_sheets": paths}
        if slot == "offhand":
            back_paths = {}
            for action, sheet in sources.items():
                path = OUT / f"{name}_back_{action}.png"
                generated[path] = Image.new("RGBA", sheet.size)
                back_paths[action] = str(path.relative_to(PROJECT))
            asset["back_action_sheets"] = back_paths
        assets[name] = asset

    for action, sheet in sources.items():
        for row, direction in enumerate(DIRECTIONS):
            for frame in range(sheet.width // 128):
                body = source_cell(sheet, frame, row)
                info = pose_measure(body, direction, action)
                for name, slot in PARTS.items():
                    if slot == "offhand":
                        back, layer = carried_shield_layers(direction, body, info, action, frame)
                        generated[OUT / f"{name}_back_{action}.png"].paste(back, (frame * 128, row * 128))
                    else:
                        layer = fitted_piece(name, slot, direction, body, info, action, frame)
                    if slot == "chest" and name in COLLECTION_PARTS:
                        # Bespoke shoulders/hem can cross the old tunic's edge within the grounded body pose.
                        body_box = body.getbbox()
                        bounds = layer.getbbox()
                        if not bounds or bounds[0] < body_box[0] - 6 or bounds[2] > body_box[2] + 6 \
                                or bounds[1] < body_box[1] or bounds[3] > body_box[3]:
                            raise ValueError(f"{name} escaped the torso pose at {action}/{direction}/{frame}")
                    elif slot in FIT_INSIDE_BODY:
                        extra = ImageChops.subtract(layer.getchannel("A"), body.getchannel("A"))
                        if extra.getbbox():
                            raise ValueError(f"{name} escaped the body silhouette at {action}/{direction}/{frame}")
                    generated[OUT / f"{name}_{action}.png"].paste(layer, (frame * 128, row * 128))
                    if action == "idle" and frame == 0 and name not in COLLECTION_PARTS:
                        if slot == "offhand":
                            reference = back.copy()
                            reference.alpha_composite(layer)
                            generated[OUT / f"{name}_{direction}.png"] = reference
                        else:
                            generated[OUT / f"{name}_{direction}.png"] = layer.copy()

    # Guard art has a lower carried pose and a visibly raised pose for every
    # facing. Guard-walk keeps the raised hand registered to each real walk cel.
    guard_front = Image.new("RGBA", (2 * 128, len(DIRECTIONS) * 128))
    guard_back = Image.new("RGBA", guard_front.size)
    idle = sources["idle"]
    for row, direction in enumerate(DIRECTIONS):
        body = source_cell(idle, 0, row)
        info = pose_measure(body, direction, "idle")
        for pose, raised in enumerate((False, True)):
            back, front = guard_shield_layers(direction, body, info, "idle", 0, raised)
            guard_back.paste(back, (pose * 128, row * 128))
            guard_front.paste(front, (pose * 128, row * 128))
    generated[OUT / "shield_aegis_guard.png"] = guard_front
    generated[OUT / "shield_aegis_back_guard.png"] = guard_back

    walk = sources["walk"]
    walk_guard_front = Image.new("RGBA", walk.size)
    walk_guard_back = Image.new("RGBA", walk.size)
    for row, direction in enumerate(DIRECTIONS):
        for frame in range(walk.width // 128):
            body = source_cell(walk, frame, row)
            info = pose_measure(body, direction, "walk")
            back, front = guard_shield_layers(direction, body, info, "walk", frame, True)
            walk_guard_back.paste(back, (frame * 128, row * 128))
            walk_guard_front.paste(front, (frame * 128, row * 128))
    generated[OUT / "shield_aegis_guardwalk.png"] = walk_guard_front
    generated[OUT / "shield_aegis_back_guardwalk.png"] = walk_guard_back

    # Guard body poses are generated from each active LPC style. Measurement and
    # arm clip geometry come from the approved Original cels, whose palette is
    # stable; each style supplies its own sleeve and hand colors.
    style_roots = {
        "original": OUT.parent,
        "ranger": OUT.parent / "HeroVariants/ranger",
        "knight": OUT.parent / "HeroVariants/knight",
    }
    guard_clips = Image.new("L", (2 * 128, len(DIRECTIONS) * 128), 255)
    walk_clips = Image.new("L", walk.size, 255)
    for style, style_root in style_roots.items():
        style_idle = Image.open(style_root / "lpc_idle.png").convert("RGBA")
        style_walk = Image.open(style_root / "lpc_walk.png").convert("RGBA")
        guard_body = Image.new("RGBA", (2 * 128, len(DIRECTIONS) * 128))
        guardwalk_body = Image.new("RGBA", style_walk.size)
        for row, direction in enumerate(DIRECTIONS):
            reference = source_cell(sources["idle"], 0, row)
            info = pose_measure(reference, direction, "idle")
            for pose, raised in enumerate((False, True)):
                body = source_cell(style_idle, 0, row)
                fitted, clip = guard_body_pose(body, reference, info, direction, "idle", 0, raised)
                guard_body.paste(fitted, (pose * 128, row * 128))
                if style == "original":
                    guard_clips.paste(clip, (pose * 128, row * 128))
            for frame in range(style_walk.width // 128):
                reference_walk = source_cell(sources["walk"], frame, row)
                walk_info = pose_measure(reference_walk, direction, "walk")
                body_walk = source_cell(style_walk, frame, row)
                fitted, clip = guard_body_pose(body_walk, reference_walk, walk_info, direction, "walk", frame, True)
                guardwalk_body.paste(fitted, (frame * 128, row * 128))
                if style == "original":
                    walk_clips.paste(clip, (frame * 128, row * 128))
        generated[style_root / "lpc_guard.png"] = guard_body
        generated[style_root / "lpc_guardwalk.png"] = guardwalk_body

    # Fit every wearable to the shield-specific body atlases. The shared
    # per-cel mask removes the displaced off-hand glove/sleeve; a new leather
    # glove is fitted to the raised hand by guard_clothing().
    original_root = style_roots["original"]
    guard_body = generated[original_root / "lpc_guard.png"]
    guardwalk_body = generated[original_root / "lpc_guardwalk.png"]
    for name, slot in PARTS.items():
        if slot == "offhand":
            continue
        guard = generated[OUT / f"{name}_guard.png"]
        for row, direction in enumerate(DIRECTIONS):
            reference = source_cell(sources["idle"], 0, row)
            info = pose_measure(reference, direction, "idle")
            for pose, raised in enumerate((False, True)):
                body = source_cell(guard_body, pose, row)
                keep = guard_clips.crop((pose * 128, row * 128, (pose + 1) * 128, (row + 1) * 128))
                if slot in FIT_INSIDE_BODY and not (slot == "chest" and name in COLLECTION_PARTS):
                    layer = guard_clothing(name, direction, body, info, "idle", 0, keep, raised)
                else:
                    layer = fitted_piece(name, slot, direction, body, info, "idle", 0)
                    layer = clip_guard_overlay(layer, keep)
                guard.paste(layer, (pose * 128, row * 128))

        guardwalk = generated[OUT / f"{name}_guardwalk.png"]
        for row, direction in enumerate(DIRECTIONS):
            for frame in range(sources["walk"].width // 128):
                reference = source_cell(sources["walk"], frame, row)
                info = pose_measure(reference, direction, "walk")
                body = source_cell(guardwalk_body, frame, row)
                keep = walk_clips.crop((frame * 128, row * 128, (frame + 1) * 128, (row + 1) * 128))
                if slot in FIT_INSIDE_BODY and not (slot == "chest" and name in COLLECTION_PARTS):
                    layer = guard_clothing(name, direction, body, info, "walk", frame, keep, True)
                else:
                    layer = fitted_piece(name, slot, direction, body, info, "walk", frame)
                    layer = clip_guard_overlay(layer, keep)
                guardwalk.paste(layer, (frame * 128, row * 128))

    # Every visible wardrobe cel must stay inside its atlas cell and honor the
    # measured old-arm cutout, including the new glove applied at raised hands.
    for name, slot in PARTS.items():
        if slot == "offhand":
            continue
        for action, clip in (("guard", guard_clips), ("guardwalk", walk_clips)):
            atlas = generated[OUT / f"{name}_{action}.png"]
            expected_width = 2 * 128 if action == "guard" else sources["walk"].width
            if atlas.size != (expected_width, sources["walk"].height):
                raise ValueError(f"{name}_{action} atlas has unexpected dimensions: {atlas.size}")
            for row, direction in enumerate(DIRECTIONS):
                for frame in range(atlas.width // 128):
                    cell = source_cell(atlas, frame, row)
                    mask = clip.crop((frame * 128, row * 128, (frame + 1) * 128, (row + 1) * 128))
                    escaped = ImageChops.multiply(cell.getchannel("A"), ImageChops.invert(mask))
                    if escaped.getbbox():
                        raise ValueError(f"{name} ignored guard clip at {action}/{direction}/{frame}")

    headpieces = [name for name, slot in PARTS.items() if slot == "head"]
    for action, sheet in sources.items():
        head_sheets = [(name, generated[OUT / f"{name}_{action}.png"]) for name in headpieces]
        for row, direction in enumerate(DIRECTIONS):
            for frame in range(sheet.width // 128):
                body = source_cell(sheet, frame, row)
                x0, y0, x1, y1 = body.getbbox()
                pixels = body.load()
                eyes = [(x, y) for y in range(y0, y1) for x in range(x0, x1)
                        if pixels[x, y][3] and pixels[x, y][:3] in EYE_RGB]
                for name, atlas in head_sheets:
                    cel = source_cell(atlas, frame, row)
                    bbox = cel.getbbox()
                    if not bbox or bbox[0] < 0 or bbox[1] < 0 or bbox[2] > 128 or bbox[3] > 128:
                        raise ValueError(f"{name} escaped its cel at {action}/{direction}/{frame}")
                    max_width = 42 if name in COLLECTION_PARTS else 32
                    max_height = 36 if name in COLLECTION_PARTS else 32
                    if bbox[2] - bbox[0] > max_width or bbox[3] - bbox[1] > max_height:
                        raise ValueError(f"{name} covers too much of the wearer at {action}/{direction}/{frame}")
                    # Keep the LPC eyes unobstructed in every front/profile cel.
                    if any(cel.getpixel(point)[3] for point in eyes):
                        raise ValueError(f"{name} obscures an eye at {action}/{direction}/{frame}")

    for name in headpieces:
        idle = generated[OUT / f"{name}_idle.png"]
        roll = generated[OUT / f"{name}_dodge.png"]
        for row, direction in enumerate(DIRECTIONS):
            for roll_frame, idle_frame in ((0, 0), (10, 1), (11, 0)):
                if source_cell(roll, roll_frame, row).tobytes() != source_cell(idle, idle_frame, row).tobytes():
                    raise ValueError(f"{name} moved at the {direction} roll seam {roll_frame}")

    grip_core = Image.new("L", sources["attack"].size)
    for row, direction in enumerate(DIRECTIONS):
        for frame in range(sources["attack"].width // 128):
            grip_core.paste(slash_grip_mask(direction, frame), (frame * 128, row * 128))

    glove_masks = {}
    for kind, weapon in WEAPON_SHEETS.items():
        blade = load(weapon.replace("_attack.png", "_blade_mask.png")).getchannel("A")
        grip = ImageChops.subtract(grip_core, blade)
        glove_masks[kind] = ImageChops.lighter(weapon_masks[kind], grip)

    for name in PARTS:
        unarmed = generated[OUT / f"{name}_attack.png"]
        for kind, mask in weapon_masks.items():
            layer = unarmed.copy()
            if PARTS[name] == "hands":
                mask = glove_masks[kind]
            layer.putalpha(ImageChops.multiply(layer.getchannel("A"), mask))
            if PARTS[name] == "hands":
                for row, direction in enumerate(DIRECTIONS):
                    for frame in range(layer.width // 128):
                        alpha = source_cell(layer, frame, row).getchannel("A")
                        for x, y in SLASH_HANDS[direction][frame]:
                            patch = alpha.crop((x - 3, y - 3, x + 4, y + 4))
                            if patch.histogram()[255] < 2:
                                raise ValueError(f"Glove lost at {(x, y)} in {kind}/{direction}/{frame}")
            generated[OUT / f"{name}_attack_{kind}.png"] = layer
        if PARTS[name] == "offhand":
            back_attack = generated[OUT / f"{name}_back_attack.png"]
            for kind, mask in weapon_masks.items():
                back_layer = back_attack.copy()
                back_layer.putalpha(ImageChops.multiply(back_layer.getchannel("A"), mask))
                generated[OUT / f"{name}_back_attack_{kind}.png"] = back_layer

    # Keep the archival LPC pose sheets intact. The campaign and armory
    # share these one-handed runtime sheets, paired with their fitted gear.
    for style_root in style_roots.values():
        for filename in ONE_HAND_SHEETS:
            source = style_root / filename
            if source.exists():
                with Image.open(source) as original:
                    generated[style_root / "Combat" / filename] = fit_one_hand_attack(original.convert("RGBA"))

    for name in (*PARTS, "shield_aegis_back"):
        for action in ("attack", "attack_sword", "attack_dagger"):
            path = OUT / f"{name}_{action}.png"
            generated[path] = fit_one_hand_attack(generated[path])

    for row, direction in enumerate(DIRECTIONS):
        for frame, (x, y) in enumerate(SLASH_OFFHAND[direction]):
            if direction == "left":
                continue  # the torso can cover the far shield
            x = 127 - x if direction == "up" and frame >= 4 else x
            for action in ("attack", "attack_sword", "attack_dagger"):
                shield = source_cell(generated[OUT / f"shield_aegis_{action}.png"], frame, row)
                wrist = shield.getchannel("A").crop((x - 2, y - 2, x + 3, y + 3))
                if wrist.histogram()[255] < 5:
                    raise ValueError(f"Shield lost the off-hand at {direction}/{frame}/{action}")

    for name in COLLECTION_PARTS:
        front = source_cell(generated[OUT / f"{name}_idle.png"], 0, 0)
        bounds = front.getbbox()
        if bounds is None:
            raise ValueError(f"{name} has no visible front idle art")
        swatch = front.crop(bounds)
        scale = max(1, 106 // max(swatch.size))
        swatch = swatch.resize((swatch.width * scale, swatch.height * scale), Image.Resampling.NEAREST)
        icon = Image.new("RGBA", (128, 128))
        icon.paste(swatch, ((128 - swatch.width) // 2, (128 - swatch.height) // 2))
        path = COLLECTION_ICONS / f"{name}.png"
        generated[path] = icon
        assets[name]["icon"] = str(path.relative_to(PROJECT))

    manifest = {
        "cell_size": [128, 128], "body_origin": [64, 96], "direction_order": DIRECTIONS,
        "assets": assets, "actions": ACTION_SHEETS, "armed_action_variants": WEAPON_SHEETS,
        "armed_back_action_variants": {
            kind: str((OUT / f"shield_aegis_back_attack_{kind}.png").relative_to(PROJECT))
            for kind in WEAPON_SHEETS
        },
        "fallback_sprite": str((OUT / "shield_aegis_fallback.png").relative_to(PROJECT)),
        "guard_sprite": str((OUT / "shield_aegis_guard.png").relative_to(PROJECT)),
        "guard_back_sprite": str((OUT / "shield_aegis_back_guard.png").relative_to(PROJECT)),
        "guardwalk_sprites": {
            "front": str((OUT / "shield_aegis_guardwalk.png").relative_to(PROJECT)),
            "back": str((OUT / "shield_aegis_back_guardwalk.png").relative_to(PROJECT)),
        },
        "guard_body_sheets": {
            style: {
                "guard": str((root / "lpc_guard.png").relative_to(PROJECT)),
                "guardwalk": str((root / "lpc_guardwalk.png").relative_to(PROJECT)),
            }
            for style, root in style_roots.items()
        },
    }
    return generated, manifest


def contact_sheet(generated):
    states = (("idle", 0), ("walk", 4), ("guard", 1), ("guardwalk", 4), ("attack", 4), ("dodge", 5), ("dodge", 8))
    sets = (
        ("Wayfarer", ("chest_brigandine", "hood_leather", "boots_traveler",
                      "gloves_leather", "shield_aegis")),
        ("Chitin", ("chest_plate", "cap_iron", "boots_bone",
                    "gloves_leather", "shield_aegis")),
    )
    out = Image.new("RGBA", (8 * 216, len(states) * 150), "#253039")
    ink = ImageDraw.Draw(out)
    for k, (action, frame) in enumerate(states):
        if action in ("guard", "guardwalk"):
            source = generated[OUT.parent / f"lpc_{action}.png"]
        elif action == "attack":
            source = generated[OUT.parent / "Combat" / WEAPON_SHEETS["sword"]]
        else:
            source = load(ACTION_SHEETS[action])
        suffix = "attack_sword" if action == "attack" else action
        for h, (style, pieces) in enumerate(sets):
            for row, direction in enumerate(DIRECTIONS):
                body = source_cell(generated[OUT / f"shield_aegis_back_{suffix}.png"], frame, row)
                body.alpha_composite(source_cell(source, frame, row))
                for piece in pieces:
                    body.alpha_composite(source_cell(generated[OUT / f"{piece}_{suffix}.png"], frame, row))
                x, y = (4 * h + row) * 216, k * 150
                ink.text((x + 5, y + 4), f"{style} · {direction} · {action}", fill="#efdfbd")
                crop = body.crop((10, 35, 118, 99)).resize((216, 128), Image.Resampling.NEAREST)
                out.alpha_composite(crop, (x, y + 15))
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    generated, manifest = generate_all()
    manifest_path = Path(__file__).resolve().with_name("hero_gear_modules.json")
    manifest_text = json.dumps(manifest, indent=2) + "\n"
    if options.check:
        for path, expected in generated.items():
            if not path.exists() or Image.open(path).convert("RGBA").tobytes() != expected.tobytes():
                raise SystemExit(f"Fitted wardrobe pixels differ: {path.name}")
        if manifest_path.read_text() != manifest_text:
            raise SystemExit("Fitted wardrobe manifest differs")
    else:
        OUT.mkdir(parents=True, exist_ok=True)
        COLLECTION_ICONS.mkdir(parents=True, exist_ok=True)
        for path, image in generated.items():
            path.parent.mkdir(parents=True, exist_ok=True)
            image.save(path, optimize=True)
        manifest_path.write_text(manifest_text)
        PREVIEW.parent.mkdir(parents=True, exist_ok=True)
        contact_sheet(generated).save(PREVIEW)
    print(f"PASS: {len(generated)} fitted wardrobe sheets and reference cels")


if __name__ == "__main__":
    main()
