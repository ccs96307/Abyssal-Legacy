using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

public partial class Main
{
    private const int BackpackMaxRows = 4;

    /// <summary>Whether an item can be added without extending the single-page backpack.</summary>
    public bool CanAcquireIntoBackpack(string item)
    {
        if (_activeCharacter is null || string.IsNullOrWhiteSpace(item)) return false;
        return _activeCharacter.Inventory.Contains(item) || TryFindBackpackCell(item, out _);
    }

    /// <summary>Adds one item if it fits the fixed 10 by 4 backpack; leaves state untouched on failure.</summary>
    public bool TryAddItemToBackpack(string item)
    {
        if (!CanAcquireIntoBackpack(item) || _activeCharacter is null) return false;
        bool alreadyStacked = _activeCharacter.Inventory.Contains(item);
        if (!alreadyStacked && TryFindBackpackCell(item, out Vector2I cell))
            _activeCharacter.InventoryPlacements[item] = cell;
        _activeCharacter.Inventory.Add(item);
        return true;
    }

    private bool TryFindBackpackCell(string item, out Vector2I result)
    {
        result = default;
        if (_activeCharacter is null) return false;
        var occupied = new HashSet<Vector2I>();
        var distinct = _activeCharacter.Inventory.Distinct(StringComparer.Ordinal)
            .OrderByDescending(existing => ItemFootprint(existing).X * ItemFootprint(existing).Y)
            .ThenBy(x => x, StringComparer.Ordinal);
        int totalCells = distinct.Sum(existing => ItemFootprint(existing).X * ItemFootprint(existing).Y);
        Vector2I incomingFootprint = ItemFootprint(item);
        if (totalCells + incomingFootprint.X * incomingFootprint.Y > BackpackColumns * BackpackMaxRows) return false;
        foreach (string existing in distinct)
        {
            Vector2I footprint = ItemFootprint(existing);
            if (_activeCharacter.InventoryPlacements.TryGetValue(existing, out Vector2I saved)
                && CanPlaceWithinBackpack(occupied, saved, footprint))
            {
                Occupy(occupied, saved, footprint);
                continue;
            }
            if (!FindCell(occupied, footprint, out Vector2I placed)) continue;
            Occupy(occupied, placed, footprint);
        }
        return FindCell(occupied, incomingFootprint, out result);
    }

    private static bool CanPlaceWithinBackpack(HashSet<Vector2I> occupied, Vector2I cell, Vector2I footprint)
    {
        if (cell.Y + footprint.Y > BackpackMaxRows) return false;
        return CanPlace(occupied, cell.X, cell.Y, footprint);
    }

    private static bool FindCell(HashSet<Vector2I> occupied, Vector2I footprint, out Vector2I cell)
    {
        for (int row = 0; row + footprint.Y <= BackpackMaxRows; row++)
            for (int col = 0; col + footprint.X <= BackpackColumns; col++)
                if (CanPlace(occupied, col, row, footprint))
                {
                    cell = new Vector2I(col, row);
                    return true;
                }
        cell = default;
        return false;
    }

    private static void Occupy(HashSet<Vector2I> occupied, Vector2I cell, Vector2I footprint)
    {
        for (int y = 0; y < footprint.Y; y++)
            for (int x = 0; x < footprint.X; x++) occupied.Add(cell + new Vector2I(x, y));
    }

    private void NormalizeLegacyAccessorySlot(WorldCharacter hero)
    {
        if (!hero.Equipment.Remove("accessory", out string? item) || string.IsNullOrEmpty(item)) return;
        string target = EquipmentSlotFor(item) is "ring" or "amulet" ? EquipmentSlotFor(item)! : "ring";
        if (hero.Equipment.ContainsKey(target))
        {
            target = target == "ring" ? "amulet" : "ring";
            if (hero.Equipment.ContainsKey(target))
            {
                hero.Equipment["accessory"] = item;
                return;
            }
        }
        hero.Equipment[target] = item;
    }

    private AcceptDialog? _inventoryDropDialog;

    private void DiscardSelectedItem()
    {
        if (_activeCharacter is null || _selectedPackItem is not { } item) return;
        ConfirmInventoryDrop(item, null, (_player?.GlobalPosition ?? _activeCharacter.Position) + Vector2.Right * 36f);
    }

    // The dialog owns only the proposed operation. Inventory and world state change on confirmation.
    private void ConfirmInventoryDrop(string item, string? slot, Vector2 position)
    {
        if (_activeCharacter is not { } hero || _inventoryDropDialog is not null) return;
        int available = slot is null ? hero.Inventory.Count(x => x == item)
            : hero.Equipment.GetValueOrDefault(slot) == item ? 1 : 0;
        if (available <= 0) return;
        if (available == 1)
        {
            CommitInventoryDrop(item, slot, position, 1);
            return;
        }
        var dialog = new AcceptDialog
        {
            Name = "DropQuantity", Title = Bilingual("Drop item", "丟棽物品"),
            Theme = _root.Theme, Exclusive = true, ProcessMode = Node.ProcessModeEnum.Always,
            OkButtonText = Bilingual("Drop", "丟棄"),
        };
        _inventoryDropDialog = dialog;
        _root.AddChild(dialog);
        dialog.AddCancelButton(Bilingual("Cancel", "取消")).Name = "CancelDrop";
        var content = new VBoxContainer();
        dialog.AddChild(content);
        content.AddChild(new Label { Text = T(ItemLabel(item)) });
        SpinBox? quantity = null;
        if (available > 1)
        {
            var row = new HBoxContainer();
            content.AddChild(row);
            row.AddChild(new Label { Text = Bilingual("Quantity", "數量") });
            quantity = new SpinBox { Name = "DropCount", MinValue = 1, MaxValue = available, Value = 1, Rounded = true };
            row.AddChild(quantity);
            var all = new Button { Name = "AllDrop", Text = Bilingual("All", "全部") };
            row.AddChild(all);
            all.Pressed += () => { if (quantity is not null) quantity.Value = available; };
        }
        void Close()
        {
            _inventoryDropDialog = null;
            dialog.QueueFree();
        }
        dialog.Confirmed += () =>
        {
            int count = quantity is null ? 1 : (int)quantity.Value;
            if (_activeCharacter == hero) CommitInventoryDrop(item, slot, position, count);
            Close();
        };
        dialog.Canceled += Close;
        dialog.CloseRequested += Close;
        dialog.PopupCentered(new Vector2I(340, 145));
    }

