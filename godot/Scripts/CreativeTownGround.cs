using Godot;
using System.Linq;

namespace AbyssalLegacy;

internal partial class CreativeTownGround : Node2D
{
    private static readonly Vector2I[] WaterNeighbors =
    [
        new(0, -1), new(1, -1), new(1, 0), new(1, 1),
        new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1)
    ];

    private readonly CreativeTownCatalog _catalog;
    private readonly CreativeTownLayout _layout;
    private readonly bool[,] _naturalWater;
    private const int Cell = CreativeTownCatalog.Cell;

    public CreativeTownGround(CreativeTownCatalog catalog, CreativeTownLayout layout)
    {
        _catalog = catalog;
        _layout = layout;
        _naturalWater = new bool[layout.Size.X, layout.Size.Y];
        for (int y = 0; y < layout.Size.Y; y++)
        for (int x = 0; x < layout.Size.X; x++)
            _naturalWater[x, y] = CreativeTownTerrain.IsWater(new Vector2I(x, y));
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public bool IsWater(Vector2I cell)
    {
        if (cell.X < 0 || cell.Y < 0 || cell.X >= _layout.Size.X || cell.Y >= _layout.Size.Y) return false;
        return _layout.Surfaces.TryGetValue(cell, out var surface) ? surface == "water" : _naturalWater[cell.X, cell.Y];
    }

    public override void _Draw()
    {
        var meadow = _catalog.Texture(CreativeTownCatalog.Art + "Building/meadow_pattern.png");
        var water = _catalog.Texture(CreativeTownCatalog.Art + "Water/water_autotile.png");
        var land = new Vector2(_layout.Size.X * Cell, _layout.Size.Y * Cell);
        TextureRepeat = TextureRepeatEnum.Enabled;
        DrawTextureRect(meadow, new Rect2(Vector2.Zero, land), true);
        foreach (var (cell, id) in _layout.Surfaces)
        {
            if (id == "water" || !_catalog.Items.TryGetValue(id, out var entry) || entry.Region is not { } region) continue;
            DrawTextureRectRegion(_catalog.Texture(entry.TexturePath), TileRect(cell), region);
        }
        DrawFloorEdges();
        for (int y = 0; y < _layout.Size.Y; y++)
        for (int x = 0; x < _layout.Size.X; x++)
        {
            var cell = new Vector2I(x, y);
            if (IsWater(cell))
                DrawTextureRectRegion(water, TileRect(cell), _catalog.WaterRegions[WaterMask(cell)]);
        }
    }

    private void DrawFloorEdges()
    {
        const int half = Cell / 2;
        var walls = _layout.Fixtures.Values
            .Where(fixture => fixture.Id is "timber_wall" or "wood_gate")
            .SelectMany(fixture => CreativeTownLayout.Footprint(fixture).Select(point => (point, fixture)))
            .ToDictionary(entry => entry.point, entry => entry.fixture);
        foreach (var (point, fixture) in walls)
        {
            if (_layout.Surfaces.ContainsKey(point)) continue;
            if (fixture.Id == "wood_gate")
            {
                var direction = fixture.Rotation % 2 == 0 ? Vector2I.Up : Vector2I.Left;
                var threshold = new Rect2I(0, 0, Cell, Cell);
                if (!DrawFloorPart(point, direction, threshold)) DrawFloorPart(point, -direction, threshold);
            }
            DrawFloorPart(point, Vector2I.Up, new Rect2I(0, 0, Cell, half));
            DrawFloorPart(point, Vector2I.Down, new Rect2I(0, half, Cell, half));
            DrawFloorPart(point, Vector2I.Left, new Rect2I(0, 0, half, Cell));
            DrawFloorPart(point, Vector2I.Right, new Rect2I(half, 0, half, Cell));

            for (int y = -1; y <= 1; y += 2)
            for (int x = -1; x <= 1; x += 2)
            {
                if (!walls.ContainsKey(point + new Vector2I(x, 0)) || !walls.ContainsKey(point + new Vector2I(0, y))) continue;
                var part = new Rect2I(x > 0 ? half : 0, y > 0 ? half : 0, half, half);
                DrawFloorPart(point, new Vector2I(x, y), part);
            }
        }
    }

    private bool DrawFloorPart(Vector2I wall, Vector2I neighbor, Rect2I part)
    {
        if (!_layout.Surfaces.TryGetValue(wall + neighbor, out var id)
            || !IsWallEdgeSurface(id)
            || !_catalog.Items.TryGetValue(id, out var asset)
            || asset.Region is not { } region)
            return false;
        var target = new Rect2((Vector2)wall * Cell + (Vector2)part.Position, part.Size);
        var source = new Rect2(region.Position + part.Position, part.Size);
        DrawTextureRectRegion(_catalog.Texture(asset.TexturePath), target, source);
        return true;
    }

    private static bool IsWallEdgeSurface(string? id) =>
        CreativeTownLayout.IsCompletedFloor(id) || id is "dirt_path" or "sand";

    private int WaterMask(Vector2I cell)
    {
        int mask = 0;
        for (int i = 0; i < WaterNeighbors.Length; i++)
            if (IsWater(cell + WaterNeighbors[i])) mask |= 1 << i;
        for (int i = 1; i < 8; i += 2)
        {
            int adjacent = (1 << (i - 1)) | (1 << ((i + 1) % 8));
            if ((mask & adjacent) != adjacent) mask &= ~(1 << i);
        }
        return mask;
    }

    private static Rect2 TileRect(Vector2I cell) => new((Vector2)cell * Cell, Vector2.One * Cell);
}
