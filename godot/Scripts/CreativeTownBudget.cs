using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

/// <summary>Integer costs and balances for durable creative-town resources.</summary>
public readonly record struct CreativeTownBuildCost(int Wood, int Stone, int Gold)
{
    public static CreativeTownBuildCost StartingBudget => new(1_000_000, 1_000_000, 1_000_000);
    public bool IsNonNegative => Wood >= 0 && Stone >= 0 && Gold >= 0;
}

/// <summary>Stable per-cell or per-fixture construction costs, keyed by catalog asset ID.</summary>
public static class CreativeTownPrices
{
    private static readonly IReadOnlyDictionary<string, CreativeTownBuildCost> Prices =
        new Dictionary<string, CreativeTownBuildCost>(StringComparer.Ordinal)
        {
            ["oak_boards_east_west"] = new(2, 0, 0),
            ["oak_boards_north_south"] = new(2, 0, 0),
            ["weathered_boards_east_west"] = new(2, 0, 0),
            ["weathered_boards_north_south"] = new(2, 0, 0),
            ["end_grain_floor"] = new(3, 0, 0),
            ["limestone_paving"] = new(0, 2, 0),
            ["dirt_path"] = new(0, 1, 0),
            ["sand"] = new(0, 1, 0),
            ["meadow"] = new(0, 0, 0),
            ["pebble_grass"] = new(0, 1, 0),
            ["tilled_soil"] = new(0, 1, 0),
            ["damp_earth"] = new(0, 1, 0),
            ["water"] = new(0, 2, 0),

            ["timber_wall"] = new(3, 0, 0),
            ["rail_fence"] = new(1, 0, 0),
            ["wood_gate"] = new(4, 0, 0),

            ["sapling"] = new(0, 0, 1),
            ["young_tree"] = new(0, 0, 3),
            ["mature_tree"] = new(0, 0, 7),
            ["stump"] = new(0, 0, 1),
            [CreativeTownLayout.WheatCropId] = new(0, 0, 1),
            [CreativeTownLayout.BeanCropId] = new(0, 0, 1),
            ["flowerbed"] = new(0, 0, 1),
            ["berry_bush"] = new(0, 0, 1),
            ["house_sign"] = new(1, 0, 2),
            ["streetlamp"] = new(0, 2, 1),
            ["fountain"] = new(0, 8, 2),
            ["stone_edge"] = new(0, 2, 0),

            ["bed"] = new(6, 0, 0),
            ["bench"] = new(3, 0, 0),
            ["table"] = new(4, 0, 0),
            ["chair"] = new(2, 0, 0),
            ["chest"] = new(4, 0, 0),
            ["bookshelf"] = new(5, 0, 0),
            ["cabinet"] = new(4, 0, 0),
            ["workbench"] = new(6, 0, 0),
            ["hearth"] = new(0, 5, 0),
            ["rug"] = new(2, 0, 1),
            ["lantern"] = new(1, 0, 1),
            ["potted_plant"] = new(0, 0, 1),

            ["smith_forge"] = new(4, 5, 0),
            ["smith_anvil"] = new(1, 5, 0),
            ["smith_tool_rack"] = new(4, 0, 0),
            ["farmer_grain_bin"] = new(4, 0, 0),
            ["farmer_seed_table"] = new(3, 0, 0),
            ["farmer_drying_rack"] = new(3, 0, 0),
            ["apothecary_bench"] = new(4, 0, 0),
            ["apothecary_cabinet"] = new(5, 0, 0),
            ["apothecary_herb_stand"] = new(2, 0, 1),
            ["cook_range"] = new(2, 5, 0),
            ["cook_prep_table"] = new(4, 0, 0),
            ["cook_dish_rack"] = new(3, 0, 0),
            ["mason_bench"] = new(3, 4, 0),
            ["mason_stone_bin"] = new(2, 3, 0),
            ["mason_tool_stand"] = new(3, 0, 0),
            ["cartographer_desk"] = new(5, 0, 0),
            ["cartographer_map_cabinet"] = new(4, 0, 0),
            ["cartographer_chart_stand"] = new(3, 0, 1),
        };

    /// <summary>Get the current cost for one placement; unknown IDs receive a non-free fallback.</summary>
    public static CreativeTownBuildCost ForAssetId(string? assetId) =>
        assetId is not null && Prices.TryGetValue(assetId, out var price)
            ? price
            : new CreativeTownBuildCost(1, 1, 1);
}

public sealed partial class CreativeTownLayout
{
    public CreativeTownBuildCost Budget { get; private set; } = CreativeTownBuildCost.StartingBudget;

    /// <summary>Returns false for malformed negative costs as well as insufficient balances.</summary>
    public bool CanAfford(CreativeTownBuildCost cost) =>
        cost.IsNonNegative
        && cost.Wood <= Budget.Wood
        && cost.Stone <= Budget.Stone
        && cost.Gold <= Budget.Gold;

    /// <summary>Atomically subtract a validated cost. Placement rollback/refunds are handled by the caller.</summary>
    public bool TrySpend(CreativeTownBuildCost cost)
    {
        if (!CanAfford(cost)) return false;
        Budget = new CreativeTownBuildCost(
            Budget.Wood - cost.Wood,
            Budget.Stone - cost.Stone,
            Budget.Gold - cost.Gold);
        return true;
    }

    private void WriteBudget(CreativeTownBudgetData target)
    {
        target.Wood = Budget.Wood;
        target.Stone = Budget.Stone;
        target.Gold = Budget.Gold;
    }

    private void ReadBudget(CreativeTownBudgetData? saved)
    {
        if (saved is null) return;
        if (saved.Wood < 0 || saved.Stone < 0 || saved.Gold < 0)
            throw new System.Text.Json.JsonException("Creative-town save contains a negative resource balance.");
        Budget = new CreativeTownBuildCost(saved.Wood, saved.Stone, saved.Gold);
    }

    private sealed class CreativeTownBudgetData
    {
        public int Wood { get; set; } = 1_000_000;
        public int Stone { get; set; } = 1_000_000;
        public int Gold { get; set; } = 1_000_000;
    }
}
