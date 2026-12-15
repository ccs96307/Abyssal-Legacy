using Godot;
using System;
using System.Collections.Generic;
using AbyssalLegacy.Application;
using AbyssalLegacy.Art;

namespace AbyssalLegacy;

[GlobalClass]
public partial class FogMinimap : Control
{
    [Export(PropertyHint.Range, "2,12,1")] public int RevealRadiusTiles { get; set; } = 5;
    public DungeonWorld? Dungeon { get; private set; }
    public Node2D? Player { get; private set; }
    private static readonly Vector2I[] Steps = { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left };
    private const int DungeonMapPixels = 3;
    private static readonly Color DungeonFloor = new("#779487");
    private static readonly Color DungeonWall = new("#354d49");
    private static readonly Color DungeonRim = new("#57706a");
    private static readonly Color DungeonDoor = new("#cba677");
    private const string OverworldIconPath = "res://Assets/Art/Overworld/world_map_icons.png";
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
    private Vector2 _surfacePosition;
    private SurfaceChart? _surfaceChart;
    private Texture2D? _surfaceIcons;
    private Texture2D? _dragonIcon;
    private ImageTexture? _surfaceLocalDetail;
    private (int Day, int Revision) _detailEpoch;
    private static readonly Vector2 LocalExtent = new(2.4f, 1.6f);
    private Vector2I _surfaceDetailCell = new(int.MinValue, int.MinValue);
    private OverworldState? _surfaceTrailState;
    private readonly Queue<Vector2> _surfaceTrailOrder = new();
    private readonly HashSet<long> _surfaceTrailBins = new();
    private const int SurfaceTrailLimit = 24000;
    private const int LocalDetailPixels = 22;
    private const int LocalDetailRadius = 10;
    private const int FogWidth = 5 * LocalDetailPixels, FogHeight = 4 * LocalDetailPixels;
    private byte[] _fogRgba = [];
    private Image? _localFogImage;
    private ImageTexture? _localFogTexture;
    private Vector2 _localFogOrigin;

    public bool IsOverview => _overview;

    public FogMinimap()
    {
        CustomMinimumSize = new Vector2(154, 107);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        FocusMode = FocusModeEnum.None;
    }

    public void SetLanguage(bool chinese) { _chinese = chinese; QueueRedraw(); }
    public void ToggleOverview() { _overview = !_overview; _surfaceLocalDetail = null; QueueRedraw(); }

    public void Configure(DungeonWorld dungeon, Node2D player)
    {
        _font ??= PixelUi.Font;
        _surfaceState = null;
        _surfaceChart = null;
        _overview = false;
        Dungeon = dungeon;
        Player = player;
        _cell = DungeonWorld.WorldToCell(player.GlobalPosition);
        Dungeon.RevealAtWorldPosition(player.GlobalPosition, RevealRadiusTiles);
        RefreshExploredTexture();
        SetDestination(dungeon.FloorIndex == 5 ? dungeon.GetGuardianPosition() : dungeon.GetDescentPosition());
    }

