using AbyssalLegacy.Application;
using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Linq;

namespace AbyssalLegacy;

public enum SettlementDistrict { Core, Residential, Trade, Commons }

internal sealed record SettlementPlacement(OverworldTown Town, SettlementDistrict District);

internal static class SurfaceRegionPlan
{
    private static readonly (Vector2I Step, OverworldRegionExits Exit, OverworldRegionExits Return)[] Directions =
    [
        (Vector2I.Right, OverworldRegionExits.East, OverworldRegionExits.West),
        (Vector2I.Down, OverworldRegionExits.South, OverworldRegionExits.North),
        (Vector2I.Left, OverworldRegionExits.West, OverworldRegionExits.East),
        (Vector2I.Up, OverworldRegionExits.North, OverworldRegionExits.South),
    ];

    private sealed class SettlementMap
    {
        public readonly Dictionary<Vector2I, SettlementPlacement> Lots = [];
        public readonly Dictionary<Vector2I, OverworldRegionExits> Links = [];
        public readonly Dictionary<string, Rect2I> Territories = new(StringComparer.Ordinal);

        public void Connect(Vector2I here, Vector2I there,
            OverworldRegionExits outgoing, OverworldRegionExits incoming)
        {
            Links[here] = Links.GetValueOrDefault(here) | outgoing;
            Links[there] = Links.GetValueOrDefault(there) | incoming;
        }
    }

    private static readonly ConditionalWeakTable<OverworldState, SettlementMap> SettlementMaps = new();

    internal static SettlementPlacement? SettlementAt(OverworldState world, Vector2I sector) =>
        SettlementMaps.GetValue(world, PlanSettlementGrowth).Lots.GetValueOrDefault(sector);

    internal static OverworldRegionExits LocalDistrictExits(OverworldState world, Vector2I sector) =>
        SettlementMaps.GetValue(world, PlanSettlementGrowth).Links.GetValueOrDefault(sector);

    internal static OverworldRegionExits RoadExits(OverworldState world, Vector2I sector) =>
        (OverworldRegionExits)world.RoadExitsAt(sector) | LocalDistrictExits(world, sector);

    internal static IEnumerable<Vector2I> SettlementSectors(OverworldState world, string townId) =>
        SettlementMaps.GetValue(world, PlanSettlementGrowth).Lots
            .Where(entry => entry.Value.Town.Id == townId).Select(entry => entry.Key);

    // Rectangles are assigned once from immutable campaign geography and town IDs.
    // Dynamic monsters and town state deliberately do not participate.
    internal static bool InTerritory(OverworldState world, Vector2I sector) =>
        SettlementMaps.GetValue(world, PlanSettlementGrowth).Territories.Values.Any(area => area.HasPoint(sector));

    internal static Rect2I? Territory(OverworldState world, string townId)
    {
        if (!world.IsLargeWorld || !SettlementMaps.GetValue(world, PlanSettlementGrowth)
                .Territories.TryGetValue(townId, out var territory)) return null;
        return territory;
    }

