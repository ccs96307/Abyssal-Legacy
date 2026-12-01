using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

/// <summary>Read-only render data for one overworld cell.</summary>
public sealed record OverworldMapCellView(Vector2I Position, string Biome, bool Passable, bool Explored);

/// <summary>Read-only map catalog entry. Its map name is hidden until Anchor is explored.</summary>
public sealed record OverworldMapAreaView(
    string Id, string NameEn, string NameZh, string BiomeEn, string BiomeZh, Vector2I Anchor);

/// <summary>Visible marker metadata; the panel still applies anchor-based fog filtering.</summary>
public sealed record OverworldMapMarkerView(
    string Id, string NameEn, string NameZh, string Kind, Vector2I Position, string FactionId = "");

/// <summary>Road cells in drawing order. Segments are clipped where either endpoint is fogged.</summary>
public sealed record OverworldMapRoadView(IReadOnlyList<Vector2I> Cells);

/// <summary>Snapshot-style, read-only view data assembled by the overworld model.</summary>
public sealed record OverworldMapPanelData(
    Vector2I GridSize,
    IReadOnlyList<OverworldMapCellView> Cells,
    IReadOnlyList<OverworldMapAreaView> Areas,
    IReadOnlyList<OverworldMapMarkerView> Markers,
    IReadOnlyList<OverworldMapRoadView> Roads);

/// <summary>
/// Pixel-styled, read-only world map overlay. Main owns input routing and decides whether
/// developer reveal is allowed; this control never mutates the world or its exploration state.
/// </summary>
public partial class OverworldMapPanel : Control
{
    private static readonly Color Brass = new("#bd9a60");
    private static readonly Color Focus = new("#f0ce8b");
    private const string IconAtlasPath = "res://Assets/Art/Overworld/world_map_icons.png";
    private const string DragonIconPath = "res://Assets/Art/Overworld/Regions/dragon_map_icon.png";
    internal static readonly Dictionary<string, Vector2I> IconCells = new(StringComparer.Ordinal)
    {
        ["ocean"] = new(0, 0), ["meadow"] = new(1, 0), ["forest"] = new(2, 0),
        ["marsh"] = new(3, 0), ["highland"] = new(4, 0), ["road"] = new(5, 0),
        ["camp"] = new(0, 1), ["town"] = new(1, 1), ["ruins"] = new(2, 1),
        ["bandit"] = new(3, 1), ["megabeast"] = new(4, 1), ["monster"] = new(5, 1),
        ["player"] = new(0, 2),
        ["lantern"] = new(1, 2), ["ember"] = new(2, 2),
        ["info"] = new(3, 2), ["compass"] = new(4, 2), ["section"] = new(5, 2),
    };
    private static Texture2D? _iconAtlas;
    private static Texture2D? _dragonIcon;
    private const float CellPixels = 48f;

