using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private sealed class GeneratedVillageHouse
    {
        public required int X { get; init; }
        public required int Y { get; init; }
        public required int Width { get; init; }
        public required int Height { get; init; }
        public required int DoorX { get; init; }
        public required int DoorY { get; init; }
        public required int DoorWidth { get; init; }
        public required bool Hall { get; init; }
        public required string Role { get; init; }
        public required Sprite2D DoorSprite { get; init; }
        public required Sprite2D? RoofSprite { get; init; }
        public required List<Sprite2D> FrontWall { get; init; }
        public required CollisionShape2D DoorBlockerShape { get; init; }
        public required Area2D DoorSensor { get; init; }
        public required IReadOnlyList<Sprite2D> Interior { get; init; }
        public bool DoorOpen { get; set; }
        public bool PlayerInside { get; set; }
        public bool EnteredSinceOpening { get; set; }
    }

    private readonly List<GeneratedVillageHouse> _generatedVillageHouses = new();

    // Keep the wall, eaves, roof and gate closer to the adventurer's height.
    // This is a visual scale only; floor cells and door collision stay in world units.
    private const float VillageFacadeHeightScale = 1.46f;

    private bool AddDryVillageHouse(Vector2I preferred, Vector2I size, bool hall = false, bool tightSite = false, string role = "home")
    {
        var candidates = new List<Vector2I>();
        for (int y = 1; y < RegionSizeCells.Y - size.Y - 1; y++)
        for (int x = 1; x < RegionSizeCells.X - size.X - 1; x++)
        {
            if (!hall && !tightSite && (preferred.X < 15 ? x + size.X > 13 : x < 17)) continue;
            var at = new Vector2I(x, y);
            var footprint = new Rect2I(at, size);
            if (IsReservedVillageCourt(footprint)) continue;
            if (_generatedVillageHouses.Any(house =>
                new Rect2I(house.X, house.Y, house.Width, house.Height).Grow(tightSite ? 1 : 3).Intersects(footprint))) continue;
            candidates.Add(at);
        }
        var trailTiles = new bool?[RegionSizeCells.X, RegionSizeCells.Y];
        foreach (var at in candidates.OrderBy(at => at.DistanceSquaredTo(preferred)))
        {
            if (!IsDryBuildingFootprint(at, size)) continue;
            bool overlapsTrail = false;
            for (int y = at.Y; y < at.Y + size.Y && !overlapsTrail; y++)
            for (int x = at.X; x < at.X + size.X; x++)
            {
                if (!(trailTiles[x, y] ??= IsConnector(x, y))) continue;
                overlapsTrail = true;
                break;
            }
            if (overlapsTrail) continue;
            AddBuilding(at.X, at.Y, size.X, size.Y, ruined: false, open: false, hall: hall, role: role);
            return true;
        }
        return false;
    }

    private bool?[,]? _dryVillagePlots;

    /// <summary>Checks the building plus a one-cell bank margin against every projected water source.</summary>
    private bool IsDryBuildingFootprint(Vector2I anchor, Vector2I size)
    {
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        for (int y = anchor.Y - 1; y <= anchor.Y + size.Y; y++)
        for (int x = anchor.X - 1; x <= anchor.X + size.X; x++)
        {
            if (!InBounds(new Vector2I(x, y))) return false;
            if (_ground[x, y] is Ground.Water or Ground.Ocean) return false;
            _dryVillagePlots ??= new bool?[RegionSizeCells.X, RegionSizeCells.Y];
            if (!_dryVillagePlots[x, y].HasValue)
            {
                Vector2 local = (new Vector2(x, y) + Vector2.One * .5f) * TileSize;
                Vector2 world = origin + local;
                _dryVillagePlots[x, y] = SeaCoverage(world) < .42f && LakeCoverage(local) <= .02f
                    && (_rivers == null || _rivers.Sample(world).Coverage <= .02f);
            }
            if (_dryVillagePlots[x, y] == false) return false;
        }
        return true;
    }

    public int GeneratedHouseCount => _generatedVillageHouses.Count;

    public bool IsVillageHall(int index) =>
        (uint)index < (uint)_generatedVillageHouses.Count && _generatedVillageHouses[index].Hall;

    public string GeneratedHouseRole(int index) =>
        (uint)index < (uint)_generatedVillageHouses.Count ? _generatedVillageHouses[index].Role : "home";

    public bool IsHouseRoofVisible(int index) =>
        (uint)index < (uint)_generatedVillageHouses.Count && _generatedVillageHouses[index].RoofSprite?.Visible == true;

    /// <summary>Returns the walk-up point just south of a generated cottage door.</summary>
    public Vector2 HouseDoorInteractionPosition(int index)
    {
        if ((uint)index >= (uint)_generatedVillageHouses.Count) return Vector2.Zero;
        var house = _generatedVillageHouses[index];
        return new Vector2((house.DoorX + house.DoorWidth * .5f) * TileSize, (house.DoorY + .95f) * TileSize);
    }

    public Vector2 HouseGateVisualSize(int index)
    {
        var gate = _generatedVillageHouses[index].DoorSprite;
        return gate.Texture.GetSize() * gate.Scale;
    }

    public bool IsHouseDoorOpen(int index) =>
        (uint)index < (uint)_generatedVillageHouses.Count && _generatedVillageHouses[index].DoorOpen;

    public bool HouseDoorBlocksPassage(int index) =>
        (uint)index < (uint)_generatedVillageHouses.Count
        && !_generatedVillageHouses[index].DoorBlockerShape.Disabled;

    public bool SetHouseDoorOpen(int index, bool open)
    {
        if ((uint)index >= (uint)_generatedVillageHouses.Count) return false;
        SetHouseDoorOpen(_generatedVillageHouses[index], open);
        return true;
    }

    /// <summary>Show the roof outdoors and hide it only when the player stands on the interior floor.</summary>
    public void UpdateHouseRoofVisibility(Vector2 worldPlayerPosition)
    {
        UpdateRockCover(worldPlayerPosition);
        if (Watch is { } watch && IsInstanceValid(watch) && watch.Material is ShaderMaterial bell)
            bell.SetShaderParameter("hero", watch.ToLocal(worldPlayerPosition));
        Vector2 local = ToLocal(worldPlayerPosition);
        var cell = new Vector2I(Mathf.FloorToInt(local.X / TileSize), Mathf.FloorToInt(local.Y / TileSize));
        foreach (var house in _generatedVillageHouses)
        {
            bool inside = HouseContainsInteriorCell(house, cell.X, cell.Y);
            if (inside) house.EnteredSinceOpening = true;
            if (!inside && house.DoorOpen && house.EnteredSinceOpening
                && local.Y >= (house.DoorY + 1) * TileSize + 14f)
                SetHouseDoorOpen(house, false);
            if (inside == house.PlayerInside) continue;
            house.PlayerInside = inside;
            if (house.RoofSprite is not null) house.RoofSprite.Visible = !inside;
            foreach (var item in house.Interior) item.Visible = inside;
            GetNode<GroundVisual>("Ground").QueueRedraw();
            foreach (Sprite2D wall in house.FrontWall) wall.Visible = !inside;
            house.DoorSprite.Visible = !inside;
        }
    }

    private static bool HouseContainsInteriorCell(GeneratedVillageHouse house, int x, int y) =>
        x >= house.X + 1 && x < house.X + house.Width - 1
        && y >= house.Y + 1 && y < house.DoorY;

    private bool IsHouseFloorHidden(int x, int y) => _generatedVillageHouses.Any(house =>
        !house.PlayerInside && HouseContainsInteriorCell(house, x, y));

    /// <summary>Exact walkable floor area inside the wall ring; excludes the entrance threshold.</summary>
    public Rect2 HouseInteriorFloorBounds(int index)
    {
        if ((uint)index >= (uint)_generatedVillageHouses.Count) return default;
        var house = _generatedVillageHouses[index];
        return new Rect2((house.X + 1) * TileSize, (house.Y + 1) * TileSize,
            (house.Width - 2) * TileSize, (house.Height - 2) * TileSize);
    }

    /// <summary>Used by visual regression checks to verify wood appears only in the exposed interior.</summary>
    public bool IsWoodFloorVisible(Vector2I cell) =>
        InBounds(cell) && !_bridge[cell.X, cell.Y] && _ground[cell.X, cell.Y] == Ground.Wood
        && !IsHouseFloorHidden(cell.X, cell.Y);

    private Sprite2D AddVillageRoof(int x, int y, int width, int height, bool hall, int index, string role)
    {
        string asset = (hall, _villageStyle, role) switch
        {
            (true, _, _) => "village_roof_hall_repaired",
            (_, _, "workshop" or "shrine") => "village_roof_cedar_gable",
            (_, VillageStyle.Wayfarer, _) or (_, VillageStyle.Stonecross, "inn") => "village_roof",
            _ => "village_roof_cottage_repaired",
        };
        var texture = Load(RegionArt + asset + ".png");
        Rect2 bounds = VillageRoofBounds(x, y, width, height);
        float foot = (y + height) * TileSize;
        Vector2 anchor = new(bounds.GetCenter().X, foot + .15f);
        Vector2 size = texture.GetSize();
        Vector2 scale = bounds.Size / size;
        var roof = new Sprite2D
        {
            Name = $"HouseRoof_{index}",
            Texture = texture,
            Position = anchor,
            Offset = (bounds.GetCenter() - anchor) / scale,
            Scale = scale,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        DepthLayer.AddChild(roof);
        _depthSprites.Add(roof);
        return roof;
    }

    // The rear roof line and inside back wall share their projected lot edge.
    // The fixed eave overlap covers the stepped alpha in the roof's lower edge.
    private static Rect2 VillageRoofBounds(int x, int y, int width, int height)
    {
        const float sideOverhang = 8f;
        const float eaveOverlap = 32f;
        float wallHeight = TileSize * 2 * VillageFacadeHeightScale;
        float rear = (y + 1) * TileSize - wallHeight;
        float front = (y + height) * TileSize - wallHeight + eaveOverlap;
        return new Rect2(x * TileSize - sideOverhang, rear,
            width * TileSize + sideOverhang * 2, front - rear);
    }

    public Rect2 HouseRoofProjectedBounds(int index)
    {
        var house = _generatedVillageHouses[index];
        if (house.RoofSprite is not { } roof) return default;
        Rect2 drawing = roof.GetRect();
        return new Rect2(ToLocal(roof.ToGlobal(drawing.Position)), drawing.Size * roof.GlobalScale);
    }

    public Rect2 HouseFootprint(int index)
    {
        var house = _generatedVillageHouses[index];
        return new Rect2(house.X * TileSize, house.Y * TileSize, house.Width * TileSize, house.Height * TileSize);
    }

    private void AddVillageWindows(int x, int width, int doorX, int doorY, int doorWidth, List<Sprite2D> frontWall)
    {
        if (Load(RegionArt + "settlement_hall.png") is not { } atlas) return;
        var windowRegion = new Rect2I(87, 45, 19, 23);
        float front = (doorY + 1) * TileSize;
        float left = (x + doorX) * .5f * TileSize;
        float right = (doorX + doorWidth + x + width) * .5f * TileSize;
        foreach (float center in new[] { left, right })
        {
            var window = AddAtlasSprite(atlas, windowRegion, new Vector2(center, front + .08f), "VillageWindow");
            window.Scale = Vector2.One * SunlitCamp.PixelScale;
            window.Offset -= new Vector2(0, 46f / SunlitCamp.PixelScale);
            frontWall.Add(window);
        }
    }

    private void AddGeneratedVillageHouse(int x, int y, int width, int height,
        int doorX, int doorY, int doorWidth, bool hall, Sprite2D gateSprite, List<Sprite2D> frontWall,
        List<Sprite2D> innerWalls, string role = "home")
    {
        int index = _generatedVillageHouses.Count;
        var blocker = new StaticBody2D
        {
            Name = $"HouseDoorBlocker_{index}",
            CollisionLayer = 1,
            CollisionMask = 0,
            Position = new Vector2((doorX + doorWidth * .5f) * TileSize, (doorY + .5f) * TileSize),
        };
        var blockerShape = new CollisionShape2D
        {
            Name = "ClosedGate",
            Shape = new RectangleShape2D { Size = new Vector2(doorWidth * TileSize, TileSize) },
        };
        blocker.AddChild(blockerShape);
        AddChild(blocker);

        var sensor = new Area2D
        {
            Name = $"HouseDoorSensor_{index}",
            CollisionLayer = 0,
            CollisionMask = 2,
            Position = blocker.Position,
            Monitoring = true,
            Monitorable = false,
        };
        sensor.AddChild(new CollisionShape2D
        {
            Name = "Approach",
            Shape = new RectangleShape2D { Size = new Vector2(doorWidth * TileSize + 48, 160) },
        });
        AddChild(sensor);

        var roof = AddVillageRoof(x, y, width, height, hall, index, role);

        AddVillageWindows(x, width, doorX, doorY, doorWidth, frontWall);

        int interiorStart = _depthSprites.Count;
        DressVillageInterior(x, y, width, height, hall, role);
        var interior = innerWalls.Concat(_depthSprites.Skip(interiorStart)).ToArray();
        foreach (var item in interior) item.Hide();

        var house = new GeneratedVillageHouse
        {
            X = x,
            Y = y,
            Width = width,
            Height = height,
            DoorX = doorX,
            DoorY = doorY,
            DoorWidth = doorWidth,
            Hall = hall,
            Role = hall ? "hall" : (string.IsNullOrWhiteSpace(role) ? "home" : role.Trim().ToLowerInvariant()),
            Interior = interior,
            DoorSprite = gateSprite,
            RoofSprite = roof,
            FrontWall = frontWall,
            DoorBlockerShape = blockerShape,
            DoorSensor = sensor,
        };
        gateSprite.Name = $"HouseGate_{index}";
        _generatedVillageHouses.Add(house);
        // Proximity can latch an opened door after the player leaves; it never opens it.
        sensor.BodyExited += body =>
        {
            if (body.Name == "Player" && !house.PlayerInside) SetHouseDoorOpen(house, false);
        };
        gateSprite.SetMeta("house_index", index);
        blocker.SetMeta("house_index", index);
        sensor.SetMeta("house_index", index);
    }

    private void SetHouseDoorOpen(GeneratedVillageHouse house, bool open)
    {
        if (house.DoorOpen == open) return;
        house.DoorOpen = open;
        if (!open) house.EnteredSinceOpening = false;
        string gateId = open ? "east_west_wide_open" : "east_west_wide_closed";
        var region = _gateRegions[gateId];
        house.DoorSprite.Texture = new AtlasTexture
        {
            Atlas = _gateAtlas,
            Region = new Rect2(region.Position, region.Size),
            FilterClip = true,
        };
        house.DoorBlockerShape.SetDeferred(CollisionShape2D.PropertyName.Disabled, open);
        house.DoorSensor.SetMeta("door_open", open);
    }
}
