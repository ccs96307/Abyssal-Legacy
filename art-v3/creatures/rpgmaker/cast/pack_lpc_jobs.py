#!/usr/bin/env python3
"""Pack six handcrafted occupation looks on the approved LPC human rig."""
from __future__ import annotations
import argparse
import hashlib
from pathlib import Path
import sys
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
ART = ROOT / "godot/Assets/Art"
RUNTIME = ART / "CharactersRpgMaker"
IDLE = ART / "SwordReference/lpc_idle.png"
WALK = ART / "SwordReference/lpc_walk.png"
CELL, ROWS = 128, 4
DISPLAY = {
    "smith": "SMITH · WOMAN", "farmer": "MILLER · FARMER",
    "apothecary": "APOTHECARY · WOMAN", "cook": "COOK · MAN",
    "mason": "MASON · WOMAN", "cartographer": "CARTOGRAPHER · MAN",
}
FILES = {name: f"job_{name}_lpc" for name in DISPLAY}
CONTACT = HERE / "lpc_jobs_contact.png"
LPC_SOURCE = ROOT / "art-v3/third-party/lpc-workshop/source"
LPC_CREDIT_SOURCE = ROOT / "art-v3/third-party/lpc-workshop/SELECTED_CREDITS.csv"
LPC_CREDITS = HERE / "PROFESSION_LPC_LAYERS.csv"
SOURCE_ROWS = (2, 1, 3, 0)  # Universal LPC Up, Left, Down, Right -> game Down, Left, Right, Up.
def _layer(z, idle, walk, tone=None):
    return (z, idle, walk, tone)


