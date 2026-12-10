using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy.Tests;

/// <summary>Regression check for facade module centering and facade/interior threshold alignment.</summary>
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
        if (module.Position.X + module.Size.X / 2 != thresholdX)
            return $"Reference workshop surround is offset from routed threshold ({module.Position.X}+{module.Size.X}/2 != {thresholdX})";
        if (module.Position.X < runX || module.End.X > runX + runWidth)
            return "Reference workshop surround extends beyond its frontage run";
        if (module.Size.X > sourceWidth)
            return "Reference workshop surround exceeds the source module width";
        int projectedHeight = ProceduralTownFacades.PortalModuleHeight(
            64, sourceWidth, module.Size.X, volume.DoorHeight,
            TownProjection.ScreenHeight(volume.BaseStorey));
        if (projectedHeight < TownProjection.ScreenHeight(volume.DoorHeight))
            return "Reference centered edge fitting reduced the character-height doorway";

        // Check both edge orientations. The usable frame may narrow, but the
        // generated threshold remains the module's exact centerline.
        foreach (int edge in new[] { 16, 48 })
        {
            const int narrowRunWidth = 64, narrowClearance = 2;
            Rect2I narrow = ProceduralTownFacades.PortalModuleBounds(
                edge, 0, narrowRunWidth, sourceWidth, narrowClearance);
            int narrowHeight = ProceduralTownFacades.PortalModuleHeight(
                64, sourceWidth, narrow.Size.X, volume.DoorHeight,
                TownProjection.ScreenHeight(volume.BaseStorey));
            if (narrow.Size.X < 28 || narrowHeight < 49
                || narrow.Position.X + narrow.Size.X / 2 != edge
                || narrow.Position.X < narrowClearance || narrow.End.X > narrowRunWidth - narrowClearance)
                return $"Corner doorway is offset or unusable at {edge}px ({narrow.Size.X}px wide, {narrowHeight}px high)";
        }

        // Build the actual interior for this same generated entrance and
        // compare its sill baseline with the shared world-space portal.
        var room = ProceduralTownInteriors.Build(construction.Structure.Building, construction.Elevation);
        try
        {
            var sill = room.Root.GetNodeOrNull<Sprite2D>("EntranceSill");
            if (sill?.Texture is not { } texture) return "Generated interior has no entrance sill at its portal";
            Vector2 sillBottomCenter = sill.Position + (sill.Offset + new Vector2(texture.GetWidth() * .5f, texture.GetHeight())) * sill.Scale;
            return sillBottomCenter.DistanceTo(construction.Elevation.Portal) <= .01f
                ? "" : $"Interior sill no longer aligns to generated portal in {construction.Structure.Building.Id}";
        }
        finally
        {
            room.Root.Free();
        }
    }
}
