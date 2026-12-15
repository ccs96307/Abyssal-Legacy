using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class DungeonWorld
{
    private const int MaxPursuitDistance = 36;
    private const int MaxPursuitFields = 8;
    private static readonly Vector2I[] PursuitDirections = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
    private readonly record struct PursuitStep(Vector2I NextCell, int Distance);
    private readonly Dictionary<Vector2I, Dictionary<Vector2I, PursuitStep>> _pursuitFields = new();
    private readonly Queue<Vector2I> _pursuitFieldOrder = new();
    private int _pursuitGeneration = -1;

    internal Vector2 PursuitWaypoint(Vector2 position, Vector2 target)
    {
        var goal = WorldToCell(target);
        var own = WorldToCell(position);
        if (own == goal || !IsWalkable(goal) || !IsWalkable(own)) return target;
        if (PursuitField(goal).TryGetValue(own, out var step)) return CellCenter(step.NextCell);
        return _floor > 0 ? position : target;
    }

    internal bool CanHearAlongDungeonPath(Vector2 position, Vector2 target, int maxTiles)
    {
        var own = WorldToCell(position);
        var goal = WorldToCell(target);
        var offset = (own - goal).Abs();
        return offset.X + offset.Y <= maxTiles && IsWalkable(own) && IsWalkable(goal)
            && PursuitField(goal).TryGetValue(own, out var step) && step.Distance <= maxTiles;
    }

    // Reverse searches are shared by enemies pursuing the same map cell. Keep a
    // small set because nearby rivals can select a different target from the hero.
    private Dictionary<Vector2I, PursuitStep> PursuitField(Vector2I goal)
    {
        if (_pursuitGeneration != _generation)
        {
            _pursuitFields.Clear();
            _pursuitFieldOrder.Clear();
            _pursuitGeneration = _generation;
        }
        if (_pursuitFields.TryGetValue(goal, out var field)) return field;
        int maxDistance = _floor > 0 ? MaxPursuitDistance : 16;
        field = new Dictionary<Vector2I, PursuitStep> { [goal] = new(goal, 0) };
        var open = new Queue<Vector2I>();
        open.Enqueue(goal);
        while (open.TryDequeue(out var current))
        {
            int distance = field[current].Distance + 1;
            if (distance > maxDistance) continue;
            foreach (var direction in PursuitDirections)
            {
                var adjacent = current + direction;
                if (IsWalkable(adjacent) && field.TryAdd(adjacent, new(current, distance)))
                    open.Enqueue(adjacent);
            }
        }
        if (_pursuitFieldOrder.Count == MaxPursuitFields)
            _pursuitFields.Remove(_pursuitFieldOrder.Dequeue());
        _pursuitFieldOrder.Enqueue(goal);
        _pursuitFields.Add(goal, field);
        return field;
    }
}
