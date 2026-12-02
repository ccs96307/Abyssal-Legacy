using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

/// <summary>Builds a walkable room inside the generated footprint, in town pixel coordinates.</summary>
internal static class ProceduralTownInteriors
{
    private const int Cell = ProceduralTownExperiment.TilePixels;
    private const string Art = "res://Assets/Art/CreativeTown/";

    internal sealed record RoomView(Node2D Root, IReadOnlySet<Vector2I> FloorCells,
        IReadOnlySet<Vector2I> BlockedCells, Vector2 DoorInside, Vector2 DoorOutside);

    internal static RoomView Build(ProceduralTownParcels.Building building, TownElevation elevation)
    {
        var footprint = building.FootprintCells.ToHashSet();
        var bounds = new Rect2I(footprint.Min(c => c.X), footprint.Min(c => c.Y),
            footprint.Max(c => c.X) - footprint.Min(c => c.X) + 1,
            footprint.Max(c => c.Y) - footprint.Min(c => c.Y) + 1);
        var root = new Node2D { Name = "TownInterior", YSortEnabled = true, ZIndex = 3 };
        root.SetMeta("active_building_id", building.Id);
        root.SetMeta("floor_cell_count", footprint.Count);
        var floor = LoadAtlas("Building/surfaces.png", 0, 0, Cell, Cell);
        foreach (var cell in footprint.OrderBy(c => c.Y).ThenBy(c => c.X))
            root.AddChild(new Sprite2D { Name = "OakFloor", Texture = floor, Centered = false,
                Position = new Vector2(cell.X * Cell, cell.Y * Cell), ZIndex = -2,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest });

        var wallAtlas = GD.Load<Texture2D>(Art + "Building/timber_walls.png");
        // CreativeTown Building atlas regions: a framed plank panel (mask_00)
        // and its narrow vertical post (mask_01), both 32x64.
        var plankPanel = Region(wallAtlas, new Rect2I(0, 0, 32, 64));
        var verticalPost = Region(wallAtlas, new Rect2I(32, 0, 32, 64));
        foreach (var cell in footprint)
        foreach (var direction in Cardinal)
        {
            if (footprint.Contains(cell + direction)) continue;
            Vector2I outward = elevation.Facing == Vector2I.Zero ? Vector2I.Down : elevation.Facing;
            if (direction == outward && cell == building.Entrance.DoorCell) continue;
            if (direction == Vector2I.Up)
            {
                // Full-height rear wall panels sit on the north edge and read
                // behind the room contents while remaining inside this parcel.
                root.AddChild(new Sprite2D
                {
                    Name = "NorthPlankWall", Texture = plankPanel, Centered = true,
                    Position = new Vector2((cell.X + .5f) * Cell, cell.Y * Cell),
                    Offset = new Vector2(0, -32), ZIndex = -1,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                });
            }
            else if (direction == Vector2I.Left || direction == Vector2I.Right)
            {
                // A 32px-high slice of the authored post creates a slim side
                // trim without rotating a 64px wall into the walkway.
                root.AddChild(new Sprite2D
                {
                    Name = "SideTimberTrim", Texture = verticalPost, Centered = true,
                    Position = new Vector2((cell.X + (direction == Vector2I.Right ? 1 : 0)) * Cell,
                        (cell.Y + .5f) * Cell), Scale = new Vector2(1, .5f), ZIndex = -1,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                });
            }
            else
            {
                // Low-alpha same-material foreground lets the room and hero
                // remain visible through the southern wall face.
                root.AddChild(new Sprite2D
                {
                    Name = "SouthWallForeground", Texture = plankPanel, Centered = true,
                    Position = new Vector2((cell.X + .5f) * Cell, (cell.Y + 2) * Cell),
                    Offset = new Vector2(0, -32), Modulate = new Color(1, 1, 1, .48f), ZIndex = 3,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                });
            }
        }

        var blocked = new HashSet<Vector2I>();
        int furnitureCount = Furnish(root, building, footprint, bounds, blocked, elevation.Facing);
        root.SetMeta("furniture_count", furnitureCount);
        Vector2 doorIn = Center(building.Entrance.InteriorCell);
        Vector2 doorOutside = building.Entrance.RouteToRoad.Count > 0
            ? Center(building.Entrance.RouteToRoad[0]) : elevation.Portal;
        return new RoomView(root, footprint, blocked, doorIn, doorOutside);
    }

