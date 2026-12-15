using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private PanelContainer _potionBelt = null!;
    private HFlowContainer _statusIcons = null!;
    private string _statusIconState = "";
    private Button _potionSlot = null!;
    private Texture2D? _beltPotionArt;
    private int _visiblePotionStock = -1;
    private bool _beltChinese;
    private string _beltKeyLabel = "";
    private readonly Dictionary<string, ulong> _pickupRetryAfter = new(System.StringComparer.Ordinal);
    private Tween? _playerHurtTween;
    private AnimatedSprite2D? _impactBody;
    private Vector2 _restBodyScale;
    private Vector2 _restBodyPosition;
    private const float WispManaDrain = 12f;

    private static bool IsTouchLoot(string kind) =>
        kind is "coins" or "supply" or "relic" or "potion" or "cache" or "fungus";

    private static bool IsLooseLoot(string kind) =>
        IsTouchLoot(kind) || kind is "gear" or "dropped_item";

    private readonly Dictionary<WorldMarker, Vector2> _goldPullOrigins = new();

    // Check the complete route and its two edges so coins cannot cross walls or solid props.
    private bool LootRouteClear(Vector2 from, Vector2 to)
    {
        if (_player is null) return false;
        var direction = from.DirectionTo(to);
        var side = direction.Orthogonal() * (3f * ActorUnit);
        foreach (var offset in new[] { Vector2.Zero, side, -side })
        {
            if ((to - from).LengthSquared() < .01f) return true;
            using var ray = PhysicsRayQueryParameters2D.Create(from + offset, to + offset, 1);
            if (_player is CollisionObject2D body)
                ray.Exclude = new Godot.Collections.Array<Rid> { body.GetRid() };
            if (_player.GetWorld2D().DirectSpaceState.IntersectRay(ray).Count != 0) return false;
        }
        return true;
    }

    public bool TryPickupGroundGearAtWorldPosition(Vector2 worldPoint)
    {
        if (!_started || GetTree().Paused || _player is null) return false;
        var target = _worldMarkers
            .Where(m => !m.IsUsed && !m.IsQueuedForDeletion() && (m.Kind is "gear" or "dropped_item")
                && IsWorldLootPointNearMarker(m, worldPoint)
                && m.GlobalPosition.DistanceTo(_player.GlobalPosition) <= 55f * ActorUnit
                && LootRouteClear(m.GlobalPosition, _player.GlobalPosition))
            .MinBy(m => m.GlobalPosition.DistanceSquaredTo(worldPoint));
        if (target is null) return false;
        _combat?.SuppressAttackUntilRelease();
        InteractMarker(target);
        return true;
    }

    private void PresentGroundGear(WorldMarker marker)
    {
        string identity = marker.Kind == "dropped_item" ? marker.Detail : marker.MarkerId;
        bool rolled = _rolledWeapons.ContainsKey(identity) || _rolledGear.ContainsKey(identity);
        string item = rolled ? identity : marker.Kind == "dropped_item" ? marker.Detail : marker.DisplayName;
        string? slot = EquipmentSlotFor(item);
        if (slot is null) return;
        marker.SetIconPath(InventoryArt.Icon(BaseItemName(item))?.ResourcePath ?? InventoryArt.Slot(slot).ResourcePath);
        string detail = marker.Detail;
        marker.SetLocalizedText(_ => (ItemLabel(item), detail));
        marker.SetLanguage(_traditionalChinese);
        marker.SetLootColors(RarityColorForItem(item), ItemAccentColor(item));
        marker.ShowGroundGearTag();
    }

    private void NormalizeDuplicateWeapons(WorldCharacter hero)
    {
        var seen = new HashSet<string>(hero.Equipment.Values, System.StringComparer.Ordinal);
        for (int i = 0; i < hero.Inventory.Count; i++)
        {
            string item = hero.Inventory[i];
            if (EquipmentSlotFor(item) != "weapon" || seen.Add(item)) continue;
            string instance = CreateGearInstance(BaseItemName(item), $"{hero.Id}-copy-{i}", _floor);
            if (_rolledWeapons.TryGetValue(item, out var original)) _rolledWeapons[instance] = original;
            hero.Inventory[i] = instance;
            seen.Add(instance);
        }
    }

    private void CollectTouchedLoot()
    {
        foreach (var marker in _goldPullOrigins.Keys.Where(m => !GodotObject.IsInstanceValid(m) || m.IsQueuedForDeletion()).ToArray())
            _goldPullOrigins.Remove(marker);
        if (_touchLoot.Count == 0 || _player is null || _activeCharacter is not { Alive: true }) return;
        var feet = _player.GlobalPosition;
        float reach = 18f * ActorUnit;
        List<WorldMarker>? drops = null;
        foreach (var marker in _touchLoot)
        {
            if (marker.IsUsed || marker.IsQueuedForDeletion()) continue;
            if (marker.Kind == "coins")
            {
                float radius = 58f * ActorUnit;
                if (marker.GlobalPosition.DistanceTo(feet) > radius || !LootRouteClear(marker.GlobalPosition, feet))
                {
                    if (_goldPullOrigins.Remove(marker, out var origin)) marker.GlobalPosition = origin;
                    continue;
                }
                if (!_goldPullOrigins.ContainsKey(marker)) _goldPullOrigins[marker] = marker.GlobalPosition;
                marker.GlobalPosition = marker.GlobalPosition.MoveToward(feet, 220f * ActorUnit * (float)GetProcessDeltaTime());
                if (marker.GlobalPosition.DistanceTo(feet) > 4f * ActorUnit) continue;
                _goldPullOrigins.Remove(marker);
            }
            else if (marker.GlobalPosition.DistanceSquaredTo(feet) > reach * reach
                || !LootRouteClear(marker.GlobalPosition, feet)) continue;
            (drops ??= []).Add(marker);
        }
        if (drops is null) return;
        ulong now = Time.GetTicksMsec();
        bool claimed = false;
        foreach (var drop in drops)
        {
            if (_pickupRetryAfter.TryGetValue(drop.MarkerId, out ulong retryAfter) && now < retryAfter) continue;
            InteractMarker(drop, deferSave: true);
            if (!drop.IsUsed) _pickupRetryAfter[drop.MarkerId] = now + 850;
            else
            {
                claimed = true;
                _pickupRetryAfter.Remove(drop.MarkerId);
            }
        }
        if (claimed) RequestSnapshot();
    }

    private void AnimateLootPickup(WorldMarker marker)
    {
        // Gold already travels visibly to the player before its payout.
        if (marker.Kind == "coins") return;
        if (_player is not { } hero || _worldRoot is not { } world) return;
        Sprite2D? icon = marker.GetChildren().OfType<Sprite2D>().FirstOrDefault();
        Texture2D? texture = icon?.Texture ?? ItemIcon(marker.DisplayName);
        if (texture is null) return;
        float size = ActorUnit * 25 / Mathf.Max(texture.GetWidth(), texture.GetHeight());
        Vector2 from = icon?.GlobalPosition ?? marker.GlobalPosition;
        var magnet = new Sprite2D
        {
            Name = "ItemPickupFlight", Texture = texture,
            Scale = Vector2.One * size, ZIndex = 27, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        world.AddChild(magnet);
        magnet.GlobalPosition = from;
        var tween = magnet.CreateTween();
        tween.TweenMethod(Callable.From<float>(t =>
        {
            Vector2 goal = hero.GlobalPosition + new Vector2(0, -24 * ActorUnit);
            magnet.GlobalPosition = from.Lerp(goal, t) + new Vector2(0, -Mathf.Sin(t * Mathf.Pi) * 15 * ActorUnit);
            magnet.Rotation = .38f * Mathf.Sin(t * Mathf.Pi);
            magnet.Scale = Vector2.One * size * Mathf.Lerp(1, .45f, t);
            magnet.Modulate = new Color(Colors.White, 1 - Mathf.SmoothStep(.68f, 1, t));
        }), 0f, 1f, .24).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        tween.TweenCallback(Callable.From(magnet.QueueFree));
    }

    private void BuildPotionBelt()
    {
        _potionBelt = Panel("PotionBelt", new Vector2(-112, -55), new Vector2(96, 40),
            new Color("#141613f0"), new Color("#9d8253"));
        _potionBelt.AnchorLeft = _potionBelt.AnchorRight = 1;
        _potionBelt.AnchorTop = _potionBelt.AnchorBottom = 1;
        var margin = new MarginContainer();
        foreach (string side in new[] { "top", "bottom", "left", "right" })
            margin.AddThemeConstantOverride("margin_" + side, 4);
        var row = new HBoxContainer();
        margin.AddChild(row);
        _potionBelt.AddChild(margin);
        _beltPotionArt = InventoryArt.PackIcon("Healing Draught");
        _potionSlot = new Button
        {
            Name = "PotionSlotQ", CustomMinimumSize = new Vector2(78, 34),
            Text = Binding("use_potion"), FocusMode = Control.FocusModeEnum.None,
            IconAlignment = HorizontalAlignment.Left, ExpandIcon = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        StyleButton(_potionSlot, new Color("#362c22"));
        _potionSlot.AddThemeFontSizeOverride("font_size", 11);
        _potionSlot.AddThemeStyleboxOverride("disabled", PixelUi.Frame(new Color("#151a1e"), new Color("#54472e"), 4));
        _potionSlot.AddThemeColorOverride("font_disabled_color", new Color("#9a896a"));
        _potionSlot.Pressed += () => UsePotionSlot(0);
        row.AddChild(_potionSlot);
        _potionBelt.Visible = false;
        _root.AddChild(_potionBelt);
        _statusIcons = new HFlowContainer
        {
            Name = "ActiveAffixes", AnchorLeft = 1, AnchorRight = 1, OffsetLeft = -201, OffsetRight = -17,
            OffsetTop = 210, OffsetBottom = 238, Alignment = FlowContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false,
        };
        _root.AddChild(_statusIcons);
    }

    private void RefreshPotionBelt()
    {
        if (_potionBelt is null) return;
        int stock = CountItem("Healing Draught");
        string key = Binding("use_potion");
        if (stock == _visiblePotionStock && _beltChinese == _traditionalChinese && _beltKeyLabel == key) return;
        _visiblePotionStock = stock;
        _beltChinese = _traditionalChinese;
        _beltKeyLabel = key;
        bool filled = stock > 0;
        _potionSlot.Icon = filled ? _beltPotionArt : null;
        _potionSlot.Disabled = !filled;
        _potionSlot.Text = filled ? $"{key}  ×{stock}" : $"{key}  —";
        _potionSlot.TooltipText = Bilingual($"[{key}] Drink one Healing Draught · {stock} in pack",
            $"[{key}] 喝下一瓶治療藥劑 · 背包共 {stock} 瓶");
    }

    private void RefreshStatusIcons()
    {
        if (_statusIcons is null) return;
        string[] ids = EquippedAffixIds().Distinct().ToArray();
        bool petrified = !_deathHandled && _combat?.IsPetrified == true;
        string state = $"{_traditionalChinese}:{petrified}:{string.Join(",", ids)}";
        _statusIcons.Visible = _started && (petrified || ids.Length > 0);
        if (state == _statusIconState) return;
        _statusIconState = state;
        if (_playerCreatureAnimator?.Sprite.Material is ShaderMaterial palette)
            palette.SetShaderParameter("petrification", petrified ? .84f : 0f);
        RemoveUiChildren(_statusIcons);
        if (petrified)
            AddStatusIcon("petrified", "Status_", Bilingual("Petrifying gaze · Movement slowed", "石化凝視・移動速度下降"));
        foreach (var id in ids)
            AddStatusIcon(id, "Affix_", AffixTitleForHud(id));
    }

    private void AddStatusIcon(string id, string prefix, string tooltip)
    {
        if (IconArt.Lookup(id) is not { } icon) return;
        _statusIcons.AddChild(new TextureRect
        {
            Name = prefix + id, Texture = icon, TooltipText = tooltip,
            CustomMinimumSize = new Vector2(25, 25), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Pass,
        });
    }

    private void UsePotionSlot(int slot)
    {
        // The legacy number keys remain aliases, while the HUD presents one shared stock slot.
        if (slot < 0 || slot > 3 || GetTree().Paused || CountItem("Healing Draught") <= 0) return;
        _combat?.SuppressAttackUntilRelease();
        UsePotion();
    }

    private void ShowPlayerImpact(float amount, Node? source)
    {
        if (_player is null || amount <= 0) return;
        string? asset = source?.GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator")?.AssetId;
        _audio.Sound(asset == "giant_rat" ? "RatBite" : "HitPlayer");
        if (_player.GetNodeOrNull<AnimatedSprite2D>("RpgMakerSprite") is { } body)
        {
            _playerHurtTween?.Kill();
            if (_impactBody != body)
            {
                _impactBody = body;
                _restBodyScale = body.Scale;
                _restBodyPosition = body.Position;
            }
            Vector2 away = source is Node2D attacker ? (_player.GlobalPosition - attacker.GlobalPosition).Normalized() : Vector2.Left;
            body.SelfModulate = new Color("#ff856c");
            float side = away.X < 0 ? -1 : 1;
            if (_combat?.IsAttacking != true)
            {
                body.Rotation = side * .14f;
                body.Scale = _restBodyScale * new Vector2(1.06f, .84f);
                body.Position = _restBodyPosition + new Vector2(side * 5f, 5f) * ActorUnit;
            }
            _playerHurtTween = body.CreateTween().SetParallel(true);
            _playerHurtTween.TweenProperty(body, "self_modulate", Colors.White, .28);
            _playerHurtTween.TweenProperty(body, "rotation", 0f, .23).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _playerHurtTween.TweenProperty(body, "scale", _restBodyScale, .23).SetEase(Tween.EaseType.Out);
            _playerHurtTween.TweenProperty(body, "position", _restBodyPosition, .23).SetEase(Tween.EaseType.Out);
        }
        ShowPlayerLoss(_player, $"−{amount:0.#}", new Color("#ffb1a0"), new Color("#421d21"), new Vector2(-40, -86));
    }

    private void DrainWispMana(PlayerCombatController target)
    {
        if (target != _combat || _activeCharacter is not { Alive: true } hero) return;
        float drained = Mathf.Min(hero.Mana, WispManaDrain);
        if (drained <= 0) return;
        hero.Mana -= drained;
        ShowPlayerLoss(target, Bilingual($"−{drained:0.#} MP", $"−{drained:0.#} 法力"),
            new Color("#a2edfa"), new Color("#14303d"), new Vector2(14, -84));
        RequestSnapshot();
    }

    private void ShowPlayerLoss(Node2D target, string text, Color color, Color outline, Vector2 offset)
    {
        var label = Txt(text, 13, color, true);
        label.AddThemeConstantOverride("outline_size", 4);
        label.AddThemeColorOverride("font_outline_color", outline);
        label.Size = new Vector2(80, 20);
        label.Position = offset * ActorUnit;
        label.Scale = Vector2.One * ActorUnit;
        label.ZIndex = 50;
        target.AddChild(label);
        var tween = label.CreateTween();
        tween.TweenProperty(label, "position:y", (offset.Y - 24f) * ActorUnit, .48);
        tween.Parallel().TweenProperty(label, "modulate:a", 0f, .48).SetDelay(.18);
        tween.TweenCallback(Callable.From(label.QueueFree));
    }

    private void ShowChestRewards(Vector2 origin, IReadOnlyList<string> contents)
    {
        if (_player is null || _worldRoot is null) return;
        _audio.Sound("ChestOpen");
        for (int i = 0; i < contents.Count; i++)
        {
            if (ItemIcon(contents[i]) is not { } texture) continue;
            Vector2 start = origin - Vector2.Down * 22;
            var prize = new Sprite2D
            {
                Name = "ChestReward", Position = start, Texture = texture, ZIndex = 25,
                Scale = Vector2.One * (25f * ActorUnit / Mathf.Max(texture.GetWidth(), texture.GetHeight())),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            };
            _worldRoot.AddChild(prize);
            var tween = prize.CreateTween();
            tween.TweenProperty(prize, "position", start + new Vector2((i - (contents.Count - 1) * .5f) * 30, -38), .21)
                .SetDelay(i * .065).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(prize, "position", _player.GlobalPosition - Vector2.Down * (28 * ActorUnit), .35).SetTrans(Tween.TransitionType.Quad);
            tween.Parallel().TweenProperty(prize, "modulate:a", 0f, .32).SetDelay(.06);
            tween.TweenCallback(Callable.From(prize.QueueFree));
        }
    }
}
