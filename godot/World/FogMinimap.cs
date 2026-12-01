using Godot;
using System;
using System.Collections.Generic;
using AbyssalLegacy.Art;

namespace AbyssalLegacy;

[GlobalClass]
public partial class FogMinimap : Control
{
    [Export(PropertyHint.Range, "2,12,1")] public int RevealRadiusTiles { get; set; } = 5;
    public DungeonWorld? Dungeon { get; private set; }
    public Node2D? Player { get; private set; }
    private static readonly Vector2I[] Steps = { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left };
    private const string OverworldIconPath = "res://Assets/Art/Overworld/world_map_icons.png";
    private const string DragonIconPath = "res://Assets/Art/Overworld/Regions/dragon_map_icon.png";
    private static readonly Dictionary<string, Vector2I> SurfaceIconCells = new()
    {
        ["ocean"] = new(0, 0), ["meadow"] = new(1, 0), ["forest"] = new(2, 0),
        ["marsh"] = new(3, 0), ["highland"] = new(4, 0), ["road"] = new(5, 0),
        ["camp"] = new(0, 1), ["town"] = new(1, 1), ["ruin"] = new(2, 1),
        ["bandit"] = new(3, 1), ["megabeast"] = new(4, 1), ["monster"] = new(5, 1),
        ["player"] = new(0, 2), ["order"] = new(1, 2), ["freeholds"] = new(2, 2),
        ["info"] = new(3, 2), ["compass"] = new(4, 2), ["section"] = new(5, 2),
    };
    private readonly Dictionary<Vector2I, Vector2I> _towardsGoal = new();
    private Font? _font;
    private Image? _map;
    private ImageTexture? _texture;
    private Vector2I _cell;
    private Vector2I _goal;
    private bool _overview, _chinese = true;
    private OverworldState? _surfaceState;
    private Vector2I _surfaceCell;
    private Texture2D? _surfaceIcons;
    private Texture2D? _dragonIcon;

    public bool IsOverview => _overview;

    public FogMinimap()
    {
        CustomMinimumSize = new Vector2(154, 107);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        FocusMode = FocusModeEnum.None;
    }

    public void SetLanguage(bool chinese) { _chinese = chinese; QueueRedraw(); }
    public void ToggleOverview() { _overview = !_overview; QueueRedraw(); }

    public void Configure(DungeonWorld dungeon, Node2D player)
    {
        _font ??= PixelUi.Font;
        _surfaceState = null;
        _overview = false;
        Dungeon = dungeon;
        Player = player;
        _cell = DungeonWorld.WorldToCell(player.GlobalPosition);
        Dungeon.RevealAtWorldPosition(player.GlobalPosition, RevealRadiusTiles);
        RefreshExploredTexture();
        SetDestination(dungeon.FloorIndex == 5 ? dungeon.GetGuardianPosition() : dungeon.GetDescentPosition());
    }

    public void ConfigureSurface(OverworldState state, Vector2I cell)
    {
        _font ??= PixelUi.Font;
        _surfaceIcons ??= GD.Load<Texture2D>(OverworldIconPath);
        if (_dragonIcon is null && ResourceLoader.Exists(DragonIconPath))
            _dragonIcon = GD.Load<Texture2D>(DragonIconPath);
        _surfaceState = state;
        _surfaceCell = cell;
        Dungeon = null;
        Player = null;
        _overview = false;
        QueueRedraw();
    }

    public void SetSurfaceCell(Vector2I cell, bool resetOverview = false)
    {
        _surfaceCell = cell;
        if (resetOverview) _overview = false;
        QueueRedraw();
    }

