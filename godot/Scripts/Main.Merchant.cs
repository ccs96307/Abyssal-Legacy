using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

/// <summary>Camp trade window. Stock and prices are deliberately stable so a saved run cannot reroll the market.</summary>
public partial class Main
{
    private bool _merchantSelling;
    private static readonly (string Name, int Price)[] MerchantStock =
    [
        ("Healing Draught", 12), ("Timber", 8), ("Stone", 10), ("Consecrated Ash", 24),
        ("Wayfarer Mail", 48), ("Chitin Mail", 72), ("Goblin Hood", 28), ("Bone Greaves", 26),
        ("Aegis Buckler", 42), ("Ember Band", 44),
        ("Larkspur Cap", 30), ("Wayfarer Gloves", 32), ("Pilgrim Shoes", 20), ("Trail Boots", 34), ("Silver Amulet", 46),
        ("Rustbound Sword", 44), ("Rat Fang", 36), ("Echo Fang", 48),
        ("Ratfang Dagger", 38), ("Wayfarer Staff", 50), ("Deepstone Greatsword", 62),
        ("Ironbound Blade", 52), ("Moonlit Blade", 54), ("Ashen Blade", 52),
        ("Wayfarer Blade", 48), ("Deepstone Blade", 58), ("Stormworn Blade", 54),
        ("Survey Rubbing", 16), ("Luminous Mycena", 18), ("Goblin Token", 20),
        ("Abyssal Shard", 40), ("Abyssal Core", 100),
        ..HeroOutfits.Pieces.Select(item => (item.Name, item.Price)),
    ];

    private void SpawnCampMerchant()
    {
        if (_floor != 0 || _dungeon is null) return;
        var trader = SpawnMarker("camp-merchant", "merchant", "Larkspur Trader", "Trade portable goods for gold.",
            _dungeon.GetSpawnPosition() + new Vector2(-175, 65), "res://Assets/Art/Interface/Gear/Pixel/LarkspurTrade.png");
        trader.SetLocalizedText(chinese => chinese
            ? ("飛燕草商人", "以金幣買賣隨身物資。")
            : ("Larkspur Trader", "Trade portable goods for gold."));
        trader.SetLanguage(_traditionalChinese);
        if (trader.GetNodeOrNull<Sprite2D>("Sprite2D") is { } icon) icon.Scale = Vector2.One * 1.15f;
    }

    private void OpenCampMerchant() => RenderCampMerchant(false);

    private void RenderCampMerchant(bool selling)
    {
        if (_activeCharacter is null) return;
        _merchantSelling = selling;
        _overlayTitle.Text = T("LARKSPUR CAMP · MERCHANT");
        _overlayBody.Visible = true;
        _overlayList.Visible = true;
        ClearOverlayList();
        int occupied = _activeCharacter.Inventory.Distinct(StringComparer.Ordinal)
            .Sum(item => ItemFootprint(item).X * ItemFootprint(item).Y);
        _overlayBody.Text = MerchantText(
            $"Gold { _activeCharacter.Coins } · Backpack {occupied}/40 cells\nBuy and sell goods at posted prices.",
            $"金幣 {_activeCharacter.Coins} · 背包 {occupied}/40 格\n依標價買賣物資。");
        AddOverlayButton(T("BUY GOODS"), () => RenderCampMerchant(false));
        AddOverlayButton(T("SELL PACK ITEMS"), () => RenderCampMerchant(true));
        if (selling)
        {
            var items = _activeCharacter.Inventory.Distinct(StringComparer.Ordinal).ToArray();
            if (items.Length == 0) AddOverlayButton(MerchantText("Nothing to sell", "沒有可出售的物品"), () => RenderCampMerchant(true));
            foreach (string item in items)
            {
                int count = _activeCharacter.Inventory.Count(x => x == item);
                int price = SalePrice(item);
                AddMerchantItemButton(MerchantText($"Sell {ItemLabel(item)} ×{count} · {price} gold each", $"出售 {ItemLabel(item)} ×{count} · 每件 {price} 金幣"),
                    BaseItemName(item), () => SellMerchantItem(item, count));
            }
        }
        else
        {
            foreach (var (name, price) in MerchantStock)
            {
                bool gear = EquipmentSlotFor(name) is not null;
                string label = T(name);
                AddMerchantItemButton(MerchantText($"Buy {label} · {price} gold", $"購買 {label} · {price} 金幣"), name,
                    () => BuyMerchantItem(name, price, gear));
            }
        }
        AddOverlayButton(T("LEAVE MERCHANT"), HideOverlay);
        _overlayAction.Text = T("CLOSE");
        _overlay.Visible = true;
        GetTree().Paused = true;
    }

    private void RefreshCampMerchantLanguage()
    {
        if (!_overlay.Visible) return;
        if (_overlayTitle.Text.Contains("MERCHANT", StringComparison.Ordinal) || _overlayTitle.Text.Contains("商人", StringComparison.Ordinal))
            RenderCampMerchant(_merchantSelling);
    }

    private void AddMerchantItemButton(string text, string item, Action action)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(500, 34), ClipText = true,
            Icon = InventoryArt.PackIcon(item), IconAlignment = HorizontalAlignment.Left };
        button.AddThemeConstantOverride("icon_max_width", 24);
        StyleButton(button, new Color("#35454a"));
        button.AddThemeFontSizeOverride("font_size", 11);
        button.Pressed += action;
        _overlayList.AddChild(button);
    }

    private void BuyMerchantItem(string name, int price, bool createGear)
    {
        if (_activeCharacter is null) return;
        if (_activeCharacter.Coins < price)
        {
            ShowMessage(MerchantText("Not enough gold.", "金幣不足。"));
            return;
        }
        string item = createGear ? CreateGearInstance(name, $"merchant-{Guid.NewGuid():N}", _floor) : name;
        if (!TryAddItemToBackpack(item))
        {
            if (createGear) { _rolledWeapons.Remove(item); _rolledGear.Remove(item); _gearBaseNames.Remove(item); }
            ShowMessage(MerchantText("Your backpack is full.", "背包已滿。"));
            return;
        }
        _activeCharacter.Coins -= price;
        RequestSnapshot();
        RenderCampMerchant(false);
    }

    private void SellMerchantItem(string item, int count)
    {
        if (_activeCharacter is null || count <= 0) return;
        int removed = 0;
        while (removed < count && _activeCharacter.Inventory.Remove(item)) removed++;
        if (removed == 0) return;
        _activeCharacter.InventoryPlacements.Remove(item);
        int value = SalePrice(item);
        _activeCharacter.Coins = (int)Math.Min(int.MaxValue, (long)_activeCharacter.Coins + (long)value * removed);
        _rolledWeapons.Remove(item);
        _rolledGear.Remove(item);
        _gearBaseNames.Remove(item);
        RequestSnapshot();
        RenderCampMerchant(true);
    }

    private int SalePrice(string item)
    {
        string name = BaseItemName(item);
        int price = MerchantStock.FirstOrDefault(entry => entry.Name == name).Price;
        if (price <= 0) price = name switch
        {
            "Rustbound Sword" or "Echo Fang" or "Rat Fang" => 36,
            "Timber" => 8, "Stone" => 10, "Consecrated Ash" => 24,
            "Healing Draught" => 12, _ => 6,
        };
        return Math.Max(1, price / 2);
    }

    private string MerchantText(string english, string chinese) => _traditionalChinese ? chinese : english;
}
