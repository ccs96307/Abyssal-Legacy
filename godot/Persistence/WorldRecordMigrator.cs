using System;
using System.Collections.Generic;

namespace AbyssalLegacy.Persistence;

/// <summary>Explicit one-version-at-a-time save migrations. Add a migration before incrementing CurrentVersion.</summary>
public static class WorldRecordMigrator
{
    public const int CurrentVersion = 1;
    private static readonly IReadOnlyDictionary<int, Func<WorldRecord, WorldRecord>> Migrations =
        new Dictionary<int, Func<WorldRecord, WorldRecord>>
        {
            [0] = MigrateV0ToV1,
        };

    public static WorldRecord Migrate(WorldRecord record)
    {
        record.Normalize();
        if (record.SchemaVersion > CurrentVersion)
            throw new UnsupportedWorldVersionException(record.SchemaVersion, CurrentVersion);
        while (record.SchemaVersion < CurrentVersion)
        {
            if (!Migrations.TryGetValue(record.SchemaVersion, out var migration))
                throw new InvalidOperationException($"No migration registered from world schema {record.SchemaVersion}.");
            record = migration(record);
            record.Normalize();
        }
        return record;
    }

    private static WorldRecord MigrateV0ToV1(WorldRecord old)
    {
        old.SchemaVersion = 1;
        if (!PersistentIds.IsValid(old.WorldId)) old.WorldId = PersistentIds.New();
        foreach (var character in old.Characters)
        {
            if (!PersistentIds.IsValid(character.Id)) character.Id = PersistentIds.New();
            character.Attributes ??= new(StringComparer.Ordinal);
            character.TalentIds ??= new();
            character.AbilityIds ??= new();
        }
        foreach (var entity in old.Entities)
        {
            if (!PersistentIds.IsValid(entity.Id)) entity.Id = PersistentIds.New();
            entity.Data ??= new(StringComparer.Ordinal);
        }
        foreach (var item in old.Items)
        {
            if (!PersistentIds.IsValid(item.Id)) item.Id = PersistentIds.New();
            item.Affixes ??= new(StringComparer.Ordinal);
        }
        foreach (var grave in old.Graves)
        {
            if (!PersistentIds.IsValid(grave.Id)) grave.Id = PersistentIds.New();
            if (!PersistentIds.IsValid(grave.DeathEventId)) grave.DeathEventId = PersistentIds.New();
        }
        foreach (var floor in old.Floors)
        {
            if (!PersistentIds.IsValid(floor.Id)) floor.Id = PersistentIds.New();
            floor.SpatialAnchorIds ??= new();
        }
        foreach (var anchor in old.SpatialAnchors)
            if (!PersistentIds.IsValid(anchor.Id)) anchor.Id = PersistentIds.New();
        foreach (var entry in old.Chronicle)
            if (!PersistentIds.IsValid(entry.Id)) entry.Id = PersistentIds.New();
        old.RuntimeState ??= new(StringComparer.Ordinal);
        return old;
    }
}

public sealed class UnsupportedWorldVersionException : Exception
{
    public int FoundVersion { get; }
    public int SupportedVersion { get; }
    public UnsupportedWorldVersionException(int found, int supported)
        : base($"Save schema {found} is newer than supported schema {supported}; refusing to overwrite it.")
    {
        FoundVersion = found;
        SupportedVersion = supported;
    }
}
