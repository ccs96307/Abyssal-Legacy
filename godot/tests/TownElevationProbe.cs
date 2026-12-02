using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy.Tests;

public partial class TownElevationProbe : RefCounted
{
    public string Check()
    {
        TownConstruction? example = null;
        int count = 0;
        foreach (int seed in new[] { 1009, 1010, 1011, 1012, 4103 })
        foreach (var plan in ProceduralTownArchitecture.Plan(ProceduralTownExperiment.Generate(seed)))
        {
            var house = plan.Structure;
            var cells = plan.Volumes.SelectMany(v => v.Cells).ToArray();
            if (cells.Length != house.Cells.Count || !house.Cells.SetEquals(cells))
                return $"Overlapping or missing wing cells in {seed}/{house.Building.Id}";
            if (plan.Volumes.Count(v => v.Cells.Contains(house.Building.Entrance.DoorCell)) != 1)
                return $"The wings do not share exactly one street threshold in {seed}/{house.Building.Id}";
            if (plan.Volumes.Count < 2) continue;
            if (plan.Volumes.Count(v => v.LowWing && v.Storeys < house.Storeys) != 1)
                return $"The annex lost its lower eave in {seed}/{house.Building.Id}";
            example = plan;
            count++;
        }
        if (example == null) return "No compound buildings in the five test towns";

        const int tile = ProceduralTownExperiment.TilePixels;
        const int width = 3 * tile, depth = 4 * tile, eave = 96;
        var rectangle = new HashSet<Vector2I>();
        for (int y = 0; y < depth / tile; y++)
        for (int x = 0; x < width / tile; x++) rectangle.Add(new Vector2I(x, y));
        var materials = new TownBuildingMaterials();
        foreach (var join in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down })
        {
            var wing = example.Structure with { Cells = rectangle, Storeys = 1, HigherWall = join, HasLowWing = true };
            using var image = Image.CreateEmpty(width, depth + eave + wing.WallHeight, false, Image.Format.Rgba8);
            var origin = new Vector2I(0, -eave - wing.WallHeight);
            ProceduralTownFacades.Paint(image, wing, origin, wing.WallHeight, materials);
            ProceduralTownRoofs.Paint(image, wing, origin, wing.WallHeight, materials);
            for (int x = 2; x < width - 2; x++)
            {
                // Inspect a continuous opaque section from the eave down through the
                // exterior. A side-attached shed must fill the triangle under its slope.
                int run = join.X < 0 ? width - x : join.X > 0 ? x : join.Y > 0 ? depth : 0;
                int expectedRise = Math.Min(58, (int)(run * .58f));
                for (int y = eave + depth - 1 - expectedRise; y < image.GetHeight(); y++)
                    if (image.GetPixel(x, y).A < .99f) return $"Open wall below lean-to facing {join} at {x},{y}";
            }
        }
        GD.Print($"PASS: {count} compound buildings across five towns preserve their floor and portal; all four lean-to sections are opaque");
        return "";
    }
}
