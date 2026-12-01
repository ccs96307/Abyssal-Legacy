using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private void AddLakeFish(int seed)
    {
        if (_kind != "marsh") return;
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
            if (SampleTerrain(point).B < .8f) return radius - 8;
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
