using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

/// <summary>Original open meadow for the creative settlement map.</summary>
public static partial class CreativeTownTerrain
{
    public const int CellSize = 32;
    public static readonly Vector2I MapSize = new(160, 112);
    private const string Art = "res://Assets/Art/SunlitCamp/Native27/";
    private static readonly Rect2 WorldRect = new(0, 0, MapSize.X * CellSize, MapSize.Y * CellSize);

    /// <summary>Returns whether a map cell belongs to the distant stream or eastern pond.</summary>
    public static bool IsWater(Vector2I cell)
    {
        if (cell.X < 0 || cell.Y < 0 || cell.X >= MapSize.X || cell.Y >= MapSize.Y) return false;
        float x = cell.X + .5f;
        float y = cell.Y + .5f;
        float riverY = RiverY(x);
        float riverHalfWidth = 3.1f + 0.55f * MathF.Sin(x * .11f + .8f);
        bool river = MathF.Abs(y - riverY) <= riverHalfWidth;
        float pondX = 145.5f;
        float pondY = 23.5f;
        float pondRadiusX = 9.3f;
        float pondRadiusY = 7.1f;
        float px = (x - pondX) / pondRadiusX;
        float py = (y - pondY) / pondRadiusY;
        return river || px * px + py * py <= 1f;
    }

    /// <summary>Builds non-colliding ground and dressing at world origin (0, 0).</summary>
    public static Node2D Build()
    {
        var root = new Node2D { Name = "CreativeTownTerrain", Position = Vector2.Zero, YSortEnabled = true };
        root.AddChild(new MeadowGround { Name = "MeadowGround", ZIndex = -20 });
        AddEdgeTrees(root);
        AddWildflowerMargins(root);
        return root;
    }

    private static float RiverY(float x) => 18f + 6.5f * MathF.Sin(x * .043f + .4f) + 3.4f * MathF.Sin(x * .107f + 1.2f);

    private static void AddEdgeTrees(Node2D root)
    {
        string[] trees = ["Tree_82.png", "Tree_116.png", "Tree_118.png", "Tree_132.png"];
        for (int i = 0; i < 35; i++)
        {
            float y = 130 + i * 96;
            PlaceTree(root, trees[i % trees.Length], 95 + (i % 3) * 18, y, .93f + (i % 4) * .07f, i % 2 == 0);
            PlaceTree(root, trees[(i + 2) % trees.Length], WorldRect.Size.X - 112 - (i % 3) * 18, y + 32, .91f + ((i + 1) % 4) * .08f, i % 3 == 0);
        }

        // A loose tree line frames the southern edge while leaving the meadow itself open.
        for (int i = 0; i < 47; i++)
        {
            float x = 90 + i * 108;
            float y = WorldRect.Size.Y - 94 - (i % 4) * 17;
            PlaceTree(root, trees[(i * 3) % trees.Length], x, y, .88f + (i % 5) * .06f, i % 2 == 0);
        }
    }

    private static void PlaceTree(Node2D root, string file, float x, float y, float scale, bool flip)
    {
        var texture = GD.Load<Texture2D>(Art + "Variants/" + file);
        root.AddChild(new Sprite2D
        {
            Name = "BoundaryTree",
            Texture = texture,
            Position = new Vector2(x, y),
            Offset = new Vector2(0, -texture.GetHeight() * .43f),
            Scale = Vector2.One * scale,
            FlipH = flip,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        });
    }

    private static void AddWildflowerMargins(Node2D root)
    {
        string[] flowers = ["Flowers_27.png", "Flowers_34.png", "Flowers_38.png", "Flowers_46.png"];
        var random = new Random(0xA81D);
        for (int i = 0; i < 190; i++)
        {
            // Concentrate non-colliding color around the boundary, water banks and corners.
            float x;
            float y;
            if (i < 70)
            {
                x = random.Next(110, (int)WorldRect.Size.X - 110);
                y = WorldRect.Size.Y - random.Next(45, 155);
            }
            else if (i < 120)
            {
                x = random.Next(45, (int)WorldRect.Size.X - 45);
                y = RiverY(x / CellSize) * CellSize + (random.Next(0, 2) == 0 ? -1 : 1) * random.Next(145, 250);
            }
            else
            {
                bool left = i % 2 == 0;
                x = left ? random.Next(50, 240) : random.Next((int)WorldRect.Size.X - 240, (int)WorldRect.Size.X - 50);
                y = random.Next(180, (int)WorldRect.Size.Y - 180);
            }

            var sprite = new Sprite2D
            {
                Name = "MeadowFlowers",
                Texture = GD.Load<Texture2D>(Art + "Variants/" + flowers[i % flowers.Length]),
                Position = new Vector2(x, y),
                Scale = Vector2.One * (1.15f + (float)random.NextDouble() * .8f),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ZIndex = -1,
            };
            root.AddChild(sprite);
        }
    }

    private partial class MeadowGround : Node2D
    {
        private static readonly Color[] Greens =
        [
            new("#729b50"), new("#779f53"), new("#7ca455"), new("#769d4f"),
            new("#81a85a"), new("#72984d"), new("#7ba253"),
        ];
        private readonly List<(Vector2 Position, Color Color, float Size)> _grass = [];

