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

    // An ancient cut terrace, twin crystal seams or branching lava tongues.
    // All three share the landing, not the footprint. Signed distances are
    // sampled into the ground mask once and reused for prop and step tests.
    private float LairCoverage(Vector2 local)
    {
        float lean = _lairLean;
        Vector2 d = (local - new Vector2(248, 256)).Abs();
        float shoulder = Mathf.Max(d.X-146, Mathf.Max(d.Y-155, (d.X+d.Y-249)*.707f));
        float x = local.X-310, y = local.Y-298;
        float shape;
        if (_form == LairForm.Vault)
        {
            // Main nave, chamfered apse and an offset transverse wing.
            float ax = Mathf.Abs(x-128-46*lean), ay = Mathf.Abs(y-16);
            shape = Mathf.Max(ax-230, Mathf.Max(ay-102,(ax+ay-287)*.707f));
            shape = Mathf.Min(shape, Mathf.Max(ax-96, Mathf.Abs(y-36*lean)-191));
        }
        else
        {
            float side = lean < 0 ? -1f : 1f;
            float across = side*y;
            if (_form == LairForm.Geode)
            {
                float point = Mathf.Abs(across-.30f*x+77);
                shape = Mathf.Max((point+.19f*Mathf.Abs(x-165))-122, x-422-60*lean);
                float fan = Mathf.Abs(across+.45f*x-98);
                shape = Mathf.Min(shape, Mathf.Max((fan+.27f*Mathf.Abs(x-110))-110,x-310+61*lean));
            }
            else
            {
                float flow = across-56*Mathf.Sin(x*.012f+_lairPhase);
                shape = Mathf.Max(Mathf.Abs(flow-.22f*x)-137+.20f*x, x-420+76*lean);
                shape = Mathf.Min(shape, Mathf.Max(Mathf.Abs(across+.39f*x)-89+.12f*x,x-341-56*lean));
            }
            shape = Mathf.Max(shape,-x-55);
        }
        // Carry the rock beneath relics that would otherwise float on grass.
        if (RelicBounds != null)
            foreach (var perch in RelicBounds)
            {
                var q = (local - new Vector2(perch.GetCenter().X,perch.End.Y-15)).Abs();
                shape = Mathf.Min(shape,Mathf.Max(q.X-perch.Size.X*.62f,
                    Mathf.Max(q.Y-39,(q.X+q.Y-78)*.707f)));
            }
        // Narrow rock fingers tie each relic perch back into the court. Their
        // endpoints and unit vectors are cached at placement time, so this
        // per-pixel mask path stays to dot products and max operations.
        foreach (var outgrowth in _lairOutgrowths)
        {
            Vector2 delta = local - outgrowth.Start;
            float along = delta.Dot(outgrowth.Direction);
            float across = Mathf.Abs(delta.X * outgrowth.Direction.Y - delta.Y * outgrowth.Direction.X);
            float finger = Mathf.Max(-along, Mathf.Max(along - outgrowth.Length, across - 25f));
            shape = Mathf.Min(shape, finger);
        }
        float erosion = Mathf.Sin(local.X*.039f+local.Y*.022f+_lairPhase)
                      + .72f*Mathf.Sin(local.X*.018f-local.Y*.062f);
        float edge = Mathf.Min(shoulder, shape) + erosion*(_form==LairForm.Vault ? 3f : 11f);
        return Mathf.Clamp(.60f-edge/78f,0,1);
    }
}
