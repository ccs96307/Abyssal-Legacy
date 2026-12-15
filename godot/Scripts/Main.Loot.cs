using Godot;
using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AbyssalLegacy;

public partial class Main
{
    private const string CoinArt = "res://Assets/Art/Icons/DungeonCoins.png";
    private const double SupplyDropChance = .32;
    private static double WeaponDropChance(int floor) => .19 + floor * .025;
    private readonly Dictionary<string, WeaponRoll> _rolledWeapons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GearRoll> _rolledGear = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _gearBaseNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Color> _eliteColors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _eliteModifiers = new(StringComparer.Ordinal);
    private WeaponBonuses _equippedWeaponBonuses = new(FlatDamage: 0);
    private GearBonuses _equippedGearBonuses = new();
    private PanelContainer _weaponCard = null!;
    private VBoxContainer _weaponCardLines = null!;
    private Label _weaponCardHeading = null!;
    private WorldMarker? _groundGearUnderPointer;

    private static uint StableHash(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text) hash = unchecked((hash ^ c) * 16777619);
        return hash;
    }

    /// <summary>Creates a persistent, nonstacking rolled identity for a distinct physical item.</summary>
    public string CreateGearInstance(string baseName, string stableId, int floor)
    {
        string id = $"gear-{stableId}";
        for (int suffix = 2; _rolledWeapons.ContainsKey(id) || _rolledGear.ContainsKey(id); suffix++) id = $"gear-{stableId}-{suffix}";
        _gearBaseNames[id] = baseName;
        uint hash = 2166136261;
        foreach (char c in id) hash = unchecked((hash ^ c) * 16777619);
        var rng = new Random(unchecked((int)(hash ^ (uint)WorldSeed)));
        string? slot = EquipmentSlotFor(baseName);
        if (slot == "weapon") _rolledWeapons[id] = new WeaponRoll(baseName, Array.Empty<string>());
        else if (slot is not null) _rolledGear[id] = GearAffixes.Roll(rng, baseName, slot, floor);
        return id;
    }

    public string GearItemKey(string baseName, string stableId) => CreateGearInstance(baseName, stableId, _floor);

    public IEnumerable<string> EquippedAffixIds()
    {
        if (_activeCharacter is null) yield break;
        foreach (string item in _activeCharacter.Equipment.Values)
        {
            if (_rolledWeapons.TryGetValue(item, out var weapon)) foreach (string id in weapon.Affixes) yield return id;
            if (_rolledGear.TryGetValue(item, out var gear)) foreach (string id in gear.Affixes) yield return id;
        }
    }

    public string AffixTitleForHud(string id) => WeaponAffixes.AffixIds.Contains(id, StringComparer.Ordinal)
        ? WeaponAffixes.Name(id, _traditionalChinese) : GearAffixes.Name(id, _traditionalChinese);

    private int ItemRarityRank(string item)
    {
        int count = _rolledWeapons.TryGetValue(item, out var weapon) ? weapon.Affixes.Length
            : _rolledGear.TryGetValue(item, out var gear) ? gear.Affixes.Length : 0;
        return count >= 3 ? 2 : count > 0 ? 1 : 0;
    }

    public Color RarityColorForItem(string item) => ItemRarityRank(item) switch
    {
        2 => new Color("#e6c34f"),
        1 => new Color("#70a9ff"),
        _ => new Color("#d7d6cf"),
    };

    public string ItemRarityLabel(string item) => ItemRarityRank(item) switch
    {
        2 => Bilingual("LEGENDARY", "傳奇"),
        1 => Bilingual("RARE", "稀有"),
        _ => Bilingual("COMMON", "普通"),
    };

    public Color ItemAccentColor(string item)
    {
        string id = _rolledWeapons.TryGetValue(item, out var weapon) ? weapon.Affixes.FirstOrDefault() ?? ""
            : _rolledGear.TryGetValue(item, out var gear) ? gear.Affixes.FirstOrDefault() ?? "" : "";
        return id switch
        {
            "keen" or "sapphire" or "of_focus" => new Color("#6eb8f0"),
            "heavy" or "balanced" or "garnet" or "reflecting" => new Color("#e5a65f"),
            "vital" or "stout" or "of_vigor" or "of_endurance" => new Color("#83cd8c"),
            "surefoot" or "nimble" or "of_precision" => new Color("#c9d477"),
            "ember" or "blood_price" or "frenzied" => new Color("#ed7652"),
            "tempered" or "warded" or "of_guarding" or "bastion" or "bulwark" or "of_deflection" => new Color("#8fabc9"),
            "quickened" or "draining" or "steadfast" => new Color("#4fb8ad"),
            "leeching" or "of_warding" or "hollowing" => new Color("#b78bd8"),
            "lead_weight" => new Color("#b0a1a2"),
            _ => Colors.White,
        };
    }

    private static GearBonuses BaseGearBonuses(string item) => HeroOutfits.Find(item)?.Bonuses ?? (item switch
    {
        "Aegis Buckler" => new(DamageReduction: .06f),
        "Ember Band" => new(MaxMana: 4),
        _ => new GearBonuses(),
    });

    /// <summary>Stable elite selection and combat modifiers keyed to the persistent enemy identity.</summary>
    public void ApplyEliteRoll(EnemyCombatant enemy, string stableId, int floor)
        => ApplyEliteRoll(enemy, stableId, floor, stableId);

    private void ApplyEliteRoll(EnemyCombatant enemy, string stableId, int floor, string identity)
    {
        uint hash = StableHash(identity) ^ unchecked((uint)WorldSeed * 0x9e3779b9u) ^ unchecked((uint)floor * 0x85ebca6bu);
        var rng = new Random(unchecked((int)hash));
        if (rng.NextDouble() >= .20) return;
        string modifier = new[] { "frenzied", "armored", "vampiric", "arcane" }[rng.Next(4)];
        ApplyEliteModifier(enemy, stableId, floor, modifier, identity);
    }

    private void ApplyEliteModifier(EnemyCombatant enemy, string stableId, int floor, string modifier,
        string? identity = null, string? archeryPattern = null)
    {
        _eliteModifiers[stableId] = modifier;
        Color color = EliteColor(modifier);
        _eliteColors[stableId] = color;
        switch (modifier)
        {
            case "frenzied": enemy.MoveSpeed *= 1.32f; enemy.AttackDamage *= 1.28f; enemy.TelegraphDuration = Math.Max(.24f, enemy.TelegraphDuration * .84f); break;
            case "armored":
                enemy.CanBeKnockedBack = false;
                if (enemy.GetNodeOrNull<HealthComponent>("Health") is { } armored) { armored.MaxHealth *= 1.65f; armored.CurrentHealth = armored.MaxHealth; armored.DamageReduction = Math.Min(.35f, armored.DamageReduction + .1f); }
                break;
            case "vampiric":
                enemy.AttackDamage *= 1.14f;
                enemy.AttackResolved += (hit, _, _) => { if (hit) enemy.GetNodeOrNull<HealthComponent>("Health")?.Heal(4 + floor); };
                break;
            default: enemy.AttackDamage *= 1.4f; enemy.NoticeRange *= 1.2f; enemy.ProjectileSpeed *= 1.18f; break;
        }
        if (enemy.IsSkeletonArcher)
        {
            uint roll = StableHash((identity ?? stableId) + "|elite-archery") ^ unchecked((uint)WorldSeed);
            enemy.ConfigureEliteArchery(archeryPattern ?? (roll % 3u) switch
            {
                0 => EnemyCombatant.HomingArrow,
                1 => EnemyCombatant.ExplosiveArrow,
                _ => EnemyCombatant.ArrowRain,
            });
        }
        enemy.AddChild(new EliteIndicator { Name = "EliteIndicator", Tint = color, Modifier = modifier, Chinese = _traditionalChinese });
    }

    public string EliteTitleForHud(string stableId) => _eliteModifiers.GetValueOrDefault(stableId, string.Empty) switch
    {
        "frenzied" => T("Frenzied"), "armored" => T("Armored"), "vampiric" => T("Vampiric"), "arcane" => T("Arcane"), _ => string.Empty,
    };

    private string EliteArcheryName(string pattern) => pattern switch
    {
        EnemyCombatant.HomingArrow => Bilingual("Homing Arrow", "追蹤箭"),
        EnemyCombatant.ExplosiveArrow => Bilingual("Explosive Arrow", "爆炸箭"),
        EnemyCombatant.ArrowRain => Bilingual("Arrow Rain", "箭雨"),
        _ => string.Empty,
    };

    public static Color EliteColor(string modifier) => modifier switch
    {
        "frenzied" => new Color("#e76b55"), "armored" => new Color("#72b7c9"), "vampiric" => new Color("#c56b9d"), "arcane" => new Color("#a88be0"), _ => Colors.White,
    };

    private void SpawnEncounterLoot(string enemyId, Vector2 position, bool treasureWeapon = false)
    {
        if (_floor == 0 || _dungeon is null) return;
        // Stable across processes so restoring an encounter never rerolls its rewards.
        uint hash = unchecked((uint)WorldSeed) ^ 2166136261u;
        foreach (char letter in enemyId) hash = unchecked((hash ^ letter) * 16777619u);
        var rng = new Random(unchecked((int)hash));
        int coins = treasureWeapon ? 25 + _floor * 8 : rng.Next(2, 7) + _floor * 2;
        AddEncounterDrop(new MarkerRecord($"drop-coins-{enemyId}", _floor, "coins", "Gold Coins",
            coins.ToString(System.Globalization.CultureInfo.InvariantCulture), position, CoinArt, false) { Amount = coins });

        // Supplies and weapon rolls are independent. Both can drop from the same foe.
        if (rng.NextDouble() < SupplyDropChance)
        {
            string item = rng.Next(9) switch
            {
                0 => "Healing Draught",
                1 => "Timber",
                2 => "Stone",
                3 => _floor >= 3 ? "Consecrated Ash" : "Healing Draught",
                4 => "Goblin Hood",
                5 => "Chitin Mail",
                6 => "Bone Greaves",
                7 => "Aegis Buckler",
                _ => "Ember Band",
            };
            string kind = item switch
            {
                "Healing Draught" => "potion",
                "Goblin Hood" or "Chitin Mail" or "Bone Greaves" or "Aegis Buckler" or "Ember Band" => "gear",
                _ => "supply",
            };
            string supplyId = $"drop-supply-{enemyId}";
            if (kind == "gear") _rolledGear[supplyId] = GearAffixes.Roll(rng, item, EquipmentSlotFor(item) ?? "chest", _floor);
            AddEncounterDrop(new MarkerRecord(supplyId, _floor, kind, item,
                kind == "gear" ? "An armor piece dropped by a defeated foe." : "A supply dropped by a defeated foe.",
                SafeLootPosition(position, new Vector2(-22, 12)),
                InventoryArt.Icon(item)?.ResourcePath ?? "res://Assets/Art/Icons/relic.png", false));
        }
        if (treasureWeapon || rng.NextDouble() < WeaponDropChance(_floor))
        {
            string id = $"drop-weapon-{enemyId}";
            var weapon = WeaponAffixes.Roll(rng, _floor);
            _rolledWeapons[id] = weapon;
            string iconPath = InventoryArt.Icon(weapon.BaseName)?.ResourcePath ?? "res://Assets/Art/Icons/sword.png";
            AddEncounterDrop(new MarkerRecord(id, _floor, "gear", weapon.BaseName,
                "A rolled weapon. Inspect its affixes in the backpack.", SafeLootPosition(position, new Vector2(23, -10)),
                iconPath, false));
        }
    }

    private Vector2 SafeLootPosition(Vector2 origin, Vector2 offset)
    {
        var target = origin + offset;
        if (_dungeon!.IsWalkable(DungeonWorld.WorldToCell(target))) return target;
        target = origin - offset;
        return _dungeon.IsWalkable(DungeonWorld.WorldToCell(target)) ? target : origin;
    }

    private void AddEncounterDrop(MarkerRecord drop)
    {
        _persistentMarkers.Add(drop);
        string visibleName = _rolledWeapons.ContainsKey(drop.Id) || _rolledGear.ContainsKey(drop.Id) ? ItemLabel(drop.Id) : drop.Name;
        var marker = SpawnMarker(drop.Id, drop.Kind, visibleName, drop.Detail, drop.Position, drop.IconPath);
        if (drop.Kind == "coins" && drop.Amount > 0) marker.SetGoldAmount(drop.Amount);
        marker?.SetLootColors(RarityColorForItem(drop.Id), ItemAccentColor(drop.Id));
        if (marker is not null) PresentGroundGear(marker);
    }

    private void ClearEncounterLoot(int floor)
    {
        foreach (var drop in _persistentMarkers.Where(x => x.Floor == floor && x.Id.StartsWith("drop-", StringComparison.Ordinal)).ToArray())
        {
            // A claimed weapon may now be in a pack, a slot or a grave.
            if (!_collectedItemIds.Contains(drop.Id)) { _rolledWeapons.Remove(drop.Id); _rolledGear.Remove(drop.Id); }
            _persistentMarkers.Remove(drop);
        }
    }

    private void CollectCoins(WorldMarker marker)
    {
        if (_activeCharacter is null) return;
        int amount = _persistentMarkers.Find(x => x.Id == marker.MarkerId)?.Amount ?? 0;
        if (amount <= 0) int.TryParse(marker.Detail, out amount);
        if (amount <= 0 || !_collectedItemIds.Add(marker.MarkerId)) return;
        _activeCharacter.Coins = (int)Math.Min(int.MaxValue, (long)_activeCharacter.Coins + amount);
        marker.MarkUsed();
        _audio.Sound("Coins");
        ShowMessage(_traditionalChinese ? $"撿起 {amount} 枚金幣。" : $"Picked up {amount} gold.");
    }

    private void CollectSupply(WorldMarker marker)
    {
        if (_activeCharacter is null || _collectedItemIds.Contains(marker.MarkerId)) return;
        if (!TryAddItemToBackpack(marker.DisplayName))
        {
            ShowMessage(Bilingual("Your pack is full. Make room before picking this up.", "背包已滿，請先騰出空間再撿取。"));
            return;
        }
        _collectedItemIds.Add(marker.MarkerId);
        marker.MarkUsed();
        ShowMessage(_traditionalChinese ? $"撿起{T(marker.DisplayName)}。" : $"Picked up {marker.DisplayName}.");
    }

    private void InteractFromKey()
    {
        if (_worldRoot is null || _player is null) return;
        if (InWorkshop)
        {
            var point = NearbyWorkshopPoint();
            if (NearbyDormantMimic(point?.Visual.GlobalPosition)?.TryInteractMimic(_player) == true) return;
            var loot = _worldMarkers.Where(marker => marker.Kind is "gear" or "dropped_item"
                    && !marker.IsUsed && !marker.IsQueuedForDeletion()
                    && marker.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition) <= 45f * 45f
                    && LootRouteClear(marker.GlobalPosition, _player.GlobalPosition))
                .MinBy(marker => marker.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition));
            if (loot is not null && (point is null
                || loot.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition) < point.Visual.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition)))
                InteractMarker(loot);
            else point?.Activate();
            return;
        }
        const float reach = 55f;
        var target = _worldRoot.GetChildren().OfType<WorldMarker>()
            .Where(marker => !marker.IsUsed && !marker.IsQueuedForDeletion() && marker.Kind != "grave"
                && !IsTouchLoot(marker.Kind) && IsAvailableHouseDoor(marker)
                && (marker.Kind is not ("gear" or "dropped_item") || LootRouteClear(marker.GlobalPosition, _player.GlobalPosition))
                && marker.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition) <= reach * reach)
            .MinBy(marker => marker.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition));
        if (NearbyDormantMimic(target?.GlobalPosition)?.TryInteractMimic(_player) != true && target is not null)
            InteractMarker(target);
    }

    private string BaseItemName(string item) => _rolledWeapons.TryGetValue(item, out var roll) ? roll.BaseName
        : _rolledGear.TryGetValue(item, out var gear) ? gear.BaseName : _gearBaseNames.GetValueOrDefault(item, item);

    private string ItemLabel(string item)
    {
        string baseName = T(BaseItemName(item));
        if (_rolledWeapons.TryGetValue(item, out var weapon) && weapon.Affixes.Length > 0)
            return $"{WeaponAffixes.Name(weapon.Affixes[0], _traditionalChinese)} {baseName}";
        if (_rolledGear.TryGetValue(item, out var gear) && gear.Affixes.Length > 0)
            return $"{GearAffixes.Name(gear.Affixes[0], _traditionalChinese)} {baseName}";
        return baseName;
    }

    private void BuildWeaponCard(Panel inventory)
    {
        _weaponCard = Panel("WeaponAffixes", new Vector2(-434, 144), new Vector2(420, 0),
            new Color("#241d26"), InventoryVisuals.Brass);
        _weaponCard.Theme = PixelTheme();
        _weaponCard.Visible = false;
        _weaponCard.MinimumSizeChanged += () =>
        {
            if (_weaponCard.Visible) CallDeferred(MethodName.FitWeaponCard);
        };
        inventory.Resized += () => { if (_weaponCard.Visible) CallDeferred(MethodName.FitWeaponCard); };
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{edge}", 8);
        var body = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 6);
        _weaponCardHeading = Txt(Bilingual("ITEM DETAILS", "物品詳情"), 12, InventoryVisuals.Ivory, true);
        _weaponCardHeading.Name = "GearTooltipHeading";
        _weaponCardHeading.AutowrapMode = TextServer.AutowrapMode.Off;
        body.AddChild(_weaponCardHeading);
        var rule = new HSeparator { MouseFilter = Control.MouseFilterEnum.Ignore };
        rule.AddThemeColorOverride("separator_color", new Color("#756050"));
        body.AddChild(rule);
        var scroll = new ScrollContainer
        {
            Name = "GearTooltipScroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto, MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 64),
        };
        _weaponCardLines = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_weaponCardLines);
        body.AddChild(scroll);
        margin.AddChild(body);
        _weaponCard.AddChild(margin);
        inventory.AddChild(_weaponCard);
    }

    private const float GroundComparisonGap = 54f;
    private const float MinimumGroundComparisonGap = 34f;
    private const float TwoColumnGearWidth = 336f;
    private float _groundComparisonWidth = 420f;

    private void ShowWeaponCard(string? item)
        => ShowGearComparison(item, null);

    private void ShowGearComparison(string? item, WorldMarker? groundMarker)
    {
        if (_weaponCard is null) return;
        _groundGearUnderPointer = groundMarker;
        if (item is null || (groundMarker is null && !_backpackView)
            || (_inventoryPanel is not null && GetViewport().GuiIsDragging()))
        {
            _weaponCard.Hide();
            return;
        }
        Node? parent = groundMarker is null ? _inventoryPanel : _root;
        if (parent is not null && _weaponCard.GetParent() != parent)
            _weaponCard.Reparent(parent, keepGlobalTransform: false);
        _weaponCard.ZIndex = groundMarker is null ? 0 : 2;
        if (groundMarker is not null)
        {
            float point = groundMarker.GetGlobalTransformWithCanvas().Origin.X;
            float right = GetViewportRect().Size.X - point - GroundComparisonGap - 12f;
            float left = point - GroundComparisonGap - 12f;
            _groundComparisonWidth = Math.Min(420f, right >= TwoColumnGearWidth ? right : Math.Max(right, left));
        }
        foreach (var child in _weaponCardLines.GetChildren())
        {
            _weaponCardLines.RemoveChild(child);
            child.QueueFree();
        }

        string? slot = EquipmentSlotFor(item);
        string? equipped = slot is null ? null : _activeCharacter?.Equipment.GetValueOrDefault(slot);
        bool comparing = !string.IsNullOrEmpty(equipped) && equipped != item;
        _weaponCardHeading.Text = comparing ? Bilingual("EQUIPMENT COMPARISON", "裝備比較") : Bilingual("ITEM DETAILS", "物品詳情");
        Container comparison = TooltipCardWidth() >= TwoColumnGearWidth && comparing
            ? new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore }
            : new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        comparison.AddThemeConstantOverride("separation", 8);
        _weaponCardLines.AddChild(comparison);
        AddGearTooltipColumn(comparison, item, groundMarker is not null ? Bilingual("GROUND LOOT", "地面裝備")
            : equipped == item ? Bilingual("EQUIPPED", "已裝備") : Bilingual("BACKPACK", "背包物品"));
        if (comparing)
        {
            comparison.AddChild(comparison is HBoxContainer
                ? new VSeparator { MouseFilter = Control.MouseFilterEnum.Ignore }
                : new HSeparator { MouseFilter = Control.MouseFilterEnum.Ignore });
            AddGearTooltipColumn(comparison, equipped!, Bilingual("EQUIPPED", "已裝備"));
            AddGearComparisonDeltas(_weaponCardLines, item, equipped!);
        }
        if (slot == "weapon" && equipped != item
            && WeaponAffixes.GetWeaponBase(BaseItemName(item))?.Hands == 2
            && _activeCharacter?.Equipment.TryGetValue("offhand", out var offhand) == true)
        {
            string warningText = Bilingual($"Unequip {ItemLabel(offhand)} first.", $"請先卸下副手的{ItemLabel(offhand)}。");
            _weaponCardLines.AddChild(Txt(warningText, 10, new Color("#eeb0a8")));
        }
        _weaponCard.Show();
        CallDeferred(MethodName.FitWeaponCard);
    }

    private void FitWeaponCard()
    {
        if (!_weaponCard.Visible || _inventoryPanel is null) return;
        Vector2 viewport = GetViewportRect().Size;
        float width = TooltipCardWidth();
        float maxHeight = Math.Max(88, viewport.Y - 24);
        float contentHeight = _weaponCardLines.GetCombinedMinimumSize().Y
            + (_groundGearUnderPointer is null ? 58 : 78);
        float height = Math.Min(maxHeight, Math.Max(104, contentHeight));
        _weaponCard.Size = new Vector2(width, height);
        if (_groundGearUnderPointer is { } marker && IsInstanceValid(marker))
        {
            PlaceGroundComparison(marker);
            return;
        }
        float left = Math.Clamp(_inventoryPanel.GlobalPosition.X - width - 12, 12, Math.Max(12, viewport.X - width - 12));
        float top = Math.Clamp(144, 12, Math.Max(12, viewport.Y - height - 12));
        _weaponCard.Position = new Vector2(left - _inventoryPanel.GlobalPosition.X, top - _inventoryPanel.GlobalPosition.Y);
    }

    private void PlaceGroundComparison(WorldMarker marker)
    {
        Vector2 viewport = GetViewportRect().Size;
        Vector2 point = marker.GetGlobalTransformWithCanvas().Origin;
        Vector2 size = _weaponCard.Size;
        float maxLeft = Math.Max(12f, viewport.X - size.X - 12f);
        float left = Math.Min(point.X + GroundComparisonGap, maxLeft);
        if (left < point.X + MinimumGroundComparisonGap) left = point.X - size.X - GroundComparisonGap;
        _weaponCard.Position = new Vector2(
            Math.Clamp(left, 12f, maxLeft),
            Math.Clamp(point.Y - size.Y * .58f, 12f, Math.Max(12f, viewport.Y - size.Y - 12f)));
    }

    private void UpdateGroundGearHover()
    {
        if (_player is null) return;
        Vector2 pointer = GetGlobalMousePosition();
        Vector2 feet = _player.GlobalPosition;
        float scanRange = 340 * ActorUnit;
        WorldMarker? hovered = null;
        string? item = null;
        float nearest = float.PositiveInfinity;
        foreach (var marker in _worldMarkers)
        {
            if (marker.Kind is not ("gear" or "dropped_item") || marker.IsUsed || marker.IsQueuedForDeletion()
                || marker.GlobalPosition.DistanceSquaredTo(feet) > scanRange * scanRange
                || !IsWorldLootPointNearMarker(marker, pointer)) continue;
            string key = marker.Kind == "dropped_item" ? marker.Detail
                : _rolledWeapons.ContainsKey(marker.MarkerId) || _rolledGear.ContainsKey(marker.MarkerId)
                    ? marker.MarkerId : marker.DisplayName;
            float distance = marker.GlobalPosition.DistanceSquaredTo(pointer);
            if (distance >= nearest || EquipmentSlotFor(key) is null) continue;
            (hovered, item, nearest) = (marker, key, distance);
        }
        if (hovered != _groundGearUnderPointer)
            ShowGearComparison(item, hovered);
        else if (hovered is not null && _weaponCard.Visible)
            PlaceGroundComparison(hovered);
    }

    private void AddGearTooltipColumn(Container row, string item, string heading)
    {
        float cardWidth = TooltipCardWidth();
        float width = row is VBoxContainer ? cardWidth - 20 : (cardWidth - 32) * 0.5f;
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(Math.Max(120, width), 0), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddChild(column);
        var sectionHeading = Txt(heading, 10, new Color("#d4b48e"), true);
        sectionHeading.AutowrapMode = TextServer.AutowrapMode.Off;
        column.AddChild(sectionHeading);
        var identity = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        identity.AddThemeConstantOverride("separation", 7);
        if (BackpackIcon(item) is { } icon)
            identity.AddChild(new TextureRect
            {
                Texture = icon, CustomMinimumSize = new Vector2(36, 36),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        var name = Txt(ItemLabel(item), 15, RarityColorForItem(item));
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        identity.AddChild(name);
        column.AddChild(identity);
        var rarityLine = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        rarityLine.AddThemeConstantOverride("separation", 6);
        rarityLine.AddChild(new ColorRect { Color = RarityColorForItem(item), CustomMinimumSize = new Vector2(20, 3), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore });
        rarityLine.AddChild(InventoryLabel(ItemRarityLabel(item), 10, RarityColorForItem(item)));
        column.AddChild(rarityLine);
        string? slot = EquipmentSlotFor(item);
        if (_rolledWeapons.TryGetValue(item, out var weapon))
        {
            float characterBase = WeaponAffixes.BaseDamage(weapon.BaseName) > 0
                ? WeaponAffixes.BaseDamage(weapon.BaseName) + ((_activeCharacter?.Level ?? 1) - 1) * 2
                : WeaponDamage(weapon.BaseName, _activeCharacter?.Level ?? 1);
            if (characterBase <= 0) characterBase = WeaponDamage(BaseItemName(item), _activeCharacter?.Level ?? 1);
            float baseDamage = HeroStats.AttackDamage(characterBase, _activeCharacter?.Strength ?? HeroStats.StartingAttribute);
            float modified = GearWeaponDamage(item);
            column.AddChild(Txt(_traditionalChinese ? $"武器傷害 {modified:0.#}（基礎 {baseDamage:0.#}）" : $"Weapon damage {modified:0.#} (base {baseDamage:0.#})", 12, new Color("#f0d69b"), true));
            var weaponType = WeaponAffixes.GetWeaponBase(weapon.BaseName);
            if (weaponType is { } weaponInfo)
            {
                string kind = weaponInfo.Kind switch { "dagger" => Bilingual("dagger", "短匕"), "staff" => Bilingual("staff", "法杖"), "greatsword" => Bilingual("greatsword", "巨劍"), _ => Bilingual("sword", "劍") };
                string handed = weaponInfo.Hands == 2 ? Bilingual("Two-handed", "雙手") : Bilingual("One-handed", "單手");
                column.AddChild(Txt(Bilingual($"{handed} {kind} · Pack {weaponInfo.BackpackWidth}×{weaponInfo.BackpackHeight}", $"{handed}{kind} · 背包 {weaponInfo.BackpackWidth}×{weaponInfo.BackpackHeight} 格"), 9, new Color("#b7bdad")));
            }
            for (int i = 0; i < weapon.Affixes.Length; i++)
            {
                string id = weapon.Affixes[i];
                column.AddChild(Txt($"{WeaponAffixes.Name(id, _traditionalChinese)} · {WeaponAffixes.DescribeAt(weapon, i, _traditionalChinese)}", 9,
                    WeaponAffixes.IsCurse(id) ? new Color("#e89c9e") : new Color("#c2d3b0")));
            }
        }
        else if (slot == "weapon")
        {
            int level = _activeCharacter?.Level ?? 1;
            float baseDamage = HeroStats.AttackDamage(WeaponDamage(item, level), _activeCharacter?.Strength ?? HeroStats.StartingAttribute);
            column.AddChild(Txt(_traditionalChinese ? $"武器傷害 {GearWeaponDamage(item):0.#}（基礎 {baseDamage:0.#}）" : $"Weapon damage {GearWeaponDamage(item):0.#} (base {baseDamage:0.#})", 12, new Color("#f0d69b"), true));
        }
        else if (slot is not null)
        {
            GearBonuses baseBonus = BaseGearBonuses(BaseItemName(item));
            if (baseBonus.DamageReduction != 0 || baseBonus.MaxLife != 0 || baseBonus.MaxMana != 0 || baseBonus.AttackDamage != 0)
                column.AddChild(Txt(FormatGearBonus(baseBonus), 10, new Color("#c2d3b0")));
            if (_rolledGear.TryGetValue(item, out var rolled))
                foreach (string id in rolled.Affixes) column.AddChild(Txt($"{GearAffixes.Name(id, _traditionalChinese)} · {GearAffixes.Describe(id, _traditionalChinese)}", 9, new Color("#c2d3b0")));
            float baseArmor = GearArmorValue(item, slot);
            string stat = baseArmor > 0 ? Bilingual($"Damage reduction +{baseArmor:0}%", $"傷害減免 +{baseArmor:0}%") : slot switch
            {
                "offhand" => _traditionalChinese ? "副手護盾" : "Off-hand shield",
                "accessory" => _traditionalChinese ? "戒指" : "Ring",
                _ => _traditionalChinese ? "裝備效果：佔用此裝備欄位" : "Equipment effect: occupies this slot",
            };
            column.AddChild(Txt(stat, 11, new Color("#f0d69b"), true));
        }
        else
            column.AddChild(Txt(_traditionalChinese ? "可堆疊的背包物品" : "Stackable pack item", 10, new Color("#c2d3b0")));
    }

    private float GearWeaponDamage(string item)
    {
        int level = _activeCharacter?.Level ?? 1;
        int strength = _activeCharacter?.Strength ?? HeroStats.StartingAttribute;
        WeaponRoll? roll = _rolledWeapons.GetValueOrDefault(item);
        float raw = roll is null ? WeaponDamage(BaseItemName(item), level)
            : WeaponAffixes.BaseDamage(roll.BaseName) > 0 ? WeaponAffixes.BaseDamage(roll.BaseName) + (level - 1) * 2
            : WeaponDamage(roll.BaseName, level);
        var bonus = roll is null ? new WeaponBonuses(FlatDamage: 0) : WeaponAffixes.Evaluate(roll);
        return HeroStats.AttackDamage(raw + bonus.FlatDamage, strength) * bonus.DamageMultiplier;
    }

    private WeaponBonuses GearWeaponBonuses(string item) =>
        _rolledWeapons.TryGetValue(item, out var roll) ? WeaponAffixes.Evaluate(roll) : new WeaponBonuses(FlatDamage: 0);

    private void AddGearComparisonDeltas(VBoxContainer column, string item, string equipped)
    {
        var deltas = new List<(string Text, float Value)>();
        string? slot = EquipmentSlotFor(item);
        if (slot == "weapon")
        {
            var candidate = GearWeaponBonuses(item);
            var current = GearWeaponBonuses(equipped);
            AddDelta(_traditionalChinese ? "攻擊傷害" : "Attack damage", GearWeaponDamage(item) - GearWeaponDamage(equipped), "0.#", deltas);
            AddDelta(_traditionalChinese ? "暴擊率" : "Critical chance", (candidate.CriticalChance - current.CriticalChance) * 100, "0.#", deltas, " 個百分點", " pp");
            AddDelta(_traditionalChinese ? "受到傷害減免" : "Damage reduction", ((1 - candidate.DamageTakenMultiplier) - (1 - current.DamageTakenMultiplier)) * 100, "0.#", deltas, "%", "%");
            AddDelta(_traditionalChinese ? "命中恢復生命" : "Life on hit", candidate.LifeOnHit - current.LifeOnHit, "0.#", deltas);
            AddDelta(_traditionalChinese ? "命中恢復體力" : "Stamina on hit", candidate.StaminaOnHit - current.StaminaOnHit, "0.#", deltas);
            AddDelta(_traditionalChinese ? "命中恢復法力" : "Mana on hit", candidate.ManaOnHit - current.ManaOnHit, "0.#", deltas);
            AddDelta(_traditionalChinese ? "火焰脈衝傷害" : "Ember Pulse damage", candidate.EmberDamage - current.EmberDamage, "0.#", deltas);
            AddDelta(_traditionalChinese ? "閃避消耗減免" : "Dodge cost reduction", (current.DodgeCostMultiplier - candidate.DodgeCostMultiplier) * 100, "0.#", deltas, "%", "%");
            AddDelta(_traditionalChinese ? "體力恢復" : "Stamina recovery", (candidate.StaminaRecoveryMultiplier - current.StaminaRecoveryMultiplier) * 100, "0.#", deltas, "%", "%");
            RenderComparisonDeltas(column, deltas);
            return;
        }
        GearBonuses candidateGear = AddGearBonuses(BaseGearBonuses(BaseItemName(item)), _rolledGear.GetValueOrDefault(item) is { } candidateRoll ? GearAffixes.Evaluate(candidateRoll) : new GearBonuses());
        GearBonuses currentGear = AddGearBonuses(BaseGearBonuses(BaseItemName(equipped)), _rolledGear.GetValueOrDefault(equipped) is { } currentRoll ? GearAffixes.Evaluate(currentRoll) : new GearBonuses());
        float difference = GearArmorValue(item, slot) + candidateGear.DamageReduction * 100 - GearArmorValue(equipped, slot) - currentGear.DamageReduction * 100;
        AddDelta(_traditionalChinese ? "傷害減免" : "Damage reduction", difference, "0.#", deltas, "%", "%");
        AddDelta(_traditionalChinese ? "攻擊傷害" : "Attack damage", candidateGear.AttackDamage - currentGear.AttackDamage, "0.#", deltas);
        AddDelta(_traditionalChinese ? "最大生命" : "Maximum life", candidateGear.MaxLife - currentGear.MaxLife, "0.#", deltas);
        AddDelta(_traditionalChinese ? "最大法力" : "Maximum mana", candidateGear.MaxMana - currentGear.MaxMana, "0.#", deltas);
        AddDelta(_traditionalChinese ? "暴擊率" : "Critical chance", (candidateGear.CriticalChance - currentGear.CriticalChance) * 100, "0.#", deltas, " 個百分點", " pp");
        AddDelta(_traditionalChinese ? "體力恢復" : "Stamina recovery", (candidateGear.StaminaRecovery - currentGear.StaminaRecovery) * 100, "0.#", deltas, "%", "%");
        AddDelta(_traditionalChinese ? "閃避消耗減免" : "Dodge cost reduction", (currentGear.DodgeCostMultiplier - candidateGear.DodgeCostMultiplier) * 100, "0.#", deltas, "%", "%");
        RenderComparisonDeltas(column, deltas);
    }

    private void AddDelta(string stat, float value, string format, List<(string Text, float Value)> deltas, string? zhSuffix = null, string? enSuffix = null)
    {
        if (Math.Abs(value) < 0.005f) return;
        string suffix = _traditionalChinese ? zhSuffix ?? "" : enSuffix ?? "";
        string formatted = value.ToString("+" + format + ";-" + format + ";0", System.Globalization.CultureInfo.InvariantCulture);
        deltas.Add(($"{stat} {formatted}{suffix}", value));
    }

    private void RenderComparisonDeltas(VBoxContainer column, List<(string Text, float Value)> deltas)
    {
        column.AddChild(new HSeparator { MouseFilter = Control.MouseFilterEnum.Ignore });
        if (deltas.Count == 0)
        {
            column.AddChild(Txt(Bilingual("NO MEASURED STAT CHANGE", "數值持平"), 10, new Color("#d1b8a9")));
            return;
        }
        Container groups = TooltipCardWidth() >= TwoColumnGearWidth
            ? new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }
            : new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        groups.AddThemeConstantOverride("separation", 8);
        column.AddChild(groups);
        AddDeltaGroup(groups, deltas.Where(delta => delta.Value > 0).Select(delta => delta.Text),
            Bilingual("GAINS", "提升"), new Color("#b4dea2"), new Color("#25332c"));
        AddDeltaGroup(groups, deltas.Where(delta => delta.Value < 0).Select(delta => delta.Text),
            Bilingual("TRADEOFFS", "代價"), new Color("#f3aea9"), new Color("#3a252e"));
    }

    private void AddDeltaGroup(Container groups, IEnumerable<string> rows, string heading, Color color, Color fill)
    {
        var entries = rows.ToArray();
        if (entries.Length == 0) return;
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        panel.AddThemeStyleboxOverride("panel", PixelUi.Frame(fill, color.Darkened(.48f), 5));
        groups.AddChild(panel);
        var labels = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(labels);
        labels.AddChild(InventoryLabel(heading, 10, color));
        foreach (string row in entries) labels.AddChild(Txt(row, 10, color));
    }

    private static Color DeltaColor(float value) => value > 0 ? new Color("#a9d39c") : value < 0 ? new Color("#e89c9e") : new Color("#d7c395");

    private string FormatGearBonus(GearBonuses b)
    {
        var stats = new List<string>();
        if (b.DamageReduction != 0) stats.Add(_traditionalChinese ? $"傷害減免 +{b.DamageReduction * 100:0.#}%" : $"Damage reduction +{b.DamageReduction * 100:0.#}%");
        if (b.MaxLife != 0) stats.Add(_traditionalChinese ? $"最大生命 +{b.MaxLife:0}" : $"Maximum life +{b.MaxLife:0}");
        if (b.MaxMana != 0) stats.Add(_traditionalChinese ? $"最大法力 +{b.MaxMana:0}" : $"Maximum mana +{b.MaxMana:0}");
        if (b.AttackDamage != 0) stats.Add(_traditionalChinese ? $"攻擊傷害 +{b.AttackDamage:0.#}" : $"Attack damage +{b.AttackDamage:0.#}");
        return string.Join(" · ", stats);
    }

    private static GearBonuses AddGearBonuses(GearBonuses a, GearBonuses b) => new(
        a.DamageReduction + b.DamageReduction, a.MaxLife + b.MaxLife, a.MaxMana + b.MaxMana,
        a.AttackDamage + b.AttackDamage, a.CriticalChance + b.CriticalChance,
        a.StaminaRecovery + b.StaminaRecovery, a.DodgeCostMultiplier * b.DodgeCostMultiplier);

    private float GearArmorValue(string item, string? slot)
    {
        string itemName = BaseItemName(item);
        return HeroOutfits.Find(itemName)?.Armor ?? (slot switch
        {
            "chest" => itemName == "Chitin Mail" ? 18 : 12,
            "head" => 5,
            "feet" => 4,
            _ => 0,
        });
    }

    private float TooltipCardWidth()
    {
        if (_inventoryPanel is null) return 520;
        Vector2 viewport = GetViewportRect().Size;
        float leftOfBag = _inventoryPanel.GlobalPosition.X - 24;
        float available = Math.Max(144, viewport.X - 24);
        if (_groundGearUnderPointer is not null) return Math.Min(available, Math.Max(220, _groundComparisonWidth));
        return Math.Min(420, Math.Max(Math.Min(144, available), Math.Min(available, leftOfBag)));
    }

    private Godot.Collections.Dictionary CaptureWeaponRolls()
    {
        var result = new Godot.Collections.Dictionary();
        foreach (var (id, roll) in _rolledWeapons) result[id] = JsonSerializer.Serialize(roll);
        return result;
    }

    private Godot.Collections.Dictionary CaptureGearRolls()
    {
        var result = new Godot.Collections.Dictionary();
        foreach (var (id, roll) in _rolledGear) result[id] = JsonSerializer.Serialize(roll);
        return result;
    }

    private void RestoreWeaponRolls(Godot.Collections.Dictionary snapshot)
    {
        _rolledWeapons.Clear();
        _rolledGear.Clear(); _gearBaseNames.Clear();
        if (snapshot.TryGetValue("weapon_rolls", out var data) && data.VariantType == Variant.Type.Dictionary)
        {
            foreach (var (id, json) in data.AsGodotDictionary())
            {
                try
                {
                    if (JsonSerializer.Deserialize<WeaponRoll>(json.AsString()) is { BaseName.Length: > 0 } roll)
                        _rolledWeapons[id.AsString()] = roll;
                }
                catch (JsonException) { GD.PushWarning("Abyssal Legacy skipped an unreadable weapon roll."); }
            }
        }
        if (snapshot.TryGetValue("gear_rolls", out data) && data.VariantType == Variant.Type.Dictionary)
        {
            foreach (var (id, json) in data.AsGodotDictionary())
            {
                try
                {
                    if (JsonSerializer.Deserialize<GearRoll>(json.AsString()) is { BaseName.Length: > 0 } roll)
                        _rolledGear[id.AsString()] = roll;
                }
                catch (JsonException) { GD.PushWarning("Abyssal Legacy skipped an unreadable gear roll."); }
            }
        }
    }

    private void RecoverResourcesOnHit()
    {
        if (_activeCharacter is not { Alive: true } hero) return;
        var bonus = _equippedWeaponBonuses;
        _playerHealth?.Heal(bonus.LifeOnHit);
        if (bonus.StaminaOnHit > 0) _combat?.RecoverStamina(bonus.StaminaOnHit);
        hero.Mana = Mathf.Min(hero.MaxMana, hero.Mana + bonus.ManaOnHit);
    }
}

