using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using Godot;
using System;

namespace AbyssalLegacy;

public partial class Main
{
    private ProgressBar _xpBar = null!;
    private Label _xpName = null!, _xpValue = null!;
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
        var row = new HBoxContainer { Name = "ExperienceRow", MouseFilter = Control.MouseFilterEnum.Ignore };
        _xpName = OutlinedHudText("", 10, new Color("#dac0f1"));
        _xpName.CustomMinimumSize = new Vector2(64, 15);
        _xpBar = Progress("XP", new Color("#b091cf"));
        _xpBar.Name = "XpBar";
        _xpBar.CustomMinimumSize = new Vector2(0, 8);
        _xpBar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _xpBar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _xpValue = OutlinedHudText("", 9, new Color("#eee6f1"));
        _xpValue.Name = "XpValue";
        _xpValue.CustomMinimumSize = new Vector2(64, 15);
        _xpValue.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(_xpName);
        row.AddChild(_xpBar);
        row.AddChild(_xpValue);
        rows.AddChild(row);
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
        _targetHealth.CustomMinimumSize = new Vector2(0, 8);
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
        if (actor is not EnemyCombatant || !GodotObject.IsInstanceValid(actor)) return;
        if (actor.GetNodeOrNull<HealthComponent>("Health") is not { } health) return;
        _latestTarget = health;
        _latestTargetActor = actor;
        _latestTargetName = BilingualEnemyName(actor);
        _latestTargetAffix = EliteTitleForHud(actor.Name.ToString());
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
            _latestTargetAffix = EliteTitleForHud(_latestTargetActor!.Name.ToString());
            _latestMaxHealth = _latestTarget!.MaxHealth;
            _latestHealth = _latestTarget.CurrentHealth;
        }
        _targetTitle.Text = _latestTargetName;
        _targetHealth.MaxValue = _latestMaxHealth;
        _targetHealth.Value = _latestHealth;
        _targetAffix.Text = Bilingual($"Elite · {_latestTargetAffix}", $"精銳・{_latestTargetAffix}");
        _targetAffix.Visible = _latestTargetAffix.Length != 0;
    }

    private string BilingualEnemyName(Node2D actor) =>
        (actor.GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator")?.AssetId, actor is AbyssalGuardian) switch
        {
            (_, true) => Bilingual("Abyssal Guardian", "深淵守衛者"),
            ("giant_rat", _) => Bilingual("Giant Rat", "巨鼠"),
            ("goblin_archer", _) => Bilingual("Goblin Archer", "哥布林弓手"),
            ("goblin_captain", _) => Bilingual("Goblin Captain", "哥布林隊長"),
            ("cave_spider", _) => Bilingual("Cave Spider", "洞穴蜘蛛"),
            ("skeleton_archer", _) => Bilingual("Skeleton Archer", "骷髏弓手"),
            ("skeleton_warrior", _) => Bilingual("Skeleton Warrior", "骷髏戰士"),
            ("tomb_guardian", _) => Bilingual("Tomb Guardian", "墓穴守衛"),
            _ when actor.HasMeta("encounter_name") => T(actor.GetMeta("encounter_name").AsString()),
            _ => Bilingual("Dungeon Creature", "地城魔物"),
        };

    private void RefreshCombatHud(WorldCharacter hero)
    {
        _xpName.Text = Bilingual("XP", "經驗");
        _xpBar.MaxValue = hero.XpNext;
        _xpBar.Value = hero.Xp;
        _xpValue.Text = $"{hero.Xp} / {hero.XpNext}";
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
