using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

// Coordinates are ground pixels. Rendering, collision and diagnostics all use
// this one landing. The terrain under it remains water.
internal sealed record TownDock(Vector2I Approach, Vector2I Start, Vector2I End, int Width)
{
    public Vector2I Axis => (End - Start).Sign();
    public Vector2I Side => new(-Axis.Y, Axis.X);
    public int Length => Math.Abs(End.X - Start.X) + Math.Abs(End.Y - Start.Y);
    public Rect2I Deck
    {
        get
        {
            var half = Side.Abs() * (Width / 2);
            return new Rect2I(Start.Min(End) - half, (End - Start).Abs() + half * 2);
        }
    }

    public bool Supports(Vector2 p)
    {
        Vector2 delta = p - (Vector2)Start;
        float along = delta.Dot(Axis);
        return along >= 0 && along <= Length - 5 && Math.Abs(delta.Dot(Side)) <= Width / 2f - 6;
    }

    internal static TownDock[] Plan(ProceduralTownExperiment town)
    {
        const int tile = ProceduralTownExperiment.TilePixels;
        var plan = town.Streets;
        if (!plan.TerrainCost.Any(c => c >= 20f)) return [];
        var map = new Rect2I(0, 0, plan.Width * tile, plan.Height * tile);
        var houses = town.Layout.Buildings.SelectMany(b => b.FootprintCells).ToHashSet();
        var docks = new List<TownDock>();
        Vector2I[] axes = [Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down];
        bool Wet(Vector2I p) => plan.TerrainCost[p.Y / tile * plan.Width + p.X / tile] >= 20f;

        // Use actual termini, never an ordinary bend that happens to pass water.
        var ends = plan.Roads.Where(r => r.Class != TownRoadClass.Boundary)
            .SelectMany(r => new[] { (Node:r.StartNode, Other:r.EndNode), (Node:r.EndNode, Other:r.StartNode) })
            .GroupBy(e => e.Node).Where(g => g.Count() == 1).Select(g => g.First());
        foreach (var (node, other) in ends)
        {
            Vector2I tip = (Vector2I)(plan.Nodes[node] * tile).Round();
            Vector2 heading = (plan.Nodes[node] - plan.Nodes[other]).Normalized();
            foreach (var axis in axes.OrderByDescending(a => heading.Dot(a)))
            {
                if (heading.Dot(axis) < -.15f) continue;
                var side = new Vector2I(-axis.Y, axis.X);
                TownDock? dock = null;
                // First try a broad pier. Narrow inlets may fit a smaller jetty.
                foreach (int width in new[] { 80, 60, 48 })
                {
                    int first = int.MaxValue, deep = -1, last = -1;
                    for (int t = -64; t <= 300; t += 4)
                    {
                        var p = tip + axis * t;
                        var a = p - side * (width / 2);
                        var b = p + side * (width / 2);
                        if (!map.HasPoint(a) || !map.HasPoint(b))
                        {
                            if (t < 0) continue;
                            break;
                        }
                        bool any = false, all = true;
                        for (int across = -width / 2; across <= width / 2; across += 2)
                        {
                            bool water = Wet(p + side * across);
                            any |= water; all &= water;
                        }
                        if (any) first = Math.Min(first, t);
                        if (all && deep == -1) deep = t;
                        if (!all && deep != -1) break;
                        last = t;
                    }
                    if (first > 128 || deep < 0 || deep > 160 || last - deep < 44) continue;
                    var start = tip + axis * (first - 18);
                    var end = tip + axis * Math.Min(last - 10, deep + 148);
                    var candidate = new TownDock(tip, start, end, width);
                    var site = candidate.Deck.Expand(tip - side * 24).Expand(tip + side * 24);
                    if (!map.Encloses(site) || Wet(start) || docks.Any(d => d.Deck.Grow(40).Intersects(site))
                        || houses.Any(c => site.Intersects(new Rect2I(c * tile, Vector2I.One * tile)))) continue;
                    // The landward edge must support the full traveller, including
                    // the 8px walk grid's rounding. A dry center can sit exactly
                    // on a wet tile corner (seed 480038). Try another span/axis.
                    bool landingClear = true;
                    for (int back = 1; back <= 12; back++)
                    for (int lateral = -12; lateral <= 12; lateral += 12)
                    {
                        var foot = start - axis * back + side * lateral;
                        if (!map.HasPoint(foot) || Wet(foot) || houses.Contains(foot / tile))
                            landingClear = false;
                    }
                    if (!landingClear) continue;
                    dock = candidate;
                    break;
                }
                if (dock is null) continue;
                docks.Add(dock);
                break;
            }
        }
        return docks.ToArray();
    }
}
