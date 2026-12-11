using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    public const string HarpyFeatherPattern = "harpy_feather";
    public const float HarpyFeatherWindup = .72f;
    public const float HarpyFeatherLength = 176f;
    public const float HarpyFeatherSideOffset = 48f;
    public const float HarpyFeatherRecovery = .52f;
    public const float HarpyFeatherCooldown = .72f;
    public const float HarpyFeatherHitRadius = 14f;

    private bool _isHarpy;
    private Vector2 _harpyOrigin;
    private Vector2 _harpyDirection = Vector2.Left;
    private Node2D? _harpyLockedTarget;
    private HarpyFeather? _activeHarpyFeather;

    public bool IsHarpy => _isHarpy;
    public Vector2 HarpyFeatherOrigin => _harpyOrigin;
    public Vector2 HarpyFeatherDirection => _harpyDirection;
    public float HarpyFeatherWorldLength => Units(HarpyFeatherLength);
    public float HarpyFeatherWorldSideOffset => Units(HarpyFeatherSideOffset);
    internal HarpyFeather? ActiveHarpyFeather => IsHarpyFeatherFlying ? _activeHarpyFeather : null;
    public bool IsHarpyFeatherFlying => _activeHarpyFeather is { } feather
        && GodotObject.IsInstanceValid(feather) && !feather.IsQueuedForDeletion();

    private void ConfigureHarpy()
    {
        _isHarpy = true;
        Archetype = AttackArchetype.Ranged;
        AttackPattern = HarpyFeatherPattern;
        AttackRange = 164f;
        AttackRadius = HarpyFeatherHitRadius;
        TelegraphDuration = HarpyFeatherWindup;
        RecoveryDuration = HarpyFeatherRecovery;
        Cooldown = HarpyFeatherCooldown;
        MoveSpeed = 43f;
        CanBeKnockedBack = true;
        KnockbackSpeed = 100f;
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { } collider)
            collider.Shape = new CircleShape2D { Radius = 10f };
    }

    private void BeginHarpyFeather()
    {
        if (Target is not { } target || !GodotObject.IsInstanceValid(target)) return;
        AttackPattern = HarpyFeatherPattern;
        _harpyLockedTarget = target;
        _harpyOrigin = GlobalPosition + Vector2.Up * Units(8f);
        _harpyDirection = GlobalPosition.DirectionTo(target.GlobalPosition);
        if (_harpyDirection.LengthSquared() < .001f) _harpyDirection = Vector2.Left;
        AttackDirection = _harpyDirection;
        TelegraphTarget = _harpyOrigin + _harpyDirection * HarpyFeatherWorldLength;
        Velocity = Vector2.Zero;
        State = CombatState.Telegraph;
        StateTimer = HarpyFeatherWindup;
        EmitSignal(SignalName.TelegraphStarted, TelegraphTarget, HarpyFeatherWindup, HarpyFeatherPattern);
    }

    private void ResolveHarpyFeather()
    {
        var target = _harpyLockedTarget;
        if (target is null || !IsLivingTarget(target) || GetParent() is not { } host)
        {
            State = CombatState.Recovery;
            StateTimer = HarpyFeatherRecovery;
            CooldownTimer = Cooldown;
            EmitSignal(SignalName.AttackResolved, false, _harpyOrigin, HarpyFeatherPattern);
            return;
        }

        AttackDirection = _harpyDirection;
        State = CombatState.Recovery;
        // Feather owns its full-flight lock; regular recovery starts after its terminal result.
        StateTimer = HarpyFeatherRecovery;
        CooldownTimer = Cooldown;
        var feather = new HarpyFeather { Name = "HarpyFeather", WorldUnit = WorldUnit };
        feather.Configure(this, target, _harpyOrigin, _harpyDirection, AttackDamage,
            HarpyFeatherLength, HarpyFeatherSideOffset);
        host.AddChild(feather);
        feather.GlobalPosition = _harpyOrigin;
        _activeHarpyFeather = feather;
        EmitSignal(SignalName.AttackCommitted, _harpyDirection, HarpyFeatherPattern);
    }

    private bool TickHarpyFeather(float delta)
    {
        if (!_isHarpy || !IsHarpyFeatherFlying) return false;
        Velocity = Vector2.Zero;
        return true;
    }

    internal void HarpyFeatherFinished(HarpyFeather feather, bool hit, Vector2 point)
    {
        if (!ReferenceEquals(_activeHarpyFeather, feather)) return;
        _activeHarpyFeather = null;
        _harpyLockedTarget = null;
        EmitSignal(SignalName.AttackResolved, hit, point, HarpyFeatherPattern);
    }

    private void ClearHarpyFeather()
    {
        _harpyLockedTarget = null;
        if (_activeHarpyFeather is { } feather && GodotObject.IsInstanceValid(feather))
            feather.Cancel(notifySource: false);
        _activeHarpyFeather = null;
    }
}
