using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private readonly List<Vector2> _seaCenters = [];
    private float _shorePhase;

    private void ConfigureShore(int seed, IReadOnlyList<Vector2I>? seaRegions)
    {
        _shorePhase = (seed & 1023) * .017f;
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

    private void AddSeaCenter(Vector2I cell) =>
        _seaCenters.Add(((Vector2)cell + Vector2.One * .5f) * RegionPixelSize);

    private float SeaCoverage(Vector2 point)
    {
        if (_seaCenters.Count == 0) return 0;
        Vector2 half = RegionPixelSize * .5f;
        float distanceSquared = float.PositiveInfinity;
        foreach (var center in _seaCenters)
        {
            Vector2 d = (point - center).Abs() - half;
            var outside = new Vector2(Mathf.Max(d.X, 0), Mathf.Max(d.Y, 0));
            distanceSquared = Math.Min(distanceSquared, outside.LengthSquared());
        }

        // A single field wraps the union of sea cells, including diagonals.
        // World-space bends and rounded corners are identical in both chunks.
        float shore = 109f
            + 21f * Mathf.Sin(point.X * .0107f + point.Y * .0121f + _shorePhase)
            + 9f * Mathf.Sin(point.Y * .026f - point.X * .023f + _shorePhase * .71f)
            + 6f * Mathf.Sin(point.X * .043f + point.Y * .029f);
        return Mathf.Clamp(.5f + (shore - Mathf.Sqrt(distanceSquared)) / 84f, 0, 1);
    }

    // Also used by smoke probes to test the exact shared border sample.
    public float OceanCoverageAt(Vector2 worldPosition) =>
        SeaCoverage((Vector2)_coordinate * RegionPixelSize + ToLocal(worldPosition));

    private void AssignOceanCollision()
    {
        if (_seaCenters.Count == 0) return;
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            Vector2 position = origin + new Vector2(x + .5f, y + .5f) * TileSize;
            if (SeaCoverage(position) < .5f) continue;
            _ground[x, y] = Ground.Ocean;
            _walkable[x, y] = false;
        }
    }

    private static float LairCoverage(Vector2 local)
    {
        Vector2 p = (local - new Vector2(459, 325)) / new Vector2(397, 245);
        float radius = p.Length();
        float contour = .047f * Mathf.Sin(local.X * .039f + local.Y * .022f)
            + .045f * Mathf.Sin(local.X * .018f - local.Y * .062f)
            + .034f * Mathf.Sin(local.Y * .027f);
        return Mathf.Clamp(.52f + (1f - radius + contour) * 3.0f, 0, 1);
    }
}
