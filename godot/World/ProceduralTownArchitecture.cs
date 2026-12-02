using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

internal sealed record TownStructure(Layout.Building Building, IReadOnlySet<Vector2I> Cells,
    int Storeys, string RoofMaterial, string WallMaterial, int Style)
{
    public const int GroundStorey = 84;
    public const int UpperStorey = 50;

    public bool HasLowWing { get; init; }
    public Vector2I HigherWall { get; init; }
    public bool LowWing => HigherWall != Vector2I.Zero;
    public bool Civic => Building.Use is Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine;
    public string WallFinish => WallMaterial switch
    {
        "timber" => "chestnut_board",
        "stone" => Building.Use == Layout.BuildingUse.Guardhouse ? "rubble" : "limestone",
        _ => (Style % 4) switch { 1 => "lime_rose", 2 => "lime_sage", _ => "lime_cream" },
    };
    public string RoofFinish => RoofMaterial switch
    {
        "terracotta" => Style % 2 == 0 ? "clay_burnished" : "clay_rose",
        "shingle" => Style % 2 == 0 ? "shake_ash" : "shake_chestnut",
        _ => Style % 2 == 0 ? "slate_marine" : "slate_lichen",
    };
    public int WallHeight => GroundStorey + (Storeys - 1) * UpperStorey;
    public int DoorHeight => Civic ? 59 : 54;
    public int DoorWidth => Civic ? 44 : 40;
    public Vector2I Facing => Building.Entrance.RouteToRoad.Count > 0
        ? Building.Entrance.RouteToRoad[0] - Building.Entrance.DoorCell : Vector2I.Down;
    public Vector2 Threshold => ((Vector2)Building.Entrance.DoorCell + Vector2.One * .5f
        + (Vector2)Facing * .5f) * ProceduralTownExperiment.TilePixels;
}

internal sealed record TownElevation(string BuildingId, string AssetKey, Rect2I Destination, Vector2 Portal,
    int DoorHeight, bool PortalFacesRoute, int DoorWidth, Vector2I Facing, int Storeys, int FloorArea)
{
    public int GroundY => Destination.End.Y;
}

internal sealed record TownConstruction(TownStructure Structure, TownElevation Elevation, IReadOnlyList<TownStructure> Volumes);

internal static class ProceduralTownArchitecture
{
    private const int Tile = ProceduralTownExperiment.TilePixels;

    internal static IReadOnlyList<TownConstruction> Plan(ProceduralTownExperiment town)
    {
        return town.Layout.Buildings.Where(building => building.FootprintCells.Count > 0)
            .Select(building => PlanBuilding(building, town.Layout.Seed))
            .OrderBy(building => building.Elevation.GroundY)
            .ThenBy(building => building.Structure.Building.Id, StringComparer.Ordinal)
            .ToArray();
    }

    private static TownConstruction PlanBuilding(Layout.Building building, int seed)
    {
        uint hash = unchecked((uint)seed * 16777619);
        foreach (char character in building.Id) hash = unchecked((hash ^ character) * 16777619);
        int style = (int)(hash % 12);
        int stories = building.Use switch
        {
            Layout.BuildingUse.Hall => 3,
            Layout.BuildingUse.Inn or Layout.BuildingUse.Shrine or Layout.BuildingUse.Guardhouse => 2,
            Layout.BuildingUse.Shop => 2 + (style == 9 ? 1 : 0),
            Layout.BuildingUse.Storehouse or Layout.BuildingUse.Farmhouse => 1,
            _ => building.District is Layout.District.Civic or Layout.District.Market || style % 3 != 0 ? 2 : 1,
        };
        string wall = building.Use switch
        {
            Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine or Layout.BuildingUse.Guardhouse => "stone",
            Layout.BuildingUse.Farmhouse or Layout.BuildingUse.Storehouse => "timber",
            _ => "plaster",
        };
        string roof = building.Use switch
        {
            Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine => "terracotta",
            Layout.BuildingUse.Guardhouse => "slate",
            _ => (style % 5) switch { 0 or 1 => "slate", 2 or 3 => "terracotta", _ => "shingle" },
        };
        var cells = building.FootprintCells.ToHashSet();
        var structure = new TownStructure(building, cells, stories, roof, wall, style);
        int left = cells.Min(cell => cell.X) * Tile - 28;
        int right = (cells.Max(cell => cell.X) + 1) * Tile + 28;
        int top = cells.Min(cell => cell.Y) * Tile - structure.WallHeight - 112;
        int bottom = (cells.Max(cell => cell.Y) + 1) * Tile;
        var elevation = new TownElevation(building.Id, $"{wall}_{roof}", new Rect2I(left, top, right - left, bottom - top),
            structure.Threshold, structure.DoorHeight, structure.Facing == Vector2I.Down, structure.DoorWidth,
            structure.Facing, structure.Storeys, cells.Count);
        return new TownConstruction(structure, elevation, PlanVolumes(structure));
    }

