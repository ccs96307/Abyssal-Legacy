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
        building.Use == ProceduralTownParcels.BuildingUse.Shop ? building.Trade == ShopTrade.Bakery :
        building.Use == ProceduralTownParcels.BuildingUse.Hall || (function == "service"
            && building.Use is not (ProceduralTownParcels.BuildingUse.Inn or ProceduralTownParcels.BuildingUse.Farmhouse))
        || function is "workshop" or "storage" or "storehouse"
            or "hall" or "sanctuary" or "shrine" or "barracks" or "guardhouse";

    // Preview the entrance room with the same tile phase as its cutaway.
    // Loading the shared atlas on open avoids creating a room to show the sill.
    internal static Texture2D EntranceFloor(ProceduralTownParcels.Building building)
    {
        var room = building.Rooms.LastOrDefault(r => r.Cells.Contains(building.Entrance.DoorCell));
        bool stone = StoneFloor(building, NormalizeFunction(room?.Function ?? building.Use.ToString()));
        return GD.Load<Texture2D>(Modular + (stone ? "clean_floor_flagstone.png" : "clean_floor_oak.png"));
    }

    internal static RoomView Build(ProceduralTownParcels.Building building, TownElevation elevation,
        TownRoomLayout.Arrangement? layout = null)
    {
        var footprint = building.FootprintCells.ToHashSet();
        layout ??= TownRoomLayout.Prepare(building, footprint);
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
        bool hall = building.Use == ProceduralTownParcels.BuildingUse.Hall;
        var pennant = hall ? GD.Load<Texture2D>(Modular + "civic_pennant.svg") : null;
        var rearWallCells = new HashSet<Vector2I>();
        var occupiedRearWallCells = new HashSet<Vector2I>();
        Vector2I outward = elevation.Facing == Vector2I.Zero ? Vector2I.Down : elevation.Facing;
        foreach (var cell in footprint)
        foreach (var direction in Cardinal)
        {
            if (footprint.Contains(cell + direction)) continue;
            if (direction == outward && cell == building.Entrance.DoorCell)
            {
                if (outward == Vector2I.Down)
                    root.AddChild(new Sprite2D
                    {
                        Name = "EntranceSill", Texture = EntranceSill,
                        Position = elevation.Portal, Centered = false,
                        Offset = new Vector2(-Cell / 2f, -EntranceSill.GetHeight()),
                        ZIndex = -1, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    });
                continue;
            }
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
                rearWallCells.Add(cell);
                root.AddChild(new Sprite2D { Name = "RearWallPanel", Texture = wallPanel,
                    Centered = true, Position = TownProjection.Ground(new Vector2((cell.X + .5f) * Cell, cell.Y * Cell)),
                    Offset = new Vector2(0, -32), Scale = new Vector2(.5f, TownProjection.HeightScale), ZIndex = -1,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
                root.AddChild(new ColorRect { Name = "WallSkirting", MouseFilter = Control.MouseFilterEnum.Ignore,
                    Position = TownProjection.Ground((Vector2)cell * Cell) + Vector2.Up * 3,
                    Size = new Vector2(Cell, 3), Color = new Color("#684836", .76f), ZIndex = 0 });
                if (layout.Items.Any(item => item.WallBacked && item.Area.HasPoint(cell)))
                {
                    occupiedRearWallCells.Add(cell);
                    continue;
                }
                bool civic = building.Use is ProceduralTownParcels.BuildingUse.Hall
                    or ProceduralTownParcels.BuildingUse.Shrine or ProceduralTownParcels.BuildingUse.Guardhouse;
                int accent = Mathf.PosMod(cell.X * 7 + cell.Y * 3 + style, 4);
                if (hall && accent == 0)
                {
                    AddRearWallAccent(root, pennant, cell, "CivicPennant", -32f, 1f);
                    occupiedRearWallCells.Add(cell);
                }
                else if (smithToolRack is not null && accent == 0)
                {
                    AddRearWallAccent(root, smithToolRack, cell, "RearWallToolRack", -47f, .62f);
                    occupiedRearWallCells.Add(cell);
                }
                else if (rearWindow is not null && (civic ? accent <= 1 : accent == 1))
                {
                    AddRearWallAccent(root, rearWindow, cell, "RearWallWindow", -29f, 1f);
                    occupiedRearWallCells.Add(cell);
                }
                else if (rearLantern is not null && accent == 3)
                    sconces.Add(cell);
            }
            else if (direction == Vector2I.Down)
            {
                var edge = TownProjection.Ground((Vector2)(cell + Vector2I.Down) * Cell);
                // The ghost preserves the facade. A solid cut section ends
                // exactly at the jamb and ties the side posts to the sill.
                root.AddChild(new Sprite2D { Name = "CutawayFooting", Texture = FrontSill,
                    Position = edge, Centered = false, Offset = Vector2.Up * 7,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
                foreach (int side in new[] { -1, 1 })
                {
                    var neighbour = cell + Vector2I.Right * side;
                    if (sidePost is null || (footprint.Contains(neighbour)
                        && neighbour != building.Entrance.DoorCell && !footprint.Contains(neighbour + Vector2I.Down)))
                        continue;
                    root.AddChild(new Sprite2D { Name = "CutawayJoint", Texture = sidePost,
                        Position = edge + Vector2.Right * (side > 0 ? Cell : 0),
                        Offset = Vector2.Up * (sidePost.GetHeight() * .5f),
                        Scale = new Vector2(.75f, 14f / sidePost.GetHeight()),
                        TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
                }
                // Translucent foreground wall stays on the south edge and grows
                // upward from the floor baseline instead of spilling onto the yard.
                root.AddChild(new Sprite2D { Name = "SouthWallGhost", Texture = wallPanel,
                    Centered = true, Position = TownProjection.Ground(new Vector2((cell.X + .5f) * Cell, (cell.Y + 1) * Cell)),
                    Offset = new Vector2(0, -32), Scale = new Vector2(.5f, TownProjection.HeightScale),
                    Modulate = new Color(1, 1, 1, .18f), ZIndex = -1,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
            }
        }

        DrawRoomDivisions(root, building);
        var blocked = layout.Blocked;
        int furnitureCount = Furnish(root, building, footprint, layout);
        // Keep the entrance centerline clear and preserve valid sconces. A
        // 32px center spacing clears the widest wall accents (32px) and the
        // scaled lamp bulb, so neighboring accent cells remain usable.
        var entranceAxisX = building.Entrance.InteriorCell.X;
        var standingLamps = root.GetChildren().OfType<Sprite2D>()
            .Where(s => s.Texture == rearLantern)
            .Select(s => s.Position + s.Offset * s.Scale).ToArray();
        Vector2 BulbPosition(Vector2I cell) => TownProjection.Ground(
            new Vector2((cell.X + .5f) * Cell, cell.Y * Cell))
            + Vector2.Up * TownProjection.ScreenHeight(27f * 1.3f);
        bool ClearOfStandingLamps(Vector2I cell) => !standingLamps.Any(p =>
            p.DistanceSquaredTo(BulbPosition(cell)) < 38 * 38);
        bool TrySconce(Vector2I cell, int gap = 2)
        {
            if (Math.Abs(cell.X - entranceAxisX) < gap || occupiedRearWallCells.Contains(cell)
                || !ClearOfStandingLamps(cell)) return false;
            AddRearWallAccent(root, rearLantern, cell, "WallLantern", -27f, 1.3f);
            occupiedRearWallCells.Add(cell);
            return true;
        }

        // Reserve existing lamps first. A rear wall is a horizontal run.
        // Stop searching each side at the first break in that run.
        var displaced = new List<Vector2I>();
        foreach (var cell in sconces)
            if (!TrySconce(cell)) displaced.Add(cell);
        bool Relocate(Vector2I origin, int gap)
        {
            if (TrySconce(origin,gap)) return true;
            bool west = true, east = true;
            for (int distance = 1; distance <= 3; distance++)
            {
                var left = origin + Vector2I.Left * distance;
                var right = origin + Vector2I.Right * distance;
                west &= rearWallCells.Contains(left);
                east &= rearWallCells.Contains(right);
                if ((west && TrySconce(left,gap)) || (east && TrySconce(right,gap))) return true;
            }
            return false;
        }
        foreach (var origin in displaced)
            if (!Relocate(origin,2)) Relocate(origin,1);
        root.SetMeta("furniture_count", furnitureCount);
        int reachableCount = ReachableCells(footprint, blocked, building.Entrance.InteriorCell).Count;
        root.SetMeta("reachable_floor_cell_count", reachableCount);
        root.SetMeta("unreachable_floor_cell_count", Math.Max(0, footprint.Count - blocked.Count - reachableCount));
        Vector2 doorIn = Center(building.Entrance.InteriorCell);
        Vector2 doorOutside = building.Entrance.RouteToRoad.Count > 0
            ? Center(building.Entrance.RouteToRoad[0]) : TownProjection.UnprojectGround(elevation.Portal);
        return new RoomView(root, footprint, blocked, doorIn, doorOutside, stoneCells);
    }

    private static Texture2D? _frontSill;
    private static Texture2D? _entranceSill;
    private static Texture2D EntranceSill
    {
        get
        {
            if (_entranceSill != null) return _entranceSill;
            using var image = Image.CreateEmpty(Cell, 5, false, Image.Format.Rgba8);
            image.FillRect(new Rect2I(1, 0, Cell - 2, 5), new Color("#563d32"));
            image.FillRect(new Rect2I(2, 1, Cell - 4, 3), new Color("#ac8c68"));
            image.FillRect(new Rect2I(3, 1, Cell - 6, 1), new Color("#dfc79e"));
            image.FillRect(new Rect2I(2, 4, Cell - 4, 1), new Color("#806756"));
            return _entranceSill = ImageTexture.CreateFromImage(image);
        }
    }

    private static Texture2D FrontSill
    {
        get
        {
            if (_frontSill != null) return _frontSill;
            using var image = Image.CreateEmpty(Cell, 7, false, Image.Format.Rgba8);
            string[] layers = ["#654331", "#dfa96a", "#b27c48", "#986037", "#825335", "#583727", "#3f2a26"];
            for (int row = 0; row < layers.Length; row++)
                image.FillRect(new Rect2I(0, row, Cell, 1), new Color(layers[row]));
            return _frontSill = ImageTexture.CreateFromImage(image);
        }
    }

    private static int Furnish(Node2D root, ProceduralTownParcels.Building building,
        HashSet<Vector2I> footprint, TownRoomLayout.Arrangement layout)
    {
        var (placed, blocked) = layout;
        foreach (var (id, area, wallBacked) in placed)
        {
            string collection = id.Contains('_') && id != "potted_plant" ? "Professions" : "Furniture";
            var furniture = GD.Load<Texture2D>(id is "alcove_bed" or "bakery_counter" or "grocer_counter" ? Modular + id + ".svg"
                : id == "barrels" ? "res://Assets/Art/ProceduralTown/barrels.png"
                : Art + $"{collection}/{id}.png");
            var at = TownProjection.Ground(new Vector2((area.Position.X + area.Size.X * .5f) * Cell,
                area.End.Y * Cell)) + Vector2.Up;
            float scale = id == "lantern" ? 1.1f
                : Math.Min((area.Size.X * Cell - 4f) / furniture.GetWidth(),
                    ((area.Size.Y + (wallBacked ? 1 : 0)) * Cell * TownProjection.DepthScale + 1f)
                    / (furniture.GetHeight() * TownProjection.HeightScale));
            var piece = new Sprite2D { Name = $"Interior_{id}", Texture = furniture,
                Centered = true, Position = at, Offset = new Vector2(0, -furniture.GetHeight() * .5f),
                Scale = id is "alcove_bed" or "bakery_counter" or "grocer_counter" ? Vector2.One : new Vector2(scale, scale * TownProjection.HeightScale),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
            // Fit a single sleeper, including the raised headboard.
            if (id == "bed") piece.Scale = new Vector2(Cell - 1, 2 * Cell * TownProjection.DepthScale + 1) / furniture.GetSize();
            if (id == "lantern")
            {
                var cell = area.Position;
                int left = footprint.Contains(cell + Vector2I.Left) ? 0 : 1;
                int right = footprint.Contains(cell + Vector2I.Right) ? 0 : 1;
                piece.Position += Vector2.Right * ((left - right) * 6);
                MountOnStand(piece);
            }
            root.AddChild(piece);
            var shade = OverworldRegionVisual.VillageGlowTexture;
            root.AddChild(new Sprite2D { Name = "ContactShade", Texture = shade, ZIndex = -1,
                Position = piece.Position + Vector2.Up * 5,
                Scale = new Vector2(scale * furniture.GetWidth() * 1.36f, 17) / shade.GetSize(),
                Modulate = new Color(.18f, .09f, .05f, .54f) });
        }
        if (building.Use == ProceduralTownParcels.BuildingUse.Shop
            && building.Trade is ShopTrade.Bakery or ShopTrade.Grocer) return placed.Count;
        if (building.Use is ProceduralTownParcels.BuildingUse.Workshop or ProceduralTownParcels.BuildingUse.Storehouse)
            return placed.Count;
        // The carpet spans whole tiles and can run under the feet of furniture.
        var axis = building.Entrance.InteriorCell;
        Vector2I? rugStart = null;
        int best = int.MaxValue;
        foreach (var start in footprint.OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            int score = 6 * Math.Abs(start.X + 1 - axis.X) + 2 * Math.Abs(start.Y + 2 - axis.Y);
            for (int y = 0; y < 2; y++)
            for (int x = 0; x < 3; x++)
            {
                var at = start + new Vector2I(x, y);
                if (!footprint.Contains(at) || at == building.Entrance.DoorCell) score += 1000;
                if (blocked.Contains(at)) score += 4;
            }
            if (score < best) { best = score; rugStart = start; }
        }
        if (rugStart is not { } corner || best >= 22) return placed.Count;
        var rug = GD.Load<Texture2D>(building.Use == ProceduralTownParcels.BuildingUse.Hall
            ? Modular + "civic_carpet.svg" : Art + "Furniture/rug.png");
        root.AddChild(new Sprite2D { Name = "Interior_rug", Texture = rug,
            Position = TownProjection.Ground(((Vector2)corner + new Vector2(1.5f, 1)) * Cell),
            Scale = new Vector2(90, 37) / rug.GetSize(), ZIndex = -1,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
        return placed.Count + 1;
    }

    internal static HashSet<Vector2I> ReachableCells(HashSet<Vector2I> floor,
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

    private static Texture2D LoadAtlas(string name, int x, int y, int width, int height) =>
        Region(GD.Load<Texture2D>(Art + name), new Rect2I(x, y, width, height));

    private static Texture2D Region(Texture2D atlas, Rect2I region) => new AtlasTexture { Atlas = atlas, Region = region };
    private static Vector2 Center(Vector2I cell) => ((Vector2)cell + Vector2.One * .5f) * Cell;
    private static readonly Vector2I[] Cardinal = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
}
