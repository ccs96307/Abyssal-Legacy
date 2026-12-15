using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

/// <summary>A small playable view over the laboratory's exact rendered plan.</summary>
public partial class ProceduralTownArtWalk : Control
{
    private const float CellPixels = ProceduralTownExperiment.TilePixels;
    private const float WalkSpeed = 116f;
    private bool _wide;
    private float Zoom => _wide && !_inside ? .8f : 1.25f;
    internal const float AdventurerScale = .82f;
    // The tallest occupied LPC idle frame is 48px in its 128px source cell.
    internal const float AdventurerHeight = 48f * AdventurerScale;
    internal const float AdventurerWidth = 30f * AdventurerScale;
    private ProceduralTownExperiment _town = null!;
    private HashSet<Vector2I> _buildingCells = [];
    private Dictionary<Vector2I, List<TownPropBody>> _obstaclesByCell = [];
    private Action _exit = null!;
    private bool _chinese, _ready;
    private Node2D _world = null!;
    private Node2D _hero = null!;
    private RpgMakerCharacterAnimator _animator = null!;
    // Node positions, depth sorting and the camera use projected pixels. Gameplay
    // queries and movement use the square construction grid in plan coordinates.
    private Vector2 HeroPlanPosition
    {
        get => TownProjection.UnprojectGround(_hero.Position);
        set => _hero.Position = TownProjection.Ground(value);
    }
    private Vector2 _cameraCenter;
    private float _topMargin;
    private PanelContainer _hud = null!;
    private Vector2? _studyCameraTarget;
    private IReadOnlyList<TownWalkElevation> _elevations = [];
    private bool _massing;

    private readonly Dictionary<Sprite2D, ShaderMaterial> _ambient = new();
    private bool _motion = true;

    internal void SetAmbientMotion(bool enabled)
    {
        _motion = enabled;
        foreach (var (sprite, material) in _ambient)
            sprite.Material = enabled ? material : null;
    }

