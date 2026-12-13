using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy.Application;

internal sealed record HeroWearable(string Name, string ChineseName, string Slot, string Module,
    int Price, int Armor, GearBonuses? Bonuses = null);

internal sealed record HeroOutfit(string Id, string Name, string ChineseName, string Weapon, string? Offhand,
    HeroWearable[] Pieces);

internal static class HeroOutfits
{
    internal static IReadOnlyList<HeroOutfit> Collections { get; } =
    [
        new("ridgewalker", "Ridgewalker", "山徑皮裝", "Ratfang Dagger", "Aegis Buckler",
        [
            new("Ridgewalker Hood", "山徑兜帽", "head", "hood_ridgewalker", 32, 3),
            new("Ridgewalker Armor", "山徑皮甲", "chest", "chest_ridgewalker", 54, 10),
            new("Ridgewalker Gloves", "山徑手套", "hands", "gloves_ridgewalker", 31, 1, new GearBonuses(CriticalChance: .02f)),
            new("Ridgewalker Boots", "山徑長靴", "feet", "boots_ridgewalker", 39, 3, new GearBonuses(DodgeCostMultiplier: .90f)),
        ]),
        new("forgeguard", "Forgeguard", "鑄衛重甲", "Ironbound Blade", "Aegis Buckler",
        [
            new("Forgeguard Helm", "鑄衛頭盔", "head", "helm_forgeguard", 49, 7),
            new("Forgeguard Armor", "鑄衛板甲", "chest", "chest_forgeguard", 83, 18, new GearBonuses(MaxLife: 6)),
            new("Forgeguard Gauntlets", "鑄衛護手", "hands", "gloves_forgeguard", 38, 3),
            new("Forgeguard Greaves", "鑄衛護脛", "feet", "boots_forgeguard", 42, 5, new GearBonuses(DodgeCostMultiplier: 1.08f)),
        ]),
        new("runekeeper", "Runekeeper", "符文祭服", "Wayfarer Staff", null,
        [
            new("Runekeeper Hat", "符文祭帽", "head", "hat_runekeeper", 36, 2, new GearBonuses(MaxMana: 3)),
            new("Runekeeper Robe", "符文長袍", "chest", "chest_runekeeper", 62, 7, new GearBonuses(MaxMana: 8)),
            new("Runekeeper Gloves", "符文手套", "hands", "gloves_runekeeper", 34, 1, new GearBonuses(MaxMana: 3)),
            new("Runekeeper Shoes", "符文便鞋", "feet", "boots_runekeeper", 28, 2, new GearBonuses(StaminaRecovery: .12f)),
        ]),
    ];

    internal static IReadOnlyList<HeroWearable> Pieces { get; } = Collections.SelectMany(set => set.Pieces).ToArray();

    private static readonly Dictionary<string, HeroWearable> ByName = Pieces.ToDictionary(piece => piece.Name, StringComparer.Ordinal);
    private static readonly Dictionary<string, string> EnglishNames =
        Pieces.ToDictionary(piece => piece.ChineseName, piece => piece.Name, StringComparer.Ordinal);

    internal static HeroWearable? Find(string name) => ByName.GetValueOrDefault(name);
    internal static string? EnglishName(string chineseName) => EnglishNames.GetValueOrDefault(chineseName);
}
