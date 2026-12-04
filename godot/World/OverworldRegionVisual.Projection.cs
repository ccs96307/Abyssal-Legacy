using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private readonly List<RiverDeck> _riverDecks = new();
    private readonly List<TrailSegment> _bridgeRamps = [];

    private readonly record struct RiverDeck(Vector2 Center, Vector2 Axis, float Length)
    {
        public const float Width = 60;
        public bool Covers(Vector2 point, float padding = 0)
        {
            Vector2 delta = point - Center;
            return Math.Abs(delta.Dot(Axis)) <= Length * .5f + padding
                && Math.Abs(delta.Dot(Axis.Orthogonal())) <= Width * .5f + padding;
        }
    }

    private void ProjectRivers(bool planDecks = true)
    {
        ProjectCoupledLakes();
        if (_rivers is null) return;
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        if (planDecks) PlanRiverDecks(origin);
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            Vector2 local = (new Vector2(x, y) + Vector2.One * .5f) * TileSize;
            var cached = _collisionSamples?[y * RegionSizeCells.X + x];
            if ((cached?.River ?? _rivers.Sample(origin + local).Coverage) < .5f) continue;
            float sea = cached?.Sea ?? SeaCoverage(origin + local);
            if (sea < .45f && _riverDecks.Exists(deck => deck.Covers(local, 9f))
                && _walkable[x, y])
            {
                _bridge[x, y] = true;
                _ground[x, y] = Ground.Wood;
            }
            else
            {
                _ground[x, y] = Ground.Water;
                _walkable[x, y] = false;
            }
        }
    }

    private void PlanRiverDecks(Vector2 origin)
    {
        if (_rivers is null) return;
        PlanBoundaryRiverDecks(origin);
        foreach (var crossing in _rivers.Crossings)
        {
            if (crossing.Sector != _coordinate) continue;
            Vector2 bank = crossing.FirstBank - origin;
            Vector2 axis = crossing.FirstBank.DirectionTo(crossing.SecondBank);
            float span = crossing.FirstBank.DistanceTo(crossing.SecondBank);
            for (float step = 0; step < span; step += 8f)
                if (TryPlanRiverDeck(bank + axis * step, axis, origin)) break;
        }

        // Other roads can intersect tributaries too. Trace the road's own
        // centerline, and span only entries with a dry landing on both sides.
        foreach (var segment in _trail)
        {
            if (segment.BridgeApproach) continue;
            Vector2 axis = segment.A.DirectionTo(segment.B);
            float span = segment.A.DistanceTo(segment.B);
            for (float step = 0; step <= span; step += 8f)
                if (TryPlanRiverDeck(segment.A + axis * step, axis, origin)) break;
        }
    }

    private void PlanBoundaryRiverDecks(Vector2 origin)
    {
        // The two sides of a street seam share the same projected trail gate.
        // Sample a short span on either side so a river on the seam gets a
        // single deck geometry and walkable cells in both streamed sectors.
        foreach (var step in new[] { Vector2I.Right, Vector2I.Down, Vector2I.Left, Vector2I.Up })
        {
            Vector2 gate = TrailGateAt(step);
            if (gate.X < 0f) continue;
            Vector2 axis = step.X != 0 ? Vector2.Right : Vector2.Down;
            for (int offset = 0; offset <= 84; offset += 4)
            {
                if (TryPlanRiverDeck(gate + axis * offset, axis, origin, boundaryGate: gate)) break;
                if (offset > 0 && TryPlanRiverDeck(gate - axis * offset, axis, origin, boundaryGate: gate)) break;
            }
        }
    }

    private bool TryPlanRiverDeck(Vector2 point, Vector2 axis, Vector2 origin, Vector2? boundaryGate = null)
    {
        if (_rivers!.Sample(origin + point).Coverage < .72f || SeaCoverage(origin + point) > .32f
            || _riverDecks.Exists(deck => deck.Covers(point, 26f))) return false;

        if (!RiverBanks(_rivers, origin + point, axis, out float west, out float east)) return false;
        Vector2 start = point - axis * west, end = point + axis * east;
        var bounds = new Rect2(Vector2.Zero, RegionPixelSize);
        if ((boundaryGate is null && (!bounds.HasPoint(start) || !bounds.HasPoint(end)))
            || (boundaryGate is Vector2 gate
                && ((gate - start).Dot(axis) < -10f || (end - gate).Dot(axis) < -10f))
            || SeaCoverage(origin + start) > .25f || SeaCoverage(origin + end) > .25f
            || LakeCoverage(start) > .25f || LakeCoverage(end) > .25f) return false;

        // Give all decks a stable west-to-east / north-to-south direction.
        if (axis.X < -.01f || (Mathf.Abs(axis.X) <= .01f && axis.Y < 0f)) axis = -axis;
        var center = start.Lerp(end, .5f);
        if (_riverDecks.Exists(deck => deck.Center.DistanceSquaredTo(center) < 69f * 69f)) return false;
        _riverDecks.Add(new RiverDeck(center, axis, start.DistanceTo(end)));
        Vector2 direction = start.DirectionTo(end);
        _bridgeRamps.Add(new TrailSegment(start + direction * 8f, start - direction * 35f, VillageLane: true));
        _bridgeRamps.Add(new TrailSegment(end - direction * 8f, end + direction * 35f, VillageLane: true));
        return true;
    }

    internal static bool RiverBanks(SurfaceRivers river, Vector2 at, Vector2 axis, out float west, out float east)
    {
        west = east = 4;
        while (west < 96 && river.Sample(at - axis * west).Coverage > .10f) west += 4;
        while (east < 96 && river.Sample(at + axis * east).Coverage > .10f) east += 4;
        bool fits = west < 96 && east < 96 && west + east <= 148;
        west += 8;
        east += 8;
        return fits;
    }

    internal void AddTownBridge(TownSpan span, Vector2 origin)
    {
        var a = span.Start - origin;
        var b = span.End - origin;
        var deck = new RiverDeck((a + b) * .5f, a.DirectionTo(b), a.DistanceTo(b));
        if (!new Rect2(Vector2.Zero, RegionPixelSize).Intersects(new Rect2(a, b - a).Grow(40))) return;
        _riverDecks.Add(deck);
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
            float lake = _collisionSamples is { } samples
                ? samples[y * RegionSizeCells.X + x].Lake : _geography.LakeCoverage(origin + local);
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
        if (_riverDecks.Count == 0) return;
        var wood = Load(RegionArt + "river_footbridge.png");
        foreach (var deck in _riverDecks)
        {
            canvas.DrawSetTransform(deck.Center, deck.Axis.Angle());
            float left = -deck.Length * .5f;
            float height = RiverDeck.Width + 10f;
            var frame = new Rect2(left, -height * .5f, deck.Length, height);
            if (wood is null)
            {
                canvas.DrawTextureRectRegion(_surfaceAtlas, frame, new Rect2(planks.Position, planks.Size));
                continue;
            }

            // Keep the ornamental landing caps at a fixed size and vary only
            // the span of the deck. One sprite conceals the water underfoot.
            float width = wood.GetWidth(), sourceHeight = wood.GetHeight();
            float sourceCap = Mathf.Round(width * .15f);
            float cap = Math.Min(sourceCap * height / sourceHeight, deck.Length * .24f);
            float middle = Math.Max(1f, deck.Length - cap * 2);
            canvas.DrawTextureRectRegion(wood, new Rect2(left, frame.Position.Y, cap, height),
                new Rect2(0, 0, sourceCap, sourceHeight));
            canvas.DrawTextureRectRegion(wood, new Rect2(left + cap, frame.Position.Y, middle, height),
                new Rect2(sourceCap, 0, width - sourceCap * 2, sourceHeight));
            canvas.DrawTextureRectRegion(wood, new Rect2(left + cap + middle, frame.Position.Y, cap, height),
                new Rect2(width - sourceCap, 0, sourceCap, sourceHeight));
        }
        canvas.DrawSetTransform(Vector2.Zero);
    }

    // Collision cells are deliberately wide enough to clear a diagonal
    // crossing. Close off the strip between that raster and the visible rails.
    private readonly List<(Transform2D Frame, Vector2 Size)> _railFootings = new();

    internal void AddRiverRails(StaticBody2D body)
    {
        _railFootings.Clear();
        foreach (var deck in _riverDecks)
        {
            var size = new Vector2(Math.Max(12f, deck.Length - 18f), 24f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var center = deck.Center + deck.Axis.Orthogonal() * (sign * (RiverDeck.Width + size.Y) * .5f);
                var frame = new Transform2D(deck.Axis.Angle(), center);
                _railFootings.Add((frame.AffineInverse(), size));
                if (!new Rect2(Vector2.Zero, RegionPixelSize).HasPoint(deck.Center)) continue;
                body.AddChild(new CollisionShape2D
                {
                    Transform = frame,
                    Shape = new RectangleShape2D { Size = size }
                });
            }
        }
    }

    private bool OnBridgeRail(Vector2 local)
    {
        foreach (var (frame, size) in _railFootings)
            if (new Rect2(-size * .5f, size).Grow(9f).HasPoint(frame * local)) return true;
        return false;
    }

    public int RiverDeckCount => _riverDecks.Count;
    public Vector2 RiverDeckPosition(int index) => ToGlobal(_riverDecks[index].Center);
    public Vector2 RiverDeckLanding(int index, bool opposite)
    {
        var deck = _riverDecks[index];
        return ToGlobal(deck.Center + deck.Axis * (deck.Length * .5f + 8f) * (opposite ? 1f : -1f));
    }

    private void ProjectMountainRidges(int seed)
    {
        if (_geography is null) return;
        Vector2 origin = (Vector2)_coordinate * RegionPixelSize;
        using var rng = NewRandom(seed ^ 0x77A31);
        var previous = new List<(Vector2I Cell, bool Scree)>();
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
            // Broken scree between taller, leaning rock faces. Keep every
            // original anchor and a legible base across its two collision cells.
            int band = (x + 2 * y + (seed & 7)) % 5;
            bool scree = band is 0 or 3;
            int nearest = 20;
            foreach (var neighbor in previous)
            {
                int distance = cell.DistanceSquaredTo(neighbor.Cell);
                if (distance >= nearest) continue;
                nearest = distance;
                scree = !neighbor.Scree;
            }
            previous.Add((cell, scree));
            PlaceTexture("Overworld/Regions/" + (scree ? "coast_rock.png" : "highland_crag.png"),
                cell, footprint);
            var rock = _depthSprites[^1];
            rock.Scale = Vector2.One * (scree ? 1.18f : nearest <= 10 || band == 1 ? .82f : 1f);
            rock.FlipH = (east > elevation) ^ (band == 4);
            AddCanopyShadow(rock, 1.48f * rock.Scale.X / SunlitCamp.PixelScale);
        }
    }

    private Vector2 SurfaceFieldPoint(Vector2 worldPosition) => (Vector2)_coordinate * RegionPixelSize + ToLocal(worldPosition);

    public float RiverCoverageAt(Vector2 worldPosition) => RiverSampleAt(worldPosition).Coverage;
    public SurfaceRiverSample RiverSampleAt(Vector2 worldPosition) => _rivers?.Sample(SurfaceFieldPoint(worldPosition))
        ?? new SurfaceRiverSample(float.PositiveInfinity, 0, 0);
    public float ElevationAt(Vector2 worldPosition) => _geography?.Elevation(SurfaceFieldPoint(worldPosition)) ?? 0;
    public bool IsBridgeCell(Vector2I localCell) => InBounds(localCell) && _bridge[localCell.X, localCell.Y];
}
