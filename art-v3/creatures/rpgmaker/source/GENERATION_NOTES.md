# Generated adventurer art provenance

The original sources in this directory were created with the built-in OpenAI `image_gen` tool on 2026-11-28. The walk and attack sheets were generated separately; the attack generation referenced the walk generation for identity and costume consistency. The portrait generation referenced the walk sheet. The opaque checker preview background was removed only where neutral bright pixels connected to the edge of each cell; each pose was nearest-neighbor fitted to a 48×48 RGBA cell by `build_adventurer_sheets.py`.

Source files:

- `adventurer_walk_generated.png` — `exec-ad75a777-8058-4875-a12f-e8726f476992.png`
- `adventurer_attack_generated.png` — `exec-98c4387b-fc9a-4121-ac83-f4d00edcb853.png`
- `adventurer_portrait_generated.png` — `exec-7a4bceac-492c-4158-a33a-53bd9d9b4a0b.png`

The image generation prompts requested an original classic fantasy adventurer with chestnut hair; a moss/forest-green hood worn behind the head; russet leather shoulder guards, bracers and belt; pale linen shirt; boots; satchel; and steel sword. The walk prompt specified a 3×4 directional charset, rows Down/Left/Right/Up, three alternating walk patterns. The attack prompt specified matching identity, 3×4 layout and wind-up/committed swing/recovery poses, with a rigid sword and no mirroring. The portrait prompt specified a centered bust portrait for inventory use, warm determined expression and a soft forest-green backdrop.

Validation performed: both runtime charsets are 144×192 RGBA and byte-match the source-of-truth sheets; portrait is 1254×1254 RGB. SHA-256 values are recorded in `rpgmaker_manifest.json`. Final walk and attack contact sheets were enlarged with nearest-neighbor filtering and visually inspected for the requested costume, direction order, walk variation and sword attack poses.
