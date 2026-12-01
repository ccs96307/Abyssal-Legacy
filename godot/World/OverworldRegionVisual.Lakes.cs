using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    internal readonly record struct LakeBasin(Vector2 Center, Vector2 Radius, float Skew)
    {
        public float Coverage(Vector2 point)
        {
            Vector2 offset = (point - Center) / Radius;
            offset.X += offset.Y * Skew;
            float angle = offset.Angle();
            float rim = .98f + .061f * Mathf.Sin(angle * 3f + Center.X * .016f)
                + .035f * Mathf.Sin(angle * 5f - Center.Y * .019f)
                + .015f * Mathf.Sin(point.X * .047f + point.Y * .019f);
            return Mathf.Clamp((rim - offset.Length()) * 8f, 0, 1);
        }
    }

    private static readonly Vector2I[] LakePockets = [new(6, 5), new(23, 5), new(23, 14), new(6, 15)];
    private IReadOnlyList<LakeBasin> _lakeBasins = Array.Empty<LakeBasin>();

    internal static IReadOnlyList<LakeBasin> PlanLakeBasins(Vector2I coordinate, int seed,
        IReadOnlyList<Vector2> seaCenters, IReadOnlyList<TrailSegment> trail,
        SurfaceGeography? geography = null, SurfaceRivers? rivers = null)
    {
        var result = new List<LakeBasin>();
        using var rng = NewRandom(coordinate, "marsh", seed);
        Vector2 origin = (Vector2)coordinate * RegionPixelSize;
        foreach (var pocket in LakePockets)
        {
            var center = ((Vector2)pocket + new Vector2(.5f + rng.RandfRange(-1f, 1f), .5f + rng.RandfRange(-.65f, .65f))) * TileSize;
            bool mainLake = pocket == new Vector2I(23, 14);
            var radius = mainLake ? new Vector2(4.6f, 3.6f) : new Vector2(rng.RandfRange(2.55f, 3.65f), rng.RandfRange(1.65f, 2.45f));
            float slope = rng.RandfRange(-.43f, .43f);
            radius *= TileSize;
            var basin = new LakeBasin(center, radius, slope * TileSize / radius.X);
            var extent = new Vector2(radius.X * (1f + Mathf.Abs(basin.Skew)), radius.Y) * 1.10f;
            var footprint = new Rect2(center - extent, extent * 2f);
            // Check the full conservative ellipse bound, including the ocean's furthest
            // crest/feather (187 px), one tile of dry bank and a cell of collision margin.
            const float drySeaSetback = 251f;
            bool inland = true;
            if (geography is null)
            foreach (var seaCenter in seaCenters)
            {
                Vector2 separation = ((seaCenter - origin - center).Abs() - extent - RegionPixelSize * .5f).Max(Vector2.Zero);
                if (separation.LengthSquared() >= drySeaSetback * drySeaSetback) continue;
                inland = false;
                break;
            }
            if (geography is not null)
            {
                Rect2 reserve = footprint.Grow(72);
                for (float y = reserve.Position.Y; inland && y <= reserve.End.Y + 24; y += 24)
                for (float x = reserve.Position.X; inland && x <= reserve.End.X + 24; x += 24)
                {
                    var point = origin + new Vector2(Math.Min(x, reserve.End.X), Math.Min(y, reserve.End.Y));
                    inland = geography.OceanCoverage(point) < .01f && (rivers?.Sample(point).Coverage ?? 0) < .15f;
                }
            }
            if (!inland || !(new Rect2(Vector2.One * 24, RegionPixelSize - Vector2.One * 48)).Encloses(footprint)) continue;

            // Keep the lake out of the road ribbon without introducing a bridge or a discontinuity.
            bool obstructsRoad = false;
            var shoulder = basin with { Radius = basin.Radius + Vector2.One * 65f };
            foreach (var segment in trail)
            {
                if (shoulder.Coverage(segment.A) <= 0 && shoulder.Coverage(segment.B) <= 0
                    && shoulder.Coverage((segment.A + segment.B) * .5f) <= 0) continue;
                obstructsRoad = true;
                break;
            }
            if (!obstructsRoad) result.Add(basin);
        }
        return result;
    }

    private void AddMarshPools(int seed)
    {
        // Coupled worlds own one continent wide lake field. Do not layer the old
        // marsh pocket generator on top of it; legacy worlds retain the old basins.
        _lakeBasins = _geography?.IsCoupled == true
            ? Array.Empty<LakeBasin>()
            : PlanLakeBasins(_coordinate, seed, _seaCenters, _trail, _geography, _rivers);
        for (int y = 1; y < RegionSizeCells.Y - 1; y++)
        for (int x = 1; x < RegionSizeCells.X - 1; x++)
        {
            if (IsConnector(x, y)) continue;
            float coverage = LakeCoverage((new Vector2(x, y) + Vector2.One * .5f) * TileSize);
            if (coverage >= .5f) SetGround(x, y, "water");
            else if (coverage > .04f) SetGround(x, y, "damp");
        }
    }

    public float LakeCoverageAt(Vector2 worldPosition) => LakeCoverage(ToLocal(worldPosition));

    internal static float LakeCoverage(Vector2 local, IReadOnlyList<LakeBasin> basins)
    {
        float coverage = 0;
        foreach (var lake in basins) coverage = Math.Max(coverage, lake.Coverage(local));
        return coverage;
    }

    private float LakeCoverage(Vector2 local)
    {
        if (_geography?.IsCoupled == true)
            return _geography.LakeCoverage((Vector2)_coordinate * RegionPixelSize + local);
        return LakeCoverage(local, _lakeBasins);
    }

    private void DressFreshwaterBanks(int seed)
    {
        if (_lakeBasins.Count == 0) return;
        using var rng = NewRandom(seed ^ 0x4A710);
        var occupied = new HashSet<Vector2I>();
        foreach (var basin in _lakeBasins)
        {
            float rotation = rng.RandfRange(0, Mathf.Tau);
            for (int cluster = 0; cluster < 4; cluster++)
            {
                var direction = Vector2.FromAngle(rotation + cluster * Mathf.Tau / 4f + rng.RandfRange(-.30f, .30f));
                var shore = basin.Center + direction * (basin.Radius + Vector2.One * 16);
                var cell = (Vector2I)(shore / TileSize).Floor();
                if (!CanPlaceFeature(cell, Vector2I.One) || occupied.Contains(cell)) continue;
                float bankWater = LakeCoverage((cell + Vector2.One * .5f) * TileSize);
                if (bankWater >= .24f) continue;
                string asset = cluster == 2 ? "ridge_stones.png" : "marsh_reeds.png";
                PlaceNativeProp("Overworld/Regions/" + asset, cell, Vector2I.One, flip: cluster % 2 == 0);
                _depthSprites[^1].Scale *= rng.RandfRange(.63f, .83f);
                occupied.Add(cell);
            }
        }
    }

    private void AddLakeFish(int seed)
    {
        if (_kind != "marsh" && _geography?.IsCoupled != true) return;
        float clearance = 0;
        Vector2 center = default;
        for (int y = 1; y < RegionSizeCells.Y - 1; y++)
        for (int x = 1; x < RegionSizeCells.X - 1; x++)
        {
            if (_ground[x, y] != Ground.Water) continue;
            Vector2 local = new Vector2(x + .5f, y + .5f) * TileSize;
            float distance = LakeClearance(local);
            if (distance <= clearance) continue;
            clearance = distance;
            center = local;
        }
        if (clearance < 24f) return;

        var rng = NewRandom(seed ^ 0x3F841);
        float size = Mathf.Min(1f, clearance / 64f);
        var school = new LakeSchool { Name = "LakeSchool", ZIndex = -1 };
        float phase = rng.RandfRange(0, Mathf.Tau);
        foreach (var (kind, ratio, order) in new[] { ("small", .56f, 0), ("medium", .48f, 1), ("large", .38f, 2) })
        {
            string path = $"{RegionArt}lake_fish_{kind}.png";
            if (!ResourceLoader.Exists(path)) continue;
            var sprite = new Sprite2D
            {
                Name = "LakeFish_" + kind, Texture = Load(path),
                Scale = Vector2.One * SunlitCamp.PixelScale * size,
                Modulate = new Color(.54f, .74f, .68f, .68f),
                TextureFilter = TextureFilterEnum.Nearest,
            };
            school.AddFish(sprite, center, clearance * ratio, phase + order * Mathf.Tau / 3f);
        }
        if (school.GetChildCount() > 0) AddChild(school);
        else school.Free();
    }

    private float LakeClearance(Vector2 position)
    {
        const int spokes = 16;
        for (int radius = 8; radius <= 112; radius += 8)
        for (int angle = 0; angle < spokes; angle++)
        {
            Vector2 point = position + Vector2.FromAngle(angle * (Mathf.Tau / spokes)) * radius;
            if (LakeCoverage(point) < .5f) return radius - 8;
        }
        return 112;
    }

    private partial class LakeSchool : Node2D
    {
        private readonly System.Collections.Generic.List<(Sprite2D Sprite, Vector2 Center,
            float Radius, float Phase)> _fish = [];
        private float _time;

        public void AddFish(Sprite2D sprite, Vector2 center, float radius, float phase)
        {
            _fish.Add((sprite, center, radius, phase));
            AddChild(sprite);
        }

        public override void _Ready() => _Process(0);

        public override void _Process(double delta)
        {
            _time += (float)delta;
            foreach (var (sprite, center, radius, phase) in _fish)
            {
                float angle = _time * Mathf.Tau / 12f + phase + Mathf.Sin(_time * .8f + phase) * .12f;
                Vector2 radial = Vector2.FromAngle(angle);
                Vector2 direction = new Vector2(-radial.Y, radial.X * .76f);
                sprite.Position = (center + radial * new Vector2(radius, radius * .76f)).Round();
                // The source fish face left. Turn their silhouettes into the
                // direction of travel with a tiny independent tail beat.
                sprite.Rotation = direction.Angle() + Mathf.Pi + Mathf.Sin(_time * 8f + phase) * .09f;
            }
        }
    }
}