    private static SettlementMap PlanSettlementGrowth(OverworldState world)
    {
        var plan = new SettlementMap();
        foreach (var town in world.Towns)
            plan.Lots[town.Position] = new SettlementPlacement(town, SettlementDistrict.Core);
        if (!world.IsLargeWorld || world.Geography is not { } geography) return plan;

        var reserved = world.GeographicSites.Select(site => site.Position)
            .Concat(world.BanditSites.Select(site => site.Position))
            .Append(world.Camp).Append(world.DragonLair.Position).ToHashSet();
        if (world.WatchSector is { } watch) reserved.Add(watch);
        if(world.GeographyVersion < 6) reserved.UnionWith(world.MonsterPacks.Select(p=>p.Position));
        var territoryReserved = reserved.Concat(world.Towns.Select(town => town.Position)).ToHashSet();
        var territoryClaims = new HashSet<Vector2I>();
        var samples = new SettlementTerrain(world, geography);
        if(world.GeographyVersion >= 6)
        {
        // Persisted town plans retain their original sector footprints before new
        // procedural territories are assigned around them.
        foreach (var town in world.Towns.OrderBy(town => town.Id, StringComparer.Ordinal))
        {
            if (world.StoredTerritory(town.Id) is not { } stored || !stored.HasPoint(town.Position)) continue;
            var points = RectCells(stored).ToArray();
            bool valid = points.Length > 0 && points.All(point => world.IsInBounds(point)
                && world.CellAt(point) is { Passable: true }
                && (point == town.Position || !territoryReserved.Contains(point))
                && !territoryClaims.Contains(point));
            if (!valid) continue;
            plan.Territories[town.Id] = stored;
            foreach (var point in points) territoryClaims.Add(point);
        }
        foreach (var town in world.Towns.OrderBy(town => town.Id, StringComparer.Ordinal))
        {
            if (plan.Territories.ContainsKey(town.Id)) continue;
            if (TryAssignTerritory(world, samples, town, territoryReserved, territoryClaims, out var rect))
            {
                plan.Territories[town.Id] = rect;
                foreach (var point in RectCells(rect)) territoryClaims.Add(point);
            }
        }
        // Assign constrained sites last. Never take land from an established
        // town or allow a smaller hamlet to displace a full-sized neighbor.
        foreach (var town in world.Towns.OrderBy(town => town.Id, StringComparer.Ordinal))
        {
            if (plan.Territories.ContainsKey(town.Id)) continue;
            if (!TryAssignTerritory(world, samples, town, territoryReserved, territoryClaims,
                out var rect, compact: true)) continue;
            plan.Territories[town.Id] = rect;
            foreach (var point in RectCells(rect)) territoryClaims.Add(point);
        }
        }
        // Give landlocked sites first access to their few viable neighbors.
        var startingOrder = world.Towns.OrderBy(town => Directions.Count(direction =>
            !reserved.Contains(town.Position + direction.Step)
            && !plan.Lots.ContainsKey(town.Position + direction.Step)
            && world.CellAt(town.Position + direction.Step) is { Passable: true }
            && samples.CanJoin(town.Position, direction.Step))).ToArray();
        foreach (SettlementDistrict district in new[] { SettlementDistrict.Trade, SettlementDistrict.Residential, SettlementDistrict.Commons })
        foreach (var town in startingOrder)
        {
            if (district == SettlementDistrict.Commons && town.Id is "town-firford" or "town-willowstead") continue;
            Vector2I best = default, parent = default;
            OverworldRegionExits exit = default, back = default;
            float bestScore = float.NegativeInfinity;
            foreach (var baseCell in plan.Lots.Where(entry => entry.Value.Town == town).Select(entry => entry.Key))
            foreach (var (step, outward, inward) in Directions)
            {
                Vector2I candidate = baseCell + step;
                if (plan.Territories.TryGetValue(town.Id, out var territory)
                    && !territory.HasPoint(candidate)) continue;
                if (plan.Territories.Any(entry => entry.Key != town.Id && entry.Value.HasPoint(candidate))) continue;
                if (reserved.Contains(candidate) || plan.Lots.ContainsKey(candidate)
                    || world.CellAt(candidate) is not { Passable: true } cell
                    || !samples.CanJoin(baseCell, step)) continue;
                float dry = samples.DryFraction(candidate);
                if (dry < (district == SettlementDistrict.Trade ? .60f : .73f)) continue;
                float distance = Math.Abs(candidate.X - town.Position.X) + Math.Abs(candidate.Y - town.Position.Y);
                var entrances = (OverworldRegionExits)world.RoadExitsAt(candidate);
                float access = entrances == OverworldRegionExits.None ? 0 : district == SettlementDistrict.Trade ? 5 : 1;
                float landscape = district == SettlementDistrict.Commons && cell.Biome == OverworldBiome.Meadow ? 2 : 0;
                float score = dry * 18 - distance * 4 + access + landscape
                    + ((unchecked(candidate.X * 73856093 ^ candidate.Y * 19349663 ^ world.Seed) & 255) / 256f);
                if (score <= bestScore) continue;
                best = candidate; parent = baseCell; exit = outward; back = inward;
                bestScore = score;
            }
            if (!float.IsFinite(bestScore)) continue;
            plan.Lots[best] = new SettlementPlacement(town, district);
            plan.Connect(parent, best, exit, back);
        }

        // Every sector in a reserved block belongs to its settlement. The legacy
        // growth pass above still chooses the best district anchors and routes.
        foreach (var town in startingOrder)
        {
            if (!plan.Territories.TryGetValue(town.Id, out var territory)) continue;
            foreach (var point in RectCells(territory))
            {
                if (!plan.Lots.ContainsKey(point))
                    plan.Lots[point] = new SettlementPlacement(town,
                        (StableHash(world.Seed, $"district:{town.Id}:{point.X}:{point.Y}") % 2 == 0)
                            ? SettlementDistrict.Residential : SettlementDistrict.Commons);
                foreach (var (step, outward, inward) in Directions.Take(2))
                    if (territory.HasPoint(point + step) && samples.CanJoin(point, step))
                        plan.Connect(point, point + step, outward, inward);
            }
        }

        // Where growth wraps around a block, add a second route instead of
        // making the player walk back through the center from every district.
        foreach (var (at, placement) in plan.Lots)
        foreach (var (step, exit, back) in Directions.Take(2))
            if (plan.Lots.GetValueOrDefault(at + step)?.Town == placement.Town
                && samples.CanJoin(at, step))
                plan.Connect(at, at + step, exit, back);
        return plan;
    }

