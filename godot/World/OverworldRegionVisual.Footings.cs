using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private readonly HashSet<Vector2I> _propReservations = [];
    private readonly List<(Sprite2D Sprite, Rect2I Area, float RelativeWidth, float Depth)> _propFootings = [];
    private readonly List<Rect2> _propCollision = [];
    internal IReadOnlyList<Rect2> PropFootings => _propCollision;

    private void ReserveProp(Sprite2D sprite, Rect2I area, float relativeWidth, float depth)
    {
        for (int y = area.Position.Y; y < area.End.Y; y++)
        for (int x = area.Position.X; x < area.End.X; x++)
        {
            var cell = new Vector2I(x, y);
            if (!InBounds(cell)) continue;
            if (_walkable[x, y]) _propReservations.Add(cell);
            _walkable[x, y] = false;
        }

        if (depth > 0f)
            _propFootings.Add((sprite, area, relativeWidth, depth));
    }

    // Placement reserves space for the whole drawing, including the parts that
    // overhang the grass. Movement only collides with the object's base.
    internal bool HasTerrainCollision(Vector2I cell) => !IsWalkableCell(cell)
        && (!_propReservations.Contains(cell) || IsWaterCell(cell));

    private void BakePropFootings()
    {
        // All scenery sprites still belong to DepthLayer, so their positions
        // are local to the sector before reparenting for Y-sort.
        foreach (var (sprite, area, relativeWidth, depth) in _propFootings)
        {
            var width = Mathf.Min(area.Size.X * TileSize, sprite.GetRect().Size.X * Mathf.Abs(sprite.Scale.X) * relativeWidth);
            _propCollision.Add(new Rect2(sprite.Position - new Vector2(width * .5f, depth * .75f),
                new Vector2(width, depth)));
        }
        _propFootings.Clear();
    }
}
