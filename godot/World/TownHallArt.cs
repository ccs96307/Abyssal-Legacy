using System;
using Godot;

namespace AbyssalLegacy;

/// <summary>Clock bay built above the original south portal in projected pixels.</summary>
internal static class TownHallArt
{
    internal static void Paint(Image image, TownStructure structure, Vector2I origin, Image door, float snow, TownWindowLight? windows = null)
    {
        var p = (Vector2I)TownProjection.LocalGround(structure.Threshold, origin).Round();
        Color ink = new("433640"), shade = new("947359"), stone = new("dab681"), cream = new("ffe8b5"),
            bronze = new("805037"), gold = new("efbb57"), teal = new("347784"), blue = new("21445a");
        void Box(int x, int height, int w, int h, Color c) =>
            image.FillRect(new Rect2I(p.X + x, p.Y - height, w, h), c);
        void Band(int z, int half)
        {
            Box(-half, z, half * 2 + 1, 8, ink);
            Box(1 - half, z - 1, half * 2 - 1, 5, bronze);
            Box(1 - half, z - 1, half * 2 - 1, 2, cream);
            Box(2 - half, z - 3, half * 2 - 3, 2, gold);
        }
        void Disc(int x, int z, int radius, Color c)
        {
            for (int y = -radius; y <= radius; y++)
            {
                int w = (int)Math.Sqrt(radius * radius - y * y);
                Box(x - w, z + y, 2 * w + 1, 1, c);
            }
        }
        // Recessed portal stays visible underneath the upper gallery.
        // A segmented hall can put the entrance at the edge of one roof bay.
        // Reframe that portal across the combined facade, on the true axis.
        Box(-32, 78, 65, 78, stone);
        for (int z = 8; z < 77; z += 9) Box(-32, z, 65, 1, stone.Lerp(shade, .4f));
        using var portal = (Image)door.Duplicate();
        const int portalWidth = 52;
        portal.Resize(portalWidth, TownProjection.ScreenHeight(structure.DoorHeight), Image.Interpolation.Bilinear);
        image.BlendRect(portal, new Rect2I(Vector2I.Zero, portal.GetSize()),
            p - new Vector2I(portalWidth / 2, portal.GetHeight()));
        structure.RecordPortal?.Invoke(new Rect2I(p - new Vector2I(portalWidth / 2, portal.GetHeight()), portal.GetSize()), false);
        // Remove a whole gallery storey and repitch the cap where a full
        // steeple would cover a neighboring street. Keep the dial circular,
        // door, banners, masonry courses and buttresses at native scale.
        int inset = structure.LowClock ? 56 : 0;
        Box(-39, 206 - inset, 79, 131 - inset, ink);
        Box(-36, 206 - inset, 73, 130 - inset, stone);
        for (int z = 84; z < 202 - inset; z += 9) Box(-34, z, 69, 1, stone.Lerp(shade, .35f));
        foreach (int side in new[] { -1, 1 })
        {
            int x = side * 34;
            Box(x - 6, 201 - inset, 13, 200 - inset, ink);
            Box(x - 5, 201 - inset, 10, 198 - inset, shade);
            Box(x - 4, 201 - inset, 7, 196 - inset, stone);
            Box(x - 4, 201 - inset, 2, 196 - inset, cream);
            for (int z = 14; z < 199 - inset; z += 14) Box(x - 4, z, 8, 1, shade);
            foreach (int z in structure.LowClock ? new[] { 12, 70, 139 } : new[] { 12, 70, 139, 195 })
            {
                Box(x - 7, z, 15, 7, bronze); Box(x - 7, z, 15, 2, cream); Box(x - 6, z - 2, 12, 3, stone);
            }
            // Hanging swallowtail standards on the lower buttresses.
            for (int k = -6; k <= 6; k++)
            {
                int len = 36 + Math.Abs(k);
                Box(x + k, 63, 1, len, Math.Abs(k) == 6 ? gold : k < -2 ? teal : blue);
                Box(x + k, 65 - len, 1, 2, gold);
                if (Math.Abs(k) <= 4) Box(x + k, 51 - Math.Abs(k), 1, 9 - 2 * Math.Abs(k), gold);
            }
            Box(x - 8, 64, 17, 2, bronze);
        }
        Band(81, 43); if (!structure.LowClock) Band(137, 42);
        // Three round-headed gallery windows beneath the dial.
        if (!structure.LowClock)
        {
            foreach (int x in new[] { -18, 0, 18 })
            {
                Disc(x, 113, 9, cream); Box(x - 9, 113, 19, 26, cream);
                Disc(x, 113, 7, ink); Box(x - 7, 113, 15, 26, ink);
                Box(x - 5, 111, 10, 21, blue); Box(x - 4, 109, 3, 16, teal);
                Box(x, 115, 1, 27, gold); Box(x - 6, 107, 13, 1, stone);
                Box(x - 8, 89, 17, 3, shade);
            }
            windows?.Capture(image, new Rect2I(p.X - 25, p.Y - 114, 50, 25), "gallery");
        }
        int dial = 166 - inset;
        foreach (var (size, c) in new[] { (28, shade), (27, ink), (25, gold), (23, bronze), (22, cream), (20, blue) })
            Disc(0, dial, size, c);
        for (int i = 0; i < 12; i++)
        {
            double a = i * Math.PI / 6;
            Disc((int)Math.Round(16 * Math.Sin(a)), dial + (int)Math.Round(16 * Math.Cos(a)), i % 3 == 0 ? 2 : 1, gold);
        }
        for (int i = -8; i <= 12; i++) Box(i, dial + Math.Abs(i) * 3 / 4, 2, 2, cream);
        Disc(0, dial, 3, gold);
        // Copper pyramid, with separately shaded hips and staggered courses.
        windows?.Capture(image, new Rect2I(p.X - 20, p.Y - dial - 20, 41, 41), "dial");
        int pitch = structure.LowClock ? 32 : 76;
        int crown = 201 - inset + pitch;
        for (int row = 0; row <= pitch; row++)
        {
            int t = row * 76 / pitch;
            int half = 3 + t / 2 + Math.Max(0, t - 62) / 2;
            for (int x = -half; x <= half; x++)
            {
                int hip = half * 2 / 3;
                Color c = x < -hip ? new Color("56a3a1") : x > hip ? blue : teal;
                int course = row + (Math.Max(0, Math.Abs(x) - hip) * 2);
                if (course % 9 == 0 || (x + 100 + (course / 9 % 2) * 5) % 10 == 0) c = c.Darkened(.25f);
                else if (course % 9 == 1) c = c.Lightened(.17f);
                // The steep copper faces shed snow. Keep drifts at the flared base and finial.
                if (snow > 0 && (t < 12 - x / 3 || t > 63 + x / 10 + course % 3))
                {
                    var frost = new Color(x < -hip ? "fff5e1" : x > hip ? "b2cadb" : "e4eff5");
                    c = c.Lerp(frost, snow * .92f);
                }
                if (Math.Abs(x) == hip) c = gold;
                if (Math.Abs(x) == half) c = ink;
                Box(x, crown - row, 1, 1, c);
            }
        }
        Band(203 - inset, 49);
        if (structure.LowClock)
        {
            Disc(0, crown + 1, 4, bronze); Disc(0, crown + 2, 3, gold);
            return;
        }
        Box(-2, 296, 5, 20, bronze); Box(-1, 296, 2, 20, gold);
        Disc(0, 282, 5, bronze); Disc(0, 283, 4, gold); Disc(-1, 284, 1, cream);
        Box(2, 296, 17, 10, blue); Box(2, 295, 14, 1, gold); Disc(10, 291, 3, gold);
    }
}
