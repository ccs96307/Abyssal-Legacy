using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy.Application;

/// <summary>
/// Road-first town geometry stage. Coordinates are in the town generator's
/// construction grid (one unit is one 32px build tile); this class has no
/// dependency on rendering or authored art.
/// </summary>
public static class ProceduralTownParcels
{
    public enum District { Civic, Market, Residential, Craft, Commons, Fringe }
    public enum BuildingUse { Hall, Inn, Shop, Workshop, Storehouse, Shrine, Guardhouse, Home, Farmhouse }
    public enum FootprintShape { Rectangle, L, U, MultiRoom }
    public enum Profession { Steward, Innkeeper, Merchant, Blacksmith, Carpenter, Mason, Guard, Farmer, Fisher, Healer, Laborer }

    /// <summary>A block polygon comes from planar face extraction, in grid coordinates.</summary>
    public sealed record Block(string Id, IReadOnlyList<Vector2> Polygon);
    /// <summary>Road edge endpoints are grid coordinates. Every block must be bounded by one or more edges.</summary>
    public sealed record RoadEdge(string Id, Vector2 A, Vector2 B, int Hierarchy = 1, float Width = 1f);
    public sealed record TownInput(int Seed, Vector2 Center, IReadOnlyList<Block> Blocks,
        IReadOnlyList<RoadEdge> Roads, IReadOnlyList<float>? TerrainCost = null, int TerrainWidth = 0, int TerrainHeight = 0);

    public sealed record Parcel(string Id, string BlockId, District District,
        IReadOnlyList<Vector2I> Cells, IReadOnlyList<Vector2> Outline, float CenterDistance,
        bool IsPublicSpace = false, string PublicUse = "", bool HasRoadFrontage = false);
    public sealed record Room(string Id, string Function, IReadOnlyList<Vector2I> Cells);
    public sealed record Entrance(string Id, Vector2I DoorCell, Vector2I InteriorCell,
        IReadOnlyList<Vector2I> RouteToRoad, string RoadId);
    public sealed record Building(string Id, string ParcelId, District District, BuildingUse Use,
        FootprintShape Shape, IReadOnlyList<Vector2I> FootprintCells,
        IReadOnlyList<IReadOnlyList<Vector2I>> CollisionGroups, IReadOnlyList<Room> Rooms,
        Entrance Entrance, IReadOnlyList<Profession> SuggestedNpcProfessions)
    {
        internal ShopTrade Trade { get; init; }
        internal uint InteriorKey { get; init; }
        public bool IsPlazaFront { get; init; }
        /// <summary>Boundary tiles sharing a party wall with another footprint in this block.</summary>
        public IReadOnlyList<Vector2I> SharedWallCells { get; init; } = Array.Empty<Vector2I>();
    }
    public sealed record Validation(int InvalidBlocks, int InvalidParcels, int UnbuiltParcels,
        int OverlappingBuildings, int InvalidEntrances, int DisconnectedRoadRoutes)
    {
        public int BuildingsOnRoads { get; init; }
        public int BuildingsOnBlockedTerrain { get; init; }
        public int StrandedBuildings { get; init; }
        public int RoadCrossings { get; init; }
        public int SkippedSlivers { get; init; }
        public bool IsValid => InvalidBlocks == 0 && InvalidParcels == 0 && OverlappingBuildings == 0
            && InvalidEntrances == 0 && DisconnectedRoadRoutes == 0 && BuildingsOnRoads == 0
            && BuildingsOnBlockedTerrain == 0 && StrandedBuildings == 0 && RoadCrossings == 0;
    }
    public sealed record Plan(int Seed, IReadOnlyList<Parcel> Parcels, IReadOnlyList<Building> Buildings,
        IReadOnlyList<RoadEdge> Roads, Validation Validation)
    {
        public IReadOnlySet<Vector2I> RoadCells { get; init; } = new HashSet<Vector2I>();
        public IReadOnlySet<Vector2I> BlockedTerrainCells { get; init; } = new HashSet<Vector2I>();
        /// <summary>Generated footprint and access-route occupancy reserved from later placements.</summary>
        public IReadOnlySet<Vector2I> ReservedCells { get; init; } = new HashSet<Vector2I>();
        public bool CanPlaceFootprint(IEnumerable<Vector2I> cells) =>
            !cells.Any(cell => RoadCells.Contains(cell) || BlockedTerrainCells.Contains(cell) || ReservedCells.Contains(cell));
        public bool CanPlaceFootprint(IEnumerable<Vector2I> cells, IEnumerable<Vector2I> occupied) =>
            CanPlaceFootprint(cells) && !cells.Intersect(occupied).Any();
        public bool IsRoadCell(Vector2I cell) => RoadCells.Contains(cell);
    }

    /// <summary>Adapter for the road agent's planar TownPlan contract.</summary>
    public static Plan Generate(AbyssalLegacy.TownPlan roadPlan)
    {
        ArgumentNullException.ThrowIfNull(roadPlan);
        var blocks = roadPlan.Blocks.Select(block => new Block($"block-{block.Id:D3}", block.Polygon)).ToArray();
        var roads = new List<RoadEdge>();
        for (int roadIndex = 0; roadIndex < roadPlan.Roads.Count; roadIndex++)
        {
            var road = roadPlan.Roads[roadIndex];
            for (int point = 1; point < road.Points.Count; point++)
                roads.Add(new RoadEdge($"road-{roadIndex:D3}", road.Points[point - 1], road.Points[point],
                    (int)road.Class, road.Width));
        }
        return Generate(new TownInput(roadPlan.Seed, roadPlan.Center, blocks, roads,
            roadPlan.TerrainCost, roadPlan.Width, roadPlan.Height));
    }

    private sealed class LotDraft(string blockId, string parcelPrefix, List<Vector2I> cells, int order)
    {
        public string BlockId { get; } = blockId;
        public string ParcelPrefix { get; } = parcelPrefix;
        public List<Vector2I> Cells { get; } = cells;
        public int Order { get; } = order;
        public District District { get; set; }
    }

