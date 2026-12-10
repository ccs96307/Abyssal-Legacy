using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AbyssalLegacy;

[Flags]
public enum OverworldRoadExits { None = 0, North = 1, East = 2, South = 4, West = 8 }
public enum OverworldBiome { Ocean, Meadow, Forest, Marsh, Highland, Drylands, Snowfield }
public enum OverworldEventKind { DayAdvanced, SupplyShortage, BanditRaid, BeastMigration, BeastAttack, TownRuined, BanditsCleared, BeastWounded, BeastSlain, PackMoved }

/// <summary>Seeded, persistent simulation of the small region surrounding the expedition camp.</summary>
public sealed partial class OverworldState
{
    public const int CurrentVersion = 6;
    public const int Width = 9;
    public const int Height = 7;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    private bool[] _visited = new bool[Width * Height];
    private int _visitedCount;
    private readonly SortedSet<int> _revealedIndices = new();
    private readonly List<OverworldEvent> _eventLog = new();
    private readonly HashSet<(Vector2I First, Vector2I Second)> _roadEdges = new();
    public int Seed { get; private set; }
    public Vector2I GridSize { get; private set; } = new(Width, Height);
    public bool IsLargeWorld => GeographyVersion >= 3;
    public Vector2I CampaignOffset { get; private set; } = Vector2I.Zero;
    public int Day { get; private set; } = 1;
    public Vector2I Camp { get; private set; } = new(4, 3);
    private IReadOnlyList<OverworldCell> _cells = Array.Empty<OverworldCell>();
    private IReadOnlyList<OverworldRoad> _roads = Array.Empty<OverworldRoad>();
    public IReadOnlyList<OverworldCell> Cells => _cells.Select(cell => cell with { Visited = IsVisited(cell.Position) }).ToArray();
    public IReadOnlyList<Vector2I> SeaRegions => _cells.Where(cell => cell.Biome == OverworldBiome.Ocean)
        .Select(cell => cell.Position).ToArray();
    public IReadOnlyList<OverworldMarker> Markers => BuildMarkers();
    public IReadOnlyList<OverworldRoad> Roads => _roads;
    public IReadOnlyList<OverworldFaction> Factions { get; private set; } = Array.Empty<OverworldFaction>();
    public IReadOnlyList<OverworldTown> Towns { get; private set; } = Array.Empty<OverworldTown>();
    public OverworldThreat BanditCamp { get; private set; } = null!;
    public IReadOnlyList<OverworldBanditSite> BanditSites { get; private set; } = Array.Empty<OverworldBanditSite>();
    /// <summary>A fixed seeded landmark, derived from Seed and the static settlement layout.</summary>
    public OverworldDragonLair DragonLair { get; private set; } = null!;
    public Vector2I DragonLairLocation => DragonLair.Position;
    public OverworldMegabeast Megabeast { get; private set; } = null!;
    public IReadOnlyList<OverworldMonsterPack> MonsterPacks { get; private set; } = Array.Empty<OverworldMonsterPack>();
    public IReadOnlyList<OverworldEvent> EventLog => _eventLog;
    public IReadOnlyList<Vector2I> Visited => Enumerable.Range(0, _visited.Length).Where(i => _visited[i])
        .Select(i => new Vector2I(i % GridSize.X, i / GridSize.X)).ToArray();
    public int VisitedCount => _visitedCount;

    private OverworldState() { }

    public static OverworldState Create(int seed) => Create(seed, CurrentVersion);

    internal static OverworldState CreateLegacy(int seed) => Create(seed, 1);
    public static OverworldState CreateV2ForTesting(int seed) => Create(seed, 2);

    internal static OverworldState CreateContinentalForTesting(int seed) => Create(seed, 3);

    internal static OverworldState Create(int seed, int version)
    {
        var large = version >= 3;
        var state = new OverworldState { Seed = seed, GeographyVersion = version,
            GridSize = large ? new Vector2I(257, 257) : new Vector2I(Width, Height),
            CampaignOffset = large ? new Vector2I(124, 125) : Vector2I.Zero,
            Camp = large ? new Vector2I(128, 128) : new Vector2I(4, 3) };
        state._visited = new bool[state.GridSize.X * state.GridSize.Y];
        if (version == 1) state.GenerateLegacyMap();
        else
        {
            state.Geography = new SurfaceGeography(seed, large, coupled: version >= 4);
            state._cells = large ? state.Geography.GenerateCells() : SurfaceGeography.Generate(seed);
        }
        state.InitializeEntities();
        state.Visit(state.Camp);
        state.InitializeGeographicSites();
        state.AddFrontierPacks();
        state._roads = state.BuildRoads();
        state.PlanLair();
        state.MoveWildPacksOutOfSettlementTerritories();
        return state;
    }

    public OverworldCell? CellAt(Vector2I position)
    {
        if (!IsInBounds(position)) return null;
        var cell = _cells[position.Y * GridSize.X + position.X];
        return IsVisited(position) ? cell with { Visited = true } : cell;
    }

    public bool IsInBounds(Vector2I position) => position.X >= 0 && position.X < GridSize.X && position.Y >= 0 && position.Y < GridSize.Y;

    public bool IsVisited(Vector2I position) => IsInBounds(position) && _visited[position.Y * GridSize.X + position.X];

    /// <summary>Seed-stable visual trail exits; movement remains unrestricted across land.</summary>
    public OverworldRoadExits RoadExitsAt(Vector2I position)
    {
        if (!IsInBounds(position) || CellAt(position) is not { Passable: true }) return OverworldRoadExits.None;
        OverworldRoadExits exits = OverworldRoadExits.None;
        if (_roadEdges.Contains(RoadEdge(position, position + Vector2I.Up))) exits |= OverworldRoadExits.North;
        if (_roadEdges.Contains(RoadEdge(position, position + Vector2I.Right))) exits |= OverworldRoadExits.East;
        if (_roadEdges.Contains(RoadEdge(position, position + Vector2I.Down))) exits |= OverworldRoadExits.South;
        if (_roadEdges.Contains(RoadEdge(position, position + Vector2I.Left))) exits |= OverworldRoadExits.West;
        return exits;
    }

    public bool Visit(Vector2I position)
    {
        if (!IsInBounds(position) || (!IsLargeWorld && CellAt(position) is not { Passable: true })) return false;
        int index = position.Y * GridSize.X + position.X;
        if (!_visited[index])
        {
            _visited[index] = true;
            _visitedCount++;
            if (IsLargeWorld) _revealedIndices.Add(index);
        }
        return true;
    }

    /// <summary>Reveal only a location the player actually enters; movement systems call this.</summary>
    public bool EnterCell(Vector2I position) => Visit(position);

