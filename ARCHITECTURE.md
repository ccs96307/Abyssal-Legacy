# Architecture — native Godot rewrite

The complete directive is `MVP_SPEC.md`. The formal project lives in `godot/`; browser `index.html`/`src/game.js` is preserved historical prototype code only.

## Runtime and layers

- **Presentation:** Godot 4.7.2 .NET scenes, input, camera, tile/sprite rendering, UI, animation, lighting, audio and VFX.
- **Application:** session composition, commands/queries and workflows for floor transitions, death, revival, building, recruitment and raids.
- **Domain:** pure C# records/services for world, identities, characters, combat rules, items, NPCs, bases, graves, portals, events and floor state.
- **Infrastructure:** versioned atomic persistence, recovery, content loading, deterministic RNG and diagnostics.

Domain state must outlive scene nodes; definitions are separate from runtime instances. Godot Nodes render or execute current-floor simulation but are not themselves the durable entity store.

## Current implementation seams

- `godot/Scripts/DungeonWorld.cs`: seeded connected floor geometry, collision, palette/theme and entrance/exit markers.
- `godot/Scripts/FloorTheme.cs`: theme data for Floor 0–5.
- `godot/Combat/`: player movement, melee, dodge/stamina, health, enemy state machine, boss patterns and visual signal hooks.
- `godot/Art/` + `godot/Assets/Art/`: original animation sheets, tile atlases, icons, effects and sprite helpers (integration in review).
- `godot/Persistence/`: stable record types, schema migration, validation and atomic file store (integration/review in progress).
- `godot/Application/`: game-loop orchestration (in progress).

Interfaces and exact ownership are tracked in module contract files and the execution log.

## Identity and ownership

Persistent entities and item instances use stable unique IDs, never scene paths. Each item record has one canonical location: character inventory, equipment, grave cache, storage, ground, consumed or world reward. Transfers are single transactions. Active character references a valid character record. A grave has one dead-character identity and can be recovered/consumed once. Spatial anchors bind important entities to floors independently of procedural regeneration.

## Generation

A seeded PRNG derives floor seeds and generation indices. Room graphs/corridors are validated for spawn, objectives, exits and encounters. Persist generation seed/index and exploration progress. Unstable maps can be regenerated, then reapply validated spatial anchors; fixed floors retain their complete state.

## Save workflow

Only automatic save is exposed. A versioned full-world snapshot is validated before writing to a staged file, flushed, verified, and atomically committed; a prior verified snapshot remains available for recovery. Unsupported future schemas are preserved without destructive migration. Death, item transfers and revival have one authoritative commit boundary and recovery behavior.

## Development environment

Project-scoped Godot 4.7.2 Mono and .NET 10 are installed under ignored `tools/`. Build/run wrappers set `DOTNET_ROOT` locally. No game runtime depends on the remote DGX; no third-party/unlicensed assets are permitted.