    public static Plan Generate(TownInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var random = new Random(input.Seed);
        var parcels = new List<Parcel>();
        var buildings = new List<Building>();
        var occupied = new HashSet<Vector2I>();
        var occupiedFootprints = new HashSet<Vector2I>();
        int invalidBlocks = 0, invalidParcels = 0, skippedSlivers = 0, unbuilt = 0, overlapping = 0, invalidEntrances = 0, disconnected = 0;
        int buildingsOnRoads = 0, buildingsOnBlockedTerrain = 0, strandedBuildings = 0, roadCrossings = 0;
        var roadCells = BuildRoadMask(input.Roads, input.TerrainWidth, input.TerrainHeight);
        var blockedTerrain = BuildBlockedTerrainMask(input);
        foreach (var c in blockedTerrain)
            if (input.TerrainCost![c.Y * input.TerrainWidth + c.X] >= 20f) roadCells.Remove(c);

        var validBlocks = input.Blocks
            .Where(block => block.Polygon.Count >= 3 && block.Polygon.All(point => float.IsFinite(point.X) && float.IsFinite(point.Y))
                && Math.Abs(SignedArea(block.Polygon)) > .01f)
            .OrderBy(block => block.Id, StringComparer.Ordinal).ToArray();
        invalidBlocks += input.Blocks.Count - validBlocks.Length;
        var blockCenters = validBlocks.ToDictionary(block => block.Id, PolygonCentroid, StringComparer.Ordinal);
        var blockPieces = new List<(Block Block, string Prefix, HashSet<Vector2I> Cells)>();
        foreach (var block in validBlocks)
        {
            var cells = Rasterize(block.Polygon);
            cells.ExceptWith(roadCells.Keys);
            cells.ExceptWith(blockedTerrain);
            var components = ConnectedComponents(cells);
            for (int component = 0; component < components.Count; component++)
            {
                if (components[component].Count < 12) { skippedSlivers++; continue; } // deliberate unusable tile slivers
                string prefix = components.Count == 1 ? block.Id : $"{block.Id}-c{component:D2}";
                blockPieces.Add((block, prefix, components[component]));
            }
        }
        // Locate the public square from real dry buildable cells and a road
        // contact, not the nearest unfiltered face centroid (which may be a
        // tiny waterline triangle or an unwalkable wedge).
        var plazaPiece = blockPieces.Where(piece => piece.Cells.Count >= 12 && TouchesRoad(piece.Cells, roadCells))
            .OrderBy(piece => Distance(piece.Cells, input.Center)).FirstOrDefault();
        var fringePieces = blockPieces.Where(piece => piece.Prefix != plazaPiece.Prefix
                && TouchesRoad(piece.Cells, roadCells))
            .GroupBy(piece => piece.Block.Id, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(piece => Distance(piece.Cells, input.Center)).First())
            .OrderByDescending(piece => Distance(piece.Cells, input.Center)).Take(2)
            .Select(piece => piece.Prefix).ToHashSet(StringComparer.Ordinal);
        var blockDistricts = validBlocks.ToDictionary(block => block.Id,
            block => AssignDistrict(blockCenters[block.Id], input.Center, input.Seed, block.Id), StringComparer.Ordinal);

        foreach (var piece in blockPieces)
        {
            var blockCells = piece.Cells;
            if (blockCells.Count < 12) continue;
            bool plazaBlock = piece.Prefix == plazaPiece.Prefix;
            var split = Subdivide(piece.Block.Id, piece.Prefix, blockCells, roadCells, random,
                plazaBlock ? 72 : 52);
            var drafts = new List<LotDraft>();
            foreach (var draft in split)
            {
                if (draft.Cells.Count < 12 || !IsConnected(draft.Cells.ToHashSet())) { skippedSlivers++; continue; }
                draft.District = blockDistricts[piece.Block.Id];
                drafts.Add(draft);
            }

            // A town square is a planned open space, not a failed building lot.
            LotDraft? plaza = piece.Prefix == plazaPiece.Prefix
                ? drafts.Where(draft => TouchesRoad(draft.Cells, roadCells) && HasRectangle(draft.Cells, 4, 4))
                    .OrderByDescending(draft => draft.Cells.Count >= 40)
                    .ThenBy(draft => Distance(draft.Cells, input.Center)).FirstOrDefault()
                : null;
            LotDraft? fringeLot = fringePieces.Contains(piece.Prefix)
                ? drafts.OrderByDescending(draft => Distance(draft.Cells, input.Center)).FirstOrDefault()
                : null;
            foreach (var draft in drafts)
            {
                string parcelId = $"{draft.ParcelPrefix}-p{draft.Order:D2}";
                var orderedCells = draft.Cells.OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
                bool roadFrontage = TouchesRoad(draft.Cells, roadCells);
                bool isFringeLot = ReferenceEquals(draft, fringeLot);
                if (isFringeLot) draft.District = District.Fringe;
                bool publicSpace = ReferenceEquals(draft, plaza)
                    || isFringeLot && StableRoll(input.Seed, parcelId) < .22f;
                string publicUse = ReferenceEquals(draft, plaza) ? "central_plaza"
                    : publicSpace ? "town_edge_green" : "";
                if (ReferenceEquals(draft, plaza)) draft.District = District.Commons;
                if (publicSpace)
                {
                    parcels.Add(new Parcel(parcelId, piece.Block.Id, draft.District, orderedCells,
                        TraceOutline(orderedCells), Distance(draft.Cells, input.Center), true, publicUse, roadFrontage));
                    continue;
                }
                var parcelBuildings = new List<Building>();
                // Compact streetfront parcels normally host one façade. Deeper
                // mixed-use parcels can support a second building at the rear.
                int buildingLimit = draft.Cells.Count >= 58 ? 2 : 1;
                for (int buildingIndex = 0; buildingIndex < buildingLimit; buildingIndex++)
                {
                    if (!TryCreateBuilding(input, draft, parcelId, random, occupied, occupiedFootprints,
                            roadCells, blockedTerrain, buildingIndex, out var building)) break;
                    if (building.FootprintCells.Any(occupied.Contains)) { overlapping++; break; }
                    if (building.FootprintCells.Any(roadCells.ContainsKey)) { buildingsOnRoads++; break; }
                    if (building.FootprintCells.Any(blockedTerrain.Contains)) { buildingsOnBlockedTerrain++; break; }
                    foreach (var cell in building.FootprintCells) occupied.Add(cell);
                    foreach (var cell in building.FootprintCells) occupiedFootprints.Add(cell);
                    if (!ValidateEntrance(building.Entrance, building.FootprintCells)) invalidEntrances++;
                    var route = building.Entrance.RouteToRoad;
                    foreach (var routeCell in route.Take(Math.Max(0, route.Count - 1))) occupied.Add(routeCell);
                    if (route.Count == 0 || !roadCells.ContainsKey(route[^1])) { disconnected++; strandedBuildings++; }
                    else
                    {
                        if (route.Take(route.Count - 1).Any(roadCells.ContainsKey)) roadCrossings++;
                        if (!roadCells.TryGetValue(route[^1], out var roadId) || roadId != building.Entrance.RoadId) disconnected++;
                    }
                    parcelBuildings.Add(building);
                    buildings.Add(building);
                }
                if (parcelBuildings.Count == 0)
                {
                    // Keep every frontage-deficient or terrain-constrained lot
                    // explicit in the plan instead of leaving an unexplained hole.
                    unbuilt++;
                    parcels.Add(new Parcel(parcelId, piece.Block.Id, draft.District, orderedCells,
                        TraceOutline(orderedCells), Distance(draft.Cells, input.Center), true,
                        !roadFrontage ? "no_road_frontage_open_lot"
                            : draft.Cells.Count < 16 ? "incidental_nonbuildable_sliver" : "shared_courtyard_or_unbuildable_lot",
                        roadFrontage));
                    continue;
                }
                parcels.Add(new Parcel(parcelId, piece.Block.Id, draft.District, orderedCells,
                    TraceOutline(orderedCells), Distance(draft.Cells, input.Center), false, "", roadFrontage));
            }
        }

        // Make party-wall metadata reciprocal: both adjoining building
        // footprints declare their wall segment, which keeps downstream room
        // and facade assemblers from trying to draw two exterior walls there.
        var blockForParcel = parcels.ToDictionary(parcel => parcel.Id, parcel => parcel.BlockId, StringComparer.Ordinal);
        var ownerByCell = new Dictionary<Vector2I, int>();
        for (int i = 0; i < buildings.Count; i++)
            foreach (var cell in buildings[i].FootprintCells) ownerByCell[cell] = i;
        for (int i = 0; i < buildings.Count; i++)
        {
            var building = buildings[i];
            if (!blockForParcel.TryGetValue(building.ParcelId, out var blockId)) continue;
            var shared = building.FootprintCells.Where(cell => Neighbors(cell).Any(neighbor =>
                ownerByCell.TryGetValue(neighbor, out int other) && other != i
                && blockForParcel.GetValueOrDefault(buildings[other].ParcelId) == blockId))
                .OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
            // The neighboring roofs are unknown during parcel subdivision.
            // Recheck the south sightline once every footprint is fixed.
            var entrance = building.Entrance;
            if (RoofRisk(entrance.DoorCell, occupiedFootprints) > 0)
            {
                var yards = parcels.First(p => p.Id == building.ParcelId).Cells
                    .Where(c => !occupiedFootprints.Contains(c)).ToHashSet();
                var alternative = MakeEntrance(yards, building.FootprintCells.ToHashSet(),
                    roadCells, building.ParcelId, occupiedFootprints);
                if (alternative is not null && RoofRisk(alternative.DoorCell, occupiedFootprints)
                        < RoofRisk(entrance.DoorCell, occupiedFootprints))
                    entrance = alternative with { Id = entrance.Id };
            }
            buildings[i] = building with { SharedWallCells = shared, Entrance = entrance };
        }

        return new Plan(input.Seed, parcels, buildings, input.Roads,
            new Validation(invalidBlocks, invalidParcels, unbuilt, overlapping, invalidEntrances, disconnected)
            {
                BuildingsOnRoads = buildingsOnRoads,
                BuildingsOnBlockedTerrain = buildingsOnBlockedTerrain,
                StrandedBuildings = strandedBuildings,
                RoadCrossings = roadCrossings,
                SkippedSlivers = skippedSlivers,
            })
        {
            RoadCells = roadCells.Keys.ToHashSet(),
            BlockedTerrainCells = blockedTerrain,
            ReservedCells = occupiedFootprints.Concat(buildings.SelectMany(b =>
                b.Entrance.RouteToRoad.SkipLast(1))).ToHashSet(),
        };
    }