    internal void SetMassing(bool enabled)
    {
        _massing = enabled;
        foreach (var item in _elevations)
            _buildingSprites[item.Placement.BuildingId].Texture = enabled ? item.Massing.Value : item.Texture;
    }
    private Label _prompt = null!;
    private Label _notice = null!;
    private ProceduralTownParcels.Building? _nearbyDoor;
    private ProceduralTownInteriors.RoomView? _interior;
    private Sprite2D? _interiorBuildingSprite;
    private string? _interiorBuildingId;
    private readonly Dictionary<string, Sprite2D> _buildingSprites = new(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, TownElevation> _placements = new Dictionary<string, TownElevation>(StringComparer.Ordinal);
    private readonly HashSet<Sprite2D> _cutaways = [];
    private Vector2 _previousOcclusionPosition = Vector2.Inf;
    private bool _inside;
    private float _noticeTime;
    private TownAftermath? _aftermath;

    internal void Initialize(ProceduralTownExperiment town, TownWalkArt art, bool traditionalChinese, Action exit)
    {
        _town = town;
        _aftermath = art.Aftermath;
        _topMargin = art.GroundOrigin.Y;
        _elevations = art.Elevations;
        _buildingCells = town.Layout.Buildings.SelectMany(building => building.FootprintCells).ToHashSet();
        _obstaclesByCell = TownWalkAudit.IndexBodies(art.Obstacles, town.Streets.Width, town.Streets.Height);
        _placements = art.Elevations.Select(item => item.Placement)
            .ToDictionary(item => item.BuildingId, StringComparer.Ordinal);
        _chinese = traditionalChinese;
        _exit = exit;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        ClipContents = true;
        Theme = PixelUi.CreateTheme();

        _world = new Node2D
        {
            Name = "TownWalkWorld", TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Scale = Vector2.One * Zoom, YSortEnabled = true,
        };
        AddChild(_world);
        var map = new Sprite2D { Name = "RenderedTown", Texture = art.Ground, Position = art.GroundOrigin, Centered = false };
        _world.AddChild(map);
        foreach (var boat in art.Boats)
        {
            var bob = new ShaderMaterial { Shader = GD.Load<Shader>("res://World/TownSkiff.gdshader") };
            var hull = new Sprite2D { Texture = boat.Texture, Position = boat.Position, Material = bob, ZIndex = 1 };
            hull.SetMeta("asset_key", "moored_skiff");
            _world.AddChild(hull);
            _ambient[hull] = bob;
        }
        var breeze = GD.Load<Shader>("res://World/TownBreeze.gdshader");
        var effects = new Dictionary<int, ShaderMaterial>();
        foreach (var prop in art.StreetProps)
        {
            var texture = ProceduralTownPixelArt.SpriteTexture(prop.AssetKey, prop.Destination);
            var rect = prop.Destination;
            var scale = (Vector2)rect.Size / texture.GetSize();
            var placed = new Sprite2D
            {
                Texture = texture, Centered = false, Scale = scale, ZIndex = 3,
                Position = new Vector2(rect.Position.X, rect.End.Y),
                Offset = new Vector2(0, -texture.GetHeight()),
            };
            placed.SetMeta("asset_key", prop.AssetKey);
            int kind = prop.AssetKey switch
            {
                "civic_linden" or "civic_cherry" or "ruined_civic_linden" or "ruined_civic_cherry" => 0,
                "civic_flowers" => 1, "civic_stall" => 2,
                "civic_lamp" => 3, "civic_basin" => 4, _ => -1
            };
            if (kind >= 0)
            {
                if (kind == 4) placed.Name = "MarketFountain";
                if (!effects.TryGetValue(kind, out var material))
                {
                    material = new ShaderMaterial { Shader = kind == 4
                        ? GD.Load<Shader>("res://World/TownFountainWater.gdshader") : breeze };
                    if (kind != 4) material.SetShaderParameter("kind", kind);
                    effects[kind] = material;
                }
                placed.Material = material;
                if (kind != 4)
                    placed.SetInstanceShaderParameter("phase", rect.Position.X * .012f + rect.End.Y * .007f);
                _ambient[placed] = material;
            }
            _world.AddChild(placed);
        }
        var cutaway = GD.Load<Shader>("res://World/TownWalkOcclusion.gdshader");
        foreach (var fitted in art.Elevations)
        {
            var elevation = fitted.Placement;
            var rect = elevation.Destination;
            var building = new Sprite2D
            {
                Name = $"Elevation_{elevation.AssetKey}",
                ZIndex = 3,
                Texture = fitted.Texture, Centered = false, Material = new ShaderMaterial { Shader = cutaway },
                Position = new Vector2(rect.Position.X, elevation.GroundY),
                Offset = new Vector2(0, -rect.Size.Y),
            };
            building.SetMeta("portal_position", elevation.Portal);
            building.SetMeta("portal_height", elevation.DoorHeight);
            building.SetMeta("portal_width", elevation.DoorWidth);
            building.SetMeta("portal_faces_route", elevation.PortalFacesRoute);
            building.SetMeta("portal_facing", elevation.Facing);
            building.SetMeta("building_id", elevation.BuildingId);
            building.SetMeta("condition", _aftermath?.Buildings[elevation.BuildingId].Condition.ToString() ?? "Sound");
            building.SetMeta("storeys", elevation.Storeys);
            building.SetMeta("floor_area", elevation.FloorArea);
            _world.AddChild(building, forceReadableName: true);
            _buildingSprites[elevation.BuildingId] = building;
        }

        Vector2I start = FindStart();
        // The animator offsets the LPC sprite so the parent origin is its foot baseline.
        _hero = new Node2D { Name = "TownAdventurer", Position = TownProjection.Ground(Center(start)), ZIndex = 3 };
        _hero.AddChild(new AnimatedSprite2D { Name = "RpgMakerSprite", Scale = Vector2.One * AdventurerScale, TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
        _animator = new RpgMakerCharacterAnimator
        {
            Name = "TownAnimator", UseLpcWarrior = true,
            AppearanceStyleId = HeroAppearanceStyle.ReadPreference(),
        };
        _hero.AddChild(_animator);
        _world.AddChild(_hero);
        _cameraCenter = _hero.Position;

        var ui = new CanvasLayer { Name = "WalkHud", Layer = 10 };
        AddChild(ui);
        var box = _hud = new PanelContainer { Name = "WalkControls", Position = new Vector2(14, 14), MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#18201ddd"), new Color("#bca876"), 3));
        ui.AddChild(box);
        var labels = new VBoxContainer();
        labels.AddThemeConstantOverride("separation", 3);
        box.AddChild(labels);
        var title = _town.IsReferenceStreet
            ? TextLabel("Reference street · Tab changes building materials", "建築樣本街 · Tab 切換量體與像素", 16)
            : TextLabel("Tab materials · V motion · Z zoom", "Tab 量體與像素 · V 動畫 · Z 遠近", 16);
        labels.AddChild(title);
        _prompt = TextLabel($"{MovementHint()} to walk · {GameBindings.KeyLabel("interact")} inspect a door · Esc return", $"{MovementHint()} 移動 · {GameBindings.KeyLabel("interact")} 查看門牌 · Esc 返回", 12);
        labels.AddChild(_prompt);
        _notice = TextLabel("", "", 12);
        _notice.Visible = false;
        labels.AddChild(_notice);
        _ready = true;
    }

    public override void _Ready()
    {
        if (!_ready) return;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        UpdateCamera(1f);
    }

    private static string MovementHint() =>
        string.Join("/", new[] { "move_up", "move_left", "move_down", "move_right" }.Select(GameBindings.KeyLabel));

    private static readonly (string Action, Key Direction)[] Directions =
    [
        ("move_left", Key.A), ("move_right", Key.D), ("move_up", Key.W), ("move_down", Key.S),
    ];
    private readonly Dictionary<Key, Key> _heldDirections = [];

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventKey { Echo: false } key) return;
        Key physical = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
        if (!key.Pressed)
        {
            _heldDirections.Remove(physical);
            return;
        }
        foreach (var (action, direction) in Directions)
            if (GameBindings.Matches(input, action))
            {
                _heldDirections[physical] = direction;
                break;
            }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut) _heldDirections.Clear();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_ready) return;
        Vector2 motion = Vector2.Zero;
        if (_heldDirections.ContainsValue(Key.A)) motion.X -= 1;
        if (_heldDirections.ContainsValue(Key.D)) motion.X += 1;
        if (_heldDirections.ContainsValue(Key.W)) motion.Y -= 1;
        if (_heldDirections.ContainsValue(Key.S)) motion.Y += 1;
        if (motion.LengthSquared() > 1) motion = motion.Normalized();
        Vector2 before = HeroPlanPosition;
        Vector2 movement = motion * (float)delta * WalkSpeed;
        TryAxisMove(new Vector2(movement.X, 0));
        TryAxisMove(new Vector2(0, movement.Y));
        Vector2 velocity = delta > 0 ? (HeroPlanPosition - before) / (float)delta : Vector2.Zero;
        _animator.SetMotion(velocity);
        UpdateDoorPrompt();
    }

