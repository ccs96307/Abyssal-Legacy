using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    /// <summary>Adds a modest, clearly readable touch threat to selected creatures.</summary>
    public void ConfigureContactDamage(float damage, float interval)
    {
        if (GetNodeOrNull<EnemyContactAura>("ContactAura") is not null) return;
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