    /// <summary>
    /// A compact, deterministic reference street for reviewing the footprint
    /// grammar at the same 32px construction scale used by the town renderer.
    /// Footprints, doors, rooms and collision are all represented by the same
    /// Building records consumed by the seeded generator and renderer.
    /// </summary>
    public static Plan GenerateReferenceStreet(int seed, IReadOnlyList<RoadEdge> referenceRoads)
    {
        ArgumentNullException.ThrowIfNull(referenceRoads);
        if (referenceRoads.Count != 4) throw new ArgumentException("Reference street needs four matching road edges.", nameof(referenceRoads));
        var roads = referenceRoads;
        var road = roads[0];
        var roadCells = BuildRoadMask(roads);
        var parcels = new List<Parcel>();
        var buildings = new List<Building>();

        AddBuilding("reference-shop-west", District.Market, BuildingUse.Shop, FootprintShape.Rectangle,
            Rectangle(9, 14, 4, 7), "shop_west", 10, 20, "sales", "stock");
        AddBuilding("reference-shop-east", District.Market, BuildingUse.Shop, FootprintShape.Rectangle,
            Rectangle(13, 14, 4, 7), "shop_east", 15, 20, "sales", "stock");
        // The inn's rear arm turns west from its street-facing common room.
        var inn = Rectangle(20, 12, 8, 9);
        foreach (var cell in Rectangle(24, 12, 4, 5)) inn.Remove(cell);
        AddBuilding("reference-inn", District.Market, BuildingUse.Inn, FootprintShape.L,
            inn, "inn", 22, 20, "common_room", "sleeping");
        // North bar and two side wings leave a genuinely empty 4x5-cell court.
        var workshop = Rectangle(32, 12, 10, 10);
        foreach (var cell in Rectangle(35, 17, 4, 5)) workshop.Remove(cell);
        AddBuilding("reference-workshop", District.Craft, BuildingUse.Workshop, FootprintShape.U,
            workshop, "workshop", 34, 21, "workshop", "tool_store");

        for (int index = 0; index < buildings.Count; index++)
        {
            var building = buildings[index];
            var shared = building.FootprintCells.Where(cell => Neighbors(cell).Any(neighbor =>
                    buildings.Where((_, other) => other != index)
                        .Any(other => other.FootprintCells.Contains(neighbor))))
                .OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
            buildings[index] = building with { SharedWallCells = shared };
        }

        return new Plan(seed, parcels, buildings, roads,
            new Validation(0, 0, 0, 0, 0, 0))
        {
            RoadCells = roadCells.Keys.ToHashSet(),
            ReservedCells = buildings.SelectMany(building => building.FootprintCells
                .Concat(building.Entrance.RouteToRoad.Take(building.Entrance.RouteToRoad.Count - 1)))
                .Concat(Rectangle(35, 17, 4, 5)).ToHashSet(),
        };

        void AddBuilding(string id, District district, BuildingUse use, FootprintShape shape,
            HashSet<Vector2I> footprint, string parcelId, int doorX, int doorY,
            string roomA, string roomB)
        {
            var ordered = footprint.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
            // Adjacent shop parcels share a boundary but never a cell.
            var parcelCells = ordered;
            parcels.Add(new Parcel(parcelId, "block-000", district, parcelCells,
                TraceOutline(parcelCells), 0, false, "", true));
            var door = new Vector2I(doorX, doorY);
            var interior = door + Vector2I.Up;
            var outside = door + Vector2I.Down;
            var route = roadCells.ContainsKey(outside + Vector2I.Down)
                ? new[] { outside, outside + Vector2I.Down }
                : new[] { outside, outside + Vector2I.Down, outside + Vector2I.Down * 2 };
            var entrance = new Entrance($"e-{id}", door, interior, route, road.Id);
            // Disjoint room ownership exactly covers footprint cells. The cut is
            // made along X for bars and along Y for turned wings; the courtyard
            // never enters a room because it is absent from the footprint.
            bool splitX = shape == FootprintShape.Rectangle;
            int split = splitX ? (footprint.Min(cell => cell.X) + footprint.Max(cell => cell.X)) / 2
                : (footprint.Min(cell => cell.Y) + footprint.Max(cell => cell.Y)) / 2;
            var rooms = new[]
            {
                new Room("main", roomA, ordered.Where(cell => splitX ? cell.X <= split : cell.Y >= split).ToArray()),
                new Room("rear", roomB, ordered.Where(cell => splitX ? cell.X > split : cell.Y < split).ToArray()),
            }.Where(room => room.Cells.Count > 0).ToArray();
            buildings.Add(new Building(id, parcelId, district, use, shape, ordered,
                CollisionComponents(footprint), rooms, entrance, Professions(use)));
        }
    }