# Native Universal LPC source cels. Every source cel remains 64x64 and is
# translated by (+32,+32) into the approved 128px body atlas; no resampling.
JOB_LAYERS = {
    "smith": [
        _layer(10,"body/bodies/female/idle.png","body/bodies/female/walk.png"),
        _layer(20,"legs/pants/thin/idle.png","legs/pants/thin/walk.png"),
        _layer(25,"feet/boots/basic/thin/idle.png","feet/boots/basic/thin/walk.png"),
        _layer(35,"torso/clothes/longsleeve/longsleeve/female/idle.png","torso/clothes/longsleeve/longsleeve/female/walk.png"),
        _layer(40,None,"torso/aprons/apron/male/walk/leather.png"),
        _layer(100,"head/heads/human/female/idle.png","head/heads/human/female/walk.png"),
        _layer(5,"hair/high_ponytail/adult/bg/idle.png","hair/high_ponytail/adult/bg/walk.png","chestnut_hair"),
        _layer(120,"hair/high_ponytail/adult/fg/idle.png","hair/high_ponytail/adult/fg/walk.png","chestnut_hair"),
        _layer(140,None,"tools/hammer/male/walk.png"),
    ],
    "farmer": [
        _layer(10,"body/bodies/female/idle.png","body/bodies/female/walk.png"),
        _layer(20,"legs/pants/thin/idle.png","legs/pants/thin/walk.png"),
        _layer(25,"feet/boots/basic/thin/idle.png","feet/boots/basic/thin/walk.png"),
        _layer(35,"torso/clothes/longsleeve/longsleeve/female/idle.png","torso/clothes/longsleeve/longsleeve/female/walk.png"),
        _layer(38,"torso/aprons/overalls/female/idle/forest.png","torso/aprons/overalls/female/walk/forest.png"),
        _layer(100,"head/heads/human/female/idle.png","head/heads/human/female/walk.png"),
        _layer(5,"hair/high_ponytail/adult/bg/idle.png","hair/high_ponytail/adult/bg/walk.png","chestnut_hair"),
        _layer(120,"hair/high_ponytail/adult/fg/idle.png","hair/high_ponytail/adult/fg/walk.png","chestnut_hair"),
        _layer(140,None,"tools/hoe/bg/walk.png"),
        _layer(150,None,"tools/hoe/fg/walk.png"),
    ],
    "apothecary": [
        _layer(5,"cape/tattered/bg/idle.png","cape/tattered/bg/walk.png","herbal_cloak"),
        _layer(10,"body/bodies/female/idle.png","body/bodies/female/walk.png"),
        _layer(20,"legs/pants/thin/idle.png","legs/pants/thin/walk.png"),
        _layer(25,"feet/boots/basic/thin/idle.png","feet/boots/basic/thin/walk.png"),
        _layer(35,"torso/clothes/longsleeve/longsleeve/female/idle.png","torso/clothes/longsleeve/longsleeve/female/walk.png","herbal_shirt"),
        _layer(100,"head/heads/human/female/idle.png","head/heads/human/female/walk.png"),
        _layer(5,"hair/high_ponytail/adult/bg/idle.png","hair/high_ponytail/adult/bg/walk.png","brown_hair"),
        _layer(120,"hair/curly_short/adult/idle.png","hair/curly_short/adult/walk.png","brown_hair"),
        _layer(85,"cape/tattered/fg/idle.png","cape/tattered/fg/walk.png","herbal_cloak"),
    ],
    "cook": [
        _layer(10,"body/bodies/male/idle.png","body/bodies/male/walk.png"),
        _layer(20,"legs/pants/male/idle.png","legs/pants/male/walk.png"),
        _layer(25,"feet/boots/basic/male/idle.png","feet/boots/basic/male/walk.png"),
        _layer(35,"torso/clothes/longsleeve/longsleeve/male/idle.png","torso/clothes/longsleeve/longsleeve/male/walk.png"),
        _layer(40,None,"torso/aprons/apron/male/walk/leather.png","linen_apron"),
        _layer(100,"head/heads/human/male/idle.png","head/heads/human/male/walk.png"),
        _layer(110,"beards/beard/trimmed/idle.png","beards/beard/trimmed/walk.png","dark_hair"),
        _layer(120,"hair/curly_short/adult/idle.png","hair/curly_short/adult/walk.png","dark_hair"),
    ],
    "mason": [
        _layer(10,"body/bodies/female/idle.png","body/bodies/female/walk.png"),
        _layer(20,"legs/pants/thin/idle.png","legs/pants/thin/walk.png"),
        _layer(25,"feet/boots/basic/thin/idle.png","feet/boots/basic/thin/walk.png"),
        _layer(35,"torso/clothes/longsleeve/longsleeve/female/idle.png","torso/clothes/longsleeve/longsleeve/female/walk.png"),
        _layer(38,"torso/aprons/overalls/male/idle/bluegray.png","torso/aprons/overalls/male/walk/bluegray.png","stone_overalls"),
        _layer(100,"head/heads/human/female/idle.png","head/heads/human/female/walk.png"),
        _layer(110,"hair/curly_short/adult/idle.png","hair/curly_short/adult/walk.png","chestnut_hair"),
        _layer(120,"hat/cloth/bandana/adult/idle.png","hat/cloth/bandana/adult/walk.png","mason_bandana"),
        _layer(140,None,"tools/pickaxe/male/walk.png"),
    ],
    "cartographer": [
        _layer(5,"cape/tattered/bg/idle.png","cape/tattered/bg/walk.png","map_cloak"),
        _layer(10,"body/bodies/male/idle.png","body/bodies/male/walk.png"),
        _layer(20,"legs/pants/male/idle.png","legs/pants/male/walk.png"),
        _layer(25,"feet/boots/basic/male/idle.png","feet/boots/basic/male/walk.png"),
        _layer(35,"torso/clothes/longsleeve/longsleeve/male/idle.png","torso/clothes/longsleeve/longsleeve/male/walk.png","map_shirt"),
        _layer(100,"head/heads/human/male/idle.png","head/heads/human/male/walk.png"),
        _layer(110,"hair/curly_short/adult/idle.png","hair/curly_short/adult/walk.png","chestnut_hair"),
        _layer(8,"backpack/straps/male/walk/leather.png","backpack/straps/male/walk/leather.png"),
        _layer(85,"cape/tattered/fg/idle.png","cape/tattered/fg/walk.png","map_cloak"),
    ],
}

