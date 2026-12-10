using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Combat;

namespace AbyssalLegacy;

public partial class Main
{
    private bool _emberRequested;
    private float _emberCooldown;
    private ProgressBar _manaBar = null!;
    private Label _manaValue = null!;
    private Control _manaRow = null!;

    private void AllocateAttribute(string attribute)
    {
        if (_activeCharacter is not { Alive: true, AttributePoints: > 0 } hero) return;
        switch (attribute)
        {
            case "strength": hero.Strength++; break;
            case "dexterity": hero.Dexterity++; break;
            case "vitality":
                GrowLife(hero, HeroStats.LifePerVitality);
                hero.Vitality++;
                break;
            case "energy":
                float previous = hero.MaxMana;
                hero.Energy++;
                hero.Mana = Mathf.Min(hero.MaxMana, hero.Mana + hero.MaxMana - previous);
                break;
            default: return;
        }
        hero.AttributePoints--;
        ApplyCharacterStats();
        RefreshInventoryPanel();
        UpdateHud();
        RequestSnapshot();
    }

    private void GrowLife(WorldCharacter hero, float amount)
    {
        hero.MaxHp += amount;
        hero.Hp = Mathf.Min(hero.EffectiveMaxHp, hero.Hp + amount);
        _playerHealth?.Restore(hero.Hp, hero.EffectiveMaxHp);
    }

    private void GainExperience(int amount)
    {
        if (_activeCharacter is not { Alive: true } hero) return;
        hero.Xp += amount;
        int previousLevel = hero.Level;
        while (hero.Xp >= hero.XpNext)
        {
            hero.Xp -= hero.XpNext;
            hero.Level++;
            hero.AttributePoints += HeroStats.PointsPerLevel;
            hero.XpNext = (int)Math.Min(int.MaxValue, Math.Max(hero.XpNext + 1d, Math.Round(hero.XpNext * 1.45d)));
            GrowLife(hero, 8);
        }
        if (hero.Level == previousLevel) return;
        ApplyCharacterStats();
        _audio.Sound("LevelUp");
        ShowMessage(_traditionalChinese
            ? $"升到 {hero.Level} 級。按 I 分配屬性點。"
            : $"Level {hero.Level}. Press I to spend your attribute points.");
    }

    private void ApplyCharacterStats(bool refillStamina = false)
    {
        if (_activeCharacter is not { } hero) return;
        GearBonuses gearBonus = new();
        foreach (string item in hero.Equipment.Values)
        {
            GearBonuses value = BaseGearBonuses(BaseItemName(item));
            if (_rolledGear.TryGetValue(item, out var itemRoll))
            {
                var rolled = GearAffixes.Evaluate(itemRoll);
                value = new GearBonuses(value.DamageReduction + rolled.DamageReduction, value.MaxLife + rolled.MaxLife,
                    value.MaxMana + rolled.MaxMana, value.AttackDamage + rolled.AttackDamage,
                    value.CriticalChance + rolled.CriticalChance, value.StaminaRecovery + rolled.StaminaRecovery,
                    value.DodgeCostMultiplier * rolled.DodgeCostMultiplier);
            }
            gearBonus = new GearBonuses(gearBonus.DamageReduction + value.DamageReduction, gearBonus.MaxLife + value.MaxLife,
                gearBonus.MaxMana + value.MaxMana, gearBonus.AttackDamage + value.AttackDamage,
                gearBonus.CriticalChance + value.CriticalChance, gearBonus.StaminaRecovery + value.StaminaRecovery,
                gearBonus.DodgeCostMultiplier * value.DodgeCostMultiplier);
        }
        _equippedGearBonuses = gearBonus;
        hero.GearMaxLifeBonus = gearBonus.MaxLife;
        hero.GearManaBonus = gearBonus.MaxMana;
        hero.Mana = Mathf.Clamp(hero.Mana, 0, hero.MaxMana);
        var equipped = hero.Equipment.GetValueOrDefault("weapon");
        var roll = equipped is not null ? _rolledWeapons.GetValueOrDefault(equipped) : null;
        _equippedWeaponBonuses = roll is null ? new WeaponBonuses(FlatDamage: 0) : WeaponAffixes.Evaluate(roll);
        var bonus = _equippedWeaponBonuses;
        float weapon = roll is not null ? (WeaponAffixes.BaseDamage(roll.BaseName) > 0 ? WeaponAffixes.BaseDamage(roll.BaseName) + (hero.Level - 1) * 2 : WeaponDamage(roll.BaseName, hero.Level))
            : equipped is not null ? WeaponDamage(equipped, hero.Level) : 8 + (hero.Level - 1) * 2;
        hero.Damage = (HeroStats.AttackDamage(weapon + bonus.FlatDamage, hero.Strength) + gearBonus.AttackDamage) * bonus.DamageMultiplier;
        if (_playerHealth is not null) _playerHealth.DamageTakenMultiplier = bonus.DamageTakenMultiplier;
        float armor = hero.Equipment.Values.Sum(item => GearArmorValue(item, EquipmentSlotFor(item))) / 100f;
        if (_playerHealth is not null)
        {
            _playerHealth.DamageReduction = Math.Clamp(armor + gearBonus.DamageReduction, 0, .9f);
            hero.Hp = Mathf.Min(hero.Hp, hero.EffectiveMaxHp);
            _playerHealth.Restore(hero.Hp, hero.EffectiveMaxHp);
        }
        if (_combat is null) return;
        _combat.AttackDamage = hero.Damage;
        _combat.MeleeCriticalChance = Mathf.Clamp(HeroStats.CriticalChance(hero.Dexterity) + bonus.CriticalChance + gearBonus.CriticalChance, 0, 1);
        _combat.DodgeCost = HeroStats.DodgeCost(hero.Dexterity) * bonus.DodgeCostMultiplier * gearBonus.DodgeCostMultiplier;
        _combat.StaminaRecoveryMultiplier = bonus.StaminaRecoveryMultiplier * (1 + gearBonus.StaminaRecovery);
        _combat.SetStaminaCapacity(HeroStats.Stamina(hero.Vitality), refillStamina);
    }

