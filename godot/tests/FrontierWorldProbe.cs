using System;
using System.Diagnostics;
using System.Linq;
using AbyssalLegacy;
using Godot;

namespace AbyssalLegacy.Tests;

/// <summary>Isolated world generation, road reach, pre-arrival raid, and v6 save probe.</summary>
public partial class FrontierWorldProbe : RefCounted
{
    public string Sweep(int seed)
    {
        var world = OverworldState.Create(seed);
        foreach (var pack in world.MonsterPacks)
            if (SurfaceRegionPlan.InTerritory(world, pack.Position))
                return $"FAIL: day-one {seed} {pack.Id} inside a town at {pack.Position}";
        // Straddle the old regional sea-level switch in world pixels.
        var shore = (Vector2)(world.Geography!.CampaignOffset + new Vector2I(0, 7)) *
            OverworldRegionVisual.RegionPixelSize;
        for (int x = 0; x <= 9 * 960; x += 8)
            if (Math.Abs(world.Geography.OceanCoverage(shore + new Vector2(x, -1)) -
                world.Geography.OceanCoverage(shore + new Vector2(x, 1))) > .10f)
                return $"FAIL: regional coast splits at x={x}";
        int pruned = 0, removed = 0, planned = 0, gates = 0, homes = 0, docks = 0, largest = 0;
        foreach (var model in world.Towns)
        {
            bool fixture = seed == 19371 && model.Id is "town-ashcross" or "town-saltreach";
            fixture |= seed == 446593 && model.Id == "frontier-36";
            fixture |= (seed is 330059 or 800011) && model.Id == "town-willowstead";
            fixture |= (seed is 273643 or 852227) && model.Id == "town-lumenwatch";
            fixture |= (seed == 217967 && model.Id == "frontier-37")
                || (seed == 224779 && model.Id == "town-stonehearth");
            fixture |= (seed == 141223 && model.Id == "town-saltreach")
                || (seed == 157949 && model.Id == "town-stonehearth");
            if (SurfaceRegionPlan.Territory(world, model.Id) is not { } area)
            {
                if (fixture) return "FAIL: compact territory missing";
                GD.Print($"Fallback {seed} {model.Id} unclaimed");
                continue;
            }
            var exits = SurfaceTownPlan.Gates(world, area);
            var plan = SurfaceTownPlan.Make(world, model, area, null, exits);
            if (fixture)
            {
                if (plan == null) return "FAIL: dry terrace lost";
                world.RememberTown(model.Id, plan.Origin, plan.Town);
                if (!world.TryTownPlan(model.Id, out _, out var saved)
                    || saved.GeometryFingerprint() != plan.Town.GeometryFingerprint()
                    || !saved.Layout.Buildings.OrderBy(b => b.Id).Select(b => (b.Id, b.Trade, b.InteriorKey))
                        .SequenceEqual(plan.Town.Layout.Buildings.OrderBy(b => b.Id).Select(b => (b.Id, b.Trade, b.InteriorKey))))
                    return "FAIL: compact plan changed after storage";
            }
            if (seed == 19371 && model.Id == "town-lumenwatch" && (plan?.Bridges.Count ?? 0) == 0)
                return "FAIL: missing river gate";
            if ((seed is 99301 or 57283) && model.Id == "town-lumenwatch" && (plan == null || plan.Town.Docks.Length == 0))
                return "FAIL: narrow coastal market or berth lost";
            if (plan == null) { GD.Print($"Fallback {seed} {model.Id} {area.Size}"); continue; }
            if (plan.Approaches.Count != exits.Length) return "FAIL: unmatched external gate";
            foreach (var bridge in plan.Bridges)
                GD.Print($"Bridge {seed}/{model.Id} at {area.Position} {bridge.Start} -> {bridge.End}");
            var streets = plan.PublicStreets;
            if (streets != plan.Town.Streets)
            {
                pruned++;
                removed += plan.Town.Streets.Roads.Count - streets.Roads.Count;
                var used = streets.Roads.SelectMany(r => new[] { r.StartNode, r.EndNode }).Distinct().Count();
                var original = plan.Town.Streets;
                var oldUsed = original.Roads.SelectMany(r => new[] { r.StartNode, r.EndNode }).Distinct().Count();
                if (streets.Roads.Count == 0 || oldUsed - used != original.Roads.Count - streets.Roads.Count)
                    return $"FAIL: {seed}/{model.Id} changed a street loop";
                foreach (var at in TownStreetFrontage.Destinations(plan).Distinct())
                {
                    float Reach(TownPlan roads) => roads.Roads.Min(r =>
                        at.DistanceTo(Geometry2D.GetClosestPointToSegment(at,r.Points[0],r.Points[1])));
                    if (Reach(streets) > Reach(original) + .001f)
                        return $"FAIL: {seed}/{model.Id} clipped frontage at {at}";
                }
            }
            if (seed == 33989 && model.Id == "town-willowstead" && streets.Roads.Count >= plan.Town.Streets.Roads.Count)
                return "FAIL: unused streets on southern coast";
            var shops = plan.Town.Layout.Buildings
                .Where(b => b.Use == AbyssalLegacy.Application.ProceduralTownParcels.BuildingUse.Shop).ToArray();
            if (shops.Select(b => b.Trade).Distinct().Count() != Math.Min(4, shops.Length))
                return $"FAIL: repeated trade before full coverage in {seed}/{model.Id}";
            planned++;
            gates += exits.Length;
            homes += plan.Town.Layout.Buildings.Count;
            if (OS.HasEnvironment("CHECK_ROOM_LAYOUTS"))
                foreach (var building in plan.Town.Layout.Buildings)
                {
                    var floor = building.FootprintCells.ToHashSet();
                    var occupied = new System.Collections.Generic.HashSet<Vector2I>();
                    var items = TownRoomLayout.Plan(building, floor, occupied);
                    var label = $"{seed}/{model.Id}/{building.Id} {building.Use}";
                    if (items.Count == 0 || items.Sum(i => i.Area.Size.X * i.Area.Size.Y) != occupied.Count
                        || !floor.IsSupersetOf(occupied) || occupied.Contains(building.Entrance.DoorCell)
                        || ProceduralTownInteriors.ReachableCells(floor, occupied, building.Entrance.InteriorCell).Count
                            != floor.Count - occupied.Count)
                        return $"FAIL: floor access or overlap {label}";
                    bool matched = building.Use.ToString() switch
                    {
                        "Hall" => items[0].Id == "cartographer_desk",
                        "Inn" or "Farmhouse" or "Home" or "Guardhouse" => items[0].Id is "bed" or "alcove_bed",
                        "Workshop" => items[0].Id is "smith_forge" or "workbench",
                        "Shop" => items[0].Id == AbyssalLegacy.Application.TownShops.Details(building.Trade).Counter,
                        "Shrine" => items[0].Id == "table",
                        "Storehouse" => items[0].Id == "farmer_grain_bin",
                        _ => false,
                    };
                    if (building.Use == AbyssalLegacy.Application.ProceduralTownParcels.BuildingUse.Shop)
                    {
                        if (seed == 19371 && model.Id == "town-stonehearth" && building.Id == "b-block-000-p00-00")
                        {
                            foreach (var row in new[] { building.Entrance.DoorCell, building.Entrance.InteriorCell })
                                if (!floor.Contains(row+Vector2I.Left) || !floor.Contains(row+Vector2I.Right))
                                    return $"FAIL: map shop wing too narrow {label}";
                        }
                        var foyer = new Rect2I(building.Entrance.InteriorCell-Vector2I.One, Vector2I.One*3);
                        if (items.Skip(1).Any(i => i.Area.Intersects(foyer)))
                            return $"FAIL: shop threshold crowded {label}";
                        GD.Print($"SHOP {label} {building.Trade} style={building.InteriorKey%3}");
                    }
                    if (!matched) return $"FAIL: missing focal furniture {label} {floor.Count} {items[0].Id}";
                    if (items[0].Id == "alcove_bed") GD.Print($"Alcove {label} {items[0].Area}");
                    if (items.Any(i => !TownRoomLayout.HasApproach(i.Area, floor, occupied)))
                        return $"FAIL: inaccessible fixture {label}";
                }
            docks += plan.Town.Docks.Length;
            if ((seed == 19371 && model.Id == "frontier-27") ||
                (seed == 20261205 && model.Id == "frontier-32"))
            {
                var legacy = plan.Town with { Docks = TownDock.Plan(plan.Town) };
                if (legacy.Docks.Length == 0 || legacy.Docks.SequenceEqual(plan.Town.Docks))
                    return "FAIL: stranded pier regression fixture lost";
                world.RememberTown(model.Id, plan.Origin, legacy);
                if (!world.TryTownPlan(model.Id, out _, out var repaired)
                    || !repaired.Docks.SequenceEqual(plan.Town.Docks)
                    || (repaired with { Docks = legacy.Docks }).GeometryFingerprint() != legacy.GeometryFingerprint())
                    return "FAIL: saved harbor correction changed the street plan";
            }
            if (plan.Town.Docks.Length > 0 || plan.Bridges.Count > 0)
            {
                if (plan.Bridges.Count > 0)
                {
                    var windowBefore = area.Position.Clamp(Vector2I.Zero, world.GridSize - new Vector2I(5, 4));
                    using var before = SurfaceAtlasArt.LocalDetail(world, windowBefore, 22);
                }
                world.RememberTown(model.Id, plan.Origin, plan.Town);
                using var chart = SurfaceAtlasArt.CreateTerrainRegion(world, area.Position, area.Size, 64);
                using var pixels = chart.GetImage();
                if (plan.Bridges.Count > 0)
                {
                    if (!world.TryTownPlan(model.Id, out _, out var savedPlan) ||
                        SurfaceTownPlan.Connect(world, area, savedPlan, exits) is not { } restored ||
                        !restored.Bridges.SequenceEqual(plan.Bridges))
                        return "FAIL: river crossing changed on restore";
                    foreach (var bridge in plan.Bridges)
                    {
                        var center = bridge.Deck.GetCenter() * 64 / OverworldRegionVisual.RegionPixelSize;
                        var sample = ((Vector2I)center).Clamp(Vector2I.Zero, pixels.GetSize() - Vector2I.One);
                        if (pixels.GetPixelv(sample).ToHtml(false) is not ("493b32" or "c29a62" or "98714b"))
                            return "FAIL: missing river deck on chart";
                    }
                    Vector2I window = area.Position.Clamp(Vector2I.Zero, world.GridSize - new Vector2I(5, 4));
                    using var initial = SurfaceAtlasArt.LocalDetail(world, window, 22);
                    using var cached = SurfaceAtlasArt.LocalDetail(world, window, 22);
                    using var reference = SurfaceAtlasArt.CreateTerrainRegion(world, window, new Vector2(5, 4), 22);
                    using var local = cached.GetImage();
                    using var full = reference.GetImage();
                    if (!local.GetData().SequenceEqual(full.GetData())) return "FAIL: local and full atlas differ";
                }
                foreach (var dock in plan.Town.Docks)
                {
                    var center = (Vector2)dock.Deck.GetCenter() * 64 / new Vector2(26 * 32, 25 * 32);
                    if (SurfaceHarbor.Water(world, plan.Origin, dock.End - dock.Axis * 16) < .55f
                        || SurfaceHarbor.Water(world, plan.Origin, dock.Start) >= .50f)
                        return "FAIL: dock does not join land to water";
                    var ink = pixels.GetPixelv((Vector2I)center).ToHtml(false);
                    GD.Print($"Pier {seed}/{model.Id}: {dock.Start} -> {dock.End} via {dock.Approach} at {center} = {ink}");
                    if (ink is not ("493b32" or "c29a62" or "98714b"))
                        return "FAIL: pier missing from atlas";
                }
            }
            largest = Math.Max(largest, area.Size.X * area.Size.Y);
        }
        return $"{(planned < world.Towns.Count * .8 || largest < 6 || gates == 0 ? "FAIL" : "PASS")}: seed={seed} workshop={planned}/{world.Towns.Count}, gates={gates}, buildings={homes}, piers={docks}, largest={largest}, trimmed={pruned}, removedEdges={removed}";
    }
    public string Check()
    {
        const int seed = 20261205;
        var timer = Stopwatch.StartNew();
        var world = OverworldState.Create(seed);
        timer.Stop();

        var frontier = world.Towns.Where(town => town.Id.StartsWith("frontier-", StringComparison.Ordinal)).ToArray();
        if (world.GeographyVersion != 6) return "FAIL: new world is not version 6";
        if (frontier.Length is < 30 or > 50) return $"FAIL: expected 30–50 frontier towns, got {frontier.Length}";
        if (frontier.Any(town => world.CellAt(town.Position) is not { Passable: true }
            || Math.Abs(town.Position.X - world.Camp.X) + Math.Abs(town.Position.Y - world.Camp.Y) < 20))
            return "FAIL: a frontier town is not on distant passable land";
        if (frontier.Select(town => town.Position).Distinct().Count() != frontier.Length)
            return "FAIL: frontier town positions overlap";
        if (world.Towns.Select(town => town.Id).Distinct(StringComparer.Ordinal).Count() != world.Towns.Count)
            return "FAIL: town IDs are not unique";
        var localPacks = world.MonsterPacks.Where(pack => pack.Id.StartsWith("frontier-pack-frontier-", StringComparison.Ordinal)).ToArray();
        if (localPacks.Length is < 8 or > 12 || localPacks.Any(pack =>
        {
            var target = frontier.FirstOrDefault(town => town.Id == pack.Id["frontier-pack-".Length..]);
            if (target is null) return true;
            var area = SurfaceRegionPlan.Territory(world, target.Id) ?? new Rect2I(target.Position, Vector2I.One);
            return area.HasPoint(pack.Position) ||
                !new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right }
                    .Any(d => area.HasPoint(pack.Position + d));
        }))
            return "FAIL: local frontier hostile packs are missing or not adjacent to their target towns";

