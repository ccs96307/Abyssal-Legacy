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
    private const string Modular = "res://Assets/Art/ProceduralTown/Modular/";

    internal sealed record RoomView(Node2D Root, IReadOnlySet<Vector2I> FloorCells,
        IReadOnlySet<Vector2I> BlockedCells, Vector2 DoorInside, Vector2 DoorOutside, IReadOnlySet<Vector2I> StoneCells);

    private static bool StoneFloor(ProceduralTownParcels.Building building, string function) =>
        building.Use == ProceduralTownParcels.BuildingUse.Hall || function is "service" or "workshop" or "storage" or "storehouse"
            or "hall" or "sanctuary" or "shrine" or "barracks" or "guardhouse";

    // Preview the entrance room with the same tile phase as its cutaway.
    // Loading the shared atlas on open avoids creating a room to show the sill.
    internal static Texture2D EntranceFloor(ProceduralTownParcels.Building building)
    {
        var room = building.Rooms.LastOrDefault(r => r.Cells.Contains(building.Entrance.DoorCell));
        bool stone = StoneFloor(building, NormalizeFunction(room?.Function ?? building.Use.ToString()));
        return GD.Load<Texture2D>(Modular + (stone ? "clean_floor_flagstone.png" : "clean_floor_oak.png"));
    }

    internal static RoomView Build(ProceduralTownParcels.Building building, TownElevation elevation)
    {
        var footprint = building.FootprintCells.ToHashSet();
        var bounds = new Rect2I(footprint.Min(c => c.X), footprint.Min(c => c.Y),
            footprint.Max(c => c.X) - footprint.Min(c => c.X) + 1,
            footprint.Max(c => c.Y) - footprint.Min(c => c.Y) + 1);
        var sconces = new List<Vector2I>();
        var root = new Node2D { Name = "TownInterior", YSortEnabled = true, ZIndex = 3 };
        root.SetMeta("active_building_id", building.Id);
        root.SetMeta("floor_cell_count", footprint.Count);
        var cleanOakFloor = GD.Load<Texture2D>(Modular + "clean_floor_oak.png");
        var cleanFlagstoneFloor = GD.Load<Texture2D>(Modular + "clean_floor_flagstone.png");
        var legacyOak = GD.Load<Texture2D>(Modular + "interior_oak.png");
        var legacyStone = GD.Load<Texture2D>(Modular + "interior_flagstone.png");
        var stoneCells = new HashSet<Vector2I>();
        var roomByCell = new Dictionary<Vector2I, string>();
        foreach (var room in building.Rooms)
            foreach (var cell in room.Cells) roomByCell[cell] = NormalizeFunction(room.Function);
        foreach (var cell in footprint.OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            string function = roomByCell.GetValueOrDefault(cell, NormalizeFunction(building.Use.ToString()));
            bool stone = StoneFloor(building, function);
            if (stone) stoneCells.Add(cell);
            Texture2D source = stone ? cleanFlagstoneFloor ?? legacyStone ?? legacyOak
                : cleanOakFloor ?? legacyOak;
            Texture2D floorTile = source is not null
                ? FloorTileTexture(source, cell)
                : LoadAtlas("Building/surfaces.png", 0, 0, Cell, Cell);
            root.AddChild(new Sprite2D { Name = stone ? "CleanStoneFloor" : "CleanOakFloor",
                Texture = floorTile,
                Centered = false, Position = TownProjection.Ground(new Vector2(cell.X * Cell, cell.Y * Cell)),
                Scale = new Vector2(1, TownProjection.DepthScale), ZIndex = -2,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
        }

        string wallMaterial = building.Use switch
        {
            ProceduralTownParcels.BuildingUse.Hall or ProceduralTownParcels.BuildingUse.Shrine
                or ProceduralTownParcels.BuildingUse.Guardhouse => "stone",
            ProceduralTownParcels.BuildingUse.Workshop or ProceduralTownParcels.BuildingUse.Storehouse
                or ProceduralTownParcels.BuildingUse.Farmhouse => "timber",
            _ => "plaster",
        };
        var wallAtlas = GD.Load<Texture2D>(Modular + "clean_wall_" + wallMaterial + ".png");
        if (wallAtlas is null) wallAtlas = GD.Load<Texture2D>(Art + "Building/timber_walls.png");
        int style = StableHash(building.Id);
        int maxRegionX = Math.Max(0, wallAtlas.GetWidth() - 64);
        int maxRegionY = Math.Max(0, wallAtlas.GetHeight() - 64);
        var wallPanel = Region(wallAtlas, new Rect2I(Mathf.PosMod(style, maxRegionX + 1),
            Mathf.PosMod(style >> 8, maxRegionY + 1), 64, 64));
        var sidePost = GD.Load<Texture2D>(Modular + "post.png");
        var rearWindow = GD.Load<Texture2D>(Modular + (wallMaterial == "stone" ? "window_stone.png" : "window_oak.png"));
        var rearLantern = GD.Load<Texture2D>(Art + "Furniture/lantern.png");
        var smithToolRack = building.SuggestedNpcProfessions.Contains(ProceduralTownParcels.Profession.Blacksmith)
            ? GD.Load<Texture2D>(Art + "Professions/smith_tool_rack.png") : null;
        foreach (var cell in footprint)
        foreach (var direction in Cardinal)
        {
            if (footprint.Contains(cell + direction)) continue;
            Vector2I outward = elevation.Facing == Vector2I.Zero ? Vector2I.Down : elevation.Facing;
            if (direction == outward && cell == building.Entrance.DoorCell) continue;
            if (direction == Vector2I.Left || direction == Vector2I.Right)
            {
                if (sidePost is not null)
                    root.AddChild(new Sprite2D { Name = "SideTimberReturn", Texture = sidePost,
                        Centered = true,
                        Position = TownProjection.Ground(new Vector2((cell.X + (direction == Vector2I.Right ? 1 : 0)) * Cell,
                            (cell.Y + .5f) * Cell)) + Vector2.Up * TownProjection.ScreenHeight(16),
                        Scale = new Vector2(.75f, .8f * TownProjection.HeightScale), ZIndex = -1,
                        TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
                continue;
            }
            if (direction == Vector2I.Up)
            {
                root.AddChild(new Sprite2D { Name = "RearWallPanel", Texture = wallPanel,
                    Centered = true, Position = TownProjection.Ground(new Vector2((cell.X + .5f) * Cell, cell.Y * Cell)),
                    Offset = new Vector2(0, -32), Scale = new Vector2(.5f, TownProjection.HeightScale), ZIndex = -1,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
                bool civic = building.Use is ProceduralTownParcels.BuildingUse.Hall
                    or ProceduralTownParcels.BuildingUse.Shrine or ProceduralTownParcels.BuildingUse.Guardhouse;
                int accent = Mathf.PosMod(cell.X * 7 + cell.Y * 3 + style, 4);
                if (building.Use == ProceduralTownParcels.BuildingUse.Storehouse && accent == 0)
                    AddRearWallAccent(root, smithToolRack ?? rearLantern, cell, "RearWallHanging", -27f, .9f);
                else if (building.Use == ProceduralTownParcels.BuildingUse.Workshop && accent == 0)
                    AddRearWallAccent(root, smithToolRack ?? rearLantern, cell, "RearWallToolRack", -29f, .86f);
                else if (rearWindow is not null && (civic ? accent <= 1 : accent == 1))
                    AddRearWallAccent(root, rearWindow, cell, "RearWallWindow", -18f, 1f);
                else if (rearLantern is not null && accent == 3)
                    sconces.Add(cell);
            }
            else if (direction == Vector2I.Down)
            {
                // Translucent foreground wall stays on the south edge and grows
                // upward from the floor baseline instead of spilling onto the yard.
                root.AddChild(new Sprite2D { Name = "SouthWallGhost", Texture = wallPanel,
                    Centered = true, Position = TownProjection.Ground(new Vector2((cell.X + .5f) * Cell, (cell.Y + 1) * Cell)),
                    Offset = new Vector2(0, -32), Scale = new Vector2(.5f, TownProjection.HeightScale),
                    Modulate = new Color(1, 1, 1, .24f), ZIndex = 3,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
            }
        }

        DrawRoomDivisions(root, building);
        var blocked = new HashSet<Vector2I>();
        int furnitureCount = Furnish(root, building, footprint, bounds, blocked, elevation.Facing);
        var standingLamps = root.GetChildren().OfType<Sprite2D>()
            .Where(s => s.Texture == rearLantern)
            .Select(s => s.Position + s.Offset * s.Scale).ToArray();
        foreach (var cell in sconces)
        {
            var bulb = TownProjection.Ground(new Vector2((cell.X + .5f) * Cell, cell.Y * Cell))
                + Vector2.Up * TownProjection.ScreenHeight(27f * 1.3f);
            if (standingLamps.Any(p => p.DistanceSquaredTo(bulb) < 38 * 38)) continue;
            AddRearWallAccent(root, rearLantern, cell, "WallLantern", -27f, 1.3f);
        }
        root.SetMeta("furniture_count", furnitureCount);
        int reachableCount = ReachableCells(footprint, blocked, building.Entrance.InteriorCell).Count;
        root.SetMeta("reachable_floor_cell_count", reachableCount);
        root.SetMeta("unreachable_floor_cell_count", Math.Max(0, footprint.Count - blocked.Count - reachableCount));
        Vector2 doorIn = Center(building.Entrance.InteriorCell);
        Vector2 doorOutside = building.Entrance.RouteToRoad.Count > 0
            ? Center(building.Entrance.RouteToRoad[0]) : TownProjection.UnprojectGround(elevation.Portal);
        return new RoomView(root, footprint, blocked, doorIn, doorOutside, stoneCells);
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
        bool rugPlaced = false;
        foreach (var room in rooms)
        {
            var roomCells = room.Cells;
            string[] pieces = NormalizeFunction(room.Function) switch
            {
                "sleeping" or "bedroom" => ["bed", "chest", "lantern"],
                "service" when building.Use == ProceduralTownParcels.BuildingUse.Storehouse
                    => ["workbench", "cartographer_map_cabinet", "farmer_grain_bin", "chest"],
                "service" or "work" or "workshop" => ["workbench", "chest", "hearth"],
                "storage" when building.Use == ProceduralTownParcels.BuildingUse.Storehouse
                    => ["farmer_drying_rack", "farmer_grain_bin", "bookshelf", "chest"],
                "storage" => ["chest", "cabinet", "bookshelf"],
                "sales_floor" or "shop" or "market" => ["table", "cabinet", "chest"],
                "council" => ["table", "chair", "bookshelf", "lantern", "rug"],
                "common_room" or "living" => ["table", "bench", "hearth", "rug", "lantern"],
                "sanctuary" => ["rug", "table", "lantern", "potted_plant"],
                "barracks" => ["bed", "bed", "chest", "bench"],
                _ => rolePieces,
            };
            var candidateQuery = room.Cells.Where(cell => footprint.Contains(cell)
                    && cell != door && !OnClearApproach(cell));
            // Favor wall-adjacent anchors so narrow arms of L/U footprints can
            // be furnished. OccupiedCells still rejects any sprite that would
            // extend through a missing cell or outside its room.
            var candidates = candidateQuery
                .OrderBy(cell => Math.Min(Math.Min(cell.X - bounds.Position.X,
                    bounds.End.X - 1 - cell.X), Math.Min(cell.Y - bounds.Position.Y, bounds.End.Y - 1 - cell.Y)))
                .ThenByDescending(cell => Math.Abs(cell.X - door.X) + Math.Abs(cell.Y - door.Y))
                .ThenBy(cell => cell.Y).ThenBy(cell => cell.X).ToList();

            int roomPieceLimit = Math.Clamp(roomCells.Count / 5, 1, 5);
            int roomPiecesPlaced = 0;
            foreach (string id in pieces)
            {
                if (id == "rug")
                {
                    var rug = GD.Load<Texture2D>(Art + "Furniture/rug.png");
                    if (!rugPlaced && rug is not null && candidates.Count > 0)
                    {
                        // A loose rug belongs on the floor, including its fringe.
                        // Center it in the room and shrink only for a narrow wing.
                        var middle = roomCells.Aggregate(Vector2.Zero, (v, c) => v + (Vector2)c) / roomCells.Count;
                        bool Wide(Vector2I c) => roomCells.Contains(c + Vector2I.Left)
                            && roomCells.Contains(c + Vector2I.Right);
                        var cell = roomCells.OrderBy(c => blocked.Contains(c)).ThenByDescending(Wide)
                            .ThenBy(c => middle.DistanceSquaredTo(c)).ThenBy(c => c.Y).ThenBy(c => c.X).First();
                        float fit = Math.Min(.8f, Math.Min((Wide(cell) ? 3 * Cell - 2 : Cell - 2) / (float)rug.GetWidth(),
                            (Cell - 2) / (float)rug.GetHeight()));
                        root.AddChild(new Sprite2D { Name = "Interior_rug", Texture = rug,
                            Position = TownProjection.Ground(Center(cell)),
                            Scale = new Vector2(fit, fit * TownProjection.DepthScale), ZIndex = -1,
                            TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
                        placed++;
                        rugPlaced = true;
                    }
                    continue;
                }
                if (roomPiecesPlaced >= roomPieceLimit) continue;
                string collection = id is "farmer_drying_rack" or "farmer_grain_bin" or "cartographer_map_cabinet" ? "Professions" : "Furniture";
                var furniture = GD.Load<Texture2D>(Art + $"{collection}/{id}.png");
                if (furniture is null) continue;
                float scale = building.Use == ProceduralTownParcels.BuildingUse.Storehouse && id == "bookshelf" ? .68f
                    : id == "bed" ? .84f : id is "workbench" or "hearth" or "bookshelf" ? .78f : .82f;
                Vector2 size = furniture.GetSize() * scale;
                size.Y *= TownProjection.HeightScale / TownProjection.DepthScale;
                Vector2I? selected = null;
                HashSet<Vector2I>? occupancy = null;
                foreach (var candidate in candidates)
                {
                    var cells = OccupiedCells(candidate, size).ToHashSet();
                    if (cells.Count == 0 || cells.Any(cell => !roomCells.Contains(cell) || !footprint.Contains(cell) || cell == door
                            || OnClearApproach(cell) || blocked.Contains(cell))) continue;
                    if (!KeepsAisleOpen(footprint, blocked, cells, door)) continue;
                    selected = candidate;
                    occupancy = cells;
                    break;
                }
                if (selected is not { } cellAt || occupancy is null) continue;
                var piece = new Sprite2D { Name = $"Interior_{id}", Texture = furniture,
                    Centered = true,
                    Position = TownProjection.Ground(new Vector2((cellAt.X + .5f) * Cell, (cellAt.Y + 1) * Cell)),
                    // Keep the sprite's bottom edge exactly on the occupied-cell anchor.
                    Offset = new Vector2(0, -furniture.GetHeight() * .5f),
                    Scale = new Vector2(scale, scale * TownProjection.HeightScale),
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
                if (id == "lantern")
                {
                    int left = roomCells.Contains(cellAt + Vector2I.Left) ? 0 : 1;
                    int right = roomCells.Contains(cellAt + Vector2I.Right) ? 0 : 1;
                    piece.Position += Vector2.Right * ((left - right) * 6);
                    MountOnStand(piece);
                }
                root.AddChild(piece);
                blocked.UnionWith(occupancy);
                placed++;
                roomPiecesPlaced++;
            }
        }
        return placed;
    }

    private static bool KeepsAisleOpen(HashSet<Vector2I> floor, HashSet<Vector2I> blocked,
        HashSet<Vector2I> furniture, Vector2I entrance)
    {
        var reached = ReachableCells(floor, blocked.Concat(furniture).ToHashSet(), entrance);
        return reached.Count == floor.Count - blocked.Count - furniture.Count;
    }

    private static HashSet<Vector2I> ReachableCells(HashSet<Vector2I> floor,
        HashSet<Vector2I> blocked, Vector2I entrance)
    {
        var reached = new HashSet<Vector2I>();
        if (!floor.Contains(entrance) || blocked.Contains(entrance)) return reached;
        reached.Add(entrance);
        var queue = new Queue<Vector2I>();
        queue.Enqueue(entrance);
        while (queue.TryDequeue(out var cell))
        foreach (var direction in Cardinal)
        {
            var next = cell + direction;
            if (floor.Contains(next) && !blocked.Contains(next) && reached.Add(next))
                queue.Enqueue(next);
        }
        return reached;
    }

    private static string NormalizeFunction(string value) => value.Trim().ToLowerInvariant().Replace(' ', '_');

    private static int StableHash(string value)
    {
        uint hash = 2166136261;
        foreach (char c in value) hash = unchecked((hash ^ c) * 16777619);
        return (int)(hash & 0x7fffffff);
    }

    // Keep the sorting/collision anchor at floor level. The lamp and light
    // source move together via the sprite offset, independent of the base.
    private static void MountOnStand(Sprite2D lamp)
    {
        lamp.Offset += Vector2.Up * 24;
        void Bar(int x, int y, int w, int h, string ink) =>
            lamp.AddChild(new ColorRect { Position = new Vector2(x, y), Size = new Vector2(w, h),
                Color = new Color(ink), ShowBehindParent = true, MouseFilter = Control.MouseFilterEnum.Ignore });
        Bar(-6, -4, 12, 4, "#503b32");
        Bar(-5, -5, 10, 3, "#af8253");
        Bar(-2, -23, 4, 20, "#5b4233");
        Bar(-1, -23, 1, 19, "#cb9859");
        Bar(-3, -8, 6, 2, "#916443");
        Bar(-5, -25, 10, 3, "#6b4930");
        Bar(-5, -25, 9, 1, "#e4ba75");
    }

    private static void AddRearWallAccent(Node2D root, Texture2D? texture, Vector2I cell,
        string name, float verticalOffset, float scale)
    {
        if (texture is null) return;
        root.AddChild(new Sprite2D { Name = name, Texture = texture, Centered = true,
            Position = TownProjection.Ground(new Vector2((cell.X + .5f) * Cell, cell.Y * Cell)),
            Offset = new Vector2(0, verticalOffset),
            Scale = new Vector2(scale, scale * TownProjection.HeightScale), ZIndex = 0,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
    }

    private static void DrawRoomDivisions(Node2D root, ProceduralTownParcels.Building building)
    {
        if (building.Rooms.Count < 2) return;
        var owner = new Dictionary<Vector2I, int>();
        for (int i = 0; i < building.Rooms.Count; i++)
            foreach (var cell in building.Rooms[i].Cells) owner[cell] = i;
        var edges = new List<(Vector2I A, Vector2I B)>();
        foreach (var cell in owner.Keys.OrderBy(c => c.Y).ThenBy(c => c.X))
        foreach (var direction in new[] { Vector2I.Right, Vector2I.Down })
        {
            var neighbor = cell + direction;
            if (owner.TryGetValue(neighbor, out int room) && room != owner[cell]) edges.Add((cell, neighbor));
        }
        if (edges.Count == 0) return;
        // Keep a full-tile opening at the partition point nearest the entrance.
        // The divider is decorative and does not add collision, so both rooms
        // remain reachable even for unusual L/U footprints.
        var door = building.Entrance.InteriorCell;
        var opening = edges.OrderBy(edge => Manhattan(edge.A, door) + Manhattan(edge.B, door))
            .ThenBy(edge => edge.A.Y).ThenBy(edge => edge.A.X).First();
        foreach (var edge in edges.Where(edge => edge != opening))
        {
            bool vertical = edge.B.X != edge.A.X;
            var position = vertical
                ? TownProjection.Ground(new Vector2((edge.A.X + 1) * Cell, (edge.A.Y + .5f) * Cell))
                : TownProjection.Ground(new Vector2((edge.A.X + .5f) * Cell, (edge.A.Y + 1) * Cell));
            root.AddChild(new ColorRect { Name = "InteriorPartitionSeam",
                Position = vertical ? position - new Vector2(1, Cell * TownProjection.DepthScale / 2)
                    : position - new Vector2(Cell / 2, 1),
                Size = vertical ? new Vector2(2, Cell * TownProjection.DepthScale)
                    : new Vector2(Cell, 2 * TownProjection.DepthScale),
                Color = new Color("#9a8064", .48f), ZIndex = -1 });
            int along = vertical ? edge.A.Y : edge.A.X;
            if (Mathf.PosMod(along, 4) == 0)
                root.AddChild(new ColorRect { Name = "InteriorPartitionPost",
                    Position = position - Vector2.One * 2,
                    Size = new Vector2(4, 4 * TownProjection.DepthScale),
                    Color = new Color("#72583f", .72f), ZIndex = -1 });
        }
        // Inlay across the opening. Keep the actual floor visible on either side.
        var mid = TownProjection.Ground(Center(opening.A).Lerp(Center(opening.B), .5f));
        bool upright = opening.A.X != opening.B.X;
        var alongEdge = upright ? Vector2.Down * Cell * TownProjection.DepthScale : Vector2.Right * Cell;
        var normal = upright ? Vector2.Right : Vector2.Down;
        for (int i = 0; i < 3; i++)
            root.AddChild(new ColorRect { Name = "RoomThreshold",
                Position = mid - alongEdge * .5f + normal * (i - 1),
                Size = alongEdge + normal, MouseFilter = Control.MouseFilterEnum.Ignore,
                Color = new Color(i == 1 ? "#ddbd84" : i == 0 ? "#916e4c" : "#684e3c"), ZIndex = -1 });
    }

    private static int Manhattan(Vector2I a, Vector2I b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private static Texture2D FloorTileTexture(Texture2D atlas, Vector2I worldCell)
    {
        int columns = atlas.GetWidth() / Cell;
        int rows = atlas.GetHeight() / Cell;
        if (columns <= 0 || rows <= 0) return atlas;
        int x = Mathf.PosMod(worldCell.X, columns) * Cell;
        int y = Mathf.PosMod(worldCell.Y, rows) * Cell;
        var region = new Rect2I(x, y, Cell, Cell);
        return new AtlasTexture { Atlas = atlas, Region = region };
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
