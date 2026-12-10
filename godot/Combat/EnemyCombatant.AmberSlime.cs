using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    public const string AmberRipplePattern = "amber_ripple";
    public const float AmberRippleStartRadius = 14f;
    public const float AmberRippleEndRadius = 82f;
    public const float AmberRippleDuration = .62f;
    private const float AmberRipplePlayerRadius = 8f;
    private float _amberRippleElapsed;
    private float _amberRipplePreviousRadius;
    private Vector2 _amberRippleOrigin;
    private Node2D? _amberRippleTarget;
    private bool _amberRippleActive;
    private bool _amberRippleHit;

    public bool IsAmberRippleActive => _amberRippleActive;
    public float AmberRippleProgress => _amberRippleActive
        ? Mathf.Clamp(_amberRippleElapsed / AmberRippleDuration, 0f, 1f) : 0f;

    private void ConfigureAmberSlime()
    {
        Archetype = AttackArchetype.Melee;
        AttackPattern = AmberRipplePattern;
        AttackRange = 43f;
        AttackRadius = AmberRippleEndRadius;
        MoveSpeed = 30f;
        AttackDamage = 8f;
        TelegraphDuration = .85f;
        RecoveryDuration = .48f;
        Cooldown = .45f;
        CanBeKnockedBack = true;
        KnockbackSpeed = 105f;
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { } collider)
            collider.Shape = new CircleShape2D { Radius = 12f };
    }

    private bool StartAmberRipple()
    {
        if (AttackPattern != AmberRipplePattern) return false;
        _amberRippleOrigin = GlobalPosition;
        _amberRippleElapsed = 0;
        _amberRipplePreviousRadius = AmberRippleStartRadius;
        _amberRippleTarget = Target is not null && GodotObject.IsInstanceValid(Target) ? Target : null;
        _amberRippleHit = false;
        _amberRippleActive = true;
        State = CombatState.Recovery;
        StateTimer = RecoveryDuration;
        CooldownTimer = Cooldown;
        return true;
    }

    private bool TickAmberRipple(float delta)
    {
        if (!_amberRippleActive) return false;
        Velocity = Vector2.Zero;
        _amberRippleElapsed = Mathf.Min(AmberRippleDuration, _amberRippleElapsed + delta);
        float currentRadius = Mathf.Lerp(AmberRippleStartRadius, AmberRippleEndRadius,
            _amberRippleElapsed / AmberRippleDuration);

        if (!_amberRippleHit && _amberRippleTarget is { } target && GodotObject.IsInstanceValid(target)
            && IsLivingTarget(target))
        {
            float distance = _amberRippleOrigin.DistanceTo(target.GlobalPosition) / Mathf.Max(.001f, WorldUnit);
            bool crossed = distance + AmberRipplePlayerRadius >= _amberRipplePreviousRadius
                && distance - AmberRipplePlayerRadius <= currentRadius;
            bool protectedByDodge = target is PlayerCombatController { IsInvulnerable: true };
            if (crossed && !protectedByDodge && HasLineOfSight(target.GlobalPosition))
            {
                var health = target.GetNodeOrNull<HealthComponent>("Health")
                    ?? target.GetNodeOrNull<HealthComponent>("HealthComponent");
                if (health?.ApplyDamage(new DamageInfo(this, AttackDamage, AmberRipplePattern, Origin: _amberRippleOrigin)) > 0)
                {
                    _amberRippleHit = true;
                    if (target is PlayerCombatController player) player.ReceiveEnemyImpact(_amberRippleOrigin, 68f, .1f);
                }
            }
        }

        _amberRipplePreviousRadius = currentRadius;
        if (_amberRippleElapsed < AmberRippleDuration) return true;

        _amberRippleActive = false;
        _amberRippleTarget = null;
        EmitSignal(SignalName.AttackResolved, _amberRippleHit, _amberRippleOrigin, AmberRipplePattern);
        return true;
    }

    private void ClearAmberRipple()
    {
        _amberRippleActive = false;
        _amberRippleTarget = null;
        _amberRippleHit = false;
    }
}