    private static List<LotDraft> Subdivide(string blockId, string parcelPrefix, HashSet<Vector2I> cells,
        IReadOnlyDictionary<Vector2I, string> roadCells, Random random, int targetLotCells)
    {
        var result = new List<LotDraft>();
        int minX = cells.Min(p => p.X), maxX = cells.Max(p => p.X);
        int minY = cells.Min(p => p.Y), maxY = cells.Max(p => p.Y);
        // Repeated road-facing cuts create irregular lots without allowing a
        // narrow sliver to become a legal parcel. Each slice gets a few smooth,
        // bounded bends rather than independent per-row/per-cell jitter.
        // Split generous blocks into narrow, buildable streetfront lots. The
        // central block keeps a larger candidate for its public square.
        int desired = Math.Clamp((cells.Count + targetLotCells / 2) / targetLotCells, 1, 12);
        if (targetLotCells <= 52 && cells.Count > 100 && random.NextDouble() < .20) desired++;
        var pending = new List<HashSet<Vector2I>> { cells };
        while (pending.Count < desired)
        {
            int index = pending.Select((set, i) => (set, i)).OrderByDescending(x => x.set.Count).First().i;
            var source = pending[index];
            bool vertical = (source.Max(p => p.X) - source.Min(p => p.X)) >= (source.Max(p => p.Y) - source.Min(p => p.Y));
            if (!TrySlice(source, vertical, roadCells, random, out var a, out var b)
                && !TrySlice(source, !vertical, roadCells, random, out a, out b)) break;
            pending.RemoveAt(index); pending.Add(a); pending.Add(b);
        }
        int order = 0;
        foreach (var cellsInLot in pending.OrderBy(set => set.Min(p => p.Y)).ThenBy(set => set.Min(p => p.X)))
            result.Add(new LotDraft(blockId, parcelPrefix, cellsInLot.OrderBy(p => p.Y).ThenBy(p => p.X).ToList(), order++));
        return result;
    }

    private static bool TrySlice(HashSet<Vector2I> source, bool vertical,
        IReadOnlyDictionary<Vector2I, string> roadCells, Random random,
        out HashSet<Vector2I> first, out HashSet<Vector2I> second)
    {
        first = new HashSet<Vector2I>(); second = new HashSet<Vector2I>();
        int axisMin = vertical ? source.Min(p => p.X) : source.Min(p => p.Y);
        int axisMax = vertical ? source.Max(p => p.X) : source.Max(p => p.Y);
        int crossMin = vertical ? source.Min(p => p.Y) : source.Min(p => p.X);
        int crossMax = vertical ? source.Max(p => p.Y) : source.Max(p => p.X);
        if (axisMax - axisMin < 10 || crossMax - crossMin < 5) return false;
        int bend = Math.Clamp((axisMax - axisMin) / 20, 0, 2);
        int[] controls = [0, random.Next(-bend, bend + 1), random.Next(-bend, bend + 1), 0];
        int crossLength = crossMax - crossMin + 1;
        var offsets = new int[crossLength];
        for (int index = 0; index < crossLength; index++)
        {
            float t = crossLength <= 1 ? 0f : index / (float)(crossLength - 1);
            float segment = t * 3f;
            int control = Math.Min(2, (int)segment);
            offsets[index] = Math.Clamp((int)MathF.Round(Mathf.Lerp(controls[control], controls[control + 1], segment - control)), -bend, bend);
        }
        // Try several coherent parallel cuts before abandoning this axis.
        // Concave blocks may make a centered cut disconnected or leave one
        // half without frontage; moving the whole cut preserves legible lots.
        double firstRatio = .43 + random.NextDouble() * .14;
        double[] ratios = [firstRatio, .37, .63, .50];
        foreach (double ratio in ratios)
        {
            first.Clear(); second.Clear();
            int cut = axisMin + (int)((axisMax - axisMin + 1) * ratio);
            foreach (var cell in source)
            {
                int across = (vertical ? cell.Y : cell.X) - crossMin;
                int boundary = cut + offsets[Math.Clamp(across, 0, offsets.Length - 1)];
                if ((vertical ? cell.X : cell.Y) < boundary) first.Add(cell); else second.Add(cell);
            }
            if (first.Count >= 30 && second.Count >= 30 && IsConnected(first) && IsConnected(second)
                && TouchesRoad(first, roadCells) && TouchesRoad(second, roadCells)) return true;
        }
        first.Clear(); second.Clear();
        return false;
    }

    private static bool TouchesRoad(IEnumerable<Vector2I> cells, IReadOnlyDictionary<Vector2I, string> roadCells) =>
        cells.Any(cell => Neighbors(cell).Any(roadCells.ContainsKey));

    internal static bool HasRectangle(IEnumerable<Vector2I> cells, int width, int height)
    {
        var set = cells.ToHashSet();
        if (set.Count < width * height) return false;
        foreach (var cell in set)
        {
            bool fits = true;
            for (int y = 0; y < height && fits; y++)
            for (int x = 0; x < width; x++)
                if (!set.Contains(cell + new Vector2I(x, y))) { fits = false; break; }
            if (fits) return true;
        }
        return false;
    }

    private static District AssignDistrict(Vector2 blockCenter, Vector2 center, int seed, string blockId)
    {
        float distance = blockCenter.DistanceTo(center);
        float angle = Mathf.PosMod((blockCenter - center).Angle(), Mathf.Tau);
        float edgeNoise = (StableRoll(seed, blockId) - .5f) * .18f;
        if (distance < 8f) return District.Civic;
        if (distance < 19f)
        {
            if (angle > Mathf.Tau * .84f || angle < Mathf.Tau * .12f) return District.Market;
            if (angle > Mathf.Tau * .34f + edgeNoise && angle < Mathf.Tau * .61f + edgeNoise) return District.Craft;
            return District.Residential;
        }
        if (distance > 31f) return District.Fringe;
        return angle > Mathf.Tau * .31f && angle < Mathf.Tau * .60f ? District.Craft : District.Residential;
    }

