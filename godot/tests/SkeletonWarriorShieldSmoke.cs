using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using Godot;

namespace AbyssalLegacy.Tests;

/// <summary>Focused integration probe for directional skeleton shield behavior.</summary>
public partial class SkeletonWarriorShieldSmoke : Node
{
    private EnemyCombatant _enemy = null!;
    private HealthComponent _health = null!;
    private CreatureAnimationComponent _animator = null!;
    private Node2D _attacker = null!;
    private readonly List<string> _damageKinds = [];
    private bool _guardActionObserved;

    public override async void _Ready()
    {
        try
        {
            GD.Seed(24681357);
            await RunProbe();
            GD.Print("Skeleton shield guard passed: directional, probabilistic, armor-scaled, and committed-action checks.");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PushError($"Skeleton shield guard failed: {error}");
            GetTree().Quit(1);
        }
    }

    private async Task RunProbe()
    {
        _enemy = new EnemyCombatant { TargetGroup = "shield_probe_no_target" };
        _health = new HealthComponent { Name = "Health", MaxHealth = 1000, CurrentHealth = 1000 };
        var sprite = new AnimatedSprite2D { Name = "CreatureSprite", TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
        _animator = new CreatureAnimationComponent
        {
            Name = "CreatureAnimator",
            AssetId = "skeleton_warrior",
            TexturePath = "res://Assets/Art/CreaturesV3/skeleton_warrior_actions.png",
            SpritePath = new NodePath("../CreatureSprite"),
        };
        _enemy.AddChild(sprite);
        _enemy.AddChild(_animator);
        _enemy.AddChild(_health);
        AddChild(_enemy);
        _attacker = new Node2D { Name = "ShieldProbeAttacker", Position = new Vector2(0, 24) };
        _attacker.AddChild(new HealthComponent { Name = "Health", MaxHealth = 1000, CurrentHealth = 1000 });
        AddChild(_attacker);
        _health.Damaged += (_, kind, _, _) =>
        {
            _damageKinds.Add(kind);
            if (kind == "shield_blocked") _guardActionObserved |= _animator.PlayAction("guard");
        };
        await PhysicsFrames(2);

        Require(_animator.HasAction("guard"), "guard action is missing from the authored creature atlas");

        // Facing is south by default. A rear attack and a perpendicular flank
        // must pass through with full damage, regardless of random chance.
        _attacker.Position = new Vector2(0, -24);
        float rearDamage = HitAndMeasure(20);
        Require(Mathf.IsEqualApprox(rearDamage, 20), $"rear attack was reduced ({rearDamage})");
        _attacker.Position = new Vector2(-24, 0);
        float flankDamage = HitAndMeasure(20);
        Require(Mathf.IsEqualApprox(flankDamage, 20), $"flank attack was reduced ({flankDamage})");

        _attacker.Position = new Vector2(0, 24);
        int blocks = 0;
        for (int i = 0; i < 48; i++)
        {
            _damageKinds.Clear();
            float damage = HitAndMeasure(20);
            if (_damageKinds.Contains("shield_blocked"))
            {
                blocks++;
                Require(damage < 16, $"base-defense shield reduction was too small ({damage} of 20)");
            }
            await PhysicsFrames(40); // lets the simulation-clock guard cooldown expire
        }
        Require(blocks is >= 4 and <= 24, $"30% frontal guard chance produced an implausible {blocks}/48 blocks");
        Require(_guardActionObserved, "a successful block did not play the raised-shield action");

        float unarmoredBlock = await FindBlockedDamage(damageReduction: 0);
        float armoredBlock = await FindBlockedDamage(damageReduction: 0.5f);
        Require(armoredBlock < unarmoredBlock * 0.5f,
            $"armor did not improve shield mitigation monotonically ({unarmoredBlock} vs {armoredBlock})");

        // A hit during a committed windup must not be turned into a shield pose
        // or cancel the attack. The normal damage callback is allowed to land.
        _enemy.ConfigureAttackArchetype(EnemyCombatant.AttackArchetype.Melee);
        _enemy.TargetGroup = "player";
        _attacker.AddToGroup("player");
        _attacker.Position = new Vector2(0, 24);
        for (int i = 0; i < 20 && !_enemy.IsTelegraphing; i++) await PhysicsFrames(1);
        Require(_enemy.IsTelegraphing, "test actor failed to enter its committed windup");
        _damageKinds.Clear();
        HitAndMeasure(20);
        Require(!_damageKinds.Contains("shield_blocked"), "shield interrupted a committed windup");
        Require(_enemy.IsTelegraphing, "incoming hit canceled the committed windup");

        await PhysicsFrames(48);
        _enemy.ConfigureAttackArchetype(EnemyCombatant.AttackArchetype.Charger);
        for (int i = 0; i < 120 && !_enemy.IsCharging; i++) await PhysicsFrames(1);
        Require(_enemy.IsCharging, "test actor failed to enter its committed charge");
        _damageKinds.Clear();
        HitAndMeasure(20);
        Require(!_damageKinds.Contains("shield_blocked"), "shield interrupted an active charge");
    }

    private async Task<float> FindBlockedDamage(float damageReduction)
    {
        _health.DamageReduction = damageReduction;
        _attacker.Position = new Vector2(0, 24);
        for (int i = 0; i < 80; i++)
        {
            _damageKinds.Clear();
            float damage = HitAndMeasure(40);
            if (_damageKinds.Contains("shield_blocked")) return damage;
            await PhysicsFrames(40);
        }
        throw new InvalidOperationException("failed to observe a frontal shield block in 80 attempts");
    }

    private float HitAndMeasure(float amount)
    {
        _health.Restore(1000, 1000);
        float before = _health.CurrentHealth;
        _health.ApplyDamage(new DamageInfo(_attacker, amount, "physical"));
        return before - _health.CurrentHealth;
    }

    private async Task PhysicsFrames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
