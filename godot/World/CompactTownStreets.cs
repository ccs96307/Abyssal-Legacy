using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

/// <summary>Plan a market street on a dry terrace when a radial street loop won't fit.
/// Parceling, civic sightlines, buildings and validation still use the workshop.</summary>
internal static class CompactTownStreets
{
    internal static IEnumerable<TownPlan> Candidates(int seed, int width, int height, float[] cost)
    {
        // First try the southern face: tall foreground roofs can hide an
        // entire civic square. Retain inland alternatives on longer sites.
        foreach (var pad in Terraces(width, height, cost))
        for (int attempt = 0; attempt < (pad.Size.Y >= 42 || pad.Size.X < 19 ? 8 : 4); attempt++)
        {
            int route = unchecked(seed + 16777619 * (10 + attempt % 4));
            yield return Plan(route, width, height, cost, pad, attempt < 4);
        }

        // Last-resort dry pads for coast-constrained towns. The standard
        // terrace scan stays unchanged; this pass admits only smaller
        // rectangles that were not eligible in that scan.
        foreach (var pad in Terraces(width, height, cost, emergency: true))
        for (int attempt = 0; attempt < 14; attempt++)
        {
            bool skew = attempt >= 6;
            int offset = skew ? 8 + 4 * (attempt - 6) : attempt;
            int route = unchecked(seed + 16777619 * (40 + offset));
            yield return Plan(route, width, height, cost, pad, true, emergency: true, skew: skew);
        }
    }

