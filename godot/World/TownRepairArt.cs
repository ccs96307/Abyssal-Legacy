using System;
using System.Collections.Generic;
using Godot;

namespace AbyssalLegacy;

/// <summary>Temporary timber shoring and repair materials on a standing town façade.</summary>
internal sealed class TownRepairArt
{
    private Image? _canvas;

    internal static void Paint(Image art, TownConstruction house, int salt) =>
        new TownRepairArt().Draw(art, house, salt);

    private void Draw(Image art, TownConstruction house, int salt)
    {
        if (art is null || house is null || art.IsEmpty()) return;
        TownStructure structure = house.Structure;
        TownElevation elevation = house.Elevation;
        int ground = Mathf.Clamp(Mathf.RoundToInt(elevation.Portal.Y - elevation.Destination.Position.Y), 0, art.GetHeight() - 1);
        int wallTop = Math.Max(0, ground - TownProjection.ScreenHeight(structure.WallHeight));
        int wallHeight = ground - wallTop;
        if (wallHeight < 24 || art.GetWidth() < 28) return;

        int portalX = Mathf.Clamp(Mathf.RoundToInt(elevation.Portal.X - elevation.Destination.Position.X), 0, art.GetWidth() - 1);
        int doorHalf = Math.Max(16, structure.DoorWidth / 2 + 8);
        int clearLeft = Math.Max(0, portalX - doorHalf);
        int clearRight = Math.Min(art.GetWidth() - 1, portalX + doorHalf);
        int seed = unchecked(salt * 397 ^ structure.Style * 7919 ^ structure.Cells.Count * 31);
        int tone = Math.Abs(seed % 4);
        Color dark = new("342a26");
        Color wood = tone switch { 0 => new("795033"), 1 => new("84583a"), 2 => new("704b35"), _ => new("8b603d") };
        Color light = wood.Lightened(.22f);
        Color rope = new("c4a16d");
        Color iron = new("514943");

        _canvas = art;
        try
        {
            int margin = 34;
            int left = margin, right = art.GetWidth() - margin - 1;
            int gap = Math.Clamp(art.GetWidth() / 14, 8, 16);
            int[] uprights = MakeUprights(left, right, clearLeft, clearRight, gap);
            if (uprights.Length == 0) return;

            // Slim braced scaffold stands over the wall courses, leaving the entrance clear.
            foreach (int x in uprights)
            {
                Box(x - 2, wallTop + 4, 5, wallHeight - 6, dark);
                Box(x - 1, wallTop + 4, 2, wallHeight - 8, wood);
                Box(x - 4, ground - 5, 9, 5, dark);
                Box(x - 3, ground - 4, 7, 2, light);
            }

            int levels = Math.Clamp(wallHeight / 38, 2, 5);
            for (int level = 1; level <= levels; level++)
            {
                int y = ground - level * wallHeight / (levels + 1);
                foreach (var span in SafeSpans(left, right, clearLeft, clearRight))
                {
                    int x1 = span.Item1, x2 = span.Item2;
                    if (x2 - x1 < 4) continue;
                    Box(x1, y, x2 - x1 + 1, 4, dark);
                    Box(x1 + 1, y, x2 - x1 - 1, 2, wood);
                    Box(x1 + 2, y - 2, x2 - x1 - 4, 1, light);
                    Box(x1 + 3, y + 4, x2 - x1 - 6, 2, wood);
                    int boardEnd = Math.Min(x2, x1 + 2 + Math.Max(8, (x2 - x1) / 3));
                    Box(x1 + 2, y - 5, boardEnd - x1, 3, wood);
                    Box(x1 + 2, y - 5, boardEnd - x1, 1, light);
                }
                foreach (int x in uprights)
                {
                    if (level % 2 == 1)
                        Line(x, y + 7, x + (x < portalX ? gap : -gap), y + wallHeight / (levels + 1) - 3, wood, 3);
                    Box(x - 3, y - 3, 7, 3, dark);
                    Box(x - 2, y - 3, 5, 1, light);
                    Box(x - 3, y + 5, 6, 2, iron);
                }
            }

            // Hanging rope and pulley imply active work without covering openings.
            int ropeX = uprights[0] < portalX ? uprights[0] + 5 : uprights[^1] - 5;
            int ropeTop = wallTop + Math.Max(5, wallHeight / 9);
            int ropeBottom = Math.Min(ground - 8, ropeTop + Math.Max(18, wallHeight / 3));
            Line(ropeX, ropeTop, ropeX + 1, ropeBottom, rope, 1);
            Box(ropeX - 3, ropeTop - 2, 7, 4, dark);
            Box(ropeX - 2, ropeTop - 1, 5, 2, iron);
            Box(ropeX + 2, ropeBottom - 5, 7, 6, wood);
            Box(ropeX + 3, ropeBottom - 4, 5, 2, light);

            // Spare planks are stacked beside one jamb, clear of the threshold.
            int stackX = clearLeft > 8 ? Math.Max(2, clearLeft - 13) : Math.Min(art.GetWidth() - 15, clearRight + 3);
            for (int row = 0; row < 4; row++)
            {
                int y = ground - 7 - row * 4;
                Box(stackX + (row % 2), y, 12, 3, dark);
                Box(stackX + 1 + (row % 2), y, 10, 1, row % 2 == 0 ? light : wood);
            }
        }
        finally { _canvas = null; }
    }

    private static int[] MakeUprights(int left, int right, int clearLeft, int clearRight, int gap)
    {
        var points = new List<int>();
        for (int x = left; x <= right; x += Math.Max(20, gap * 2))
            if (x < clearLeft - 2 || x > clearRight + 2) points.Add(x);
        int leftEdge = clearLeft - gap, rightEdge = clearRight + gap;
        if (leftEdge >= left + 5 && leftEdge <= right - 5) points.Add(leftEdge);
        if (rightEdge >= left + 5 && rightEdge <= right - 5) points.Add(rightEdge);
        points.Sort();
        for (int i = points.Count - 1; i > 0; i--)
            if (points[i] - points[i - 1] < 7) points.RemoveAt(i);
        return points.ToArray();
    }

    private static List<(int, int)> SafeSpans(int left, int right, int clearLeft, int clearRight)
    {
        var spans = new List<(int, int)>();
        if (clearLeft > left) spans.Add((left, clearLeft - 1));
        if (clearRight < right) spans.Add((clearRight + 1, right));
        return spans;
    }

    private void Box(int x, int y, int width, int height, Color color)
    {
        if (_canvas is null || width <= 0 || height <= 0) return;
        var rect = new Rect2I(x, y, width, height).Intersection(new Rect2I(Vector2I.Zero, _canvas.GetSize()));
        for (int j = rect.Position.Y; j < rect.End.Y; j++)
            for (int i = rect.Position.X; i < rect.End.X; i++)
                if (_canvas.GetPixel(i, j).A >= .5f) _canvas.SetPixel(i, j, color);
    }

    private void Line(int x0, int y0, int x1, int y1, Color color, int thickness)
    {
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int error = dx + dy;
        while (true)
        {
            Box(x0 - thickness / 2, y0 - thickness / 2, thickness, thickness, color);
            if (x0 == x1 && y0 == y1) break;
            int twice = 2 * error;
            if (twice >= dy) { error += dy; x0 += sx; }
            if (twice <= dx) { error += dx; y0 += sy; }
        }
    }
}
