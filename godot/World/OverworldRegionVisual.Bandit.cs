using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private const string BanditNative = "res://Assets/Art/SunlitCamp/Native27/Variants/";
    private static SpriteFrames? _banditFireFrames;
    private readonly HashSet<Vector2I> _banditPropCells = [];
    private readonly List<Rect2> _banditFootings = [];
    private StaticBody2D? _banditWalls;

    /// <summary>Builds a seeded camp dressing around the guaranteed clear encounter pad.</summary>
    private void DressBanditCamp(int seed)
    {
        int tier = Math.Clamp(_banditTier, 1, 3);
        var rng = NewRandom(unchecked(seed ^ (0x4BAD + tier * 0x1357)));

        // The main red tent remains at the camp's west quarter. Larger camps
        // add tents outward so the encounter pad and four trail approaches stay open.
        PlaceTent(tier == 1 ? new Vector2I(5, 5) : new Vector2I(3, 3), 4, 4, 1f, rng.RandiRange(0, 1) != 0);
        if (tier >= 2) PlaceTent(new Vector2I(23, 3), 4, 4, .92f, rng.RandiRange(0, 1) != 0);
        if (tier >= 3) PlaceTent(new Vector2I(3, 13), 4, 4, .86f, rng.RandiRange(0, 1) != 0);

        PlaceBanditFire(new Vector2I(8, 14), rng.RandiRange(0, 7));
        PlaceSupplies(new Vector2I(12, 14), new Vector2I(2, 2), .92f);
        AddPalisade(new Vector2I(8, tier == 1 ? 3 : 1));
        AddPalisade(new Vector2I(18, tier == 1 ? 3 : 1));
        AddPalisade(new Vector2I(8, 17));
        AddPalisade(new Vector2I(18, tier == 1 ? 15 : 17));
        if (tier >= 2)
        {
            AddSideStakes(new Vector2I(1, 13));
            AddSideStakes(new Vector2I(27, 13));
        }
        if (tier >= 3)
        {
            AddSideStakes(new Vector2I(1, 3));
            AddSideStakes(new Vector2I(27, 3));
        }

        if (tier >= 2)
        {
            PlaceCanvas(new Vector2I(7, 6), new Vector2I(3, 3), .76f, rng.RandiRange(0, 1) != 0);
            PlaceSupplies(new Vector2I(23, 6), new Vector2I(3, 2), .82f);
            PlaceBarricade(new Vector2I(8, 3), new Vector2I(4, 2));
        }
        if (tier >= 3)
        {
            PlaceSupplies(new Vector2I(23, 11), new Vector2I(3, 2), .88f);
            PlaceBarricade(new Vector2I(18, 3), new Vector2I(4, 2));
            PlaceLookout(new Vector2I(23, 13), new Vector2I(3, 4));
        }
    }

    private void PlaceTent(Vector2I cell, int width, int height, float scale, bool flip)
    {
        string art = ResolveBanditArt("bandit_canvas", "res://Assets/Art/Overworld/Regions/bandit_tent.png");
        foreach (Vector2I offset in new[] { Vector2I.Zero, Vector2I.Down, Vector2I.Left, Vector2I.Up, new Vector2I(0, 2) })
            if (AddBanditProp(art, cell + offset, new Vector2I(width, height), SunlitCamp.PixelScale * scale, "BanditTent", flip) is not null)
                return;
    }

    private void AddPalisade(Vector2I cell)
    {
        string path = ResolveBanditArt("bandit_palisade", BanditNative + "Fence_100.png");
        AddBanditProp(path, cell, new Vector2I(4, 2), SunlitCamp.PixelScale, "BanditPalisade");
    }

    private void AddSideStakes(Vector2I cell)
    {
        string path = ResolveBanditArt("bandit_side_stakes", BanditNative + "Fence_100.png");
        for (int i = 0; i < 3; i++)
            AddBanditProp(path, cell + new Vector2I(i % 2, i), Vector2I.One, SunlitCamp.PixelScale, "BanditStakes");
    }

    private void PlaceSupplies(Vector2I cell, Vector2I footprint, float scale)
    {
        string path = ResolveBanditArt("bandit_supplies", BanditNative + "Crates_54.png");
        foreach (Vector2I offset in new[] { Vector2I.Zero, new Vector2I(2, 0), new Vector2I(-2, 0), Vector2I.Down })
            if (AddBanditProp(path, cell + offset, footprint, SunlitCamp.PixelScale * scale, "BanditSupplies") is not null)
                return;
    }

    private void PlaceCanvas(Vector2I cell, Vector2I footprint, float scale, bool flip)
    {
        string path = ResolveBanditArt("bandit_canvas", BanditNative + "Tent_122.png");
        float actualScale = path.EndsWith("Tent_122.png", StringComparison.Ordinal)
            ? SunlitCamp.PixelScale * Math.Min(scale, .48f) : SunlitCamp.PixelScale * scale;
        AddBanditProp(path, cell, footprint, actualScale, "BanditCanvas", flip);
    }

    private void PlaceBarricade(Vector2I cell, Vector2I footprint) =>
        AddBanditProp("res://Assets/Art/Overworld/Regions/bandit_barricade.png",
            cell, footprint, 1f, "BanditBarricade");

    private void PlaceLookout(Vector2I cell, Vector2I footprint)
    {
        string path = ResolveBanditArt("bandit_watchtower", "res://Assets/Art/Overworld/Regions/bandit_barricade.png");
        foreach (Vector2I offset in new[] { Vector2I.Zero, Vector2I.Down, Vector2I.Up, Vector2I.Left, Vector2I.Right })
            if (AddBanditProp(path, cell + offset, footprint, SunlitCamp.PixelScale, "BanditLookout") is not null) return;
    }

    private void PlaceBanditFire(Vector2I cell, int startFrame)
    {
        Sprite2D? fixture = null;
        foreach (Vector2I offset in new[] { Vector2I.Zero, new Vector2I(-2, 0), new Vector2I(0, -2), Vector2I.Down })
        {
            fixture = AddBanditProp(BanditNative + "Firepit_44.png", cell + offset, new Vector2I(2, 2),
                SunlitCamp.PixelScale, "BanditFirepit");
            if (fixture is not null) break;
        }
        if (fixture is null) return;

        var flame = new AnimatedSprite2D
        {
            Name = "BanditFlame",
            SpriteFrames = BanditFireFrames,
            Animation = "burn",
            Position = new Vector2(0, -5f),
            Offset = new Vector2(0, -10.5f),
            ZIndex = 1,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        fixture.AddChild(flame);
        flame.Play("burn");
        flame.SetFrameAndProgress(startFrame, 0f);
    }

    private Sprite2D? AddBanditProp(string path, Vector2I cell, Vector2I footprint, float scale,
        string nodeName, bool flip = false, bool centered = false)
    {
        if (!CanPlaceBanditProp(cell, footprint)) return null;
        var texture = Load(path);
        if (texture is null) return null;

        Vector2 anchor = centered
            ? new Vector2((cell.X + footprint.X * .5f) * TileSize, (cell.Y + footprint.Y * .5f) * TileSize)
            : new Vector2((cell.X + footprint.X * .5f) * TileSize, (cell.Y + footprint.Y) * TileSize);
        var sprite = new Sprite2D
        {
            Name = nodeName,
            Texture = texture,
            Position = anchor,
            Centered = true,
            Offset = centered ? Vector2.Zero : new Vector2(0, -texture.GetHeight() / 2f),
            Scale = Vector2.One * scale,
            FlipH = flip,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        DepthLayer.AddChild(sprite);
        _depthSprites.Add(sprite);

        for (int y = cell.Y; y < cell.Y + footprint.Y; y++)
        for (int x = cell.X; x < cell.X + footprint.X; x++)
            _banditPropCells.Add(new Vector2I(x, y));
        AddBanditFooting(sprite, nodeName);
        return sprite;
    }

    private void AddBanditFooting(Sprite2D sprite, string name)
    {
        var texture = sprite.Texture!;
        float width = texture.GetWidth() * sprite.Scale.X;
        float height = texture.GetHeight() * sprite.Scale.Y;
        float depth = name switch
        {
            "BanditPalisade" or "BanditStakes" or "BanditBarricade" => 11,
            "BanditTent" or "BanditCanvas" => height * .29f,
            "BanditLookout" => 22,
            _ => Mathf.Clamp(height * .34f, 9, 21),
        };
        Vector2 size = new(width * .82f, depth);
        Vector2 center = sprite.Position - new Vector2(0, depth * .55f);
        _banditFootings.Add(new Rect2(center - size * .5f, size));
        if (_banditWalls is null)
        {
            _banditWalls = new StaticBody2D { Name = "CampPropFootings", CollisionLayer = 1, CollisionMask = 0 };
            AddChild(_banditWalls);
        }
        _banditWalls.AddChild(new CollisionShape2D { Position = center,
            Shape = new RectangleShape2D { Size = size } });
    }

    private bool CanPlaceBanditProp(Vector2I anchor, Vector2I footprint)
    {
        for (int y = anchor.Y; y < anchor.Y + footprint.Y; y++)
        for (int x = anchor.X; x < anchor.X + footprint.X; x++)
        {
            var cell = new Vector2I(x, y);
            if (!InBounds(cell) || !_walkable[x, y] || IsConnector(x, y) || IsBanditSpawnPad(cell)
                || _banditPropCells.Contains(cell)) return false;
        }
        return true;
    }

    private static bool IsBanditSpawnPad(Vector2I cell) =>
        cell.X is >= 10 and <= 22 && cell.Y is >= 6 and <= 12;

    private string ResolveBanditArt(string name, string fallback)
    {
        string path = RegionArt + name + ".png";
        return ResourceLoader.Exists(path) && Load(path) is not null ? path : fallback;
    }

    private static SpriteFrames BanditFireFrames => _banditFireFrames ??= LoadBanditFireFrames();

    private static SpriteFrames LoadBanditFireFrames()
    {
        var sheet = GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Firepit/flame_cels.png");
        var frames = new SpriteFrames();
        frames.AddAnimation("burn");
        frames.SetAnimationSpeed("burn", 7f);
        frames.SetAnimationLoopMode("burn", SpriteFrames.LoopMode.Linear);
        int frameWidth = sheet.GetWidth() / 8;
        for (int frame = 0; frame < 8; frame++)
        {
            frames.AddFrame("burn", new AtlasTexture
            {
                Atlas = sheet,
                Region = new Rect2(frame * frameWidth, 0, frameWidth, sheet.GetHeight()),
                FilterClip = true,
            });
        }
        return frames;
    }
}
