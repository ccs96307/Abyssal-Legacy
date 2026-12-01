using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private sealed class GeneratedVillageHouse
    {
        public required int Index { get; init; }
        public required int X { get; init; }
        public required int Y { get; init; }
        public required int Width { get; init; }
        public required int Height { get; init; }
        public required int DoorX { get; init; }
        public required int DoorY { get; init; }
        public required Sprite2D DoorSprite { get; init; }
        public required Sprite2D? RoofSprite { get; init; }
        public required List<Sprite2D> FrontWall { get; init; }
        public required CollisionShape2D DoorBlockerShape { get; init; }
        public required Area2D DoorSensor { get; init; }
        public HashSet<ulong> NearbyBodies { get; } = new();
        public bool DoorOpen { get; set; }
        public bool PlayerInside { get; set; }
    }

    private readonly List<GeneratedVillageHouse> _generatedVillageHouses = new();

    private void AddDryVillageHouse(int[] westernEdges)
    {
        for (int y = 3; y <= 7; y++)
        foreach (int x in westernEdges)
        {
            if (!IsDryBuildingFootprint(new Vector2I(x, y), new Vector2I(6, 5))) continue;
            AddBuilding(x, y, 6, 5, ruined: false, open: false);
            return;
        }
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

    public bool IsHouseRoofVisible(int index) =>
        (uint)index < (uint)_generatedVillageHouses.Count && _generatedVillageHouses[index].RoofSprite?.Visible == true;

    /// <summary>Returns the walk-up point just south of a generated cottage door.</summary>
    public Vector2 HouseDoorInteractionPosition(int index)
    {
        if ((uint)index >= (uint)_generatedVillageHouses.Count) return Vector2.Zero;
        var house = _generatedVillageHouses[index];
        return new Vector2((house.DoorX + 1) * TileSize, (house.DoorY + 1.25f) * TileSize);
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
            Color foreground = new(1, 1, 1, inside ? .23f : 1f);
            foreach (Sprite2D wall in house.FrontWall) wall.Modulate = foreground;
            house.DoorSprite.Modulate = foreground;
        }
    }

    private void AddGeneratedVillageHouse(int x, int y, int width, int height,
        int doorX, int doorY, Sprite2D gateSprite, List<Sprite2D> frontWall)
    {
        int index = _generatedVillageHouses.Count;
        var blocker = new StaticBody2D
        {
            Name = $"HouseDoorBlocker_{index}",
            CollisionLayer = 1,
            CollisionMask = 0,
            Position = new Vector2((doorX + 1) * TileSize, (doorY + .5f) * TileSize),
        };
        var blockerShape = new CollisionShape2D
        {
            Name = "ClosedGate",
            Shape = new RectangleShape2D { Size = new Vector2(64, 20) },
        };
        blocker.AddChild(blockerShape);
        AddChild(blocker);

        var sensor = new Area2D
        {
            Name = $"HouseDoorSensor_{index}",
            CollisionLayer = 0,
            CollisionMask = 10,
            Position = blocker.Position,
            Monitoring = true,
            Monitorable = false,
        };
        sensor.AddChild(new CollisionShape2D
        {
            Name = "Approach",
            Shape = new RectangleShape2D { Size = new Vector2(72, 96) },
        });
        AddChild(sensor);

        var roofTexture = GD.Load<Texture2D>("res://Assets/Art/Overworld/Regions/village_roof.png");
        Sprite2D? roof = null;
        if (roofTexture is not null)
        {
            const float roofWidth = 232f;
            const float roofHeight = 168f;
            roof = new Sprite2D
            {
                Name = $"HouseRoof_{index}",
                Texture = roofTexture,
                Position = new Vector2((x + width * .5f) * TileSize, (doorY + .25f) * TileSize),
                Offset = new Vector2(0, -roofTexture.GetHeight() * .5f),
                Scale = new Vector2(roofWidth / roofTexture.GetWidth(), roofHeight / roofTexture.GetHeight()),
                TextureFilter = TextureFilterEnum.Nearest,
            };
            DepthLayer.AddChild(roof);
            _depthSprites.Add(roof);
        }

        var house = new GeneratedVillageHouse
        {
            Index = index,
            X = x,
            Y = y,
            Width = width,
            Height = height,
            DoorX = doorX,
            DoorY = doorY,
            DoorSprite = gateSprite,
            RoofSprite = roof,
            FrontWall = frontWall,
            DoorBlockerShape = blockerShape,
            DoorSensor = sensor,
        };
        gateSprite.Name = $"HouseGate_{index}";
        _generatedVillageHouses.Add(house);
        sensor.BodyEntered += body =>
        {
            house.NearbyBodies.Add(body.GetInstanceId());
            SetHouseDoorOpen(house, true);
        };
        sensor.BodyExited += body =>
        {
            house.NearbyBodies.Remove(body.GetInstanceId());
            if (house.NearbyBodies.Count == 0) SetHouseDoorOpen(house, false);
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
