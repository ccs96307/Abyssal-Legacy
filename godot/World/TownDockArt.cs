using Godot;

namespace AbyssalLegacy;

/// <summary>Small, fitted timber landing painted directly into the town ground image.</summary>
internal static class TownDockArt
{
    private static readonly Color WaterShadow = new("#283c43");
    private static readonly Color TimberInk = new("#593b28");
    private static readonly Color EdgeLight = new("#bd8953");
    private static readonly Color[] Planks =
    [
        new("#b77a43"), new("#c58a4d"), new("#ad7140"),
        new("#ca9255"), new("#b98049"), new("#c18a51")
    ];

    internal static void Paint(Image canvas, TownDock dock, Image lamp)
    {
        if (canvas is null || canvas.IsEmpty() || dock is null) return;
        Vector2I start = dock.Start;
        Vector2I end = dock.End;
        bool horizontal = start.Y == end.Y;
        if (!horizontal && start.X != end.X) return;

        int direction = horizontal ? (end.X >= start.X ? 1 : -1) : (end.Y >= start.Y ? 1 : -1);
        int length = horizontal ? Mathf.Abs(end.X - start.X) : Mathf.RoundToInt(Mathf.Abs(end.Y - start.Y) * TownProjection.DepthScale);
        if (length < 3) return;
        int width = Mathf.Max(24, dock.Width);
        int halfAcross = horizontal
            ? Mathf.RoundToInt(width * TownProjection.DepthScale / 2f)
            : width / 2;
        int across = halfAcross * 2 + 1;
        int startX = start.X - (horizontal ? 0 : halfAcross);
        int startY = Mathf.RoundToInt(start.Y * TownProjection.DepthScale) - (horizontal ? halfAcross : 0);

        // The south fascia has true screen-space height in every orientation.
        var top = (Vector2I)TownProjection.Ground(dock.Deck.Position).Round();
        var bottom = (Vector2I)TownProjection.Ground(dock.Deck.End).Round();
        for (int x = top.X; x <= bottom.X; x++)
        for (int y = 0; y < 10; y++)
            Put(canvas, x, bottom.Y + y, y < 2 ? TimberInk : y < 6
                ? new Color("#895238") : y < 8 ? new Color("#472f2d") : WaterShadow);

        // Thick side beams and the transverse end beam make the deck read as a built structure.
        Rect(canvas, startX, startY, horizontal, direction, length, across,
            0, 0, length, across, TimberInk);
        Rect(canvas, startX, startY, horizontal, direction, length, across,
            2, 2, length - 4, across - 4, new Color("#a36c3c"));
        Rect(canvas, startX, startY, horizontal, direction, length, across,
            3, 3, length - 6, across - 6, new Color("#bd8247"));

        // Individual fitted boards run toward the landing tip. Fine grain and staggered end joints
        // give the warm surface a hand-laid, pixel-art finish.
        int innerWidth = across - 8;
        int plankCount = Mathf.Max(3, innerWidth / 7);
        for (int p = 0; p < plankCount; p++)
        {
            int t0 = 4 + p * innerWidth / plankCount;
            int t1 = 4 + (p + 1) * innerWidth / plankCount;
            int boardWidth = Mathf.Max(1, t1 - t0 - 1);
            int colorIndex = ((p * 5 + (start.X / 11 + start.Y / 13)) % Planks.Length + Planks.Length) % Planks.Length;
            Color baseWood = Planks[colorIndex];
            Rect(canvas, startX, startY, horizontal, direction, length, across,
                4, t0, length - 8, boardWidth, baseWood);
            Rect(canvas, startX, startY, horizontal, direction, length, across,
                5, t0 + 1, length - 10, 1, baseWood.Lightened(.10f));

            int seam = 14 + (p % 3) * 5;
            for (int s = seam; s < length - 7; s += 21 + (p % 2) * 4)
            {
                Rect(canvas, startX, startY, horizontal, direction, length, across,
                    s, t0, 1, boardWidth, TimberInk);
                Rect(canvas, startX, startY, horizontal, direction, length, across,
                    s + 1, t0 + 1, 1, Mathf.Max(1, boardWidth - 2), EdgeLight.Darkened(.15f));
            }

            // Restrained grain marks, broken up so they read as wood rather than stripes.
            for (int s = 8 + (p * 7 % 12); s < length - 8; s += 27 + (p % 3) * 7)
            {
                int grainT = t0 + 2 + (p % 2);
                Dot(canvas, startX, startY, horizontal, direction, s, grainT,
                    baseWood.Darkened(.16f));
                if (s + 1 < length - 4)
                    Dot(canvas, startX, startY, horizontal, direction, s + 1, grainT,
                        baseWood.Lightened(.12f));
            }
        }

        // Raised perimeter cap boards and warm top highlights.
        Rect(canvas, startX, startY, horizontal, direction, length, across, 1, 1, length - 2, 2, EdgeLight);
        Rect(canvas, startX, startY, horizontal, direction, length, across, 1, across - 3, length - 2, 2, EdgeLight);
        Rect(canvas, startX, startY, horizontal, direction, length, across, 2, 0, length - 4, 1, new Color("#d5a064"));
        Rect(canvas, startX, startY, horizontal, direction, length, across, 2, across - 1, length - 4, 1, new Color("#8b5b38"));

        // Dark iron nail heads with a tiny cool glint, repeated in tidy pairs.
        for (int s = 8; s < length - 5; s += 12)
        {
            Nail(canvas, startX, startY, horizontal, direction, s, 3);
            Nail(canvas, startX, startY, horizontal, direction, s, across - 4);
        }

        // Posts and rope all rise vertically in screen space, including
        // east/west landings. Leave the outer mooring bay open for boarding.
        Vector2I At(int s, int t) => horizontal
            ? new(startX + s * direction, startY + t) : new(startX + t, startY + s * direction);
        int far = length - 6;
        int[] stations = length > 72 ? [7, length / 2, far] : [7, far];
        foreach (int t in new[] { 1, across - 2 })
        {
            if (stations.Length > 2)
                for (int s = 7; s <= length / 2; s++)
                {
                    float u = (s - 7f) / (length / 2 - 7f);
                    var pt = At(s, t);
                    int y = pt.Y - 11 + Mathf.RoundToInt(22 * u * (1 - u));
                    Put(canvas, pt.X, y + 1, TimberInk);
                    Put(canvas, pt.X, y, new Color(s % 5 == 0 ? "#c19262" : "#ffe0a0"));
                }
            foreach (int s in stations) Pile(canvas, At(s, t));
        }
        if (LampBulb(dock, canvas.GetSize()) is { } bulb)
            canvas.BlendRect(lamp, new Rect2I(0, 0, lamp.GetWidth(), 33),
                bulb - new Vector2I(lamp.GetWidth() / 2, 18));
    }