    /// <summary>Advance one persistent world day and return only the events produced that day.</summary>
    public IReadOnlyList<OverworldEvent> AdvanceDay(Vector2I? occupiedEncounter = null)
    {
        Day++;
        AddEvent(OverworldEventKind.DayAdvanced, "world", Camp, $"Day {Day}", $"第 {Day} 天");

        foreach (var town in Towns.Where(town => !town.IsRuined))
        {
            town.Supplies = Math.Max(0, town.Supplies + town.DailySupplyProduction - town.DailySupplyUse);
            if (town.Supplies == 0)
            {
                DamageTown(town, 4, OverworldEventKind.SupplyShortage,
                    $"{town.NameEn} is short on food", $"{town.NameZh}糧食短缺");
            }
        }

        if (!BanditCamp.Defeated && Day >= 3 && (Day - 3) % 2 == 0)
        {
            var target = Towns.FirstOrDefault(town => town.Id == BanditCamp.TargetTownId);
            if (target is not null && !target.IsRuined)
            {
                target.Supplies = Math.Max(0, target.Supplies - 6);
                DamageTown(target, 13, OverworldEventKind.BanditRaid,
                    $"Bandits raid {target.NameEn}", $"強盜襲擊{target.NameZh}");
            }
        }

        AdvanceMegabeast(occupiedEncounter);
        AdvancePacks(occupiedEncounter);
        AdvanceFrontiers();
        return _eventLog.Where(evt => evt.Day == Day).ToArray();
    }

    /// <summary>Resolve the bandit threat permanently; later raids no longer occur.</summary>
    public bool ClearBanditCamp()
    {
        return ClearBanditSite(BanditCamp.Id);
    }

    public bool ClearBanditSite(string id)
    {
        var site = BanditSites.FirstOrDefault(candidate => candidate.Id == id);
        if (site is null || site.Defeated) return false;
        site.Defeated = true;
        if (site.Id == BanditCamp.Id)
        {
            BanditCamp.Defeated = true;
            BanditCamp.Strength = 0;
        }
        AddEvent(OverworldEventKind.BanditsCleared, site.Id, site.Position,
            $"{site.NameEn} is cleared", $"{site.NameZh}已被清除");
        return true;
    }

    /// <summary>Wound the named megabeast. Reaching zero health slays it and ends its attacks.</summary>
    public bool DamageMegabeast(int damage)
    {
        if (damage <= 0 || !Megabeast.Alive) return false;
        Megabeast.Health = Math.Max(0, Megabeast.Health - damage);
        if (Megabeast.Health == 0)
        {
            Megabeast.Alive = false;
            AddEvent(OverworldEventKind.BeastSlain, Megabeast.Id, Megabeast.Position,
                $"{Megabeast.NameEn} is slain", $"{Megabeast.NameZh}已被擊倒");
        }
        else
        {
            AddEvent(OverworldEventKind.BeastWounded, Megabeast.Id, Megabeast.Position,
                $"{Megabeast.NameEn} is wounded ({Megabeast.Health} health)", $"{Megabeast.NameZh}受傷（剩餘{Megabeast.Health}體力）");
        }
        return true;
    }

    public string ToJson() => JsonSerializer.Serialize(ToData(), JsonOptions);

