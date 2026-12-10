using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    public const string GargoyleDivePattern = "gargoyle_dive";
    public const float GargoyleCrouchDuration = .45f;
    public const float GargoyleFlightDuration = .62f;
    public const float GargoyleRecoveryDuration = .65f;
    public const float GargoyleLandingRadius = 31f;
    public const float GargoyleLandingDamage = 9f;
    public const float GargoyleMaximumFlightHeight = 32f;
    private const uint TerrainCollisionMask = 1;

    private bool _isStoneGargoyle;
    private bool _gargoyleCrouching;
    private bool _gargoyleFlying;
    private float _gargoyleFlightElapsed;
    private Vector2 _gargoyleLandingPoint;
    private Node2D? _gargoyleFlightTarget;
    private float _gargoyleDamage;
    private uint _gargoyleGroundLayer;
    private uint _gargoyleGroundMask;

    /// <summary>True only during the committed aerial travel phase.</summary>
    public bool IsGargoyleAirborne => _gargoyleFlying;
    /// <summary>Visual lift in pre-WorldUnit-scaled world units. Positive values move the sprite up.</summary>
    public float GargoyleFlightHeight { get; private set; }

    private void ConfigureGargoyle()
    {
        _isStoneGargoyle = true;
        Archetype = AttackArchetype.Melee;
        AttackPattern = GargoyleDivePattern;
        AttackRange = 54f;
        AttackRadius = GargoyleLandingRadius;
        AttackDamage = GargoyleLandingDamage;
        TelegraphDuration = GargoyleCrouchDuration;
        RecoveryDuration = GargoyleRecoveryDuration;
        Cooldown = .42f;
        MoveSpeed = 31f;
        CanBeKnockedBack = false;
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { } collider)
            collider.Shape = new CircleShape2D { Radius = 12f };
    }

    private void BeginGargoyleTelegraph()
    {
        if (Target is null || !GodotObject.IsInstanceValid(Target)) return;

        _gargoyleLandingPoint = FindGargoyleLandingPoint(Target.GlobalPosition);
        _gargoyleFlightTarget = Target;
        _gargoyleDamage = AttackDamage;
        AttackPattern = GargoyleDivePattern;
        TelegraphTarget = _gargoyleLandingPoint;
        AttackDirection = GlobalPosition.DirectionTo(_gargoyleLandingPoint);
        if (AttackDirection.LengthSquared() < .001f) AttackDirection = Vector2.Left;
        _gargoyleCrouching = true;
        _gargoyleFlying = false;
        GargoyleFlightHeight = 0;
        State = CombatState.Telegraph;
        StateTimer = GargoyleCrouchDuration;
        Velocity = Vector2.Zero;
        EmitSignal(SignalName.TelegraphStarted, _gargoyleLandingPoint,
            GargoyleCrouchDuration + GargoyleFlightDuration, GargoyleDivePattern);
    }

    private bool TickGargoyleDive(float delta)
    {
        if (!_isStoneGargoyle || (!_gargoyleCrouching && !_gargoyleFlying)) return false;
        if (_gargoyleCrouching)
        {
            if (_gargoyleFlightTarget is null || !GodotObject.IsInstanceValid(_gargoyleFlightTarget)
                || !IsLivingTarget(_gargoyleFlightTarget))
            {
                CancelGargoyleDive();
                return true;
            }
            Velocity = Vector2.Zero;
            StateTimer -= delta;
            if (StateTimer <= 0)
            {
                _gargoyleCrouching = false;
                _gargoyleFlying = true;
                _gargoyleFlightElapsed = 0;
                _gargoyleGroundLayer = CollisionLayer;
                _gargoyleGroundMask = CollisionMask;
                // The airborne body clears ground actors while still respecting walls and gates.
                CollisionLayer = 0;
                CollisionMask = TerrainCollisionMask;
                State = CombatState.Recovery;
                EmitSignal(SignalName.AttackCommitted, AttackDirection, GargoyleDivePattern);
            }
            return true;
        }

        float remaining = _gargoyleLandingPoint.DistanceTo(GlobalPosition);
        float flightTimeLeft = Mathf.Max(.001f, GargoyleFlightDuration - _gargoyleFlightElapsed);
        if (remaining > .1f)
        {
            Velocity = (_gargoyleLandingPoint - GlobalPosition) / flightTimeLeft;
            var collision = MoveAndCollide(Velocity * Mathf.Min(delta, flightTimeLeft));
            if (collision is not null) Velocity = Vector2.Zero;
        }
        else Velocity = Vector2.Zero;

        _gargoyleFlightElapsed = Mathf.Min(GargoyleFlightDuration, _gargoyleFlightElapsed + delta);
        float progress = Mathf.Clamp(_gargoyleFlightElapsed / GargoyleFlightDuration, 0, 1);
        GargoyleFlightHeight = GargoyleMaximumFlightHeight * 4f * progress * (1f - progress);
        if (_gargoyleFlightElapsed < GargoyleFlightDuration) return true;

        EndGargoyleFlight();
        Velocity = Vector2.Zero;
        State = CombatState.Recovery;
        StateTimer = GargoyleRecoveryDuration;
        CooldownTimer = Cooldown;
        // A new blocker can force an early landing, but damage stays tied to the mark.
        if (GlobalPosition.DistanceSquaredTo(_gargoyleLandingPoint) <= 4f)
            ResolveGargoyleLanding();
        else
            EmitSignal(SignalName.AttackResolved, false, GlobalPosition, GargoyleDivePattern);
        _gargoyleFlightTarget = null;
        return true;
    }

    private Vector2 FindGargoyleLandingPoint(Vector2 requested)
    {
        var motion = requested - GlobalPosition;
        if (motion.LengthSquared() < .01f) return GlobalPosition;
        var collider = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
        if (collider?.Shape is null) return requested;

        var query = new PhysicsShapeQueryParameters2D
        {
            Shape = collider.Shape,
            Transform = collider.GlobalTransform,
            Motion = motion,
            CollisionMask = TerrainCollisionMask,
            Exclude = [GetRid()]
        };
        var fractions = GetWorld2D().DirectSpaceState.CastMotion(query);
        if (fractions.Length < 2 || fractions[0] >= 1f) return requested;
        // Leave a small gap before the first collision so the flight body cannot catch on the edge.
        return GlobalPosition + motion * Mathf.Max(0, fractions[0] - 0.025f);
    }

    private void ResolveGargoyleLanding()
    {
        bool hit = false;
        var target = _gargoyleFlightTarget;
        if (target is not null && GodotObject.IsInstanceValid(target) && IsLivingTarget(target)
            && target.GlobalPosition.DistanceTo(_gargoyleLandingPoint) <= Units(GargoyleLandingRadius)
            && (target as PlayerCombatController)?.IsInvulnerable != true
            && HasLineOfSight(target.GlobalPosition))
        {
            var health = GetHealth(target);
            if (health?.ApplyDamage(new DamageInfo(this, _gargoyleDamage, GargoyleDivePattern,
                Origin: _gargoyleLandingPoint)) > 0)
            {
                hit = true;
                if (target is PlayerCombatController player)
                    player.ReceiveEnemyImpact(_gargoyleLandingPoint, 58f, .1f);
            }
        }
        EmitSignal(SignalName.AttackResolved, hit, _gargoyleLandingPoint, GargoyleDivePattern);
    }

    private void CancelGargoyleDive()
    {
        bool hadTell = _gargoyleCrouching || _gargoyleFlying;
        ClearGargoyleDive();
        Velocity = Vector2.Zero;
        State = CombatState.Idle;
        if (hadTell)
            EmitSignal(SignalName.AttackResolved, false, _gargoyleLandingPoint, GargoyleDivePattern);
    }

    private void ClearGargoyleDive()
    {
        _gargoyleCrouching = false;
        EndGargoyleFlight();
        _gargoyleFlightTarget = null;
        _gargoyleFlightElapsed = 0;
    }

    private void EndGargoyleFlight()
    {
        if (!_gargoyleFlying) return;
        CollisionLayer = _gargoyleGroundLayer;
        CollisionMask = _gargoyleGroundMask;
        _gargoyleFlying = false;
        GargoyleFlightHeight = 0;
    }
}
