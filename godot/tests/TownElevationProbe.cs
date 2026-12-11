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
        const int tile = ProceduralTownExperiment.TilePixels;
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
            TownStructure lowWing = plan.Volumes.Single(v => v.LowWing);
            int expectedRise = Math.Max(0, house.WallHeight - house.BaseStorey - 12);
            if (lowWing.LowWingRise != expectedRise)
                return $"The annex roof does not preserve its high-wall window reveal in {seed}/{house.Building.Id}";
            example = plan;
            count++;
        }
        if (example == null) return "No compound buildings in the five test towns";

        foreach (var shape in new[]
        {
            (Name: "L", Cells: new HashSet<Vector2I>
            {
                new(0, 0), new(1, 0), new(0, 1), new(0, 2),
            }),
            (Name: "U", Cells: new HashSet<Vector2I>
            {
                new(0, 0), new(1, 0), new(2, 0), new(0, 1), new(2, 1), new(0, 2), new(2, 2),
            }),
        })
        {
            float rearY = MeanProjectedRow(shape.Cells, shape.Cells.Min(c => c.Y));
            float frontY = MeanProjectedRow(shape.Cells, shape.Cells.Max(c => c.Y));
            float expectedDepth = (shape.Cells.Max(c => c.Y) - shape.Cells.Min(c => c.Y))
                * tile * TownProjection.DepthScale;
            if (Mathf.Abs((frontY - rearY) - expectedDepth) > .01f)
                return $"{shape.Name} footprint depth does not project as one parallel axis";
        }
        Vector2 probe = new(411.25f, -77.5f);
        Vector2 projected = TownProjection.Ground(probe);
        if (TownProjection.UnprojectGround(projected).DistanceTo(probe) > .001f
            || TownProjection.ScreenHeight(80) != 58
            || Mathf.Abs(TownProjection.LocalSurface(probe, Vector2I.Zero, 80).Y
                - (projected.Y - 80 * TownProjection.HeightScale)) > .001f)
            return "The shared ground/height transform is not invertible or vertical-up";
        foreach (Vector2I direction in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down })
        {
            Vector2I cell = new(7, 11), neighbor = cell + direction;
            Vector2I side = -direction;
            (Vector2 A, Vector2 B) segment = SharedEdge(cell, direction, tile);
            (Vector2 A, Vector2 B) fromOther = SharedEdge(neighbor, side, tile);
            if (TownProjection.Ground(segment.A).DistanceTo(TownProjection.Ground(fromOther.A)) > .001f
                || TownProjection.Ground(segment.B).DistanceTo(TownProjection.Ground(fromOther.B)) > .001f)
                return $"The projected shared wall separates along {direction}";
        }

        // Neutral elevation previews must stay actual flat planes, including the
        // Inn doorway overlay, instead of quantized versions of textured art.
        var materials = new TownBuildingMaterials();
        var expected = new HashSet<Color>
        {
            TownMassingPalette.Wall, TownMassingPalette.RoofLight, TownMassingPalette.RoofShade,
        };
        foreach (var specimen in ProceduralTownArchitecture.Plan(ProceduralTownExperiment.ReferenceStreet(1010)))
        {
            using var neutral = ProceduralTownArchitecture.Assemble(specimen, materials, massingOnly: true);
            var actual = new HashSet<Color>();
            for (int y = 0; y < neutral.GetHeight(); y++)
            for (int x = 0; x < neutral.GetWidth(); x++)
            {
                Color pixel = neutral.GetPixel(x, y);
                if (pixel.A > .99f) actual.Add(pixel);
            }
            if (!actual.SetEquals(expected))
                return $"Neutral {specimen.Structure.Building.Id} has {actual.Count} colors instead of three";
            foreach (var volume in specimen.Volumes.Where(v => !v.LowWing))
            {
                var origin = specimen.Elevation.Destination.Position;
                foreach (var cell in volume.Cells)
                {
                    var next = cell + Vector2I.Down;
                    if (volume.Cells.Contains(next) || !specimen.Structure.Cells.Contains(next)) continue;
                    int x = cell.X * tile + tile / 2 - origin.X;
                    int ground = Mathf.RoundToInt(TownProjection.Ground(
                        new Vector2(0, (cell.Y + 1) * tile)).Y) - origin.Y;
                    int y = ground - TownProjection.ScreenHeight(volume.WallHeight) + 4;
                    if (neutral.GetPixel(x, y).A < .99f)
                        return $"Open joint above the annex at {cell} in {specimen.Structure.Building.Id}";
                }
            }
        }

        const int width = 3 * tile, depth = 4 * tile, eave = 96;
        int wallRise = TownProjection.ScreenHeight(example.Structure.BaseStorey);
        int projectedDepth = Mathf.RoundToInt(depth * TownProjection.DepthScale);
        var rectangle = new HashSet<Vector2I>();
        for (int y = 0; y < depth / tile; y++)
        for (int x = 0; x < width / tile; x++) rectangle.Add(new Vector2I(x, y));
        foreach (var join in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down })
        {
            var door = new Vector2I(1, 3);
            var entrance = example.Structure.Building.Entrance with
            {
                DoorCell = door,
                InteriorCell = door + Vector2I.Up,
                RouteToRoad = new[] { door + Vector2I.Down },
            };
            var building = example.Structure.Building with
            {
                FootprintCells = rectangle.ToArray(), Entrance = entrance,
            };
            var wing = example.Structure with
            {
                Building = building, Cells = rectangle, Storeys = 1, HigherWall = join,
                HasLowWing = true, LowWingRise = 38,
                SharedEdges = new HashSet<(Vector2I, Vector2I)>(),
            };
            using var image = Image.CreateEmpty(width, eave + wallRise + projectedDepth + 2,
                false, Image.Format.Rgba8);
            var origin = new Vector2I(0, -eave - wallRise);
            ProceduralTownFacades.Paint(image, wing, origin, wing.WallHeight, materials);
            ProceduralTownRoofs.Paint(image, wing, origin, wing.WallHeight, materials);
            (int X, int Y) sample = join switch
            {
                { X: < 0 } => (0, 2 * tile),
                { X: > 0 } => (width - 1, 2 * tile),
                { Y: < 0 } => (0, 0),
                _ => (0, depth - 1),
            };
            int across = join.X < 0 ? width - sample.X
                : join.X > 0 ? sample.X + 1
                : join.Y < 0 ? depth - sample.Y
                : sample.Y + 1;
            int level = across + 1;
            int run = join.X != 0 ? width : depth;
            int lift = Mathf.RoundToInt(Math.Max(level - 1, 0) * (wing.LowWingRise / (float)run));
            int ground = Mathf.RoundToInt(TownProjection.Ground(new Vector2(sample.X, sample.Y)).Y)
                - origin.Y - wallRise;
            int roof = ground - TownProjection.ScreenHeight(lift);
            for (int y = roof; y <= ground; y++)
                if (image.GetPixel(sample.X, y).A < .99f)
                    return $"Open wall below lean-to facing {join} at {sample.X},{y}";
        }

        string roofFeatureFailure = CheckProjectedRidgeFeature(example, materials, tile);
        if (roofFeatureFailure.Length > 0) return roofFeatureFailure;
        string gableVentFailure = CheckNorthSouthRidgeVent(example, materials, tile);
        if (gableVentFailure.Length > 0) return gableVentFailure;
        using var facadeProbe = new TownFacadeDoorProbe();
        string doorFailure = facadeProbe.Check();
        if (doorFailure.Length > 0) return doorFailure;
        var referenceEntranceErrors = ProceduralTownAudit.Verify(
            ProceduralTownExperiment.ReferenceStreet(1010));
        if (referenceEntranceErrors.Count > 0)
            return $"Reference street: {referenceEntranceErrors[0]}";
        foreach (int seed in new[] { 1009, 1010, 1011, 1012, 4103 })
        {
            var generatedTown = ProceduralTownExperiment.Generate(seed);
            var entranceErrors = ProceduralTownAudit.Verify(generatedTown);
            if (entranceErrors.Count > 0)
                return $"Seed {seed}: {entranceErrors[0]}";
            if (generatedTown.Layout.Buildings.Count < 8)
                return $"Seed {seed}: south-facing entrances reduced the town below eight buildings";
            var seedPlan = ProceduralTownArchitecture.Plan(generatedTown)
                .FirstOrDefault(plan => plan.Volumes.Count > 1);
            if (seedPlan is null) continue;
            string northGableFailure = CheckNorthGableCoverage(seedPlan, materials, tile);
            if (northGableFailure.Length > 0) return $"Seed {seed}: {northGableFailure}";
        }
        string seededSouthFailure = CheckSeededSouthGables(materials, tile);
        if (seededSouthFailure.Length > 0) return seededSouthFailure;
        GD.Print($"PASS: {count} compound buildings preserve floor/portal; L/U depth and four lean-to directions project cleanly");
        return "";

        float MeanProjectedRow(HashSet<Vector2I> cells, int row) => cells.Where(c => c.Y == row)
            .Average(c => TownProjection.Ground(new Vector2((c.X + .5f) * tile, (c.Y + .5f) * tile)).Y);
    }

    private static string CheckSeededSouthGables(TownBuildingMaterials materials, int tile)
    {
        int sharedExamples = 0;
        foreach (int seed in new[] { 1009, 1010, 1011, 1012, 1013, 1014 })
        {
            bool checkedSouthGable = false, checkedSharedWall = false;
            foreach (TownConstruction plan in ProceduralTownArchitecture.Plan(
                ProceduralTownExperiment.Generate(seed)))
            {
                using var assembled = ProceduralTownArchitecture.Assemble(plan, materials, massingOnly: true);
                Vector2I origin = plan.Elevation.Destination.Position;
                foreach (TownStructure volume in plan.Volumes)
                {
                    var cells = volume.Cells;
                    int minX = cells.Min(c => c.X), maxX = cells.Max(c => c.X);
                    int minY = cells.Min(c => c.Y), maxY = cells.Max(c => c.Y);
                    for (int row = minY; row <= maxY; row++)
                    for (int x = minX; x <= maxX;)
                    {
                        Vector2I cell = new(x, row);
                        if (!cells.Contains(cell) || cells.Contains(cell + Vector2I.Down))
                        {
                            x++;
                            continue;
                        }
                        int start = x++;
                        while (x <= maxX && cells.Contains(new Vector2I(x, row))
                            && !cells.Contains(new Vector2I(x, row) + Vector2I.Down)) x++;
                        int end = x - 1;
                        if (end - start + 1 < 2) continue;
                        int worldX = (start + end + 1) * tile / 2;
                        int worldY = (row + 1) * tile;
                        Vector2 ground = TownProjection.Ground(new Vector2(worldX, worldY));
                        int px = Mathf.RoundToInt(ground.X) - origin.X;
                        int wallTop = Mathf.RoundToInt(ground.Y) - origin.Y
                            - TownProjection.ScreenHeight(volume.WallHeight);
                        Color pixel = assembled.GetPixel(px, wallTop - 4);
                        if (pixel.ToHtml(false) == TownMassingPalette.Wall.ToHtml(false))
                            checkedSouthGable = true;
                    }

                    foreach (var edge in volume.SharedEdges)
                    {
                        if (!cells.Contains(edge.Cell) || cells.Contains(edge.Cell + edge.Direction)
                            || edge.Direction == Vector2I.Up) continue;
                        int ground = Mathf.RoundToInt(TownProjection.Ground(
                            new Vector2(0, (edge.Cell.Y + 1) * tile)).Y) - origin.Y;
                        int top = ground - TownProjection.ScreenHeight(volume.WallHeight);
                        int px = edge.Direction switch
                        {
                            { X: < 0 } => edge.Cell.X * tile - origin.X + 4,
                            { X: > 0 } => (edge.Cell.X + 1) * tile - origin.X - 5,
                            _ => edge.Cell.X * tile - origin.X + tile / 2,
                        };
                        Color expected = edge.Direction.Y == 0
                            ? TownMassingPalette.Side : TownMassingPalette.Wall;
                        Color shared = assembled.GetPixel(px, top + 8);
                        if (shared.A < .99f) return $"Seed {seed} exposes terrain through shared edge {edge}";
                        if (shared.ToHtml(false) == expected.ToHtml(false))
                            checkedSharedWall = true;
                    }
                }
            }
            if (!checkedSouthGable) return $"Seed {seed} has no closed south gable on its actual frontage runs";
            if (checkedSharedWall) sharedExamples++;
        }
        if (sharedExamples < 2) return "Expected exposed shared walls in at least two generated towns";
        return "";
    }

    private static string CheckNorthGableCoverage(TownConstruction template,
        TownBuildingMaterials materials, int tile)
    {
        // Reuse generated material/style/elevation data from seeded plans while
        // isolating a tall north–south gable. Its peak must be a closed wall.
        var source = template.Structure;
        var cells = new HashSet<Vector2I>();
        for (int row = 0; row < 4; row++)
        for (int column = 0; column < 3; column++) cells.Add(new Vector2I(column, row));
        var door = new Vector2I(1, 3);
        var entrance = source.Building.Entrance with
        {
            DoorCell = door, InteriorCell = door + Vector2I.Up,
            RouteToRoad = new[] { door + Vector2I.Down },
        };
        var building = source.Building with
        {
            Use = ProceduralTownParcels.BuildingUse.Shop,
            Shape = ProceduralTownParcels.FootprintShape.Rectangle,
            FootprintCells = cells.ToArray(), Entrance = entrance,
        };
        var structure = source with
        {
            Building = building, Cells = cells, Storeys = 1, RoofMaterial = "slate",
            HigherWall = Vector2I.Zero, HasLowWing = false,
            SharedEdges = new HashSet<(Vector2I, Vector2I)>(),
        };
        int wallRise = TownProjection.ScreenHeight(structure.WallHeight);
        var origin = new Vector2I(-28, -wallRise - 112);
        int projectedDepth = Mathf.RoundToInt(4 * tile * TownProjection.DepthScale);
        using var image = Image.CreateEmpty(3 * tile + 56, wallRise + projectedDepth + 116,
            false, Image.Format.Rgba8);
        ProceduralTownRoofs.Paint(image, structure, origin, structure.WallHeight, materials, massingOnly: true);

        int localCenter = 3 * tile / 2;
        int lift = Mathf.RoundToInt(Math.Min(localCenter, 3 * tile - 1 - localCenter)
            * .64f * ProceduralTownRoofs.StandardRoofRiseScale);
        Vector2 ground = TownProjection.Ground(new Vector2(localCenter, 0));
        int x = Mathf.RoundToInt(ground.X) - origin.X;
        int y = Mathf.RoundToInt(ground.Y) - origin.Y - wallRise - TownProjection.ScreenHeight(lift);
        Color actual = image.GetPixel(x, y + 4);
        Color expected = TownMassingPalette.Wall;
        if (Mathf.Abs(actual.R - expected.R) + Mathf.Abs(actual.G - expected.G)
            + Mathf.Abs(actual.B - expected.B) + Mathf.Abs(actual.A - expected.A) > .01f)
            return "The north ridge silhouette has an open gable peak";

        var sharedStructure = structure with
        {
            SharedEdges = new HashSet<(Vector2I, Vector2I)>
            {
                (Vector2I.Zero, Vector2I.Left),
            },
        };
        using var shared = Image.CreateEmpty(3 * tile + 56, wallRise + projectedDepth + 116,
            false, Image.Format.Rgba8);
        ProceduralTownFacades.Paint(shared, sharedStructure, origin,
            sharedStructure.WallHeight, materials, massingOnly: true);
        int sharedX = -origin.X;
        int sharedGround = Mathf.RoundToInt(TownProjection.Ground(new Vector2(0, tile)).Y) - origin.Y;
        if (shared.GetPixel(sharedX, sharedGround - wallRise + 1)
            .ToHtml(false) != TownMassingPalette.Side.ToHtml(false))
            return "A shared wall disappeared when its neighboring building was hidden";

        var courtCells = new HashSet<Vector2I>
        {
            new(0, 0), new(1, 0), new(2, 0), new(0, 1), new(2, 1),
            new(0, 2), new(1, 2), new(2, 2),
        };
        var courtBuilding = building with
        {
            Shape = ProceduralTownParcels.FootprintShape.U,
            FootprintCells = courtCells.ToArray(),
        };
        var courtStructure = structure with { Building = courtBuilding, Cells = courtCells };
        using var court = Image.CreateEmpty(3 * tile + 56, wallRise + projectedDepth + 116,
            false, Image.Format.Rgba8);
        ProceduralTownRoofs.Paint(court, courtStructure, origin, courtStructure.WallHeight,
            materials, massingOnly: true);
        Vector2 courtGround = TownProjection.Ground(new Vector2(3 * tile / 2f, 3 * tile / 2f));
        int courtX = Mathf.RoundToInt(courtGround.X) - origin.X;
        int courtY = Mathf.RoundToInt(courtGround.Y) - origin.Y - 4;
        if (court.GetPixel(courtX, courtY).A > .01f)
            return "Roof support filled the open courtyard of a U-shaped footprint";
        return "";
    }

    private static string CheckProjectedRidgeFeature(TownConstruction template,
        TownBuildingMaterials materials, int tile)
    {
        var cells = new HashSet<Vector2I>();
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++) cells.Add(new Vector2I(x, y));
        var door = new Vector2I(1, 3);
        var entrance = template.Structure.Building.Entrance with
        {
            DoorCell = door, InteriorCell = door + Vector2I.Up,
            RouteToRoad = new[] { door + Vector2I.Down },
        };
        var building = template.Structure.Building with
        {
            Use = ProceduralTownParcels.BuildingUse.Hall,
            Shape = ProceduralTownParcels.FootprintShape.Rectangle,
            FootprintCells = cells.ToArray(), Entrance = entrance,
        };
        var structure = template.Structure with
        {
            Building = building, Cells = cells, Storeys = 1, RoofMaterial = "terracotta",
            WallMaterial = "stone", Style = 1, HigherWall = Vector2I.Zero,
            HasLowWing = false, SharedEdges = new HashSet<(Vector2I, Vector2I)>(),
        };
        int wallRise = TownProjection.ScreenHeight(structure.WallHeight);
        var origin = new Vector2I(-28, -wallRise - 112);
        int projectedDepth = Mathf.RoundToInt(4 * tile * TownProjection.DepthScale);
        using var image = Image.CreateEmpty(4 * tile + 56, wallRise + projectedDepth + 116,
            false, Image.Format.Rgba8);
        ProceduralTownRoofs.Paint(image, structure, origin, structure.WallHeight, materials);

        Image? source = materials.Get("guild_clock");
        if (source is null) return "The Hall ridge feature asset is missing";
        using var feature = (Image)source.Duplicate();
        int featureWidth = Math.Max(1, source.GetWidth() * 3 / 4);
        int featureHeight = Math.Max(1, TownProjection.ScreenHeight(source.GetHeight() * 3 / 4));
        feature.Resize(featureWidth, featureHeight, Image.Interpolation.Nearest);
        int px = 2 * tile, py = 2 * tile + Math.Max(8, Math.Min(tile, 24));
        float pitch = structure.Civic ? .72f : .60f;
        int localY = py;
        int across = Math.Min(localY, 4 * tile - 1 - localY);
        int level = across + 1;
        int lift = Mathf.RoundToInt(Math.Max(level - 1, 0) * pitch);
        Vector2 anchor = TownProjection.Ground(new Vector2(px, py));
        int baselineX = Mathf.RoundToInt(anchor.X) - origin.X;
        int baselineY = Mathf.RoundToInt(anchor.Y) - origin.Y - wallRise - TownProjection.ScreenHeight(lift);
        int startX = baselineX - featureWidth / 2;
        int startY = baselineY - featureHeight;
        for (int y = 0; y < feature.GetHeight(); y++)
        for (int x = 0; x < feature.GetWidth(); x++)
        {
            Color pixel = feature.GetPixel(x, y);
            if (pixel.A < .99f) continue;
            Color actual = image.GetPixel(startX + x, startY + y);
            float difference = Mathf.Abs(actual.R - pixel.R) + Mathf.Abs(actual.G - pixel.G)
                + Mathf.Abs(actual.B - pixel.B) + Mathf.Abs(actual.A - pixel.A);
            if (difference > .05f)
                return "The Hall ridge feature is not pinned to the projected roof surface";
        }
        if (TownProjection.ScreenHeight(lift) <= 0 || across <= 0)
            return "The pitched roof collapsed to a flat plane";
        return "";
    }

    private static string CheckNorthSouthRidgeVent(TownConstruction template,
        TownBuildingMaterials materials, int tile)
    {
        Image? source = materials.Get("clean_vent");
        if (source is null) return "Missing the native clean gable vent asset";
        var cells = new HashSet<Vector2I>();
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 3; x++) cells.Add(new Vector2I(x, y));
        var door = new Vector2I(1, 3);
        var entrance = template.Structure.Building.Entrance with
        {
            DoorCell = door, InteriorCell = door + Vector2I.Up,
            RouteToRoad = new[] { door + Vector2I.Down },
        };
        var building = template.Structure.Building with
        {
            Use = ProceduralTownParcels.BuildingUse.Home,
            Shape = ProceduralTownParcels.FootprintShape.Rectangle,
            FootprintCells = cells.ToArray(), Entrance = entrance,
        };
        var structure = template.Structure with
        {
            Building = building, Cells = cells, Storeys = 1, RoofMaterial = "slate",
            WallMaterial = "plaster", Style = 0, HigherWall = Vector2I.Zero,
            HasLowWing = false, SharedEdges = new HashSet<(Vector2I, Vector2I)>(),
        };
        int wallRise = TownProjection.ScreenHeight(structure.WallHeight);
        var origin = new Vector2I(-28, -wallRise - 112);
        int projectedDepth = Mathf.RoundToInt(4 * tile * TownProjection.DepthScale);
        using var image = Image.CreateEmpty(3 * tile + 56, wallRise + projectedDepth + 116,
            false, Image.Format.Rgba8);
        ProceduralTownRoofs.Paint(image, structure, origin, structure.WallHeight, materials);

        using var vent = (Image)source.Duplicate();
        int ventWidth = 14;
        int ventHeight = TownProjection.ScreenHeight(14);
        vent.Resize(ventWidth, ventHeight, Image.Interpolation.Nearest);
        int localCenter = (3 * tile - 1) / 2;
        int across = Math.Min(localCenter, 3 * tile - 1 - localCenter);
        int pitchLift = Mathf.RoundToInt(across * .64f * ProceduralTownRoofs.StandardRoofRiseScale);
        int peakRise = TownProjection.ScreenHeight(pitchLift);
        int baseY = 4 * tile - 1;
        Vector2 ground = TownProjection.Ground(new Vector2(localCenter, baseY));
        int centerX = Mathf.RoundToInt(ground.X) - origin.X;
        int centerY = Mathf.RoundToInt(ground.Y) - origin.Y - wallRise - Math.Max(8, peakRise * 45 / 100);
        foreach (int center in new[] { centerX - 10, centerX + 10 })
        {
            int left = center - ventWidth / 2, top = centerY - ventHeight / 2;
            for (int y = 0; y < vent.GetHeight(); y++)
            for (int x = 0; x < vent.GetWidth(); x++)
            {
                Color pixel = vent.GetPixel(x, y);
                if (pixel.A < .99f) continue;
                Color actual = image.GetPixel(left + x, top + y);
                float difference = Mathf.Abs(actual.R - pixel.R) + Mathf.Abs(actual.G - pixel.G)
                    + Mathf.Abs(actual.B - pixel.B) + Mathf.Abs(actual.A - pixel.A);
                if (difference > .05f)
                    return "A north–south ridge failed to place its paired vents on the street gable";
            }
        }
        // Identical pitch on a shop gets the glazed bell front. Test both
        // styles at the actual eave rather than counting arbitrary blue pixels.
        var glazing = new TownWindowLight();
        var merchant = structure with { Style=1, Windows=glazing,
            Building=building with { Use=ProceduralTownParcels.BuildingUse.Shop } };
        image.Fill(Colors.Transparent);
        ProceduralTownRoofs.Paint(image, merchant, origin, merchant.WallHeight, materials);
        if (glazing.Finish(image) is not { } window ||
            !window.Bounds.HasPoint(new Vector2I(centerX,centerY)))
            return "Missing glazed loft on narrow merchant frontage";
        return "";
    }

    private static (Vector2 A, Vector2 B) SharedEdge(Vector2I cell, Vector2I direction, int tile)
    {
        if (direction == Vector2I.Left || direction == Vector2I.Right)
        {
            float x = (cell.X + (direction == Vector2I.Right ? 1 : 0)) * tile;
            return (new Vector2(x, cell.Y * tile), new Vector2(x, (cell.Y + 1) * tile));
        }
        float y = (cell.Y + (direction == Vector2I.Down ? 1 : 0)) * tile;
        return (new Vector2(cell.X * tile, y), new Vector2((cell.X + 1) * tile, y));
    }
}
