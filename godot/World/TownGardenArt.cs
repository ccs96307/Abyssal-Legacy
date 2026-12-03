using System;
using Godot;

namespace AbyssalLegacy;

/// <summary>Rounded limestone coping, overlapping leaf rosettes and flowering drifts.</summary>
internal static class TownGardenArt
{
    private static readonly Color[] Petals = [new("ec6684"), new("a98eee"), new("f69c52"), new("7687df")];
    private static readonly Color[] Trim = [new("86654b"),new("bc9464"),new("ffdeb0"),new("ead194"),
        new("c8a366"),new("425437"),new("41653b")];
    private static readonly Color Light = new("ffdda1"), Leaf = new("74a653"), Deep = new("356542");
    public static void Paint(Image canvas, Rect2I box, bool[,] inside, int seed)
    {
        int w = box.Size.X, h = box.Size.Y;
        var edge = new int[w + 2, h + 2];
        for (int y = 1; y <= h; y++)
            for (int x = 1; x <= w; x++)
                if (inside[x - 1, y - 1]) edge[x, y] = 1 + Math.Min(edge[x - 1, y], edge[x, y - 1]);
        for (int y = h; y > 0; y--)
            for (int x = w; x > 0; x--)
            {
                int d = edge[x, y] = Math.Min(edge[x, y], 1 + Math.Min(edge[x + 1, y], edge[x, y + 1]));
                if (d == 0) continue;
                Color c = Trim[Math.Min(d - 1, 6)];
                if (d <= 5 && (x + y) % 17 == 0) c = c.Darkened(.18f);
                canvas.SetPixel(box.Position.X + x - 1, box.Position.Y + y - 1, c);
            }
        void Spot(int x, int y, int rx, int ry, Color c)
        {
            for (int j = -ry; j <= ry; j++)
                for (int i = -rx; i <= rx; i++)
                {
                    int a = x + i, b = y + j;
                    if ((uint)a >= w || (uint)b >= h || edge[a + 1, b + 1] < 5) continue;
                    if (i * i * ry * ry + j * j * rx * rx > rx * rx * ry * ry) continue;
                    canvas.SetPixel(box.Position.X + a, box.Position.Y + b, c);
                }
        }
        var rng = new Random(seed);
        Color principal = Petals[rng.Next(Petals.Length)];
        int row = 0;
        for (int y = 7; y < h - 4; y += 13, row++)
            for (int x = 6 + row % 2 * 5; x < w - 4; x += 11)
            {
                int a = x + rng.Next(-2, 3), b = y + rng.Next(-2, 3), d = edge[a + 1, b + 1];
                if (d < 5) continue;
                Spot(a, b + 2, 8, 10, Deep);
                Spot(a - 1, b, 7, 8, Leaf);
                Spot(a - 5, b - 3, 3, 4, new("a6c554"));
                Spot(a + 3, b + 2, 4, 5, new("598241"));
                Spot(a - 4, b + 3, 2, 3, Deep);
                // Leave a clipped green perimeter and occasional banks of
                // foliage. Bright petals should read in groups, not as noise.
                bool foliage = d < 12 || ((a + 2 * b) / 44 % 4 == 0 && d > 19);
                if (foliage)
                {
                    Spot(a, b - 3, 4, 4, new("8cb75d"));
                    Spot(a - 2, b - 4, 2, 2, new("b4cf79"));
                    continue;
                }
                Color petals = d > 23 && d < 31 ? Light : principal;
                Spot(a, b - 1, 5, 6, petals.Darkened(.36f));
                Spot(a - 1, b - 3, 4, 5, petals);
                Spot(a - 2, b - 5, 2, 2, petals.Lightened(.41f));
                Spot(a, b - 2, 1, 2, new("ffc654"));
                Spot(a + 4, b + 4, 2, 3, petals.Lightened(.35f));
            }
    }
}
