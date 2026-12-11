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
    public IReadOnlySet<(Vector2I Cell, Vector2I Direction)> SharedEdges { get; init; } =
        new HashSet<(Vector2I Cell, Vector2I Direction)>();
    public const int GroundStorey = 84;
    public const int UpperStorey = 50;

    internal Action<Rect2I, bool>? RecordPortal { get; init; }
    internal TownWindowLight? Windows { get; init; }
    internal bool LowClock { get; init; }
    public int BackClearance { get; init; } = 99;
    public int Glaze { get; init; }
    public bool HasLowWing { get; init; }
    public Vector2I HigherWall { get; init; }
    /// <summary>Available high-side rise for a lean-to roof, after keeping a clear window reveal.</summary>
    public int LowWingRise { get; init; }
    public bool LowWing => HigherWall != Vector2I.Zero;
    public bool Civic => Building.Use is Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine;
    public string WallFinish => WallMaterial switch
    {
        "timber" => "clean_wall_timber",
        "stone" => "clean_wall_stone",
        _ => "clean_wall_plaster",
    };
    public string RoofFinish => RoofMaterial switch
    {
        "slate" => "clean_roof_slate",
        "terracotta" => "clean_roof_terracotta",
        _ => "clean_roof_cedar",
    };
    public int BaseStorey { get; init; } = GroundStorey;
    public int WallHeight => BaseStorey + (Storeys - 1) * UpperStorey;
    public int DoorHeight => BaseStorey - 4;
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

    internal static IReadOnlyList<TownConstruction> Plan(ProceduralTownExperiment town,
        IReadOnlySet<int>? northernFrontage = null, bool campaign = false)
    {
        var finishes = new Dictionary<Vector2I, TownStructure>();
        return town.Layout.Buildings.Where(building => building.FootprintCells.Count > 0)
            .OrderByDescending(b => b.IsPlazaFront).ThenBy(b => b.Id, StringComparer.Ordinal)
            .Select(building =>
            {
                var otherCells = town.Layout.Buildings.Where(other => other.Id != building.Id)
                    .SelectMany(other => other.FootprintCells).ToHashSet();
                var declaredShared = building.SharedWallCells.ToHashSet();
                var sharedEdges = declaredShared.SelectMany(cell => Cardinal
                    .Where(direction => otherCells.Contains(cell + direction))
                    .Select(direction => (Cell: cell, Direction: direction))).ToHashSet();
                // A southern street may border a separate saved settlement.
                // Its nearest door can be two projected rows north of the seam.
                int clearance = 99;
                if (northernFrontage != null)
                    foreach (var cell in building.FootprintCells)
                        if (northernFrontage.Contains(cell.X))
                            clearance = Math.Min(clearance, cell.Y + 2);
                foreach (var cell in building.FootprintCells)
                    for (int dy = 1; dy <= Math.Min(12, clearance); dy++)
                        if (otherCells.Contains(cell + Vector2I.Up * dy)) clearance = dy - 1;
                // Shared walls carry the local roofing tradition. Exclude
                // civic landmarks and prefer the longest actual wall, not
                // nearby houses on the opposite side of an alley.
                var adjoining = sharedEdges.Select(e => finishes.GetValueOrDefault(e.Cell + e.Direction))
                    .Where(h => h is { Civic: false }).GroupBy(h => h!.Building.Id)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                    .FirstOrDefault()?.First();
                var house = PlanBuilding(building, town.Layout.Seed, sharedEdges, clearance,
                    adjoining, town.IsReferenceStreet, campaign);
                if (building.IsPlazaFront)
                {
                    var door = building.Entrance.DoorCell;
                    bool cramped = otherCells.Any(p => Math.Abs(p.X - door.X) <= 1
                        && door.Y > p.Y && (door.Y - p.Y) * 22 < 302)
                        || (northernFrontage?.Contains(door.X) == true && (door.Y + 3) * 22 < 302);
                    if (cramped) house = house with { Structure = house.Structure with { LowClock = true } };
                }
                foreach (var cell in building.FootprintCells) finishes[cell] = house.Structure;
                return house;
            })
            .OrderBy(building => building.Elevation.GroundY)
            .ThenBy(building => building.Structure.Building.Id, StringComparer.Ordinal)
            .ToArray();
    }

    private static TownConstruction PlanBuilding(Layout.Building building, int seed,
        IReadOnlySet<(Vector2I Cell, Vector2I Direction)> sharedEdges, int clearance, TownStructure? adjoining, bool reference, bool campaign)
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
        if (clearance < 5) stories = 1;
        else if (clearance <= 6) stories = Math.Min(stories, 2);
        string wall = building.Use switch
        {
            Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine or Layout.BuildingUse.Guardhouse => "stone",
            Layout.BuildingUse.Workshop or Layout.BuildingUse.Farmhouse or Layout.BuildingUse.Storehouse => "timber",
            _ => "plaster",
        };
        bool sharesWestPartyWall = sharedEdges.Any(edge => edge.Direction == Vector2I.Left);
        bool sharesEastPartyWall = sharedEdges.Any(edge => edge.Direction == Vector2I.Right);
        string roof = building.Use switch
        {
            Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine => "terracotta",
            Layout.BuildingUse.Guardhouse => "slate",
            Layout.BuildingUse.Inn => "terracotta",
            Layout.BuildingUse.Workshop => "shingle",
            Layout.BuildingUse.Shop when sharesWestPartyWall && !sharesEastPartyWall => "slate",
            Layout.BuildingUse.Shop when sharesEastPartyWall && !sharesWestPartyWall => "terracotta",
            Layout.BuildingUse.Shop => (style % 2 == 0 ? "slate" : "terracotta"),
            Layout.BuildingUse.Storehouse => style % 3 == 0 ? "slate" : "shingle",
            _ => (style % 5) switch { 0 or 1 => "slate", 2 or 3 => "terracotta", _ => "shingle" },
        };
        // Give the town a dominant tile family while preserving functional
        // exceptions (wood yards, inns, public buildings).
        int glaze = style;
        if (!reference && building.Use is not (Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine))
        {
            string local = (uint)seed % 3 == 0 ? "terracotta" : "slate";
            if (wall == "plaster" && style % 4 != 0 && building.Use != Layout.BuildingUse.Inn)
                roof = local;
            if (adjoining != null)
            {
                roof = adjoining.RoofMaterial;
                glaze = (adjoining.Glaze + 1 + style % 2) % 3;
            }
        }
        var cells = building.FootprintCells.ToHashSet();
        // Keep domestic eaves and arches near the traveler scale. Civic halls
        // and shrines retain their taller entrance, with the same sightline budget.
        int headroom = Mathf.FloorToInt((clearance * 22 - 15) / TownProjection.HeightScale)
            - (stories - 1) * TownStructure.UpperStorey;
        int groundCeiling = building.Use is Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine ? 102 : 92;
        var structure = new TownStructure(building, cells, stories, roof, wall, style)
        {
            SharedEdges = sharedEdges, BackClearance = clearance, Glaze = glaze,
            BaseStorey = campaign ? Math.Clamp(headroom, TownStructure.GroundStorey, groundCeiling) : TownStructure.GroundStorey,
        };
        Vector2[] corners =
        [
            TownProjection.Ground(new Vector2(cells.Min(cell => cell.X) * Tile, cells.Min(cell => cell.Y) * Tile)),
            TownProjection.Ground(new Vector2((cells.Max(cell => cell.X) + 1) * Tile, cells.Min(cell => cell.Y) * Tile)),
            TownProjection.Ground(new Vector2(cells.Min(cell => cell.X) * Tile, (cells.Max(cell => cell.Y) + 1) * Tile)),
            TownProjection.Ground(new Vector2((cells.Max(cell => cell.X) + 1) * Tile, (cells.Max(cell => cell.Y) + 1) * Tile)),
        ];
        int left = Mathf.FloorToInt(corners.Min(point => point.X)) - 28;
        int right = Mathf.CeilToInt(corners.Max(point => point.X)) + 28;
        int towerRise = building.IsPlazaFront ? 80 : 0;
        int top = Mathf.FloorToInt(corners.Min(point => point.Y))
            - TownProjection.ScreenHeight(structure.WallHeight) - 112 - towerRise;
        int bottom = Mathf.CeilToInt(corners.Max(point => point.Y));
        var elevation = new TownElevation(building.Id, $"{wall}_{roof}", new Rect2I(left, top, right - left, bottom - top),
            TownProjection.Ground(structure.Threshold), TownProjection.ScreenHeight(structure.DoorHeight),
            structure.Facing == Vector2I.Down, structure.DoorWidth,
            structure.Facing, structure.Storeys, cells.Count);
        return new TownConstruction(structure, elevation, PlanVolumes(structure));
    }

    private static readonly Vector2I[] Cardinal =
        [Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down];

    // The ground plan remains the source of truth for the interior and every entrance.
    // A cut along a bearing wall gives a street shop or side hall its own eaves height.
    private static IReadOnlyList<TownStructure> PlanVolumes(TownStructure house)
    {
        var cells = house.Cells;
        if (house.Storeys < 2 || cells.Count < 30) return [house];
        // A U plan already has three strong wings around a real court. Splitting
        // it into a bar and an annex would roof over the court and erase the
        // workshop's most useful silhouette.
        if (house.Building.Shape == Layout.FootprintShape.U) return [house];
        int west = cells.Min(c => c.X), east = cells.Max(c => c.X);
        int north = cells.Min(c => c.Y), south = cells.Max(c => c.Y);
        // Inns with L footprints get a low street wing; the taller arm remains
        // a clear, readable principal volume. Shops instead use a narrow front
        // shop range joined to the taller rear rooms.
        Vector2I side = house.Style % 2 == 0 ? Vector2I.Left : Vector2I.Right;
        Vector2I[] proposals = house.Building.Use switch
        {
            Layout.BuildingUse.Shop => [Vector2I.Down, side, -side],
            Layout.BuildingUse.Inn when house.Building.Shape == Layout.FootprintShape.L =>
                [Vector2I.Down, side, -side],
            Layout.BuildingUse.Inn => house.Style % 3 != 0 ? [side, -side, Vector2I.Down] : Array.Empty<Vector2I>(),
            _ => [side, -side, Vector2I.Down],
        };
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
            int clearRise = Math.Max(0, house.WallHeight - house.BaseStorey - 12);
            var low = house with
            {
                Cells = annex, Storeys = 1, HigherWall = -direction, HasLowWing = true,
                LowWingRise = clearRise,
            };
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
        // Shadows are painted on the plan-ground layer, which the town renderer
        // projects once alongside streets and terrain before blitting elevations.
        var ink = new Color("#29263b");
        foreach (TownConstruction building in buildings)
        {
            var cells = building.Structure.Cells;
            int length = 19 + building.Structure.Storeys * 11;
            int x0 = cells.Min(c => c.X) * Tile;
            int y0 = cells.Min(c => c.Y) * Tile;
            int w = (cells.Max(c => c.X) + 1) * Tile - x0 + length + 1;
            int h = (cells.Max(c => c.Y) + 1) * Tile - y0 + length + 1;
            var shade = new byte[w * h];
            foreach (var volume in building.Volumes)
            foreach (var cell in volume.Cells)
            {
                    int projection = 19 + volume.Storeys * 11;
                int cornerX = (cell.X + 1) * Tile - x0;
                int cornerY = (cell.Y + 1) * Tile - y0;
                bool south = !cells.Contains(cell + Vector2I.Down);
                bool east = !cells.Contains(cell + Vector2I.Right);
                if (!south && !east) continue;
                for (int d = 0; d < projection; d++)
                {
                    int dx = d * 3 / 4;
                    float distance = (float)d / projection;
                    byte density = (byte)(130 * (1 - distance) * (1 - .23f * distance));
                    // Both half-open runs omit their common corner. Close it
                    // at each step so light cannot leak through diagonally.
                    if (south && east) Mark(cornerX + dx, cornerY + d, density);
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

    internal static Image Assemble(TownConstruction building, TownBuildingMaterials materials,
        bool massingOnly = false, TownRoofBreach? roof = null, float snow = 0, TownWindowLight? windows = null,
        Action<Rect2I, bool>? recordPortal = null)
    {
        var bounds = building.Elevation.Destination;
        var art = Image.CreateEmpty(bounds.Size.X, bounds.Size.Y, false, Image.Format.Rgba8);
        try
        {
            foreach (var volume in building.Volumes)
            {
                var section = windows == null && recordPortal == null ? volume : volume with { Windows = windows, RecordPortal = recordPortal };
                ProceduralTownFacades.Paint(art, section,
                    bounds.Position, volume.WallHeight, materials, massingOnly);
                ProceduralTownRoofs.Paint(art, section, bounds.Position, volume.WallHeight, materials, massingOnly, roof, snow);
            }
            if (!massingOnly && building.Structure.Building.IsPlazaFront)
                TownHallArt.Paint(art, building.Structure with { RecordPortal = recordPortal }, bounds.Position, materials.Get("civic_door")!, snow, windows);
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
        ["lime_worn"] = "wall_plaster", ["roof_worn_slate"] = "roof_slate", ["casement_leaded"] = "window",
        ["market_bay_fitting"] = "window_bay", ["portal_oak_carved"] = "door_arch",
        ["workshop_double_door"] = "door_oak", ["gable_timbers_carved"] = "gable",
    };

    private readonly Dictionary<string, Image?> _loaded = new(StringComparer.Ordinal);

    private readonly Dictionary<int, Image> _lime = [];

    internal Image? Wall(TownStructure house)
    {
        var wall = Get(house.WallFinish);
        if (wall is null || house.WallMaterial != "plaster") return wall;
        int tone = house.Style % 4;
        if (_lime.TryGetValue(tone, out var paint)) return paint;
        // Dye the lime, preserving the relief. Use the identical finish
        // on gables and wall returns so the joins don't change color.
        Color wash = tone switch
        {
            0 => new("ffe6d3"),
            1 => new("e0edeb"),
            2 => new("fff1db"),
            _ => new("f5dfc2")
        };
        paint = (Image)wall.Duplicate();
        for (int y = 0; y < paint.GetHeight(); y++)
            for (int x = 0; x < paint.GetWidth(); x++)
            {
                Color c = wall.GetPixel(x, y);
                float gain = .23f + .84f * (c.R * .30f + c.G * .59f + c.B * .11f);
                paint.SetPixel(x, y, new Color(Math.Min(1, wash.R * gain), Math.Min(1, wash.G * gain),
                    Math.Min(1, wash.B * gain), c.A));
            }
        return _lime[tone] = paint;
    }

    internal Image? Get(string key)
    {
        if (_loaded.TryGetValue(key, out var image)) return image;
        string path = $"{Folder}Modular/{key}" + (key.EndsWith("_emblem", StringComparison.Ordinal) ? ".svg" : ".png");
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
