using System;
using System.Collections.Generic;

namespace AbyssalLegacy.Persistence;

/// <summary>JSON-friendly durable world snapshot. Identifiers are GUID strings and never derived from scene/tree paths.</summary>
public sealed class WorldRecord
{
    public int SchemaVersion { get; set; } = WorldRecordMigrator.CurrentVersion;
    public string WorldId { get; set; } = PersistentIds.New();
    /// <summary>Monotonic per-world save revision, incremented only when a full snapshot commits successfully.</summary>
    public long Revision { get; set; }
    public long Seed { get; set; }
    public int CurrentFloor { get; set; }
    public string? ActiveCharacterId { get; set; }
    public DateTimeOffset SavedUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<CharacterRecord> Characters { get; set; } = new();
    public List<WorldEntityRecord> Entities { get; set; } = new();
    public List<ItemRecord> Items { get; set; } = new();
    public List<GraveRecord> Graves { get; set; } = new();
    public List<FloorRecord> Floors { get; set; } = new();
    public List<SpatialAnchorRecord> SpatialAnchors { get; set; } = new();
    public List<ChronicleRecord> Chronicle { get; set; } = new();
    /// <summary>Versioned, small session flags that are not first-class entities.</summary>
    public Dictionary<string, string> RuntimeState { get; set; } = new(StringComparer.Ordinal);

    internal void Normalize()
    {
        Characters ??= new();
        Entities ??= new();
        Items ??= new();
        Graves ??= new();
        Floors ??= new();
        SpatialAnchors ??= new();
        Chronicle ??= new();
        RuntimeState ??= new(StringComparer.Ordinal);
        WorldId ??= string.Empty;
    }
}

public sealed class CharacterRecord
{
    public string Id { get; set; } = PersistentIds.New();
    public string Name { get; set; } = "Wanderer";
    public bool IsAlive { get; set; } = true;
    public int FloorIndex { get; set; }
    public WorldPosition Position { get; set; } = new();
    public int Level { get; set; } = 1;
    public int Experience { get; set; }
    public float MaxHealth { get; set; } = 100;
    public float Health { get; set; } = 100;
    public Dictionary<string, int> Attributes { get; set; } = new(StringComparer.Ordinal);
    public List<string> TalentIds { get; set; } = new();
    public List<string> AbilityIds { get; set; } = new();
}

/// <summary>NPCs, buildings, storage, portals, pickups and other persistent non-character world objects.</summary>
public sealed class WorldEntityRecord
{
    public string Id { get; set; } = PersistentIds.New();
    public string DefinitionId { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int FloorIndex { get; set; }
    public WorldPosition Position { get; set; } = new();
    public bool IsAlive { get; set; } = true;
    public int Health { get; set; }
    public int Durability { get; set; }
    public string? BaseId { get; set; }
    public string? State { get; set; }
    public Dictionary<string, string> Data { get; set; } = new(StringComparer.Ordinal);
}

public enum ItemLocationKind
{
    CharacterInventory = 0,
    Equipment = 1,
    GraveCache = 2,
    Storage = 3,
    FloorGround = 4,
    Consumed = 5,
    WorldReward = 6
}

/// <summary>Canonical single ownership row. An item is never duplicated into an owner's serialized list.</summary>
public sealed class ItemRecord
{
    public string Id { get; set; } = PersistentIds.New();
    public string DefinitionId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public ItemLocationKind LocationKind { get; set; }
    public string? OwnerId { get; set; }
    public int FloorIndex { get; set; }
    public WorldPosition Position { get; set; } = new();
    public int StackCount { get; set; } = 1;
    public int Durability { get; set; }
    public Dictionary<string, int> Affixes { get; set; } = new(StringComparer.Ordinal);
}

public sealed class GraveRecord
{
    public string Id { get; set; } = PersistentIds.New();
    public string CharacterId { get; set; } = string.Empty;
    public string DeathEventId { get; set; } = PersistentIds.New();
    public int FloorIndex { get; set; }
    public WorldPosition Position { get; set; } = new();
    public DateTimeOffset DeathUtc { get; set; } = DateTimeOffset.UtcNow;
    public string DeathCause { get; set; } = string.Empty;
    public string? KillerId { get; set; }
    public string? AnchorId { get; set; }
    public bool IsRecovered { get; set; }
    public bool IsConsumed { get; set; }
}

public sealed class FloorRecord
{
    public string Id { get; set; } = PersistentIds.New();
    public int FloorIndex { get; set; }
    public long GenerationSeed { get; set; }
    public int GenerationIndex { get; set; }
    public bool IsStable { get; set; }
    public int ObjectiveProgress { get; set; }
    public string? ObjectiveId { get; set; }
    public List<string> SpatialAnchorIds { get; set; } = new();
    /// <summary>Versioned floor-specific data (room state, cleared encounters, discovery bits).</summary>
    public string? StateJson { get; set; }
}

/// <summary>Stable world-space anchor for locations that survive floor regeneration (bases, graves, unique loot).</summary>
public sealed class SpatialAnchorRecord
{
    public string Id { get; set; } = PersistentIds.New();
    public int FloorIndex { get; set; }
    public string AnchorKind { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public WorldPosition Position { get; set; } = new();
    public string? Label { get; set; }
}

public sealed class ChronicleRecord
{
    public string Id { get; set; } = PersistentIds.New();
    public DateTimeOffset OccurredUtc { get; set; } = DateTimeOffset.UtcNow;
    public string EventType { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string? SubjectId { get; set; }
    public string? RelatedEntityId { get; set; }
    public int FloorIndex { get; set; }
}

public sealed class WorldPosition
{
    public float X { get; set; }
    public float Y { get; set; }
}

public static class PersistentIds
{
    public static string New() => Guid.NewGuid().ToString("N");
    public static bool IsValid(string? id) => id is not null && Guid.TryParseExact(id, "N", out _);
}
