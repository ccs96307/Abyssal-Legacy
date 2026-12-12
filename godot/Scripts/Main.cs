using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Art;
using AbyssalLegacy.Application;
using AbyssalLegacy.Combat;
using AbyssalLegacy.Persistence;

namespace AbyssalLegacy;

/// <summary>Composition root for character creation, exploration, combat encounters, legacy hooks and HUD.</summary>
public partial class Main : Node2D
{
    private const string GuardianSheet = "res://Assets/Art/Creatures/abyss_guardian_sheet.png";
    private const string PotionIcon = "res://Assets/Art/Icons/potion.png";
    private const string RelicIcon = "res://Assets/Art/Icons/relic.png";
    private const string GraveIcon = "res://Assets/Art/Icons/grave.png";
    private const string PortalIcon = "res://Assets/Art/Icons/portal.png";
    private const int MaxFloor = 5;
    private static Texture2D? _eastTrailArrowTexture;

    [Export] public int WorldSeed { get; set; }
    [Export(PropertyHint.Range, "0,5,1")] public int StartFloor { get; set; } = 0;

    /// <summary>Raised by gameplay events; Persistence owns atomic encoding and storage.</summary>
    public event Action<Godot.Collections.Dictionary>? SnapshotRequested;

    private readonly List<WorldCharacter> _characters = new();
    private readonly List<ChronicleEntry> _chronicle = new();
    private readonly Dictionary<int, FloorProgress> _floorProgress = new();
    private readonly List<GraveRecord> _graves = new();
    private readonly List<MarkerRecord> _persistentMarkers = new();
    private readonly List<BaseRecord> _bases = new();
    private readonly HashSet<string> _activeRaidEnemyIds = new();
    private readonly HashSet<string> _collectedItemIds = new();
    private readonly HashSet<string> _deadEnemyIds = new();
    private Node2D? _worldRoot;
    private DungeonWorld? _dungeon;
    private Node2D? _player;
    private HealthComponent? _playerHealth;
    private PlayerCombatController? _combat;
    private PixelAnimationComponent? _playerAnimator;
    private RpgMakerCharacterAnimator? _playerCreatureAnimator;
    private readonly Dictionary<Node2D, PixelAnimationComponent> _enemyAnimators = new();
    private readonly Dictionary<Node2D, CreatureAnimationComponent> _creatureAnimators = new();
    private AnimatedSprite2D? _bossSprite;
    private WorldCharacter? _activeCharacter;
    private int _floor;
    private int _floorSeed;
    private int _highestFloor = 1;
    private int _potionCount = 3;
    private bool _started;
    private bool _deathHandled;
    private bool _visitingCamp;
    private bool _campMapOpen;
    private bool _completionRecorded;
    private bool _portalNetworkActive;
    private bool _clericRecruited;
    private bool _resurrectionRiteKnown;
    private bool _traditionalChinese = true;
    private string? _selectedPackItem;
    private readonly Dictionary<string, Button> _equipmentButtons = new(StringComparer.Ordinal);
    private bool _raidWarningSent;
    private bool _raidActive;
    private int _raidWaveIndex;
    private float _raidCountdown = -1;
    private float _raidResolutionTimer;
    private HealthComponent? _raidTargetHealth;
    private Node2D? _raidTarget;
    private string _worldId = Guid.NewGuid().ToString("N");
    private WorldMarker? _nearestMarker;
    private bool _refreshPrompt;
    private Godot.Timer _toastTimer = null!;
    private float _autosaveTimer;
    private float _footstepTimer;
    private Image? _ridgeGroundImage;

    private ExpeditionAudio _audio = null!;
    private Theme? _pixelTheme;
    private CanvasLayer _ui = null!;
    private Control _root = null!;
    private Control _titleScreen = null!;
    private Control _overlay = null!;
    private PanelContainer _fpsReadout = null!;
    private Label _fpsLabel = null!;
    private int _displayedFps = -1;
    private PanelContainer _toastPanel = null!;
    private Label _floorLabel = null!;
    private Label _heroLabel = null!;
    private Label _objectiveLabel = null!;
    private Label _promptLabel = null!;
    private PanelContainer _promptPanel = null!;
    private Label _toastLabel = null!;
    private FogMinimap _minimap = null!;
    private Panel _inventoryPanel = null!;
    private Label _inventorySummary = null!;
    private Label _inventorySelection = null!;
    private Label _inventoryCapacityLabel = null!;
    private const int BackpackColumns = 10;
    private const int BackpackBaseRows = 4;
    private const float BackpackCellSize = 42;
    private const float BackpackCellPitch = 44;
    private InventoryDropTarget _inventoryGrid = null!;
    private InventoryWorldDropTarget _inventoryWorldDropTarget = null!;
    private Control _inventoryEquipmentView = null!;
    private Label _equipmentHeading = null!;
    private Control _inventoryBackpackView = null!;
    private Label _inventoryAttributes = null!;
    private Label _attributePointsLabel = null!;
    private readonly Dictionary<string, Label> _attributeValueLabels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Label> _attributePreviewLabels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Button> _attributeSpendButtons = new(StringComparer.Ordinal);
    private Control _attributePanel = null!;
    private Control _paperdoll = null!;
    private Button _inventoryAttributesTab = null!;
    private Button _inventoryBackpackTab = null!;
    private bool _backpackView;
    private VBoxContainer _equipmentList = null!;
    private Label _overlayTitle = null!;
    private Label _overlayBody = null!;
    private VBoxContainer _overlayList = null!;
    private ProgressBar _hpBar = null!;
    private ProgressBar _staminaBar = null!;
    private Label _hpValue = null!;
    private Label _staminaValue = null!;
    private Button _overlayAction = null!;
    private LineEdit _nameInput = null!;
    private Button _titleContinueButton = null!;
    private Control _titleNewWorldGroup = null!;
    private Button _visitCampButton = null!;
    private Control _campSign = null!;

