# Wanderer and Sister Mara pixel sheets

## Art pass v1.2

The Wanderer now uses a broad split crimson/magenta mantle, deep cobalt hair, dark steel and leather, teal sash/lantern light, and gold hardware. Expanded mantle panels and edge clusters strengthen the silhouette; the four sword-attack poses use a dark bevel, steel face, bright edge, gold guard, and a two-tone slash accent. Mara shares the cobalt, magenta, teal, and gold palette while retaining her parchment veil, reliquary and staff identity. The 1280×720 entrance capture was reviewed after a C# editor import/build; it displays the new Wanderer at gameplay scale. The NPC in that entrance shot is Keeper Ilyra, not Sister Mara. The 2× action contacts and 4× attack-direction preview below remain the cleric and weapon scale checks pending a scene that instantiates Mara.

## Reference-to-runtime workflow

`concepts/wanderer_concept_raw.png` and `concepts/sister_mara_concept_raw.png` are generated original design references only. Runtime art is generated deterministically by `tools/hero_cleric_sheets.py` from explicit pixel clusters, then saved as RGBA sheets; no raw generated image is embedded as a runtime texture. The generator updates source and runtime manifests, contact previews, sprite copies, and SHA-256 metadata.

## Runtime contract and exact keys

Each sheet is 144×1152 pixels: four 36×48 frames per column, 24 action/direction rows, action-major. Direction order is north, west, east, south. Frames advance left-to-right. `hit` uses two unique frames and holds frame 1 in columns 2–3; all other actions use four frames. The exact animation keys for both assets are:

`idle_north`, `idle_west`, `idle_east`, `idle_south`; `walk_north`, `walk_west`, `walk_east`, `walk_south`; `attack_north`, `attack_west`, `attack_east`, `attack_south`; `dodge_north`, `dodge_west`, `dodge_east`, `dodge_south`; `hit_north`, `hit_west`, `hit_east`, `hit_south`; `death_north`, `death_west`, `death_east`, `death_south`.

| Asset | Cell | Actions (frames each) | Sheet SHA-256 |
|---|---:|---|---|
| Wanderer | 36×48 | idle 4, walk 4, attack 4, dodge 4, hit 2, death 4 | `415ea1ce3664f0af02ed99f90123dac2bd011bd5994c4b0af6c5a078042a535f` |
| Sister Mara | 36×48 | idle 4, walk 4, attack 4, dodge 4, hit 2, death 4 | `b1b00a711d7720497365647790a76054ff4417ba12f05412a5c071a70dd22730` |

The authoritative source sheets live in `sheets/`; runtime copies and the runtime-only manifest are under `godot/Assets/Art/CreaturesV3/`. Rebuild and validate with:

```sh
python3 art-v3/tools/hero_cleric_sheets.py
cd godot && ../tools/run-game.sh --headless --script res://tests/hero_cleric_animation_smoke.gd
```

The smoke test loads both assets through `CreatureAnimationComponent`, checks 36×48 cells, all 24 keys per actor, exact frame counts and atlas regions for every used frame, and directional selection. Latest result: PASS. `preview/wanderer_hero_action_contact.png` and `preview/sister_mara_action_contact.png` are nearest-neighbor 2× game-scale contacts; `preview/wanderer_attack_scale_review.png` shows all four directions at 4× for weapon readability.

## Limits and integration status

The original supplied 1280×720 screenshot predates this art pass. A fresh in-game render now shows the integrated Wanderer and confirms its stronger palette/silhouette at game scale; Sister Mara should receive a corresponding in-scene review. This delivery does not establish combat-timing alignment. Tiny directional details and animation cadence should be rechecked during movement/combat.
