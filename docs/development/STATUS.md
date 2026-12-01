# MVP delivery status

## Product

The native Godot 4.7.2 .NET Linux x86_64 game is playable from Floor 0 through Floor 5. The authored scope includes five themed dungeon layers, persistent progression and waystones, a multi-phase Guardian encounter, camp construction and storage, camp raids, character death and graves, cleric recruitment, and resurrection. The legacy browser prototype remains in the repository as a separate, non-product artifact.

## Visuals

Floors now use a 48×48 original dungeon tile atlas with seeded floor variation, boundary walls, door art and room props. The five underground levels each have a 16-room graph varying room dimensions with connections in all four cardinal directions. The starting camp is a dedicated open-air clearing. The player uses distinct Down/Left/Right/Up RPG Maker charsets for walking and sword attacks; enemy art, overhead HP bars, aggro alerts, hit recoil, and archetype-specific telegraphs are integrated. Independent QA inspected 1280×720 runtime captures for all floors, live melee, the Guardian, and the inventory.

See `docs/art/qa_gameplay_screenshots/` for runtime captures and `docs/art/ART_BIBLE.md` for the visual direction.

## Verification

- `tools/test-headless.sh`: passed with 0 warnings/errors. It runs combat and feedback, RPG Maker hero sheet, 1,000 seeded maps, 60 topology/fog cases, click pickup/bag/language, Floor 0→2, fixture-assisted Floors 1–5 and Guardian victory, real LMB melee against a live enemy, camp/raid/restart/reward, cleric/grave/ash resurrection, hydration, and cross-process persistence checks.
- Persistence store harness: 18 assertions passed, including safe handling of a missing active character reference.
- `tools/export-linux.sh`: exported `release/linux/AbyssalLegacy.x86_64`; the packaged binary launched headlessly for a smoke check.
- QA captured an actual live melee hit with normal input/physics. The full five-floor objective run uses fixture-assisted state and movement; it is not evidence of an unassisted manual campaign playthrough.

## Limits and provenance

- A fully hands-on campaign has not been played manually from a fresh save through the ending; automated five-floor acceptance uses controlled fixtures for progression.
- This release pass used native GPT-6 Luna specialists for implementation, UI, live gameplay and visual review. Agent task names and observations are in the execution log.
- DGX Spark was inspected but not used: the available cached checkpoints had unclear license provenance. Original art generation and cleanup were done locally with the image-generation workflow and authored pixel sheets.


## Expedition release verification

The 48 px dungeon now uses generated paving, biome landmarks, modular camp furniture and a posed jade guardian. An independently rendered weapon layer covers twelve walk and twelve attack poses. The chest slot recolors the cloak, and removing the sword clears it on the walking and attack silhouettes. The title, HUD, map and equipment panel support Traditional Chinese and English. The backpack portrait depicts the character's face; the in-world sprite shows the current weapon and cloak.

The fresh headless suite built without compiler warnings or errors. It passed the live opening, 1,000-map connectivity check, 60 topology/fog scenarios, five-floor objective fixtures, persistence validation and a two-phase Guardian duel with 47 mouse strikes and eight dodges. Separate live traversal collected all three first-floor caches by click and reached the second floor using normal movement. The duel harness places the adventurer in the arena before handing control to its input driver.

The release tarball contains the native Linux x86_64 executable, its game pack and .NET runtime. A clean extraction ran headlessly and in an X11 window with an isolated save directory. The native window test started a new world, walked through the gold arch, opened the backpack on Floor 1 and reopened the saved expedition.

## Larkspur Camp playback check

The entrance has an outdoor camera, a daylight palette and a larger adventurer. Terrain, tent, keeper, stage props and wildlife were reviewed in the running game. The cloth masks leave tent stakes and the pennant pole pinned. The save-isolation regression also covers a visit from an existing Floor 1 save, walking to the eastern stair, returning to the title screen and continuing that save.

An X11 run at 1280 × 720 on the GeForce RTX 5070 Ti Laptop GPU sampled 579 frame intervals while idling, walking, striking and dodging. It averaged 60.01 FPS with a 16.66 ms median and a 17.24 ms 95th percentile. In 120 consecutive stationary input frames of the captured scene, every adjacent frame differed both in the full picture and in the cropped tent and adventurer regions. These observations describe this machine and capture. The 60 FPS video includes the field ambience and action sounds.
