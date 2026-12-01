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
        public required Sprite2D DoorSprite { get; init; }
        public required Sprite2D? RoofSprite { get; init; }
        public required List<Sprite2D> FrontWall { get; init; }
        public required CollisionShape2D DoorBlockerShape { get; init; }
        public required Area2D DoorSensor { get; init; }
        public required IReadOnlyList<Sprite2D> Interior { get; init; }
        public bool DoorOpen { get; set; }
        public bool PlayerInside { get; set; }
    }

    private readonly List<GeneratedVillageHouse> _generatedVillageHouses = new();

    private const float VillageFacadeHeightScale = 1.95f;

    private bool AddDryVillageHouse(Vector2I preferred, Vector2I size, bool hall = false)
    {
        var candidates = new List<Vector2I>();
        for (int y = 2; y < RegionSizeCells.Y - size.Y - 1; y++)
        for (int x = 1; x < RegionSizeCells.X - size.X - 1; x++)
        {
            if (!hall && (preferred.X < 15 ? x + size.X > 13 : x < 17)) continue;
            var at = new Vector2I(x, y);
            var footprint = new Rect2I(at, size);
            if (new Rect2I(13, 7, 5, 6).Intersects(footprint)) continue;
            if (_generatedVillageHouses.Any(house =>
                new Rect2I(house.X, house.Y, house.Width, house.Height).Grow(3).Intersects(footprint))) continue;
            candidates.Add(at);
        }
        foreach (var at in candidates.OrderBy(at => at.DistanceSquaredTo(preferred)))
        {
            if (!IsDryBuildingFootprint(at, size)) continue;
            bool overlapsTrail = false;
            for (int y = at.Y; y < at.Y + size.Y && !overlapsTrail; y++)
            for (int x = at.X; x < at.X + size.X; x++)
            {
                if (!IsConnector(x, y)) continue;
                overlapsTrail = true;
                break;
            }
            if (overlapsTrail) continue;
            AddBuilding(at.X, at.Y, size.X, size.Y, ruined: false, open: false, hall);
            return true;
        }
        return false;
    }

    /// <summary>Checks the building plus a one-cell bank margin against every projected water source.</summary>
    private bool IsDryBuildingFootprint(Vector2I anchor, Vector2I size)
    {
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        for (int y = anchor.Y - 1; y <= anchor.Y + size.Y; y++)
        for (int x = anchor.X - 1; x <= anchor.X + size.X; x++)
        {
            if (!InBounds(new Vector2I(x, y))) return false;
            Vector2 local = (new Vector2(x, y) + Vector2.One * .5f) * TileSize;
            Vector2 world = origin + local;
            if (SeaCoverage(world) >= .42f || _ground[x, y] is Ground.Water or Ground.Ocean) return false;
            if (_rivers is not null && _rivers.Sample(world).Coverage > .02f) return false;
            if (LakeCoverage(local) > .02f) return false;
        }
        return true;
    }

    public int GeneratedHouseCount => _generatedVillageHouses.Count;

    public bool IsVillageHall(int index) =>
        (uint)index < (uint)_generatedVillageHouses.Count && _generatedVillageHouses[index].Hall;

    public bool IsHouseRoofVisible(int index) =>
        (uint)index < (uint)_generatedVillageHouses.Count && _generatedVillageHouses[index].RoofSprite?.Visible == true;

    /// <summary>Returns the walk-up point just south of a generated cottage door.</summary>
    public Vector2 HouseDoorInteractionPosition(int index)
    {
        if ((uint)index >= (uint)_generatedVillageHouses.Count) return Vector2.Zero;
        var house = _generatedVillageHouses[index];
        return new Vector2((house.DoorX + house.DoorWidth * .5f) * TileSize, (house.DoorY + .95f) * TileSize);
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
        Vector2 local = ToLocal(worldPlayerPosition);
        var cell = new Vector2I(Mathf.FloorToInt(local.X / TileSize), Mathf.FloorToInt(local.Y / TileSize));
        foreach (var house in _generatedVillageHouses)
        {
            bool inside = cell.X >= house.X + 1 && cell.X < house.X + house.Width - 1
                && cell.Y >= house.Y + 1 && cell.Y < house.DoorY;
            if (inside == house.PlayerInside) continue;
            house.PlayerInside = inside;
            if (house.RoofSprite is not null) house.RoofSprite.Visible = !inside;
            foreach (var item in house.Interior) item.Visible = inside;
            GetNode<GroundVisual>("Ground").QueueRedraw();
            Color foreground = new(1, 1, 1, inside ? .23f : 1f);
            foreach (Sprite2D wall in house.FrontWall) wall.Modulate = foreground;
            house.DoorSprite.Modulate = foreground;
        }
    }

    private bool IsHouseFloorHidden(int x, int y) => _generatedVillageHouses.Any(house =>
        !house.PlayerInside && x >= house.X && x < house.X + house.Width
        && y >= house.Y && y < house.Y + house.Height);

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
        List<Sprite2D> innerWalls)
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

        string repairedRoofPath = RegionArt + (hall
            ? "village_roof_hall_repaired.png"
            : "village_roof_cottage_repaired.png");
        bool hasRepairedRoof = ResourceLoader.Exists(repairedRoofPath);
        var roofTexture = hasRepairedRoof
            ? GD.Load<Texture2D>(repairedRoofPath)
            : GD.Load<Texture2D>(RegionArt + "village_roof.png");
        bool repairedRoofUsed = roofTexture is not null && hasRepairedRoof;
        if (roofTexture is null && hasRepairedRoof)
            roofTexture = GD.Load<Texture2D>(RegionArt + "village_roof.png");
        Sprite2D? roof = null;
        if (roofTexture is not null)
        {
            float roofWidth = width * TileSize + 20f;
            float roofHeight = height * TileSize * .78f;
            float eave = TileSize * (hall ? 2.95f : 2.68f);
            roof = new Sprite2D
            {
                Name = $"HouseRoof_{index}",
                Texture = roofTexture,
                Position = new Vector2((x + width * .5f) * TileSize, (doorY + 1f) * TileSize + .15f),
                Offset = new Vector2(0, -roofTexture.GetHeight() * (.5f + eave / roofHeight)),
                Modulate = hall && !repairedRoofUsed ? new Color("#b7d0d8") : Colors.White,
                Scale = new Vector2(roofWidth / roofTexture.GetWidth(), roofHeight / roofTexture.GetHeight()),
                TextureFilter = TextureFilterEnum.Nearest,
            };
            DepthLayer.AddChild(roof);
            _depthSprites.Add(roof);
        }

        AddVillageWindows(x, width, doorX, doorY, doorWidth, frontWall);

        int interiorStart = _depthSprites.Count;
        DressVillageInterior(x, y, width, height, hall);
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