    // The ground plan remains the source of truth for the interior and every entrance.
    // A cut along a bearing wall gives a street shop or side hall its own eaves height.
    private static IReadOnlyList<TownStructure> PlanVolumes(TownStructure house)
    {
        var cells = house.Cells;
        if (house.Storeys < 2 || cells.Count < 30) return [house];
        int west = cells.Min(c => c.X), east = cells.Max(c => c.X);
        int north = cells.Min(c => c.Y), south = cells.Max(c => c.Y);
        bool streetWing = house.Building.Use is Layout.BuildingUse.Shop or Layout.BuildingUse.Inn;
        Vector2I side = house.Style % 2 == 0 ? Vector2I.Left : Vector2I.Right;
        Vector2I[] proposals = streetWing && house.Style % 3 != 0
            ? [Vector2I.Down, side, -side] : [side, -side, Vector2I.Down];
        foreach (var direction in proposals)
        {
            int span = direction.Y != 0 ? south - north + 1 : east - west + 1;
            if (span < 5) continue;
            int width = Math.Clamp((span + 1) / 3, 2, 4);
            var annex = cells.Where(c => direction == Vector2I.Down ? south - c.Y < width :
                direction == Vector2I.Left ? c.X - west < width : east - c.X < width).ToHashSet();
            var core = cells.Except(annex).ToHashSet();
            if (annex.Count < 6 || core.Count < 16 || annex.Count * 2 > cells.Count ||
                !UsableWing(annex) || !UsableWing(core)) continue;
            // Require a broad junction, so a shed never hangs off a single corner.
            if (annex.Count(c => core.Contains(c - direction)) < 3) continue;
            var low = house with { Cells = annex, Storeys = 1, HigherWall = -direction, HasLowWing = true };
            var main = house with { Cells = core, HasLowWing = true };
            return new[] { main, low }.OrderBy(volume => volume.Cells.Max(c => c.Y))
                .ThenBy(volume => volume.LowWing ? 0 : 1).ToArray();
        }
        return [house];
    }

    private static bool UsableWing(HashSet<Vector2I> cells)
    {
        var pending = new Stack<Vector2I>();
        var seen = new HashSet<Vector2I>();
        pending.Push(cells.First());
        while (pending.TryPop(out var c))
        {
            if (!cells.Contains(c) || !seen.Add(c)) continue;
            pending.Push(c + Vector2I.Left);
            pending.Push(c + Vector2I.Right);
            pending.Push(c + Vector2I.Up);
            pending.Push(c + Vector2I.Down);
        }
        return seen.Count == cells.Count && cells.Any(c => cells.Contains(c + Vector2I.Right)
            && cells.Contains(c + Vector2I.Down) && cells.Contains(c + Vector2I.One));
    }

    internal static void PaintShadows(Image canvas, IReadOnlyList<TownConstruction> buildings)
    {
        // Trace just the sun-facing ground silhouette. A max mask prevents dark seams
        // where adjoining wings cast shadows over the same cobbles.
        var ink = new Color("#29263b");
        foreach (TownConstruction building in buildings)
        {
            var cells = building.Structure.Cells;
            int length = 10 + building.Structure.Storeys * 5;
            int x0 = cells.Min(c => c.X) * Tile;
            int y0 = cells.Min(c => c.Y) * Tile;
            int w = (cells.Max(c => c.X) + 1) * Tile - x0 + length + 1;
            int h = (cells.Max(c => c.Y) + 1) * Tile - y0 + length + 1;
            var shade = new byte[w * h];
            foreach (var volume in building.Volumes)
            foreach (var cell in volume.Cells)
            {
                int projection = 10 + volume.Storeys * 5;
                int cornerX = (cell.X + 1) * Tile - x0;
                int cornerY = (cell.Y + 1) * Tile - y0;
                bool south = !cells.Contains(cell + Vector2I.Down);
                bool east = !cells.Contains(cell + Vector2I.Right);
                if (!south && !east) continue;
                for (int d = 0; d < projection; d++)
                {
                    int dx = d * 3 / 4;
                    byte density = (byte)(42 + 62 * (1f - (float)d / projection));
                    if (projection - d < 4) density = (byte)(density * (projection - d) / 4);
                    for (int i = 0; i < Tile; i++)
                    {
                        if (south) Mark(cornerX - Tile + i + dx, cornerY + d, density);
                        if (east) Mark(cornerX + dx, cornerY - Tile + i + d, density);
                    }
                }
            }
            for (int y = 0; y < h && y0 + y < canvas.GetHeight(); y++)
            for (int x = 0; x < w && x0 + x < canvas.GetWidth(); x++)
            {
                byte alpha = shade[y * w + x];
                if (alpha == 0) continue;
                var color = canvas.GetPixel(x0 + x, y0 + y);
                canvas.SetPixel(x0 + x, y0 + y, color.Lerp(ink, alpha / 255f));
            }

            void Mark(int x, int y, byte strength)
            {
                int index = y * w + x;
                if (shade[index] < strength) shade[index] = strength;
            }
        }
    }

