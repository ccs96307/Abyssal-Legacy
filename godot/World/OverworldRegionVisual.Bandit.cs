using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private const string BanditNative = "res://Assets/Art/SunlitCamp/Native27/Variants/";
    private static SpriteFrames? _banditFireFrames;
    private readonly HashSet<Vector2I> _banditPropCells = [];
    private readonly List<Rect2> _banditFootings = [];
    private StaticBody2D? _banditWalls;

    private Rect2I _stockade;
    private int GateLeft => _stockade.Position.X + (_stockade.Size.X - 3) / 2;
    private readonly List<Vector2> _banditSpawnPoints = [];

    private void DressBanditCamp(int seed)
    {
        int tier = Math.Clamp(_banditTier, 1, 3);
        _stockade = FindStockadeLot(tier);
        if (!_stockade.HasArea()) return;

        var rng = NewRandom(unchecked(seed ^ (0x4BAD + tier * 0x1357)));
        AddCampPerimeter();
        var gate = BanditGateCenter();
        _trail.Add(new TrailSegment(gate - new Vector2(0, 48), gate + new Vector2(0, 36)));
        Vector2I at = _stockade.Position;
        Vector2I end = _stockade.End;
        PlaceTent(at + new Vector2I(2, 2), 3, 3, 1f, rng.RandiRange(0, 1) != 0);
        if (tier >= 2) PlaceTent(new Vector2I(end.X - 5, at.Y + 2), 3, 3, .92f, rng.RandiRange(0, 1) != 0);
        if (tier >= 3 && _stockade.Size.Y >= 12)
            PlaceTent(new Vector2I(at.X + 2, end.Y - 6), 3, 3, .86f, rng.RandiRange(0, 1) != 0);
        PlaceBanditFire(new Vector2I(GateLeft - 3, end.Y - 4), rng.RandiRange(0, 7));
        PlaceSupplies(new Vector2I(end.X - 4, at.Y + (tier >= 2 ? 6 : 3)), new Vector2I(2, 2), .85f);
        if (tier >= 3)
            PlaceLookout(new Vector2I(end.X - 5, end.Y - 5), new Vector2I(3, 3));

        var candidates = new List<Vector2I>();
        for (int y = at.Y + 2; y < end.Y - 2; y++)
        for (int x = at.X + 2; x < end.X - 2; x++)
        {
            var cell = new Vector2I(x, y);
            if (_banditPropCells.Contains(cell)) continue;
            var point = (cell + Vector2.One * .5f) * TileSize;
            if (_walkable[x, y] && !_banditFootings.Any(rect => rect.Grow(12f).HasPoint(point)))
                candidates.Add(cell);
        }
        foreach (var cell in candidates.OrderBy(_ => rng.Randi()))
        {
            var point = (cell + Vector2.One * .5f) * TileSize;
            if (_banditSpawnPoints.Any(other => other.DistanceSquaredTo(point) < 48f * 48f)) continue;
            _banditSpawnPoints.Add(point);
        }
        foreach (var cell in candidates)
        {
            var point = (cell + Vector2.One * .5f) * TileSize;
            if (!_banditSpawnPoints.Contains(point)) _banditSpawnPoints.Add(point);
        }
    }

    private Rect2I FindStockadeLot(int tier)
    {
        Vector2I[] sizes = tier switch
        {
            1 => [new(14, 10), new(12, 9), new(10, 8)],
            2 => [new(18, 13), new(15, 11), new(12, 9), new(10, 8)],
            _ => [new(22, 15), new(19, 13), new(16, 11), new(13, 9), new(10, 8)],
        };
        foreach (var size in sizes)
        {
            var best = new Rect2I();
            float nearest = float.PositiveInfinity;
            for (int y = 2; y < RegionSizeCells.Y - size.Y - 1; y++)
            for (int x = 2; x < RegionSizeCells.X - size.X - 1; x++)
            {
                var origin = new Vector2I(x, y);
                var footprint = new Rect2I(origin, size);
                float distance = footprint.GetCenter().DistanceSquaredTo(new Vector2I(15, 10));
                if (distance >= nearest) continue;
                bool dry = true;
                for (int cy = y; cy <= y + size.Y && dry; cy++)
                for (int cx = x; cx < x + size.X && dry; cx++)
                    dry = _walkable[cx, cy] && !_bridge[cx, cy] && _ground[cx, cy] is not (Ground.Water or Ground.Ocean);
                if (!dry) continue;
                nearest = distance;
                best = footprint;
            }
            if (best.HasArea()) return best;
        }
        return default;
    }

    public Rect2 BanditStockadeBounds() =>
        new((Vector2)_stockade.Position * TileSize, (Vector2)_stockade.Size * TileSize);

    public Vector2 BanditGateCenter() => _stockade.HasArea()
        ? new((GateLeft + 1.5f) * TileSize, (_stockade.End.Y - .5f) * TileSize) : Vector2.Zero;

    /// <summary>Returns a deterministic, collision-free local spawn point inside the stockade.</summary>
    internal Vector2 BanditSpawnPosition(int slot)
    {
        if (_banditSpawnPoints.Count > 0) return _banditSpawnPoints[slot % _banditSpawnPoints.Count];
        return RegionPixelSize * .5f;
    }

    internal Vector2? BanditGateWaypoint(Vector2 enemyLocal, Vector2 playerLocal)
    {
        if (!_stockade.HasArea()) return null;
        var bounds = new Rect2((Vector2)_stockade.Position * TileSize, (Vector2)_stockade.Size * TileSize);
        bool inside = bounds.HasPoint(enemyLocal);
        if (inside == bounds.HasPoint(playerLocal)) return null;
        return new Vector2((GateLeft + 1.5f) * TileSize,
            (_stockade.End.Y + (inside ? .68f : -1.7f)) * TileSize);
    }

    private void PlaceTent(Vector2I cell, int width, int height, float scale, bool flip)
    {
        string art = ResolveBanditArt("bandit_canvas", "res://Assets/Art/Overworld/Regions/bandit_tent.png");
        foreach (Vector2I offset in new[] { Vector2I.Zero, Vector2I.Down, Vector2I.Left, Vector2I.Up, new Vector2I(0, 2) })
            if (AddBanditProp(art, cell + offset, new Vector2I(width, height), SunlitCamp.PixelScale * scale, "BanditTent", flip) is not null)
                return;
    }

    private void AddCampPerimeter()
    {
        Vector2I at = _stockade.Position, end = _stockade.End;
        for (int x = at.X; x < end.X; x++)
        {
            _walkable[x, at.Y] = false;
            if (x < GateLeft || x >= GateLeft + 3) _walkable[x, end.Y - 1] = false;
        }
        for (int y = at.Y; y < end.Y; y++)
        {
            _walkable[at.X, y] = false;
            _walkable[end.X - 1, y] = false;
        }

        var panel = Load(RegionArt + "bandit_palisade.png");
        var stake = Load(RegionArt + "bandit_side_stakes.png");
        DrawFenceRun(at.X, end.X, at.Y);
        DrawFenceRun(at.X, GateLeft, end.Y - 1);
        DrawFenceRun(GateLeft + 3, end.X, end.Y - 1);
        for (int y = at.Y + 1; y < end.Y - 1; y++)
        {
            PlaceUprightStake(at.X);
            PlaceUprightStake(end.X - 1);
            void PlaceUprightStake(int x) => AddFenceSprite(stake, "BanditSideStake",
                new Vector2((x + .5f) * TileSize, (y + .72f) * TileSize), SunlitCamp.PixelScale);
        }

        void DrawFenceRun(int begin, int limit, int y)
        {
            int count = Mathf.CeilToInt((limit - begin) / 4f);
            float frontage = (limit - begin) * TileSize / count;
            for (int i = 0; i < count; i++)
            {
                var foot = new Vector2(begin * TileSize + frontage * (i + .5f), (y + .82f) * TileSize);
                AddFenceSprite(panel, "BanditPalisade", foot, SunlitCamp.PixelScale, frontage + 2f);
            }
        }
    }

    private void AddFenceSprite(Texture2D texture, string name, Vector2 foot, float heightScale, float? width = null)
    {
        float horizontal = width.HasValue ? width.Value / texture.GetWidth() : heightScale;
        var sprite = new Sprite2D
        {
            Name = name, Texture = texture, Position = foot,
            Offset = Vector2.Up * texture.GetHeight() * .5f,
            Scale = new Vector2(horizontal, heightScale),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        DepthLayer.AddChild(sprite);
        _depthSprites.Add(sprite);
    }

    private void PlaceSupplies(Vector2I cell, Vector2I footprint, float scale)
    {
        string path = ResolveBanditArt("bandit_supplies", BanditNative + "Crates_54.png");
        foreach (Vector2I offset in new[] { Vector2I.Zero, new Vector2I(2, 0), new Vector2I(-2, 0), Vector2I.Down })
            if (AddBanditProp(path, cell + offset, footprint, SunlitCamp.PixelScale * scale, "BanditSupplies") is not null)
                return;
    }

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
            if (!_stockade.Grow(-1).HasPoint(cell) || !_walkable[x, y] || _banditPropCells.Contains(cell)
                || (x >= GateLeft && x < GateLeft + 3 && y >= _stockade.End.Y - 5)) return false;
        }
        return true;
    }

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
