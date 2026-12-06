using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public sealed partial class OverworldState
{
    // The old campaign anchor participates in generation of rivers, trails
    // and town territories. Keep that geography stable, then extend its road
    // tree by one or two edges. Only new worlds opt in. Saved spurs never reroll.
    private sealed record LairRoute(int JunctionX, int JunctionY, int X, int Y,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? From = null);
    private LairRoute? _lairRoute;
    internal Vector2I? WatchSector { get; private set; }
    private static readonly Vector2I[] Steps = [Vector2I.Up, Vector2I.Left, Vector2I.Right, Vector2I.Down];

    private void PlanLair()
    {
        if (GeographyVersion < 6) return;
        Rect2I[] buffers = Towns.Select(t => (SurfaceRegionPlan.Territory(this,t.Id)
            ?? new Rect2I(t.Position,Vector2I.One)).Grow(2)).Append(new Rect2I(Camp,Vector2I.One).Grow(2)).ToArray();
        bool Crowded(Vector2I p) => buffers.Any(b => b.HasPoint(p));
        var legacy = DragonLair.Position;
        if (!Crowded(legacy) && _roadEdges.Count(e => e.First == legacy || e.Second == legacy) == 1) return;
        var busy = GeographicSites.Select(s => s.Position).Concat(BanditSites.Select(b => b.Position))
            .Concat(MonsterPacks.Select(m => m.Position)).Append(Megabeast.Position).Append(legacy).ToHashSet();
        var queue = new Queue<Vector2I>();
        var reached = new HashSet<Vector2I> { Camp };
        queue.Enqueue(Camp);
        while (queue.TryDequeue(out var p))
            foreach (var step in Steps)
                if (_roadEdges.Contains(RoadEdge(p, p + step)) && reached.Add(p + step))
                    queue.Enqueue(p + step);

        var options = from junction in reached
                      where !busy.Contains(junction)
                      from step in Steps
                      let end = junction + step
                      where CellAt(end) is { Passable: true } && !busy.Contains(end)
                        && !Crowded(end) && RoadExitsAt(end) == OverworldRoadExits.None
                      // Prefer a nearby upland cave approached from the south
                      // or east. The cave mouth occupies the north-west quarter.
                      orderby Math.Abs(Manhattan(Camp,end) - 9)
                        + (CellAt(end)!.Biome == OverworldBiome.Highland ? 0 : 3)
                        + (step == Vector2I.Left || step == Vector2I.Up ? 0 : 6),
                        RoadTieBreak(junction,end), end.Y, end.X, junction.Y, junction.X
                      select (junction, end);
        foreach (var (junction, end) in options)
        {
            if (!HasDryPassage(junction,end) || !ClearLair(end)) continue;
            if (!UseLairRoute(new LairRoute(junction.X,junction.Y,end.X,end.Y))) continue;
            return;
        }
        // A crowded valley may have no room immediately beside a road.
        // Extend from the reachable tree by a dry intermediate sector.
        foreach (var start in reached.OrderBy(p=>Manhattan(Camp,p)).ThenBy(p=>p.Y).ThenBy(p=>p.X))
        foreach (var first in Steps)
        {
            var bend = start+first;
            if (!IsInBounds(bend) || CellAt(bend) is not { Passable: true } || busy.Contains(start) || busy.Contains(bend) || IsSettlementTerritory(bend)
                || !IsDrySite(bend) || RoadExitsAt(bend) != OverworldRoadExits.None
                || !HasDryPassage(start,bend)) continue;
            foreach (var second in Steps)
            {
                var end = bend+second;
                if (!IsInBounds(end) || end == start || Crowded(end) || busy.Contains(end) || !IsDrySite(end)
                    || RoadExitsAt(end) != OverworldRoadExits.None || !ClearLair(end) || !DryBend(start,bend,end)) continue;
                if (UseLairRoute(new(bend.X,bend.Y,end.X,end.Y,start.Y*GridSize.X+start.X))) return;
            }
        }
        // Keep a valid legacy site when the road component is too small.
    }

    private bool DryBend(Vector2I start, Vector2I bend, Vector2I end)
    {
        OverworldRegionExits Exit(Vector2I p) => p.X < bend.X ? OverworldRegionExits.West :
            p.X > bend.X ? OverworldRegionExits.East : p.Y < bend.Y ? OverworldRegionExits.North : OverworldRegionExits.South;
        var plan = OverworldRegionVisual.PlanTrail(bend, SurfaceRegionPlan.Kind(this,bend), Seed,
            Exit(start)|Exit(end), SurfaceRegionPlan.SeaEdges(this,bend),Camp, Geography,Rivers,false);
        var size = OverworldRegionVisual.RegionPixelSize;
        foreach (var line in plan.Segments)
        {
            int count = Mathf.CeilToInt(line.A.DistanceTo(line.B)/16);
            Vector2 side = (line.B-line.A).Normalized().Orthogonal()*38;
            for (int j=0; j<=count; j++)
            for (int k=-1; k<=1; k++)
            {
                var local = line.A.Lerp(line.B,j/(float)Math.Max(count,1))+side*k;
                if (!Geography!.SupportsSite(bend,local/size)
                    || Rivers?.Sample((Vector2)bend*size+local).Coverage > .1f) return false;
            }
        }
        return plan.Segments.Count > 0 && HasDryPassage(bend,end);
    }

    private bool ClearLair(Vector2I sector)
    {
        for (int y = 0; y <= 20; y++)
        for (int x = 0; x <= 30; x++)
        {
            var offset = new Vector2(x/30f,y/20f);
            var pixel = ((Vector2)sector + offset) * new Vector2(960,640);
            if (!Geography!.SupportsSite(sector,offset) || Rivers?.Sample(pixel).Coverage > .1f)
                return false;
        }
        return true;
    }

    private bool UseLairRoute(LairRoute route)
    {
        Vector2I junction = new(route.JunctionX,route.JunctionY), end = new(route.X,route.Y);
        if (GeographyVersion < 6 || !IsInBounds(junction) || CellAt(end) is not { Passable: true }
            || Manhattan(junction,end) != 1 || !HasDryPassage(junction,end)
            || (RoadExitsAt(junction) == OverworldRoadExits.None) != route.From.HasValue || RoadExitsAt(end) != OverworldRoadExits.None
            || end == Camp || BanditSiteAt(end) != null || GeographicSites.Any(s => s.Position == end)
            || !Geography!.SupportsSite(end, new Vector2(.25f,.425f))
            || SurfaceRegionPlan.SettlementAt(this,end) != null || IsSettlementTerritory(end))
            return false;
        Vector2I[] points = [junction,end];
        if (route.From is int index)
        {
            Vector2I start = new(index%GridSize.X,index/GridSize.X);
            if (!IsInBounds(start) || start == end || Manhattan(start,junction) != 1
                || RoadExitsAt(start) == OverworldRoadExits.None || !IsDrySite(junction)
                || IsSettlementTerritory(junction) || !HasDryPassage(start,junction)) return false;
            points = [start,junction,end];
            AddRoadEdge(start,junction);
        }
        _lairRoute = route;
        WatchSector = DragonLair.Position;
        DragonLair = DragonLair with { Position = end };
        AddRoadEdge(junction,end);
        _roads = [.. _roads, new OverworldRoad("trail-dragon", points)];
        return true;
    }
}