    private static bool TryCreateBuilding(TownInput input, LotDraft lot, string parcelId, Random random,
        HashSet<Vector2I> occupied, HashSet<Vector2I> occupiedFootprints, IReadOnlyDictionary<Vector2I, string> roadCells,
        HashSet<Vector2I> blockedTerrain, int buildingIndex, out Building building)
    {
        building = null!;
        var parcelBuildable = lot.Cells.Where(p => !roadCells.ContainsKey(p) && !blockedTerrain.Contains(p)).ToHashSet();
        parcelBuildable.ExceptWith(occupied);
        // At this camera angle five empty rows provide 110 screen pixels
        // for the southern neighbor's wall and roof. Party walls across X
        // remain legal. Keep the setback walkable when routing entrances.
        var sites = parcelBuildable.Where(p => !Enumerable.Range(-5, 11)
            .Any(dy => occupiedFootprints.Contains(p + new Vector2I(0, dy)))).ToHashSet();
        if (sites.Count < 25) return false;
        int minX = sites.Min(p => p.X), maxX = sites.Max(p => p.X);
        int minY = sites.Min(p => p.Y), maxY = sites.Max(p => p.Y);
        int width = maxX - minX + 1, height = maxY - minY + 1;
        if (width < 4 || height < 4) return false;

        var role = ChooseUse(lot.District, random);
        var preferred = ChooseShape(lot.District, role, random);
        var shapes = new[] { preferred, FootprintShape.Rectangle, FootprintShape.L, FootprintShape.U, FootprintShape.MultiRoom }.Distinct().ToArray();
        var viable = new List<(FootprintShape Shape, HashSet<Vector2I> Cells, Entrance Entrance, Vector2I[] Shared)>();
        bool favorPartyWalls = lot.District is District.Civic or District.Market or District.Craft;
        foreach (var shape in shapes)
        {
            int shapeViable = 0;
            bool civic = lot.District is District.Civic or District.Commons;
            // Buildings read at town scale: ordinary street fronts span five to
            // eight 32px tiles and extend five to seven tiles into the parcel.
            // Civic buildings get a visibly larger footprint and room for halls.
            int minW = civic ? 7 : role == BuildingUse.Shop ? 4 : 5;
            int minH = civic ? 6 : 5;
            int maxW = Math.Min(civic ? 12 : role == BuildingUse.Workshop ? 10 : 8, width);
            int maxH = Math.Min(civic ? 10 : role is BuildingUse.Inn or BuildingUse.Workshop ? 9 : 7, height);
            if (maxW < minW || maxH < minH) continue;
            // Enumerate real templates only. No parcel clipping is allowed to
            // silently change an L/U/rectangle into an unrelated silhouette.
            for (int h = maxH; h >= minH; h--)
            for (int w = maxW; w >= minW; w--)
            {
                var offsets = BuildShape(0, 0, w, h, shape);
                if (offsets.Count < (civic ? 36 : 25)) continue;
                var maxYAnchor = maxY - h + 1; var maxXAnchor = maxX - w + 1;
                if (maxYAnchor < minY || maxXAnchor < minX) continue;
                int yStart = minY + random.Next(maxYAnchor - minY + 1);
                int xStart = minX + random.Next(maxXAnchor - minX + 1);
                foreach (var (x, y) in Anchors(xStart, yStart, minX, minY, maxXAnchor, maxYAnchor))
                {
                    var footprint = offsets.Select(p => p + new Vector2I(x, y)).ToHashSet();
                    if (footprint.Any(p => !sites.Contains(p))) continue;
                    var shared = favorPartyWalls
                        ? footprint.Where(cell => Neighbors(cell).Any(occupiedFootprints.Contains)).OrderBy(p => p.Y).ThenBy(p => p.X).ToArray()
                        : Array.Empty<Vector2I>();
                    var entrance = MakeEntrance(parcelBuildable, footprint, roadCells, parcelId);
                    if (entrance is null) continue;
                    viable.Add((shape, footprint, entrance, shared));
                    if (++shapeViable >= 8) break;
                }
                if (shapeViable >= 8) break;
            }
        }
        if (viable.Count == 0) return false;

        // The frontage determines what can fit. Give the selected profession its
        // intended plan when legal, then rank viable positions along that street.
        var matching = viable.Where(c => c.Shape == preferred).ToArray();
        var pool = matching.Length > 0 ? matching.AsEnumerable() : viable;
        var ranked = pool.OrderByDescending(c => c.Shared.Length)
            .ThenBy(c => c.Entrance.RouteToRoad.Count)
            .ThenByDescending(c => c.Cells.Count).Take(3).ToArray();
        var chosen = ranked[random.Next(ranked.Length)];
        // A seven-bay U has two narrow wings and a three-bay court.
        // Transfer one bay to the entry wing only if the whole strip is
        // buildable and the centred portal still has street access. Do this
        // after lot selection so the neighbouring lots keep their identities.
        if (chosen.Shape == FootprintShape.U)
        {
            int west = chosen.Cells.Min(p => p.X), east = chosen.Cells.Max(p => p.X);
            int south = chosen.Cells.Max(p => p.Y);
            var door = chosen.Entrance.DoorCell;
            if (east - west == 6 && door.Y == south)
            {
                int column = door.X < west + 3 ? west + 2 : east - 2;
                var wing = chosen.Cells.ToHashSet();
                for (int y = south; y >= minY; y--)
                    if (!wing.Add(new Vector2I(column, y))) break;
                if (wing.All(sites.Contains) &&
                    MakeEntrance(parcelBuildable, wing, roadCells, parcelId) is { } access &&
                    wing.Contains(access.DoorCell + Vector2I.Left) &&
                    wing.Contains(access.DoorCell + Vector2I.Right))
                {
                    chosen.Cells = wing;
                    chosen.Entrance = access;
                }
            }
        }
        var roomCells = MakeRooms(chosen.Cells, chosen.Shape, role);
        var groups = CollisionComponents(chosen.Cells);
        building = new Building($"b-{parcelId}-{buildingIndex:D2}", parcelId, lot.District, role, chosen.Shape,
            chosen.Cells.OrderBy(p => p.Y).ThenBy(p => p.X).ToArray(), groups, roomCells,
            chosen.Entrance, Professions(role)) { SharedWallCells = chosen.Shared };
        return true;
    }

