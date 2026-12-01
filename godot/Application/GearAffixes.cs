using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace AbyssalLegacy;

/// <summary>Persistent per-item armor, shield and jewelry roll. IDs remain stable in saves.</summary>
public sealed class GearRoll
{
    private readonly string[] _affixes;

    [JsonConstructor]
    public GearRoll(string baseName, string slot, string[] affixes)
    {
        BaseName = baseName ?? string.Empty;
        Slot = slot ?? string.Empty;
        _affixes = affixes is null ? Array.Empty<string>() : (string[])affixes.Clone();
    }

    public string BaseName { get; }
    public string Slot { get; }
    public string[] Affixes => (string[])_affixes.Clone();
}

public readonly record struct GearBonuses(
    float DamageReduction = 0,
    float MaxLife = 0,
    float MaxMana = 0,
    float AttackDamage = 0,
    float CriticalChance = 0,
    float StaminaRecovery = 0,
    float DodgeCostMultiplier = 1)
{
    public GearBonuses() : this(DodgeCostMultiplier: 1) { }
}

/// <summary>Class-restricted affix pools and effect evaluation for nonweapon equipment.</summary>
public static class GearAffixes
{
    private sealed record Definition(string Id, string English, string Chinese, GearBonuses Bonus, string Slot);

    private static readonly Definition[] All =
    {
        new("stout", "Stout: +8 maximum life.", "堅韌：最大生命 +8。", new(MaxLife: 8), "armor"),
        new("warded", "Warded: 5% damage reduction.", "守護：傷害減免 5%。", new(DamageReduction: .05f), "armor"),
        new("nimble", "Nimble: dodge stamina cost -10%.", "靈巧：閃避體力消耗 -10%。", new(DodgeCostMultiplier: .9f), "armor"),
        new("of_vigor", "of Vigor: +12 maximum life.", "活力之：最大生命 +12。", new(MaxLife: 12), "armor"),
        new("of_guarding", "of Guarding: 7% damage reduction.", "守衛之：傷害減免 7%。", new(DamageReduction: .07f), "armor"),
        new("of_focus", "of Focus: +8 maximum mana.", "專注之：最大法力 +8。", new(MaxMana: 8), "armor"),
        new("bastion", "Bastion: 12% damage reduction.", "壁壘：傷害減免 12%。", new(DamageReduction: .12f), "shield"),
        new("bulwark", "Bulwark: +14 maximum life.", "壁障：最大生命 +14。", new(MaxLife: 14), "shield"),
        new("reflecting", "Reflecting: +4 attack damage.", "反擊：攻擊傷害 +4。", new(AttackDamage: 4), "shield"),
        new("of_deflection", "of Deflection: 8% damage reduction.", "偏斜之：傷害減免 8%。", new(DamageReduction: .08f), "shield"),
        new("of_warding", "of Warding: +12 maximum mana.", "庇護之：最大法力 +12。", new(MaxMana: 12), "shield"),
        new("garnet", "Garnet: +5 attack damage.", "石榴石：攻擊傷害 +5。", new(AttackDamage: 5), "ring"),
        new("sapphire", "Sapphire: +12 maximum mana.", "藍寶石：最大法力 +12。", new(MaxMana: 12), "ring"),
        new("steadfast", "Steadfast: 4% damage reduction.", "堅定：傷害減免 4%。", new(DamageReduction: .04f), "ring"),
        new("of_precision", "of Precision: +5% critical chance.", "精準之：暴擊率 +5 個百分點。", new(CriticalChance: .05f), "ring"),
        new("of_endurance", "of Endurance: stamina recovery +15%.", "耐力之：體力恢復 +15%。", new(StaminaRecovery: .15f), "ring"),
    };

    public static IEnumerable<string> AffixIds => All.Select(x => x.Id);

    public static GearRoll Roll(Random rng, string baseName, string slot, int floor)
    {
        string poolSlot = slot == "offhand" ? "shield" : slot is "accessory" or "ring" or "amulet" ? "ring" : "armor";
        var pool = All.Where(x => x.Slot == poolSlot).ToList();
        int count = Math.Clamp(1 + Math.Max(0, floor - 1) / 2, 1, 3);
        var chosen = new List<string>();
        while (chosen.Count < count && pool.Count > 0)
        {
            int index = rng.Next(pool.Count);
            chosen.Add(pool[index].Id);
            pool.RemoveAt(index);
        }
        return new GearRoll(baseName, slot, chosen.ToArray());
    }

    public static string Describe(string id, bool chinese) => All.FirstOrDefault(x => x.Id == id) is { } definition
        ? chinese ? definition.Chinese : definition.English
        : chinese ? $"未知詞綴 {id}" : $"Unknown affix {id}";

    public static string Name(string id, bool chinese) => id switch
    {
        "stout" => chinese ? "堅韌" : "Stout",
        "warded" => chinese ? "守護" : "Warded",
        "nimble" => chinese ? "靈巧" : "Nimble",
        "of_vigor" => chinese ? "活力之" : "of Vigor",
        "of_guarding" => chinese ? "守衛之" : "of Guarding",
        "of_focus" => chinese ? "專注之" : "of Focus",
        "bastion" => chinese ? "壁壘" : "Bastion",
        "bulwark" => chinese ? "壁障" : "Bulwark",
        "reflecting" => chinese ? "反擊" : "Reflecting",
        "of_deflection" => chinese ? "偏斜之" : "of Deflection",
        "of_warding" => chinese ? "庇護之" : "of Warding",
        "garnet" => chinese ? "石榴石" : "Garnet",
        "sapphire" => chinese ? "藍寶石" : "Sapphire",
        "steadfast" => chinese ? "堅定" : "Steadfast",
        "of_precision" => chinese ? "精準之" : "of Precision",
        "of_endurance" => chinese ? "耐力之" : "of Endurance",
        _ => id,
    };

    public static GearBonuses Evaluate(GearRoll? roll)
    {
        var total = new GearBonuses();
        if (roll is null) return total;
        foreach (string id in roll.Affixes)
        {
            var definition = All.FirstOrDefault(x => x.Id == id);
            if (definition is null) continue;
            var bonus = definition.Bonus;
            total = new GearBonuses(
                total.DamageReduction + bonus.DamageReduction,
                total.MaxLife + bonus.MaxLife,
                total.MaxMana + bonus.MaxMana,
                total.AttackDamage + bonus.AttackDamage,
                total.CriticalChance + bonus.CriticalChance,
                total.StaminaRecovery + bonus.StaminaRecovery,
                total.DodgeCostMultiplier * bonus.DodgeCostMultiplier);
        }
        return total;
    }
}
