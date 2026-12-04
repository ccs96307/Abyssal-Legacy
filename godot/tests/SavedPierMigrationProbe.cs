using AbyssalLegacy.Application;
using System.Linq;
using AbyssalLegacy;
using Godot;

namespace AbyssalLegacy.Tests;

/// <summary>Deterministic saved pier migration coverage: removal and relocation.</summary>
public partial class SavedPierMigrationProbe : RefCounted
{
    public string Check()
    {
        var dry = CheckDryRemoval();
        if (dry.Length != 0) return dry;
        return CheckRelocation();
    }

    private static string CheckDryRemoval()
    {
        const int seed = 20261205;
        const string townId = "frontier-32";
        var world = OverworldState.Create(seed);
        if (!FindPlan(world, townId, out var origin, out var plan))
            return "Dry removal fixture town plan missing";
        // This seed's legacy planner output is stranded; migration correctly
        // removes it because there is no reachable replacement pier.
        var legacy = plan with { Docks = TownDock.Plan(plan) };
        if (legacy.Docks.Length == 0 || legacy.Docks.Any(d => IsAnchored(world, origin, d)))
            return "Dry removal fixture no longer starts with only stranded piers";
        world.RememberTown(townId, origin, legacy);
        if (!world.TryTownPlan(townId, out _, out var warm) || warm.Docks.Length != 0)
            return "Warm restore did not remove the stranded pier";
        if (!ReopenAndRead(world, townId, out var reopened) || reopened.Docks.Length != 0)
            return "Reopened save did not retain dry pier removal";
        if ((warm with { Docks = legacy.Docks }).GeometryFingerprint() != legacy.GeometryFingerprint())
            return "Dry pier removal changed the street plan";
        return "";
    }

    private static string CheckRelocation()
    {
        const int seed = 20261205;
        const string townId = "town-willowstead";
        var world = OverworldState.Create(seed);
        if (!FindPlan(world, townId, out var origin, out var plan) || plan.Docks.Length == 0)
            return "Relocation fixture has no planned pier";
        var original = plan.Docks[0];
        // Keep a realistic saved deck and approach, but truncate its pier into
        // the dry yard so shore validation must choose a new landing.
        var stranded = original with { End = original.Start + original.Axis * 32 };
        if (IsAnchored(world, origin, stranded)) return "Truncated relocation fixture remained anchored";
        var legacyDocks = plan.Docks.ToArray();
        legacyDocks[0] = stranded;
        var legacy = plan with { Docks = legacyDocks };
        world.RememberTown(townId, origin, legacy);
        if (!world.TryTownPlan(townId, out _, out var warm))
            return "Warm relocation snapshot failed to load";
        if (!warm.Docks.Any(d => !plan.Docks.Skip(1).Contains(d) && IsAnchored(world, origin, d)))
            return "Warm restore did not relocate the stranded pier";
        if ((warm with { Docks = legacyDocks }).GeometryFingerprint() != legacy.GeometryFingerprint())
            return "Pier relocation changed the street plan";
        if (!ReopenAndRead(world, townId, out var reopened)
            || !reopened.Docks.Any(d => !plan.Docks.Skip(1).Contains(d) && IsAnchored(world, origin, d)))
            return "Reopened save did not retain the relocated pier";
        return "";
    }

    private static bool FindPlan(OverworldState world, string id, out Vector2I origin,
        out ProceduralTownExperiment plan)
    {
        origin = Vector2I.Zero;
        plan = null!;
        if (SurfaceRegionPlan.Territory(world, id) is not { } area) return false;
        var town = world.Towns.FirstOrDefault(t => t.Id == id);
        if (town is null) return false;
        var surface = SurfaceTownPlan.Make(world, town, area, null, SurfaceTownPlan.Gates(world, area));
        if (surface is null) return false;
        origin = surface.Origin;
        plan = surface.Town;
        return true;
    }

    private static bool IsAnchored(OverworldState world, Vector2 origin, TownDock dock) =>
        SurfaceHarbor.Water(world, origin, dock.Start) < .46f
        && SurfaceHarbor.Water(world, origin, dock.End - dock.Axis * 16) >= .56f
        && SurfaceHarbor.Water(world, origin, dock.End) >= .56f;

    private static bool ReopenAndRead(OverworldState world, string id, out ProceduralTownExperiment plan)
    {
        plan = null!;
        if (!OverworldState.TryFromJson(world.ToJson(), out var reopened) || reopened is null) return false;
        return reopened.TryTownPlan(id, out _, out plan);
    }
}