    private readonly Dictionary<Vector2I, OverworldMapCellView> _cellByPosition = new();
    private OverworldMapPanelData? _data;
    private OverworldMapCanvas? _mapCanvas;
    private Label? _title;
    private Label? _modeLabel;
    private Label? _locationLabel;
    private VBoxContainer? _areaCatalog;
    private VBoxContainer? _markerCatalog;
    private VBoxContainer? _factionCatalog;
    private bool _developerMode;
    private bool _chinese;
    private Vector2I? _playerLocation;
    private readonly Dictionary<string, string> _factionByMarkerId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string En, string Zh)> _factionNames = new(StringComparer.Ordinal);

    public event Action? CloseRequested;

    /// <summary>Convenience adapter for the persistent region model; this only reads its snapshot.</summary>
    public void Build(OverworldState state, Vector2I? playerLocation, bool developerMode, bool chinese)
    {
        _factionByMarkerId.Clear();
        _factionNames.Clear();
        foreach (var town in state.Towns) _factionByMarkerId[town.Id] = town.FactionId;
        foreach (var faction in state.Factions) _factionNames[faction.Id] = (faction.NameEn, faction.NameZh);
        var cells = state.Cells;
        SetMeta("visible_cells", cells.Count(cell => developerMode || cell.Visited));
        SetMeta("visible_markers", state.Markers.Count(marker => developerMode || state.IsVisited(marker.Position)));
        SetMeta("world_day", state.Day);
        var areaViews = cells
            .Where(cell => developerMode || cell.Visited)
            .GroupBy(cell => cell.Biome)
            .Select(group =>
            {
                var anchor = group.OrderBy(cell => cell.Position.Y).ThenBy(cell => cell.Position.X).First();
                string en = BiomeName(anchor.Biome, false);
                string zh = BiomeName(anchor.Biome, true);
                return new OverworldMapAreaView(en, en, zh,
                    $"Sector {anchor.Position.X + 1}-{anchor.Position.Y + 1}",
                    $"座標 {anchor.Position.X + 1}，{anchor.Position.Y + 1}", anchor.Position);
            })
            .OrderBy(area => area.NameEn, StringComparer.Ordinal)
            .ToArray();
        var data = new OverworldMapPanelData(
            new Vector2I(OverworldState.Width, OverworldState.Height),
            cells.Select(cell => new OverworldMapCellView(cell.Position, cell.Biome.ToString(), cell.Passable, cell.Visited)).ToArray(),
            areaViews,
            state.Markers.Select(marker => new OverworldMapMarkerView(marker.Id, marker.NameEn, marker.NameZh, marker.Kind, marker.Position,
                _factionByMarkerId.GetValueOrDefault(marker.Id, ""))).ToArray(),
            state.Roads.Select(road => new OverworldMapRoadView(road.Points)).ToArray());
        Build(data, playerLocation, developerMode, chinese);
    }

    /// <summary>Build or replace this map view from a world snapshot.</summary>
    public void Build(OverworldMapPanelData data, Vector2I? playerLocation, bool developerMode, bool chinese)
    {
        _data = data;
        _playerLocation = playerLocation;
        _developerMode = developerMode;
        _chinese = chinese;
        _iconAtlas ??= GD.Load<Texture2D>(IconAtlasPath);
        if (_dragonIcon is null && ResourceLoader.Exists(DragonIconPath))
            _dragonIcon = GD.Load<Texture2D>(DragonIconPath);
        _cellByPosition.Clear();
        foreach (var cell in data.Cells)
            if (InBounds(cell.Position)) _cellByPosition[cell.Position] = cell;

        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        Name = "OverworldMapPanel";
        TextureFilter = TextureFilterEnum.Nearest;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;

        AddChild(new ColorRect
        {
            Name = "MapDimmer",
            AnchorRight = 1,
            AnchorBottom = 1,
            Color = new Color("#080e12de"),
            MouseFilter = MouseFilterEnum.Stop,
        });

        var frame = new PanelContainer
        {
            Name = "WorldMapFrame",
            AnchorLeft = .5f,
            AnchorTop = .5f,
            AnchorRight = .5f,
            AnchorBottom = .5f,
            OffsetLeft = -452,
            OffsetTop = -246,
            OffsetRight = 452,
            OffsetBottom = 246,
            MouseFilter = MouseFilterEnum.Stop,
            Theme = MapTheme(),
        };
        frame.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#11181c"), Brass, 7));
        AddChild(frame);

        var margin = new MarginContainer
        {
            Name = "MapMargin",
            AnchorRight = 1,
            AnchorBottom = 1,
            OffsetLeft = 14,
            OffsetTop = 12,
            OffsetRight = -14,
            OffsetBottom = -12,
        };
        frame.AddChild(margin);

        var content = new VBoxContainer
        {
            Name = "MapContent",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Theme = MapTheme(),
        };
        margin.AddChild(content);

        var header = new HBoxContainer { Name = "MapHeader", CustomMinimumSize = new Vector2(0, 36) };
        _title = MakeLabel(_chinese ? "世界地圖" : "WORLD ATLAS", 17, Focus, true);
        _title.CustomMinimumSize = new Vector2(164, 0);
        header.AddChild(_title);
        _modeLabel = MakeLabel("", 10, new Color("#c1c7bd"));
        _modeLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(_modeLabel);
        var close = MakeButton(_chinese ? "返回  [M]" : "CLOSE  [M]", new Vector2(116, 31), new Color("#45362d"));
        close.Name = "CloseWorldMap";
        close.Pressed += () => CloseRequested?.Invoke();
        header.AddChild(close);
        content.AddChild(header);

        var separator = new ColorRect
        {
            Name = "MapHeaderRule",
            Color = new Color("#65553a"),
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        content.AddChild(separator);

        var body = new HBoxContainer
        {
            Name = "MapBody",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        content.AddChild(body);

        var mapWell = new PanelContainer
        {
            Name = "WorldMapWell",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        mapWell.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#0b1418"), new Color("#4e5d5c"), 5));
        body.AddChild(mapWell);

        _mapCanvas = new OverworldMapCanvas
        {
            Name = "OverworldMapCanvas",
            Data = data,
            CellVisible = IsCellVisible,
            PlayerLocation = playerLocation,
            CellPixels = CellPixels,
            IconAtlas = _iconAtlas,
            DragonIcon = _dragonIcon,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        mapWell.AddChild(_mapCanvas);

        var divider = new ColorRect
        {
            Name = "MapSideDivider",
            Color = new Color("#65553a"),
            CustomMinimumSize = new Vector2(1, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        body.AddChild(divider);

        var side = new VBoxContainer
        {
            Name = "MapIndexPanel",
            CustomMinimumSize = new Vector2(236, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Theme = MapTheme(),
        };
        body.AddChild(side);
        BuildIndexPanel(side);

        var footer = new HBoxContainer { Name = "MapLegend", CustomMinimumSize = new Vector2(0, 28), Theme = MapTheme() };
        foreach (var (nameEn, nameZh, iconKey) in new[]
        {
            ("Coast", "海岸", "ocean"),
            ("Meadow", "草原", "meadow"),
            ("Forest", "森林", "forest"),
            ("Highland", "高地", "highland"),
            ("Marsh", "沼澤", "marsh"),
        })
        {
            var swatch = MakeIcon(iconKey, 17, 17, Colors.White);
            footer.AddChild(swatch);
            var label = MakeLabel(_chinese ? nameZh : nameEn, 9, new Color("#abb2aa"));
            label.CustomMinimumSize = new Vector2(60, 0);
            footer.AddChild(label);
        }
        footer.AddChild(MakeIcon("road", 19, 19, Brass));
        var roadLabel = MakeLabel(_chinese ? "道路" : "Roads", 9, new Color("#abb2aa"));
        roadLabel.CustomMinimumSize = new Vector2(47, 0);
        footer.AddChild(roadLabel);
        footer.AddChild(MakeIcon("compass", 19, 19, Focus));
        var navHint = MakeLabel(_chinese ? "M / Esc 關閉" : "M / ESC CLOSE", 9, Brass, true);
        navHint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(navHint);
        content.AddChild(footer);

        UpdateTextAndIndexes();
        _mapCanvas.QueueRedraw();
    }

    public void SetPlayerLocation(Vector2I? cell)
    {
        _playerLocation = cell;
        if (_mapCanvas is not null)
        {
            _mapCanvas.PlayerLocation = cell;
            _mapCanvas.QueueRedraw();
        }
        UpdateTextAndIndexes();
    }

    private void BuildIndexPanel(VBoxContainer side)
    {
        side.AddChild(MakeSectionHeader("player", _chinese ? "目前位置" : "CURRENT POSITION"));
        _locationLabel = MakeLabel("", 12, Focus);
        _locationLabel.CustomMinimumSize = new Vector2(0, 34);
        _locationLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        side.AddChild(_locationLabel);

        side.AddChild(MakeSectionHeader("section", _chinese ? "地形索引" : "TERRAIN INDEX"));
        var areaScroll = new ScrollContainer
        {
            Name = "VisibleAreaScroll",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            Theme = MapTheme(),
        };
        side.AddChild(areaScroll);
        _areaCatalog = new VBoxContainer { Name = "VisibleAreaCatalog", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        areaScroll.AddChild(_areaCatalog);

        side.AddChild(new ColorRect
        {
            Color = new Color("#51442e"),
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        side.AddChild(MakeSectionHeader("info", _chinese ? "地標與威脅" : "LANDMARKS & THREATS"));
        var markerScroll = new ScrollContainer
        {
            Name = "VisibleMarkerScroll",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            Theme = MapTheme(),
        };
        side.AddChild(markerScroll);
        _markerCatalog = new VBoxContainer { Name = "VisibleMarkerCatalog", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        markerScroll.AddChild(_markerCatalog);

        side.AddChild(new ColorRect
        {
            Color = new Color("#51442e"), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore,
        });
        side.AddChild(MakeSectionHeader("compass", _chinese ? "勢力旗幟" : "FACTION BANNERS"));
        _factionCatalog = new VBoxContainer { Name = "VisibleFactionCatalog", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        side.AddChild(_factionCatalog);
    }

    private void UpdateTextAndIndexes()
    {
        if (_data is null) return;
        if (_modeLabel is not null)
            _modeLabel.Text = _developerMode
                ? (_chinese ? "全區測繪 · 所有區域可見" : "SURVEY MODE · ALL AREAS REVEALED")
                : (_chinese ? "探索紀錄 · 未探索區域隱藏" : "EXPLORER'S MAP · UNEXPLORED AREAS HIDDEN");

        if (_locationLabel is not null)
        {
            _locationLabel.Text = _playerLocation is { } location && IsCellVisible(location)
                ? _cellByPosition.TryGetValue(location, out var currentCell)
                    ? $"{BiomeName(currentCell.Biome, _chinese)} · {(_chinese ? $"座標 {location.X + 1}，{location.Y + 1}" : $"Grid {location.X + 1}, {location.Y + 1}")}"
                    : (_chinese ? $"座標 {location.X + 1}，{location.Y + 1}" : $"Grid {location.X + 1}, {location.Y + 1}")
                : (_chinese ? "位置未知" : "Location unknown");
        }

        if (_areaCatalog is not null)
        {
            ClearChildren(_areaCatalog);
            var visibleAreas = _data.Areas.Where(area => IsCellVisible(area.Anchor))
                .OrderBy(area => area.Anchor.Y).ThenBy(area => area.Anchor.X).ToArray();
            foreach (var area in visibleAreas)
            {
                string name = _chinese ? area.NameZh : area.NameEn;
                string biome = _chinese ? area.BiomeZh : area.BiomeEn;
                string icon = _cellByPosition.TryGetValue(area.Anchor, out var cell) ? BiomeIcon(cell.Biome) : "section";
                _areaCatalog.AddChild(MakeCatalogRow(name, biome, icon, ""));
            }
            if (visibleAreas.Length == 0)
                _areaCatalog.AddChild(MakeLabel(_chinese ? "尚未發現地區" : "No areas discovered", 9, new Color("#818d8c")));
        }

        if (_markerCatalog is not null)
        {
            ClearChildren(_markerCatalog);
            var visibleMarkers = _data.Markers.Where(marker => IsCellVisible(marker.Position))
                .OrderBy(marker => marker.Position.Y).ThenBy(marker => marker.Position.X)
                .ThenBy(marker => marker.Id, StringComparer.Ordinal).ToArray();
            foreach (var marker in visibleMarkers)
                _markerCatalog.AddChild(MakeCatalogRow(_chinese ? marker.NameZh : marker.NameEn, MarkerKind(marker.Kind), MarkerIcon(marker.Kind), FactionIcon(marker.FactionId)));
            if (visibleMarkers.Length == 0)
                _markerCatalog.AddChild(MakeLabel(_chinese ? "尚未發現標記" : "No markers discovered", 9, new Color("#818d8c")));
        }

        if (_factionCatalog is not null)
        {
            ClearChildren(_factionCatalog);
            var factionIds = _developerMode
                ? _factionNames.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray()
                : _data.Markers.Where(marker => IsCellVisible(marker.Position) && !string.IsNullOrEmpty(marker.FactionId))
                    .Select(marker => marker.FactionId).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            foreach (string id in factionIds)
            {
                var names = _factionNames.GetValueOrDefault(id, (En: id, Zh: id));
                _factionCatalog.AddChild(MakeCatalogRow(_chinese ? names.Zh : names.En,
                    _chinese ? "聚落所屬勢力" : "Settlement faction", FactionIcon(id), ""));
            }
            if (factionIds.Length == 0)
                _factionCatalog.AddChild(MakeLabel(_chinese ? "尚未接觸勢力" : "No banners discovered", 8, new Color("#818d8c")));
        }
    }

    private HBoxContainer MakeCatalogRow(string title, string subtitle, string iconKey, string bannerKey)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 38), Theme = MapTheme() };
        row.AddChild(MakeIcon(iconKey, 25, 25, Colors.White));
        var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsVertical = SizeFlags.ExpandFill };
        labels.AddChild(MakeLabel(title, 10, new Color("#e1dcc9")));
        labels.AddChild(MakeLabel(subtitle, 9, new Color("#9eaaa6")));
        row.AddChild(labels);
        if (!string.IsNullOrEmpty(bannerKey)) row.AddChild(MakeIcon(bannerKey, 18, 18, Colors.White));
        return row;
    }

    private HBoxContainer MakeSectionHeader(string iconKey, string text)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 21), Theme = MapTheme() };
        row.AddChild(MakeIcon(iconKey, 17, 17, Brass));
        row.AddChild(MakeLabel(text, 10, Brass, true));
        return row;
    }

    private TextureRect MakeIcon(string key, int width, int height, Color tint)
    {
        Texture2D? texture = key == "dragon_lair" ? _dragonIcon ?? GetIcon("ruins") : GetIcon(key);
        var rect = new TextureRect
        {
            Name = $"Icon_{key}", Texture = texture, CustomMinimumSize = new Vector2(width, height),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Modulate = tint, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Nearest,
        };
        return rect;
    }

    private static Texture2D? GetIcon(string key)
    {
        if (_iconAtlas is null || !IconCells.TryGetValue(key, out var cell)) return null;
        return new AtlasTexture { Atlas = _iconAtlas, Region = new Rect2((Vector2)(cell * 24), new Vector2(24, 24)), FilterClip = true };
    }

    internal static string BiomeIcon(string biome) => biome.ToLowerInvariant() switch
    {
        "ocean" => "ocean", "forest" => "forest", "marsh" => "marsh", "highland" => "highland", _ => "meadow",
    };

    internal static string MarkerIcon(string kind) => kind.ToLowerInvariant() switch
    {
        var k when k.Contains("dragon_lair") => "dragon_lair",
        var k when k.Contains("camp") => "camp",
        var k when k.Contains("ruin") => "ruins",
        var k when k.Contains("town") => "town",
        var k when k.Contains("bandit") => "bandit",
        var k when k.Contains("beast") || k.Contains("boss") => "megabeast",
        _ => "monster",
    };

    internal static string FactionIcon(string factionId) => factionId.ToLowerInvariant() switch
    {
        "faction-lantern" => "lantern",
        "faction-ember" => "ember",
        _ => "",
    };

    private bool IsCellVisible(Vector2I position) =>
        _data is not null && InBounds(position)
        && (_developerMode || (_cellByPosition.TryGetValue(position, out var cell) && cell.Explored));

    private bool InBounds(Vector2I position) =>
        _data is not null && position.X >= 0 && position.Y >= 0
        && position.X < _data.GridSize.X && position.Y < _data.GridSize.Y;

    private Label MakeLabel(string text, int fontSize, Color color, bool centered = false)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = centered ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", new Color("#090e11"));
        label.AddThemeConstantOverride("outline_size", 2);
        return label;
    }

    private Button MakeButton(string text, Vector2 minimumSize, Color fill)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = minimumSize,
            FocusMode = FocusModeEnum.None,
            Theme = MapTheme(),
        };
        button.AddThemeFontSizeOverride("font_size", 9);
        button.AddThemeColorOverride("font_color", new Color("#efe2c5"));
        button.AddThemeStyleboxOverride("normal", PixelUi.Frame(fill, new Color("#8e734a"), 2));
        button.AddThemeStyleboxOverride("hover", PixelUi.Frame(fill.Lightened(.14f), Focus, 2));
        button.AddThemeStyleboxOverride("pressed", PixelUi.Frame(fill.Darkened(.16f), Focus, 2));
        return button;
    }

    private Theme MapTheme() => new() { DefaultFont = PixelUi.Font, DefaultFontSize = 10 };

    private string MarkerKind(string kind) => _chinese ? kind.ToLowerInvariant() switch
    {
        "town" => "聚落",
        "ruin" or "ruins" => "廢墟",
        "camp" => "營地",
        "bandit" => "盜匪",
        "dragon_lair" => "龍穴",
        "beast" or "megabeast" => "巨獸",
        "monster" or "monster_pack" => "怪物",
        _ => "地標",
    } : kind.ToLowerInvariant() switch
    {
        "town" => "Settlement",
        "camp" => "Camp",
        "bandit" => "Bandit camp",
        "dragon_lair" => "Dragon lair",
        "beast" or "megabeast" => "Megabeast",
        "monster" or "monster_pack" => "Monster pack",
        "ruin" or "ruins" => "Ruins",
        _ => "Landmark",
    };

    private static string BiomeName(OverworldBiome biome, bool chinese) => BiomeName(biome.ToString(), chinese);

    private static string BiomeName(string biome, bool chinese) => (biome.ToLowerInvariant(), chinese) switch
    {
        ("ocean", true) => "海岸",
        ("meadow", true) => "草原",
        ("forest", true) => "森林",
        ("marsh", true) => "沼澤",
        ("highland", true) => "高地",
        ("ocean", false) => "Coast",
        ("meadow", false) => "Meadow",
        ("forest", false) => "Forest",
        ("marsh", false) => "Marsh",
        ("highland", false) => "Highland",
        _ => biome,
    };

    private static void ClearChildren(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}

/// <summary>Drawing-only grid canvas used by OverworldMapPanel.</summary>
internal partial class OverworldMapCanvas : Control
{
    public OverworldMapPanelData? Data { get; set; }
    public Texture2D? IconAtlas { get; set; }
    public Texture2D? DragonIcon { get; set; }
    public Func<Vector2I, bool>? CellVisible { get; set; }
    public Vector2I? PlayerLocation { get; set; }
    public float CellPixels { get; set; } = 48f;

    public override void _Draw()
    {
        if (Data is null) return;
        int width = Data.GridSize.X;
        int height = Data.GridSize.Y;
        float cellSize = CellPixels;
        var gridSize = new Vector2(width * cellSize, height * cellSize);
        var origin = (Size - gridSize) * .5f;

        DrawRect(new Rect2(origin - Vector2.One * 9, gridSize + Vector2.One * 18), new Color("#070c0f"));
        DrawRect(new Rect2(origin - Vector2.One * 7, gridSize + Vector2.One * 14), new Color("#283333"), false, 2);

        var visibleCells = Data.Cells
            .Where(cell => CellVisible?.Invoke(cell.Position) == true)
            .ToDictionary(cell => cell.Position);
        foreach (var (position, cell) in visibleCells.OrderBy(pair => pair.Key.Y).ThenBy(pair => pair.Key.X))
        {
            var rect = new Rect2(origin + (Vector2)position * cellSize, Vector2.One * cellSize);
            DrawRect(rect, ColorForBiome(cell.Biome));
            DrawRect(new Rect2(rect.Position + new Vector2(3, 3), rect.Size - Vector2.One * 6), ColorForBiome(cell.Biome).Lightened(.035f));
            // A top-left bevel and lower-right shade give the tile a raised atlas-board relief.
            DrawLine(rect.Position + new Vector2(2, 2), rect.Position + new Vector2(cellSize - 3, 2), new Color("#c0ae7740"), 1, true);
            DrawLine(rect.Position + new Vector2(2, 2), rect.Position + new Vector2(2, cellSize - 3), new Color("#c0ae7740"), 1, true);
            DrawLine(rect.Position + new Vector2(2, cellSize - 2), rect.End - new Vector2(2, 2), new Color("#080d0d90"), 2, true);
            DrawCellTexture(rect, position, cell.Biome);
            DrawRect(rect, new Color("#19241f"), false, 1);
            if (!cell.Passable)
                DrawRect(new Rect2(rect.Position + Vector2.One * 4, rect.Size - Vector2.One * 8), new Color("#1a1c1b44"));
        }

        var markerGroups = Data.Markers.Where(marker => visibleCells.ContainsKey(marker.Position))
            .GroupBy(marker => marker.Position).ToDictionary(group => group.Key, group => group.ToArray());
        foreach (var road in Data.Roads)
        {
            for (int index = 0; index + 1 < road.Cells.Count; index++)
            {
                var from = road.Cells[index];
                var to = road.Cells[index + 1];
                if (CellVisible?.Invoke(from) != true || CellVisible?.Invoke(to) != true) continue;
                Vector2 start = origin + ((Vector2)from + Vector2.One * .5f) * cellSize;
                Vector2 end = origin + ((Vector2)to + Vector2.One * .5f) * cellSize;
                var direction = (end - start).Normalized();
                if (markerGroups.ContainsKey(from)) start += direction * 13;
                if (markerGroups.ContainsKey(to)) end -= direction * 13;
                DrawLine(start, end, new Color("#171915"), 10);
                DrawLine(start, end, new Color("#68553b"), 7);
                DrawLine(start, end, new Color("#bc9a61"), 3);
            }
        }

        foreach (var area in Data.Areas)
        {
            if (CellVisible?.Invoke(area.Anchor) != true) continue;
            var center = origin + ((Vector2)area.Anchor + Vector2.One * .5f) * cellSize;
            DrawIcon("section", new Rect2(center + new Vector2(12, -18), new Vector2(11, 11)), new Color("#f0ce8b80"));
        }

        foreach (var (position, markers) in markerGroups)
        {
            var center = origin + ((Vector2)position + Vector2.One * .5f) * cellSize;
            DrawLandmarks(center, markers, PlayerLocation == position);
        }

        if (PlayerLocation is { } player && visibleCells.ContainsKey(player))
        {
            var center = origin + ((Vector2)player + Vector2.One * .5f) * cellSize;
            bool sharesTile = markerGroups.ContainsKey(player);
            var pin = sharesTile ? center + new Vector2(-14, -14) : center;
            float half = sharesTile ? 10 : 12;
            DrawIcon("player", new Rect2(pin - Vector2.One * half, Vector2.One * (half * 2)), Colors.White);
        }
    }

    private void DrawLandmarks(Vector2 center, OverworldMapMarkerView[] markers, bool showPlayer)
    {
        if (markers.Length == 1)
        {
            var landmark = center + (showPlayer ? new Vector2(4, 5) : Vector2.Zero);
            DrawLandmark(landmark, 28, markers[0]);
            return;
        }

        int columns = markers.Length > 4 ? 3 : 2;
        int rows = (markers.Length + columns - 1) / columns;
        float spacing = columns == 3 ? 15 : 21;
        for (int index = 0; index < markers.Length; index++)
        {
            int row = index / columns;
            int countInRow = Math.Min(columns, markers.Length - row * columns);
            var offset = new Vector2(index % columns - (countInRow - 1) * .5f, row - (rows - 1) * .5f) * spacing;
            DrawLandmark((center + offset).Round(), spacing - 1, markers[index]);
        }
    }

    private void DrawLandmark(Vector2 center, float size, OverworldMapMarkerView marker)
    {
        Vector2 top = (center - Vector2.One * (size * .5f)).Round();
        var plate = new Color("#0b1314db");
        DrawRect(new Rect2(top + new Vector2(3, -1), new Vector2(size - 6, size + 2)), plate);
        DrawRect(new Rect2(top + new Vector2(0, 2), new Vector2(size, size - 4)), plate);
        DrawIcon(OverworldMapPanel.MarkerIcon(marker.Kind), new Rect2(top, Vector2.One * size), Colors.White);
        string banner = OverworldMapPanel.FactionIcon(marker.FactionId);
        if (banner.Length > 0)
        {
            var offset = new Vector2(size - 9, -4);
            DrawIcon(banner, new Rect2(top + offset, new Vector2(14, 14)), Colors.White);
        }
    }

    private void DrawCellTexture(Rect2 rect, Vector2I position, string biome)
    {
        uint seed = unchecked((uint)(position.X * 73856093 ^ position.Y * 19349663)) ^ StableHash(biome);
        float x = rect.Position.X + 7 + seed % 13;
        float y = rect.Position.Y + 9 + (seed >> 4) % 17;
        var speck = ColorForBiome(biome).Lightened(.1f);
        DrawRect(new Rect2(x, y, 3, 2), speck);
        DrawRect(new Rect2(rect.End.X - 11 - (seed >> 9) % 9, rect.Position.Y + 26 + (seed >> 13) % 12, 2, 3), speck.Darkened(.18f));
        string key = OverworldMapPanel.BiomeIcon(biome);
        DrawIcon(key, new Rect2(rect.Position + new Vector2(11, 10), new Vector2(26, 26)), new Color("#edf0e49c"));
    }

    private void DrawIcon(string key, Rect2 destination, Color tint)
    {
        if (key == "dragon_lair" && DragonIcon is not null)
        {
            DrawTextureRect(DragonIcon, destination, false, tint);
            return;
        }
        if (key == "dragon_lair") key = "ruins";
        if (IconAtlas is null || !OverworldMapPanel.IconCells.TryGetValue(key, out var cell)) return;
        DrawTextureRectRegion(IconAtlas, destination, new Rect2((Vector2)(cell * 24), new Vector2(24, 24)), tint, false, true);
    }

    private static uint StableHash(string value)
    {
        uint hash = 2166136261;
        foreach (char character in value)
            hash = (hash ^ character) * 16777619;
        return hash;
    }

    private static Color ColorForBiome(string biome) => biome.ToLowerInvariant() switch
    {
        var b when b.Contains("forest") || b.Contains("wood") => new Color("#355844"),
        var b when b.Contains("mountain") || b.Contains("highland") => new Color("#827d68"),
        var b when b.Contains("water") || b.Contains("lake") || b.Contains("coast") || b.Contains("ocean") => new Color("#326875"),
        var b when b.Contains("swamp") || b.Contains("wet") => new Color("#506649"),
        var b when b.Contains("desert") || b.Contains("sand") => new Color("#947e55"),
        var b when b.Contains("snow") || b.Contains("ice") => new Color("#89989b"),
        _ => new Color("#66774d"),
    };

}
