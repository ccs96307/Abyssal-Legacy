using AbyssalLegacy.Application;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

// The workshop proposes exits on all four sides. Only the world knows which
// ones became gates or berths. Keep the original graph for parcel IDs and saves.
internal static class TownStreetFrontage
{
    internal static IEnumerable<Vector2> Destinations(SurfaceTownPlan plan)
    {
        var town = plan.Town;
        foreach (var path in plan.Approaches) yield return path[0] / 32;
        foreach (var dock in town.Docks) yield return (Vector2)dock.Approach / 32;
        if (town.Axis is { } frontage) yield return frontage.Court / 32;
        foreach (var home in town.Layout.Buildings)
            if (home.Entrance.RouteToRoad.Count > 0)
                yield return home.Entrance.RouteToRoad.Last() + Vector2.One * .5f;
        var built = town.Layout.Buildings.SelectMany(b => b.FootprintCells).ToHashSet();
        foreach (var alley in TownCourtPaving.Routes(town, built))
            yield return alley[^1] + Vector2.One * .5f;
    }

    internal static TownPlan Fit(SurfaceTownPlan plan)
    {
        var graph = plan.Town.Streets;
        var nodes = graph.Nodes.ToArray();
        var roads = graph.Roads;
        if (roads.Count == 0 || roads.Any(r => r.Points.Count != 2 || r.Class == TownRoadClass.Boundary))
            return graph;
        var edges = Enumerable.Range(0, nodes.Length).Select(_ => new List<int>()).ToArray();
        for (int i = 0; i < roads.Count; i++)
        {
            edges[roads[i].StartNode].Add(i);
            edges[roads[i].EndNode].Add(i);
        }
        var leaves = new Queue<int>(Enumerable.Range(0, nodes.Length).Where(i => edges[i].Count == 1));
        if (leaves.Count == 0) return graph;

        // Anchor to the same nearest point as the stone paving. Retain exact
        // mid-edge junctions and tie order. No parcel or house changes hands.
        var pins = new HashSet<int>();
        var uses = new Dictionary<int,List<Vector2>>();
        foreach (var p in Destinations(plan).Distinct())
        {
            float best = float.PositiveInfinity;
            int edge = 0;
            Vector2 meet = p;
            for (int i = 0; i < roads.Count; i++)
            {
                var at = Geometry2D.GetClosestPointToSegment(p, roads[i].Points[0], roads[i].Points[1]);
                float score = at.DistanceSquaredTo(p);
                if (score >= best) continue;
                best = score;
                edge = i;
                meet = at;
            }
            var road = roads[edge];
            if (meet.DistanceSquaredTo(nodes[road.StartNode]) < 1e-8f) pins.Add(road.StartNode);
            else if (meet.DistanceSquaredTo(nodes[road.EndNode]) < 1e-8f) pins.Add(road.EndNode);
            else
            {
                if (!uses.TryGetValue(edge, out var anchors)) uses.Add(edge, anchors = []);
                anchors.Add(meet);
            }
        }

        // Peeling leaves cannot change the closed block faces. Stop at the
        // first actual user, even on a long street with several door paths.
        var visible = roads.ToArray();
        bool changed = false;
        while (leaves.TryDequeue(out int leaf))
        {
            if (pins.Contains(leaf) || edges[leaf].Count != 1) continue;
            int i = edges[leaf][0];
            var road = visible[i];
            int other = road.StartNode == leaf ? road.EndNode : road.StartNode;
            if (uses.TryGetValue(i, out var anchors))
            {
                var end = anchors.MinBy(p => p.DistanceSquaredTo(nodes[leaf]));
                if (end.DistanceSquaredTo(nodes[other]) < 1e-8f) continue;
                nodes[leaf] = end;
                visible[i] = new(road.Class, road.StartNode, road.EndNode, [nodes[road.StartNode], nodes[road.EndNode]]);
                changed = true;
                continue;
            }
            edges[leaf].Clear();
            edges[other].Remove(i);
            if (edges[other].Count == 1) leaves.Enqueue(other);
            visible[i] = null!;
            changed = true;
        }
        if (!changed) return graph;
        return new(graph.Seed, graph.Center, graph.Width, graph.Height, graph.TerrainCost, nodes,
            visible.Where(r => r != null).ToArray(), graph.Blocks, graph.Exits) { PairedCourts = graph.PairedCourts };
    }
}