        int minSpacing = frontier.SelectMany((town, index) => frontier.Skip(index + 1)
            .Select(other => Math.Abs(town.Position.X - other.Position.X) + Math.Abs(town.Position.Y - other.Position.Y)))
            .DefaultIfEmpty(0).Min();
        int withRoad = frontier.Count(town => world.Roads.Any(road => road.Points.Contains(town.Position)));
        int territoryCount = frontier.Count(town => SurfaceRegionPlan.Territory(world, town.Id) is not null);
        var territories = world.Towns.Select(town => (Town: town, Rect: SurfaceRegionPlan.Territory(world, town.Id)))
            .Where(item => item.Rect.HasValue).ToArray();
        var rects = territories.Select(item => item.Rect!.Value).ToArray();
        for (int i = 0; i < rects.Length; i++)
            for (int j = i + 1; j < rects.Length; j++)
                if (rects[i].Intersects(rects[j])) return "FAIL: settlement territories overlap";
        var fixedSites = world.GeographicSites.Select(site => site.Position)
            .Concat(world.BanditSites.Select(site => site.Position)).Append(world.Camp).Append(world.DragonLair.Position).ToArray();
        foreach (var (town, rect) in territories)
        {
            var region = rect!.Value;
            if (fixedSites.Any(point => region.HasPoint(point))) return "FAIL: settlement territory overlaps a reserved site";
            if (world.Towns.Any(other => other.Id != town.Id && region.HasPoint(other.Position)))
                return "FAIL: settlement territory overlaps another town core";
        }

