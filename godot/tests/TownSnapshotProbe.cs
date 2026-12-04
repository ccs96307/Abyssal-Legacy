using System.Linq;
using System.Text.Json.Nodes;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy.Tests;

/// <summary>Round-trip coverage for compact town snapshots and pre-snapshot saves.</summary>
public partial class TownSnapshotProbe : RefCounted
{
    public string Check()
    {
        const int seed = 48317;
        var world = OverworldState.Create(seed);
        var generated = ProceduralTownExperiment.Generate(seed);
        var origin = new Vector2I(27136, 18432);
        world.RememberTown("town-snapshot-probe", origin, generated);
        world.OpenTownDoor("town-snapshot-probe", generated.Layout.Buildings[0].Id);
        string json = world.ToJson();
        if (!OverworldState.TryFromJson(json, out var restored) || restored is null)
            return "Current save failed to restore";
        if (!restored.TryTownPlan("town-snapshot-probe", out var restoredOrigin, out var restoredPlan))
            return "Saved town plan failed to restore";
        if (restoredOrigin != origin) return "Town origin changed during round-trip";
        if (restoredPlan.GeometryFingerprint() != generated.GeometryFingerprint())
            return "Town geometry fingerprint changed during round-trip";
        if (restoredPlan.Axis != generated.Axis || !restoredPlan.Docks.SequenceEqual(generated.Docks))
            return "Town civic axis or docks changed during round-trip";
        if (!restored.IsTownDoorOpen("town-snapshot-probe", generated.Layout.Buildings[0].Id))
            return "Open door flag was lost";
        var territory = restored.StoredTerritory("town-snapshot-probe");
        var sectorOrigin = new Vector2I(Mathf.FloorToInt(origin.X / OverworldRegionVisual.RegionPixelSize.X),
            Mathf.FloorToInt(origin.Y / OverworldRegionVisual.RegionPixelSize.Y));
        var expected = new Rect2I(sectorOrigin, new Vector2I((generated.Streets.Width + 25) / 26,
            (generated.Streets.Height + 24) / 25));
        if (territory != expected) return "Stored territory does not match snapshot origin/dimensions";

        var legacyState = OverworldState.Create(seed, 5);
        var legacyNode = JsonNode.Parse(legacyState.ToJson())!;
        legacyNode.AsObject().Remove("townPlans");
        legacyNode.AsObject().Remove("openTownDoors");
        if (!OverworldState.TryFromJson(legacyNode.ToJsonString(), out var legacy) || legacy is null)
            return "Version 5 save without snapshot tables failed to load";
        if (legacy.TryTownPlan("town-snapshot-probe", out _, out _)
            || legacy.IsTownDoorOpen("town-snapshot-probe", generated.Layout.Buildings[0].Id))
            return "Version 5 save unexpectedly acquired town snapshot data";
        return "";
    }
}
