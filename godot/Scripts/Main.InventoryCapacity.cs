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

    private void DiscardSelectedItem()
    {
        if (_activeCharacter is null || _selectedPackItem is not { } item || !_activeCharacter.Inventory.Remove(item)) return;
        if (!_activeCharacter.Inventory.Contains(item)) _activeCharacter.InventoryPlacements.Remove(item);
        string id = $"dropped-item-{Guid.NewGuid():N}";
        string label = ItemLabel(item);
        Vector2 origin = _player?.GlobalPosition ?? _activeCharacter.Position;
        Vector2[] directions = { Vector2.Right, Vector2.Left, Vector2.Down, Vector2.Up, new Vector2(1, 1).Normalized(), new Vector2(-1, 1).Normalized() };
        Vector2 position = origin + Vector2.Right * 36f;
        foreach (Vector2 direction in directions)
        {
            Vector2 candidate = origin + direction * 36f;
            Vector2 grounded = RehomeCampaignPoint(candidate, 1);
            if (grounded.DistanceTo(origin) < 28f) continue;
            position = grounded;
            break;
        }
        _persistentMarkers.Add(new MarkerRecord(id, _floor, "dropped_item", label, item, position, ItemIcon(item)?.ResourcePath ?? "", false));
        WorldMarker? marker = SpawnMarker(id, "dropped_item", label, item, position, ItemIcon(item)?.ResourcePath ?? "");
        if (marker is not null) PresentGroundGear(marker);
        _selectedPackItem = null;
        RequestSnapshot(); RefreshInventoryPanel(); UpdateHud();
    }

    private void CollectDroppedItem(WorldMarker marker)
    {
        string item = marker.Detail;
        if (string.IsNullOrEmpty(item) || !TryAddItemToBackpack(item))
        {
            ShowMessage(Bilingual("Your pack is full. Make room before picking this up.", "背包已滿，請先騰出空間再撿取。"));
            return;
        }
        marker.MarkUsed();
        _collectedItemIds.Add(marker.MarkerId);
        _persistentMarkers.RemoveAll(record => record.Id == marker.MarkerId && record.Kind == "dropped_item");
        ShowMessage(Bilingual($"{T(marker.DisplayName)} returned to your pack.", $"{T(marker.DisplayName)}已放回背包。"));
    }
}
