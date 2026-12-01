# Visual QA — art-v2 first-pass review

## Review scope and evidence
Reviewed the actual generated sprite sheets and six TileSet atlases through `art-v2/preview/contact_sheet.png`, then inspected the wanderer, goblin, slime, guardian, cleric and Floor 1 atlas at enlarged nearest-neighbor scale. This is a first-pass asset review only. These files have **not** been reviewed inside a Godot scene; no in-engine art approval or player-facing quality acceptance is claimed.

## Internal craft rubric
Scale: 1 = blocking, 3 = usable first pass, 5 = release ready. Scores are an internal author review of source images, not independent review or Product Owner approval.

| Area | Score | Evidence-based finding |
|---|---:|---|
| Palette coherence | 4/5 | Shared blue-ink outline, teal cloth, brass focal accents and per-floor ramps make the set feel related. Biome ramps are present and deterministic. |
| Sprite readability | 3/5 | Wanderer, goblin, slime, cleric and the larger guardian are distinct at their source sizes. This should be checked again at the actual in-game scale and against textured floors. |
| Animation coverage | 3/5 | Player, goblin and cleric have cardinal 4-frame walk sheets; slime has a 4-frame pulse. Guardian only has a quiet pulse, so boss attack, hit, phase-change and death animations remain a substantial gap. |
| TileSet utility | 3/5 | Six themed 16px atlases include floor, etched/rubble/rune variants, wall planes, corners, pillar, torch, growth, grave and objective marker motifs. Verify autotile edges and movement readability in an actual level. |
| Icon clarity | 3/5 | Seven 24px icons use consistent contrast. Inventory readability at the final UI size has not been tested. |
| VFX readability | 2/5 | Source strips exist for slash, hit and dodge, but animation timing, contrast under scene lighting and hitbox correspondence are unverified. |
| UI texture | 2/5 | A panel texture exists, but final UI composition, type and state styling are outside this asset pass. |
| In-engine integration | Not reviewed | No Godot import or scene shot was available during this art pass. |

## Issues found and follow-up
1. The first contact-sheet layout caused long labels to collide. It was corrected to compact labels before this review artifact was kept.
2. Guardian animation coverage is idle-only. Create telegraph/attack/recovery/phase transition/death poses before claiming boss art complete.
3. Floor atlases need to be painted into actual rooms with shadow/lighting and collision edges. Source atlases alone do not prove the scene has sufficient environmental detail.
4. Art should be reviewed at 2× and 3× integer scale against each biome. Adjust contrast if any enemy or pickup loses its silhouette.
5. Independent Art Director and QA review are still required after Godot integration.

## Rebuild and verify

```sh
python3 art-v2/tools/build_pixel_art.py
python3 - <<'PY'
from pathlib import Path
from PIL import Image
for p in sorted(Path('art-v2').rglob('*.png')):
    im=Image.open(p)
    assert im.mode == 'RGBA', (p,im.mode)
    assert im.width > 0 and im.height > 0, p
print('PNG dimension/mode check passed')
PY
```

## Godot runtime import check
The source art was staged into `godot/Assets/Art/` with the deterministic staging script, imported by Godot 4.7.2 .NET, and displayed in the standalone `Scenes/ArtPreview.tscn` review board. A real renderer capture is saved as `godot_art_preview.png`. This confirms texture loading, nearest-filtered atlas cropping, six biome tile samples, character animation loops, FX strips, and item icon atlas in the Godot Compatibility renderer. Visual review found the character hierarchy and core/loot accents readable at preview scale. The atlas repeats the same structural motif across the biome ramps; stronger biome-specific silhouettes are a follow-up. Guardian has only idle pulse, and FX strips still need validation against real attack timing. It is a review board, not representative of final in-level composition, combat readability, or final independent art acceptance.

Build and runtime evidence:

```sh
tools/test-headless.sh
DOTNET_ROOT="$PWD/tools/dotnet" PATH="$PWD/tools/dotnet:$PATH" \
  tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 \
  --path godot --scene res://Scenes/ArtPreview.tscn --fixed-fps 1 \
  --write-movie /tmp/godot-art-preview.avi --quit-after 3
```

Observed: C# build 0 warnings/0 errors; existing combat scene and mechanics smoke scripts passed; art preview rendered at 1280×720 using OpenGL 3.3 NVIDIA RTX 5070 Ti Laptop GPU. Movie frame 1 was extracted to the PNG above for review. The headless dummy renderer did not support movie capture and segfaulted; the display-backed OpenGL capture succeeded. That headless capture limitation does not affect the normal headless scene import/load check.
