using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy.Application;

internal sealed record ProceduralTownExperiment(TownPlan Streets, Layout.Plan Layout)
{
    private readonly Layout.Plan _layout = TownShops.Assign(Layout);
    public Layout.Plan Layout { get => _layout; init => _layout = TownShops.Assign(value); }
    public const int Width = 80;
    public const int Height = 64;
    public const int TilePixels = 32;
    public const int GeneratorVersion = 9;
    internal TownCivicAxis? Axis { get; init; }
    internal TownDock[] Docks { get; init; } = [];
    public bool OnDeck(Vector2 point)
    {
        foreach (var dock in Docks)
            if (dock.Supports(point)) return true;
        return false;
    }
    public bool IsReferenceStreet { get; init; }

    /// <summary>Canonical four-road block used to review the house grammar at 32px per cell.</summary>
    public static ProceduralTownExperiment ReferenceStreet(int seed)
    {
        const int width = 56, height = 48;
        var nodes = new[] { new Vector2(8, 24), new Vector2(45, 24), new Vector2(45, 6), new Vector2(8, 6) };
        var roads = new[]
        {
            new TownRoad(TownRoadClass.Arterial, 0, 1, new[] { nodes[0], nodes[1] }),
            new TownRoad(TownRoadClass.Lane, 1, 2, new[] { nodes[1], nodes[2] }),
            new TownRoad(TownRoadClass.Secondary, 2, 3, new[] { nodes[2], nodes[3] }),
            new TownRoad(TownRoadClass.Lane, 3, 0, new[] { nodes[3], nodes[0] }),
        };
        var blockPoints = new[] { new Vector2(8, 6), new Vector2(45, 6), new Vector2(45, 24), new Vector2(8, 24) };
        var streets = new TownPlan(seed, new Vector2(26.5f, 15f), width, height,
            Enumerable.Repeat(1f, width * height).ToArray(), nodes, roads,
            new[] { new TownBlock(0, blockPoints, (45 - 8) * (24 - 6)) }, Array.Empty<TownExit>());
        var roadEdges = roads.Select((road, index) => new Layout.RoadEdge($"road-{index:D3}",
            road.Points[0], road.Points[1], (int)road.Class, road.Width)).ToArray();
        return new ProceduralTownExperiment(streets,
            ProceduralTownParcels.GenerateReferenceStreet(seed, roadEdges)) { IsReferenceStreet = true };
    }

    public static ProceduralTownExperiment Generate(int seed)
    {
        float[] terrain = AnalyzeTerrain(seed);
        // Repair the street plan on the same site first. Only move the study
        // site if the available terrain repeatedly prevents a viable town.
        for (int attempt = 0; attempt < 128; attempt++)
        {
            int routeSeed = attempt == 0 ? seed : SaltSeed(seed, attempt);
            if (attempt >= 4) terrain = AnalyzeTerrain(routeSeed);
            bool paired = new Random(routeSeed ^ 0x2A3518B).Next(2) == 0;
            var streets = paired
                ? ProceduralTownRoads.GenerateCourtyardVariant(routeSeed, Width, Height, terrain)
                : ProceduralTownRoads.Generate(routeSeed, Width, Height, terrain);
            var candidate = new ProceduralTownExperiment(streets, ProceduralTownParcels.Generate(streets));
            if (ProceduralTownAudit.ReviewFlags(candidate).Count == 0
                && ProceduralTownAudit.Verify(candidate).Count == 0)
            {
                var accepted = attempt == 0 ? candidate : PreserveSeed(candidate, seed);
                if (TownCivicAxis.Select(accepted.Layout) is not { } axis) continue;
                accepted = accepted with { Layout = axis.Assign(accepted.Layout), Axis = axis };
                if (ProceduralTownAudit.ReviewFlags(accepted).Count != 0) continue;
                return accepted with { Docks = TownDock.Plan(accepted) };
            }
        }
        throw new InvalidOperationException($"Could not find a valid town for seed {seed}.");
    }

    private static int SaltSeed(int seed, int attempt)
    {
        unchecked
        {
            uint value = (uint)seed + (uint)attempt * 0x9E3779B9u;
            value ^= value >> 16; value *= 0x7FEB352Du;
            value ^= value >> 15; value *= 0x846CA68Bu;
            value ^= value >> 16;
            return (int)value;
        }
    }

