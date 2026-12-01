using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace AbyssalLegacy;

/// <summary>Stable, JSON-friendly rolled weapon identity. Affixes are ordered stable IDs.</summary>
public sealed class WeaponRoll
{
    private readonly string[] _affixes;

    [JsonConstructor]
    public WeaponRoll(string baseName, string[] affixes)
    {
        BaseName = baseName ?? string.Empty;
        _affixes = affixes is null ? Array.Empty<string>() : (string[])affixes.Clone();
    }

    public string BaseName { get; }
    public string[] Affixes => (string[])_affixes.Clone();
}

/// <summary>Aggregated weapon effects; multipliers are 1-based and chances are additive fractions.</summary>
public readonly record struct WeaponBonuses(
    float FlatDamage = 0f,
    float DamageMultiplier = 1f,
    float CriticalChance = 0f,
    float LifeOnHit = 0f,
    float StaminaOnHit = 0f,
    float ManaOnHit = 0f,
    float EmberDamage = 0f,
    float DamageTakenMultiplier = 1f,
    float DodgeCostMultiplier = 1f,
    float StaminaRecoveryMultiplier = 1f);

/// <summary>Deterministic weapon affix generation, localized descriptions, and stat evaluation.</summary>
public static class WeaponAffixes
{
    private sealed record Definition(string Id, string English, string Chinese, WeaponBonuses Bonus, bool Curse = false);
    public readonly record struct WeaponBaseDefinition(string Name, float Damage, string Kind, int Hands, int BackpackWidth, int BackpackHeight);

    private static readonly Definition[] Helpful =
    {
        new("keen", "Critical chance +8 percentage points.", "暴擊率 +8 個百分點。", new(CriticalChance: .08f)),
        new("heavy", "Damage +15%.", "傷害 +15%。", new(DamageMultiplier: 1.15f)),
        new("vital", "Restore 2.0 life on each hit.", "每次命中恢復 2.0 生命。", new(LifeOnHit: 2f)),
        new("surefoot", "Dodge stamina cost -20%.", "閃避體力消耗 -20%。", new(DodgeCostMultiplier: .8f)),
        new("ember", "F Ember Pulse damage +4.", "F 火焰脈衝傷害 +4。", new(EmberDamage: 4f)),
        new("tempered", "Take 12% less damage.", "受到傷害 -12%。", new(DamageTakenMultiplier: .88f)),
        new("quickened", "Stamina recovery +20%.", "體力恢復 +20%。", new(StaminaRecoveryMultiplier: 1.2f)),
        new("leeching", "Restore 2.0 mana on each hit.", "每次命中恢復 2.0 法力。", new(ManaOnHit: 2f)),
        new("draining", "Restore 3.0 stamina on each hit.", "每次命中恢復 3.0 體力。", new(StaminaOnHit: 3f)),
        new("balanced", "Flat damage +3.", "固定傷害 +3。", new(FlatDamage: 3f)),
    };

    // Curses trade a defensive or resource penalty for increased weapon power.
    private static readonly Definition[] Curses =
    {
        new("blood_price", "Adds 12 base damage. Take 20% more damage.", "武器基礎傷害 +12。受到傷害 +20%。", new(FlatDamage: 12f, DamageTakenMultiplier: 1.2f), true),
        new("lead_weight", "Doubles the preceding affix. Dodge stamina cost +35%.", "前一詞綴的效果加倍。閃避體力消耗 +35%。", new(DodgeCostMultiplier: 1.35f), true),
        new("hollowing", "Doubles the following affix. Stamina recovery -30%.", "後一詞綴的效果加倍。體力恢復 -30%。", new(StaminaRecoveryMultiplier: .7f), true),
    };

