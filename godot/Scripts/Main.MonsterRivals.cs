using System;
using System.Collections.Generic;
using AbyssalLegacy.Combat;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private sealed record RivalParticipant(HealthComponent Health, string Faction);
    private readonly Dictionary<Node2D, RivalParticipant> _rivalParticipants = new();
    private readonly List<(Node2D Actor, RivalParticipant Participant)> _nearbyRivals = new();
    private const float RivalRadius = 230f;
    private float _rivalTargetRefresh;

    private void RegisterMonsterRival(EnemyCombatant enemy, string faction)
    {
        if (enemy.GetNodeOrNull<HealthComponent>("Health") is not { } health) return;
        enemy.ConfigureRivalFaction(faction);
        var participant = new RivalParticipant(health, faction);
        _rivalParticipants[enemy] = participant;
        enemy.TreeEntered += () => _rivalParticipants[enemy] = participant;
        enemy.TreeExited += () => _rivalParticipants.Remove(enemy);
    }

    private void RegisterKillableNpc(Node2D npc, string faction)
    {
        var health = npc.GetNodeOrNull<HealthComponent>("Health") ?? npc.GetNodeOrNull<HealthComponent>("HealthComponent");
        if (health is not null) _rivalParticipants[npc] = new(health, faction.Trim().ToLowerInvariant());
    }

    private void UpdateMonsterRivals(float delta)
    {
        if (_rivalParticipants.Count == 0 || _player is null) return;
        _rivalTargetRefresh -= delta;
        if (_rivalTargetRefresh > 0) return;
        _rivalTargetRefresh = .45f;

        // Limit active rival combat to the player's neighborhood. This keeps
        // unloaded surface actors and distant dungeon encounters out of the fight.
        Vector2 playerPosition = _player.GlobalPosition;
        _nearbyRivals.Clear();
        foreach (var (actor, participant) in _rivalParticipants)
        {
            if (!IsInstanceValid(actor) || !IsInstanceValid(participant.Health) || participant.Health.IsDead) continue;
            if (actor.GlobalPosition.DistanceSquaredTo(playerPosition) <= RivalRadius * RivalRadius)
                _nearbyRivals.Add((actor, participant));
            else if (actor is EnemyCombatant distant)
                distant.AssignRivalTarget(null);
        }

        foreach (var (actor, participant) in _nearbyRivals)
        {
            if (actor is not EnemyCombatant enemy) continue;
            Node2D? chosen = null;
            Vector2 origin = actor.GlobalPosition;
            float bestRange = Math.Min(RivalRadius, enemy.NoticeRange * enemy.WorldUnit);
            float bestDistance = Math.Min(bestRange * bestRange, origin.DistanceSquaredTo(playerPosition));
            foreach (var (candidate, opposing) in _nearbyRivals)
            {
                if (!AreMonsterRivals(participant.Faction, opposing.Faction)) continue;
                float distance = candidate.GlobalPosition.DistanceSquaredTo(origin);
                if (distance >= bestDistance || !enemy.CanSeeRival(candidate.GlobalPosition)) continue;
                chosen = candidate;
                bestDistance = distance;
            }
            enemy.AssignRivalTarget(chosen);
        }
    }

    private static bool AreMonsterRivals(string first, string second)
    {
        if (StringComparer.Ordinal.Compare(first, second) > 0) (first, second) = (second, first);
        return (first, second) switch
        {
            ("bandit", "goblin" or "npc" or "rat" or "spider") => true,
            ("goblin", "npc" or "rat" or "spider" or "undead") => true,
            ("npc", "rat" or "spider" or "undead") => true,
            ("rat", "spider" or "undead") => true,
            _ => false,
        };
    }
}
