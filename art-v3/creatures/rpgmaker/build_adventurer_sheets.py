#!/usr/bin/env python3
"""Pack generated adventurer poses into RPG Maker MV/MZ single-character sheets.

Input generation sheets use a 3x4 layout on an opaque near-white preview pattern.
This script removes that generated backdrop, scales each pose into 48px transparent
cells, and writes the runtime-compatible walk and attack charsets.
"""
from pathlib import Path
from PIL import Image
import hashlib
import json

ROOT = Path(__file__).resolve().parent
RUNTIME = ROOT.parents[2] / "godot" / "Assets" / "Art" / "CharactersRpgMaker"
SOURCE = ROOT / "source"
CELL = 48


def transparent_cells(path: Path) -> list[list[Image.Image]]:
    src = Image.open(path).convert("RGB")
    if src.width % 3 or src.height % 4:
        raise ValueError(f"Expected 3x4 grid in {path}, got {src.size}")
    cw, ch = src.width // 3, src.height // 4
    rgba = src.convert("RGBA")
    px = rgba.load()
    # ImageGen rendered an opaque checker preview. Remove only neutral bright
    # pixels connected to each cell's edge, preserving enclosed ivory cloth/steel.
    from collections import deque
    cells = []
    for row in range(4):
        line = []
        for col in range(3):
            cell = rgba.crop((col * cw, row * ch, (col + 1) * cw, (row + 1) * ch))
            cp = cell.load()
            seen = bytearray(cw * ch)
            queue = deque()
            def is_background(x, y):
                r, g, b, _ = cp[x, y]
                return min(r, g, b) >= 190 and max(r, g, b) - min(r, g, b) <= 14
            for x in range(cw):
                for y in (0, ch - 1):
                    if is_background(x, y):
                        idx = y * cw + x
                        if not seen[idx]: seen[idx] = 1; queue.append((x, y))
            for y in range(ch):
                for x in (0, cw - 1):
                    if is_background(x, y):
                        idx = y * cw + x
                        if not seen[idx]: seen[idx] = 1; queue.append((x, y))
            while queue:
                x, y = queue.popleft()
                r, g, b, _ = cp[x, y]
                cp[x, y] = (r, g, b, 0)
                for nx, ny in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)):
                    if 0 <= nx < cw and 0 <= ny < ch:
                        idx = ny * cw + nx
                        if not seen[idx] and is_background(nx, ny):
                            seen[idx] = 1; queue.append((nx, ny))
            line.append(cell)
        cells.append(line)
    return cells


def pack(source: Path, destination: Path):
    cells = transparent_cells(source)
    sheet = Image.new("RGBA", (CELL * 3, CELL * 4), (0, 0, 0, 0))
    for row in range(4):
        for col in range(3):
            pose = cells[row][col]
            bbox = pose.getchannel("A").getbbox()
            if not bbox:
                raise ValueError(f"Empty pose at row {row}, column {col} in {source}")
            pose = pose.crop(bbox)
            scale = min(42 / pose.height, 42 / pose.width)
            size = (max(1, round(pose.width * scale)), max(1, round(pose.height * scale)))
            pose = pose.resize(size, Image.Resampling.NEAREST)
            x = (CELL - pose.width) // 2
            y = CELL - 2 - pose.height
            sheet.alpha_composite(pose, (col * CELL + x, row * CELL + y))
    destination.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(destination, optimize=True)
    return hashlib.sha256(destination.read_bytes()).hexdigest()


RUNTIME.mkdir(parents=True, exist_ok=True)
walk = pack(SOURCE / "adventurer_walk_generated.png", ROOT / "$Wanderer.png")
attack = pack(SOURCE / "adventurer_attack_generated.png", ROOT / "$Wanderer_Attack.png")
shutil_targets = [
    (ROOT / "$Wanderer.png", RUNTIME / "$Wanderer.png"),
    (ROOT / "$Wanderer_Attack.png", RUNTIME / "$Wanderer_Attack.png"),
]
for src, dest in shutil_targets:
    dest.write_bytes(src.read_bytes())
portrait_path = RUNTIME / "AdventurerPortrait.png"
manifest = {
    "format": "RPG Maker MV/MZ single-character charset ($ prefix)",
    "frame_size": [48, 48],
    "sheet_size": [144, 192],
    "columns": 3,
    "pattern_order": ["left_step_or_windup", "standing_or_committed", "right_step_or_recovery"],
    "direction_rows": ["down", "left", "right", "up"],
    "attack_sheet": "$Wanderer_Attack.png",
    "walk_sheet": "$Wanderer.png",
    "portrait_file": "AdventurerPortrait.png",
    "portrait_runtime_path": "res://Assets/Art/CharactersRpgMaker/AdventurerPortrait.png",
    "walk_sha256": walk,
    "attack_sha256": attack,
    "portrait_sha256": hashlib.sha256(portrait_path.read_bytes()).hexdigest(),
    "provenance": {
        "method": "OpenAI built-in image_gen; source generations retained under source/",
        "walk_prompt": "Original chestnut-haired forest-green hooded adventurer, 3x4 cardinal walk charset.",
        "attack_prompt": "Matching adventurer identity; four directional wind-up, committed sword attack, recovery poses.",
        "packing": "build_adventurer_sheets.py; opaque near-white generated preview backdrop removed; individual poses nearest-neighbor scaled into 48x48 RGBA cells."
    },
    "note": "Direction rows are down, left, right, up. Attack poses preserve rigid steel sword silhouettes and are authored per direction without mirroring."
}
(ROOT / "rpgmaker_manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
(RUNTIME / "rpgmaker_manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
print(json.dumps({"walk_sha256": walk, "attack_sha256": attack, "runtime": str(RUNTIME)}, indent=2))
