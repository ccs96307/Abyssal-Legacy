using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy.Tests;

/// <summary>Regression check for the seed 1012 workshop door fitted at a bay edge.</summary>
public partial class TownFacadeDoorProbe : RefCounted
{
    public string Check()
    {
        const int tile = ProceduralTownExperiment.TilePixels;
        var town = ProceduralTownExperiment.ReferenceStreet(1012);
        var construction = ProceduralTownArchitecture.Plan(town)
            .FirstOrDefault(plan => plan.Structure.Building.Use == ProceduralTownParcels.BuildingUse.Workshop
                && plan.Structure.Facing == Vector2I.Down
                && plan.Structure.Cells.Contains(plan.Structure.Building.Entrance.DoorCell));
        if (construction is null) return "Reference has no street-facing workshop entrance";

        TownStructure volume = construction.Volumes.FirstOrDefault(candidate =>
            candidate.Cells.Contains(construction.Structure.Building.Entrance.DoorCell))!;
        var doorCell = construction.Structure.Building.Entrance.DoorCell;
        var frontCells = volume.Cells.Where(cell => cell.Y == doorCell.Y
            && !volume.Cells.Contains(cell + Vector2I.Down)).Select(cell => cell.X).OrderBy(x => x).ToArray();
        int doorIndex = System.Array.IndexOf(frontCells, doorCell.X);
        if (doorIndex < 0) return "Reference workshop door is not on the volume frontage";

        int first = doorIndex, last = doorIndex;
        while (first > 0 && frontCells[first - 1] == frontCells[first] - 1) first--;
        while (last + 1 < frontCells.Length && frontCells[last + 1] == frontCells[last] + 1) last++;
        int runX = frontCells[first] * tile;
        int runWidth = (last - first + 1) * tile;
        int thresholdX = Mathf.RoundToInt(volume.Threshold.X);
        const int sourceWidth = 64, jambClearance = 4;
        Rect2I module = ProceduralTownFacades.PortalModuleBounds(
            thresholdX, runX, runWidth, sourceWidth, jambClearance);
        // A new plan may center this portal. Also replay the old two-cell
        // corner bay explicitly, so its edge-fitting regression stays covered.
        foreach (int edge in new[] { 16, 48 })
        {
            var fitted = ProceduralTownFacades.PortalModuleBounds(edge, 0, 64, sourceWidth, jambClearance);
            if (fitted.Position.X != 4 || fitted.End.X != 60)
                return "Workshop corner surround no longer fits its full bay";
        }
        int leftJamb = module.Position.X - runX;
        int rightJamb = runX + runWidth - module.End.X;
        if (leftJamb < jambClearance || rightJamb < jambClearance)
            return $"Reference workshop surround clips at the frontage edge ({leftJamb}px/{rightJamb}px jambs)";
        if (thresholdX < module.Position.X || thresholdX >= module.End.X)
            return "Reference routed threshold no longer falls inside the door module";
        int projectedHeight = ProceduralTownFacades.PortalModuleHeight(
            64, sourceWidth, module.Size.X, volume.DoorHeight,
            TownProjection.ScreenHeight(TownStructure.GroundStorey));
        if (projectedHeight < TownProjection.ScreenHeight(volume.DoorHeight))
            return "Reference edge fitting reduced the character-height doorway";

        // A one-cell edge frontage must still leave a usable, clearly framed
        // opening while its 32px run constrains the 64px double-door art.
        const int narrowRunWidth = 32, narrowClearance = 2;
        Rect2I narrow = ProceduralTownFacades.PortalModuleBounds(
            16, 0, narrowRunWidth, sourceWidth, narrowClearance);
        int narrowHeight = ProceduralTownFacades.PortalModuleHeight(
            64, sourceWidth, narrow.Size.X, volume.DoorHeight,
            TownProjection.ScreenHeight(TownStructure.GroundStorey));
        if (narrow.Size.X < 28 || narrowHeight < 49
            || narrow.Position.X > 16 || narrow.End.X <= 16)
            return $"One-cell edge doorway is unusable ({narrow.Size.X}px wide, {narrowHeight}px high)";
        return "";
    }
}