    public void ConfigureSurface(OverworldState state, Vector2I cell, Vector2 position)
    {
        _font ??= PixelUi.Font;
        _surfaceIcons ??= GD.Load<Texture2D>(OverworldIconPath);
        _dragonIcon = OverworldRegionVisual.LairMapIcon(state);
        _surfaceState = state;
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _surfaceChart = SurfaceChart.For(state);
        _surfaceCell = cell;
        _surfaceLocalDetail = null;
        if (_surfaceTrailState != state)
        {
            _surfaceTrailState = state;
            _surfaceTrailOrder.Clear();
            _surfaceTrailBins.Clear();
            _localFogImage = null;
            _localFogTexture = null;
        }
        AddSurfaceTrail(position);
        _surfacePosition = position;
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

    public void SetSurfacePosition(Vector2 position)
    {
        if (_surfaceChart is null) return;
        var pixels = _surfaceState?.IsLargeWorld == true ? Vector2.One * 32f : _surfaceChart.PixelsPerSector;
        Vector2 snapped = (position * pixels).Round() / pixels;
        if (_surfacePosition == snapped) return;
        _surfacePosition = snapped;
        AddSurfaceTrail(snapped);
        QueueRedraw();
    }

    private Vector2 LocalFogOriginFor(Vector2 position)
    {
        // The north/south fog window has an even number of rows. Recenter
        // around the viewport, only when it would leave the cached pixels.
        Vector2 size = new(5, 4);
        Vector2 world = _surfaceState!.GridSize;
        var focus = (position - LocalExtent * .5f).Clamp(Vector2.Zero, world - LocalExtent);
        if (_localFogImage != null && new Rect2(_localFogOrigin, size).Encloses(new Rect2(focus, LocalExtent)))
            return _localFogOrigin;
        return (position - size * .5f).Round().Clamp(Vector2.Zero, world - size);
    }

    private void ResetLocalFog(Vector2 position)
    {
        _localFogOrigin = LocalFogOriginFor(position);
        _localFogImage = Image.CreateEmpty(FogWidth, FogHeight, false, Image.Format.Rgba8);
        _localFogImage.Fill(new Color("#101a1eff"));
        _fogRgba = _localFogImage.GetData();
        _localFogTexture = ImageTexture.CreateFromImage(_localFogImage);
    }

    private void AddSurfaceTrail(Vector2 position)
    {
        if (_surfaceState?.IsLargeWorld != true) return;
        var nextOrigin = LocalFogOriginFor(position);
        bool recenter = _localFogImage is null || nextOrigin != _localFogOrigin;
        if (recenter)
        {
            ResetLocalFog(position);
            foreach (var point in _surfaceTrailOrder) StampLocalFog(point);
        }
        int bx = Mathf.FloorToInt(position.X * 64f), by = Mathf.FloorToInt(position.Y * 64f);
        long key = ((long)bx << 32) ^ (uint)by;
        if (!_surfaceTrailBins.Add(key))
        {
            if (recenter) UploadFog();
            return;
        }
        _surfaceTrailOrder.Enqueue(position);
        while (_surfaceTrailOrder.Count > SurfaceTrailLimit)
        {
            var oldest = _surfaceTrailOrder.Dequeue();
            int ox = Mathf.FloorToInt(oldest.X * 64f), oy = Mathf.FloorToInt(oldest.Y * 64f);
            _surfaceTrailBins.Remove(((long)ox << 32) ^ (uint)oy);
        }
        StampLocalFog(position);
        UploadFog();
    }

    private void UploadFog()
    {
        // Replay can contain thousands of overlapping brush strokes. Cross
        // the native image boundary once, after all alpha changes are ready.
        _localFogImage!.SetData(FogWidth, FogHeight, false, Image.Format.Rgba8, _fogRgba);
        _localFogTexture!.Update(_localFogImage);
    }

    private void StampLocalFog(Vector2 position)
    {
        if (_localFogImage is null) return;
        float px = (position.X - _localFogOrigin.X) * LocalDetailPixels;
        float py = (position.Y - _localFogOrigin.Y) * LocalDetailPixels;
        if (px < -LocalDetailRadius || py < -LocalDetailRadius
            || px >= FogWidth + LocalDetailRadius
            || py >= FogHeight + LocalDetailRadius) return;
        for (int y = Mathf.Max(0, Mathf.FloorToInt(py) - LocalDetailRadius); y <= Mathf.Min(FogHeight - 1, Mathf.CeilToInt(py) + LocalDetailRadius); y++)
        for (int x = Mathf.Max(0, Mathf.FloorToInt(px) - LocalDetailRadius); x <= Mathf.Min(FogWidth - 1, Mathf.CeilToInt(px) + LocalDetailRadius); x++)
        {
            int alpha = (y * FogWidth + x) * 4 + 3;
            if (_fogRgba[alpha] == 0) continue;
            float dx = (x + .5f - px) / LocalDetailRadius, dy = (y + .5f - py) / LocalDetailRadius;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            if (radius >= 1f) continue;
            // A gently ragged, feathered footprint reads as ink spreading over explored ground.
            float worldX = x + _localFogOrigin.X * LocalDetailPixels;
            float worldY = y + _localFogOrigin.Y * LocalDetailPixels;
            float ripple = .07f * Mathf.Sin(worldX * .77f + worldY * .29f)
                + .05f * Mathf.Sin(worldY * .91f - worldX * .23f);
            float reveal = Mathf.SmoothStep(0f, 1f, (1f - radius + ripple) * 4.2f);
            float remaining = (_fogRgba[alpha] / 255f) * (1f - reveal * .72f);
            _fogRgba[alpha] = (byte)(remaining * 255f);
        }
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
            var rim = Vector2I.One * (RevealRadiusTiles + 1);
            PaintCells(cell - rim, cell + rim);
            _texture!.Update(_map!);
        }
        QueueRedraw();
    }

    public void RefreshExploredTexture()
    {
        if (Dungeon is null) return;
        var grid = Dungeon.GridSize;
        _map = Image.CreateEmpty(grid.X * DungeonMapPixels, grid.Y * DungeonMapPixels, false, Image.Format.Rgba8);
        _map.Fill(Colors.Transparent);
        PaintCells(Vector2I.Zero, grid - Vector2I.One);
        _texture = ImageTexture.CreateFromImage(_map);
        QueueRedraw();
    }

