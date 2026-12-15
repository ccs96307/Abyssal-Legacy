using AbyssalLegacy.Art;
using AbyssalLegacy.Application;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class CreativeTownMode : Node2D
{
    private const int Cell = CreativeTownCatalog.Cell;
    private const float MoveSpeed = 178f;
    private const float FrontWallOpacity = .28f;
    private const int PlayerClearance = 7;
    private static readonly Vector2I StartCell = new(80, 56);
    private static readonly Vector2I[] Cardinal = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
    private CreativeTownLayout _layout = null!;
    private CreativeTownCatalog _catalog = null!;
    private CreativeTownHud _hud = null!;
    private CreativeTownGround _ground = null!;
    private Node2D _actors = null!;
    private Node2D _player = null!;
    private Camera2D _camera = null!;
    private RpgMakerCharacterAnimator _animator = null!;
    private readonly Dictionary<Vector2I, Sprite2D> _sprites = new();
    private readonly HashSet<Vector2I> _openDoors = new();
    private readonly Dictionary<Vector2I, HashSet<Vector2I>?> _roomByCell = new();
    private readonly HashSet<Vector2I> _fadedFront = new();
    private HashSet<Vector2I>? _viewRoom;
    private Vector2I? _lastViewCell;
    private string? _explorePrompt;
    private CreativeTownAsset? _selected;
    private Action _exit = null!;
    private bool _chinese;
    private bool _building = true;
    private bool _removing, _held, _ready, _closing;
    private bool _allowSave = true;
    private float _saveTimer = -1;
    private int _rotation;
    private Vector2I _cursor;
    private Vector2I? _lastBrush;
    private readonly HashSet<Vector2I> _erasedThisStroke = new();
    private bool _panning;
    private string? _savePath;

    internal void Initialize(bool chinese, Action exit, string? savePath)
    {
        _chinese = chinese;
        _exit = exit;
        _savePath = savePath;
        ProcessMode = ProcessModeEnum.Always;
        TextureFilter = TextureFilterEnum.Nearest;
        _catalog = new CreativeTownCatalog();
        bool loaded = CreativeTownLayout.TryLoad(CreativeTownTerrain.MapSize, out var layout, _savePath);
        _layout = layout;
        _allowSave = loaded || !Godot.FileAccess.FileExists(_savePath ?? CreativeTownLayout.DefaultSavePath);

        _ground = new CreativeTownGround(_catalog, _layout) { Name = "TownGround", ZIndex = -3 };
        AddChild(_ground);
        _actors = new Node2D { Name = "TownActors", YSortEnabled = true, TextureFilter = TextureFilterEnum.Nearest };
        AddChild(_actors);
        foreach (var fixture in _layout.Fixtures.Values) RefreshFixture(fixture.Anchor);
        AddAvatar();
        var layer = new CanvasLayer { Name = "TownUI", Layer = 15 };
        AddChild(layer);
        _hud = new CreativeTownHud { Name = "CreativeTownHud" };
        layer.AddChild(_hud);
        _hud.Build(_catalog.Items.Values.ToList(), _chinese);
        _hud.AssetPicked += SelectAsset;
        _hud.ModeToggled += ToggleMode;
        _hud.RotateRequested += RotateSelection;
        _hud.RemoveRequested += ToggleRemove;
        _hud.FillRoomRequested += FillRoom;
        _hud.ExitRequested += Exit;
        _hud.ZoomRequested += SetZoom;
        _hud.SetZoom(_camera.Zoom.X);
        _hud.SetBudget(_layout.Budget);
        InitializeResidences();
        _cursor = StartCell;
        _ready = true;
        Status(_allowSave
            ? Text("Left click builds · Right drag pans · F floors a room", "左鍵建造 · 右鍵拖動畫面 · F 鋪滿房間")
            : Text("Town save could not be read. This session cannot overwrite it.", "無法讀取城鎮存檔，本次試建會保留原檔。"));
    }

    private void AddAvatar()
    {
        var start = StartCell;
        if (Blocked(start))
        {
            for (int radius = 1; radius <= 16 && Blocked(start); radius++)
            for (int y = -radius; y <= radius && Blocked(start); y++)
            for (int x = -radius; x <= radius && Blocked(start); x++)
            {
                var candidate = StartCell + new Vector2I(x, y);
                if (!Blocked(candidate)) start = candidate;
            }
        }
        _player = new Node2D { Name = "TownAdventurer", Position = Center(start) };
        _player.AddChild(new AnimatedSprite2D { Name = "RpgMakerSprite", Scale = Vector2.One * .95f });
        _animator = new RpgMakerCharacterAnimator
        {
            Name = "TownAnimator", UseLpcWarrior = true,
            AppearanceStyleId = HeroAppearanceStyle.ReadPreference(),
        };
        _player.AddChild(_animator);
        _actors.AddChild(_player);
        _camera = new Camera2D
        {
            Name = "TownCamera", Position = _player.Position + new Vector2(0, 85),
            LimitLeft = 0, LimitTop = 0, LimitRight = _layout.Size.X * Cell, LimitBottom = _layout.Size.Y * Cell,
        };
        AddChild(_camera);
        _camera.MakeCurrent();
    }

    public override void _Process(double delta)
    {
        if (!_ready || _closing) return;
        AdvanceTown(delta);
        var movement = Input.GetVector("move_left", "move_right", "move_up", "move_down");
        if (_building) MoveCamera(movement * (float)delta * 400 / _camera.Zoom.X);
        else
        {
            Vector2 before = _player.Position;
            TryWalk(movement * (float)delta * MoveSpeed);
            _animator.SetMotion(_player.Position - before);
            UpdateRoomView();
            _camera.Position = _player.Position + new Vector2(0, 24 / _camera.Zoom.Y);
        }
        if (movement.LengthSquared() > 0 && !OverHud())
            SetCursor(CellAt(GetGlobalMousePosition()));
        if (_held && !Input.IsMouseButtonPressed(MouseButton.Left)) EndBrush();
        if (_panning && !Input.IsMouseButtonPressed(MouseButton.Right)) _panning = false;
        if (_layout.HasGrowingCrops)
        {
            var stages = _layout.AdvanceCrops(delta);
            foreach (var anchor in stages.Keys) RefreshFixture(anchor);
            if (!_building && stages.Count > 0) UpdateExplorePrompt(CellAt(_player.Position));
            if (_saveTimer < 0) _saveTimer = 3f;
        }
        if (_saveTimer >= 0)
        {
            _saveTimer -= (float)delta;
            if (_saveTimer <= 0) Save();
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!_ready || _closing) return;
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (GameBindings.Matches(input, "interact")) { Interact(); GetViewport().SetInputAsHandled(); return; }
            if (GameBindings.Matches(input, "advance_time"))
            {
                AdvanceTownClock(6d);
                _saveTimer = .3f;
                GetViewport().SetInputAsHandled();
                return;
            }
            switch (key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode)
            {
                case Key.Escape:
                    if (_activeSign is not null) CloseResidence();
                    else Exit();
                    break;
                case Key.Tab: ToggleMode(); break;
                case Key.R: RotateSelection(); break;
                case Key.X: ToggleRemove(); break;
                case Key.F: FillRoom(); break;
                default: return;
            }
        }
        else if (input is InputEventMouseButton button)
        {
            if (button.Pressed && button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                ChangeZoom(button.ButtonIndex == MouseButton.WheelUp ? .1f : -.1f);
            else if (_building && button is { ButtonIndex: MouseButton.Right, Pressed: true } && _dragSign is null)
            {
                EndBrush();
                _panning = true;
            }
            else if (_building && button.ButtonIndex == MouseButton.Left)
            {
                if (button.Pressed)
                {
                    var world = GetCanvasTransform().AffineInverse() * button.Position;
                    if (!StartResidenceDrag(world))
                    {
                        _held = true;
                        Edit(CellAt(world), true);
                    }
                }
                else EndBrush();
            }
            else return;
        }
        else if (_building && input is InputEventMouseMotion motion)
        {
            var cell = CellAt(GetCanvasTransform().AffineInverse() * motion.Position);
            SetCursor(cell);
            if (_held) Edit(cell, false);
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        if (!_ready || !_building || _layout.At(_cursor) is null) return;
        if (OverHud()) return;
        var size = !_removing && _selected is { } selected ? Extent(Placement(selected, _cursor)) : Vector2I.One;
        var rect = new Rect2((Vector2)_cursor * Cell, (Vector2)size * Cell);
        bool legal = _removing || _selected is null || (Allowed(_selected, _cursor)
            && _layout.CanAfford(CreativeTownPrices.ForAssetId(_selected.Id)));
        DrawRect(rect, new Color(legal ? "#dee6ac37" : "#ee796048"));
        DrawRect(rect, new Color(legal ? "#e0e7aa" : "#ef8b72"), false, 2);
    }

    private bool OverHud() =>
        GetViewport().GuiGetHoveredControl() is { } hovered && hovered != _hud && _hud.IsAncestorOf(hovered);

    private void SetCursor(Vector2I cell)
    {
        if (cell == _cursor) return;
        _cursor = cell;
        QueueRedraw();
    }

    private void Edit(Vector2I target, bool initial)
    {
        if (_layout.At(target) is null) return;
        SetCursor(target);

        if (_removing)
        {
            bool removed = false;
            foreach (var tile in BrushTiles(target, continuous: true))
            {
                if (_erasedThisStroke.Contains(tile) || _layout.At(tile) is not { } cell) continue;
                if (!_layout.Remove(tile)) continue;
                removed = true;
                _erasedThisStroke.Add(tile);
                if (cell.Fixture is not { } fixture) continue;
                var footprint = CreativeTownLayout.Footprint(fixture).ToArray();
                _erasedThisStroke.UnionWith(footprint);
                RefreshAround(footprint);
            }
            if (removed) Changed(Text("Removed.", "已拆除。"));
            return;
        }

        if (_selected is not { } item) return;
        bool continuous = item.Kind == CreativeTownKind.Surface || CreativeTownLayout.IsCrop(item.Id)
            || item.Id is "timber_wall" or "rail_fence" or "stone_edge";
        if (!initial && !continuous) return;

        var cost = CreativeTownPrices.ForAssetId(item.Id);
        bool changed = false;
        bool insufficient = false;
        bool alreadyPainted = false;
        foreach (var tile in BrushTiles(target, continuous))
        {
            if (item.Kind == CreativeTownKind.Surface && _layout.At(tile)?.Surface == item.Id)
            {
                alreadyPainted = true;
                continue;
            }
            if (!Allowed(item, tile)) continue;
            if (!_layout.CanAfford(cost))
            {
                insufficient = true;
                break;
            }
            if (item.Kind == CreativeTownKind.Surface)
            {
                if (!_layout.SetSurface(tile, item.Id)) continue;
                _layout.TrySpend(cost);
            }
            else
            {
                var placement = Placement(item, tile);
                if (!_layout.TryPlace(placement)) continue;
                _layout.TrySpend(cost);
                RefreshAround(CreativeTownLayout.Footprint(placement));
            }
            changed = true;
        }

        string noResources = Text("Not enough building resources.", "建造資源不足。");
        if (changed)
            Changed(insufficient ? noResources : item.Id == "house_sign"
                ? Text("House sign placed · Drag from it into a house", "已放置門牌 · 從門牌拉線到房屋內")
                : Text($"Placed {item.NameEn}.", $"已放置{item.NameZh}。"));
        else if (insufficient) Status(noResources);
        else if (initial && !alreadyPainted)
        {
            string reason = Text("This tile is blocked.", "此處有水、角色或其他物件。");
            if (CreativeTownLayout.IsCrop(item.Id))
                reason = Text("Plant on clear tilled soil or damp earth.", "請種在空的耕地或濕土。");
            else if (item.RequiresFloor)
                reason = Text("Furniture needs clear flooring across its entire footprint.", "家具占用的每格都要有地板，並清空其他物件。");
            Status(reason);
        }
    }

    private IEnumerable<Vector2I> BrushTiles(Vector2I target, bool continuous)
    {
        var position = continuous ? _lastBrush ?? target : target;
        _lastBrush = target;
        while (true)
        {
            yield return position;
            if (position == target) yield break;
            var difference = target - position;
            position += Mathf.Abs(difference.X) >= Mathf.Abs(difference.Y)
                ? new Vector2I(Math.Sign(difference.X), 0) : new Vector2I(0, Math.Sign(difference.Y));
        }
    }

    private bool Allowed(CreativeTownAsset item, Vector2I at)
    {
        if (_layout.At(at) is not { } cell) return false;
        if (item.Kind == CreativeTownKind.Surface)
        {
            if (CreativeTownLayout.IsCrop(cell.Fixture?.Id)) return CreativeTownLayout.IsCropSoil(item.Id);
            if (item.Id == "water") return cell.Fixture is null && CellAt(_player.Position) != at;
            return cell.Fixture is not { } fixture || !_catalog.Items.TryGetValue(fixture.Id, out var occupant)
                || !occupant.RequiresFloor || CreativeTownLayout.IsCompletedFloor(item.Id);
        }
        var placement = Placement(item, at);
        if (!_layout.CanPlace(placement)) return false;
        foreach (var point in CreativeTownLayout.Footprint(placement))
        {
            if (_ground.IsWater(point) || (CellAt(_player.Position) == point && item.Id != "rug")) return false;
            if (item.RequiresFloor && !CreativeTownLayout.IsCompletedFloor(_layout.At(point)?.Surface)) return false;
        }
        return true;
    }

    private void FillRoom()
    {
        if (!_building || _layout.FindRoom(_cursor) is not { } room)
        {
            Status(Text("Point inside a room enclosed by timber walls and gates.", "請把滑鼠移到由木牆與木門封閉的房間內。"));
            return;
        }
        if (room.Cells.Any(_ground.IsWater))
        {
            Status(Text("This room contains water. Paint dry ground first.", "房間裡有水。請先用地表素材覆蓋水格。"));
            return;
        }
        if (room.Unfloored.Any(tile => CreativeTownLayout.IsCrop(_layout.At(tile)?.Fixture?.Id)))
        {
            Status(Text("Remove or harvest the crops before flooring this room.", "請先採收或移除作物，再鋪滿房間。"));
            return;
        }
        if (room.Unfloored.Count == 0)
        {
            Status(Text("This room is fully floored.", "這個房間已完整鋪地。"));
            return;
        }
        string floor = CreativeTownLayout.IsCompletedFloor(_selected?.Id) ? _selected!.Id : "oak_boards_east_west";
        var unitCost = CreativeTownPrices.ForAssetId(floor);
        int count = room.Unfloored.Count;
        var cost = new CreativeTownBuildCost(unitCost.Wood * count, unitCost.Stone * count, unitCost.Gold * count);
        if (!_layout.CanAfford(cost))
        {
            Status(Text("Not enough resources to floor the whole room.", "資源不足，無法一次鋪滿房間。"));
            return;
        }
        if (_layout.TryPaint(room.Unfloored, floor))
        {
            _layout.TrySpend(cost);
            Changed(Text($"Room complete · {room.Cells.Count} floor cells", $"房間已鋪滿 · 共 {room.Cells.Count} 格地板"));
        }
    }

    private void SelectAsset(string id)
    {
        if (!_catalog.Items.TryGetValue(id, out _selected)) return;
        _rotation = 0;
        _building = true;
        UpdateRoomView();
        _removing = false;
        EndBrush();
        Status(Text("Left click to place · F fills an enclosed room", "左鍵放置 · F 鋪滿封閉房間"));
        QueueRedraw();
    }

    private void ToggleMode()
    {
        _building = !_building;
        _panning = false;
        _removing = false;
        EndBrush();
        if (_building) Status(Text("Build · Right drag or WASD pans", "建造 · 右鍵拖曳或 WASD 移動畫面"));
        UpdateRoomView();
        QueueRedraw();
    }

    private void UpdateRoomView()
    {
        if (_building)
        {
            _lastViewCell = null;
            _explorePrompt = null;
            SetRoomView(null);
            return;
        }

        var cell = CellAt(_player.Position);
        if (_lastViewCell == cell) return;
        _lastViewCell = cell;
        UpdateExplorePrompt(cell);

        // Keep the previous view while crossing an open threshold.
        if (_layout.At(cell)?.Fixture is { Id: "wood_gate" } gate && _openDoors.Contains(gate.Anchor)) return;
        if (!_roomByCell.TryGetValue(cell, out var room))
        {
            var area = _layout.FindArea(cell, out bool enclosed);
            room = enclosed ? area : null;
            foreach (var tile in area) _roomByCell[tile] = room;
        }
        SetRoomView(room);
    }

    private void SetRoomView(HashSet<Vector2I>? room)
    {
        if (ReferenceEquals(room, _viewRoom)) return;
        _viewRoom = room;
        foreach (var anchor in _fadedFront) _sprites[anchor].SelfModulate = Colors.White;
        _fadedFront.Clear();
        if (room is null) return;

        foreach (var (anchor, fixture) in _layout.Fixtures)
        {
            // Use the original joined art and change only its opacity. Check
            // both cells of a wide door to keep shared partitions intact.
            bool facesCamera = fixture.Id == "timber_wall"
                || (fixture.Id == "wood_gate" && fixture.Rotation % 2 == 0);
            if (!facesCamera) continue;
            var tiles = CreativeTownLayout.Footprint(fixture);
            if (tiles.Any(tile => room.Contains(tile + Vector2I.Up))
                && !tiles.Any(tile => room.Contains(tile + Vector2I.Down)))
            {
                _sprites[anchor].SelfModulate = new Color(1f, 1f, 1f, FrontWallOpacity);
                _fadedFront.Add(anchor);
            }
        }
    }

    private void RotateSelection()
    {
        if (_selected?.Id is "wood_gate" or "rug")
        {
            _rotation = (_rotation + 1) % 4;
            Status(Text("Rotated.", "已旋轉。"));
        }
        else if (_selected?.Id is { } id && (id.EndsWith("_east_west") || id.EndsWith("_north_south")))
        {
            bool wasHorizontal = id.EndsWith("_east_west");
            string other = wasHorizontal ? id.Replace("_east_west", "_north_south") : id.Replace("_north_south", "_east_west");
            SelectAsset(other);
        }
        else Status(Text("This piece has a fixed facing.", "這個物件使用固定朝向。"));
        QueueRedraw();
    }

    private void ToggleRemove()
    {
        _building = true;
        UpdateRoomView();
        _removing = !_removing;
        EndBrush();
        Status(_removing ? Text("Hold left click and drag to remove.", "按住左鍵拖曳，連續拆除。")
            : Text("Choose a piece to build.", "選擇要放置的素材。"));
        QueueRedraw();
    }

    private CreativeTownPlacement? InteractionInReach(Vector2I cell)
    {
        foreach (var target in Cardinal.Select(offset => cell + offset).Prepend(cell))
        {
            if (_layout.At(target)?.Fixture is { } fixture
                && (fixture.Id is "wood_gate" or "house_sign" || CreativeTownLayout.IsCrop(fixture.Id))) return fixture;
        }
        return null;
    }

    private void UpdateExplorePrompt(Vector2I cell)
    {
        var nearby = InteractionInReach(cell);
        string interact = GameBindings.KeyLabel("interact");
        string movement = string.Join("/", new[] { "move_up", "move_left", "move_down", "move_right" }.Select(GameBindings.KeyLabel));
        string message = Text($"Explore · {movement} walks · {interact} interacts", $"探索 · {movement} 走路 · {interact} 互動");
        if (nearby is { Id: "wood_gate" })
            message = Text($"{interact} · Open or close the nearby door", $"{interact} · 開關附近的木門");
        else if (nearby is { Id: "house_sign" })
            message = Text($"{interact} · Inspect house sign", $"{interact} · 查看門牌與住戶");
        else if (nearby is { } crop)
        {
            var asset = _catalog.Items[crop.Id];
            message = _layout.CropStage(crop.Anchor) == 2
                ? Text($"{interact} · Harvest {asset.NameEn}", $"{interact} · 採收{asset.NameZh}")
                : Text($"{asset.NameEn} is growing", $"{asset.NameZh}正在生長");
        }
        if (_explorePrompt == message) return;
        _explorePrompt = message;
        Status(message);
    }

    private void Interact()
    {
        Vector2I here = _building ? _cursor : CellAt(_player.Position);
        if (InteractionInReach(here) is not { } gate)
        {
            _explorePrompt = null;
            Status(Text("No interaction in reach.", "附近沒有可互動的物件。"));
            return;
        }
        if (gate.Id == "house_sign")
        {
            OpenResidence(gate.Anchor);
            return;
        }
        if (CreativeTownLayout.IsCrop(gate.Id))
        {
            var asset = _catalog.Items[gate.Id];
            if (_layout.TryHarvest(gate.Anchor))
            {
                RefreshFixture(gate.Anchor);
                _explorePrompt = null;
                int total = _layout.HarvestTotals[gate.Id];
                Changed(Text($"Harvested {asset.NameEn} · {total} total", $"已採收{asset.NameZh} · 累計 {total}"));
            }
            else Status(Text("The crop is still growing.", "作物仍在生長。"));
            return;
        }

        if (_openDoors.Contains(gate.Anchor) && (InDoorway(_player.Position, gate) || _residents.IsUsingDoor(gate)))
        {
            _explorePrompt = null;
            Status(Text("Step out of the doorway first.", "請先離開門口。"));
            return;
        }
        if (!_openDoors.Add(gate.Anchor)) _openDoors.Remove(gate.Anchor);
        RefreshFixture(gate.Anchor);
    }

    private void RefreshAround(IEnumerable<Vector2I> cells)
    {
        var affected = cells.SelectMany(cell => Cardinal.Select(offset => cell + offset).Prepend(cell)).ToHashSet();
        foreach (var point in affected) RefreshFixture(point);
    }

    private void RefreshFixture(Vector2I anchor)
    {
        if (!_layout.Fixtures.TryGetValue(anchor, out var placement) || !_catalog.Items.TryGetValue(placement.Id, out var asset))
        {
            if (_sprites.Remove(anchor, out var old)) old.QueueFree();
            _openDoors.Remove(anchor);
            _bedroomLamps.Remove(anchor);
            return;
        }
        if (!_sprites.TryGetValue(anchor, out var sprite))
        {
            sprite = new Sprite2D { Centered = false, Name = $"Fixture_{anchor.X}_{anchor.Y}" };
            _sprites.Add(anchor, sprite);
            _actors.AddChild(sprite);
        }
        var texture = CreativeTownLayout.IsCrop(placement.Id)
            ? _catalog.CropTexture(placement.Id, _layout.CropStage(anchor))
            : _catalog.Texture(asset.TexturePath);
        if (placement.Id is "timber_wall" or "rail_fence" or "stone_edge")
        {
            int mask = 0;
            for (int i = 0; i < Cardinal.Length; i++)
            {
                var neighbor = _layout.At(anchor + Cardinal[i])?.Fixture;
                if (neighbor?.Id == placement.Id ||
                    (placement.Id != "stone_edge" && neighbor?.Id == "wood_gate"
                        && (neighbor.Rotation % 2 == 0) == (i % 2 != 0)))
                    mask |= 1 << i;
            }
            var regions = placement.Id switch
            {
                "timber_wall" => _catalog.Walls,
                "rail_fence" => _catalog.Fences,
                _ => _catalog.StoneEdges,
            };
            Rect2I region = regions[mask];
            texture = new AtlasTexture { Atlas = texture, Region = region, FilterClip = true };
        }
        else if (placement.Id == "wood_gate")
        {
            string axis = placement.Rotation % 2 == 0 ? "east_west" : "north_south";
            string state = _openDoors.Contains(anchor) ? "open" : "closed";
            string width = placement.Size == Vector2I.One ? "" : "_wide";
            texture = new AtlasTexture { Atlas = texture, Region = _catalog.Gates[$"{axis}{width}_{state}"], FilterClip = true };
        }
        var size = Extent(placement);
        sprite.Texture = texture;
        sprite.Centered = placement.Id == "rug";
        sprite.RotationDegrees = sprite.Centered ? placement.Rotation * 90 : 0;
        sprite.Position = new Vector2((anchor.X + size.X * .5f) * Cell, (anchor.Y + size.Y) * Cell);
        sprite.Offset = sprite.Centered ? Vector2.Zero : new Vector2(-texture.GetWidth() / 2f, -texture.GetHeight());
        if (placement.Id == "lantern") AddBedroomLamp(anchor, sprite);
        if (_catalog.OutdoorEffectPoints.TryGetValue(placement.Id, out var feature) && !sprite.HasNode("OutdoorMotion"))
            sprite.AddChild(new CreativeTownOutdoorMotion(placement.Id == "fountain")
            {
                Name = "OutdoorMotion", Position = sprite.Offset + feature,
            });
        if (sprite.Centered)
        {
            sprite.Position -= new Vector2(0, size.Y * Cell / 2f);
            sprite.ZIndex = -1;
        }
    }

    private void TryWalk(Vector2 step)
    {
        Vector2 next = _player.Position + new Vector2(step.X, 0);
        if (CanStand(next) && !_residents.BlocksPlayer(next, PlayerClearance)) _player.Position = next;
        next = _player.Position + new Vector2(0, step.Y);
        if (CanStand(next) && !_residents.BlocksPlayer(next, PlayerClearance)) _player.Position = next;
    }

    private bool CanStand(Vector2 point)
    {
        const int clearance = PlayerClearance;
        return !Blocked(CellAt(point + new Vector2(-clearance, -clearance)))
            && !Blocked(CellAt(point + new Vector2(clearance, -clearance)))
            && !Blocked(CellAt(point + new Vector2(-clearance, clearance)))
            && !Blocked(CellAt(point + new Vector2(clearance, clearance)));
    }

    private bool Blocked(Vector2I cell)
    {
        if (_layout.At(cell) is not { } at || _ground.IsWater(cell)) return true;
        return at.Fixture is { } fixture && fixture.Id != "rug" && !CreativeTownLayout.IsCrop(fixture.Id)
            && (fixture.Id != "wood_gate" || !_openDoors.Contains(fixture.Anchor));
    }

    private void MoveCamera(Vector2 move)
    {
        var bounds = GetViewportRect().Size / _camera.Zoom / 2;
        var world = (Vector2)_layout.Size * Cell;
        _camera.Position = (_camera.Position + move).Clamp(bounds, world - bounds);
    }

    private void ChangeZoom(float change) => SetZoom(_camera.Zoom.X + change);

    private void SetZoom(float zoom)
    {
        _camera.Zoom = Vector2.One * Mathf.Clamp(zoom, .55f, 1.6f);
        _hud.SetZoom(_camera.Zoom.X);
    }

    private void Changed(string message)
    {
        _roomByCell.Clear();
        _hud.SetBudget(_layout.Budget);
        _residents.MarkLayoutChanged();
        RefreshResidencePanel();
        _saveTimer = .3f;
        _ground.QueueRedraw();
        QueueRedraw();
        Status(message);
    }

    private void Save()
    {
        _saveTimer = -1;
        if (_allowSave && !_layout.Save(_savePath))
            Status(Text("Could not save the town.", "城鎮存檔寫入失敗。"));
    }

    private void Exit()
    {
        if (_closing) return;
        if (_saveTimer >= 0) Save();
        _closing = true;
        Callable.From(_exit).CallDeferred();
    }

    public override void _ExitTree()
    {
        if (_ready && _allowSave && _saveTimer >= 0) _layout.Save(_savePath);
    }

    private void EndBrush()
    {
        _held = false;
        _lastBrush = null;
        _erasedThisStroke.Clear();
    }
    private void Status(string message) =>
        _hud.UpdateStatus(message, _selected is { } asset ? Text(asset.NameEn, asset.NameZh) : "", _building, _removing);
    private string Text(string en, string zh) => _chinese ? zh : en;
    private CreativeTownPlacement Placement(CreativeTownAsset asset, Vector2I at) => new(asset.Id, at, asset.Size, _rotation);
    private static Vector2I Extent(CreativeTownPlacement p) => p.Rotation % 2 == 0 ? p.Size : new(p.Size.Y, p.Size.X);
    private static Vector2I CellAt(Vector2 point) => new(Mathf.FloorToInt(point.X / Cell), Mathf.FloorToInt(point.Y / Cell));
    private static Vector2 Center(Vector2I point) => (Vector2)point * Cell + Vector2.One * (Cell / 2f);
}
