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
        if (rng.Next(4) == 0)
        {
            RoseBriar(canvas, anchor, rng);
            return;
        }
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

    // Small flowering mounds stay inside the same verified patch of grass as
    // the loose blossoms. Stagger shaded lobes instead of outlining a plot.
    private static void RoseBriar(Image canvas, Vector2I center, Random rng)
    {
        Color shadow = new("254633"), deep = new("295644"), green = new("588344"),
            sun = new("a8c862");
        Color rose = rng.Next(3) switch
        {
            0 => new("eb7777"),
            1 => new("ffcb76"),
            _ => new("ffafc0")
        };
        void Dot(int x, int y, Color c) => canvas.SetPixel(center.X + x, center.Y + y, c);
        for (int y = -5; y <= 13; y++)
            for (int x = -16; x <= 20; x++)
                if ((x - 2) * (x - 2) + 4 * (y - 4) * (y - 4) < 320)
                    Dot(x, y, canvas.GetPixel(center.X + x, center.Y + y).Lerp(shadow, .48f));
        for (int i = 0; i < 9; i++)
        {
            int px = (i % 3 - 1) * 9 + rng.Next(-2, 3);
            int py = i / 3 * 5 - 10 + rng.Next(4) + (i % 3 == 1 ? -2 : 1);
            int r = rng.Next(5, 9);
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    if (x * x + y * y > r * r) continue;
                    int slope = x + 2 * y + (x / 2 % 3) * 2;
                    Dot(px + x, py + y, slope < -r ? sun : slope > r ? deep : green);
                }
            if (rng.Next(4) == 0) continue;
            for (int y = -3; y <= 3; y++)
                for (int x = -2; x <= 2; x++)
                    if (x * x + y * y < 11) Dot(px + x, py - 2 + y, y < -1 ? rose.Lightened(.4f) : y > 1 ? rose.Darkened(.32f) : rose);
            Dot(px, py - 2, new Color("fff1ac"));
        }
    }
}
