using System;
using System.Collections.Generic;

namespace AbyssalLegacy.Persistence;

public static class WorldRecordValidator
{
    public static IReadOnlyList<string> Validate(WorldRecord record)
    {
        var errors = new List<string>();
        if (record is null) return new[] { "World record is null." };
        record.Normalize();
        if (record.SchemaVersion != WorldRecordMigrator.CurrentVersion)
            errors.Add($"SchemaVersion must be {WorldRecordMigrator.CurrentVersion}.");
        RequireId(record.WorldId, "WorldId", errors);
        if (record.CurrentFloor is < 0 or > 5) errors.Add("CurrentFloor must be between 0 and 5.");
        if (record.Revision < 0) errors.Add("Revision cannot be negative.");
        if (record.SavedUtc == default) errors.Add("SavedUtc must be set.");

        var persistentIds = new HashSet<string>(StringComparer.Ordinal);
        void AddPersistentId(string? id, string label)
        {
            RequireId(id, label, errors);
            if (PersistentIds.IsValid(id) && !persistentIds.Add(id!)) errors.Add($"Duplicate persistent entity ID '{id}'.");
        }
        var characters = new Dictionary<string, CharacterRecord>(StringComparer.Ordinal);
        foreach (var c in record.Characters)
        {
            if (c is null) { errors.Add("Characters contains null."); continue; }
            AddPersistentId(c.Id, "Character.Id");
            if (PersistentIds.IsValid(c.Id)) characters[c.Id] = c;
            if (string.IsNullOrWhiteSpace(c.Name)) errors.Add($"Character {c.Id} has no name.");
            if (c.FloorIndex is < 0 or > 5) errors.Add($"Character {c.Id} has invalid FloorIndex.");
            ValidatePosition(c.Position, $"Character {c.Id}.Position", errors);
            if (c.Level < 1 || c.Experience < 0) errors.Add($"Character {c.Id} has invalid progression values.");
            if (!float.IsFinite(c.MaxHealth) || !float.IsFinite(c.Health) || c.MaxHealth <= 0 || c.Health < 0 || c.Health > c.MaxHealth) errors.Add($"Character {c.Id} has invalid health.");
            if (c.Attributes is null || c.TalentIds is null || c.AbilityIds is null) errors.Add($"Character {c.Id} has null collections.");
        }
        if (record.ActiveCharacterId is not null)
        {
            if (!characters.TryGetValue(record.ActiveCharacterId, out var activeCharacter))
                errors.Add("ActiveCharacterId does not refer to a character in this world.");
            else if (!activeCharacter.IsAlive)
                errors.Add("ActiveCharacterId refers to a dead character.");
        }

        var entities = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in record.Entities)
        {
            if (e is null) { errors.Add("Entities contains null."); continue; }
            AddPersistentId(e.Id, "Entity.Id");
            if (PersistentIds.IsValid(e.Id)) entities.Add(e.Id);
            if (string.IsNullOrWhiteSpace(e.Kind)) errors.Add($"Entity {e.Id} has no Kind.");
            if (e.FloorIndex is < 0 or > 5) errors.Add($"Entity {e.Id} has invalid FloorIndex.");
            ValidatePosition(e.Position, $"Entity {e.Id}.Position", errors);
            if (e.Health < 0 || e.Durability < 0) errors.Add($"Entity {e.Id} has negative health/durability.");
            if (e.Data is null) errors.Add($"Entity {e.Id} has null Data.");
        }

