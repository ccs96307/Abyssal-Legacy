using System;
using System.Linq;
using AbyssalLegacy;
using Godot;

namespace AbyssalLegacy.Tests;

public partial class LairSurvey : RefCounted
{
    // Return the actual intermediate street, ordered from its inland gate.
    // Only needed by the two-edge approach fixture.
    public Vector2[] BendPath(int seed)
    {
        var w = OverworldState.Create(seed);
        var points = w.Roads.Single(r=>r.Id=="trail-dragon").Points;
        Vector2I bend = points[1];
        var path = OverworldRegionVisual.PlanTrail(bend,SurfaceRegionPlan.Kind(w,bend),seed,
            SurfaceRegionPlan.RoadExits(w,bend),SurfaceRegionPlan.SeaEdges(w,bend),w.Camp,w.Geography,w.Rivers,false);
        var route = path.Segments.Select(line=>line.A).Append(path.Segments[^1].B).ToArray();
        var middle = OverworldRegionVisual.RegionPixelSize*.5f;
        Vector2 normal = points[0]-bend;
        if ((route[0]-middle).Dot(normal) < (route[^1]-middle).Dot(normal)) Array.Reverse(route);
        return route;
    }

    public string Check(int seed)
    {
        var w = OverworldState.Create(seed);
        var p = w.DragonLair.Position;
        int Distance(Rect2I a) => Math.Max(Math.Abs(Math.Clamp(p.X,a.Position.X,a.End.X-1)-p.X),
            Math.Abs(Math.Clamp(p.Y,a.Position.Y,a.End.Y-1)-p.Y));
        var nearest = w.Towns.Select(t => (t.Id, d: Distance(SurfaceRegionPlan.Territory(w,t.Id)
                ?? new Rect2I(t.Position,Vector2I.One))))
            .Append(("camp", Distance(new Rect2I(w.Camp,Vector2I.One)))).OrderBy(x => x.Item2).First();
        GD.Print($"SITE {seed} {p.X} {p.Y} {nearest.Item1} {nearest.Item2} {w.RoadExitsAt(p)}");
        var exit = (int)w.RoadExitsAt(p);
        if (nearest.Item2 < 3 || exit == 0 || (exit & (exit-1)) != 0)
            return $"FAIL: crowded or through road {seed}";
        if (w.MonsterPacks.Any(m => m.Position == w.WatchSector))
            return $"FAIL: pack inside watch sector {seed}";
        var visual = new OverworldRegionVisual(p, "dragon_lair", seed, SurfaceRegionPlan.RoadExits(w,p),
            SurfaceRegionPlan.SeaEdges(w,p), campCell: w.Camp, geography: w.Geography, rivers: w.Rivers);
        try
        {
            if (visual.RelicBounds is not { Count: 3 } relics || !visual.IsWalkableCell(new(7,7)))
                return $"FAIL: incomplete lair or blocked threshold {seed}";
            for (int a = 0; a < relics.Count; a++)
            for (int b = a + 1; b < relics.Count; b++)
                if (relics[a].Intersects(relics[b])) return $"FAIL: relics overlap {seed}";
            var rock = CheckRelicRockConnections(visual, relics, seed);
            if (rock != "PASS") return rock;
            var path = OverworldRegionVisual.PlanTrail(p,"dragon_lair",seed,SurfaceRegionPlan.RoadExits(w,p),
                SurfaceRegionPlan.SeaEdges(w,p),w.Camp,w.Geography,w.Rivers);
            var result = CheckLane(visual,path.Segments,seed);
            if (result != "PASS") return result;
            GD.Print($"RELICS {seed} {visual.GetMeta("lair_form")} " + string.Join(" ",relics));
        }
        finally { visual.Free(); }
        w.Visit(p);
        w.Visit(w.Camp);
        w.Visit(p);
        string json = w.ToJson();
        if (!OverworldState.TryFromJson(json,out var saved) || saved!.DragonLairLocation != p
            || !saved.Visited.SequenceEqual(w.Visited) || saved.VisitedCount != w.VisitedCount
            || saved.WatchSector != w.WatchSector || saved.RoadExitsAt(p) != w.RoadExitsAt(p)
            || !saved.Roads.SelectMany(r => r.Points).SequenceEqual(w.Roads.SelectMany(r => r.Points)))
            return $"FAIL: stored lair route changed {seed}";
        if (w.WatchSector is { } old)
        {
            var data = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
            data.Remove("lairSpur");
            if (!OverworldState.TryFromJson(data.ToJsonString(),out var legacy)
                || legacy!.DragonLairLocation != old || legacy.WatchSector != null
                || !legacy.Roads.SelectMany(r => r.Points)
                    .SequenceEqual(w.Roads.Where(r => r.Id != "trail-dragon").SelectMany(r => r.Points))
                || w.Towns.Any(t => SurfaceRegionPlan.Territory(w,t.Id) != SurfaceRegionPlan.Territory(legacy,t.Id)))
                return $"FAIL: legacy terrain anchor or settlement moved {seed}";
        }
        return "PASS";
    }

