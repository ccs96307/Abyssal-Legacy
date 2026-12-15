using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using Godot;
using System;

namespace AbyssalLegacy;

public partial class Main
{
    private static readonly Vector2 VitalsOrigin = new(18, 14);
    private const float VitalsWidth = 318, CompactVitalsWidth = 250, VitalsHeight = 157;
    private Control _vitals = null!;
    private bool _vitalsRight, _vitalsCompact, _vitalsLower;
    private int _requestedDock;
    private float _dockAge;

    // Change docks only for important silhouettes crossing the card. The
    // larger return margin prevents flicker at the edge of a moving camera.
    private void FrameSurfaceLandmarks(float delta)
    {
        // Put short surface entrance hints below the toast, between the
        // minimap and belt. A centered header would hide the crest or tower.
        if (_promptPanel.Visible)
        {
            bool entrance = OnSurface && !InWorkshop &&
                _nearestMarker?.Kind is "surface_lair" or "house_door";
            bool arch = entrance && _nearestMarker!.Kind == "surface_lair";
            bool closeArch = arch && _root.Size.X >= 940 && _campaignCamera!.Zoom.X > 1.1f;
            var size = closeArch ? new Vector2(224, 48) : arch ? new Vector2(260, 38) : entrance ? new Vector2(240, 28) : new Vector2(240, 72);
            _promptLabel.HorizontalAlignment = entrance ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            if (_promptPanel.Size != size) _promptPanel.Size = size;
            // At close zoom the landing reaches the screen bottom. Dock
            // beside the toast and above the belt, outside the full circle.
            float promptX = closeArch ? _root.Size.X - size.X - 16 : arch && _root.Size.X >= 940 ? _root.Size.X - size.X - 118
                : Mathf.Floor((_root.Size.X - size.X) * .5f);
            var promptAt = entrance
                ? new Vector2(promptX, _root.Size.Y - _promptPanel.Size.Y - (closeArch ? 63 : arch ? 4 : 9))
                : new Vector2(_root.Size.X-258,294);
            if (_promptPanel.Position != promptAt) _promptPanel.Position = promptAt;
        }
        if (!OnSurface || InWorkshop)
        {
            CompactVitals(false);
            if (_vitalsRight) _vitals.Position = VitalsOrigin;
            _requestedDock = 0;
            _vitalsRight = _vitalsLower = false;
            return;
        }
        bool focus = false, atThreshold = false;
        Rect2 left = new(VitalsOrigin, new Vector2(CompactVitalsWidth,Mathf.Max(VitalsHeight,_vitals.Size.Y)));
        bool combat = _targetPanel.Visible || _attributeNotice.Visible;
        Rect2 right = new(new Vector2(_root.Size.X - left.Size.X - (combat ? 18 : 124),
            combat ? 84 : 14),left.Size);
        Rect2 lower = new(new Vector2(_root.Size.X-18-left.Size.X,
            Mathf.Min(142,286-left.Size.Y)),left.Size);
        float west = 0, east = 0, lowerEast = 0, upperRelics = 0, lowerRelics = 0;
        foreach (var chunk in _surfaceChunks.Values)
        {
            var visual = chunk.Visual;
            if (visual.Kind == "dragon_lair")
            {
                var projection = visual.GetGlobalTransformWithCanvas();
                var feet = _player!.GlobalPosition - visual.GlobalPosition;
                atThreshold = Mathf.Abs(feet.X - 224) < 32 && feet.Y >= 190 && feet.Y < 289;
                Check(projection * new Rect2(103,38,242,239));
                if (visual.RelicBounds is { } relics)
                    foreach (var relic in relics)
                    {
                        var projected = projection * relic;
                        if (projected.Intersects(new Rect2(Vector2.Zero,_root.Size)))
                        {
                            focus = true;
                            west += left.Intersection(projected).Area*.30f;
                        }
                        upperRelics += right.Intersection(projected).Area;
                        lowerRelics += lower.Intersection(projected).Area;
                    }
            }
            if (visual.Watch is { } bell && IsInstanceValid(bell))
                Check(bell.GetGlobalTransformWithCanvas() * bell.GetRect());
        }
        // Hold the free side throughout the approach. Switching back as
        // soon as the crest clears the left edge makes the card jump at
        // every bend. Switch height only for a substantial new obstruction.
        float bestEast = Math.Min(east, lowerEast);
        bool move = focus && right.Position.X > left.End.X &&
            (_vitalsRight ? west + 700 >= bestEast : west > bestEast + 700);
        // The visitor has arrived. Return to the familiar corner if clear,
        // leaving the eastern court visible when looking out from the steps.
        if (atThreshold && west == 0) move = false;
        float cost = (lowerEast-east)*4 + lowerRelics-upperRelics;
        bool low = move && cost < (!_vitalsRight ? 12500 : _vitalsLower ? 17500 : -17500);

        // A sector boundary can change camera limits and zoom on consecutive
        // frames. Wait for a stable choice before resizing or moving the HUD.
        int dock = !focus ? 0 : !move ? 1 : low ? 3 : 2;
        if (_requestedDock != dock)
        {
            _requestedDock = dock;
            _dockAge = 0;
        }
        _dockAge += delta;
        if (_dockAge < .075f) return;
        CompactVitals(focus || (_surfaceCell is { } sector && LiveTownAt(sector) != null));
        _vitalsLower = low;
        if (low) right = lower;
        if (move != _vitalsRight || move && _vitals.Position != right.Position)
            _vitals.Position = move ? right.Position : left.Position;
        _vitalsRight = move;

        void Check(Rect2 silhouette)
        {
            if (!silhouette.Intersects(new Rect2(Vector2.Zero,_root.Size).Grow(_vitalsCompact ? 52 : 8))) return;
            focus = true;
            west += left.Grow(_vitalsRight ? 38 : 3).Intersection(silhouette).Area;
            lowerEast += lower.Grow(_vitalsRight ? 3 : 38).Intersection(silhouette).Area;
            east += right.Grow(_vitalsRight ? 3 : 38).Intersection(silhouette).Area;
        }
    }

