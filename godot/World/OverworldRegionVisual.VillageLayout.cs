using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    internal enum VillageStyle { Wayfarer, Riverside, Stonecross }

    private Rect2I? _villageGarden;
    private Vector2 _villagePlazaCenter;
    private Vector2 _villagePlazaHalfSize;
    private Vector2 _villageMarketCenter;
    private readonly List<TrailSegment> _villageLanes = [];
    private VillageStyle _villageStyle;
    private string? _villageId;

    private int VillagePavement => (int)_villageStyle;
    public string VillageStyleName => _kind is "town" or "settlement" ? _villageStyle.ToString() : string.Empty;
    public int VillageLaneSegmentCount => _villageLanes.Count;

    private void PlanVillageLayout(int seed)
    {
        using var rng = NewRandom(seed ^ 0x51a3);
        _villageStyle = _villageId switch
        {
            "town-lumenwatch" or "town-stonehearth" => VillageStyle.Stonecross,
            "town-ashcross" or "town-reedhaven" or "town-saltreach" => VillageStyle.Riverside,
            "town-firford" or "town-willowstead" => VillageStyle.Wayfarer,
            _ => (VillageStyle)rng.RandiRange(0, 2),
        };
        _villagePlazaCenter = _trailHub;
        _villagePlazaHalfSize = _villageStyle switch
        {
            VillageStyle.Stonecross => new Vector2(66, 51),
            VillageStyle.Riverside => new Vector2(52, 42),
            _ => new Vector2(0, 0),
        };
        // Market settlements leave room for a second small court along one
        // approach. A rural green keeps the verges and garden unpaved.
        if (_villageStyle == VillageStyle.Riverside)
        {
            foreach (var shift in new[] { new Vector2(148, -38), new Vector2(-143, -40), new Vector2(111, 75) })
            {
                Vector2 candidate = _trailHub + shift;
                if (!IsDryBuildingFootprint((Vector2I)((candidate - new Vector2(32, 32)) / TileSize).Floor(),
                        new Vector2I(2, 2))) continue;
                _villageMarketCenter = candidate;
                break;
            }
        }

        var (hallLot, westLot, eastLot, hallSize) = _villageStyle switch
        {
            VillageStyle.Stonecross => (new Vector2I(2, 8), new Vector2I(1, 2), new Vector2I(20, 2), new Vector2I(11, 6)),
            VillageStyle.Riverside => (new Vector2I(16, 12), new Vector2I(1, 5), new Vector2I(22, 3), new Vector2I(9, 5)),
            _ => (new Vector2I(4, 11), new Vector2I(3, 3), new Vector2I(22, 7), new Vector2I(9, 5)),
        };
        if (!AddDryVillageHouse(hallLot, hallSize, hall: true)
            && !AddDryVillageHouse(hallLot, new Vector2I(8, 5), hall: true))
            AddDryVillageHouse(hallLot, new Vector2I(7, 4), hall: true, tightSite: true);

        Vector2I westernSize = _villageStyle == VillageStyle.Stonecross ? new(8, 5) : new(7, 5);
        if (!AddDryVillageHouse(westLot, westernSize))
            AddDryVillageHouse(westLot, new Vector2I(6, 4));
        if (!AddDryVillageHouse(eastLot, new Vector2I(6, 5)))
            AddDryVillageHouse(eastLot, new Vector2I(6, 4));
        if (GeneratedHouseCount < 2)
            AddDryVillageHouse(westLot, new Vector2I(6, 4), tightSite: true);
        if (GeneratedHouseCount < 2)
            AddDryVillageHouse(eastLot, new Vector2I(5, 4), tightSite: true);
    }

    private bool IsReservedVillageCourt(Rect2I plot)
    {
        var pixels = new Rect2((Vector2)plot.Position * TileSize, (Vector2)plot.Size * TileSize);
        var hallGreen = new Rect2(_villagePlazaCenter - new Vector2(47, 42), new Vector2(94, 84));
        return pixels.Intersects(hallGreen) || (_villageMarketCenter != Vector2.Zero
            && pixels.Intersects(new Rect2(_villageMarketCenter - new Vector2(33, 27), new Vector2(66, 54))));
    }

    private void PlanVillageStreets()
    {
        using var pathing = new AStarGrid2D
        {
            Region = new Rect2I(Vector2I.Zero, RegionSizeCells),
            DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles,
        };
        pathing.Update();
        var hubs = new List<Vector2I>();
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            Vector2I at = new(x, y);
            Vector2 center = VillageCellCenter(at);
            bool blocked = !_walkable[x, y] || _ground[x, y] == Ground.Wood && !_bridge[x, y];
            pathing.SetPointSolid(at, blocked);
            if (!blocked && !_bridge[x, y] && _trail.Any(trail => !trail.BridgeApproach
                    && DistanceToTrail(center, trail) < 23f))
                hubs.Add(at);
        }

        void Link(Vector2I start, Vector2 origin)
        {
            if (!InBounds(start) || pathing.IsPointSolid(start)) return;
            foreach (Vector2I target in hubs.OrderBy(at => at.DistanceSquaredTo(start)).Take(20))
            {
                var cells = pathing.GetIdPath(start, target);
                if (cells.Count == 0) continue;
                var previous = origin;
                foreach (var cell in cells)
                {
                    var point = VillageCellCenter(cell);
                    if (point.DistanceSquaredTo(previous) > 1f) _villageLanes.Add(new TrailSegment(previous, point, VillageLane: true));
                    previous = point;
                }
                return;
            }
        }

        foreach (var house in _generatedVillageHouses)
        {
            Vector2 doorstep = new((house.DoorX + house.DoorWidth * .5f) * TileSize,
                (house.DoorY + 1f) * TileSize);
            Link((Vector2I)(doorstep / TileSize).Floor(), doorstep);
        }
        if (_villageMarketCenter != Vector2.Zero)
            Link((Vector2I)(_villageMarketCenter / TileSize).Floor(), _villageMarketCenter);

        if (_villageStyle != VillageStyle.Wayfarer) return;
        var garden = new Rect2I(23, 12, 4, 3);
        if (!IsDryBuildingFootprint(garden.Position, garden.Size)) return;
        for (int y = garden.Position.Y; y < garden.End.Y; y++)
        for (int x = garden.Position.X; x < garden.End.X; x++)
            if (IsConnector(x, y) || _generatedVillageHouses.Any(house =>
                    new Rect2I(house.X, house.Y, house.Width, house.Height).Grow(1).HasPoint(new Vector2I(x, y)))) return;
        _villageGarden = garden;
        PaintRect(garden.Position.X, garden.Position.Y, garden.Size.X, garden.Size.Y, "tilled");
    }

    private static Vector2 VillageCellCenter(Vector2I cell) => ((Vector2)cell + Vector2.One * .5f) * TileSize;

    private byte[] VillagePavingMask(int width, int height)
    {
        byte[] mask = new byte[width * height];
        foreach (var segment in _trail)
            StampVillagePavingSegment(mask, width, height, segment, segment.BridgeApproach ? 17f : 34f);
        foreach (var segment in _villageLanes.Concat(_bridgeRamps))
            StampVillagePavingSegment(mask, width, height, segment, 18f);
        StampVillageCourt(mask, width, height, _villagePlazaCenter, _villagePlazaHalfSize);
        if (_villageMarketCenter != Vector2.Zero)
            StampVillageCourt(mask, width, height, _villageMarketCenter, new Vector2(45, 34));

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float boundary = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y)) * MaskStep;
            int index = y * width + x;
            mask[index] = (byte)(mask[index] * Mathf.SmoothStep(9f, 94f, boundary));
        }
        return mask;
    }

    private static void StampVillagePavingSegment(byte[] mask, int width, int height, TrailSegment segment, float halfWidth)
    {
        Vector2 padding = Vector2.One * (halfWidth + 13f);
        Vector2 low = segment.A.Min(segment.B) - padding;
        Vector2 high = segment.A.Max(segment.B) + padding;
        for (int y = Mathf.Max(0, Mathf.FloorToInt(low.Y / MaskStep)); y < Mathf.Min(height, Mathf.CeilToInt(high.Y / MaskStep)); y++)
        for (int x = Mathf.Max(0, Mathf.FloorToInt(low.X / MaskStep)); x < Mathf.Min(width, Mathf.CeilToInt(high.X / MaskStep)); x++)
        {
            Vector2 sample = new Vector2(x + .5f, y + .5f) * MaskStep;
            float distance = DistanceToTrail(sample, segment);
            int index = y * width + x;
            mask[index] = System.Math.Max(mask[index], (byte)(255 * (1f - Mathf.SmoothStep(halfWidth - 6f, halfWidth + 10f, distance))));
        }
    }

    private static void StampVillageCourt(byte[] mask, int width, int height, Vector2 center, Vector2 halfSize)
    {
        if (halfSize == Vector2.Zero) return;
        Vector2 low = center - halfSize - Vector2.One * 16;
        Vector2 high = center + halfSize + Vector2.One * 16;
        for (int y = Mathf.Max(0, Mathf.FloorToInt(low.Y / MaskStep)); y < Mathf.Min(height, Mathf.CeilToInt(high.Y / MaskStep)); y++)
        for (int x = Mathf.Max(0, Mathf.FloorToInt(low.X / MaskStep)); x < Mathf.Min(width, Mathf.CeilToInt(high.X / MaskStep)); x++)
        {
            Vector2 sample = new Vector2(x + .5f, y + .5f) * MaskStep;
            Vector2 delta = (sample - center).Abs() - halfSize + Vector2.One * 13f;
            float edge = delta.Max(Vector2.Zero).Length() + Mathf.Min(Mathf.Max(delta.X, delta.Y), 0) - 13f;
            int index = y * width + x;
            mask[index] = System.Math.Max(mask[index], (byte)(255 * (1f - Mathf.SmoothStep(-6f, 12f, edge))));
        }
    }
}
