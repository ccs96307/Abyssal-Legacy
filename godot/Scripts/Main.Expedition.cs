using Godot;
using System.Linq;
using AbyssalLegacy.Application;
using AbyssalLegacy.Combat;

namespace AbyssalLegacy;

public partial class Main
{
    // The choice belongs to the layer and survives regeneration and successive characters.
    private string GiftKey => $"expedition-gift-{_floor}";

    private void ApplyLoadoutAppearance()
    {
        if (_playerCreatureAnimator is null || _activeCharacter is null) return;
        var gear = _activeCharacter.Equipment;
        gear.TryGetValue("weapon", out var weapon);
        gear.TryGetValue("chest", out var chest);
        if (_combat is not null)
        {
            bool validShield = gear.TryGetValue("offhand", out var shield) && EquipmentSlotFor(shield) == "offhand";
            _combat.HasShield = validShield && (weapon is null || WeaponAffixes.GetWeaponBase(BaseItemName(weapon))?.Hands != 2);
        }
        if (_playerHealth is not null)
        {
            float fixedArmor = gear.Values.Sum(item => GearArmorValue(item, EquipmentSlotFor(item))) / 100f;
            float affixArmor = gear.Values.Sum(item => BaseGearBonuses(BaseItemName(item)).DamageReduction)
                + gear.Values.Where(item => _rolledGear.ContainsKey(item)).Sum(item => GearAffixes.Evaluate(_rolledGear[item]).DamageReduction);
            _playerHealth.DamageReduction = Mathf.Clamp(fixedArmor + affixArmor, 0, .9f);
        }
        _playerCreatureAnimator.SetEquipment(weapon is null ? "" : BaseItemName(weapon), chest is null ? "" : BaseItemName(chest));
        _playerCreatureAnimator.SetBladeAccent(weapon is null ? Colors.White : ItemAccentColor(weapon));
        _playerCreatureAnimator.SetWardrobe(gear.ToDictionary(pair => pair.Key, pair => BaseItemName(pair.Value)),
            _combat?.HasShield == true);
        RefreshHeroPortrait();
    }

    private void RefreshHeroPortrait()
    {
        if (_playerCreatureAnimator is not { } hero || !GodotObject.IsInstanceValid(hero)) return;
        if (_paperdoll?.FindChild("HeroPaperdoll", true, false) is TextureRect portrait)
        {
            portrait.Texture = hero.WardrobePortrait ?? portrait.Texture;
            portrait.Material = hero.Sprite.Material;
        }
    }

    private void SpawnExpeditionShrines()
    {
        if (_floor == 1 && !_collectedItemIds.Contains("mail-traveller"))
            SpawnMarker("mail-traveller", "gear", "Wayfarer Mail", "A lined mantle. Equip it in the chest slot.",
                _dungeon!.GetSpawnPosition() + new Vector2(-72, 58), InventoryArt.Icon("Wayfarer Mail")!.ResourcePath);
        if (_floor is < 1 or > 4) return;
        var origin = _dungeon!.GetSpawnPosition();
        Vector2 emberPosition = origin + new Vector2(-158, -16);
        Vector2 springPosition = origin + new Vector2(158, -16);
        if (!_dungeon.IsBuildableRoomFloor(DungeonWorld.WorldToCell(emberPosition)))
            emberPosition = _dungeon.Rehome(emberPosition, 2);
        if (!_dungeon.IsBuildableRoomFloor(DungeonWorld.WorldToCell(springPosition)))
            springPosition = _dungeon.Rehome(springPosition, 2);
        var ember = SpawnMarker($"ember-{_floor}", "expedition_ember", "Ember Reliquary",
            Bilingual("Offer 8 HP for an Echo Fang. The spring will close.", "獻出 8 點生命換取迴聲之牙，泉水同時關閉。"),
            emberPosition, "");
        var spring = SpawnMarker($"spring-{_floor}", "expedition_spring", "Pilgrim’s Spring",
            Bilingual("Recover 22 HP and take a draught. The reliquary will close.", "恢復 22 點生命並取得一瓶藥劑，聖壇同時關閉。"),
            springPosition, "");
        if (_collectedItemIds.Contains(GiftKey))
        {
            ember.MarkUsed();
            spring.MarkUsed();
        }
    }

    private void ClaimExpeditionGift(WorldMarker marker, bool ember)
    {
        if (_activeCharacter is null || _playerHealth is null || _collectedItemIds.Contains(GiftKey)) return;
        if (ember && _playerHealth.CurrentHealth <= 8) { ShowMessage(T("The offering requires more than 8 HP.")); return; }
        string gift = ember ? CreateGearInstance("Echo Fang", GiftKey, _floor) : "Healing Draught";
        if (!TryAddItemToBackpack(gift))
        {
            if (ember)
            {
                _rolledWeapons.Remove(gift);
                _gearBaseNames.Remove(gift);
            }
            ShowMessage(Bilingual("Your pack is full. The offering remains available.", "背包已滿，這座聖壇仍可使用。"));
            return;
        }
        _collectedItemIds.Add(GiftKey);
        if (ember)
        {
            _playerHealth.Restore(_playerHealth.CurrentHealth - 8, _playerHealth.MaxHealth);
        }
        else
        {
            _playerHealth.Heal(22);
            _potionCount++;
        }
        var message = ember ? "The reliquary grants an Echo Fang. Equip it in your pack." : "The spring restores you and leaves a healing draught.";
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "ExpeditionGift", message));
        foreach (var shrine in _worldRoot!.GetChildren().OfType<WorldMarker>().Where(x => x.Kind is "expedition_ember" or "expedition_spring"))
        {
            shrine.MarkUsed();
        }
        _audio.Sound("Relic");
        ShowMessage(T(message));
    }
}