    public void SetDestination(Vector2 point)
    {
        _goal = DungeonWorld.WorldToCell(point);
        _towardsGoal.Clear();
        if (Dungeon is null || !Dungeon.IsWalkable(_goal)) return;
        var queue = new Queue<Vector2I>();
        queue.Enqueue(_goal);
        _towardsGoal[_goal] = _goal;
        while (queue.TryDequeue(out var current))
        {
            foreach (var step in Steps)
            {
                var next = current + step;
                if (!Dungeon.IsWalkable(next) || !_towardsGoal.TryAdd(next, current)) continue;
                queue.Enqueue(next);
            }
        }
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!GodotObject.IsInstanceValid(Dungeon) || !GodotObject.IsInstanceValid(Player)) return;
        var cell = DungeonWorld.WorldToCell(Player!.GlobalPosition);
        if (_cell == cell) return;
        _cell = cell;
        if (Dungeon!.RevealAtWorldPosition(Player.GlobalPosition, RevealRadiusTiles))
        {
            PaintCells(cell - Vector2I.One * RevealRadiusTiles, cell + Vector2I.One * RevealRadiusTiles);
            _texture!.Update(_map!);
        }
        QueueRedraw();
    }

    public void RefreshExploredTexture()
    {
        if (Dungeon is null) return;
        _map = Image.CreateEmpty(DungeonWorld.MapWidth, DungeonWorld.MapHeight, false, Image.Format.Rgba8);
        _map.Fill(Colors.Transparent);
        PaintCells(Vector2I.Zero, new Vector2I(DungeonWorld.MapWidth - 1, DungeonWorld.MapHeight - 1));
        _texture = ImageTexture.CreateFromImage(_map);
        QueueRedraw();
    }

    private void PaintCells(Vector2I from, Vector2I to)
    {
        for (int y = Mathf.Max(0, from.Y); y <= Mathf.Min(DungeonWorld.MapHeight - 1, to.Y); y++)
        for (int x = Mathf.Max(0, from.X); x <= Mathf.Min(DungeonWorld.MapWidth - 1, to.X); x++)
        {
            var cell = new Vector2I(x,y);
            if (!Dungeon!.IsExplored(cell)) continue;
            var color = Dungeon.GetTileKind(cell) switch {
                (int)DungeonTileKind.Wall => new Color("#374e52"),
                (int)DungeonTileKind.Door => new Color("#c8a15c"),
                (int)DungeonTileKind.Floor => new Color("#678984"),
                _ => Colors.Transparent
            };
            _map!.SetPixel(x, y, color);
        }
    }

    public override void _Draw()
    {
        DrawStyleBox(_frame ??= PixelUi.Frame(new Color("#101b20ee"), new Color("#98805b")), new Rect2(Vector2.Zero, Size));
        if (_surfaceState is not null)
        {
            DrawSurfaceMap(_surfaceState);
            return;
        }
        if (_texture is null) return;
        var available = Size - new Vector2(12, 26);
        var extent = _overview ? new Vector2(DungeonWorld.MapWidth, DungeonWorld.MapHeight) : new Vector2(36, 24);
        float scale = Mathf.Min(available.X / extent.X, available.Y / extent.Y);
        var mapSize = extent * scale;
        var frame = new Rect2(new Vector2(Mathf.Round((Size.X - mapSize.X) / 2), 5), mapSize);
        var origin = (((Vector2)_cell + Vector2.One * .5f) - extent * .5f).Floor().Clamp(Vector2.Zero,
            new Vector2(DungeonWorld.MapWidth, DungeonWorld.MapHeight) - extent);
        DrawTextureRectRegion(_texture, frame, new Rect2(origin, extent));
        Vector2 Project(Vector2I cell) => frame.Position + ((Vector2)cell + Vector2.One * .5f - origin) * scale;
        var player = Project(_cell).Round();
        if (_towardsGoal.ContainsKey(_cell))
        {
            var ahead = _cell;
            for (int i = 0; i < 9; i++) ahead = _towardsGoal[ahead];
            if (ahead != _cell)
            {
                var angle = ((Vector2)(ahead - _cell)).Angle();
                var d = Vector2.FromAngle(Mathf.Round(angle / (Mathf.Pi / 4)) * (Mathf.Pi / 4)).Round();
                var wing = d.Orthogonal();
                var tip = player + d * 10;
                var ink = new Color("#f3bd6e");
                for (int i = 0; i < 4; i++) Mark(tip - d * i, 2, ink);
                Mark(tip - d * 2 + wing * 2, 2, ink);
                Mark(tip - d * 2 - wing * 2, 2, ink);
            }
            if (Dungeon!.IsExplored(_goal) && frame.HasPoint(Project(_goal)))
            {
                var goal = Project(_goal).Round();
                Mark(goal, 8, new Color("#eeb65a"));
                Mark(goal, 4, new Color("#16222a"));
            }
        }
        Mark(player, 8, new Color("#142127"));
        Mark(player, 4, new Color("#fff1bd"));
        var label = _chinese ? (_overview ? "全層地圖" : "附近地形") : (_overview ? "FLOOR CHART" : "LOCAL MAP");
        var font = _font ?? ThemeDB.FallbackFont;
        DrawString(font, new Vector2(8, Size.Y - 6), label, HorizontalAlignment.Left, -1, 10, new Color("#cdbf9e"));
        DrawString(font, new Vector2(Size.X - 31, Size.Y - 6), "TAB", HorizontalAlignment.Left, -1, 10, new Color("#90a5a0"));
    }

    private void DrawSurfaceMap(OverworldState state)
    {
        var available = Size - new Vector2(12, 42);
        var extent = _overview ? new Vector2(OverworldState.Width, OverworldState.Height) : new Vector2(5, 3);
        float cellSize = Mathf.Min(available.X / extent.X, available.Y / extent.Y);
        var mapSize = extent * cellSize;
        var frame = new Rect2(new Vector2(Mathf.Round((Size.X - mapSize.X) * .5f), 20), mapSize);
        var topLeft = _overview
            ? Vector2I.Zero
            : new Vector2I(Mathf.Clamp(_surfaceCell.X - 2, 0, Math.Max(0, OverworldState.Width - 5)),
                Mathf.Clamp(_surfaceCell.Y - 1, 0, Math.Max(0, OverworldState.Height - 3)));
        Vector2 Center(Vector2I cell) => frame.Position + ((Vector2)(cell - topLeft) + Vector2.One * .5f) * cellSize;
        bool InView(Vector2I cell) => cell.X >= topLeft.X && cell.Y >= topLeft.Y
            && cell.X < topLeft.X + extent.X && cell.Y < topLeft.Y + extent.Y;

        DrawRect(new Rect2(frame.Position - Vector2.One * 3, frame.Size + Vector2.One * 6), new Color("#090e10"));
        DrawRect(new Rect2(frame.Position - Vector2.One * 2, frame.Size + Vector2.One * 4), new Color("#586252"));
        DrawRect(new Rect2(frame.Position - Vector2.One, frame.Size + Vector2.One * 2), new Color("#111719"));
        DrawRect(frame, new Color("#171f20"));

        for (int y = 0; y < (int)extent.Y; y++)
        for (int x = 0; x < (int)extent.X; x++)
        {
            var position = topLeft + new Vector2I(x, y);
            var rect = new Rect2(frame.Position + new Vector2(x, y) * cellSize, Vector2.One * cellSize);
            var cell = state.CellAt(position);
            if (cell is not { Visited: true })
            {
                DrawUnknownRelief(rect, position, cellSize);
                continue;
            }

            Color terrain = cell.Biome switch
            {
                OverworldBiome.Ocean => new Color("#28545c"),
                OverworldBiome.Meadow => new Color("#627846"),
                OverworldBiome.Forest => new Color("#34543e"),
                OverworldBiome.Marsh => new Color("#50644c"),
                OverworldBiome.Highland => new Color("#77725d"),
                _ => new Color("#4f6250"),
            };
            DrawRect(rect, terrain.Darkened(.28f));
            DrawRect(new Rect2(rect.Position + Vector2.One, rect.Size - Vector2.One * 2), terrain);
            DrawTerrainRelief(rect, position, cell.Biome, cellSize);
            var iconSize = Mathf.Min(24f, cellSize * (_overview ? .78f : .72f));
            DrawSurfaceIcon(SurfaceBiomeIcon(cell.Biome), new Rect2(Center(position) - Vector2.One * iconSize * .5f,
                Vector2.One * iconSize), new Color("#f3efdc"));
        }

        foreach (var road in state.Roads)
        {
            for (int i = 0; i + 1 < road.Points.Count; i++)
            {
                var from = road.Points[i];
                var to = road.Points[i + 1];
                if (!InView(from) || !InView(to) || !state.IsVisited(from) || !state.IsVisited(to)) continue;
                DrawLine(Center(from), Center(to), new Color("#101514"), Mathf.Max(4, cellSize * .24f), true);
                DrawLine(Center(from), Center(to), new Color("#bc9b64"), Mathf.Max(2, cellSize * .12f), true);
            }
        }

        foreach (var marker in state.Markers)
        {
            if (!InView(marker.Position) || !state.IsVisited(marker.Position)) continue;
            bool sharesPlayerCell = marker.Position == _surfaceCell;
            Vector2 center = Center(marker.Position);
            if (sharesPlayerCell) center -= Vector2.One * cellSize * .20f;
            string icon = SurfaceMarkerIcon(marker.Kind);
            Color color = marker.Kind switch
            {
                "camp" => new Color("#f0d58e"),
                "dragon_lair" => new Color("#d2a9c6"),
                "town" or "ruin" => new Color("#dfbd78"),
                "bandit" => new Color("#d66d68"),
                "megabeast" => new Color("#cf786d"),
                _ => new Color("#c2c9b6"),
            };
            float size = Mathf.Min(_dragonIcon is not null && marker.Kind == "dragon_lair" ? 23f : 20f,
                cellSize * (sharesPlayerCell ? .54f : .7f));
            DrawRect(new Rect2(center - Vector2.One * size * .5f - Vector2.One, Vector2.One * (size + 2)), new Color("#101719"));
            DrawSurfaceIcon(icon, new Rect2(center - Vector2.One * size * .5f, Vector2.One * size), color);
        }

        if (state.IsVisited(_surfaceCell) && InView(_surfaceCell))
        {
            var center = Center(_surfaceCell) + Vector2.One * cellSize * .20f;
            float size = Mathf.Min(19f, cellSize * .54f);
            DrawRect(new Rect2(center - Vector2.One * size * .5f - Vector2.One, Vector2.One * (size + 2)), new Color("#101719"));
            DrawSurfaceIcon("player", new Rect2(center - Vector2.One * size * .5f, Vector2.One * size), new Color("#fff4ca"));
        }

        var font = _font ?? ThemeDB.FallbackFont;
        DrawSurfaceLegend(font);
        string label = _overview
            ? (_chinese ? "區域巡覽" : "REGION SURVEY")
            : (_chinese ? "附近地區" : "LOCAL REGION");
        string hint = _chinese ? "M 世界圖" : "M ATLAS";
        DrawString(font, new Vector2(8, Size.Y - 6), label, HorizontalAlignment.Left, -1, 9, new Color("#cdbf9e"));
        DrawString(font, new Vector2(Size.X - 52, Size.Y - 6), hint, HorizontalAlignment.Left, -1, 9, new Color("#90a5a0"));
    }

    private void DrawUnknownRelief(Rect2 rect, Vector2I position, float cellSize)
    {
        // Fog is a continuous, unclassified field. Avoid tile outlines that imply a revealed grid.
        DrawRect(rect, new Color("#202a2b"));
        uint hash = unchecked((uint)(position.X * 73856093 ^ position.Y * 19349663));
        var fleck = new Color("#78807a24");
        for (int i = 0; i < 7; i++)
        {
            hash = hash * 1664525u + 1013904223u;
            float x = rect.Position.X + 4 + hash % (uint)Math.Max(1, (int)cellSize - 8);
            hash = hash * 1664525u + 1013904223u;
            float y = rect.Position.Y + 4 + hash % (uint)Math.Max(1, (int)cellSize - 8);
            DrawRect(new Rect2(x, y, i % 3 == 0 ? 3 : 2, 1), fleck);
        }
    }

    private void DrawTerrainRelief(Rect2 rect, Vector2I position, OverworldBiome biome, float cellSize)
    {
        if (cellSize < 16) return;
        var tint = new Color("#eee6c044");
        switch (biome)
        {
            case OverworldBiome.Forest:
                DrawRect(new Rect2(rect.Position + new Vector2(cellSize * .18f, cellSize * .22f), Vector2.One * 2), tint);
                DrawRect(new Rect2(rect.Position + new Vector2(cellSize * .72f, cellSize * .68f), Vector2.One * 2), tint);
                break;
            case OverworldBiome.Highland:
                DrawLine(rect.Position + new Vector2(cellSize * .16f, cellSize * .78f), rect.Position + new Vector2(cellSize * .42f, cellSize * .42f), tint, 1, true);
                DrawLine(rect.Position + new Vector2(cellSize * .42f, cellSize * .42f), rect.Position + new Vector2(cellSize * .68f, cellSize * .78f), tint, 1, true);
                break;
            case OverworldBiome.Marsh:
                DrawLine(rect.Position + new Vector2(cellSize * .16f, cellSize * .78f), rect.Position + new Vector2(cellSize * .34f, cellSize * .70f), tint, 1, true);
                DrawLine(rect.Position + new Vector2(cellSize * .65f, cellSize * .30f), rect.Position + new Vector2(cellSize * .84f, cellSize * .24f), tint, 1, true);
                break;
            case OverworldBiome.Ocean:
                DrawLine(rect.Position + new Vector2(cellSize * .15f, cellSize * .30f), rect.Position + new Vector2(cellSize * .34f, cellSize * .34f), tint, 1, true);
                DrawLine(rect.Position + new Vector2(cellSize * .66f, cellSize * .64f), rect.Position + new Vector2(cellSize * .85f, cellSize * .68f), tint, 1, true);
                break;
            default:
                uint seed = unchecked((uint)(position.X * 1664525 + position.Y * 1013904223));
                float x = rect.Position.X + 5 + seed % (uint)Math.Max(1, (int)cellSize - 10);
                DrawRect(new Rect2(x, rect.Position.Y + cellSize * .72f, 2, 2), tint);
                break;
        }
    }

    private void DrawSurfaceLegend(Font font)
    {
        DrawSurfaceIcon("road", new Rect2(8, 4, 13, 13), new Color("#d8b879"));
        DrawString(font, new Vector2(24, 14), _chinese ? "道路" : "PATH", HorizontalAlignment.Left, -1, 8, new Color("#d4c9a9"));
        DrawSurfaceIcon("player", new Rect2(80, 4, 13, 13), new Color("#fff1bd"));
        DrawString(font, new Vector2(96, 14), _chinese ? "你" : "YOU", HorizontalAlignment.Left, -1, 8, new Color("#d4c9a9"));
    }

    private void DrawSurfaceIcon(string key, Rect2 destination, Color tint)
    {
        if (key == "dragon_lair" && _dragonIcon is not null)
        {
            DrawTextureRect(_dragonIcon, destination, false, tint);
            return;
        }
        string atlasKey = key == "dragon_lair" ? "ruin" : key;
        if (_surfaceIcons is null || !SurfaceIconCells.TryGetValue(atlasKey, out var cell)) return;
        DrawTextureRectRegion(_surfaceIcons, destination,
            new Rect2((Vector2)(cell * 24), new Vector2(24, 24)), tint, false, true);
    }

    private static string SurfaceBiomeIcon(OverworldBiome biome) => biome switch
    {
        OverworldBiome.Ocean => "ocean",
        OverworldBiome.Forest => "forest",
        OverworldBiome.Marsh => "marsh",
        OverworldBiome.Highland => "highland",
        _ => "meadow",
    };

    private static string SurfaceMarkerIcon(string kind) => kind switch
    {
        "camp" => "camp",
        "dragon_lair" => "dragon_lair",
        "town" => "town",
        "ruin" => "ruin",
        "bandit" => "bandit",
        "megabeast" => "megabeast",
        _ => "monster",
    };

    private StyleBoxTexture? _frame;

    private void Mark(Vector2 center, int width, Color ink) =>
        DrawRect(new Rect2(center - Vector2.One * (width / 2), Vector2.One * width), ink);
}
