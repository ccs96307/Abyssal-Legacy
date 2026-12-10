using AbyssalLegacy.Application;
using Godot;
using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;

namespace AbyssalLegacy;

// A town owns a continuous coordinate system. Chunk boundaries only partition
// its ground texture. Keep the workshop door/hero ratio (.95/.82).
internal sealed record SurfaceTownPlan(Rect2I Territory, ProceduralTownExperiment Town, List<Vector2[]> Approaches)
{
    private TownPlan? _streets;
    internal TownPlan PublicStreets => _streets ??= TownStreetFrontage.Fit(this);
    internal List<TownSpan> Bridges { get; init; } = [];
    internal static readonly Vector2I Slice = new(26 * 32, 25 * 22);
    internal static readonly Vector2 Scale = OverworldRegionVisual.RegionPixelSize / (Vector2)Slice;
    internal Vector2I Origin => Territory.Position * (Vector2I)OverworldRegionVisual.RegionPixelSize;

    internal static SurfaceTownPlan? Make(OverworldState world, OverworldTown town, Rect2I area,
        ProceduralTownExperiment? stored, Vector2[] gates, CancellationToken cancellation = default)
    {
        if (stored != null) return RestoreAccess(world, area, stored, gates);
        int w = area.Size.X * 26, h = area.Size.Y * 25;
        var terrain = new float[w * h];
        Vector2 origin = (Vector2)area.Position * OverworldRegionVisual.RegionPixelSize;
        var geo = world.Geography!;
        // Sample in campaign pixels. Never reroll the coast to make a plan fit.
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var point = origin + new Vector2((x + .5f) * 32, (y + .5f) * 22) * Scale;
                float water = geo.OceanCoverage(point);
                // The planner only distinguishes wet cells from graded land.
                // Once any earlier source crosses the wet threshold, later water
                // fields cannot change the result and can be skipped exactly.
                if (water < .18f) water = Math.Max(water, geo.LakeCoverage(point));
                if (water < .18f) water = Math.Max(water, world.Rivers?.Sample(point).Coverage ?? 0);
                terrain[y * w + x] = water >= .18f ? 40 : 1 + water * 14 + Math.Abs(geo.Elevation(point)) * .35f;
            }
        int seed = unchecked(world.Seed ^ town.Position.X * 73856093 ^ town.Position.Y * 19349663);
        return Fit(Candidates(seed, w, h, terrain), world, area, gates, cancellation)
            ?? Fit(CompactTownStreets.CoastalFans(seed, w, h, terrain), world, area, gates, cancellation)
            ?? Fit(CompactTownStreets.Quayside(seed, w, h, terrain), world, area, gates, cancellation)
            ?? Fit(CompactTownStreets.CoastalFans(seed, w, h, terrain, bank: true), world, area, gates, cancellation)
            ?? Fit(CompactTownStreets.Strand(seed, w, h, terrain), world, area, gates, cancellation);
    }

    private static SurfaceTownPlan? Fit(IEnumerable<TownPlan> candidates, OverworldState world, Rect2I area, Vector2[] gates, CancellationToken cancellation)
    {
        Vector2 origin = (Vector2)area.Position * OverworldRegionVisual.RegionPixelSize;
        var separated = new List<ProceduralTownExperiment>();
        foreach (var graph in candidates)
        {
            cancellation.ThrowIfCancellationRequested();
            var layout = ProceduralTownParcels.Generate(graph);
            if (layout.Buildings.Count < 3 || !layout.Validation.IsValid) continue;
            var candidate = new ProceduralTownExperiment(graph, layout);
            if (ProceduralTownAudit.Verify(candidate).Count != 0 ||
               TownCivicAxis.Select(layout) is not { } axis) continue;
            candidate = candidate with { Layout = axis.Assign(layout), Axis = axis };
            if (Join(candidate, gates) is not { } paths)
            {
                separated.Add(candidate);
                continue;
            }
            return new(area, SurfaceHarbor.Fit(world, origin, candidate with { Docks = TownDock.Plan(candidate) }), paths);
        }
        // Preserve every existing dry layout before trying river crossings.
        foreach (var townPlan in separated)
        {
            cancellation.ThrowIfCancellationRequested();
            if (Connect(world, area, townPlan, gates) is { } joined)
            {
                var harbor = SurfaceHarbor.Fit(world, origin, townPlan with { Docks = TownDock.Plan(townPlan) },
                    crossings: joined.Bridges.ToArray());
                return joined with { Town = harbor };
            }
        }
        return null;
    }

    // New towns require all gates. On a saved layout a single obsolete
    // crossing must not erase the other approaches or move occupied homes.
    internal static SurfaceTownPlan RestoreAccess(OverworldState world, Rect2I area,
        ProceduralTownExperiment stored, Vector2[] gates)
    {
        var linked = Connect(world, area, stored, gates);
        if (linked is null)
        {
            linked = new(area, stored, []);
            var accepted = new List<Vector2>();
            foreach (var gate in gates)
            {
                // Recheck the whole subset so shared spans and bridge
                // separation still obey the normal routing rules.
                if (Connect(world, area, stored, [.. accepted, gate]) is not { } next) continue;
                linked = next;
                accepted.Add(gate);
            }
        }
        if (stored.Docks.Length == 0 || linked.Bridges.Count == 0) return linked;
        var harbor = SurfaceHarbor.Fit(world, linked.Origin, stored, saved: true, crossings: linked.Bridges.ToArray());
        return linked with { Town = harbor };
    }

    internal static SurfaceTownPlan? Connect(OverworldState world, Rect2I area,
        ProceduralTownExperiment plan, Vector2[] gates)
    {
        if (Join(plan, gates) is { } dry) return new(area, plan, dry);
        var crossing = new TownRiverAccess(world, area, plan);
        return Join(plan, gates, crossing) is { } connected
            ? new(area, plan, connected) { Bridges = crossing.Spans } : null;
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
                    OverworldRegionExits.None, world.Camp, world.Geography, world.Rivers, includeCrossings: false).Segments;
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

    private static List<Vector2[]>? Join(ProceduralTownExperiment town, Vector2[] gates, TownRiverAccess? river = null)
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
        void InsetBoundaryRun(List<Vector2> path, Vector2 gate, Vector2I first, Dictionary<Vector2I, TownSpan> jumps)
        {
            // The first row is only 16px from the texture edge.
            // Bring long parallel stretches inside so their 24px
            // paving and curb are not cut off by the sector seam.
            var normal = gate.X < 1 ? Vector2.Right : gate.X >= plan.Width * 32 - 1
                ? Vector2.Left : gate.Y < 1 ? Vector2.Down : Vector2.Up;
            int start = path.Count;
            while (start > 1 && (path[start - 1] - gate).Dot(normal) < 24) start--;
            bool clear = path.Count - start >= 3 && (path[start - 1] - gate).Dot(normal) >= 32;
            for (int i = start; i < path.Count && clear; i++)
            {
                var here = (Vector2I)(path[i] / 32).Floor();
                clear = Dry(here + (Vector2I)normal) && Dry(here + (Vector2I)normal * 2)
                    && !jumps.ContainsKey(here) && !jumps.ContainsKey((Vector2I)(path[i - 1] / 32).Floor());
            }
            if (clear && Dry(first + (Vector2I)normal))
            {
                for (int i = start; i < path.Count; i++) path[i] += normal * 32;
                path.Add(gate + normal * 28);
            }
        }
        foreach (var gate in gates)
        {
            var first = ((Vector2I)(gate / 32).Floor()).Clamp(Vector2I.Zero, new Vector2I(plan.Width - 1, plan.Height - 1));
            Vector2 landing = gate;
            if (!Dry(first))
            {
                if (river == null || !river.Gate(gate, out landing)) return null;
                first = (Vector2I)(landing / 32).Floor();
                if (!Dry(first)) return null;
            }
            bool triedPocket = landing != gate;
            var back = new Dictionary<Vector2I, Vector2I> { { first, first } };
            var q = new Queue<Vector2I>();
            q.Enqueue(first);
            bool joined = false;
            var jumps = new Dictionary<Vector2I, TownSpan>();
            var shore = new List<Vector2I>();
            while (true)
            {
                if (!q.TryDequeue(out var cell))
                {
                    // Flood the dry component completely before considering a bridge.
                    if (river == null) break;
                    foreach (var bank in shore)
                    foreach (var (other, span) in river.Crossings(bank))
                        if (Dry(other) && back.TryAdd(other, bank))
                        {
                            jumps.Add(other, span);
                            q.Enqueue(other);
                        }
                    shore.Clear();
                    if (q.Count == 0)
                    {
                        // Dry edge pockets can be narrower than the margin
                        // required by an interior bridge. Try a gate-aligned
                        // span only after exhausting the reachable banks.
                        if (triedPocket || !river.Gate(gate, out landing, pocket: true)) break;
                        triedPocket = true;
                        first = (Vector2I)(landing / 32).Floor();
                        if (!Dry(first)) break;
                        back.Clear();
                        jumps.Clear();
                        back[first] = first;
                        q.Enqueue(first);
                    }
                    continue;
                }
                if (street.TryGetValue(cell, out var endpoint))
                {
                    var path = new List<Vector2> { endpoint };
                    for (var p = cell; p != first; p = back[p])
                    {
                        path.Add(((Vector2)p + Vector2.One * .5f) * 32);
                        if (jumps.TryGetValue(p, out var span) && !river!.Accept(span)) return null;
                    }
                    if (jumps.Count > 0) path.Add(((Vector2)first + Vector2.One * .5f) * 32);
                    if (landing != gate) path.Add(landing);
                    if (landing == gate && path.Count >= 4) InsetBoundaryRun(path, gate, first, jumps);
                    path.Add(gate);
                    paths.Add(path.ToArray());
                    // Other roads on this bank can share the same bridge.
                    if (river != null)
                        foreach (var p in path)
                        {
                            var key = (Vector2I)(p / 32).Floor();
                            if (Dry(key)) street.TryAdd(key, p);
                        }
                    joined = true;
                    break;
                }
                if (river != null) shore.Add(cell);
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