    private static readonly WeaponBaseDefinition[] Bases =
    {
        new("Ironbound Blade", 17f, "sword", 1, 1, 2), new("Moonlit Blade", 16f, "sword", 1, 1, 2),
        new("Ashen Blade", 16.5f, "sword", 1, 1, 2), new("Wayfarer Blade", 15f, "sword", 1, 1, 2),
        new("Deepstone Blade", 18f, "sword", 1, 1, 2), new("Stormworn Blade", 16f, "sword", 1, 1, 2),
        new("Ratfang Dagger", 13f, "dagger", 1, 1, 1),
        new("Wayfarer Staff", 18f, "staff", 2, 1, 3),
        new("Deepstone Greatsword", 22f, "greatsword", 2, 2, 3),
    };

    private static readonly Dictionary<string, Definition> ById = Helpful.Concat(Curses).ToDictionary(x => x.Id, StringComparer.Ordinal);

    internal static IEnumerable<WeaponBaseDefinition> BaseDefinitions => Bases;
    internal static IEnumerable<string> AffixIds => ById.Keys;
    internal static int HelpfulCount(int floor) => floor < 2 ? 1 : floor < 5 ? 2 : 3;
    internal static double CurseChance(int floor) => floor < 2 ? 0 : Math.Min(.12 + (floor - 2) * .04, .36);

    /// <summary>Rolls 1-3 distinct helpful affixes by floor, with at most one curse from floor 2 onward.</summary>
    public static WeaponRoll Roll(Random rng, int floor)
    {
        ArgumentNullException.ThrowIfNull(rng);
        int tier = Math.Clamp(floor, 0, 20);
        var pool = Helpful.ToList();
        var chosen = new List<string>();
        int count = HelpfulCount(tier);
        for (int i = 0; i < count; i++)
        {
            int index = rng.Next(pool.Count);
            chosen.Add(pool[index].Id);
            pool.RemoveAt(index);
        }

        // Curse odds rise from 12% on floor 2 to 36% at floor 8+.
        if (tier >= 2 && rng.NextDouble() < CurseChance(tier))
        {
            int target = rng.Next(chosen.Count);
            string curse = Curses[rng.Next(Curses.Length)].Id;
            chosen.Insert(curse == "hollowing" ? target : target + 1, curse);
        }

        return new WeaponRoll(RollBase(rng, tier).Name, chosen.ToArray());
    }

    private static WeaponBaseDefinition RollBase(Random rng, int floor)
    {
        double roll = rng.NextDouble();
        double total = Bases.Sum(x => BaseWeight(x, floor));
        double cursor = roll * total;
        foreach (WeaponBaseDefinition candidate in Bases)
        {
            cursor -= BaseWeight(candidate, floor);
            if (cursor <= 0) return candidate;
        }
        return Bases[^1];
    }

    private static double BaseWeight(WeaponBaseDefinition definition, int floor) => definition.Kind switch
    {
        "dagger" => floor < 2 ? 1.0 : floor < 5 ? 1.4 : 1.8,
        "sword" => floor < 2 ? 5.0 : floor < 5 ? 4.5 : 3.5,
        "staff" => floor < 2 ? .25 : floor < 5 ? 1.1 : 1.6,
        "greatsword" => floor < 2 ? .1 : floor < 5 ? .8 : 1.7,
        _ => 1,
    };

    public static float BaseDamage(string baseName) =>
        Bases.FirstOrDefault(x => string.Equals(x.Name, baseName, StringComparison.Ordinal)).Damage;

    public static WeaponBaseDefinition? DefinitionFor(string baseName)
    {
        foreach (WeaponBaseDefinition definition in Bases)
            if (string.Equals(definition.Name, baseName, StringComparison.Ordinal)) return definition;
        return null;
    }

    /// <summary>Resolves the weapon definition for either a base name or rolled item identifier.</summary>
    public static WeaponBaseDefinition? GetWeaponBase(string itemOrBaseName) => DefinitionFor(itemOrBaseName);

    public static bool IsCurse(string id) => id is not null && ById.TryGetValue(id, out Definition? d) && d.Curse;

