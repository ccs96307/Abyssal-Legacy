# Development Log — English

Chronological record of notable completed work, based on the repository's [agent execution log](AGENT_EXECUTION_LOG.md), [status](STATUS.md), and [task board](TASKS.md). Entries follow the source log order. Where the source does not state a date, no date is inferred; the section is marked **Date not recorded**. Test statements report the evidence recorded at the time and are not a new test run. See linked source files and test names for implementation detail. The browser prototype is historical; the product is the native Godot project.

## Date not recorded — Historical HTML/Canvas prototype

Before the native rebuild, the repository contained a playable HTML/Canvas prototype for the original Floor 1–5 concept. The code includes free movement, generated floors, stamina and melee, floor objectives and seed stability, graves, and creating a successor character while the world persists. The recorded browser smoke script asserts character creation, Floor 0→1 entry, and persistence of name/floor after reload; this is test coverage, not evidence that a fresh campaign was manually played through. This prototype is retained as historical material and is not the formal product. See [index.html](../../index.html), [src/game.js](../../src/game.js), and [tests/smoke.cjs](../../tests/smoke.cjs).

## Date not recorded — Project reset and native foundation

The project directive established the native Godot 4 .NET/C# desktop game as the product and retained the old HTML/Canvas build only as historical material. The initial specialist work established the Godot project, seeded connected dungeon chambers, movement, combat foundations, versioned persistence, and the first game-loop systems. The early task board still marked several areas as testing or review, and the first art review rated source readiness 3/5 and release readiness 1/5; these were prototypes and integration milestones, not final acceptance. See [MVP_SPEC.md](../../MVP_SPEC.md), [GAME_DESIGN.md](../../GAME_DESIGN.md), [godot/](../../godot/), and the detailed initial records in [AGENT_EXECUTION_LOG.md](AGENT_EXECUTION_LOG.md).

## 2026-11-28 — Expedition release pass

Six floors were dressed with original EXPEDITION artwork; guardian poses, hero equipment, camp production, camera, audio, and input feedback were integrated. Save-path continuity and fallen-character restoration were repaired. Bilingual title/HUD/inventory presentation was refined and independently reviewed; the review's sword contrast, actor overlap, and HUD spacing findings were revised. A fixed-step input route reached Floor 2 after collecting all three Floor 1 caches without combat on that seed. Live two-phase guardian tests and extracted Linux launch checks were added. This evidence does not represent an unassisted full campaign playthrough. See [release notes and tests](AGENT_EXECUTION_LOG.md#2026-11-28-expedition-and-release-pass).

## Date not recorded — Larkspur Camp

