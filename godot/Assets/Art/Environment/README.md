# Runtime environment plates

`00_entrance.png` through `05_abyss.png` are the six floor scene backplates. Each is a 960×540 RGB image derived from an original generated biome concept, reduced to a 64-color palette at 480×270 and enlarged with nearest-neighbor sampling. The source concepts and reproducible cleanup workflow live in `art-v3/environment/`; SHA-256 values match `art-v3/environment/backgrounds/pixel_room_manifest.json`.

Godot renders each plate as a 480×270 logical chamber, matching the 2× gameplay camera and the source image's logical canvas. `DungeonWorld` adds three seed-positioned scene chambers per floor, with blocked architectural edges and a connected central route. Actors, markers and HUD render above the artwork. The artwork remains visual room dressing; wall collisions come from the generated walkability grid.

## Source mapping

| Floor | Runtime file | Art source |
| --- | --- | --- |
| 0 | `00_entrance.png` | `art-v3/environment/backgrounds/00_entrance_pixel.png` |
| 1 | `01_dungeon.png` | `art-v3/environment/backgrounds/01_dungeon_pixel.png` |
| 2 | `02_goblin_hold.png` | `art-v3/environment/backgrounds/02_goblin_hold_pixel.png` |
| 3 | `03_gloom_cavern.png` | `art-v3/environment/backgrounds/03_gloom_cavern_pixel.png` |
| 4 | `04_necropolis.png` | `art-v3/environment/backgrounds/04_necropolis_pixel.png` |
| 5 | `05_abyss.png` | `art-v3/environment/backgrounds/05_abyss_pixel.png` |

Run `tools/run-game.sh --headless --script res://tests/environment_backplate_smoke.gd` to verify imports, floor-specific selection inputs, deterministic layouts, and connected spawn-to-exit movement. Run `tools/run-game.sh --script res://tests/art_integration_capture.gd` with a display to capture an actual rendered Floor 0 review image under `docs/art/`.
