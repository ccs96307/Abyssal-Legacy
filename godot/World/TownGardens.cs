using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

internal static class TownGardens
{
    // Sample within actual blocks. Street curbs, thresholds and prop bases
    // carve out the bounds of each garden before any planting is done.
    internal static void Plant(Image canvas, ProceduralTownExperiment town,
        Func<int, int, bool> paved, HashSet<Vector2I> reserved, List<TownPropBody> bodies)
    {
        if (town.Axis is null) return;
        const int step = 4;
        int w = canvas.GetWidth() / step, h = canvas.GetHeight() / step;
        var available = new bool[w * h];
        var lots = town.Layout.Parcels.SelectMany(p => p.Cells).ToHashSet();
        for (int y = 1; y < h - 1; y++)
            for (int x = 1; x < w - 1; x++)
            {
                Vector2I cell = new(x / 8, y / 8);
                available[y * w + x] = lots.Contains(cell) && !reserved.Contains(cell)
                    && !town.Layout.RoadCells.Contains(cell) && !town.Layout.BlockedTerrainCells.Contains(cell)
                    && !paved(x * step + 2, y * step + 2);
            }
        foreach (var body in bodies)
        {
            Rect2 r = body.Bounds.Grow(body.Round ? 10 : 27);
            for (int y = Math.Max(0, (int)r.Position.Y / step); y <= Math.Min(h - 1, (int)r.End.Y / step); y++)
                for (int x = Math.Max(0, (int)r.Position.X / step); x <= Math.Min(w - 1, (int)r.End.X / step); x++)
                    available[y * w + x] = false;
        }
        // Erode then round back out. Narrow grass tips stay open. A walk
        // through large plots divides them into matched pairs of beds.
        var distance = Distance(available, w, true);
        var cores = new bool[w * h];
        for (int i = 0; i < cores.Length; i++) cores[i] = distance[i] >= 5;
        var queue = new List<int>();
        int beds = 0;
        for (int start = 0; start < cores.Length; start++)
        {
            if (!cores[start]) continue;
            queue.Clear();
            void Visit(int i) { if (cores[i]) { cores[i] = false; queue.Add(i); } }
            Visit(start);
            int l = w, t = h, r = 0, b = 0;
            for (int j = 0; j < queue.Count; j++)
            {
                int i = queue[j], x = i % w, y = i / w;
                l = Math.Min(l, x); r = Math.Max(r, x);
                t = Math.Min(t, y); b = Math.Max(b, y);
                Visit(i - 1); Visit(i + 1); Visit(i - w); Visit(i + w);
            }
            if (queue.Count < 10) continue;
            l -= 4; t -= 4; r += 4; b += 4;
            int cols = r - l + 1, rows = b - t + 1;
            var shape = new bool[cols * rows];
            foreach (int i in queue)
            {
                int x = i % w - l, y = i / w - t;
                if (cols > 39 && Math.Abs(x - cols / 2) < 7 || rows > 48 && Math.Abs(y - rows / 2) < 8) continue;
                shape[y * cols + x] = true;
            }
            if (!shape.Contains(true)) continue;
            var field = Distance(shape, cols, false);
            var box = new Rect2I(l * step, t * step, (cols - 1) * step, (rows - 1) * step);
            var mask = new bool[box.Size.X, box.Size.Y];
            for (int y = 0; y < box.Size.Y; y++)
                for (int x = 0; x < box.Size.X; x++)
                {
                    int i = y / step * cols + x / step;
                    float dx = (x % step) / 4f, dy = (y % step) / 4f;
                    mask[x, y] = Mathf.Lerp(Mathf.Lerp(field[i], field[i + 1], dx),
                        Mathf.Lerp(field[i + cols], field[i + cols + 1], dx), dy) < 3.35f;
                }
            TownGardenArt.Paint(canvas, box, mask, town.Streets.Seed ^ start);
            beds++;
            // Bind collision to the planted contour, not its bounding box.
            for (int y = 2; y < box.Size.Y; y += step)
                for (int x = 0; x < box.Size.X;)
                {
                    if (!mask[x, y]) { x++; continue; }
                    int first = x++;
                    while (x < box.Size.X && mask[x, y]) x++;
                    bodies.Add(new TownPropBody(new Rect2(box.Position.X + first, box.Position.Y + y - 2, x - first, step), false));
                }
        }
        GD.Print($"TOWN_GARDENS seed={town.Streets.Seed} plots={beds}");
    }

    private static float[] Distance(bool[] mask, int w, bool interior)
    {
        var d = new float[mask.Length];
        for (int i = 0; i < mask.Length; i++) d[i] = mask[i] == interior ? 10000 : 0;
        for (int dir = 1; dir >= -1; dir -= 2)
            for (int i = dir == 1 ? w + 1 : d.Length - w - 2; i > w && i < d.Length - w - 1; i += dir)
            {
                if (d[i] == 0 || i % w == 0 || i % w == w - 1) continue;
                int above = i - w * dir;
                d[i] = Math.Min(d[i], Math.Min(1 + Math.Min(d[i - dir], d[above]),
                    1.4142f + Math.Min(d[above - 1], d[above + 1])));
            }
        return d;
    }
}