    private static ProceduralTownExperiment PreserveSeed(ProceduralTownExperiment candidate, int seed)
    {
        var original = candidate.Streets;
        var streets = new TownPlan(seed, original.Center, original.Width, original.Height,
            original.TerrainCost, original.Nodes, original.Roads, original.Blocks, original.Exits)
        { PairedCourts = original.PairedCourts };
        return new ProceduralTownExperiment(streets, candidate.Layout with { Seed = seed });
    }

    // Low-lying shore and higher ground alter the buildable outline. The
    // center and its road portals retain a contiguous playable envelope.
    private static float[] AnalyzeTerrain(int seed)
    {
        var terrain = new float[Width * Height];
        var random = new Random(seed ^ 0x23D2709);
        double phase = random.NextDouble() * Math.Tau;
        double bend = random.NextDouble() * Math.Tau;
        int bankSide = random.Next(4);
        int waterWidth = 4 + random.Next(7);
        bool waterfront = random.Next(4) != 0;
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            double coastDistance = bankSide switch
            {
                0 => x, 1 => Width - 1 - x, 2 => y, _ => Height - 1 - y,
            };
            double along = bankSide < 2 ? y : x;
            double shore = waterWidth + 3.8 * Math.Sin(along * .087 + phase) + 2.2 * Math.Cos(along * .19 + bend);
            int index = y * Width + x;
            if (waterfront && coastDistance < shore)
            {
                terrain[index] = 50f;
                continue;
            }

            double contours = Math.Sin(x * .083 + y * .048 + phase) * .31
                + Math.Cos(y * .123 - x * .057 + bend) * .22
                + Math.Sin(x * .19 - y * .066 + phase) * .13;
            double ridge = Math.Max(0, Math.Sin((x - y * .62) * .063 + bend) - .37) * 1.5;
            terrain[index] = (float)(1.6 + contours + ridge);
        }
        return terrain;
    }

    public string GeometryFingerprint(bool includeTerrain = true)
    {
        var snapshot = new StringBuilder();
        var culture = CultureInfo.InvariantCulture;
        snapshot.Append(Streets.Center.X.ToString("R", culture)).Append(',')
            .Append(Streets.Center.Y.ToString("R", culture)).Append('|');
        if (includeTerrain)
            foreach (float cost in Streets.TerrainCost)
                snapshot.Append(cost.ToString("R", culture)).Append(';');
        foreach (var road in Streets.Roads)
        {
            snapshot.Append((int)road.Class).Append(':').Append(road.StartNode).Append(':')
                .Append(road.EndNode).Append(':').Append(road.Width.ToString("R", culture)).Append('|');
            foreach (var point in road.Points)
                snapshot.Append(point.X.ToString("R", culture)).Append(',').Append(point.Y.ToString("R", culture)).Append(';');
        }
        foreach (var exit in Streets.Exits)
            snapshot.Append('E').Append(exit.Side).Append(':').Append(exit.ApproachPoint.X.ToString("R", culture))
                .Append(',').Append(exit.ApproachPoint.Y.ToString("R", culture)).Append(';');
        foreach (var block in Streets.Blocks)
        {
            snapshot.Append('B');
            foreach (var point in block.Polygon)
                snapshot.Append(point.X.ToString("R", culture)).Append(',').Append(point.Y.ToString("R", culture)).Append(';');
        }
        foreach (var parcel in Layout.Parcels)
        {
            snapshot.Append(parcel.Id).Append(':').Append((int)parcel.District).Append(':').Append(parcel.PublicUse).Append('|');
            foreach (var cell in parcel.Cells) AppendCell(cell);
        }
        foreach (var building in Layout.Buildings)
        {
            snapshot.Append(building.Id).Append((int)building.Shape).Append((int)building.Use).Append('|');
            foreach (var cell in building.FootprintCells) AppendCell(cell);
            foreach (var cell in building.SharedWallCells) AppendCell(cell);
            AppendCell(building.Entrance.DoorCell);
            AppendCell(building.Entrance.InteriorCell);
            foreach (var cell in building.Entrance.RouteToRoad) AppendCell(cell);
            foreach (var room in building.Rooms)
            {
                snapshot.Append(room.Function).Append('|');
                foreach (var cell in room.Cells) AppendCell(cell);
            }
            foreach (var job in building.SuggestedNpcProfessions) snapshot.Append('J').Append((int)job);
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot.ToString())));
        void AppendCell(Vector2I cell) => snapshot.Append(cell.X).Append(',').Append(cell.Y).Append(';');
    }
}

