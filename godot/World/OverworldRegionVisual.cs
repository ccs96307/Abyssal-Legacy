using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AbyssalLegacy;

[Flags]
public enum OverworldRegionExits
{
    None = 0,
    North = 1,
    East = 2,
    South = 4,
    West = 8,
    All = North | East | South | West,
}

/// <summary>
/// Deterministic, texture-backed visual chunk for the streamed overworld.
/// Region coordinates are in chunks; world position is coordinate * RegionPixelSize.
/// </summary>
public partial class OverworldRegionVisual : Node2D
{
    public const int TileSize = 32;
    public static readonly Vector2I RegionSizeCells = new(30, 20);
    public static readonly Vector2 RegionPixelSize = new(RegionSizeCells.X * TileSize, RegionSizeCells.Y * TileSize);

    private const string Art = "res://Assets/Art/CreativeTown/";
    private const string RegionArt = "res://Assets/Art/Overworld/Regions/";
    private enum Ground : byte { Meadow, Dirt, Sand, Stone, Tilled, Damp, Water, Ocean, Wood }
    private readonly Vector2I _coordinate;
    private readonly string _kind;
    private readonly OverworldRegionExits _openExits;
    private readonly OverworldRegionExits _seaEdges;
    private readonly int _banditTier;
    private readonly SurfaceGeography? _geography;
    private readonly SurfaceRivers? _rivers;
    private readonly SurfaceFieldCache.CollisionSample[]? _collisionSamples;
    private readonly Ground[,] _ground = new Ground[RegionSizeCells.X, RegionSizeCells.Y];
    private readonly bool[,] _bridge = new bool[RegionSizeCells.X, RegionSizeCells.Y];
    private readonly bool[,] _walkable = new bool[RegionSizeCells.X, RegionSizeCells.Y];
    private readonly List<(Texture2D Texture, Rect2I Rect)> _groundOverlays = [];
    private readonly List<Sprite2D> _depthSprites = [];
    public Node2D DepthLayer { get; }
    private Node2D? _attachedDepthRoot;
    private readonly Dictionary<string, Rect2I> _surfaces = new(StringComparer.Ordinal);
    private readonly Dictionary<int, Rect2I> _wallRegions = new();
    private readonly Dictionary<string, Rect2I> _gateRegions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.Ordinal);
    private readonly Texture2D _surfaceAtlas;
    private readonly Texture2D _wallAtlas;
    private readonly Texture2D _gateAtlas;

    public Vector2I RegionCoordinate => _coordinate;
    public string Kind => _kind;
    private readonly SettlementDistrict _villageDistrict;
    private readonly OverworldRegionExits _districtExits;
    public string VillageDistrictName => _villageDistrict.ToString();
    public string VillageTownId => _villageId ?? string.Empty;

    public Vector2 TrailGateAt(Vector2I direction)
    {
        foreach (var segment in _trail)
        foreach (var point in new[] { segment.A, segment.B })
        {
            bool isGate = direction.X switch
            {
                -1 => Mathf.IsZeroApprox(point.X),
                1 => Mathf.IsEqualApprox(point.X, RegionPixelSize.X),
                _ => direction.Y < 0 ? Mathf.IsZeroApprox(point.Y)
                    : Mathf.IsEqualApprox(point.Y, RegionPixelSize.Y),
            };
            if (isGate) return point;
        }
        return new Vector2(-1, -1);
    }


    public OverworldRegionVisual(Vector2I regionCoordinate, string kind, int seed = 0,
        OverworldRegionExits openExits = OverworldRegionExits.All,
        OverworldRegionExits seaEdges = OverworldRegionExits.None, Vector2I? campCell = null,
        string? banditSiteScale = null, IReadOnlyList<Vector2I>? seaRegions = null,
        SurfaceGeography? geography = null, SurfaceRivers? rivers = null, string? villageId = null,
        SettlementDistrict district = SettlementDistrict.Core, OverworldRegionExits districtExits = OverworldRegionExits.None, bool plannedTown = false,
        SurfaceFieldCache? fields = null, bool townBridges = false, Vector2? watchFocus = null)
    {
        _coordinate = regionCoordinate;
        _kind = NormalizeKind(kind);
        _openExits = openExits;
        _seaEdges = seaEdges;
        _geography = geography;
        _rivers = rivers;
        _collisionSamples = fields?.Get(regionCoordinate).Collision;
        _villageId = villageId;
        _villageDistrict = district;
        _districtExits = districtExits;
        _banditTier = banditSiteScale switch { "small" => 1, "large" => 3, _ => 2 };
        Position = new Vector2(regionCoordinate.X * RegionPixelSize.X, regionCoordinate.Y * RegionPixelSize.Y);
        ZIndex = 0;
        YSortEnabled = true;
        TextureFilter = TextureFilterEnum.Nearest;
        AddChild(new GroundVisual(this) { Name = "Ground", ZIndex = -1, TextureFilter = TextureFilterEnum.Nearest });
        DepthLayer = new Node2D { Name = "DepthLayer", YSortEnabled = true };
        AddChild(DepthLayer);

        ReadAtlases();
        _surfaceAtlas = Load(Art + "Building/surfaces.png");
        _wallAtlas = Load(Art + "Building/timber_walls.png");
        _gateAtlas = Load(Art + "Building/wood_gates.png");
        ConfigureShore(seed, seaRegions);
        var inputs = new SurfaceFieldCache.GroundKey(_kind, seed, openExits, seaEdges,
            campCell, _banditTier, villageId, district, districtExits, plannedTown, watchFocus);
        if(plannedTown)
        {
            // Keep campaign climate, waves and water collision below the
            // continuous town overlay. Don't generate a second village.
            GenerateTerrain(seed, true);
            ProjectRivers(!townBridges);
            AddContinuousGround(fields?.Get(regionCoordinate), inputs);
            GetNode<Sprite2D>("ContinuousGround").ZIndex = -4;
            AddLakeFish(seed);
            return;
        }
        PlanTrail(seed, campCell);
        GenerateTerrain(seed);
        ProjectRivers();
        ProjectMountainRidges(seed);
        GenerateFeatures(seed, watchFocus);
        BakePropFootings();
        AddContinuousGround(fields?.Get(regionCoordinate), inputs);
        AddLakeFish(seed);
    }

    /// <summary>Local tile query for pathing, resident movement, and prop placement.</summary>
    public bool IsWalkableCell(Vector2I localCell) =>
        InBounds(localCell) && _walkable[localCell.X, localCell.Y];

    /// <summary>World pixel query; passable paths and bridges return true, water/solid anchors false.</summary>
    public bool IsWalkable(Vector2 worldPosition)
    {
        Vector2 local = ToLocal(worldPosition);
        var cell = new Vector2I(Mathf.FloorToInt(local.X / TileSize), Mathf.FloorToInt(local.Y / TileSize));
        bool closedHouseGate = _generatedVillageHouses.Any(house => !house.DoorOpen
            && cell.Y == house.DoorY && cell.X >= house.DoorX && cell.X < house.DoorX + house.DoorWidth);
        return !HasTerrainCollision(cell) && !closedHouseGate && !OnBridgeRail(local)
            && !_propCollision.Exists(foot => foot.HasPoint(local))
            && !_banditFootings.Any(foot => foot.HasPoint(local));
    }

    public bool IsWaterCell(Vector2I localCell) => InBounds(localCell) && (_ground[localCell.X, localCell.Y] is Ground.Water or Ground.Ocean) && !_bridge[localCell.X, localCell.Y];

    private static ShaderMaterial? _travelerMaterial;
    internal static ShaderMaterial TravelerMaterial => _travelerMaterial ??= new ShaderMaterial
    {
        Shader = GD.Load<Shader>("res://World/TravelerProp.gdshader")
    };

    /// <summary>
    /// Reparents props to the world's shared Y-sort root so actors can pass in front
    /// of trunks and behind canopies. Call after this region is added to the world.
    /// </summary>
    public void AttachDepthSprites(Node2D worldYSortRoot)
    {
        if (_attachedDepthRoot == worldYSortRoot) return;
        DetachDepthSprites();
        foreach (var sprite in _depthSprites)
        {
            sprite.Reparent(worldYSortRoot, keepGlobalTransform: true);
            if (sprite.Material == null && sprite.ZIndex == 0 && sprite.GetRect().Size.Y * sprite.Scale.Y >= 32)
                sprite.Material = TravelerMaterial;
        }
        AttachStreamedDepthNodes(worldYSortRoot);
        _attachedDepthRoot = worldYSortRoot;
    }

    /// <summary>Restore prop sprites to this region before it is unloaded or reattached.</summary>
    public void DetachDepthSprites()
    {
        if (_attachedDepthRoot is null) return;
        foreach (var sprite in _depthSprites)
            if (GodotObject.IsInstanceValid(sprite) && sprite.GetParent() == _attachedDepthRoot)
                sprite.Reparent(DepthLayer, keepGlobalTransform: true);
        DetachStreamedDepthNodes(_attachedDepthRoot);
        _attachedDepthRoot = null;
    }

    public override void _ExitTree()
    {
        // Props moved to the shared world Y-sort root must not survive a streamed
        // region unload. DetachDepthSprites can be called first when reusing a node.
        if (_attachedDepthRoot is null) return;
        foreach (var sprite in _depthSprites)
            if (GodotObject.IsInstanceValid(sprite) && sprite.GetParent() == _attachedDepthRoot)
                sprite.QueueFree();
        FreeStreamedDepthNodes(_attachedDepthRoot);
        _attachedDepthRoot = null;
    }

    private void ReadAtlases()
    {
        using var building = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(Art + "Building/manifest.json"));
        foreach (var item in building.RootElement.GetProperty("atlases").GetProperty("surfaces").EnumerateArray())
            _surfaces[item.GetProperty("id").GetString()!] = ReadRect(item.GetProperty("region"));
        foreach (var item in building.RootElement.GetProperty("atlases").GetProperty("timber_walls").EnumerateArray())
        {
            string id = item.GetProperty("id").GetString()!;
            _wallRegions[Convert.ToInt32(id[5..], 16)] = ReadRect(item.GetProperty("region"));
        }
        foreach (var item in building.RootElement.GetProperty("atlases").GetProperty("wood_gates").EnumerateArray())
            _gateRegions[item.GetProperty("id").GetString()!] = ReadRect(item.GetProperty("region"));

    }

    private void GenerateTerrain(int seed, bool terrainOnly = false)
    {
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            _ground[x,y] = Ground.Meadow;
            _walkable[x,y] = true;
        }
        var rng = NewRandom(seed);

        switch (terrainOnly ? "plains" : _kind)
        {
            case "forest":
                ScatterGround(rng, Ground.Damp, 14, preserveRoads: true);
                break;
            case "marsh":
                AddMarshPools(seed);
                break;
            case "plains":
                break;
            case "town":
            case "settlement":
                PlanVillageLayout(seed);
                break;
            case "ruin":
                PaintRect(3, 3, 7, 5, "stone"); PaintRect(21, 11, 7, 6, "stone");
                AddBuilding(2, 3, 7, 6, ruined: true, open: true);
                break;
            case "highland":
                ScatterGround(rng, Ground.Damp, 22, preserveRoads: true);
                break;
            case "megabeast":
                PaintRect(4, 4, 8, 5, "damp"); PaintRect(18, 11, 8, 5, "damp");
                break;
        }
        AssignOceanCollision();
    }

    private void GenerateFeatures(int seed, Vector2? watchFocus)
    {
        var rng = NewRandom(seed ^ 0x51A73);
        switch (_kind)
        {
            case "ocean":
                break;
            case "coast":
                var (rock, drift) = _seaEdges.HasFlag(OverworldRegionExits.East)
                    ? (new Vector2I(5,5), new Vector2I(7,14))
                    : _seaEdges.HasFlag(OverworldRegionExits.West)
                        ? (new Vector2I(21,5), new Vector2I(20,14))
                        : _seaEdges.HasFlag(OverworldRegionExits.North)
                            ? (new Vector2I(5,13), new Vector2I(20,13))
                            : _seaEdges.HasFlag(OverworldRegionExits.South)
                                ? (new Vector2I(5,4), new Vector2I(20,4))
                                : (new Vector2I(5,5), new Vector2I(7,14));
                PlaceRegionFeature("coast_rock", rock, new Vector2I(2,2));
                PlaceRegionFeature("coast_drift", drift, new Vector2I(3,2));
                var lamp = new Vector2I(6,7);
                if (IsWalkableCell(lamp) && !IsConnector(lamp.X, lamp.Y))
                    PlaceVillageLamp(lamp, .80f);
                break;
            case "forest":
                PlaceRegionFeature("forest_boulder", new Vector2I(5,5), new Vector2I(3,2));
                PlaceRegionFeature("forest_shrine", new Vector2I(22,4), new Vector2I(3,3));
                ScatterTexture(rng, "Outdoor/Decor/berry_bush.png", 8, 2, 2, 27, 18);
                break;
            case "marsh":
                PlaceRegionFeature("marsh_reeds", new Vector2I(10,14), new Vector2I(2,2));
                ScatterRegionFeature(rng, "marsh_reeds", 7, 2, 2, 27, 18, new Vector2I(2,2));
                break;
            case "plains":
                PlaceRegionFeature("meadow_stone", new Vector2I(9,12), new Vector2I(2,2));
                PlaceRegionFeature("meadow_shrine", new Vector2I(22,4), new Vector2I(3,3));
                break;
            case "town":
            case "settlement":
                PlanVillageStreets();
                PlaceVillageProps(seed);
                break;
            case "ruin":
                PlaceRuinGate();
                break;
            case "drylands":
                ScatterRegionFeature(rng, "meadow_stone", 4, 2, 2, 27, 18, new Vector2I(2,2));
                break;
            case "snowfield":
                for (int count = rng.RandiRange(0, 2); count > 0; count--)
                {
                    var corner = new Vector2I(rng.RandiRange(2, 24), rng.RandiRange(2, 15));
                    if (!CanPlaceFeature(corner, new Vector2I(4, 3))) continue;
                    // Keep the whole silhouette clear of paths, but block only the base.
                    int width = 2 + ((seed ^ count) & 1);
                    if (!PlaceRegionFeature("highland_crag", corner + new Vector2I(3 - width, 2),
                        new Vector2I(width, 1), tint: new Color("#cde0ef"))) continue;
                    var crag = _depthSprites[^1];
                    crag.Scale = Vector2.One * (width / 3f);
                    crag.FlipH = ((corner.X ^ corner.Y) & 1) != 0;
                }
                break;
            case "highland":
                PlaceRegionFeature("highland_crag", new Vector2I(3,4), new Vector2I(4,3));
                PlaceRegionFeature("highland_beacon", new Vector2I(22,4), new Vector2I(3,3));
                break;
            case "bandit":
                DressBanditCamp(seed);
                break;
            case "megabeast":
                PlaceTexture("Landmarks/Wyrdwood.png", new Vector2I(7,4), new Vector2I(5,5));
                PlaceTexture("Landmarks/Mycelium.png", new Vector2I(22,13), new Vector2I(2,2));
                break;
            case "dragon_lair":
                ChooseLairForm(seed);
                PlaceDragonMouth();
                PlaceLairRelics(seed);
                PlaceLairCrag(new(11,4));
                PlaceLairCrag(new(22,5));
                break;
            case "camp":
                // The legacy SunlitCamp scene supplies the props and collision.
                // This clean meadow underlay only contributes connected paths.
                break;
        }
        DressTerrainVerge(rng, seed);
        if (watchFocus is { } focus) Watch = BuildWatch(focus);
        PlantCanopies(seed);
        DressFreshwaterBanks(seed);
        if (_kind == "plains") ScatterMeadowFlowers(seed);
    }

    private void DrawGround(CanvasItem canvas)
    {
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            Ground ground = _ground[x, y];
            if (_bridge[x, y] || ground is not (Ground.Stone or Ground.Wood)) continue;
            if (ground == Ground.Wood && IsHouseFloorHidden(x, y)) continue;
            DrawCell(canvas, _surfaceAtlas, _surfaces[ground == Ground.Stone ? "limestone_paving" : "oak_boards_east_west"], x, y);
        }
        Rect2I horizontal = _surfaces["oak_boards_east_west"];
        DrawRiverDecks(canvas, horizontal);
        foreach (var overlay in _groundOverlays)
            canvas.DrawTexture(overlay.Texture, (Vector2)overlay.Rect.Position, Colors.White);
    }

    private void AddBuilding(int x, int y, int width, int height, bool ruined, bool open, bool hall = false,
        string role = "home")
    {
        int wallRing = ruined ? 0 : 1;
        string floor = ruined ? "stone" : "oak_boards_east_west";
        for (int cy = y + wallRing; cy < y + height - wallRing; cy++)
        for (int cx = x + wallRing; cx < x + width - wallRing; cx++)
            SetGround(cx, cy, floor);

        int doorWidth = hall ? 3 : 2;
        int doorX = x + (width - doorWidth) / 2;
        int doorY = y + height - 1;
        var wallCells = new HashSet<Vector2I>();
        var frontWall = new List<Sprite2D>();
        var innerWalls = new List<Sprite2D>();
        var facade = ruined ? null : VillageFacade(hall, role);
        for (int cx = x; cx < x + width; cx++)
        {
            wallCells.Add(new Vector2I(cx,y));
            if (cx < doorX || cx >= doorX + doorWidth) wallCells.Add(new Vector2I(cx,doorY));
        }
        for (int cy = y + 1; cy < doorY; cy++)
        {
            wallCells.Add(new Vector2I(x,cy));
            wallCells.Add(new Vector2I(x + width - 1,cy));
        }

        if (ruined)
        {
            // Missing lintel/side planks make this an old shell rather than a fresh home.
            wallCells.Remove(new Vector2I(x + 1,y));
            wallCells.Remove(new Vector2I(x + width - 2,y));
            wallCells.Remove(new Vector2I(x, y + height / 2));
            wallCells.Remove(new Vector2I(x + width - 1, y + height / 2));
        }

        foreach (var cell in wallCells)
        {
            int mask = 0;
            if (wallCells.Contains(cell + Vector2I.Up)) mask |= 1;
            if (wallCells.Contains(cell + Vector2I.Right)) mask |= 2;
            if (wallCells.Contains(cell + Vector2I.Down)) mask |= 4;
            if (wallCells.Contains(cell + Vector2I.Left)) mask |= 8;
            _walkable[cell.X,cell.Y] = false;
            if (facade is not null && (cell.Y == y || cell.Y == doorY)) continue;
            var anchor = new Vector2((cell.X + .5f) * TileSize, (cell.Y + 1) * TileSize);
            if (!ruined && cell.Y > y && cell.Y < doorY)
                anchor.X += cell.X == x ? 9f : -9f;
            Sprite2D wall = AddAtlasSprite(_wallAtlas, _wallRegions[mask], anchor, "TimberWall");
            if (!ruined) wall.Scale = new Vector2(1, VillageFacadeHeightScale);
            if (cell.Y == doorY) frontWall.Add(wall);
            else innerWalls.Add(wall);
        }

        if (facade is not null)
        {
            AddVillageFacade(facade, x, width, doorX, doorY, doorWidth, frontWall);
            innerWalls.Add(AddVillageBackWall(facade, x, y, width));
        }

        string gateId = open ? "east_west_wide_open" : "east_west_wide_closed";
        var gateRegion = _gateRegions[gateId];
        var gateAnchor = new Vector2((doorX + doorWidth * .5f) * TileSize, (doorY + 1) * TileSize);
        var gate = AddAtlasSprite(_gateAtlas, gateRegion, gateAnchor, "HouseGate");
        if (!ruined)
        {
            // Main builds the fixed wall map from this walkability grid. Keep the
            // doorway tile available there and let the home's own live blocker
            // control the actual gate collision.
            gate.Scale = new Vector2(doorWidth * TileSize / (float)gateRegion.Size.X, VillageFacadeHeightScale);
            for (int i = 0; i < doorWidth; i++)
            {
                _walkable[doorX + i, doorY] = true;
            }
            AddGeneratedVillageHouse(x, y, width, height, doorX, doorY, doorWidth, hall, gate, frontWall, innerWalls, role);
        }
        else
        {
            _walkable[doorX,doorY] = open;
            _walkable[doorX+1,doorY] = open;
        }
    }

    private Sprite2D AddAtlasSprite(Texture2D atlas, Rect2I region, Vector2 anchor, string name)
    {
        var texture = new AtlasTexture
        {
            Atlas = atlas,
            Region = new Rect2(region.Position, region.Size),
            FilterClip = true,
        };
        var sprite = new Sprite2D
        {
            Name = name,
            Texture = texture,
            Position = anchor,
            Offset = new Vector2(0, -region.Size.Y / 2f),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        DepthLayer.AddChild(sprite);
        _depthSprites.Add(sprite);
        return sprite;
    }

    private void ScatterTexture(RandomNumberGenerator rng, string path, int count, int minX, int minY, int maxX, int maxY)
    {
        for (int i = 0; i < count; i++)
        {
            var cell = new Vector2I(rng.RandiRange(minX,maxX), rng.RandiRange(minY,maxY));
            if (IsWalkableCell(cell) && !IsConnector(cell.X,cell.Y)) PlaceTexture(path,cell,Vector2I.One);
        }
    }

    private void PlaceTexture(string path, Vector2I cell, Vector2I footprint, bool blocks = true, Color? tint = null)
    {
        string directory = path.StartsWith("Outdoor/", StringComparison.Ordinal) || path.StartsWith("Plants/", StringComparison.Ordinal)
            ? Art : "res://Assets/Art/";
        var texture = Load(directory + path);
        string propName = Path.GetFileNameWithoutExtension(path);
        var anchorCell = cell + footprint - Vector2I.One;
        var anchor = new Vector2((cell.X + footprint.X*.5f)*TileSize, (anchorCell.Y+1)*TileSize);
        var sprite = new Sprite2D
        {
            Name = propName,
            Texture = texture,
            Position = anchor,
            Offset = new Vector2(0, -texture.GetHeight() / 2f),
            Modulate = tint ?? Colors.White,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        DepthLayer.AddChild(sprite);
        _depthSprites.Add(sprite);
        if (!blocks) return;
        float depth = propName switch
        {
            "berry_bush" or "marsh_reeds" => 0f,
            "coast_rock" or "meadow_stone" or "coast_drift" => 12f,
            _ => 20f,
        };
        ReserveProp(sprite, new Rect2I(cell, footprint), .82f, depth);
    }

    private void PaintRect(int x, int y, int width, int height, string material)
    {
        for (int cy=y; cy<y+height; cy++)
        for (int cx=x; cx<x+width; cx++)
            if (InBounds(new Vector2I(cx,cy))) SetGround(cx,cy,material);
    }

    private void ScatterGround(RandomNumberGenerator rng, Ground surface, int amount, bool preserveRoads)
    {
        for (int i=0; i<amount; i++)
        {
            int x=rng.RandiRange(1,RegionSizeCells.X-2),y=rng.RandiRange(1,RegionSizeCells.Y-2);
            if (preserveRoads && IsConnector(x,y)) continue;
            if (_ground[x,y]==Ground.Meadow) _ground[x,y]=surface;
        }
    }

    private void SetGround(int x, int y, string id)
    {
        if (x<0||y<0||x>=RegionSizeCells.X||y>=RegionSizeCells.Y) return;
        _ground[x,y] = id switch
        {
            "dirt" or "dirt_path" => Ground.Dirt, "sand" => Ground.Sand,
            "stone" or "limestone_paving" => Ground.Stone, "oak_boards_east_west" or "wood" => Ground.Wood,
            "tilled" or "tilled_soil" => Ground.Tilled,
            "damp" or "damp_earth" => Ground.Damp, "water" => Ground.Water, _ => Ground.Meadow
        };
        _walkable[x,y] = _ground[x,y] != Ground.Water;
    }

    private bool HasLandExit(OverworldRegionExits edge) =>
        _openExits.HasFlag(edge) && !(_kind == "coast" && _seaEdges.HasFlag(edge));

    private void PlaceRuinGate()
    {
        var anchor = new Vector2I(21, 11);
        var size = new Vector2I(5, 4);
        if (PlaceRegionFeature("ruin_gate", anchor, size, blocks: false))
            BlockFootprint(anchor, size, new Vector2I(1, 2), new Vector2I(2, 2),
                new Vector2I(1, 3), new Vector2I(2, 3));
    }

    private void PlaceDragonMouth()
    {
        var anchor = new Vector2I(4, 4);
        var size = new Vector2I(6, 5);
        string path = RegionArt + "dragon_mouth.png";
        if (ResourceLoader.Exists(path) && Load(path) is { } texture)
        {
            BuildLairArch(texture);
            // A two-cell-wide, three-cell-deep chamber joins the graphic opening
            // directly to the open basalt plaza.
            BlockFootprint(anchor, size,
                new Vector2I(2, 2), new Vector2I(3, 2),
                new Vector2I(2, 3), new Vector2I(3, 3),
                new Vector2I(2, 4), new Vector2I(3, 4));
        }
    }

    private void BlockFootprint(Vector2I anchor, Vector2I footprint, params Vector2I[] openings)
    {
        var open = openings.ToHashSet();
        for (int y = 0; y < footprint.Y; y++)
        for (int x = 0; x < footprint.X; x++)
        {
            var cell = anchor + new Vector2I(x, y);
            if (InBounds(cell)) _walkable[cell.X, cell.Y] = open.Contains(new Vector2I(x, y));
        }
    }

    private bool PlaceRegionFeature(string id, Vector2I cell, Vector2I footprint, bool blocks = true, Color? tint = null)
    {
        for (int y = cell.Y; y < cell.Y + footprint.Y; y++)
        for (int x = cell.X; x < cell.X + footprint.X; x++)
            if (!InBounds(new Vector2I(x, y))) return false;
        if (blocks && !CanPlaceFeature(cell, footprint)) return false;
        string path = RegionArt + id + ".png";
        if (!ResourceLoader.Exists(path) || Load(path) is null) return false;
        PlaceTexture("Overworld/Regions/" + id + ".png", cell, footprint, blocks, tint);
        return true;
    }

    private void ScatterRegionFeature(RandomNumberGenerator rng, string id, int count,
        int minX, int minY, int maxX, int maxY, Vector2I footprint)
    {
        for (int i = 0; i < count; i++)
        {
            var cell = new Vector2I(rng.RandiRange(minX, maxX), rng.RandiRange(minY, maxY));
            PlaceRegionFeature(id, cell, footprint);
        }
    }

    private bool CanPlaceFeature(Vector2I anchor, Vector2I footprint)
    {
        for (int y = anchor.Y; y < anchor.Y + footprint.Y; y++)
        for (int x = anchor.X; x < anchor.X + footprint.X; x++)
        {
            var cell = new Vector2I(x,y);
            if (!InBounds(cell) || !_walkable[x,y] || IsConnector(x,y)) return false;
        }
        return true;
    }
    private bool InBounds(Vector2I p) => p.X>=0&&p.Y>=0&&p.X<RegionSizeCells.X&&p.Y<RegionSizeCells.Y;
    private static string NormalizeKind(string kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "ocean" or "coast" or "forest" or "marsh" or "plains" or "town" or "settlement" or "ruin" or "bandit" or "megabeast" or "highland" or "dragon_lair" or "camp" or "drylands" or "snowfield" => kind.Trim().ToLowerInvariant(),
        "meadow" => "plains",
        _ => "plains"
    };

    private RandomNumberGenerator NewRandom(int extraSeed) => NewRandom(_coordinate, _kind, extraSeed);

    private static RandomNumberGenerator NewRandom(Vector2I coordinate, string kind, int extraSeed)
    {
        unchecked
        {
            uint hash = 2166136261;
            void Mix(uint value) { hash = (hash ^ value) * 16777619; }
            foreach (char c in kind) Mix(c);
            Mix((uint)coordinate.X); Mix((uint)coordinate.Y); Mix((uint)extraSeed);
            var rng = new RandomNumberGenerator { Seed = hash };
            return rng;
        }
    }

    private static void DrawCell(CanvasItem canvas, Texture2D texture, Rect2I region, int x, int y) =>
        DrawCell(canvas, texture, region, x, y, Colors.White);

    private static void DrawCell(CanvasItem canvas, Texture2D texture, Rect2I region, int x, int y, Color modulate) =>
        canvas.DrawTextureRectRegion(texture, new Rect2(x*TileSize,y*TileSize,TileSize,TileSize), new Rect2(region.Position,region.Size), modulate);

    private Texture2D Load(string path)
    {
        if (!_textures.TryGetValue(path,out var texture)) _textures[path] = texture = GD.Load<Texture2D>(path);
        return texture;
    }

    private static Rect2I ReadRect(JsonElement e) => new(e[0].GetInt32(),e[1].GetInt32(),e[2].GetInt32(),e[3].GetInt32());

    private partial class GroundVisual : Node2D
    {
        private readonly OverworldRegionVisual _owner;
        public GroundVisual(OverworldRegionVisual owner) => _owner = owner;
        public override void _Draw() => _owner.DrawGround(this);
    }
}