    public override void _Process(double delta)
    {
        if (!_ready) return;
        UpdateRoofCover();
        UpdateCamera(1f - MathF.Exp(-8f * (float)delta));
        if (_noticeTime > 0)
        {
            _noticeTime -= (float)delta;
            if (_noticeTime <= 0) _notice.Visible = false;
        }
        TickTownProfile();
    }

    private void UpdateRoofCover()
    {
        var feet = _hero.Position;
        if (feet == _previousOcclusionPosition) return;
        _previousOcclusionPosition = feet;
        foreach (var prop in _ambient.Keys)
        {
            if (prop.ZIndex < _hero.ZIndex) continue;
            var local = (feet - prop.Position - Vector2.Down * (AdventurerHeight * .6f)) / prop.Scale;
            bool obscured = prop.Position.Y >= feet.Y && prop.GetRect().HasPoint(local)
                && prop.IsPixelOpaque(local);
            if (obscured != (prop.SelfModulate.A < 1f))
                prop.SelfModulate = new Color(1, 1, 1, obscured ? .28f : 1f);
        }
        foreach (var building in _buildingSprites.Values)
        {
            Vector2 chest = feet - building.Position - Vector2.Down * (AdventurerHeight * .52f);
            var bounds = building.GetRect();
            bool covers = building.Visible && building.Position.Y >= feet.Y &&
                bounds.Grow(72).HasPoint(chest);
            var material = (ShaderMaterial)building.Material;
            if (covers)
            {
                _cutaways.Add(building);
                material.SetShaderParameter("head_px", chest - bounds.Position);
            }
            else if (_cutaways.Remove(building))
            {
                material.SetShaderParameter("head_px", new Vector2(-1000, -1000));
            }
        }
    }

