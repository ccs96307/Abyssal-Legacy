using System;
using Godot;

namespace AbyssalLegacy;

internal static class TownForecourt
{
    // Radial cut-stone apron around the basin. Paint only when the whole
    // ellipse fits on paving, so the motif never ends in clipped fragments.
    internal static void PaintFountainApron(Image canvas, Vector2I center, int basinRadiusX,
        int basinRadiusY, Func<int, int, bool> paved)
    {
        int outerX = basinRadiusX + 62, outerY = basinRadiusY + 48;
        int innerX = basinRadiusX + 12, innerY = basinRadiusY + 10;

        // Validate the full footprint at pixel spacing, including the outside
        // edge where a partial plaza would otherwise cut through the stones.
        for (int y = -outerY; y <= outerY; y++)
            for (int x = -outerX; x <= outerX; x++)
            {
                float nx = x / (float)outerX, ny = y / (float)outerY;
                if (nx * nx + ny * ny <= 1f && !paved(center.X + x, center.Y + y)) return;
            }

        Color joint = new("66594b"), limestone = new("e8d2a0"), teal = new("46777a");
        Color warmStone = new("bd9c72"), gold = new("c8a05a");
        for (int y = -outerY; y <= outerY; y++)
            for (int x = -outerX; x <= outerX; x++)
            {
                float nx = x / (float)outerX, ny = y / (float)outerY;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                if (r > 1f) continue;
                float inner = MathF.Sqrt(x * x / (float)(innerX * innerX) + y * y / (float)(innerY * innerY));
                if (inner < 1f) continue;

                float angle = MathF.Atan2(y / (float)outerY, x / (float)outerX);
                float spokes = MathF.Abs(MathF.Sin(angle * 12f));
                Color tile = canvas.GetPixel(center.X + x, center.Y + y);
                Color color;
                if (r > .965f || r < .36f) color = joint;
                else if (Math.Abs(r - .88f) < .012f || Math.Abs(r - .54f) < .014f) color = limestone;
                else if (Math.Abs(r - .72f) < .012f) color = teal;
                else if (spokes < .035f) color = gold;
                else if (spokes < .075f) color = limestone;
                else
                {
                    // Subtle alternating wedge stones, with a short staggered cut
                    // joint in each panel to read as laid masonry rather than rays.
                    int sector = (int)MathF.Floor((angle + Mathf.Pi) * 6f / Mathf.Pi);
                    float phase = (angle + Mathf.Pi) * 6f / Mathf.Pi - sector;
                    bool cut = phase < .018f || (r > .60f && r < .63f && sector % 2 == 0);
                    color = cut ? joint : (sector % 2 == 0 ? warmStone : tile.Lerp(limestone, .24f));
                }
                canvas.SetPixel(center.X + x, center.Y + y, color.Lerp(tile, .12f));
            }
    }

    // Inlaid compass rose between the threshold and basin. Omit short or
    // obstructed panels entirely, rather than clipping the motif into grass.
    internal static void Paint(Image canvas, Vector2 door, Vector2 basin, int radius, Func<int, int, bool> paved)
    {
        if (Math.Abs(door.X - basin.X) <= 32) basin.X = door.X;
        Vector2 forward = (basin - door).Normalized(), side = forward.Orthogonal();
        float length = basin.DistanceTo(door) - radius - 16;
        if (length < 52) return;
        Vector2 origin = door + forward * 12;
        int half = Math.Min(44, (int)length/2 - 1);
        for (int v = 0; v <= length; v += 2)
            for (int u = -half; u <= half; u += 2)
            {
                var p = (Vector2I)(origin + forward * v + side * u);
                if (!paved(p.X, p.Y)) return;
            }
        Color ink = new("756151"), cream = new("ffe4ab"), blue = new("45747b"), gold = new("d6a359");
        var bounds = new Rect2(origin, Vector2.Zero).Expand(origin + forward * length).Grow(half + 1);
        for (int y = (int)bounds.Position.Y; y < bounds.End.Y; y++)
            for (int x = (int)bounds.Position.X; x < bounds.End.X; x++)
            {
                var delta = new Vector2(x, y) - origin;
                float u = delta.Dot(side), v = delta.Dot(forward) - length / 2;
                float a = Math.Abs(u), b = Math.Abs(v), d = Math.Min(half - a, length / 2 - b);
                // Cut the corners and set the compass in a warm octagonal
                // panel. The masonry joints continue through the border.
                d = Math.Min(d, (half + length / 2 - a - b - half * .51f) * .707f);
                if (d < 0) continue;
                float scale = 34f / half;
                float r = MathF.Sqrt(a * a + b * b) * scale;
                Color tile = canvas.GetPixel(x,y);
                Color c = d < 1.5f ? ink : d < 3 ? cream : d < 6 ? blue : d < 8 ? gold : tile.Lerp(gold,.22f);
                if (d >= 3 && d < 6 && (int)b % 14 < 2) c = gold;
                if (r <= 23) c = r > 22 ? ink : r > 19 ? cream : r > 18 ? gold : blue;
                if ((a+b+Math.Abs(a-b)*3.5f) * scale < 18) c = gold;
                if ((Math.Max(a, b) + Math.Min(a, b) * 3.4f) * scale < 17) c = u * v >= 0 ? gold : cream;
                if ((a + b)*scale < 3) c = ink;
                if (d > 9 && r > 24 && a + Math.Abs(b-half) < 6) c = blue;
                canvas.SetPixel(x,y,c.Lerp(tile,.13f));
            }
    }
}
