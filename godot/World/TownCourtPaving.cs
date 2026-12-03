using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

internal static class TownCourtPaving
{
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private static readonly Vector2I[] Cardinal = [Vector2I.Down, Vector2I.Right, Vector2I.Left, Vector2I.Up];

    // Find routes before paving. A sealed light well is a garden, not a false alley.
    internal static IEnumerable<Vector2I[]> Routes(ProceduralTownExperiment town, HashSet<Vector2I> built)
    {
        var roads = town.Layout.RoadCells;
        bool Open(Vector2I p) => (uint)p.X < town.Streets.Width && (uint)p.Y < town.Streets.Height
            && !built.Contains(p) && town.Streets.TerrainCost[p.Y * town.Streets.Width + p.X] < 20;
        foreach (var building in town.Layout.Buildings.Where(b => b.Shape == Layout.FootprintShape.U))
        {
            var court = new HashSet<Vector2I>();
            foreach (var row in building.FootprintCells.GroupBy(c => c.Y))
                for (int x = row.Min(c => c.X) + 1; x < row.Max(c => c.X); x++)
                    if (Open(new(x, row.Key))) court.Add(new(x, row.Key));
            // Start from the pocket itself. This also works when another building
            // occupies part of a recess or when a route turns at the open end.
            foreach (var start in court.OrderBy(c => c.Y).ThenBy(c => c.X))
            {
                var previous = new Dictionary<Vector2I, Vector2I> { [start] = start };
                var queue = new Queue<Vector2I>();
                queue.Enqueue(start);
                while (queue.TryDequeue(out var at))
                {
                    if (roads.Contains(at))
                    {
                        var path = new List<Vector2I> { at };
                        while (at != start) { at = previous[at]; path.Add(at); }
                        path.Reverse();
                        yield return path.ToArray();
                        break;
                    }
                    foreach (var n in Cardinal)
                    {
                        var next = at + n;
                        if (Open(next) && previous.TryAdd(next, at)) queue.Enqueue(next);
                    }
                }
            }
        }
    }

    // Sample the actual curved paving boundary, not the wider road-cell mask.
    // Flood to the walls so narrow strips at a diagonal street cannot survive
    // as a band of grass between a newly tiled court and the original street.
    internal const int Step = 4;
    internal static byte[] Fill(int[] mask, ProceduralTownExperiment town, HashSet<Vector2I> built)
    {
        const int scale = Tile / Step;
        int w = town.Streets.Width * scale, h = town.Streets.Height * scale, stride = w * Step + 1;
        var state = new byte[w * h];
        var finish = new byte[state.Length];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            var c = new Vector2I(x / scale, y / scale);
            state[y * w + x] = built.Contains(c) ? (byte)2
                : town.Streets.TerrainCost[c.Y * town.Streets.Width + c.X] >= 20f ? (byte)3
                : (byte)mask[(y * Step + 3) * stride + x * Step + 3];
        }
        var pending = new List<int>();
        var rng = new Random(town.Streets.Seed ^ 0x6C8E9CF5);
        for (int start = 0; start < state.Length; start++)
        {
            if (state[start] != 0) continue;
            pending.Clear();
            int frontage = 0, walls = 0;
            bool open = false;
            void Visit(int x, int y)
            {
                if ((uint)x >= w || (uint)y >= h) { open = true; return; }
                int i = y * w + x;
                switch (state[i])
                {
                    case 1: frontage++; break;
                    case 2: walls++; break;
                    case 3: open = true; break;
                    case 0: state[i] = 4; pending.Add(i); break;
                }
            }
            Visit(start % w, start / w);
            for (int i = 0; i < pending.Count; i++)
            {
                int x = pending[i] % w, y = pending[i] / w;
                Visit(x-1, y); Visit(x+1, y); Visit(x, y-1); Visit(x, y+1);
            }
            float tiles = pending.Count / (float)(scale * scale);
            if (open || frontage == 0 || tiles > 22) continue;
            // Finish slivers automatically. Choose larger court floors by seed.
            bool sliver = 2f * pending.Count / Math.Max(1, frontage + walls) < scale * 1.1f;
            if (!sliver && tiles >= 3 && (frontage < scale || rng.NextDouble() > (walls > 0 ? .58 : .36))) continue;
            byte pattern = sliver || tiles < 3 ? (byte)0 : (byte)rng.Next(1, 3);
            foreach (int i in pending)
            {
                finish[i] = pattern;
                for (int y = 0; y < Step; y++)
                    Array.Fill(mask, 1, (i / w * Step + y + 1) * stride + i % w * Step + 1, Step);
            }
        }
        return finish;
    }

    // Reuse the hand-painted civic stones at a smaller running-bond scale.
    internal static Color Finish(Image stone, byte[] pattern, int w, int x, int y)
    {
        int i = y / Step * w + x / Step;
        byte kind = pattern[i];
        if (kind == 0) return stone.GetPixel(x * 4 / 3 % stone.GetWidth(), y * 4 / 3 % stone.GetHeight());
        if (pattern[i-1] != kind || pattern[i+1] != kind || pattern[i-w] != kind || pattern[i+w] != kind)
            return new Color(.79f, .71f, .59f);
        int u = kind == 1 ? x : y, v = kind == 1 ? y : x;
        return stone.GetPixel((u * 3 / 2) % stone.GetWidth(), (v * 3 / 2) % stone.GetHeight())
            .Lerp(kind == 1 ? new Color(.89f, .71f, .52f) : new Color(.66f, .74f, .76f), .17f);
    }
}
