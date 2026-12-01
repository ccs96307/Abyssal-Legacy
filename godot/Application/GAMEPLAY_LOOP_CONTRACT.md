# Gameplay loop integration contract

## Composition
`Scripts/Main.cs` is the scene composition root. It creates the `DungeonWorld`, a `PlayerCombatController` actor, themed enemy/boss scenes, `WorldMarker` interactions, and the HUD. The authored game runs through ordinary UI and InputMap actions; public methods on `Main` are also used by headless tests.

## Normal inputs
- `WASD`: movement.
- Mouse left: directional melee.
- `Space`: stamina dodge.
- `E`: nearest highlighted interaction (Keeper, descending stair, cache, fungus, altar, potion, grave, NPC, camp, core, or waystone).
- `1`: healing draught; `B`: open the camp interface; `I`: inventory; `J`: world chronicle; `Esc`: pause.

## Floor loop
Floor 0 introduces the Keeper and fixed entrance. The exit marker descends through Floors 1–5. Objectives: survey caches on 1, defeat the goblin group on 2, gather mycena on 3, purify reliquaries on 4, defeat the phase boss on 5. Objective progress determines stability; leaving an incomplete floor advances its generation index. Enemy/objective IDs include that generation index. Graves, camps, collected loot, and rescued encounter records use separate world-level state and are reprojected onto the generated floor.

The Floor 4 dormant waystone enables a network to already reached floors. New characters still enter Floor 0. The network pauses the game while selecting an unlocked destination.

## Character/death hooks
Each new wanderer receives freshly rolled attributes, a new identity, starter building materials, and no predecessor combat stats. A fatal `HealthComponent.Died` event records cause/floor, moves carried keepsakes into one grave record, updates the chronicle, raises a save snapshot, and shows the death screen. The next life begins at Floor 0. Grave interaction transfers keepsakes exactly once. Sister Mara can be recruited after a settled camp exists; she teaches the rite. A recovered grave, a built rite altar and two Consecrated Ash revive the former character at half health with an empty pack. The rite consumes the grave; recovered keepsakes stay with the living character.

## Waycamp and raids
On Floors 1–4, `B` opens the camp interface; establishing a camp costs 2 Timber. A bed, door and four walls make it settled. The UI builds a workbench, chest and rite altar, stores/withdraws Timber, rests at a bed, and repairs a breached camp for 2 Timber. Floor 4 reliquaries award Consecrated Ash. A settled camp triggers a raid after about a minute; a warning precedes two raiders attacking its target. Raider defeat grants Timber/Stone to the active pack and adds supplies to camp storage. A breach lowers integrity, removes one stored item and scatters a resident. Timer and consequences are snapshotted.

## Persistence boundary
`Main.SnapshotRequested` is raised on world start, progression, interactions, death, and a 12-second safety interval. The payload is a plain `Godot.Collections.Dictionary` from `CaptureSnapshot()` containing version, seed, current/unlocked floor, characters, graves (including transfer/consumption flags), history, objective/stability/generation state, dead enemy IDs, collected item IDs, potion count, completion state, camp buildings/stores/residents/integrity, cleric/rite flags and raid timer/warning state. Persistence owns serialization, validation, atomic write/recovery, and integration of the event subscriber; its adapter must retain the added camp/rite keys through disk reload.

`RestoreSnapshot()` is the current integration hook for a decoded dictionary; full DTO hydration should be reviewed alongside the persistence agent's schema before release. The save/reload loop is not accepted until process-restart tests cover all serialized entity state.

## Test
From repository root:

```sh
DOTNET_ROOT="$PWD/tools/dotnet" PATH="$PWD/tools/dotnet:$PATH" tools/dotnet/dotnet build godot/AbyssalLegacy.csproj -v:minimal
DOTNET_ROOT="$PWD/tools/dotnet" PATH="$PWD/tools/dotnet:$PATH" tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 --headless --path godot --script res://tests/game_loop_smoke.gd
DOTNET_ROOT="$PWD/tools/dotnet" PATH="$PWD/tools/dotnet:$PATH" tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 --headless --path godot --script res://tests/base_raid_resurrection_smoke.gd
DOTNET_ROOT="$PWD/tools/dotnet" PATH="$PWD/tools/dotnet:$PATH" tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 --headless --path godot --script res://tests/creature_animation_smoke.gd
```

The game-loop smoke verifies world start, entrance spawn, v2 player animation, interaction, survey objective, snapshot and descent. The gameplay smoke verifies camp UI construction, snapshot, raid damage/reward, cleric interaction, altar construction and the ash/grave resurrection transaction. The creature smoke verifies manifest-driven directional action sheets. These tests do not verify a full five-floor playthrough or the long real-time raid countdown.

## Visual quality gaps (not accepted as final)
- The player, Keeper, cleric and Floor 1 slime still use initial deterministic art-v2 sheets. Floors 2–4 use manifest-driven creature action sheets; the guardian uses v3 melee, slam, rift, hit and phase-shift actions. These are wired but still need in-floor review against the Product Owner reference. Combat scenes remove enemies immediately on death, so the death sprite transition remains too short to review.
- `DungeonWorld` still draws colored procedural tile rectangles and simple decorative marks. The six authored floor tile atlases are present in project assets, but this session slice does not yet use them as the floor renderer. In-engine floor screenshots are not evidence of approval until atlas integration and review.
- Current VFX expose slash/telegraph shapes and color response; they do not yet match the reference's nuanced, layered teal volumes, warm edge lighting and impact language. No final occlusion-aware lighting, volumetric shafts or light animation is implemented here.
- HUD and modal use compact translucent panels but still rely on default text rendering and do not yet have a reviewed textured panel kit, inventory item portraits, animated death/revival presentation, or final localization pass.
- No audio has been integrated in this gameplay-loop slice.

The Product Owner reference at `docs/art/product_owner_reference.png` establishes a higher target: dense readable material detail, cool atmospheric light with warm accents, strong player/enemy silhouettes, and precise telegraphs. The present work only wires animation-capable assets into the playable flow; it does not claim that art direction or release quality has passed.