    private static bool TryAssignTerritory(OverworldState world, SettlementTerrain samples,
        OverworldTown town, HashSet<Vector2I> fixedReservations, HashSet<Vector2I> claims, out Rect2I chosen, bool compact = false)
    {
        chosen = default;
        // Stable hash picks a preferred footprint class. Larger blocks are uncommon,
        // while dry connected candidates within that class are still ranked by quality.
        uint hash = StableHash(world.Seed, town.Id);
        var sizes = (hash % 20 == 0)
            ? new[] { new Vector2I(4, 3), new Vector2I(3, 3), new Vector2I(3, 2), new Vector2I(2, 2) }
            : (hash % 3 == 0)
                ? new[] { new Vector2I(3, 3), new Vector2I(3, 2), new Vector2I(2, 2) }
                : (hash % 2 == 0)
                    ? new[] { new Vector2I(3, 2), new Vector2I(3, 3), new Vector2I(2, 2) }
                    : new[] { new Vector2I(2, 2), new Vector2I(3, 2), new Vector2I(3, 3) };
        if (compact)
            sizes = [new(2, 2), new(2, 1), new(1, 2), new(1, 1)];
        foreach (var size in sizes)
        {
            float best = float.NegativeInfinity;
            foreach (int y in Enumerable.Range(town.Position.Y - size.Y + 1, size.Y))
            foreach (int x in Enumerable.Range(town.Position.X - size.X + 1, size.X))
            {
                var rect = new Rect2I(x, y, size.X, size.Y);
                if (!rect.HasPoint(town.Position)) continue;
                float drySum = 0;
                bool valid = true;
                foreach (var point in RectCells(rect))
                {
                    if ((point != town.Position && fixedReservations.Contains(point)) || claims.Contains(point)
                        || world.CellAt(point) is not { Passable: true }) { valid = false; break; }
                    float dry = samples.DryFraction(point);
                    if (point != town.Position && dry < (compact ? .52f : .73f)) { valid = false; break; }
                    drySum += dry;
                }
                if (!valid) continue;
                foreach (var point in RectCells(rect))
                foreach (var (step, _, _) in Directions.Take(2))
                {
                    var neighbor = point + step;
                    if (rect.HasPoint(neighbor) && !samples.CanJoin(point, step)) valid = false;
                }
                if (!valid) continue;
                float centerCost = Math.Abs((x * 2 + size.X - 1) - town.Position.X * 2)
                    + Math.Abs((y * 2 + size.Y - 1) - town.Position.Y * 2);
                float score = drySum / (size.X * size.Y) * 10 - centerCost * .2f
                    + (StableHash(world.Seed ^ town.Position.X * 73856093 ^ town.Position.Y * 19349663,
                        $"{town.Id}:{x}:{y}") % 1000) / 10000f;
                if (score > best) { best = score; chosen = rect; }
            }
            if (float.IsFinite(best)) return true;
        }
        return false;
    }