    public static string Name(string id, bool chinese)
    {
        if (id is null || !ById.TryGetValue(id, out Definition? def)) return id ?? (chinese ? "未知" : "Unknown");
        if (chinese)
        {
            return id switch
            {
                "keen" => "銳利", "heavy" => "重擊", "vital" => "生機", "surefoot" => "輕身",
                "ember" => "火焰", "tempered" => "淬鍊", "quickened" => "迅捷", "leeching" => "汲魔",
                "draining" => "汲力", "balanced" => "均衡", "blood_price" => "血契",
                "lead_weight" => "鉛重", "hollowing" => "空蝕", _ => def.Id
            };
        }
        return id switch
        {
            "keen" => "Keen", "heavy" => "Heavy", "vital" => "Vital", "surefoot" => "Surefoot",
            "ember" => "Ember", "tempered" => "Tempered", "quickened" => "Quickened", "leeching" => "Leeching",
            "draining" => "Draining", "balanced" => "Balanced", "blood_price" => "Blood Price",
            "lead_weight" => "Lead Weight", "hollowing" => "Hollowing", _ => def.Id
        };
    }

    public static string DescribeAt(WeaponRoll roll, int index, bool chinese)
    {
        string[] ids = roll.Affixes;
        if (index < 0 || index >= ids.Length) return chinese ? "詞綴位置無效。" : "Invalid affix index.";
        string id = ids[index];
        if (id == "lead_weight" && index > 0 && ById.TryGetValue(ids[index - 1], out Definition? prev) && !prev.Curse)
            return CurseNeighborText(ids[index - 1], chinese, previous: true);
        if (id == "hollowing" && index + 1 < ids.Length && ById.TryGetValue(ids[index + 1], out Definition? next) && !next.Curse)
            return CurseNeighborText(ids[index + 1], chinese, previous: false);
        return Describe(id, chinese);
    }

    private static string CurseNeighborText(string neighborId, bool chinese, bool previous)
    {
        WeaponBonuses b = Amplify(ById[neighborId].Bonus);
        string name = Name(neighborId, chinese);
        string effects = BonusEffects(b, chinese);
        return chinese
            ? $"{(previous ? "前一" : "後一")}詞綴「{name}」加倍（{effects}）。{(previous ? "閃避體力消耗 +35%。" : "體力恢復 -30%。")}"
            : $"Doubles {name}, the {(previous ? "preceding" : "following")} affix ({effects}). {(previous ? "Dodge stamina cost +35%." : "Stamina recovery -30%.")}";
    }

    private static string BonusEffects(WeaponBonuses b, bool chinese)
    {
        if (chinese)
        {
            var parts = new List<string>();
            if (b.FlatDamage != 0) parts.Add($"固定傷害 +{b.FlatDamage:0.##}");
            if (b.DamageMultiplier != 1) parts.Add($"傷害 {(b.DamageMultiplier - 1) * 100:+0.##;-0.##}%");
            if (b.CriticalChance != 0) parts.Add($"暴擊率 +{b.CriticalChance * 100:0.##} 個百分點");
            if (b.LifeOnHit != 0) parts.Add($"每次命中恢復 {b.LifeOnHit:0.##} 生命");
            if (b.StaminaOnHit != 0) parts.Add($"每次命中恢復 {b.StaminaOnHit:0.##} 體力");
            if (b.ManaOnHit != 0) parts.Add($"每次命中恢復 {b.ManaOnHit:0.##} 法力");
            if (b.EmberDamage != 0) parts.Add($"F 火焰脈衝傷害 +{b.EmberDamage:0.##}");
            if (b.DamageTakenMultiplier != 1) parts.Add($"受到傷害 {(b.DamageTakenMultiplier - 1) * 100:+0.##;-0.##}%");
            if (b.DodgeCostMultiplier != 1) parts.Add($"閃避體力消耗 {(b.DodgeCostMultiplier - 1) * 100:+0.##;-0.##}%");
            if (b.StaminaRecoveryMultiplier != 1) parts.Add($"體力恢復 {(b.StaminaRecoveryMultiplier - 1) * 100:+0.##;-0.##}%");
            return string.Join("、", parts);
        }
        var en = new List<string>();
        if (b.FlatDamage != 0) en.Add($"flat damage +{b.FlatDamage:0.##}");
        if (b.DamageMultiplier != 1) en.Add($"damage {(b.DamageMultiplier - 1) * 100:+0.##;-0.##}%");
        if (b.CriticalChance != 0) en.Add($"critical chance +{b.CriticalChance * 100:0.##} percentage points");
        if (b.LifeOnHit != 0) en.Add($"life on hit +{b.LifeOnHit:0.##}");
        if (b.StaminaOnHit != 0) en.Add($"stamina on hit +{b.StaminaOnHit:0.##}");
        if (b.ManaOnHit != 0) en.Add($"mana on hit +{b.ManaOnHit:0.##}");
        if (b.EmberDamage != 0) en.Add($"F Ember Pulse damage +{b.EmberDamage:0.##}");
        if (b.DamageTakenMultiplier != 1) en.Add($"damage taken {(b.DamageTakenMultiplier - 1) * 100:+0.##;-0.##}%");
        if (b.DodgeCostMultiplier != 1) en.Add($"dodge stamina cost {(b.DodgeCostMultiplier - 1) * 100:+0.##;-0.##}%");
        if (b.StaminaRecoveryMultiplier != 1) en.Add($"stamina recovery {(b.StaminaRecoveryMultiplier - 1) * 100:+0.##;-0.##}%");
        return string.Join(", ", en);
    }