    public int CurrentFloor => _floor;
    private bool _runMode;
    public bool HasStarted => _started;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        var launchArgs = OS.GetCmdlineUserArgs();
        if (launchArgs.Contains("--town-lab"))
        {
            _townLaboratory = GD.Load<PackedScene>("res://Scenes/ProceduralTownLaboratory.tscn")
                .Instantiate<ProceduralTownLaboratory>();
            var layer = new CanvasLayer { Name = "StandaloneTownLab", Layer = 2 };
            AddChild(layer);
            layer.AddChild(_townLaboratory);
            return;
        }
        if (InWorkshop) InheritWorkshopPreferences();
        else LoadSettings();
        if (SwordReferenceCamp.Requested)
        {
            AddChild(GD.Load<PackedScene>("res://Scenes/SwordReferenceCamp.tscn").Instantiate());
            return;
        }
        if (WorldSeed == 0) WorldSeed = Random.Shared.Next(1, int.MaxValue);
        _audio = new ExpeditionAudio { Name = "Sound" };
        AddChild(_audio);
        BuildInterface();
        if (InWorkshop) { StartWorkshop(); return; }
        ShowTitle();
        if (launchArgs.Contains("--lpc-trials"))
        {
            Callable.From(OpenWorkshopLpcTrials).CallDeferred();
            return;
        }
        if (launchArgs.Contains("--camp"))
        {
            StartCampVisit();
            if (launchArgs.Contains("--town-check")) Callable.From(CheckPackagedTown).CallDeferred();
        }
    }

    public override void _Process(double delta)
    {
        if (_fpsReadout is { Visible: true } && _fpsLabel is not null)
        {
            int fps = (int)Engine.GetFramesPerSecond();
            if (fps != _displayedFps)
            {
                _displayedFps = fps;
                _fpsLabel.Text = $"FPS {fps}";
            }
        }
        if (!_started || GetTree().Paused || _player is null) return;
        if (_workshopSession is not null) return;
        if (!InWorkshop)
        {
            bool checkpoint = _saveAfterCrossing;
            if (checkpoint)
            {
                _saveAfterCrossing = false;
                RequestSnapshot();
            }
            TickCampProduction((float)delta);
            TickRaid((float)delta);
            TickOverworld((float)delta);
            if (OnSurface) UpdateSurfaceStreaming((float)delta, checkpoint);
            _autosaveTimer += (float)delta;
            if (_autosaveTimer >= 12f) { _autosaveTimer = 0; RequestSnapshot(); }
        }
        FrameSurfaceLandmarks((float)delta);
        RegenerateMana((float)delta);
        CollectTouchedLoot();
        if (InWorkshop) UpdateWorkshopPrompt();
        else UpdateNearestMarker();
        UpdateHud();
        if (_activeCharacter is not null) { _activeCharacter.Position = _player.GlobalPosition; _activeCharacter.LastFloor = _floor; }
        bool movingForSteps = _combat is not null && !_combat.IsDodging && !_combat.IsAttacking && _combat.GetRealVelocity().LengthSquared() > 900f * ActorUnit * ActorUnit;
        if (movingForSteps)
        {
            bool running = _combat!.IsSprinting;
            _footstepTimer -= (float)delta;
            if (_footstepTimer <= 0f)
            {
                _audio.Footstep(FootstepSurface(), running);
                _footstepTimer = running ? .34f : .52f;
            }
        }
        else _footstepTimer = 0f;
        _playerAnimator?.SetMotion(_combat?.Velocity ?? Vector2.Zero);
        if (_player is not null && _combat is not null) _playerAnimator?.Face(GetGlobalMousePosition() - _player.GlobalPosition);
        // Walking faces the travel direction. A strike locks its own aim when it begins.
        foreach (var pair in _enemyAnimators)
        {
            if (!GodotObject.IsInstanceValid(pair.Key)) { _enemyAnimators.Remove(pair.Key); continue; }
            pair.Value.SetMotion((pair.Key as CharacterBody2D)?.Velocity ?? Vector2.Zero);
        }
        bool closeCombat = false;
        bool gazeThreat = false;
        foreach (var pair in _creatureAnimators)
        {
            if (!GodotObject.IsInstanceValid(pair.Key)) { _creatureAnimators.Remove(pair.Key); continue; }
            if (pair.Key is EnemyCombatant { IsDormantMimic: true }) continue;
            if (pair.Value.AssetId == "stone_gargoyle" && pair.Key is EnemyCombatant gargoyle && pair.Value.Sprite is { } statue)
                statue.Position = Vector2.Up * Mathf.Round(gargoyle.GargoyleFlightHeight);
            if (pair.Value.AssetId == "giant_burrower" && pair.Key is EnemyCombatant burrower && pair.Value.Sprite is { } worm)
                worm.Visible = !burrower.IsBurrowerUnderground;
            pair.Value.SetMotion((pair.Key as CharacterBody2D)?.Velocity ?? Vector2.Zero);
            if (_player is not null)
            {
                var distance = _player.GlobalPosition - pair.Key.GlobalPosition;
                bool aiming = false;
                if (pair.Key is EnemyCombatant foe)
                {
                    aiming = foe.IsTelegraphing || foe.IsGargoyleAirborne || foe.IsBurrowerSequenceActive
                        || foe.State == EnemyCombatant.CombatState.Recovery
                            && (foe.IsBasilisk || foe.AttackPattern is EnemyCombatant.GargoyleDivePattern
                                or EnemyCombatant.TrollClubPattern or EnemyCombatant.TrollMendPattern
                                or EnemyCombatant.WispSiphonPattern or EnemyCombatant.HarpyFeatherPattern
                                or EnemyCombatant.BurrowerPattern)
                        || foe.MimicPhase is EnemyCombatant.MimicCombatPhase.Lunge or EnemyCombatant.MimicCombatPhase.Recovery;
                    gazeThreat |= foe.IsBasilisk && foe.IsTelegraphing && foe.IsInsideBasiliskGaze(_player.GlobalPosition);
                }
                if (!aiming && (pair.Key as CharacterBody2D)?.Velocity.LengthSquared() < 1)
                    pair.Value.Face(distance);
                float reach = pair.Key is AbyssalGuardian ? 104f : 44f;
                closeCombat |= distance.LengthSquared() < reach * reach;
            }
        }
        if (_playerCreatureAnimator is { } heroAnimation)
        {
            heroAnimation.ShowCombatAim = gazeThreat;
            heroAnimation.SetThreatened(closeCombat);
        }
        if (Input.IsActionJustPressed("interact")) InteractFromKey();

    }

    private string FootstepSurface()
    {
        if (_floor != 0 || _dungeon is null || _player is null) return "Stone";
        // Physics can move the feet into the next resident chunk before
        // _Process updates the active sector and its HUD.
        var feet = _surfaceCell.HasValue ? (Vector2I)SurfaceChartPosition(_player.Position).Floor() : default;
        if (_surfaceCell.HasValue && feet != SurfaceState.Camp && _surfaceChunks.TryGetValue(feet, out var region))
        {
            var ground = region.Visual.FootstepSurfaceAt(_player.GlobalPosition);
            if (ground == "Wood") return ground;
            if (LiveTownAt(feet) is { } town)
            {
                if (town.OnDeck(_player.Position)) return "Wood";
                var townFeet = town.Local(_player.Position);
                foreach (var home in town.Homes.Values)
                    if (home.Home.InteriorSurface(townFeet) is { } material) return material;
                var at = (Vector2I)townFeet.Floor() - town.Bake.GroundOrigin;
                var pavement = town.Bake.Ground;
                if (new Rect2I(Vector2I.Zero, pavement.GetSize()).HasPoint(at)
                    && pavement.GetPixelv(at).A > .8f) return "Stone";
            }
            return ground;
        }
        _ridgeGroundImage ??= GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Ground/Ridge.png").GetImage();
        Vector2 local = _player.GlobalPosition - (_dungeon.GetSpawnPosition() + SunlitCamp.AtlasOrigin);
        return ExpeditionAudio.RidgeSurfaceAt(_ridgeGroundImage, local);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_workshopSession is not null || _townLaboratory is not null) return;
        if (e is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left && _started && !GetTree().Paused)
        {
            var point = GetCanvasTransform().AffineInverse() * mouse.Position;
            if (TryPickupItemAtWorldPosition(point))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (e is not InputEventKey key || !key.Pressed || key.Echo) return;
        if (ArmoryOpen)
        {
            if (key.Keycode == Key.Escape) CloseWorkshopArmory();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_overworldMap is not null)
        {
            if (key.Keycode is Key.M or Key.Escape) CloseOverworldMap();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_settingsOverlay is { Visible: true })
        {
            if (key.Keycode == Key.Escape) CloseSettings();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Keycode == Key.M && _started && !(_inventoryPanel?.Visible ?? false))
        {
            if (!GetTree().Paused && !InWorkshop)
            {
                if (OnSurface) OpenOverworldMap(false);
                else _minimap.ToggleOverview();
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_inventoryPanel is not null && _inventoryPanel.Visible && key.Keycode == Key.Escape)
        {
            if (GetViewport().GuiIsDragging()) GetViewport().GuiCancelDrag();
            else CloseInventory();
            GetViewport().SetInputAsHandled(); return;
        }
        if (_inventoryPanel is not null && _inventoryPanel.Visible && key.Keycode is Key.I or Key.B)
        {
            bool requestedBackpack = key.Keycode == Key.B;
            if (_backpackView == requestedBackpack) CloseInventory(); else SetInventoryView(requestedBackpack);
            GetViewport().SetInputAsHandled(); return;
        }
        if (_started && GetTree().Paused && _overlay.Visible && key.Keycode == Key.Escape && !_deathHandled)
        {
            HideOverlay(); GetViewport().SetInputAsHandled(); return;
        }
        if (!_started || GetTree().Paused) return;
        if (InWorkshop)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_workshopFight is not null) ReturnToWorkshopHall();
                else OpenSettings();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode is Key.Tab or Key.J or Key.C) return;
        }
        switch (key.Keycode)
        {
            case Key.Tab:
                _minimap.ToggleOverview();
                if (_floor == 0) _campMapOpen = _minimap.IsOverview;
                GetViewport().SetInputAsHandled(); break;
            case Key.Key1 or Key.Key2 or Key.Key3 or Key.Key4:
                UsePotionSlot((int)(key.Keycode - Key.Key1));
                GetViewport().SetInputAsHandled();
                break;
            case Key.Q:
                UsePotionSlot(0);
                GetViewport().SetInputAsHandled();
                break;
            case Key.R:
                _runMode = !_runMode;
                _preferences.SetValue("game", "run_mode", _runMode);
                SaveSettings();
                if (_combat is not null) _combat.RunMode = _runMode;
                ShowMessage(_runMode ? Bilingual("Run enabled", "已切換成跑步") : Bilingual("Walk enabled", "已切換成走路"));
                GetViewport().SetInputAsHandled();
                break;
            case Key.F: _emberRequested = true; GetViewport().SetInputAsHandled(); break;
            case Key.F6 when OnSurface:
                TourWorldTowns(key.ShiftPressed, key.CtrlPressed);
                GetViewport().SetInputAsHandled();
                break;
            case Key.N when !InWorkshop:
                AdvanceSurfaceClock(SurfaceDayLength / 4f);
                UpdateHud();
                RequestSnapshot();
                GetViewport().SetInputAsHandled();
                break;
            case Key.I:
                if (_inventoryPanel is not null && _inventoryPanel.Visible) SetInventoryView(false); else ShowInventory(false);
                GetViewport().SetInputAsHandled(); break;
            case Key.B:
                if (_inventoryPanel is not null && _inventoryPanel.Visible) SetInventoryView(true); else ShowInventory(true);
                GetViewport().SetInputAsHandled(); break;
            case Key.J: ShowChronicle(); GetViewport().SetInputAsHandled(); break;
            case Key.Escape: TogglePause(); GetViewport().SetInputAsHandled(); break;
            case Key.C: PlaceCamp(); GetViewport().SetInputAsHandled(); break;
        }
    }


    private void BuildInterface()
    {
        _ui = new CanvasLayer { Name = "GameUI", Layer = 10 };
        AddChild(_ui);
        _root = new Control { Name = "UIRoot", AnchorRight = 1, AnchorBottom = 1,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.Theme = PixelTheme();
        _ui.AddChild(_root);
        _inventoryWorldDropTarget = new InventoryWorldDropTarget
        {
            Name = "InventoryWorldDropTarget", AnchorRight = 1, AnchorBottom = 1,
            MouseFilter = Control.MouseFilterEnum.Ignore, ProcessMode = Node.ProcessModeEnum.Always, Visible = false,
            AcceptsDrop = CanDropInventoryData, Dropped = DropInventoryData,
            IsDropRegion = point => _inventoryPanel?.Visible == true && !_inventoryPanel.GetGlobalRect().HasPoint(point),
        };
        _root.AddChild(_inventoryWorldDropTarget);
        BuildHud();
        BuildPotionBelt();
        BuildCombatHud();
        _titleScreen = BuildTitleScreen(); _root.AddChild(_titleScreen);
        _overlay = BuildOverlay(); _overlay.ZIndex = 1; _root.AddChild(_overlay); _overlay.Visible = false;
        _inventoryPanel = BuildInventoryPanel(); _root.AddChild(_inventoryPanel); _inventoryPanel.Visible = false;
        GetViewport().SizeChanged += ResizeInventoryPanel;
        ResizeInventoryPanel();
        _minimap = new FogMinimap
        {
            Name = "FogMinimap", Position = new Vector2(16, -160), Size = new Vector2(198, 140),
            AnchorTop = 1, AnchorBottom = 1,
        };
        _root.AddChild(_minimap); _minimap.SetLanguage(_traditionalChinese);
        _fpsReadout = new PanelContainer
        {
            Name = "EngineFpsReadout", Position = new Vector2(16, -18), Size = new Vector2(90, 16),
            AnchorTop = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore,
            Theme = PixelTheme(),
        };
        _fpsReadout.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#101b20ee"), new Color("#68745e"), 1));
        _fpsLabel = Txt("FPS 60", 9, new Color("#cdbf9e"));
        _fpsLabel.Name = "EngineFpsLabel";
        _fpsLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _fpsLabel.VerticalAlignment = VerticalAlignment.Center;
        _fpsReadout.AddChild(_fpsLabel);
        _root.AddChild(_fpsReadout);
        BuildSettings();
        _inventoryPanel.VisibilityChanged += () => _settingsButton.Visible = !_inventoryPanel.Visible;
    }

    private void ToggleLanguage()
    {
        _traditionalChinese = !_traditionalChinese;
        _minimap.SetLanguage(_traditionalChinese);
        _preferences.SetValue("game", "language", _traditionalChinese ? "zh-TW" : "en");
        SaveSettings();
        foreach (var child in _root.GetChildren().OfType<Control>())
            if (child != _settingsOverlay) TranslateControlTree(child);
        if (_worldRoot is not null)
        {
            foreach (var child in _worldRoot.GetChildren())
            {
                if (child is WorldMarker marker) marker.SetLanguage(_traditionalChinese);
                child.GetNodeOrNull<EliteIndicator>("EliteIndicator")?.SetLanguage(_traditionalChinese);
            }
            _worldRoot.GetNodeOrNull<CampFireLighting>("CampFireLighting")?.SetLanguage(_traditionalChinese);
        }
        RefreshSettings();
        if (_deathHandled && _overlay.Visible) RenderDeathOverlay();
        _refreshPrompt = true;
        UpdateHud(); UpdateNearestMarker();
        if (_inventoryPanel.Visible) RefreshInventoryPanel();
        RefreshCampMerchantLanguage();
        if (InWorkshop) RefreshWorkshopLanguage();
    }

    private void TranslateControlTree(Control control)
    {
        if (control is Label label) label.Text = T(label.Text);
        else if (control is Button button) button.Text = T(button.Text);
        else if (control is LineEdit line)
        {
            string prior = line.Text;
            line.PlaceholderText = T(line.PlaceholderText);
            if (prior is "Wanderer" or "旅人") line.Text = T(prior);
        }
        foreach (var child in control.GetChildren().OfType<Control>()) TranslateControlTree(child);
    }

    private string T(string text) => GameLanguage.Translate(text, _traditionalChinese);

    private Panel BuildInventoryPanel()
    {
        var panel = new Panel { Name = "InventoryPanel", AnchorLeft = 1, AnchorTop = 0, AnchorRight = 1, AnchorBottom = 1,
            OffsetLeft = -514, OffsetTop = 16, OffsetRight = -18, OffsetBottom = -18, MouseFilter = Control.MouseFilterEnum.Stop,
            Theme = PixelTheme() };
        panel.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#171a1b"), new Color("#b59a63"), 5));
        var ornament = new NinePatchRect
        {
            Name = "InventoryOrnament", Texture = GD.Load<Texture2D>("res://Assets/Art/Interface/InventoryFramePixel.png"),
            AnchorRight = 1, AnchorBottom = 1, PatchMarginLeft = 14, PatchMarginTop = 14,
            PatchMarginRight = 14, PatchMarginBottom = 14, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        panel.AddChild(ornament);
        var margin = new MarginContainer { Name = "InventoryMargin", AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 28, OffsetTop = 9, OffsetRight = -12, OffsetBottom = -9, MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AddChild(margin);
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, Theme = PixelTheme() };
        margin.AddChild(column);
        var header = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        var packTitle = Txt("TRAVELER'S PACK", 16, new Color("#f0cf83"), true); packTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; packTitle.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; header.AddChild(packTitle);
        var close = PixelClose("CloseInventory", CloseInventory); header.AddChild(close); header.MoveChild(close, 0); column.AddChild(header);
        var tabs = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        _inventoryAttributesTab = new Button { Text = "ATTRIBUTES", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
        _inventoryBackpackTab = new Button { Text = "BACKPACK", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
        StyleButton(_inventoryAttributesTab, new Color("#665333")); StyleButton(_inventoryBackpackTab, new Color("#302c23"));
        _inventoryAttributesTab.Pressed += () => SetInventoryView(false); _inventoryBackpackTab.Pressed += () => SetInventoryView(true);
        tabs.AddChild(_inventoryAttributesTab); tabs.AddChild(_inventoryBackpackTab); column.AddChild(tabs);
        _inventorySummary = Txt("Wanderer · Lv 1", 10, new Color("#c4c9c2")); column.AddChild(_inventorySummary);
        var columns = new VBoxContainer { Name = "InventoryColumns", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, Theme = PixelTheme() }; column.AddChild(columns);
        var equipColumn = new VBoxContainer { Name = "EquipmentColumn", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, Theme = PixelTheme() };
        _inventoryEquipmentView = equipColumn;
        _equipmentHeading = Txt("EQUIPMENT", 11, new Color("#e2c27c"), true);
        equipColumn.AddChild(_equipmentHeading);
        _inventoryAttributes = Txt("", 9, new Color("#c4c9c2")); equipColumn.AddChild(_inventoryAttributes);
        _attributePanel = new VBoxContainer { Name = "AttributePanel", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, Theme = PixelTheme() };
        _attributePointsLabel = Txt("", 12, new Color("#e2c27c"));
        _attributePointsLabel.AutowrapMode = TextServer.AutowrapMode.Off;
        _attributePointsLabel.CustomMinimumSize = new Vector2(0, 24);
        _attributePanel.AddChild(_attributePointsLabel);
        _attributePanel.AddChild(Txt("Gain 5 points each level. Press F for Ember Pulse in the dungeon.", 9, new Color("#a8a99b")));
        AddAttributeRow("strength", "STRENGTH", "Melee power", "#d98268");
        AddAttributeRow("dexterity", "DEXTERITY", "Critical chance · Dodge cost", "#89c8ae");
        AddAttributeRow("vitality", "VITALITY", "Maximum health · Stamina", "#c98675");
        AddAttributeRow("energy", "ENERGY", "Maximum mana · Ember Pulse", "#82b8d3");
        equipColumn.AddChild(_attributePanel);
        // Keep the character and the eight equipment sockets in a clear upper bay;
        // the taller square sockets preserve the proportions of the pixel item art.
        var paperdoll = new Control { Name = "Paperdoll", CustomMinimumSize = new Vector2(0, 202), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _paperdoll = paperdoll;
        var equipmentCanvas = new Panel { Name = "EquipmentCanvas", AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore };
        equipmentCanvas.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#172126"), new Color("#43535a"), 3));
        paperdoll.AddChild(equipmentCanvas);
        var dollBackdrop = new PanelContainer { Name = "DollSilhouette", AnchorLeft = .36f, AnchorRight = .36f,
            OffsetLeft = -56, OffsetRight = 56, OffsetTop = 22, OffsetBottom = 176, MouseFilter = Control.MouseFilterEnum.Ignore };
        dollBackdrop.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#10191a"), new Color("#92784c"), 2));
        paperdoll.AddChild(dollBackdrop);
        var lpcIdle = GD.Load<Texture2D>("res://Assets/Art/SwordReference/lpc_idle.png");
        if (lpcIdle is not null)
        {
            var warriorFront = new AtlasTexture { Atlas = lpcIdle, Region = new Rect2(49, 47, 30, 47), FilterClip = true };
            paperdoll.AddChild(new TextureRect { Name = "HeroPaperdoll", Texture = warriorFront, AnchorLeft = .36f, AnchorRight = .36f, OffsetLeft = -42, OffsetRight = 42, OffsetTop = 30, OffsetBottom = 172, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore });
        }
        // A portrait-style paperdoll map: weapons flank the hero, armor and jewelry
        // follow the torso line, and hand/foot gear sits along the base.
        foreach (var (slot, x, top, width, height) in PaperdollSockets(compact: false))
        {
            var button = new InventoryDragButton
            {
                Name = "Slot_" + slot, CustomMinimumSize = new Vector2(width, height), ClipText = true,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                AnchorLeft = x, AnchorRight = x, OffsetLeft = -width / 2f, OffsetRight = width / 2f,
                OffsetTop = top, OffsetBottom = top + height
            };
            button.AddThemeFontSizeOverride("font_size", 8); button.TooltipText = SlotTitle(slot); button.FocusMode = Control.FocusModeEnum.None; StyleButton(button, new Color("#141411")); button.Pressed += () => ClickEquipmentSlot(slot);
            button.AcceptsDrop = data => data.VariantType == Variant.Type.String && EquipmentSlotFor((string)data) == slot;
            button.Dropped = data => EquipDraggedItem((string)data, slot);
            button.DragData = () => _activeCharacter?.Equipment.ContainsKey(slot) == true ? Variant.From("equipment:" + slot) : default;
            button.DragIconSize = () => button.Size - Vector2.One * 6;
            button.AddThemeColorOverride("icon_normal_color", new Color(1, 1, 1, 0.22f));
            WatchInventoryHover(button, () => _activeCharacter?.Equipment.GetValueOrDefault(slot));
            _equipmentButtons[slot] = button; paperdoll.AddChild(button);
        }
        equipColumn.AddChild(paperdoll); columns.AddChild(equipColumn);
        var bagColumn = new VBoxContainer { Name = "BackpackColumn", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, Theme = PixelTheme() };
        _inventoryBackpackView = bagColumn;
        var bagHeading = new HBoxContainer();
        var bagTitle = Txt(Bilingual("PACK · 10 × 4", "背包 · 10 × 4"), 10, new Color("#e2c27c"), true); bagTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; bagHeading.AddChild(bagTitle);
        var discard = new Button { Name = "DiscardItem", Text = T("DISCARD"), CustomMinimumSize = new Vector2(82, 24), FocusMode = Control.FocusModeEnum.None, TooltipText = T("DISCARD SELECTED") };
        StyleButton(discard, new Color("#593333")); discard.Pressed += DiscardSelectedItem; bagHeading.AddChild(discard);
        _inventoryCapacityLabel = Txt("0 / 40", 9, new Color("#c8b77d"));
        _inventoryCapacityLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _inventoryCapacityLabel.AutowrapMode = TextServer.AutowrapMode.Off;
        _inventoryCapacityLabel.CustomMinimumSize = new Vector2(58, 0);
        _inventoryCapacityLabel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        bagHeading.AddChild(_inventoryCapacityLabel);
        bagColumn.AddChild(bagHeading);
        var bagScroll = new ScrollContainer { Name = "InventoryScroll", CustomMinimumSize = new Vector2(0, 174), SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _inventoryGrid = new InventoryDropTarget
        {
            Name = "InventoryGrid", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ProcessMode = Node.ProcessModeEnum.Always,
            AcceptsDrop = (point, data) => FindBackpackDrop(point, data).HasValue,
            Dropped = DropOnBackpack,
            PreviewDrop = PreviewBackpackDrop,
            IsInsideDropViewport = point => bagScroll.GetGlobalRect().HasPoint(point),
        };
        _inventoryGrid.MouseExited += _inventoryGrid.ClearPreview;
        bagScroll.MouseExited += _inventoryGrid.ClearPreview;
        bagScroll.AddChild(_inventoryGrid); bagColumn.AddChild(bagScroll);
        _inventorySelection = Txt("Drag items between bag cells and equipment slots.", 9, new Color("#c8b77d"));
        _inventorySelection.Name = "SelectionInfo"; _inventorySelection.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; _inventorySelection.CustomMinimumSize = new Vector2(0, 18);
        _inventorySelection.AutowrapMode = TextServer.AutowrapMode.Off; _inventorySelection.ClipText = true; bagColumn.AddChild(_inventorySelection);
        columns.AddChild(bagColumn);
        BuildWeaponCard(panel);
        SetInventoryView(_backpackView); RefreshInventoryPanel();
        return panel;
    }

    private string SlotTitle(string slot) => T(slot switch { "head" => "HEAD", "chest" => "CHEST", "hands" => "HANDS", "weapon" => "WEAPON", "offhand" => "OFF HAND", "feet" => "FEET", "ring" => "RING", "amulet" => "AMULET", _ => "ACCESSORY" });

    private static string SplitEquipmentName(string item) => item.Replace(" ", "\n", StringComparison.Ordinal);

    private Texture2D? ItemIcon(string item) => InventoryArt.Icon(BaseItemName(item));

    /// <summary>Recover a nearby grave without also consuming the attack input.</summary>
    public bool TryPickupItemAtWorldPosition(Vector2 worldPoint)
    {
        if (!_started || GetTree().Paused || _player is null || _worldRoot is null) return false;
        var clicked = _worldRoot.GetChildren().OfType<WorldMarker>()
            .Where(x => !x.IsUsed && x.Kind == "grave" && x.GlobalPosition.DistanceTo(worldPoint) <= 22f && x.GlobalPosition.DistanceTo(_player.GlobalPosition) <= 78f)
            .OrderBy(x => x.GlobalPosition.DistanceSquaredTo(worldPoint)).FirstOrDefault();
        if (clicked is null) return false;
        _combat?.SuppressAttackUntilRelease();
        InteractMarker(clicked);
        _audio.Sound("Relic");
        return true;
    }

    private void RefreshInventoryPanel()
    {
        if (_inventoryGrid is null || _activeCharacter is null) return;
        NormalizeDuplicateWeapons(_activeCharacter);
        foreach (var child in _inventoryGrid.GetChildren())
        {
            _inventoryGrid.RemoveChild(child); child.QueueFree();
        }
        _equipmentButtons.Clear();
        if (_inventorySummary is not null)
            _inventorySummary.Text = T($"{_activeCharacter.Name} · Lv {_activeCharacter.Level}    {_activeCharacter.Damage:0} ATK")
                + (_traditionalChinese ? $"    金幣 {_activeCharacter.Coins}" : $"    Gold {_activeCharacter.Coins}");
        UpdateCharacterAttributes();
        int occupiedCells = _activeCharacter.Inventory.Distinct(StringComparer.Ordinal)
            .Sum(item => ItemFootprint(item).X * ItemFootprint(item).Y);
        _inventoryCapacityLabel.Text = $"{occupiedCells} / {BackpackColumns * BackpackBaseRows}";
        _inventoryCapacityLabel.AddThemeColorOverride("font_color", occupiedCells > BackpackColumns * BackpackBaseRows ? new Color("#e89c9e") : new Color("#c8b77d"));
        if (_inventoryPanel.FindChild("DiscardItem", recursive: true, owned: false) is Button discardButton)
            discardButton.Disabled = _selectedPackItem is null || !_activeCharacter.Inventory.Contains(_selectedPackItem);
        foreach (string slot in new[] { "head", "chest", "hands", "weapon", "offhand", "feet", "ring", "amulet" })
        {
            if (_inventoryPanel.FindChild("Slot_" + slot, recursive: true, owned: false) is not Button button) continue;
            _equipmentButtons[slot] = button;
            var item = _activeCharacter.Equipment.GetValueOrDefault(slot, string.Empty);
            button.Text = "";
            button.Icon = string.IsNullOrEmpty(item) ? InventoryArt.Slot(slot) : ItemIcon(item);
            button.IconAlignment = HorizontalAlignment.Center; button.VerticalIconAlignment = VerticalAlignment.Center; button.ExpandIcon = true;
            button.TooltipText = string.IsNullOrEmpty(item) ? SlotTitle(slot) : $"{SlotTitle(slot)} · {ItemLabel(item)}";
            StyleInventorySocket(button,
                string.IsNullOrEmpty(item) ? new Color("#11120f") : new Color("#28291e"),
                string.IsNullOrEmpty(item) ? new Color("#514a35") : new Color("#8d7549"));
            button.AddThemeColorOverride("icon_normal_color", string.IsNullOrEmpty(item) ? new Color(1, 1, 1, 0.22f) : ItemAccentColor(item));
        }
        var occupied = new HashSet<Vector2I>(); int maxRow = 0;
        for (int row = 0; row < BackpackBaseRows; row++) for (int col = 0; col < BackpackColumns; col++)
        {
            var socket = new Panel { Name = $"BagSocket_{col}_{row}", Position = new Vector2(col, row) * BackpackCellPitch, Size = Vector2.One * BackpackCellSize, MouseFilter = Control.MouseFilterEnum.Ignore };
            socket.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#1b1a17"), new Color("#39352d"), 0));
            _inventoryGrid.AddChild(socket);
        }
        var itemGroups = _activeCharacter.Inventory.GroupBy(x => x, StringComparer.Ordinal)
            .OrderBy(x => x.Key, StringComparer.Ordinal).ToArray();
        var placementGroups = itemGroups.OrderByDescending(group =>
                ItemFootprint(group.Key).X * ItemFootprint(group.Key).Y)
            .ThenBy(group => group.Key, StringComparer.Ordinal).ToArray();
        var placements = new Dictionary<string, Vector2I>(StringComparer.Ordinal);
        // Reserve every still-valid saved placement before auto-placing new items. Otherwise
        // an alphabetically earlier pickup can claim a manually arranged item's cell first.
        foreach (var group in placementGroups)
        {
            string item = group.Key;
            var footprint = ItemFootprint(item);
            if (!_activeCharacter.InventoryPlacements.TryGetValue(item, out var preferred)
                || !CanPlace(occupied, preferred.X, preferred.Y, footprint)) continue;
            placements[item] = preferred;
            for (int dy = 0; dy < footprint.Y; dy++)
                for (int dx = 0; dx < footprint.X; dx++) occupied.Add(new Vector2I(preferred.X + dx, preferred.Y + dy));
        }
        foreach (var group in placementGroups)
        {
            string item = group.Key; int count = group.Count(); var footprint = ItemFootprint(item); int col = -1, row = -1;
            if (placements.TryGetValue(item, out var preferred))
            { col = preferred.X; row = preferred.Y; }
            else
            {
                for (row = 0; row < 100 && col < 0; row++)
                    for (int candidate = 0; candidate + footprint.X <= BackpackColumns; candidate++)
                        if (CanPlace(occupied, candidate, row, footprint)) { col = candidate; break; }
                if (col < 0) { row = 0; col = 0; }
                else row--;
                _activeCharacter.InventoryPlacements[item] = new Vector2I(col, row);
                for (int dy = 0; dy < footprint.Y; dy++)
                    for (int dx = 0; dx < footprint.X; dx++) occupied.Add(new Vector2I(col + dx, row + dy));
            }
            maxRow = Math.Max(maxRow, row + footprint.Y);
            var size = InventoryItemSize(footprint);
            var cell = new InventoryDragButton
            {
                CustomMinimumSize = size, Size = size, Position = new Vector2(col, row) * BackpackCellPitch,
                TooltipText = $"{ItemLabel(item)} ×{count}", ClipText = true, Icon = ItemIcon(item),
                IconAlignment = HorizontalAlignment.Center, VerticalIconAlignment = VerticalAlignment.Center,
                ExpandIcon = true, FocusMode = Control.FocusModeEnum.None, MouseFilter = Control.MouseFilterEnum.Pass,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            };
            cell.DragData = () => Variant.From(item);
            cell.DragIconSize = () => size - Vector2.One * 6;
            if (count > 1)
            {
                var quantity = new Label { Name = "StackQuantity", Text = $"×{count}", HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, AnchorLeft = 1, AnchorTop = 1, AnchorRight = 1, AnchorBottom = 1, OffsetLeft = -34, OffsetTop = -17, OffsetRight = -3, OffsetBottom = -1, MouseFilter = Control.MouseFilterEnum.Ignore };
                quantity.AddThemeFontSizeOverride("font_size", 9); quantity.AddThemeColorOverride("font_color", new Color("#f2d995")); quantity.AddThemeColorOverride("font_outline_color", new Color("#15130e")); quantity.AddThemeConstantOverride("outline_size", 3); cell.AddChild(quantity);
            }
            cell.AddThemeFontSizeOverride("font_size", 8);
            cell.AddThemeColorOverride("icon_normal_color", ItemAccentColor(item));
            StyleInventorySocket(cell, new Color("#27353b"), item == _selectedPackItem ? new Color("#e0b671") : RarityColorForItem(item));
            cell.Pressed += () => { _selectedPackItem = item; RefreshInventoryPanel(); };
            WatchInventoryHover(cell, () => item);
            _inventoryGrid.AddChild(cell);
        }
        // Old saves can contain more than one page of gear. Keep every legacy item visible
        // and movable; new acquisitions remain limited to the 10×4 page by the capacity API.
        int rows = Math.Max(BackpackBaseRows, maxRow);
        _inventoryGrid.CustomMinimumSize = InventoryItemSize(new Vector2I(BackpackColumns, rows));
        UpdateInventoryHint();
        ShowWeaponCard(_selectedPackItem);
    }

    private void ResizeInventoryPanel()
    {
        if (_inventoryPanel is null || !IsInstanceValid(_inventoryPanel)) return;
        if (_campaignCamera is { } camera && IsInstanceValid(camera))
            ApplyCampaignCameraBounds(camera, _campaignCameraBounds);
        var viewportSize = GetViewportRect().Size;
        float width = Math.Max(296f, viewportSize.X - 24f);
        _inventoryPanel.OffsetLeft = -Math.Min(514f, width + 18f);
        _inventoryPanel.OffsetRight = -18f;
        bool compact = viewportSize.Y < 620f;
        if (_paperdoll is not null)
        {
            float equipmentWidth = Math.Max(200f, Math.Min(456f, width - 40f));
            _paperdoll.CustomMinimumSize = new Vector2(equipmentWidth, compact ? 122f : 202f);
            if (_paperdoll.FindChild("DollSilhouette", true, false) is Control backdrop)
            {
                backdrop.AnchorLeft = .36f; backdrop.AnchorRight = .36f;
                backdrop.OffsetTop = compact ? 4 : 22;
            }
            if (_paperdoll.FindChild("DollSilhouette", true, false) is Control dollBackdrop)
                dollBackdrop.OffsetBottom = compact ? 118 : 176;
            // Preserve this named portrait node; Expedition updates its texture/material
            // when the equipped character appearance changes.
            if (_paperdoll.FindChild("HeroPaperdoll", true, false) is Control portrait)
            {
                portrait.AnchorLeft = .36f; portrait.AnchorRight = .36f;
                portrait.OffsetTop = compact ? 0 : 30;
                portrait.OffsetBottom = compact ? 122 : 172;
            }
            foreach (var (slot, x, top, socketWidth, height) in PaperdollSockets(compact))
            {
                if (_paperdoll.FindChild("Slot_" + slot, true, false) is not Control socket) continue;
                socket.AnchorLeft = x; socket.AnchorRight = x;
                socket.CustomMinimumSize = new Vector2(socketWidth, height);
                socket.OffsetLeft = -socketWidth * 0.5f; socket.OffsetRight = socketWidth * 0.5f;
                socket.OffsetTop = top; socket.OffsetBottom = top + height;
            }
        }
        if (_inventoryPanel.FindChild("InventoryScroll", true, false) is ScrollContainer bagScroll)
            bagScroll.CustomMinimumSize = new Vector2(0, compact ? 110f : 174f);
        if (_weaponCard?.Visible == true) CallDeferred(MethodName.FitWeaponCard);
    }

    private static (string Slot, float X, int Top, int Width, int Height)[] PaperdollSockets(bool compact)
    {
        if (compact)
            return new[]
            {
                ("head", .58f, 0, 30, 26), ("chest", .58f, 28, 34, 34),
                ("weapon", .12f, 34, 40, 52), ("offhand", .88f, 34, 40, 52),
                ("amulet", .72f, 64, 25, 23), ("ring", .48f, 64, 25, 23),
                ("hands", .48f, 94, 30, 28), ("feet", .72f, 94, 30, 28),
            };
        return new[]
        {
            ("head", .58f, 2, 38, 34), ("chest", .58f, 38, 46, 42),
            ("weapon", .12f, 54, 56, 78), ("offhand", .88f, 54, 56, 78),
            ("amulet", .72f, 86, 32, 30), ("ring", .48f, 86, 32, 30),
            ("hands", .48f, 160, 38, 36), ("feet", .72f, 160, 38, 36),
        };
    }

    private void WatchInventoryHover(InventoryDragButton button, Func<string?> item)
    {
        button.MouseEntered += () => { UpdateInventoryHint(button.TooltipText); ShowWeaponCard(item()); };
        button.MouseExited += () => { UpdateInventoryHint(); ShowWeaponCard(_selectedPackItem); };
        button.DragStarted = () =>
        {
            ShowWeaponCard(null);
            _inventoryWorldDropTarget.BeginTracking();
        };
    }

    private void UpdateInventoryHint(string? hoveredItem = null)
    {
        if (_inventorySelection is null) return;
        string hint = Bilingual("Drag between bag and equipment, or outside the panel to drop on the ground.",
            "可在背包與裝備間拖曳，或拖出面板丟到地上。");
        string? item = hoveredItem ?? (_selectedPackItem is { } selected ? $"{ItemLabel(selected)} ×{CountItem(selected)}" : null);
        _inventorySelection.Text = item is null ? hint : $"{item} · {hint}";
    }

    private void UpdateCharacterAttributes()
    {
        if (_inventoryAttributes is null || _activeCharacter is not { } hero) return;
        float hp = _playerHealth?.CurrentHealth ?? hero.Hp;
        _inventoryAttributes.AddThemeFontSizeOverride("font_size", 9);
        _inventoryAttributes.Text = $"{T("Health")} {hp:0}/{hero.EffectiveMaxHp:0}   {T("STAMINA")} {_combat?.Stamina ?? 0:0}/{_combat?.MaximumStamina ?? 0:0}   XP {hero.Xp}/{hero.XpNext}";
        if (_attributePanel is null) return;
        _attributePanel.Visible = !_backpackView;
        if (_paperdoll is not null) _paperdoll.Visible = _backpackView;
        _equipmentHeading.Visible = _backpackView;
        _attributePointsLabel.Text = $"{T("POINTS")}  {hero.AttributePoints}";
        float mana = hero.Mana;
        foreach (var (key, value) in new[]
        {
            ("strength", hero.Strength), ("dexterity", hero.Dexterity), ("vitality", hero.Vitality), ("energy", hero.Energy)
        })
        {
            _attributeValueLabels[key].Text = value.ToString();
            _attributeSpendButtons[key].Disabled = hero.AttributePoints <= 0;
        }
        _attributePreviewLabels["strength"].Text = T($"ATK {hero.Damage:0.#}");
        _attributePreviewLabels["dexterity"].Text = T($"CRIT {(_combat?.MeleeCriticalChance ?? HeroStats.CriticalChance(hero.Dexterity)) * 100:0.#}%   DODGE {_combat?.DodgeCost ?? 22:0.#}");
        _attributePreviewLabels["vitality"].Text = T($"HP {hp:0}/{hero.EffectiveMaxHp:0}   STA {_combat?.MaximumStamina ?? 0:0}");
        _attributePreviewLabels["energy"].Text = T($"MP {mana:0}/{hero.MaxMana:0}   EMBER {HeroStats.EmberDamage(hero.Energy, hero.Level) + _equippedWeaponBonuses.EmberDamage:0}");
        _attributeSpendButtons["strength"].TooltipText = T("Increase melee damage.");
        _attributeSpendButtons["dexterity"].TooltipText = T("Improve critical chance and reduce dodge cost.");
        _attributeSpendButtons["vitality"].TooltipText = T("Increase maximum health and stamina.");
        _attributeSpendButtons["energy"].TooltipText = T("Increase mana and Ember Pulse damage.");
    }

    private void AddAttributeRow(string key, string title, string benefit, string accent)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 58), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#211f1a"), new Color(accent), 5));
        var labels = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        var top = new HBoxContainer();
        var glyph = IconArt.Lookup(key);
        if (glyph is not null)
            top.AddChild(new TextureRect { Texture = glyph, CustomMinimumSize = new Vector2(24, 24), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
        var titleLabel = Txt(title, 10, new Color(accent));
        titleLabel.AutowrapMode = TextServer.AutowrapMode.Off;
        titleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        top.AddChild(titleLabel);
        var valueLabel = Txt("0", 12, new Color("#f2e7ce"), true); valueLabel.HorizontalAlignment = HorizontalAlignment.Right; valueLabel.CustomMinimumSize = new Vector2(28, 0); top.AddChild(valueLabel);
        labels.AddChild(top);
        var detail = Txt(benefit, 8, new Color("#aaa99b")); labels.AddChild(detail);
        var preview = Txt("", 9, new Color("#dfc786")); labels.AddChild(preview);
        card.AddChild(labels); row.AddChild(card);
        var spend = new Button { Name = $"Spend_{key}", Text = "+", CustomMinimumSize = new Vector2(42, 0), FocusMode = Control.FocusModeEnum.None, TooltipText = T("Spend one attribute point") };
        StyleButton(spend, new Color("#59472a")); spend.Pressed += () => AllocateAttribute(key);
        row.AddChild(spend); _attributePanel.AddChild(row);
        _attributeValueLabels[key] = valueLabel; _attributePreviewLabels[key] = preview; _attributeSpendButtons[key] = spend;
    }

    private void SetInventoryView(bool backpack)
    {
        if (_inventoryPanel?.Visible == true && GetViewport().GuiIsDragging()) GetViewport().GuiCancelDrag();
        _backpackView = backpack;
        UpdateCharacterAttributes();
        if (_inventoryEquipmentView is not null) _inventoryEquipmentView.Visible = true;
        if (_inventoryBackpackView is not null) _inventoryBackpackView.Visible = backpack;
        ShowWeaponCard(_selectedPackItem);
        if (_inventoryAttributesTab is not null) StyleButton(_inventoryAttributesTab, backpack ? new Color("#302c23") : new Color("#665333"));
        if (_inventoryBackpackTab is not null) StyleButton(_inventoryBackpackTab, backpack ? new Color("#665333") : new Color("#302c23"));
    }

    private void EquipDraggedItem(string item, string slot)
    {
        _selectedPackItem = item;
        ClickEquipmentSlot(slot);
    }

    private static bool CanPlace(HashSet<Vector2I> occupied, int col, int row, Vector2I footprint)
    {
        if (col < 0 || row < 0 || col > BackpackColumns - footprint.X) return false;
        for (int dy = 0; dy < footprint.Y; dy++)
            for (int dx = 0; dx < footprint.X; dx++)
                if (occupied.Contains(new Vector2I(col + dx, row + dy))) return false;
        return true;
    }

    private static Vector2 InventoryItemSize(Vector2I footprint) =>
        new Vector2(footprint.X, footprint.Y) * BackpackCellPitch - Vector2.One * (BackpackCellPitch - BackpackCellSize);

    private (string Item, string? Slot, Vector2I Cell)? FindBackpackDrop(Vector2 pointer, Variant data)
    {
        if (_activeCharacter is null || data.VariantType != Variant.Type.String) return null;
        string item = (string)data;
        string? slot = null;
        if (item.StartsWith("equipment:", StringComparison.Ordinal))
        {
            slot = item[10..];
            if (!_activeCharacter.Equipment.TryGetValue(slot, out item!)) return null;
        }
        else if (!_activeCharacter.Inventory.Contains(item)) return null;

        var footprint = ItemFootprint(item);
        // Snap the top-left of the centered preview to the nearest cell.
        var topLeft = pointer - InventoryItemSize(footprint) * 0.5f;
        var gridPoint = (topLeft + Vector2.One * (BackpackCellPitch * 0.5f)) / BackpackCellPitch;
        var cell = new Vector2I(Mathf.FloorToInt(gridPoint.X), Mathf.FloorToInt(gridPoint.Y));
        int rows = Mathf.RoundToInt((_inventoryGrid.CustomMinimumSize.Y + BackpackCellPitch - BackpackCellSize) / BackpackCellPitch);
        if (cell.Y + footprint.Y > rows) return null;
        if (slot is not null)
        {
            int occupiedCells = _activeCharacter.Inventory.Distinct(StringComparer.Ordinal)
                .Sum(existing => ItemFootprint(existing).X * ItemFootprint(existing).Y);
            if (cell.Y + footprint.Y > BackpackMaxRows
                || (!_activeCharacter.Inventory.Contains(item) && occupiedCells + footprint.X * footprint.Y > BackpackColumns * BackpackMaxRows)) return null;
        }
        var occupied = new HashSet<Vector2I>();
        foreach (var other in _activeCharacter.InventoryPlacements)
        {
            if (other.Key == item || !_activeCharacter.Inventory.Contains(other.Key)) continue;
            var size = ItemFootprint(other.Key);
            for (int dy = 0; dy < size.Y; dy++) for (int dx = 0; dx < size.X; dx++)
                occupied.Add(other.Value + new Vector2I(dx, dy));
        }
        return CanPlace(occupied, cell.X, cell.Y, footprint) ? (item, slot, cell) : null;
    }

    private (Vector2I Cell, Vector2I Footprint, bool Valid)? PreviewBackpackDrop(Vector2 pointer, Variant data)
    {
        if (_activeCharacter is null || data.VariantType != Variant.Type.String) return null;
        string item = (string)data;
        if (item.StartsWith("equipment:", StringComparison.Ordinal))
        {
            if (!_activeCharacter.Equipment.TryGetValue(item[10..], out item!)) return null;
        }
        else if (!_activeCharacter.Inventory.Contains(item)) return null;
        Vector2I footprint = ItemFootprint(item);
        Vector2 topLeft = pointer - InventoryItemSize(footprint) * 0.5f;
        Vector2 gridPoint = (topLeft + Vector2.One * (BackpackCellPitch * 0.5f)) / BackpackCellPitch;
        Vector2I cell = new(Mathf.FloorToInt(gridPoint.X), Mathf.FloorToInt(gridPoint.Y));
        return (cell, footprint, FindBackpackDrop(pointer, data).HasValue);
    }

    private void DropOnBackpack(Vector2 pointer, Variant data)
    {
        if (_activeCharacter is null || FindBackpackDrop(pointer, data) is not { } drop) return;
        if (drop.Slot is { } slot)
        {
            _activeCharacter.Equipment.Remove(slot);
            _activeCharacter.Inventory.Add(drop.Item);
            ApplyLoadoutAppearance();
            ApplyCharacterStats();
            UpdateHud();
        }
        _activeCharacter.InventoryPlacements[drop.Item] = drop.Cell;
        RequestSnapshot();
        RefreshInventoryPanel();
    }

    private Vector2I ItemFootprint(string item)
    {
        string value = BaseItemName(item).ToLowerInvariant();
        if (value == "healing draught") return Vector2I.One;
        if (value.Contains("mail") || value.Contains("armor") || value.Contains("robe")) return new Vector2I(2, 3);
        if (EquipmentSlotFor(item) == "offhand") return new Vector2I(2, 2);
        if (value is "rat fang" or "echo fang") return new Vector2I(1, 3);
        if (WeaponAffixes.DefinitionFor(BaseItemName(item)) is { } weaponDefinition)
            return new Vector2I(weaponDefinition.BackpackWidth, weaponDefinition.BackpackHeight);
        if (_rolledWeapons.ContainsKey(item) || value.Contains("sword") || value.Contains("fang") || value.Contains("blade") || value.Contains("staff")) return new Vector2I(1, 2);
        return Vector2I.One;
    }

    private void ClickEquipmentSlot(string slot)
    {
        if (_activeCharacter is null) return;
        if (_selectedPackItem is null)
        {
            if (!_activeCharacter.Equipment.TryGetValue(slot, out var removed)) return;
            if (!TryAddItemToBackpack(removed)) { ShowMessage(Bilingual("Your pack is full. Make room before unequipping this item.", "背包已滿，請先騰出空間再卸下裝備。")); return; }
            _activeCharacter.Equipment.Remove(slot);
        }
        else
        {
            string? matching = EquipmentSlotFor(_selectedPackItem);
            if (matching != slot) { ShowMessage(T("That item does not fit this slot.")); return; }
            bool selectedTwoHanded = slot == "weapon" && WeaponAffixes.GetWeaponBase(BaseItemName(_selectedPackItem))?.Hands == 2;
            bool equippedTwoHanded = slot == "offhand" && WeaponAffixes.GetWeaponBase(BaseItemName(_activeCharacter.Equipment.GetValueOrDefault("weapon", "")))?.Hands == 2;
            if ((selectedTwoHanded && _activeCharacter.Equipment.ContainsKey("offhand")) || equippedTwoHanded)
            {
                ShowMessage(Bilingual("Two-handed weapons need an empty off-hand slot.", "雙手武器需要空出的副手欄位。"));
                return;
            }
            var originalInventory = _activeCharacter.Inventory.ToList();
            var originalPlacements = new Dictionary<string, Vector2I>(_activeCharacter.InventoryPlacements, StringComparer.Ordinal);
            var originalEquipment = new Dictionary<string, string>(_activeCharacter.Equipment, StringComparer.Ordinal);
            if (!_activeCharacter.Inventory.Remove(_selectedPackItem)) return;
            if (!_activeCharacter.Inventory.Contains(_selectedPackItem)) _activeCharacter.InventoryPlacements.Remove(_selectedPackItem);
            if (_activeCharacter.Equipment.TryGetValue(slot, out var replaced))
            {
                _activeCharacter.Equipment.Remove(slot);
                if (!TryAddItemToBackpack(replaced))
                {
                    _activeCharacter.Inventory.Clear(); _activeCharacter.Inventory.AddRange(originalInventory);
                    _activeCharacter.InventoryPlacements.Clear(); foreach (var pair in originalPlacements) _activeCharacter.InventoryPlacements[pair.Key] = pair.Value;
                    _activeCharacter.Equipment.Clear(); foreach (var pair in originalEquipment) _activeCharacter.Equipment[pair.Key] = pair.Value;
                    ShowMessage(Bilingual("There is not enough room to swap these items.", "背包空間不足，無法交換這些裝備。"));
                    return;
                }
            }
            _activeCharacter.Equipment[slot] = _selectedPackItem;
            _selectedPackItem = null;
        }
        ApplyLoadoutAppearance();
        ApplyCharacterStats();
        RequestSnapshot(); RefreshInventoryPanel(); UpdateHud();
    }

    private string? EquipmentSlotFor(string item)
    {
        string value = BaseItemName(item).ToLowerInvariant();
        if (_rolledWeapons.ContainsKey(item) || value.Contains("sword") || value.Contains("fang") || value.Contains("blade")
            || value.Contains("staff") || value.Contains("dagger") || value.Contains("spear")) return "weapon";
        if (value.Contains("helm") || value.Contains("hood") || value.Contains("crown") || value.Contains("cap") || value.Contains("hat")) return "head";
        if (value.Contains("armor") || value.Contains("mail") || value.Contains("robe")) return "chest";
        if (value.Contains("glove") || value.Contains("gauntlet")) return "hands";
        if (value.Contains("boot") || value.Contains("greave") || value.Contains("shoe")) return "feet";
        if (value.Contains("ring") || value.Contains("band")) return "ring";
        if (value.Contains("amulet") || value.Contains("pendant")) return "amulet";
        if (value.Contains("shield") || value.Contains("buckler")) return "offhand";
        return null;
    }

    private static float WeaponDamage(string item, int level) => item switch
    {
        "Rat Fang" => 20 + Math.Max(0, level - 1) * 2,
        "Echo Fang" => 23 + Math.Max(0, level - 1) * 2,
        _ => (WeaponAffixes.GetWeaponBase(item)?.Damage ?? 16f) + Math.Max(0, level - 1) * 2,
    };

    private void ShowInventory(bool backpack = false)
    {
        if (!_started || _activeCharacter is null) return;
        SetInventoryView(backpack); _overlay.Visible = false; RefreshInventoryPanel(); _inventoryPanel.Visible = true;
        _inventoryWorldDropTarget.Visible = true; _minimap.Visible = false; _fpsReadout.Visible = false; GetTree().Paused = true;
    }

    private void CloseInventory()
    {
        if (GetViewport().GuiIsDragging()) GetViewport().GuiCancelDrag();
        _inventoryPanel.Visible = false; _inventoryWorldDropTarget.Visible = false;
        _minimap.Visible = !InWorkshop; _fpsReadout.Visible = !InWorkshop; GetTree().Paused = false;
    }

    private void ShowTitle()
    {
        _titleScreen.Visible = true;
        _promptLabel.Text = string.Empty;
        SetGameplayUiVisible(false);
    }

    private void SetGameplayUiVisible(bool visible)
    {
        if (_potionBelt is not null) _potionBelt.Visible = visible;
        if (!visible && _statusIcons is not null) _statusIcons.Visible = false;
        if (!visible && _inventoryWorldDropTarget is not null) _inventoryWorldDropTarget.Visible = false;
        if (_root.GetNodeOrNull<Control>("TopHud") is Control topHud)
        {
            topHud.Visible = visible;
            topHud.Position = new Vector2(18, 14);
            topHud.Size = new Vector2(350, 140);
            _manaRow.Visible = visible;
            if (topHud.FindChild("Header", true, false) is Control header) header.Visible = visible;
            if (topHud.FindChild("Objective", true, false) is Control objective) objective.Visible = visible;
        }
        // The shared status frame owns location, level and controls on every floor.
        _campSign.Hide();
        if (_fpsReadout is not null) _fpsReadout.Visible = visible && !InWorkshop;
        if (!visible)
        {
            _attributeNotice.Hide();
            _campRoutes.Hide();
            _targetPanel.Hide();
        }
        _minimap.Visible = visible && !InWorkshop;
        _promptPanel.Visible = false;
    }

    private void BuildHud()
    {
        _campSign = Panel("CampSign", new Vector2(16,14), new Vector2(230,52), new Color(.06f,.10f,.09f,.36f), Colors.Transparent);
        var campMargin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        campMargin.AddThemeConstantOverride("margin_left", 12);
        campMargin.AddThemeConstantOverride("margin_top", 4);
        _campSign.AddChild(campMargin);
        var campLines = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        campLines.AddThemeConstantOverride("separation", 0);
        campMargin.AddChild(campLines);
        campLines.AddChild(Txt("Larkspur Camp", 16, new Color("#fff1bc")));
        campLines.AddChild(Txt("East trail · D     World map · M", 10, new Color("#d5e4c9")));
        _root.AddChild(_campSign);
        var top = Panel("TopHud", new Vector2(18, 14), new Vector2(350, 140), new Color(.025f, .035f, .04f, .26f), Colors.Transparent);
        top.MouseFilter = Control.MouseFilterEnum.Ignore;
        _vitals = top;
        _root.AddChild(top);
        var rowMargin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        rowMargin.AddThemeConstantOverride("margin_left", 12); rowMargin.AddThemeConstantOverride("margin_right", 12);
        rowMargin.AddThemeConstantOverride("margin_top", 6); rowMargin.AddThemeConstantOverride("margin_bottom", 6);
        top.AddChild(rowMargin);
        var rows = new VBoxContainer { Name = "Rows", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        rowMargin.AddChild(rows);
        var header = new HBoxContainer { Name = "Header", CustomMinimumSize = new Vector2(324, 22) };
        _floorLabel = OutlinedHudText("FLOOR 00 · ENTRANCE", 11, new Color("#f0cf83")); _floorLabel.CustomMinimumSize = new Vector2(184, 22);
        _heroLabel = OutlinedHudText("Wanderer · Lv 1", 10, new Color("#e5e1d3")); _heroLabel.Name = "HeroLevel"; _heroLabel.CustomMinimumSize = new Vector2(140, 22); _heroLabel.AutowrapMode = TextServer.AutowrapMode.Off; _heroLabel.ClipText = true;
        _heroLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        header.AddChild(_floorLabel); header.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }); header.AddChild(_heroLabel); rows.AddChild(header);
        _objectiveLabel = OutlinedHudText("Reach the first stair.", 10, new Color("#d0d7cc")); _objectiveLabel.Name = "Objective"; _objectiveLabel.CustomMinimumSize = new Vector2(324, 22); _objectiveLabel.Size = new Vector2(324, 22); rows.AddChild(_objectiveLabel);
        var hpRow = new HBoxContainer { CustomMinimumSize = new Vector2(324, 16) };
        var hpName = OutlinedHudText("HP", 10, new Color("#f1a1a4")); hpName.Name = "HpLabel"; hpName.CustomMinimumSize = new Vector2(64, 16); hpRow.AddChild(hpName);
        _hpBar = Progress("HP", new Color("#d45e66")); _hpBar.Name = "HpBar"; _hpBar.CustomMinimumSize = new Vector2(0, 12); _hpBar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; hpRow.AddChild(_hpBar);
        _hpValue = OutlinedHudText("70 / 70", 9, new Color("#e7dbd3")); _hpValue.Name = "HpValue"; _hpValue.CustomMinimumSize = new Vector2(64, 16); _hpValue.HorizontalAlignment = HorizontalAlignment.Right; hpRow.AddChild(_hpValue); rows.AddChild(hpRow);
        var staminaRow = new HBoxContainer { CustomMinimumSize = new Vector2(324, 16) };
        var staminaName = OutlinedHudText("AP", 10, new Color("#e5cc8a")); staminaName.Name = "StaminaLabel"; staminaName.TooltipText = T("STAMINA"); staminaName.CustomMinimumSize = new Vector2(64, 16); staminaRow.AddChild(staminaName);
        _staminaBar = Progress("STAMINA", new Color("#d2ae69")); _staminaBar.Name = "StaminaBar"; _staminaBar.CustomMinimumSize = new Vector2(0, 12); _staminaBar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; staminaRow.AddChild(_staminaBar);
        _staminaValue = OutlinedHudText("100 / 100", 9, new Color("#e7dbd3")); _staminaValue.Name = "StaminaValue"; _staminaValue.CustomMinimumSize = new Vector2(64, 16); _staminaValue.HorizontalAlignment = HorizontalAlignment.Right; staminaRow.AddChild(_staminaValue); rows.AddChild(staminaRow);
        rows.AddChild(BuildManaRow());

        AddExperienceRow(rows);

        _promptPanel = Panel("Prompt", new Vector2(-258, 294), new Vector2(240, 72), new Color(0.06f, 0.08f, 0.09f, 0.94f), new Color("#8b744d"));
        _promptPanel.AnchorLeft = 1; _promptPanel.AnchorRight = 1; _root.AddChild(_promptPanel); _promptPanel.Visible = false;
        var promptFrame = _promptPanel.GetThemeStylebox("panel");
        promptFrame.ContentMarginLeft = promptFrame.ContentMarginRight = 9;
        _promptLabel = Txt("", 11, new Color("#f3dda7")); _promptLabel.Position = new Vector2(8, 4); _promptLabel.Size = new Vector2(224, 64); _promptLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart; _promptPanel.AddChild(_promptLabel);

        _toastPanel = Panel("MessageToast", new Vector2(-220, -94), new Vector2(440, 48), new Color(0.055f, 0.075f, 0.09f, 0.88f), new Color("#5b746b"));
        _toastPanel.AnchorLeft = 0.5f; _toastPanel.AnchorRight = 0.5f; _toastPanel.AnchorTop = 1; _toastPanel.AnchorBottom = 1; _root.AddChild(_toastPanel); _toastPanel.Visible = false;
        _toastLabel = Txt("", 9, new Color("#e3ddca")); _toastLabel.Position = new Vector2(10, 4); _toastLabel.Size = new Vector2(420, 40); _toastLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart; _toastPanel.AddChild(_toastLabel);
        _toastTimer = new Godot.Timer { Name = "MessageTimeout", OneShot = true, WaitTime = 4.5 };
        _toastPanel.AddChild(_toastTimer);
        _toastTimer.Timeout += HideMessage;

    }

    private Control BuildTitleScreen()
    {
        var dim = new Control { Name = "TitleScreen", AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Stop, ClipContents = true };
        var art = new TextureRect { Name = "ThresholdArt", Texture = GD.Load<Texture2D>("res://Assets/Art/Interface/ThresholdPixel.png"),
            AnchorRight = 1, AnchorBottom = 1, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.AddChild(art);
        var shadow = new ColorRect { AnchorLeft = .786f, AnchorRight = .786f, AnchorTop = .86f, AnchorBottom = .86f,
            OffsetLeft = -26, OffsetRight = 26, OffsetTop = -6, OffsetBottom = 4,
            Color = new Color("#050d14ab"), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.AddChild(shadow);
        var titleHero = new TextureRect { Name = "ThresholdAdventurer",
            Texture = new AtlasTexture { Atlas = GD.Load<Texture2D>("res://Assets/Art/SwordReference/lpc_idle.png"),
                Region = new Rect2(46, 128 * 3 + 46, 36, 50), FilterClip = true },
            AnchorLeft = .786f, AnchorRight = .786f, AnchorTop = .86f, AnchorBottom = .86f,
            OffsetLeft = -36, OffsetRight = 36, OffsetTop = -100, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore,
            SelfModulate = new Color("#d6c5ab") };
        dim.AddChild(titleHero);
        var titleWash = new ColorRect { AnchorRight = 0.51f, AnchorBottom = 1, Color = new Color(0.012f, 0.025f, 0.035f, 0.34f), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.AddChild(titleWash);
        var stack = new VBoxContainer { Position = new Vector2(40, -240), Size = new Vector2(460, 480), AnchorTop = 0.5f, AnchorBottom = 0.5f, Alignment = BoxContainer.AlignmentMode.Center, Theme = PixelTheme(), MouseFilter = Control.MouseFilterEnum.Stop };
        dim.AddChild(stack);
        var title = Txt("ABYSSAL LEGACY", 36, new Color("#f2cc86"), true);
        title.AddThemeColorOverride("font_shadow_color", new Color("#543731"));
        title.AddThemeConstantOverride("shadow_offset_y", 3);
        stack.AddChild(title);
        var subtitle = Txt("THE CHARACTER MAY DIE.  THE WORLD REMEMBERS.", 10, new Color("#b5c3bd")); subtitle.HorizontalAlignment = HorizontalAlignment.Center; stack.AddChild(subtitle);
        var story = Txt("The sealed stair descends beneath a lost civilization.\nEvery life leaves a mark the labyrinth will keep.", 13, new Color("#e0e5dc")); story.HorizontalAlignment = HorizontalAlignment.Center; story.AutowrapMode = TextServer.AutowrapMode.WordSmart; stack.AddChild(story);
        _titleNewWorldGroup = new VBoxContainer { Theme = PixelTheme(), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _titleNewWorldGroup.AddChild(Txt("NAME YOUR WANDERER", 11, new Color("#c5aa70"), true));
        _nameInput = new LineEdit { PlaceholderText = T("Wanderer"), Text = T("Wanderer"), CustomMinimumSize = new Vector2(350, 42), MaxLength = 18, Alignment = HorizontalAlignment.Center };
        _titleNewWorldGroup.AddChild(_nameInput);
        var begin = new Button { Text = "DESCEND INTO THE MAZE", CustomMinimumSize = new Vector2(350, 50), FocusMode = Control.FocusModeEnum.All };
        StyleButton(begin, new Color("#665333")); begin.Pressed += () => StartNewWorld(_nameInput.Text); _titleNewWorldGroup.AddChild(begin);
        stack.AddChild(_titleNewWorldGroup);
        _titleContinueButton = new Button { Name = "Continue", Text = "CONTINUE", CustomMinimumSize = new Vector2(350, 50), FocusMode = Control.FocusModeEnum.All };
        StyleButton(_titleContinueButton, new Color("#665333")); _titleContinueButton.Pressed += ContinueFromTitle; stack.AddChild(_titleContinueButton);
        _visitCampButton = new Button { Name = "VisitCamp", Text = "VISIT THE CAMP", CustomMinimumSize = new Vector2(350,34) };
        StyleButton(_visitCampButton, new Color("#354c43")); _visitCampButton.Pressed += StartCampVisit; stack.AddChild(_visitCampButton);
        var creative = new Button { Name = "CreativeTownButton", Text = T("CREATIVE TOWN"), CustomMinimumSize = new Vector2(350, 36) };
        StyleButton(creative, new Color("#44634c"));
        creative.Pressed += () => Callable.From(OpenCreativeTown).CallDeferred();
        stack.AddChild(creative);
        var lpc = SettingsControl("TitleLpcTrials", WorkshopLpcTitle(),
            () => Callable.From(OpenWorkshopLpcTrials).CallDeferred());
        lpc.FocusMode = Control.FocusModeEnum.All;
        StyleButton(lpc, new Color("#3e514e"));
        stack.AddChild(lpc);
        var controls = Txt("WASD  Move     R  Run     LMB  Strike     RMB  Guard     SPACE  Dodge\nE  Interact     Q  Potion     C  Camp     I  Attributes     B  Backpack     TAB  Map", 10, new Color("#afbeb8")); controls.HorizontalAlignment = HorizontalAlignment.Center; stack.AddChild(controls);
        ConfigureTitleActions();
        return dim;
    }

    private void ConfigureTitleActions()
    {
        var persistence = GetNodeOrNull<WorldPersistenceBridge>("PersistenceBridge");
        bool canContinue = persistence?.HasUsableSave() ?? false;
        _titleContinueButton.Visible = canContinue;
        _titleNewWorldGroup.Visible = !canContinue;
        _visitCampButton.Visible = canContinue;
    }

    private void StartCampVisit()
    {
        _visitingCamp = true;
        GetNode<WorldPersistenceBridge>("PersistenceBridge").SaveOnExit = false;
        StartNewWorld(T("Wanderer"));
    }

    private void LeaveCampVisit()
    {
        _started = false;
        ClearLevelNodes();
        _visitingCamp = false;
        _audio.SetCamp(false);
        _toastPanel.Visible = false;
        GetNode<WorldPersistenceBridge>("PersistenceBridge").SaveOnExit = true;
        ConfigureTitleActions();
        ShowTitle();
    }

    private void ContinueFromTitle()
    {
        var snapshot = GetNodeOrNull<WorldPersistenceBridge>("PersistenceBridge")?.LoadSnapshot();
        if (snapshot is null)
        {
            ShowMessage(T("No usable save was found."));
            ConfigureTitleActions();
            return;
        }

        ApplySnapshot(snapshot, rerollSurface: true);
        if (_deathHandled || _floor == 0)
        {
            RequestSnapshot();
            return;
        }

        bool upgraded = UpgradeLegacyFirstFloor(_floor);
        if (!upgraded)
        {
            if (!_floorProgress.TryGetValue(_floor, out var progress) || progress.Stable)
            {
                RequestSnapshot();
                return;
            }
            LeaveCurrentFloor();
        }
        BuildFloor(_floor, true);
        if (_activeCharacter is not null && _player is not null) _activeCharacter.Position = _player.GlobalPosition;
        ResumeRaidIfNeeded();
        RequestSnapshot();
        if (upgraded) ShowFirstFloorUpgrade();
        else ShowMessage(Bilingual("The unfinished floor reshapes around you.", "這座未完成的地城已重新生成。"));
    }

    private Control BuildOverlay()
    {
        var dim = new ColorRect { Name = "Overlay", Color = new Color(0.025f, 0.035f, 0.045f, 0.64f), AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Stop };
        var card = Panel("OverlayCard", new Vector2(-290, -205), new Vector2(580, 410), new Color(0.045f, 0.058f, 0.067f, 0.985f), new Color("#a08655"));
        card.AnchorLeft = 0.5f; card.AnchorTop = 0.5f; card.AnchorRight = 0.5f; card.AnchorBottom = 0.5f; dim.AddChild(card);
        var stack = new VBoxContainer { Position = new Vector2(28, 22), Size = new Vector2(524, 366), Alignment = BoxContainer.AlignmentMode.Center };
        card.AddChild(stack);
        _overlayTitle = Txt("", 23, new Color("#efce83"), true); stack.AddChild(_overlayTitle);
        _overlayBody = Txt("", 13, new Color("#d3d9d1")); _overlayBody.AutowrapMode = TextServer.AutowrapMode.WordSmart; _overlayBody.CustomMinimumSize = new Vector2(510, 82); stack.AddChild(_overlayBody);
        var listScroll = new ScrollContainer { CustomMinimumSize = new Vector2(510, 130), SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _overlayList = new VBoxContainer { CustomMinimumSize = new Vector2(500, 0), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        listScroll.AddChild(_overlayList); stack.AddChild(listScroll);
        _overlayAction = new Button { Text = "RETURN TO THE MAZE", CustomMinimumSize = new Vector2(320, 48) }; StyleButton(_overlayAction, new Color("#665333")); _overlayAction.Pressed += HideOverlay; stack.AddChild(_overlayAction);
        return dim;
    }

    /// <summary>Normal menu entry and deterministic smoke-test entry share this game start path.</summary>
    public void StartNewWorld(string requestedName) => StartWorld(requestedName, null);

    public void StartV5SurfaceForTesting(string requestedName) => StartWorld(requestedName, OverworldState.Create(WorldSeed, 5));
    public void StartLegacySurfaceForTesting(string requestedName) => StartWorld(requestedName, OverworldState.CreateLegacy(WorldSeed));

    public void StartRegionalSurfaceForTesting(string requestedName) => StartWorld(requestedName, OverworldState.CreateV2ForTesting(WorldSeed));

    public void StartContinentalSurfaceForTesting(string requestedName) => StartWorld(requestedName, OverworldState.CreateContinentalForTesting(WorldSeed));

    private void StartWorld(string requestedName, OverworldState? world)
    {
        string name = string.IsNullOrWhiteSpace(requestedName) ? "Wanderer" : requestedName.Trim();
        _worldId = Guid.NewGuid().ToString("N");
        _overworld = world;
        _surfaceEnemyWounds.Clear();
        _monsterMemory.Clear();
        _overworldSeconds = SurfaceMorning;
        _characters.Clear(); _chronicle.Clear(); _floorProgress.Clear(); _graves.Clear(); _persistentMarkers.Clear(); _collectedItemIds.Clear(); _deadEnemyIds.Clear();
        _rolledWeapons.Clear();
        _bases.Clear(); _activeRaidEnemyIds.Clear(); _clericRecruited = false; _resurrectionRiteKnown = false; _raidCountdown = -1; _raidWarningSent = false; _raidActive = false; _raidWaveIndex = 0;
        _highestFloor = 1; _completionRecorded = false; _potionCount = 3; _deathHandled = false;
        _activeCharacter = CreateCharacter(name, 1); _characters.Add(_activeCharacter);
        _chronicle.Add(new ChronicleEntry(0, "WorldFounded", $"{name} stepped into the maze. A new legacy begins."));
        _floor = 0; _started = true; _titleScreen.Visible = false; SetGameplayUiVisible(true); _campMapOpen = false;
        BuildFloor(0, true); _activeCharacter.Position = _player!.GlobalPosition; UpdateHud(); RequestSnapshot();

    }

    private WorldCharacter CreateCharacter(string name, int number)
    {
        var rng = new Random(WorldSeed ^ (number * 7331));
        const float maxHp = 74;
        return new WorldCharacter { Id = $"character-{number:D3}", Name = name, Alive = true, MaxHp = maxHp, Hp = maxHp,
            Mana = HeroStats.Mana(HeroStats.StartingAttribute), Damage = 16, Level = 1, Xp = 0, XpNext = 40,
            Talent = rng.Next(0, 2) == 0 ? "Iron Will" : "Keen Edge", Equipment = new Dictionary<string, string>(StringComparer.Ordinal) { ["weapon"] = "Rustbound Sword" },
            Inventory = { "Healing Draught", "Healing Draught", "Healing Draught", "Timber", "Timber", "Timber", "Timber", "Timber", "Timber", "Timber", "Timber", "Timber", "Timber", "Stone", "Stone", "Stone", "Stone" } };
    }

    private static Texture2D EastTrailArrowTexture()
    {
        if (_eastTrailArrowTexture is not null) return _eastTrailArrowTexture;

        using var image = Image.CreateEmpty(26, 32, false, Image.Format.Rgba8);
        // Rounded walnut inset with a single high-contrast east arrow.
        // Cover the house and both ivy glyphs, leaving the carved rim.
        var edge = new Color("#945332");
        var walnut = new Color("#583328");
        var amber = new Color("#e8ad4f");
        var ivory = new Color("#fff2ba");
        for (int y = 6; y <= 15; y++)
        {
            int inset = Math.Max(0, Math.Max(8 - y, y - 13));
            for (int x = 3 + inset; x <= 22 - inset; x++)
            {
                bool rim = y is 6 or 15 || x == 3 + inset || x == 22 - inset;
                bool shaft = x >= 6 && x <= 14 && y is 10 or 11;
                bool point = x >= 14 && x <= 19 - Math.Abs(y - 10) && y >= 7 && y <= 13;
                image.SetPixel(x, y, shaft || point ? (y <= 10 ? ivory : amber) : rim ? edge : walnut);
            }
        }
        return _eastTrailArrowTexture = ImageTexture.CreateFromImage(image);
    }

    private void BuildFloor(int floor, bool preserveFloorRecord, Vector2? restoredPosition = null,
        bool relocateSurfaceRecords = false)
    {
        _floor = Mathf.Clamp(floor, 0, MaxFloor);
        _campMapOpen = false;
        _audio.SetCamp(_floor == 0);
        SetGameplayUiVisible(true);
        _highestFloor = Math.Max(_highestFloor, Math.Min(MaxFloor, Math.Max(1, _floor)));
        ClearLevelNodes();
        _promptLabel.Text = string.Empty;
        _promptPanel.Visible = false;
        _worldRoot = CreateWorldRoot();
        if (!_floorProgress.ContainsKey(_floor)) _floorProgress[_floor] = new FloorProgress();
        _floorSeed = ResolveFloorSeed(_floor, _floorProgress[_floor]);
        int generationScheme = _floorProgress[_floor].GenerationScheme;
        _dungeon = new DungeonWorld
        {
            Name = "DungeonWorld", ZIndex = -10, InitialSeed = _floorSeed, InitialFloor = _floor,
            UseCatacombArt = _floor == 1,
            UseOverworldSurface = OnSurface,
            InitialGenerationScheme = generationScheme,
        };
        _worldRoot.AddChild(_dungeon);
        Vector2 playerStart = _dungeon.GetSpawnPosition();
        if (relocateSurfaceRecords && OnSurface) RelocateSurfaceRecords(playerStart);
        if (restoredPosition is { } savedPosition && !OnSurface)
            playerStart = _dungeon.Rehome(savedPosition);
        BuildPlayer(playerStart, campArt: _floor == 0, OnPlayerDied);
        var floorCamera = _player!.GetNodeOrNull<Camera2D>("Camera2D");
        if (floorCamera is not null)
        {
            floorCamera.Zoom = _floor == 0 ? new Vector2(0.76f, 0.76f) : Vector2.One;
            floorCamera.PositionSmoothingEnabled = false;
            floorCamera.LimitLeft = 0;
            floorCamera.LimitTop = 0;
            floorCamera.LimitRight = DungeonWorld.MapWidth * DungeonWorld.TileSize;
            floorCamera.LimitBottom = DungeonWorld.MapHeight * DungeonWorld.TileSize;
            if (_floor == 0) SunlitCamp.SetCamera(floorCamera, _dungeon.GetSpawnPosition());
            ApplyCampaignCameraZoom(floorCamera, _floor == 0 ? 1.18f : 1f,
                new Rect2(floorCamera.LimitLeft, floorCamera.LimitTop,
                    floorCamera.LimitRight - floorCamera.LimitLeft, floorCamera.LimitBottom - floorCamera.LimitTop));
        }
        var progressForMap = _floorProgress[_floor];
        if (progressForMap.ExploredCells.Count > 0) _dungeon.SetExploredCells(progressForMap.ExploredCells);
        _minimap.Configure(_dungeon, _player);
        if (_floor == 0)
        {
            var keeper = SpawnMarker("entrance-guide", "guide", "Ilyra", "Keeper · remembers every descent.",
                _dungeon.GetSpawnPosition() + SunlitCamp.KeeperOffset, "");
            SunlitCamp.Dress(_worldRoot, _dungeon, _player, keeper);
            SpawnCampMerchant();
            if (OnSurface)
            {
                Vector2 signFoot = _dungeon.GetSpawnPosition() + new Vector2(232, -24);
                var board = new StaticBody2D
                {
                    Name = "EastTrailSignPost", Position = signFoot, CollisionLayer = 1, CollisionMask = 0,
                };
                var boardArt = GD.Load<Texture2D>("res://Assets/Art/Overworld/Regions/village_sign.png");
                board.AddChild(new Sprite2D
                {
                    Texture = boardArt, Offset = Vector2.Up * boardArt.GetHeight() * .5f,
                    Scale = Vector2.One * SunlitCamp.PixelScale, TextureFilter = TextureFilterEnum.Nearest,
                    Material = OverworldRegionVisual.TravelerMaterial,
                });
                board.AddChild(new Sprite2D
                {
                    Name = "EastTrailArrow", Texture = EastTrailArrowTexture(),
                    Offset = Vector2.Up * boardArt.GetHeight() * .5f,
                    Scale = Vector2.One * SunlitCamp.PixelScale, TextureFilter = TextureFilterEnum.Nearest,
                    Material = OverworldRegionVisual.TravelerMaterial,
                });
                board.AddChild(new CollisionShape2D
                {
                    Position = Vector2.Up * 5f, Shape = new RectangleShape2D { Size = new Vector2(14f, 12f) },
                });
                _worldRoot.AddChild(board);
            }
        }
        else if (_floor == 1)
            CatacombArt.Dress(_worldRoot, _dungeon, _player);
        else
            ChamberArt.Dress(_worldRoot, _dungeon, _player);

        if (_portalNetworkActive && _floor <= _highestFloor)
            SpawnMarker($"waystone-{_floor}", "waystone", "Waystone Network", "Travel to a discovered layer. Time and combat are paused during transit.", _dungeon.GetSpawnPosition() + new Vector2(-34, 22), PortalIcon);
        if (_floor > 0)
            SpawnMarker($"recall-{_floor}", "recall", "Recall to Camp", "Return to the entrance. Unfinished floors are reshaped when you leave.", _dungeon.GetSpawnPosition() + new Vector2(0, 3 * DungeonWorld.TileSize), PortalIcon);
        SpawnMarker($"stair-{_floor}", _floor == 4 ? "portal" : "exit", _floor == 4 ? "Ancient Waystone" : _floor == 0 ? "Eastern Stair" : "Descending Arch",
            _visitingCamp ? "Return to the title screen." : "Press E to descend. Unfinished floors regenerate on return.", _dungeon.GetDescentPosition(), _floor == 0 ? "" : PortalIcon);
        InitializeSurface(restoredPosition);
        if (OnSurface)
        {
            _minimap.ConfigureSurface(SurfaceState, _surfaceCell ?? SurfaceState.Camp,
                SurfaceChartPosition(_player.GlobalPosition));
            _minimap.Visible = !InWorkshop && !(_inventoryPanel?.Visible ?? false);
        }
        foreach (var grave in _graves.Where(x => x.Floor == _floor)) grave.Position = RehomeCampaignPoint(grave.Position);
        foreach (var mark in _persistentMarkers.Where(x => x.Floor == _floor)) mark.Position = RehomeCampaignPoint(mark.Position);
        bool createdChest = EnsureTreasureChest();
        foreach (var camp in _bases.Where(x => x.Floor == _floor))
        {
            camp.Position = RehomeCampaignPoint(camp.Position, 3);
            camp.RoomId = _dungeon.GetRoomIdAt(DungeonWorld.WorldToCell(camp.Position));
        }
        SpawnBaseProjection();
        if (_floor == 3 && !_persistentMarkers.Any(x => x.Id == "cleric-encounter" && x.Used))
            SpawnMarker("cleric-encounter", "cleric", "Mara", "Sister Mara studies a pale resurrection sigil.", _dungeon.GetSpawnPosition() + new Vector2(52, 44), "");
        if (_floor == 2 && !_persistentMarkers.Any(x => x.Id == "survivor-encounter" && x.Used))
            SpawnMarker("survivor-encounter", "survivor", "Trapped Survivor", "A survivor signals from behind a crude goblin cage.", _dungeon.GetSpawnPosition() + new Vector2(48, -44), "");
        if (_floor == 4 && !_portalNetworkActive)
            SpawnMarker("waystone-awakening", "waystone_awake", "Dormant Waystone", "Awaken this ancient transit rune. It links only places you have reached.", _dungeon.GetSpawnPosition() + new Vector2(48, 14), PortalIcon);
        SpawnObjectiveMarkers();
        if (_floor is >= 1 and <= 4) SpawnFloorEnemies(createdChest);
        else if (_floor == 5)
        {
            SpawnGuardian();
            if (createdChest) KeepTreasureChestClearOfEnemies();
        }
        SpawnPersistentMarkers();
        SpawnExpeditionShrines();
        if (_floor == 5 && !_collectedItemIds.Contains("abyssal-core") && _floorProgress.TryGetValue(5, out var done) && done.BossDefeated)
            SpawnMarker("abyssal-core", "relic", "Abyssal Core", "A warm fragment of the guardian's heart.", _dungeon.GetExitPosition() + new Vector2(0, 34), RelicIcon);
        if (preserveFloorRecord && !_floorProgress.ContainsKey(_floor)) _floorProgress[_floor] = new FloorProgress();
        // Publish the assembled floor at its real spawn before the next render.
        // Camera2D's automatic activation can happen before the map and limits are ready.
        if (floorCamera is not null)
        {
            floorCamera.MakeCurrent();
            floorCamera.ResetSmoothing();
            floorCamera.ForceUpdateScroll();
        }
        UpdateHud();
    }

    private void BuildPlayer(Vector2 spawn, bool campArt, HealthComponent.DiedEventHandler onDeath)
    {
        _player = GD.Load<PackedScene>("res://Actors/Player.tscn")!.Instantiate<Node2D>();
        _player.Name = "Player"; _player.Position = spawn;
        var heroArt = _player.GetNode<RpgMakerCharacterAnimator>("RpgMakerCharacterAnimator");
        heroArt.UseLpcWarrior = true;
        heroArt.AppearanceStyleId = _heroAppearanceStyle;
        heroArt.UseCampRhythm = campArt;
        if (campArt)
        {
            var body = _player.GetNode<AnimatedSprite2D>("RpgMakerSprite");
            ((PlayerCombatController)_player).WorldUnit = SurfaceActorUnit;
            _player.GetNode<CollisionShape2D>("CollisionShape2D").Scale = Vector2.One * SurfaceActorUnit;
            body.Position = new Vector2(0, -37 * SurfaceActorUnit);
            body.Scale = Vector2.One * (SunlitCamp.PixelScale * SurfaceActorUnit);
        }
        else
        {
            // A 1.5x source-pixel scale maps to two display pixels at the 1280px
            // output size. The closer camera keeps the dungeon framing at about 20 tiles.
            var body = _player.GetNode<AnimatedSprite2D>("RpgMakerSprite");
            body.Position = new Vector2(0, -32);
            body.Scale = Vector2.One * 1.5f;
            body.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        }
        _worldRoot!.AddChild(_player);
        _combat = _player as PlayerCombatController;
        _playerCreatureAnimator = _player.GetNode<RpgMakerCharacterAnimator>("RpgMakerCharacterAnimator");
        _playerAnimator = null;
        if (_combat is not null)
        {
            _combat.RunMode = _runMode;
            _combat.GuardImpact += () => _audio.Sound("ShieldBlock");
            _combat.AttackReleased += () =>
            {
                if (heroArt.WorkshopLpcId is not null)
                {
                    _audio.Attack(thrust: heroArt.CurrentWorkshopLpcBehavior is WorkshopLpcBehavior.Bow
                        or WorkshopLpcBehavior.Hoe or WorkshopLpcBehavior.FishingRod);
                    return;
                }
                string? weapon = _activeCharacter?.Equipment.GetValueOrDefault("weapon");
                if (string.IsNullOrEmpty(weapon)) return;
                weapon = BaseItemName(weapon);
                bool oneHandedSlash = weapon.Contains("one-hand", StringComparison.OrdinalIgnoreCase) || weapon.Contains("sword", StringComparison.OrdinalIgnoreCase);
                bool thrust = !oneHandedSlash && (weapon.Contains("rapier", StringComparison.OrdinalIgnoreCase) || weapon.Contains("spear", StringComparison.OrdinalIgnoreCase) || weapon.Contains("lance", StringComparison.OrdinalIgnoreCase) || weapon.Contains("thrust", StringComparison.OrdinalIgnoreCase));
                _audio.Attack(thrust);
            };
            _combat.AttackHit += (target, damage, point) => { _audio.Sound("HitEnemy"); TrackLastTarget(target); RecoverResourcesOnHit(); };
            _combat.DodgeStarted += direction => _audio.Sound("Step");

        }
        _playerHealth = _player.GetNode<HealthComponent>("Health");
        ApplyLoadoutAppearance();
        ApplyCharacterStats(refillStamina: true);
        _playerHealth.Restore(_activeCharacter?.Hp ?? 70, _activeCharacter?.EffectiveMaxHp ?? 70);
        _playerHealth.HealthChanged += OnPlayerHealthChanged;
        _playerHealth.Damaged += (amount, kind, source, current) => { if (kind != "blocked") ShowPlayerImpact(amount, source); };
        _playerHealth.Died += killer => { if (_playerCreatureAnimator is not null) { _playerCreatureAnimator.ProcessMode = ProcessModeEnum.Always; _playerCreatureAnimator.PlayAction("death"); } };
        _playerHealth.Died += onDeath;
        if (_combat is not null) _combat.StaminaChanged += OnStaminaChanged;
    }

    private int ResolveFloorSeed(int floor, FloorProgress progress) =>
        FloorGenerationSeed.Resolve(WorldSeed, floor, progress.GenerationIndex, progress.SeedScheme);

    private int ResolvePlacementSeed(int legacyFloorSalt, int newSeedSalt) =>
        _floorProgress.TryGetValue(_floor, out var progress) && progress.SeedScheme < 2
            ? WorldSeed ^ (_floor * legacyFloorSalt)
            : _floorSeed ^ newSeedSalt;

    private void ClearLevelNodes()
    {
        _pickupRetryAfter.Clear();
        _targetUntil = 0;
        _latestTargetActor = null;
        _latestTarget = null;
        _targetPanel.Hide();
        _emberRequested = false;
        _emberCooldown = 0;
        // Detach now so the old camera, lights and physics bodies leave the live scene.
        // Release their resources at the end of the frame, after new floor assembly.
        if (_worldRoot is { } oldWorld && GodotObject.IsInstanceValid(oldWorld))
        {
            oldWorld.QueueFree();
            oldWorld.GetParent()?.RemoveChild(oldWorld);
        }
        ResetSurfaceProjection();
        _worldRoot = null; _dungeon = null; _player = null; _playerHealth = null; _combat = null; _nearestMarker = null;
        _mimicEncounter = null;
        _playerAnimator = null; _playerCreatureAnimator = null; _enemyAnimators.Clear(); _creatureAnimators.Clear(); _bossSprite = null; _raidTarget = null; _raidTargetHealth = null;
    }

    private readonly List<WorldMarker> _worldMarkers = [];
    private readonly List<WorldMarker> _touchLoot = [];

    private Node2D CreateWorldRoot()
    {
        var world = new Node2D { Name = "World", ProcessMode = ProcessModeEnum.Pausable, YSortEnabled = true };
        world.ChildEnteredTree += node =>
        {
            WatchKillableNpc(node);
            if (node is not WorldMarker marker) return;
            _worldMarkers.Add(marker);
            if (IsTouchLoot(marker.Kind)) _touchLoot.Add(marker);
        };
        world.ChildExitingTree += node =>
        {
            UnwatchKillableNpc(node);
            if (node is not WorldMarker marker) return;
            _worldMarkers.Remove(marker);
            if (IsTouchLoot(marker.Kind)) _touchLoot.Remove(marker);
        };
        AddChild(world);
        return world;
    }

    private WorldMarker SpawnMarker(string id, string kind, string name, string detail, Vector2 position, string icon,
        string? preferredHumanSheet = null, bool syncCampIdle = true)
    {
        var marker = new WorldMarker { Name = $"Marker_{id.Replace('-', '_')}" };
        string? humanSheet = preferredHumanSheet ?? HumanNpcVisual.SheetForMarker(kind);
        marker.Configure(id, kind, name, detail, humanSheet is null ? icon : "");
        marker.Position = position;
        if (IsTouchLoot(kind)) marker.Scale = Vector2.One * ActorUnit;
        marker.DrawRing = _floor != 0 || kind is not ("guide" or "merchant" or "exit");
        if (humanSheet != null)
        {
            var actor = HumanNpcVisual.Create(humanSheet, _playerCreatureAnimator!, syncCampIdle);
            marker.AddChild(actor);
            marker.LabelOffsetY = actor.NameplateHeight;
        }
        _worldRoot!.AddChild(marker);
        if (humanSheet != null) marker.ZIndex = 0;
        marker.SetLanguage(_traditionalChinese); return marker;
    }

    private void SpawnPersistentMarkers()
    {
        foreach (var item in _persistentMarkers.Where(x => x.Floor == _floor && !x.Used && !_collectedItemIds.Contains(x.Id)))
        {
            var marker = SpawnMarker(item.Id, item.Kind, item.Name, item.Detail, item.Position, item.IconPath);
            if (item.Kind == "gear") PresentGroundGear(marker);
            if (item.Kind == "dungeon_event") DressDungeonEvent(marker);
        }
        // Claimed chests and explored events retain their scenery in this instance.
        foreach (var item in _persistentMarkers.Where(x => x.Floor == _floor && x.Used && (x.Kind is "chest" or "dungeon_event")))
        {
            var marker = SpawnMarker(item.Id, item.Kind, item.Name, item.Detail, item.Position, item.IconPath);
            if (item.Kind == "dungeon_event") DressDungeonEvent(marker);
            marker.MarkUsed();
        }
        foreach (var grave in _graves.Where(x => x.Floor == _floor && !x.Recovered))
            SpawnGrave(grave);
    }

    /// <summary>Creates one seed-stable, layer-themed chest per dungeon floor and stores its location as world state.</summary>
    private bool EnsureTreasureChest()
    {
        if (_floor is < 1 or > 5 || _dungeon is null) return false;
        string id = $"treasure-chest-{_floor}";
        if (_persistentMarkers.Any(x => x.Id == id)) return false;

        var rng = new Random(WorldSeed ^ (_floor * 0x4C3A17));
        var availableRooms = Enumerable.Range(0, _dungeon.GetRoomCount())
            .Where(room => room != _dungeon.GetSpawnRoomId() && room != _dungeon.GetExitRoomId())
            .ToArray();
        if (availableRooms.Length == 0) return false;
        int room = availableRooms[rng.Next(availableRooms.Length)];
        var position = FindWalkablePointInRoom(rng, room, 180, new List<Vector2>());
        string title = $"Floor {_floor} Treasure Chest";
        string detail = "A sealed chest, its contents shaped by this layer. Press E to open.";
        _persistentMarkers.Add(new MarkerRecord(id, _floor, "chest", title, detail, position,
            WorldMarker.TreasureChestTexture, false));
        return true;
    }

    private void KeepTreasureChestClearOfEnemies()
    {
        var chest = _persistentMarkers.FirstOrDefault(x => x.Floor == _floor && x.Kind == "chest");
        if (chest is null || _dungeon is null || _worldRoot is null) return;
        var threats = _worldRoot.GetChildren().OfType<Node2D>()
            .Where(x => x.Name.ToString().StartsWith("enemy-", StringComparison.Ordinal) || x.Name.ToString() == "Abyssal Guardian")
            .ToArray();
        if (threats.All(x => x.GlobalPosition.DistanceTo(chest.Position) >= 68f)
            && _dungeon.IsWalkable(DungeonWorld.WorldToCell(chest.Position))) return;

        int roomId = _dungeon.GetRoomIdAt(DungeonWorld.WorldToCell(chest.Position));
        if (roomId < 0 || roomId == _dungeon.GetSpawnRoomId() || roomId == _dungeon.GetExitRoomId())
        {
            roomId = Enumerable.Range(0, _dungeon.GetRoomCount())
                .Where(x => x != _dungeon.GetSpawnRoomId() && x != _dungeon.GetExitRoomId())
                .OrderBy(x => _dungeon.GetRoomCenter(x).DistanceSquaredTo(chest.Position)).FirstOrDefault(-1);
        }
        if (roomId < 0) { chest.Position = _dungeon.GetSpawnPosition(); return; }

        var placed = threats.Select(x => x.GlobalPosition).ToList();
        var candidate = FindWalkablePointInRoom(new Random(WorldSeed ^ (_floor * 0x4C3A17) ^ 0x2A711), roomId, 180, placed);
        if (_dungeon.IsWalkable(DungeonWorld.WorldToCell(candidate))
            && threats.All(x => x.GlobalPosition.DistanceTo(candidate) >= 68f)) chest.Position = candidate;
    }

    private void SpawnFloorEnemies(bool createdChest)
    {
        if (!_floorProgress.TryGetValue(_floor, out var progress)) _floorProgress[_floor] = progress = new FloorProgress();
        var enemyScene = GD.Load<PackedScene>("res://Scenes/CombatEnemy.tscn"); if (enemyScene is null) return;
        // A quiet spawn room gives the player a few seconds to read the layer. The first foe is
        // then placed in that room itself, making the first combat immediate and easy to find.
        bool grownLayout = progress.GenerationScheme >= 3;
        int count = grownLayout ? Math.Clamp(_dungeon!.GetRoomCount() * 3 + 8, 38, MaxNormalFloorEnemies) : 25 + _floor * 2;
        var placementRng = new Random(ResolvePlacementSeed(5137, 0x5137));
        var placed = new List<Vector2>();
        var packAnchors = new Dictionary<int, Vector2>();
        var packRng = new Random(ResolvePlacementSeed(7183, 0x7183));
        var grownRooms = Enumerable.Range(0, _dungeon!.GetRoomCount())
            .Where(roomId => roomId != _dungeon.GetSpawnRoomId()).ToList();
        if (grownLayout)
            for (int i = grownRooms.Count - 1; i > 0; i--)
            {
                int j = placementRng.Next(i + 1);
                (grownRooms[i], grownRooms[j]) = (grownRooms[j], grownRooms[i]);
            }
        string enemyPrefix = FloorEnemyPrefix(_floor, progress);
        RelocateTrainedAmbushes(_floor, progress.GenerationIndex, enemyPrefix);
        foreach (int i in Enumerable.Range(0, count).Concat(ReturningMonsterSlots(enemyPrefix, count)))
        {
            string id = $"{enemyPrefix}{i}";
            int room = grownLayout
                ? i == 0 ? _dungeon.GetSpawnRoomId() : grownRooms[(i - 1) % grownRooms.Count]
                : (_dungeon.GetSpawnRoomId() + i * 7) % _dungeon.GetRoomCount();
            Vector2 position = i == 0
                ? _dungeon.GetSpawnPosition() + new Vector2(178, 20)
                : FindWalkablePointInRoom(placementRng, room, 160, placed);
            if (progress.GenerationScheme >= 4 && i > 0)
            {
                if (packAnchors.TryGetValue(room, out var anchor))
                    position = FindPackmate(packRng, room, anchor, placed) ?? position;
                else
                    packAnchors[room] = position;
            }
            placed.Add(position);
            string asset;
            if (_floorProgress[_floor].GenerationScheme < 3)
            {
                asset = _floor switch {
                    1 => i % 4 == 3 ? "goblin_archer" : "giant_rat",
                    2 => i % 3 == 1 ? "goblin_captain" : "goblin_archer",
                    3 => i % 4 == 2 ? "giant_rat" : "cave_spider",
                    _ => i % 5 == 4 ? "tomb_guardian" : i % 3 == 0 ? "skeleton_archer" : "skeleton_warrior"
                };
            }
            else
            {
                string[] roster = _floor switch {
                1 => new[] { "giant_rat", "giant_rat", "goblin_archer", "skeleton_warrior" },
                2 => new[] { "goblin_captain", "goblin_archer", "goblin_archer" },
                3 => new[] { "cave_spider", "cave_spider", "giant_rat" },
                _ => new[] { "tomb_guardian", "skeleton_archer", "skeleton_warrior", "skeleton_warrior" }
                };
                asset = _floor == 1 && i == 0 ? "giant_rat" : roster[placementRng.Next(roster.Length)];
            }
            // Every slot consumes the same placement and species rolls, even while vacant.
            if (_deadEnemyIds.Contains(id)) continue;
            if (_monsterMemory.TryGetValue(id, out var survivor)) asset = survivor.Species;
            var enemy = enemyScene.Instantiate<CharacterBody2D>(); enemy.Name = id; enemy.Position = position;
            bool isTombGuardian = asset == "tomb_guardian";
            AddCreatureVisual(enemy, asset);
            var health = enemy.GetNodeOrNull<HealthComponent>("Health");
            if (health is not null)
            {
                health.MaxHealth = health.CurrentHealth = DungeonEnemyBaseHealth(_floor);
                health.Died += killer => OnEnemyDied(id, enemy, killer);
            }
            if (enemy is EnemyCombatant ai)
            {
                ai.MoveSpeed = 58 + _floor * 4; ai.AttackDamage = 8 + _floor * 2.5f; ai.NoticeRange = EnemyNoticeRange(_floor);
                ai.TelegraphDuration = Math.Max(0.32f, 0.54f - _floor * 0.035f);
                ai.Cooldown = Math.Max(0.18f, 0.30f - _floor * 0.018f);
            }
            _worldRoot!.AddChild(enemy);
            // Give each layer a third readable combat behavior while keeping the familiar
            // creature roster and its matching action sheets. Configure after entering the
            // tree because EnemyCombatant selects its asset's default archetype in _Ready().
            if (enemy is EnemyCombatant variant)
            {
                bool heavyBite = (_floor is 1 or 3) && asset == "giant_rat" && i < MaxNormalFloorEnemies && i % 5 == 2;
                bool goblinRush = _floor == 2 && asset == "goblin_captain" && i % 4 == 2;
                bool chargingSkeleton = _floor == 4 && asset == "skeleton_warrior" && i % 5 == 3;
                string style = isTombGuardian ? "crypt_sweep" : heavyBite ? "rat_sweep" :
                    goblinRush ? "goblin_rush" : chargingSkeleton ? "skeleton_charge" : "";
                ConfigureEnemyVariant(variant, health, style);
            }
            // Keep the immediate opening encounter readable; the remaining foes use a
            // stable-ID elite roll after all floor-specific combat tuning has been applied.
            if (enemy is EnemyCombatant fighter)
            {
                string identity = survivor?.Identity ?? id;
                if (i is > 0 and < MaxNormalFloorEnemies)
                    ApplyEliteRoll(fighter, id, _floor, identity);
                RegisterMonster(fighter, id, asset, _floor, _floorSeed);
                if (asset != "giant_rat" && i % 5 == 3)
                    fighter.ConfigureContactDamage(fighter.AttackDamage * .52f, 0.9f);
            }
        }
        if (createdChest) KeepTreasureChestClearOfEnemies();
        SpawnDungeonEvents();
        SpawnDungeonMimic(enemyScene, progress, placed);
        SpawnDungeonSideEncounters(enemyScene, progress, placed);
    }

    private void SpawnGuardian()
    {
        var progress = _floorProgress.TryGetValue(5, out var p) ? p : (_floorProgress[5] = new FloorProgress()); if (progress.BossDefeated) return;
        var boss = GD.Load<PackedScene>("res://Scenes/CombatGuardian.tscn")?.Instantiate<CharacterBody2D>(); if (boss is null) return;
        boss.Name = "Abyssal Guardian"; boss.Position = _dungeon!.GetGuardianPosition();
        AddCreatureVisual(boss, "jade_colossus");
        if (boss.GetNodeOrNull<HealthComponent>("Health") is { } health)
        {
            health.MaxHealth = 330;
            health.CurrentHealth = 330;
            health.Died += killer =>
            {
                HandleMonsterDeath(boss, killer);
                OnBossDefeated(boss.GlobalPosition);
            };
        }
        _worldRoot!.AddChild(boss);
        if (boss is EnemyCombatant fighter)
            RegisterMonster(fighter, $"guardian-5-{progress.GenerationIndex}", "jade_colossus", 5, _floorSeed);
    }

    private void SpawnObjectiveMarkers()
    {
        var p = _floorProgress.TryGetValue(_floor, out var value) ? value : (_floorProgress[_floor] = new FloorProgress());
        int count = _floor switch { 1 => 3, 3 => 3, 4 => 3, _ => 0 };
        var placementRng = new Random(ResolvePlacementSeed(8219, 0x8219));
        var placed = new List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            string id = $"objective-{_floor}-{_floorProgress[_floor].GenerationIndex}-{i}";
            string kind = _floor switch { 1 => "cache", 3 => "fungus", _ => "altar" };
            string name = _floor switch { 1 => $"Survey Cache {i + 1}", 3 => "Luminous Mycena", _ => $"Reliquary {i + 1}" };
            string detail = _floor switch { 1 => "A room cache holds a rubbing of the old floor plan.", 3 => "Gather a living blue fungus for the cave survey.", _ => "Purify this cracked shrine. The dead are restless nearby." };
            Vector2 position = FindWalkablePoint(placementRng, 300, 150, placed);
            placed.Add(position);
            var objective = SpawnMarker(id, kind, name, detail, position, _floor == 4 ? GraveIcon : RelicIcon);
            if (_collectedItemIds.Contains(id) || (_floor == 4 && p.CleansedAltars.Contains(i)))
                objective.MarkUsed();
        }
    }

    private Vector2 FindWalkablePoint(Random rng, float minimumFromSpawn, float minimumSpacing, List<Vector2> placed)
    {
        if (_dungeon is null) return Vector2.Zero;
        var spawn = _dungeon.GetSpawnPosition();
        for (int attempt = 0; attempt < 500; attempt++)
        {
            int x = rng.Next(2, DungeonWorld.MapWidth - 2);
            int y = rng.Next(2, DungeonWorld.MapHeight - 2);
            if (!_dungeon.IsWalkable(new Vector2I(x, y))) continue;
            var point = new Vector2((x + 0.5f) * DungeonWorld.TileSize, (y + 0.5f) * DungeonWorld.TileSize);
            if (point.DistanceTo(spawn) < minimumFromSpawn) continue;
            if (_dungeon.GetExitPosition().DistanceTo(point) < 54) continue;
            if (placed.Any(existing => existing.DistanceTo(point) < minimumSpacing)) continue;
            return point;
        }
        // A safe, known-walkable pocket remains available if random spacing is too restrictive.
        return spawn + new Vector2(minimumFromSpawn, 0);
    }

    private Vector2? FindPackmate(Random rng, int roomId, Vector2 anchor, List<Vector2> placed)
    {
        var cell = DungeonWorld.WorldToCell(anchor);
        for (int attempt = 0; attempt < 20; attempt++)
        {
            var candidate = cell + new Vector2I(rng.Next(-2, 3), rng.Next(-2, 3));
            if (!_dungeon!.IsBuildableRoomFloor(candidate) || _dungeon.GetRoomIdAt(candidate) != roomId) continue;
            var point = DungeonWorld.CellCenter(candidate);
            if (point.DistanceSquaredTo(_dungeon.GetExitPosition()) < 120 * 120) continue;
            if (placed.Any(existing => existing.DistanceSquaredTo(point) < 80 * 80)) continue;
            return point;
        }
        return null;
    }

    private Vector2 FindWalkablePointInRoom(Random rng, int roomId, float minimumFromSpawn, List<Vector2> placed)
    {
        if (_dungeon is null) return Vector2.Zero;
        var room = _dungeon.GetRoomBounds(roomId);
        var spawn = _dungeon.GetSpawnPosition();
        for (int attempt = 0; attempt < 160; attempt++)
        {
            int x = rng.Next(room.Position.X + 2, room.End.X - 2);
            int y = rng.Next(room.Position.Y + 2, room.End.Y - 2);
            if (!_dungeon.IsWalkable(new Vector2I(x, y))) continue;
            var point = new Vector2((x + 0.5f) * DungeonWorld.TileSize, (y + 0.5f) * DungeonWorld.TileSize);
            if (point.DistanceTo(spawn) < minimumFromSpawn || point.DistanceTo(_dungeon.GetExitPosition()) < 120) continue;
            if (placed.Any(existing => existing.DistanceTo(point) < 110)) continue;
            return point;
        }
        return FindWalkablePoint(rng, minimumFromSpawn, 96, placed);
    }

    private void OnEnemyDied(string id, Node2D enemy, Node? killer, bool treasureReward = false,
        bool countsTowardFloorObjective = true)
    {
        if (!_deadEnemyIds.Add(id) || _activeCharacter is null) return;
        HandleMonsterDeath(enemy, killer);
        SpawnEncounterLoot(EncounterLootId(id), enemy.GlobalPosition, treasureWeapon: treasureReward);
        bool playerCredit = killer is null || killer == _player;
        if (_activeRaidEnemyIds.Remove(id))
        {
            if (playerCredit)
                foreach (string supply in new[] { "Timber", "Stone" })
                    if (!TryAddItemToBackpack(supply))
                        _bases.FirstOrDefault(x => x.Floor == _floor && x.Established)?.Storage.Add(supply);
            if (_activeRaidEnemyIds.Count == 0) ResolveRaid();
            _chronicle.Add(new ChronicleEntry(_chronicle.Count, "RaidEnemyDefeated", "A raider fell; supplies were recovered.")); RequestSnapshot(); return;
        }
        _activeCharacter.LastFloor = _floor;
        if (_floor == 2 && countsTowardFloorObjective)
        {
            var progress = _floorProgress[_floor];
            progress.ObjectiveCount++;
            UpdateFloorStability(_floor, progress);
        }
        if (playerCredit)
        {
            GainExperience(14 + _floor * 5);
            _chronicle.Add(new ChronicleEntry(_chronicle.Count, "EnemyDefeated", $"{_activeCharacter.Name} defeated a foe on Floor {_floor}."));
        }
        UpdateHud(); RequestSnapshot();
    }

    private void OnBossDefeated(Vector2 position)
    {
        var p = _floorProgress[5]; if (p.BossDefeated) return;
        p.BossDefeated = true; p.Stable = true; _completionRecorded = true;
        SpawnEncounterLoot($"guardian-5-{p.GenerationIndex}", position, treasureWeapon: true);
        GainExperience(110);
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "MvpGuardianDefeated", $"{_activeCharacter?.Name ?? "A wanderer"} defeated the Abyssal Guardian."));
        SpawnMarker("abyssal-core", "relic", "Abyssal Core", "A warm fragment of the guardian's heart.", _dungeon!.GetExitPosition() + new Vector2(0, 32), RelicIcon);
        ShowOverlay("THE FIRST DESCENT IS COMPLETE", "The Abyssal Guardian has fallen. Floor Five is fixed, the sixth stair sealed, and the world still open. Take the core or continue exploring.", "RETURN TO THE WORLD");
        RequestSnapshot();
    }

    private void OnPlayerDied(Node? killer)
    {
        if (_deathHandled || _activeCharacter is null) return;
        AwardMonsterKill(killer, MonsterVictimRole.Player);
        _deathHandled = true; _activeCharacter.Alive = false; _activeCharacter.Hp = 0; _activeCharacter.LastFloor = _floor;
        string id = $"grave-{_activeCharacter.Id}";
        string cause = DeathMessages.CauseId(killer?.GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator")?.AssetId, killer?.Name.ToString());
        var loot = _activeCharacter.Inventory.Concat(_activeCharacter.Equipment.Values).ToList();
        _activeCharacter.Equipment.Clear();
        var grave = new GraveRecord(id, _activeCharacter.Id, _activeCharacter.Name, _floor, _player?.GlobalPosition ?? Vector2.Zero, cause, loot, false); _graves.Add(grave);
        _activeCharacter.Inventory.Clear();
        SpawnGrave(grave);
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "CharacterDied",
            DeathMessages.Say("death.chronicle", false, _activeCharacter.Name, _floor, DeathMessages.Cause(cause, false))));
        RequestSnapshot();
        _deathRestoredFromSave = false;
        RenderDeathOverlay();
        _overlayAction.Pressed -= HideOverlay; _overlayAction.Pressed += StartAfterDeath;
    }

    private void StartAfterDeath()
    {
        _overlayAction.Pressed -= StartAfterDeath; _overlayAction.Pressed += HideOverlay; HideOverlay();
        var next = CreateCharacter($"Wanderer {_characters.Count + 1}", _characters.Count + 1); _characters.Add(next); _activeCharacter = next;
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "NewCharacter", DeathMessages.Say("death.new_wanderer", false, next.Name)));
        LeaveCurrentFloor();
        _floor = 0; _potionCount = 3; _deathHandled = false; _campMapOpen = false; BuildFloor(0, true); RequestSnapshot();
        if (_activeCharacter is not null && _player is not null) _activeCharacter.Position = _player.GlobalPosition;
        ShowMessage(DeathMessages.Say("death.return", _traditionalChinese));
    }

    private void InteractMarker(WorldMarker m, bool deferSave = false)
    {
        if (!GodotObject.IsInstanceValid(m) || m.IsUsed) return;
        switch (m.Kind)
        {
            case "surface_town": ShowSurfaceTown(m); return;
            case "surface_district": ShowOverlay(m.DisplayName, m.Detail, Bilingual("Close", "關閉")); return;
            case "surface_ferry": CrossSurfaceFerry(m); return;
            case "surface_landmark": ShowOverlay(m.DisplayName, m.Detail, Bilingual("Close", "關閉")); return;
            case "surface_bell": RingWatchBell(m); return;
            case "surface_lair":
                if (_surfaceChunk?.StirLair() == true) _audio.Sound("Relic");
                return;
            case "house_door": InteractSurfaceHouseDoor(m); break;
            case "guide": ShowMessage(Bilingual("Ilyra: Follow the east trail into the wilds. The stair sits north of the trail.",
                "伊萊拉：沿著東側小徑就能走到野外。地城階梯在小徑北側。")); break;
            case "exit" or "portal": Descend(); return;
            case "recall": RecallToCamp(); return;
            case "waystone_awake": ActivateWaystones(m); break;
            case "waystone": ShowWaystoneDestinations(); break;
            case "cache": CollectObjective(m, "The chart rubbing marks rooms the maze had hidden."); break;
            case "fungus": CollectObjective(m, "The fungus glows softly in your pack. The cave survey advances."); break;
            case "altar": PurifyAltar(m); break;
            case "expedition_ember": ClaimExpeditionGift(m, true); break;
            case "expedition_spring": ClaimExpeditionGift(m, false); break;
            case "trail": ShowMessage(T(m.Detail)); break;
            case "dungeon_event": ResolveDungeonEvent(m); break;
            case "potion": CollectPotion(m); break;
            case "coins": CollectCoins(m); break;
            case "supply": CollectSupply(m); break;
            case "chest": OpenTreasureChest(m); break;
            case "grave": RecoverGrave(m); break;
            case "cleric": RecruitCleric(m); break;
            case "survivor": RecruitSurvivor(m); break;
            case "camp": OpenBaseMenu(); break;
            case "merchant": OpenCampMerchant(); break;
            case "building_bed": RestAtCamp(); break;
            case "building_altar": OpenResurrectionMenu(); break;
            case "legacy": SwitchLegacy(m); break;
            case "relic": CollectRelic(m); break;
            case "gear": CollectGear(m); break;
            case "dropped_item": CollectDroppedItem(m); break;
            default: ShowMessage(m.Detail); break;
        }
        if (GodotObject.IsInstanceValid(m) && m.IsUsed)
        {
            if (IsTouchLoot(m.Kind)) AnimateLootPickup(m);
            bool permanentFixture = m.MarkerId.StartsWith("objective-", StringComparison.Ordinal)
                && m.Kind is "cache" or "fungus";
            if ((IsTouchLoot(m.Kind) && !permanentFixture) || m.Kind == "grave") m.QueueFree();
        }
        else if (IsTouchLoot(m.Kind)) return;
        if (GodotObject.IsInstanceValid(m)) m.Respond();
        _nearestMarker = null;
        if (!deferSave) { UpdateHud(); RequestSnapshot(); }
    }

    /// <summary>Activates the current marker through the shared interaction path.</summary>
    public void InteractNearest() => InteractFromKey();

    private void Descend()
    {
        if (_visitingCamp) { LeaveCampVisit(); return; }
        if (_floor >= MaxFloor) { ShowMessage(_completionRecorded ? "The Abyss remains sealed. The world is still yours to explore." : "Defeat the Abyssal Guardian before approaching the sealed sixth stair."); return; }
        var p = _floorProgress.TryGetValue(_floor, out var progress) ? progress : (_floorProgress[_floor] = new FloorProgress());
        _audio.Sound("Gate");
        LeaveCurrentFloor();
        ShowMessage(p.Stable ? $"The way down settles into stone. {T(FloorTheme.For(_floor).Name)} is fixed." : $"You descend early ({ObjectiveText(_floor, p)}). This floor regenerates on return.");
        int previous = _floor; _floor = Math.Min(MaxFloor, _floor + 1); _highestFloor = Math.Max(_highestFloor, _floor);
        _activeCharacter!.LastFloor = _floor;
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "FloorEntered", $"{_activeCharacter.Name} entered Floor {_floor}: {FloorTheme.For(_floor).Name}."));
        if (previous == 0) _floorProgress[0].Stable = true;
        bool upgraded = UpgradeLegacyFirstFloor(_floor);
        RepopulateSettledFloor(_floor);
        BuildFloor(_floor, true);
        _activeCharacter.Position = _player!.GlobalPosition;
        RequestSnapshot();
        if (upgraded) ShowFirstFloorUpgrade();
    }

    private void RecallToCamp()
    {
        int departedFloor = _floor;
        LeaveCurrentFloor();
        _floor = 0;
        _activeCharacter!.LastFloor = 0;
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "FloorReturned", $"{_activeCharacter.Name} returned to camp from Floor {departedFloor}."));
        BuildFloor(0, true);
        _activeCharacter.Position = _player!.GlobalPosition;
        RequestSnapshot();
        ShowMessage("You return to the entrance. Unfinished rooms shift behind you.");
    }

    private void ActivateWaystones(WorldMarker marker)
    {
        if (_portalNetworkActive) { ShowMessage("The waystones are already linked to every discovered floor."); return; }
        _portalNetworkActive = true; marker.MarkUsed();
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "WaystoneNetworkActivated", "An ancient waystone network was awakened. New characters still begin at the entrance."));
        SpawnMarker("waystone-4", "waystone", "Waystone Network", "Travel to a discovered layer.", _dungeon!.GetSpawnPosition() + new Vector2(-34, 22), PortalIcon);
        ShowMessage("The rune catches a teal flame. The waystones now connect every layer you have reached.");
    }

    private void ShowWaystoneDestinations()
    {
        if (!_portalNetworkActive) { ShowMessage("The ancient network is dormant."); return; }
        _overlayTitle.Text = T("ANCIENT WAYSTONES");
        _overlayBody.Text = "Choose a layer already reached by a living wanderer. New characters still awaken at the entrance.";
        _overlayBody.Visible = true; _overlayList.Visible = true; ClearOverlayList();
        for (int floor = 0; floor <= _highestFloor; floor++)
        {
            if (floor == _floor) continue;
            int target = floor;
            var button = new Button { Text = $"FLOOR {target:00}  ·  {FloorTheme.For(target).Name}", CustomMinimumSize = new Vector2(450, 36) };
            StyleButton(button, new Color("#35454a")); button.Pressed += () => TravelToFloor(target); _overlayList.AddChild(button);
        }
        _overlayAction.Text = T("CANCEL"); _overlay.Visible = true; GetTree().Paused = true;
    }

    private void TravelToFloor(int target, bool campShortcut = false)
    {
        if (target < 0 || target > MaxFloor || (campShortcut ? _floor != 0 || _visitingCamp : target > _highestFloor)) return;
        if (target == _floor) { HideOverlay(); return; }
        LeaveCurrentFloor();
        _floor = target; _activeCharacter!.LastFloor = target;
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "WaystoneTravel", $"{_activeCharacter.Name} travelled to Floor {target}."));
        bool upgraded = UpgradeLegacyFirstFloor(target);
        RepopulateSettledFloor(target);
        HideOverlay();
        BuildFloor(target, true);
        _activeCharacter.Position = _player!.GlobalPosition;
        RequestSnapshot();
        if (upgraded) ShowFirstFloorUpgrade();
    }

    private void LeaveCurrentFloor()
    {
        if (!_floorProgress.TryGetValue(_floor, out var progress)) _floorProgress[_floor] = progress = new FloorProgress();
        if (_dungeon is not null) progress.ExploredCells = _dungeon.GetExploredCells();
        if (_floor == 0) { progress.Stable = true; return; }
        UpdateFloorStability(_floor, progress);
        if (!progress.Stable) ResetFloorInstance(_floor, progress);
    }

    private bool UpgradeLegacyFirstFloor(int floor)
    {
        // Retire the fixed-grid version on the first playable entry. Later growth layouts
        // still keep their existing seed and geometry once the survey is complete.
        if (floor != 1 || !_floorProgress.TryGetValue(floor, out var progress) || progress.GenerationScheme >= 3)
            return false;
        ResetFloorInstance(floor, progress);
        return true;
    }

    private void ShowFirstFloorUpgrade() => ShowMessage(Bilingual(
        "Floor 1 has been rebuilt. Survey three rooms to lock the new layout.",
        "第一層已重新生成。探索三間目標房間後，這次的地圖就會固定。"));

    private void ResetFloorInstance(int floor, FloorProgress progress)
    {
        int oldGeneration = progress.GenerationIndex;
        progress.GenerationIndex++;
        progress.PopulationVisit = 0;
        progress.ObjectiveCount = 0;
        progress.Stable = false;
        progress.ExploredCells.Clear();
        progress.CleansedAltars.Clear();
        progress.SeedScheme = 2;
        progress.GenerationScheme = 4;
        CarryTrainedMonsters(floor, oldGeneration, progress.GenerationIndex);
        ResetGeneratedFloorState(floor, oldGeneration);
        ClearEncounterLoot(floor);
        ClearFloorTreasureForReset(floor);
    }

    private static void UpdateFloorStability(int floor, FloorProgress progress)
    {
        if (progress.ObjectiveCount >= RequirementFor(floor) || (floor == 5 && progress.BossDefeated))
            progress.Stable = true;
    }

    private void ResetGeneratedFloorState(int floor, int generation)
    {
        string enemyPrefix = $"enemy-{floor}-{generation}-";
        _deadEnemyIds.RemoveWhere(id => id.StartsWith(enemyPrefix, StringComparison.Ordinal));
        string objectivePrefix = $"objective-{floor}-{generation}-";
        _collectedItemIds.RemoveWhere(id => id.StartsWith(objectivePrefix, StringComparison.Ordinal));
        // Drops belong to an enemy instance. Keep durable world markers such as
        // graves, bases, and the floor's chest, while discarding old-instance loot.
        _persistentMarkers.RemoveAll(marker => marker.Floor == floor &&
            (marker.Id.StartsWith($"potion-{enemyPrefix}", StringComparison.Ordinal) || marker.Id.StartsWith($"gear-{enemyPrefix}", StringComparison.Ordinal)));
    }

    private void CollectObjective(WorldMarker m, string message)
    {
        if (_collectedItemIds.Contains(m.MarkerId)) return;
        if (!TryAddItemToBackpack(m.Kind == "fungus" ? "Luminous Mycena" : "Survey Rubbing"))
        {
            ShowMessage(Bilingual("Your pack is full. Make room before collecting this objective.", "背包已滿，請先騰出空間再收集目標物。"));
            return;
        }
        _collectedItemIds.Add(m.MarkerId); m.MarkUsed(); _floorProgress[_floor].ObjectiveCount++;
        UpdateFloorStability(_floor, _floorProgress[_floor]);
        ShowMessage(message);
    }

    private void PurifyAltar(WorldMarker m)
    {
        var p = _floorProgress[_floor];
        if (!int.TryParse(m.MarkerId.Split('-').Last(), out int index) || p.CleansedAltars.Contains(index)) return;
        if (!TryAddItemToBackpack("Consecrated Ash")) { ShowMessage(Bilingual("Your pack is full. Make room before purifying this altar.", "背包已滿，請先騰出空間再淨化祭壇。")); return; }
        p.CleansedAltars.Add(index); m.MarkUsed(); p.ObjectiveCount++; _playerHealth?.Heal(18);
        UpdateFloorStability(_floor, p);
        ShowMessage("A thin gold ring passes across the altar. The restless air grows quiet.");
    }

    private void CollectPotion(WorldMarker m)
    {
        if (_collectedItemIds.Contains(m.MarkerId)) return;
        if (!TryAddItemToBackpack("Healing Draught"))
        {
            ShowMessage(Bilingual("Your pack is full. Make room before picking this up.", "背包已滿，請先騰出空間再撿取。"));
            return;
        }
        _collectedItemIds.Add(m.MarkerId); m.MarkUsed(); _potionCount++; ShowMessage("Healing Draught collected.");
    }

    private void RecoverGrave(WorldMarker m)
    {
        var grave = _graves.FirstOrDefault(x => x.Id == m.MarkerId);
        if (grave is null || grave.Recovered) { ShowMessage(DeathMessages.Say("death.grave_empty", _traditionalChinese)); return; }
        int count = grave.Loot.Count;
        if (_activeCharacter is null) return;
        var oldInventory = _activeCharacter.Inventory.ToList();
        var oldSlots = new Dictionary<string, Vector2I>(_activeCharacter.InventoryPlacements, StringComparer.Ordinal);
        foreach (string item in grave.Loot)
        {
            if (TryAddItemToBackpack(item)) continue;
            _activeCharacter.Inventory.Clear(); _activeCharacter.Inventory.AddRange(oldInventory);
            _activeCharacter.InventoryPlacements.Clear(); foreach (var pair in oldSlots) _activeCharacter.InventoryPlacements[pair.Key] = pair.Value;
            ShowMessage(Bilingual("Your pack is full. Make room before recovering this grave.", "背包已滿，請先騰出空間再領回遺物。"));
            return;
        }
        grave.Recovered = true; grave.LootTransferred = true; m.MarkUsed();
        _potionCount += grave.Loot.Count(x => x == "Healing Draught");
        grave.Loot.Clear();
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "GraveRecovered", $"{_activeCharacter?.Name} found {grave.CharacterName}'s grave and recovered {count} keepsakes."));
        ShowMessage(DeathMessages.Say("death.grave_claimed", _traditionalChinese, count, grave.CharacterName));
    }

    private void RecruitCleric(WorldMarker m)
    {
        var baseRecord = _bases.FirstOrDefault(x => x.Established);
        if (baseRecord is null) { ShowMessage("Sister Mara needs an established camp and bed to settle."); return; }
        if (_persistentMarkers.Any(x => x.Id == m.MarkerId && x.Used)) { ShowMessage("Sister Mara has already joined the settlement."); return; }
        m.MarkUsed(); _persistentMarkers.Add(new MarkerRecord(m.MarkerId, _floor, m.Kind, m.DisplayName, m.Detail, m.Position, m.IconPath, true));
        _clericRecruited = true; _resurrectionRiteKnown = true; baseRecord.Residents.Add("Sister Mara");
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "ClericJoined", "Sister Mara offered to guide the dead back to the living."));
        ShowMessage("Sister Mara joins your camp and teaches the resurrection rite. A built altar and two ash are still required.");
    }

    private void RecruitSurvivor(WorldMarker m)
    {
        if (_persistentMarkers.Any(x => x.Id == m.MarkerId && x.Used)) { ShowMessage("The survivor is already bound for your camp."); return; }
        m.MarkUsed(); _persistentMarkers.Add(new MarkerRecord(m.MarkerId, _floor, m.Kind, m.DisplayName, m.Detail, m.Position, m.IconPath, true));
        var settlement = _bases.FirstOrDefault(x => x.Established);
        if (settlement is not null && !settlement.Residents.Contains("Wayfinder")) settlement.Residents.Add("Wayfinder");
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "SurvivorRescued", "A trapped adventurer joined the growing settlement."));
        ShowMessage("The survivor trusts you enough to follow. Build a camp and a bed for them.");
    }

    private void CollectRelic(WorldMarker m)
    {
        if (_collectedItemIds.Contains(m.MarkerId)) return;
        if (!TryAddItemToBackpack(m.DisplayName))
        {
            ShowMessage(Bilingual("Your pack is full. Make room before picking this up.", "背包已滿，請先騰出空間再撿取。"));
            return;
        }
        _collectedItemIds.Add(m.MarkerId); m.MarkUsed(); _chronicle.Add(new ChronicleEntry(_chronicle.Count, "RelicRecovered", $"{m.DisplayName} was recovered.")); ShowMessage($"{m.DisplayName} secured.");
    }

    private void OpenTreasureChest(WorldMarker m)
    {
        var record = _persistentMarkers.FirstOrDefault(x => x.Id == m.MarkerId && x.Kind == "chest");
        if (record is null || record.Used || _activeCharacter is null) return;
        var contents = TreasureForFloor(record.Floor);
        var oldInventory = _activeCharacter.Inventory.ToList();
        var oldSlots = new Dictionary<string, Vector2I>(_activeCharacter.InventoryPlacements, StringComparer.Ordinal);
        foreach (string item in contents)
        {
            if (TryAddItemToBackpack(item)) continue;
            _activeCharacter.Inventory.Clear();
            _activeCharacter.Inventory.AddRange(oldInventory);
            _activeCharacter.InventoryPlacements.Clear();
            foreach (var pair in oldSlots) _activeCharacter.InventoryPlacements[pair.Key] = pair.Value;
            ShowMessage(Bilingual("Your pack is full. Make room before opening this chest.", "背包已滿，請先騰出空間再開啟寶箱。"));
            return;
        }
        record.Used = true;
        m.MarkUsed();
        ShowChestRewards(m.GlobalPosition, contents);
        _potionCount += contents.Count(x => x == "Healing Draught");
        string reward = string.Join(", ", contents.Select(T));
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "TreasureChestOpened", $"{_activeCharacter.Name} opened a chest on Floor {record.Floor} and found {string.Join(", ", contents)}."));
        ShowMessage($"Chest opened: {reward}.");
    }

    private static List<string> TreasureForFloor(int floor) => floor switch
    {
        1 => new List<string> { "Timber", "Healing Draught" },
        2 => new List<string> { "Stone", "Healing Draught", "Goblin Token" },
        3 => new List<string> { "Luminous Mycena", "Consecrated Ash" },
        4 => new List<string> { "Consecrated Ash", "Healing Draught", "Wayfarer Mail" },
        _ => new List<string> { "Abyssal Shard", "Consecrated Ash", "Healing Draught" },
    };

    private void CollectGear(WorldMarker m)
    {
        if (_activeCharacter is not { } hero || _collectedItemIds.Contains(m.MarkerId)) return;
        string item = _rolledWeapons.ContainsKey(m.MarkerId) || _rolledGear.ContainsKey(m.MarkerId) ? m.MarkerId : m.DisplayName;
        if (!TryAddItemToBackpack(item))
        {
            ShowMessage(Bilingual("Your pack is full. Make room before picking this up.", "背包已滿，請先騰出空間再撿取。"));
            return;
        }
        _collectedItemIds.Add(m.MarkerId); m.MarkUsed(); NormalizeDuplicateWeapons(hero);
        ShowMessage($"{T(m.DisplayName)} {T("added to your pack. Open B to equip it.")}");
    }

    private void PlaceCamp()
    {
        if (!_started || _player is null || _floor is 0 or 5) return;
        OpenBaseMenu();
    }
    public void OpenBaseManagement() => OpenBaseMenu();

    private int CountItem(string item) => _activeCharacter?.Inventory.Count(x => x == item) ?? 0;
    private bool ConsumeItem(string item, int count)
    {
        if (_activeCharacter is null || CountItem(item) < count) return false;
        for (int i = 0; i < count; i++) _activeCharacter.Inventory.Remove(item);
        return true;
    }
    private void AddOverlayButton(string text, Action action)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(500, 34), ClipText = true }; StyleButton(button, new Color("#35454a")); button.AddThemeFontSizeOverride("font_size", 11); button.Pressed += action; _overlayList.AddChild(button);
    }
    private void OpenBaseMenu()
    {
        if (_player is null) return;
        var b = _bases.FirstOrDefault(x => x.Floor == _floor);
        _overlayTitle.Text = "WAYFARER'S CAMP"; _overlayBody.Visible = true; _overlayList.Visible = true; ClearOverlayList();
        if (b is null)
        {
            _overlayBody.Text = "Establish a persistent settlement on this floor. Cost: 2 Timber.";
            AddOverlayButton("LIGHT THE HEARTH · 2 TIMBER", () => { if (!ConsumeItem("Timber", 2)) { ShowMessage("Need 2 Timber."); return; } b = FoundCamp(); b.Buildings.Add("Hearth"); _bases.Add(b); _chronicle.Add(new ChronicleEntry(_chronicle.Count, "BaseFounded", $"{_activeCharacter?.Name} founded a lasting waycamp on Floor {_floor}.")); SpawnBaseProjection(); RequestSnapshot(); OpenBaseMenu(); });
        }
        else
        {
            _overlayBody.Text = $"{(b.Established ? "SETTLED" : "UNFINISHED CAMP")} · {b.Integrity}% integrity\nPack: {CountItem("Timber")} Timber · {CountItem("Stone")} Stone · {CountItem("Consecrated Ash")} Ash\nStores: {string.Join(", ", b.Storage)}";
            AddCampWorkControls(b);
            AddOverlayButton("BED · 2 TIMBER", () => BuildAtBase(b, "Bed", ("Timber", 2)));
            AddOverlayButton("DOOR · 1 TIMBER", () => BuildAtBase(b, "Door", ("Timber", 1)));
            AddOverlayButton("WALL · 1 TIMBER", () => BuildAtBase(b, "Wall", ("Timber", 1)));
            AddOverlayButton("STORAGE CHEST · 2 TIMBER", () => BuildAtBase(b, "Chest", ("Timber", 2)));
            AddOverlayButton("WORKBENCH · 2 TIMBER + 1 STONE", () => BuildAtBase(b, "Workbench", ("Timber", 2), ("Stone", 1)));
            AddOverlayButton("RITE ALTAR · 2 STONE + 2 ASH", () => BuildAtBase(b, "Resurrection Altar", ("Stone", 2), ("Consecrated Ash", 2)));
            AddOverlayButton("STORE / WITHDRAW TIMBER", () => { if (!b.Buildings.Contains("Chest")) { ShowMessage("Build a chest first."); return; } if (ConsumeItem("Timber", 1)) b.Storage.Add("Timber"); else if (b.Storage.Contains("Timber") && TryAddItemToBackpack("Timber")) b.Storage.Remove("Timber"); else ShowMessage(Bilingual("No timber can be transferred.", "無法轉移木材。")); RequestSnapshot(); OpenBaseMenu(); });
            AddOverlayButton("REST AT BED", () => { if (b.Buildings.Contains("Bed")) { HideOverlay(); RestAtCamp(); } else ShowMessage("Build a bed first."); });
            AddOverlayButton("RESURRECTION RITE", OpenResurrectionMenu);
            if (b.Destroyed || b.Integrity < 100) AddOverlayButton("REPAIR CAMP · 2 TIMBER", () => { if (!ConsumeItem("Timber", 2)) { ShowMessage("Repair costs 2 Timber."); return; } b.Integrity = 100; b.Destroyed = false; RequestSnapshot(); OpenBaseMenu(); });
        }
        _overlayAction.Text = "CLOSE CAMP"; _overlay.Visible = true; GetTree().Paused = true;
    }
    private void BuildAtBase(BaseRecord b, string name, params (string Item, int Count)[] cost)
    {
        if ((name != "Wall" && b.Buildings.Contains(name)) || (name == "Wall" && b.Buildings.Count(x => x == "Wall") >= 4)) { ShowMessage($"{name} is already complete."); return; }
        if (cost.Any(x => CountItem(x.Item) < x.Count)) { ShowMessage("Insufficient materials."); return; }
        foreach (var x in cost) ConsumeItem(x.Item, x.Count);
        b.Buildings.Add(name); _chronicle.Add(new ChronicleEntry(_chronicle.Count, "BaseBuildingAdded", $"{name} built at {b.Name}.")); SpawnBaseProjection(); RequestSnapshot(); OpenBaseMenu();
    }
    private void SpawnBaseProjection()
    {
        if (_worldRoot is null) return;
        RebuildCampFurnishings();
        foreach (var marker in _worldRoot.GetChildren().OfType<WorldMarker>().Where(x => x.MarkerId.StartsWith("base-") || x.MarkerId.StartsWith("bed-base-") || x.MarkerId.StartsWith("altar-base-") || x.MarkerId.StartsWith("legacy-"))) marker.QueueFree();
        foreach (var b in _bases.Where(x => x.Floor == _floor))
        {
            SpawnMarker(b.Id, "camp", b.Name, $"{(b.Established ? "Settled" : "Unfinished")} · {b.Integrity}%", b.Position, "res://Assets/Art/Camp/Hearth.png");
            if (b.Buildings.Contains("Bed")) SpawnMarker($"bed-{b.Id}", "building_bed", "Camp Bed", "Rest here.", b.Position + new Vector2(48, 48), "res://Assets/Art/Camp/Bed.png");
            if (b.Buildings.Contains("Resurrection Altar")) SpawnMarker($"altar-{b.Id}", "building_altar", "Rite Altar", "Use the resurrection rite.", b.Position + new Vector2(-48, 48), "res://Assets/Art/Camp/Altar.png");
            foreach (var c in _characters.Where(x => x.Alive && b.Residents.Contains(x.Name))) SpawnMarker($"legacy-{c.Id}", "legacy", c.Name, "E: take the lead", b.Position + new Vector2(20, 50), "");
        }
    }
    private void SwitchLegacy(WorldMarker marker)
    {
        string id = marker.MarkerId.Replace("legacy-", ""); var c = _characters.FirstOrDefault(x => x.Id == id && x.Alive); if (c is null) return;
        _activeCharacter = c; _potionCount = CountItem("Healing Draught"); ApplyLoadoutAppearance();
        _playerHealth?.Restore(Math.Max(1, c.Hp), c.EffectiveMaxHp); ApplyCharacterStats(refillStamina: true); UpdateHud(); RequestSnapshot();
    }
    private void OpenResurrectionMenu()
    {
        var b = _bases.FirstOrDefault(x => x.Floor == _floor && x.Buildings.Contains("Resurrection Altar"));
        if (!_clericRecruited || !_resurrectionRiteKnown || b is null) { ShowMessage("Need Sister Mara, a rite altar and two Consecrated Ash."); return; }
        _overlayTitle.Text = "RETURN THE FALLEN"; _overlayBody.Text = "The recovered grave record and two ash are consumed. The revived wanderer has no belongings."; _overlayBody.Visible = true; _overlayList.Visible = true; ClearOverlayList();
        foreach (var g in _graves.Where(x => x.Recovered && !x.Consumed)) AddOverlayButton($"REVIVE {g.CharacterName} · 2 ASH", () => Resurrect(g));
        _overlayAction.Text = T("CANCEL"); _overlay.Visible = true; GetTree().Paused = true;
    }
    private void Resurrect(GraveRecord g)
    {
        var c = _characters.FirstOrDefault(x => x.Id == g.CharacterId);
        if (c is null || c.Alive || !g.Recovered || g.Consumed || !ConsumeItem("Consecrated Ash", 2)) { ShowMessage("Rite requires a recovered grave and two ash."); return; }
        g.Consumed = true; g.Loot.Clear(); c.Alive = true; c.Hp = c.EffectiveMaxHp / 2f; c.LastFloor = _floor; c.Position = _player?.GlobalPosition ?? Vector2.Zero;
        _bases.First(x => x.Floor == _floor).Residents.Add(c.Name); _chronicle.Add(new ChronicleEntry(_chronicle.Count, "Resurrection", $"{c.Name} returned; two ash and the grave were consumed; belongings stayed with the finder.")); HideOverlay(); RequestSnapshot(); ShowMessage($"{c.Name} returns with half health and an empty pack.");
    }

    private void RestAtCamp()
    {
        if (_playerHealth is null) return;
        _playerHealth.Heal(_playerHealth.MaxHealth);
        bool brewed = CountItem("Healing Draught") < 5 && TryAddItemToBackpack("Healing Draught");
        _potionCount = CountItem("Healing Draught");
        RequestSnapshot();
        ShowMessage(brewed ? Bilingual("You rest and brew one draught.", "休息後回復生命，並調製一瓶治療藥劑。")
            : Bilingual("You rest and recover life.", "休息後回復生命。"));
    }

    private void UsePotion()
    {
        if (_playerHealth is null || _activeCharacter is not { Alive: true } hero || !hero.Inventory.Contains("Healing Draught")) return;
        float healed = _playerHealth.Heal(HeroStats.DraughtRecovery);
        if (healed <= 0) { ShowMessage(Bilingual("Health is already full.", "生命已滿。")); return; }
        hero.Inventory.Remove("Healing Draught");
        _potionCount = CountItem("Healing Draught");
        _audio.Sound("Relic");
        ShowMessage(Bilingual($"Healing Draught · +{healed:0.#} HP", $"治療藥劑 · 生命 +{healed:0.#}"));
        UpdateHud();
        RequestSnapshot();
    }

    private void UpdateNearestMarker()
    {
        if (_player is null || _worldRoot is null) return;
        WorldMarker? next = null;
        float best = 55 * 55;
        var feet = _player.GlobalPosition;
        foreach (var marker in _worldMarkers)
        {
            float distance = marker.GlobalPosition.DistanceSquaredTo(feet);
            if (distance > best || marker.IsUsed || marker.IsQueuedForDeletion() || !IsAvailableHouseDoor(marker)) continue;
            next = marker; best = distance;
        }
        if (NearbyDormantMimic(next?.GlobalPosition) is not null)
        {
            if (IsInstanceValid(_nearestMarker)) _nearestMarker!.SetHighlighted(false);
            _nearestMarker = null;
            _refreshPrompt = true;
            ShowMimicPrompt();
            return;
        }
        if (next == _nearestMarker && !_refreshPrompt && _promptPanel.Visible == (next is not null)) return;
        _refreshPrompt = false;
        if (GodotObject.IsInstanceValid(_nearestMarker)) _nearestMarker!.SetHighlighted(false);
        _nearestMarker = next; next?.SetHighlighted(true);
        string action = next is not null && IsTouchLoot(next.Kind) ? Bilingual("Walk over to collect", "靠近拾取")
            : next?.Kind == "grave" ? T("[LMB] Collect") : T("[E] Interact");
        _promptLabel.Text = next is null ? "" : next.Kind == "coins"
            ? $"{action}  {T(next.DisplayName)} ×{next.Detail}"
            : OnSurface && next.Kind == "house_door"
                ? $"[E]  {T(next.DisplayName)}  ·  {T(next.Detail)}"
                : $"{action}  {T(next.DisplayName)}\n{T(next.Detail)}";
        if (next is not null) _promptLabel.AddThemeColorOverride("font_color", next.NameColor);
        _promptPanel.Visible = next is not null;
    }

    public Godot.Collections.Array<Vector2I> SurfaceSettlementSectorsForTesting(string townId) =>
        new(SurfaceRegionPlan.SettlementSectors(SurfaceState, townId));

    private void UpdateHud()
    {
        if (!_started || _activeCharacter is null) return;
        _heroLabel.Text = $"{(_traditionalChinese ? "等級" : "Lv")} {_activeCharacter.Level} · {_activeCharacter.Name}";
        if (OnSurface && _surfaceCell is { } region)
        {
            var settlement = SurfaceRegionPlan.SettlementAt(SurfaceState, region);
            var town = settlement?.Town;
            string place = town is not null
                ? (town.IsRuined ? Bilingual($"{town.NameEn} Ruins", $"{town.NameZh}廢墟") : Bilingual(town.NameEn, town.NameZh))
                : _surfaceChunk?.Kind switch
                {
                    "dragon_lair" => Bilingual(SurfaceState.DragonLair.NameEn, SurfaceState.DragonLair.NameZh),
                    "coast" => Bilingual("Coast", "海岸"),
                    "forest" => Bilingual("Forest", "森林"),
                    "marsh" => Bilingual("Marsh", "沼澤"),
                    "highland" => Bilingual("Highland", "高地"),
                    "plains" => Bilingual("Meadow", "草原"),
                    "bandit" => Bilingual("Bandit Camp", "盜匪營地"),
                    "megabeast" => Bilingual("Megabeast Grounds", "巨獸出沒區"),
                    "ruin" => Bilingual("Abandoned Ruins", "荒廢遺址"),
                    "snowfield" => Bilingual("Snowfield", "雪原"),
                    "drylands" => Bilingual("Drylands", "旱地"),
                    "ocean" => Bilingual("Ocean", "海洋"),
                    _ when region == SurfaceState.Camp => Bilingual("Wayfarer's Camp", "旅人營地"),
                    _ => Bilingual("Wilderness", "原野"),
                };
            if (settlement is { District: not SettlementDistrict.Core })
            {
                var district = SettlementStoryProfile.DistrictName(settlement.District, SettlementStoryProfile.ForTown(settlement.Town.Id));
                place += " · " + Bilingual(district.English, district.Chinese);
            }
            _floorLabel.Text = Bilingual($"SURFACE · {place}", $"地表 · {place}");
            _objectiveLabel.Text = $"{SurfaceTimeText()} · " + Bilingual("M  Explored world", "M　探索地圖");
            _campSign.Hide();
        }
        else if (InWorkshop)
        {
            _floorLabel.Text = Bilingual("TEST WORKSHOP", "測試工坊");
            _objectiveLabel.Text = _workshopFight is { } fight
                ? Bilingual(fight.NameEn, fight.NameZh)
                : Bilingual("Combat doors north · Interactive exhibits south", "北側：敵人戰鬥門　南側：互動物件");
        }
        else
        {
            var progress = _floorProgress.GetValueOrDefault(_floor) ?? new FloorProgress();
            _floorLabel.Text = T($"FLOOR {_floor:00}  ·  {FloorTheme.For(_floor).Name.ToUpperInvariant()}");
            string objective = T(_floor == 5
                ? (progress.BossDefeated ? "✦ GUARDIAN DEFEATED · THE FLOOR IS STABLE" : "OBJECTIVE · Defeat the Abyssal Guardian")
                : $"OBJECTIVE · {ObjectiveText(_floor, progress)}");
            _objectiveLabel.Text = _floor > 0 ? $"{SurfaceTimeText()}  ·  {objective}" : objective;
        }
        if (_playerHealth is not null)
        {
            _hpBar.MaxValue = _playerHealth.MaxHealth; _hpBar.Value = _playerHealth.CurrentHealth;
            _hpValue.Text = $"{_playerHealth.CurrentHealth:0} / {_playerHealth.MaxHealth:0}";
        }
        if (_combat is not null)
        {
            _staminaBar.MaxValue = _combat.MaximumStamina; _staminaBar.Value = _combat.Stamina;
            _staminaValue.Text = $"{_combat.Stamina:0} / {_combat.MaximumStamina:0}";
        }
        UpdateManaHud(_activeCharacter);
        RefreshPotionBelt();
        RefreshStatusIcons();
        RefreshCombatHud(_activeCharacter);
    }

    private void TickRaid(float delta)
    {
        var b = _bases.FirstOrDefault(x => x.Floor == _floor && x.Established && !x.Destroyed);
        if (b is null) return;
        if (_raidCountdown < 0) _raidCountdown = 65;
        _raidCountdown -= delta;
        if (!_raidWarningSent && _raidCountdown <= 12) { _raidWarningSent = true; ShowMessage("Raiders approach the camp. Defend the hearth!"); }
        if (_raidCountdown <= 0 && _activeRaidEnemyIds.Count == 0) StartRaid(b);
    }
    private void StartRaid(BaseRecord b)
    {
        _raidCountdown = 65; _raidWarningSent = false; _raidActive = true; _raidWaveIndex++;
        PrepareRaidTarget(b);
        for (int i = 0; i < 2; i++)
        {
            string id = $"raid-{b.Id}-{_raidWaveIndex}-{i}";
            _activeRaidEnemyIds.Add(id);
            SpawnRaidEnemy(id, b);
        }
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "RaidStarted", $"Raiders attacked {b.Name} on Floor {_floor}.")); ShowMessage("Raiders are attacking the camp! Defeat them for supplies."); RequestSnapshot();
    }
    private void PrepareRaidTarget(BaseRecord b)
    {
        _raidTarget = new Node2D { Name = "CampRaidTarget", GlobalPosition = b.Position }; _raidTarget.AddToGroup("raid_target");
        _raidTargetHealth = new HealthComponent { Name = "Health", MaxHealth = 100, CurrentHealth = b.Integrity };
        _raidTarget.AddChild(_raidTargetHealth); _worldRoot!.AddChild(_raidTarget);
        _raidTargetHealth.Damaged += (amount, kind, source, current) => { b.Integrity = Mathf.RoundToInt(current); if (current <= 0) DamageBase(b); RequestSnapshot(); };
    }
    private void SpawnRaidEnemy(string id, BaseRecord b)
    {
        var scene = GD.Load<PackedScene>("res://Scenes/CombatEnemy.tscn"); if (scene is null) return;
        int ordinal = int.TryParse(id.Split('-').Last(), out var parsed) ? parsed : 0;
        var enemy = scene.Instantiate<CharacterBody2D>(); enemy.Name = id; enemy.Position = b.Position + new Vector2(90 + ordinal * 18, 0);
        string asset = _floor switch { 1 => "giant_rat", 2 => "goblin_archer", 3 => "cave_spider", _ => "skeleton_warrior" };
        AddCreatureVisual(enemy, asset);
        if (enemy is EnemyCombatant fighter)
        {
            fighter.TargetGroup = "raid_target";
            fighter.NoticeRange = EnemyNoticeRange(_floor);
            fighter.AttackRange = 26;
            fighter.AttackRadius = 28;
            fighter.AttackDamage = 12;
        }
        if (enemy.GetNodeOrNull<HealthComponent>("Health") is { } hp)
        {
            hp.MaxHealth = hp.CurrentHealth = 28;
            hp.Died += killer => OnEnemyDied(id, enemy, killer);
        }
        _worldRoot!.AddChild(enemy);
        if (enemy is EnemyCombatant raider) RegisterMonster(raider, id, asset, _floor, WorldSeed);
    }
    private void ResumeRaidIfNeeded()
    {
        if (!_raidActive) return;
        var b = _bases.FirstOrDefault(x => x.Floor == _floor);
        if (b is null || _activeRaidEnemyIds.Count == 0) { _raidActive = false; _activeRaidEnemyIds.Clear(); return; }
        PrepareRaidTarget(b);
        foreach (string id in _activeRaidEnemyIds.ToArray()) SpawnRaidEnemy(id, b);
    }
    public void TriggerRaidForTesting() { var b = _bases.FirstOrDefault(x => x.Floor == _floor && x.Established); if (b is not null) StartRaid(b); }
    public void DamageRaidTargetForTesting(float amount)
    {
        if (_raidTargetHealth is null) return;
        _raidTargetHealth.ApplyDamage(new DamageInfo(null, amount, "test-raid"));
    }
    public void DefeatRaidersForTesting()
    {
        if (_worldRoot is null) return;
        foreach (var enemy in _worldRoot.GetChildren().OfType<Node2D>().Where(x => x.Name.ToString().StartsWith("raid-")).ToArray())
            enemy.GetNodeOrNull<HealthComponent>("Health")?.ApplyDamage(new DamageInfo(null, 999, "test-raid"));
    }
    private void ResolveRaid()
    {
        var b = _bases.FirstOrDefault(x => x.Floor == _floor); if (b is null) return;
        b.Storage.AddRange(new[] { "Timber", "Stone" });
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "RaidRepelled", "The raid was repelled; supplies entered camp storage."));
        _activeRaidEnemyIds.Clear(); _raidActive = false; if (_raidTarget is not null && GodotObject.IsInstanceValid(_raidTarget)) _raidTarget.QueueFree(); _raidTarget = null; _raidTargetHealth = null; RequestSnapshot();
    }
    private void DamageBase(BaseRecord b)
    {
        if (b.Destroyed) return; b.Destroyed = true; b.Integrity = 0; if (b.Storage.Count > 0) b.Storage.RemoveAt(0);
        _raidActive = false;
        foreach (var id in _activeRaidEnemyIds.ToArray()) _worldRoot?.GetNodeOrNull<Node2D>(id)?.QueueFree();
        _activeRaidEnemyIds.Clear();
        var resident = b.Residents.FirstOrDefault(); if (resident is not null) b.Residents.Remove(resident);
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "BaseBreached", $"Raiders breached the camp, lost stored supplies and scattered {resident ?? "its residents"}.")); ShowMessage("The camp was breached. Build repairs will be needed to restore it."); RequestSnapshot();
    }

    private static string ObjectiveText(int floor, FloorProgress p) => floor switch
    {
        0 => "Speak with Keeper Ilyra and find the descending arch",
        1 => $"Survey hidden rooms · {Math.Min(p.ObjectiveCount, 3)}/3",
        2 => $"Defeat goblin defenders · {Math.Min(p.ObjectiveCount, 4)}/4",
        3 => $"Gather luminous fungus · {Math.Min(p.ObjectiveCount, 3)}/3",
        4 => $"Purify the reliquaries · {p.CleansedAltars.Count}/3",
        _ => "Defeat Abyssal Guardian",
    };

    private static int RequirementFor(int floor) => floor switch { 0 => 0, 1 => 3, 2 => 4, 3 => 3, 4 => 3, _ => 1 };
    private void OnPlayerHealthChanged(float current, float maximum) { if (_activeCharacter is not null) _activeCharacter.Hp = current; _hpBar.MaxValue = maximum; _hpBar.Value = current; _hpValue.Text = $"{current:0} / {maximum:0}"; }
    private void OnStaminaChanged(float current, float maximum) { _staminaBar.MaxValue = maximum; _staminaBar.Value = current; _staminaValue.Text = $"{current:0} / {maximum:0}"; }

    private void ShowMessage(string text)
    {
        _toastLabel.Text = T(text); _toastPanel.Visible = true;
        _toastTimer.Start();
    }

    private void HideMessage() => _toastPanel.Visible = false;

    private void ShowOverlay(string title, string body, string action)
    {
        _overlayTitle.Text = T(title); _overlayBody.Text = T(body); _overlayList.Visible = false; _overlayAction.Text = T(action);
        _overlay.Visible = true; GetTree().Paused = true;
    }

    private void HideOverlay() { _overlay.Visible = false; _overlayList.Visible = false; _overlayBody.Visible = true; GetTree().Paused = false; }

    private void ShowChronicle()
    {
        if (!_started) return;
        _overlayTitle.Text = T("WORLD CHRONICLE"); _overlayBody.Visible = false; _overlayList.Visible = true; ClearOverlayList();
        foreach (var item in _chronicle.TakeLast(14)) _overlayList.AddChild(Txt($"{item.Index + 1:D2}  ·  {DeathMessages.Chronicle(item.Text, _traditionalChinese)}", 12, new Color("#bdc8c0")));
        _overlayAction.Text = T("RETURN TO THE MAZE"); _overlay.Visible = true; GetTree().Paused = true;
    }

    private void ClearOverlayList() { foreach (Node n in _overlayList.GetChildren()) n.QueueFree(); }
    private void TogglePause() { if (!_started) return; if (_overlay.Visible) HideOverlay(); else ShowOverlay("THE WORLD HOLDS ITS BREATH", "Your journey is recorded automatically. The maze waits without turning its clock.", "RETURN TO THE MAZE"); }

    public Godot.Collections.Dictionary CaptureSnapshot()
    {
        if (_dungeon is not null && _floorProgress.TryGetValue(_floor, out var currentFloorProgress))
            currentFloorProgress.ExploredCells = _dungeon.GetExploredCells();
        var characters = new Godot.Collections.Array<Variant>();
        foreach (var c in _characters)
        {
            NormalizeDuplicateWeapons(c);
            var equipment = new Godot.Collections.Dictionary();
            foreach (var pair in c.Equipment) equipment[pair.Key] = pair.Value;
            var inventorySlots = new Godot.Collections.Dictionary();
            foreach (var pair in c.InventoryPlacements) inventorySlots[pair.Key] = $"{pair.Value.X},{pair.Value.Y}";
            characters.Add(new Godot.Collections.Dictionary
            {
                ["id"] = c.Id, ["name"] = c.Name, ["alive"] = c.Alive, ["floor"] = c.LastFloor, ["position"] = c.Position,
                ["hp"] = c.Hp, ["max_hp"] = c.EffectiveMaxHp, ["base_max_hp"] = c.MaxHp, ["mana"] = c.Mana, ["attribute_points"] = c.AttributePoints,
                ["coins"] = c.Coins,
                ["strength"] = c.Strength, ["dexterity"] = c.Dexterity, ["vitality"] = c.Vitality, ["energy"] = c.Energy,
                ["damage"] = c.Damage, ["level"] = c.Level, ["xp"] = c.Xp, ["xp_next"] = c.XpNext, ["talent"] = c.Talent,
                ["inventory"] = new Godot.Collections.Array<string>(c.Inventory), ["equipment"] = equipment, ["inventory_slots"] = inventorySlots,
            });
        }
        var graves = new Godot.Collections.Array<Variant>();
        foreach (var g in _graves) graves.Add(new Godot.Collections.Dictionary { ["id"] = g.Id, ["character_id"] = g.CharacterId, ["name"] = g.CharacterName, ["floor"] = g.Floor, ["position"] = g.Position, ["cause"] = g.DeathCause, ["recovered"] = g.Recovered, ["consumed"] = g.Consumed, ["loot_transferred"] = g.LootTransferred, ["loot"] = new Godot.Collections.Array<string>(g.Loot) });
        var history = new Godot.Collections.Array<string>(_chronicle.Select(x => x.Text));
        var floors = new Godot.Collections.Dictionary();
        foreach (var x in _floorProgress) floors[x.Key.ToString()] = new Godot.Collections.Dictionary { ["objective"] = x.Value.ObjectiveCount, ["stable"] = x.Value.Stable, ["generation"] = x.Value.GenerationIndex, ["population_visit"] = x.Value.PopulationVisit, ["seed_scheme"] = x.Value.SeedScheme, ["generation_scheme"] = x.Value.GenerationScheme, ["boss_defeated"] = x.Value.BossDefeated, ["altars"] = new Godot.Collections.Array<int>(x.Value.CleansedAltars), ["explored"] = new Godot.Collections.Array<Vector2I>(x.Value.ExploredCells) };
        var markers = new Godot.Collections.Array<Variant>();
        foreach (var m in _persistentMarkers) markers.Add(new Godot.Collections.Dictionary { ["id"] = m.Id, ["floor"] = m.Floor, ["kind"] = m.Kind, ["name"] = m.Name, ["detail"] = m.Detail, ["position"] = m.Position, ["icon"] = m.IconPath, ["used"] = m.Used, ["amount"] = m.Amount });
        var bases = new Godot.Collections.Array<Variant>();
        foreach (var b in _bases) bases.Add(new Godot.Collections.Dictionary { ["id"] = b.Id, ["name"] = b.Name, ["floor"] = b.Floor, ["position"] = b.Position, ["integrity"] = b.Integrity, ["destroyed"] = b.Destroyed, ["buildings"] = new Godot.Collections.Array<string>(b.Buildings), ["storage"] = new Godot.Collections.Array<string>(b.Storage), ["residents"] = new Godot.Collections.Array<string>(b.Residents), ["room_id"] = b.RoomId, ["worker"] = b.Worker, ["trade"] = b.Trade, ["work_seconds"] = b.WorkSeconds, ["stock"] = b.Stock });
        return new Godot.Collections.Dictionary
        {
            ["schema_version"] = 1, ["world_id"] = _worldId, ["world_seed"] = WorldSeed, ["floor"] = _floor, ["highest_floor"] = _highestFloor,
            ["active_character_id"] = _activeCharacter?.Id ?? "", ["potion_count"] = _potionCount, ["characters"] = characters,
            ["graves"] = graves, ["history"] = history, ["floors"] = floors,
            ["dead_enemy_ids"] = new Godot.Collections.Array<string>(_deadEnemyIds), ["collected_item_ids"] = new Godot.Collections.Array<string>(_collectedItemIds),
            ["persistent_markers"] = markers, ["portal_network_active"] = _portalNetworkActive, ["player_position"] = _player?.GlobalPosition ?? Vector2.Zero,
            ["monster_effort"] = CaptureMonsterEffort(),
            ["weapon_rolls"] = CaptureWeaponRolls(),
            ["gear_rolls"] = CaptureGearRolls(),
            ["bases"] = bases, ["cleric_recruited"] = _clericRecruited, ["resurrection_rite_known"] = _resurrectionRiteKnown, ["raid_countdown"] = _raidCountdown, ["raid_warning_sent"] = _raidWarningSent,
            ["raid_active"] = _raidActive, ["raid_wave_index"] = _raidWaveIndex, ["raid_enemy_ids"] = new Godot.Collections.Array<string>(_activeRaidEnemyIds),
            ["completion_recorded"] = _completionRecorded,
            ["overworld_state"] = _overworld?.ToJson() ?? "",
            ["overworld_seconds"] = _overworldSeconds,
        };
    }

    private void RequestSnapshot()
    {
        if (_started && !_visitingCamp && !InWorkshop && _workshopSession is null)
        {
            _saveAfterCrossing = false;
            SnapshotRequested?.Invoke(CaptureSnapshot());
        }
    }

    private static T ReadValue<T>(Godot.Collections.Dictionary dictionary, string key, T fallback)
    {
        if (!dictionary.ContainsKey(key)) return fallback;
        Variant value = dictionary[key];
        object converted = typeof(T) == typeof(string) ? value.AsString()
            : typeof(T) == typeof(bool) ? value.AsBool()
            : typeof(T) == typeof(int) ? value.AsInt32()
            : typeof(T) == typeof(float) ? value.AsSingle()
            : typeof(T) == typeof(Vector2) ? value.AsVector2()
            : throw new InvalidOperationException($"Unsupported snapshot field type {typeof(T).Name}.");
        return (T)converted;
    }

    /// <summary>Rehydrate every field written by CaptureSnapshot and rebuild its live scene projection.</summary>
    public void RestoreSnapshot(Godot.Collections.Dictionary snapshot) => ApplySnapshot(snapshot, rerollSurface: false);

    private void ApplySnapshot(Godot.Collections.Dictionary snapshot, bool rerollSurface)
    {
        if (!snapshot.ContainsKey("world_seed")) throw new ArgumentException("Snapshot has no world_seed.", nameof(snapshot));
        _overlay.Visible = false; _overlayList.Visible = false; GetTree().Paused = false;
        _characters.Clear(); _chronicle.Clear(); _floorProgress.Clear(); _graves.Clear(); _persistentMarkers.Clear(); _bases.Clear(); _activeRaidEnemyIds.Clear(); _collectedItemIds.Clear(); _deadEnemyIds.Clear();
        RestoreWeaponRolls(snapshot);
        WorldSeed = (int)snapshot["world_seed"];
        RestoreOverworld(snapshot, rerollSurface);
        RestoreMonsterEffort(ReadValue(snapshot, "monster_effort", "{}"));
        _worldId = snapshot.ContainsKey("world_id") ? (string)snapshot["world_id"] : Guid.NewGuid().ToString("N");
        _floor = Mathf.Clamp(snapshot.ContainsKey("floor") ? (int)snapshot["floor"] : 0, 0, MaxFloor);
        _highestFloor = Mathf.Clamp(snapshot.ContainsKey("highest_floor") ? (int)snapshot["highest_floor"] : 1, 1, MaxFloor);
        _potionCount = Mathf.Max(0, snapshot.ContainsKey("potion_count") ? (int)snapshot["potion_count"] : 3);
        _completionRecorded = snapshot.ContainsKey("completion_recorded") && (bool)snapshot["completion_recorded"];
        _portalNetworkActive = snapshot.ContainsKey("portal_network_active") && (bool)snapshot["portal_network_active"];
        _clericRecruited = ReadValue(snapshot, "cleric_recruited", false); _resurrectionRiteKnown = ReadValue(snapshot, "resurrection_rite_known", false);
        _raidCountdown = ReadValue(snapshot, "raid_countdown", -1f); _raidWarningSent = ReadValue(snapshot, "raid_warning_sent", false);
        _raidActive = ReadValue(snapshot, "raid_active", false); _raidWaveIndex = ReadValue(snapshot, "raid_wave_index", 0);
        if (snapshot.ContainsKey("raid_enemy_ids")) foreach (Variant id in (Godot.Collections.Array)snapshot["raid_enemy_ids"]) _activeRaidEnemyIds.Add((string)id);

        if (snapshot.ContainsKey("characters"))
            foreach (Variant entry in (Godot.Collections.Array)snapshot["characters"])
            {
                var d = (Godot.Collections.Dictionary)entry;
                var c = new WorldCharacter
                {
                    Id = (string)ReadValue(d, "id", ""), Name = (string)ReadValue(d, "name", "Wanderer"), Alive = (bool)ReadValue(d, "alive", true),
                    LastFloor = Mathf.Clamp((int)ReadValue(d, "floor", 0), 0, MaxFloor), Position = (Vector2)ReadValue(d, "position", Vector2.Zero),
                    Hp = (float)ReadValue(d, "hp", 70f), MaxHp = Mathf.Max(1, (float)ReadValue(d, "base_max_hp", ReadValue(d, "max_hp", 70f))),
                    Strength = Math.Max(1, ReadValue(d, "strength", HeroStats.StartingAttribute)),
                    Dexterity = Math.Max(1, ReadValue(d, "dexterity", HeroStats.StartingAttribute)),
                    Vitality = Math.Max(1, ReadValue(d, "vitality", HeroStats.StartingAttribute)),
                    Energy = Math.Max(1, ReadValue(d, "energy", HeroStats.StartingAttribute)),
                    Level = Mathf.Max(1, (int)ReadValue(d, "level", 1)), Xp = Mathf.Max(0, (int)ReadValue(d, "xp", 0)), XpNext = Mathf.Max(1, (int)ReadValue(d, "xp_next", 40)), Talent = (string)ReadValue(d, "talent", "Iron Will")
                };
                c.AttributePoints = Math.Max(0, ReadValue(d, "attribute_points", (c.Level - 1) * HeroStats.PointsPerLevel));
                c.Coins = Math.Max(0, ReadValue(d, "coins", 0));
                c.Mana = Mathf.Max(0, ReadValue(d, "mana", c.MaxMana));
                if (d.ContainsKey("inventory")) foreach (Variant item in (Godot.Collections.Array)d["inventory"]) c.Inventory.Add((string)item);
                if (d.ContainsKey("inventory_slots"))
                {
                    var savedSlots = (Godot.Collections.Dictionary)d["inventory_slots"];
                    foreach (Variant item in savedSlots.Keys)
                    {
                        string[] coordinates = ((string)savedSlots[item]).Split(',');
                        if (coordinates.Length == 2 && int.TryParse(coordinates[0], out int col) && int.TryParse(coordinates[1], out int row) && col >= 0 && row >= 0)
                            c.InventoryPlacements[(string)item] = new Vector2I(col, row);
                    }
                }
                if (d.ContainsKey("equipment"))
                {
                    c.Equipment.Clear();
                    foreach (Variant key in ((Godot.Collections.Dictionary)d["equipment"]).Keys)
                        c.Equipment[(string)key] = (string)((Godot.Collections.Dictionary)d["equipment"])[key];
                    NormalizeLegacyAccessorySlot(c);
                }
                _characters.Add(c);
            }
        string activeId = snapshot.ContainsKey("active_character_id") ? (string)snapshot["active_character_id"] : "";
        _activeCharacter = _characters.FirstOrDefault(c => c.Id == activeId) ?? _characters.FirstOrDefault();
        if (_activeCharacter is null)
        {
            _activeCharacter = CreateCharacter("Wanderer", 1);
            _characters.Add(_activeCharacter);
        }
        if (snapshot.ContainsKey("graves"))
            foreach (Variant entry in (Godot.Collections.Array)snapshot["graves"])
            {
                var d = (Godot.Collections.Dictionary)entry; var loot = new List<string>();
                if (d.ContainsKey("loot")) foreach (Variant item in (Godot.Collections.Array)d["loot"]) loot.Add((string)item);
                var g = new GraveRecord((string)ReadValue(d, "id", ""), (string)ReadValue(d, "character_id", ""), (string)ReadValue(d, "name", "Wanderer"), Mathf.Clamp((int)ReadValue(d, "floor", 0), 0, MaxFloor), (Vector2)ReadValue(d, "position", Vector2.Zero), (string)ReadValue(d, "cause", "Unknown danger"), loot, (bool)ReadValue(d, "recovered", false));
                g.Consumed = ReadValue(d, "consumed", false); g.LootTransferred = ReadValue(d, "loot_transferred", g.Recovered); _graves.Add(g);
            }
        if (snapshot.ContainsKey("history"))
            foreach (Variant text in (Godot.Collections.Array)snapshot["history"]) _chronicle.Add(new ChronicleEntry(_chronicle.Count, "Restored", (string)text));
        if (snapshot.ContainsKey("floors"))
            foreach (var key in ((Godot.Collections.Dictionary)snapshot["floors"]).Keys)
            {
                var floors = (Godot.Collections.Dictionary)snapshot["floors"]; var d = (Godot.Collections.Dictionary)floors[key];
                if (!int.TryParse((string)key, out int index) || index < 0 || index > MaxFloor) continue;
                var p = new FloorProgress { ObjectiveCount = Mathf.Max(0, (int)ReadValue(d, "objective", 0)), Stable = (bool)ReadValue(d, "stable", false), GenerationIndex = Mathf.Max(0, ReadValue(d, "generation", 0)), PopulationVisit = Mathf.Max(0, ReadValue(d, "population_visit", 0)), SeedScheme = Mathf.Clamp((int)ReadValue(d, "seed_scheme", 1), 1, 2), GenerationScheme = Mathf.Clamp((int)ReadValue(d, "generation_scheme", 1), 1, 4), BossDefeated = (bool)ReadValue(d, "boss_defeated", false) };
                if (d.ContainsKey("altars")) foreach (Variant altar in (Godot.Collections.Array)d["altars"]) p.CleansedAltars.Add((int)altar);
                if (d.ContainsKey("explored")) foreach (Variant cell in (Godot.Collections.Array)d["explored"]) p.ExploredCells.Add((Vector2I)cell);
                // Older saves only froze a floor when it was left. Preserve that
                // progress if the save was captured immediately after its final objective.
                UpdateFloorStability(index, p);
                _floorProgress[index] = p;
            }
        // Snapshots predating floor records used the original fixed-grid geometry for their
        // current underground layer. Keep that map version when rehydrating the old instance.
        if (!_floorProgress.ContainsKey(_floor))
            _floorProgress[_floor] = new FloorProgress { GenerationScheme = _floor == 0 ? 3 : 4 };
        if (snapshot.ContainsKey("dead_enemy_ids")) foreach (Variant id in (Godot.Collections.Array)snapshot["dead_enemy_ids"]) _deadEnemyIds.Add((string)id);
        if (snapshot.ContainsKey("collected_item_ids")) foreach (Variant id in (Godot.Collections.Array)snapshot["collected_item_ids"]) _collectedItemIds.Add((string)id);
        if (snapshot.ContainsKey("persistent_markers"))
            foreach (Variant entry in (Godot.Collections.Array)snapshot["persistent_markers"])
            {
                var d = (Godot.Collections.Dictionary)entry;
                _persistentMarkers.Add(new MarkerRecord((string)ReadValue(d, "id", ""), Mathf.Clamp((int)ReadValue(d, "floor", 0), 0, MaxFloor), (string)ReadValue(d, "kind", "cache"), (string)ReadValue(d, "name", "Marker"), (string)ReadValue(d, "detail", ""), (Vector2)ReadValue(d, "position", Vector2.Zero), (string)ReadValue(d, "icon", ""), (bool)ReadValue(d, "used", false))
                { Amount = Math.Max(0, ReadValue(d, "amount", 0)) });
            }
        if (snapshot.ContainsKey("bases")) foreach (Variant entry in (Godot.Collections.Array)snapshot["bases"])
        {
            var d = (Godot.Collections.Dictionary)entry; var b = new BaseRecord { Id = ReadValue(d, "id", ""), Name = ReadValue(d, "name", "Wayfarer's Camp"), Floor = Mathf.Clamp(ReadValue(d, "floor", 0), 0, MaxFloor), Position = ReadValue(d, "position", Vector2.Zero), Integrity = ReadValue(d, "integrity", 100), Destroyed = ReadValue(d, "destroyed", false) };
            if (d.ContainsKey("buildings")) foreach (Variant x in (Godot.Collections.Array)d["buildings"]) b.Buildings.Add((string)x);
            if (d.ContainsKey("storage")) foreach (Variant x in (Godot.Collections.Array)d["storage"]) b.Storage.Add((string)x);
            if (d.ContainsKey("residents")) foreach (Variant x in (Godot.Collections.Array)d["residents"]) b.Residents.Add((string)x);
            b.RoomId = ReadValue(d, "room_id", -1);
            b.Worker = ReadValue(d, "worker", "");
            b.Trade = ReadValue(d, "trade", "Timber");
            b.WorkSeconds = ReadValue(d, "work_seconds", 0f);
            b.Stock = ReadValue(d, "stock", 0);
            _bases.Add(b);
        }
        if (rerollSurface)
        {
            _deadEnemyIds.RemoveWhere(id => id.StartsWith("surface-", StringComparison.Ordinal));
            if (_floorProgress.TryGetValue(0, out var surfaceProgress)) surfaceProgress.ExploredCells.Clear();
            if (_floor > 0) RelocateSurfaceRecordsFromBelow();
        }
        _deathHandled = !_activeCharacter.Alive; _started = true; _titleScreen.Visible = false; SetGameplayUiVisible(true);
        Vector2? restoredPosition = rerollSurface && _floor == 0 ? null : ReadValue(snapshot, "player_position", _activeCharacter.Position);
        BuildFloor(_floor, true, restoredPosition, relocateSurfaceRecords: rerollSurface);
        if (_playerHealth is not null) _playerHealth.Restore(_activeCharacter.Alive ? Mathf.Clamp(_activeCharacter.Hp, 1, _activeCharacter.EffectiveMaxHp) : _activeCharacter.EffectiveMaxHp, _activeCharacter.EffectiveMaxHp);
        _activeCharacter.Position = _player?.GlobalPosition ?? _activeCharacter.Position;
        ResumeRaidIfNeeded();
        UpdateHud();
        if (!_activeCharacter.Alive)
        {
            _deathRestoredFromSave = true;
            RenderDeathOverlay();
            _overlayAction.Pressed -= HideOverlay; _overlayAction.Pressed += StartAfterDeath;
        }
    }

    private ProgressBar Progress(string tooltip, Color fill)
    {
        var bar = new ProgressBar { CustomMinimumSize = new Vector2(0, 12), MaxValue = 100, Value = 100, ShowPercentage = false, TooltipText = tooltip };
        var bg = new StyleBoxFlat { BgColor = new Color("#20262b"), BorderColor = new Color("#080e14"),
            BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1, AntiAliasing = false };
        var fg = new StyleBoxFlat { BgColor = fill, BorderColor = fill.Darkened(.32f),
            BorderWidthBottom = 2, BorderWidthRight = 1, AntiAliasing = false };
        bar.AddThemeStyleboxOverride("background", bg); bar.AddThemeStyleboxOverride("fill", fg); return bar;
    }

    private PanelContainer Panel(string name, Vector2 position, Vector2 size, Color fill, Color border)
    {
        var panel = new PanelContainer { Name = name, Position = position, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBox style = border.A == 0
            ? new StyleBoxFlat { BgColor = fill, AntiAliasing = false }
            : PixelUi.Frame(fill, border);
        panel.AddThemeStyleboxOverride("panel", style); return panel;
    }

    private Label Txt(string text, int size, Color color, bool center = false)
    {
        var label = new Label { Text = T(text), HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_color", color); label.AddThemeFontSizeOverride("font_size", size); return label;
    }

    private Theme PixelTheme() => _pixelTheme ??= PixelUi.CreateTheme();

    private void StyleButton(Button button, Color baseColor)
    {
        button.Text = T(button.Text);
        button.AddThemeColorOverride("font_color", new Color("#f2e1b3")); button.AddThemeFontSizeOverride("font_size", 14);
        button.AddThemeStyleboxOverride("normal", PixelUi.Frame(baseColor, new Color("#9f8053"), 4));
        button.AddThemeStyleboxOverride("hover", PixelUi.Frame(baseColor.Lightened(.14f), new Color("#c4a26b"), 4));
        button.AddThemeStyleboxOverride("pressed", PixelUi.Frame(baseColor.Darkened(.16f), new Color("#e5c286"), 4));
        button.AddThemeStyleboxOverride("hover_pressed", PixelUi.Frame(baseColor.Darkened(.09f), new Color("#e5c286"), 4));
        button.AddThemeStyleboxOverride("disabled", PixelUi.Frame(baseColor.Darkened(.40f), new Color("#5b5142"), 4));
        var focus = PixelUi.Frame(baseColor, new Color("#ffe4a3"), 4);
        focus.DrawCenter = false;
        button.AddThemeStyleboxOverride("focus", focus);
    }

    private static void StyleInventorySocket(Button button, Color fill, Color edge)
    {
        button.AddThemeStyleboxOverride("normal", PixelUi.Frame(fill, edge, 3));
        button.AddThemeStyleboxOverride("hover", PixelUi.Frame(fill.Lightened(.12f), edge.Lightened(.2f), 3));
        button.AddThemeStyleboxOverride("pressed", PixelUi.Frame(fill.Darkened(.16f), edge.Lightened(.28f), 3));
        button.AddThemeStyleboxOverride("hover_pressed", PixelUi.Frame(fill.Darkened(.08f), edge.Lightened(.28f), 3));
    }

    private sealed class BaseRecord
    {
        public string Id = ""; public string Name = "Wayfarer's Camp"; public int Floor; public Vector2 Position; public int Integrity = 100; public bool Destroyed;
        public int RoomId = -1; public string Worker = ""; public string Trade = "Timber"; public float WorkSeconds; public int Stock;
        public List<string> Buildings = new(); public List<string> Storage = new(); public List<string> Residents = new();
        public bool Established => Buildings.Contains("Bed") && Buildings.Contains("Door") && Buildings.Count(x => x == "Wall") >= 4;
    }
    private sealed class WorldCharacter
    {
        public string Id = ""; public string Name = ""; public bool Alive; public float Hp; public float MaxHp;
        public float GearMaxLifeBonus; public float GearManaBonus;
        public float EffectiveMaxHp => MaxHp + GearMaxLifeBonus;
        public int Strength = HeroStats.StartingAttribute, Dexterity = HeroStats.StartingAttribute;
        public int Vitality = HeroStats.StartingAttribute, Energy = HeroStats.StartingAttribute, AttributePoints;
        public float Mana;
        public int Coins;
        public float MaxMana => HeroStats.Mana(Energy) + GearManaBonus;
        public float Damage; public int Level; public int Xp; public int XpNext; public string Talent = ""; public int LastFloor;
        public Vector2 Position; public List<string> Inventory = new();
        public Dictionary<string, string> Equipment = new(StringComparer.Ordinal) { ["weapon"] = "Rustbound Sword" };
        public Dictionary<string, Vector2I> InventoryPlacements = new(StringComparer.Ordinal);
    }
    private sealed class FloorProgress { public int ObjectiveCount; public int GenerationIndex; public int PopulationVisit; public int SeedScheme = 2; public int GenerationScheme = 4; public bool Stable; public bool BossDefeated; public HashSet<int> CleansedAltars = new(); public Godot.Collections.Array<Vector2I> ExploredCells = new(); }
    private sealed class GraveRecord
    {
        public string Id; public string CharacterId; public string CharacterName; public int Floor; public Vector2 Position; public string DeathCause; public List<string> Loot; public bool Recovered; public bool Consumed; public bool LootTransferred;
        public GraveRecord(string id, string cid, string name, int floor, Vector2 pos, string cause, List<string> loot, bool recovered) { Id=id; CharacterId=cid; CharacterName=name; Floor=floor; Position=pos; DeathCause=cause; Loot=loot; Recovered=recovered; }
    }
    private sealed class MarkerRecord
    {
        public string Id; public int Floor; public string Kind; public string Name; public string Detail; public Vector2 Position; public string IconPath; public bool Used;
        public int Amount;
        public MarkerRecord(string id,int floor,string kind,string name,string detail,Vector2 position,string icon,bool used) { Id=id;Floor=floor;Kind=kind;Name=name;Detail=detail;Position=position;IconPath=icon;Used=used; }
    }
    private sealed record ChronicleEntry(int Index, string EventType, string Text);
}
