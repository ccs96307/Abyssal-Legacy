using System.Text.Json;
using AbyssalLegacy.Persistence;

var root = Path.Combine(Path.GetTempPath(), "abyssal-persistence-tests", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var passed = 0;
try
{
    var path = Path.Combine(root, "world.json");
    var store = new AtomicWorldStore(path);
    var world = ValidWorld("First chronicle entry");
    var originalSavedAt = world.SavedUtc;
    var persisted = store.Save(world);
    Check(store.Load().Status == WorldLoadStatus.Loaded, "save/load succeeds");
    Check(store.Load().Record!.WorldId == world.WorldId, "world identity persists");
    Check(world.SavedUtc == originalSavedAt, "saving did not mutate caller snapshot");
    Check(persisted.Revision == 1, "first commit advances revision to one");

    var next = ValidWorld("Second chronicle entry");
    next.WorldId = world.WorldId;
    next.Seed = 222;
    next.Revision = persisted.Revision;
    var second = store.Save(next);
    var staleRejected = false;
    try { store.Save(persisted); } catch (SaveConflictException) { staleRejected = true; }
    Check(staleRejected, "stale snapshot cannot overwrite a newer world revision");
    var third = store.Commit(second, candidate => candidate.Chronicle[0].Summary = "Committed world transaction");
    Check(third.Revision == 3 && store.Load().Record!.Chronicle[0].Summary == "Committed world transaction", "multi-record transaction commits as one whole-world revision");
    var invalidCommitRejected = false;
    try { store.Commit(third, candidate => candidate.Characters[0].IsAlive = false); } catch (InvalidWorldRecordException) { invalidCommitRejected = true; }
    Check(invalidCommitRejected && store.Load().Record!.Revision == 3, "invalid transaction leaves committed state unchanged");
    File.WriteAllText(path, "{ definitely corrupted");
    var recovered = store.Load();
    Check(recovered.Status == WorldLoadStatus.Recovered, "corrupt primary recovers verified backup");
    Check(recovered.Record!.Seed == next.Seed, "backup contains prior committed world");
    Check(store.Load().Status == WorldLoadStatus.Loaded, "backup recovery atomically restores primary");

    // A complete temp file represents a flushed save whose primary rename was interrupted.
    var interrupted = ValidWorld("Interrupted, but complete");
    interrupted.WorldId = world.WorldId;
    interrupted.Seed = 333;
    interrupted.Revision = 3;
    var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    File.WriteAllText(store.TemporaryPath, JsonSerializer.Serialize(interrupted, options));
    File.WriteAllText(path, "partial");
    var tempRecovery = store.Load();
    Check(tempRecovery.Status == WorldLoadStatus.Recovered && tempRecovery.Record!.Seed == 333, "complete staged write recovery");

    var migratedPath = Path.Combine(root, "v0.json");
    var legacy = new WorldRecord { SchemaVersion = 0, WorldId = "", SavedUtc = DateTimeOffset.UtcNow };
    File.WriteAllText(migratedPath, JsonSerializer.Serialize(legacy, options));
    var migrated = new AtomicWorldStore(migratedPath).Load();
    Check(migrated.Status == WorldLoadStatus.Loaded && migrated.Record!.SchemaVersion == 1 && PersistentIds.IsValid(migrated.Record.WorldId), "v0 record migrates in memory");

    var futurePath = Path.Combine(root, "future.json");
    var future = ValidWorld("Newer format"); future.SchemaVersion = WorldRecordMigrator.CurrentVersion + 1;
    File.WriteAllText(futurePath, JsonSerializer.Serialize(future, options));
    var futureStore = new AtomicWorldStore(futurePath);
    Check(futureStore.Load().Status == WorldLoadStatus.UnsupportedVersion, "future format is preserved and reported");
    var refused = false;
    try { futureStore.Save(ValidWorld("must not overwrite")); } catch (UnsupportedWorldVersionException) { refused = true; }
    Check(refused, "save refuses to overwrite a newer schema");

    var invalid = ValidWorld("Invalid owner");
    invalid.Items.Add(new ItemRecord { DefinitionId = "sword", LocationKind = ItemLocationKind.CharacterInventory, OwnerId = PersistentIds.New() });
    Check(WorldRecordValidator.Validate(invalid).Count > 0, "validator rejects item with missing owner");
    var duplicate = ValidWorld("Duplicate IDs");
    var id = duplicate.Items[0].Id;
    duplicate.Items.Add(new ItemRecord { Id = id, DefinitionId = "potion" });
    Check(WorldRecordValidator.Validate(duplicate).Any(e => e.Contains("Duplicate item instance ID", StringComparison.Ordinal)), "validator rejects duplicate item IDs");
    var missingActive = ValidWorld("Missing active character");
    missingActive.ActiveCharacterId = PersistentIds.New();
    Check(WorldRecordValidator.Validate(missingActive).Any(e => e.Contains("ActiveCharacterId does not refer", StringComparison.Ordinal)), "validator reports missing active character without throwing");

    var corruptStore = new AtomicWorldStore(Path.Combine(root, "missing", "bad.json"));
    Check(corruptStore.Load().Status == WorldLoadStatus.NotFound, "missing save is distinct from corruption");
    Console.WriteLine($"PASS: {passed} persistence assertions");
}
finally
{
    Directory.Delete(root, recursive: true);
}

void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL: " + name);
    passed++;
    Console.WriteLine("PASS: " + name);
}

WorldRecord ValidWorld(string summary)
{
    var character = new CharacterRecord { Name = "Mira", FloorIndex = 1, Health = 90, MaxHealth = 100 };
    var sword = new ItemRecord { DefinitionId = "weapon.sword", DisplayName = "Old Iron Sword", LocationKind = ItemLocationKind.CharacterInventory, OwnerId = character.Id };
    return new WorldRecord
    {
        Seed = 101,
        CurrentFloor = 1,
        ActiveCharacterId = character.Id,
        Characters = new() { character },
        Items = new() { sword },
        Floors = new() { new FloorRecord { FloorIndex = 1, GenerationSeed = 202, IsStable = false } },
        Chronicle = new() { new ChronicleRecord { EventType = "world.created", Summary = summary, FloorIndex = 0 } },
    };
}