    private static IEnumerable<Vector2I> RectCells(Rect2I rect)
    {
        for (int y = rect.Position.Y; y < rect.End.Y; y++)
        for (int x = rect.Position.X; x < rect.End.X; x++) yield return new Vector2I(x, y);
    }

    private static uint StableHash(int seed, string value)
    {
        uint hash = 2166136261;
        foreach (char c in value) hash = (hash ^ c) * 16777619;
        return (hash ^ unchecked((uint)seed)) * 16777619;
    }

    // Candidate lots overlap. Their terrain and shared borders stay constant
    // throughout this planning pass, including the compact-town fallback.
    private sealed class SettlementTerrain(OverworldState world, SurfaceGeography geography)
    {
        private readonly Dictionary<Vector2I, float> _dryFractions = [];
        private readonly Dictionary<(Vector2I, bool), bool> _crossings = [];

        public float DryFraction(Vector2I sector)
        {
            if (!_dryFractions.TryGetValue(sector, out float fraction))
                _dryFractions[sector] = fraction = DistrictDryFraction(world, sector);
            return fraction;
        }

        public bool CanJoin(Vector2I sector, Vector2I step)
        {
            bool eastWest = step.X != 0;
            Vector2I owner = step.X + step.Y < 0 ? sector + step : sector;
            var key = (owner, eastWest);
            if (!_crossings.TryGetValue(key, out bool crosses))
                _crossings[key] = crosses = float.IsFinite(geography.TrailCrossing(owner, eastWest, .5f));
            return crosses;
        }
    }

    private static float DistrictDryFraction(OverworldState world, Vector2I sector)
    {
        var size = OverworldRegionVisual.RegionPixelSize;
        int dry = 0;
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 5; x++)
        {
            var point = ((Vector2)sector + new Vector2((x + .5f) / 5f, (y + .5f) / 4f)) * size;
            if (world.Geography!.OceanCoverage(point) < .15f && world.Geography.LakeCoverage(point) < .16f
                && (world.Rivers?.Sample(point).Coverage ?? 0) < .25f) dry++;
        }
        return dry / 20f;
    }

    public static string Kind(OverworldState world, Vector2I region)
    {
        var biome = world.CellAt(region)?.Biome;
        if (biome == OverworldBiome.Ocean) return "ocean";
        if (region == world.Camp) return "camp";
        if (SettlementAt(world, region) is { } settlement)
            return settlement.District == SettlementDistrict.Core
                ? settlement.Town.IsRuined ? "ruin" : "town"
                : "settlement";
        // Site terrain stays stable when its inhabitants move or are defeated.
        if (world.BanditSiteAt(region) is not null) return "bandit";
        if (world.IsDragonLairAt(region)) return "dragon_lair";
        if (biome == OverworldBiome.Marsh) return "marsh";
        if (biome == OverworldBiome.Drylands) return "drylands";
        if (biome == OverworldBiome.Snowfield) return "snowfield";
        if (SeaEdges(world, region) != OverworldRegionExits.None) return "coast";
        return biome switch { OverworldBiome.Forest => "forest", OverworldBiome.Highland => "highland", _ => "plains" };
    }

    public static OverworldRegionExits SeaEdges(OverworldState world, Vector2I region)
    {
        OverworldRegionExits edges = OverworldRegionExits.None;
        if (world.CellAt(region + Vector2I.Up)?.Biome == OverworldBiome.Ocean) edges |= OverworldRegionExits.North;
        if (world.CellAt(region + Vector2I.Right)?.Biome == OverworldBiome.Ocean) edges |= OverworldRegionExits.East;
        if (world.CellAt(region + Vector2I.Down)?.Biome == OverworldBiome.Ocean) edges |= OverworldRegionExits.South;
        if (world.CellAt(region + Vector2I.Left)?.Biome == OverworldBiome.Ocean) edges |= OverworldRegionExits.West;
        return edges;
    }
}
