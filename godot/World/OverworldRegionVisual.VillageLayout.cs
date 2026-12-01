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
    private readonly List<string> _villageRoles = [];
    private int _villageStreetLoopCount;

    private int VillagePavement => (int)_villageStyle;
    public string VillageStyleName => _kind is "town" or "settlement" ? _villageStyle.ToString() : string.Empty;
    public int VillageLaneSegmentCount => _villageLanes.Count;
    public int VillageStreetLoopCount => _villageStreetLoopCount;
    public string VillageRoleSummary => string.Join(", ", _villageRoles.Distinct());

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
        _villagePlazaHalfSize = _villageDistrict switch
        {
            SettlementDistrict.Core => _villageStyle switch
            {
                VillageStyle.Stonecross => new Vector2(54, 42),
                VillageStyle.Riverside => new Vector2(46, 36),
                _ => new Vector2(0, 0),
            },
            SettlementDistrict.Commons => new Vector2(60, 48),
            SettlementDistrict.Trade => new Vector2(42, 32),
            _ => Vector2.Zero,
        };
        // Market settlements leave room for a second small court along one
        // approach. A rural green keeps the verges and garden unpaved.
        if (_villageDistrict is SettlementDistrict.Trade or SettlementDistrict.Commons
            && _villageStyle == VillageStyle.Riverside)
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

        PlanDistrictLots();
    }

    private void PlanDistrictLots()
    {
        // Lots sit on the four dry shoulders around the street court. Keeping a
        // protected gap through the middle gives a legible civic core instead of
        // a pile of houses with a road painted underneath them.
        var northWest = new Vector2I(2, 1);
        var northEast = new Vector2I(20, 1);
        var southWest = new Vector2I(2, 11);
        var southEast = new Vector2I(20, 11);
        var largeHome = new Vector2I(8, 7);
        var largeCivic = new Vector2I(10, 7);

        bool Lot(Vector2I site, Vector2I size, string role, bool hall = false, bool tightSite = false)
        {
            if (AddDryVillageHouse(site, size, hall: hall, tightSite: tightSite, role: role))
            {
                _villageRoles.Add(role);
                return true;
            }

            // Try the whole dry sector before using a smaller floor plan.
            if (!tightSite && AddDryVillageHouse(site, size, hall: hall, tightSite: true, role: role))
            {
                _villageRoles.Add(role);
                return true;
            }
            Vector2I[] minimum = hall ? [new(9, 6), new(8, 6)] : [new(7, 6)];
            foreach (var fallback in minimum)
                if (AddDryVillageHouse(site, fallback, hall: hall, tightSite: true, role: role))
                {
                    _villageRoles.Add(role);
                    return true;
                }
            return false;
        }

        switch (_villageDistrict)
        {
            case SettlementDistrict.Core:
                Lot(northWest, largeCivic, "hall", hall: true);
                Lot(northEast, largeHome, "inn");
                Lot(southWest, largeHome, "shop", tightSite: true);
                Lot(southEast, largeHome, "home", tightSite: true);
                break;
            case SettlementDistrict.Residential:
                Lot(northWest, largeHome, "inn");
                Lot(northEast, largeHome, "home");
                Lot(southWest, largeHome, "home", tightSite: true);
                Lot(southEast, largeHome, "home", tightSite: true);
                break;
            case SettlementDistrict.Trade:
                Lot(northWest, largeHome, "shop");
                Lot(northEast, largeHome, "workshop");
                Lot(southWest, largeHome, "storehouse", tightSite: true);
                Lot(southEast, largeHome, "home", tightSite: true);
                break;
            case SettlementDistrict.Commons:
                Lot(northWest, largeHome, "shrine");
                Lot(northEast, largeHome, "inn");
                Lot(southWest, largeHome, "home", tightSite: true);
                Lot(southEast, largeHome, "home", tightSite: true);
                break;
        }

        // Retain a small rural garden on commons, where it adds a useful landmark
        // without forcing the other districts into a generic farm layout.
        if (_villageDistrict != SettlementDistrict.Commons) return;
        var garden = new Rect2I(23, 9, 4, 2);
        if (!IsDryBuildingFootprint(garden.Position, garden.Size)) return;
        for (int y = garden.Position.Y; y < garden.End.Y; y++)
        for (int x = garden.Position.X; x < garden.End.X; x++)
            if (IsConnector(x, y) || _generatedVillageHouses.Any(house =>
                    new Rect2I(house.X, house.Y, house.Width, house.Height).Grow(1).HasPoint(new Vector2I(x, y)))) return;
        _villageGarden = garden;
        PaintRect(garden.Position.X, garden.Position.Y, garden.Size.X, garden.Size.Y, "tilled");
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

        // Loop roads link the four corners of a walkable civic block, then join
        // the inherited inter-sector road. Each lot gets a short door spur.
        Vector2 loopCenter = _villageMarketCenter != Vector2.Zero && _villageDistrict == SettlementDistrict.Trade
            ? _villageMarketCenter : _villagePlazaCenter;
        Vector2 loopHalfSize = (_villageDistrict, _villageStyle) switch
        {
            (SettlementDistrict.Trade, _) => new Vector2(80, 64),
            (SettlementDistrict.Commons, _) => new Vector2(112, 80),
            (_, VillageStyle.Stonecross) => new Vector2(112, 80),
            (_, VillageStyle.Riverside) => new Vector2(96, 64),
            _ => new Vector2(80, 56),
        };
        var loop = new[]
        {
            loopCenter + new Vector2(-loopHalfSize.X, -loopHalfSize.Y),
            loopCenter + new Vector2(loopHalfSize.X, -loopHalfSize.Y),
            loopCenter + new Vector2(loopHalfSize.X, loopHalfSize.Y),
            loopCenter + new Vector2(-loopHalfSize.X, loopHalfSize.Y),
        };
        int joined = 0;
        for (int index = 0; index < loop.Length; index++)
        {
            var start = (Vector2I)(loop[index] / TileSize).Floor();
            var end = (Vector2I)(loop[(index + 1) % loop.Length] / TileSize).Floor();
            if (AddLanePath(pathing, start, end)) joined++;
        }
        if (joined == loop.Length) _villageStreetLoopCount++;
        if (loop.Length > 0)
            Link((Vector2I)(loop[0] / TileSize).Floor(), loop[0]);
        if (loop.Length > 2)
            Link((Vector2I)(loop[2] / TileSize).Floor(), loop[2]);
    }

    private bool AddLanePath(AStarGrid2D pathing, Vector2I start, Vector2I end)
    {
        if (!InBounds(start) || !InBounds(end) || pathing.IsPointSolid(start) || pathing.IsPointSolid(end)) return false;
        var path = pathing.GetIdPath(start, end);
        if (path.Count < 2) return false;
        Vector2 previous = VillageCellCenter(path[0]);
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 point = VillageCellCenter(path[i]);
            if (point.DistanceSquaredTo(previous) > 1f)
                _villageLanes.Add(new TrailSegment(previous, point, VillageLane: true));
            previous = point;
        }
        return true;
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
            int boundaryCells = int.MaxValue;
            if (!_districtExits.HasFlag(OverworldRegionExits.West)) boundaryCells = System.Math.Min(boundaryCells, x);
            if (!_districtExits.HasFlag(OverworldRegionExits.East)) boundaryCells = System.Math.Min(boundaryCells, width - 1 - x);
            if (!_districtExits.HasFlag(OverworldRegionExits.North)) boundaryCells = System.Math.Min(boundaryCells, y);
            if (!_districtExits.HasFlag(OverworldRegionExits.South)) boundaryCells = System.Math.Min(boundaryCells, height - 1 - y);
            float boundary = boundaryCells * (float)MaskStep;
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