        var graves = new Dictionary<string, GraveRecord>(StringComparer.Ordinal);
        var activeGraveByCharacter = new HashSet<string>(StringComparer.Ordinal);
        var deathEvents = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in record.Graves)
        {
            if (g is null) { errors.Add("Graves contains null."); continue; }
            AddPersistentId(g.Id, "Grave.Id");
            if (PersistentIds.IsValid(g.Id)) graves[g.Id] = g;
            RequireId(g.DeathEventId, $"Grave {g.Id}.DeathEventId", errors);
            if (PersistentIds.IsValid(g.DeathEventId) && !deathEvents.Add(g.DeathEventId)) errors.Add($"Duplicate death event ID '{g.DeathEventId}'.");
            if (!characters.ContainsKey(g.CharacterId)) errors.Add($"Grave {g.Id} refers to missing CharacterId '{g.CharacterId}'.");
            else if (!characters[g.CharacterId].IsAlive && !g.IsConsumed && !activeGraveByCharacter.Add(g.CharacterId))
                errors.Add($"Character '{g.CharacterId}' has more than one active grave.");
            if (g.FloorIndex is < 0 or > 5) errors.Add($"Grave {g.Id} has invalid FloorIndex.");
            ValidatePosition(g.Position, $"Grave {g.Id}.Position", errors);
        }
        foreach (var c in record.Characters)
            if (c is not null && !c.IsAlive && !activeGraveByCharacter.Contains(c.Id))
                errors.Add($"Dead character '{c.Id}' has no active grave; preserve the legacy record before saving.");

        var items = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in record.Items)
        {
            if (item is null) { errors.Add("Items contains null."); continue; }
            RequireId(item.Id, "Item.Id", errors);
            if (PersistentIds.IsValid(item.Id) && !items.Add(item.Id)) errors.Add($"Duplicate item instance ID '{item.Id}'.");
            if (string.IsNullOrWhiteSpace(item.DefinitionId)) errors.Add($"Item {item.Id} has no DefinitionId.");
            if (item.StackCount < 1) errors.Add($"Item {item.Id} has invalid StackCount.");
            if (!Enum.IsDefined(item.LocationKind)) errors.Add($"Item {item.Id} has unknown LocationKind.");
            switch (item.LocationKind)
            {
                case ItemLocationKind.CharacterInventory:
                case ItemLocationKind.Equipment:
                    if (item.OwnerId is null || !characters.ContainsKey(item.OwnerId)) errors.Add($"Item {item.Id} has missing character owner.");
                    break;
                case ItemLocationKind.GraveCache:
                    if (item.OwnerId is null || !graves.ContainsKey(item.OwnerId)) errors.Add($"Item {item.Id} has missing grave owner.");
                    break;
                case ItemLocationKind.Storage:
                    if (item.OwnerId is null || !entities.Contains(item.OwnerId)) errors.Add($"Item {item.Id} has missing storage entity owner.");
                    break;
                case ItemLocationKind.FloorGround:
                case ItemLocationKind.WorldReward:
                    if (item.FloorIndex is < 0 or > 5) errors.Add($"Item {item.Id} has invalid FloorIndex.");
                    ValidatePosition(item.Position, $"Item {item.Id}.Position", errors);
                    break;
                case ItemLocationKind.Consumed:
                    if (item.OwnerId is not null) errors.Add($"Consumed item {item.Id} cannot have an owner.");
                    break;
            }
            if (item.LocationKind == ItemLocationKind.GraveCache && item.OwnerId is not null && graves.TryGetValue(item.OwnerId, out var grave) && (grave.IsRecovered || grave.IsConsumed))
                errors.Add($"Item {item.Id} remains owned by a recovered/consumed grave.");
            if (item.Affixes is null) errors.Add($"Item {item.Id} has null Affixes.");
        }

        var floorIndexes = new HashSet<int>();
        var floorIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in record.Floors)
        {
            if (f is null) { errors.Add("Floors contains null."); continue; }
            AddPersistentId(f.Id, "Floor.Id");
            if (!floorIds.Add(f.Id)) errors.Add($"Duplicate Floor.Id '{f.Id}'.");
            if (f.FloorIndex is < 0 or > 5) errors.Add($"Floor {f.Id} has invalid FloorIndex.");
            if (!floorIndexes.Add(f.FloorIndex)) errors.Add($"Duplicate floor index {f.FloorIndex}.");
            if (f.GenerationIndex < 0 || f.ObjectiveProgress < 0) errors.Add($"Floor {f.Id} has negative generation/objective state.");
            if (f.SpatialAnchorIds is null) errors.Add($"Floor {f.Id} has null SpatialAnchorIds.");
            else foreach (var anchor in f.SpatialAnchorIds) RequireId(anchor, $"Floor {f.Id}.SpatialAnchorId", errors);
        }

        var anchorIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var anchor in record.SpatialAnchors)
        {
            if (anchor is null) { errors.Add("SpatialAnchors contains null."); continue; }
            AddPersistentId(anchor.Id, "SpatialAnchor.Id");
            if (!anchorIds.Add(anchor.Id)) errors.Add($"Duplicate spatial anchor ID '{anchor.Id}'.");
            if (string.IsNullOrWhiteSpace(anchor.AnchorKind)) errors.Add($"Spatial anchor {anchor.Id} has no AnchorKind.");
            if (anchor.FloorIndex is < 0 or > 5) errors.Add($"Spatial anchor {anchor.Id} has invalid FloorIndex.");
            RequireId(anchor.EntityId, $"SpatialAnchor {anchor.Id}.EntityId", errors);
            if (!entities.Contains(anchor.EntityId) && !graves.ContainsKey(anchor.EntityId))
                errors.Add($"Spatial anchor {anchor.Id} refers to missing entity/grave '{anchor.EntityId}'.");
            ValidatePosition(anchor.Position, $"SpatialAnchor {anchor.Id}.Position", errors);
        }
        foreach (var grave in record.Graves)
            if (grave is not null && grave.AnchorId is not null && !anchorIds.Contains(grave.AnchorId))
                errors.Add($"Grave {grave.Id} refers to missing spatial anchor '{grave.AnchorId}'.");
        foreach (var floor in record.Floors)
            if (floor is not null && floor.SpatialAnchorIds is not null)
                foreach (var anchorId in floor.SpatialAnchorIds)
                    if (!anchorIds.Contains(anchorId)) errors.Add($"Floor {floor.Id} refers to missing spatial anchor '{anchorId}'.");

        foreach (var entry in record.Chronicle)
        {
            if (entry is null) { errors.Add("Chronicle contains null."); continue; }
            AddPersistentId(entry.Id, "Chronicle.Id");
            if (string.IsNullOrWhiteSpace(entry.EventType) || string.IsNullOrWhiteSpace(entry.Summary)) errors.Add($"Chronicle entry {entry.Id} needs EventType and Summary.");
            if (entry.FloorIndex is < 0 or > 5) errors.Add($"Chronicle entry {entry.Id} has invalid FloorIndex.");
        }
        if (record.RuntimeState is null) errors.Add("RuntimeState cannot be null.");
        return errors;
    }

    public static void ThrowIfInvalid(WorldRecord record)
    {
        var errors = Validate(record);
        if (errors.Count != 0) throw new InvalidWorldRecordException(errors);
    }

    private static void RequireId(string? id, string label, List<string> errors)
    {
        if (!PersistentIds.IsValid(id)) errors.Add($"{label} must be a 32-character GUID in N format.");
    }

    private static void ValidatePosition(WorldPosition? position, string label, List<string> errors)
    {
        if (position is null || !float.IsFinite(position.X) || !float.IsFinite(position.Y)) errors.Add($"{label} must contain finite coordinates.");
    }
}

public sealed class InvalidWorldRecordException : Exception
{
    public IReadOnlyList<string> Errors { get; }
    public InvalidWorldRecordException(IReadOnlyList<string> errors) : base("World record validation failed: " + string.Join("; ", errors)) => Errors = errors;
}