internal partial class EliteIndicator : Node2D
{
    public Color Tint { get; set; } = Colors.White;
    public string Modifier { get; set; } = "elite";
    public bool Chinese { get; set; }
    private Label? _title;
    public override void _Ready()
    {
        float above = GetParent()?.GetNodeOrNull<EnemyFeedbackVisuals>("EnemyFeedbackVisuals")?.HealthBarOffset.Y ?? -28;
        Position = new Vector2(0, above - 27); ZIndex = 10;
        Texture2D? texture = IconArt.Lookup("elite_" + Modifier);
        if (texture is not null) AddChild(new Sprite2D { Texture = texture, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Scale = Vector2.One * .55f, Position = new Vector2(0, -17) });
        _title = new Label { Position = new Vector2(-54, -5), Size = new Vector2(108, 10), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = Tint, Theme = EliteIndicatorTheme() };
        AddChild(_title);
        SetLanguage(Chinese);
    }
    public void SetLanguage(bool chinese)
    {
        Chinese = chinese;
        if (_title is null) return;
        _title.Text = Modifier switch
        {
            "frenzied" => chinese ? "精銳・狂暴" : "ELITE · FRENZIED",
            "armored" => chinese ? "精銳・重甲" : "ELITE · ARMORED",
            "vampiric" => chinese ? "精銳・吸血" : "ELITE · VAMPIRIC",
            "arcane" => chinese ? "精銳・奧術" : "ELITE · ARCANE",
            _ => chinese ? "精銳" : "ELITE",
        };
    }
    private static Theme EliteIndicatorTheme()
    {
        return new Theme { DefaultFont = AbyssalLegacy.Art.PixelUi.Font, DefaultFontSize = 10 };
    }
    public override void _Draw()
    {
        DrawArc(new Vector2(0, -17), 8, 0, Mathf.Tau, 16, Tint, 1.25f);
    }
}
