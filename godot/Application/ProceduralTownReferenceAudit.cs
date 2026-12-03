using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy.Application;

/// <summary>Focused structural checks for the fixed four-road reference street.</summary>
internal static class ProceduralTownReferenceAudit
{
    private static readonly Vector2I[] Directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

    public static IReadOnlyList<string> Verify(ProceduralTownExperiment plan)
    {
        var errors = new List<string>();
        if (!plan.IsReferenceStreet) errors.Add("Plan is not marked as the reference street");
        if (plan.Streets.Roads.Count != 4 || plan.Streets.Nodes.Count != 4)
            errors.Add("Reference street must have four connected roads and junctions");
        if (!RoadsConnected(plan.Streets)) errors.Add("Reference roads do not form one connected circuit");
        if (!plan.Layout.Validation.IsValid) errors.Add("Reference parcel plan reports invalid geometry");
        if (plan.Streets.Blocks.Count != 1 || plan.Streets.Blocks[0].Id != 0
            || plan.Layout.Parcels.Any(parcel => parcel.BlockId != "block-000"))
            errors.Add("Reference parcels are not attached to block-000");
        if (!plan.Layout.RoadCells.SetEquals(ProceduralTownAudit.StreetCells(plan.Streets)))
            errors.Add("Reference street and parcel plan disagree about road cells");

        var buildings = plan.Layout.Buildings;
        var shops = buildings.Where(building => building.Use == Layout.BuildingUse.Shop).ToArray();
        var inn = buildings.SingleOrDefault(building => building.Use == Layout.BuildingUse.Inn);
        var workshop = buildings.SingleOrDefault(building => building.Use == Layout.BuildingUse.Workshop);
        if (shops.Length != 2 || inn is null || workshop is null || buildings.Count != 4)
            errors.Add("Reference layout must contain two shops, one inn, and one workshop");
        if (shops.Length == 2)
        {
            foreach (var shop in shops)
                if (shop.Shape != Layout.FootprintShape.Rectangle || Bounds(shop.FootprintCells).Size != new Vector2I(4, 7))
                    errors.Add($"Shop {shop.Id} does not have the intended narrow 4x7 plan");
            if (shops.Any(shop => shop.SharedWallCells.Count != 7))
                errors.Add("Attached shops do not declare their full shared party walls");
        }
        if (inn is not null && (inn.Shape != Layout.FootprintShape.L || Bounds(inn.FootprintCells).Size != new Vector2I(8, 9)
            || inn.FootprintCells.Count != 52)) errors.Add("Reference inn is not the intended 8x9 L plan");
        if (workshop is not null && (workshop.Shape != Layout.FootprintShape.U
            || Bounds(workshop.FootprintCells).Size != new Vector2I(10, 10) || workshop.FootprintCells.Count != 80))
            errors.Add("Reference workshop is not the intended 10x10 U plan with a 4x5 court");

        var allFootprints = buildings.SelectMany(building => building.FootprintCells).ToHashSet();
        if (allFootprints.Count != buildings.Sum(building => building.FootprintCells.Count))
            errors.Add("Reference footprints overlap");
        foreach (var building in buildings)
        {
            var own = building.FootprintCells.ToHashSet();
            if (building.Rooms.Count == 0 || building.Rooms.Sum(room => room.Cells.Count) != own.Count
                || !building.Rooms.SelectMany(room => room.Cells).ToHashSet().SetEquals(own))
                errors.Add($"Room coverage does not match footprint for {building.Id}");
            if (building.Rooms.Any(room => !Connected(room.Cells.ToHashSet())))
                errors.Add($"Room partition disconnects cells for {building.Id}");
            var collision = building.CollisionGroups.SelectMany(group => group).ToHashSet();
            if (!collision.SetEquals(own)) errors.Add($"Collision coverage does not match footprint for {building.Id}");

            var entrance = building.Entrance;
            var path = entrance.RouteToRoad;
            if (!own.Contains(entrance.DoorCell) || !own.Contains(entrance.InteriorCell)
                || !Adjacent(entrance.DoorCell, entrance.InteriorCell) || path.Count < 2
                || entrance.InteriorCell != entrance.DoorCell + Vector2I.Up
                || path[0] != entrance.DoorCell + Vector2I.Down
                || !Adjacent(entrance.DoorCell, path[0]) || !plan.Layout.RoadCells.Contains(path[^1])
                || path.Take(path.Count - 1).Any(plan.Layout.RoadCells.Contains)
                || path.Any(allFootprints.Contains)
                || Enumerable.Range(1, path.Count - 1).Any(index => !Adjacent(path[index - 1], path[index])))
                errors.Add($"Entrance is not connected from {building.Id} to a walkable street");
        }

        if (workshop is not null)
        {
            var court = Enumerable.Range(17, 5).SelectMany(y => Enumerable.Range(35, 4).Select(x => new Vector2I(x, y))).ToHashSet();
            if (court.Overlaps(workshop.FootprintCells) || !ReachableToRoad(court, allFootprints, plan.Layout.RoadCells,
                plan.Streets.Width, plan.Streets.Height))
                errors.Add("Workshop courtyard is blocked or not walkable to the street");
        }
        return errors;
    }

