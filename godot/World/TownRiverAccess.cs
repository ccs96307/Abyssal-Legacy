using AbyssalLegacy.Application;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

// Campaign pixels relative to the town origin, ordered west-east or north-south.
internal readonly record struct TownSpan(Vector2 Start, Vector2 End)
{
    internal bool Horizontal => Start.Y == End.Y;
    internal Rect2 Deck
    {
        get
        {
            var side = Horizontal ? Vector2.Down : Vector2.Right;
            return new(Start - side * 30, End - Start + side * 60);
        }
    }
}

internal sealed class TownRiverAccess(OverworldState world, Rect2I area, ProceduralTownExperiment town)
{
    internal List<TownSpan> Spans { get; } = [];
    private readonly Vector2 origin = (Vector2)area.Position * OverworldRegionVisual.RegionPixelSize;
    private static readonly Vector2 Pixel = TownProjection.Ground(Vector2.One) * SurfaceTownPlan.Scale;
    private readonly HashSet<Vector2I> houses = town.Layout.Buildings.SelectMany(b => b.FootprintCells).ToHashSet();
    private static readonly Vector2I[] Steps = [Vector2I.Left, Vector2I.Up, Vector2I.Right, Vector2I.Down];
    private bool Inside(Vector2I c) => (uint)c.X < town.Streets.Width && (uint)c.Y < town.Streets.Height;
    private bool Wet(Vector2I c) => town.Streets.TerrainCost[c.Y * town.Streets.Width + c.X] >= 20;
    private static Vector2 Center(Vector2I c) => (c + Vector2.One * .5f) * 32 * Pixel;

    internal bool Accept(TownSpan span)
    {
        if (Spans.Contains(span)) return true;
        if (Spans.Any(s => s.Deck.Grow(36).Intersects(span.Deck))) return false;
        Spans.Add(span);
        return true;
    }

    private bool Fits(TownSpan span)
    {
        var rect = span.Deck.Grow(12);
        var first = (Vector2I)(rect.Position / Pixel / 32).Floor();
        var last = (Vector2I)(rect.End / Pixel / 32).Floor();
        for (int y = first.Y; y <= last.Y; y++)
        for (int x = first.X; x <= last.X; x++)
            if (houses.Contains(new(x, y))) return false;
        return true;
    }

    private TownSpan? Across(Vector2 point, Vector2 axis)
    {
        var map = world.Geography!;
        var at = origin + point;
        if (world.Rivers is not { } river || river.Sample(at).Coverage < .72f ||
            map.OceanCoverage(at) > .32f || !OverworldRegionVisual.RiverBanks(river, at, axis, out float a, out float b))
            return null;
        bool Land(Vector2 p) => map.OceanCoverage(p) <= .25f && map.LakeCoverage(p) <= .25f;
        return Land(at - axis * a) && Land(at + axis * b) ? new(point - axis * a, point + axis * b) : null;
    }

    // Use the same axis, probe order and bank measurements as the trail on
    // the far side of the seam. Continue straight to a dry cell before turning.
    internal bool Gate(Vector2 gate, out Vector2 landing, bool pocket = false)
    {
        landing = gate;
        var p = Pixel * gate;
        bool horizontal = gate.X < 1 || gate.X >= town.Streets.Width * 32 - 1;
        var axis = horizontal ? Vector2.Right : Vector2.Down;
        bool inward = p.Dot(axis) < 1;
        for (int i = 0; i <= 42; i++)
        {
            float offset = ((i + 1) / 2) * (i % 2 == 0 ? -4 : 4);
            if (Across(p + axis * offset, axis) is not { } span) continue;
            // A sliver of dry bank between the boundary and river can
            // strand the first road cell. Bridge inward on the shared axis.
            float near = (inward ? span.Start - p : p - span.End).Dot(axis);
            float far = (inward ? span.End - p : p - span.Start).Dot(axis);
            if (near > (pocket ? 36 : 10) || far < (pocket ? 32 : -10)) continue;
            if (!Fits(span) || !Accept(span)) return false;
            landing = (inward ? span.End + axis * 16 : span.Start - axis * 16) / Pixel;
            return true;
        }
        return false;
    }

    internal IEnumerable<(Vector2I, TownSpan)> Crossings(Vector2I bank)
    {
        var start = Center(bank);
        foreach (var step in Steps)
        {
            var other = bank + step;
            if (!Inside(other) || !Wet(other)) continue;
            for (int i = 0; i < 6 && Inside(other) && Wet(other); i++) other += step;
            if (!Inside(other) || Wet(other) || houses.Contains(other)) continue;
            var end = Center(other);
            var axis = step.X != 0 ? Vector2.Right : Vector2.Down;
            if (Across((start + end) / 2, axis) is not { } bridge || !Fits(bridge)) continue;
            // Each landing must meet its dry routing cell. Never jump two
            // channels on a single span or protrude into another settlement.
            var low = start.Dot(axis) < end.Dot(axis) ? start : end;
            var high = low == start ? end : start;
            if (bridge.Start.DistanceTo(low) > 36 || bridge.End.DistanceTo(high) > 36 ||
                !new Rect2(Vector2.Zero, (Vector2)area.Size * OverworldRegionVisual.RegionPixelSize)
                    .Encloses(bridge.Deck.Grow(24))) continue;
            if (Spans.Any(s => s != bridge && s.Deck.Grow(36).Intersects(bridge.Deck))) continue;
            yield return (other, bridge);
        }
    }
}
