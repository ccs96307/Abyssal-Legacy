using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

/// <summary>Seed-stable drainage routes shared by every streamed surface sector.</summary>
public sealed partial class SurfaceRivers
{
    public const float SectorWidth = 960f;
    public const float SectorHeight = 640f;
    private const float Step = 96f;
    private const float BucketSize = 320f;
    private const float BucketPadding = 64f;
    private readonly List<RiverRoute> _routes = new();
    private readonly List<Vector2> _protectedCenters;
    private readonly Dictionary<(int X, int Y), List<(RiverRoute Route, int Segment)>> _segmentBuckets = new();
    private readonly List<SurfaceRiverCrossing> _crossings = new();
    private readonly Vector2I _camp;

    public IReadOnlyList<IReadOnlyList<Vector2>> Paths => _routes.Select(route => (IReadOnlyList<Vector2>)route.Points).ToArray();
    public IReadOnlyList<SurfaceRiverCrossing> Crossings => _crossings;

    public SurfaceRivers(SurfaceGeography geography, IEnumerable<Vector2I>? protectedSiteCells = null)
    {
        ArgumentNullException.ThrowIfNull(geography);
        var sites = (protectedSiteCells ?? Array.Empty<Vector2I>()).ToArray();
        _camp = new Vector2I(4, 3) + geography.CampaignOffset;
        _protectedCenters = sites
            .Select(cell => new Vector2((cell.X + .5f) * SectorWidth, (cell.Y + .5f) * SectorHeight)).ToList();
        if (geography.IsLarge)
        {
            var starter = new SurfaceRivers(new SurfaceGeography(geography.Seed),
                sites.Select(cell => cell - geography.CampaignOffset)
                    .Where(cell => cell.X >= 0 && cell.X < SurfaceGeography.WorldWidth
                        && cell.Y >= 0 && cell.Y < SurfaceGeography.WorldHeight));
            var origin = (Vector2)geography.CampaignOffset * new Vector2(SectorWidth, SectorHeight);
            foreach (var route in starter._routes)
                _routes.Add(route with { Points = route.Points.Select(point => point + origin).ToList() });
            if (geography.CoupledWater is { } water) AddCoupledRiverReaches(geography, water);
            else PlanContinentalDrainage(geography);
        }
        else
        {
            foreach (var start in FindSources(geography))
            {
                var path = FindRoute(geography, start);
                if (path.Count < 8) continue;
                float index = _routes.Count;
                _routes.Add(new RiverRoute(path, index == 0 ? 60f : 54f, index == 0 ? 82f : 70f));
                if (_routes.Count == 2) break;
            }
        }
        BuildSegmentBuckets();
        PlanCrossings(geography);
    }

    public static SurfaceRivers Build(SurfaceGeography geography, IEnumerable<Vector2I>? protectedSiteCells = null) =>
        new(geography, protectedSiteCells);

    /// <summary>Distance and coverage of the nearest channel at a world pixel point.</summary>
    public SurfaceRiverSample Sample(Vector2 worldPoint)
    {
        int bucketX = Mathf.FloorToInt(worldPoint.X / BucketSize);
        int bucketY = Mathf.FloorToInt(worldPoint.Y / BucketSize);
        if (!_segmentBuckets.TryGetValue((bucketX, bucketY), out var candidates))
            return new SurfaceRiverSample(float.PositiveInfinity, 0, 0);
        float nearest = float.PositiveInfinity;
        float width = 0, union = 0;
        foreach (var candidate in candidates)
        {
            var route = candidate.Route;
            int i = candidate.Segment;
            float distance = DistanceToSegment(worldPoint, route.Points[i], route.Points[i + 1]);
            float progress = (i + .5f) / (route.Points.Count - 1);
            float segmentWidth = Mathf.Lerp(route.SourceWidth, route.MouthWidth, progress);
            if (route.Widths is { } widths)
            {
                var a = route.Points[i];
                var tangent = route.Points[i + 1] - a;
                float t = Mathf.Clamp((worldPoint - a).Dot(tangent) / Math.Max(1f, tangent.LengthSquared()), 0f, 1f);
                segmentWidth = Mathf.Lerp(widths[i], widths[i + 1], t);
                float radius = segmentWidth * .5f;
                union = Math.Max(union, 1f - Mathf.SmoothStep(radius - 2f, radius + 10f, distance));
            }
            if (distance >= nearest) continue;
            nearest = distance;
            width = segmentWidth;
        }
        if (!float.IsFinite(nearest)) return new SurfaceRiverSample(float.PositiveInfinity, 0, 0);
        float half = width * .5f;
        float coverage = 1f - Mathf.SmoothStep(half - 2f, half + 10f, nearest);
        return new SurfaceRiverSample(nearest, width, Mathf.Clamp(Math.Max(coverage, union), 0, 1));
    }

