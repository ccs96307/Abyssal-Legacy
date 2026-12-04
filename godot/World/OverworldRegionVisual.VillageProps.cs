using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private static Texture2D? _villageGlowTexture;
    private readonly List<(PointLight2D Light, float Energy)> _villageLights = [];
    private float _villageNightAmount;
    private Vector2I? _firstVillageSign;
    public int VillageStallCount { get; private set; }

    /// <summary>Places the village name boards and locally lit street lamps.</summary>
    private void PlaceVillageProps(int seed)
    {
        var rng = NewRandom(seed ^ 0x71A6);
        foreach (var house in _generatedVillageHouses)
        {
            int side = house.X < RegionSizeCells.X / 2 ? -1 : 1;
            PlaceVillageSign(new Vector2I(house.DoorX + side * 2, house.DoorY + 1));
            float strength = .76f + rng.Randf() * .1f;
            if (!PlaceVillageLamp(new Vector2I(house.DoorX - side * 3, house.DoorY + 1), strength))
                PlaceVillageLamp(new Vector2I(house.DoorX - side * 3, house.DoorY + 2), strength);
        }
        PlaceVillageSign(new Vector2I(8, 16));
        if (_firstVillageSign is null)
        {
            for (int y = 1; y < RegionSizeCells.Y - 1 && _firstVillageSign is null; y++)
            for (int x = 1; x < RegionSizeCells.X - 1 && _firstVillageSign is null; x++)
            {
                Vector2I cell = new(x, y);
                if (IsVillageGreenClear(cell, Vector2I.One)) PlaceVillageSign(cell);
            }
        }

        if (_villageGarden is { } garden)
            for (int y = garden.Position.Y; y < garden.End.Y; y += 2)
            for (int x = garden.Position.X; x < garden.End.X; x++)
                PlaceVillageSprite(Art + $"Outdoor/Crops/{(x % 2 == 0 ? "wheat_2" : "beans_2")}.png",
                    new Vector2I(x, y), "VillageGardenCrop", blocks: false);

        DressDistrictCourt();

        var fountain = new Vector2I(17, 5);
        if (_villageStyle == VillageStyle.Stonecross && IsVillageGreenClear(fountain, new Vector2I(2, 2)))
            PlaceTexture("Outdoor/Decor/fountain.png", fountain, new Vector2I(2, 2));

        var bench = new Vector2I(11, 6);
        if (IsVillageGreenClear(bench, Vector2I.One))
            PlaceVillageSprite(Art + "Furniture/bench.png", bench, "VillageBench", blocks: true);
        var flowers = new Vector2I(11, 7);
        if (_villageStyle != VillageStyle.Wayfarer && IsVillageGreenClear(flowers, Vector2I.One))
            PlaceVillageSprite(Art + "Outdoor/Decor/flowerbed.png", flowers, "VillageFlowers", blocks: false);
    }

    private void DressDistrictCourt()
    {
        var hub = (Vector2I)(_villagePlazaCenter / TileSize).Floor();
        if (_villageDistrict == SettlementDistrict.Trade)
        {
            if (_villageMarketCenter != Vector2.Zero)
                hub = (Vector2I)(_villageMarketCenter / TileSize).Floor();
            string[] vendors = ["produce", "textiles", "bread"];
            for (int i = 0; i < vendors.Length; i++)
            {
                var preferred = hub + new Vector2I(i * 4 - 5, -3);
                if (PlaceCourtFeature(RegionArt + $"village_stall_{vendors[i]}.png", preferred,
                        new Vector2I(3, 2), "VillageMarketStall")) VillageStallCount++;
            }
            return;
        }
        if (_villageDistrict == SettlementDistrict.Commons)
            PlaceCourtFeature(Art + "Outdoor/Decor/fountain.png", hub + new Vector2I(-2, -3),
                new Vector2I(2, 2), "VillageCommonsFountain");
        if (_villageDistrict is SettlementDistrict.Commons or SettlementDistrict.Residential)
        {
            PlaceCourtFeature(Art + "Furniture/bench.png", hub + new Vector2I(3, -2),
                new Vector2I(2, 1), "VillageCourtBench");
            PlaceCourtFeature(Art + "Outdoor/Decor/flowerbed.png", hub + new Vector2I(-4, 0),
                new Vector2I(2, 1), "VillageCourtPlanter");
        }
    }

    private bool PlaceCourtFeature(string path, Vector2I preferred, Vector2I footprint, string name)
    {
        if (!ResourceLoader.Exists(path)) return false;
        var nearby = from y in Enumerable.Range(-4, 9)
                     from x in Enumerable.Range(-5, 11)
                     let offset = new Vector2I(x, y)
                     orderby offset.LengthSquared()
                     select preferred + offset;
        foreach (var cell in nearby)
            if (IsVillageGreenClear(cell, footprint)
                && PlaceVillageSprite(path, cell, name, blocks: true, size: footprint) is not null) return true;
        return false;
    }

    private bool IsVillageGreenClear(Vector2I cell, Vector2I footprint)
    {
        var area = new Rect2I(cell, footprint);
        return CanPlaceVillageProp(cell, footprint) && IsDryBuildingFootprint(cell, footprint)
            && !_generatedVillageHouses.Exists(house =>
                new Rect2I(house.X, house.Y, house.Width, house.Height + 2).Intersects(area));
    }

    /// <summary>
    /// Drive from the shared surface clock: 0 is daylight and 1 is full night.
    /// The world owns its single CanvasModulate; these are only local lantern lights.
    /// </summary>
    public void SetVillageNightAmount(float nightAmount)
    {
        if (_villageLights.Count == 0 || Mathf.IsEqualApprox(_villageNightAmount, nightAmount)) return;
        _villageNightAmount = Mathf.Clamp(nightAmount, 0f, 1f);
        float night = Mathf.SmoothStep(.12f, .88f, _villageNightAmount);
        foreach (var (light, energy) in _villageLights)
        {
            if (!GodotObject.IsInstanceValid(light)) continue;
            light.Visible = night > .015f;
            light.Energy = energy * night;
        }
    }

    private void PlaceVillageSign(Vector2I cell)
    {
        string path = ResolveVillageArt("village_sign", Art + "Outdoor/Decor/house_sign.png");
        if (PlaceVillageSprite(path, cell, "VillageSign", blocks: true) is not null)
            _firstVillageSign ??= cell;
    }

    public Vector2 VillageSignFootPosition() =>
        _firstVillageSign is { } cell ? ToGlobal(VillageCellCenter(cell)) : Vector2.Inf;

    private bool PlaceVillageLamp(Vector2I cell, float strength)
    {
        string path = ResolveVillageArt("village_lamp", Art + "Outdoor/Decor/streetlamp.png");
        var lamp = PlaceVillageSprite(path, cell, "VillageStreetLamp", blocks: true);
        if (lamp is null) return false;

        // Keep the glow seated on the hanging glass lantern when the sprite
        // is moved into the shared depth layer.
        var light = new PointLight2D
        {
            Name = "VillageLanternLight",
            Position = new Vector2(lamp.Texture!.GetWidth() * .29f, -lamp.Texture.GetHeight() * .68f),
            Texture = VillageGlowTexture,
            TextureScale = 1.74f,
            Color = new Color("#ffd08b"),
            Energy = 0f,
            Visible = false,
            ShadowEnabled = false,
        };
        lamp.AddChild(light);
        _villageLights.Add((light, strength));
        return true;
    }

    private Sprite2D? PlaceVillageSprite(string path, Vector2I cell, string nodeName, bool blocks, Vector2I? size = null)
    {
        Vector2I footprint = size ?? Vector2I.One;
        if (!CanPlaceVillageProp(cell, footprint)) return null;
        var texture = Load(path);
        if (texture is null) return null;
        var sprite = new Sprite2D
        {
            Name = nodeName,
            Texture = texture,
            Position = new Vector2((cell.X + footprint.X * .5f) * TileSize, (cell.Y + footprint.Y) * TileSize),
            Offset = new Vector2(0, -texture.GetHeight() / 2f),
            Scale = Vector2.One * SunlitCamp.PixelScale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        DepthLayer.AddChild(sprite);
        _depthSprites.Add(sprite);
        if (blocks)
            for (int y = cell.Y; y < cell.Y + footprint.Y; y++)
            for (int x = cell.X; x < cell.X + footprint.X; x++)
                _walkable[x, y] = false;
        return sprite;
    }

    private bool CanPlaceVillageProp(Vector2I cell, Vector2I footprint)
    {
        for (int y = cell.Y; y < cell.Y + footprint.Y; y++)
        for (int x = cell.X; x < cell.X + footprint.X; x++)
        {
            var at = new Vector2I(x, y);
            if (!InBounds(at) || !_walkable[x, y] || IsConnector(x, y)) return false;
        }
        return true;
    }

    private string ResolveVillageArt(string id, string fallback)
    {
        string path = RegionArt + id + ".png";
        return ResourceLoader.Exists(path) && Load(path) is not null ? path : fallback;
    }

    internal static Texture2D VillageGlowTexture => _villageGlowTexture ??= new GradientTexture2D
    {
        Width = 64,
        Height = 64,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(.5f, .5f),
        FillTo = new Vector2(1f, .5f),
        Gradient = new Gradient
        {
            Offsets = [0f, .22f, .66f, 1f],
            Colors = [new Color(1f, .98f, .86f, .9f), new Color(1f, .92f, .68f, .64f),
                new Color(1f, .78f, .46f, .18f), new Color(1f, .66f, .32f, 0f)],
        },
    };
}