    private void RegenerateMana(float delta)
    {
        if (_activeCharacter is not { Alive: true } hero) return;
        _emberCooldown = Mathf.Max(0, _emberCooldown - delta);
        if (_emberCooldown <= 0) hero.Mana = Mathf.Min(hero.MaxMana, hero.Mana + delta * (_floor == 0 ? 12 : 4));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_started && !GetTree().Paused && _workshopSession is null) UpdateMonsterRivals((float)delta);
        if (!_emberRequested) return;
        _emberRequested = false;
        if (GetTree().Paused || _floor == 0 || _worldRoot is null
            || _activeCharacter is not { Alive: true } hero || _combat is null
            || _combat.IsAttacking || _combat.IsDodging || _emberCooldown > 0) return;
        if (hero.Mana < HeroStats.EmberCost)
        {
            ShowMessage(_traditionalChinese ? "法力不足。" : "Not enough mana.");
            return;
        }
        hero.Mana -= HeroStats.EmberCost;
        _emberCooldown = HeroStats.EmberCooldown;

        Vector2 origin = _combat.GlobalPosition;
        _worldRoot.AddChild(new EmberPulseVisual { Position = _worldRoot.ToLocal(origin), ZIndex = 3 });
        _audio.Sound("Relic");
        foreach (var node in GetTree().GetNodesInGroup("damageable"))
        {
            if (node is not EnemyCombatant target || !GodotObject.IsInstanceValid(target)
                || target.IsQueuedForDeletion() || target.GlobalPosition.DistanceSquaredTo(origin) > HeroStats.EmberRadius * HeroStats.EmberRadius) continue;
            using var ray = PhysicsRayQueryParameters2D.Create(origin, target.GlobalPosition, 1);
            if (_combat.GetWorld2D().DirectSpaceState.IntersectRay(ray).Count != 0) continue;
            if (target.GetNodeOrNull<HealthComponent>("Health")?.ApplyDamage(new DamageInfo(_combat,
                HeroStats.EmberDamage(hero.Energy, hero.Level) + _equippedWeaponBonuses.EmberDamage, "ember")) > 0)
                TrackLastTarget(target);
        }
        UpdateHud();
        RequestSnapshot();
    }

    private Control BuildManaRow()
    {
        var row = new HBoxContainer { Name = "ManaRow", CustomMinimumSize = new Vector2(324, 16) };
        _manaRow = row;
        var title = OutlinedHudText("MP · F", 10, new Color("#a4d0ed"));
        title.CustomMinimumSize = new Vector2(64, 16);
        row.AddChild(title);
        _manaBar = Progress("MP", new Color("#699fc8"));
        _manaBar.Name = "ManaBar";
        _manaBar.CustomMinimumSize = new Vector2(0, 12);
        _manaBar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(_manaBar);
        _manaValue = OutlinedHudText("", 9, new Color("#e7dbd3"));
        _manaValue.CustomMinimumSize = new Vector2(64, 16);
        _manaValue.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(_manaValue);
        return row;
    }

    private void UpdateManaHud(WorldCharacter hero)
    {
        _manaBar.MaxValue = hero.MaxMana;
        _manaBar.Value = hero.Mana;
        _manaValue.Text = $"{Mathf.FloorToInt(hero.Mana)} / {hero.MaxMana:0}";
    }
}

internal partial class EmberPulseVisual : Node2D
{
    private const float Duration = 0.34f;
    private float _age;

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= Duration) QueueFree();
        else QueueRedraw();
    }

    public override void _Draw()
    {
        float phase = Mathf.Clamp(_age / Duration, 0, 1);
        float radius = Mathf.Lerp(15, HeroStats.EmberRadius, Mathf.Sqrt(phase));
        Vector2 center = new(0, -8);
        DrawArc(center, radius, 0, Mathf.Tau, 48, new Color(0.93f, 0.47f, 0.17f, 0.6f * (1 - phase)), 3f);
        for (int i = 0; i < 24; i++)
        {
            float angle = i * Mathf.Tau / 24f;
            Vector2 radial = new(Mathf.Cos(angle), Mathf.Sin(angle));
            var point = (center + radial * (radius - (i % 3) * 8) + Vector2.Up * (i % 5) * phase * 4).Round();
            DrawRect(new Rect2(point, new Vector2(3, 3)), new Color(1, 0.78f, 0.32f, 1 - phase));
        }
    }
}
