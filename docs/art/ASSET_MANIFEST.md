# Asset Manifest

The older art-v2 bundle is retained for provenance. The current in-game dungeon tiles and protagonist sheets are art-v3/runtime assets listed in the final section.

The source of truth is machine-readable at `art-v2/asset_manifest.json`. It includes file path, pixel dimensions, image mode, SHA-256, animation cell sizes/rates, tile atlas columns, biome palettes, and runtime/generation dependency notes.

## Retained art-v2 deliverables

- **5 character sheets:** wanderer (16 frames, 4 cardinal directions × walk), goblin (16 directional walk frames), slime (4-frame pulse), Abyssal Guardian (4-frame core pulse), cleric (16 directional walk frames).
- **6 biome TileSets:** entrance, abandoned dungeon, goblin hold, gloom cavern, dead reliquary, abyss gate. Each is a 12-column × 8-row atlas of 16×16 cells (192×128 px). Column meaning is documented in `asset_manifest.json`.
- **7 item/interaction icons:** sword, potion, grave, portal, armor, relic, heart; each 24×24 RGBA.
- **3 VFX strips:** slash (5×32px cells), impact (4×32px), dodge afterimage (4×32px).
- **1 nine-slice panel texture:** 24×24 RGBA.
- **1 visual review contact sheet:** `art-v2/preview/contact_sheet.png` (review aid only, not a runtime asset).

## Import guidance for Godot 4
- Keep PNGs lossless and use nearest filtering. Set `CanvasItem.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST` in the project or scene.
- Import sheets as textures, not automatically split; use `AtlasTexture`, `SpriteFrames`, or `AnimatedSprite2D` with the cell and row metadata. Walk rows are down, left, right, up; column is frame 0–3.
- For atlas-backed `TileSetAtlasSource`, use 16×16 cells, zero margin and spacing, and 16px grid size. Palette/row surface variations are deterministic.
- Do not upscale/resample the source PNGs with bilinear filtering.

## Reproducibility and provenance

```sh
python3 art-v2/tools/build_pixel_art.py
```

Pillow 12.1.1 was available locally during this run. These exploratory outputs are retained for provenance and are not used by the current tile floor renderer.

## Current runtime assets

- `godot/Assets/Art/DungeonTiles/Abyssal_Dungeon_Atlas_48.png`: original 8×8 atlas of 48×48 tiles for slate floors, rune variants, moss walls, wall edges, arches, torches, crates, urns, braziers and other props. Cell mapping is in `atlas_manifest.json`; the rendered room preview is `sample_room_preview.png`.
- The approved adventurer was generated with OpenAI ImageGen. The battle poses and portrait referenced the walking sheet. The original generations, generation notes and fitted RPG Maker templates are in `art-v3/creatures/rpgmaker/`.
- Walking and rolling use separate packed body poses. The sword action uses five original full-body paintings for each cardinal direction in `art-v3/creatures/rpgmaker/source/sword_action/`. The preparer matches the adventurer’s palette, fits the original face, removes the temporary weapon guide, and registers the wrist and boots. `art-v3/creatures/rpgmaker/build_sword_motion.py` combines these action keys with the walking sheet’s neutral pose and builds four 28-frame sequences. `wanderer_sword_motion.json` holds the hand anchors and blade keys used by the animator. Godot places the equipped weapon at the active hand, so a weapon change carries through the entire attack. See `godot/Art/RpgMakerCharacterAnimator.cs` and `godot/Art/HeroEquipmentVisual.cs`.
- Keeper Ilyra, Sister Mara and the survivor each have an ImageGen sheet generated with that same approved adventurer as a visual reference. Their source images, prompts, versioned palette and reproducible packer are in `art-v3/creatures/rpgmaker/cast/`. The resident and encounter actors use `godot/Art/HumanNpcVisual.cs` for frame selection and scale. See [the cast art guide](../../art-v3/creatures/rpgmaker/cast/ART_GUIDE_zh-TW.md) and [the four-direction comparison](../../art-v3/creatures/rpgmaker/cast/cast_contact_sheet.png).

## Expedition artwork

The original raster generations for this pass are retained in `art-v3/expedition-originals/`. Runtime crops, palette treatment, seamless terrain and transparent game sprites are in the Godot asset tree.

| Original artwork | Runtime use |
| --- | --- |
| threshold | Historical title illustration. The campaign uses `Assets/Art/Interface/ThresholdPixel.png`, an original 480 × 270 ImageGen backdrop with the actual LPC adventurer composited in Godot. |
| pilgrim-paving, biome-paving | Five repeating stone surfaces under the 48 px dungeon tile grid |
| landmarks, sentinel-and-tent, runner-and-compass | Waygate, cloth standard, fungus, reliquary, sentinel, camp, rug and arena inlays in `Assets/Art/Landmarks` |
| camp-furniture | Six buildable camp furnishings in `Assets/Art/Camp` |
| jade-colossus | Posed directional boss sheet `Assets/Art/CreaturesV3/jade_colossus_actions.png`, with a runtime jade patina |
| satchel-items | Eight isolated inventory icons in `Assets/Art/Icons` |

