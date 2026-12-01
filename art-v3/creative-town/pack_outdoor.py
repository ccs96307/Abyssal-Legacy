#!/usr/bin/env python3
"""Deterministically trim, scale, and package Creative Town outdoor sprites."""
import argparse
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "art-v3/creative-town/source"
OUT = ROOT / "godot/Assets/Art/CreativeTown/Outdoor"

CROPS = [
    ("wheat_0", (20, 11)), ("wheat_1", (26, 19)), ("wheat_2", (29, 28)),
    ("beans_0", (20, 11)), ("beans_1", (26, 19)), ("beans_2", (29, 28)),
]
DECOR = [
    ("flowerbed", (29, 28), (1, 1)),
    ("berry_bush", (31, 30), (1, 1)),
    ("streetlamp", (25, 51), (1, 1)),
    ("fountain", (62, 58), (2, 2)),
]


def clean_art(image, threshold=160, largest_only=False, min_pixels=8):
    """Drop transparent glows/fringe, then preserve all substantial art components."""
    image = image.convert("RGBA")
    pix = image.load(); w, h = image.size
    active = bytearray(w*h)
    for y in range(h):
        for x in range(w):
            i = y*w+x
            if pix[x,y][3] >= threshold: active[i] = 1
            else: pix[x,y] = (0,0,0,0)
    seen = bytearray(w*h); components = []
    for start, on in enumerate(active):
        if not on or seen[start]: continue
        seen[start] = 1; stack = [start]; comp = []
        while stack:
            i = stack.pop(); comp.append(i); x=i%w; y=i//w
            for ny in range(max(0,y-1),min(h,y+2)):
                for nx in range(max(0,x-1),min(w,x+2)):
                    j=ny*w+nx
                    if active[j] and not seen[j]: seen[j]=1;stack.append(j)
        components.append(comp)
    if not components: return image
    keep_ids = {id(comp) for comp in components}
    if largest_only:
        largest = max(components, key=len)
        keep_ids = {id(largest)}
    for comp in components:
        if id(comp) not in keep_ids or len(comp) < min_pixels:
            for i in comp: pix[i%w,i//w] = (0,0,0,0)
        else:
            for i in comp:
                x=i%w;y=i//w;r,g,b,_=pix[x,y];pix[x,y]=(r,g,b,255)
    return image


def crop_sheet(path, columns, rows):
    sheet = Image.open(path).convert("RGBA")
    if sheet.width % columns or sheet.height % rows:
        raise ValueError(f"{path.name} must divide evenly into {columns}x{rows} cells; got {sheet.size}")
    cw, ch = sheet.width // columns, sheet.height // rows
    cells = []
    for row in range(rows):
        for col in range(columns):
            cell = sheet.crop((col*cw, row*ch, (col+1)*cw, (row+1)*ch))
            # Multi-stalk crop clusters contain disconnected stems by design;
            # retain all meaningful components while cutting glow/strays.
            cell = clean_art(cell, threshold=160, min_pixels=8)
            box = cell.getchannel("A").getbbox()
            if not box: raise ValueError(f"Empty art in {path.name} cell ({col},{row})")
            cells.append((cell.crop(box), box, (cw, ch)))
    return cells


def fit(sprite, bounds):
    max_w, max_h = bounds
    scale = min(max_w / sprite.width, max_h / sprite.height)
    size = (max(1, round(sprite.width * scale)), max(1, round(sprite.height * scale)))
    return sprite.resize(size, Image.Resampling.NEAREST), (size[0]/sprite.width, size[1]/sprite.height)


def measure_feature(sprite, kind):
    """Find the visually brightest lamp glass or cyan fountain water cluster."""
    px = sprite.convert("RGB").load(); w, h = sprite.size
    candidates = []
    for y in range(h):
        for x in range(w):
            r,g,b = px[x,y]
            if kind == "light_glass_center_px" and r > 155 and g > 95 and r > g * 1.12 and g > b * 1.22:
                score = r + g - b
            elif kind == "water_spout_center_px" and b > r * 1.12 and g > r * 1.08 and b > 80:
                score = b + g - r
            else: continue
            candidates.append((score, x, y))
    if not candidates:
        raise ValueError(f"Could not identify {kind} in final {sprite.size}px sprite; mark manually")
    # Feature cluster should be in the top part of the object. Return a strong
    # candidate near the brightest candidate rather than a global RGB extreme.
    best = max(candidates, key=lambda v: (v[0], -v[2]))
    nearby = [(x,y) for _,x,y in candidates if abs(x-best[1]) <= 3 and abs(y-best[2]) <= 3]
    return [round(sum(x for x,_ in nearby)/len(nearby), 2), round(sum(y for _,y in nearby)/len(nearby), 2)]


def sprite_record(name, path, sprite, footprint, features=None):
    record = {
        "id": name, "file": path, "size_px": list(sprite.size),
        "anchor_px": [sprite.width // 2, sprite.height],
        "footprint_cells": list(footprint),
    }
    if features: record["features"] = features
    return record


def stone_mask_atlas(edge):
    """Compose 16 cardinal curb joins from the generated stone-edge material."""
    # Horizontal band keeps the authored top cap/front face; the narrow vertical
    # return is the same material turned edge-on, centered on the same junction.
    hband = edge.resize((32, 14), Image.Resampling.NEAREST)
    vband = edge.resize((32, 10), Image.Resampling.NEAREST).transpose(Image.Transpose.ROTATE_90)
    hcap = hband.crop((0, 0, 7, 14))
    vcap = vband.crop((0, 0, 10, 7))
    atlas = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
    regions = []
    for mask in range(16):
        tile = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
        west, east, north, south = bool(mask&8), bool(mask&2), bool(mask&1), bool(mask&4)
        # Horizontal arm from each connected boundary to the shared center.
        if west and east:
            tile.alpha_composite(hband, (0, 9))
        elif west:
            tile.alpha_composite(hband.crop((0,0,16,14)), (0,9))
        elif east:
            tile.alpha_composite(hband.crop((16,0,32,14)), (16,9))
        # Vertical side profile is narrower and meets the horizontal band at x=16.
        if north and south:
            tile.alpha_composite(vband, (11,0))
        elif north:
            tile.alpha_composite(vband.crop((0,0,10,16)), (11,0))
        elif south:
            tile.alpha_composite(vband.crop((0,16,10,32)), (11,16))
        # Close every exposed endpoint at the center; connected boundaries stay open.
        if west and not east:
            tile.alpha_composite(hcap, (13,9))
        elif east and not west:
            tile.alpha_composite(hcap.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (12,9))
        if north and not south:
            tile.alpha_composite(vcap, (11,13))
        elif south and not north:
            tile.alpha_composite(vcap.transpose(Image.Transpose.FLIP_TOP_BOTTOM), (11,12))
        if not (west or east or north or south):
            # Isolated capped block, same visual width as the joined center.
            tile.alpha_composite(hband.crop((10,0,22,14)), (10,9))
        x, y = (mask % 4) * 32, (mask // 4) * 32
        atlas.alpha_composite(tile, (x,y))
        regions.append({"id": f"mask_{mask:02x}", "region": [x,y,32,32]})
    return atlas, regions


def generate():
    crop_cells = crop_sheet(SOURCE / "outdoor-crops.png", 3, 2)
    decor_cells = crop_sheet(SOURCE / "outdoor-decor.png", 2, 2)
    records = []
    files = {}
    for i, (name, bounds) in enumerate(CROPS):
        raw, _, _ = crop_cells[i]
        sprite, _ = fit(raw, bounds)
        # The authored multi-stalk groups are intentionally wide; bring their
        # visible stage height up to the hero-relative target without widening
        # beyond one tile. These remain hard nearest-neighbor pixels.
        sprite = sprite.resize((sprite.width, bounds[1]), Image.Resampling.NEAREST)
        path = f"Crops/{name}.png"
        files[path] = sprite
        records.append(sprite_record(name, path, sprite, (1, 1)))
    for i, (name, bounds, footprint) in enumerate(DECOR):
        raw, _, _ = decor_cells[i]
        sprite, _ = fit(raw, bounds)
        features = None
        if name == "streetlamp": features = {"light_glass_center_px": measure_feature(sprite, "light_glass_center_px")}
        if name == "fountain": features = {"water_spout_center_px": [31, 7]}
        path = f"Decor/{name}.png"
        files[path] = sprite
        records.append(sprite_record(name, path, sprite, footprint, features))

    sign_source = SOURCE / "house-sign.png"
    if sign_source.exists():
        sign = clean_art(Image.open(sign_source), threshold=160, min_pixels=3)
        sign_box = sign.getchannel("A").getbbox()
        if not sign_box: raise ValueError(f"No house sign in {sign_source}")
        sign = sign.crop(sign_box)
        sign, _ = fit(sign, (30, 30))
        path = "Decor/house_sign.png"
        files[path] = sign
        records.append(sprite_record("house_sign", path, sign, (1,1)))

    edge_path = SOURCE / "outdoor-edging.png"
    edge = clean_art(Image.open(edge_path), threshold=160, largest_only=True)
    bbox = edge.getchannel("A").getbbox()
    if not bbox: raise ValueError(f"No stone edging in {edge_path}")
    edge = edge.crop(bbox)
    # A source straight segment can be either direction; constrain it to a
    # two-cell strip, then rotate by exact pixels for the perpendicular run.
    # The source's straight curb is very flat; raise its profile to a readable
    # half-hero edging while keeping the full two-cell run and crisp pixels.
    horizontal = edge.resize((64, 16), Image.Resampling.NEAREST)
    vertical = horizontal.transpose(Image.Transpose.ROTATE_90)
    for name, sprite, fp in (("stone_edge_east_west", horizontal, (2,1)),
                             ("stone_edge_north_south", vertical, (1,2))):
        path = f"{name}.png"; files[path] = sprite
        records.append(sprite_record(name, path, sprite, fp))
    stone_atlas, stone_masks = stone_mask_atlas(horizontal)
    files["stone_edge_tiles.png"] = stone_atlas
    records.append(sprite_record("stone_edge", "stone_edge_tiles.png", Image.new("RGBA", (32,32)), (1,1)))
    manifest = {"tile_size": 32, "anchor": "bottom center", "sprites": records}
    manifest["stone_masks"] = stone_masks
    return files, manifest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    files, manifest = generate()
    manifest_text = json.dumps(manifest, ensure_ascii=False, indent=2) + "\n"
    if args.check:
        for relpath, image in files.items():
            path = OUT / relpath
            if not path.exists(): raise SystemExit(f"Missing outdoor sprite: {path}")
            with Image.open(path) as saved:
                if saved.convert("RGBA").tobytes() != image.tobytes() or saved.size != image.size:
                    raise SystemExit(f"Outdoor sprite differs: {path}")
        if (OUT / "manifest.json").read_text() != manifest_text:
            raise SystemExit("Outdoor manifest differs")
    else:
        for relpath, image in files.items():
            path = OUT / relpath; path.parent.mkdir(parents=True, exist_ok=True)
            image.save(path, optimize=True)
        OUT.mkdir(parents=True, exist_ok=True)
        (OUT / "manifest.json").write_text(manifest_text)
    print(f"Verified {len(files)} outdoor sprites and feature anchors.")


if __name__ == "__main__":
    main()
