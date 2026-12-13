using AbyssalLegacy.Application;
using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AbyssalLegacy.Persistence;

/// <summary>Lossless adapter between Main's Variant dictionary snapshot and the validated durable schema.</summary>
public static class MainSnapshotAdapter
{
    private const string RuntimePrefix = "main.";
    private const string MarkerDataPrefix = "main.marker.";
    private const string GraveDataPrefix = "main.grave.";
    private const string CharacterDataPrefix = "main.character.";
    private const string ItemDataPrefix = "main.item.";
    private const string BaseDataPrefix = "main.base.";
    private const string FallenCharacterKey = RuntimePrefix + "fallen_character_id";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static WorldRecord FromMainSnapshot(Godot.Collections.Dictionary snapshot, string? existingWorldId = null, long revision = 0)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!TryValue(snapshot, "world_seed", out var seedVariant) || seedVariant.VariantType != Variant.Type.Int)
            throw new InvalidWorldRecordException(new[] { "Main snapshot is missing required key 'world_seed'." });
        long seed = seedVariant.AsInt64();
        int floor = GetInt(snapshot, "floor", 0);
        var incomingWorldId = GetString(snapshot, "world_id", string.Empty);
        var worldId = PersistentIds.IsValid(incomingWorldId)
            ? incomingWorldId
            : existingWorldId is not null && PersistentIds.IsValid(existingWorldId)
            ? existingWorldId
            : GetString(snapshot, "world_id", StableId("world", seed.ToString(CultureInfo.InvariantCulture)));
        var record = new WorldRecord { WorldId = worldId, Revision = revision, Seed = seed, CurrentFloor = floor, SavedUtc = DateTimeOffset.UtcNow };
        record.RuntimeState[RuntimePrefix + "weapon_rolls"] = JsonSerializer.Serialize(StringMap(snapshot, "weapon_rolls"), JsonOptions);
        record.RuntimeState[RuntimePrefix + "gear_rolls"] = JsonSerializer.Serialize(StringMap(snapshot, "gear_rolls"), JsonOptions);
        var externalCharIds = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var d in DictArray(snapshot, "characters"))
        {
            var sourceId = GetString(d, "id", string.Empty);
            if (string.IsNullOrWhiteSpace(sourceId)) throw new InvalidWorldRecordException(new[] { "Character has an empty source ID." });
            var id = StableId("character", sourceId);
            externalCharIds[sourceId] = id;
            var c = new CharacterRecord
            {
                Id = id, Name = GetString(d, "name", "Wanderer"), IsAlive = GetBool(d, "alive", true),
                FloorIndex = ClampFloor(GetInt(d, "floor", floor)), Position = Position(GetVector(d, "position", Vector2.Zero)),
                Health = GetFloat(d, "hp", 0), MaxHealth = GetFloat(d, "max_hp", 1),
                Level = Math.Max(1, GetInt(d, "level", 1)), Experience = Math.Max(0, GetInt(d, "xp", 0)),
                Attributes = new(StringComparer.Ordinal)
                {
                    ["strength"] = GetInt(d, "strength", HeroStats.StartingAttribute),
                    ["vitality"] = GetInt(d, "vitality", HeroStats.StartingAttribute),
                    ["dexterity"] = GetInt(d, "dexterity", HeroStats.StartingAttribute),
                    ["energy"] = GetInt(d, "energy", HeroStats.StartingAttribute),
                    ["coins"] = Math.Max(0, GetInt(d, "coins", 0)),
                    ["damage"] = GetInt(d, "damage", 0), ["xp_next"] = GetInt(d, "xp_next", 0),
                },
            };
            c.Attributes["attribute_points"] = GetInt(d, "attribute_points", (c.Level - 1) * HeroStats.PointsPerLevel);
            var talent = GetString(d, "talent", string.Empty);
            if (talent.Length > 0) c.TalentIds.Add(talent);
            record.Characters.Add(c);
            record.RuntimeState[SourceKey("character", id)] = sourceId;
            record.RuntimeState[CharacterDataPrefix + id + ".talent"] = talent;
            record.RuntimeState[CharacterDataPrefix + id + ".equipment"] = JsonSerializer.Serialize(StringMap(d, "equipment"), JsonOptions);
            record.RuntimeState[CharacterDataPrefix + id + ".inventory_slots"] = JsonSerializer.Serialize(StringMap(d, "inventory_slots"), JsonOptions);
            record.RuntimeState[CharacterDataPrefix + id + ".mana"] =
                GetFloat(d, "mana", HeroStats.Mana(c.Attributes["energy"])).ToString("R", CultureInfo.InvariantCulture);
            record.RuntimeState[CharacterDataPrefix + id + ".base_max_hp"] =
                GetFloat(d, "base_max_hp", GetFloat(d, "max_hp", c.MaxHealth)).ToString("R", CultureInfo.InvariantCulture);
            var inventory = StringArray(d, "inventory");
            for (int i = 0; i < inventory.Count; i++)
            {
                var itemId = StableId("inventory-item", id + "|" + i.ToString(CultureInfo.InvariantCulture) + "|" + inventory[i]);
                record.Items.Add(new ItemRecord { Id = itemId, DefinitionId = DefinitionFor(inventory[i]), DisplayName = inventory[i], LocationKind = ItemLocationKind.CharacterInventory, OwnerId = id });
                record.RuntimeState[ItemDataPrefix + itemId + ".index"] = i.ToString(CultureInfo.InvariantCulture);
            }
        }
        if (record.Characters.Count == 0) throw new InvalidWorldRecordException(new[] { "Main snapshot has no characters." });
        var sourceActiveId = GetString(snapshot, "active_character_id", string.Empty);
        if (externalCharIds.TryGetValue(sourceActiveId, out var activeId))
        {
            var activeCharacter = record.Characters.First(c => c.Id == activeId);
            if (activeCharacter.IsAlive)
                record.ActiveCharacterId = activeId;
            else
                record.RuntimeState[FallenCharacterKey] = sourceActiveId;
        }
        else
        {
            record.ActiveCharacterId = null;
            record.RuntimeState[FallenCharacterKey] = string.Empty;
        }

        var gravesBySource = new Dictionary<string, GraveRecord>(StringComparer.Ordinal);
        foreach (var d in DictArray(snapshot, "graves"))
        {
            var sourceId = GetString(d, "id", string.Empty);
            var sourceCharacterId = GetString(d, "character_id", string.Empty);
            if (!externalCharIds.TryGetValue(sourceCharacterId, out var deadCharacterId))
                throw new InvalidWorldRecordException(new[] { $"Grave '{sourceId}' refers to missing character '{sourceCharacterId}'." });
            var graveId = StableId("grave", sourceId);
            var grave = new GraveRecord
            {
                Id = graveId, CharacterId = deadCharacterId, DeathEventId = StableId("death-event", sourceId),
                FloorIndex = ClampFloor(GetInt(d, "floor", floor)), Position = Position(GetVector(d, "position", Vector2.Zero)),
                DeathUtc = DateTimeOffset.UnixEpoch, DeathCause = GetString(d, "cause", "Unknown danger"), IsRecovered = GetBool(d, "recovered", false),
                IsConsumed = GetBool(d, "consumed", false),
            };
            record.Graves.Add(grave); gravesBySource[sourceId] = grave;
            var name = GetString(d, "name", record.Characters.First(c => c.Id == deadCharacterId).Name);
            var loot = StringArray(d, "loot");
            record.RuntimeState[SourceKey("grave", graveId)] = sourceId;
            record.RuntimeState[GraveDataPrefix + graveId + ".name"] = name;
            record.RuntimeState[GraveDataPrefix + graveId + ".loot"] = JsonSerializer.Serialize(loot, JsonOptions);
            record.RuntimeState[GraveDataPrefix + graveId + ".loot_transferred"] = GetBool(d, "loot_transferred", grave.IsRecovered || grave.IsConsumed).ToString();
            if (!grave.IsRecovered && !grave.IsConsumed && !RuntimeBool(record, "grave." + graveId + ".loot_transferred"))
            {
                for (int i = 0; i < loot.Count; i++)
                {
                    var itemId = StableId("grave-item", graveId + "|" + i.ToString(CultureInfo.InvariantCulture) + "|" + loot[i]);
                    record.Items.Add(new ItemRecord { Id = itemId, DefinitionId = DefinitionFor(loot[i]), DisplayName = loot[i], LocationKind = ItemLocationKind.GraveCache, OwnerId = graveId });
                    record.RuntimeState[ItemDataPrefix + itemId + ".index"] = i.ToString(CultureInfo.InvariantCulture);
                }
            }
        }

        foreach (var d in DictArray(snapshot, "bases"))
        {
            var sourceId = GetString(d, "id", string.Empty);
            if (string.IsNullOrWhiteSpace(sourceId)) throw new InvalidWorldRecordException(new[] { "Base has an empty source ID." });
            var id = StableId("base", sourceId);
            var baseFloor = ClampFloor(GetInt(d, "floor", floor));
            var position = GetVector(d, "position", Vector2.Zero);
            var entity = new WorldEntityRecord
            {
                Id = id, Kind = "main_base", DefinitionId = "base.waycamp", Name = GetString(d, "name", "Wayfarer's Camp"),
                FloorIndex = baseFloor, Position = Position(position), IsAlive = !GetBool(d, "destroyed", false),
                Durability = GetInt(d, "integrity", 100),
                Data = new(StringComparer.Ordinal)
                {
                    ["source_id"] = sourceId,
                    ["room_id"] = GetInt(d, "room_id", -1).ToString(CultureInfo.InvariantCulture),
                    ["worker"] = GetString(d, "worker", ""),
                    ["trade"] = GetString(d, "trade", "Timber"),
                    ["work_seconds"] = GetFloat(d, "work_seconds", 0).ToString("R", CultureInfo.InvariantCulture),
                    ["stock"] = GetInt(d, "stock", 0).ToString(CultureInfo.InvariantCulture),
                    ["destroyed"] = GetBool(d, "destroyed", false).ToString(),
                    ["buildings"] = JsonSerializer.Serialize(StringArray(d, "buildings"), JsonOptions),
                    ["storage"] = JsonSerializer.Serialize(StringArray(d, "storage"), JsonOptions),
                    ["residents"] = JsonSerializer.Serialize(StringArray(d, "residents"), JsonOptions),
                },
            };
            record.Entities.Add(entity);
            record.RuntimeState[SourceKey("base", id)] = sourceId;
            record.RuntimeState[BaseDataPrefix + id + ".integrity"] = GetInt(d, "integrity", 100).ToString(CultureInfo.InvariantCulture);
        }

        foreach (var d in DictArray(snapshot, "persistent_markers"))
        {
            var sourceId = GetString(d, "id", string.Empty);
            if (string.IsNullOrWhiteSpace(sourceId)) throw new InvalidWorldRecordException(new[] { "Persistent marker has an empty source ID." });
            var id = StableId("marker", sourceId);
            var markerFloor = ClampFloor(GetInt(d, "floor", floor));
            var position = GetVector(d, "position", Vector2.Zero);
            var kind = GetString(d, "kind", "unknown");
            var entity = new WorldEntityRecord
            {
                Id = id, Kind = "main_marker", DefinitionId = "marker." + kind, Name = GetString(d, "name", string.Empty),
                FloorIndex = markerFloor, Position = Position(position), IsAlive = !GetBool(d, "used", false),
                Data = new(StringComparer.Ordinal)
                {
                    ["kind"] = kind, ["detail"] = GetString(d, "detail", string.Empty), ["icon"] = GetString(d, "icon", string.Empty),
                    ["used"] = GetBool(d, "used", false).ToString(), ["source_id"] = sourceId,
                    ["amount"] = Math.Max(0, GetInt(d, "amount", 0)).ToString(CultureInfo.InvariantCulture),
                },
            };
            record.Entities.Add(entity);
            record.RuntimeState[SourceKey("marker", id)] = sourceId;
            var anchorId = StableId("anchor", sourceId);
            entity.Data["anchor_id"] = anchorId;
            record.SpatialAnchors.Add(new SpatialAnchorRecord { Id = anchorId, FloorIndex = markerFloor, AnchorKind = kind, EntityId = id, Position = Position(position), Label = entity.Name });
            GetFloor(record, markerFloor).SpatialAnchorIds.Add(anchorId);
            if (gravesBySource.TryGetValue(sourceId, out var grave)) grave.AnchorId = anchorId;
        }

        // Main keeps graves separately from its persistent-marker collection. Recreate the durable
        // interaction projection when it was absent from that collection.
        foreach (var pair in gravesBySource)
        {
            var sourceId = pair.Key;
            var grave = pair.Value;
            var markerId = StableId("marker", sourceId);
            if (record.RuntimeState.ContainsKey(SourceKey("marker", markerId))) continue;
            var character = record.Characters.First(c => c.Id == grave.CharacterId);
            var name = RuntimeGet(record, GraveDataPrefix + grave.Id + ".name", character.Name);
            var anchorId = StableId("anchor", sourceId);
            record.SpatialAnchors.Add(new SpatialAnchorRecord { Id = anchorId, FloorIndex = grave.FloorIndex, AnchorKind = "grave", EntityId = grave.Id, Position = grave.Position, Label = name + "'s Grave" });
            GetFloor(record, grave.FloorIndex).SpatialAnchorIds.Add(anchorId);
            grave.AnchorId = anchorId;
        }

        if (TryValue(snapshot, "floors", out var floorsValue) && floorsValue.VariantType == Variant.Type.Dictionary)
        {
            var floors = floorsValue.AsGodotDictionary();
            foreach (Variant key in floors.Keys)
            {
                if (!int.TryParse(key.AsString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) || index is < 0 or > 5) continue;
                var p = floors[key].AsGodotDictionary();
                var f = GetFloor(record, index);
                f.ObjectiveProgress = Math.Max(0, GetInt(p, "objective", 0));
                f.IsStable = GetBool(p, "stable", false);
                f.GenerationIndex = Math.Max(0, GetInt(p, "generation", 0));
                int seedScheme = Math.Clamp(GetInt(p, "seed_scheme", 1), 1, 2);
                f.GenerationSeed = FloorGenerationSeed.Resolve((int)record.Seed, index, f.GenerationIndex, seedScheme);
                f.ObjectiveId = index switch { 1 => "rooms", 2 => "goblin_den", 3 => "fungus", 4 => "altars", 5 => "guardian", _ => "entrance" };
                var altars = IntArray(p, "altars");
                f.StateJson = JsonSerializer.Serialize(new
                {
                    bossDefeated = GetBool(p, "boss_defeated", false),
                    cleansedAltars = altars,
                    seedScheme,
                    generationScheme = Math.Clamp(GetInt(p, "generation_scheme", 1), 1, DungeonWorld.ExpandedGenerationScheme),
                    populationVisit = Math.Max(0, GetInt(p, "population_visit", 0)),
                    ecologyScheme = Math.Clamp(GetInt(p, "ecology_scheme", 0), 0, 1),
                }, JsonOptions);
                var explored = Vector2IArray(p, "explored").SelectMany(cell => new[] { cell.X, cell.Y }).ToArray();
                record.RuntimeState[$"main.floor.{index}.explored"] = JsonSerializer.Serialize(explored, JsonOptions);
            }
        }
        // The durable schema includes undiscovered floors. Their first visit can use the new generator.
        for (int i = 0; i <= 5; i++)
        {
            var undiscovered = GetFloor(record, i);
            if (undiscovered.StateJson is not null) continue;
            undiscovered.StateJson = JsonSerializer.Serialize(new
            {
                seedScheme = 2,
                generationScheme = i == 0 ? 4 : DungeonWorld.ExpandedGenerationScheme,
                ecologyScheme = 1,
            }, JsonOptions);
            undiscovered.GenerationSeed = FloorGenerationSeed.Resolve((int)record.Seed, i, undiscovered.GenerationIndex, 2);
        }

        var history = StringArray(snapshot, "history");
        for (int i = 0; i < history.Count; i++)
        {
            var entryId = StableId("chronicle", i.ToString(CultureInfo.InvariantCulture) + "|" + history[i]);
            record.Chronicle.Add(new ChronicleRecord { Id = entryId, EventType = "main.history", Summary = history[i], FloorIndex = 0, OccurredUtc = DateTimeOffset.UnixEpoch.AddTicks(i + 1) });
            record.RuntimeState[RuntimePrefix + "chronicle_index." + entryId] = i.ToString(CultureInfo.InvariantCulture);
        }
        record.RuntimeState[RuntimePrefix + "highest_floor"] = ClampFloor(GetInt(snapshot, "highest_floor", Math.Max(1, floor))).ToString(CultureInfo.InvariantCulture);
        record.RuntimeState[RuntimePrefix + "potion_count"] = Math.Max(0, GetInt(snapshot, "potion_count", 3)).ToString(CultureInfo.InvariantCulture);
        record.RuntimeState[RuntimePrefix + "portal_network_active"] = GetBool(snapshot, "portal_network_active", false).ToString();
        record.RuntimeState[RuntimePrefix + "completion_recorded"] = GetBool(snapshot, "completion_recorded", false).ToString();
        record.RuntimeState[RuntimePrefix + "cleric_recruited"] = GetBool(snapshot, "cleric_recruited", false).ToString();
        record.RuntimeState[RuntimePrefix + "resurrection_rite_known"] = GetBool(snapshot, "resurrection_rite_known", false).ToString();
        record.RuntimeState[RuntimePrefix + "raid_countdown"] = GetFloat(snapshot, "raid_countdown", -1f).ToString("R", CultureInfo.InvariantCulture);
        record.RuntimeState[RuntimePrefix + "raid_warning_sent"] = GetBool(snapshot, "raid_warning_sent", false).ToString();
        record.RuntimeState[RuntimePrefix + "raid_active"] = GetBool(snapshot, "raid_active", false).ToString();
        record.RuntimeState[RuntimePrefix + "raid_wave_index"] = Math.Max(0, GetInt(snapshot, "raid_wave_index", 0)).ToString(CultureInfo.InvariantCulture);
        record.RuntimeState[RuntimePrefix + "raid_enemy_ids"] = JsonSerializer.Serialize(StringArray(snapshot, "raid_enemy_ids"), JsonOptions);
        record.RuntimeState[RuntimePrefix + "monster_effort"] = GetString(snapshot, "monster_effort", "{}");
        record.RuntimeState[RuntimePrefix + "dead_enemy_ids"] = JsonSerializer.Serialize(StringArray(snapshot, "dead_enemy_ids"), JsonOptions);
        record.RuntimeState[RuntimePrefix + "collected_item_ids"] = JsonSerializer.Serialize(StringArray(snapshot, "collected_item_ids"), JsonOptions);
        var playerPosition = GetVector(snapshot, "player_position", Vector2.Zero);
        record.RuntimeState[RuntimePrefix + "player_x"] = playerPosition.X.ToString("R", CultureInfo.InvariantCulture);
        record.RuntimeState[RuntimePrefix + "player_y"] = playerPosition.Y.ToString("R", CultureInfo.InvariantCulture);
        record.RuntimeState[RuntimePrefix + "overworld_state"] = GetString(snapshot, "overworld_state", "");
        record.RuntimeState[RuntimePrefix + "overworld_seconds"] = GetFloat(snapshot, "overworld_seconds", 0f).ToString("R", CultureInfo.InvariantCulture);
        record.RuntimeState[RuntimePrefix + "schema_version"] = GetInt(snapshot, "schema_version", 1).ToString(CultureInfo.InvariantCulture);
        WorldRecordValidator.ThrowIfInvalid(record);
        return record;
    }

    public static Godot.Collections.Dictionary ToMainSnapshot(WorldRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        WorldRecordMigrator.Migrate(record);
        WorldRecordValidator.ThrowIfInvalid(record);
        var result = new Godot.Collections.Dictionary
        {
            ["schema_version"] = 1, ["world_id"] = record.WorldId, ["world_seed"] = unchecked((int)record.Seed),
            ["floor"] = record.CurrentFloor, ["highest_floor"] = RuntimeInt(record, "highest_floor", Math.Max(1, record.CurrentFloor)),
            ["active_character_id"] = record.ActiveCharacterId is not null
                ? SourceId(record, "character", record.ActiveCharacterId, record.ActiveCharacterId)
                : RuntimeGet(record, FallenCharacterKey, string.Empty),
            ["potion_count"] = RuntimeInt(record, "potion_count", 3), ["portal_network_active"] = RuntimeBool(record, "portal_network_active"),
            ["completion_recorded"] = RuntimeBool(record, "completion_recorded"),
            ["cleric_recruited"] = RuntimeBool(record, "cleric_recruited"),
            ["resurrection_rite_known"] = RuntimeBool(record, "resurrection_rite_known"),
            ["raid_countdown"] = RuntimeFloat(record, "raid_countdown", -1f),
            ["raid_warning_sent"] = RuntimeBool(record, "raid_warning_sent"),
            ["raid_active"] = RuntimeBool(record, "raid_active"),
            ["raid_wave_index"] = RuntimeInt(record, "raid_wave_index", 0),
            ["raid_enemy_ids"] = VariantArray(DeserializeStrings(RuntimeGet(record, "raid_enemy_ids", "[]")).Select(x => (Variant)x)),
            ["player_position"] = new Vector2(RuntimeFloat(record, "player_x"), RuntimeFloat(record, "player_y")),
            ["overworld_state"] = RuntimeGet(record, "overworld_state", ""),
            ["overworld_seconds"] = RuntimeFloat(record, "overworld_seconds", 0f),
        };
        var characters = new Godot.Collections.Array<Variant>();
        foreach (var c in record.Characters)
        {
            var equipment = new Godot.Collections.Dictionary();
            foreach (var pair in DeserializeStringMap(RuntimeGet(record, CharacterDataPrefix + c.Id + ".equipment", "{}"))) equipment[pair.Key] = pair.Value;
            var inventorySlots = new Godot.Collections.Dictionary();
            foreach (var pair in DeserializeStringMap(RuntimeGet(record, CharacterDataPrefix + c.Id + ".inventory_slots", "{}"))) inventorySlots[pair.Key] = pair.Value;
            var items = record.Items.Where(item => item.OwnerId == c.Id && item.LocationKind is ItemLocationKind.CharacterInventory or ItemLocationKind.Equipment)
                .OrderBy(item => RuntimeInt(record, "item.index." + item.Id, int.MaxValue)).Select(item => (Variant)item.DisplayName);
            characters.Add(new Godot.Collections.Dictionary
            {
                ["id"] = SourceId(record, "character", c.Id, c.Id), ["name"] = c.Name, ["alive"] = c.IsAlive,
                ["floor"] = c.FloorIndex, ["position"] = ToVector(c.Position), ["hp"] = c.Health, ["max_hp"] = c.MaxHealth,
                ["base_max_hp"] = RuntimeFloat(record, CharacterDataPrefix + c.Id + ".base_max_hp", c.MaxHealth),
                ["strength"] = c.Attributes.GetValueOrDefault("strength", HeroStats.StartingAttribute),
                ["vitality"] = c.Attributes.GetValueOrDefault("vitality", HeroStats.StartingAttribute),
                ["dexterity"] = c.Attributes.GetValueOrDefault("dexterity", HeroStats.StartingAttribute),
                ["energy"] = c.Attributes.GetValueOrDefault("energy", HeroStats.StartingAttribute),
                ["coins"] = c.Attributes.GetValueOrDefault("coins"),
                ["attribute_points"] = c.Attributes.GetValueOrDefault("attribute_points", (c.Level - 1) * HeroStats.PointsPerLevel),
                ["mana"] = RuntimeFloat(record, CharacterDataPrefix + c.Id + ".mana",
                    HeroStats.Mana(c.Attributes.GetValueOrDefault("energy", HeroStats.StartingAttribute))),
                ["damage"] = c.Attributes.GetValueOrDefault("damage"), ["level"] = c.Level, ["xp"] = c.Experience,
                ["xp_next"] = c.Attributes.GetValueOrDefault("xp_next"),
                ["talent"] = RuntimeGet(record, CharacterDataPrefix + c.Id + ".talent", c.TalentIds.FirstOrDefault() ?? string.Empty),
                ["inventory"] = VariantArray(items), ["equipment"] = equipment, ["inventory_slots"] = inventorySlots,
            });
        }
        result["characters"] = characters;
        var weaponRolls = new Godot.Collections.Dictionary();
        foreach (var (id, json) in DeserializeStringMap(RuntimeGet(record, "weapon_rolls", "{}"))) weaponRolls[id] = json;
        result["weapon_rolls"] = weaponRolls;
        var gearRolls = new Godot.Collections.Dictionary();
        foreach (var (id, json) in DeserializeStringMap(RuntimeGet(record, "gear_rolls", "{}"))) gearRolls[id] = json;
        result["gear_rolls"] = gearRolls;

        var graves = new Godot.Collections.Array<Variant>();
        foreach (var g in record.Graves)
        {
            var dead = record.Characters.FirstOrDefault(c => c.Id == g.CharacterId);
            var storedLoot = RuntimeGet(record, GraveDataPrefix + g.Id + ".loot", "[]");
            var lootNames = DeserializeStrings(storedLoot);
            if (!g.IsRecovered && lootNames.Count == 0)
                lootNames = record.Items.Where(i => i.LocationKind == ItemLocationKind.GraveCache && i.OwnerId == g.Id)
                    .OrderBy(i => RuntimeInt(record, "item.index." + i.Id, int.MaxValue)).Select(i => i.DisplayName).ToList();
            graves.Add(new Godot.Collections.Dictionary
            {
                ["id"] = SourceId(record, "grave", g.Id, g.Id), ["character_id"] = SourceId(record, "character", g.CharacterId, g.CharacterId),
                ["name"] = RuntimeGet(record, GraveDataPrefix + g.Id + ".name", dead?.Name ?? "Unknown Wanderer"),
                ["floor"] = g.FloorIndex, ["position"] = ToVector(g.Position), ["cause"] = g.DeathCause,
                ["recovered"] = g.IsRecovered, ["loot"] = VariantArray(lootNames.Select(x => (Variant)x)),
                ["consumed"] = g.IsConsumed,
                ["loot_transferred"] = RuntimeBool(record, "grave." + g.Id + ".loot_transferred", g.IsRecovered || g.IsConsumed),
            });
        }
        result["graves"] = graves;
        result["history"] = VariantArray(record.Chronicle.OrderBy(e => RuntimeInt(record, "chronicle_index." + e.Id, int.MaxValue)).Select(e => (Variant)e.Summary));

        var floorProgress = new Godot.Collections.Dictionary();
        foreach (var f in record.Floors.OrderBy(f => f.FloorIndex))
        {
            bool bossDefeated = false;
            int seedScheme = f.FloorIndex > record.CurrentFloor && string.IsNullOrWhiteSpace(f.StateJson) ? 2 : 1;
            int generationScheme = 1;
            int populationVisit = 0;
            // Earlier saves materialized empty records for unexplored floors.
            int ecologyScheme = f.FloorIndex != record.CurrentFloor && f.ObjectiveId is null
                && f.GenerationIndex == 0 && f.ObjectiveProgress == 0 && !f.IsStable ? 1 : 0;
            var cleansed = new List<int>();
            if (!string.IsNullOrWhiteSpace(f.StateJson))
            {
                try
                {
                    using var state = JsonDocument.Parse(f.StateJson);
                    if (state.RootElement.TryGetProperty("seedScheme", out var seed) && seed.TryGetInt32(out int scheme))
                        seedScheme = Math.Clamp(scheme, 1, 2);
                    if (state.RootElement.TryGetProperty("generationScheme", out var gen) && gen.TryGetInt32(out int generation))
                        generationScheme = Math.Clamp(generation, 1, DungeonWorld.ExpandedGenerationScheme);
                    if (state.RootElement.TryGetProperty("ecologyScheme", out var habitat) && habitat.TryGetInt32(out int ecology))
                        ecologyScheme = Math.Clamp(ecology, 0, 1);
                    if (state.RootElement.TryGetProperty("populationVisit", out var population) && population.TryGetInt32(out int visit))
                        populationVisit = Math.Max(0, visit);
                    if (state.RootElement.TryGetProperty("bossDefeated", out var boss)) bossDefeated = boss.GetBoolean();
                    if (state.RootElement.TryGetProperty("cleansedAltars", out var altars) && altars.ValueKind == JsonValueKind.Array)
                        cleansed.AddRange(altars.EnumerateArray().Where(x => x.TryGetInt32(out _)).Select(x => x.GetInt32()));
                }
                catch (JsonException) { }
            }
            if (f.FloorIndex > 0 && f.FloorIndex != record.CurrentFloor && f.ObjectiveId is null
                && f.GenerationIndex == 0 && f.ObjectiveProgress == 0 && !f.IsStable)
                generationScheme = DungeonWorld.ExpandedGenerationScheme;
            floorProgress[f.FloorIndex.ToString(CultureInfo.InvariantCulture)] = new Godot.Collections.Dictionary
            {
                ["objective"] = f.ObjectiveProgress, ["stable"] = f.IsStable, ["generation"] = f.GenerationIndex,
                ["boss_defeated"] = bossDefeated, ["altars"] = VariantArray(cleansed.Select(x => (Variant)x)), ["seed_scheme"] = seedScheme,
                ["generation_scheme"] = generationScheme, ["population_visit"] = populationVisit, ["ecology_scheme"] = ecologyScheme,
            };
            var exploredCells = new Godot.Collections.Array<Vector2I>();
            try
            {
                var flat = JsonSerializer.Deserialize<int[]>(RuntimeGet(record, $"main.floor.{f.FloorIndex}.explored", "[]")) ?? Array.Empty<int>();
                for (int i = 0; i + 1 < flat.Length; i += 2) exploredCells.Add(new Vector2I(flat[i], flat[i + 1]));
            }
            catch (JsonException) { }
            floorProgress[f.FloorIndex.ToString(CultureInfo.InvariantCulture)].AsGodotDictionary()["explored"] = exploredCells;
        }
        result["floors"] = floorProgress;

        var markers = new Godot.Collections.Array<Variant>();
        foreach (var marker in record.Entities.Where(e => e.Kind == "main_marker"))
        {
            var sourceId = RuntimeGet(record, SourceKey("marker", marker.Id), marker.Data.GetValueOrDefault("source_id", marker.Id));
            markers.Add(new Godot.Collections.Dictionary
            {
                ["id"] = sourceId, ["floor"] = marker.FloorIndex, ["kind"] = marker.Data.GetValueOrDefault("kind", string.Empty),
                ["name"] = marker.Name, ["detail"] = marker.Data.GetValueOrDefault("detail", string.Empty),
                ["position"] = ToVector(marker.Position), ["icon"] = marker.Data.GetValueOrDefault("icon", string.Empty),
                ["used"] = RuntimeBoolString(marker.Data.GetValueOrDefault("used", "false")),
                ["amount"] = int.TryParse(marker.Data.GetValueOrDefault("amount", "0"), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out int amount) ? amount : 0,
            });
        }
        result["persistent_markers"] = markers;
        var bases = new Godot.Collections.Array<Variant>();
        foreach (var entity in record.Entities.Where(e => e.Kind == "main_base"))
        {
            bases.Add(new Godot.Collections.Dictionary
            {
                ["id"] = RuntimeGet(record, SourceKey("base", entity.Id), entity.Data.GetValueOrDefault("source_id", entity.Id)),
                ["name"] = entity.Name, ["floor"] = entity.FloorIndex, ["position"] = ToVector(entity.Position),
                ["integrity"] = RuntimeInt(record, "base." + entity.Id + ".integrity", entity.Durability),
                ["destroyed"] = RuntimeBoolString(entity.Data.GetValueOrDefault("destroyed", (!entity.IsAlive).ToString())),
                ["room_id"] = int.Parse(entity.Data.GetValueOrDefault("room_id", "-1"), CultureInfo.InvariantCulture),
                ["worker"] = entity.Data.GetValueOrDefault("worker", ""),
                ["trade"] = entity.Data.GetValueOrDefault("trade", "Timber"),
                ["work_seconds"] = float.Parse(entity.Data.GetValueOrDefault("work_seconds", "0"), CultureInfo.InvariantCulture),
                ["stock"] = int.Parse(entity.Data.GetValueOrDefault("stock", "0"), CultureInfo.InvariantCulture),
                ["buildings"] = VariantArray(DeserializeStrings(entity.Data.GetValueOrDefault("buildings", "[]")).Select(x => (Variant)x)),
                ["storage"] = VariantArray(DeserializeStrings(entity.Data.GetValueOrDefault("storage", "[]")).Select(x => (Variant)x)),
                ["residents"] = VariantArray(DeserializeStrings(entity.Data.GetValueOrDefault("residents", "[]")).Select(x => (Variant)x)),
            });
        }
        result["bases"] = bases;
        result["monster_effort"] = RuntimeGet(record, "monster_effort", "{}");
        result["dead_enemy_ids"] = VariantArray(DeserializeStrings(RuntimeGet(record, "dead_enemy_ids", "[]")).Select(x => (Variant)x));
        result["collected_item_ids"] = VariantArray(DeserializeStrings(RuntimeGet(record, "collected_item_ids", "[]")).Select(x => (Variant)x));
        return result;
    }

    public static string StableId(string domain, string sourceId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(domain + "\0" + sourceId));
        return Convert.ToHexString(hash.AsSpan(0, 16)).ToLowerInvariant();
    }

    private static string SourceKey(string kind, string id) => RuntimePrefix + "source." + kind + "." + id;
    private static FloorRecord GetFloor(WorldRecord record, int index)
    {
        var floor = record.Floors.FirstOrDefault(f => f.FloorIndex == index);
        if (floor is not null) return floor;
        floor = new FloorRecord { Id = StableId("floor", index.ToString(CultureInfo.InvariantCulture)), FloorIndex = index };
        record.Floors.Add(floor); return floor;
    }
    private static string DefinitionFor(string display) => "item." + StableId("item-definition", display)[..12];
    private static string SourceId(WorldRecord record, string kind, string? id, string fallback) => id is null ? fallback : RuntimeGet(record, "source." + kind + "." + id, fallback);
    private static string RuntimeGet(WorldRecord record, string key, string fallback) => record.RuntimeState.TryGetValue(key.StartsWith(RuntimePrefix, StringComparison.Ordinal) ? key : RuntimePrefix + key, out var value) ? value : fallback;
    private static int RuntimeInt(WorldRecord record, string key, int fallback) => int.TryParse(RuntimeGet(record, key, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) ? x : fallback;
    private static float RuntimeFloat(WorldRecord record, string key) => float.TryParse(RuntimeGet(record, key, "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : 0;
    private static float RuntimeFloat(WorldRecord record, string key, float fallback) => float.TryParse(RuntimeGet(record, key, fallback.ToString("R", CultureInfo.InvariantCulture)), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : fallback;
    private static bool RuntimeBool(WorldRecord record, string key) => RuntimeBoolString(RuntimeGet(record, key, "false"));
    private static bool RuntimeBool(WorldRecord record, string key, bool fallback) => RuntimeBoolString(RuntimeGet(record, key, fallback.ToString()));
    private static bool RuntimeBoolString(string value) => bool.TryParse(value, out var parsed) && parsed;
    private static int ClampFloor(int value) => Math.Clamp(value, 0, 5);
    private static WorldPosition Position(Vector2 v) => new() { X = v.X, Y = v.Y };
    private static Vector2 ToVector(WorldPosition p) => new(p.X, p.Y);
    private static Godot.Collections.Array<Variant> VariantArray(IEnumerable<Variant> values)
    { var a = new Godot.Collections.Array<Variant>(); foreach (var v in values) a.Add(v); return a; }
    private static List<Godot.Collections.Dictionary> DictArray(Godot.Collections.Dictionary d, string key)
    {
        if (!TryValue(d, key, out var v) || v.VariantType != Variant.Type.Array) return new();
        var result = new List<Godot.Collections.Dictionary>();
        foreach (Variant e in v.AsGodotArray()) if (e.VariantType == Variant.Type.Dictionary) result.Add(e.AsGodotDictionary());
        return result;
    }
    private static List<string> StringArray(Godot.Collections.Dictionary d, string key)
    {
        if (!TryValue(d, key, out var v) || v.VariantType != Variant.Type.Array) return new();
        return v.AsGodotArray().Where(x => x.VariantType == Variant.Type.String).Select(x => x.AsString()).ToList();
    }
    private static List<int> IntArray(Godot.Collections.Dictionary d, string key)
    {
        if (!TryValue(d, key, out var v) || v.VariantType != Variant.Type.Array) return new();
        return v.AsGodotArray().Where(x => x.VariantType == Variant.Type.Int).Select(x => x.AsInt32()).ToList();
    }
    private static List<Vector2I> Vector2IArray(Godot.Collections.Dictionary d, string key)
    {
        if (!TryValue(d, key, out var v) || v.VariantType != Variant.Type.Array) return new();
        return v.AsGodotArray().Where(x => x.VariantType == Variant.Type.Vector2I).Select(x => x.AsVector2I()).ToList();
    }
    private static List<string> DeserializeStrings(string json)
    { try { return JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new(); } catch (JsonException) { return new(); } }
    private static Dictionary<string, string> StringMap(Godot.Collections.Dictionary d, string key)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!TryValue(d, key, out var value) || value.VariantType != Variant.Type.Dictionary) return result;
        var dictionary = value.AsGodotDictionary();
        foreach (Variant k in dictionary.Keys)
            if (k.VariantType == Variant.Type.String && dictionary[k].VariantType == Variant.Type.String)
                result[k.AsString()] = dictionary[k].AsString();
        return result;
    }
    private static Dictionary<string, string> DeserializeStringMap(string json)
    { try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions) ?? new(StringComparer.Ordinal); } catch (JsonException) { return new(StringComparer.Ordinal); } }
    private static bool TryValue(Godot.Collections.Dictionary d, string key, out Variant value)
    { if (d.ContainsKey(key)) { value = d[key]; return true; } value = default; return false; }
    private static string GetString(Godot.Collections.Dictionary d, string key, string fallback) => TryValue(d, key, out var v) && v.VariantType == Variant.Type.String ? v.AsString() : fallback;
    private static int GetInt(Godot.Collections.Dictionary d, string key, int fallback) => TryValue(d, key, out var v) && v.VariantType is Variant.Type.Int or Variant.Type.Float ? v.AsInt32() : fallback;
    private static float GetFloat(Godot.Collections.Dictionary d, string key, float fallback) => TryValue(d, key, out var v) && v.VariantType is Variant.Type.Int or Variant.Type.Float ? v.AsSingle() : fallback;
    private static bool GetBool(Godot.Collections.Dictionary d, string key, bool fallback) => TryValue(d, key, out var v) && v.VariantType == Variant.Type.Bool ? v.AsBool() : fallback;
    private static Vector2 GetVector(Godot.Collections.Dictionary d, string key, Vector2 fallback) => TryValue(d, key, out var v) && v.VariantType == Variant.Type.Vector2 ? v.AsVector2() : fallback;
}
