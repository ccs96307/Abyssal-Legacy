using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

/// <summary>Checks outdoor 7px movement and every furnished indoor floor graph.</summary>
internal static class TownWalkAudit
{
    private const int CellPixels = ProceduralTownExperiment.TilePixels;
    private const int StepPixels = CellPixels / 4; // includes the exact centers and midpoints
    private const float ActorRadius = 7f;
    private static readonly Vector2I[] Directions =
        [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

    internal static string[] Validate(ProceduralTownExperiment town, IReadOnlyList<TownPropBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(bodies);
        var errors = new List<string>();
        ValidateOutdoor(town, bodies, errors);
        ValidateInteriors(town, errors);
        return errors.ToArray();
    }

    private static void ValidateOutdoor(ProceduralTownExperiment town,
        IReadOnlyList<TownPropBody> bodies, List<string> errors)
    {
        var streets = town.Streets;
        int maxX = streets.Width * CellPixels;
        int maxY = streets.Height * CellPixels;
        int columns = maxX / StepPixels + 1;
        int rows = maxY / StepPixels + 1;
        int count = columns * rows;
        var blockedBuildingCells = town.Layout.Buildings.SelectMany(building => building.FootprintCells).ToHashSet();
        var bodiesByCell = IndexBodies(bodies, streets.Width, streets.Height);
        var walkable = new bool[count];
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < columns; x++)
        {
            var point = new Vector2(x * StepPixels, y * StepPixels);
            walkable[y * columns + x] = IsOutdoorWalkable(point, town, blockedBuildingCells, bodiesByCell);
        }

        var roadCells = town.Layout.RoadCells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
        if (roadCells.Length == 0)
        {
            errors.Add("Outdoor walk audit found no road cells to start from.");
            return;
        }

        // Seed from one clear road center, then require every road/access center
        // to be reachable through the same four-neighbor graph.
        Vector2I? start = roadCells.Where(cell => IsInBounds(cell, streets.Width, streets.Height)
                && walkable[IndexAt(Center(cell), columns, rows)])
            .Select(cell => (Vector2I?)cell).FirstOrDefault();
        if (start is null)
        {
            errors.Add("Outdoor walk audit found no walkable road center.");
            return;
        }

        var reached = new bool[count];
        var queue = new int[count];
        int head = 0, tail = 0;
        int startIndex = IndexAt(Center(start.Value), columns, rows);
        reached[startIndex] = true;
        queue[tail++] = startIndex;
        while (head < tail)
        {
            int index = queue[head++];
            int x = index % columns;
            int y = index / columns;
            Visit(x - 1, y);
            Visit(x + 1, y);
            Visit(x, y - 1);
            Visit(x, y + 1);
        }

        int unreachableRoads = 0;
        Vector2I firstUnreachableRoad = default;
        foreach (var cell in roadCells)
        {
            if (IsInBounds(cell, streets.Width, streets.Height)
                && IsReached(Center(cell))) continue;
            if (unreachableRoads++ == 0) firstUnreachableRoad = cell;
        }
        if (unreachableRoads > 0)
            errors.Add($"Outdoor movement cannot reach {unreachableRoads} of {roadCells.Length} road centers (first: {firstUnreachableRoad}).");

        foreach (var dock in town.Docks)
        {
            for (int t = 0; t <= dock.Length - 16; t += StepPixels)
                if (!IsReached(dock.Start + dock.Axis * t))
                {
                    errors.Add($"Pier at {dock.Start} is disconnected at {t}px.");
                    break;
                }
            if (IsOutdoorWalkable(dock.End, town, blockedBuildingCells, bodiesByCell))
                errors.Add($"Unprotected pier end at {dock.End}.");
        }

        int unreachableAccess = 0;
        string firstUnreachableAccess = "";
        foreach (var building in town.Layout.Buildings.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            foreach (var cell in building.Entrance.RouteToRoad)
            {
                if (IsInBounds(cell, streets.Width, streets.Height) && IsReached(Center(cell))) continue;
                if (unreachableAccess++ == 0) firstUnreachableAccess = $"{building.Id} at {cell}";
            }
        }
        if (unreachableAccess > 0)
            errors.Add($"Outdoor movement cannot reach {unreachableAccess} access centers (first: {firstUnreachableAccess}).");

        bool IsReached(Vector2 point)
        {
            int index = IndexAt(point, columns, rows);
            return walkable[index] && reached[index];
        }

        void Visit(int x, int y)
        {
            if ((uint)x >= (uint)columns || (uint)y >= (uint)rows) return;
            int next = y * columns + x;
            if (walkable[next] && !reached[next])
            {
                reached[next] = true;
                queue[tail++] = next;
            }
        }
    }

