using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private ConfigFile _preferences = new();
    private Control _settingsOverlay = null!;
    private VBoxContainer _settingsContent = null!;
    private Button _settingsButton = null!;
    private Button _settingsTab = null!;
    private Button _keyBindingsTab = null!;
    private Button _catalogTab = null!;
    private Label _settingsTitle = null!;
    private bool _settingsPausedBefore;
    private enum SettingsPage { Preferences, KeyBindings, Catalog }
    private SettingsPage _settingsPage;
    private int _catalogCategory;
    private string _catalogQuery = "";
    private float _masterVolume = 1f;
    private bool _fullScreen;
    private string _heroAppearanceStyle = HeroAppearanceStyle.Original;
    private VBoxContainer _catalogEntries = null!;

    private string Bilingual(string english, string chinese) => _traditionalChinese ? chinese : english;

    private void LoadSettings()
    {
        _preferences.Load("user://settings.cfg");
        GameBindings.Load(_preferences);
        _traditionalChinese = _preferences.GetValue("game", "language", "zh-TW").AsString() == "zh-TW";
        _masterVolume = Mathf.Clamp(_preferences.GetValue("audio", "master_volume", 1f).AsSingle(), 0, 1);
        _fullScreen = !OS.HasEnvironment("ABYSSAL_WINDOWED") &&
            _preferences.GetValue("video", "fullscreen", false).AsBool();
        _cameraZoomScale = Mathf.Clamp(_preferences.GetValue("video", "camera_zoom", 1f).AsSingle(),
            MinimumCameraZoomScale, MaximumCameraZoomScale);
        _runMode = _preferences.GetValue("game", "run_mode", false).AsBool();
        string storedHeroStyle = _preferences.GetValue("game", "hero_style", HeroAppearanceStyle.Original).AsString();
        _heroAppearanceStyle = HeroAppearanceStyle.Normalize(storedHeroStyle);
        if (storedHeroStyle != _heroAppearanceStyle)
        {
            _preferences.SetValue("game", "hero_style", _heroAppearanceStyle);
            SaveSettings();
        }
        ApplyMasterVolume();
        if (_fullScreen && DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
    }

    private void ApplyMasterVolume()
    {
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Mathf.Max(.0001f, _masterVolume)));
        AudioServer.SetBusMute(0, _masterVolume == 0);
    }

    private void SaveSettings() => _preferences.Save("user://settings.cfg");

    private void BuildSettings()
    {
        _settingsButton = new Button
        {
            Name = "SettingsGear", ZIndex = 2, Size = new Vector2(38, 34), Position = new Vector2(-56, 14),
            AnchorLeft = 1, AnchorRight = 1, Icon = MakeGearIcon(),
            IconAlignment = HorizontalAlignment.Center, FocusMode = Control.FocusModeEnum.None,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        StyleButton(_settingsButton, new Color("#292920"));
        _root.AddChild(_settingsButton);
        _settingsButton.Pressed += OpenSettings;

        _settingsOverlay = new ColorRect
        {
            Name = "SettingsOverlay", ZIndex = 3, Color = new Color("#080b10cb"), AnchorRight = 1, AnchorBottom = 1,
            MouseFilter = Control.MouseFilterEnum.Stop, Visible = false,
        };
        _root.AddChild(_settingsOverlay);
        var card = new Panel
        {
            AnchorLeft = .5f, AnchorRight = .5f, AnchorTop = .5f, AnchorBottom = .5f,
            OffsetLeft = -356, OffsetRight = 356, OffsetTop = -245, OffsetBottom = 245,
        };
        card.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#182125"), new Color("#b79960")));
        _settingsOverlay.AddChild(card);
        var layout = new VBoxContainer
        {
            AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 24, OffsetRight = -24, OffsetTop = 18, OffsetBottom = -20,
        };
        layout.AddThemeConstantOverride("separation", 9);
        card.AddChild(layout);
        var header = new HBoxContainer();
        layout.AddChild(header);
        _settingsTitle = Txt("", 20, new Color("#f0d69c"));
        _settingsTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(_settingsTitle);
        var close = PixelClose("CloseSettings", CloseSettings);
        close.CustomMinimumSize = new Vector2(36, 30);
        header.AddChild(close);
        var tabs = new HBoxContainer();
        layout.AddChild(tabs);
        _settingsTab = SettingsControl("PreferencesTab", "", () => SelectSettingsPage(SettingsPage.Preferences));
        _keyBindingsTab = SettingsControl("KeyBindingsTab", "", () => SelectSettingsPage(SettingsPage.KeyBindings));
        _catalogTab = SettingsControl("CatalogTab", "", () => SelectSettingsPage(SettingsPage.Catalog));
        foreach (var tab in new[] { _settingsTab, _keyBindingsTab, _catalogTab })
        {
            tab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            tabs.AddChild(tab);
        }
        _settingsContent = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _settingsContent.AddThemeConstantOverride("separation", 9);
        layout.AddChild(_settingsContent);
        RefreshSettings();
    }

    private void OpenSettings()
    {
        if (_settingsOverlay.Visible) return;
        if (GetViewport().GuiIsDragging()) GetViewport().GuiCancelDrag();
        _settingsPausedBefore = GetTree().Paused;
        _combat?.SuppressAttackUntilRelease();
        GetTree().Paused = true;
        _settingsOverlay.Show();
        RefreshSettings();
    }

    private void CloseSettings()
    {
        EndBindingCapture();
        _settingsOverlay.Hide();
        SaveSettings();
        _settingsButton.ReleaseFocus();
        GetTree().Paused = _settingsPausedBefore;
    }

    private void SelectSettingsPage(SettingsPage page)
    {
        _settingsPage = page;
        RefreshSettings();
    }

    private void RefreshSettings()
    {
        EndBindingCapture();
        _settingsButton.TooltipText = Bilingual("Settings", "設定");
        _settingsTitle.Text = Bilingual("Settings", "設定");
        _settingsTab.Text = Bilingual("Preferences", "遊戲設定");
        _keyBindingsTab.Text = Bilingual("Controls", "按鍵設定");
        _catalogTab.Text = Bilingual("Developer Database", "開發資料庫");
        StyleSettingsTab(_settingsTab, SettingsPage.Preferences);
        StyleSettingsTab(_keyBindingsTab, SettingsPage.KeyBindings);
        StyleSettingsTab(_catalogTab, SettingsPage.Catalog);
        RemoveUiChildren(_settingsContent);
        switch (_settingsPage)
        {
            case SettingsPage.KeyBindings: BuildKeyBindings(); break;
            case SettingsPage.Catalog: BuildDeveloperCatalog(); break;
            default: BuildPreferences(); break;
        }
    }

    private void StyleSettingsTab(Button tab, SettingsPage page) =>
        StyleButton(tab, new Color(_settingsPage == page ? "#655035" : "#302a21"));

    private Button SettingsControl(string name, string title, Action pressed)
    {
        var button = new Button { Name = name, Text = title, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34) };
        StyleButton(button, new Color("#342c22"));
        button.Pressed += pressed;
        return button;
    }

    private void BuildPreferences()
    {
        var scroll = new ScrollContainer
        {
            Name = "SettingsScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 9);
        scroll.AddChild(rows);
        _settingsContent.AddChild(scroll);

        if (_workshopFight is null)
        {
            var lpc = SettingsControl("EnterLpcTrials", WorkshopLpcTitle(),
                () => Callable.From(OpenWorkshopLpcTrials).CallDeferred());
            rows.AddChild(SettingRow(Bilingual("Playable character library", "可操控角色素材"), lpc));
        }

        var language = SettingsControl("LanguageToggle", Bilingual("English", "繁體中文"), ToggleLanguage);
        rows.AddChild(SettingRow(Bilingual("Game language", "遊戲語言"), language));

        var mute = SettingsControl("SoundToggle", Bilingual(_audio.Muted ? "Enable sounds" : "Mute sounds", _audio.Muted ? "開啟音效" : "關閉音效"), () =>
        {
            _audio.ToggleMute();
            RefreshSettings();
        });
        rows.AddChild(SettingRow(Bilingual("Sound effects and ambience", "音效與環境聲"), mute));

        var cameraZoom = new HSlider
        {
            Name = "CameraZoom",
            MinValue = MinimumCameraZoomScale * 100,
            MaxValue = MaximumCameraZoomScale * 100,
            Step = 5,
            Value = _cameraZoomScale * 100,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0, 32),
        };
        var zoomRail = new StyleBoxFlat { BgColor = new Color("#282319"), BorderColor = new Color("#71572f"), BorderWidthBottom = 1, BorderWidthTop = 1, ContentMarginTop = 3, ContentMarginBottom = 3 };
        cameraZoom.AddThemeStyleboxOverride("slider", zoomRail);
        cameraZoom.AddThemeStyleboxOverride("grabber_area", new StyleBoxFlat { BgColor = new Color("#c19b59"), ContentMarginTop = 3, ContentMarginBottom = 3 });
        cameraZoom.AddThemeStyleboxOverride("grabber_area_highlight", new StyleBoxFlat { BgColor = new Color("#e0c27c"), ContentMarginTop = 3, ContentMarginBottom = 3 });
        var zoomThumb = new[] { ".###.", "#####", "##.##", "#####", ".###." };
        cameraZoom.AddThemeIconOverride("grabber", MakePixelGlyph(zoomThumb, new Color("#d4b57c")));
        cameraZoom.AddThemeIconOverride("grabber_highlight", MakePixelGlyph(zoomThumb, new Color("#ffe6a3")));
        var cameraZoomValue = Txt($"{cameraZoom.Value:0}%", 12, new Color("#e0cb9c"));
        cameraZoomValue.CustomMinimumSize = new Vector2(42, 0);
        var cameraZoomControls = new HBoxContainer { CustomMinimumSize = new Vector2(260, 32) };
        cameraZoomControls.AddChild(cameraZoom);
        cameraZoomControls.AddChild(cameraZoomValue);
        cameraZoom.ValueChanged += amount =>
        {
            cameraZoomValue.Text = $"{amount:0}%";
            SetCameraZoomScale((float)amount / 100f);
        };
        rows.AddChild(SettingRow(Bilingual("Camera zoom", "鏡頭縮放"), cameraZoomControls));

        var heroStyle = new OptionButton
        {
            Name = "HeroAppearanceStyle", FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(210, 32), TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        var styleIds = new[] { HeroAppearanceStyle.Original, HeroAppearanceStyle.Ranger, HeroAppearanceStyle.Knight };
        var styleNames = _traditionalChinese
            ? new[] { "原版旅人", "林境遊俠", "餘燼騎士" }
            : new[] { "Original", "Frontier Ranger", "Ember Knight" };
        for (int i = 0; i < styleIds.Length; i++)
        {
            heroStyle.AddItem(styleNames[i]);
            heroStyle.SetItemMetadata(i, styleIds[i]);
            if (styleIds[i] == _heroAppearanceStyle) heroStyle.Select(i);
        }
        StyleButton(heroStyle, new Color("#342c22"));
        var heroPortrait = new TextureRect
        {
            Name = "HeroAppearancePortrait", CustomMinimumSize = new Vector2(42, 42),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        heroPortrait.Texture = GD.Load<Texture2D>(HeroAppearanceStyle.TexturePath(_heroAppearanceStyle, "portrait.png"));
        var heroStyleControls = new HBoxContainer { CustomMinimumSize = new Vector2(260, 42), Alignment = BoxContainer.AlignmentMode.End };
        heroStyleControls.AddChild(heroStyle);
        heroStyleControls.AddChild(heroPortrait);
        heroStyle.ItemSelected += index =>
        {
            string id = HeroAppearanceStyle.Normalize(heroStyle.GetItemMetadata((int)index).AsString());
            heroPortrait.Texture = GD.Load<Texture2D>(HeroAppearanceStyle.TexturePath(id, "portrait.png"));
            _heroAppearanceStyle = id;
            _preferences.SetValue("game", "hero_style", id);
            SaveSettings();
            if (_playerCreatureAnimator is { } hero && GodotObject.IsInstanceValid(hero))
                hero.SetAppearanceStyle(id);
            if (InWorkshop) ApplyWorkshopLpcSelection();
            RefreshHeroPortrait();
        };
        rows.AddChild(SettingRow(Bilingual("Character appearance", "人物外觀"), heroStyleControls));

        rows.AddChild(SettingRow(Bilingual("Master volume", "主音量"),
            BuildAudioSlider("MasterVolume", "master_volume", _masterVolume, amount =>
            {
                _masterVolume = amount;
                ApplyMasterVolume();
            })));
        rows.AddChild(SettingRow(Bilingual("Background music volume", "背景音樂音量"),
            BuildAudioSlider("MusicVolume", "music_volume", _score.MusicVolume, _score.SetVolume)));

        var display = SettingsControl("DisplayMode", Bilingual(_fullScreen ? "Use windowed mode" : "Use fullscreen", _fullScreen ? "切換成視窗" : "切換成全螢幕"), () =>
        {
            _fullScreen = !_fullScreen;
            if (DisplayServer.GetName() != "headless")
                DisplayServer.WindowSetMode(_fullScreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
            _preferences.SetValue("video", "fullscreen", _fullScreen);
            SaveSettings();
            RefreshSettings();
        });
        rows.AddChild(SettingRow(Bilingual("Display mode", "顯示模式"), display));
        var armory = SettingsControl("EnterArmory", InWorkshop
            ? Bilingual("Open armory", "開啟測試武器庫")
            : Bilingual("Travel to armory", "前往測試武器庫"), () => Callable.From(TravelToWorkshopArmory).CallDeferred());
        rows.AddChild(SettingRow(Bilingual("Free equipment trials", "自由試穿與試武器"), armory));
        if (!InWorkshop)
        {
            var workshop = SettingsControl("EnterWorkshop", Bilingual("Travel to test workshop", "傳送到測試工坊"),
                () => Callable.From(EnterWorkshop).CallDeferred());
            rows.AddChild(SettingRow(Bilingual("Enemies, props and NPCs", "敵人、互動物件與職業角色"), workshop));
        }
        else
        {
            var town = SettingsControl("OpenTownLaboratory", Bilingual("Open Procedural Town Laboratory", "開啟程序化城鎮實驗室"),
                OpenWorkshopTownLaboratory);
            rows.AddChild(SettingRow(Bilingual("Town planning", "城鎮規劃"), town));
            var leave = SettingsControl("LeaveWorkshop", Bilingual("Return to campaign", "返回原本的位置"), LeaveWorkshopFromLab);
            rows.AddChild(SettingRow(Bilingual("Test workshop", "測試工坊"), leave));
            if (_workshopFight is { } fight)
            {
                var retry = SettingsControl("RetryWorkshopFight", Bilingual("Restart fight", "重新挑戰"),
                    () => { CloseSettings(); EnterWorkshopFight(fight); });
                rows.AddChild(SettingRow(Bilingual("Current opponent", "目前的敵人"), retry));
            }
            else
            {
                var reset = SettingsControl("ResetWorkshop", Bilingual("Reset exhibits", "重置所有展品"), ResetWorkshopFromSettings);
                rows.AddChild(SettingRow(Bilingual("Interactive displays", "互動展區"), reset));
            }
        }
    }

    private Control SettingRow(string title, Control control)
    {
        var row = new HBoxContainer();
        var label = Txt(title, 13, new Color("#e6d8bb"));
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        control.CustomMinimumSize = new Vector2(260, 34);
        row.AddChild(label);
        row.AddChild(control);
        return row;
    }

    private Control BuildAudioSlider(string name, string preference, float initial, Action<float> apply)
    {
        var slider = new HSlider
        {
            Name = name, MinValue = 0, MaxValue = 100, Step = 1, Value = Mathf.Round(initial * 100),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None,
        };
        slider.AddThemeStyleboxOverride("slider", new StyleBoxFlat
        {
            BgColor = new Color("#282319"), BorderColor = new Color("#71572f"),
            BorderWidthBottom = 1, BorderWidthTop = 1, ContentMarginTop = 3, ContentMarginBottom = 3,
        });
        slider.AddThemeStyleboxOverride("grabber_area", new StyleBoxFlat
            { BgColor = new Color("#c19b59"), ContentMarginTop = 3, ContentMarginBottom = 3 });
        slider.AddThemeStyleboxOverride("grabber_area_highlight", new StyleBoxFlat
            { BgColor = new Color("#e0c27c"), ContentMarginTop = 3, ContentMarginBottom = 3 });
        string[] thumb = [".###.", "#####", "##.##", "#####", ".###."];
        slider.AddThemeIconOverride("grabber", MakePixelGlyph(thumb, new Color("#d4b57c")));
        slider.AddThemeIconOverride("grabber_highlight", MakePixelGlyph(thumb, new Color("#ffe6a3")));
        var value = Txt($"{slider.Value:0}%", 12, new Color("#e0cb9c"));
        value.CustomMinimumSize = new Vector2(42, 0);
        var controls = new HBoxContainer { CustomMinimumSize = new Vector2(260, 32) };
        controls.AddChild(slider);
        controls.AddChild(value);
        bool dragging = false;
        slider.DragStarted += () => dragging = true;
        slider.ValueChanged += amount =>
        {
            float scale = (float)amount / 100;
            value.Text = $"{amount:0}%";
            _preferences.SetValue("audio", preference, scale);
            apply(scale);
            if (!dragging) SaveSettings();
        };
        slider.DragEnded += changed =>
        {
            dragging = false;
            if (changed) SaveSettings();
        };
        return controls;
    }

    private static void RemoveUiChildren(Control parent)
    {
        foreach (var child in parent.GetChildren()) { parent.RemoveChild(child); child.QueueFree(); }
    }

    private static Texture2D MakeGearIcon()
    {
        string[] mask =
        [
            "......###......", "......#o#......", "..##..#o#..##..", "..#o###o###o#..",
            "...#ooooooo#...", "...#oo###oo#...", "####o#...#o####", "#oooo#...#oooo#",
            "####o#...#o####", "...#oo###oo#...", "...#ooooooo#...", "..#o###o###o#..",
            "..##..#o#..##..", "......#o#......", "......###......",
        ];
        var gear = Image.CreateEmpty(15, 15, false, Image.Format.Rgba8);
        for (int y = 0; y < mask.Length; y++)
            for (int x = 0; x < mask[y].Length; x++)
                if (mask[y][x] != '.')
                    gear.SetPixel(x, y, mask[y][x] == 'o' ? new Color("#d9bd7c") : new Color(y < 7 ? "#f4dca2" : "#80633e"));
        gear.Resize(24, 24, Image.Interpolation.Nearest);
        return ImageTexture.CreateFromImage(gear);
    }
}