Artwork rows face down, left, right and up in that order. Equipment rendering follows the active character’s equipped slots during play and after loading.

## Larkspur Camp

The entrance meadow uses an original 960 × 576 terrain atlas divided into 240 reusable 48 × 48 cells. The north ridge and river occupy the upper edge. A separate distant valley strip moves with the camera. The tent, gate, fire ring, trees, pennant, flowers, crates, drying line and fence are transparent props with their own world positions and foot-level depth sorting. Sources are in `art-v3/sunlit-camp/source/`. Runtime assets and grayscale fabric masks are in `godot/Assets/Art/SunlitCamp/`.

The original ImageGen briefs called for a sunny hand-pixeled pasture above a pale river valley, warm limestone, a terracotta canvas tent, cobalt trail pennant, rounded green canopies and a teal-tiled stair shelter. The original keeper illustration was a separate generation, alongside the fence and butterflies. The in-game keeper now uses the directional cast sheet described above. The character parts were registered to each 48 × 48 cell. The adventurer retains the four-row RPG Maker source templates, with eight walk keys and four idle keys for each direction in the expanded runtime atlas. Fabric motion, breathing, the rigid weapon pivot, and the clearing's local light effects advance on render updates.

## Campaign interface and pixel-art reference

The active campaign uses the bald LPC adventurer from `godot/Assets/Art/SwordReference/` in camp and dungeon. The title samples the directional idle sheet. The backpack and fitting mirror composite the front idle pose with the active gear modules. The earlier `hero_v2` artwork and its generation sources remain available in `art-v3/creatures/rpgmaker/source/hero_v2/` for historical reference.

The interface uses slate and brass pixel frames with fixed-width corner tiles, nearest filtering on art, and gear sprites in `godot/Assets/Art/Interface/Gear/`. New inventory and ground-item icons should use small, readable clusters and share one source asset where their silhouettes serve both contexts. Five repeating paving sheets, ten dungeon landmarks and six buildable camp furnishings use limited palettes on a two-pixel source grid. The furnishings also have hard pixel silhouettes. The [world texture tool](../../godot/Assets/Art/tools/pixelize_world_assets.py) takes separate source and output trees for these prepared crops. Lights and contact shadows use a separate soft falloff.