    internal static Image Assemble(TownConstruction building, TownBuildingMaterials materials)
    {
        var bounds = building.Elevation.Destination;
        var art = Image.CreateEmpty(bounds.Size.X, bounds.Size.Y, false, Image.Format.Rgba8);
        try
        {
            foreach (var volume in building.Volumes)
            {
                ProceduralTownFacades.Paint(art, volume, bounds.Position, volume.WallHeight, materials);
                ProceduralTownRoofs.Paint(art, volume, bounds.Position, volume.WallHeight, materials);
                PaintEntranceFitting(art, volume, bounds.Position, materials);
            }
            return art;
        }
        catch
        {
            art.Dispose();
            throw;
        }
    }

    private static void PaintEntranceFitting(Image canvas, TownStructure volume, Vector2I origin,
        TownBuildingMaterials materials)
    {
        var door = volume.Building.Entrance.DoorCell;
        if (!volume.Cells.Contains(door)) return;
        var facing = volume.Facing;
        Vector2I threshold = (Vector2I)volume.Threshold - origin;
        if (facing.X != 0 && materials.Get("alley_hood") is { } hood)
        {
            // The wall post sits two pixels inside the sill. The return, lamp and
            // projecting canopy remain visible from the alley on either side.
            using var side = (Image)hood.Duplicate();
            if (facing.X > 0) side.FlipX();
            int x = facing.X > 0 ? threshold.X - 2 : threshold.X - side.GetWidth() + 2;
            canvas.BlendRect(side, new Rect2I(Vector2I.Zero, side.GetSize()),
                new Vector2I(x, threshold.Y - side.GetHeight()));
        }
        else if (facing == Vector2I.Down && volume.Building.Use is Layout.BuildingUse.Inn
                 && materials.Get("key_sign") is { } sign)
        {
            // The innkeeper's key hangs beside the door on an existing wall bay.
            bool left = volume.Cells.Contains(door + Vector2I.Left);
            if (!left && !volume.Cells.Contains(door + Vector2I.Right)) return;
            using var bracket = (Image)sign.Duplicate();
            if (!left) bracket.FlipX();
            int x = left ? threshold.X - 39 - bracket.GetWidth() : threshold.X + 39;
            canvas.BlendRect(bracket, new Rect2I(Vector2I.Zero, bracket.GetSize()),
                new Vector2I(x, threshold.Y - volume.DoorHeight - 2));
        }
    }
}

internal sealed class TownBuildingMaterials
{
    private const string Folder = "res://Assets/Art/ProceduralTown/";
    private static readonly IReadOnlyDictionary<string, string> LegacyParts = new Dictionary<string, string>
    {
        ["stone"] = "wall_stone", ["plaster"] = "wall_plaster", ["timber"] = "wall_timber",
        ["slate"] = "roof_slate", ["terracotta"] = "roof_terracotta", ["shingle"] = "roof_shingle",
        ["door_arch"] = "door", ["door_oak"] = "door", ["window_stone"] = "window", ["window_oak"] = "window",
        ["shop_window"] = "flower_window", ["window_bay"] = "roof_bay", ["awning"] = "awning", ["lamp"] = "street_lamp",
        ["dormer"] = "roof_dormer", ["chimney"] = "chimney", ["gable"] = "gable", ["turret"] = "roof_turret",
    };

    private readonly Dictionary<string, Image?> _loaded = new(StringComparer.Ordinal);

    internal Image? Get(string key)
    {
        if (_loaded.TryGetValue(key, out var image)) return image;
        string path = $"{Folder}Modular/{key}.png";
        if (!ResourceLoader.Exists(path) && LegacyParts.TryGetValue(key, out string? legacy))
            path = $"{Folder}{legacy}.png";
        if (ResourceLoader.Exists(path))
        {
            using var texture = GD.Load<Texture2D>(path);
            image = texture?.GetImage();
            if (image is not null && image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        }
        _loaded.Add(key, image);
        return image;
    }
}
