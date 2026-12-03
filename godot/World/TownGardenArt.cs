using System;
using Godot;

namespace AbyssalLegacy;

// Low sprays rather than isolated tall sprites. A clump has one species,
// with buds, stems and leaves sharing the same local direction.
internal static class TownGardenArt
{
    private static readonly Color[] Bloom = [new("fff4d1"), new("c4a0ed"), new("f79eae"), new("ffd171")];
    private static readonly Color Stem = new("426345"), Leaf = new("779853"), Tip = new("b6c970");
    internal static void PaintClump(Image canvas, Vector2I anchor, Random rng)
    {
        int kind = rng.Next(6) % 4;
        Color bloom = Bloom[kind];
        int count = rng.Next(3, 8);
        void Dot(int x, int y, Color c) => canvas.SetPixel(x + anchor.X, y + anchor.Y, c);
        for (int i = 0; i < count; i++)
        {
            int x = rng.Next(-12, 13), y = -5 + 2 * i + rng.Next(4);
            int lean = rng.Next(-2, 3), h = rng.Next(5, 10);
            for (int j = 0; j < 5; j++)
            {
                Dot(x - j, y - j, j < 4 ? Leaf : Tip);
                Dot(x + j, y - j - 1, j < 3 ? Stem : Leaf);
                Dot(x - j, y - j + 1, Stem);
            }
            for (int j = 0; j <= h; j++) Dot(x + lean * j / h, y - j, Stem);
            x += lean; y -= h;
            int r = rng.Next(2, 4);
            for (int b = -r; b <= r; b++)
                for (int a = -r; a <= r; a++)
                {
                    if (a * a + b * b > r * r + 1) continue;
                    Dot(x + a, y + b, b < 0 ? bloom.Lightened(.22f) : b >= r - 1 ? bloom.Darkened(.21f) : bloom);
                }
            if (kind == 1) { Dot(x, y - r - 2, bloom); Dot(x, y - r - 1, bloom); }
            else { Dot(x, y, new Color("e29830")); Dot(x, y + 1, new Color("ffbf4b")); }
        }
    }
}
