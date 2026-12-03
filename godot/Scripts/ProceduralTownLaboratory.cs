using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using AbyssalLegacy.Application;
using AbyssalLegacy.Art;

namespace AbyssalLegacy;

public partial class ProceduralTownLaboratory : Control
{
    private const int DefaultSeed = 1010;
    private static readonly (string English, string Chinese, string EnglishKey, string ChineseKey)[] Layers =
    [
        ("Terrain", "地形", "Gold · center   Blue · water   Darker green · steep", "金色 · 中心　藍色 · 水域　深綠 · 高地"),
        ("Road Graph", "道路圖", "Gold · arterial   Brown · secondary   Green · lane", "金色 · 主幹道　棕色 · 次要道路　綠色 · 巷弄"),
        ("Blocks", "街廓", "Colored faces · closed street blocks", "各色封閉面 · 街道圍成的街廓"),
        ("Parcels", "地塊", "Each outlined lot is inside one block", "每個有外框的地塊都位於同一街廓內"),
        ("Building Footprints", "建築足跡", "Blue · rectangle   Green · L   Brown · U   Purple · multiroom", "藍 · 矩形　綠 · L 型　棕 · U 型　紫 · 多室"),
        ("Districts", "功能分區", "Red · civic   Amber · market   Green · homes   Violet · craft   Teal · commons   Olive · fringe",
            "紅 · 市政　琥珀 · 商業　綠 · 住宅　紫 · 工匠　青 · 廣場　橄欖 · 外圍"),
        ("Entrances", "入口", "Gold · door   Green · route from the door to a street", "金點 · 門口　綠線 · 通往道路的路徑"),
        ("Collision", "碰撞", "Dark lines · walls   Gold · door   Blue · blocked water", "深線 · 牆邊　金點 · 門口　藍色 · 不可通行水域"),
        ("Final Render", "完整平面圖", "Cream · streets   Color · district footprints   Clear spaces · yards and squares",
            "淺色 · 街道　色塊 · 各區建築　留白 · 庭院與廣場"),
        ("Pixel Town", "像素材質", "Enter town to see the streets at character scale",
            "選擇「進城漫遊」，以人物視角查看街道"),
        ("Building massing", "建築量體", "Three tones · compare roof pitch, wings and door recesses",
            "三階明暗 · 比較屋頂坡面、側翼及門廊進深"),
    ];

    public bool TraditionalChinese { get; set; } = true;
    public event Action? ExitRequested;
    private LineEdit _seedField = null!;
    private TextureRect _image = null!;
    private Label _legend = null!;
    private Label _summary = null!;
    private Label _status = null!;
    private VBoxContainer _layout = null!;
    private readonly Dictionary<TownLabLayer, ImageTexture> _layerTextures = [];
    private TownLabLayer _layer = TownLabLayer.PixelArt;
    private ProceduralTownExperiment? _town;
    private ProceduralTownArtWalk? _walk;
    private TownWalkArt? _walkArt;
    private Vector2I _renderOrigin;
    private static readonly (string Id,string Zh,string En,int Attack,int Repair)[] States =
    [
        ("intact","完好","Intact",0,0),
        ("raid","邊區受襲","Raid",32,0),
        ("siege","魔物破城","Siege",55,0),
        ("ruin","全城廢墟","Ruins",100,0),
        ("rebuild","廢墟重建","Rebuild ruins",100,48),
        ("restore","修復尾聲","Late repairs",100,70),
        ("mend","破城後修復","Siege repairs",55,47)
    ];
    private int _state;
    private AttackSide _side = AttackSide.West;
    private TownAftermath? _aftermath;
    private TownAftermath Snapshot(ProceduralTownExperiment town) =>
        new(town,States[_state].Attack,States[_state].Repair,_side);