    private void UpdateCamera(float follow)
    {
        _world.Scale = Vector2.One * Zoom;
        Vector2 half = Size / (2f * Zoom);
        Vector2 bounds = TownProjection.Ground(new Vector2(_town.Streets.Width, _town.Streets.Height) * CellPixels);
        Vector2 target = _studyCameraTarget ?? (_hero.Position + new Vector2(0, _wide && !_inside ? -92 : 8));
        _cameraCenter = _studyCameraTarget ?? _cameraCenter.Lerp(target, follow);
        // A canvas transform keeps the exported view independent of the parent scene's camera.
        float x = Math.Clamp(_cameraCenter.X, half.X, Math.Max(half.X, bounds.X - half.X));
        float y = Math.Clamp(_cameraCenter.Y, half.Y + _topMargin, Math.Max(half.Y, bounds.Y - half.Y));
        _world.Position = (Size * .5f - new Vector2(x, y) * Zoom).Round();
        // Keep north-west landings visible when the camera reaches its limit.
        var feet = _world.Position + _hero.Position * Zoom;
        _hud.Position = new Vector2(14, feet.X < _hud.Size.X + 42 && feet.Y < _hud.Size.Y + 90
            ? Math.Max(14, Size.Y - _hud.Size.Y - 14) : 14);
    }

    internal void StartAtPlaza()
    {
        if (_town.Axis is not { } axis) return;
        _wide = true;
        SetMeta("hall_door",axis.Door);
        for (int offset=126;offset>=10;offset-=4)
        {
            var point = axis.Door + Vector2.Down * offset;
            if (!IsWalkable(point)) continue;
            HeroPlanPosition = point;
            _cameraCenter = _hero.Position;
            UpdateCamera(1f);
            return;
        }
    }

    internal void StartAtDock()
    {
        if (_town.Docks.FirstOrDefault() is not { } dock) return;
        HeroPlanPosition = dock.Start;
        _cameraCenter = _hero.Position;
        SetMeta("dock_start", (Vector2)dock.Start);
        SetMeta("dock_end", (Vector2)dock.End);
        SetMeta("dock_width", dock.Width);
        UpdateCamera(1f);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        Key code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
        if (GameBindings.Matches(input, "interact") && _nearbyDoor is { } door)
        {
            GetViewport().SetInputAsHandled();
            if (_inside) LeaveBuilding(); else EnterBuilding(door);
        }
        else if (code == Key.Escape) { GetViewport().SetInputAsHandled(); _exit(); }
        else if (code == Key.Z && !_inside)
        {
            GetViewport().SetInputAsHandled();
            _wide = !_wide;
            UpdateCamera(1f);
        }
        else if (code == Key.V)
        {
            GetViewport().SetInputAsHandled();
            SetAmbientMotion(!_motion);
            ShowNotice(_motion ? (_chinese ? "環境動畫已開啟" : "Ambient motion on")
                : (_chinese ? "環境動畫已關閉" : "Ambient motion off"));
        }
        else if (code == Key.Tab)
        {
            GetViewport().SetInputAsHandled();
            SetMassing(!_massing);
        }
    }

    private Vector2I FindStart()
    {
        if (_town.IsReferenceStreet)
        {
            var inn = _town.Layout.Buildings.First(building => building.Use == ProceduralTownParcels.BuildingUse.Inn);
            return inn.Entrance.RouteToRoad[^1];
        }
        var roads = _town.Layout.RoadCells.ToHashSet();
        var plaza = _town.Layout.Parcels.FirstOrDefault(parcel => parcel.PublicUse == "central_plaza");
        if (plaza is not null)
        {
            var plazaCells = plaza.Cells.ToHashSet();
            Vector2I? plazaEdge = roads.Where(cell => Cardinal.Any(direction => plazaCells.Contains(cell + direction)))
                .Where(cell => IsWalkable(Center(cell)))
                .OrderBy(cell => ((Vector2)cell + Vector2.One * .5f).DistanceTo(_town.Streets.Center))
                .Select(cell => (Vector2I?)cell).FirstOrDefault();
            if (plazaEdge is { } edge) return edge;
        }
        return roads.OrderBy(cell => ((Vector2)cell + Vector2.One * .5f).DistanceSquaredTo(_town.Streets.Center))
            .FirstOrDefault(cell => IsWalkable(Center(cell)));
    }

    private void TryAxisMove(Vector2 offset)
    {
        if (offset == Vector2.Zero) return;
        Vector2 candidate = HeroPlanPosition + offset;
        if (IsWalkable(candidate)) HeroPlanPosition = candidate;
    }