    private void CompactVitals(bool compact)
    {
        if (compact == _vitalsCompact) return;
        _vitalsCompact = compact;
        _floorLabel.CustomMinimumSize = new Vector2(compact ? 132 : 152, 22);
        _heroLabel.CustomMinimumSize = new Vector2(compact ? 43 : 116, 22);
        _vitals.Size = new Vector2(compact ? CompactVitalsWidth : VitalsWidth, VitalsHeight);
    }

    private void BuildVitals()
    {
        var top = Panel("TopHud", VitalsOrigin, new Vector2(VitalsWidth, VitalsHeight),
            new Color(.037f, .044f, .055f, .33f), Colors.Transparent);
        var plate = (StyleBoxFlat)top.GetThemeStylebox("panel");
        plate.SetBorderWidthAll(1);
        plate.SetCornerRadiusAll(5);
        plate.BorderColor = new Color("#9b7f5985");
        plate.ShadowColor = new Color("#070a1080");
        plate.ShadowSize = 4;
        top.TextureFilter = TextureFilterEnum.Nearest;
        _vitals = top;
        _root.AddChild(top);

        var mat = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
        mat.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#19182056"), new Color("#705a452b")));
        top.AddChild(mat);

        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 10);
        margin.AddThemeConstantOverride("margin_top", 7);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        top.AddChild(margin);
        var rows = new VBoxContainer { Name = "Rows", MouseFilter = Control.MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("separation", 2);
        margin.AddChild(rows);

        var heading = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        heading.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#292127dd"), new Color("#ac885b"), 4));
        rows.AddChild(heading);
        var header = new HBoxContainer { Name = "Header", MouseFilter = Control.MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", 6);
        heading.AddChild(header);
        _floorLabel = VitalText("FLOOR 00 · ENTRANCE", 13, new Color("#ffdc9c"));
        _floorLabel.CustomMinimumSize = new Vector2(152, 22);
        _floorLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _heroLabel = VitalText("Wanderer · Lv 1", 10, new Color("#e1c8a5"));
        _heroLabel.Name = "HeroLevel";
        _heroLabel.CustomMinimumSize = new Vector2(116, 22);
        _heroLabel.HorizontalAlignment = HorizontalAlignment.Right;
        header.AddChild(_floorLabel);
        header.AddChild(_heroLabel);

        _objectiveLabel = VitalText("Reach the first stair.", 11, new Color("#d8d5c9"));
        _objectiveLabel.Name = "Objective";
        _objectiveLabel.CustomMinimumSize = new Vector2(0, 17);
        rows.AddChild(_objectiveLabel);
        var divider = new ColorRect { Color = new Color("#a68a5c72"), CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = Control.MouseFilterEnum.Ignore };
        rows.AddChild(divider);
        rows.AddChild(BuildVitalRow("HealthRow", "Hp", "HP", new Color("#f2a9ad"), new Color("#be4e5d"),
            out _hpBar, out _hpValue));
        rows.AddChild(BuildVitalRow("StaminaRow", "Stamina", "AP", new Color("#efd097"), new Color("#c09248"),
            out _staminaBar, out _staminaValue));
        rows.AddChild(BuildManaRow());
        AddExperienceRow(rows);
    }

    private Label VitalText(string text, int size, Color ink)
    {
        var label = OutlinedHudText(text, size, ink);
        label.AddThemeConstantOverride("outline_size", 3);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        return label;
    }

    private Control BuildVitalRow(string rowName, string nodePrefix, string abbreviation, Color ink, Color fill,
        out ProgressBar bar, out Label value)
    {
        var row = new HBoxContainer { Name = rowName, CustomMinimumSize = new Vector2(0, 20),
            MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        string[] glyph = abbreviation switch
        {
            "HP" => [".##.##.", "#######", "#######", ".#####.", "..###..", "...#...", "......."],
            "AP" => ["...###.", "..###..", ".###...", "#####..", "..###..", "..##...", ".#....."],
            "FP" => ["...#...", "...#...", "..###..", ".#####.", ".#####.", "..###..", "......."],
            _ => ["...#...", "..###..", "#######", ".#####.", "..###..", ".##.##.", "......."],
        };
        row.AddChild(new TextureRect
        {
            Texture = MakePixelGlyph(glyph, ink), CustomMinimumSize = new Vector2(12, 12),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var title = VitalText(abbreviation, 11, ink);
        title.Name = nodePrefix + "Label";
        title.CustomMinimumSize = new Vector2(73, 0);
        row.AddChild(title);

        bar = Progress(abbreviation, fill);
        bar.Name = nodePrefix + "Bar";
        bar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        bar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        bar.MouseFilter = Control.MouseFilterEnum.Ignore;
        StyleVitalMeter(bar, fill);
        row.AddChild(bar);
        value = VitalText("", 11, ink.Lerp(new Color("#fff7e6"), .59f));
        value.Name = nodePrefix + "Value";
        value.CustomMinimumSize = new Vector2(65, 0);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(value);
        return row;
    }

    private static string FormatVitalMeter(float current, float maximum)
    {
        if (current < 9999.5f && maximum < 9999.5f) return $"{current:0} / {maximum:0}";
        return $"{ShortNumber(current)}/{ShortNumber(maximum)}";

        static string ShortNumber(float value)
        {
            (float scale, string suffix) = value switch
            {
                >= 999_500_000_000f => (1_000_000_000_000f, "T"),
                >= 999_500_000f => (1_000_000_000f, "B"),
                >= 999_500f => (1_000_000f, "M"),
                >= 1_000f => (1_000f, "K"),
                _ => (1f, ""),
            };
            float scaled = value / scale;
            return scaled.ToString(scaled >= 100 || scale == 1 ? "0" : "0.#",
                System.Globalization.CultureInfo.InvariantCulture) + suffix;
        }
    }

    private static void StyleVitalMeter(ProgressBar bar, Color fill)
    {
        bar.AddThemeStyleboxOverride("background", PixelUi.Frame(new Color("#171820"), new Color("#6b5b51")));
        // Preserve the individual highlights and lower bevel when the meter changes width.
        using var image = Image.CreateEmpty(7, 12, false, Image.Format.Rgba8);
        image.Fill(fill.Darkened(.53f));
        for (int y = 1; y < 11; y++)
        {
            Color tint = y switch
            {
                1 => fill.Lightened(.56f),
                2 => fill.Lightened(.36f),
                3 or 4 => fill.Lightened(.16f),
                9 => fill.Darkened(.15f),
                10 => fill.Darkened(.28f),
                _ => fill,
            };
            image.FillRect(new Rect2I(1, y, 5, 1), tint);
            image.SetPixel(5, y, tint.Darkened(.12f));
        }
        var style = new StyleBoxTexture { Texture = ImageTexture.CreateFromImage(image) };
        style.SetTextureMargin(Side.Left, 2);
        style.SetTextureMargin(Side.Right, 2);
        style.SetTextureMargin(Side.Top, 6);
        style.SetTextureMargin(Side.Bottom, 6);
        foreach (var side in new[] { Side.Left, Side.Top, Side.Right, Side.Bottom }) style.SetContentMargin(side, 0);
        bar.AddThemeStyleboxOverride("fill", style);
    }

    private ProgressBar _xpBar = null!;
    private Label _xpValue = null!;
    private Button _attributeNotice = null!, _campRoutes = null!;
    private PanelContainer _targetPanel = null!;
    private Label _targetTitle = null!, _targetAffix = null!;
    private ProgressBar _targetHealth = null!;
    private HealthComponent? _latestTarget;
    private Node2D? _latestTargetActor;
    private string _latestTargetName = "", _latestTargetAffix = "";
    private float _latestMaxHealth, _latestHealth;
    private double _targetUntil;
    private int _lastNotifiedPoints;
    private Texture2D? _closeGlyph;

    private void AddExperienceRow(VBoxContainer rows)
    {
        rows.AddChild(BuildVitalRow("ExperienceRow", "Xp", "EXP", new Color("#dec6f0"), new Color("#987ab7"),
            out _xpBar, out _xpValue));
    }

    private void BuildCombatHud()
    {
        _targetPanel = Panel("TargetHud", new Vector2(-106, 15), new Vector2(252, 0),
            new Color("#141017ce"), new Color("#885c4c"));
        _targetPanel.AnchorLeft = _targetPanel.AnchorRight = .5f;
        _targetPanel.Hide();
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 9);
        margin.AddThemeConstantOverride("margin_right", 9);
        margin.AddThemeConstantOverride("margin_top", 4);
        margin.AddThemeConstantOverride("margin_bottom", 5);
        var stack = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _targetTitle = OutlinedHudText("", 13, new Color("#ffe4ce"), true);
        _targetTitle.Name = "TargetName";
        _targetHealth = Progress("HP", new Color("#bd4e54"));
        _targetHealth.Name = "TargetHealth";
        StyleVitalMeter(_targetHealth, new Color("#bd4e54"));
        _targetHealth.MouseFilter = Control.MouseFilterEnum.Ignore;
        _targetAffix = OutlinedHudText("", 9, new Color("#ecc283"), true);
        stack.AddChild(_targetTitle);
        stack.AddChild(_targetHealth);
        stack.AddChild(_targetAffix);
        margin.AddChild(stack);
        _targetPanel.AddChild(margin);
        _root.AddChild(_targetPanel);

        _attributeNotice = BuildHudButton("AttributeNotice", -167, IconArt.Lookup("strength"), () =>
        {
            if (!GetTree().Paused && !_deathHandled) ShowInventory(false);
        });
        _attributeNotice.CustomMinimumSize = new Vector2(56, 34);
        _attributeNotice.IconAlignment = HorizontalAlignment.Left;
        _attributeNotice.Alignment = HorizontalAlignment.Right;
        _attributeNotice.AddThemeFontSizeOverride("font_size", 11);
        _attributeNotice.Hide();
        var rune = MakePixelGlyph([
            "....##....", "...####...", "..######..", ".########.", "....##....",
            "....##....", "....##....", "..######..", "..######..", "..........",
        ], new Color("#cfb995"));
        _campRoutes = BuildHudButton("CampRoutes", -103, rune, ShowCampRoutes);
        _campRoutes.Hide();
    }

    private Button BuildHudButton(string name, float x, Texture2D? icon, Action action)
    {
        var button = new Button
        {
            Name = name, AnchorLeft = 1, AnchorRight = 1,
            Position = new Vector2(x, 14), Size = new Vector2(40, 34),
            Icon = icon, IconAlignment = HorizontalAlignment.Center,
            FocusMode = Control.FocusModeEnum.None, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        StyleButton(button, new Color("#312a21"));
        button.Pressed += action;
        _root.AddChild(button);
        return button;
    }

    private Label OutlinedHudText(string text, int size, Color color, bool center = false)
    {
        var label = Txt(text, size, color, center);
        label.AddThemeConstantOverride("outline_size", 4);
        label.AddThemeColorOverride("font_outline_color", new Color("#171219"));
        return label;
    }

    private static Texture2D MakePixelGlyph(string[] rows, Color color)
    {
        using var image = Image.CreateEmpty(rows[0].Length * 2, rows.Length * 2, false, Image.Format.Rgba8);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] == '#') image.FillRect(new Rect2I(x * 2, y * 2, 2, 2), color);
        return ImageTexture.CreateFromImage(image);
    }

    private Button PixelClose(string name, Action action)
    {
        _closeGlyph ??= MakePixelGlyph([
            "##...##", ".##.##.", "..###..", "...#...", "..###..", ".##.##.", "##...##",
        ], new Color("#f3d8a0"));
        var button = new Button
        {
            Name = name, Icon = _closeGlyph, IconAlignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(32, 28), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.None, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            TooltipText = Bilingual("Close", "關閉"),
        };
        StyleButton(button, new Color("#423237"));
        button.Pressed += action;
        return button;
    }

    private void TrackLastTarget(Node2D actor)
    {
        if (actor is not EnemyCombatant enemy || !GodotObject.IsInstanceValid(actor)) return;
        if (actor.GetNodeOrNull<HealthComponent>("Health") is not { } health) return;
        _latestTarget = health;
        _latestTargetActor = actor;
        _latestTargetName = BilingualEnemyName(actor);
        _latestTargetAffix = TargetEliteLabel(enemy);
        _latestMaxHealth = health.MaxHealth;
        _latestHealth = health.CurrentHealth;
        _targetUntil = Time.GetTicksMsec() + (health.CurrentHealth <= 0 ? 1100UL : 5500UL);
        UpdateTargetBar();
    }

    private void UpdateTargetBar()
    {
        if (_targetPanel is null) return;
        bool visible = Time.GetTicksMsec() < _targetUntil && !_deathHandled;
        _targetPanel.Visible = visible;
        if (!visible) return;
        if (GodotObject.IsInstanceValid(_latestTargetActor) && GodotObject.IsInstanceValid(_latestTarget))
        {
            _latestTargetName = BilingualEnemyName(_latestTargetActor!);
            _latestTargetAffix = TargetEliteLabel((EnemyCombatant)_latestTargetActor!);
            _latestMaxHealth = _latestTarget!.MaxHealth;
            _latestHealth = _latestTarget.CurrentHealth;
        }
        _targetTitle.Text = _latestTargetName;
        _targetHealth.MaxValue = _latestMaxHealth;
        _targetHealth.Value = _latestHealth;
        _targetAffix.Text = Bilingual($"Elite · {_latestTargetAffix}", $"精銳・{_latestTargetAffix}");
        _targetAffix.Visible = _latestTargetAffix.Length != 0;
    }

    private string TargetEliteLabel(EnemyCombatant enemy)
    {
        string affix = EliteTitleForHud(enemy.Name.ToString());
        string technique = EliteArcheryName(enemy.EliteArcheryPattern);
        return technique.Length == 0 ? affix : Bilingual($"{affix} · {technique}", $"{affix}・{technique}");
    }

    private string BilingualEnemyName(Node2D actor)
    {
        string name = (actor.GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator")?.AssetId, actor is AbyssalGuardian) switch
        {
            (_, true) => Bilingual("Abyssal Guardian", "深淵守衛者"),
            ("giant_rat", _) => Bilingual("Giant Rat", "巨鼠"),
            ("goblin_archer", _) => Bilingual("Goblin Archer", "哥布林弓手"),
            ("goblin_captain", _) => Bilingual("Goblin Captain", "哥布林隊長"),
            ("cave_spider", _) => Bilingual("Cave Spider", "洞穴蜘蛛"),
            ("cave_bat", _) => Bilingual("Cave Bat", "洞穴蝙蝠"),
            ("elder_bat", _) => Bilingual("Elder Bat", "精英巨蝠"),
            ("mimic", _) => Bilingual("Mimic", "擬態寶箱"),
            ("amber_slime", _) => Bilingual("Amber Slime", "琥珀史萊姆"),
            ("stone_gargoyle", _) => Bilingual("Stone Gargoyle", "石像鬼"),
            ("basilisk", _) => Bilingual("Basilisk", "石化蜥蜴"),
            ("cave_troll", _) => Bilingual("Cave Troll", "洞穴巨魔"),
            ("will_o_wisp", _) => Bilingual("Will-o'-the-wisp", "引魂鬼火"),
            ("harpy", _) => Bilingual("Harpy", "鷹身女妖"),
            ("giant_burrower", _) => Bilingual("Giant Burrower", "穴居巨蟲"),
            ("skeleton_archer", _) => Bilingual("Skeleton Archer", "骷髏弓手"),
            ("skeleton_warrior", _) => Bilingual("Skeleton Warrior", "骷髏戰士"),
            ("tomb_guardian", _) => Bilingual("Tomb Guardian", "墓穴守衛"),
            _ when actor.HasMeta("encounter_name") => T(actor.GetMeta("encounter_name").AsString()),
            _ => Bilingual("Dungeon Creature", "地城魔物"),
        };
        return MonsterDisplayName(actor, name);
    }

    private void RefreshCombatHud(WorldCharacter hero)
    {
        _xpBar.MaxValue = hero.XpNext;
        _xpBar.Value = hero.Xp;
        _xpValue.Text = FormatVitalMeter(hero.Xp, hero.XpNext);
        _attributeNotice.Visible = hero.Alive && hero.AttributePoints > 0;
        if (_lastNotifiedPoints != hero.AttributePoints || _attributeNotice.TooltipText.Length == 0)
        {
            _lastNotifiedPoints = hero.AttributePoints;
            _attributeNotice.Text = hero.AttributePoints.ToString();
        }
        _attributeNotice.TooltipText = Bilingual($"Spend {hero.AttributePoints} attribute points (I)", $"分配 {hero.AttributePoints} 點屬性（I）");
        _campRoutes.Visible = hero.Alive && _floor == 0 && !_visitingCamp;
        _campRoutes.TooltipText = Bilingual("Dungeon travel and reset", "地城傳送與重置");
        UpdateTargetBar();
    }

    private void ShowCampRoutes()
    {
        if (_floor != 0 || _visitingCamp || GetTree().Paused) return;
        _overlayTitle.Text = Bilingual("DUNGEON WAYSTONE", "地城傳送石");
        _overlayBody.Text = Bilingual("Choose a destination.", "選擇傳送樓層。");
        _overlayBody.Visible = true;
        _overlayList.Visible = true;
        ClearOverlayList();
        for (int floor = 1; floor <= MaxFloor; floor++)
        {
            int destination = floor;
            AddOverlayButton(Bilingual($"Floor {floor} · {FloorTheme.For(floor).Name}", $"第 {floor} 層・{T(FloorTheme.For(floor).Name)}"),
                () => TravelToFloor(destination, campShortcut: true));
        }
        AddOverlayButton(Bilingual("Reset all dungeon floors…", "重置所有地城樓層…"), ConfirmDungeonReset);
        _overlayAction.Text = T("CANCEL");
        _overlay.Visible = true;
        GetTree().Paused = true;
    }

    private void ConfirmDungeonReset()
    {
        _overlayTitle.Text = Bilingual("RESET ALL FLOORS?", "重置所有樓層？");
        _overlayBody.Text = Bilingual(
            "Floors 1–5 get new layouts, monsters, chests and exploration goals. Your character and collected items stay with you.",
            "第 1–5 層會重新生成地圖、魔物、寶箱與探索目標。人物與已取得的物品會保留。");
        ClearOverlayList();
        AddOverlayButton(Bilingual("Reset floors 1–5", "重置第 1–5 層"), ResetDungeonFromCamp);
    }

    private void ResetDungeonFromCamp()
    {
        if (_floor != 0 || _activeCharacter is not { Alive: true } || _visitingCamp) return;
        ForgetDungeonMonsters();
        for (int floor = 1; floor <= MaxFloor; floor++)
        {
            if (!_floorProgress.TryGetValue(floor, out var progress))
                _floorProgress[floor] = progress = new FloorProgress();
            progress.BossDefeated = false;
            ResetFloorInstance(floor, progress);
        }
        _completionRecorded = false;
        HideOverlay();
        RequestSnapshot();
        ShowMessage(Bilingual("All dungeon floors will generate anew on entry.", "所有地城樓層將在進入時重新生成。"));
    }
}