    // Signed distance to the wet boundary and a local downstream bearing for the
    // streamed artwork. Blend nearby tangents so bends do not shear the current.
    // Simulation and saved channels continue to use Sample's coverage threshold.
    internal (float Bank, Vector2 Flow) RenderSample(Vector2 point)
    {
        var key = (Mathf.FloorToInt(point.X / BucketSize), Mathf.FloorToInt(point.Y / BucketSize));
        if (!_segmentBuckets.TryGetValue(key, out var candidates))
            return (-32f, Vector2.Zero);

        float nearest = float.PositiveInfinity, bank = -32f, union = -32f;
        Vector2 flow = Vector2.Zero;
        foreach (var (route, i) in candidates)
        {
            var a = route.Points[i];
            var tangent = route.Points[i + 1] - a;
            float t = Mathf.Clamp((point - a).Dot(tangent) / Math.Max(.001f, tangent.LengthSquared()), 0f, 1f);
            float distance = point.DistanceTo(a + tangent * t);
            float width = route.Widths is { } widths
                ? Mathf.Lerp(widths[i], widths[i + 1], t)
                : Mathf.Lerp(route.SourceWidth, route.MouthWidth, (i + .5f) / (route.Points.Count - 1));
            // SmoothStep(radius - 2, radius + 10) reaches 0.5 at radius + 4.
            float inside = width * .5f + 4f - distance;
            if (distance < nearest) { nearest = distance; bank = inside; }
            if (route.Widths is not null) union = Math.Max(union, inside);
            float weight = Mathf.Clamp((inside + 30f) / 60f, 0f, 1f);
            if (weight > 0f) flow += tangent.Normalized() * (weight * weight);
        }
        return (Math.Max(bank, union), flow.Normalized());
    }

