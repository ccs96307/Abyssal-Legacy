using System;

namespace AbyssalLegacy.Application;

/// <summary>Species tuning supplied by the encounter/spawn table. Defense is damage reduction, 0..0.95.</summary>
public readonly record struct MonsterSpeciesBase(float Health, float Damage, float Speed, float Defense = 0f);

/// <summary>Persistent, unbounded (up to safe integer storage) individual effort.</summary>
public readonly record struct MonsterEffort(int Vitality, int Ferocity, int Agility, int Armor, int Kills);

/// <summary>Deterministic individual identity and rolled attributes. Persist this alongside the encounter.</summary>
public readonly record struct MonsterIndividual(
    string Id,
    ulong SpawnSeed,
    int Floor,
    int Level,
    byte HealthIv,
    byte DamageIv,
    byte SpeedIv,
    byte DefenseIv,
    MonsterEffort Effort);

/// <summary>Derived combat values. Prefix strings are empty until the first kill.</summary>
public readonly record struct MonsterStats(
    int Level,
    float MaxHealth,
    float Damage,
    float Speed,
    float Defense,
    string PrefixEn,
    string PrefixZh);

public enum MonsterVictimRole
{
    Player,
    KillableNpc,
    HostileMonster
}

/// <summary>
/// Deterministic campaign progression. The formulas intentionally use slow logarithmic effort gains:
/// every kill matters, but long-lived monsters do not grow linearly without bound.
/// </summary>
public static class MonsterProgression
{
    private const int MaxStoredEffort = int.MaxValue / 4;

    /// <summary>Rolls a stable level in the five-level band belonging to this floor (floor 1: 1–5).</summary>
    public static MonsterIndividual Create(string id, ulong seed, int floor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        floor = Math.Max(1, floor);
        ulong key = Mix(seed ^ StableStringHash(id) ^ ((ulong)(uint)floor * 0x9E3779B97F4A7C15UL));
        int level = checked((floor - 1) * 5 + (int)(key % 5UL) + 1);
        ulong ivs = Mix(key ^ 0xD1B54A32D192ED03UL);
        return new MonsterIndividual(
            id, seed, floor, level,
            (byte)(ivs & 15), (byte)((ivs >> 8) & 15),
            (byte)((ivs >> 16) & 15), (byte)((ivs >> 24) & 15),
            new MonsterEffort(0, 0, 0, 0, 0));
    }

    /// <summary>Returns an immutable individual with one kill's effort applied.</summary>
    public static MonsterIndividual AwardKill(MonsterIndividual killer, MonsterVictimRole victimRole)
    {
        var effort = killer.Effort;
        int vitality = Increment(effort.Vitality);
        int ferocity = Increment(effort.Ferocity);
        int agility = effort.Agility;
        int armor = effort.Armor;
        switch (victimRole)
        {
            case MonsterVictimRole.Player:
                ferocity = Increment(ferocity);
                break;
            case MonsterVictimRole.KillableNpc:
                agility = Increment(agility);
                break;
            case MonsterVictimRole.HostileMonster:
                armor = Increment(armor);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(victimRole));
        }

        return killer with
        {
            Effort = new MonsterEffort(vitality, ferocity, agility, armor, Increment(effort.Kills))
        };
    }

    /// <summary>Calculates combat stats from immutable species and individual data.</summary>
    public static MonsterStats Calculate(MonsterSpeciesBase species, MonsterIndividual monster)
    {
        int level = Math.Max(1, monster.Level);
        var ev = monster.Effort;
        float levelSteps = level - 1;

        // Each IV contributes a bounded +/- 7.5% species variation, without making low-level rolls extreme.
        float healthIv = IvMultiplier(monster.HealthIv);
        // A narrower damage IV keeps even a level-one low roll at least 20% above legacy damage.
        float damageIv = 0.96f + (Math.Min((int)monster.DamageIv, 15) / 15f) * 0.08f;
        float speedIv = IvMultiplier(monster.SpeedIv);
        float defenseIv = IvMultiplier(monster.DefenseIv);

        // Level-one attack starts at a 25% uplift before the damage IV is applied.
        float healthScale = 1.18f + 0.045f * levelSteps + 0.018f * LogEffort(ev.Vitality);
        float damageScale = 1.25f + 0.065f * levelSteps + 0.028f * LogEffort(ev.Ferocity);
        float speedScale = 1f + 0.012f * levelSteps + 0.008f * LogEffort(ev.Agility);
        float baseHealth = Math.Max(1f, species.Health);
        float baseDamage = Math.Max(1f, species.Damage);
        float baseSpeed = Math.Max(1f, species.Speed);

        // Defense is a ratio, not a flat armor value. Level and effort improve it slowly and safely.
        float defense = Math.Clamp(
            species.Defense * defenseIv + 0.0015f * levelSteps + 0.006f * LogEffort(ev.Armor),
            0f, 0.90f);

        var prefix = PrefixForKills(ev.Kills);
        return new MonsterStats(
            level,
            Math.Max(1f, baseHealth * healthScale * healthIv),
            Math.Max(1f, baseDamage * damageScale * damageIv),
            Math.Max(1f, baseSpeed * speedScale * speedIv),
            defense,
            prefix.En,
            prefix.Zh);
    }

    private static (string En, string Zh) PrefixForKills(int kills) => kills switch
    {
        >= 18 => ("Dreadforged", "災厄"),
        >= 8 => ("Blooded", "浴血"),
        >= 3 => ("Seasoned", "老練"),
        >= 1 => ("Awakened", "覺醒"),
        _ => (string.Empty, string.Empty)
    };

    private static int Increment(int value) => value >= MaxStoredEffort ? MaxStoredEffort : Math.Max(0, value) + 1;

    private static float LogEffort(int points) => MathF.Log(1f + Math.Max(0, points));

    private static float IvMultiplier(byte iv) => 0.925f + (Math.Min((int)iv, 15) / 15f) * 0.15f;

    private static ulong StableStringHash(string value)
    {
        // FNV-1a over UTF-16 code units; unlike string.GetHashCode this is stable across processes.
        ulong hash = 14695981039346656037UL;
        foreach (char c in value)
        {
            hash ^= c;
            hash *= 1099511628211UL;
        }
        return hash;
    }

    private static ulong Mix(ulong value)
    {
        value += 0x9E3779B97F4A7C15UL;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