    private void PaintCells(Vector2I from, Vector2I to)
    {
        var grid = Dungeon!.GridSize;
        for (int y = Mathf.Max(0, from.Y); y <= Mathf.Min(grid.Y - 1, to.Y); y++)
        for (int x = Mathf.Max(0, from.X); x <= Mathf.Min(grid.X - 1, to.X); x++)
        {
            var cell = new Vector2I(x,y);
            if (!Dungeon.IsExplored(cell)) continue;
            int kind = Dungeon.GetTileKind(cell);
            var origin = cell * DungeonMapPixels;
            Color shade = kind switch
            {
                (int)DungeonTileKind.Wall => DungeonWall,
                (int)DungeonTileKind.Door => DungeonDoor,
                (int)DungeonTileKind.Floor => ((x + 2 * y) % 5 == 0) ? DungeonFloor.Darkened(.055f) : DungeonFloor,
                _ => Colors.Transparent,
            };
            _map!.FillRect(new Rect2I(origin, Vector2I.One * DungeonMapPixels), shade);
            if (kind != (int)DungeonTileKind.Wall) continue;
            int side = 0;
            foreach (var direction in Steps)
            {
                var facing = cell + direction;
                if (Dungeon.IsExplored(facing) && Dungeon.IsWalkable(facing))
                {
                    bool horizontal = direction.X == 0;
                    var edge = origin + new Vector2I(side == 1 ? DungeonMapPixels - 1 : 0,
                        side == 2 ? DungeonMapPixels - 1 : 0);
                    var length = horizontal ? new Vector2I(DungeonMapPixels, 1) : new Vector2I(1, DungeonMapPixels);
                    _map.FillRect(new Rect2I(edge, length), DungeonRim);
                }
                side++;
            }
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
        if (_texture is null || !GodotObject.IsInstanceValid(Dungeon)) return;
        var grid = (Vector2)Dungeon!.GridSize;
        var available = Size - new Vector2(12, 26);
        var extent = _overview ? grid : new Vector2(36, 24);
        float scale = Mathf.Min(available.X / extent.X, available.Y / extent.Y);
        var mapSize = extent * scale;
        var frame = new Rect2(new Vector2(Mathf.Round((Size.X - mapSize.X) / 2), 5), mapSize);
        var origin = (((Vector2)_cell + Vector2.One * .5f) - extent * .5f).Floor().Clamp(Vector2.Zero,
            grid - extent);
        DrawTextureRectRegion(_texture, frame, new Rect2(origin * DungeonMapPixels, extent * DungeonMapPixels));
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
        DrawString(font, new Vector2(8, Size.Y - 6), GameBindings.KeyLabel("local_map").ToUpperInvariant(),
            HorizontalAlignment.Right, Size.X - 16, 10, new Color("#90a5a0"));
    }

    private void DrawSurfaceMap(OverworldState state)
    {
        if (_surfaceChart is not { } chart) return;
        var available = Size - new Vector2(16, 43);
        var world = (Vector2)state.GridSize;
        bool detailed = state.IsLargeWorld && !_overview;
        var extent = _overview ? (state.IsLargeWorld ? new Vector2(11, 7) : world)
            : detailed ? LocalExtent : new Vector2(3, 2);
        float scale = Mathf.Min(available.X / extent.X, available.Y / extent.Y);
        var mapSize = (extent * scale).Floor();
        var frame = new Rect2(new Vector2(Mathf.Floor((Size.X - mapSize.X) * .5f), 21), mapSize);
        var pixels = chart.PixelsPerSector;
        var focus = _surfacePosition;
        var origin = state.IsLargeWorld && _overview
            ? (new Vector2(Mathf.Floor(focus.X) - Mathf.Floor(extent.X * .5f), Mathf.Floor(focus.Y) - Mathf.Floor(extent.Y * .5f))).Clamp(Vector2.Zero, world - extent)
            : detailed ? (focus - extent * .5f).Clamp(Vector2.Zero, world - extent)
            : ((focus - extent * .5f).Clamp(Vector2.Zero, world - extent) * pixels).Floor() / pixels;
        var source = new Rect2(origin * pixels, extent * pixels);
        Vector2 Project(Vector2 position) => (frame.Position + (position - origin) * frame.Size / extent).Round();

        DrawRect(frame.Grow(3), new Color("#0a1114"));
        DrawRect(frame.Grow(2), new Color("#83724c"), false, 1);
        if (detailed)
        {
            var detailOrigin = _localFogOrigin;
            var epoch = (state.Day, state.ChartPlanRevision);
            if (_surfaceLocalDetail is null || _surfaceDetailCell != (Vector2I)detailOrigin || _detailEpoch != epoch)
            {
                _detailEpoch = epoch;
                _surfaceLocalDetail = SurfaceAtlasArt.LocalDetail(state, (Vector2I)detailOrigin, LocalDetailPixels);
                _surfaceDetailCell = (Vector2I)detailOrigin;
            }
            var detailSource = new Rect2((origin - detailOrigin) * LocalDetailPixels, extent * LocalDetailPixels);
            DrawTextureRectRegion(_surfaceLocalDetail, frame, detailSource, Colors.White, false, false);
        }
        else DrawTextureRectRegion(chart.Terrain, frame, source, Colors.White, false, !state.IsLargeWorld);
        if (detailed && _localFogTexture is not null)
        {
            var localFogSource = new Rect2((origin - _localFogOrigin) * LocalDetailPixels, extent * LocalDetailPixels);
            DrawTextureRectRegion(_localFogTexture, frame, localFogSource, Colors.White, false, false);
        }
        else
            DrawTextureRectRegion(chart.GetFog(), frame, source, Colors.White, false, !state.IsLargeWorld);

        const float markerSize = 13;
        foreach (var marker in state.Markers)
        {
            if (!state.IsVisited(marker.Position)) continue;
            Vector2 markerPosition = (Vector2)marker.Position + state.MarkerOffset(marker.Id);
            if (detailed && !IsLocalMarkerVisible(markerPosition)) continue;
            Vector2 markerCenter = Project(markerPosition);
            if (!frame.Grow(-9).HasPoint(markerCenter)) continue;
            var playerCenter = Project(focus);
            if (marker.Position == _surfaceCell && Mathf.Abs(markerCenter.X-playerCenter.X)<14
                && Mathf.Abs(markerCenter.Y-playerCenter.Y)<14)
            {
                var site = markerCenter;
                markerCenter.X = playerCenter.X + (playerCenter.X > frame.End.X-24 ? -16 : 16);
                DrawLine(site,markerCenter,new Color("#f0d697"),1);
            }
            if (!frame.Grow(-7).HasPoint(markerCenter)) continue;
            DrawRect(new Rect2(markerCenter - Vector2.One * 6, Vector2.One * 12), new Color("#131c1cbb"));
            DrawSurfaceIcon(SurfaceMarkerIcon(marker.Kind),
                new Rect2(markerCenter - Vector2.One * (markerSize * .5f), Vector2.One * markerSize), Colors.White);
        }

        Vector2 pin = Project(focus).Clamp(frame.Position + Vector2.One * 7, frame.End - Vector2.One * 7);
        if (state.IsVisited(_surfaceCell))
            DrawSurfaceIcon("player", new Rect2(pin - Vector2.One * 7, Vector2.One * 14), new Color("#fff4ca"));

        var font = _font ?? ThemeDB.FallbackFont;
        DrawSurfaceLegend(font);
        string label = _overview
            ? (_chinese ? "區域巡覽" : "REGION SURVEY")
            : (_chinese ? "附近地區" : "LOCAL REGION");
        string key = GameBindings.KeyLabel("world_map");
        string hint = _chinese ? $"{key} 世界圖" : $"{key} ATLAS";
        DrawString(font, new Vector2(8, Size.Y - 6), label, HorizontalAlignment.Left, -1, 9, new Color("#cdbf9e"));
        DrawString(font, new Vector2(8, Size.Y - 6), hint, HorizontalAlignment.Right, Size.X - 16, 9, new Color("#90a5a0"));
    }

    private bool IsLocalMarkerVisible(Vector2 position)
    {
        if (_localFogImage is null) return false;
        var pixel = (Vector2I)((position - _localFogOrigin) * LocalDetailPixels).Floor();
        return new Rect2I(Vector2I.Zero, _localFogImage.GetSize()).HasPoint(pixel)
            && _localFogImage.GetPixelv(pixel).A < .5f;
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

    private static string SurfaceMarkerIcon(string kind) => kind switch
    {
        "camp" => "camp",
        "dragon_lair" => "dragon_lair",
        "town" => "town",
        "ferry" => "compass", "landmark" => "section",
        "ruin" => "ruin",
        "bandit" => "bandit",
        "megabeast" => "megabeast",
        _ => "monster",
    };

    private StyleBoxTexture? _frame;

    private void Mark(Vector2 center, int width, Color ink) =>
        DrawRect(new Rect2(center - Vector2.One * (width / 2), Vector2.One * width), ink);
}