TONES = {
    "chestnut_hair": dict(zip(((38,13,20),(106,17,8),(164,38,0),(191,64,0),(229,86,0),(255,138,0)),((32,12,13),(58,19,14),(99,32,11),(129,49,10),(182,85,14),(210,129,2)))),
    "brown_hair": dict(zip(((38,13,20),(106,17,8),(164,38,0),(191,64,0),(229,86,0),(255,138,0)),((38,26,27),(68,44,42),(103,63,55),(137,86,68),(174,119,86),(210,163,124)))),
    "dark_hair": dict(zip(((38,13,20),(106,17,8),(164,38,0),(191,64,0),(229,86,0),(255,138,0)),((29,27,30),(48,43,43),(69,59,56),(93,76,68),(127,103,86),(164,139,111)))),
    "herbal_shirt": {(149,128,128):(20,49,48),(196,181,159):(31,82,67),(229,230,199):(54,123,81),(255,255,255):(111,165,115),(77,74,93):(21,39,40),(40,24,32):(20,30,31)},
    "map_shirt": {(149,128,128):(26,38,67),(196,181,159):(39,57,94),(229,230,199):(67,91,133),(255,255,255):(136,156,189),(77,74,93):(23,31,53),(40,24,32):(19,25,40)},
    "herbal_cloak": {(149,128,128):(27,59,52),(196,181,159):(45,104,79),(229,230,199):(91,151,111),(255,255,255):(166,202,147),(77,74,93):(22,43,45),(40,24,32):(20,32,32)},
    "linen_apron": {(29,15,14):(47,39,34),(49,18,16):(79,57,43),(37,12,1):(79,57,43),(75,43,19):(161,143,112),(112,67,37):(211,196,163),(117,80,45):(235,221,190),(154,111,55):(250,240,218),(120,44,11):(184,161,126),(156,61,19):(250,240,218),(83,30,6):(161,143,112),(82,29,6):(161,143,112)},
    "stone_overalls": {(17,21,11):(35,35,34),(46,64,58):(60,67,65),(49,91,73):(105,108,101),(85,126,133):(170,160,137),(121,151,157):(215,200,171),(11,43,40):(44,45,43)},
    "map_cloak": {(149,128,128):(33,46,77),(196,181,159):(48,70,112),(229,230,199):(77,107,151),(255,255,255):(151,178,205),(77,74,93):(24,34,62),(40,24,32):(17,24,43)},
    "mason_bandana": {(149,128,128):(127,99,60),(196,181,159):(181,147,86),(229,230,199):(217,184,109),(255,255,255):(235,211,147),(77,74,93):(92,70,44),(40,24,32):(45,35,28)},
}


def used_lpc_layers():
    result = {}
    for job, layers in JOB_LAYERS.items():
        uses = set()
        for _z, idle, walk, tone in layers:
            for path in (idle, walk):
                if path:
                    uses.add((path, tone or "original"))
        result[job] = sorted(uses)
    return result


