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

    public bool Civic => Building.Use is Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine;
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

internal sealed record TownConstruction(TownStructure Structure, TownElevation Elevation);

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
        int left = cells.Min(cell => cell.X) * Tile - 20;
        int right = (cells.Max(cell => cell.X) + 1) * Tile + 20;
        int top = cells.Min(cell => cell.Y) * Tile - structure.WallHeight - 112;
        int bottom = (cells.Max(cell => cell.Y) + 1) * Tile;
        var elevation = new TownElevation(building.Id, $"{wall}_{roof}", new Rect2I(left, top, right - left, bottom - top),
            structure.Threshold, structure.DoorHeight, structure.Facing == Vector2I.Down, structure.DoorWidth,
            structure.Facing, structure.Storeys, cells.Count);
        return new TownConstruction(structure, elevation);
    }

    internal static void PaintShadows(Image canvas, IReadOnlyList<TownConstruction> buildings)
    {
        foreach (TownConstruction building in buildings)
        foreach (var cell in building.Structure.Cells)
        {
            if (building.Structure.Cells.Contains(cell + Vector2I.Down)) continue;
            int x = cell.X * Tile, y = (cell.Y + 1) * Tile;
            for (int depth = 0; depth < 15; depth++)
            {
                int py = y + depth;
                if (py >= canvas.GetHeight()) break;
                float opacity = (15 - depth) / 48f;
                for (int px = x + depth / 2; px < x + Tile + depth / 2 && px < canvas.GetWidth(); px++)
                {
                    Color ground = canvas.GetPixel(px, py);
                    canvas.SetPixel(px, py, ground.Lerp(new Color("#2a2920"), opacity));
                }
            }
        }
    }

    internal static Image Assemble(TownConstruction building, TownBuildingMaterials materials)
    {
        var bounds = building.Elevation.Destination;
        var art = Image.CreateEmpty(bounds.Size.X, bounds.Size.Y, false, Image.Format.Rgba8);
        try
        {
            var structure = building.Structure;
            ProceduralTownFacades.Paint(art, structure, bounds.Position, structure.WallHeight, materials);
            ProceduralTownRoofs.Paint(art, structure, bounds.Position, structure.WallHeight, materials);
            return art;
        }
        catch
        {
            art.Dispose();
            throw;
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
        }
        _loaded.Add(key, image);
        return image;
    }
}