/// <summary>Independent checks on the actual plan and occupancy exported by the lab.</summary>
internal static class ProceduralTownAudit
{
    public static IReadOnlyList<string> Verify(ProceduralTownExperiment plan)
    {
        if (plan.IsReferenceStreet) return ProceduralTownReferenceAudit.Verify(plan);
        var errors = new List<string>();
        var streets = plan.Streets;
        if (!CheckRoadGraph(streets, errors)) errors.Add("Road graph has disconnected junctions");
        if (streets.Roads.Where(road => road.Class != TownRoadClass.Boundary).Select(road => road.Class).Distinct().Count() != 3)
            errors.Add("Missing arterial, secondary or lane road class");
        if (streets.Blocks.Count < 4) errors.Add("Fewer than four closed blocks");
        if (!plan.Layout.Validation.IsValid) errors.Add("Parcel generator reported invalid geometry");

        var blocks = streets.Blocks.ToDictionary(block => $"block-{block.Id:D3}", StringComparer.Ordinal);
        var parcels = plan.Layout.Parcels.ToDictionary(parcel => parcel.Id, StringComparer.Ordinal);
        var assigned = new HashSet<Vector2I>();
        var footprints = new HashSet<Vector2I>();
        var roadCells = StreetCells(streets);
        if (!Connected(roadCells)) errors.Add("Street paving has disconnected walkable cells");
        if (!roadCells.SetEquals(plan.Layout.RoadCells))
            errors.Add("Parcel and road geometry disagree about street occupancy");
        var plazas = parcels.Values.Where(parcel => parcel.PublicUse == "central_plaza").ToArray();
        if (plazas.Length != 1 || !Layout.HasRectangle(plazas[0].Cells.Where(c => !plan.Layout.ReservedCells.Contains(c)), 4, 4))
            errors.Add("Plan must contain one public square with a clear 4x4 fountain pad");
        foreach (var parcel in parcels.Values)
        {
            if (!blocks.TryGetValue(parcel.BlockId, out var block))
            {
                errors.Add($"Parcel {parcel.Id} has no closed block");
                continue;
            }
            Vector2[] polygon = block.Polygon.ToArray();
            if (parcel.Cells.Count < 12 || !Connected(parcel.Cells.ToHashSet())
                || parcel.Cells.Any(cell => !IsInside(cell, streets) || !assigned.Add(cell)
                    || roadCells.Contains(cell) || streets.TerrainCost[cell.Y * streets.Width + cell.X] >= 20f
                    || !Geometry2D.IsPointInPolygon((Vector2)cell + Vector2.One * .5f, polygon)))
                errors.Add($"Illegal or overlapping parcel {parcel.Id}");
            if ((!parcel.IsPublicSpace || parcel.PublicUse == "central_plaza")
                && !parcel.Cells.Any(cell => Directions.Any(direction => roadCells.Contains(cell + direction))))
                errors.Add($"Parcel has no street frontage {parcel.Id}");
        }

        foreach (var building in plan.Layout.Buildings)
        {
            if (!parcels.TryGetValue(building.ParcelId, out var lot))
            {
                errors.Add($"Building {building.Id} has no parcel");
                continue;
            }
            var own = building.FootprintCells.ToHashSet();
            if (own.Count < 12 || own.Any(cell => !lot.Cells.Contains(cell) || !footprints.Add(cell)
                    || roadCells.Contains(cell) || !IsInside(cell, streets)
                    || streets.TerrainCost[cell.Y * streets.Width + cell.X] >= 20f))
                errors.Add($"Illegal or overlapping building {building.Id}");
            if (!Connected(own) || building.Rooms.Count == 0
                || building.Rooms.Any(room => !Connected(room.Cells.ToHashSet()))
                || building.Rooms.Sum(room => room.Cells.Count) != own.Count
                || !building.Rooms.SelectMany(room => room.Cells).ToHashSet().SetEquals(own))
                errors.Add($"Broken room outline {building.Id}");
        }

        foreach (var building in plan.Layout.Buildings)
        {
            var entrance = building.Entrance;
            var path = entrance.RouteToRoad;
            if (path.Count == 0 || !Adjacent(entrance.DoorCell, path[0])
                || path[0] != entrance.DoorCell + Vector2I.Down
                || !Adjacent(entrance.DoorCell, entrance.InteriorCell)
                || entrance.InteriorCell != entrance.DoorCell + Vector2I.Up
                || !building.FootprintCells.Contains(entrance.InteriorCell)
                || !building.FootprintCells.Contains(entrance.DoorCell)
                || !roadCells.Contains(path[^1])
                || path.Take(path.Count - 1).Any(roadCells.Contains)
                || path.Any(cell => footprints.Contains(cell) || !IsInside(cell, streets)
                    || streets.TerrainCost[cell.Y * streets.Width + cell.X] >= 20f)
                || Enumerable.Range(1, path.Count - 1).Any(index => !Adjacent(path[index - 1], path[index])))
                errors.Add($"Entrance has no clear route to a road {building.Id}");
        }
        return errors;
    }