[Cubic 11 v1.500](https://github.com/ACh-K/Cubic-11/tree/v1.500) supplies the pixel letterforms for both languages. Noto Sans TC provides fallback glyphs for names and less common characters. Both license notices ship in the Linux release.

The isolated sword reference playtest uses Calciumtrice's [4 Direction Animated Warrior](https://opengameart.org/content/4-direction-animated-warrior), CC BY 4.0. `art-v3/third-party/calciumtrice/` contains the original sheet and deterministic extraction. The dedicated scene displays the source sword-equipped idle, walk and attack cels at the author's 100 ms cadence.

## Directional campaign enemy redraw

- The final enemy atlases use 128 × 128 cels, a y=96 ground line and nearest filtering. The ordinary skeleton and goblin bodies are approximately 47–48 native pixels tall, with extra room for Guardian and captain headgear. In combat they share the LPC protagonist's 1.5× scale.
- `art-v3/creatures/rebuild_goblins.py` derives directional goblin silhouettes and attack posing from the project’s imported LPC character sources. See `godot/Assets/Art/SwordReference/LPC_CREDITS.txt` for the shipped LPC notices. [Skeleton sprite sources](../../art-v3/creatures/skeleton/README.md) records the original turnarounds and how to rebuild the live swordsman and archer. The tomb guardian uses the animated art from `art-v3/creatures/build_undead_atlases.py`.
- The giant rat and cave spider use original ImageGen key drawings packed into registered game cels by `art-v3/creatures/redraw/pack_wild_creatures.py`. The Jade Colossus has its own walk and heavy attack keys in `art-v3/creatures/colossus-authored/`, with a separate packer for the boss's planted feet, opening jade shards and rubble.
- The shared renderer reads `foot_y` and `impact_frame` in `godot/Assets/Art/CreaturesV3/manifest.json`. Sword and bow use their contact and release cels respectively. The charge holds its brace while the actor moves, then follows through. The projectile uses the dedicated iron arrow sprite in the same asset directory. Workshop displays load the combat atlases for their peaceful poses. [Live detail capture](qa_gameplay_screenshots/enemy-redraw-combat.png)

## LPC adventurer roll

`godot/Assets/Art/SwordReference/lpc_roll.png` is the 128-pixel, 12-column, four-facing roll atlas used in camp, dungeon, workshop and the weapon tryout. The endpoints use the live idle pixels. Four-facing pose studies are retained in `art-v3/reference-rolls/`, along with links to the complete animation source references. The reproducible atlas packer is `art-v3/creatures/pack_lpc_roll.py`. `godot/Art/LpcRollAnimation.cs` maps the cels to the movement clock, including a quick inversion and a longer planted recovery.

## Equipment icons, directional modules and weapon silhouettes

`godot/Assets/Art/Interface/Gear/Pixel/` contains the 27-icon inventory family. The packer uses 32-pixel source cells, binary edges and nearest scaling. The greatsword, ring frame and Ember Band have distinct native silhouettes. Inventory, shop, comparison and ground loot use the same item mapping. The ordinary sword and unarmed strike use the original LPC compositions in all four directions. The dagger and greatsword are scaled around the source hand keys, and the staff uses a wood-and-crystal sprite drawn around the same keys. A separate palette mask per weapon keeps prefix colors off the skin and clothing. See [the weapon packer](../../art-v3/third-party/lpc-slash/pack_weapon_variants.py).

The fitted wardrobe in `godot/Assets/Art/SwordReference/GearModules/` uses the same 128-pixel cels and direction order as the player. Chest fabric and footwear are redrawn in the source garment and limb shapes. The roll uses measured foot landmarks and selected skull anchors. The closed iron visor and leather coif share one fitted head shell and direction keys. The shield follows the underlying pose. Rings and amulets retain their equipment icons and stats, with no character sprite layer. Weapon-specific composites keep blade pixels clear while gloved knuckles wrap around the hilt or shaft in the four armed attack families. The backpack paperdoll and armory mirror use the same front composition. The generation and silhouette checks are in [the fitted wardrobe packer](../../art-v3/hero-gear/pack_hero_gear.py).

## Creative town construction kit

The first construction kit uses a 32-pixel orthogonal grid. It contains modular timber walls and rail fences, two-axis gate states, placeable ground materials, planted-tree stages and a water autotile with a separately tiled four-frame surface. Godot assets and region metadata live in `godot/Assets/Art/CreativeTown/`. The shared built-in ImageGen master supplies flooring, meadow clusters, water and plant silhouettes. Wooden structures use the same color ramp as the floor and trunks. House wall sheets use bottom-anchored 32 × 64 regions. The door sheet contains 64 × 64 front doors and 32 × 96 side doors spanning two floor cells. Four legacy 32 × 64 door regions are used by existing one-cell placements. [Joined walls and wide doorway](qa_gameplay_screenshots/creative-town-wide-door-crossing.png) The exact prompt, packers and tiled preview are in [the creative town art folder](../../art-v3/creative-town/).

### Creative interior furniture

The runtime furniture set contains twelve cutouts in `godot/Assets/Art/CreativeTown/Furniture/`. Each asset uses a bottom-center Y-sort origin and a fixed grid footprint. The packer crops stray alpha components and sizes each sprite against the shared 32-pixel grid and adventurer. The bed has a length-adjusted silhouette. The catalog displays furniture at native size. [Furniture master](../../art-v3/creative-town/source/interior-furniture-master.png) · [ImageGen prompt](../../art-v3/creative-town/source/interior-furniture-master.prompt.txt) · [Native furnished room](qa_gameplay_screenshots/creative-town-furniture-scale.png)

### Creative outdoor props and crops

The outdoor set contains three visual stages for each of wheat and climbing beans, flowerbed and berry bush cutouts, a streetlamp, a fountain, and a 16-mask plaza stone edge atlas. An original built-in ImageGen source supplies each of the three art groups. The packer sets bottom-center anchors, footprint metadata and local points for the lamp glimmer and fountain spray. [Packer](../../art-v3/creative-town/pack_outdoor.py) · [Runtime atlas manifest](../../godot/Assets/Art/CreativeTown/Outdoor/manifest.json) · [Native farm and plaza](qa_gameplay_screenshots/creative-town-plaza-and-farm.png)

### Creative house signs

The Homes catalog has an original bed-emblem sign generated with built-in ImageGen. The 21 × 30 cutout has a one-cell footprint. Resident sprites and the down-facing pillow crop use the existing approved human cast. [Source prompt](../../art-v3/creative-town/source/house-sign.prompt.txt) · [Runtime sprite](../../godot/Assets/Art/CreativeTown/Outdoor/Decor/house_sign.png) · [Native residence](qa_gameplay_screenshots/creative-town-resident-assignment.png)
