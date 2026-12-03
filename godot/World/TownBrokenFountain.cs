using Godot;

namespace AbyssalLegacy;

/// <summary>Turns the civic fountain into a dry, weathered ruin while keeping its native footprint.</summary>
internal static class TownBrokenFountain
{
    private static readonly Color DryStone = new("#514b43");
    private static readonly Color DryLight = new("#8e8170");
    private static readonly Color DryDeep = new("#373b39");
    private static readonly Color Crack = new("#342f2d");
    private static readonly Color CrackEdge = new("#c2a77e");
    private static readonly Color Moss = new("#536b3c");
    private static readonly Color MossLight = new("#81934d");
    private static readonly Color MossDark = new("#384c35");

    internal static Image Create(Image original)
    {
        Image ruined = (Image)original.Duplicate();
        int width = ruined.GetWidth(), height = ruined.GetHeight();

        // Replace the water palette with dry, soot-darkened stone. Keeping the original
        // luminance steps preserves the tiered basin shape and its pixel-art shading.
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color c = ruined.GetPixel(x, y);
                if (c.A < .5f || !IsWater(c)) continue;
                float value = (c.R + c.G + c.B) / 3f;
                Color dry = y > 78
                    ? value > .68f ? new Color("#817665") : value < .34f ? DryDeep : DryStone
                    : value > .72f ? DryLight : value < .30f ? new Color("#454747") : new Color("#68655c");
                ruined.SetPixel(x, y, dry);
            }

        // The fallen upper tiers leave a jagged plinth. Rebuild the previously
        // hidden rear lip and the bottom of the basin where the cascades were.
        for (int y = 0; y <= 110; y++)
            for (int x = 0; x < width; x++)
            {
                int dx = x - 66, dy = y - 93;
                int r = dx * dx + dy * dy * 7;
                if (y < 84 && r > 3850) ruined.SetPixel(x, y, Colors.Transparent);
                else if (r < 2500) ruined.SetPixel(x, y,
                    r > 1900 && dy < 5 ? DryDeep : y % 10 == 0 || (x + y / 10 % 2 * 9) % 19 == 0 ? DryStone : DryLight);
                else if (y < 80) ruined.SetPixel(x, y, r > 3600 ? Crack : r > 3100 ? CrackEdge : DryStone);
                if (x >= 55 && x <= 76 && y >= 66 + (x - 55) / 4 * 2 + x / 3 % 3 && y <= 98)
                    ruined.SetPixel(x, y, original.GetPixel(x, y));
            }
        // Hairline fractures split the broad bowl and climb into the two dry tiers.
        Path(ruined, [new(25, 91), new(30, 89), new(34, 90), new(39, 86), new(43, 85), new(47, 81)], true);
        Path(ruined, [new(34, 90), new(33, 94), new(29, 97)], false);
        Path(ruined, [new(88, 86), new(92, 89), new(97, 88), new(102, 92), new(108, 91)], true);
        Path(ruined, [new(97, 88), new(96, 84), new(100, 81)], false);
        Path(ruined, [new(59, 69), new(62, 72), new(61, 75), new(66, 78)], true);
        Path(ruined, [new(74, 67), new(72, 70), new(75, 73)], true);

        // The central outlet has split around its neck, with a jagged dark fracture and stone chips.
        Path(ruined, [new(64, 27), new(62, 30), new(65, 33), new(63, 36)], false);
        Path(ruined, [new(69, 35), new(67, 38), new(70, 40)], false);
        Speck(ruined, 59, 35, new Color("#4b3d32"));
        Speck(ruined, 73, 38, new Color("#403b34"));

        // Moss catches in the damp-looking seams and at the sheltered outside lip.
        Tuft(ruined, 20, 88);
        Tuft(ruined, 111, 89);
        Tuft(ruined, 43, 96);
        Tuft(ruined, 86, 94);
        return ruined;
    }

    private static bool IsWater(Color c) => c.B > c.R * 1.23f && c.G > c.R * 1.20f && c.B > .34f;

    private static void Path(Image image, Vector2I[] points, bool litEdge)
    {
        for (int i = 1; i < points.Length; i++)
        {
            Vector2I a = points[i - 1], b = points[i];
            int dx = Mathf.Abs(b.X - a.X), sx = a.X < b.X ? 1 : -1;
            int dy = -Mathf.Abs(b.Y - a.Y), sy = a.Y < b.Y ? 1 : -1;
            int error = dx + dy;
            while (true)
            {
                PutOnStone(image, a.X, a.Y, Crack);
                if (litEdge && i == 1) PutOnStone(image, a.X, a.Y - 1, CrackEdge);
                if (a == b) break;
                int twice = error * 2;
                if (twice >= dy) { error += dy; a.X += sx; }
                if (twice <= dx) { error += dx; a.Y += sy; }
            }
        }
    }

    private static void Tuft(Image image, int x, int y)
    {
        PutOnStone(image, x, y, MossDark);
        PutOnStone(image, x + 1, y, Moss);
        PutOnStone(image, x + 2, y - 1, MossLight);
        PutOnStone(image, x + 3, y, Moss);
        PutOnStone(image, x + 4, y + 1, MossDark);
        PutOnStone(image, x + 1, y - 2, Moss);
        PutOnStone(image, x + 3, y - 2, MossLight);
    }

    private static void Speck(Image image, int x, int y, Color color) => PutOnStone(image, x, y, color);

    private static void PutOnStone(Image image, int x, int y, Color color)
    {
        if (x < 0 || y < 0 || x >= image.GetWidth() || y >= image.GetHeight()) return;
        if (image.GetPixel(x, y).A > .5f) image.SetPixel(x, y, color);
    }
}
