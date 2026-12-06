using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private readonly List<Vector2> _seaCenters = [];
    private int _shoreSeed;

    private void ConfigureShore(int seed, IReadOnlyList<Vector2I>? seaRegions)
    {
        _shoreSeed = seed;
        if (_geography is not null) return;
        if (seaRegions is null)
        {
            if (_kind == "ocean") AddSeaCenter(_coordinate);
            if (_seaEdges.HasFlag(OverworldRegionExits.North)) AddSeaCenter(_coordinate + Vector2I.Up);
            if (_seaEdges.HasFlag(OverworldRegionExits.East)) AddSeaCenter(_coordinate + Vector2I.Right);
            if (_seaEdges.HasFlag(OverworldRegionExits.South)) AddSeaCenter(_coordinate + Vector2I.Down);
            if (_seaEdges.HasFlag(OverworldRegionExits.West)) AddSeaCenter(_coordinate + Vector2I.Left);
            return;
        }

        foreach (Vector2I sea in seaRegions)
        {
            var delta = sea - _coordinate;
            if (Math.Abs(delta.X) <= 1 && Math.Abs(delta.Y) <= 1) AddSeaCenter(sea);
        }
    }

    internal static Vector2 SeaCenter(Vector2I cell) => ((Vector2)cell + Vector2.One * .5f) * RegionPixelSize;

    private void AddSeaCenter(Vector2I cell) => _seaCenters.Add(SeaCenter(cell));

    private float SeaCoverage(Vector2 point) => _geography is not null
        ? _geography.OceanCoverage(point)
        : OceanCoverage(point, _shoreSeed, OceanDistance(point, _seaCenters));

    internal static float OceanDistance(Vector2 point, IReadOnlyList<Vector2> centers)
    {
        Vector2 half = RegionPixelSize * .5f;
        float distanceSquared = float.PositiveInfinity;
        foreach (var center in centers)
        {
            Vector2 outside = ((point - center).Abs() - half).Max(Vector2.Zero);
            distanceSquared = Math.Min(distanceSquared, outside.LengthSquared());
        }
        return Mathf.Sqrt(distanceSquared);
    }

    internal static float OceanCoverage(Vector2 point, int seed, float distance)
    {
        // A single field wraps the union of sea cells. World-space bends stay identical across seams.
        float phase = (seed & 1023) * .017f;
        float shore = 103f
            + 24f * Mathf.Sin(point.X * .0064f + point.Y * .0073f + phase)
            + 10f * Mathf.Sin(point.Y * .012f - point.X * .0105f + phase * .71f)
            + 2f * Mathf.Sin(point.X * .020f + point.Y * .014f);
        return Mathf.Clamp(.5f + (shore - distance) / 84f, 0, 1);
    }

    // Also used by smoke probes to test the exact shared border sample.
    public float OceanCoverageAt(Vector2 worldPosition) =>
        SeaCoverage((Vector2)_coordinate * RegionPixelSize + ToLocal(worldPosition));

    private void AssignOceanCollision()
    {
        if (_seaCenters.Count == 0 && _geography is null) return;
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            float sea = _collisionSamples is { } samples
                ? samples[y * RegionSizeCells.X + x].Sea
                : SeaCoverage(origin + new Vector2(x + .5f, y + .5f) * TileSize);
            if (sea < .5f) continue;
            _ground[x, y] = Ground.Ocean;
            _walkable[x, y] = false;
        }
    }

    private float LairCoverage(Vector2 local)
    {
        Vector2 p = (local - new Vector2(459, 325)) / new Vector2(397, 245);
        // Keep the stairs anchored, but weather the eastern scree into
        // different lobes and recesses. The ground fades at sector borders.
        p.Y += .18f * Mathf.Sin(p.X*4.1f + _lairPhase) * Mathf.SmoothStep(-.5f,.8f,p.X);
        float radius = p.Length();
        float contour = .047f * Mathf.Sin(local.X * .039f + local.Y * .022f)
            + .045f * Mathf.Sin(local.X * .018f - local.Y * .062f)
            + .034f * Mathf.Sin(local.Y * .027f);
        return Mathf.Clamp(.52f + (1f - radius + contour) * 3.0f, 0, 1);
    }
}
