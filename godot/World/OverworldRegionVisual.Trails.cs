using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private readonly List<TrailSegment> _trail = [];
    internal readonly record struct TrailSegment(Vector2 A, Vector2 B, bool BridgeApproach = false, bool VillageLane = false);
    private Vector2 _trailHub;
    private bool _neckMultiwayJunction;

    private const float TrailHalfWidth = 25f;
    private const float TrailEdgeFeather = 24f;
    private const float JunctionHalfWidth = 21f;
    private const float JunctionNeckRadius = 30f;
    private const float JunctionBlendRadius = 54f;

    private void PlanTrail(int seed, Vector2I? campCell)
    {
        var plan = PlanTrail(_coordinate, _kind, seed, _openExits, _seaEdges, campCell, _geography, _rivers);
        _trail.Clear();
        _trail.AddRange(plan.Segments);
        _trailHub = plan.Hub;
        _neckMultiwayJunction = plan.IsJunction;
    }

    /// <summary>
    /// Plans the canonical local trail geometry for a region. World map and
    /// terrain systems should use this method instead of reproducing the curves.
    /// Coordinates in the returned segments are region-local pixels.
    /// </summary>
    internal static (List<TrailSegment> Segments, Vector2 Hub, bool IsJunction) PlanTrail(
        Vector2I coordinate, string kind, int seed, OverworldRegionExits openExits,
        OverworldRegionExits seaEdges, Vector2I? campCell, SurfaceGeography? geography = null, SurfaceRivers? rivers = null, bool includeCrossings = true)
    {
        (OverworldRegionExits Flag, Vector2I Step)[] sides = [
            (OverworldRegionExits.North, Vector2I.Up),
            (OverworldRegionExits.East, Vector2I.Right),
            (OverworldRegionExits.South, Vector2I.Down),
            (OverworldRegionExits.West, Vector2I.Left),
        ];
        var entrances = new List<(Vector2 Point, Vector2 Inward)>();
        foreach (var (flag, step) in sides)
        {
            if (!openExits.HasFlag(flag) || (kind == "coast" && seaEdges.HasFlag(flag))) continue;
            var edgeOwner = step.X + step.Y < 0 ? coordinate + step : coordinate;
            bool horizontal = step.X != 0;
            uint edge = VegetationHash(edgeOwner.X, edgeOwner.Y, seed, horizontal ? 0x2F12u : 0xAA10u);
            float offset = Mathf.Lerp(.375f, .625f, UnitFloat(edge));
            if (horizontal && edgeOwner == campCell) offset = 375f / RegionPixelSize.Y;
            if (geography is not null) offset = geography.TrailCrossing(edgeOwner, horizontal, offset);
            if (!float.IsFinite(offset)) continue;
            if (geography != null && rivers != null && edgeOwner != campCell)
                offset = FitRiverShoulder(edgeOwner, horizontal, geography, rivers, offset);
            Vector2 point = horizontal
                ? new Vector2(step.X > 0 ? RegionPixelSize.X : 0, RegionPixelSize.Y * offset)
                : new Vector2(RegionPixelSize.X * offset, step.Y > 0 ? RegionPixelSize.Y : 0);
            entrances.Add((point, -(Vector2)step));
        }
        var segments = new List<TrailSegment>();
        using var rng = NewRandom(coordinate, kind, seed ^ 0x64CB1);
        Vector2 hub = RegionPixelSize * .5f + new Vector2(rng.RandfRange(-123, 123), rng.RandfRange(-85, 85));
        if (kind == "camp") hub = new Vector2(456, 375);
        if (kind is "settlement" or "town" or "ruin") hub = new Vector2(484, 345);
        if (kind == "dragon_lair" && rivers?.Crossings.Any(c => c.Sector == coordinate) != true)
        {
            // Turn beside the buttresses and meet the foot of the actual
            // stairs. The atlas, prop clearance and ground use these curves.
            hub = new Vector2(224,317);
            foreach (var gate in entrances)
            {
                if (gate.Inward == Vector2.Down)
                {
                    Vector2 turn = new(432,198);
                    AddTrailCurve(segments,gate.Point,gate.Point+Vector2.Down*85,turn+Vector2.Up*78,turn);
                    AddTrailCurve(segments,turn,turn+Vector2.Down*126,hub+Vector2.Right*110,hub);
                }
                else if (gate.Inward == Vector2.Right)
                {
                    // A high western gate would otherwise cut through the
                    // left buttress. Finish the turn before its x=128 edge.
                    Vector2 corner = new(110,317);
                    AddTrailCurve(segments,gate.Point,gate.Point+Vector2.Right*52,corner+Vector2.Left*48,corner);
                    segments.Add(new TrailSegment(corner,hub));
                }
                else
                {
                    Vector2 tangent = gate.Inward == Vector2.Up ? new Vector2(142,16) : Vector2.Right*168;
                    AddTrailCurve(segments, gate.Point, gate.Point+gate.Inward*96, hub+tangent, hub);
                }
            }
            segments.Add(new TrailSegment(hub,new Vector2(224,268)));
            return (segments, hub, entrances.Count > 1);
        }
        if (kind == "dragon_lair") hub = new Vector2(333,297); // Legacy river crossings.
        Vector2 origin = (Vector2)coordinate * RegionPixelSize;
        if (geography is not null && geography.OceanCoverage(origin + hub) >= .12f)
            hub = RegionPixelSize * .5f;
        if (includeCrossings && rivers is not null)
        foreach (var crossing in rivers.Crossings)
        {
            if (crossing.Sector != coordinate) continue;
            Vector2 first = crossing.FirstBank - origin, second = crossing.SecondBank - origin;
            segments.Add(new TrailSegment(first, second, BridgeApproach: true));
            if (entrances.Count == 0) continue;
            Vector2 approach = first.DistanceSquaredTo(hub) < second.DistanceSquaredTo(hub) ? first : second;
            Vector2 mid = approach.Lerp(hub, .5f);
            AddTrailCurve(segments, approach, mid, mid, hub);
        }
        bool isJunction = entrances.Count >= 3;

        if (entrances.Count == 2)
        {
            var first = entrances[0];
            var last = entrances[1];
            // An off-axis midpoint steers the lane around banks and gives
            // straight-through regions a gentle S rather than a tile stripe.
            Vector2 tangent = (last.Point - first.Point).Normalized();
            AddTrailCurve(segments, first.Point, first.Point + first.Inward * 136f, hub - tangent * 112f, hub);
            AddTrailCurve(segments, hub, hub + tangent * 112f, last.Point + last.Inward * 136f, last.Point);
            return (segments, hub, isJunction);
        }

        foreach (var entry in entrances)
        {
            Vector2 toHub = hub - entry.Point;
            Vector2 tangent = toHub.Normalized();
            Vector2 turn = new Vector2(-tangent.Y, tangent.X) * rng.RandfRange(-76, 76);
            AddTrailCurve(segments, entry.Point, entry.Point + entry.Inward * 130, hub - tangent * 104 + turn, hub);
        }
        return (segments, hub, isJunction);
    }

    // A gate can be on a dry pixel but its first cell on either side can
    // straddle the river. Choose a dry shoulder using the common edge owner,
    // so town paths, both field chunks and the atlas choose the same seam.
    private static float FitRiverShoulder(Vector2I owner, bool horizontal, SurfaceGeography geo,
        SurfaceRivers river, float offset)
    {
        Vector2 along = horizontal ? Vector2.Right : Vector2.Down;
        Vector2 across = horizontal ? Vector2.Down : Vector2.Right;
        Vector2 Edge(float f) => ((Vector2)owner + along + across * f) * RegionPixelSize;
        bool Wet(Vector2 p) => river.Sample(p).Coverage >= .18f;
        // Campaign lots sample the centre of each projected construction
        // cell. A near-shore trail can pass its point probes while either
        // of the two bordering lot cells is still classified as water.
        bool DryLotPair(float fraction)
        {
            int count = horizontal ? SurfaceTownPlan.Slice.Y / 22 : SurfaceTownPlan.Slice.X / 32;
            var center = Edge((Mathf.Floor(fraction * count) + .5f) / count);
            var half = along * SurfaceTownPlan.Scale * new Vector2(16, 11);
            bool Dry(Vector2 p) => geo.OceanCoverage(p) < .18f && geo.LakeCoverage(p) < .18f && !Wet(p);
            return Dry(center - half) && Dry(center + half);
        }
        var at = Edge(offset);
        // Keep real bridges. A channel running along the road has no
        // opposite abutments and needs a parallel entrance on dry ground.
        if (Wet(at))
        {
            if (RiverBanks(river, at, along, out _, out _)) return offset;
        }
        else if (!(Wet(at + along * 23) || Wet(at - along * 23)) && DryLotPair(offset)) return offset;
        for (int i = 1; i <= 24; i++)
        {
            float f = offset + ((i + 1) / 2) * (i % 2 == 0 ? .025f : -.025f);
            if (f < .08f || f > .92f || geo.TrailCrossing(owner, horizontal, f) != f) continue;
            var p = Edge(f);
            bool dry = true;
            for (int a = -2; a <= 2 && dry; a++)
            for (int b = -1; b <= 1; b++)
                if (Wet(p + along * (24 * a) + across * (30 * b))) { dry = false; break; }
            if (dry && DryLotPair(f)) return f;
        }
        return offset;
    }

    private static void AddTrailCurve(List<TrailSegment> segments, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        Vector2 start = a;
        const int sections = 14;
        for (int i = 1; i <= sections; i++)
        {
            float t = i / (float)sections;
            Vector2 end = a.BezierInterpolate(b, c, d, t);
            segments.Add(new TrailSegment(start, end));
            start = end;
        }
    }

    internal static float DistanceToTrail(Vector2 point, TrailSegment segment)
    {
        Vector2 axis = segment.B - segment.A;
        float portion = Mathf.Clamp((point - segment.A).Dot(axis) / Math.Max(1, axis.LengthSquared()), 0, 1);
        return point.DistanceTo(segment.A + axis * portion);
    }

    private byte[] TrailMask(int width, int height)
    {
        var mask = new byte[width * height];
        const float reach = 42;
        foreach (var strip in _trail.Concat(_villageLanes).Concat(_bridgeRamps))
        {
            int left = Math.Max(0, Mathf.FloorToInt((Math.Min(strip.A.X, strip.B.X) - reach) / MaskStep));
            int right = Math.Min(width - 1, Mathf.CeilToInt((Math.Max(strip.A.X, strip.B.X) + reach) / MaskStep));
            int top = Math.Max(0, Mathf.FloorToInt((Math.Min(strip.A.Y, strip.B.Y) - reach) / MaskStep));
            int bottom = Math.Min(height - 1, Mathf.CeilToInt((Math.Max(strip.A.Y, strip.B.Y) + reach) / MaskStep));
            for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                Vector2 at = new Vector2(x + .5f, y + .5f) * MaskStep;
                float halfWidth = strip.BridgeApproach ? 16f : strip.VillageLane ? 15f : TrailHalfWidth;
                if (_neckMultiwayJunction && !strip.BridgeApproach)
                {
                    float hubDistance = at.DistanceTo(_trailHub);
                    float neck = 1f - Mathf.SmoothStep(JunctionNeckRadius, JunctionBlendRadius, hubDistance);
                    halfWidth = Mathf.Lerp(TrailHalfWidth, JunctionHalfWidth, neck);
                }
                // The path keeps a fixed central ribbon and exposes a wider
                // transition band for worn turf and pixel-scale edge details.
                float strength = Mathf.Clamp(.5f + (halfWidth - DistanceToTrail(at, strip)) / TrailEdgeFeather, 0, 1);
                if (strip.BridgeApproach)
                {
                    float bankFade = Math.Min(at.DistanceTo(strip.A), at.DistanceTo(strip.B));
                    strength *= Mathf.SmoothStep(7f, 59f, bankFade);
                }
                int index = y * width + x;
                mask[index] = Math.Max(mask[index], (byte)(strength * 255));
            }
        }
        return mask;
    }

    private bool IsConnector(int x, int y)
    {
        // Open land remains traversable outside the marked trail. Keep a
        // small clear strip near the center of land-facing chunk boundaries.
        bool horizontalEdge = (x < 3 && !_seaEdges.HasFlag(OverworldRegionExits.West))
            || (x >= RegionSizeCells.X - 3 && !_seaEdges.HasFlag(OverworldRegionExits.East));
        bool verticalEdge = (y < 3 && !_seaEdges.HasFlag(OverworldRegionExits.North))
            || (y >= RegionSizeCells.Y - 3 && !_seaEdges.HasFlag(OverworldRegionExits.South));
        if ((horizontalEdge && y is 9 or 10) || (verticalEdge && x is 14 or 15)) return true;
        Vector2 center = new Vector2(x + .5f, y + .5f) * TileSize;
        foreach (var strip in _trail)
            if (DistanceToTrail(center, strip) < 46) return true;
        return _villageLanes.Exists(segment => DistanceToTrail(center, segment) < 24f)
            || _bridgeRamps.Exists(segment => DistanceToTrail(center, segment) < 31f);
    }
}