    private void BuildSegmentBuckets()
    {
        foreach (var route in _routes)
        for (int segment = 0; segment + 1 < route.Points.Count; segment++)
        {
            Vector2 a = route.Points[segment], b = route.Points[segment + 1];
            float pad = Math.Max(route.SourceWidth, route.MouthWidth) * .5f + BucketPadding;
            int minX = Mathf.FloorToInt((Math.Min(a.X, b.X) - pad) / BucketSize);
            int maxX = Mathf.FloorToInt((Math.Max(a.X, b.X) + pad) / BucketSize);
            int minY = Mathf.FloorToInt((Math.Min(a.Y, b.Y) - pad) / BucketSize);
            int maxY = Mathf.FloorToInt((Math.Max(a.Y, b.Y) + pad) / BucketSize);
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                if (!_segmentBuckets.TryGetValue((x, y), out var bucket)) _segmentBuckets[(x, y)] = bucket = new();
                bucket.Add((route, segment));
            }
        }
    }

    private void PlanCrossings(SurfaceGeography geography)
    {
        var sectorSize = new Vector2(SectorWidth, SectorHeight);
        foreach (var route in _routes)
        {
            if (route.Points.Count < 4 || (route.Widths is not null && (route.Points.Count < 21 || route.MouthWidth < 54f))) continue;
            int middle = route.Points.Count / 2;
            foreach (int i in Enumerable.Range(1, route.Points.Count - 3).OrderBy(i => Math.Abs(i - middle)))
            {
                Vector2 center = route.Points[i].Lerp(route.Points[i + 1], .5f);
                Vector2 bank = (route.Points[i + 1] - route.Points[i]).Normalized().Orthogonal();
                var sector = (Vector2I)(center / sectorSize).Floor();
                if (sector == _camp || _crossings.Any(crossing => crossing.Sector == sector)) continue;
                var interior = new Rect2((Vector2)sector * sectorSize, sectorSize).Grow(-24);
                bool placed = false;
                foreach (float reach in new[] { 105f, 89f, 75f })
                {
                    Vector2 first = center - bank * reach, second = center + bank * reach;
                    if (!interior.HasPoint(first) || !interior.HasPoint(second)
                        || geography.OceanCoverage(first) > .17f || geography.OceanCoverage(second) > .17f
                        || geography.LakeCoverage(first) > .17f || geography.LakeCoverage(second) > .17f
                        || Sample(first).IsRiver || Sample(second).IsRiver) continue;
                    _crossings.Add(new SurfaceRiverCrossing(sector, first, second));
                    placed = true;
                    break;
                }
                if (placed) break;
            }
        }
    }

    private List<Vector2> FindSources(SurfaceGeography geography)
    {
        var candidates = new List<(Vector2 Point, float Height)>();
        // Search the interior landmass at fixed world coordinates, independent of chunk load order.
        for (float y = 260; y < 4220; y += Step)
        for (float x = 260; x < 8380; x += Step)
        {
            var point = new Vector2(x, y);
            if (geography.OceanCoverage(point) > .02f || NearProtected(point) || IsCoastal(point, geography)) continue;
            float elevation = geography.Elevation(point);
            if (elevation >= .40f) candidates.Add((point, elevation));
        }
        candidates.Sort((a, b) => b.Height.CompareTo(a.Height));
        var result = new List<Vector2>();
        foreach (var item in candidates)
        {
            if (result.Any(other => other.DistanceTo(item.Point) < 1050f)) continue;
            result.Add(item.Point);
            if (result.Count == 18) break;
        }
        return result;
    }

    private static bool IsCoastal(Vector2 point, SurfaceGeography geography)
    {
        // Sources must lie inland, so routes have room to cross uplands and plains before meeting the sea.
        for (int radius = 480; radius <= 960; radius += 240)
        for (int direction = 0; direction < 8; direction++)
        {
            float angle = Mathf.Tau * direction / 8f;
            if (geography.OceanCoverage(point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius) > .48f) return true;
        }
        return false;
    }

    private List<Vector2> FindRoute(SurfaceGeography geography, Vector2 start)
    {
        var origin = Grid(start);
        var frontier = new PriorityQueue<Vector2I, float>();
        var costs = new Dictionary<Vector2I, float> { [origin] = 0 };
        var previous = new Dictionary<Vector2I, Vector2I>();
        frontier.Enqueue(origin, 0);
        Vector2I? finish = null;
        int visited = 0;
        Vector2I[] directions = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)];
        while (frontier.Count > 0 && visited++ < 12000)
        {
            var current = frontier.Dequeue();
            var point = Point(current);
            if (geography.OceanCoverage(point) > .48f) { finish = current; break; }
            foreach (var dir in directions)
            {
                var next = current + dir;
                var nextPoint = Point(next);
                if (nextPoint.X < 30 || nextPoint.Y < 30 || nextPoint.X > 8610 || nextPoint.Y > 4450 || NearProtected(nextPoint)) continue;
                float from = geography.Elevation(point), to = geography.Elevation(nextPoint);
                float stepLength = dir.X != 0 && dir.Y != 0 ? 1.4142f : 1f;
                // Downhill is cheap; modestly uphill detours are allowed around closed basins.
                float edgeCost = stepLength * (1f + Math.Max(0, to - from) * 15f + Math.Max(0, to - .42f) * .65f);
                float cost = costs[current] + edgeCost;
                if (costs.TryGetValue(next, out float old) && cost >= old) continue;
                costs[next] = cost;
                previous[next] = current;
                float heuristic = (nextPoint - new Vector2(4320, 2240)).Length() / Step * .001f;
                frontier.Enqueue(next, cost + heuristic);
            }
        }
        if (finish is null) return new List<Vector2>();
        var route = new List<Vector2>();
        var cursor = finish.Value;
        route.Add(Point(cursor));
        while (cursor != origin && previous.TryGetValue(cursor, out var before)) { cursor = before; route.Add(Point(cursor)); }
        route.Reverse();
        // Remove grid angularity while preserving source and sea mouth.
        for (int pass = 0; pass < 2 && route.Count > 5; pass++)
        {
            var smooth = new List<Vector2>(route.Count) { route[0] };
            for (int i = 1; i + 1 < route.Count; i++) smooth.Add(route[i - 1] * .25f + route[i] * .5f + route[i + 1] * .25f);
            smooth.Add(route[^1]);
            route = smooth;
        }
        // Bend the broad reaches around alternating banks without moving the source
        // or mouth, or pushing a sweep through the surrounding protected ground.
        var meanders = new List<Vector2>(route.Count) { route[0] };
        float riverLength = 0;
        float phase = (geography.Seed & 255) * .017f;
        for (int i = 1; i + 1 < route.Count; i++)
        {
            Vector2 point = route[i];
            riverLength += point.DistanceTo(route[i - 1]);
            Vector2 bank = (route[i + 1] - route[i - 1]).Normalized().Orthogonal();
            float envelope = Math.Min(1f, Math.Min(i, route.Count - 1 - i) / 3f);
            float offset = (Mathf.Sin(riverLength / 163f + phase) * 79f
                + Mathf.Sin(riverLength / 86f) * 28f) * envelope;
            Vector2 bent = point + bank * offset;
            if (NearProtected(bent) || geography.OceanCoverage(bent) > .40f) bent = point;
            meanders.Add(bent);
        }
        meanders.Add(route[^1]);
        return meanders;
    }

    private bool NearProtected(Vector2 p)
    {
        // Keep the fixed camp and its eastbound 4,3 -> 5,3 departure clear.
        var camp = new Rect2(4f * SectorWidth, 3f * SectorHeight, SectorWidth, SectorHeight);
        if (camp.Grow(48).HasPoint(p) || (p.X > 4.05f * SectorWidth && p.X < 5.1f * SectorWidth
            && Math.Abs(p.Y - 3.5f * SectorHeight) < 130f)) return true;
        return _protectedCenters.Any(center => p.DistanceTo(center) < 260f);
    }
    private static Vector2I Grid(Vector2 p) => new(Mathf.RoundToInt(p.X / Step), Mathf.RoundToInt(p.Y / Step));
    private static Vector2 Point(Vector2I p) => (Vector2)p * Step;
    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var delta = b - a;
        float t = delta.LengthSquared() <= .001f ? 0 : Mathf.Clamp((p - a).Dot(delta) / delta.LengthSquared(), 0, 1);
        return p.DistanceTo(a + delta * t);
    }

    private sealed record RiverRoute(List<Vector2> Points, float SourceWidth, float MouthWidth, List<float>? Widths = null);
}

public readonly record struct SurfaceRiverSample(float Distance, float Width, float Coverage)
{
    public bool IsRiver => Coverage > .01f;
}

public readonly record struct SurfaceRiverCrossing(Vector2I Sector, Vector2 FirstBank, Vector2 SecondBank);
