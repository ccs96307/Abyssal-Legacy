using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public sealed partial class SurfaceRivers
{
    private static readonly Vector2I[] DrainNeighbors =
        [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

    private void AddCoupledRiverReaches(SurfaceGeography geography, CoupledHydrology water)
    {
        float Width(float runoff) => Mathf.Clamp(37f + Mathf.Sqrt(runoff) * 2.1f, 42f, 126f);
        Vector2 Point(int i) => new((i % geography.Width + .5f) * SectorWidth,
            (i / geography.Width + .5f) * SectorHeight);

        foreach (var reach in water.Reaches)
        {
            float startWidth = Width(reach.Discharges[0]);
            var trace = new List<Vector2> { Point(reach.Cells[0]) };
            var widths = new List<float> { startWidth };
            for (int i = 1; i < reach.Cells.Length; i++)
            {
                int from = reach.Cells[i - 1], to = reach.Cells[i];
                var a = Point(from);
                var b = Point(to);
                var axis = a.DirectionTo(b).Orthogonal();
                float phase = ((unchecked(from * 131 + to * 719 + geography.Seed)) & 1023) * .013f;
                float fromWidth = Width(reach.Discharges[i - 1]), toWidth = Width(reach.Discharges[i]);
                for (int j = 1; j <= 6; j++)
                {
                    float t = j / 6f;
                    var straight = a.Lerp(b, t);
                    float bend = Mathf.Sin(t * Mathf.Pi) * (Mathf.Sin(t * 5.4f + phase) * 114f);
                    var curved = straight + axis * bend;
                    trace.Add(j == 6 || geography.OceanCoverage(curved) > .49f ? straight : curved);
                    widths.Add(Mathf.Lerp(fromWidth, toWidth, t));
                }
            }
            _routes.Add(new RiverRoute(trace, startWidth, widths[^1], widths));
        }
    }

    private void PlanContinentalDrainage(SurfaceGeography geography)
    {
        int width = geography.Width, height = geography.Height;
        int count = width * height;
        var elevation = new float[count];
        var sea = new bool[count];
        var cost = new float[count];
        var parent = new int[count];
        var distance = new int[count];
        Array.Fill(cost, float.PositiveInfinity);
        Array.Fill(parent, -1);
        Vector2 step = new(SectorWidth, SectorHeight);
        Vector2I Sector(int index) => new(index % width, index / width);
        Vector2 Point(int index) => ((Vector2)Sector(index) + Vector2.One * .5f) * step;
        bool InStarter(Vector2I sector) => new Rect2I(geography.CampaignOffset - Vector2I.One * 2,
            new Vector2I(SurfaceGeography.WorldWidth + 4, SurfaceGeography.WorldHeight + 4)).HasPoint(sector);

        for (int index = 0; index < count; index++)
        {
            var point = Point(index);
            sea[index] = geography.OceanCoverage(point) >= .5f;
            if (!sea[index]) elevation[index] = geography.Elevation(point);
        }

        // Flood inland from coast cells so lakes and mountain basins cannot create drainage loops.
        var pending = new PriorityQueue<int, (float Cost, int Index)>();
        for (int index = 0; index < count; index++)
        {
            if (!sea[index]) continue;
            Vector2I at = Sector(index);
            foreach (var direction in DrainNeighbors)
            {
                var near = at + direction;
                if (near.X < 0 || near.Y < 0 || near.X >= width || near.Y >= height || sea[near.Y * width + near.X]) continue;
                cost[index] = 0;
                pending.Enqueue(index, (0, index));
                break;
            }
        }
        while (pending.TryDequeue(out int current, out var priority))
        {
            if (priority.Cost > cost[current]) continue;
            var at = Sector(current);
            foreach (var direction in DrainNeighbors)
            {
                var near = at + direction;
                if (near.X < 0 || near.Y < 0 || near.X >= width || near.Y >= height || InStarter(near)) continue;
                int neighbor = near.Y * width + near.X;
                if (sea[neighbor]) continue;
                float next = priority.Cost + 1f + Math.Max(0, elevation[current] - elevation[neighbor]) * 11f;
                if (next >= cost[neighbor]) continue;
                cost[neighbor] = next;
                parent[neighbor] = current;
                distance[neighbor] = distance[current] + 1;
                pending.Enqueue(neighbor, (next, neighbor));
            }
        }

        const int district = 30;
        var used = new HashSet<int>();
        for (int top = 0; top < height; top += district)
        for (int left = 0; left < width; left += district)
        {
            int source = -1;
            float best = 0;
            for (int y = top; y < Math.Min(height, top + district); y++)
            for (int x = left; x < Math.Min(width, left + district); x++)
            {
                int index = y * width + x;
                if (distance[index] < 5 || distance[index] > 34 || used.Contains(index)) continue;
                float score = elevation[index] + Math.Min(12, distance[index]) * .012f;
                if (score <= best) continue;
                best = score;
                source = index;
            }
            if (source < 0) continue;
            var course = new List<int>();
            for (int at = source; at >= 0; at = parent[at]) course.Add(at);
            int overlaps = 0;
            foreach (int index in course)
                if (used.Contains(index)) overlaps++;
            if (overlaps * 2 >= course.Count) continue;
            var points = new List<Vector2> { Point(course[0]) };
            for (int i = 0; i + 1 < course.Count; i++)
            {
                Vector2 begin = Point(course[i]), end = Point(course[i + 1]);
                Vector2 bank = (end - begin).Normalized().Orthogonal();
                for (int sample = 1; sample <= 5; sample++)
                {
                    float t = sample / 5f;
                    Vector2 point = begin.Lerp(end, t);
                    if (sample < 5)
                    {
                        float bend = Mathf.Sin((i + t) * 2.4f + (source & 255) * .017f) * Mathf.Sin(t * Mathf.Pi) * 86f;
                        Vector2 curved = point + bank * bend;
                        if (geography.OceanCoverage(curved) < .48f) point = curved;
                    }
                    points.Add(point);
                }
            }
            foreach (int index in course) used.Add(index);
            _routes.Add(new RiverRoute(points, 50, 107));
        }
    }
}
