# Art Bible — Abyssal Legacy v1

## North star
**The Lantern Below:** lived-in, hand-touched pixel craft at the edge of a cold, old world. The labyrinth should feel worked, inhabited, and faintly aware. Organic marks and useful objects carry the warmth; stone and empty space keep the threat legible.

This is an original visual identity created for this game. Existing art-v1/v2 assets are exploratory development material; their deterministic primitive construction does not meet the Product Owner benchmark and must not be presented as final. Production art requires detailed, material-aware pixel craft with deliberate light, texture, silhouettes and state-specific animation, then integration and in-game review.

## Technical grammar
- World camera: top-down 3/4 view; readable feet and floor contact shadows.
- Logical room-building tile: 48×48 px, aligned with the standard RPG Maker character cell. Character cell: 48×48 px. Creatures use compact action sheets; the Guardian keeps a larger focal silhouette.
- Display scale: nearest-neighbor filtering; disable texture filtering and mipmaps for pixel assets. Camera zoom stays below 1.0 to leave room for exploration and make the classic chibi player read small against the dungeon.
- Silhouette hierarchy: near-black blue outline, broad midtone body mass, one restrained highlight edge, one focal accent. Do not add stray single pixels outside a silhouette unless they indicate a deliberate particle or sparkle.
- The player charset follows RPG Maker's Down, Left, Right, Up row order, with left and right drawn separately. Walk frames advance left to right; the attack charset uses the same directions and keeps the blade geometry rigid.
- Keep HP and combat telegraphs distinct from the environment. Player reads teal/gold, danger reads coral/magenta, neutral loot reads warm ivory.

## Core palette
The source ramps are stored in `art-v2/asset_manifest.json` and in the generator. Shared structural colors: ink `#101824`, blue charcoal `#1b2633`, worn leather `#563c37`, linen teal `#31545a`, teal light `#74b7a0`, skin `#d4a27f`, warm metal `#f3cc72`, spirit mint `#6dd9c7`.

| Biome | Palette direction | Accent | Reading goal |
|---|---|---|---|
| Floor 0, entrance | smoke stone and muted blue green | brass | safe, old, inhabited |
| Floor 1, abandoned dungeon | slate, stone and dusty moss | amber torch | readable exploration |
| Floor 2, goblin hold | olive, soot and hide brown | ember leather | crude occupation, not generic green cave |
| Floor 3, gloom caverns | deep blue, mineral teal | luminous mint | cold moisture and living growth |
| Floor 4, dead reliquary | violet gray, ash and bone | sanctified gold | solemn, structured, sacred |
| Floor 5, abyss gate | midnight violet and bruised rose | fuchsia core | alien power, boss focus |

## Character language
- **Wanderer:** teal field cloak, leather shoulder, brass clasp, short readable blade. Bright skin/hood pixels are visible at gameplay scale. Direction changes must alter face, hood, and weapon side, not merely flip the same image.
- **Goblin raider:** hunched head, broad irregular ears, olive skin, worn harness, one hooked blade. Must read as a small opportunist with intent; later combat art should distinguish archer and captain by silhouette and held tool.
- **Cleric:** quiet bone-colored vestments, a simple brass sun-mark and a teal healing focus. Friendly without blending into ordinary loot.
- **Abyssal Guardian:** clearly larger 64px silhouette, crown-like backward horns, segmented shoulders, suspended shoulder shards and a bright faceted core. The core remains the focal point; attack windups need separate readable poses and a safe-space cue before each hit.

## Surface and composition
- Keep playable floor values lighter than the wall base by at least one palette step.
- Vary floor tiles with scratches, rubble and low-contrast rune traces. Reserve crisp high-contrast runes for objectives.
- Wall caps show the top plane; front faces stay darker. Corners and pillars must preserve collision readability.
- Use growth sparingly near edges or damp seams; it must not camouflage enemy feet or loot.
- Use light and VFX as accents around torches, portals, altars, the boss core and attacks. Avoid a full-screen bloom that obscures hit windows or UI.
- UI panels use a charcoal blue interior, a restrained teal/stone edge and brass corner glints. Typography should remain readable at 100% scale and use a licensed local font in production.

## Motion grammar
- Wanderer: 4-frame cardinal walk loop at 8 fps; body bob is 1 px maximum; weapon remains attached to the hand.
- Goblin: 4-frame cardinal walk at 7 fps; retain a forward hunch and uneven shoulder line.
- Slime: 4-frame compression/rebound at 6 fps; keep eye placement stable enough to read intent.
- Guardian v1: 4-frame idle pulse at 5 fps. This is an idle loop only, not a complete boss animation set. The production boss requires distinct windup, strike, recovery, phase shift and death sequences.
- FX are short and high-contrast: sword crescents 5 frames, impact sparks 4, dodge afterimages 4. Limit lifetime and keep telegraph and hit frame colors distinct.

## Asset generation and licensing
Run `python3 art-v2/tools/build_pixel_art.py` from the repository root. The only generator dependency is Pillow. It writes deterministic original forms from explicit pixel primitives; there are no external model checkpoints, font binaries or source images. Runtime assets are PNG and have no third-party runtime dependency.


## Product Owner visual benchmark — 2026-11-28

See `docs/art/product_owner_reference.png` (provided reference) and `docs/art/godot_quality_reference_generated.png` (an original composition generated from its rendering standard). The generated image is a style/concept target only; it is not a final tilemap, character sheet, or accepted in-game asset. The Product Owner reference establishes the expected finish: dense hand-authored-looking clusters, confident silhouettes, material-specific texture, deep layered architecture, selective volumetric lighting, cold cyan/teal environment light, restrained warm danger/candle lights, contact shadows, clear play space, and combat telegraphs that remain readable.

The current deterministic Pillow primitive library is a structural prototype and does **not** meet this finish by itself. Do not polish it by adding more random rectangles or palette swaps. Use image generation and pixel-artist cleanup as the concept-to-final pipeline, then validate atlas seams, frame consistency and gameplay scale. Build an original Abyssal Legacy design; do not reproduce the reference's exact guardian, character, arrangement, room layout, or interface.


Production assets must be judged against the Product Owner reference, not against the first procedural sheet. A pixel texture or image generation pipeline is only a means of production: quality depends on the final asset at real camera scale.
