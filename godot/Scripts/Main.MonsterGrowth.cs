using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AbyssalLegacy.Application;
using AbyssalLegacy.Combat;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    // Only surviving creatures with confirmed kills need a save record.
    private sealed record MonsterMemory(string Identity, string Species, int Floor, int Seed, MonsterSpeciesBase Baseline, MonsterEffort Effort);
    private sealed record MonsterRuntime(string Key, MonsterMemory Birth, MonsterIndividual Individual);
    private readonly Dictionary<string, MonsterMemory> _monsterMemory = new(StringComparer.Ordinal);
    private readonly Dictionary<EnemyCombatant, MonsterRuntime> _liveMonsterGrowth = new();
    private readonly Dictionary<Node, (HealthComponent Health, HealthComponent.DiedEventHandler OnDeath)> _killableNpcWatches = new();
    private const int MaxNormalFloorEnemies = 50;
    // Old saves use slots 50 and up for trained survivors from ambushes.
    private const int FirstReinforcementSlot = 10000;
    private const int MaxFloorReinforcements = 60;

    private static bool IsReinforcementSlot(int slot) =>
        slot is >= FirstReinforcementSlot and < FirstReinforcementSlot + MaxFloorReinforcements;

    private static bool IsRegularEnemySlot(int slot) =>
        slot is >= 0 and < MaxNormalFloorEnemies || IsReinforcementSlot(slot);

    private static float DungeonEnemyBaseHealth(int floor) => floor switch { 1 => 32, 2 => 42, 3 => 48, _ => 60 };

    private void RegisterMonster(EnemyCombatant enemy, string key, string species, int floor, int seed, string? faction = null)
    {
        if (enemy.GetNodeOrNull<HealthComponent>("Health") is not { } health) return;
        if (floor is >= 1 and <= 4)
            enemy.ConfigureDungeonHunting(EnemyNoticeRange(floor));
        var baseline = SpeciesBaseline(species, enemy, health);
        var birth = _monsterMemory.GetValueOrDefault(key) ?? new MonsterMemory(key, species, floor, seed, baseline, default);
        var individual = MonsterProgression.Create(birth.Identity, unchecked((ulong)(uint)birth.Seed), birth.Floor);
        var runtime = new MonsterRuntime(key, birth, individual);
        _liveMonsterGrowth.Add(enemy, runtime);
        enemy.TreeExited += () => _liveMonsterGrowth.Remove(enemy);
        enemy.TreeEntered += () => _liveMonsterGrowth[enemy] = runtime;
        ApplyMonsterGrowth(enemy, runtime, birth.Effort);
        if (enemy.TargetGroup == "player" && species != "jade_colossus")
            RegisterMonsterRival(enemy, faction ?? species switch
            {
                "goblin_archer" or "goblin_captain" => "goblin",
                "skeleton_archer" or "skeleton_warrior" or "tomb_guardian" => "undead",
                "giant_rat" => "rat",
                "cave_spider" => "spider",
                "cave_bat" or "elder_bat" => "bat",
                _ => species,
            });
    }

    private bool AwardMonsterKill(Node? killer, MonsterVictimRole victim)
    {
        if (killer is not EnemyCombatant monster
            || !_liveMonsterGrowth.TryGetValue(monster, out var runtime)
            || monster.GetNodeOrNull<HealthComponent>("Health") is not { IsDead: false }) return false;

        var memory = _monsterMemory.GetValueOrDefault(runtime.Key) ?? runtime.Birth;
        var individual = MonsterProgression.AwardKill(runtime.Individual with { Effort = memory.Effort }, victim);
        memory = memory with { Effort = individual.Effort };
        _monsterMemory[runtime.Key] = memory;
        ApplyMonsterGrowth(monster, runtime, memory.Effort);
        return true;
    }

    private void WatchKillableNpc(Node node)
    {
        if (node is not Node2D npc || !node.IsInGroup("killable_npc") || node is EnemyCombatant or PlayerCombatController
            || (node.GetNodeOrNull<HealthComponent>("Health") ?? node.GetNodeOrNull<HealthComponent>("HealthComponent")) is not { } health)
            return;
        HealthComponent.DiedEventHandler onDeath = killer =>
        {
            if (AwardMonsterKill(killer, MonsterVictimRole.KillableNpc)) RequestSnapshot();
        };
        _killableNpcWatches.Add(node, (health, onDeath));
        health.Died += onDeath;
        RegisterKillableNpc(npc, npc.GetMeta("combat_faction", "npc").AsString());
    }

    private void UnwatchKillableNpc(Node node)
    {
        if (node is Node2D npc && _killableNpcWatches.ContainsKey(node)) _rivalParticipants.Remove(npc);
        if (_killableNpcWatches.Remove(node, out var watch) && IsInstanceValid(watch.Health))
            watch.Health.Died -= watch.OnDeath;
    }

    private void HandleMonsterDeath(Node2D enemy, Node? killer)
    {
        if (enemy is not EnemyCombatant monster || !_liveMonsterGrowth.TryGetValue(monster, out var runtime)) return;
        _monsterMemory.Remove(runtime.Key);
        if (killer != monster) AwardMonsterKill(killer, MonsterVictimRole.HostileMonster);
    }

    private static void ApplyMonsterGrowth(EnemyCombatant enemy, MonsterRuntime runtime, MonsterEffort effort)
    {
        var stats = MonsterProgression.Calculate(runtime.Birth.Baseline, runtime.Individual with { Effort = effort });

        enemy.SetMeta("monster_level", stats.Level);
        enemy.SetMeta("monster_kills", effort.Kills);
        enemy.SetMeta("monster_prefix_en", stats.PrefixEn);
        enemy.SetMeta("monster_prefix_zh", stats.PrefixZh);
        if (enemy is AbyssalGuardian guardian) guardian.SetProgressionCombatStats(stats.Damage, stats.Speed);
        else
        {
            enemy.AttackDamage = stats.Damage;
            enemy.MoveSpeed = stats.Speed;
        }

        if (runtime.Birth.Species == "giant_rat") enemy.ConfigureRatBiteContact(stats.Damage, .8f);
        else if (enemy.HasNode("ContactAura")) enemy.ConfigureContactDamage(stats.Damage * .52f, .9f);

        if (enemy.GetNodeOrNull<HealthComponent>("Health") is { } health)
        {
            health.DamageReduction = stats.Defense;
            health.Restore(health.Ratio * stats.MaxHealth, stats.MaxHealth);
        }
    }

    private string MonsterDisplayName(Node2D actor, string name)
    {
        if (!actor.HasMeta("monster_level")) return name;
        int level = actor.GetMeta("monster_level").AsInt32();
        string en = actor.GetMeta("monster_prefix_en").AsString();
        string zh = actor.GetMeta("monster_prefix_zh").AsString();
        string englishName = en.Length == 0 ? name : $"{en} {name}";
        return Bilingual($"Lv. {level} · {englishName}", $"等級 {level}・{zh}{name}");
    }

    private static MonsterSpeciesBase SpeciesBaseline(string species, EnemyCombatant enemy, HealthComponent health)
    {
        // The encounter supplies its loadout (including elite modifiers), and these
        // species values give each creature a consistent stat distribution.
        var (life, attack, speed, defense) = species switch
        {
            "giant_rat" => (.96f, 1f, 1.08f, 0f),
            "cave_spider" => (.94f, 1.06f, 1.1f, .01f),
            "cave_bat" => (.84f, .90f, 1.17f, 0f),
            "elder_bat" => (1.42f, 1.34f, .83f, .06f),
            "amber_slime" => (1.08f, 1f, 1f, .02f),
            "stone_gargoyle" => (1.03f, 1f, 1f, .06f),
            "basilisk" => (1.06f, 1f, 1f, .035f),
            "cave_troll" => (1.48f, 1f, 1f, .045f),
            "will_o_wisp" => (.76f, 1f, 1f, .015f),
            "harpy" => (.91f, 1f, 1.03f, .02f),
            "giant_burrower" => (1.17f, 1.06f, .91f, .04f),
            "mimic" => (1.08f, 1.04f, .88f, .03f),
            "goblin_archer" => (.95f, 1.02f, 1.02f, 0f),
            "goblin_captain" => (1.11f, 1.08f, 1f, .03f),
            "skeleton_archer" => (.98f, 1.04f, .98f, .02f),
            "skeleton_warrior" => (1.08f, 1.05f, .94f, .04f),
            "tomb_guardian" => (1.16f, 1.11f, .95f, .06f),
            "jade_colossus" => (1.08f, 1.1f, 1f, .06f),
            _ => (1f, 1f, 1f, 0f),
        };
        return new(health.MaxHealth * life, enemy.AttackDamage * attack, enemy.MoveSpeed * speed, health.DamageReduction + defense);
    }

    private string CaptureMonsterEffort() => JsonSerializer.Serialize(_monsterMemory);

    private void RestoreMonsterEffort(string json)
    {
        _monsterMemory.Clear();
        try
        {
            if (JsonSerializer.Deserialize<Dictionary<string, MonsterMemory>>(json) is not { } saved) return;
            string surfacePrefix = $"surface:{SurfaceState.Seed}:";
            foreach (var (id, memory) in saved)
            {
                if (memory is null || string.IsNullOrWhiteSpace(memory.Identity) || string.IsNullOrWhiteSpace(memory.Species)
                    || memory.Floor is < 0 or > MaxFloor || memory.Effort.Kills <= 0
                    || memory.Baseline.Health <= 0 || memory.Baseline.Damage <= 0 || memory.Baseline.Speed <= 0) continue;
                if (memory.Floor == 0 && !id.StartsWith(surfacePrefix, StringComparison.Ordinal)) continue;
                _monsterMemory.Add(id, memory);
            }
        }
        catch (JsonException)
        {
            GD.PushWarning("Skipped unreadable monster effort records.");
        }
    }

    private void ForgetDungeonMonsters()
    {
        foreach (string id in _monsterMemory.Where(entry => entry.Value.Floor > 0).Select(entry => entry.Key).ToArray())
            _monsterMemory.Remove(id);
    }

    private void CarryTrainedMonsters(int floor, int oldGeneration, int newGeneration)
    {
        string oldPrefix = $"enemy-{floor}-{oldGeneration}-";
        string newPrefix = $"enemy-{floor}-{newGeneration}-";
        foreach (string id in _monsterMemory.Keys.Where(id => id.StartsWith(oldPrefix, StringComparison.Ordinal)).ToArray())
        {
            _monsterMemory.Remove(id, out var survivor);
            _monsterMemory.Add(newPrefix + id[oldPrefix.Length..], survivor!);
        }
        RelocateTrainedAmbushes(floor, oldGeneration, newPrefix);
        if (_monsterMemory.Remove($"guardian-{floor}-{oldGeneration}", out var guardian))
            _monsterMemory.Add($"guardian-{floor}-{newGeneration}", guardian);
    }

    private void RelocateTrainedAmbushes(int floor, int generation, string enemyPrefix)
    {
        // A used event chest cannot spawn the ambush a second time. Surviving
        // veterans return as independent encounters and retain their birth rolls.
        string ambushPrefix = $"dungeon-ambush-dungeon-event-{floor}-{generation}-";
        int slot = MaxNormalFloorEnemies;
        foreach (string id in _monsterMemory.Keys.Where(id => id.StartsWith(ambushPrefix, StringComparison.Ordinal))
            .OrderBy(id => id, StringComparer.Ordinal).ToArray())
        {
            while (IsReinforcementSlot(slot) || _monsterMemory.ContainsKey(enemyPrefix + slot)
                || _deadEnemyIds.Contains(enemyPrefix + slot)) slot++;
            _monsterMemory.Remove(id, out var veteran);
            _monsterMemory.Add(enemyPrefix + slot, veteran!);
        }
    }

    private IEnumerable<int> ReturningMonsterSlots(string prefix, int normalCount)
    {
        foreach (string id in _monsterMemory.Keys.OrderBy(id => id, StringComparer.Ordinal))
            if (id.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(id.AsSpan(prefix.Length), out int slot)
                && slot >= normalCount)
                yield return slot;
    }
}
