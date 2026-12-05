using AbyssalLegacy.Application;
using System;
using System.Linq;
using System.Text.Json;
using AbyssalLegacy;
using Godot;

namespace AbyssalLegacy.Tests;

/// <summary>Checks stored town access, geometry, and atlas rendering across restore.</summary>
public partial class StoredTownAccessProbe : RefCounted
{
    public string Check(string rawWorldJson = "")
    {
        if (string.IsNullOrWhiteSpace(rawWorldJson))
        {
            string problem = CheckObsoleteGate(out rawWorldJson);
            if (problem.Length > 0) return problem;
        }
        if (!OverworldState.TryFromJson(rawWorldJson, out var world) || world is null)
            return "Input is not a valid raw OverworldState JSON";

        var storedIds = ReadStoredTownIds(rawWorldJson);
        int storedCount = 0;
        var livePlans = new System.Collections.Generic.Dictionary<string, SurfaceTownPlan>(StringComparer.Ordinal);
        foreach (var id in storedIds)
        {
            if (world.StoredTerritory(id) is not { } area)
                return $"Stored town {id} has no valid territory";
            storedCount++;
            if (!world.TryTownPlan(id, out var origin, out var stored))
                return $"Stored town {id} could not be decoded";
            var expectedOrigin = area.Position * (Vector2I)OverworldRegionVisual.RegionPixelSize;
            if (origin != expectedOrigin)
                return $"Stored town {id} origin disagrees with its territory";
            var town = world.Towns.FirstOrDefault(t => t.Id == id);
            if (town is null) continue;

            var gates = SurfaceTownPlan.Gates(world, area);
            var made = SurfaceTownPlan.Make(world, town, area, stored, gates);
            if (made is null) return $"Stored town {id} could not make a surface plan";
            if (!RetainsGates(made, gates))
                return $"Stored town {id} did not retain all {gates.Length} gates";
            if (stored.Layout != made.Town.Layout)
                return $"Stored town {id} building geometry changed after Make";
            livePlans[id] = made;

            // Prime atlas overlays from the saved plan, then load the live plan.
            // Both render paths must agree after that transition.
            var window = area.Position.Clamp(Vector2I.Zero,
                world.GridSize - new Vector2I(5, 4));
            using (SurfaceAtlasArt.CreateTerrainRegion(world, window, new Vector2(5, 4), 12)) { }
            SurfaceAtlasArt.LoadTown(world, town.Id, made);
            using var localTexture = SurfaceAtlasArt.LocalDetail(world, window, 12);
            using var fullTexture = SurfaceAtlasArt.CreateTerrainRegion(world, window, new Vector2(5, 4), 12);
            using var local = localTexture.GetImage();
            using var full = fullTexture.GetImage();
            if (!local.GetData().SequenceEqual(full.GetData()))
                return $"Stored town {id} local and full atlas differ after LoadTown";
        }
        if (storedCount == 0) return "Input has no stored town plans";

        if (!OverworldState.TryFromJson(world.ToJson(), out var reopened) || reopened is null)
            return "Town world failed save round-trip";
        foreach (var id in storedIds)
        {
            if (!world.TryTownPlan(id, out var beforeOrigin, out var before)
                || !reopened.TryTownPlan(id, out var afterOrigin, out var after))
                return $"Stored town {id} was lost after save round-trip";
            if (beforeOrigin != afterOrigin || before.GeometryFingerprint() != after.GeometryFingerprint()
                || !before.Docks.SequenceEqual(after.Docks))
                return $"Stored town {id} roads or decks changed after save round-trip";
            if (!livePlans.TryGetValue(id, out var originalLive)) continue;
            var town = reopened.Towns.First(t => t.Id == id);
            var area = reopened.StoredTerritory(id)!.Value;
            var gates = SurfaceTownPlan.Gates(reopened, area);
            var made = SurfaceTownPlan.Make(reopened, town, area, after, gates);
            if (made is null || !RetainsGates(made, gates))
                return $"Stored town {id} lost gate access after save round-trip";
            if (!SameRoads(originalLive.PublicStreets, made.PublicStreets)
                || !originalLive.Bridges.SequenceEqual(made.Bridges)
                || !originalLive.Town.Docks.SequenceEqual(made.Town.Docks)
                || !originalLive.Approaches.Zip(made.Approaches).All(p => p.First.SequenceEqual(p.Second)))
                return $"Stored town {id} connected roads or decks changed after save round-trip";
        }
        return string.Empty;
    }

    // Mix a real former gate with the current entrances. Dry rooms should
    // remain exactly where they are, even with one unsalvageable approach.
    private static string CheckObsoleteGate(out string json)
    {
        json = "";
        var world = OverworldState.Create(330059);
        var town = world.Towns.Single(t => t.Id == "town-willowstead");
        var area = SurfaceRegionPlan.Territory(world, town.Id)!.Value;
        var gates = SurfaceTownPlan.Gates(world, area);
        var plan = SurfaceTownPlan.Make(world, town, area, null, gates);
        if (plan == null || gates.Length != 4) return "Missing coastal fixture";
        world.RememberTown(town.Id, plan.Origin, plan.Town);
        json = world.ToJson();
        var obsolete = gates.Select(p => p.Y == 2400 ? new Vector2(371.44714f, 2400) : p).ToArray();
        var partial = SurfaceTownPlan.RestoreAccess(world, area, plan.Town, obsolete);
        if (partial.Approaches.Count != 3 || !partial.Bridges.SequenceEqual(plan.Bridges))
            return "Obsolete coastal exit erased other streets or the eastern bridge";

        byte[] Chart()
        {
            using var image = SurfaceAtlasArt.CreateTerrainRegion(world, area.Position, area.Size, 64);
            using var pixels = image.GetImage();
            return pixels.GetData();
        }
        var full = Chart();
        SurfaceAtlasArt.LoadTown(world, town.Id, partial);
        if (Chart().SequenceEqual(full)) return "Atlas ignored changed live access";
        SurfaceAtlasArt.LoadTown(world, town.Id, plan);
        if (!Chart().SequenceEqual(full)) return "Atlas retained an obsolete approach";
        var epoch = world.ChartPlanRevision;
        SurfaceAtlasArt.LoadTown(world, town.Id, plan);
        if (epoch != world.ChartPlanRevision) return "Unchanged visit invalidated the atlas";
        return "";
    }

    private static bool RetainsGates(SurfaceTownPlan plan, Vector2[] gates) =>
        plan.Approaches.Count == gates.Length && gates.All(gate => plan.Approaches.Any(path =>
            path.Length > 0 && path[^1].DistanceTo(gate) < 1.5f));

    private static bool SameRoads(TownPlan a, TownPlan b) =>
        a.Roads.Count == b.Roads.Count && a.Roads.Zip(b.Roads).All(pair =>
            pair.First.Class == pair.Second.Class && pair.First.Width == pair.Second.Width
            && pair.First.Points.SequenceEqual(pair.Second.Points));

    private static string[] ReadStoredTownIds(string rawWorldJson)
    {
        using var document = JsonDocument.Parse(rawWorldJson);
        if (!document.RootElement.TryGetProperty("townPlans", out var plans)
            || plans.ValueKind != JsonValueKind.Array) return [];
        return plans.EnumerateArray().Select(item => item.TryGetProperty("id", out var id)
                ? id.GetString() : null)
            .Where(id => !string.IsNullOrWhiteSpace(id)).Cast<string>().ToArray();
    }
}
