using Godot;
using AbyssalLegacy.Art;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    public const string BasiliskGazePattern = "basilisk_gaze";
    public const float BasiliskGazeWindup = .85f;
    public const float BasiliskGazePulseDuration = .12f;
    public const float BasiliskGazeRecovery = .72f;
    public const float BasiliskGazeRange = 178f;
    public const float BasiliskGazeHalfAngle = .56f;
    public const float BasiliskGazeDamage = 7f;
    public const float BasiliskPetrificationDuration = .85f;
    public const float BasiliskPetrificationSpeedMultiplier = .58f;
    public const int BasiliskOcclusionRays = 17;

    private bool _isBasilisk;
    private Vector2 _basiliskGazeDirection = Vector2.Right;

    public bool IsBasilisk => _isBasilisk;
    public Vector2 BasiliskGazeDirection => _basiliskGazeDirection;

    internal bool IsInsideBasiliskGaze(Vector2 position)
    {
        var offset = position - GlobalPosition;
        float range = Units(BasiliskGazeRange);
        return offset.LengthSquared() <= range * range
            && offset.Normalized().Dot(_basiliskGazeDirection) >= Mathf.Cos(BasiliskGazeHalfAngle);
    }

    private void ConfigureBasilisk()
    {
        _isBasilisk = true;
        AttackPattern = BasiliskGazePattern;
        Archetype = AttackArchetype.Melee;
        AttackRange = BasiliskGazeRange;
        NoticeRange = Mathf.Max(NoticeRange, 230f);
        AttackDamage = BasiliskGazeDamage;
        TelegraphDuration = BasiliskGazeWindup;
        RecoveryDuration = BasiliskGazeRecovery;
        Cooldown = .9f;
        MoveSpeed = 25f;
        CanBeKnockedBack = false;
        // CombatEnemy's shared scene shape is radius 7; give this instance its own
        // grounded foot circle so large art does not inflate body blocking.
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { } collider)
            collider.Shape = new CircleShape2D { Radius = 11f };
    }

    private void BeginBasiliskGaze()
    {
        if (Target is null || !GodotObject.IsInstanceValid(Target)) return;

        var toTarget = Target.GlobalPosition - GlobalPosition;
        _basiliskGazeDirection = toTarget.LengthSquared() > .001f ? toTarget.Normalized() : Vector2.Right;
        // Directional animation snaps to the closest cardinal while the attack ray keeps its aim.
        GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator")?.Face(_basiliskGazeDirection);
        AttackDirection = _basiliskGazeDirection;
        AttackPattern = BasiliskGazePattern;
        TelegraphTarget = GlobalPosition + _basiliskGazeDirection * Units(BasiliskGazeRange);
        State = CombatState.Telegraph;
        StateTimer = BasiliskGazeWindup;
        Velocity = Vector2.Zero;
        EmitSignal(SignalName.TelegraphStarted, TelegraphTarget, BasiliskGazeWindup, BasiliskGazePattern);
    }

    private void ResolveBasiliskGaze()
    {
        bool hit = false;
        var gazeTarget = Target;
        Vector2 impactPosition = gazeTarget is not null && GodotObject.IsInstanceValid(gazeTarget)
            ? gazeTarget.GlobalPosition : TelegraphTarget;
        EmitSignal(SignalName.AttackCommitted, _basiliskGazeDirection, BasiliskGazePattern);
        if (gazeTarget is not null && GodotObject.IsInstanceValid(gazeTarget))
        {
            var player = gazeTarget as PlayerCombatController;
            bool canSeeGaze = player is null || (!player.IsInvulnerable
                && player.GuardFacing.Dot(impactPosition.DirectionTo(GlobalPosition)) >= .72f);
            if (IsInsideBasiliskGaze(impactPosition) && canSeeGaze && HasLineOfSight(impactPosition))
            {
                hit = GetHealth(gazeTarget)?.ApplyDamage(new DamageInfo(this, AttackDamage, BasiliskGazePattern)) > 0;
                if (hit) player?.ApplyPetrification(BasiliskPetrificationDuration);
            }
        }

        State = CombatState.Recovery;
        StateTimer = BasiliskGazeRecovery;
        CooldownTimer = Cooldown;
        EmitSignal(SignalName.AttackResolved, hit, impactPosition, BasiliskGazePattern);
    }
}
