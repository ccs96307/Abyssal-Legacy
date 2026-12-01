using System;

namespace AbyssalLegacy;

internal static class HeroStats
{
    public const int StartingAttribute = 10;
    public const int PointsPerLevel = 5;
    public const float LifePerVitality = 4;
    public const float EmberCost = 16;
    public const float EmberRadius = 92;
    public const float EmberCooldown = .85f;
    public const float DraughtRecovery = 34f;

    public static float AttackDamage(float weaponDamage, int strength) =>
        Math.Max(1, weaponDamage + (strength - StartingAttribute) * 0.8f);

    public static float CriticalChance(int dexterity) =>
        Math.Clamp((dexterity - StartingAttribute) * 0.018f, 0, 0.4f);

    public static float DodgeCost(int dexterity) =>
        Math.Clamp(22f - (dexterity - StartingAttribute) * 0.45f, 10f, 26f);

    public static float Stamina(int vitality) => Math.Max(32, 60f + (vitality - StartingAttribute) * 2f);
    public static float Mana(int energy) => Math.Max(16, 40f + (energy - StartingAttribute) * 3f);
    public static float EmberDamage(int energy, int level) =>
        Math.Max(1, 18f + energy - StartingAttribute + (level - 1) * 2f);
}