    public static IReadOnlyList<string> ReviewFlags(ProceduralTownExperiment town)
    {
        var flags = new List<string>();
        if (town.Layout.Buildings.Count < 8) flags.Add("Fewer than eight buildings in the study area");
        if (town.Layout.Buildings.Select(building => building.Shape).Distinct().Count() < 2)
            flags.Add("Fewer than two footprint families");
        if (town.Layout.Buildings.Select(building => building.Use).Distinct().Count() < 3)
            flags.Add("Fewer than three building uses");
        var privateLots = town.Layout.Parcels.Where(parcel => !parcel.IsPublicSpace && parcel.PublicUse.Length == 0).ToArray();
        int privateArea = privateLots.Sum(parcel => parcel.Cells.Count);
        int builtArea = town.Layout.Buildings.Sum(building => building.FootprintCells.Count);
        if (privateArea > 0 && builtArea / (float)privateArea < .28f)
            flags.Add("Built footprints cover less than 28% of private parcel area");
        var southFrontages = town.Layout.Buildings.Select(SouthFrontage).Order().ToArray();
        if (southFrontages.Length > 0 && southFrontages[southFrontages.Length / 2] is < 5 or > 8)
            flags.Add("Median south façade frontage is outside the 5–8 tile target");
        return flags;

        static int SouthFrontage(Layout.Building building)
        {
            if (building.FootprintCells.Count == 0) return 0;
            int southRow = building.FootprintCells.Max(cell => cell.Y);
            var xs = building.FootprintCells.Where(cell => cell.Y == southRow).Select(cell => cell.X).Order().ToArray();
            int longest = 0, run = 0, previous = int.MinValue;
            foreach (int x in xs)
            {
                run = x == previous + 1 ? run + 1 : 1;
                longest = Math.Max(longest, run);
                previous = x;
            }
            return longest;
        }
    }

    private static readonly Vector2I[] Directions = [Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right];