    internal static void ValidateInteriors(ProceduralTownExperiment town, List<string> errors)
    {
        var constructions = ProceduralTownArchitecture.Plan(town).ToDictionary(
            construction => construction.Structure.Building.Id, StringComparer.Ordinal);
        foreach (var building in town.Layout.Buildings.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            if (!constructions.TryGetValue(building.Id, out var construction))
            {
                errors.Add($"Interior walk audit has no elevation for {building.Id}.");
                continue;
            }

            ProceduralTownInteriors.RoomView room;
            try
            {
                room = ProceduralTownInteriors.Build(building, construction.Elevation);
            }
            catch (Exception exception)
            {
                errors.Add($"Interior walk audit could not build {building.Id}: {exception.Message}");
                continue;
            }

            try
            {
                if ((int)room.Root.GetMeta("furniture_count") == 0)
                    errors.Add($"Empty interior {building.Id}.");
                Vector2 gate = TownProjection.UnprojectGround(construction.Elevation.Portal) + Vector2.Down * 12;
                if (gate.DistanceTo(room.DoorOutside) >= 25f)
                    errors.Add($"Door interaction out of reach for {building.Id}.");
                var floor = room.FloorCells.ToHashSet();
                var blocked = room.BlockedCells.ToHashSet();
                var invalidFurniture = blocked.Count(cell => !floor.Contains(cell));
                if (invalidFurniture > 0)
                    errors.Add($"Interior furniture for {building.Id} occupies {invalidFurniture} cell(s) outside its floor.");

                var entrance = building.Entrance.InteriorCell;
                if (!floor.Contains(entrance) || blocked.Contains(entrance))
                {
                    errors.Add($"Interior entrance for {building.Id} is not walkable.");
                    continue;
                }

                var reachable = new HashSet<Vector2I> { entrance };
                var queue = new Queue<Vector2I>();
                queue.Enqueue(entrance);
                while (queue.TryDequeue(out var cell))
                foreach (var direction in Directions)
                {
                    var next = cell + direction;
                    if (floor.Contains(next) && !blocked.Contains(next) && reachable.Add(next))
                        queue.Enqueue(next);
                }

                int openCells = floor.Count - blocked.Count(cell => floor.Contains(cell));
                if (reachable.Count != openCells)
                    errors.Add($"Interior {building.Id} has {openCells - reachable.Count} open floor cell(s) disconnected from its entrance.");
            }
            finally
            {
                room.Root.Free();
            }
        }
    }

    private static bool IsOutdoorWalkable(Vector2 center, ProceduralTownExperiment town,
        HashSet<Vector2I> buildingCells, Dictionary<Vector2I, List<TownPropBody>> bodiesByCell)
    {
        ReadOnlySpan<Vector2> samples =
        [
            center,
            center + new Vector2(-ActorRadius, -ActorRadius),
            center + new Vector2(ActorRadius, -ActorRadius),
            center + new Vector2(-ActorRadius, ActorRadius),
            center + new Vector2(ActorRadius, ActorRadius),
        ];
        foreach (var sample in samples)
        {
            int x = Mathf.FloorToInt(sample.X / CellPixels);
            int y = Mathf.FloorToInt(sample.Y / CellPixels);
            if ((uint)x >= (uint)town.Streets.Width || (uint)y >= (uint)town.Streets.Height) return false;
            int cellIndex = y * town.Streets.Width + x;
            if ((town.Streets.TerrainCost[cellIndex] >= 20f && !town.OnDeck(sample)) || buildingCells.Contains(new Vector2I(x, y))) return false;
        }

        var bodyCell = new Vector2I(Mathf.FloorToInt(center.X / CellPixels), Mathf.FloorToInt(center.Y / CellPixels));
        if (!bodiesByCell.TryGetValue(bodyCell, out var nearby)) return true;
        return !nearby.Any(body => body.Blocks(center, ActorRadius));
    }

    internal static Dictionary<Vector2I, List<TownPropBody>> IndexBodies(
        IReadOnlyList<TownPropBody> bodies, int width, int height)
    {
        var index = new Dictionary<Vector2I, List<TownPropBody>>();
        foreach (var body in bodies)
        {
            if (body.Bounds.Size.X < 0 || body.Bounds.Size.Y < 0) continue;
            var bounds = body.Bounds.Grow(ActorRadius);
            int minX = Math.Max(0, Mathf.FloorToInt(bounds.Position.X / CellPixels));
            int minY = Math.Max(0, Mathf.FloorToInt(bounds.Position.Y / CellPixels));
            int maxX = Math.Min(width - 1, Mathf.FloorToInt((bounds.End.X - .001f) / CellPixels));
            int maxY = Math.Min(height - 1, Mathf.FloorToInt((bounds.End.Y - .001f) / CellPixels));
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                var key = new Vector2I(x, y);
                if (!index.TryGetValue(key, out var candidates)) index[key] = candidates = new List<TownPropBody>();
                candidates.Add(body);
            }
        }
        return index;
    }

    private static int IndexAt(Vector2 point, int columns, int rows)
    {
        int x = Mathf.Clamp(Mathf.RoundToInt(point.X / StepPixels), 0, columns - 1);
        int y = Mathf.Clamp(Mathf.RoundToInt(point.Y / StepPixels), 0, rows - 1);
        return y * columns + x;
    }

    private static Vector2 Center(Vector2I cell) => ((Vector2)cell + Vector2.One * .5f) * CellPixels;
    private static bool IsInBounds(Vector2I cell, int width, int height) =>
        (uint)cell.X < (uint)width && (uint)cell.Y < (uint)height;
}