    private bool IsWalkable(Vector2 position)
    {
        if (_inside && _interior is { } interior)
        {
            ReadOnlySpan<Vector2> insideChecks = [position, position + new Vector2(-7, -7), position + new Vector2(7, -7), position + new Vector2(-7, 7), position + new Vector2(7, 7)];
            foreach (var point in insideChecks)
            {
                var cell = new Vector2I(Mathf.FloorToInt(point.X / CellPixels), Mathf.FloorToInt(point.Y / CellPixels));
                if (!interior.FloorCells.Contains(cell) || interior.BlockedCells.Contains(cell)) return false;
            }
            return true;
        }
        if (_obstaclesByCell.TryGetValue((Vector2I)(position / CellPixels).Floor(), out var neighbors))
            foreach (var obstacle in neighbors)
                if (obstacle.Blocks(position)) return false;
        ReadOnlySpan<Vector2> checks = [position, position + new Vector2(-7, -7), position + new Vector2(7, -7), position + new Vector2(-7, 7), position + new Vector2(7, 7)];
        foreach (var point in checks)
        {
            var cell = new Vector2I(Mathf.FloorToInt(point.X / CellPixels), Mathf.FloorToInt(point.Y / CellPixels));
            if (cell.X < 0 || cell.Y < 0 || cell.X >= _town.Streets.Width || cell.Y >= _town.Streets.Height
                || (_town.Streets.TerrainCost[cell.Y * _town.Streets.Width + cell.X] >= 20f && !_town.OnDeck(point))
                || _buildingCells.Contains(cell)) return false;
        }
        return true;
    }

    private Vector2 _previousPromptPosition = Vector2.Inf;

    private void UpdateDoorPrompt()
    {
        if (_hero.Position == _previousPromptPosition) return;
        _previousPromptPosition = _hero.Position;
        if (_inside && _interiorBuildingId is { } insideId)
        {
            _nearbyDoor = _interior is { } room && room.DoorInside.DistanceTo(HeroPlanPosition) < 25f
                ? _town.Layout.Buildings.FirstOrDefault(item => item.Id == insideId) : null;
            _prompt.Text = _nearbyDoor is not null
                ? (_chinese ? $"{MovementHint()} 移動 · {GameBindings.KeyLabel("interact")} 離開 · Esc 返回" : $"{MovementHint()} to walk · {GameBindings.KeyLabel("interact")} leave · Esc return")
                : (_chinese ? $"{MovementHint()} 移動 · 回到門口按 {GameBindings.KeyLabel("interact")} · Esc 返回" : $"{MovementHint()} to walk · return to the door and press {GameBindings.KeyLabel("interact")} · Esc return");
            return;
        }
        var door = _town.Layout.Buildings
            .Select(building => (Building: building, Distance: EntranceDistance(building)))
            .Where(item => item.Distance < 25f).OrderBy(item => item.Distance).FirstOrDefault();
        _nearbyDoor = door.Building;
        if (_nearbyDoor is { } site && _aftermath?.Buildings[site.Id] is {Closed:true} closed)
            _prompt.Text = UseName(site.Use, _chinese) + " · " + Closure(closed);
        else if (_nearbyDoor is { } building)
            _prompt.Text = _chinese ? $"{MovementHint()} 移動 · {GameBindings.KeyLabel("interact")} {(_inside ? $"離開" : $"進入")}{UseName(building.Use, true)} · Esc 返回"
                : $"{MovementHint()} to walk · {GameBindings.KeyLabel("interact")} {(_inside ? $"leave" : $"enter")} {UseName(building.Use, false)} · Esc return";
        else _prompt.Text = _chinese ? $"{MovementHint()} 移動 · 靠近門口按 {GameBindings.KeyLabel("interact")} · Esc 返回" : $"{MovementHint()} to walk · {GameBindings.KeyLabel("interact")} near a door · Esc return";
    }

    private float EntranceDistance(ProceduralTownParcels.Building building)
    {
        var placement = GetPlacement(building.Id);
        if (placement is null) return float.MaxValue;
        Vector2 outward = placement.Facing == Vector2I.Zero ? Vector2.Down : ((Vector2)placement.Facing).Normalized();
        if (building.Entrance.RouteToRoad.Count == 0) return float.MaxValue;
        Vector2 portal = TownProjection.UnprojectGround(placement.Portal);
        Vector2 relative = HeroPlanPosition - portal;
        float along = relative.Dot(outward);
        float across = Math.Abs(relative.Dot(outward.Orthogonal()));
        if (along < 0 || across > placement.DoorWidth * .5f + 12f) return float.MaxValue;
        Vector2 threshold = portal + outward * 12f;
        return threshold.DistanceTo(HeroPlanPosition);
    }

