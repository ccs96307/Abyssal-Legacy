using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    [Signal] public delegate void WispSiphonedPlayerEventHandler(PlayerCombatController player);

    public const string WispSiphonPattern = "wisp_siphon";
    public const float WispTetherDuration = 1.05f;
    public const float WispTetherReach = 142f;
    public const float WispBreakRecovery = .9f;
    public const float WispReleaseRecovery = .55f;

    private bool _isWisp;
    private Node2D? _wispTetherTarget;
    private Vector2 _wispTargetPoint;
    public bool IsWispTetherActive => _wispTetherTarget is not null;
    internal Vector2 WispTetherPoint => _wispTargetPoint;
    internal float WispTetherProgress => Mathf.Clamp(1f - StateTimer / WispTetherDuration, 0f, 1f);

    private void ConfigureWisp()
    {
        _isWisp = true;
        AttackPattern = WispSiphonPattern;
        Archetype = AttackArchetype.Melee;
        AttackRange = 102f;
        AttackDamage = 8f;
        NoticeRange = Mathf.Max(NoticeRange, 265f);
        MoveSpeed = 50f;
        Cooldown = .87f;
        CanBeKnockedBack = false;
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { } collider)
            collider.Shape = new CircleShape2D { Radius = 9f };
    }

    private void BeginWispTether()
    {
        if (Target is not { } target || !GodotObject.IsInstanceValid(target)) return;
        _wispTetherTarget = target;
        _wispTargetPoint = target.GlobalPosition;
        AttackDirection = GlobalPosition.DirectionTo(_wispTargetPoint);
        TelegraphTarget = _wispTargetPoint;
        Velocity = Vector2.Zero;
        State = CombatState.Telegraph;
        StateTimer = WispTetherDuration;
        EmitSignal(SignalName.TelegraphStarted, _wispTargetPoint, WispTetherDuration, WispSiphonPattern);
    }

    private bool TickWispTether(float delta)
    {
        if (_wispTetherTarget is not { } target) return false;
        Velocity = Vector2.Zero;
        if (!IsLivingTarget(target) || GetHealth(target) is not { IsDead: false } health)
            return BreakWispTether();

        _wispTargetPoint = target.GlobalPosition;
        float reach = Units(WispTetherReach);
        if (GlobalPosition.DistanceSquaredTo(_wispTargetPoint) > reach * reach || !HasLineOfSight(_wispTargetPoint))
            return BreakWispTether();

        StateTimer -= delta;
        if (StateTimer > 0f) return true;

        var targetPoint = _wispTargetPoint;
        EndWispTether(WispReleaseRecovery);
        EmitSignal(SignalName.AttackCommitted, GlobalPosition.DirectionTo(targetPoint), WispSiphonPattern);

        var player = target as PlayerCombatController;
        bool hit = player?.IsInvulnerable != true
            && health.ApplyDamage(new DamageInfo(this, AttackDamage, WispSiphonPattern)) > 0f;
        if (hit && player is not null) EmitSignal(SignalName.WispSiphonedPlayer, player);
        EmitSignal(SignalName.AttackResolved, hit, targetPoint, WispSiphonPattern);
        return true;
    }

    private bool BreakWispTether()
    {
        EndWispTether(WispBreakRecovery);
        EmitSignal(SignalName.AttackResolved, false, _wispTargetPoint, WispSiphonPattern);
        return true;
    }

    private void EndWispTether(float recovery)
    {
        _wispTetherTarget = null;
        State = CombatState.Recovery;
        StateTimer = recovery;
        CooldownTimer = Cooldown;
    }
}
