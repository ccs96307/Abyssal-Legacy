using Godot;
using System;

namespace AbyssalLegacy;

// Structural detailing behind the openings, in the same projected pixel
// scale as the clock gallery. Short return walls keep a single narrow post.
internal static class TownCarvedBays
{
    private static readonly Color Ink = new("503c3e"), Gold = new("db9f53"), Rim = new("ffdf98");

    internal static void Finish(Image canvas, TownStructure building, Rect2I area, bool street)
    {
        int width = area.Size.X, height = area.Size.Y;
        if (width < 14 || height < 14) return;
        bool stone = building.WallMaterial == "stone";
        Color core = stone ? new("c5a77e") : new("97623f");
        Color face = stone ? new("ffe4ae") : new("d99756");
        Color accent = building.RoofMaterial switch
        {
            "slate" => new("305666"),
            "terracotta" => new("893e49"),
            _ => new("3c6457")
        };
        void Box(int x, int y, int w, int h, Color color) =>
            canvas.FillRect(new Rect2I(area.Position + new Vector2I(x, y), new Vector2I(w, h)), color);
        Box(0, 0, width, 7, Ink);
        Box(0, 1, width, 4, core);
        Box(0, 5, width, 1, face);
        if (height > 40)
        {
            // Dado rail and shadow separated from the plinth by a low panel.
            Box(0, height - 6, width, 6, core);
            Box(0, height - 6, width, 1, Ink);
            Box(0, height - 5, width, 1, face);
        }
        for (int side = 0; side < 2; side++)
        {
            int x = side == 0 ? 0 : width - 7;
            if (!stone && width >= 51)
                for (int n = 0; n < 14; n++)
                {
                    int xx = side == 0 ? 6 + n : width - 7 - n;
                    Box(xx, 18 - n, 1, 5, Ink);
                    Box(xx, 18 - n, 1, 3, core);
                    Box(xx, 18 - n, 1, 1, face);
                }
            Box(x, 5, 7, height - 5, Ink);
            Box(x + 1, 6, 5, height - 6, core);
            Box(x + 1, 6, 2, height - 6, face);
            Box(x, 5, 7, 4, accent);
            Box(x, 5, 7, 1, Rim);
            Box(x, 9, 7, 1, Gold);
            Box(x, height - 6, 7, 2, face);
            Box(x, height - 4, 7, 1, Ink);
            if (!street || width < 55) continue;
            Box(x + 1, 12, 5, 11, accent);
            Box(x + 2, 15, 3, 3, Gold);
            Box(x + 3, 14, 1, 5, Rim);
            Box(x + 1, 23, 5, 1, Rim);
        }
    }
}
