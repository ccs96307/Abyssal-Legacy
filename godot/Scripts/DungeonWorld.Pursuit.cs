using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class DungeonWorld
{
    private static readonly Vector2I[] PursuitDirections = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
    private readonly Dictionary<Vector2I, Vector2I> _pursuitSteps = new();
    private Vector2I _pursuitGoal = new(-1, -1);
    private int _pursuitGeneration = -1;

    // Reverse search is shared by the pursuers on this level and invalidated
    // when their target enters a different tile or the map is regenerated.
    internal Vector2 PursuitWaypoint(Vector2 position, Vector2 target)
    {
        const int searchRadius = 16;
        var goal = WorldToCell(target);
        var own = WorldToCell(position);
        if (own == goal || !IsWalkable(goal)) return target;
        if (goal != _pursuitGoal || _pursuitGeneration != _generation)
        {
            _pursuitGoal = goal;
            _pursuitGeneration = _generation;
            _pursuitSteps.Clear();
            _pursuitSteps[goal] = goal;
            var open = new Queue<Vector2I>();
            open.Enqueue(goal);
            while (open.TryDequeue(out var next))
            {
                foreach (var direction in PursuitDirections)
                {
                    var adjacent = next + direction;
                    var offset = (adjacent - goal).Abs();
                    if (offset.X + offset.Y > searchRadius ||
                        !IsWalkable(adjacent) || !_pursuitSteps.TryAdd(adjacent, next)) continue;
                    open.Enqueue(adjacent);
                }
            }
        }
        return _pursuitSteps.TryGetValue(own, out var nextCell) ? CellCenter(nextCell) : target;
    }
}