def source_cel(path, row, frame, tone=None):
    image = Image.open(LPC_SOURCE / path).convert("RGBA")
    size = image.height // ROWS
    if size != 64 or image.height != size * ROWS or image.width % size:
        raise ValueError(f"Expected untouched 64px LPC cells in {path}, got {image.size}")
    frame = min(frame, image.width // size - 1)
    y = SOURCE_ROWS[row] * size
    cel = image.crop((frame * size, y, (frame + 1) * size, y + size))
    substitutions = TONES.get(tone, {})
    if substitutions:
        pixels = bytearray(cel.tobytes())
        for index in range(0, len(pixels), 4):
            if pixels[index + 3]:
                replacement = substitutions.get(tuple(pixels[index:index+3]))
                if replacement:
                    pixels[index:index+3] = bytes(replacement)
        cel = Image.frombytes("RGBA", cel.size, bytes(pixels))
    return cel


def draw_job_accessory(cell, job, row):
    draw = ImageDraw.Draw(cell)
    if job == "farmer":
        if row in (0,3):
            draw.polygon([(48,54),(51,51),(57,50),(72,50),(79,52),(81,55),(77,57),(52,57)],fill=(121,82,36),outline=(48,38,29))
            draw.polygon([(55,51),(57,45),(62,42),(68,43),(73,48),(75,52)],fill=(194,151,70),outline=(48,38,29))
            draw.line([(57,48),(63,45),(69,46),(73,50)],fill=(229,192,105),width=2)
            draw.line([(52,54),(60,55),(69,54),(78,55)],fill=(226,183,90),width=1)
        else:
            draw.polygon([(54,54),(57,51),(64,51),(72,53),(76,56),(72,58),(57,57)],fill=(121,82,36),outline=(48,38,29))
            draw.polygon([(58,52),(60,46),(65,43),(71,46),(74,52)],fill=(194,151,70),outline=(48,38,29))
            draw.line([(61,48),(66,46),(71,49)],fill=(229,192,105),width=1)
    elif job == "cook":
        if row in (0,3):
            draw.polygon([(55,53),(55,48),(58,46),(58,42),(62,40),(68,40),(72,43),(73,49),(77,52),(75,55),(56,55)],fill=(239,233,212),outline=(47,40,36))
            draw.polygon([(59,48),(59,43),(62,42),(67,42),(70,44),(70,49)],fill=(255,251,233))
            draw.line([(57,52),(74,52)],fill=(156,145,126),width=2)
        else:
            draw.polygon([(59,53),(60,47),(63,42),(68,41),(72,44),(74,50),(77,53),(74,55),(59,55)],fill=(239,233,212),outline=(47,40,36))
            draw.polygon([(63,48),(64,43),(68,42),(71,45),(72,49)],fill=(255,251,233))
            draw.line([(60,52),(75,52)],fill=(156,145,126),width=2)
    elif job == "apothecary":
        # One bottle sits inside a stitched belt holster, sharing pixels with the belt.
        x = 66
        draw.rectangle((x-1,76,x+6,86),fill=(71,48,34),outline=(35,31,29))
        draw.line([(x,77),(x+5,77)],fill=(170,119,63),width=1)
        draw.rectangle((x+1,77,x+4,85),fill=(45,50,41),outline=(31,33,30))
        draw.rectangle((x+2,79,x+3,84),fill=(57,144,103))
        draw.rectangle((x+2,75,x+3,78),fill=(194,151,71))
        draw.point((x+2,80),fill=(198,231,163))
    elif job == "cartographer":
        # Folded field chart and compass are secured to a belt pouch, not floating.
        x = 65
        draw.rectangle((x-1,76,x+5,84),fill=(94,65,43),outline=(42,34,30))
        draw.line([(x,77),(x+4,77)],fill=(180,130,70),width=1)
        draw.rectangle((x+1,78,x+3,82),fill=(211,190,143),outline=(70,54,38))
        draw.point((x+2,79),fill=(244,226,179))
        draw.point((x+2,81),fill=(140,111,73))
        draw.ellipse((x+4,80,x+6,82),fill=(221,174,65),outline=(69,51,32))


def compose_native_lpc(job, motion):
    count = 2 if motion == "idle" else 9
    sheet = Image.new("RGBA", (count * CELL, ROWS * CELL))
    for row in range(ROWS):
        for frame in range(count):
            cel = Image.new("RGBA", (CELL, CELL))
            for _z, idle_path, walk_path, tone in sorted(JOB_LAYERS[job], key=lambda item: item[0]):
                path = idle_path if motion == "idle" and idle_path else walk_path
                if path:
                    source_frame = frame if motion == "walk" or idle_path else 0
                    cel.alpha_composite(source_cel(path,row,source_frame,tone),(32,32))
            draw_job_accessory(cel,job,row)
            sheet.alpha_composite(cel,(frame*CELL,row*CELL))
    return sheet


def write_provenance(check=False):
    import csv
    from io import StringIO
    with LPC_CREDIT_SOURCE.open(encoding="utf-8",newline="") as stream:
        source_rows={row["source_png"]:row for row in csv.DictReader(stream)}
    fields=("profession_role","source_png","palette_transform","adaptation","authors","selected_license","upstream_licenses","original_urls","upstream_source_url","upstream_notes","sha256")
    rows=[]
    for job,uses in used_lpc_layers().items():
        for path,tone in uses:
            record=source_rows.get(path)
            if record is None:
                raise ValueError(f"Missing source attribution for LPC layer {path}")
            actual_hash=hashlib.sha256((LPC_SOURCE/path).read_bytes()).hexdigest()
            if record["sha256"] != actual_hash:
                raise ValueError(f"Attribution hash differs from the pinned LPC source for {path}")
            rows.append({"profession_role":f"job_{job}","source_png":path,"palette_transform":tone,
                         "adaptation":"Native 64px cel translated +32,+32 into a 128px cell; no resampling.",
                         **{field:record[field] for field in fields[4:]}})
    buffer=StringIO(newline="")
    writer=csv.DictWriter(buffer,fieldnames=fields,lineterminator="\n")
    writer.writeheader(); writer.writerows(rows)
    content=buffer.getvalue()
    if check:
        if not LPC_CREDITS.exists() or LPC_CREDITS.read_text(encoding="utf-8") != content:
            raise ValueError(f"{LPC_CREDITS.name} is out of date")
    else:
        LPC_CREDITS.write_text(content,encoding="utf-8")


def build(*, update_provenance=True):
    result = {}
    for name in FILES:
        idle_sheet = compose_native_lpc(name, "idle")
        walk_sheet = compose_native_lpc(name, "walk")
        result[name] = idle_sheet, walk_sheet
    write_provenance(check=not update_provenance)
    return result


def contact(atlases):
    names=['hero',*FILES]
    scale=4
    gap=8
    label=22
    crop=(44,40,86,97)
    cw,ch=crop[2]-crop[0],crop[3]-crop[1]
    image=Image.new('RGBA',(gap+len(names)*(cw*scale+gap),label+ROWS*(ch*scale+gap)),(27,25,26,255))
    draw=ImageDraw.Draw(image)
    hero=Image.open(IDLE).convert('RGBA')
    for i,name in enumerate(names):
        x=gap+i*(cw*scale+gap)
        draw.text((x,5),'APPROVED HERO' if name=='hero' else DISPLAY[name],fill=(241,225,190,255))
        sheet=hero if name=='hero' else atlases[name][0]
        for row in range(ROWS):
            card=sheet.crop((crop[0],row*CELL+crop[1],crop[2],row*CELL+crop[3]))
            image.alpha_composite(card.resize((cw*scale,ch*scale),Image.Resampling.NEAREST),(x,label+row*(ch*scale+gap)))
    return image

def check(atlases):
    write_provenance(check=True)
    for name, (idle, walk) in atlases.items():
        if idle.size != (2 * CELL, ROWS * CELL) or walk.size != (9 * CELL, ROWS * CELL):
            raise ValueError(f"{name}: atlas geometry drift")
        for suffix, expected in (("idle", idle), ("walk", walk)):
            path = RUNTIME / f"{FILES[name]}_{suffix}.png"
            actual = Image.open(path).convert("RGBA")
            if actual.size != expected.size or actual.tobytes() != expected.tobytes():
                raise ValueError(f"{path.name} differs from deterministic rebuild")
            for row in range(ROWS):
                for frame in range(expected.width // CELL):
                    bounds = expected.getchannel("A").crop((frame*CELL,row*CELL,(frame+1)*CELL,(row+1)*CELL)).getbbox()
                    if bounds is None or not 93 <= bounds[3] <= 96:
                        raise ValueError(f"{name}: foot plane drift in {suffix} row {row}, frame {frame}: {bounds}")

    if Image.open(CONTACT).convert("RGBA").tobytes() != contact(atlases).tobytes():
        raise ValueError(f"{CONTACT.name} is out of date")
    print("LPC jobs check passed: six occupations, 128px rig, exact feet and 2 idle + 9 walk cels.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    try:
        atlases = build(update_provenance=not options.check)
        if not options.check:
            RUNTIME.mkdir(parents=True, exist_ok=True)
            for name, (idle, walk) in atlases.items():
                idle.save(RUNTIME / f"{FILES[name]}_idle.png", optimize=True)
                walk.save(RUNTIME / f"{FILES[name]}_walk.png", optimize=True)
            contact(atlases).save(CONTACT, optimize=True)
        check(atlases)
    except (OSError, ValueError) as error:
        print(f"Job art error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