    private static WeaponBonuses Amplify(WeaponBonuses b) => new(
        FlatDamage: b.FlatDamage * 2, DamageMultiplier: 1 + (b.DamageMultiplier - 1) * 2,
        CriticalChance: b.CriticalChance * 2, LifeOnHit: b.LifeOnHit * 2, StaminaOnHit: b.StaminaOnHit * 2,
        ManaOnHit: b.ManaOnHit * 2, EmberDamage: b.EmberDamage * 2,
        DamageTakenMultiplier: 1 + (b.DamageTakenMultiplier - 1) * 2,
        DodgeCostMultiplier: 1 + (b.DodgeCostMultiplier - 1) * 2,
        StaminaRecoveryMultiplier: 1 + (b.StaminaRecoveryMultiplier - 1) * 2);

    /// <summary>Returns an exact-effect tooltip for a stable affix ID; unknown IDs are reported verbatim.</summary>
    public static string Describe(string affix, bool chinese)
    {
        if (affix is null || !ById.TryGetValue(affix, out Definition? def))
            return chinese ? $"未知詞綴 {affix ?? "(null)"}" : $"Unknown affix {affix ?? "(null)"}";
        return chinese ? def.Chinese : def.English;
    }

    public static WeaponBonuses Evaluate(WeaponRoll roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        WeaponBonuses total = new(FlatDamage: 0);
        string[] ids = roll.Affixes;
        for (int i = 0; i < ids.Length; i++)
        {
            if (ids[i] is not { } id || !ById.TryGetValue(id, out Definition? definition)) continue;
            bool amplified = !definition.Curse
                && ((i > 0 && ids[i - 1] == "hollowing") || (i + 1 < ids.Length && ids[i + 1] == "lead_weight"));
            var bonus = amplified ? Amplify(definition.Bonus) : definition.Bonus;
            total = new WeaponBonuses(
                FlatDamage: total.FlatDamage + bonus.FlatDamage,
                DamageMultiplier: total.DamageMultiplier * bonus.DamageMultiplier,
                CriticalChance: total.CriticalChance + bonus.CriticalChance,
                LifeOnHit: total.LifeOnHit + bonus.LifeOnHit,
                StaminaOnHit: total.StaminaOnHit + bonus.StaminaOnHit,
                ManaOnHit: total.ManaOnHit + bonus.ManaOnHit,
                EmberDamage: total.EmberDamage + bonus.EmberDamage,
                DamageTakenMultiplier: total.DamageTakenMultiplier * bonus.DamageTakenMultiplier,
                DodgeCostMultiplier: total.DodgeCostMultiplier * bonus.DodgeCostMultiplier,
                StaminaRecoveryMultiplier: total.StaminaRecoveryMultiplier * bonus.StaminaRecoveryMultiplier);
        }
        return total;
    }
}
