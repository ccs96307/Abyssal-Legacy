# Creature animation pack

## Goblin Archer and Captain

The campaign, surface encounters, Art Preview, and Workshop share the native Goblin Archer and Captain atlases. The Captain's rush variant uses the charge cels. The original [high-resolution goblin paintings](goblin-hd/PROMPTS.md) are kept in this directory. Each logical world unit uses several source pixels. The imported rectangles retain their position inside a 128 × 128 logical cell and keep the sole line at Y=96. The archer's release points and both roles' attack cels are registered in the [runtime manifest](../../godot/Assets/Art/CreaturesV3/manifest.json).

From the project root, run `python3 art-v3/creatures/rebuild_goblins.py` to rebuild both atlases. Add `--check` to verify the PNGs and runtime manifest. The packer stores occupied pixels at their painted resolution and restores transparent margins through Godot's atlas regions. The renderer normalizes source density separately from gameplay scale.

## Earlier concepts and sheets

The previews below record the original creature study by `../tools/creature_sheets.py`.

- `preview/creature_action_contact.png` shows the enemy silhouettes and action examples.
- `preview/guardian_states_3x.png` shows the Guardian's action progression at 3× nearest-neighbor scale.
- `preview/guardian_concept_cleanup_review.png` compares the generated original concept, the hand-cleaned 64×64 idle cell, and the action review.
- `preview/guardian_scale_review.png` compares native 64×64, the project's 2× camera view (128 screen pixels), and a 4× pixel closeup.
- `preview/enemy_scale_review.png` shows all seven enemy sheets at the project's 2× camera view with idle and a middle attack pose.
- `concepts/abyssal_guardian_pixel_concept_raw.png` is the original generated visual design source. The runtime sprites are manually redrawn pixel clusters; the raw image is not used as a runtime texture.
- `concepts/enemy_roster_pixel_concept_raw.png` is an original generated lineup reference for the seven enemy archetypes; its designs are manually redrawn into runtime pixels.
- `sheets/abyssal_guardian_actions_fallback_v1.png` preserves the earlier Guardian sheet.

## Sheet contract

All layouts are action-major, then cardinal direction rows in `north, west, east, south` order. Frames run left-to-right; shorter enemy actions hold their last frame to four columns. Import with nearest-neighbor filtering.

| Actors | Cell | Actions (frames @ FPS) |
| --- | ---: | --- |
| Goblin Archer, Goblin Captain, Skeleton Warrior, Skeleton Archer, Tomb Guardian | 32×40 | idle 4@5, walk 4@7, attack 4@12, hit 2@10, death 4@6 |
| Cave Spider, Giant Rat | 32×32 | idle 4@5, walk 4@7, attack 4@12, hit 2@10, death 4@6 |
| Abyssal Guardian | 64×64 | idle 4@5, telegraph 4@8, melee 4@12, slam 4@9, rift 5@9, hit 3@10, phase_shift 6@6, recovery 4@6, death 6@7 |

Exact sizes, hashes, palettes, loop flags, and per-action metadata are in `manifest.json`.

## Rebuild and validation

From the project root:

```sh
python3 art-v3/tools/creature_sheets.py
```

The generator checks cell alignment, populated frames, progressive frame differences, and cardinal-facing differences on idle, walk, and attack rows. It regenerates both contact sheets and the manifest.

## Remaining coverage

- No Godot scene or import integration is included in this art task; game-scale playback, weapon layering, and timing still need engine review.
- No player sprite/action sheet or player weapon attachment pass is present.
- No slime attack/hit/death redesign is present; existing art-v2 slime pulse remains.
- The goblin variants are Archer and Captain only; standard Warrior, Spearman, Shaman, and palette variants are absent.
- Cave Spider has only the base species; no hatchling/queen variants, web cast, or climbing animation is present.
- Skeleton variants are Warrior and Archer only; no Brute/Shield elite or projectile attachment art is present.
- Undead coverage is the single Tomb Guardian; no alternate guard weapon/elite palette is present.
- Rat coverage is the base Giant Rat; no small rat/nest variants are present.
- Enemy sheets have idle, walk, attack, hit, and death only; they do not include separate stun or telegraph/recovery animations. The Guardian has the nine boss actions listed above.
- Independent final art approval is pending.
