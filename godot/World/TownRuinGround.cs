using Godot;
using System;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

/// <summary>Small, transparent ground marks that make damaged street edges read as abandoned.</summary>
internal static class TownRuinGround
{
    private const int CellWidth = 32;
    private const int CellHeight = 22;

    internal static void Paint(Image canvas, ProceduralTownExperiment town, Vector2I origin, TownAftermath state)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(state);
        int width = town.Streets.Width, height = town.Streets.Height;
        var roads = town.Layout.RoadCells;

        var bytes = canvas.GetData();
        int stride = canvas.GetWidth();
        // Sample a smooth band along the front. Keep the blue of open water.
        bool horizontal = state.Side is AttackSide.East or AttackSide.West;
        int length = horizontal ? stride : canvas.GetHeight();
        int unit = horizontal ? CellWidth : CellHeight;
        var shades = new int[length];
        for (int i = 0; i < length; i++)
        {
            int n = i + (horizontal ? origin.X : origin.Y);
            int a = state.At(new(n / unit, n / unit)), b = state.At(new(n / unit + 1, n / unit + 1));
            shades[i] = Math.Max(0, (a + (b - a) * (n % unit) / unit - 15) * 9 / 10);
        }
        for (int i = 0; i < bytes.Length; i += 4)
        {
            int t = shades[horizontal ? i / 4 % stride : i / 4 / stride];
            int r = bytes[i], g = bytes[i + 1], b = bytes[i + 2];
            if (t == 0 || b > r + 24) continue;
            int v = (2 * r + 4 * g + b) / 10;
            bytes[i] = (byte)(r + (v + 20 - r) * t / 100);
            bytes[i + 1] = (byte)(g + (v + 6 - g) * t / 100);
            bytes[i + 2] = (byte)(b + (v + 5 - b) * t / 100);
        }
        canvas.SetData(stride, canvas.GetHeight(), false, Image.Format.Rgba8, bytes);
        for (int cy = 0; cy < height; cy++)
            for (int cx = 0; cx < width; cx++)
            {
                var cell = new Vector2I(cx, cy);
                if (town.Streets.TerrainCost[cy * width + cx] >= 20f) continue;
                int impact = state.At(cell);
                if (impact < 25) continue;

                // Damage marks sit toward the cell's perimeter. Road centers remain clear
                // enough to read as a continuous walking route.
                uint seed = Hash((uint)town.Streets.Seed ^ (uint)(cx * 0x45D9F3B) ^ (uint)(cy * 0x119DE1F3));
                int x0 = cx * CellWidth - origin.X;
                int y0 = cy * CellHeight - origin.Y;
                bool destroyed = impact >= 75;
                if (roads.Contains(cell) && destroyed && seed % 19 == 0)
                    Fracture(canvas, x0 + 16, y0 + 10, seed);
                int marks = roads.Contains(cell) && seed % 4 == 0 ? (destroyed ? 3 : 1) : 0;
                for (int mark = 0; mark < marks; mark++)
                {
                    seed = Hash(seed + (uint)mark + 1);
                    int side = (int)(seed & 3);
                    int along = 3 + (int)((seed >> 8) % 25);
                    int depth = 2 + (int)((seed >> 16) % (destroyed ? 8u : 5u));
                    int px = side switch { 0 => 1 + depth, 1 => 30 - depth, _ => along };
                    int py = side switch { 2 => 1 + depth, 3 => 20 - depth, _ => 1 + along * 18 / 32 };

                    if (destroyed && (seed & 7) < 5)
                        Rubble(canvas, x0 + px, y0 + py, (int)((seed >> 20) % 3), seed);
                    else
                        Crack(canvas, x0 + px, y0 + py, seed, destroyed ? .72f : .44f);
                }

                // Muted olive tufts reclaim the outer seam beside a damaged block;
                // they never grow in water, and are kept away from the middle of roads.
                if (!roads.Contains(cell) && (seed & 3) == 0)
                    Tuft(canvas, x0 + 2 + (int)((seed >> 12) % 7), y0 + 2 + (int)((seed >> 19) % 16), seed);
            }
    }

    private static void Fracture(Image canvas, int x, int y, uint seed)
    {
        var rng = new Random(unchecked((int)seed));
        int radius = rng.Next(10, 19);
        for (int i = 0; i < 6; i++)
        {
            int dx = rng.Next(-radius, radius), dy = rng.Next(-5, 5);
            Crack(canvas, x + dx, y + dy, Hash(seed + (uint)i), .86f);
        }
        var dark = new Color("51454b"); var earth = new Color("856950");
        var edge = new Color("caba98"); var grey = new Color("a69687");
        for (int j = -6; j <= 6; j++)
        {
            int run = radius - Math.Abs(j) + rng.Next(-2, 3);
            for (int i = -run; i <= run; i++)
                Blend(canvas, x + i, y + j, j == 6 ? edge : j < 0 || i >= run - 3 ? dark : earth);
        }
        for (int i = 0; i < 7; i++)
        {
            int dx = x + rng.Next(-radius, radius), dy = y + rng.Next(-10, 9);
            int w = rng.Next(3, 9);
            for (int j = 0; j < 5; j++) for (int k = 0; k < w; k++)
                Blend(canvas, dx + k + j / 2, dy + j, j == 0 ? edge : j == 4 || k == w - 1 ? dark : grey);
            if (i % 2 == 0) Tuft(canvas, dx - 2, dy + 2, seed);
        }
    }

    private static void Crack(Image image, int x, int y, uint seed, float alpha)
    {
        int length = 8 + (int)((seed >> 4) % 5);
        int dx = (seed & 1) == 0 ? 1 : -1;
        int dy = (seed & 2) == 0 ? 1 : 0;
        var ink = new Color(.19f, .20f, .16f, alpha);
        var edge = new Color(.61f, .55f, .40f, alpha * .45f);
        for (int i = 0; i < length; i++)
        {
            int px = x + dx * i, py = y + dy * i + (i > length / 2 ? (int)((seed >> (i & 15)) & 1) : 0);
            Blend(image, px, py, ink);
            if (i % 3 == 0) Blend(image, px + 1, py, edge);
        }
    }

    private static void Rubble(Image image, int x, int y, int size, uint seed)
    {
        Color stone = ((seed >> 6) & 1) == 0
            ? new Color(.49f, .44f, .35f, .82f)
            : new Color(.34f, .35f, .29f, .86f);
        for (int ox = 0; ox <= size; ox++)
            for (int oy = 0; oy <= size; oy++)
                if (ox == 0 || oy == size || ((seed >> (ox + oy + 10)) & 1) == 0)
                    Blend(image, x + ox, y + oy, stone);
        Blend(image, x, y - 1, new Color(.76f, .66f, .48f, .36f));
    }

    private static void Tuft(Image image, int x, int y, uint seed)
    {
        var dark = new Color(.25f, .32f, .20f, .78f);
        var light = new Color(.44f, .48f, .27f, .66f);
        Blend(image, x, y, dark);
        Blend(image, x - 1, y - 1, light);
        Blend(image, x + 1, y - 2, (seed & 1) == 0 ? light : dark);
        Blend(image, x + 2, y, dark);
    }

    private static void Blend(Image image, int x, int y, Color over)
    {
        if ((uint)x >= image.GetWidth() || (uint)y >= image.GetHeight()) return;
        Color under = image.GetPixel(x, y);
        float a = over.A;
        image.SetPixel(x, y, new Color(
            under.R + (over.R - under.R) * a,
            under.G + (over.G - under.G) * a,
            under.B + (over.B - under.B) * a,
            under.A));
    }

    private static uint Hash(uint x)
    {
        x ^= x >> 16; x *= 0x7FEB352Du;
        x ^= x >> 15; x *= 0x846CA68Bu;
        return x ^ (x >> 16);
    }
}
