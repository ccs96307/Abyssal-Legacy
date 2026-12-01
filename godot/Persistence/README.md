# World persistence contract (schema v1)

`AtomicWorldStore` stores a complete immutable-at-commit snapshot without depending on Godot Nodes. It is intended to live behind the Infrastructure layer, with Application workflows translating domain state to/from these DTOs.

```csharp
var store = new AtomicWorldStore(ProjectSettings.GlobalizePath("user://saves/world-01.json"));
var load = store.Load();
if (load.Status is WorldLoadStatus.NotFound) { /* create a new world, Revision = 0 */ }
else if (!load.Success) { /* present safe recovery/new-world handling; never silently overwrite */ }
else current = load.Record!;

// For ordinary save:
current = store.Save(current);

// For death / grave / item movement / revival, prepare every linked mutation on a copy,
// validate the invariant set, and commit the entire resulting world as one revision:
current = store.Commit(current, candidate => {
    // set character state, transfer item owners, add grave and chronicle entry together
});
```

## Files and recovery
- `<slot>.json`: committed primary.
- `<slot>.json.tmp`: fully staged candidate, useful after a crash between flush and replace.
- `<slot>.json.bak`: last verified committed primary.
- All files are siblings to permit same-volume rename. Writes use `WriteThrough`, `Flush(true)`, JSON read-back validation, then replace. A failed save leaves the previous primary in place; unsupported future schemas are never overwritten.
- Loading prefers a valid primary; otherwise it recovers a complete staged snapshot, then a verified backup. Recovery issues are reported in `WorldLoadResult.Diagnostics`. Missing and corrupt states are distinct.
- This provides atomic whole-world snapshots and single-process optimistic revision checks. It does not provide SQLite query performance or concurrent multi-process writes; keep one store owner per save slot.

## Godot runtime bridge
`WorldPersistenceBridge` is attached to the Main scene and owns the autosave slot. The default path resolves from Godot's `user://` directory to:

```text
user://saves/abyssal-legacy/autosave/world.json
```

The bridge stores the verified previous save as `world.json.bak` and may leave `world.json.tmp` after an interrupted write; the loader checks primary, complete temp, then backup. On startup, it defers restore until Main has finished constructing its title UI, then calls `Main.RestoreSnapshot`. It listens to `SnapshotRequested` for saves and saves one final snapshot when the scene exits. `MainSnapshotAdapter` maps the runtime dictionaries to validated records and retains `world_id`; older snapshots without that key get a stable fallback identity.

Main-only state is preserved without weakening core validation: base sites are `WorldEntityRecord` entries (`Kind = main_base`) with their buildings, storage, residents and destroyed state in entity data; cleric/rite/raid flags and precise raid countdown are in `RuntimeState`. Grave consumed state uses `GraveRecord.IsConsumed`, while loot-transfer state and the original loot list are retained in `RuntimeState`, so these flags remain distinct. A consumed or transferred grave does not create cache-owned items, satisfying the ownership validator.

Tests can call `SetSavePathOverride` with an absolute path to isolate a slot. The process-level save/restart coverage is `godot/tests/persistence_bridge_process_smoke.gd`; the headless runner also runs it after the Godot editor scan.

## Identity and ownership invariants
- Persistent entity and item IDs are GUIDs in `N` format; generate them with `PersistentIds.New()` and never derive IDs from Node paths.
- A world revision advances only after an atomic commit. Stale writes, a different WorldId, and changes to Revision/WorldId inside a transaction are rejected.
- Items have one canonical ownership record (`LocationKind`, `OwnerId`, floor/position). Do not also serialize item copies into character/storage/grave arrays.
- Character, NPC/building/storage, grave, floor, spatial anchor and chronicle IDs are globally unique within the entity namespace; item IDs are unique in their own namespace.
- Every dead character must have one active grave. A grave binds one death event and one character; recovered/consumed graves cannot retain grave-cache items. Spatial anchors bind a persistent entity/grave and floor snapshots reference valid anchors.
- `Commit` is the transaction boundary for death (mark dead + create grave + move items + chronicle event), item transfer, resurrection, and floor state changes. If mutation/validation/write fails, the prior disk snapshot remains authoritative.

## Schema evolution
`WorldRecordMigrator` migrates v0 to v1 one step at a time. Bump `CurrentVersion` only with a new migration and tests. Newer unsupported schemas are preserved and reported rather than parsed into a destructive downgrade.

## Validation
Run the standalone dependency-free persistence regression harness:

```sh
tools/dotnet/dotnet run --project godot-tests/Persistence/PersistenceSmoke.csproj
```

The harness covers save/load, identity, immutable caller snapshots, monotonic revisions, stale-write rejection, multi-object transaction, invalid transaction rollback, backup recovery, complete-temp recovery, migration, future-schema preservation, ownership checks, duplicate IDs, and missing-save behavior.
