using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public sealed partial class OverworldState
{
    // The old campaign anchor participates in generation of rivers, trails
    // and town territories. Keep that geography stable, then extend its road
    // tree by one edge. Only new worlds opt in. Saved spurs never reroll.
    private sealed record LairRoute(int JunctionX, int JunctionY, int X, int Y);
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
        // Keep a valid legacy site when the road component is too small.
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
            || RoadExitsAt(junction) == OverworldRoadExits.None || RoadExitsAt(end) != OverworldRoadExits.None
            || end == Camp || BanditSiteAt(end) != null || GeographicSites.Any(s => s.Position == end)
            || !Geography!.SupportsSite(end, new Vector2(.25f,.425f))
            || SurfaceRegionPlan.SettlementAt(this,end) != null || IsSettlementTerritory(end))
            return false;
        _lairRoute = route;
        WatchSector = DragonLair.Position;
        DragonLair = DragonLair with { Position = end };
        AddRoadEdge(junction,end);
        _roads = [.. _roads, new OverworldRoad("trail-dragon", [junction,end])];
        return true;
    }
}