    private static Rect2I Bounds(IReadOnlyList<Vector2I> cells)
    {
        if (cells.Count == 0) return new Rect2I();
        int left = cells.Min(cell => cell.X), top = cells.Min(cell => cell.Y);
        return new Rect2I(left, top, cells.Max(cell => cell.X) - left + 1, cells.Max(cell => cell.Y) - top + 1);
    }

    private static bool RoadsConnected(TownPlan plan)
    {
        if (plan.Roads.Count == 0) return false;
        var neighbors = new Dictionary<int, HashSet<int>>();
        foreach (var road in plan.Roads)
        {
            if (!neighbors.TryGetValue(road.StartNode, out var a)) neighbors[road.StartNode] = a = [];
            if (!neighbors.TryGetValue(road.EndNode, out var b)) neighbors[road.EndNode] = b = [];
            a.Add(road.EndNode); b.Add(road.StartNode);
        }
        var seen = new HashSet<int>(); var queue = new Queue<int>();
        queue.Enqueue(plan.Roads[0].StartNode);
        while (queue.TryDequeue(out int node))
            if (seen.Add(node) && neighbors.TryGetValue(node, out var next))
                foreach (int neighbor in next) queue.Enqueue(neighbor);
        return seen.Count == plan.Nodes.Count;
    }

    private static bool ReachableToRoad(HashSet<Vector2I> starts, HashSet<Vector2I> buildings,
        IReadOnlySet<Vector2I> roads, int width, int height)
    {
        var seen = new HashSet<Vector2I>(); var queue = new Queue<Vector2I>();
        foreach (var start in starts) if (!buildings.Contains(start)) { queue.Enqueue(start); seen.Add(start); }
        while (queue.TryDequeue(out var cell))
        {
            if (roads.Contains(cell)) return true;
            foreach (var direction in Directions)
            {
                var next = cell + direction;
                if (next.X < 0 || next.Y < 0 || next.X >= width || next.Y >= height
                    || buildings.Contains(next) || !seen.Add(next)) continue;
                queue.Enqueue(next);
            }
        }
        return false;
    }

    private static bool Connected(HashSet<Vector2I> cells)
    {
        if (cells.Count == 0) return false;
        var seen = new HashSet<Vector2I>(); var queue = new Queue<Vector2I>();
        queue.Enqueue(cells.First());
        while (queue.TryDequeue(out var cell))
            if (seen.Add(cell))
                foreach (var direction in Directions)
                    if (cells.Contains(cell + direction)) queue.Enqueue(cell + direction);
        return seen.Count == cells.Count;
    }

    private static bool Adjacent(Vector2I a, Vector2I b) => Directions.Any(direction => a + direction == b);
}