    private static string CheckRelicRockConnections(OverworldRegionVisual visual, System.Collections.Generic.List<Rect2> relics, int seed)
    {
        using var ground = visual.GetNode<Sprite2D>("ContinuousGround").Texture.GetImage();
        if (ground == null || ground.IsEmpty()) return $"FAIL: missing lair mask {seed}";

        // A connected apron may bend. Flood four-neighbour texels from the
        // stairs, rather than assuming every relic lies on a straight spoke.
        // This checks the dry rock field before water and shader compositing.
        const int step = OverworldRegionVisual.MaskStep;
        int w = ground.GetWidth(), h = ground.GetHeight();
        var seen = new bool[w*h];
        var queue = new System.Collections.Generic.Queue<int>();
        void Visit(int x, int y)
        {
            int i = y*w+x;
            if ((uint)x >= w || (uint)y >= h || seen[i] || ground.GetPixel(x,y).A < .55f) return;
            seen[i] = true;
            queue.Enqueue(i);
        }
        Visit(224/step,261/step);
        while (queue.TryDequeue(out int i))
        {
            int x = i%w, y = i/w;
            Visit(x-1,y); Visit(x+1,y); Visit(x,y-1); Visit(x,y+1);
        }
        foreach (var relic in relics)
        {
            int x = (int)(relic.GetCenter().X/step), y = (int)((relic.End.Y-15)/step);
            if ((uint)x >= w || (uint)y >= h || !seen[y*w+x])
                return $"FAIL: lair rock disconnected from relic {relic} seed {seed}";
        }
        return "PASS";
    }

    public string CheckWesternGates()
    {
        // Natural placement strongly favours the other three directions.
        for (int seed=1; seed<=24; seed++)
        {
            var gates = OverworldRegionExits.West;
            var region = new OverworldRegionVisual(new(11,11),"dragon_lair",seed,gates);
            try
            {
                var path = OverworldRegionVisual.PlanTrail(new(11,11),"dragon_lair",seed,gates,OverworldRegionExits.None,null);
                var result = CheckLane(region,path.Segments,seed);
                if (result != "PASS") return result;
            }
            finally { region.Free(); }
        }
        return "PASS";
    }

    private static string CheckLane(OverworldRegionVisual visual,
        System.Collections.Generic.List<OverworldRegionVisual.TrailSegment> segments, int seed)
    {
        if (segments.Count == 0 || segments[^1].B != new Vector2(224,268))
            return $"FAIL: route stops short of stairs {seed}";
        foreach (var line in segments)
        {
            int steps = Math.Max(1,Mathf.CeilToInt(line.A.DistanceTo(line.B)/8));
            for (int j=0; j<=steps; j++)
            foreach (var pad in new[] {Vector2.Zero, Vector2.Left, Vector2.Right, Vector2.Up, Vector2.Down})
            {
                var at = line.A.Lerp(line.B,j/(float)steps) + pad*12;
                var cell = (Vector2I)(at/32).Floor();
                if (cell.X>=0 && cell.X<30 && cell.Y>=0 && cell.Y<20 && !visual.IsWalkableCell(cell))
                    return $"FAIL: blocked trail {seed} at {at}";
            }
        }
        return "PASS";
    }
}