    private static int Furnish(Node2D root, ProceduralTownParcels.Building building,
        HashSet<Vector2I> footprint, Rect2I bounds, HashSet<Vector2I> blocked, Vector2I facing)
    {
        string[] rolePieces = building.Use switch
        {
            ProceduralTownParcels.BuildingUse.Hall => ["table", "bookshelf", "lantern", "rug"],
            ProceduralTownParcels.BuildingUse.Inn => ["bed", "bed", "hearth", "table", "rug"],
            ProceduralTownParcels.BuildingUse.Shop => ["cabinet", "table", "chest", "rug"],
            ProceduralTownParcels.BuildingUse.Workshop => ["workbench", "chest", "hearth", "cabinet"],
            ProceduralTownParcels.BuildingUse.Storehouse => ["chest", "cabinet", "chest", "bookshelf"],
            ProceduralTownParcels.BuildingUse.Shrine => ["lantern", "table", "rug", "potted_plant"],
            ProceduralTownParcels.BuildingUse.Guardhouse => ["bench", "chest", "table", "lantern"],
            ProceduralTownParcels.BuildingUse.Farmhouse => ["bed", "hearth", "table", "potted_plant"],
            _ => ["bed", "hearth", "table", "chest", "potted_plant"],
        };
        var door = building.Entrance.InteriorCell;
        Vector2I across = facing.X != 0 ? Vector2I.Down : Vector2I.Right;
        bool OnClearApproach(Vector2I cell) => across.X != 0 ? cell.X == door.X : cell.Y == door.Y;
        var rooms = building.Rooms.Count > 0
            ? building.Rooms.Select(room => (room.Function, Cells: room.Cells.ToHashSet())).ToList()
            : new List<(string Function, HashSet<Vector2I> Cells)> { (building.Use.ToString(), footprint) };
        int placed = 0;
        foreach (var room in rooms)
        {
            string[] pieces = room.Function.ToLowerInvariant() switch
            {
                "sleeping" or "bedroom" => ["bed", "chest", "lantern"],
                "service" or "work" or "workshop" => ["workbench", "hearth", "chest"],
                "storage" => ["chest", "cabinet", "bookshelf"],
                "sales_floor" or "shop" or "market" => ["table", "cabinet", "chest"],
                "council" or "common_room" or "living" => rolePieces,
                "sanctuary" => ["rug", "table", "lantern", "potted_plant"],
                "barracks" => ["bed", "bed", "chest", "bench"],
                _ => rolePieces,
            };
            var candidates = room.Cells.Where(cell => footprint.Contains(cell)
                    && cell.X > bounds.Position.X && cell.X < bounds.End.X - 1
                    && cell.Y > bounds.Position.Y && cell.Y < bounds.End.Y - 1
                    && cell != door && !OnClearApproach(cell))
                .OrderByDescending(cell => Math.Abs(cell.X - door.X) + Math.Abs(cell.Y - door.Y))
                .ThenBy(cell => cell.Y).ThenBy(cell => cell.X).ToList();

            foreach (string id in pieces)
            {
                if (id == "rug")
                {
                    var rug = GD.Load<Texture2D>(Art + "Furniture/rug.png");
                    if (rug is not null && candidates.Count > 0)
                    {
                        var cell = candidates[candidates.Count / 2];
                        root.AddChild(new Sprite2D { Name = "Interior_rug", Texture = rug,
                            Position = Center(cell), Scale = Vector2.One * .68f, ZIndex = -1,
                            TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
                        placed++;
                    }
                    continue;
                }
                var furniture = GD.Load<Texture2D>(Art + $"Furniture/{id}.png");
                if (furniture is null) continue;
                float scale = id == "bed" ? .88f : id is "workbench" or "hearth" or "bookshelf" ? .78f : .82f;
                Vector2 size = (Vector2)furniture.GetSize() * scale;
                Vector2I? selected = null;
                HashSet<Vector2I>? occupancy = null;
                foreach (var candidate in candidates)
                {
                    var cells = OccupiedCells(candidate, size).ToHashSet();
                    if (cells.Count == 0 || cells.Any(cell => !footprint.Contains(cell) || cell == door
                            || OnClearApproach(cell) || blocked.Contains(cell))) continue;
                    selected = candidate;
                    occupancy = cells;
                    break;
                }
                if (selected is not { } cellAt || occupancy is null) continue;
                root.AddChild(new Sprite2D { Name = $"Interior_{id}", Texture = furniture,
                    Centered = true,
                    Position = new Vector2((cellAt.X + .5f) * Cell, (cellAt.Y + 1) * Cell),
                    // Keep the sprite's bottom edge exactly on the occupied-cell anchor.
                    Offset = new Vector2(0, -furniture.GetHeight() * .5f), Scale = Vector2.One * scale,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
                blocked.UnionWith(occupancy);
                placed++;
            }
        }
        return placed;
    }

    private static IEnumerable<Vector2I> OccupiedCells(Vector2I anchor, Vector2 size)
    {
        float left = (anchor.X + .5f) * Cell - size.X * .5f;
        float right = (anchor.X + .5f) * Cell + size.X * .5f - .01f;
        float top = (anchor.Y + 1) * Cell - size.Y;
        float bottom = (anchor.Y + 1) * Cell - .01f;
        for (int y = Mathf.FloorToInt(top / Cell); y <= Mathf.FloorToInt(bottom / Cell); y++)
        for (int x = Mathf.FloorToInt(left / Cell); x <= Mathf.FloorToInt(right / Cell); x++)
            yield return new Vector2I(x, y);
    }

    private static Texture2D LoadAtlas(string name, int x, int y, int width, int height) =>
        Region(GD.Load<Texture2D>(Art + name), new Rect2I(x, y, width, height));

    private static Texture2D Region(Texture2D atlas, Rect2I region) => new AtlasTexture { Atlas = atlas, Region = region };
    private static Vector2 Center(Vector2I cell) => ((Vector2)cell + Vector2.One * .5f) * Cell;
    private static readonly Vector2I[] Cardinal = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
}
