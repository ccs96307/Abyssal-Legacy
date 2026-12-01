using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private static Texture2D? _villageGlowTexture;
    private readonly List<(PointLight2D Light, float Energy)> _villageLights = [];
    private float _villageNightAmount;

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

        if (_villageGarden is { } garden)
            for (int y = garden.Position.Y; y < garden.End.Y; y += 2)
            for (int x = garden.Position.X; x < garden.End.X; x++)
                PlaceVillageSprite(Art + $"Outdoor/Crops/{(x % 2 == 0 ? "wheat_2" : "beans_2")}.png",
                    new Vector2I(x, y), "VillageGardenCrop", blocks: false);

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
        PlaceVillageSprite(path, cell, "VillageSign", blocks: true);
    }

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

    private Sprite2D? PlaceVillageSprite(string path, Vector2I cell, string nodeName, bool blocks)
    {
        var footprint = Vector2I.One;
        if (!CanPlaceVillageProp(cell, footprint)) return null;
        var texture = Load(path);
        if (texture is null) return null;
        var sprite = new Sprite2D
        {
            Name = nodeName,
            Texture = texture,
            Position = new Vector2((cell.X + .5f) * TileSize, (cell.Y + 1f) * TileSize),
            Offset = new Vector2(0, -texture.GetHeight() / 2f),
            Scale = Vector2.One * SunlitCamp.PixelScale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        DepthLayer.AddChild(sprite);
        _depthSprites.Add(sprite);
        if (blocks) _walkable[cell.X, cell.Y] = false;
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

    private static Texture2D VillageGlowTexture => _villageGlowTexture ??= new GradientTexture2D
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