    // The light node and painted fixture share the same projected anchor.
    // Near a map edge try the opposite piling before omitting the lantern.
    internal static Vector2I? LampBulb(TownDock dock, Vector2I extent)
    {
        var start = (Vector2I)TownProjection.Ground(dock.Start).Round();
        var end = (Vector2I)TownProjection.Ground(dock.End).Round();
        var side = (Vector2I)TownProjection.Ground(dock.Side.Abs() * (dock.Width / 2)).Round() - dock.Side.Abs();
        var bounds = new Rect2I(Vector2I.Zero, extent);
        foreach (var station in new[] { end - dock.Axis * 6, start + dock.Axis * 7 })
        foreach (var bank in new[] { -side, side })
        {
            var bulb = station + bank + Vector2I.Up * 26;
            if (bounds.Encloses(new Rect2I(bulb - new Vector2I(12,18), new Vector2I(24,33)))) return bulb;
        }
        return null;
    }

    private static void Nail(Image image, int x, int y, bool horizontal, int dir, int s, int t)
    {
        Dot(image, x, y, horizontal, dir, s, t, new Color("#403b35"));
        Dot(image, x, y, horizontal, dir, s, t - 1, new Color("#b9b5a9"));
    }

    private static void Pile(Image image, Vector2I center)
    {
        for (int x = -5; x <= 5; x++)
        for (int y = -16; y <= 4; y++)
        {
            int bevel = Mathf.Max(Mathf.Abs(x) - 2, 0);
            if (y < -16 + bevel || y > 4 - bevel) continue;
            string color = Mathf.Abs(x) == 5 || y == -16 + bevel || y == 4 - bevel ? "#4d3132"
                : y < -11 - bevel / 2 ? (x < 1 ? "#fdd18a" : "#d3975e")
                : y == -8 || y == -6 ? "#efd49a"
                : x < -1 ? "#b37543" : x <= 2 ? "#965436" : "#633b31";
            Put(image, center.X + x, center.Y + y, new Color(color));
        }
    }

    // Rectangles are expressed in local (along, across) coordinates and clipped per pixel.
    private static void Rect(Image image, int x, int y, bool horizontal, int dir, int length, int width,
        int s, int t, int w, int h, Color color)
    {
        int s0 = Mathf.Max(0, s), t0 = Mathf.Max(0, t);
        int s1 = Mathf.Min(length, s + w), t1 = Mathf.Min(width, t + h);
        for (int a = s0; a < s1; a++)
        for (int b = t0; b < t1; b++)
            Dot(image, x, y, horizontal, dir, a, b, color);
    }

    private static void Dot(Image image, int x, int y, bool horizontal, int dir, int s, int t, Color color)
    {
        int px = horizontal ? x + s * dir : x + t;
        int py = horizontal ? y + t : y + s * dir;
        Put(image, px, py, color);
    }

    private static void Put(Image image, int x, int y, Color color)
    {
        if (x >= 0 && y >= 0 && x < image.GetWidth() && y < image.GetHeight())
            image.SetPixel(x, y, color);
    }
}