A tile-based camp visit mode gained a painted ridge, keeper, fence, layered props, butterflies, wind response, camp UI, and meadow soundscape. Directional hero gait/breathing and an anchored blade arc were added. The camp release check compared the world-save hash across an independent visit and Continue on Floor 1; audio shutdown was reviewed during live playback and Movie Maker. See [SunlitCamp.cs](../../godot/World/SunlitCamp.cs) and [camp records](AGENT_EXECUTION_LOG.md#larkspur-camp).

## Date not recorded — Hero motion repair

The hero's walk pixels were preserved while authored body poses were repacked; idle frames were checked per direction and feet remained planted during breathing. A 24-pose roll atlas and a 28-frame directional sword-motion atlas with wrist anchors were integrated so visible blade grips and combat contact use the same pose data. Headless tests covered eight attack directions, live Floor 1 melee, Guardian combat, and roll/attack Movie Maker capture. The Linux VisitCamp export was exercised with mouse, D, and Space input. Reported build had zero warnings/errors; see [animation implementation and verification](AGENT_EXECUTION_LOG.md#hero-motion-repair).

## Date not recorded — Unified human cast, live vitals and sword motion

Ilyra, Sister Mara, and the survivor received separate four-direction art based on the approved adventurer reference. A shared human renderer replaced the keeper illustration and resident/encounter icons, with registered body landmarks and a 112-cell attack atlas. Camp HP/AP bars and stamina behavior were restored and checked in both languages. Review identified and corrected a floating hilt and disconnected pose keys. The full headless suite, live Guardian fight, all four attacks/rolls, and a freshly extracted Linux package were exercised; a 12.4-second 1280×720 recording captured gameplay actions. See the [cast guide](../../art-v3/creatures/rpgmaker/cast/ART_GUIDE_zh-TW.md) and [execution record](AGENT_EXECUTION_LOG.md#unified-human-cast-live-vitals-and-sword-motion).

## Date not recorded — Camp sword acting and directional contact

Four directional sword-action strips were authored with hand metadata and integrated with projected blade travel and matching collision/contact. Each direction includes five action drawings with idle endpoints. Review confirmed readable facing, connected grip, and recovery. Input-driven captures included six attacks and four-direction frame probes; tests checked eight aim directions, wall occlusion, out-of-range targets, a live enemy, and the Guardian. The Linux archive was launched and controlled with mouse and dodge input. See [execution record](AGENT_EXECUTION_LOG.md#camp-sword-acting-and-directional-contact).

## Date not recorded — Vertical cuts, dungeon movement and inventory

An original slate-and-brass interface frame and loot icon sheet were integrated; item art is mapped to saved IDs. Dungeon-only camera/hero framing was adjusted and movement measured at 180 px/s, with a 105 px open roll and an 18 px wall-adjacent roll. Directional sprite and grip metadata were compared against the prior export; left/right hashes matched. Combat tests exercised straight/diagonal targets and the two-phase Guardian. See [inventory art](../../godot/Assets/Art/Interface/) and [execution record](AGENT_EXECUTION_LOG.md#vertical-cuts-dungeon-movement-and-inventory).

## Date not recorded — Vertical stroke direction correction

Up- and down-facing blade paths and body keys were revised and checked against captured sprite-pixel coordinates. Side-facing art/metadata hashes matched the previous release. Focused articulation/contact regressions passed, and the archive was launched in a real window. See [execution record](AGENT_EXECUTION_LOG.md#vertical-stroke-direction-correction).

## Date not recorded — Sword hand, wrist and forearm alignment

A closed-fist equipment layer, elbow landmarks, and cuff/forearm orientation were corrected, particularly for the rear-facing cross-body pose. Review flagged and then confirmed the down-facing windup improvement. Assertions check grip position and axes across eight attack aims; the packaged game was inspected. See [execution record](AGENT_EXECUTION_LOG.md#sword-hand-wrist-and-forearm-alignment).

## Date not recorded — Vertical sword animation timing

The front/rear action timing was revised to make chamber, release, and follow-through legible in projection. Contact begins at the release frame; side-facing source assets were byte-compared with the previous export. A comparison movie and frame-level regression windows were reviewed. See [execution record](AGENT_EXECUTION_LOG.md#vertical-sword-animation-timing).

## Date not recorded — Rebuilt front and rear sword action poses

Ten new front/rear poses were prepared and registered from referenced LPC Revised Halfslash/Backslash material. New body keys, elbow overrides, and chamber timing replaced the prior vertical rows. Motion/contact probes covered guard, hilt continuity, and eight aims. See [execution record](AGENT_EXECUTION_LOG.md#rebuilt-front-and-rear-sword-action-poses).

## Date not recorded — Full adventurer redesign

The teal-scarf adventurer gained 20 original sword-action key cels plus repacked four-direction attacks, 48 px locomotion, roll, and icon assets. Runtime integration included idle/walk phase, scarf palette, export metadata, and probes. Visual QA found a source matte and a downward blade-path issue; both were addressed and directional readability checked. See [execution record](AGENT_EXECUTION_LOG.md#full-adventurer-redesign).

## Date not recorded — Direct original sword-animation playtest

A standalone reference scene was built around credited, unmodified Calciumtrice LPC source art, isolated from world/persistence systems. The package records CC BY 4.0 attribution. Input smoke exercised movement and all six source attack frames in each facing; the Linux launcher was also tested. This was a reference/playtest scene, not the campaign combat implementation. See [execution record](AGENT_EXECUTION_LOG.md#direct-original-sword-animation-playtest).

## Date not recorded — Original slash and thrust comparison

Credited Universal LPC slash layers and Calciumtrice thrust source were assembled in a standalone preview, with idle/walk weapon layers and slash/thrust switching. Source hashes and license records were checked; ordinary input exercised startup, movement, switching, four aims, and attack cels. See [execution record](AGENT_EXECUTION_LOG.md#original-slash-and-thrust-comparison).

## Date not recorded — Reference camp weapons and rolls

Arming-sword and thrusting-sword reference animations gained distinct attack cadence and four-direction rolls. Six roll cels per facing were registered to preserve projected size and anchors. Input probes covered both weapons and extracted Linux launch. See [execution record](AGENT_EXECUTION_LOG.md#reference-camp-weapons-and-rolls).

## Date not recorded — One warrior with two weapons

A single reference warrior now shares walk, guard, position, scale, and roll across LPC slash and longsword thrust sets. Attack readability, edge-on vertical blade views, weapon swaps, recovery, and normal camp behavior were reviewed; deterministic asset checks and exported input smoke passed. See [execution record](AGENT_EXECUTION_LOG.md#one-warrior-with-two-weapons).

## Date not recorded — Thrusting sword idle breathing

The longsword layers were registered to the four-direction breathing idle. Pixel comparisons found moving blade tips while attack/walk atlases stayed byte-identical; runtime probes covered idle loops, swaps, attacks, rolls, and camp. See [execution record](AGENT_EXECUTION_LOG.md#thrusting-sword-idle-breathing).

## Date not recorded — Weapons shown only during attacks

The campaign/reference hero's idle and walk atlases were made unarmed, with weapon-specific attack art selected only during attack state. Art review confirmed all facings and roll cels remained unarmed; packers, 60 Hz input probes, camp, and extracted launcher were exercised. See [execution record](AGENT_EXECUTION_LOG.md#weapons-shown-only-during-attacks).

## Date not recorded — Camp flame and day/night lighting

Camp-only day/night control and breathing firelight were added with a warm pool around the flame, cool full-scene night treatment, and readable HUD. Build, camp and reference-scene smoke passed; day/night GPU captures were inspected. See [CampFireLighting.cs](../../godot/World/CampFireLighting.cs), [CampNightOverlay.gdshader](../../godot/Art/CampNightOverlay.gdshader), and [execution record](AGENT_EXECUTION_LOG.md#camp-flame-and-daynight-lighting).

## Date not recorded — Sprint, attributes, draggable inventory, and combat audio

Shift sprint, attribute and inventory controls, drag previews/equipment transitions, camp placement, and original gait/slash/thrust/damage audio were integrated. Inventory placement round-trips through character snapshots. Camp light and exported launchers were checked; the full headless suite and focused inventory/camp checks passed. See [execution record](AGENT_EXECUTION_LOG.md#sprint-attributes-draggable-inventory-and-combat-audio).

## Date not recorded — Temporary LPC hero in the starting camp

The Floor 0 player temporarily used a weaponless LPC action atlas while preserving controller, collision, stats, gear, HUD, and camp systems; dungeon descent retained its own appearance. Camp checks covered sheets, four orientations, slash, roll, and return to idle, while Floor 1 checked the equipment renderer. See [execution record](AGENT_EXECUTION_LOG.md#temporary-lpc-hero-in-the-starting-camp).

## Date not recorded — Common camp pixel scale and rhythm

Camp terrain, props, wildlife, and motion masks were aligned to a shared pixel grid. Ilyra and other humans used LPC rendering with shared foot scale; harmonized camp motion covered fabric, foliage, shadows, water, flame, and light. Cast/camp tests checked alignment and animation phase, and exported launchers received input smoke. See [execution record](AGENT_EXECUTION_LOG.md#common-camp-pixel-scale-and-rhythm).

## Date not recorded — Connected campaign, Ilyra, and melee Foley

Ilyra's costume and facing art were refined; grass/foliage contact and melee Foley were added. The LPC player art was applied throughout the campaign while retaining the campaign entry point and save identity. Inventory geometry and return/save behavior were checked through stairs and waystones; extracted Linux input saved the character on Floor 1. See [execution record](AGENT_EXECUTION_LOG.md#connected-campaign-ilyra-and-melee-foley).

## Date not recorded — Ilyra facings, cuttable flowers, and camp motion

Ilyra's four-facing sheet, cuttable flower clumps, petal effects, and anchored tent/pennant movement were integrated. Review corrected row order, profile visibility, and a detached source pixel. Full headless suite and Linux export passed; live input cut flowers and removed their shadows. See [execution record](AGENT_EXECUTION_LOG.md#ilyra-facings-cuttable-flowers-and-camp-motion).

## Date not recorded — Ilyra character redraw

Ilyra was redrawn as a coherent four-direction sprite with a legible bell staff, face, hair, and costume. Independent art review identified weak bell contrast, followed by a focused revision. Deterministic rebuild, cast smoke, live facing inspection, full suite, and Linux export were recorded as passing. See [execution record](AGENT_EXECUTION_LOG.md#ilyra-character-redraw).

## Date not recorded — Authored campfire cels

An original eight-cel flame loop and fixed pixel firepit were added to the camp and reference scene. Build and normal-zoom 60 fps captures were inspected; flame silhouettes changed while firepit geometry remained anchored. See [execution record](AGENT_EXECUTION_LOG.md#authored-campfire-cels).

## 2026-11-29 — Dungeon enemy variety follow-up

Floor-specific attack variants and the tomb guardian's heavy sweep were integrated. The focused campaign smoke observed a Floor 1 rat hit and a Floor 4 guardian hit, with guardian health verified; local .NET build and focused run reported zero warnings. See [dungeon_enemy_variety_smoke.gd](../../godot/tests/dungeon_enemy_variety_smoke.gd) and [execution record](AGENT_EXECUTION_LOG.md#dungeon-enemy-variety-follow-up-2026-11-29).

## Date not recorded — Camp scale, wind and wildlife

Ilyra's pixel width/feet were matched to the hero; gust-driven tent and pennant response and butterfly takeoff from cut foliage were added. Review removed a detached pixel and checked support stability. Headless tests, 60 fps captures, first descent, and extracted Linux package were exercised. See [execution record](AGENT_EXECUTION_LOG.md#camp-scale-wind-and-wildlife).

## Date not recorded — Shared dungeon backpack and inventory drag

Inventory drag preview alignment, footprint checks, cancellation, and camp-to-dungeon persistence were corrected. Native X11 mouse checks verified occupied drops, save/reload, waystone return, and sword re-equipping. The full headless suite and extracted Linux package passed. See [execution record](AGENT_EXECUTION_LOG.md#shared-dungeon-backpack-and-inventory-drag).

## Date not recorded — Dungeon loot and character progression

Durable seeded floor chests, localized four-attribute UI, earned/retroactive points, mana, and Ember Pulse were added alongside enemy sweeps/rushes and the tomb guardian. A rendered progression probe earned and spent points, cast, and restored saved values; the extracted campaign reached Floor 1 and saved mana/attributes. See [execution record](AGENT_EXECUTION_LOG.md#dungeon-loot-and-character-progression).

## Date not recorded — Dungeon re-entry, coins and cursed weapon affixes

Per-world/floor/visit seeds, stable completed-floor snapshots, gold pickups, six weapon bases, ten affixes, and three curses were integrated. Tests covered disk restoration, curse effects, item movement through ground/bag/equipment/graves, and cleanup on unfinished-floor regeneration. Headless suite and extracted Linux input/save smoke passed. See [WeaponAffixes.cs](../../godot/Application/WeaponAffixes.cs) and [execution record](AGENT_EXECUTION_LOG.md#dungeon-re-entry-coins-and-cursed-weapon-affixes).

## Date not recorded — D2 dungeon research and catacomb art preview

A fixed D2MOO revision and independent OpenDiablo2 repository were researched; findings were documented as design reference, not proof of equivalent implementation. Original Catacomb art was integrated behind a preview flag using existing topology/collision/save logic. Build and deterministic art rebuild passed. One synthetic headless drag probe failed to start in that run; the same probe passed with native X11 input and remaining tests passed separately. See [D2_DUNGEON_GENERATION.md](D2_DUNGEON_GENERATION.md) and [execution record](AGENT_EXECUTION_LOG.md#d2-dungeon-research-and-catacomb-art-preview).

## Date not recorded — Dungeon generation, settings and equipment feedback

Adjacent-growth generation, alternate room sizes, blocked/lit jail pockets, mixed encounters, early recall, generation-version persistence, cursor-held item previews, combat-stat comparisons, improved rat alerts, saved settings, developer catalog, and death registry were integrated. Connectivity checks covered 80 seeds; title/save, UI, and generation tests passed. Backpack drag required native X11 for synthetic input; that roundtrip passed, as did build and headless suite. See [DungeonWorld.cs](../../godot/Scripts/DungeonWorld.cs) and [execution record](AGENT_EXECUTION_LOG.md#dungeon-generation-settings-and-equipment-feedback).

## 2026-11-30 — Dungeon depth, elite encounters and touch loot

Generation scheme 4 added east stair approach, catacomb prop depth, and room outlines; new floors use clustered mixed encounters while completed floors retain their seed/layout. Class-specific gear, persistent item IDs, rarity/tooltips, four seeded elite modifiers, shared pixel glyphs, potion belt, contact loot, chest feedback/audio, and torch animation were integrated. Full headless and rendered probes plus extracted Linux startup passed; disk reload checked gear IDs and resources. See [execution record](AGENT_EXECUTION_LOG.md#dungeon-depth-elite-encounters-and-touch-loot-2026-11-30).

## 2026-11-30 — Legacy Floor 1 layout upgrade

A read-only copy of the live autosave established that Floor 1 was complete (3/3) on the old fixed-grid generator. First entry through Continue/stair/waystone now migrates that legacy floor once, clearing its old survey and relocating the player while preserving character, world anchors, graves, and completed growth-layout floors. Separate-process and extracted-launcher tests used a copy; the original save was not modified. See [execution record](AGENT_EXECUTION_LOG.md#legacy-floor-1-layout-upgrade).

## 2026-11-30 — Starting camp merchant and gear icon routing

A Larkspur Trader, bilingual buy/sell views, stable pricing, item roll identity, half-price sales, and capacity-aware transactions were added with original icons for gear and trade marker. Rendered captures showed the actor/UI; live interaction bought a draught (100 to 88 gold) and sold a four-draught stack (24 gold). Build/import reported zero warnings/errors. See [Main.Merchant.cs](../../godot/Scripts/Main.Merchant.cs) and [execution record](AGENT_EXECUTION_LOG.md#starting-camp-merchant-and-gear-icon-routing-2026-11-30).

## 2026-11-30 — Dungeon content and contact threats

Seeded Floors 1–4 gained spring, optional ambush, supply cache, and spore hazard events. Enemy counts, scale, health, pursuit, range, damage, and contact damage were increased; chest claims became transactional and capacity-aware. Focused smoke checked event outcomes, saves, full-pack retry, enemy attacks/contact, chest claim, re-entry, and 1,000-map connectivity. A copied Floor 2 save rendered normally; the reported black screen was not reproduced in that tested path. See [execution record](AGENT_EXECUTION_LOG.md#dungeon-content-and-contact-threats-2026-11-30).

## 2026-11-30 — Inventory capacity, equipment slots and weapon types

A fixed 10×4 backpack API now governs pickups, trades, chests, graves, and swaps. Legacy overflow remains visible/removable; new acquisitions are capped and failed transactions roll back. Ring and amulet slots are distinct, old accessory saves migrate by name, and dagger/staff/greatsword bases carry size/handedness rules. Native X11 smoke checked capacity, overflow scrolling, migration, invalid two-handed/off-hand swap, discard, and pickup after space was made. Focused headless checks passed. See [execution record](AGENT_EXECUTION_LOG.md#inventory-capacity-equipment-slots-and-weapon-types-2026-11-30).

## 2026-11-30 — Expedition HUD, controls and release integration

The HUD gained XP, target health, level-up shortcut, fog map, guard controls, shield-based damage/stamina behavior, and original audio cues. Camp travel supports floor selection with explicit generated-state reset confirmation. Linux launch now prefers X11 when available; a copied legacy save rendered fullscreen and the reported blackout was not reproduced on that path. Persistence, dungeon, camp, animation, encounter, chest, loot, inventory, merchant, and Guardian checks were run. One loot smoke initially hit a Godot wrapper teardown issue; a test-only deferred collector fixed shutdown and the remaining run passed. See [execution record](AGENT_EXECUTION_LOG.md#expedition-hud-controls-and-release-integration).

## 2026-11-30 — Linux startup recovery and bilingual development history

The affected launcher process was waiting for GPU synchronization on the X11 path in a Wayland session. The rebuilt Linux launcher selects native Wayland in that session and accepts `--safe-windowed` to bypass the saved fullscreen preference for one launch. On the RTX 5070 Ti, default Wayland with saved fullscreen, windowed Wayland, and windowed X11 passed startup checks using a copy of the existing save. A native windowed capture showed the Traditional Chinese title and Continue button. Godot reported resources still in use when the windowed test exited. The settings and title-to-dungeon smoke tests passed. The separate English and Traditional Chinese histories now cover the retained development records, with synchronized updates required by the project instructions. [Execution record](AGENT_EXECUTION_LOG.md#linux-startup-recovery-and-bilingual-development-history-2026-11-30) · [Project instructions](../../AGENTS.md)

## 2026-11-30 — Campaign pixel-art alignment

The equipment, character attributes, backpack and gear comparison now use the campaign pixel theme. The equipment portrait is cropped from the live LPC adventurer's frontal idle cel. Sixteen painted gear and loot sprites were reduced to discrete pixel clusters, and the inventory, shop and active ground markers share the corresponding sprites. The new 480 × 270 title artwork uses the same adventurer atlas. Settings, catalog, dialogs, resource bars, map signs and enemy attack indicators use the shared hard-edged treatment and bilingual Cubic 11 type. Five dungeon paving sheets, ten landmarks and six buildable furnishings received restricted pixel palettes. Night lighting and contact shadows retain their soft falloff. [Asset manifest](../art/ASSET_MANIFEST.md) · [Execution record](AGENT_EXECUTION_LOG.md#campaign-pixel-art-alignment-2026-11-30)

Verified the equipment and attributes in the live renderer alongside the item comparison, shop, settings, and combat HUD. The updated backpack roundtrip and remaining headless regressions passed. The Linux campaign was rebuilt. [Equipment capture](../art/inventory-equipment-pixel-review.png) · [Attributes capture](../art/inventory-attributes-pixel-review.png)

## 2026-11-30 — Settings-accessible test workshop

The new workshop is available from Settings at the title and during a campaign. Its 20 combat doors show peaceful animated previews beside the entrances to isolated trials, including the Guardian, raiders, elite modifiers and distinct attack variants. The southern hall has 26 interactive stations, with changes such as a chest lid opening, a spring draining, loot spilling into real ground pickups, petals scattering and an ambush releasing two enemies. The workshop borrows an active hero's equipped gear and attributes and supplies a separate testing pack. Travel, building and resurrection exhibits use workshop fixtures for campaign prerequisites. Reset and return controls preserve the original live campaign and save.

Campaign events, objective props, graves, waystones and expedition shrines now use physical world props. Spent objectives and shrines retain visible changes on re-entry. Verified named encounters, hostile damage, prop changes and save isolation in the workshop smoke test and inspected hardware-rendered room captures. [Combat hall](../art/qa_gameplay_screenshots/workshop-combat-hall.png) · [Opened chest](../art/qa_gameplay_screenshots/workshop-open-chest.png) · [Execution record](AGENT_EXECUTION_LOG.md#settings-accessible-test-workshop-2026-11-30)

## 2026-11-30 — Enemy sprite redraw and committed attacks

Skeleton warriors and archers, the Tomb Guardian, goblin archers and captains, giant rats, cave spiders and the Jade Colossus received new directional sprites. Humanoid silhouettes share the adventurer’s pixel scale and planted foot line. Hostile encounters and peaceful workshop previews use the same atlases. Swords deal damage and a short recoil at the contact pose, bows release an actual arrow on the release pose, and chargers close the distance before body contact. Enemies detect sooner and keep chasing past their initial detection range, including around dungeon corners.

The workshop replay checked sprite scale, the exact sword, bow and charge frames, damage, melee recoil, and arrow flight. The full headless suite passed, and the rebuilt Linux campaign started under native Wayland on the RTX 5070 Ti. [Combat capture](../art/qa_gameplay_screenshots/enemy-redraw-combat.png) · [Execution record](AGENT_EXECUTION_LOG.md#enemy-sprite-redraw-and-committed-attacks-2026-11-30)

## 2026-11-30 — Player and enemy contact separation

On vertical contact, grounded movement could treat the other actor as a moving platform and inherit its velocity. The player, ordinary enemies and the Guardian now use floating top-down motion without platform carry. Normal movement, sword movement and hit recoil use mutual player/enemy body collision. A roll passes through enemies in both directions of the collision check and restores solid bodies at the end. Walls remain solid, and damage and invulnerability checks follow their existing timing. Melee enemies with a prepared strike hold their distance during cooldown. A hit preserves lateral and retreat input, and the player can roll out of recoil.

The regression covers body clearance, lateral escape, recoil steering, rolling through an enemy, and separation after landing at the same footprint beside a wall. Three damaging Goblin Captain contact and retreat cycles passed in the live workshop. The full headless runner passed and the rebuilt Linux campaign successfully started on native Wayland. [Execution record](AGENT_EXECUTION_LOG.md#player-and-enemy-contact-separation-2026-11-30)

## 2026-11-30 — Directional adventurer roll redraw

The bald LPC adventurer gained 12 roll cels per facing. The complete reference motions informed the push-off, shoulder tuck, inversion, heel swing, planted boot and recovery. The poses share the live idle endpoints, palette and ground anchor. Camp, dungeon, workshop and the two-weapon tryout use the same new atlas and timing. The roll still lasts 0.36 seconds and travels 105 world pixels in open space. All four directions were captured in the live workshop. The headless checks passed across two runs, and the new Linux build started under native Wayland. [Slow-motion comparison](../art/qa_gameplay_screenshots/hero-roll-motion.gif) [Art sources](../../art-v3/reference-rolls/README.md) · [Execution record](AGENT_EXECUTION_LOG.md#directional-adventurer-roll-redraw-2026-11-30)

## 2026-11-30 — Longer dodge and visible floor arrival

An unobstructed roll now covers 210 world pixels in 0.36 seconds. Enemy-hit invulnerability covers the first 0.22 seconds, about 13 physics ticks at 60 Hz. The end of the roll is vulnerable and spore hazards follow their own damage rules. Both values are shown in the bilingual skill catalog.

The departing world detaches before its resources are freed at frame end. The destination camera takes ownership after map assembly and projects the spawn immediately, and the transition saves the new spawn rather than the previous stair. Real E descents through Floor 5 passed on the native Wayland renderer. A separate replay with a copy of the current save and fullscreen settings rendered Floors 2–4. The previously reported persistent blackout did not reproduce in those replays. [Landing frames](../art/qa_gameplay_screenshots/floor-transition-view.png) · [Execution record](AGENT_EXECUTION_LOG.md#longer-dodge-and-visible-floor-arrival-2026-11-30)

## 2026-11-30 — Right-hand slash, solid crates, RPG equipment and settled encounters

The east-facing slash now brings the near right arm across to the original sword grip. The blade arc and combat contact remain aligned. Wooden boxes use ground footprints and depth sorting. The equipment art uses a consistent pixel family and the equipped chest palette appears on the live LPC hero and the equipment portrait.

After leaving a settled Floor 1–4 dungeon and returning, each defeated normal enemy has a 35% chance to repopulate its original slot. The generation and chest layout stay fixed. Restored encounters use new loot identities, while older drops and one-off encounter state remain in place. Continuing a saved visit restores its sampled population. A copy of the affected campaign returned to its previously empty Floor 1 with 16 enemies. The full headless suite and the rebuilt Linux fullscreen startup passed. [Live outfit and slash](../art/qa_gameplay_screenshots/hero-gear-and-east-slash.png) [Execution record](AGENT_EXECUTION_LOG.md#right-hand-slash-solid-crates-rpg-equipment-and-settled-encounters-2026-11-30)

## 2026-11-30 — Original sword motion, modular gear, and the workshop armory

The ordinary sword and unarmed strike return to their original four-direction LPC cels. Daggers, greatswords, and staves have their own attack art anchored to the same hand poses. The sword, hood or cap, chest armor, gloves, footwear, shield, ring, and amulet are selected from the equipped items. Armor and accessories follow walk, combat, and dodge poses. The backpack portrait and fitting mirror show the active outfit.

The gear menu opens an armory from the title and campaign. The workshop also has a usable armory bench. The armory offers the current equipment catalog for free fitting and combat trials. Two-handed items use the off-hand slot, and the workshop keeps its trial loadout separate from the campaign. Press B for the redesigned backpack with large flank weapon sockets, equipment and a live portrait above the fixed 10 × 4 grid, and the existing drag, discard and comparison actions. Press I for character attributes.

The full automated suite passed. The rebuilt Linux package opened the armory and backpack with native input. An NVIDIA Wayland startup check preserved all original save and settings files. [Fitting mirror](../art/qa_gameplay_screenshots/armory-fitting-mirror.png) · [Backpack](../art/qa_gameplay_screenshots/armory-equipped-pack.png) · [Execution record](AGENT_EXECUTION_LOG.md#original-sword-motion-modular-gear-and-the-workshop-armory-2026-11-30)

## 2026-11-30 — Fitted adventurer wardrobe

The chest and footwear art is redrawn inside the adventurer’s own poses. The Wayfarer coat follows the shoulder folds and belt. Chitin armor has curved plate highlights and overlapping lower sections. Footwear continues through the ankle and keeps the original sole line. The helmet and hood fit the scalp around the visible face, and the smaller jewelry and directional shield follow the neckline and wrist. The guarded buckler uses the same materials and proportions.

The four armed attack families use fitted cels with the visible blade, hilt or shaft left clear. The workshop, campaign, fitting mirror and backpack use the same equipped pieces.

The full headless suite passed. The five in-game pose captures were reviewed, and the exported Linux build opened the armory and equipped armor with mouse input. [In-game poses](../art/qa_gameplay_screenshots/fitted-wardrobe-in-game.png) · [Execution record](AGENT_EXECUTION_LOG.md#fitted-adventurer-wardrobe-2026-11-30)

## 2026-11-30 — Shared helmet fit and visible gloves

The iron helmet and leather coif were redrawn together around one skull, jaw and neck shape. The iron helmet uses a closed visor, while the leather coif frames the eyes and cheeks. Both materials use the same cel placement and return to the idle fit at the ends of the roll.

Glove pixels follow the visible knuckles through each strike. The grip can sit behind the fingers while the blade remains visible. Rings and amulets retain their equipment slots, stats and icons. They are hidden on the character, fitting mirror and paperdoll.

The full headless suite passed. The Godot viewport captured both headgear materials and all four weapon families in four directions, and the exported Linux game accepted a mouse-driven headgear trial. [Headgear and grip verification](AGENT_EXECUTION_LOG.md#shared-helmet-fit-and-visible-gloves-2026-11-30)

## 2026-11-30 — Creative town construction art

The first art kit supplies reusable assets for custom construction on a 32-pixel orthogonal grid. It includes 12 ground materials with both board orientations, 16 timber wall and 16 fence connections, four gate states, four plant stages, and 47 water shoreline and channel masks with a four-frame surface. Region and anchor metadata ship with the project art. The packer and composite verify the assembly, and Godot loaded all 12 textures and three manifests. [Construction sample](../../art-v3/creative-town/preview/construction-grid.png) · [Execution record](AGENT_EXECUTION_LOG.md#creative-town-construction-art-2026-11-30)

## 2026-11-30 — Unified creative town pixel art

Flooring, grasses, pond texture and all four plant stages were replaced from one ImageGen master. Tree trunks and timber pieces share the same wood colors. Small meadow clusters replace oversized repeats, and a lower-contrast olive bank and sparse ripples connect the pond to its channel. The kit retains 32-pixel placements and stepped banks. Atlas checks, root-line checks and Godot loading passed. [Composite](../../art-v3/creative-town/preview/construction-grid.png) · [Execution record](AGENT_EXECUTION_LOG.md#unified-creative-town-pixel-art-2026-11-30)

## 2026-11-30 — Playable creative rooms and furniture

The title opens a separate 160 × 112 creative meadow. Build timber walls and gates, paint ground tiles, and fill an enclosed room with F or the room-fill tool. Walls and gates seal a room for floor detection, and the renderer extends the neighboring indoor material under visible wall feet. Explore mode lets the hero walk and operate gates. Town saves use an independent JSON file.

Twelve original ImageGen furniture sprites are placeable in the Interiors catalog. Placement requires clear flooring across each footprint. The input regression closes a room, fills 98 floor tiles, places all 12 items, opens and walks through the gate, and reopens the saved town. Native 960 × 540 captures checked the four interior wall edges and the scrolling catalog. [Furnished room](../art/qa_gameplay_screenshots/creative-town-furnished.png) · [Execution record](AGENT_EXECUTION_LOG.md#playable-creative-rooms-and-furniture-2026-11-30)

## 2026-11-30 — Creative furniture scale

The twelve furniture sprites share the adventurer and 32-pixel floor grid as a scale reference. The adult bed is now 38 × 59 pixels and the handheld lantern is 10 × 19. Seating, tables, storage and fixtures were sized together. Catalog thumbnails render at the same native scale. Existing furniture placements load with the revised sprites. A native input regression checked the room, sprite and thumbnail scales, gate and saved layout. [Native room](../art/qa_gameplay_screenshots/creative-town-furniture-scale.png) · [Execution record](AGENT_EXECUTION_LOG.md#creative-furniture-scale-2026-11-30)

## 2026-11-30 — Tall creative town walls and indoor cutaway

Wood walls and both door orientations use 32 × 64 pixel sprites with continuous trim. In Explore mode, entering an enclosed room hides its camera-facing south wall and doors and redraws the end of each side wall. Walking outside or switching to Build restores the full room outline. Hidden closed walls and doors still block movement. A compact exploration bar leaves room on screen and shows the interaction prompt near a door.

Native input checked room entry and exit, both door orientations, corner restoration, wall collision, adjacent rooms, interior partitions, and reloading the layout. [Outside](../art/qa_gameplay_screenshots/creative-town-tall-walls-outside.png) · [Inside](../art/qa_gameplay_screenshots/creative-town-tall-walls-inside.png) · [Execution record](AGENT_EXECUTION_LOG.md#tall-creative-town-walls-and-indoor-cutaway-2026-11-30)

## 2026-12-01 — Seamless town wall corners and wide doors

Town wall caps and sills now join the side walls on the same centerline. Newly placed wooden doors occupy two tiles, including when rotated. The front door has a 45-pixel clear opening, and the interior floor extends under both threshold tiles. Older one-tile doors keep their saved footprints and use the corresponding sprites.

Native input checked both orientations, the second threshold cell, the closing guard, the front-wall cutaway, and old save compatibility. [Outside](../art/qa_gameplay_screenshots/creative-town-joined-walls-outside.png) · [Door crossing](../art/qa_gameplay_screenshots/creative-town-wide-door-crossing.png) · [Execution record](AGENT_EXECUTION_LOG.md#seamless-town-wall-corners-and-wide-doors-2026-12-01)

## 2026-12-01 — Translucent indoor foreground walls

Exploring an enclosed room now renders its camera-facing wall and wooden doors at 28% opacity. Their joined sprites and the open or closed door art stay in place. The side walls and back wall stay opaque. Full opacity returns when leaving the room or switching to Build.

Native input checked the original atlas regions, both door states during the fade, collision, room partitions, and opacity restoration. [Indoor capture](../art/qa_gameplay_screenshots/creative-town-translucent-front-wall.png) · [Execution record](AGENT_EXECUTION_LOG.md#translucent-indoor-foreground-walls-2026-12-01)

## 2026-12-01 — Creative farms, gardens and plazas

Creative Town can plant wheat and climbing beans on tilled soil or damp earth. Both crops have seedling, growing and ripe sprites. Growth advances while visiting Creative Town and unlocks harvest at 15 seconds. Use E near ripe crops. The town save records crop ages and harvest totals.

The new Garden and Plaza pieces include flower beds, berry bushes, street lamps with glimmer, animated fountains and stone borders with 16 auto-connected shapes. Native tests placed the full set, verified the corner regions and animated spray, rejected premature harvest, and restored crop growth. [Native farm and plaza](../art/qa_gameplay_screenshots/creative-town-plaza-and-farm.png) · [Execution record](AGENT_EXECUTION_LOG.md#creative-farms-gardens-and-plazas-2026-12-01)

## 2026-12-01 — House signs and resident bedtime

Place a house sign from Homes and drag from the sign to an interior tile in Build mode. Four-sided enclosure, a bed and an indoor lantern define a bedroom. A walkable wooden door provides entry. Assign Keeper Ilyra or Sister Mara from the sign panel. The sign stores one resident and one room.

Creative Town has a saved clock. Assigned residents walk to their bedrooms after 20:00, open the door, sleep under the blanket and leave at dawn. NPCs share the approved cast art. Native testing checked sign dragging, bedroom recognition, nighttime entry, sleeping, dawn exit and save restoration. [Assignment](../art/qa_gameplay_screenshots/creative-town-resident-assignment.png) · [Sleeping](../art/qa_gameplay_screenshots/creative-town-resident-sleeping.png) · [Execution record](AGENT_EXECUTION_LOG.md#house-signs-and-resident-bedtime-2026-12-01)

## 2026-12-01 — Complete houses and construction controls

A house groups its enclosed rooms across interior partitions. To register it, every interior tile must have a completed floor, and one room needs a bed and lantern. A hall may be the sign target. Interior rooms share one house sign.

Creative mode starts with 1,000,000 each of wood, stone and gold, shows prices and balances, and charges each successful placement. Room fill first checks the full cost. Hold right mouse to pan; hold left to continuously remove in demolition mode. Roads directly against timber walls or doors render flush with the footing and leave intentional grass outside the road edge. [Multi-room house](../art/qa_gameplay_screenshots/creative-town-multi-room-house.png) · [Roads and resources](../art/qa_gameplay_screenshots/creative-town-road-and-budget.png) · [Execution record](AGENT_EXECUTION_LOG.md#complete-houses-and-construction-controls-2026-12-01)

## 2026-12-01 — Living surface world and exploration fog

Campaign Floor 0 opens onto a seeded 9 × 7 world with coast, forest, marsh, uplands, two factions and three towns. Follow a trail marker and press E to cross into the adjoining sector. Bandits raid, monster packs move, and a roaming colossus can damage settlements. Game time advances both on the surface and underground. Ruins, discoveries and the state of threats persist in the campaign save. Only the current surface sector is materialized.

Press M on Floor 0 to see the sectors the hero has entered. Settings → Developer Database → World map shows the complete map and current world state without changing exploration progress. [Player fog](../art/qa_gameplay_screenshots/overworld-player-fog.png) · [Developer map](../art/qa_gameplay_screenshots/overworld-developer-full.png) · [Execution record](AGENT_EXECUTION_LOG.md#living-surface-world-and-exploration-fog-2026-12-01)

## 2026-12-01 — Pixel world atlas and shared human proportions

The world map uses 18 pixel sprites for terrain, roads, landmarks, hostile groups, the player pin, index headings, and the Lantern Covenant and Ember March banners. The banners appear with settlements and in the sidebar. Routes and markers respect the same exploration fog as the terrain. The camp help now lists M for the world map.

Ilyra, Sister Mara, the Wayfinder, and the merchant use the adventurer's native four-facing idle and walk cels with individually drawn clothing and hair. Each retains the same anatomy, frame scale and foot anchor. The new sprites appear in the camp, surface towns, dungeon encounters, saved-room jobs, workshop and Creative Town. Sleeping residents use their own faces.

Native input checks confirmed the legend, banners and exploration fog. Sprite checks verified actual proportions and movement in camp, surface towns and dungeon encounters, plus the assigned resident's sleep appearance. [Full atlas](../art/qa_gameplay_screenshots/world-atlas-pixel-developer.png) · [Explored areas](../art/qa_gameplay_screenshots/world-atlas-pixel-explored.png) · [Camp cast](../art/qa_gameplay_screenshots/lpc-cast-camp-comparison.png) · [Four facings](../art/qa_gameplay_screenshots/lpc-cast-four-facings.png) · [Execution record](AGENT_EXECUTION_LOG.md#pixel-world-atlas-and-shared-human-proportions-2026-12-01)

## 2026-12-01 — Individual NPC faces and Ilyra’s white hair

Ilyra, Mara, the Wayfinder and the merchant have distinct facial features, complexions, clothing details and footwear. Ilyra’s white hair has a diagonal part, a longer lock beside her cheek and gathered hair visible from behind. Mara has softer eyes and a cream veil over auburn hair. The Wayfinder has low-set eyes and stubble against a rust scarf, while the merchant has broad brows, a warmer complexion and a moustache. The four characters retain the adventurer’s animation rig and proportions.

The cast smoke now checks the facial interiors, sizes and foot origins in the real idle sheets. In-game captures compare the cast with the adventurer at normal gameplay scale. [Four facings](../art/qa_gameplay_screenshots/npc-identity-four-facings.png) · [Camp](../art/qa_gameplay_screenshots/npc-identity-ilyra-camp.png) · [Dungeon](../art/qa_gameplay_screenshots/npc-identity-mara-dungeon.png) · [Execution record](AGENT_EXECUTION_LOG.md#individual-npc-faces-and-ilyras-white-hair-2026-12-01)

## 2026-12-01 — Six profession NPCs and a workshop gallery

Six original occupation looks share the adventurer’s pixel scale and foot poses. The blacksmith carries a hammer, the farmer a straw hat and grain sack, the apothecary belt vials, the cook a white toque and ladle, the stonemason a chisel and work gloves, and the cartographer rolled charts. Each has a different face, costume and silhouette, with four-facing idle and walk sheets.

From the test workshop arrival point, approach the profession gallery arch to the right and press E. Press E near any character for a short walk in all four directions. The gallery’s recall stone returns to the test hall. [Cast sheet](../art/qa_gameplay_screenshots/npc-professions-four-facings.png) · [Gallery](../art/qa_gameplay_screenshots/npc-profession-gallery.png) · [Execution record](AGENT_EXECUTION_LOG.md#six-profession-npcs-and-a-workshop-gallery-2026-12-01)

## 2026-12-01 — Placeable furniture for six professions

Creative Town’s Profession furniture category has 18 pieces, three per trade. Build a forge and anvil, grain and seed stations, an apothecary’s bench, a kitchen, a mason’s work area, or a map room. Props use one- or two-cell footprints, native-size previews, construction costs and the usual floor and occupancy checks. Fixtures and their costs survive save and reload. The Test Workshop gallery pairs the six NPCs with their new workstations.

A native input test placed all 18 fixtures, rejected partially floored and overlapping placements, checked movement collision and far-cell demolition of a wide forge, and reloaded the saved layout. [Sprite sheet](../art/qa_gameplay_screenshots/profession-furniture-sprite-sheet.png) · [Furnished interior](../art/qa_gameplay_screenshots/creative-town-profession-furniture.png) · [Execution record](AGENT_EXECUTION_LOG.md#placeable-furniture-for-six-professions-2026-12-01)

## 2026-12-01 — Seamless surface regions and the dragon lair

Floor 0 connects the existing world map to walkable terrain. Follow paths through meadows, forests, marshes, highlands, coastline, settlements, ruins and bandit territory. The dragon lair has new pixel sprites for its entrance, egg nest, hoard and bones. Its icon appears in the developer map and on the player's M map after visiting. Each site's position is derived from the world seed.

Floor 0 streams the current 960 × 640 region and its eight neighbors at most. Leaving the area frees distant terrain, scenery, collision and resident nodes. Surface enemies are projected for the current region, and the authored starting camp stays resident while Floor 0 is open. World simulation continues separately from this scene window. Current and legacy surface saves restore to the connected map while retaining exploration. [Art prompts](../../art-v3/overworld/source/region-art-prompts.md) · [Dragon lair](../art/qa_gameplay_screenshots/seamless-overworld-dragon-lair.png) · [Coast](../art/qa_gameplay_screenshots/seamless-overworld-coastline.png) · [Execution record](AGENT_EXECUTION_LOG.md#seamless-surface-regions-and-the-dragon-lair-2026-12-01)

The exported Linux game passed a keyboard crossing from camp and revealed the entered region on M. The native route also verified distant chunk disposal, walking into the lair, shore collision and save restoration. The camp panorama still shows a visible transition to the surrounding terrain.

## 2026-12-01 — Walk straight out of camp

The camp preview and the campaign now share the continuous surface. The dungeon stair was moved north of the east trail, so holding D from the camp spawn reaches the first neighboring region. The camp HUD, a trail sign and Ilyra show the route. Both Linux launchers were tested from spawn through the first crossing and M atlas. The preview has its own temporary world and preserves the campaign save. [Execution record](AGENT_EXECUTION_LOG.md#walk-straight-out-of-camp-2026-12-01)

## 2026-12-01 — Camp-scale surface art and stable encounter terrain

The surface uses four new camp-matched pixel materials for grass, trails, water and wet earth. Textures track the world coordinate and render at the camp pixel pitch. Trails bend and meet the same centerline across chunk borders, and marsh pools and coastlines use finer edge coverage over their existing collision grid. Forest canopies use the camp's tree art with seeded clusters and trunk collision. [Source prompt](../../art-v3/overworld/source/surface-materials-prompt.md) · [Camp crossing](../art/qa_gameplay_screenshots/overworld-materials-camp-crossing.png) · [Marsh](../art/qa_gameplay_screenshots/overworld-materials-marsh.png)

Bandit and roaming beast victories no longer replace the terrain beneath the player. A roaming beast moves independently of scene layout. A loaded chunk retains its terrain and collision until it leaves the streaming neighborhood. Town damage can still appear as ruins when the area is loaded again. [Execution record](AGENT_EXECUTION_LOG.md#camp-scale-surface-art-and-stable-encounter-terrain-2026-12-01)

## 2026-12-01 — Connected camp verge, quieter trails and shared campaign HUD

Camp's walkable surface now meets surrounding terrain through matching sandstone banks, ferns, and grass. The painted horizon is omitted on the streamed surface. Seeded landmark routes use fewer junctions and curve through shared edge positions. Land remains open away from the marked roads. The small exterior flower planters were replaced with camp-scale walk-through wildflowers. Tree canopies sway in the wind and fade locally when they cover the hero. [Verified camp crossing](../art/qa_gameplay_screenshots/overworld-verge-crossing.png) · [Generated art prompt](../../art-v3/overworld/source/verge-props-prompt.md)

Surface and dungeon use the same status layout, inventory, equipment, drag-and-drop and map controls. The surface corner map shows discovered terrain and trails, Tab changes its scale, and M opens the world atlas. In the dungeon, M shows the floor chart. A real inventory round trip checks item/equipment continuity and controls through descent, return and reload. [Execution record](AGENT_EXECUTION_LOG.md#connected-camp-verge-quieter-trails-and-shared-campaign-hud-2026-12-01)

## 2026-12-01 — Rounded shores, animated surf and bandit encampments

Coast regions share a single deterministic shoreline field, with rounded coastal corners, visible travelling water crests and shore foam. Dragon-lair basalt blends through gravel into grass. The lower-left minimap uses pixel terrain and landmark symbols, softer exploration fog and a live FPS readout underneath.

Three reachable bandit camps field 7, 12 and 18 opponents with mixed melee, ranged and heavier units. Camp layouts scale up through tents, fires, supplies, palisades and a large watchtower. Precise prop footprints keep passages clear. Older campaigns preserve the original medium camp's status and gain the other two sites. [Art prompts](../../art-v3/overworld/source/bandit-camp-props-prompt.md)

## 2026-12-01 — Git baseline and backup workflow

Established the first Git revision for the game sources, playable assets, asset build inputs and development history. Added exclusions for local Godot user data and Python caches. The development rules now call for a commit at each verified handoff and a commit identifier alongside archived releases and master assets.

## 2026-12-01 — GitHub onboarding and project README

Updated the bilingual README and build guide with the current Linux setup, launch commands, surface and dungeon controls, and links to both logs. Each verified change includes both log updates in the same Git commit.

## 2026-12-01 — Village interiors, lanterns, and freshwater fish

Generated cottages have slate roofs, real timber gates, and walkable interiors. The roof cutaway and translucent front wall activate on interior entry and restore on exit. Coastal cottages choose dry footprints. Larger village signs and lanterns use the camp pixel scale, and lanterns cast local warm light at night.

Freshwater now ripples gently in a green palette. The sea retains its traveling crests and shore foam. Small, medium, and large fish swim beneath the surface of the larger marsh lakes. [Art sources and prompts](../../art-v3/overworld/source/village-lake-prompts.md)

## 2026-12-01 — Camp turf and consistent trail widths

Generated surface grass now uses two seamless crops from Larkspur Camp's native meadow art, with the same pixel scale, grass clusters and small flowers. Damp areas and bandit clearings keep turf detail under the worn patches. Trails use a nominal 50 world-pixel width and a slightly narrower throat at multiway junctions. A native smoke checks the widths on both sides of the camp seam.

## 2026-12-01 — Field movement, backpack drops, and the world clock

Camp and village residents block movement at their feet, and the camp trail sign and village signs block at their posts. Creative Town also checks its residents during free movement. The camera zoom slider in Settings is saved across sessions and applies to the surface and dungeons. A stationary Space roll follows the hero's displayed facing. A roll started while moving follows the movement direction.

Release a backpack item over the world to place it on the ground, where it can be picked up again. Healing draughts use one backpack cell and one HUD slot showing the stack count. Press Q to drink one. Wild grass uses the camp's cuttable sprite, leaf fragments, and sound.

New campaigns start at 08:00. Eight minutes of unpaused play advance one campaign day. The HUD shows the day and local time, and the surface light follows the clock. N adds six game hours, including across midnight. Creative Town keeps its own clock and now displays and saves its day count and supports the same N shortcut.

Focused gameplay tests covered stationary rolls, collision, camera framing and persistence, save-backed ground drops, potion use, sword contact, and the day counter. The Linux export was launched for keyboard and settings checks. [Test details](AGENT_EXECUTION_LOG.md#2026-12-01-field-controls-and-world-clock)

## 2026-12-02 — Continuous pixel maps and separated freshwater

The world atlas and surface minimap share a continuous pixel terrain chart with forest crowns, mountain facets, coastal shelves, and curves traced from the playable roads. The local chart tracks the player's position within a sector. Exploration remains saved by sector, while a rounded and stippled mask hides unexplored terrain and landmarks. The dungeon minimap shades explored wall edges.

Surface terrain uses world-space lighting and trail shoulders, with wildflowers, ferns, and stones gathered into biome-specific patches. Informed by multi-scale noise and biome mapping. [Red Blob Games](https://www.redblobgames.com/maps/terrain-from-noise/)

Freshwater basins have a dry margin from the sea and stay outside the playable trail. The atlas and the field share the lake outlines. Lakes have green ripples, fish, and reed banks, while the ocean has blue swells and foam. Native map captures and gameplay checks covered map fog, streamed seams, water collision, the dry separation, and fish animation.

## 2026-12-02 — Seeded continent, rivers, and island travel

New campaigns generate a continuous coastline with inlets and capes, elevation ridges, and an offshore island. The two ferry landings provide travel in both directions. The world atlas, minimap, and streamed terrain all sample the same coast and river paths. Rivers follow low-cost downhill routes, bend toward the sea, and have bank-to-bank crossings. Cottages keep a dry margin from water.

The mainland has seven settlements and four additional roadside landmarks. Trails link the settlements across dry sector boundaries, and both maps show the same terrain and crossing locations. Saves created with the original geography retain their original layout. The independent Visit Camp option opens the new geography for preview.

Checked 39 seeds for settlement routes, river mouths, crossings, and saved geography. The native campaign test exercised river collision, both ferry directions, and reloading a save on the island. [Test details](AGENT_EXECUTION_LOG.md#2026-12-02-seeded-world-geography)

## 2026-12-02 — Continental-scale surface world

New campaigns generate a 257 × 257 world with 66,049 sectors. The original 9 × 7 expedition region connects to continental coastlines, mountain ranges, drainage rivers, distant landmarks, and paired ferries to the other major landmasses. At most nine gameplay sectors are active around the player. The save rebuilds terrain from its seed and stores a sparse discovery list alongside campaign state.

The developer atlas opens at full-world scale. The player atlas keeps unexplored sectors in fog, and both support wheel zoom and drag panning. The minimap has local and regional views. Existing campaigns keep their geography version. The exported PlayLargeWorld.sh launcher starts or resumes a separate save slot.

Checked eight seeds for continuous southbound land access, paired ferries, river generation, and save round-trips. The native and headless smoke tests verified atlas input and fog, distant-sector streaming, ferry travel, and reloading the distant coast. The exported launcher started a world and wrote only to the independent save slot. [Integration evidence](AGENT_EXECUTION_LOG.md#2026-12-02-continental-scale-surface-world)

## 2026-12-02 — Climate-shaped continents and drainage

New campaigns generate their continental shapes from the seed. Elevation, latitude, moisture carried by wind, and drainage determine where forests, wetlands, drylands, and snowfields form. Wind deposits more rain when climbing mountain slopes and leaves drier terrain downwind.

Rainfall and drainage feed an acyclic watershed network. Channels join downstream, and a bounded erosion pass cuts high-runoff riverbeds. Inland depressions that collect enough runoff form lakes with a water budget and a buffer from the sea. World atlas, minimap, and streamed ground share terrain and water samples. The developer atlas displays elevation, warmth, rainfall, and drainage indices on hover. The starting district keeps its terrain and connects to the seed's coast and mainland.

Existing campaigns keep their saved geography version. PlayClimateWorld.sh starts or resumes a separate slot. A ten-seed sweep checked land shape variation, windward and lee rainfall, freshwater separation, dry access beyond the camp, and deterministic saves. Native and headless tests covered fog, developer climate inspection, remote ferry travel, lake collision, and reloading across geography versions. [Integration evidence](AGENT_EXECUTION_LOG.md#2026-12-02-climate-shaped-continents-and-drainage)

## 2026-12-02 — Reroll the surface in the campaign autosave

PlayCampaign uses the usual autosave. Each Continue generates a new 257 × 257 surface from a fresh seed in the same campaign. Surface exploration, encounters, and the surface clock restart. A character saved on the surface resumes at camp. Surface graves, camps, and durable markers from outside the starting region relocate to the starting camp. Character identity, carried items, equipment, and dungeon seed and settled-floor progress are retained. The developer atlas shows the current surface seed.

The separate launchers and their slot flags have been removed. Existing save files were kept. Verified three X11 launches of the Linux export against one autosave, producing three surface seeds with the same campaign identity and dungeon seed. [Integration evidence](AGENT_EXECUTION_LOG.md#2026-12-02-campaign-autosave-surface-reroll)

## 2026-12-02 — Village building scale and manual doors

Generated villages now fit larger cottages and a walk-in hall on dry lots around the plaza and roads. Taller walls and doorways use the adventurer as their scale reference. The hall has a wider gate and an oak interior. Cottages have beds and hearths. Roofs conceal the interior from outside, and entering reveals furniture with the facing wall faded. Interior rugs draw below characters.

Approaching the door with movement leaves it closed and solid. Press E within reach to open it. The roof stays visible at the threshold and returns after leaving. Door prompts describe the E interaction and update in both languages. Verified walking against a closed cottage door, opening with E, entering, blocked re-entry after exit, and entering the hall in Godot. [Integration evidence](AGENT_EXECUTION_LOG.md#2026-12-02-village-building-scale-and-manual-doors)

## 2026-12-02 — Continuous surface encounters and bandit stockades

Surface encounters now load in the neighboring terrain sectors. Crossing a seam keeps the same actors, wounds, and ongoing combat. Pursuers stay active in the streamed area even when their home sector unloads. Wounded enemies that stream out retain their health when revisited during the same surface session.

Version 5 chooses dry wilderness lots with at least four cardinal sector steps from towns. Small, medium, and large bandit camps use connected palisades with solid collision, an open approach, and tents and guards inside. Closed village cottages and halls hide the interior oak boards. Opening the door and stepping inside reveals the floor, and the exterior retains its paved doorstep.

Verified the three camp sizes and physical gates in Godot, a live movement crossing with a wounded enemy, and ten generated seeds for separation and round-trip saves. [Integration evidence](AGENT_EXECUTION_LOG.md#2026-12-02-continuous-surface-encounters-and-stockades)

## 2026-12-02 — Village greens and local exploration map

Generated villages leave more space between buildings and reserve a compact courtyard beside the road. Terracotta marks the public hall, slate marks the cottages, and warm timber-framed windows break up the facades. Dry sites can accommodate a fountain, seating, flowers, and a kitchen garden. E still opens doors and stepping inside reveals the fitted interior.

The lower-left surface map follows the character. A textured fog edge reveals ground along the route, and map icons appear when the character approaches their actual position. The separate M world atlas retains its campaign exploration behavior.

Verified Firford and the default generated town in native Godot with movement, E interaction, roof cutaways, and night lighting. Headless runs also checked legacy village entry, atlas fog, and continuous surface encounters. [Integration evidence](AGENT_EXECUTION_LOG.md#2026-12-02-village-greens-and-local-exploration-map)

## 2026-12-02 — Settlement patterns and connected terrain

Generated settlements now use three profiles. Wayfarer stations have grass and earth lanes, Riverside villages have weathered brick streets and space for a second square, and Stonecross towns have flagstone streets and a more prominent civic court. Dry lot checks size and place the buildings, then A* links the doorsteps to the street network. Paving tapers to the original trail outside the settlement.

Exterior roofs and interior floors share the same projected building outline. Moss, slate, and terracotta roofs remain available, with a cedar gable for narrow Riverside cottages. Grass grows through the road verge, river crossings use a timber deck with stone landings, and coastlines blend dry sand, damp sand, and shallow water.

Verified all seven settlements across the three types in a seeded world, compared the actual exterior and interior bounds, and tested E entry and cross-river body collision. [Native captures](../art/village-generation/README.md) and [verification record](AGENT_EXECUTION_LOG.md#2026-12-02-settlement-patterns-and-connected-terrain)

## 2026-12-02 — Multi-district settlements and fitted interiors

Settlements can grow beyond their center into a market quarter, residential streets, and commons. The generator ranks adjacent dry sites by land and road access, then links district streets, courtyards, and role-based building lots. Roads remain paved across a town seam, and districts share a bridge where their seam crosses a channel. Town stories, notices, and actual building roles are visible in both languages.

Standard houses have an 8×7-cell building footprint and a 6×5-cell interior floor. Constrained homes retain at least a 5×4-cell interior. Floors only draw inside the wall ring of the entered building. New masonry and timber façades use roof- and role-specific art and matching interior back walls. The market quarter uses original produce, textile, and bread stalls.

Three world seeds exercised varied town sizes, connected seams and actual traversal. Native input checks exercised E opening, room entry, cutaway floor visibility, and gate closure. [Screenshots and generation rules](../art/town-districts/README.md) · [Integration record](AGENT_EXECUTION_LOG.md#2026-12-02-multi-district-settlements-and-fitted-interiors)

## 2026-12-02 — Procedural Town Laboratory, phase 1

The Test Workshop gained a seed-driven town planning laboratory. Terrain-aware roads form a planar network with arterials, secondary streets and lanes. Closed street faces define blocks, then parcels define the footprints, street-facing entrances, shared walls, room layouts and profession assignments. The same 32-pixel grid supports civic circuits and linked courtyard towns. The lab has nine geometric views, seed input and a full-size PNG export.

The comparison gallery contains 24 consecutive seeds with 5–13 blocks and 9–25 buildings each. These and 24 additional signed seeds passed topology, parcel, collision, access and deterministic generation checks. Native tests covered the workshop station, layer switching, keyboard seed entry and repeatable full-size export. A standalone Linux launcher opens the lab before campaign startup. The campaign save was unchanged in the workshop round trip. Streetscape art and Creative Town building assembly await layout review. [Gallery and launch instructions](../art/procedural-town-phase1/README.md) · [Research](PROCEDURAL_TOWN_REDESIGN.zh-TW.md)

## 2026-12-02 — Procedural town pixel art preview

The town lab now assembles the same seed plans from original pixel materials at 32 pixels per cell. Roof ridges, building frontages and party walls follow the building footprints. The district and building use drive slate, clay and timber roofs, masonry and timber façades, and accent pieces such as cross-gables, shop bays and towers. Streets, thresholds, shaded woodland, planted courtyards and public fountains use the same palette.

The pixel art view opens by default and exports a full 2560×2048 PNG. Enter Town follows the adventurer through the exterior streets, with dry terrain, building and street furniture collision and bilingual door inspection. The geometry views and campaign save round trip remain available. [Captures and launch instructions](../art/procedural-town-pixel/README.md) · [ImageGen assets and prompts](../../art-v3/procedural-town/README.md)

## 2026-12-02 — Handcrafted town elevations and character scale

The town lab now composes complete two- and three-storey buildings from 12 original elevations. Slate mansards, clay cross-gables, shops, guilds and clock towers have distinct silhouettes. Refined narrow parcels and rear courts give those elevations a coherent street-facing base. Three new stone surfaces and four civic props establish a shared material scale around the square.

Entrances use individually measured portal art and the standing adventurer's approximately 39×25 px body. The ground storey fits a roughly 45 px clear opening for homes and shops and 51 px for civic buildings. Openings are wider than the character's shoulders. Live streets sort building fronts, trees and civic props at their ground contact so the adventurer can pass behind them. [In-game samples and installation](../art/crafted-town/README.md) · [Artwork source and packing](../../art-v3/procedural-town/CRAFTED_TOWN.md)

## 2026-12-03 — Modular fantasy town architecture

Town Lab generation v3 sizes building plans independently of the art. Ordinary plans have larger frontages and more usable depth, and civic plans support 7–12 by 6–10 tiles where the roads and land allow. The renderer assembles wall materials, wooden framing, quoins, doors, bays, awnings, retail windows, roof planes and projecting roof pieces over the occupied footprint. Paving blends across connected areas.

E at a planned entrance opens a furnished ground floor of the same footprint. E near the inside threshold restores the exterior and returns the adventurer to the access route. The 24-seed audit plus four signed-boundary seeds passed connectivity, overlap, access and determinism checks. The Linux export and the native workshop flow were exercised. [Game captures, component sheet and layout proofs](../art/modular-town/README.md)

## 2026-12-03 — Streetcraft and town art review

- The procedural town laboratory assembles role-specific street elevations from wall bays, doors, windows and awnings. Joined roof wings support hipped ends, filled gables, dormers, clock towers, belfries and chimney stacks. Thirty new native pixel assets share the 32 px construction grid.
- The civic square gained larger lamps, market stalls, planted seating and an unobstructed fountain setting. Continuous verge materials connect shop frontages and footpaths. Room floors follow continuous wood or flagstone grain and furnished cutaways use lighter room divisions. Side returns and the translucent south wall now follow their actual edge. Storehouse fittings preserve a connected walking aisle.
- Exported artwork includes projecting crowns and roofs at the edge. Native seed 1010 was photographed outdoors, at a threshold and in the matching room. Nine art exports and 24 geometry checks accompany the independently playable Linux build. [Review, comparisons and validation](../art/town-streetcraft/README.md)

## 2026-12-03 · Market quarter at walking scale

- Larger connected footprints can carry a taller principal range and a one-storey shop or service wing. Roofs rise to their adjoining wall, with closed eaves above the same walkable interior. Twenty-six new architectural and public-space assets include slate, clay and shake roofs, limewash and masonry, carved glazing, shaded shop counters and a market fountain.
- Doorstep paving reaches the street centerline. Side entrances have a projecting hood and lamp. Intervening roofs fade when they cover the adventurer, revealing the landing and the usable shop door. The market basin has moving water in the walk view, a paved circuit and planted edges.
- Captured five seeded town exports and the adventurer at the market and shop threshold. The regression suite checked 16 compound buildings, four lean-to directions, door interaction and save isolation. The 24-seed street and parcel audit covered 274 buildings. The standalone Linux launcher was exercised with keyboard input and produced the same seed 1010 export as the project. [Native screenshots and results](../art/market-quarter/README.md)

## 2026-12-03 · Playable architectural reference street and town grammar v4

The Town Laboratory now offers two attached shops, an L-plan inn with a low wing, and a U-plan workshop with an accessible stone court. Tab compares the same building with or without pixel materials at walking scale. Entrances and furnished ground floors share the parcel geometry. The normal seeded generator selects preferred building shapes when the lot and street access permit them. Seven new pixel modules furnish the façades and materials.

The exported game produced twenty different towns for seeds 1001–1020, totaling 237 buildings and 487 rooms. The geometry checks passed for all twenty. The input study exercised exterior and interior movement, doors, interior collision, the court and the return to the street. The workshop smoke test also covered image export, layer alignment and campaign save isolation. The structural review caught a missing wall strip in the neutral inn cutaway and now checks the upper wall above a low annex. [Review, Linux instructions and evidence](../art/town-architecture-study/README.md)

## 2026-12-03 — One projection for town wings and clean daylight finishes

The town laboratory and reference street now draw a 32 × 32 plan cell as 32 × 22 on screen. Front and rear wings, thresholds, interior floors, the courtyard and the adventurer’s feet share that projection. The inn’s lower roof meets its taller wall within the available rise. The workshop wings use the same depth as the rear range. Shingle courses follow each pitch, light follows its surface normal, and cap tiles, gable timber and eave shadows define the roof edges. Fourteen reusable modules supply roofs, wall finishes, two indoor floors and six facade and roof fittings. The study retains the established adventurer scale and camera zoom.

The Linux build exercised entry and exit at the shops, inn and workshop, along with wall collision and walking into the court. Twenty seeds produced 237 buildings and 487 rooms. All twenty plan fingerprints matched the previous release. Native-pixel before/after pairs, massing, exterior and interior views, and town overviews are available for visual comparison. [Daylight architecture and screenshots](../art/town-daylight/README.md)

### 2026-12-03 · Civic streets and complete house fronts

The town laboratory now fills gables to the actual roof line and retains party walls behind lower roofs. Workshop door frames fit within their wall bays without relocating the entrance. New arched attic windows, storefronts and roof-colored dormers give the assembled houses clearer details.

Routes, thresholds, public squares and workshop courts share continuous limestone paving and an outer curb. Planting follows the purpose of each space. Fountain placement accounts for projected roof heights, with clear approaches, a fitted stone ring and animated water. Random trees stay outside the parcels.

Checked the six reported views in seeds 1010–1013, reproduced all fourteen modules, ran the laboratory regression tests and replayed shop, inn and workshop entry, collision and exit in Linux. All twenty plan fingerprints match the last release across 237 buildings and 487 rooms. Campaign saves and world generation are unchanged. [Screenshots and test reports](../art/town-civic/README.md)

### 2026-12-03 · South-facing doors and animated streets

Version 5 of the laboratory generator requires all exterior doors to open south onto a reachable route. Direct street entrances are allowed. This changes the plans for existing seeds. The campaign and its saves are unchanged. Lamp rows follow each street at nine-cell stations along one verge. Bench clearance includes both ends and the backrest.

In the walk view, V toggles crown and flower movement, fabric ripples, lantern light and flowing water. Six GPU pixel tests confirmed movement with fixed bases. Laboratory controls and collision passed. Twenty seeds yielded 217 reachable south-facing entrances, 237 lamps and 30 benches. Seed 1007 retained a low-density warning and five towns had no suitable bench site.

At 1080p on an RTX 5070 Ti Laptop, both squares averaged 60 FPS with motion enabled under a 60 FPS cap. One of 1,920 measured intervals exceeded 20 ms. Building the preview and walk scene took about one second. [Screenshots, animation, hardware and measurements](../art/town-motion/README.md)

## 2026-12-03 · Town Laboratory v6 generation and collision audit

- Rebalanced site selection, enlarged street loops and linked gates to real junctions. Dry-road connectivity, valid lots, building diversity and an open fountain site are required. The lab tries alternative deterministic routes before changing study terrain. Existing campaign saves are unchanged.
- Rechecked south entrances against neighboring roofs. Fitted inn signs to free wall bays, closed small paving holes and placed lamps along continuous runs. Prop bases block their visible width and tall props fade over the traveller. Indoor furniture respects projected depth and rugs fit inside the room.
- The Linux build passed 1,088 paired seeds and furnished-interior checks for 16,231 buildings. Checked outdoor clearance in 34 rendered towns, replayed entry and collisions, and measured 60 FPS at the local capped square. Static rear doors can still be obscured. [Images, measurements and limits](../art/town-audit/README.md)

## 2026-12-03 — Town laboratory v7, alleys and piers

Recessed workshop alleys now connect to the visible street paving. Small enclosed gaps fill automatically and larger courtyards can receive seeded brickwork. Suitable waterfront street ends gain walkable timber piers with rope rails, lanterns and, when space permits, a gently rocking boat. Campaign terrain and saves are unchanged.

All 1,088 paired layouts matched v6. Paving and collision checks passed on 40 rendered towns, with four directional pier walks and a repeat PNG export. [Comparison, test seeds and Linux launch instructions](../art/town-harbor/README.md)

## 2026-12-03 — Civic square and gardens in Town Laboratory v8

A south-facing clock hall anchors the north side of the square. The generator keeps an approach clear, centers the basin where possible and fits an octagonal compass inlay and paired flower boxes. Unused inner lots become contoured gardens with walking clearance. Z switches outdoor framing. Lighting and campaign saves are unchanged. Some old seeds now produce different street and dock layouts.

Verified 1,088 deterministic plans, 40 full Linux renders, the hall walk, four pier directions and workshop integration. [Comparison, limits and trial](../art/town-square/README.md)

## 2026-12-04 · Town Laboratory v9

- Carved beams, projecting sills, stone bases and glazed trim carry the clock tower’s detailing into modular houses. Attached buildings favor different roof colors. Low, walkable wildflowers replace raised beds on town lawns. The civic entrance retains its planters.
- Reserve space in front of south-facing façades and adjust roof profiles and heights to protect sightlines. The same 40 seeds now have 597 houses instead of 686. Lighting and campaign saves are unchanged.
- Checked 1,088 plans and 100 full renders. None of 1,447 doors were covered in the static views. Two houses lost eight exterior pixels in total. Checked hall entry at four plazas, four pier orientations, roof fading and workshop return. [Visual comparison and trial](../art/town-meadow/README.md)

## 2026-12-04 · Town Laboratory raids and reconstruction

- Seven scenarios and four assault directions reuse the version 9 plan. Original lots determine breached roof slopes, wall remnants, fallen tiles, timbers and scaffolding. Fountain, lamps and paving also show damage.
- Ruined and rebuilding houses close their entrances. Damaged standing houses retain the original interior. Docks and water remain intact. The laboratory does not advance the campaign or modify saves.
- Verified attack and recovery ordering in four directions on 320 seeds, 64 complete scenario renders and input-driven collision, closure and reopening. Intact seed 1010 matches the previous PNG exactly. [Screenshots, trial and limits](../art/town-aftermath/README.md)

## 2026-12-04 · Broken tiles and roof repairs

- Replaced the repeated diamond-shaped breach with damage following each roof slope and its tile courses. Vary exposed sheathing, broken rafters and repair boards. Keep the same impact sites as damage recedes.
- Compared 69 distinct cropped masks at equal severity across four seeds. Checked 40 siege and rebuilding renders, X11 door interaction and exported seed 1010. Intact and collapsed town PNGs for that seed match the preceding build. [Comparison](../art/town-roof-damage/README.md)

## 2026-12-04 — Town Lab streets and squares

Refined connected roof wings, tile courses, storefronts, upper windows, plinths, tree groves, rose sprays and fountain paving. The lab checks dry footing across the pier entrance and retries another alignment. Campaign saves and house plans are unchanged.

[Review and reproduction](../art/town-atelier/README.md) covers 69 layouts, 942 buildings, 1,926 rooms and 19 piers. All passed access and static visibility checks. Lab movement, interiors, plaza, animation, damage and pier tests passed, including pier 480038. Linux export matched the development PNG for 1010. Some attached homes still look like a single building at a distance.

## 2026-12-05 — Campaign town integration trial

The existing campaign now places settlements, roads and hostile packs across the surface at world creation. Distant settlements continue to evolve. Suitable towns occupy 4 to 12 sectors. The workshop plans the whole town on approach and streams the nearby streets. The campaign includes residents, merchants, illuminated lamps, walkable piers, doors and interior cutaways. Local chart detail uses the actual streets and footprints under exploration fog.

On the surface F6 alternates between nearby and distant workshop towns. Ctrl+F6 visits the latest attacked workshop town. Shift+F6 returns to camp. E opens doors and N advances six hours. Layouts and open doors persist within one world snapshot. Continue on the title screen retains the character and rerolls the surface under the existing test policy. Older snapshots still restore their legacy layouts.

Across three seeds 130 of 143 settlements used workshop layouts. The rest retained legacy villages. Checks covered walking across a sector boundary, door interaction, revisiting, restoring a snapshot and an attack before first arrival. The standalone Linux build passed town loading. Cold loads can pause play. Traversal of every layout and sustained 60 FPS remain unverified. Automatic reconstruction is pending.

[Square](../art/campaign-towns/plaza.png) · [Interior](../art/campaign-towns/interior.png) · [Distant raid](../art/campaign-towns/raid.png)

## 2026-12-05 — First world art review

Campaign roof slopes and tree crowns now respond to the ground climate. Meadow flowers avoid snow and arid ground. Eaves, dormers and spires retain their original materials. Battle damage still applies. The chart outlines each building as a whole, preserves courtyard shapes and clips streets and homes to explored terrain.

Checked squares, distant snow towns, crossings, doors, raids and revisits in seeds 19371 and 20261205. Added a fog regression and retained matching camera views and wind samples 15 frames apart. The Linux build passed town loading. The next review should inspect tree transitions across the snowline, spires and waterfront streets.

## 2026-12-05 — Snow town outskirts and piers

Snowfield groves share the town canopy and root palette. Steep clock roofs collect snow near the tip and eaves. Crag position, size and orientation vary by seed, with collision limited to the base. Wildflowers and grass avoid snow and arid ground. Fixed camp labels on snowfields, drylands and oceans. Outlined mana text. The detailed chart plots pier planks at their playable coordinates and respects exploration fog.

Compared day, night, zoom and wind on seeds 19371 and 917. Including 20261205, checked three pier locations on the chart and traversed one. Campaign revisit and Linux launch passed. Next inspect riverbanks, bridge approaches and water across sector boundaries.

## 2026-12-05 — Waterfront, street and berth review

Flow follows river bends. Channels now have shallows, gravel and snow banks. Shared border samples align water across sectors. Fixed distant beach striping and trees on tidal flats. Softened the surf line.

Campaign landings follow measured water depth and favor clear sightlines. Street paving and the chart reach the deck. Water shadows, piling ripples and night lights mark the berth. Existing town snapshots correct invalid berths on read. Where a beach cannot support a pier, the street fades under sand.

Surveyed 210 workshop towns in five worlds. Input-driven round trips, unloading and revisiting covered ten piers with enemies paused to isolate geometry. Checked the street layer, berth and lantern. Bidirectional collision probes covered 13 unique bridges and 42 shared water edges matched. Save, ferry, fog and Linux launch checks passed. Sharp coastline bends, narrow channels and streaming stalls remain review priorities.

## 2026-12-05 — Crossing a town boundary and escaping a waterfront raid

Rounded inlet intersections in the shared shoreline field, varied cliff outcrops, and closed the walkable water beside bridge rails. Foreground town lamps, trees and stalls fade locally around the hero. Surface rats now yield to the lead attacker. Rat health cues avoid the hero and nearby rats fade briefly during a roll.

Water and climate samples are prepared up to two sectors away. Only nine sectors have live scenes. Repeated crossings reuse terrain and avoid rebuilding local map detail at every boundary. No save format change.

Compared 18 input-driven crossings in three seeds. Seed 19371's first peak frame fell from 252 to 84 ms in the development build. Repeat peaks were 13–30 ms. Visited 13 piers, separately tested a live four-rat retreat, checked river rails and launched the Linux export. Cold crossings still hitch. Close combat remains busy and 25 of 238 surveyed settlements still use legacy layouts. See the execution log for scope and failed checks.

## 2026-12-05 — Market streets on narrow shores and small town sites

Previously unplanned settlements can now form connected market blocks on dry ground, including single-sector and narrow two-sector sites. Established towns keep priority and stored layouts stay in place. New compact squares favor the southern approach to keep foreground roofs off the fountain. Residents take account of their full silhouettes and the hall arrival point. Nearby giant rats hide their overhead markers during a dodge unless recently hurt. Ground sampling reuses neighboring soil colors.

Seven matched seeds improved from 296 to 318 workshop layouts in 328 settlements. Including the extra seed 25117, 11 of 371 still use the older village layout. Checked five town entrances and snapshot restores, a waterfront retreat, 18 crossings, and standalone Linux startup. A cold crossing still peaked at 77 ms in the development build. Visual acceptance remains open.

## 2026-12-05 — River towns, shared bridges and starter coast

* Keep valid dry layouts first. On divided sites, reconnect streets over the river or use smaller asymmetric blocks on narrow dry land. The deck, rails, lights and atlas follow the same crossings on return. Remove unused competing river spans and leave clearance for piers. No save schema change.
* Blend coastal elevations at the starter region boundary. The transition favors dry ground, so some old waterfronts may recede. Cache local map tiles and collision samples. Wait for outstanding town image jobs on shutdown.
* Local comparisons in `release/reviews/20261205-06/index.html`. Across the original ten worlds, planned towns rose from 460 to 473 of 473. Two additional seeds brought static coverage to 565 towns. Campaign input crossed 11 town bridges and 14 wilderness bridges. These are samples, not art approval. The short southern street in 33989 Willowstead still ends in grass. Initial crossings can exceed 16.7 ms.

## 2026-12-05 — Coastal markets and streets that serve a destination

* Trim unused ends of campaign streets back to a junction, courtyard, doorstep, gate or landing. The atlas and visible paving share this street plan. Stored parcels, building identities and the town laboratory’s proposed exits remain intact.
* On tapered banks, widen individual blocks along the dry shoreline when ordinary plans fail. Keep tree crowns away from the civic entrance and bridge decks, prefer resident positions away from the pier approach, and fade just the obstructing area around the hero.
* Ground material now drives outdoor footsteps, with four original wooden steps. Prepare town snapshots on the bake worker, spread walk autosaves across frames, reuse local trail pixels and sample terrain in two lanes on machines with at least six logical processors. The live neighborhood is still at most nine sectors.
* Local review 07 covers 759 towns in 16 worlds. Street ends changed in 699. Both narrow Lumenwatch sites gained markets and reachable piers. Input tests covered shoreline travel, revisits, interiors, bridge rails and material transitions. Some first crossings still exceed 16.7 ms. Artwork and sound quality remain open to review.

## 2026-12-05 — Neighboring town entrances, evening streets and river mouths

* The campaign adjusts rear roof pitch and the height of the clock bay where the next town begins. The shorter design keeps the dial, portal and building footprint intact. Local cutaways now reveal shoulders at roof corners. Houses light their surviving window panes at dusk, and the hall casts warm light on the threshold. Closed unsafe buildings stay dark.
* New worlds start packs outside planned settlements wherever connected dry terrain allows. Ordinary roaming avoids town territory. Raiders can still march in and attack. Existing saved enemies are not relocated.
* A narrow river mouth can use a single row of full-sized buildings facing a public square. A dry gate skimming a river now seeks a shared dry approach on both sides. Merged wall colliders and reused terrain coordinates reduce redundant work.
* Structural checks covered 1,032 settlements across 22 seeds. Rendered checks covered 11 neighborhoods, 142 door panel samples and entry through both previously obscured doors. River, pier, stockade, laboratory, save and Linux launch checks passed. The worst observed frame during the final crossing runs was 33.2 ms. Consistent 60 FPS remains open. Local comparison gallery in `release/reviews/20261205-08/index.html`.

## 2026-12-06 — Inhabited ruins and continuous travel

* Surviving glass now carries subdued night light through soot. Obstructed panes, closed homes and collapsed buildings stay dark. A soft ash stain follows damaged footprints on grass and snow, fading with recovered integrity. Paving and water exclusions remain in place.
* Walking loads visible sectors first. Offscreen town bakes can finish in the background and outer terrain attaches over successive frames. The minimap requests full fog only for views that need it. Enemy roster updates include nearby sectors and existing pursuers.
* Isolated rendered checks covered four towns at seven integrity settings, two additional entry and map sequences, the river bridge and 36 revisited terrain sectors. First crossing peak at seed 19371 fell from 38.7 to 10.2 ms. A snow revisit reached 16.4 ms. These samples do not guarantee 60 FPS. The exported Linux campaign passed startup.
* Eight worlds produced 380 workshop layouts for 382 towns. Investigate the river gate at 217967 frontier-37 and compact 224779 Stonehearth next. Local comparisons are in `release/reviews/20261206-09/index.html`. Recovery was simulated by changing integrity. Campaign construction stages and visual acceptance remain open.

## 2026-12-06 — Riverbank market towns and continuous approaches

* Roads along a channel now seek a shared dry entrance when the bridge cannot reach both banks. Isolated dry pockets can connect by a short aligned bridge. Narrow terraces have a compact market layout with full-size buildings and south-facing doors. Existing stored building plans stay in place. Access paths are recalculated.
* Long approaches move inward where space permits, keeping curbs on the canvas. Trees respect the view of entrance turns. A stone course meets the timber deck at town landings.
* All 744 towns in a 16-seed structural survey used workshop plans. The three former fallbacks gained 7, 3 and 6 buildings. Walked the north gate, bridges and piers, checked night lights and revisits, and verified the Linux export. A 25.0 ms crossing outlier remains unexplained. The survey does not establish visual quality or accessibility at every site. See `release/reviews/20261206-10/index.html` locally.

## 2026-12-06 — Coastal entrances and views across town boundaries

* Field roads check the two bordering construction cells when seeking dry ground. Willowstead in seed 330059 now keeps its 21-building plan, four approaches, bridge and pier. A blocked approach on a stored layout no longer discards the other usable routes. The map refreshes when the live plan changes.
* Trees along a shared boundary leave room for their moving crowns. In seed 224779 the fountain and bench are visible again from the neighbouring town.
* Checked 846 layouts across 18 seeds, walked the shoreline and market routes both ways, reopened 15 isolated test snapshots and launched the standalone Linux build. Visual review sampled selected scenes. Some obsolete entrances may remain closed.

## 2026-12-06 — Walkable coastal market and animated town doors

* Campaign doors use the frame painted on their actual wall section. Single and paired leaves swing inward over 0.24 seconds, revealing a shaded threshold. Revisited doors stay open. Opening no longer copies a whole building texture back from the GPU.
* Ground floors and arches gain height where rear sightlines allow it. Wings share the same base height. The workshop retains its original floor height. Tapered shore streets can now keep a straight internal lane and a three-house market around the square.
* Checked 575 layouts on 12 seeds and 147 loaded door frames across ten campaign views. Tested three animations, interior entry, restored doors, pier travel and Linux startup. The animation uses a stylized recess until the hero enters the building.

## 2026-12-06 — From the waterfront to a lamplit room

* Town paving now tapers into a stone lip at exterior edges. Gates and pier approaches stay open, including across streamed regions. Dry ground and indoor footsteps select earth, flagstone or oak according to the visible surface.
* An open doorway shows the entrance room's floor, shadowed jambs and warm night light. Inside, one lazily built light texture follows the projected floor and rear walls, with pools around lamps and hearths, soft edges and a slight flicker. Stands draw back from side walls, wall lamps avoid the stands, and partition seams meet a narrow inlaid threshold.
* Round 13 checked 562 layouts across 12 seeds. Real walks included the dry approach to frontier-36 (446593), a neighbouring town and bridge (224779) and three door styles (330059). Night tests checked the L-shaped mask and exit. Three crossing runs peaked at 12.98, 11.52 and 9.30 ms. These are route samples, not first-entry timings. Linux campaign startup passed. Local comparisons are in `release/reviews/20261206-13/index.html`.
* The doorway preview omits furniture. Large halls still need better furniture scale and grouping. Footstep checks verified material selection, without listening tests.

## 2026-12-06 — Furnished town interiors at adventurer scale

* Furnish by building use with a main fixture, related pieces and a walkable front or side. Council halls have a map desk, star pennant and carpet. Smiths get a forge and anvil where space permits. Inns and homes prioritize full-length beds. A horizontal oak bed fits narrow wings. Adjusted cutaway joints, shadows, wall trim and lamps.
* Nearby open doors prepare the furniture layout, room and night light in separate frames. The door state changes immediately. The existing autosave is scheduled within about 0.12 seconds of active play to avoid writing during the first swing frame.
* Checked layouts of 6,364 buildings in 557 towns on 12 seeds. Sampled campaign walks, day/night images, damage, revisits and map views. Three rendered routes peaked at 4.08 ms during first night entry and 13.05 ms during opening. Lab, campaign restore, damaged homes and Linux campaign startup passed. Evidence is local in `release/reviews/20261206-14/index.html`.
* Similar floor plans can repeat the same furnishing scheme. Doorway previews still omit furniture. Timing excludes rapid rolls through newly opened doors and is hardware dependent.

## 2026-12-06 — Shop streets and river-mouth towns

* A whole-town allocation gives shops distinct trades before repeating them. Bilingual door labels, enamel signs, window dressing, counters and lighting agree. Existing plans derive the same trades without new save fields. Trading rules are unchanged.
* When other layouts fail, try a divided northern row, civic frontage and southern square on a narrow dry bank. Retain the terrain, access and four-block checks. A weathered stone apron blends dragon ground into the surrounding biome.
* Checked 569 towns and 6,406 interiors across 12 seeds. Walked selected shop, pier and district routes, checked day/night images and save restoration, and launched the Linux export. The worst final crossing sample was 10.39 ms. The lair beside the river town still lacks a spatial buffer. Similar stores can repeat furnishings.

## 2026-12-06 — From a river town to the dragon’s lair

- New worlds prefer a dry dead-end trail at least three sectors from the nearest settlement edge or camp. Store the branch, keep the existing road network and protect the former site from routine pack settlement. Older worlds retain their lair. If no safe branch exists the original site remains.
- A watch bell beside the trail swings, rings and gives a bearing with E. The lair now has a walkable stone stair, depth-sorted cliffs, animated fire and relics. This is a landmark, with no new dragon battle. Shop layouts vary by building and trade, keeping secondary furnishings away from the entrance. Terrain outside the view can wait for its samples and the crossing checkpoint.
- Checked 56 world seeds, walked five lair approaches and returns, and checked 571 towns across 12 seeds. Compared 418 shops. Linux package startup passed. In five timed walks with exported assets and assembly under the development engine, the longest physics interval was 24.01 ms. Stable 60 FPS remains unverified. Local comparisons are in `release/reviews/20261206-16/index.html`.

## 2026-12-06 · World art review 17

- Lair entrances use climate and world seed to select a winged stone vault, a crystal geode or a magma vent. Stone contours, mineral highlights, sparks, directional overlap and an E-triggered echo share the same walkable steps. The map and minimap use the corresponding icon once discovered. Zoomed exploration edges are feathered inside visited sectors. The player pin moves aside when it obscures a single landmark.
- Newly planned seven-bay U buildings can trade a strip of courtyard for a wider, centred entrance when buildable and connected to a street. Saved footprints stay intact. Shops have one floor finish through the threshold, stone for bakeries and oak elsewhere.
- Skip unnecessary forest ground interpolation. Compared matched sector masks, input-driven round trips on eight worlds, six shop entries and six regression suites. The layout sweep covered 666 settlements across 14 seeds. Tested an isolated Linux build. 58 comparisons, traces and timings are local in `release/reviews/20261206-17/`.
- Still visible in some views are HUD overlap, similar stair layouts and ambiguous rear depth. Occasional crossing stalls exceed the 60 FPS budget. See the execution log for measurement limits.

## 2026-12-07 · World art review 18

- The vitals card narrows around watch bells and dragon lairs. It holds a clear side of the screen while approaching, then returns when the threshold is clear. A short delay filters one-frame camera jumps. Health, stamina, mana and XP stay visible.
- Vaults have limestone stairs with a gilt teal strip, mineral seams and matching landings. Geodes use broken blue terraces. Retained the original volcanic steps. The full seed, approach direction and available space influence relic placement. Lairs keep their existing world coordinates and paths. Old worlds can show repositioned props.
- Early exploration opens at a tighter map scale. When a single landmark overlaps the player, a leader links the displaced icon to the site. The exploration mask and developer overview remain separate.
- Reused terrain swatches and skipped dry-ground interpolation. The worst of 18 comparable crossing intervals using shipped assets changed from 11.65 to 14.81 ms. Results vary. One debug crossing took 28.88 ms. Sustained 60 FPS is unverified.
- Ran 11 input-driven routes, 33 lair layout and save checks, HUD, campaign, stockade and damage regressions and an isolated Linux launch. See 81 paired scenes in the local `release/reviews/20261207-18/index.html`. The broad stone apron and minimap overlap at the edge of the screen still need attention.

## 2026-12-07 · World art review 19

- Lair roads now turn into the stairs. Gilt-edged paving meets the vault seal, blue stone crosses folded crystal seams and scorched stone follows the lava. Site outlines change with the seed. Relics have rock underfoot. The interaction card sits to the left, away from the entrance and treasure.
- In tight valleys a new world can add one dry bend to a lair branch. In 3322257 this moves the lair off a through road, from one to four sectors away from the nearest town. Existing anchors and explored areas persist. Local curves and relic positions can change. The optional extra bend needs this release to load.
- Reduced repeated work on the first forest crossing and at checkpoints while keeping verification and backup rotation. Tested 72 generated worlds, 24 synthetic west approaches, 12 input-driven lair routes, a polar crossing, fresh-process restore and Linux startup. The local gallery has 95 comparisons.
- Peak physics intervals on two release-pack runs per version, old to new. 852227　15.68/15.83 → 11.90/10.16 ms　·　1622939　16.14/14.29 → 8.99/11.06 ms. The worst of 18 ordinary sector crossings changed from 11.31 → 11.02 ms. The polar peak rose from 9.84 to 11.02 ms. This does not measure sustained display FPS. Small isolated rock patches, neighboring stockades and snowy rooflines still need work.

## 2026-12-07 · World art review 20

- Fixed an extra half-screen camera inset at the surface boundary. In northern towns the player could disappear above the frame while walking into a hall. A new indoor framing check now accompanies the door and return test.
- Roof snow follows adjoining slopes, reveals tile courses and settles on dormers and chimney ledges. Uneven banks follow the curb while the central lane stays clear. Dragon relics share connected rocky ground without changing their seeded positions.
- Compact town vitals give buildings more room. The level comes before the name, which may be shortened. A one-line door hint sits below notifications. The lair hint avoids the arch and the central star.
- Checked 75 world layouts, 24 synthetic western approaches, six input-driven lair round trips and five northern hall entries, including Linux release captures. Kept 80 comparisons locally. In 18 measured release crossings the worst process interval was 9.98 → 9.93 ms overall and 6.94 → 8.71 ms in the polar case. Cold town visit 1740 → 1749 ms, door peak 10.65 → 10.63 ms in one paired run. Continuous 60 FPS remains unverified. Repeated snow-tree silhouettes and the hint touching the outer paving ring still merit review.

## 2026-12-07 · World art review 21

- Snowy forests and streets now mix broadleaf crowns with eight fir silhouettes according to climate. The crowns retain wind motion, player transparency and trunk anchors. Both maps use the local snow field and show a separate snowland symbol. Fog stays intact.
- Rear wall lamps move off the doorway axis where space permits. The close-up lair prompt clears the vault seal. Street painting now writes packed pixels and reuses stone samples.
- Inspected seven settlements and five lair approaches. Walked from the forest into the hall at night and back in 71611. The first fir shapes were too similar and blue. A second pass widened half the crowns and warmed the foliage. Two town visits averaged 1.75 → 1.50 s and 1.90 → 1.67 s. The longest measured interval on the forest walk was 17.31 ms. Sustained 60 FPS remains unverified.
- Local evidence in `release/reviews/20261207-21/index.html` includes 96 comparisons. Next review covers repeated façades, tree bases, dark forest paths and the diagonal roof mark in 19371. No visual sign-off.

## 2026-12-07 · World art review 22

- Wide two-storey homes and inns now have a carved timber gallery with pennants. Small homes use different windows upstairs, lower wings use smaller casements, and workshop frontages limit loading shutters to one bay. The gallery is a façade detail. Room bounds, collisions and doors are unchanged.
- Snow breaks away around a damaged roof to expose the original tiles. A zero-damage control confirmed the diagonal mark in 19371 belongs to a damaged building. Fir trunks flare into varied roots and retain warm bark under frost.
- Soft light follows the traveler at night outdoors, dims near doorways, lamps and campfire, and fades indoors and at dawn. The first pass overlit the windows. Replaying minimap fog in a pixel buffer reduced the reproducible stall approaching the hall.
- Closed a diagonal light leak where the south and east wall shadows meet. Checked nine Linux towns including one fresh seed after the shadow fix, 69 different breach masks, 18 persistence assertions and a two-sector forest walk. Paired day-walk peaks fell from 17.72/17.64 to 15.07/15.32 ms. These are physics intervals, not a sustained display FPS measurement. Local screenshots and failed drafts in `release/reviews/20261207-22/index.html`. Repeated gables, storefront silhouettes and the sparse snow plazas still need review.

## 2026-12-07 · World art review 23

- Large shops now carry glazed roof lanterns shaped for their trade. Fitting respects chimney and rear clearance. Smaller roofs retain existing fixtures. Framing, circular attic windows and chimney caps vary by use. Covered panes stay dark.
- Winter roofs reveal more tile and differ in snow cover. Cleared stone pads under existing benches lead to nearby streets where space permits. Small winter berry patches follow the verges. Collision, doors, seeds and map fog are unchanged.
- Linux review covered 11 seeds with 157 paired views, including rejected drafts, daytime approaches, repeated night entries and returns. Fixed gaps in projected metal caps and undersized stepping stones. Tests cover four cap silhouettes, 69 roof damage masks, 12 scene checks and 18 storage assertions. One intermediate shutdown failure did not recur in two final reruns. Roof repetition, sparse planting and weak bench feet remain open art concerns.

## 2026-12-07 · World art review 24

- Narrow southern gables gain bell-shaped glazed lofts, timber-framed peaks or stepped loading lofts. Fit checks preserve gaps and leave some paired vents. One-cell recessed walls without doors now accept slim stairwell windows. Snow reveals ridge tiles and only glass contributes to the new night lighting.
- Winter public gardens have fitted stone tree surrounds. Field trees remain wild. Flower clusters avoid the projected roofs, lamps and crowns. Bench shadows meet their actual front feet. No changes to world placement, saves, collision or player scale.
- Reviewed 16 world seeds and saved 204 local pairs including drafts, approaches, night visits, map and animation. Linux startup, 12 scene checks after retests and 18 storage assertions passed. Old and new shutdown stress runs were clean. The earlier intermittent shutdown failure remains unexplained. Compound wings and storefront repetition still merit work.

## 2026-12-07 · Surface scale relative to the adventurer

- Camp, wilderness and towns now use 1.875× scenery relative to the same on-screen adventurer. Each 32-unit surface tile spans 60 actor units. Region dimensions, seeds, positions, save format, HUD and dungeon zoom are unchanged. At fixed zoom you see less terrain and a walk between landmarks takes longer.
- Aligned residents, attacks, movement, dodge, pickups and shadows with the character scale. Single beds use 1 × 2 town cells. Each piece of furniture has a continuous collision footprint. Rooms can furnish differently. Existing textures are reused.
- Passed 14 regression suites and five Linux pack town visits with repeated night entry. Compared the same inn in seed 7099559 and walked across two sector boundaries and back in 71611. Local evidence is in release/reviews/20261207-scale.

## 2026-12-07 · World art review 25

- Kept the 1.875× surface scale. Fixed the fountain hiding the traveler, oversized holes in roofs, lanterns appearing on heads and tents hiding rolls. Canopies, bells, lairs, palisades and camp props share the visibility rules. Foreground remains across the legs at rest. During rolls and attacks the reveal follows the current animation frame. The descent sign now carries a gold arrow and retains its E prompt.
- Passed 17 regression suites plus rendered daylight, night and roll checks in the Linux package. Seven seeds, native comparisons and measurements are in release/reviews/20261207-25/index.html. Geography, saves and grid counts are unchanged.
- Initial test town load took about 1.9 seconds. One night interval reached 110 ms. Equipment silhouette coverage and sustained 60 FPS remain unverified.

## Current scope and verification limits

The repository status reports a playable native Linux x86_64 campaign through Floors 0–5 and extensive automated, fixture-assisted, input-driven, visual, persistence, and export checks. It explicitly states that a fully hands-on fresh-save campaign through the ending has not been completed; five-floor objective acceptance uses controlled fixtures. Art review also records historic limitations and machine-specific observations. These boundaries remain important when interpreting the milestones above. See [STATUS.md](STATUS.md) and [INDEPENDENT_REVIEW.md](../art/INDEPENDENT_REVIEW.md).

## 2026-12-10 — Campaign loading and surface frame times

On seed 71611 the median time to start a new world fell from 4.45 s to 1.57 s, and a cold jump to frontier-36 from 1.42 s to 0.65 s. These are three fresh processes per Linux build with matched settings. Road searches reuse identical routes and dry-site tests. Travel gives the destination priority and cancels obsolete town layout searches. Street painting skips dry, unpainted areas and shares exact climate and water samples during sector generation.

The world atlas and the newly exposed portion of the minimap use parallel row sampling. At the previously reproducible forest hitch the slowest physics intervals on two traversals were 16.0/15.7 ms before and 6.3/8.4 ms after. Interaction prompts and touch pickup track only relevant objects as scenes enter and leave the tree. The packaged snow-town view at 2560 × 1600 with a 60 FPS cap measured 16.75 ms daytime and 16.74 ms nighttime at the 95th percentile. A first visit still generates town art synchronously where visible.

Five seeds produced identical serialized worlds, road paths, road exits and settlement territories. Four complete overview images matched the previous pixel hashes. The Linux package opened a generated town, and 26 automated checks passed. The execution log describes the benchmark conditions and limits.

## 2026-12-10 — Town thresholds and human NPC idle poses

The facade door, walkable entrance and interior sill now share the generated south-facing threshold. Corner door frames narrow to fit their bay while maintaining door height. Human NPCs breathe from a single composed idle drawing per facing. Their upper body, clothes and accessories move together while the feet stay planted. Walking still uses the nine authored cels.

## 2026-12-10 — Match human NPC cadence and sharpen the cast

Human NPC idle poses again advance on the hero's 125 ms cel beat. The second pose raises the composed outfit and accessories by a whole source pixel around fixed feet. Both poses render at the same scale. Rebuilt the four main cast and six profession sheets with consistent sleeve shading. The merchant's face and coat now use more distinct color groups that also read in the town's night lighting.

## 2026-12-10 — Giant rat contact bites and monster progression

Giant rats bite on contact, using their bite animation and the existing player hit feedback. The direction arrow is gone. Dodge invulnerability and guarding still apply. The workshop's heavy-bite rat uses the same collision rules.

Monster base damage is higher. Dungeon floor n rolls levels from 5(n − 1) + 1 through 5n. An individual monster's seed determines its level and individual values. Species values, level, individual values and earned effort determine maximum life, damage, speed and defense. Monsters grow after killing the player, a combat NPC or a hostile monster, and receive Awakened, Seasoned, Blooded, and Dreadforged prefixes at 1, 3, 8, and 18 kills. Surviving monsters keep their records in the campaign save and return when an unsettled floor generates a new layout.

A rendered Linux playtest walked into a giant rat and recorded one 13.62-damage bite without an aim arrow. Fifteen Godot regressions passed, including the same rat growing after the player's death, save reload, and dungeon regeneration, then killing a test NPC and a hostile monster.

## 2026-12-10 — Redrawn skeleton warrior and skeleton archer

Rebuilt the two skeletons' four-direction idle, walk, attack, hurt, and death animations, including the warrior's shield charge. The revised anatomy, ivory highlights, cloth, hood and weapons use the hero's native pixel scale. The warrior's right hand grips a single aligned sword and the left hand carries the shield. The archer holds the bow in its left hand and draws with the right. The live arrow appears at the arrow rest authored in the release cel.

The atlases contain 192 active cels with a planted idle baseline. In actual Floor Four combat, the first rendered arrow's centroid was within two screen pixels of its bow rest in all four directions. Eight Godot regressions passed, alongside same-scale rendered hero and skeleton comparisons.

## 2026-12-11 — Skeleton shield blocks and elite archery

A skeleton warrior has a 30% chance to raise its shield against eligible hits from the front. Its current Defense determines the extra reduction after armor. A block plants its feet briefly and plays a four-direction guard animation and shield sound. Attacks from the side or behind bypass the active block.

Skeleton archers now attack from up to 400 world pixels, up from 112. Each elite draws one signature technique from its individual seed and keeps firing ordinary shots between uses. The homing arrow curves toward its target, the explosive arrow marks a position before bursting, and arrow rain strikes the marked area in three waves. The workshop has one fight for each technique, and the bilingual bestiary describes their cues.

The workshop playtest rendered all three techniques. Combat checks covered frontal and rear attacks, Defense scaling, a 345-pixel shot, wall cover, dodge invulnerability and three distinct rain hits. Three Floor Four seeds covered all three elite techniques and restored the same assignments from their saves.

## 2026-12-11 — Detailed skeleton warrior, wider arrows and surface footing

Rebuilt the skeleton warrior's four-direction atlas around the approved full-body turnaround. The game-scale drawings retain the reference's brow, cheeks, rib cage, leather pauldron and split cloth. Reworked the movement, sword, shield and fall cels around the same proportions and fixed idle foot line.

Ordinary and homing skeleton arrows now sweep a 22-world-pixel hit radius instead of 12. A wall also blocks damage between that wider sweep and the target. The focused replay hits at 20 pixels of lateral offset and misses at 23. It also checks the wider hit against wall cover.

Separated scenery placement clearance from surface movement collision. The empty corners of placement tiles stay walkable, while trees, solid rocks and banks block at their visible ground contact. Reeds and berry bushes are passable. Buildings, waterways and bridge rails keep their own collision rules.

## 2026-12-11 — Full-resolution skeleton warrior

Restored the approved full-body turnaround at its original resolution. The resting front view has 555 painted pixels from boots to skull. Walking and combat assemble high-resolution parts from the same source, including the sword and closed grip, the shoulder armor, and the shield. Game scale is now derived from texture density rather than the number of source pixels in the cel.

The lossless atlas stores 112 distinct drawings for 124 animation cels. A real workshop comparison measured an idle height of 75.68 world pixels, versus 75.00 previously, with the same foot contact. Reviewed normal and close zooms in all four directions and exercised movement, sword contact, charging, guard and the archer regressions.

## 2026-12-11 — Skeleton warrior shield brace and longer sword

Reworked the warrior's guard as a six-cel catch, brace and recovery in all four directions. The shield follows the left hand and forearm, the stance widens into the catch, and the right hand keeps the sword ready. The timing runs with the existing 0.24-second brace. The drawn blade is 42% longer along its original axis from the crossguard, with the same grip and fingers. The greater length appears in the idle, movement and combat cels.

The workshop comparison used the same game camera for both versions. A player sword input triggered an actual block and the live sprite played all six guard cels.

## 2026-12-11 — Shield and shoulder armor layer order

The skeleton warrior's raised shield now draws in front of its pauldron. On the inside views, the forearm and straps still draw over the inside of the shield. The same order applies to foreground shields in the other combat poses.

Verified all 24 guard cels by comparing opaque shield pixels with and without the pauldron. Checked the corrected four-direction poses and a triggered block in the workshop.

## 2026-12-11 — Classic monster 01 · Mimic

The Mimic waits with its lid shut. Opening it with E or hitting it starts a visible lid raise, followed by a lunge along a locked direction. Players can dodge sideways and counter while the jaws stay open. The exposed Mimic takes 1.8× damage during recovery. Four-direction pixel animations cover the disguise, windup, lunge, recovery and collapse.

The test workshop adds a peaceful display and a duel door for the Mimic. On Floors 2–4 the seed can add a Mimic ambush with gold and an affixed weapon as rewards. Tested 36 floor and seed combinations and verified spawn position, monster level, defeat state and unclaimed loot after restore. The regular chest, monster progression, floor transition and workshop regression tests passed.

## 2026-12-11 — Classic monster 02 · Amber Slime

The Amber Slime swells and lights up its crystal core before releasing a ring-shaped shockwave. The wave travels outward for 0.62 seconds and hits once as it reaches its target. Players can retreat beyond the warning circle, dodge across the moving ring, or take cover behind a wall. The slime stays put while releasing the wave and pauses to reshape before its next attack. It has an original four-direction pixel atlas and an impact sound.

An optional encounter appears in a seeded side room on Floor 3 with the level 11–15 range. The workshop adds its 25th combat door and extends the hall by a row to make space for further doors. Checked 20 cave seeds for placement and level, including eight with a nearby Mimic. Restoring after a Mimic defeat keeps the slime's position and level. Verified that a defeated slime stays gone on restore and the unclaimed coin drop remains.

## 2026-12-11 — Classic monster 03 · Stone Gargoyle

The Stone Gargoyle crouches and marks a landing spot. It opens its wings and follows a short aerial arc to that fixed position. Its shadow stays on the floor and its dive hits only on landing. Step or roll outside the circle, then strike during the 0.65-second recovery while it folds its wings. A wall or gate that closes across the flight path stops the dive without a hit at the unmarked stopping point. The encounter has four-direction pixel animation and a stone impact cue.

The workshop adds a peaceful display and its 26th combat door. A seeded Floor 4 side room can hold a level 16–20 gargoyle. Checked placement, level, and persistence across 24 Floor 4 seeds, including five with a nearby Mimic. The focused duel verifies the visible flight, fixed landing point, single impact, dodge timing, and cover.

## 2026-12-11 — Classic monster 04 · Basilisk

The Basilisk's jade eyes light up for 0.85 seconds as it fixes the direction of its gaze. The cone flashes once. A traveller caught looking back takes level-scaled damage and briefly moves at 58% speed. Turn the cursor away, step outside the cone, put a wall in the way, or time a roll to avoid the gaze. A stone tint and status icon show when the slow is active. The Basilisk has original four-direction animation and a hiss that announces its gaze.

The workshop adds a peaceful preview and its 27th combat door. A seeded Floor 2 side room can hold a level 6–10 Basilisk. Checked placement across 24 seeds, including five with a Mimic. Verified stable actor identity and that defeat persists with one unclaimed coin drop after restore.

## 2026-12-11 — Classic monster 05 · Cave Troll

The Cave Troll lifts its club and commits to a heavy blow in the marked direction. Sidestep the strike and counter as the troll lifts the club off the ground. At half life the troll kneels once and spends 1.6 seconds mending. A completed mend restores 28% of its maximum life. Ember Pulse (F) or two landed hits during the kneel stop the heal and leave a one-second opening.

The troll has original four-direction pixel animation, including the braced club and the kneeling mend, with sound cues and separate strike and mend markers. Its peaceful preview and duel are in the test workshop. A seeded side room on Floor 1 can hold a level 1–5 troll.

Tested the club hit, sidestep, completed heal, and both interrupts with live inputs in the Godot workshop. Checked placement, level, relic caches, and save restoration on 28 Floor 1 seeds, including four using the older layout rules.

## 2026-12-11 — Classic monster 06 · Will-o'-the-wisp

The floating lantern stays put when it catches a traveller in its soul tether. A link that lasts through the 1.05-second windup lands one hit and drains up to 12 MP. Run far enough to snap the tether or step behind solid cover. A broken tether leaves the lantern dim and open to a counterattack.

The wisp has original four-direction pixel animation, a brightening link, and separate cues for the tether and drain. Its preview and duel are in the test workshop. On Floor 3 a seeded side room can hold a level 11–15 wisp, with its own room away from the Amber Slime.

Live workshop tests verified a single hit and mana loss, movement away, and a wall cutting the link. Across 28 current and legacy Floor 3 seeds, the new encounter retained its position after the neighboring Slime or Mimic was defeated. Defeat and an unclaimed coin drop survived restore.

## 2026-12-11 — Classic monster 07 · Harpy

The Harpy folds her wings and marks the feather blade's two paths. The blade flies out along an amber line and curves back along a violet trail. It can damage the traveller once during the whole flight. Stay clear of both paths or use a solid wall to stop the blade.

Added original four-direction pixel animation, a distinct wing snap at release, and colour changes that show the feather turning. The test workshop has a Harpy preview and duel. A seeded side room on Floor 4 can hold a level 16–20 Harpy apart from the Stone Gargoyle.

The workshop duel verified a return-only hit, a Space roll through the incoming feather, and a wall stopping the blade. All 28 sampled current and legacy Floor 4 seeds preserved the existing Gargoyle site. The Harpy's identity, defeat and unclaimed coin drop survived restore.

## 2026-12-11 — Creature art and animation pass

Reviewed the full workshop and campaign creature roster at gameplay zoom. The Giant Rat and Cave Spider now have separate stride, lowered strike and fallen poses. The Basilisk and Gargoyle have clearer facing and attack silhouettes. The Harpy's wing feathers fold during movement and fan open at release. The Cave Troll has a distinct rear silhouette and a heavier fall. The Mimic, Amber Slime and Wisp have more readable lunge, pulse and hover rhythms.

Reworked goblin rear views, bow handling and falls, and adjusted the Skeleton Archer and Tomb Guardian to read at the adventurer's scale. The Skeleton Warrior's idle breath eases in and out around planted feet. The Jade Colossus has new stone and bronze key drawings, planted walk cels, distinct punch, slam and rift contacts, and a collapse into rubble. Creature turns retain the gait phase, and direct attacks use their authored contact cel and locked facing at release.

Checked all 15 runtime atlases and 1,944 action cels. Entered every creature duel at normal render scale and verified all 30 doors, the rat bite frame, directional locomotion, ranged attacks, and the Colossus's three contact poses, phase change, and collapse.

## 2026-12-11 — Classic monster 08 · Giant Burrower

The Giant Burrower coils up and marks a fixed run of ground cracks. The cracks burst in sequence while it tunnels. Move sideways to leave the route, or use solid cover to stop the tunnel. The worm is open to a counterattack after it resurfaces.

Added four-direction pixel animations for coiling, diving and climbing back out, with separate scraping and eruption sounds. Try the encounter from the test workshop. A level 6–10 Burrower can occupy a seeded Floor 2 side room away from the Basilisk. Defeating it earns loot and experience while the floor objective tracks its existing encounters.

Live workshop tests covered stepping sideways, a timed Space roll, a single hit across the whole sequence, a wall cutting off later bursts, and a sword counterattack after emergence. Checked 28 current and legacy Floor 2 seeds for placement, save stability and reward persistence.

## 2026-12-11 — Skeleton family and Mimic jaws

The Skeleton Archer and Tomb Guardian now share the original sword-and-shield warrior's directional skulls, bones, limbs and planted boots at the same native texture density. The archer wears a cloth mantle and equipped quiver, with its recurve bow and draw hand animated around a directional arrow release. The guardian wears a bronze circlet, ward and matching steel shoulder plates, and sweeps a two-handed glaive. The sword-and-shield warrior's atlas is identical to the approved one.

The Mimic's upper teeth move with the lid and its lower teeth sit in the chest rim. Distinct fangs and a recessed tongue keep the mouth readable from the front and both sides. The side views show the hinges and depth of the opened box all the way through the lunge, recovery and collapse. All four closed disguise cels are identical to the prior version.

Reviewed the three skeletons and Mimic side by side at the same live workshop camera zoom. Verified all 300 updated cels, normal and elite archer shots, the Floor 4 guardian sweep, and the Mimic duel from reveal through recovery.

## 2026-12-11 — True side views for the Mimic

Replaced the Mimic's foreshortened chest face with hand-drawn lateral cels. The side board fills the silhouette and the lid hinges at the back. During a lunge, the jaws reach and close horizontally toward the target. The same profile carries through alert idle, walking, windup, recovery, hit and death.

Verified both real E-activated Workshop lunges at the attack's contact cel and checked all 64 redrawn cels for connected outlines and texture bounds. The front, rear and dormant cels are pixel-identical to the prior revision.

## 2026-12-12 — Adventurer appearances and settlement proportions

Settings → Character appearance offers a bald adventurer in linen underclothes. The four-direction master is 2170 × 725 and its front pose is 564 pixels high. Standing frames preserve the painted scale and pixels. Articulated action frames use the same texture density. Lossless PNGs and trimmed cel coordinates retain the original foot anchors and world-space height. Weapons and worn items can be equipped separately through the Workshop Armory.

The original adventurer, Frontier Ranger and Ember Knight are available for comparison. All looks support four-way idles, walking, running, unarmed, sword, dagger, greatsword, staff and rolls with aligned shield layers. Swapping during an action retains its current frame and progress. The campaign and Workshop share the same persistent selection.

Template village walls and doors are about 25% lower, with the eave overlapping the façade. Procedural towns cap the ground storey of ordinary buildings lower and reduce the pitch of standalone domestic roofs by 18%. Halls and shrines keep their taller profile, and attached wings keep their shared roof pitch. Room dimensions, thresholds and collision stay on the original building grid.

Verified that visible pixels in all four neutral poses match the master exactly and checked 212 high-detail cels. Native input tests exercised four attack and roll directions, running and guarding. Verified style selection and reload, dungeon and Workshop transitions, town door interaction and indoor cutaways. Captured a matched-seed comparison of the village doorway before and after the change.

## 2026-12-12 — High-detail adventurer motion review

Compared all four facings of the original and high-detail avatars at the same foot origin, camera scale, and 60 Hz action timing. Idles use a smaller breathing cycle. The gait alternates weight, foot lift, and arm counter-swing, with a faster cadence for running.

Unarmed strikes have their own fist positions. Weapon handles meet the gripping hand, and the north-facing recoil places the tucked arm behind the torso. Re-keyed the roll around the planted hand, tucked knees, shoulder turn, and lead-foot recovery. Vertical rolls keep their own facing. The high-detail avatar now raises and lowers its arm with the shield and keeps stepping while guarding. The artwork retains the source texture density and the original adventurer retains its existing motions.

Checked 268 high-detail cels and confirmed all four neutral poses match the preceding release pixel for pixel. Recorded original and revised avatars with matched live input for four-way slashes, twelve-frame rolls, and guarded movement. Regression checks covered raising and lowering the shield, guarded movement, strike contact, rolling, and the Workshop.

## 2026-12-12 — LPC character trials

Added a trial room in the test workshop. Press E at a display to control the original Wanderer, skeleton swordsman, skeleton archer, heavy knight, blacksmith, miner, farmer, or fisher. Take the selected role into the existing combat doors. Sword users can guard while moving, the archer fires a projectile, and the professions each have a tool action.

The four-facing LPC art uses lossless textures at the original hero's world scale and foot origin. The native source layers and reproducible atlas packer are included. The room's credits board lists the artists and licenses, with per-layer records alongside the assets and in the Linux notices.

Verified all seven roles with movement and attack input in four directions, both guarded gaits, a ranged hit in the arena, original-pixel texture imports, and campaign save isolation. Reviewed the roster and action poses at normal game zoom. Exported and launched the Linux build.

## 2026-12-12 — LPC recipe workflow and direct entry

The title and the first row in Settings open the LPC trial room directly. The workshop door remains available. The desktop build can also start in the room with `-- --lpc-trials`.

The atlas packer and gallery share an editable list of role recipes. Each recipe selects original-pixel outfit layers and a reusable action set. Rebuild one role or the entire roster, then review the new display in the workshop. Builds verify the four directions, source hashes, and generated attribution. All 25 existing atlases match their prior pixels.

An isolated ninth display made from a modified archer recipe verified automatic gallery expansion, live role selection, the bow action set and the generated attribution. Direct entry from the title and a live campaign passed the workshop smoke test, including save and position restoration.

## 2026-12-12 — Native LPC NPC cast refresh

Rebuilt Ilyra, Mara, the survivor and the camp merchant, along with six profession looks. The named and job cast use layered native LPC clothing, hair and accessories at the original adventurer's world scale. Two idle cels and nine walk cels retain all four directions and the shared foot plane. Creative Town residents use their own closed-eye bedtime portraits.

The procedural town trader now wears the profession of the nearby shop. The civic resident draws on the settlement's local trade or terrain. Both use the shared human renderer, while camp residents retain the hero's idle timing. Street idles run on local phases and walks start from their own cadence. Conversation cues keep the feet planted, and labels sit above headwear. The Linux build includes per-layer source, author and license records.

The cast, Workshop, LPC trials, and Creative Town residency checks passed. Firford and Reedhaven retained both residents' professions and placement after revisiting and restoring the campaign. All 22 imported textures matched the source PNG pixels and dimensions. Reviewed the cast at normal in-game zoom and verified the updated Linux launcher.

## 2026-12-12 — Native Goblin Archer and Captain

Redrew the Goblin Archer and Captain on the original adventurer's pixel grid. The smaller archer carries a fitted hood, quiver, and longbow. The captain has a low helmet, reinforced leather and iron plates, and a separate shoulder-first rush pose. Animation cels cover all four directions from rest and walking through attack, recoil, recovery, and falls.

Goblin source pixels match the hero's pitch in both the dungeon and surface scenes. The new atlases restore their original footing from transparent margins and use the authored bow release points. The campaign, test workshop, and standalone art preview share these sheets.

At the original pixel pitch, the archer's standing height changed from 56 to 43 px and the captain's from 61 to 48 px. Native Workshop checks verified bow and rush contact. The surface campaign check verified goblin scale across streamed camps. Both imported textures matched the source pixels and the updated Linux launcher started successfully.

## 2026-12-12 — High-detail Goblin Archer and Captain

Repainted both goblins from high-resolution four-facing artwork. The archer has a stitched hood, layered leather, and an engraved wooden bow. The captain has riveted steel armor, a burgundy scarf, and a broad falchion. Authored draw, release, windup, strike, rush, and fallen poses use the same materials as the standing characters. The archer aims along the correct axis on its front and rear keys.

The atlases retain the full painted texture data, at 14 and 9 source pixels per logical unit, and use the original 128-unit cell and foot origin. The new artwork appears in the dungeon, surface encounters, and Workshop. The animation, combat and overworld checks passed. Godot's imported base texture pixels matched the atlas PNGs.

The updated Linux campaign launcher passed a clean start. Both new goblins were reviewed next to the original adventurer at normal in-game zoom.

## 2026-12-12 — Goblin shading aligned with the LPC cast

Matched the Goblin Archer, Captain, and charging Captain to the original adventurer and profession sprites. Dark plum outlines and grouped shades distinguish green skin, moss cloth, matte leather, and cool steel. The new palette follows the same materials in every direction and combat pose.

All 176 cels keep their source resolution, transparency, anchors, and timing. The atlas rebuild and exact Godot import checks passed, along with the creature animation, enemy combat, and streamed surface campaign tests.

Reviewed both goblins alongside the original adventurer and six professions in the native Workshop. Also checked the bow release and moving charge with the live enemy fixtures. The updated standalone Linux campaign started successfully.

## 2026-12-12 — Human-sized goblins and the Original LPC adventurer

Matched the goblin fighters to the Original LPC adventurer's standing height. The archer has a wider frame and stands taller. The captain has broader shoulders, with its helmet included in the height fit. Shared atlas proportions apply in the dungeon, surface, Workshop and art preview. Feet remain planted and the arrow's visual origin follows the scaled bow grip. Both atlases retain their source pixels and all four directions.

The Original LPC adventurer is the default. The game migrates the former high-detail base appearance to Original, and the Linux export omits the retired variant. Ranger, Knight and the Workshop's LPC roles remain available.

The Workshop combat check measured 70.5 world pixels for the LPC adventurer, 71.2 for the archer and 71.5 for the captain. Animation, bow impact, charging contact, surface streaming, LPC loadouts and legacy appearance migration checks passed. The standalone Linux build started with the migrated LPC preference.

## 2026-12-13 — Goblin artwork matches the raised LPC camera

Repainted both goblins from the Original LPC adventurer's raised viewing angle. The crowns and shoulder tops show more clearly, the belt sits under a foreshortened torso, and the boots show their upper planes. Seven source sheets cover standing, striding, aiming, releasing, striking, charging, and falling from the four cardinal directions.

Both characters retain the human-sized silhouette and the planted foot anchor. The archer releases on frame 2 and the captain holds the charge contact pose. Godot's imported atlas pixels matched the generated PNGs. In an off-screen Workshop run, all four views were compared with the Original LPC adventurer and bow and charge contact passed. The revised Linux build started successfully.

## 2026-12-13 — LPC equipment fitting and raised shield poses

Retooled the hero's two headpieces, two chest pieces, leather gloves, three footwear options, and Aegis Buckler. The equipment stays registered to the adventurer's direction and exact cel. Headpiece shapes leave the face visible. Steel plate and quilted brigandine have distinct surface details, and gloves and boots follow the original limb positions through strikes and rolls.

The buckler follows the left hand and uses separate front and rear layers. New shield-ready body poses reconstruct the bent arm and carry the shield into the threat direction in all four views, including guarded steps. Original, Ranger, and Knight use the same attachment rules. The fitting mirror renders the layers in the same order as the world sprite. The equipment is available in the Workshop Armory.

The 143 generated wardrobe and guard resources passed pixel rebuild and package checks. Off-screen Workshop tests verified four-direction shield placement, guarded walking, weapons, and equipment changes. The campaign shield-block, LPC role, and streamed surface tests passed. A freed bell sprite could raise an exception when returning from the Workshop, so its view update now checks that the sprite is still active.

## 2026-12-13 — Character and backpack interface

Rebuilt the right-side character workspace with the live LPC portrait, labeled equipment sockets, character stats, and an etched pixel frame. The pack has all-item, equipment, and supplies filters, with dimmed items still marking occupied cells. Currency, capacity and discard are grouped below the 10 × 4 board. Hovering a candidate item opens a side-by-side equipment comparison with stat changes and off-hand requirements.

Continued using the same inventory in the camp, dungeon and surface world. Off-screen tests exercised the compact layout, category switching, native mouse drags, ground drops, equipped item swaps, legacy overflow, and inventory persistence after returning from the dungeon.

## 2026-12-13 — Armory display and item comparison

Rebuilt the character display around an arched LPC portrait with a dedicated combat stat column, six wearable slots, and a separate main-hand and off-hand row. Item wells use graduated fills for common, rare and legendary equipment. Rare and legendary items also receive distinct corner marks, with a separate bright edge for hover or selection. Backpack, equipment and comparison icons share optically centered pixel sprites, and empty slots use matching monochrome symbols.

The hover inspector places names, rarity, damage and affixes in the same order on both sides. It separates gains and tradeoffs into signed, colored groups and shows an occupied off-hand requirement where relevant. Native mouse playtests verified hover, drag and drop, equipment restrictions, and the inventory roundtrip. Localization and affixed-loot tests also passed.

## 2026-12-13 — Illustrated inventory icon family

Replaced the mixed backpack artwork with two original 4 × 4 pixel sprite atlases for gear and supplies. The new art shares a raised viewpoint, upper-left lighting, dark silhouette edges and restrained leather, steel and copper ramps. Inventory, item comparison, drag previews, merchant, Workshop Armory, item catalog, and the potion shortcut use the matching illustrations. Empty gear sockets derive from the same silhouettes. Commands and stats use a coordinated bronze and ivory glyph set.

Reviewed the sprite sheets and the 1280 × 720 game capture, including the smaller icons on the item comparison card. The inventory localization, drag and drop, capacity, two-hand restrictions, Workshop Armory and potion shortcut checks passed.

## 2026-12-13 — Dungeon habitats and creature populations

Fresh dungeon layouts assign habitats across connected rooms using the floor seed, chamber size, connectivity and distance from the entrance. Rat warrens, goblin dens, webbed caverns, fungal grottoes, ossuaries and crystal vaults have distinct rosters and population limits. Ordinary packs have seeded locations clear of stairs and fixtures. The opening keeps one encounter, and the fifth floor keeps its guardian encounter. Habitat names follow the player in the HUD, with nonblocking floor traces and props.

Fungal and reliquary objectives favor fitting habitats. The second floor's objective counts player defeats of goblin defenders. Special encounters retain unique slots and favor their habitats. The ecology version is saved with the floor, so restored visits reuse the same placement and cleared populations. Existing mapped floors retain their legacy encounter layout until regeneration.

The deterministic ecology, dungeon combat, room regeneration, settled repopulation and disk-restore checks passed. The five-floor progression check reached and defeated the guardian. Private game captures cover the first four floors.

## 2026-12-13 — Connected dungeon masonry

Redrew dungeon walls on the 48-pixel grid. Each cell uses the surrounding eight floor positions to join the wall faces, coping and corners. The new atlas covers inner and outer corners, corridor junctions, and single-cell partitions. Walls across floors 1–5 share a readable raised perspective while retaining their floor colors. Door and jail paving uses the visual floor mask, so the wall art surrounds the opening without changing movement or collision.

The atlas builder checked all 255 wall masks and all 2,048 possible shared-edge neighborhoods. The native scene test checked 12 generated seeds. Corridor movement, wall impact, portcullis collision, and ecology regression checks passed. Matched-seed captures show the new joins on four floors.

## 2026-12-13 — Grounded dungeon scenery

Dungeon landmarks and shared workshop fixtures now sit on compact shadows placed at their visible base. The mushroom beds, reliquaries, gates, banners and treasure chests use separate sizes for their roles, with materials and lighting tuned to each floor. Spring basins have recessed water and masonry rims, and the ambush lever mounts directly on its stone pedestal. Terrain clearance checks keep larger fixtures away from doorway cells. Treasure chests keep the same grounded baseline through both frames.

Verified the new campaign grounding regression, live movement and collision, dungeon ecology and encounters, all five floors, and the workshop. Reviewed native comparisons of the same seed and checked a standalone Linux export.

## 2026-12-13 — Cave Bat and Elder Bat trials

Added two solo encounters in the Test Workshop. The Cave Bat circles and dives quickly, while the larger Elder Bat telegraphs a broader landing zone and takes longer to recover. Both commit to the marked landing point and stop when solid terrain blocks the path. Each has original, losslessly packed flight poses aligned in four directions, with a dedicated health bar and a floor shadow. The Elder Bat stays readable alongside the adventurer during impact.

The workshop smoke covers selecting each encounter, visible scale relative to the hero, all four-facing animations, an actual hit, a sideways evade, and a solid wall interrupting the Elder Bat's dive. The campaign and existing workshop encounters also passed their regression checks.

## 2026-12-13 — Bat pixel shading

Refined the Cave Bat and Elder Bat with slightly more distinct pixel clusters in their fur and wing membranes. A shared bat material groups interior colors and tightens the tonal ramps while retaining the original alpha edge, atlas resolution and animation poses. Compared the same poses in game at normal and closer zoom, verified both solo encounters and the workshop, and checked that the Linux export contains the material and both original atlases.

## 2026-12-13 — Bat pixels aligned with the LPC hero

The Cave Bat and Elder Bat now share the dungeon hero's pixel-scale reference. They render with pixel blocks approximately 95% of the hero's pixel width, each using an 18-color palette and stepped silhouettes. Verified the same poses alongside the hero at two camera zooms, both bat duels, and the updated standalone Linux export.

## 2026-12-13 — Three LPC hero equipment collections

Added Ridgewalker leather, Forgeguard plate and Runekeeper vestments. Each collection has four interchangeable pieces with separate inventory icons, stats and directional layers fitted to the original LPC animations. The Test Armory offers one-click outfitting with existing matching weapons, a four-direction fitting mirror and per-slot mixing. The Larkspur trader sells each piece for campaign use. Verified fitted poses, mirror rotation, mixed equipment, merchant purchase and workshop save isolation.

Returning from the armory also skips town landmark sprites that have already been freed.

## 2026-12-13 — LPC sword and shield grips

The buckler now covers the visible shield arm in the fitting mirror and in play. Fitted wrist keys keep it on the non-striking hand through sword and dagger swings. The rear one-handed follow-through and its contact keys use the same striking arm as the windup. Verified front and rear strike cels, four-direction guard, blade-only recoloring and the standalone Linux build.

## 2026-12-13 — Larger dungeon layouts and legible fixtures

New layouts on Floors 1–5 use a 192 × 144 grid with 20–24 rooms and 3–5 connections beyond the minimum needed to reach every room. Room shapes, branches and loop routes vary by seed. The floor chart reads the current layout dimensions, and the expanded layout draws terrain in local batches. Legacy schemes retain their original dimensions, and the existing progression rules decide when to generate a fresh layout.

Floors 1–4 now place five or six optional encounters in fresh layouts. The flooded cistern and loose reliquary offer recovery or a risk for gold or a rolled Silver Amulet. The fifth floor keeps its guardian focus. The campaign and testing workshop share new waystone, cistern, reliquary, lever, altar and supply chest sprites. Archways, portcullises, stairs and treasure chests use larger source cuts, and ground loot is sized by the visible icon. Verified 40 seeded layouts, event choices and save reloads, and captured fixtures in Godot at gameplay zoom.

## 2026-12-15 — Dungeon camera follows the player at map edges

The dungeon camera centers on the player on entry and keeps following near the outer walls at every supported zoom. The viewport may show darkness beyond a wall, while player collision still follows the map. The surface camera retains its streaming bounds. Verified the camp stair transition, the zoom setting and leftward movement near the western edge at minimum zoom.

## 2026-12-15 — Longer enemy pursuit and tougher dungeon encounters

Regular dungeon monsters acquire visible targets at 696–804 world units across Floors 1–4 and pursue them 50% faster. They can pick up nearby targets along connected passages, follow longer routes around walls and recover sooner between ordinary strikes. Standard damage is higher, and surface hostiles also have greater sight and approach speed.

Skeleton archer range increased from 400 to 864 and arrow speed from 300 to 650 world units per second. Goblin archer range increased from 112 to 744 and arrow speed from 140 to 590. Both can shoot from far away and have enough arrow travel to hit near the end of their range.

Ecology-enabled Floors 1–4 now add squads in existing rooms, with more in dens and crypts and a buffer near the entry. New slots use separate stable IDs. A sampled campaign generated 92, 98, 100 and 104 regular enemies on successive floors. Tests exercised real arrow hits at 816 and 696 units, all three elite shots, dungeon pursuit, seed-stable populations and defeat persistence.

## 2026-12-15 — Dungeon entry, loot and inventory polish

Floor 1 now seats its new masonry arches in the wall openings and places sconces in pairs along suitable wall faces. The original ornate arch remains available. Dungeon arrivals put the recovery fixtures beside a clear entry route, and the return seal sits on the floor. Graves use an upright carved headstone. A treasure chest now has a solid base, a clear approach, and a single reward claim when opened by click or E. New and regenerated floors omit blind side bays and trim short one-tile protrusions. Saved floors retain their generation scheme and existing connected routes.

HP, AP, FP and EXP share the same bar frame and dimensions. Gold amounts appear over three sizes of coin pile. Gold travels to the hero when nearby and unobstructed, and gear waits for a click or E. Ground gear names are larger, use the item rarity color and open the same equipped-item comparison used in the backpack. Moving, setting down and equipping items play material-specific cues. Dropping a stack opens a quantity selector with exact count, all and cancel choices. The dropped count survives a save and reload.

Verified chest collision, click and E interaction, and one reward per visit. Checked 40 seeds across all five floors for connected routes and reproduced both the entry and ground-to-equipped hover comparison in an offscreen game window.

## 2026-12-15 — Status HUD and interaction controls

The status HUD now uses a narrower translucent frame, a separate location and level header, and four aligned meters with distinct pixel glyphs and inset tracks. The compact town view gives more room to the district name, and large values use abbreviated numbers. The combat target bar uses the same meter treatment.

Space handles world interaction, including conversations, doors, stairs, chests, and deliberate loot pickup. Ctrl rolls. Updated campaign, workshop, Creative Town, and preview prompts. Verified keyboard input for the camp guide, dungeon entry, gear pickup, and rolls. Reviewed screenshots of the camp, the dungeon, and the compact town HUD.

## 2026-12-15 — Shared adventure HUD

Surface travel, towns and dungeons now use the same status panel dimensions, header and four meters. The hero name and level appear in all three contexts. The surface title uses the current place and district, and landmark docking moves the whole panel at its shared size. Verified the same layout on the surface, in a generated town, on Floor 1 and after returning to the surface.

## 2026-12-15 — Matched adventure camera distance

Outdoor travel, towns and dungeon floors now share one camera distance based on the dungeon's existing 100% view. The saved zoom is converted to each scene's units. The player uses the same on-screen size and foot-relative placement on both sides of the stair. Verified the projected character bounds across a generated town and Floor 1, exercised 100% and 150% zoom, and tested the surface streaming bounds at 50%.

## 2026-12-16 — Original scene music

Added 13 original looping instrumental pieces for the title, camp, wilderness, towns, coast, surface night, workshop, five dungeon floors and Guardian combat. The score crossfades when the scene changes and keeps its place while moving through areas with the same theme. Settings saves a separate background music volume. Verified the track and volume routing in the campaign, including the Guardian fight, and captured the game's title, camp and Catacombs audio in an offscreen run.

## 2026-12-16 — Remappable controls

Restored Space for dodge and E for interaction. The Controls tab in Settings remaps movement, combat, exploration, and menu actions. Attack and guard accept keyboard or mouse buttons. Bindings take effect immediately and persist across launches. The tab identifies conflicting assignments, supports Esc to cancel capture, and can restore the defaults. In-game prompts use the current bindings. Verified the default and custom keys in the campaign, a persistent reload, mouse capture, and the workshop and town controls.