        public override void _Ready()
        {
            var random = new Random(0x35A91);
            for (int i = 0; i < 3150; i++)
            {
                var position = new Vector2(random.Next(0, (int)WorldRect.Size.X), random.Next(0, (int)WorldRect.Size.Y));
                if (IsWater(new Vector2I((int)(position.X / CellSize), (int)(position.Y / CellSize)))) continue;
                // Keep the central building lawn visually quiet and uninterrupted.
                if (position.X is > 1830 and < 3290 && position.Y is > 1180 and < 2400 && i % 5 != 0) continue;
                var tint = i % 3 == 0 ? new Color("#a1bd68") : i % 3 == 1 ? new Color("#5f8848") : new Color("#c1c976");
                tint.A = i % 3 == 0 ? .32f : .25f;
                _grass.Add((position, tint, 2 + random.Next(0, 3)));
            }
        }

        public override void _Draw()
        {
            DrawRect(WorldRect, new Color("#789f52"));

            // Gentle large-scale meadow variation avoids a flat fill without marking build sites.
            for (int y = 0; y < MapSize.Y; y++)
            for (int x = 0; x < MapSize.X; x++)
            {
                int hash = (x * 73 + y * 151 + x * y * 7) & 1023;
                if (hash % 7 != 0) continue;
                var color = Greens[hash % Greens.Length] with { A = .15f };
                DrawRect(new Rect2(x * CellSize, y * CellSize, CellSize, CellSize), color);
            }

            foreach (var fleck in _grass)
                DrawRect(new Rect2(fleck.Position, new Vector2(fleck.Size, fleck.Size)), fleck.Color);

            DrawWater();
            DrawBoundary();
        }

        private void DrawWater()
        {
            // Draw river as a continuous tapered polygon to avoid cell-shaped banks.
            var upper = new Vector2[MapSize.X + 1];
            var lower = new Vector2[MapSize.X + 1];
            for (int i = 0; i <= MapSize.X; i++)
            {
                float x = i;
                float center = RiverY(x) * CellSize;
                float half = (3.1f + .55f * MathF.Sin(x * .11f + .8f)) * CellSize;
                upper[i] = new Vector2(x * CellSize, center - half - 7);
                lower[MapSize.X - i] = new Vector2(x * CellSize, center + half + 7);
            }
            var bank = new Vector2[upper.Length + lower.Length];
            upper.CopyTo(bank, 0);
            lower.CopyTo(bank, upper.Length);
            DrawColoredPolygon(bank, new Color("#c2b66e"));

            var waterUpper = new Vector2[MapSize.X + 1];
            var waterLower = new Vector2[MapSize.X + 1];
            for (int i = 0; i <= MapSize.X; i++)
            {
                float x = i;
                float center = RiverY(x) * CellSize;
                float half = (3.1f + .55f * MathF.Sin(x * .11f + .8f)) * CellSize;
                waterUpper[i] = new Vector2(x * CellSize, center - half);
                waterLower[MapSize.X - i] = new Vector2(x * CellSize, center + half);
            }
            var river = new Vector2[waterUpper.Length + waterLower.Length];
            waterUpper.CopyTo(river, 0);
            waterLower.CopyTo(river, waterUpper.Length);
            DrawColoredPolygon(river, new Color("#529eaa"));

            Vector2 pondCenter = new(145.5f * CellSize, 23.5f * CellSize);
            DrawEllipse(pondCenter, 9.8f * CellSize, 7.6f * CellSize, new Color("#c2b66e"));
            DrawEllipse(pondCenter, 9.3f * CellSize, 7.1f * CellSize, new Color("#529eaa"));
            DrawEllipse(pondCenter + new Vector2(-22, -24), 7.5f * CellSize, 5.4f * CellSize, new Color("#68b4b5"));

            for (int i = 0; i < 52; i++)
            {
                float x = 86 + i * 98;
                float y = RiverY(x / CellSize) * CellSize + (i % 2 == 0 ? -34 : 30);
                DrawRect(new Rect2(x, y, 20 + i % 5 * 5, 2), new Color(1f, .95f, .72f, .35f));
            }
        }

        private void DrawEllipse(Vector2 center, float radiusX, float radiusY, Color color)
        {
            const int segments = 48;
            var points = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.Tau * i / segments;
                points[i] = center + new Vector2(Mathf.Cos(angle) * radiusX, Mathf.Sin(angle) * radiusY);
            }
            DrawColoredPolygon(points, color);
        }

        private void DrawBoundary()
        {
            var edge = new Color("#526f45");
            DrawRect(new Rect2(0, 0, WorldRect.Size.X, 18), edge);
            DrawRect(new Rect2(0, WorldRect.Size.Y - 18, WorldRect.Size.X, 18), edge);
            DrawRect(new Rect2(0, 0, 18, WorldRect.Size.Y), edge);
            DrawRect(new Rect2(WorldRect.Size.X - 18, 0, 18, WorldRect.Size.Y), edge);
            var inner = new Color("#94aa5c");
            DrawRect(new Rect2(0, 18, WorldRect.Size.X, 5), inner);
            DrawRect(new Rect2(0, WorldRect.Size.Y - 23, WorldRect.Size.X, 5), inner);
        }
    }
}