    // A constant-width terrace wastes the wider end of a tapering shore.
    // Widen individual rows into dry ground, then check the connecting
    // diagonals. Use narrow lanes rather than shrinking house footprints.
    internal static IEnumerable<TownPlan> CoastalFans(int seed, int w, int h, float[] cost, bool bank = false)
    {
        foreach (var pad in Terraces(w,h,cost).Concat(Terraces(w,h,cost,emergency:true)))
        for (int i = 0; i < 10; i++)
        {
            int route = unchecked(seed + 16777619 * (100 + i));
            var graph = Plan(route,w,h,cost,pad,true,emergency:true,skew:i>=4,fan:true,bank:bank);
            bool Dry(TownRoad road)
            {
                Vector2 a = road.Points[0], b = road.Points[1];
                int steps = Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)*4));
                for (int n = 0; n <= steps; n++)
                {
                    Vector2 point = a.Lerp(b,n/(float)steps);
                    if (cost[(int)point.Y*w+(int)point.X] >= 20) return false;
                }
                return true;
            }
            if (graph.Roads.All(Dry)) yield return graph;
        }
    }

    // A river mouth may have room for one generous row of homes and a
    // shallow civic forecourt, but not two full rows of building plots.
    internal static IEnumerable<TownPlan> Quayside(int seed, int w, int h, float[] cost)
    {
        foreach (var pad in Terraces(w, h, cost, waterfront: true))
        for (int i = 0; i < 12; i++)
            yield return Plan(unchecked(seed + (150 + i) * 16777619), w, h, cost, pad, true, row: true);

        // A narrow north-south terrace can still fit two rows around
        // a small market when the main approach enters the square at its foot.
        foreach (var pad in Terraces(w, h, cost, emergency: true))
        for (int i = 0; i < 12; i++)
            yield return Plan(unchecked(seed + (190 + i) * 16777619), w, h, cost, pad, true, bank: true);
    }

    // At a river mouth the dry strip may only fit one civic frontage.
    // Two northern plots and a hall share a longitudinal street and a forecourt.
    internal static IEnumerable<TownPlan> Strand(int seed, int w, int h, float[] cost)
    {
        foreach (var pad in Terraces(w, h, cost, strand: true))
        for (int i = 0; i < 16; i++)
            yield return Plan(unchecked(seed + (220 + i) * 16777619), w, h, cost, pad, true, strand: true);
    }

    // Scan the dry heights with a monotone stack. Prefer broad contiguous
    // sites, but keep alternatives on another bank for external gate access.
    private static IEnumerable<Rect2I> Terraces(int w, int h, float[] cost, bool emergency = false, bool waterfront = false, bool strand = false)
    {
        var heights = new int[w + 1];
        var stack = new Stack<(int Left, int Height)>();
        var sites = new List<Rect2I>();
        for (int y = 0; y < h; y++)
        for (int x = 0; x <= w; x++)
        {
            int run = x == w || cost[y * w + x] >= 20 ? 0 : heights[x] + 1;
            heights[x] = run;
            int left = x;
            while (stack.TryPeek(out var last) && last.Height > run)
            {
                stack.Pop();
                left = last.Left;
                int siteWidth = x - left;
                bool standard = (siteWidth >= 19 && last.Height >= 20) || (siteWidth >= 12 && last.Height >= 39);
                bool qualifies = emergency
                    ? !standard && ((siteWidth >= 14 && last.Height >= 17) || (siteWidth >= 10 && last.Height >= 33))
                    : standard;
                if (strand ? siteWidth >= 12 && last.Height >= 26 : waterfront ? siteWidth >= 22 && last.Height >= 11 : qualifies) sites.Add(new Rect2I(left, y + 1 - last.Height, siteWidth, last.Height));
            }
            if (run > 0 && (stack.Count == 0 || stack.Peek().Height < run)) stack.Push((left, run));
        }
        var kept = new List<Rect2I>();
        foreach (var site in sites.OrderByDescending(s => s.Area))
        {
            if (kept.Any(k => k.Intersection(site).Area >= .86f * site.Area)) continue;
            kept.Add(site);
            yield return site;
            if (kept.Count == 4) yield break;
        }
    }

    private static TownPlan Plan(int seed, int w, int h, float[] cost, Rect2I pad, bool south, bool emergency = false, bool skew = false, bool fan = false, bool row = false, bool bank = false, bool strand = false)
    {
        var rng = new Random(seed);
        int cols = Math.Clamp(pad.Size.X / 14, 2, 5), rows = Math.Clamp(pad.Size.Y / 14, 2, 4);
        if (pad.Size.X < 19) { cols = 1; rows = 4; }
        if (emergency && pad.Size.X >= 14) { cols = 2; rows = 2; }
        if (fan) { cols = 2; rows = pad.Size.Y >= 35 ? 3 : 2; }
        if (row) { cols = 3; rows = 2; }
        if (bank) { cols = 2; rows = 2; }
        if (strand) { cols = 1; rows = 3; }
        float rim = row || bank || strand ? .51f : emergency ? .8f : 1.5f;
        int market = south ? rows - 1 : rows / 2, court = rng.Next(cols);
        var nodes = new Vector2[(rows + 1) * (cols + 1)];
        var roads = new List<TownRoad>();
        var blocks = new List<TownBlock>();
        int At(int x, int y) => y * (cols + 1) + x;
        float Bend(int n, int count, int size) => n == 0 || n == count ? 0 :
            (float)(rng.NextDouble() - .5) * Math.Clamp(size / (float)count - 8, skew ? 3 : 0, 4);
        void Link(int a, int b, TownRoadClass rank) =>
            roads.Add(new TownRoad(rank, a, b, [nodes[a], nodes[b]]));
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= cols; x++)
        {
            int i = At(x, y);
            nodes[i] = (Vector2)pad.Position + new Vector2(
                rim + (pad.Size.X - rim * 2) * x / cols + Bend(x, cols, pad.Size.X),
                rim + (pad.Size.Y - rim * 2) * y / rows + Bend(y, rows, pad.Size.Y));
            // Keep the lane on one cell centre, giving the non-plaza side more frontage.
            if (bank && x == 1) nodes[i].X = pad.Position.X + pad.Size.X / 2 + (court == 0 ? -.5f : .5f);
            if (row && y == 1)
                nodes[i].Y = pad.Position.Y + pad.Size.Y * (.56f + .03f * ((uint)seed % 4));
            if (fan)
            {
                float at = pad.Position.Y + rim + (pad.Size.Y - rim * 2) * y / rows;
                int band = Math.Max(2,pad.Size.Y / rows / 3);
                bool Clear(int column)
                {
                    for (int j = Math.Max(pad.Position.Y,(int)at-band); j < Math.Min(pad.End.Y,(int)at+band+1); j++)
                        if (cost[j*w+column] >= 20) return false;
                    return true;
                }
                int left = pad.Position.X, right = pad.End.X;
                while (left > 0 && Clear(left-1)) left--;
                while (right < w && Clear(right)) right++;
                float split = nodes[i].X;
                nodes[i] = new(Mathf.Lerp(left+rim,right-rim,x/(float)cols) + Bend(x,cols,right-left),at);
                // At a diagonal shore, flare the outside streets to match
                // the dry bank while keeping the internal lane on one column.
                if (bank && x == 1)
                    nodes[i].X = split + ((uint)seed % 5) - 2;
            }
            var transverse = y == market ? TownRoadClass.Arterial : TownRoadClass.Lane;
            var longitudinal = (fan ? x == 0 : x == cols / 2) ? TownRoadClass.Secondary : TownRoadClass.Lane;
            if (row)
            {
                // Short main approach opens onto a cross street below the houses.
                transverse = y == market ? TownRoadClass.Secondary : TownRoadClass.Lane;
                longitudinal = y == rows && x == 1 ? TownRoadClass.Arterial : TownRoadClass.Lane;
            }
            if (strand)
            {
                if (y > 0 && y < rows)
                    nodes[i].Y = pad.Position.Y + .5f + Mathf.Round((pad.Size.Y - 5 - ((uint)seed % 4)) * y / 2f);
                transverse = y == rows ? TownRoadClass.Arterial : TownRoadClass.Lane;
                if (y == 0) transverse = TownRoadClass.Secondary;
                longitudinal = TownRoadClass.Lane;
            }
            if (bank)
            {
                if (y == rows) transverse = TownRoadClass.Secondary;
                longitudinal = TownRoadClass.Lane;
            }
            if (x > 0) Link(i - 1, i, transverse);
            if (y > 0) Link(At(x, y - 1), i, longitudinal);
            if (x == 0 || y == 0) continue;
            Vector2[] face = [nodes[At(x - 1, y - 1)], nodes[At(x, y - 1)], nodes[i], nodes[i - 1]];
            float area = Math.Abs((face[2] - face[0]).Cross(face[3] - face[1])) * .5f;
            blocks.Add(new TownBlock(blocks.Count, face, area));
        }
        if (strand)
        {
            // Divide the broad northern row in two with a continuous service
            // alley. Split both transverse edges as well to keep real T nodes.
            float x = pad.Position.X + pad.Size.X / 2 + ((seed & 4) == 0 ? -.5f : .5f);
            int top = nodes.Length, foot = top + 1;
            nodes = [.. nodes, new Vector2(x, nodes[0].Y), new Vector2(x, nodes[2].Y)];
            for (int a = 0; a <= 2; a += 2)
            {
                roads.RemoveAll(r => r.StartNode == a && r.EndNode == a + 1);
                var rank = a == 0 ? TownRoadClass.Secondary : TownRoadClass.Lane;
                Link(a, top + a / 2, rank);
                Link(top + a / 2, a + 1, rank);
            }
            Link(top, foot, TownRoadClass.Lane);
            TownBlock Face(int id, int a, int b, int c, int d) =>
                new(id, [nodes[a], nodes[b], nodes[c], nodes[d]], (nodes[b].X - nodes[a].X) * (nodes[d].Y - nodes[a].Y));
            blocks[0] = Face(0, 0, top, foot, 2);
            blocks.Add(Face(blocks.Count, top, 1, 3, foot));
        }
        var center = (nodes[At(court, market)] + nodes[At(court + 1, market + 1)]) * .5f;
        TownExit[] exits = [new("west", nodes[At(0, market)]), new("east", nodes[At(cols, market)])];
        return new TownPlan(seed, center, w, h, cost, nodes, roads, blocks, exits);
    }
}