        // The overlay is drawn after base terrain. Verify it cannot write into fog.
        var sample = frontier[0];
        if (SurfaceRegionPlan.Territory(world, sample.Id) is not {} bounds ||
            SurfaceTownPlan.Make(world, sample, bounds, null, SurfaceTownPlan.Gates(world, bounds)) is not {} plan)
            return "FAIL: missing atlas fixture";
        world.RememberTown(sample.Id, plan.Origin, plan.Town);
        using (var chart = SurfaceAtlasArt.CreateTerrainRegion(world, bounds.Position, bounds.Size, 32, true))
        using (var pixels = chart.GetImage())
            if (pixels.GetUsedRect().HasArea()) return "FAIL: settlement overlay leaked into fog";
        using (var chart = SurfaceAtlasArt.CreateTerrainRegion(world, bounds.Position, bounds.Size, 32))
        using (var pixels = chart.GetImage())
            if (!pixels.GetUsedRect().HasArea()) return "FAIL: empty developer chart";

        int minX = frontier.Min(town => town.Position.X), maxX = frontier.Max(town => town.Position.X);
        int minY = frontier.Min(town => town.Position.Y), maxY = frontier.Max(town => town.Position.Y);
        for (int day = 0; day < 3; day++) world.AdvanceDay();
        var raid = world.EventLog.FirstOrDefault(evt => evt.Day == 4
            && evt.Kind == OverworldEventKind.BeastAttack
            && frontier.Any(town => town.Id == evt.EntityId));
        if (raid is null) return "FAIL: no frontier pack raid occurred before arrival";
        if (world.IsVisited(raid.Position)) return "FAIL: frontier raid target was already visited";
        var raidedTown = frontier.Single(town => town.Id == raid.EntityId);
        if (raidedTown.Integrity > 82) return "FAIL: first frontier raid did not cause visible town damage";

        string json = world.ToJson();
        if (!OverworldState.TryFromJson(json, out var restored) || restored is null)
            return "FAIL: v6 frontier save failed to round-trip";
        var restoredFrontier = restored.Towns.Where(town => town.Id.StartsWith("frontier-", StringComparison.Ordinal))
            .OrderBy(town => town.Id, StringComparer.Ordinal).ToArray();
        var expected = frontier.OrderBy(town => town.Id, StringComparer.Ordinal).ToArray();
        if (restored.GeographyVersion != 6 || restoredFrontier.Length != frontier.Length
            || expected.Where((town, index) => town.Position != restoredFrontier[index].Position
                || town.Integrity != restoredFrontier[index].Integrity || town.Supplies != restoredFrontier[index].Supplies)
                .Any()) return "FAIL: frontier state changed during v6 round-trip";

        return $"PASS: towns={frontier.Length}; spread=({minX}..{maxX},{minY}..{maxY}); minSpacing={minSpacing}; "
            + $"roadConnected={withRoad}/{frontier.Length}; territories={territoryCount}/{frontier.Length}; "
            + $"preArrivalRaid={raid.EntityId}@day{raid.Day}; roundTripBytes={json.Length}; generateMs={timer.ElapsedMilliseconds}";
    }
}
