using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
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
    string Id, string NameEn, string NameZh, string Kind, Vector2I Position, Vector2 Offset, string FactionId = "");

/// <summary>Snapshot-style, read-only view data assembled by the overworld model.</summary>
public sealed record OverworldMapPanelData(
    Vector2I GridSize,
    IReadOnlyList<OverworldMapCellView> Cells,
    IReadOnlyList<OverworldMapAreaView> Areas,
    IReadOnlyList<OverworldMapMarkerView> Markers);

/// <summary>
/// Pixel-styled, read-only world map overlay. Main owns input routing and decides whether
/// developer reveal is allowed; this control never mutates the world or its exploration state.
/// </summary>
public partial class OverworldMapPanel : Control
{
    private static readonly Color Brass = new("#bd9a60");
    private static readonly Color Focus = new("#f0ce8b");
    private const string IconAtlasPath = "res://Assets/Art/Overworld/world_map_icons.png";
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
    private Texture2D? _dragonIcon;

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
    private int _surveySeed;
    private bool _chinese;
    private Vector2I? _playerLocation;
    private readonly Dictionary<string, string> _factionByMarkerId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string En, string Zh)> _factionNames = new(StringComparer.Ordinal);

    public event Action? CloseRequested;

    /// <summary>Convenience adapter for the persistent region model; this only reads its snapshot.</summary>
    public void Build(OverworldState state, Vector2I? playerLocation, bool developerMode, bool chinese, Vector2? chartPosition)
    {
        _factionByMarkerId.Clear();
        _factionNames.Clear();
        foreach (var town in state.Towns) _factionByMarkerId[town.Id] = town.FactionId;
        foreach (var faction in state.Factions) _factionNames[faction.Id] = (faction.NameEn, faction.NameZh);
        var cells = developerMode ? state.Cells
            : state.Visited.Select(position => state.CellAt(position)!).ToArray();
        SetMeta("visible_cells", developerMode ? state.GridSize.X * state.GridSize.Y : state.VisitedCount);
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
            state.GridSize,
            (state.IsLargeWorld && developerMode
                ? areaViews.Select(area => state.CellAt(area.Anchor)!).Concat(
                    playerLocation is { } location ? new[] { state.CellAt(location)! } : Array.Empty<OverworldCell>())
                : cells).Select(cell => new OverworldMapCellView(cell.Position, cell.Biome.ToString(), cell.Passable, cell.Visited)).ToArray(),
            areaViews,
            state.Markers.Select(marker => new OverworldMapMarkerView(marker.Id, marker.NameEn, marker.NameZh, marker.Kind, marker.Position,
                state.MarkerOffset(marker.Id), _factionByMarkerId.GetValueOrDefault(marker.Id, ""))).ToArray());
        Build(data, state, SurfaceChart.For(state), playerLocation, developerMode, chinese, chartPosition);
    }

    /// <summary>Build or replace this map view from a world snapshot.</summary>
    private void Build(OverworldMapPanelData data, OverworldState state, SurfaceChart chart, Vector2I? playerLocation, bool developerMode, bool chinese, Vector2? chartPosition)
    {
        _data = data;
        _playerLocation = playerLocation;
        _developerMode = developerMode;
        _surveySeed = state.Seed;
        _chinese = chinese;
        _iconAtlas ??= GD.Load<Texture2D>(IconAtlasPath);
        _dragonIcon = OverworldRegionVisual.LairMapIcon(state);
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
        string key = GameBindings.KeyLabel("world_map");
        var close = MakeButton(_chinese ? $"返回  [{key}]" : $"CLOSE  [{key}]", new Vector2(116, 31), new Color("#45362d"));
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
            ChartPosition = chartPosition,
            Terrain = chart.Terrain,
            State = state,
            LargeWorld = state.IsLargeWorld,
            InspectClimate = developerMode && state.Geography?.IsCoupled == true,
            Chinese = chinese,
            ClipContents = true,
            TextureFilter = TextureFilterEnum.Nearest,
            Fog = developerMode ? null : chart.GetFog(),
            IconAtlas = _iconAtlas,
            DragonIcon = _dragonIcon,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _mapCanvas.FocusPlayer();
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
        var terrainKeys = new List<(string En, string Zh, string Icon, Color Tint)>
        {
            ("Coast", "海岸", "ocean", Colors.White),
            ("Meadow", "草原", "meadow", Colors.White),
            ("Forest", "森林", "forest", Colors.White),
            ("Highland", "高地", "highland", Colors.White),
            ("Marsh", "沼澤", "marsh", Colors.White),
        };
        if (state.Geography?.IsCoupled == true)
        {
            terrainKeys.Add(("Dryland", "乾燥地", "meadow", new Color("#ffbf81")));
            terrainKeys.Add(("Snow", "雪原", "snowfield", Colors.White));
        }
        foreach (var (nameEn, nameZh, iconKey, tint) in terrainKeys)
        {
            footer.AddChild(MakeIcon(iconKey, 17, 17, tint));
            var label = MakeLabel(_chinese ? nameZh : nameEn, 9, new Color("#abb2aa"));
            label.CustomMinimumSize = new Vector2(state.Geography?.IsCoupled == true ? 48 : 60, 0);
            footer.AddChild(label);
        }
        footer.AddChild(MakeIcon("ocean", 17, 17, new Color("#a4d79c")));
        var lakeLabel = MakeLabel(_chinese ? "淡水" : "Freshwater", 9, new Color("#abb2aa"));
        lakeLabel.CustomMinimumSize = new Vector2(61, 0);
        footer.AddChild(lakeLabel);
        footer.AddChild(MakeIcon("road", 19, 19, Brass));
        var roadLabel = MakeLabel(_chinese ? "道路" : "Roads", 9, new Color("#abb2aa"));
        roadLabel.CustomMinimumSize = new Vector2(47, 0);
        footer.AddChild(roadLabel);
        footer.AddChild(MakeIcon("compass", 19, 19, Focus));
        var navHint = MakeLabel(developerMode && state.Geography?.IsCoupled == true
            ? (_chinese ? "滾輪縮放 · 拖曳平移 · 懸停看氣候" : "WHEEL ZOOM · DRAG PAN · HOVER FOR CLIMATE")
            : data.GridSize.X > 32
            ? (_chinese ? "滾輪縮放 · 拖曳移動 · M / Esc 返回" : "WHEEL ZOOM · DRAG PAN · M / ESC CLOSE")
            : (_chinese ? "M / Esc 關閉" : "M / ESC CLOSE"), 9, Brass, true);
        navHint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(navHint);
        content.AddChild(footer);

        UpdateTextAndIndexes();
        _mapCanvas.QueueRedraw();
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
                ? (_chinese ? $"全區測繪 · {_data.GridSize.X} × {_data.GridSize.Y} · 種子 {_surveySeed}"
                    : $"SURVEY MODE · {_data.GridSize.X} × {_data.GridSize.Y} · SEED {_surveySeed}")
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
        if (key == "snowfield")
            return GD.Load<Texture2D>("res://Assets/Art/Overworld/Regions/snowfield_icon.svg");
        if (_iconAtlas is null || !IconCells.TryGetValue(key, out var cell)) return null;
        return new AtlasTexture { Atlas = _iconAtlas, Region = new Rect2((Vector2)(cell * 24), new Vector2(24, 24)), FilterClip = true };
    }

    internal static string BiomeIcon(string biome) => biome.ToLowerInvariant() switch
    {
        "ocean" => "ocean", "forest" => "forest", "marsh" => "marsh", "highland" => "highland", "snowfield" => "snowfield",
        "drylands" => "meadow", _ => "meadow",
    };

    internal static string MarkerIcon(string kind) => kind.ToLowerInvariant() switch
    {
        var k when k.Contains("dragon_lair") => "dragon_lair",
        var k when k.Contains("camp") => "camp",
        var k when k.Contains("ruin") => "ruins",
        var k when k.Contains("town") => "town",
        var k when k.Contains("bandit") => "bandit",
        "ferry" => "compass", "landmark" => "section",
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
        "ferry" => "渡口",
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
        "ferry" => "Ferry landing",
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
        ("drylands", true) => "旱地",
        ("snowfield", true) => "雪原",
        ("ocean", false) => "Coast",
        ("meadow", false) => "Meadow",
        ("forest", false) => "Forest",
        ("marsh", false) => "Marsh",
        ("highland", false) => "Highland",
        ("drylands", false) => "Drylands",
        ("snowfield", false) => "Snowfield",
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

/// <summary>Draws the shared terrain chart with discovery fog and landmarks.</summary>
internal partial class OverworldMapCanvas : Control
{
    public OverworldMapPanelData? Data { get; set; }
    public Texture2D? IconAtlas { get; set; }
    public Texture2D? DragonIcon { get; set; }
    public Func<Vector2I, bool>? CellVisible { get; set; }
    public Vector2I? PlayerLocation { get; set; }
    public Vector2? ChartPosition { get; set; }
    public Texture2D? Terrain { get; set; }
    public Texture2D? Fog { get; set; }
    public OverworldState? State { get; set; }
    public bool LargeWorld { get; set; }
    public bool InspectClimate { get; set; }
    public bool Chinese { get; set; }
    private float _zoom = 1f;
    private Vector2 _pan;
    private Vector2 _dragStart;
    private Vector2 _panStart;
    private bool _dragging;
    private ImageTexture? _detail;
    private Rect2 _detailWorldRect;

    public void FocusPlayer()
    {
        if (!LargeWorld || Fog is null || Data is null || ChartPosition is not { } focus) return;
        // An early expedition fills only a few sectors. Show local detail
        // first and ease toward the regional view as the chart grows.
        _zoom = Mathf.Clamp(144f / Mathf.Sqrt(Math.Max(State?.VisitedCount ?? 81, 1)), 16f, 56f);
        _pan = focus - (Vector2)Data.GridSize * .5f;
    }

    private float AtlasScale()
    {
        Vector2 dimensions = (Vector2)Data!.GridSize;
        Vector2 available = (Size - Vector2.One * 18).Max(Vector2.One);
        return Math.Min(available.X / dimensions.X, available.Y / dimensions.Y) * _zoom;
    }

    public Rect2 GetAtlasRect()
    {
        if (Data is null) return default;
        Vector2 dimensions = (Vector2)Data.GridSize;
        float scale = AtlasScale();
        var center = dimensions * .5f + _pan;
        return new Rect2(Size * .5f - center * scale, dimensions * scale);
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        if (!InspectClimate || State?.Geography is not { } geography) return "";
        var chart = GetAtlasRect();
        if (!chart.HasPoint(atPosition)) return "";
        var cell = (Vector2I)(((atPosition - chart.Position) / chart.Size) * (Vector2)State.GridSize).Floor();
        if (geography.InspectClimate(cell) is not { } climate) return "";
        string Metric(float metric) => Mathf.RoundToInt(metric * 100).ToString();
        return Chinese
            ? $"區域 {cell.X + 1}，{cell.Y + 1}（指數 0–100）\n高度 {Metric(climate.X)}　溫度 {Metric(climate.Y)}\n降雨 {Metric(climate.Z)}　排水 {Metric(climate.W)}"
            : $"Sector {cell.X + 1}, {cell.Y + 1} (indices 0–100)\nElevation {Metric(climate.X)}   Warmth {Metric(climate.Y)}\nRainfall {Metric(climate.Z)}   Drainage {Metric(climate.W)}";
    }

    private void ClampPan()
    {
        if (Data is null) return;
        Vector2 limits = ((Vector2)Data.GridSize - Size / AtlasScale()).Max(Vector2.Zero) * .5f;
        _pan = _pan.Clamp(-limits, limits);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!LargeWorld || Data is null) return;
        if (@event is InputEventMouseButton wheel && wheel.Pressed
            && wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            var before = AtlasScale();
            _zoom = Mathf.Clamp(_zoom * (wheel.ButtonIndex == MouseButton.WheelUp ? 1.4f : 1f / 1.4f), 1f, 64f);
            _pan += (wheel.Position - Size * .5f) * (1f / before - 1f / AtlasScale());
            ClampPan();
            QueueRedraw();
            AcceptEvent();
        }
        else if (@event is InputEventMouseButton press && press.ButtonIndex == MouseButton.Left)
        {
            _dragging = press.Pressed;
            _dragStart = press.Position;
            _panStart = _pan;
            QueueRedraw();
            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion motion && _dragging)
        {
            _pan = _panStart - (motion.Position - _dragStart) / AtlasScale();
            ClampPan();
            QueueRedraw();
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        if (Data is null || Terrain is null) return;
        Rect2 chartRect = GetAtlasRect();
        Vector2 sector = chartRect.Size / (Vector2)Data.GridSize;
        Vector2 Project(Vector2 position) => (chartRect.Position + position * sector).Round();

        DrawRect(chartRect.Grow(4), new Color("#080d11"));
        DrawRect(chartRect.Grow(2), new Color("#9c8b5c"), false, 1);
        DrawTextureRect(Terrain, chartRect, false);
        if (LargeWorld && !_dragging && _zoom >= 5f && State is not null)
        {
            var clip = chartRect.Intersection(new Rect2(Vector2.Zero, Size));
            var origin = (clip.Position - chartRect.Position) / sector;
            var extent = clip.Size / sector;
            if (extent.X > 0f && extent.Y > 0f)
            {
                var keyRect = new Rect2(origin, extent);
                if (_detail is null || _detailWorldRect != keyRect)
                {
                    int density = Mathf.Clamp(Mathf.FloorToInt(280f / Math.Max(extent.X, extent.Y)), 1, 28);
                    _detail = SurfaceAtlasArt.CreateTerrainRegion(State, origin, extent, density, Fog is not null);
                    _detailWorldRect = keyRect;
                }
                DrawTextureRect(_detail, clip, false);
            }
        }
        if (Fog is not null) DrawTextureRect(Fog, chartRect, false);

        var markerGroups = Data.Markers.Where(marker => CellVisible?.Invoke(marker.Position) == true)
            .GroupBy(marker => marker.Position).ToDictionary(group => group.Key, group => group.ToArray());
        if (State is { } model)
        {
            foreach (var port in model.GeographicSites)
            {
                if (port.FerryDestination is not { } destination || CellVisible?.Invoke(port.Position) != true
                    || CellVisible?.Invoke(destination) != true) continue;
                var arrival = model.GeographicSites.FirstOrDefault(site => site.Position == destination
                    && site.FerryDestination == port.Position);
                if (arrival is null || string.CompareOrdinal(port.Id, arrival.Id) >= 0) continue;
                Vector2 a = Project((Vector2)port.Position + port.Offset);
                Vector2 b = Project((Vector2)arrival.Position + arrival.Offset);
                var canvas = new Rect2(Vector2.Zero, Size);
                if (!canvas.HasPoint(a) && !canvas.HasPoint(b)
                    && !new Rect2(a.Min(b), (b - a).Abs() + Vector2.One).Intersects(canvas)) continue;
                float distance = a.DistanceTo(b);
                for (float step = 7; step < distance - 7; step += 5)
                {
                    Vector2 dot = a.Lerp(b, step / distance).Round();
                    if (canvas.HasPoint(dot))
                        DrawRect(new Rect2(dot, new Vector2(2, 2)), new Color("#f4d996"));
                }
            }
        }
        var plotted = new List<Vector2>();
        foreach (var (position, markers) in markerGroups.OrderBy(group => group.Key == PlayerLocation ? 0
            : group.Value.Any(marker => marker.Kind == "town" || marker.Kind == "ferry") ? 1 : 2))
        {
            var center = Project((Vector2)position + markers[0].Offset);
            if (LargeWorld && !new Rect2(Vector2.Zero, Size).Grow(14).HasPoint(center)) continue;
            if (markers.Length == 1 && position == PlayerLocation)
            {
                // The pin stays on the traveller. Displace a coincident
                // landmark instead, with a leader back to its actual site.
                var playerPoint = Project(ChartPosition ?? (Vector2)position + Vector2.One * .5f);
                if (Mathf.Abs(center.X-playerPoint.X)<19 && Mathf.Abs(center.Y-playerPoint.Y)<20)
                {
                    var actual = center;
                    center.X = playerPoint.X + (playerPoint.X > Size.X-36 ? -23 : 23);
                    DrawLine(actual,center,new Color("#493e32"),3);
                    DrawLine(actual,center,new Color("#f0d697"),1);
                }
            }
            if (LargeWorld && _zoom < 22f)
            {
                float iconSize = Mathf.Clamp(sector.X * .56f, 9f, 18f);
                if (plotted.Any(point => point.DistanceSquaredTo(center) < iconSize * iconSize)) continue;
                DrawLandmark(center, iconSize, markers[0]);
                plotted.Add(center);
            }
            else DrawLandmarks(center, markers);
        }

        if (PlayerLocation is { } player && CellVisible?.Invoke(player) == true)
        {
            var pin = Project(ChartPosition ?? (Vector2)player + Vector2.One * .5f);
            if (markerGroups.TryGetValue(player, out var here) && here.Length > 1
                && pin.DistanceSquaredTo(Project((Vector2)player + Vector2.One * .5f)) < 10 * 10)
                pin -= new Vector2(8, 10);
            DrawIcon("player", new Rect2(pin - Vector2.One * 8, Vector2.One * 16), Colors.White);
        }
    }

    private void DrawLandmarks(Vector2 center, OverworldMapMarkerView[] markers)
    {
        if (markers.Length == 1)
        {
            DrawLandmark(center, 20, markers[0]);
            return;
        }

        int columns = markers.Length > 4 ? 3 : 2;
        int rows = (markers.Length + columns - 1) / columns;
        float spacing = columns == 3 ? 12 : 15;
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
        string icon = OverworldMapPanel.MarkerIcon(marker.Kind);
        DrawIcon(icon, new Rect2(top + new Vector2(1, 2), Vector2.One * size), new Color("#090f13d3"));
        DrawIcon(icon, new Rect2(top, Vector2.One * size), Colors.White);
        string banner = OverworldMapPanel.FactionIcon(marker.FactionId);
        if (banner.Length > 0)
        {
            var offset = new Vector2(size - 7, -3);
            DrawIcon(banner, new Rect2(top + offset, new Vector2(11, 11)), Colors.White);
        }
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

}