    private void CancelInventoryDrop()
    {
        if (_inventoryDropDialog is not { } dialog) return;
        _inventoryDropDialog = null;
        dialog.Hide();
        dialog.QueueFree();
    }

    private void CommitInventoryDrop(string item, string? slot, Vector2 position, int count)
    {
        if (_activeCharacter is not { } hero || count < 1) return;
        if (slot is not null)
        {
            if (count != 1 || hero.Equipment.GetValueOrDefault(slot) != item) return;
            hero.Equipment.Remove(slot);
            ApplyLoadoutAppearance();
            ApplyCharacterStats();
        }
        else
        {
            if (hero.Inventory.Count(x => x == item) < count) return;
            for (int i = 0; i < count; i++) hero.Inventory.Remove(item);
            if (!hero.Inventory.Contains(item)) hero.InventoryPlacements.Remove(item);
        }
        DropInventoryItemAt(item, position, count);
        _selectedPackItem = null;
        RefreshInventoryPanel();
        UpdateHud();
        InventoryCue(item, "place");
    }

    private void InventoryCue(string item, string action)
    {
        string name = BaseItemName(item).ToLowerInvariant();
        string material = EquipmentSlotFor(item) switch
        {
            "ring" or "amulet" => "Jewelry",
            "weapon" => "Weapon",
            "offhand" => "Armor",
            "head" or "chest" or "hands" or "feet" =>
                name.Contains("robe") || name.Contains("hood") || name.Contains("cloth") || name.Contains("cap") ? "Cloth" : "Armor",
            _ => name.Contains("draught") || name.Contains("potion") ? "Potion" :
                name.Contains("timber") ? "Cloth" : "Armor",
        };
        _audio.Sound("Inventory" + material + (action == "equip" ? "Equip" : action == "place" ? "Place" : "Move"));
    }

    private bool CanDropInventoryData(Vector2 screenPoint, Variant data)
    {
        if (_activeCharacter is null || !_inventoryPanel.Visible || _inventoryPanel.GetGlobalRect().HasPoint(screenPoint)
            || data.VariantType != Variant.Type.String) return false;
        string key = (string)data;
        if (key.StartsWith("equipment:", StringComparison.Ordinal))
            return _activeCharacter.Equipment.ContainsKey(key[10..]);
        return _activeCharacter.Inventory.Contains(key);
    }

    private void DropInventoryData(Vector2 screenPoint, Variant data)
    {
        if (!CanDropInventoryData(screenPoint, data) || _activeCharacter is null) return;
        string key = (string)data;
        bool equipped = key.StartsWith("equipment:", StringComparison.Ordinal);
        string? slot = equipped ? key[10..] : null;
        string item = equipped ? _activeCharacter.Equipment.GetValueOrDefault(slot!, "") : key;
        if (string.IsNullOrEmpty(item)) return;
        Vector2 worldPoint = GetViewport().GetCanvasTransform().AffineInverse() * screenPoint;
        Vector2 ground = RehomeCampaignPoint(worldPoint, 1);
        if (ground.DistanceSquaredTo(_player?.GlobalPosition ?? _activeCharacter.Position) < 30f * 30f)
            ground = RehomeCampaignPoint(ground + Vector2.Right * 36f, 1);

        ConfirmInventoryDrop(item, slot, ground);
    }

    private void DropInventoryItemAt(string item, Vector2 position, int count)
    {
        string id = $"dropped-item-{Guid.NewGuid():N}";
        string label = ItemLabel(item);
        position = RehomeCampaignPoint(position, 1);
        string icon = ItemIcon(item)?.ResourcePath ?? "";
        _persistentMarkers.Add(new MarkerRecord(id, _floor, "dropped_item", label, item, position, icon, false) { Amount = count });
        WorldMarker? marker = SpawnMarker(id, "dropped_item", label, item, position, icon);
        if (marker is not null) PresentGroundGear(marker);
        RequestSnapshot();
    }

    private void CollectDroppedItem(WorldMarker marker)
    {
        string item = marker.Detail;
        int count = Math.Max(1, _persistentMarkers.Find(record => record.Id == marker.MarkerId && record.Kind == "dropped_item")?.Amount ?? 1);
        if (string.IsNullOrEmpty(item) || _activeCharacter is null || !TryAddItemToBackpack(item))
        {
            ShowMessage(Bilingual("Your pack is full. Make room before picking this up.", "背包已滿，請先騰出空間再撿取。"));
            return;
        }
        // All remaining copies share the first copy's cell, so no further capacity checks can fail.
        _activeCharacter.Inventory.AddRange(Enumerable.Repeat(item, count - 1));
        marker.MarkUsed();
        _collectedItemIds.Add(marker.MarkerId);
        _persistentMarkers.RemoveAll(record => record.Id == marker.MarkerId && record.Kind == "dropped_item");
        InventoryCue(item, "move");
        RequestSnapshot();
        ShowMessage(Bilingual($"{T(marker.DisplayName)} ×{count} returned to your pack.", $"{T(marker.DisplayName)} ×{count} 已放回背包。"));
    }
}