    private bool _reference;
    private Button _referenceButton = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Stop;
        var args = OS.GetCmdlineUserArgs();
        string id = Argument(args,"state") ?? "intact";
        _state = Array.FindIndex(States,s=>s.Id==id);
        if (_state<0 || !Enum.TryParse(Argument(args,"from") ?? "West",true,out _side) || !Enum.IsDefined(_side))
        {
            GD.PushError("Unknown town --state or --from.");
            GetTree().Quit(1);
            return;
        }
        if (args.Any(arg => arg == "--town-lab-batch"))
        {
            try { RunBatch(args); }
            catch (Exception error)
            {
                GD.PushError(error.ToString());
                GetTree().Quit(1);
            }
            return;
        }
        if (args.Contains("--english")) TraditionalChinese = false;
        var capture = Argument(args, "town-study-capture");
        _reference = args.Contains("--reference") || capture is not null;
        BuildInterface();
        int initialSeed = int.TryParse(Argument(args, "seed"), out int seed) ? seed : DefaultSeed;
        var profile = Argument(args, "town-profile");
        ulong started = Time.GetTicksMsec();
        Regenerate(initialSeed);
        if (capture is not null || profile is not null || args.Contains("--walk") || args.Contains("--dock") || args.Contains("--plaza"))
        {
            OpenArtWalk();
            if (args.Contains("--dock")) _walk!.StartAtDock();
            else if (args.Contains("--plaza")) _walk!.StartAtPlaza();
            if (capture is not null) _walk!.BeginStudyCapture(capture);
            else if (profile is not null)
            {
                ulong elapsed = Time.GetTicksMsec() - started;
                var art = _walkArt!;
                long Pixels(Texture2D t) => (long)t.GetWidth() * t.GetHeight();
                long bytes = 4 * (Pixels(art.Ground) + Pixels(_layerTextures[TownLabLayer.PixelArt])
                    + art.Boats.Sum(b => Pixels(b.Texture))
                    + art.Elevations.Sum(e => Pixels(e.Texture))
                    + art.StreetProps.Select(p => p.AssetKey).Distinct()
                        .Sum(key => Pixels(ProceduralTownPixelArt.SpriteTexture(key))));
                GD.Print($"TOWN_LOAD plan_preview_walk_ms={elapsed} rgba_texture_bytes={bytes} props={art.StreetProps.Count}");
                _walk!.BeginTownProfile(profile);
            }
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (_walk is null && input is InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false })
        {
            GetViewport().SetInputAsHandled();
            Exit();
        }
    }

    private void BuildInterface()
    {
        Theme = PixelUi.CreateTheme();
        var background = new ColorRect { Color = new Color("#202925"), MouseFilter = MouseFilterEnum.Ignore };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + side, 12);
        AddChild(margin);

        var main = _layout = new VBoxContainer();
        main.AddThemeConstantOverride("separation", 7);
        margin.AddChild(main);
        var header = new HBoxContainer();
        main.AddChild(header);
        var title = LabelFor("Procedural Town Laboratory", "程序化城鎮實驗室", 21);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        _referenceButton = NewButton("ReferenceStreet", "", "", () =>
        {
            _reference = !_reference;
            Regenerate(_town?.Streets.Seed ?? DefaultSeed);
        });
        var states = new OptionButton { Name = "TownCondition", FocusMode=FocusModeEnum.None };
        foreach (var s in States) states.AddItem(T(s.En,s.Zh));
        states.Select(_state);
        states.ItemSelected += i => { _state=(int)i; RefreshCondition(); };
        header.AddChild(states);
        var directions = new OptionButton { Name="AttackSide", FocusMode=FocusModeEnum.None };
        foreach(var side in Enum.GetValues<AttackSide>())
            directions.AddItem(T("From "+side, "從"+"北東南西"[(int)side]+"攻入"));
        directions.Select((int)_side);
        directions.ItemSelected += i => { _side=(AttackSide)i; RefreshCondition(); };
        header.AddChild(directions);
        header.AddChild(_referenceButton);
        header.AddChild(ExitRequested is null
            ? NewButton("LeaveTownLab", "Close", "關閉", Exit)
            : NewButton("LeaveTownLab", "Return", "返回", Exit));

        var controls = new HBoxContainer();
        main.AddChild(controls);
        controls.AddChild(LabelFor("Seed", "種子", 14));
        _seedField = new LineEdit
        {
            Name = "TownSeed", MaxLength = 11, CustomMinimumSize = new Vector2(108, 30),
        };
        _seedField.TextSubmitted += _ => GenerateFromField();
        controls.AddChild(_seedField);
        controls.AddChild(NewButton("GenerateTown", "Regenerate", "重新生成", GenerateFromField));
        controls.AddChild(NewButton("PreviousTownSeed", "Previous", "上一組", () => StepSeed(-1)));
        controls.AddChild(NewButton("NextTownSeed", "Next", "下一組", () => StepSeed(1)));
        controls.AddChild(NewButton("ExportTownPlan", "Export full PNG", "匯出全圖 PNG", ExportCurrent));
        controls.AddChild(NewButton("WalkPixelTown", "Enter town", "進城漫遊", OpenArtWalk));

        var workArea = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        workArea.AddThemeConstantOverride("separation", 10);
        main.AddChild(workArea);
        var menu = new VBoxContainer { CustomMinimumSize = new Vector2(162, 0) };
        menu.AddThemeConstantOverride("separation", 3);
        workArea.AddChild(menu);
        var buttons = new ButtonGroup { AllowUnpress = false };
        for (int n = 0; n < Layers.Length; n++)
        {
            var data = Layers[n];
            var layer = (TownLabLayer)n;
            var button = NewButton($"TownLayer{layer}", data.English, data.Chinese, () => ChangeLayer(layer));
            button.Alignment = HorizontalAlignment.Left;
            button.ToggleMode = true;
            button.ButtonGroup = buttons;
            button.SetPressedNoSignal(layer == _layer);
            menu.AddChild(button);
        }

        var frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        frame.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#151f1b"), new Color("#837859"), 5));
        workArea.AddChild(frame);
        _image = new TextureRect
        {
            Name = "TownMap", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        };
        frame.AddChild(_image);

        _legend = LabelFor("", "", 13);
        _legend.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        main.AddChild(_legend);
        _summary = LabelFor("", "", 13);
        main.AddChild(_summary);
        _status = LabelFor("", "", 13);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        main.AddChild(_status);
    }

    private string T(string en, string zh) => TraditionalChinese ? zh : en;

    private Label LabelFor(string en, string zh, int size)
    {
        var label = new Label { Text = T(en, zh) };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color("#f3e5c9"));
        return label;
    }

    private Button NewButton(string name, string en, string zh, Action pressed)
    {
        var button = new Button
        {
            Name = name, Text = T(en, zh), FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0, 29),
        };
        button.Pressed += pressed;
        return button;
    }

    private void GenerateFromField()
    {
        if (!int.TryParse(_seedField.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
        {
            _status.Text = T("Enter a signed 32-bit integer.", "請輸入 32 位元整數。");
            return;
        }
        _seedField.ReleaseFocus();
        Regenerate(seed);
    }

    private void StepSeed(int change)
    {
        int seed = _town?.Streets.Seed ?? DefaultSeed;
        Regenerate(unchecked(seed + change));
    }

    private void Regenerate(int seed)
    {
        _seedField.Text = seed.ToString(CultureInfo.InvariantCulture);
        _referenceButton.Text = _reference ? T("Seeded town", "切回生成城鎮") : T("Reference street", "建築樣本街");
        _town = _reference ? ProceduralTownExperiment.ReferenceStreet(seed) : ProceduralTownExperiment.Generate(seed);
        _aftermath = Snapshot(_town);
        var issues = ProceduralTownAudit.Verify(_town);
        _layerTextures.Clear();
        _walkArt = null;
        int rooms = _town.Layout.Buildings.Sum(building => building.Rooms.Count);
        int buildings = _town.Layout.Buildings.Count;
        string type = _reference ? T("Reference street", "建築樣本街") : _town.Streets.PairedCourts ? T("Linked courts", "雙院街鎮") : T("Civic circuit", "環街鎮");
        _summary.Text = T(
            $"{type} · {_town.Streets.Blocks.Count} blocks · {_town.Layout.Parcels.Count} lots · {buildings} buildings · {rooms} rooms · 32 px grid",
            $"{type}　{_town.Streets.Blocks.Count} 街廓　{_town.Layout.Parcels.Count} 地塊　{buildings} 建築　{rooms} 房間　32 px 格線");
        var flags = _reference ? Array.Empty<string>() : ProceduralTownAudit.ReviewFlags(_town);
        _status.Text = issues.Count > 0
            ? T($"{issues.Count} structural issues · {issues[0]}", $"{issues.Count} 項結構問題 · {issues[0]}")
            : flags.Count > 0
                ? T("Structural checks passed · review building density and variety", "結構檢查通過 · 請檢視建築密度與多樣性")
                : T("Structural checks passed", "結構檢查通過");
        _status.TooltipText = string.Join("\n", issues.Concat(flags));
        ChangeLayer(_layer);
    }

    private void RefreshCondition()
    {
        if (_town is null) return;
        _aftermath = Snapshot(_town);
        _layerTextures.Remove(TownLabLayer.PixelArt);
        _walkArt = null;
        FindChild("TownLayerPixelArt",true,false).Set("button_pressed",true);
        ChangeLayer(TownLabLayer.PixelArt);
    }

    private void ChangeLayer(TownLabLayer layer)
    {
        if (_town is null) return;
        _layer = layer;
        ImageTexture texture = GetLayerTexture(layer);
        _image.TextureFilter = layer is TownLabLayer.PixelArt or TownLabLayer.Massing
            ? TextureFilterEnum.Nearest : TextureFilterEnum.Linear;
        _image.Texture = layer is TownLabLayer.PixelArt or TownLabLayer.Massing
            ? new AtlasTexture { Atlas = texture, Region = ProceduralTownPixelArt.PreviewBounds(_town, _renderOrigin) }
            : texture;
        var key = Layers[(int)layer];
        _legend.Text = T(key.EnglishKey, key.ChineseKey);
        if (_aftermath is {Active:true} state)
        {
            var labels = new[]{"完好","破損","施工","倒塌"};
            _legend.Text = layer != TownLabLayer.PixelArt
                ? T("Original plan · ","原始配置 · ") + _legend.Text
                : string.Join("  ·  ", Enum.GetValues<BuildingCondition>().Select(condition =>
                    T(condition.ToString(),labels[(int)condition])+" "+ state.Buildings.Values.Count(b=>b.Condition==condition)))
                  + T("   /   Rebuilding and ruined lots are closed","　／　施工與倒塌的房屋暫停進入");
        }
    }

    private ImageTexture GetLayerTexture(TownLabLayer layer)
    {
        if (!_layerTextures.TryGetValue(layer, out var texture))
        {
            using var image = layer == TownLabLayer.PixelArt
                ? ProceduralTownPixelArt.Render(_town!, out _walkArt, out _renderOrigin, retainWalkArt: true, aftermath: _aftermath)
                : layer == TownLabLayer.Massing ? ProceduralTownPixelArt.Render(_town!, out _, out _renderOrigin, massingOnly: true)
                : ProceduralTownDiagram.Rasterize(_town!, layer);
            _layerTextures[layer] = texture = ImageTexture.CreateFromImage(image);
        }
        return texture;
    }

    private void OpenArtWalk()
    {
        if (_town is null || _walk is not null) return;
        GetLayerTexture(TownLabLayer.PixelArt);
        if (_walkArt is not { } art) return;
        var walk = new ProceduralTownArtWalk { Name = "ProceduralTownArtWalk" };
        walk.Initialize(_town, art, TraditionalChinese, CloseArtWalk);
        _walk = walk;
        _layout.Hide();
        AddChild(walk);
        if (_layer == TownLabLayer.Massing) walk.SetMassing(true);
    }

    private void CloseArtWalk()
    {
        _walk?.QueueFree();
        _walk = null;
        _layout.Show();
    }

    public string ExportLastPath { get; private set; } = string.Empty;

    private void ExportCurrent()
    {
        if (_town is null) return;
        string directory = ProjectSettings.GlobalizePath("user://town-lab");
        Directory.CreateDirectory(directory);
        bool art = _layer is TownLabLayer.PixelArt or TownLabLayer.Massing;
        string label = _reference ? "reference" : "town";
        string suffix = _layer switch { TownLabLayer.PixelArt => "art", TownLabLayer.Massing => "massing", _ => "full" };
        if (_layer==TownLabLayer.PixelArt && _state!=0) suffix += $"-{States[_state].Id}-{_side}";
        string path = Path.Combine(directory, $"{label}-{_town.Streets.Seed}-{suffix}.png");
        using var image = art ? GetLayerTexture(_layer).GetImage()
            : ProceduralTownDiagram.Rasterize(_town, TownLabLayer.FinalRender, ProceduralTownExperiment.TilePixels);
        Error error = image.SavePng(path);
        if (error == Error.Ok) ExportLastPath = path;
        _status.Text = error == Error.Ok ? T($"Saved {path}", $"已匯出 {path}") : T($"Export failed ({error})", $"匯出失敗（{error}）");
    }

    private void Exit()
    {
        if (ExitRequested is { } exit) exit();
        else GetTree().Quit();
    }

    private static string? Argument(IEnumerable<string> args, string name)
    {
        string prefix = "--" + name + "=";
        return args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
    }

    private void RunBatch(string[] args)
    {
        int start = int.TryParse(Argument(args, "first"), out int from) ? from : 1001;
        int count = int.TryParse(Argument(args, "count"), out int size) ? Math.Clamp(size, 1, 128) : 24;
        bool renderArt = args.Contains("--art");
        string directory = Path.GetFullPath(Argument(args, "out") ?? ProjectSettings.GlobalizePath("user://town-lab/batch"));
        Directory.CreateDirectory(directory);
        var report = new List<object>();
        var maps = new HashSet<string>();
        bool passed = true;
        for (int i = 0; i < count; i++)
        {
            int seed = unchecked(start + i);
            var town = args.Contains("--reference") ? ProceduralTownExperiment.ReferenceStreet(seed) : ProceduralTownExperiment.Generate(seed);
            var state = Snapshot(town);
            var issues = ProceduralTownAudit.Verify(town).ToList();
            if (args.Contains("--audit-damage")) TownAftermathAudit.Verify(town,issues);
            var reviewFlags = town.IsReferenceStreet ? Array.Empty<string>() : ProceduralTownAudit.ReviewFlags(town);
            string fingerprint = town.GeometryFingerprint();
            var repeat = town.IsReferenceStreet ? ProceduralTownExperiment.ReferenceStreet(seed) : ProceduralTownExperiment.Generate(seed);
            bool deterministic = fingerprint == repeat.GeometryFingerprint() && town.Docks.SequenceEqual(repeat.Docks) && town.Axis == repeat.Axis;
            string layoutFingerprint = town.GeometryFingerprint(includeTerrain: false);
            bool unique = maps.Add(layoutFingerprint);
            Dictionary<string, int>? furniture = null;
            TownVisibility.Sample[]? visibility = null;
            bool auditOnly = args.Contains("--audit-only");
            void Inspect(IReadOnlyList<TownPropBody> bodies, IReadOnlyList<TownStreetProp> props)
            {
                furniture = props.GroupBy(p => p.AssetKey).ToDictionary(g => g.Key, g => g.Count());
                if (!town.IsReferenceStreet && furniture.GetValueOrDefault("civic_basin")+furniture.GetValueOrDefault("ruined_civic_basin") != 1)
                    issues.Add("Square is missing its fountain.");
                issues.AddRange(TownWalkAudit.Validate(town, bodies));
            }
            if (auditOnly && !renderArt) TownWalkAudit.ValidateInteriors(town, issues);
            else
            {
                using var image = renderArt ? ProceduralTownPixelArt.Render(town, out _, out _, inspect: Inspect, inspectVisibility: samples => visibility = samples, aftermath: state)
                    : ProceduralTownDiagram.Rasterize(town, TownLabLayer.FinalRender, 12);
                if (!auditOnly && image.SavePng(Path.Combine(directory, $"seed-{seed}.png")) != Error.Ok)
                    throw new IOException($"Could not write map {seed}.");
            }
            if (visibility != null)
                foreach (var house in visibility)
                    if (house.Door == 0 || house.HiddenDoor > 0 || house.Hidden * 100 > house.Pixels)
                        issues.Add($"Obscured {house.Id}: portal {house.HiddenDoor}/{house.Door}, exterior {house.Hidden}/{house.Pixels}");
            passed &= deterministic && (town.IsReferenceStreet || unique) && issues.Count == 0 && reviewFlags.Count == 0;
            report.Add(new
            {
                condition = States[_state].Id, from = _side.ToString(),
                losses = state.Buildings.ToDictionary(p=>p.Key,p=>new { p.Value.Damage, condition=p.Value.Condition.ToString() }),
                seed, deterministic, unique, issues, reviewFlags, fingerprint, layoutFingerprint, furniture, visibility,
                civicAxis = town.Axis is { } axis ? new { hall = axis.Hall,
                    door = new[] { axis.Door.X, axis.Door.Y }, court = new[] { axis.Court.X, axis.Court.Y } } : null,
                docks = town.Docks.Select(d => new {
                    start = new[] { d.Start.X, d.Start.Y }, end = new[] { d.End.X, d.End.Y },
                    width = d.Width, boat = TownSkiff.Moor(town.Streets, d).HasValue }),
                checkedPaving = renderArt,
                checkedInteriors = auditOnly || renderArt,
                topologyCounters = town.Layout.Validation,
                layout = town.IsReferenceStreet ? "reference_street" : town.Streets.PairedCourts ? "linked_courts" : "civic_circuit",
                blocks = town.Streets.Blocks.Count,
                parcels = town.Layout.Parcels.Count,
                buildings = town.Layout.Buildings.Count,
                southDoors = town.Layout.Buildings.Count(b => b.Entrance.RouteToRoad.Count > 0
                    && b.Entrance.RouteToRoad[0] == b.Entrance.DoorCell + Vector2I.Down),
                rooms = town.Layout.Buildings.Sum(building => building.Rooms.Count),
                streetLengthTiles = Math.Round(town.Layout.Roads.Sum(road => road.A.DistanceTo(road.B)), 1),
                sharedWallBuildings = town.Layout.Buildings.Count(building => building.SharedWallCells.Count > 0),
                openLots = town.Layout.Parcels.Where(parcel => parcel.IsPublicSpace).GroupBy(parcel => parcel.PublicUse)
                    .ToDictionary(group => group.Key, group => group.Count()),
                districts = town.Layout.Parcels.GroupBy(parcel => parcel.District.ToString())
                    .ToDictionary(group => group.Key, group => group.Count()),
                useShapes = town.Layout.Buildings.GroupBy(building => $"{building.Use}-{building.Shape}")
                    .ToDictionary(group => group.Key, group => group.Count()),
                shapes = town.Layout.Buildings.GroupBy(building => building.Shape.ToString())
                    .ToDictionary(group => group.Key, group => group.Count()),
            });
            GD.Print($"TOWN {seed}: {town.Streets.Blocks.Count} blocks, {town.Layout.Buildings.Count} buildings, {issues.Count} issues");
        }
        File.WriteAllText(Path.Combine(directory, "validation.json"),
            JsonSerializer.Serialize(new
            {
                schema = 2, generatorVersion = ProceduralTownExperiment.GeneratorVersion,
                tilePixels = ProceduralTownExperiment.TilePixels, passed, report,
            },
                new JsonSerializerOptions { WriteIndented = true }));
        GetTree().Quit(passed ? 0 : 1);
    }
}
