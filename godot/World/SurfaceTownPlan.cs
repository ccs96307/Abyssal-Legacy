using AbyssalLegacy.Application;
using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace AbyssalLegacy;

// A town owns a continuous coordinate system. Chunk boundaries only partition
// its ground texture. Keep the workshop door/hero ratio (.95/.82).
internal sealed record SurfaceTownPlan(Rect2I Territory, ProceduralTownExperiment Town, List<Vector2[]> Approaches)
{
    internal static readonly Vector2I Slice = new(26 * 32, 25 * 22);
    internal static readonly Vector2 Scale = OverworldRegionVisual.RegionPixelSize / (Vector2)Slice;
    internal Vector2I Origin => Territory.Position * (Vector2I)OverworldRegionVisual.RegionPixelSize;

    internal static SurfaceTownPlan? Make(OverworldState world, OverworldTown town, Rect2I area,
        ProceduralTownExperiment? stored, Vector2[] gates)
    {
        if (stored != null) return new(area, stored, Join(stored, gates) ?? []);
        int w = area.Size.X * 26, h = area.Size.Y * 25;
        var terrain = new float[w * h];
        Vector2 origin = (Vector2)area.Position * OverworldRegionVisual.RegionPixelSize;
        var geo = world.Geography!;
        // Sample in campaign pixels. Never reroll the coast to make a plan fit.
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var point = origin + new Vector2((x + .5f) * 32, (y + .5f) * 22) * Scale;
                float water = Math.Max(geo.OceanCoverage(point), geo.LakeCoverage(point));
                water = Math.Max(water, world.Rivers?.Sample(point).Coverage ?? 0);
                terrain[y * w + x] = water >= .18f ? 40 : 1 + water * 14 + Math.Abs(geo.Elevation(point)) * .35f;
            }
        int seed = unchecked(world.Seed ^ town.Position.X * 73856093 ^ town.Position.Y * 19349663);
        foreach (var graph in Candidates(seed, w, h, terrain))
        {
            var layout = ProceduralTownParcels.Generate(graph);
            if (layout.Buildings.Count < 3 || !layout.Validation.IsValid) continue;
            var candidate = new ProceduralTownExperiment(graph, layout);
            if (ProceduralTownAudit.Verify(candidate).Count != 0 ||
               TownCivicAxis.Select(layout) is not { } axis) continue;
            candidate = candidate with { Layout = axis.Assign(layout), Axis = axis };
            if (Join(candidate, gates) is not { } paths) continue;
            return new(area, SurfaceHarbor.Fit(world, origin, candidate with { Docks = TownDock.Plan(candidate) }), paths);
        }
        return null;
    }

    private static IEnumerable<TownPlan> Candidates(int seed, int w, int h, float[] terrain)
    {
        for (int attempt = 0; attempt < 10 && w >= 52 && h >= 50; attempt++)
        {
            int route = unchecked(seed + attempt * 16777619);
            yield return (route & 3) == 0
                ? ProceduralTownRoads.GenerateCourtyardVariant(route, w, h, terrain)
                : ProceduralTownRoads.Generate(route, w, h, terrain);
        }
        foreach (var graph in CompactTownStreets.Candidates(seed, w, h, terrain))
            yield return graph;
    }

    // Match the exact exit pixels used on the wilderness side of each boundary.
    internal static Vector2[] Gates(OverworldState world, Rect2I area)
    {
        var gates = new List<Vector2>();
        Vector2 size = OverworldRegionVisual.RegionPixelSize;
        for (int y = area.Position.Y; y < area.End.Y; y++)
            for (int x = area.Position.X; x < area.End.X; x++)
            {
                var region = new Vector2I(x, y);
                var exits = (OverworldRegionExits)world.RoadExitsAt(region);
                if (exits == 0) continue;
                var trace = OverworldRegionVisual.PlanTrail(region, "town", world.Seed, exits,
                    OverworldRegionExits.None, world.Camp, world.Geography).Segments;
                foreach (var segment in trace)
                    foreach (var p in new[] { segment.A, segment.B })
                    {
                        var local = (Vector2)(region - area.Position) * size + p;
                        if (local.X != 0 && local.Y != 0 && local.X != size.X * area.Size.X && local.Y != size.Y * area.Size.Y) continue;
                        gates.Add(TownProjection.UnprojectGround(local / Scale));
                    }
            }
        return gates.Distinct().ToArray();
    }

    private static readonly Vector2I[] Directions = [Vector2I.Left,Vector2I.Up,Vector2I.Right,Vector2I.Down,
        new(-1,-1),new(1,-1),new(-1,1),new(1,1)];

    internal static List<Vector2[]>? Join(ProceduralTownExperiment town, Vector2[] gates)
    {
        var paths = new List<Vector2[]>();
        var plan = town.Streets;
        var built = town.Layout.Buildings.SelectMany(b => b.FootprintCells).ToHashSet();
        var street = plan.Roads.Where(r => r.Class != TownRoadClass.Boundary)
            .SelectMany(r => r.Points).GroupBy(p => (Vector2I)p.Floor()).ToDictionary(g => g.Key, g => g.First() * 32);
        // Straight market streets store only junctions. Let an incoming road
        // meet the middle of a block without changing the parcel geometry.
        if (plan.Roads.All(r => r.Class != TownRoadClass.Boundary && r.Points.Count() == 2))
            foreach (var road in plan.Roads)
            {
                var a = road.Points.First();
                var b = road.Points.Last();
                int steps = Mathf.CeilToInt(a.DistanceTo(b) * 2);
                for (int i = 1; i < steps; i++)
                {
                    var p = a.Lerp(b, i / (float)steps);
                    street.TryAdd((Vector2I)p.Floor(), p * 32);
                }
            }
        bool Dry(Vector2I c) => (uint)c.X < plan.Width && (uint)c.Y < plan.Height
            && plan.TerrainCost[c.Y * plan.Width + c.X] < 20 && !built.Contains(c);
        foreach (var gate in gates)
        {
            var first = ((Vector2I)(gate / 32).Floor()).Clamp(Vector2I.Zero, new Vector2I(plan.Width - 1, plan.Height - 1));
            if (!Dry(first)) return null;
            var back = new Dictionary<Vector2I, Vector2I> { { first, first } };
            var q = new Queue<Vector2I>();
            q.Enqueue(first);
            bool joined = false;
            while (q.TryDequeue(out var cell))
            {
                if (street.TryGetValue(cell, out var endpoint))
                {
                    var path = new List<Vector2> { endpoint };
                    for (var p = cell; p != first; p = back[p]) path.Add(((Vector2)p + Vector2.One * .5f) * 32);
                    path.Add(gate);
                    paths.Add(path.ToArray());
                    joined = true;
                    break;
                }
                foreach (var step in Directions)
                {
                    var n = cell + step;
                    if (!Dry(n) || !Dry(new(n.X, cell.Y)) || !Dry(new(cell.X, n.Y)) || !back.TryAdd(n, cell)) continue;
                    q.Enqueue(n);
                }
            }
            if (!joined) return null;
        }
        return paths;
    }
}