    private string Closure(TownLoss site) => site.Condition==BuildingCondition.Ruined
        ? (_chinese ? "建築倒塌 · 瓦礫封住入口" : "Collapsed · entrance buried")
        : (_chinese ? "修復中 · 暫停進入" : "Closed for repairs");

    private void EnterBuilding(ProceduralTownParcels.Building building)
    {
        if (_aftermath?.Buildings[building.Id] is {Closed:true} site)
        {
            ShowNotice(Closure(site));
            return;
        }
        if (!_buildingSprites.TryGetValue(building.Id, out var elevation))
        {
            ShowNotice(_chinese ? "找不到建築入口。" : "This entrance is unavailable.");
            return;
        }
        // The rendered sprite stores its elevation via the matching placement in town walk art.
        var placement = GetPlacement(building.Id);
        if (placement is null) return;
        _interior = ProceduralTownInteriors.Build(building, placement);
        _interiorBuildingSprite = elevation;
        _interiorBuildingId = building.Id;
        elevation.Visible = false;
        _world.AddChild(_interior.Root);
        _inside = true;
        HeroPlanPosition = _interior.DoorInside;
        _cameraCenter = _hero.Position;
        UpdateDoorPrompt();
    }

    private TownElevation? GetPlacement(string buildingId)
    {
        return _placements.TryGetValue(buildingId, out var placement) ? placement : null;
    }

    private void LeaveBuilding()
    {
        if (_interior is null) return;
        HeroPlanPosition = _interior.DoorOutside;
        _world.RemoveChild(_interior.Root);
        _interior.Root.QueueFree();
        if (_interiorBuildingSprite is not null) _interiorBuildingSprite.Visible = true;
        _interior = null;
        _interiorBuildingSprite = null;
        _interiorBuildingId = null;
        _inside = false;
        _nearbyDoor = null;
        _cameraCenter = _hero.Position;
        UpdateDoorPrompt();
    }

    private void ShowNotice(string text)
    {
        _notice.Text = text;
        _notice.Visible = true;
        _noticeTime = 2.8f;
    }

    private Label TextLabel(string en, string zh, int size)
    {
        var label = new Label { Text = _chinese ? zh : en };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color("#f3e5c9"));
        return label;
    }

    private static string UseName(ProceduralTownParcels.BuildingUse use, bool chinese) => chinese
        ? use switch
        {
            ProceduralTownParcels.BuildingUse.Hall => "市政廳", ProceduralTownParcels.BuildingUse.Inn => "旅店",
            ProceduralTownParcels.BuildingUse.Shop => "商店", ProceduralTownParcels.BuildingUse.Workshop => "工坊",
            ProceduralTownParcels.BuildingUse.Storehouse => "倉庫", ProceduralTownParcels.BuildingUse.Shrine => "神殿",
            ProceduralTownParcels.BuildingUse.Guardhouse => "守衛所", ProceduralTownParcels.BuildingUse.Home => "住宅",
            ProceduralTownParcels.BuildingUse.Farmhouse => "農舍", _ => "建築",
        }
        : use switch
        {
            ProceduralTownParcels.BuildingUse.Hall => "Town Hall", ProceduralTownParcels.BuildingUse.Inn => "Inn",
            ProceduralTownParcels.BuildingUse.Shop => "Shop", ProceduralTownParcels.BuildingUse.Workshop => "Workshop",
            ProceduralTownParcels.BuildingUse.Storehouse => "Storehouse", ProceduralTownParcels.BuildingUse.Shrine => "Shrine",
            ProceduralTownParcels.BuildingUse.Guardhouse => "Guardhouse", ProceduralTownParcels.BuildingUse.Home => "Home",
            ProceduralTownParcels.BuildingUse.Farmhouse => "Farmhouse", _ => "Building",
        };

    private static readonly Vector2I[] Cardinal = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

    private static Vector2 Center(Vector2I cell) => ((Vector2)cell + Vector2.One * .5f) * CellPixels;
}