    private static IEnumerable<(int X, int Y)> Anchors(int xStart, int yStart,
        int minX, int minY, int maxX, int maxY)
    {
        // Start near a stable pseudo-random point, then cover every legal anchor
        // exactly once in row-major order. Small blocks remain inexpensive.
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            int xx = minX + Mathf.PosMod(x - xStart, maxX - minX + 1);
            int yy = minY + Mathf.PosMod(y - yStart, maxY - minY + 1);
            yield return (xx, yy);
        }
    }

    private static FootprintShape ChooseShape(District district, BuildingUse use, Random random)
    {
        // Give characteristic uses a matching plan often enough that the town
        // has legible examples across ordinary seeds, while preserving variety.
        if (use == BuildingUse.Inn && random.NextDouble() < .58) return FootprintShape.L;
        if (use == BuildingUse.Workshop && random.NextDouble() < .52) return FootprintShape.U;
        if (use == BuildingUse.Shop && random.NextDouble() < .72) return FootprintShape.Rectangle;
        return district switch
        {
            District.Civic => random.NextDouble() < .62 ? FootprintShape.U : FootprintShape.MultiRoom,
            District.Market => random.NextDouble() < .22 ? FootprintShape.U : random.NextDouble() < .35 ? FootprintShape.L : random.NextDouble() < .54 ? FootprintShape.MultiRoom : FootprintShape.Rectangle,
            District.Craft => random.NextDouble() < .36 ? FootprintShape.L : FootprintShape.Rectangle,
            District.Residential => random.NextDouble() < .30 ? FootprintShape.L : random.NextDouble() < .32 ? FootprintShape.MultiRoom : FootprintShape.Rectangle,
            _ => FootprintShape.Rectangle,
        };
    }

    private static HashSet<Vector2I> BuildShape(int x, int y, int w, int h, FootprintShape shape)
    {
        var cells = Rectangle(x, y, w, h);
        // Each occupied arm must accommodate an interior aisle and furnishing.
        int cutW = Math.Max(2, w / 2), cutH = Math.Max(2, h / 2);
        switch (shape)
        {
            case FootprintShape.L:
                foreach (var p in Rectangle(x + cutW, y + cutH, w - cutW, h - cutH)) cells.Remove(p);
                break;
            case FootprintShape.U:
                int side = Math.Max(2, (w + 1) / 3), baseDepth = Math.Max(2, h / 2);
                foreach (var p in Rectangle(x + side, y, w - 2 * side, h - baseDepth)) cells.Remove(p);
                break;
            case FootprintShape.MultiRoom:
                // A central hall plus two wings creates a connected compound
                // while preserving a legible outer silhouette.
                int wing = Math.Max(2, w / 3);
                cells = Rectangle(x, y, wing, h);
                foreach (var p in Rectangle(x + wing, y, w - wing, Math.Max(2, h / 2))) cells.Add(p);
                break;
        }
        // Place the widest wall toward the street facade, with wings and courts behind it.
        return shape == FootprintShape.Rectangle ? cells
            : cells.Select(cell => new Vector2I(cell.X, 2 * y + h - 1 - cell.Y)).ToHashSet();
    }

    private static List<Room> MakeRooms(HashSet<Vector2I> footprint, FootprintShape shape, BuildingUse use)
    {
        var cells = footprint.OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
        int minX = cells.Min(p => p.X), maxX = cells.Max(p => p.X), minY = cells.Min(p => p.Y), maxY = cells.Max(p => p.Y);
        string main = use switch { BuildingUse.Hall => "council", BuildingUse.Inn => "common_room", BuildingUse.Shop => "sales_floor", BuildingUse.Workshop => "workshop", BuildingUse.Storehouse => "storage", BuildingUse.Shrine => "sanctuary", BuildingUse.Guardhouse => "barracks", _ => "living" };
        var rooms = new List<Room>();
        if (shape == FootprintShape.Rectangle)
        {
            int split = (minX + maxX) / 2;
            rooms.Add(new Room("main", main, cells.Where(p => p.X <= split).ToArray()));
            rooms.Add(new Room("rear", use == BuildingUse.Home ? "sleeping" : "service", cells.Where(p => p.X > split).ToArray()));
        }
        else
        {
            rooms.Add(new Room("hall", main, cells.Where(p => p.Y >= (minY + maxY) / 2).ToArray()));
            rooms.Add(new Room("wing", use == BuildingUse.Home ? "sleeping" : "service", cells.Where(p => p.Y < (minY + maxY) / 2).ToArray()));
        }
        return rooms.SelectMany(room => ConnectedComponents(room.Cells.ToHashSet())
            .Select((part, index) => new Room($"{room.Id}-{index}", room.Function,
                part.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray()))).ToList();
    }

    private static int RoofRisk(Vector2I door, HashSet<Vector2I> roofs)
    {
        // Six projected rows cover most two-storey walls and their ridge.
        int risk = 0;
        for (int x = -1; x <= 1; x++)
        for (int y = 1; y <= 6; y++)
            if (roofs.Contains(door + new Vector2I(x, y)))
            {
                risk += (x == 0 ? 5 : 1) * (7 - y);
                break;
            }
        return risk;
    }

    private static Entrance? MakeEntrance(HashSet<Vector2I> parcelCells, HashSet<Vector2I> footprint,
        IReadOnlyDictionary<Vector2I, string> roadCells, string id, HashSet<Vector2I>? roofs = null)
    {
        if (roadCells.Count == 0) return null;
        // Multi-source flood from every point where this parcel touches a road.
        // The resulting parent field guarantees a four-connected, road-free
        // approach through this parcel's own walkable cells.
        var next = new Dictionary<Vector2I, Vector2I>();
        var routeRoad = new Dictionary<Vector2I, (Vector2I Cell, string Id)>();
        var queue = new Queue<Vector2I>();
        foreach (var start in parcelCells.OrderBy(p => p.Y).ThenBy(p => p.X))
        {
            if (footprint.Contains(start)) continue;
            foreach (var neighbor in Neighbors(start))
            {
                if (!roadCells.TryGetValue(neighbor, out var roadId)) continue;
                if (!next.TryAdd(start, neighbor)) continue;
                routeRoad[start] = (neighbor, roadId);
                queue.Enqueue(start);
            }
        }
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var neighbor in Neighbors(current))
            {
                if (!parcelCells.Contains(neighbor) || footprint.Contains(neighbor) || next.ContainsKey(neighbor)) continue;
                next[neighbor] = current;
                routeRoad[neighbor] = routeRoad[current];
                queue.Enqueue(neighbor);
            }
        }

        var candidates = new List<(Vector2I Door, Vector2I Interior, Vector2I Outside, int Length, float CenterOffset)>();
        var southRows = footprint.Where(cell => !footprint.Contains(cell + Vector2I.Down))
            .GroupBy(cell => cell.Y)
            .ToDictionary(group => group.Key, group => group.Select(cell => cell.X).Order().ToArray());
        foreach (var door in footprint.OrderBy(p => p.Y).ThenBy(p => p.X))
        {
            Vector2I outward = Vector2I.Down;
            var outside = door + outward;
            var interior = door - outward;
            if (!footprint.Contains(interior)) continue;
            // Streetfront buildings can open directly onto the road, without
            // sacrificing an extra row of lot cells for an artificial setback.
            if (roadCells.TryGetValue(outside, out var street)) routeRoad[outside] = (outside, street);
            else if (!next.ContainsKey(outside)) continue;
            int length = 0;
            var cursor = outside;
            while (next.TryGetValue(cursor, out var following) && !roadCells.ContainsKey(cursor))
            { length++; cursor = following; if (length > parcelCells.Count) break; }
            if (length > parcelCells.Count) continue;
            float centerOffset = 0f;
            if (southRows.TryGetValue(door.Y, out var row))
            {
                int left = door.X, right = door.X;
                while (Array.BinarySearch(row, left - 1) >= 0) left--;
                while (Array.BinarySearch(row, right + 1) >= 0) right++;
                centerOffset = Math.Abs(door.X - (left + right) * .5f);
            }
            // Keep the actual contiguous south wall run available for centering;
            // the footprint's bounding box is misleading for L and U forms.
            candidates.Add((door, interior, outside, length, centerOffset));
        }
        // Exterior doors always open south (+Y). If a legal south wall cannot
        // reach a street through this lot, reject this placement so the caller
        // can try another footprint or anchor instead of rotating the entrance.
        if (candidates.Count == 0) return null;
        // Prefer the shortest street approach first, then center the doorway on
        // its contiguous south wall run, but allow a two-cell route tolerance
        // so entrances stay centered on blank frontages instead of hugging edges.
        int shortestSouthRoute = candidates.Min(candidate => candidate.Length);
        var best = candidates.Where(candidate => candidate.Length <= shortestSouthRoute + 2)
            .OrderBy(candidate => roofs is null ? 0 : RoofRisk(candidate.Door, roofs))
            .ThenBy(candidate => candidate.CenterOffset).ThenBy(candidate => candidate.Length)
            .ThenBy(candidate => candidate.Door.X).ThenBy(candidate => candidate.Door.Y).First();
        var chosen = best;
        var terminal = routeRoad[chosen.Outside];
        var route = new List<Vector2I> { chosen.Outside };
        var at = chosen.Outside;
        var guard = 0;
        while (next.TryGetValue(at, out var following) && !roadCells.ContainsKey(at) && guard++ <= parcelCells.Count)
        { at = following; route.Add(at); }
        if (!roadCells.ContainsKey(route[^1])) route.Add(terminal.Cell);
        return new Entrance($"e-{id}", chosen.Door, chosen.Interior, route, terminal.Id);
    }

    private static bool ValidateEntrance(Entrance entrance, IReadOnlyList<Vector2I> footprint) =>
        footprint.Contains(entrance.InteriorCell) && footprint.Contains(entrance.DoorCell)
        && entrance.DoorCell != entrance.InteriorCell
        && entrance.RouteToRoad.Count >= 1
        && entrance.InteriorCell == entrance.DoorCell + Vector2I.Up
        && entrance.RouteToRoad[0] == entrance.DoorCell + Vector2I.Down
        && Neighbors(entrance.DoorCell).Contains(entrance.InteriorCell)
        && Neighbors(entrance.DoorCell).Contains(entrance.RouteToRoad[0])
        && entrance.RouteToRoad.Zip(entrance.RouteToRoad.Skip(1), (a, b) => a.DistanceTo(b) == 1f).All(adjacent => adjacent);

    private static IReadOnlyList<Profession> Professions(BuildingUse use) => use switch
    {
        BuildingUse.Hall => [Profession.Steward, Profession.Guard],
        BuildingUse.Inn => [Profession.Innkeeper],
        BuildingUse.Shop => [Profession.Merchant],
        BuildingUse.Workshop => [Profession.Blacksmith, Profession.Carpenter, Profession.Mason],
        BuildingUse.Guardhouse => [Profession.Guard],
        BuildingUse.Shrine => [Profession.Healer],
        BuildingUse.Farmhouse => [Profession.Farmer, Profession.Laborer],
        _ => [Profession.Laborer],
    };

    private static BuildingUse ChooseUse(District district, Random random) => district switch
    {
        District.Civic => random.Next(3) switch { 0 => BuildingUse.Hall, 1 => BuildingUse.Shrine, _ => BuildingUse.Guardhouse },
        District.Market => random.Next(3) switch { 0 => BuildingUse.Shop, 1 => BuildingUse.Inn, _ => BuildingUse.Storehouse },
        District.Craft => random.Next(2) == 0 ? BuildingUse.Workshop : BuildingUse.Storehouse,
        District.Commons => random.Next(2) == 0 ? BuildingUse.Shrine : BuildingUse.Inn,
        District.Fringe => random.Next(2) == 0 ? BuildingUse.Farmhouse : BuildingUse.Home,
        _ => BuildingUse.Home,
    };

    private static IReadOnlyList<IReadOnlyList<Vector2I>> CollisionComponents(HashSet<Vector2I> cells)
    {
        // Each footprint tile is its own collision primitive. Keeping this
        // explicit allows the renderer to merge contiguous cells later.
        return cells.OrderBy(p => p.Y).ThenBy(p => p.X)
            .Select(cell => (IReadOnlyList<Vector2I>)new[] { cell }).ToArray();
    }

    private static HashSet<Vector2I> Rasterize(IReadOnlyList<Vector2> polygon)
    {
        var cells = new HashSet<Vector2I>();
        Vector2[] vertices = polygon.ToArray();
        int left = (int)MathF.Floor(polygon.Min(p => p.X)), right = (int)MathF.Ceiling(polygon.Max(p => p.X));
        int top = (int)MathF.Floor(polygon.Min(p => p.Y)), bottom = (int)MathF.Ceiling(polygon.Max(p => p.Y));
        if ((long)(right - left) * (bottom - top) > 1_000_000) return cells;
        for (int y = top; y < bottom; y++)
        for (int x = left; x < right; x++)
        {
            var center = new Vector2(x + .5f, y + .5f);
            // Use the same strict point-in-polygon convention as the independent
            // town audit. Cells whose centers lie exactly on a face boundary are
            // excluded rather than being inconsistently accepted by one rasterizer.
            if (PointInPolygon(center, polygon) && Geometry2D.IsPointInPolygon(center, vertices))
                cells.Add(new Vector2I(x, y));
        }
        return cells;
    }

    private static Dictionary<Vector2I, string> BuildRoadMask(IReadOnlyList<RoadEdge> roads, int gridWidth = 0, int gridHeight = 0)
    {
        var mask = new Dictionary<Vector2I, string>();
        foreach (var road in roads)
        {
            if (road.Width <= 0f) continue;
            for (int i = 1; i < RoadPoints(road).Count; i++)
            {
                var a = RoadPoints(road)[i - 1]; var b = RoadPoints(road)[i];
                // Match the town-road layer's cell coverage exactly, so the
                // footprint legality mask and visible street width agree.
                float radius = Math.Max(.71f, road.Width * .5f);
                int left = (int)MathF.Floor(Math.Min(a.X, b.X) - radius);
                int right = (int)MathF.Ceiling(Math.Max(a.X, b.X) + radius);
                int top = (int)MathF.Floor(Math.Min(a.Y, b.Y) - radius);
                int bottom = (int)MathF.Ceiling(Math.Max(a.Y, b.Y) + radius);
                for (int y = top; y < bottom; y++)
                for (int x = left; x < right; x++)
                {
                    var cell = new Vector2I(x, y);
                    if (gridWidth > 0 && (x < 0 || x >= gridWidth || y < 0 || y >= gridHeight)) continue;
                    if (CellDistanceSquaredToSegment(new Vector2(x + .5f, y + .5f), a, b) <= radius * radius)
                        mask.TryAdd(cell, road.Id);
                }
            }
        }
        return mask;
    }

    private static IReadOnlyList<Vector2> RoadPoints(RoadEdge road) => [road.A, road.B];

    private static HashSet<Vector2I> BuildBlockedTerrainMask(TownInput input)
    {
        var blocked = new HashSet<Vector2I>();
        if (input.TerrainCost is not { } costs || input.TerrainWidth <= 0 || input.TerrainHeight <= 0
            || costs.Count != input.TerrainWidth * input.TerrainHeight) return blocked;
        const float maximumBuildCost = 8f;
        for (int y = 0; y < input.TerrainHeight; y++)
        for (int x = 0; x < input.TerrainWidth; x++)
        {
            float cost = costs[y * input.TerrainWidth + x];
            if (!float.IsFinite(cost) || cost > maximumBuildCost) blocked.Add(new Vector2I(x, y));
        }
        return blocked;
    }

    public static bool IsRoadCell(IReadOnlyList<RoadEdge> roads, Vector2I cell) => BuildRoadMask(roads).ContainsKey(cell);

    private static float CellDistanceSquaredToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        var segment = b - a;
        float lengthSquared = segment.LengthSquared();
        if (lengthSquared <= .0001f) return point.DistanceSquaredTo(a);
        float t = Mathf.Clamp((point - a).Dot(segment) / lengthSquared, 0f, 1f);
        return point.DistanceSquaredTo(a + segment * t);
    }

    private static Vector2 PolygonCentroid(Block block)
    {
        var vertices = block.Polygon;
        float areaTwice = 0f, x = 0f, y = 0f;
        for (int i = 0; i < vertices.Count; i++)
        {
            var a = vertices[i]; var b = vertices[(i + 1) % vertices.Count];
            float cross = a.X * b.Y - b.X * a.Y;
            areaTwice += cross; x += (a.X + b.X) * cross; y += (a.Y + b.Y) * cross;
        }
        if (MathF.Abs(areaTwice) < .001f) return vertices.Aggregate(Vector2.Zero, (sum, p) => sum + p) / vertices.Count;
        return new Vector2(x / (3f * areaTwice), y / (3f * areaTwice));
    }

    private static float StableRoll(int seed, string value)
    {
        uint hash = 2166136261;
        foreach (char c in value) { hash ^= c; hash *= 16777619; }
        hash ^= unchecked((uint)seed); hash *= 16777619;
        return (hash & 0x00ffffff) / 16777216f;
    }

    private static bool PointInPolygon(Vector2 p, IReadOnlyList<Vector2> polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var a = polygon[i]; var b = polygon[j];
            if (((a.Y > p.Y) != (b.Y > p.Y)) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    private static IReadOnlyList<Vector2> TraceOutline(IReadOnlyList<Vector2I> cells)
    {
        // Trace cell edges instead of sorting boundary pixels by angle (which
        // would self-cross on concave and L-shaped parcels).
        var set = cells.ToHashSet();
        var edges = new Dictionary<Vector2, List<Vector2>>();
        void Edge(Vector2 a, Vector2 b) { if (!edges.TryGetValue(a, out var ends)) edges[a] = ends = new(); ends.Add(b); }
        foreach (var p in set)
        {
            float x = p.X, y = p.Y;
            if (!set.Contains(p + Vector2I.Up)) Edge(new(x, y), new(x + 1, y));
            if (!set.Contains(p + Vector2I.Right)) Edge(new(x + 1, y), new(x + 1, y + 1));
            if (!set.Contains(p + Vector2I.Down)) Edge(new(x + 1, y + 1), new(x, y + 1));
            if (!set.Contains(p + Vector2I.Left)) Edge(new(x, y + 1), new(x, y));
        }
        if (edges.Count == 0) return Array.Empty<Vector2>();
        var start = edges.Keys.OrderBy(p => p.Y).ThenBy(p => p.X).First();
        var outline = new List<Vector2> { start };
        var cursor = start;
        int edgeBudget = edges.Sum(pair => pair.Value.Count);
        Vector2? incoming = null;
        for (int guard = 0; guard <= edgeBudget; guard++)
        {
            if (!edges.TryGetValue(cursor, out var next) || next.Count == 0) break;
            Vector2 chosen;
            if (incoming is { } direction)
                chosen = next.OrderBy(point => TurnRank(direction, point - cursor))
                    .ThenBy(point => point.Y).ThenBy(point => point.X).First();
            else chosen = next.OrderBy(p => p.Y).ThenBy(p => p.X).First();
            incoming = chosen - cursor;
            next.Remove(chosen); cursor = chosen; outline.Add(cursor);
            if (cursor == start) break;
        }
        return outline;
    }

    private static int TurnRank(Vector2 incoming, Vector2 outgoing)
    {
        float cross = incoming.Cross(outgoing), dot = incoming.Dot(outgoing);
        if (cross > .5f) return 0; // right turn follows the outside at a touching corner
        if (dot > .5f) return 1;   // straight
        if (cross < -.5f) return 2; // left
        return 3;                    // reverse is only a last-resort malformed junction
    }

    private static List<Vector2I> ManhattanRoute(Vector2I start, Vector2I end)
    {
        var route = new List<Vector2I> { start };
        var cursor = start;
        while (cursor.X != end.X) { cursor = new Vector2I(cursor.X + Math.Sign(end.X - cursor.X), cursor.Y); route.Add(cursor); }
        while (cursor.Y != end.Y) { cursor = new Vector2I(cursor.X, cursor.Y + Math.Sign(end.Y - cursor.Y)); route.Add(cursor); }
        return route;
    }

    private static IEnumerable<Vector2I> RasterLine(Vector2 a, Vector2 b)
    {
        int x0 = (int)MathF.Round(a.X), y0 = (int)MathF.Round(a.Y), x1 = (int)MathF.Round(b.X), y1 = (int)MathF.Round(b.Y);
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1, dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1, error = dx + dy;
        while (true)
        {
            yield return new Vector2I(x0, y0);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * error;
            if (e2 >= dy) { error += dy; x0 += sx; }
            if (e2 <= dx) { error += dx; y0 += sy; }
        }
    }

    private static IEnumerable<Vector2I> Neighbors(Vector2I p)
    { yield return p + Vector2I.Up; yield return p + Vector2I.Right; yield return p + Vector2I.Down; yield return p + Vector2I.Left; }
    private static HashSet<Vector2I> Rectangle(int x, int y, int w, int h)
    { var cells = new HashSet<Vector2I>(); for (int yy = y; yy < y + h; yy++) for (int xx = x; xx < x + w; xx++) cells.Add(new Vector2I(xx, yy)); return cells; }
    private static float Distance(IEnumerable<Vector2I> cells, Vector2 point)
    { float x = (float)cells.Average(p => p.X + .5), y = (float)cells.Average(p => p.Y + .5); return new Vector2(x, y).DistanceTo(point); }
    private static float SignedArea(IReadOnlyList<Vector2> polygon)
    { float area = 0; for (int i = 0; i < polygon.Count; i++) { var a = polygon[i]; var b = polygon[(i + 1) % polygon.Count]; area += a.X * b.Y - b.X * a.Y; } return area * .5f; }
    private static bool IsConnected(HashSet<Vector2I> cells)
    {
        if (cells.Count == 0) return false;
        var seen = new HashSet<Vector2I>(); var queue = new Queue<Vector2I>(); queue.Enqueue(cells.First()); seen.Add(queue.Peek());
        while (queue.Count > 0) foreach (var n in Neighbors(queue.Dequeue())) if (cells.Contains(n) && seen.Add(n)) queue.Enqueue(n);
        return seen.Count == cells.Count;
    }

    private static List<HashSet<Vector2I>> ConnectedComponents(HashSet<Vector2I> cells)
    {
        var components = new List<HashSet<Vector2I>>();
        var unseen = cells.ToHashSet();
        while (unseen.Count > 0)
        {
            var start = unseen.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).First();
            var component = new HashSet<Vector2I> { start };
            var queue = new Queue<Vector2I>(); queue.Enqueue(start); unseen.Remove(start);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var neighbor in Neighbors(current))
                    if (unseen.Remove(neighbor)) { component.Add(neighbor); queue.Enqueue(neighbor); }
            }
            components.Add(component);
        }
        return components;
    }
}
