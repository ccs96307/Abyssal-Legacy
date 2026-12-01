using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private readonly List<RiverDeck> _riverDecks = new();

    private readonly record struct RiverDeck(Vector2 Center, Vector2 Axis, float Length)
    {
        public const float Width = 58;
        public bool Covers(Vector2 point, float padding = 0)
        {
            Vector2 delta = point - Center;
            return Math.Abs(delta.Dot(Axis)) <= Length * .5f + padding
                && Math.Abs(delta.Dot(Axis.Orthogonal())) <= Width * .5f + padding;
        }
    }

    private void ProjectRivers()
    {
        ProjectCoupledLakes();
        if (_rivers is null) return;
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            Vector2 center = origin + (new Vector2(x, y) + Vector2.One * .5f) * TileSize;
            var sample = _rivers.Sample(center);
            if (!sample.IsRiver || sample.Coverage < .5f || _bridge[x, y]) continue;
            _ground[x, y] = Ground.Water;
            _walkable[x, y] = false;
        }

        // A crossing is a continuous raised deck wide enough for the trail and river
        // banks. Mark collision cells and draw the existing board tile at every point.
        foreach (var strip in _trail)
        {
            int left = Math.Max(0, Mathf.FloorToInt(Math.Min(strip.A.X, strip.B.X) / TileSize) - 1);
            int right = Math.Min(RegionSizeCells.X - 1, Mathf.CeilToInt(Math.Max(strip.A.X, strip.B.X) / TileSize) + 1);
            int top = Math.Max(0, Mathf.FloorToInt(Math.Min(strip.A.Y, strip.B.Y) / TileSize) - 1);
            int bottom = Math.Min(RegionSizeCells.Y - 1, Mathf.CeilToInt(Math.Max(strip.A.Y, strip.B.Y) / TileSize) + 1);
            for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                // Test a fine grid over each collision tile. Center-only rasterization
                // leaves diagonal pinholes and makes the deck look like separate steps.
                bool overlapsCrossing = false;
                for (int sy = 0; sy < 4 && !overlapsCrossing; sy++)
                for (int sx = 0; sx < 4 && !overlapsCrossing; sx++)
                {
                    Vector2 local = new Vector2(x + (sx + .5f) / 4f, y + (sy + .5f) / 4f) * TileSize;
                    if (!_trail.Any(segment => DistanceToTrail(local, segment) <= TrailHalfWidth + 7)) continue;
                    Vector2 world = origin + local;
                    var river = _rivers.Sample(world);
                    overlapsCrossing = river.IsRiver && river.Distance <= river.Width * .5f + 12
                        && SeaCoverage(world) < .45f;
                }
                if (!overlapsCrossing) continue;
                _bridge[x, y] = true;
                _ground[x, y] = Ground.Wood;
                _walkable[x, y] = true;
            }
        }

        foreach (var crossing in _rivers.Crossings)
        {
            if (crossing.Sector != _coordinate) continue;
            Vector2 axis = crossing.FirstBank.DirectionTo(crossing.SecondBank);
            float extent = crossing.FirstBank.DistanceTo(crossing.SecondBank);
            float first = extent, last = 0;
            for (float step = 0; step <= extent; step += 4)
            {
                if (_rivers.Sample(crossing.FirstBank + axis * step).Coverage < .1f) continue;
                first = Math.Min(first, step);
                last = step;
            }
            if (first >= last) continue;
            Vector2 center = crossing.FirstBank + axis * ((first + last) * .5f) - origin;
            _riverDecks.Add(new RiverDeck(center, axis, last - first + 27f));
        }
    }

    private void ProjectCoupledLakes()
    {
        if (_geography?.IsCoupled != true) return;
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            if (_bridge[x, y]) continue;
            Vector2 local = (new Vector2(x, y) + Vector2.One * .5f) * TileSize;
            float lake = _geography.LakeCoverage(origin + local);
            if (lake >= .5f)
            {
                _ground[x, y] = Ground.Water;
                _walkable[x, y] = false;
            }
            else if (lake > .08f && _ground[x, y] == Ground.Meadow)
                _ground[x, y] = Ground.Damp;
        }
    }

    private void DrawRiverDecks(CanvasItem canvas, Rect2I planks)
    {
        foreach (var deck in _riverDecks)
        {
            float half = deck.Length * .5f;
            float width = RiverDeck.Width;
            canvas.DrawSetTransform(deck.Center, deck.Axis.Angle());
            canvas.DrawRect(new Rect2(-half - 2, -width * .5f + 4, deck.Length + 4, width + 4),
                new Color("#32271f"));
            for (float at = -half; at < half; at += 32)
            {
                float length = Math.Min(half - at, 32);
                canvas.DrawTextureRectRegion(_surfaceAtlas, new Rect2(at, -width * .5f, length, width),
                    new Rect2(planks.Position, new Vector2(planks.Size.X * length / 32f, planks.Size.Y)));
            }
            foreach (float edge in new[] { -width * .5f, width * .5f - 5 })
            {
                canvas.DrawRect(new Rect2(-half, edge, deck.Length, 5), new Color("#644126"));
                canvas.DrawRect(new Rect2(-half, edge, deck.Length, 2), new Color("#c69754"));
                for (float post = -half; post < half - 4; post += 25)
                    canvas.DrawRect(new Rect2(post, edge - 2, 5, 8), new Color("#96683b"));
            }
        }
        if (_riverDecks.Count > 0) canvas.DrawSetTransform(Vector2.Zero);
    }

    private void ProjectMountainRidges(int seed)
    {
        if (_geography is null) return;
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        using var rng = NewRandom(seed ^ 0x77A31);
        for (int y = 1; y < RegionSizeCells.Y - 1; y++)
        for (int x = 1; x < RegionSizeCells.X - 1; x++)
        {
            Vector2 local = (new Vector2(x, y) + Vector2.One * .5f) * TileSize;
            Vector2 world = origin + local;
            float elevation = _geography.Elevation(world);
            if (elevation < .69f || IsConnector(x, y) || _kind is "camp" or "town" or "settlement") continue;
            // Sparse cliff outcrops trace high contours while leaving narrow passages.
            float east = _geography.Elevation(world + new Vector2(TileSize, 0));
            float south = _geography.Elevation(world + new Vector2(0, TileSize));
            if (Math.Abs(elevation - east) + Math.Abs(elevation - south) < .045f) continue;
            if (rng.Randf() > Mathf.Clamp((elevation - .67f) * 2.5f, .12f, .75f)) continue;
            var cell = new Vector2I(x, y);
            var footprint = new Vector2I(2, 2);
            if (!CanPlaceFeature(cell, footprint)) continue;
            PlaceTexture("Overworld/Regions/highland_crag.png", cell, footprint);
        }
    }

    private Vector2 SurfaceFieldPoint(Vector2 worldPosition) => (Vector2)_coordinate * RegionPixelSize + ToLocal(worldPosition);

    public float RiverCoverageAt(Vector2 worldPosition) => RiverSampleAt(worldPosition).Coverage;
    public SurfaceRiverSample RiverSampleAt(Vector2 worldPosition) => _rivers?.Sample(SurfaceFieldPoint(worldPosition))
        ?? new SurfaceRiverSample(float.PositiveInfinity, 0, 0);
    public float ElevationAt(Vector2 worldPosition) => _geography?.Elevation(SurfaceFieldPoint(worldPosition)) ?? 0;
    public bool IsBridgeCell(Vector2I localCell) => InBounds(localCell) && _bridge[localCell.X, localCell.Y];
}
