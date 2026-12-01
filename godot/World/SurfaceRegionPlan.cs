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

    private static SettlementMap PlanSettlementGrowth(OverworldState world)
    {
        var plan = new SettlementMap();
        foreach (var town in world.Towns)
            plan.Lots[town.Position] = new SettlementPlacement(town, SettlementDistrict.Core);
        if (!world.IsLargeWorld || world.Geography is not { } geography) return plan;

        var reserved = world.GeographicSites.Select(site => site.Position)
            .Concat(world.BanditSites.Select(site => site.Position))
            .Concat(world.MonsterPacks.Select(pack => pack.Position))
            .Append(world.Camp).Append(world.DragonLair.Position).ToHashSet();
        // Give landlocked sites first access to their few viable neighbors.
        var startingOrder = world.Towns.OrderBy(town => Directions.Count(direction =>
            !reserved.Contains(town.Position + direction.Step)
            && !plan.Lots.ContainsKey(town.Position + direction.Step)
            && world.CellAt(town.Position + direction.Step) is { Passable: true }
            && CanJoinTownSectors(geography, town.Position, direction.Step))).ToArray();
        var dryFractions = new Dictionary<Vector2I, float>();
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
                if (reserved.Contains(candidate) || plan.Lots.ContainsKey(candidate)
                    || world.CellAt(candidate) is not { Passable: true } cell
                    || !CanJoinTownSectors(geography, baseCell, step)) continue;
                if (!dryFractions.TryGetValue(candidate, out float dry))
                    dryFractions[candidate] = dry = DistrictDryFraction(world, candidate);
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

        // Where growth wraps around a block, add a second route instead of
        // making the player walk back through the center from every district.
        foreach (var (at, placement) in plan.Lots)
        foreach (var (step, exit, back) in Directions.Take(2))
            if (plan.Lots.GetValueOrDefault(at + step)?.Town == placement.Town
                && CanJoinTownSectors(geography, at, step))
                plan.Connect(at, at + step, exit, back);
        return plan;
    }

    private static bool CanJoinTownSectors(SurfaceGeography geography, Vector2I a, Vector2I step)
    {
        bool eastWest = step.X != 0;
        Vector2I owner = step.X + step.Y < 0 ? a + step : a;
        return float.IsFinite(geography.TrailCrossing(owner, eastWest, .5f));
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
