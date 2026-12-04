using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

internal static class TownGardens
{
    // Wildflowers are planted on parcel grass itself. A coarse occupancy map is
    // used only for safe placement; it never becomes visible in the artwork.
    internal static void Plant(Image canvas, ProceduralTownExperiment town,
        Func<int, int, bool> paved, HashSet<Vector2I> reserved, List<TownPropBody> bodies,
        Func<Vector2, Vector2>? climateAt = null)
    {
        if (town.Axis is null) return;
        const int step = 4;
        int width = canvas.GetWidth(), height = canvas.GetHeight();
        int gw = width / step, gh = height / step;
        var allowed = new bool[gw * gh];
        var parcels = town.Layout.Parcels.SelectMany(p => p.Cells).ToHashSet();
        for (int gy = 0; gy < gh; gy++)
            for (int gx = 0; gx < gw; gx++)
            {
                var cell = new Vector2I(gx / 8, gy / 8);
                allowed[gy * gw + gx] = parcels.Contains(cell) && !reserved.Contains(cell)
                    && !town.Layout.ReservedCells.Contains(cell)
                    && !town.Layout.RoadCells.Contains(cell)
                    && !town.Layout.BlockedTerrainCells.Contains(cell)
                    && !paved(gx * step + 2, gy * step + 2);
            }

        // Furniture and house bases retain a generous clear halo around them.
        foreach (var body in bodies)
        {
            Rect2 clear = body.Bounds.Grow(body.Round ? 18 : 34);
            int x0 = Math.Max(0, (int)Math.Floor(clear.Position.X / step));
            int y0 = Math.Max(0, (int)Math.Floor(clear.Position.Y / step));
            int x1 = Math.Min(gw - 1, (int)Math.Ceiling(clear.End.X / step));
            int y1 = Math.Min(gh - 1, (int)Math.Ceiling(clear.End.Y / step));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) allowed[y * gw + x] = false;
        }

        var rng = new Random(town.Streets.Seed ^ 0x5A17D31);
        int free = allowed.Count(v => v);
        int target = Math.Clamp(free / 245, 0, 180);
        var centers = new List<Vector2I>(target);
        var occupied = new bool[allowed.Length];
        int attempts = Math.Max(300, target * 90);
        for (int n = 0; n < attempts && centers.Count < target; n++)
        {
            int index = rng.Next(allowed.Length);
            if (!allowed[index] || occupied[index]) continue;
            int gx = index % gw, gy = index / gw;
            // Leave a safe margin for the full leaf and flower silhouette.
            if (!FootprintClear(gx, gy, 6, 6, allowed, gw, gh)) continue;
            var pos = new Vector2I(gx * step + 2, gy * step + 2);
            bool near = false;
            foreach (var other in centers)
            {
                int dx = pos.X - other.X, dy = pos.Y - other.Y;
                if (dx * dx + dy * dy < 48 * 48) { near = true; break; }
            }
            if (near) continue;
            var climate = climateAt?.Invoke(pos) ?? Vector2.Zero;
            if (climate.Y > .30f || climate.X > .66f) continue;
            centers.Add(pos);
            int mark = Math.Max(0, gy - 11), endY = Math.Min(gh, gy + 12);
            for (int y = mark; y < endY; y++)
                for (int x = Math.Max(0, gx - 10); x < Math.Min(gw, gx + 11); x++)
                    occupied[y * gw + x] = true;
        }

        foreach (var center in centers)
            TownGardenArt.PaintClump(canvas, center, rng);
        GD.Print($"TOWN_MEADOW seed={town.Streets.Seed} clumps={centers.Count}");
    }

    private static bool FootprintClear(int gx, int gy, int rx, int ry, bool[] allowed, int w, int h)
    {
        for (int y = gy - ry; y <= gy + ry; y++)
            for (int x = gx - rx; x <= gx + rx; x++)
            {
                if ((uint)x >= w || (uint)y >= h) return false;
                if ((x - gx) * (x - gx) * ry * ry + (y - gy) * (y - gy) * rx * rx
                    <= rx * rx * ry * ry && !allowed[y * w + x]) return false;
            }
        return true;
    }
}
