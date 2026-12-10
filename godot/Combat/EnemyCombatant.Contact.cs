using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    private const float RatBiteReach = 15f;
    private float _ratBiteDamage;
    private float _ratBiteInterval;
    private bool UsesRatContactBite => _ratBiteDamage > 0;

    public void ConfigureRatBiteContact(float damage, float interval)
    {
        _ratBiteDamage = Mathf.Max(1f, damage);
        _ratBiteInterval = Mathf.Max(.25f, interval);
    }

    private bool TryRatContactBite(Node2D? victim)
    {
        if (!UsesRatContactBite || CooldownTimer > 0 || !IsLivingTarget(victim)) return false;
        var target = victim!;
        Vector2 offset = target.GlobalPosition - GlobalPosition;
        float reach = Units(RatBiteReach);
        if (offset.LengthSquared() > reach * reach || target is PlayerCombatController { IsInvulnerable: true }
            || !HasLineOfSight(target.GlobalPosition)) return false;
        var health = target.GetNodeOrNull<HealthComponent>("Health") ?? target.GetNodeOrNull<HealthComponent>("HealthComponent");
        if (health is null || health.IsDead) return false;

        // Set recovery before emitting damage: the death callback can update this rat's stats.
        AttackDirection = offset.LengthSquared() > .01f ? offset.Normalized() : AttackDirection;
        TelegraphTarget = target.GlobalPosition;
        Velocity = Vector2.Zero;
        State = CombatState.Recovery;
        StateTimer = Mathf.Min(.35f, RecoveryDuration);
        CooldownTimer = _ratBiteInterval;
        const string pattern = "contact_bite";
        EmitSignal(SignalName.AttackCommitted, AttackDirection, pattern);
        bool hit = health.ApplyDamage(new DamageInfo(this, _ratBiteDamage, "bite")) > 0;
        if (hit && target is PlayerCombatController player) player.ReceiveEnemyImpact(GlobalPosition, 72f, .12f);
        EmitSignal(SignalName.AttackResolved, hit, TelegraphTarget, pattern);
        return true;
    }

    /// <summary>Adds a modest, clearly readable touch threat to selected creatures.</summary>
    public void ConfigureContactDamage(float damage, float interval)
    {
        if (GetNodeOrNull<EnemyContactAura>("ContactAura") is { } existing)
        {
            existing.Configure(damage, interval);
            return;
        }
        var aura = new EnemyContactAura
        {
            Name = "ContactAura",
            CollisionLayer = 0,
            CollisionMask = 2,
            Monitoring = true,
            Monitorable = false,
        };
        aura.Configure(damage, interval);
        aura.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 18f } });
        AddChild(aura);
    }
}

public partial class EnemyContactAura : Area2D
{
    private float _damage;
    private float _interval;
    private float _cooldown;

    public void Configure(float damage, float interval)
    {
        _damage = Mathf.Max(1, damage);
        _interval = Mathf.Max(.25f, interval);
    }

    public override void _PhysicsProcess(double delta)
    {
        _cooldown = Mathf.Max(0, _cooldown - (float)delta);
        if (_cooldown > 0) return;
        foreach (var body in GetOverlappingBodies())
        {
            if (body is not PlayerCombatController player || player.IsInvulnerable) continue;
            var health = player.GetNodeOrNull<HealthComponent>("Health");
            if (health is null) continue;
            health.ApplyDamage(new DamageInfo(GetParent(), _damage, "contact"));
            _cooldown = _interval;
            return;
        }
    }
}