    public static bool TryFromJson(string? json, out OverworldState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            var data = JsonSerializer.Deserialize<OverworldData>(json, JsonOptions);
            if (data is null || data.Version < 1 || data.Version > CurrentVersion || data.Day < 1
                || data.Factions is null || data.Towns is null || data.Packs is null
                || data.BanditCamp is null || data.Megabeast is null || data.Events is null) return false;

            bool large = data.Version >= 3;
            var expectedGrid = large ? new Vector2I(257, 257) : new Vector2I(Width, Height);
            var expectedCamp = large ? new Vector2I(128, 128) : new Vector2I(4, 3);
            if (data.CampX != expectedCamp.X || data.CampY != expectedCamp.Y) return false;
            var loaded = new OverworldState { Seed = data.Seed, Day = data.Day, Camp = expectedCamp,
                GeographyVersion = data.Version, GridSize = expectedGrid,
                CampaignOffset = large ? new Vector2I(124, 125) : Vector2I.Zero };
            loaded._visited = new bool[expectedGrid.X * expectedGrid.Y];
            if (data.Version > 1) loaded.Geography = new SurfaceGeography(data.Seed, large, coupled: data.Version >= 4);
            OverworldCell[] cells;
            if (large)
            {
                if (data.Cells is { Count: > 0 }) return false;
                cells = loaded.Geography!.GenerateCells().ToArray();
            }
            else
            {
                if (data.Cells is null || data.Cells.Count != expectedGrid.X * expectedGrid.Y) return false;
                cells = data.Cells.Select(cell => new OverworldCell(new Vector2I(cell.X, cell.Y), cell.Biome, cell.Passable)).ToArray();
                if (cells.Select((cell, index) => cell.Position == new Vector2I(index % expectedGrid.X, index / expectedGrid.X)).Any(valid => !valid)) return false;
            }
            if (!large && (cells.Any(cell => !Enum.IsDefined(cell.Biome)) || !cells[expectedCamp.Y * expectedGrid.X + expectedCamp.X].Passable
                || cells.Count(cell => cell.Biome == OverworldBiome.Ocean) == 0 || !AllLandConnected(cells, expectedGrid, loaded.Camp, loaded.Geography is null ? null : SurfaceGeography.IslandLanding))) return false;
            if (loaded.Geography is not null && !large && !cells.SequenceEqual(SurfaceGeography.Generate(loaded.Seed))) return false;
            loaded._cells = cells;
            if ((large && (data.Revealed is null || data.Revealed.Any(i => i < 0 || i >= loaded._visited.Length))) || (!large && (data.Visited is null || data.Visited.Count != loaded._visited.Length))) return false;
            var revealed = data.Revealed?.ToHashSet() ?? new HashSet<int>();
            for (int i = 0; i < loaded._visited.Length; i++)
            {
                bool visited = large ? revealed.Contains(i) : data.Visited![i];
                if (visited && !large && !cells[i].Passable) return false;
                loaded._visited[i] = visited;
                if (visited)
                {
                    loaded._visitedCount++;
                    if (large) loaded._revealedIndices.Add(i);
                }
            }

            var factions = data.Factions.Select(faction => new OverworldFaction(faction.Id, faction.NameEn, faction.NameZh, faction.Relation)).ToArray();
            if (factions.Length != 2 || factions.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != factions.Length) return false;
            var factionIds = factions.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
            var towns = data.Towns.Select(town => new OverworldTown(town.Id, town.NameEn, town.NameZh,
                new Vector2I(town.X, town.Y), town.FactionId, town.Population, town.Supplies,
                town.Integrity, town.DailySupplyUse, town.DailySupplyProduction, town.IsRuined)).ToArray();
            bool validTownCount = data.Version == 1 ? towns.Length == 3
                : data.Version < 6 ? towns.Length == 7
                : towns.Length is >= 7 and <= 80;
            bool validFrontierCount = data.Version < 6
                || towns.Count(town => town.Id.StartsWith("frontier-", StringComparison.Ordinal)) == towns.Length - 7;
            if (!validTownCount || !validFrontierCount
                || towns.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != towns.Length
                || towns.Any(town => !factionIds.Contains(town.FactionId) || !loaded.IsInBounds(town.Position)
                    || !cells[town.Position.Y * expectedGrid.X + town.Position.X].Passable || town.Population < 0
                    || town.Supplies < 0 || town.Integrity is < 0 or > 100 || town.DailySupplyUse < 0 || town.DailySupplyProduction < 0
                    || string.IsNullOrWhiteSpace(town.NameEn) || string.IsNullOrWhiteSpace(town.NameZh)
                    || town.IsRuined != (town.Integrity == 0))) return false;
            loaded.Factions = factions;
            loaded.Towns = towns;

            var bandit = data.BanditCamp;
            var beast = data.Megabeast;
            if (string.IsNullOrWhiteSpace(bandit.Id) || !loaded.IsInBounds(new Vector2I(bandit.X, bandit.Y))
                || !cells[bandit.Y * expectedGrid.X + bandit.X].Passable
                || string.IsNullOrWhiteSpace(bandit.TargetTownId) || !towns.Any(town => town.Id == bandit.TargetTownId)
                || bandit.Strength < 0 || string.IsNullOrWhiteSpace(beast.Id) || string.IsNullOrWhiteSpace(beast.NameEn)
                || string.IsNullOrWhiteSpace(beast.NameZh) || !loaded.IsInBounds(new Vector2I(beast.X, beast.Y))
                || !cells[beast.Y * expectedGrid.X + beast.X].Passable
                || beast.Health < 0 || beast.MaxHealth <= 0 || beast.Health > beast.MaxHealth
                || beast.Alive != (beast.Health > 0)) return false;
            loaded.BanditCamp = new OverworldThreat(bandit.Id, new Vector2I(bandit.X, bandit.Y), bandit.Strength,
                bandit.TargetTownId, bandit.Defeated);
            loaded.DragonLair = CreateDragonLair(loaded.Seed, loaded._cells, loaded.Camp, loaded.Towns.Where(t=>!t.Id.StartsWith("frontier-", StringComparison.Ordinal)).ToArray(), loaded.BanditCamp.Position, loaded.Geography);
            loaded.Megabeast = new OverworldMegabeast(beast.Id, beast.NameEn, beast.NameZh,
                new Vector2I(beast.X, beast.Y), beast.Health, beast.MaxHealth, beast.Alive, beast.TargetTownId);

            var packs = data.Packs.Select(pack => new OverworldMonsterPack(pack.Id, pack.Species, pack.SpeciesZh,
                new Vector2I(pack.X, pack.Y), pack.Count, pack.Hostile)).ToArray();
            if (packs.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != packs.Length
                || packs.Any(pack => string.IsNullOrWhiteSpace(pack.Id) || string.IsNullOrWhiteSpace(pack.Species)
                    || string.IsNullOrWhiteSpace(pack.SpeciesZh)
                    || !loaded.IsInBounds(pack.Position) || !cells[pack.Position.Y * expectedGrid.X + pack.Position.X].Passable || pack.Count is < 1 or > 12)) return false;
            loaded.MonsterPacks = packs;
            var generatedBanditSites = loaded.CreateBanditSites();
            if (data.BanditSites is null) loaded.BanditSites = generatedBanditSites;
            else
            {
                if (data.BanditSites.Count != 3) return false;
                var records = data.BanditSites.ToDictionary(site => site.Id, StringComparer.Ordinal);
                if (records.Count != 3) return false;
                var restoredSites = new List<OverworldBanditSite>(3);
                foreach (var generated in generatedBanditSites)
                {
                    if (!records.TryGetValue(generated.Id, out var saved) || saved.Scale != generated.Scale
                        || saved.Headcount != generated.Headcount || string.IsNullOrWhiteSpace(saved.NameEn)
                        || string.IsNullOrWhiteSpace(saved.NameZh) || string.IsNullOrWhiteSpace(saved.TargetTownId)
                        || !towns.Any(town => town.Id == saved.TargetTownId)
                        || !loaded.IsInBounds(new Vector2I(saved.X, saved.Y))
                        || !cells[saved.Y * expectedGrid.X + saved.X].Passable
                        || (generated.Id == loaded.BanditCamp.Id
                            && (new Vector2I(saved.X, saved.Y) != loaded.BanditCamp.Position
                                || saved.Defeated != loaded.BanditCamp.Defeated
                                || saved.TargetTownId != loaded.BanditCamp.TargetTownId))) return false;
                    restoredSites.Add(new OverworldBanditSite(saved.Id, saved.NameEn, saved.NameZh,
                        new Vector2I(saved.X, saved.Y), saved.Scale, saved.Headcount,
                        saved.TargetTownId, saved.Defeated));
                }
                if (restoredSites.Select(site => site.Position).Distinct().Count() != restoredSites.Count
                    || restoredSites.Any(site => site.Position == loaded.Camp
                        || towns.Any(town => town.Position == site.Position)
                        || loaded.DragonLair.Position == site.Position
                        || (site.Id != loaded.BanditCamp.Id && loaded.BanditCamp.Position == site.Position))) return false;
                loaded.BanditSites = restoredSites;
            }
            if (data.Events.Count > 2048 || data.Events.Any(evt => evt.Day < 1 || evt.Day > data.Day
                || !Enum.IsDefined(evt.Kind) || string.IsNullOrWhiteSpace(evt.EntityId)
                || string.IsNullOrWhiteSpace(evt.TextEn) || string.IsNullOrWhiteSpace(evt.TextZh)
                || !loaded.IsInBounds(new Vector2I(evt.X, evt.Y)))) return false;
            loaded._eventLog.AddRange(data.Events.Select(evt => new OverworldEvent(evt.Day, evt.Kind,
                evt.EntityId, new Vector2I(evt.X, evt.Y), evt.TextEn, evt.TextZh)));
            loaded.RestoreTownStorage(data.TownPlans, data.OpenTownDoors);
            loaded.InitializeGeographicSites();
            loaded._roads = loaded.BuildRoads();
            if (data.LairSpur is { } route && !loaded.UseLairRoute(route)) return false;
            state = loaded;
            return true;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException or NullReferenceException)
        {
            state = null;
            return false;
        }
    }

    private void GenerateLegacyMap()
    {
        var random = new Random(Seed);
        var cells = new OverworldCell[Width * Height];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            bool ocean = x == 0 || (x == 8 && (y != 3 || random.Next(3) != 0))
                || (y == 0 && x >= 6) || (y == 6 && x <= 1);
            OverworldBiome biome;
            if (ocean) biome = OverworldBiome.Ocean;
            else if (x <= 2 || (x == 3 && random.Next(4) == 0)) biome = OverworldBiome.Forest;
            else if (x >= 6 && (y >= 3 || random.Next(3) == 0)) biome = OverworldBiome.Marsh;
            else if (x == 7 || (y <= 1 && x >= 5)) biome = OverworldBiome.Highland;
            else biome = OverworldBiome.Meadow;
            var position = new Vector2I(x, y);
            cells[y * Width + x] = new OverworldCell(position, ocean ? OverworldBiome.Ocean : biome, !ocean);
        }
        _cells = cells;
    }

    private void InitializeEntities()
    {
        Factions = new[]
        {
            new OverworldFaction("faction-lantern", "Lantern Covenant", "燈盟", 18),
            new OverworldFaction("faction-ember", "Ember March", "燼境", -12),
        };
        var random = new Random(unchecked(Seed ^ 0x5213BE));
        Vector2I P(int x, int y) => new(x + CampaignOffset.X, y + CampaignOffset.Y);
        var occupied = new HashSet<Vector2I> { Camp };
        if (Geography is not null)
        {
            occupied.Add(P(SurfaceGeography.MainlandLanding.X, SurfaceGeography.MainlandLanding.Y));
            occupied.Add(P(SurfaceGeography.IslandLanding.X, SurfaceGeography.IslandLanding.Y));
        }
        Vector2I Site(int left, int right, int top, int bottom, params OverworldBiome[] preferred)
        {
            left += CampaignOffset.X; right += CampaignOffset.X; top += CampaignOffset.Y; bottom += CampaignOffset.Y;
            var sites = _cells.Where(cell => cell.Passable && IsDrySite(cell.Position) && !occupied.Contains(cell.Position)
                && cell.Position.X >= left && cell.Position.X <= right
                && cell.Position.Y >= top && cell.Position.Y <= bottom).ToArray();
            var habitat = sites.Where(cell => preferred.Contains(cell.Biome)).ToArray();
            var eligible = habitat.Length > 0 ? habitat : sites;
            if (eligible.Length == 0)
            {
                var target = new Vector2((left + right) * .5f, (top + bottom) * .5f);
                eligible = _cells.Where(cell => cell.Passable && IsDrySite(cell.Position) && !occupied.Contains(cell.Position))
                    .OrderBy(cell => ((Vector2)cell.Position).DistanceSquaredTo(target) - (preferred.Contains(cell.Biome) ? 1f : 0f))
                    .Take(3).ToArray();
            }
            var result = eligible[random.Next(eligible.Length)].Position;
            occupied.Add(result);
            return result;
        }

        Towns = new[]
        {
            new OverworldTown("town-lumenwatch", "Lumenwatch", "明烽鎮",
                Site(2, 3, 1, 2, OverworldBiome.Forest, OverworldBiome.Meadow), "faction-lantern", 84, 52, 100, 4, 4),
            new OverworldTown("town-reedhaven", "Reedhaven", "蘆灣村",
                Site(4, 5, 4, 5, OverworldBiome.Meadow), "faction-lantern", 56, 34, 100, 3, 3),
            new OverworldTown("town-ashcross", "Ashcross", "灰燼渡口",
                Site(6, 7, 1, 2, OverworldBiome.Highland), "faction-ember", 71, 45, 100, 4, 4),
        };
        if (Geography is not null)
        {
            Towns = Towns.Concat(new OverworldTown[]
            {
                new("town-firford", "Firford", "杉灣驛", Site(2, 3, 3, 5, OverworldBiome.Forest), "faction-lantern", 42, 31, 100, 3, 3),
                new("town-willowstead", "Willowstead", "柳溪莊", Site(3, 6, 4, 6, OverworldBiome.Meadow, OverworldBiome.Marsh), "faction-lantern", 37, 27, 100, 3, 3),
                new("town-stonehearth", "Stonehearth", "石爐鎮", Site(5, 6, 1, 3, OverworldBiome.Highland), "faction-ember", 49, 41, 100, 4, 4),
                new("town-saltreach", "Saltreach", "鹽角村", Site(6, 8, 3, 5, OverworldBiome.Meadow), "faction-ember", 33, 30, 100, 3, 3),
            }).ToArray();
        }
        var mainBanditPosition = GeographyVersion >= 5
            ? SelectBanditWildernessSite(occupied, preferred: [OverworldBiome.Forest, OverworldBiome.Highland], minimumSeparation: 4)
            : Site(6, 6, 4, 5, OverworldBiome.Marsh);
        occupied.Add(mainBanditPosition);
        string banditRaidTarget = GeographyVersion >= 5
            ? Towns.OrderBy(town => Manhattan(town.Position, mainBanditPosition))
                .ThenBy(town => town.Id, StringComparer.Ordinal).First().Id
            : "town-reedhaven";
        BanditCamp = new OverworldThreat("threat-bandit-camp", mainBanditPosition, 42, banditRaidTarget);
        DragonLair = CreateDragonLair(Seed, _cells, Camp, Towns, BanditCamp.Position, Geography);
        Megabeast = new OverworldMegabeast("beast-ashhorn", "The Mire Colossus", "沼澤巨像",
            Site(7, 7, 3, 5, OverworldBiome.Marsh), 90, 90, true, "town-ashcross");
        MonsterPacks = new[]
        {
            new OverworldMonsterPack("pack-mire-goblins", "Woodland goblins", "林地哥布林",
                Site(1, 2, 3, 5, OverworldBiome.Forest), 5),
            new OverworldMonsterPack("pack-ridge-rats", "Ridge rats", "山脊巨鼠",
                Site(3, 5, 1, 2, OverworldBiome.Highland), 4),
            new OverworldMonsterPack("pack-marsh-spiders", "Marsh spiders", "沼澤巨蛛",
                Site(6, 7, 4, 6, OverworldBiome.Marsh), 3),
        };
        BanditSites = CreateBanditSites();
        AddFrontierTowns();
    }

    private IReadOnlyList<OverworldBanditSite> CreateBanditSites()
    {
        Vector2I P(int x, int y) => new(x + CampaignOffset.X, y + CampaignOffset.Y);
        var occupied = Towns.Select(town => town.Position).Append(Camp).Append(BanditCamp.Position)
            .Append(DragonLair.Position).Append(Megabeast.Position)
            .Concat(MonsterPacks.Select(pack => pack.Position)).ToHashSet();
        if (Geography is not null)
        {
            occupied.Add(P(SurfaceGeography.MainlandLanding.X, SurfaceGeography.MainlandLanding.Y));
            occupied.Add(P(SurfaceGeography.IslandLanding.X, SurfaceGeography.IslandLanding.Y));
        }
        var result = new List<OverworldBanditSite>
        {
            new(BanditCamp.Id, "Bandit Camp", "盜匪營地", BanditCamp.Position,
                "medium", 12, BanditCamp.TargetTownId, BanditCamp.Defeated),
        };

        OverworldBanditSite Add(string id, string nameEn, string nameZh, string scale, int headcount,
            int left, int right, int top, int bottom, OverworldBiome preferred)
        {
            if (GeographyVersion >= 5)
            {
                var wildPosition = SelectBanditWildernessSite(occupied,
                    preferred: [preferred, OverworldBiome.Forest, OverworldBiome.Highland, OverworldBiome.Meadow],
                    minimumSeparation: 4);
                occupied.Add(wildPosition);
                string raidTarget = Towns.OrderBy(town => Manhattan(town.Position, wildPosition))
                    .ThenBy(town => town.Id, StringComparer.Ordinal).First().Id;
                return new OverworldBanditSite(id, nameEn, nameZh, wildPosition, scale, headcount, raidTarget);
            }
            left += CampaignOffset.X; right += CampaignOffset.X; top += CampaignOffset.Y; bottom += CampaignOffset.Y;
            var candidates = _cells.Where(cell => cell.Passable && IsDrySite(cell.Position) && !occupied.Contains(cell.Position)
                && cell.Position.X >= left && cell.Position.X <= right
                && cell.Position.Y >= top && cell.Position.Y <= bottom
                && IsInlandSite(cell.Position)).ToArray();
            var habitat = candidates.Where(cell => cell.Biome == preferred).ToArray();
            var eligible = habitat.Length > 0 ? habitat : candidates;
            if (eligible.Length == 0)
            {
                eligible = _cells.Where(cell => cell.Passable && IsDrySite(cell.Position) && !occupied.Contains(cell.Position) && IsInlandSite(cell.Position))
                    .OrderBy(cell => cell.Position.Y).ThenBy(cell => cell.Position.X).ToArray();
            }
            if (eligible.Length == 0)
                eligible = _cells.Where(cell => cell.Passable && IsDrySite(cell.Position) && !occupied.Contains(cell.Position))
                    .OrderBy(cell => cell.Position.Y).ThenBy(cell => cell.Position.X).ToArray();
            if (eligible.Length == 0) throw new InvalidOperationException("The overworld has no available bandit site.");
            uint hash = unchecked((uint)Seed) ^ 0xB47D1A5Eu;
            foreach (char character in id) hash = unchecked(hash * 31 + character);
            hash ^= hash >> 16;
            hash *= 0x7FEB352Du;
            hash ^= hash >> 15;
            var position = eligible[(int)(hash % (uint)eligible.Length)].Position;
            occupied.Add(position);
            string targetTown = Towns.OrderBy(town => Manhattan(town.Position, position))
                .ThenBy(town => town.Id, StringComparer.Ordinal).First().Id;
            return new OverworldBanditSite(id, nameEn, nameZh, position, scale, headcount, targetTown);
        }

        result.Add(Add("threat-bandit-small", "Small Bandit Camp", "小型盜匪營地",
            "small", 7, 1, 3, 3, 5, OverworldBiome.Forest));
        result.Add(Add("threat-bandit-large", "Large Bandit Camp", "大型盜匪營地",
            "large", 18, 5, 7, 3, 5, OverworldBiome.Marsh));
        return result;
    }

    private Vector2I SelectBanditWildernessSite(HashSet<Vector2I> occupied,
        IReadOnlyCollection<OverworldBiome> preferred, int minimumSeparation)
    {
        bool HasDryStockade(Vector2I cell)
        {
            if (Geography is not { } terrain) return true;
            for (int y = 1; y < 4; y++)
            for (int x = 1; x < 4; x++)
                if (!terrain.SupportsSite(cell, new Vector2(x * .25f, y * .25f))) return false;
            return true;
        }
        var nearby = new List<OverworldCell>();
        foreach (int radius in new[] { 12, 24, 48, 120, 256 })
        {
            for (int y = Math.Max(0, Camp.Y - radius); y <= Math.Min(GridSize.Y - 1, Camp.Y + radius); y++)
            for (int x = Math.Max(0, Camp.X - radius); x <= Math.Min(GridSize.X - 1, Camp.X + radius); x++)
            {
                var cell = _cells[y * GridSize.X + x];
                if (!cell.Passable || occupied.Any(point => Manhattan(point, cell.Position) < minimumSeparation)
                    || !HasDryStockade(cell.Position)) continue;
                nearby.Add(cell);
            }
            // Expand the search in sparse coastal seeds while always preserving separation.
            if (nearby.Count > 0) break;
        }
        if (nearby.Count == 0) throw new InvalidOperationException("The world has no separated dry bandit site.");
        var candidates = nearby.Where(cell => preferred.Contains(cell.Biome)).ToArray();
        if (candidates.Length == 0) candidates = nearby.ToArray();
        uint hash = unchecked((uint)Seed) ^ 0xB47D1A5Eu;
        foreach (var point in occupied.OrderBy(point => point.Y).ThenBy(point => point.X))
            hash = unchecked((hash * 31 + (uint)point.X) * 31 + (uint)point.Y);
        hash ^= hash >> 16;
        hash *= 0x7FEB352Du;
        hash ^= hash >> 15;
        return candidates[(int)(hash % (uint)candidates.Length)].Position;
    }

    private bool IsInlandSite(Vector2I position) =>
        new[] { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left }
            .All(direction => CellAt(position + direction)?.Biome != OverworldBiome.Ocean);

    public void ClearMonsterPack(string id)
    {
        MonsterPacks = MonsterPacks.Where(pack => pack.Id != id).ToArray();
    }

    /// <summary>Keep newly seeded wilderness packs outside the planned settlement footprints.</summary>
    private void MoveWildPacksOutOfSettlementTerritories()
    {
        if (!IsLargeWorld || GeographyVersion < 6) return;
        var reserved = MonsterPacks.Select(p => p.Position).Concat(BanditSites.Select(b => b.Position))
            .Concat(GeographicSites.Select(site => site.Position))
            .Append(Camp).Append(DragonLair.Position).Append(Megabeast.Position).ToHashSet();
        // The territory allocator uses the finished roads. Start raiders on
        // connected dry ground outside the gates, then allow their siege AI in.
        foreach (var pack in MonsterPacks)
        {
            if (pack.Position != WatchSector && !IsSettlementTerritory(pack.Position)) continue;
            var queue = new Queue<Vector2I>();
            var seen = new HashSet<Vector2I> { pack.Position };
            queue.Enqueue(pack.Position);
            while (queue.TryDequeue(out var p))
            {
                if (p != WatchSector && !reserved.Contains(p) && !IsSettlementTerritory(p) && IsDrySite(p))
                {
                    pack.Position = p;
                    reserved.Add(p);
                    break;
                }
                foreach (var step in new[] { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left })
                {
                    var next = p + step;
                    if (!seen.Contains(next) && IsInBounds(next) && CellAt(next) is { Passable: true }
                        && HasDryPassage(p, next) && seen.Add(next)) queue.Enqueue(next);
                }
            }
        }
    }

    private void AdvanceMegabeast(Vector2I? occupiedEncounter)
    {
        if (!Megabeast.Alive || Day < 2 || Megabeast.Position == occupiedEncounter) return;
        var target = Towns.FirstOrDefault(town => town.Id == Megabeast.TargetTownId);
        if (target is null || target.IsRuined) return;
        var next = NextStep(Megabeast.Position, target.Position);
        if (next != Megabeast.Position)
        {
            Megabeast.Position = next;
            AddEvent(OverworldEventKind.BeastMigration, Megabeast.Id, next,
                $"{Megabeast.NameEn} moves toward {target.NameEn}", $"{Megabeast.NameZh}正朝{target.NameZh}移動");
        }
        if (Manhattan(Megabeast.Position, target.Position) <= 1)
            DamageTown(target, Math.Max(5, 19 * Megabeast.Health / Megabeast.MaxHealth), OverworldEventKind.BeastAttack,
                $"{Megabeast.NameEn} attacks {target.NameEn}", $"{Megabeast.NameZh}襲擊{target.NameZh}");
    }

    private void AdvancePacks(Vector2I? occupiedEncounter)
    {
        foreach (var pack in MonsterPacks)
        {
            if (pack.Position == occupiedEncounter) continue;
            if (pack.Id.StartsWith("frontier-pack-frontier-", StringComparison.Ordinal))
            {
                string targetId = pack.Id["frontier-pack-".Length..];
                var target = Towns.FirstOrDefault(town => town.Id == targetId && !town.IsRuined);
                if (target is not null)
                {
                    var next = NextStep(pack.Position, target.Position);
                    if (next != pack.Position && HasDryPassage(pack.Position, next))
                    {
                        pack.Position = next;
                        AddEvent(OverworldEventKind.PackMoved, pack.Id, next,
                            $"{pack.Species} stalk {target.NameEn}", $"{pack.SpeciesZh}正逼近{target.NameZh}");
                    }
                }
                continue;
            }
            int hash = unchecked(Seed * 397 ^ Day);
            foreach (char character in pack.Id) hash = unchecked(hash * 31 + character);
            var random = new Random(hash);
            var options = new[] { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left }
                .Select(direction => pack.Position + direction)
                .Where(position => IsInBounds(position) && position != Camp && CellAt(position) is { Passable: true }
                    && IsDrySite(position) && HasDryPassage(pack.Position, position)
                    && position != WatchSector && !IsSettlementTerritory(position)).ToArray();
            if (options.Length == 0) continue;
            pack.Position = options[random.Next(options.Length)];
            AddEvent(OverworldEventKind.PackMoved, pack.Id, pack.Position,
                $"{pack.Species} roam", $"{pack.Species}正在遊蕩");
        }
    }

    private bool IsSettlementTerritory(Vector2I position) => GeographyVersion >= 6
        && SurfaceRegionPlan.InTerritory(this, position);

    private Vector2I NextStep(Vector2I start, Vector2I destination)
    {
        var queue = new Queue<Vector2I>();
        var previous = new Dictionary<Vector2I, Vector2I?> { [start] = null };
        queue.Enqueue(start);
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
        while (queue.TryDequeue(out var cell))
        {
            if (cell == destination) break;
            foreach (var direction in directions)
            {
                var next = cell + direction;
                if (!IsInBounds(next) || (IsLargeWorld && (next.X < Math.Min(start.X, destination.X) - 16
                        || next.X > Math.Max(start.X, destination.X) + 16 || next.Y < Math.Min(start.Y, destination.Y) - 16
                        || next.Y > Math.Max(start.Y, destination.Y) + 16))
                    || next == Camp || CellAt(next) is not { Passable: true } || previous.ContainsKey(next)) continue;
                previous[next] = cell;
                queue.Enqueue(next);
            }
        }
        if (!previous.ContainsKey(destination)) return start;
        var step = destination;
        while (previous[step] is { } parent && parent != start) step = parent;
        return previous[step] == start ? step : start;
    }

    private IReadOnlyList<OverworldMarker> BuildMarkers()
    {
        var markers = new List<OverworldMarker> { new("camp", "Expedition Camp", "遠征營地", "camp", Camp) };
        markers.Add(new OverworldMarker(DragonLair.Id, DragonLair.NameEn, DragonLair.NameZh, "dragon_lair", DragonLair.Position));
        markers.AddRange(GeographicSites.Select(site => new OverworldMarker(site.Id, site.NameEn, site.NameZh, site.Kind, site.Position)));
        markers.AddRange(Towns.Select(town => new OverworldMarker(town.Id, town.NameEn, town.NameZh,
            town.IsRuined ? "ruin" : "town", town.Position)));
        markers.AddRange(BanditSites.Where(site => !site.Defeated).Select(site =>
            new OverworldMarker(site.Id, site.NameEn, site.NameZh, $"bandit_{site.Scale}", site.Position)));
        if (Megabeast.Alive)
            markers.Add(new OverworldMarker(Megabeast.Id, Megabeast.NameEn, Megabeast.NameZh, "megabeast", Megabeast.Position));
            markers.AddRange(MonsterPacks.Select(pack => new OverworldMarker(pack.Id, pack.Species, pack.SpeciesZh, "monster_pack", pack.Position)));
        return markers;
    }

    /// <summary>Stable, seed-derived location. It needs no persisted field and is restored for legacy saves.</summary>
    public bool IsDragonLairAt(Vector2I position) => DragonLair is not null && DragonLair.Position == position;

    public OverworldBanditSite? BanditSiteAt(Vector2I position) =>
        BanditSites.FirstOrDefault(site => site.Position == position);

    private static OverworldDragonLair CreateDragonLair(int seed, IReadOnlyList<OverworldCell> cells,
        Vector2I camp, IReadOnlyList<OverworldTown> towns, Vector2I banditCamp, SurfaceGeography? geography)
    {
        bool large = cells.Count > Width * Height;
        Vector2I offset = large ? new Vector2I(124, 125) : Vector2I.Zero;
        var occupied = towns.Select(town => town.Position).Append(camp).Append(banditCamp).ToHashSet();
        if (geography is not null)
        {
            occupied.Add(SurfaceGeography.MainlandLanding + offset);
            occupied.Add(SurfaceGeography.IslandLanding + offset);
        }
        var candidates = cells.Where(cell => cell.Passable && !occupied.Contains(cell.Position)
            && (!large || (cell.Position.X >= offset.X && cell.Position.X < offset.X + Width
                && cell.Position.Y >= offset.Y && cell.Position.Y < offset.Y + Height))
            && (geography is null || (geography.SupportsSite(cell.Position, new Vector2(.25f, .425f))
                && geography.SupportsSite(cell.Position, Vector2.One * .5f))))
            .Select(cell => cell.Position).OrderBy(position => position.Y).ThenBy(position => position.X).ToArray();
        if (candidates.Length == 0) throw new InvalidOperationException("The overworld has no free land tile for its dragon lair.");
        uint pick = unchecked((uint)seed) ^ 0x4D3A91C7u;
        pick ^= pick >> 16;
        pick *= 0x7FEB352Du;
        pick ^= pick >> 15;
        pick *= 0x846CA68Bu;
        pick ^= pick >> 16;
        var position = candidates[(int)(pick % (uint)candidates.Length)];
        return new OverworldDragonLair("dragon-lair", "Dragon's Lair", "龍之巢穴", position);
    }

    private IReadOnlyList<OverworldRoad> BuildRoads()
    {
        _roadEdges.Clear();
        var trails = new List<OverworldRoad>();
        var east = Camp + Vector2I.Right;
        if (CellAt(east) is not { Passable: true })
        {
            east = new[] { Vector2I.Right, Vector2I.Down, Vector2I.Up, Vector2I.Left }
                .Select(direction => Camp + direction)
                .FirstOrDefault(position => CellAt(position) is { Passable: true }, Camp);
        }
        if (east != Camp)
        {
            AddRoadEdge(Camp, east);
            trails.Add(new OverworldRoad("trail-camp-east", new[] { Camp, east }));
        }

        // Connect the fixed landmarks with a seeded minimum spanning tree. The
        // trail graph stays sparse while all campaign destinations remain linked.
        var connected = new HashSet<Vector2I> { east };
        var destinations = Towns.Select(town => town.Position)
            .Concat(BanditSites.Select(site => site.Position)).Append(DragonLair.Position)
            .Concat(GeographicSites.Select(site => site.Position))
            .Where(position => !IsLargeWorld || Manhattan(Camp, position) <= 12)
            .Where(position => position != Camp && position != east)
            .Distinct().ToHashSet();
        // Growing the network changes the candidate endpoints, but a given
        // ordered pair always takes the same seeded route across this terrain.
        var routes = new Dictionary<(Vector2I, Vector2I), List<Vector2I>>();
        bool islandSearch = false;
        while (destinations.Count > 0)
        {
            List<Vector2I>? selectedPath = null;
            Vector2I selectedDestination = default;
            uint selectedTie = uint.MaxValue;
            foreach (var start in connected.OrderBy(position => position.Y).ThenBy(position => position.X))
            foreach (var destination in destinations.OrderBy(position => position.Y).ThenBy(position => position.X))
            {
                if (!routes.TryGetValue((start, destination), out var path))
                    routes[(start, destination)] = path = FindRoadPath(start, destination);
                if (path.Count <= 1) continue;
                uint tie = RoadTieBreak(start, destination);
                if (selectedPath is not null && (path.Count > selectedPath.Count
                    || (path.Count == selectedPath.Count && tie >= selectedTie))) continue;
                selectedPath = path;
                selectedDestination = destination;
                selectedTie = tie;
            }
            if (selectedPath is null)
            {
                if (Geography is null || islandSearch) break;
                connected.Clear();
                connected.Add(SurfaceGeography.IslandLanding + CampaignOffset);
                islandSearch = true;
                continue;
            }
            for (int index = 1; index < selectedPath.Count; index++)
                AddRoadEdge(selectedPath[index - 1], selectedPath[index]);
            trails.Add(new OverworldRoad($"trail-{trails.Count}", selectedPath));
            foreach (var position in selectedPath.Where(destinations.Contains).ToArray())
            {
                connected.Add(position);
                destinations.Remove(position);
            }
            connected.Add(selectedDestination);
            destinations.Remove(selectedDestination);
        }
        AddFrontierRoads(trails);
        return trails;
    }

    private List<Vector2I> FindRoadPath(Vector2I start, Vector2I destination)
    {
        var queue = new Queue<Vector2I>();
        var previous = new Dictionary<Vector2I, Vector2I?> { [start] = null };
        queue.Enqueue(start);
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
        int rotation = (int)(RoadTieBreak(start, destination) & 3);
        while (queue.TryDequeue(out var cell))
        {
            if (cell == destination) break;
            for (int index = 0; index < directions.Length; index++)
            {
                var next = cell + directions[(index + rotation) % directions.Length];
                if (!IsInBounds(next) || (IsLargeWorld && (next.X < Math.Min(start.X, destination.X) - 16
                        || next.X > Math.Max(start.X, destination.X) + 16 || next.Y < Math.Min(start.Y, destination.Y) - 16
                        || next.Y > Math.Max(start.Y, destination.Y) + 16)) || (next == Camp && destination != Camp)
                    || previous.ContainsKey(next) || CellAt(next) is not { Passable: true }
                    || !IsDrySite(next) || !HasDryPassage(cell, next)) continue;
                previous[next] = cell;
                queue.Enqueue(next);
            }
        }
        if (!previous.ContainsKey(destination)) return new List<Vector2I>();
        var path = new List<Vector2I>();
        for (Vector2I? at = destination; at is { } position; at = previous[position]) path.Add(position);
        path.Reverse();
        return path;
    }

    private void AddRoadEdge(Vector2I first, Vector2I second) => _roadEdges.Add(RoadEdge(first, second));

    private static (Vector2I First, Vector2I Second) RoadEdge(Vector2I first, Vector2I second) =>
        first.Y < second.Y || (first.Y == second.Y && first.X <= second.X) ? (first, second) : (second, first);

    private uint RoadTieBreak(Vector2I first, Vector2I second)
    {
        uint hash = unchecked((uint)Seed) ^ (uint)(first.X * 73856093) ^ (uint)(first.Y * 19349663)
            ^ (uint)(second.X * 83492791) ^ unchecked((uint)(second.Y * 2971215073L));
        hash ^= hash >> 16;
        hash *= 0x7FEB352Du;
        hash ^= hash >> 15;
        hash *= 0x846CA68Bu;
        return hash ^ (hash >> 16);
    }

    private void DamageTown(OverworldTown town, int damage, OverworldEventKind kind, string textEn, string textZh)
    {
        if (town.IsRuined) return;
        town.Integrity = Math.Max(0, town.Integrity - damage);
        AddEvent(kind, town.Id, town.Position, textEn, textZh);
        if (town.Integrity == 0)
        {
            town.IsRuined = true;
            town.Population = 0;
            AddEvent(OverworldEventKind.TownRuined, town.Id, town.Position,
                $"{town.NameEn} falls into ruin", $"{town.NameZh}化為廢墟");
        }
    }

    private void AddEvent(OverworldEventKind kind, string id, Vector2I position, string textEn, string textZh)
    {
        _eventLog.Add(new OverworldEvent(Day, kind, id, position, textEn, textZh));
        if (_eventLog.Count > 2048) _eventLog.RemoveAt(0);
    }

    private OverworldData ToData() => new()
    {
        Version = GeographyVersion, Seed = Seed, Day = Day, CampX = Camp.X, CampY = Camp.Y,
        LairSpur = _lairRoute,
        Cells = IsLargeWorld ? new List<OverworldCellData>() : _cells.Select(cell => new OverworldCellData { X = cell.Position.X, Y = cell.Position.Y, Biome = cell.Biome, Passable = cell.Passable }).ToList(),
        Visited = IsLargeWorld ? null : _visited.ToList(), Revealed = IsLargeWorld ? _revealedIndices.ToList() : null,
        Factions = Factions.Select(faction => new OverworldFactionData { Id = faction.Id, NameEn = faction.NameEn, NameZh = faction.NameZh, Relation = faction.Relation }).ToList(),
        Towns = Towns.Select(town => new OverworldTownData { Id = town.Id, NameEn = town.NameEn, NameZh = town.NameZh,
            X = town.Position.X, Y = town.Position.Y, FactionId = town.FactionId, Population = town.Population, Supplies = town.Supplies,
            Integrity = town.Integrity, DailySupplyUse = town.DailySupplyUse, DailySupplyProduction = town.DailySupplyProduction, IsRuined = town.IsRuined }).ToList(),
        BanditCamp = new OverworldThreatData { Id = BanditCamp.Id, X = BanditCamp.Position.X, Y = BanditCamp.Position.Y,
            Strength = BanditCamp.Strength, TargetTownId = BanditCamp.TargetTownId, Defeated = BanditCamp.Defeated },
        BanditSites = BanditSites.Select(site => new OverworldBanditSiteData { Id = site.Id, NameEn = site.NameEn,
            NameZh = site.NameZh, X = site.Position.X, Y = site.Position.Y, Scale = site.Scale,
            Headcount = site.Headcount, TargetTownId = site.TargetTownId, Defeated = site.Defeated }).ToList(),
        Megabeast = new OverworldBeastData { Id = Megabeast.Id, NameEn = Megabeast.NameEn, NameZh = Megabeast.NameZh,
            X = Megabeast.Position.X, Y = Megabeast.Position.Y, Health = Megabeast.Health, MaxHealth = Megabeast.MaxHealth,
            Alive = Megabeast.Alive, TargetTownId = Megabeast.TargetTownId },
        Packs = MonsterPacks.Select(pack => new OverworldPackData { Id = pack.Id, Species = pack.Species, SpeciesZh = pack.SpeciesZh, X = pack.Position.X,
            Y = pack.Position.Y, Count = pack.Count, Hostile = pack.Hostile }).ToList(),
        Events = _eventLog.Select(evt => new OverworldEventData { Day = evt.Day, Kind = evt.Kind, EntityId = evt.EntityId,
            X = evt.Position.X, Y = evt.Position.Y, TextEn = evt.TextEn, TextZh = evt.TextZh }).ToList(),
        TownPlans = TownStorageData, OpenTownDoors = TownDoorData,
    };

    private static bool InBounds(Vector2I point, Vector2I size) => point.X >= 0 && point.X < size.X && point.Y >= 0 && point.Y < size.Y;
    private static int Manhattan(Vector2I a, Vector2I b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    private static bool AllLandConnected(IReadOnlyList<OverworldCell> cells, Vector2I gridSize, Vector2I camp, Vector2I? ferryArrival)
    {
        var visited = new HashSet<Vector2I> { camp };
        var pending = new Queue<Vector2I>();
        pending.Enqueue(camp);
        if (ferryArrival is { } island && InBounds(island, gridSize) && cells[island.Y * gridSize.X + island.X].Passable && visited.Add(island))
            pending.Enqueue(island);
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
        while (pending.TryDequeue(out var cell))
        foreach (var direction in directions)
        {
            var next = cell + direction;
            if (!InBounds(next, gridSize) || !cells[next.Y * gridSize.X + next.X].Passable || !visited.Add(next)) continue;
            pending.Enqueue(next);
        }
        return cells.Where(cell => cell.Passable).All(cell => visited.Contains(cell.Position));
    }

    private sealed class OverworldData
    {
        public int Version { get; set; } public int Seed { get; set; } public int Day { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public LairRoute? LairSpur { get; set; }
        public int CampX { get; set; } public int CampY { get; set; }
        public List<OverworldCellData>? Cells { get; set; } public List<bool>? Visited { get; set; } public List<int>? Revealed { get; set; }
        public List<OverworldFactionData>? Factions { get; set; } public List<OverworldTownData>? Towns { get; set; }
        public OverworldThreatData? BanditCamp { get; set; } public List<OverworldBanditSiteData>? BanditSites { get; set; }
        public OverworldBeastData? Megabeast { get; set; }
        public List<OverworldPackData>? Packs { get; set; } public List<OverworldEventData>? Events { get; set; }
        public List<TownSnapshotData>? TownPlans { get; set; } public List<string>? OpenTownDoors { get; set; }
    }
    private sealed class OverworldCellData { public int X { get; set; } public int Y { get; set; } public OverworldBiome Biome { get; set; } public bool Passable { get; set; } }
    private sealed class OverworldFactionData { public string Id { get; set; } = ""; public string NameEn { get; set; } = ""; public string NameZh { get; set; } = ""; public int Relation { get; set; } }
    private sealed class OverworldTownData
    {
        public string Id { get; set; } = ""; public string NameEn { get; set; } = ""; public string NameZh { get; set; } = "";
        public int X { get; set; } public int Y { get; set; } public string FactionId { get; set; } = "";
        public int Population { get; set; } public int Supplies { get; set; } public int Integrity { get; set; }
        public int DailySupplyUse { get; set; } public int DailySupplyProduction { get; set; } public bool IsRuined { get; set; }
    }
    private sealed class OverworldThreatData
    {
        public string Id { get; set; } = ""; public int X { get; set; } public int Y { get; set; }
        public int Strength { get; set; } public string TargetTownId { get; set; } = ""; public bool Defeated { get; set; }
    }
    private sealed class OverworldBanditSiteData
    {
        public string Id { get; set; } = ""; public string NameEn { get; set; } = ""; public string NameZh { get; set; } = "";
        public int X { get; set; } public int Y { get; set; } public string Scale { get; set; } = "";
        public int Headcount { get; set; } public string TargetTownId { get; set; } = ""; public bool Defeated { get; set; }
    }
    private sealed class OverworldBeastData
    {
        public string Id { get; set; } = ""; public string NameEn { get; set; } = ""; public string NameZh { get; set; } = "";
        public int X { get; set; } public int Y { get; set; } public int Health { get; set; }
        public int MaxHealth { get; set; } public bool Alive { get; set; } public string TargetTownId { get; set; } = "";
    }
    private sealed class OverworldPackData
    {
        public string Id { get; set; } = ""; public string Species { get; set; } = ""; public string SpeciesZh { get; set; } = ""; public int X { get; set; }
        public int Y { get; set; } public int Count { get; set; } public bool Hostile { get; set; }
    }
    private sealed class OverworldEventData
    {
        public int Day { get; set; } public OverworldEventKind Kind { get; set; } public string EntityId { get; set; } = "";
        public int X { get; set; } public int Y { get; set; } public string TextEn { get; set; } = ""; public string TextZh { get; set; } = "";
    }
}

public sealed record OverworldCell(Vector2I Position, OverworldBiome Biome, bool Passable, bool Visited = false);
public sealed record OverworldEvent(int Day, OverworldEventKind Kind, string EntityId, Vector2I Position, string TextEn, string TextZh);
public sealed record OverworldMarker(string Id, string NameEn, string NameZh, string Kind, Vector2I Position);
public sealed record OverworldRoad(string Id, IReadOnlyList<Vector2I> Points);

public sealed record OverworldDragonLair(string Id, string NameEn, string NameZh, Vector2I Position);

public sealed class OverworldFaction(string id, string nameEn, string nameZh, int relation)
{
    public string Id { get; } = id; public string NameEn { get; } = nameEn; public string NameZh { get; } = nameZh;
    public int Relation { get; internal set; } = relation;
}

public sealed class OverworldTown(string id, string nameEn, string nameZh, Vector2I position, string factionId,
    int population, int supplies, int integrity, int dailySupplyUse, int dailySupplyProduction, bool isRuined = false)
{
    public string Id { get; } = id; public string NameEn { get; } = nameEn; public string NameZh { get; } = nameZh;
    public Vector2I Position { get; internal set; } = position; public string FactionId { get; } = factionId;
    public int Population { get; internal set; } = population; public int Supplies { get; internal set; } = supplies;
    public int Integrity { get; internal set; } = integrity; public int DailySupplyUse { get; } = dailySupplyUse;
    public int DailySupplyProduction { get; } = dailySupplyProduction;
    public bool IsRuined { get; internal set; } = isRuined;
}

public sealed class OverworldThreat(string id, Vector2I position, int strength, string targetTownId, bool defeated = false)
{
    public string Id { get; } = id; public Vector2I Position { get; internal set; } = position;
    public int Strength { get; internal set; } = strength; public string TargetTownId { get; } = targetTownId;
    public int Headcount => Strength <= 0 ? 0 : Math.Max(1, (Strength + 13) / 14);
    public bool Defeated { get; internal set; } = defeated;
}

public sealed class OverworldBanditSite(string id, string nameEn, string nameZh, Vector2I position,
    string scale, int headcount, string targetTownId, bool defeated = false)
{
    public string Id { get; } = id; public string NameEn { get; } = nameEn; public string NameZh { get; } = nameZh;
    public Vector2I Position { get; } = position; public string Scale { get; } = scale;
    public int Headcount { get; } = headcount; public string TargetTownId { get; } = targetTownId;
    public bool Defeated { get; internal set; } = defeated;
}

public sealed class OverworldMegabeast(string id, string nameEn, string nameZh, Vector2I position,
    int health, int maxHealth, bool alive, string targetTownId)
{
    public string Id { get; } = id; public string NameEn { get; } = nameEn; public string NameZh { get; } = nameZh;
    public Vector2I Position { get; internal set; } = position; public int Health { get; internal set; } = health;
    public int MaxHealth { get; } = maxHealth; public bool Alive { get; internal set; } = alive;
    public string TargetTownId { get; } = targetTownId;
    public int Wounds => Math.Max(0, MaxHealth - Health);
}

public sealed class OverworldMonsterPack(string id, string species, string speciesZh, Vector2I position, int count, bool hostile = true)
{
    public string Id { get; } = id; public string Species { get; } = species; public string SpeciesZh { get; } = speciesZh;
    public Vector2I Position { get; internal set; } = position; public int Count { get; internal set; } = count;
    public bool Hostile { get; } = hostile;
}
