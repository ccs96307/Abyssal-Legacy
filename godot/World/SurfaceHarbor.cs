using AbyssalLegacy.Application;
using Godot;
using System;
using System.Linq;

namespace AbyssalLegacy;

// The planning grid includes a dry setback around water. A real jetty must
// reach the water itself. Do not change roads, buildings or the workshop mask.
internal static class SurfaceHarbor
{
    internal static float Water(OverworldState world, Vector2 origin, Vector2 p)
    {
        Vector2 at = origin + TownProjection.Ground(p) * SurfaceTownPlan.Scale;
        return Math.Max(Math.Max(world.Geography!.OceanCoverage(at), world.Geography.LakeCoverage(at)),
            world.Rivers?.Sample(at).Coverage ?? 0);
    }

    internal static ProceduralTownExperiment Fit(OverworldState world, Vector2 origin,
        ProceduralTownExperiment town, bool saved = false, TownSpan[]? crossings = null)
    {
        var streets = town.Streets;
        if (world.Geography == null || !streets.TerrainCost.Any(c => c >= 20)) return town;
        float Depth(Vector2I p) => Water(world, origin, p);
        bool Anchored(TownDock d) => !(crossings?.Any(s => s.Deck.Grow(116).Intersects(
            new Rect2(TownProjection.Ground(d.Deck.Position) * SurfaceTownPlan.Scale,
                TownProjection.Ground(d.Deck.Size) * SurfaceTownPlan.Scale))) ?? false)
            && Depth(d.Start) < .46f
            && Depth(d.End - d.Axis * 16) >= .56f && Depth(d.End) >= .56f;
        if (saved && town.Docks.All(Anchored)) return town;
        var good = town.Docks.Where(Anchored).ToList();
        if (good.Count == town.Docks.Length && good.Count != 0) return town;

        var bounds = new Rect2I(0, 0, streets.Width * 32, streets.Height * 32);
        var houses = town.Layout.Buildings.SelectMany(b => b.FootprintCells).ToHashSet();
        Vector2I[] axes = [Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down];
        var roads = streets.Roads.Where(r => r.Class != TownRoadClass.Boundary).ToArray();
        var tips = roads.SelectMany(r => new[] { r.StartNode, r.EndNode })
            .GroupBy(n => n).Where(g => g.Count() == 1).Select(g => streets.Nodes[g.Key]);
        // Prefer road termini. A short dedicated spur from a street is the fallback.
        var candidates = tips.Concat(roads.SelectMany(r => r.Points))
            .Select(p => (Vector2I)(p * 32).Round()).Distinct();
        int[] shifts = [0, -18, 18];
        int[] widths = [76, 60];
        TownDock? best = null;
        float bestScore = float.NegativeInfinity;
        foreach (var tip in candidates)
        foreach (var axis in axes)
        foreach (int lateralShift in shifts)
        {
            var side = new Vector2I(-axis.Y, axis.X);
            var from = tip + side * lateralShift;
            int shore = -1;
            for (int t = 0; t <= 524; t += 16)
            {
                var at = from + axis * t;
                if (!bounds.HasPoint(at) || houses.Contains(at / 32)) break;
                int costIndex = at.Y / 32 * streets.Width + at.X / 32;
                if (streets.TerrainCost[costIndex] >= 20 && Depth(at) >= .50f)
                { shore = t; break; }
            }
            if (shore < 32) continue;
            foreach (int width in widths)
            {
                var start = from + axis * Math.Max(0, shore - 60);
                // The jetty needs a dry landing and a submerged berth. Test all
                // three lanes. Stop before the opposite bank of a narrow river.
                float Minimum(Vector2I p) => Math.Min(Depth(p), Math.Min(
                    Depth(p + side * (width / 3)), Depth(p - side * (width / 3))));
                var last = -1;
                for (int t = shore; t <= shore + 112; t += 8)
                {
                    var at = from + axis * t;
                    if (!bounds.HasPoint(at + axis * 10) || Depth(at) < .50f) break;
                    if (Minimum(at) >= .56f) last = t;
                }
                if (last < shore + 32) continue;
                var d = new TownDock(tip, start, from + axis * last, width);
                var site = d.Deck.Expand(tip - side * 28).Expand(tip + side * 28);
                if (!bounds.Encloses(site) || !Anchored(d) ||
                    good.Any(other => other.Deck.Grow(64).Intersects(site)) ||
                    houses.Any(c => site.Grow(5).Intersects(new Rect2I(c * 32, Vector2I.One * 32)))) continue;
                bool clear = true;
                for (int t = 0; t <= (start - from).Length(); t += 8)
                    for (int lateral = -20; lateral <= 20; lateral += 20)
                        if (Depth(from + axis*t + side*lateral) >= .48f) clear = false;
                if (!clear) continue;
                // Prefer an open view and entry normal to the bank. A grazing
                // landing can sample wet at the tip but look stranded on sand.
                var edge = from + axis * shore;
                float across = Depth(edge + axis * 12) - Depth(edge - axis * 12);
                float sideways = Math.Abs(Depth(edge + side * 12) - Depth(edge - side * 12));
                float normal = across / Math.Max(.001f, across + sideways);
                var view = d.Deck.Grow(8);
                bool behindRoof = houses.Any(c => view.Intersects(
                    new Rect2I(c * 32 - new Vector2I(6, 224), new Vector2I(44, 256))));
                float score = normal * 120f + (last - shore) * .62f - shore * .15f
                    - Math.Abs(lateralShift) - (behindRoof ? 200 : 0);
                if (score > bestScore) { bestScore = score; best = d; }
                break;
            }
        }
        if (best != null) good.Add(best);
        return town with { Docks = good.ToArray() };
    }
}