    private static bool CheckRoadGraph(TownPlan streets, List<string> errors)
    {
        var edges = streets.Roads.Where(road => road.Class != TownRoadClass.Boundary).ToArray();
        if (edges.Length == 0) return false;
        var byNode = new Dictionary<int, List<int>>();
        var usedLinks = new HashSet<(int, int)>();
        foreach (var road in edges)
        {
            int start = road.StartNode, end = road.EndNode;
            if (start < 0 || end < 0 || start >= streets.Nodes.Count || end >= streets.Nodes.Count
                || start == end || road.Points.Count != 2
                || road.Points[0].DistanceTo(streets.Nodes[start]) >= .002f
                || road.Points[1].DistanceTo(streets.Nodes[end]) >= .002f
                || !usedLinks.Add((Math.Min(start, end), Math.Max(start, end))))
            {
                errors.Add("Invalid, duplicate or unsplit edge in planar graph");
                continue;
            }
            if (!byNode.TryGetValue(start, out var first)) byNode[start] = first = [];
            if (!byNode.TryGetValue(end, out var second)) byNode[end] = second = [];
            first.Add(end);
            second.Add(start);
        }
        if (byNode.Count == 0) return false;
        var visited = new HashSet<int> { byNode.Keys.First() };
        var pending = new Queue<int>(visited);
        while (pending.TryDequeue(out int node))
            foreach (int neighbor in byNode[node])
                if (visited.Add(neighbor)) pending.Enqueue(neighbor);
        if (streets.Exits.Count == 0 || streets.Exits.Any(exit =>
                !visited.Any(node => streets.Nodes[node].DistanceTo(exit.ApproachPoint) < .002f)
                || !OnDryLand(exit.ApproachPoint)))
            errors.Add("Town approach does not join the dry connected road network");
        if (edges.Any(edge =>
                Enumerable.Range(0, Math.Max(1, Mathf.CeilToInt(edge.Points[0].DistanceTo(edge.Points[^1]) * 4f)) + 1)
                    .Any(sample => !OnDryLand(edge.Points[0].MoveToward(edge.Points[^1], sample * .25f)))))
            errors.Add("Street centerline crosses impassable terrain");

        for (int i = 0; i < edges.Length; i++)
        for (int j = i + 1; j < edges.Length; j++)
        {
            var a = edges[i];
            var b = edges[j];
            if (a.Points.Count != 2 || b.Points.Count != 2 || a.StartNode == b.StartNode
                || a.StartNode == b.EndNode || a.EndNode == b.StartNode || a.EndNode == b.EndNode) continue;
            if (Geometry2D.SegmentIntersectsSegment(a.Points[0], a.Points[1], b.Points[0], b.Points[1]).VariantType
                != Variant.Type.Nil)
            {
                errors.Add("Roads intersect without a shared junction");
                return false;
            }
        }
        return visited.Count == byNode.Count;

        bool OnDryLand(Vector2 point)
        {
            var cell = new Vector2I(Mathf.RoundToInt(point.X), Mathf.RoundToInt(point.Y));
            return IsInside(cell, streets) && streets.TerrainCost[cell.Y * streets.Width + cell.X] < 20f;
        }
    }

    public static HashSet<Vector2I> StreetCells(TownPlan streets)
    {
        var cells = new HashSet<Vector2I>();
        foreach (var road in streets.Roads.Where(road => road.Class != TownRoadClass.Boundary))
        for (int segment = 1; segment < road.Points.Count; segment++)
        {
            Vector2 a = road.Points[segment - 1], b = road.Points[segment];
            float reach = Math.Max(.71f, road.Width * .5f);
            for (int y = Math.Max(0, (int)MathF.Floor(Math.Min(a.Y, b.Y) - reach)); y < Math.Min(streets.Height, MathF.Ceiling(Math.Max(a.Y, b.Y) + reach)); y++)
            for (int x = Math.Max(0, (int)MathF.Floor(Math.Min(a.X, b.X) - reach)); x < Math.Min(streets.Width, MathF.Ceiling(Math.Max(a.X, b.X) + reach)); x++)
            {
                Vector2 center = new(x + .5f, y + .5f);
                if (streets.TerrainCost[y * streets.Width + x] < 20f
                    && Geometry2D.GetClosestPointToSegment(center, a, b).DistanceSquaredTo(center) <= reach * reach)
                    cells.Add(new Vector2I(x, y));
            }
        }
        return cells;
    }

    private static bool IsInside(Vector2I p, TownPlan roads) =>
        p.X >= 0 && p.Y >= 0 && p.X < roads.Width && p.Y < roads.Height;

    private static bool Adjacent(Vector2I a, Vector2I b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) == 1;

    private static bool Connected(HashSet<Vector2I> cells)
    {
        if (cells.Count == 0) return false;
        var seen = new HashSet<Vector2I> { cells.First() };
        var pending = new Queue<Vector2I>(seen);
        while (pending.TryDequeue(out var point))
            foreach (var direction in Directions)
            {
                var neighbor = point + direction;
                if (cells.Contains(neighbor) && seen.Add(neighbor)) pending.Enqueue(neighbor);
            }
        return cells.Count == seen.Count;
    }
}
