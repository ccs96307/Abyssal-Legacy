using Godot;

namespace AbyssalLegacy.Combat;

/// <summary>Two grounded, wall-safe bat dives with very different pacing and attack commitment.</summary>
public partial class EnemyCombatant
{
    public const string BatDivePattern = "bat_dive";
    public const string ElderBatDivePattern = "elder_bat_dive";
    private const float BatDiveWindup = .42f;
    private const float BatDiveRecovery = .56f;
    private const float BatDiveReach = 132f;
    private const float BatDiveDamage = 7f;
    private const float ElderBatDiveWindup = .96f;
    private const float ElderBatDiveRecovery = 1.12f;
    private const float ElderBatDiveReach = 174f;
    private const float ElderBatDiveDamage = 17f;
    private const uint BatTerrainMask = 1u;

    private bool _isBat;
    private bool _isEliteBat;
    private bool _batWindup;
    private bool _batFlying;
    private Node2D? _batDiveTarget;
    private Vector2 _batLandingPoint;
    private float _batDiveDamage;
    private uint _batCollisionLayer;
    private uint _batCollisionMask;
    private int _batOrbitSign;

    public bool IsBat => _isBat;
    public bool IsEliteBat => _isBat && _isEliteBat;
    public bool IsBatDiving => _batFlying;
    public bool IsBatWindup => _batWindup;

    private void ConfigureBat(bool elite)
    {
        _isBat = true;
        _isEliteBat = elite;
        _batOrbitSign = GetInstanceId() % 2 == 0 ? 1 : -1;
        AttackPattern = elite ? ElderBatDivePattern : BatDivePattern;
        Archetype = AttackArchetype.Melee;
        AttackRange = elite ? ElderBatDiveReach : BatDiveReach;
        AttackRadius = elite ? 38f : 24f;
        AttackDamage = elite ? ElderBatDiveDamage : BatDiveDamage;
        TelegraphDuration = elite ? ElderBatDiveWindup : BatDiveWindup;
        RecoveryDuration = elite ? ElderBatDiveRecovery : BatDiveRecovery;
        Cooldown = elite ? .86f : .38f;
        MoveSpeed = elite ? 31f : 57f;
        NoticeRange = elite ? 265f : 220f;
        CanBeKnockedBack = !elite;
        KnockbackSpeed = elite ? 0f : 112f;
        KnockbackDuration = .13f;
        CooldownTimer = elite ? .70f : .58f;
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { } collider)
            collider.Shape = new CircleShape2D { Radius = elite ? 22f : 10f };
    }

    private void TickBatApproach(Vector2 offset, float distance, bool hasLineOfSight)
    {
        float engageDistance = Units(AttackRange);
        if (hasLineOfSight && distance <= engageDistance && CooldownTimer <= 0)
        {
            if (distance >= Units(22f)) BeginBatDive();
            else
            {
                var away = distance > .001f ? -offset / distance : Vector2.Right;
                Velocity = (away + away.Orthogonal() * _batOrbitSign * .6f).Normalized() * Units(MoveSpeed);
            }
            return;
        }

        Vector2 toward = offset.LengthSquared() > .001f ? offset.Normalized() : Vector2.Zero;
        if (!hasLineOfSight || distance > engageDistance)
        {
            Vector2 destination = PursuitWaypointOverride?.Invoke(GlobalPosition, Target!.GlobalPosition)
                ?? _dungeon?.PursuitWaypoint(GlobalPosition, Target!.GlobalPosition)
                ?? Target!.GlobalPosition;
            Vector2 heading = (destination - GlobalPosition).Normalized();
            Velocity = heading * Units(MoveSpeed);
            return;
        }

        // Small bats orbit on an offset arc, while the larger species keeps a wide, deliberate berth.
        float desired = Units(_isEliteBat ? 130f : 83f);
        float preferredSpeed = Units(MoveSpeed * .88f);
        float radial = Mathf.Clamp((distance - desired) / desired, -.72f, .72f);
        Vector2 tangent = new Vector2(-toward.Y, toward.X) * _batOrbitSign;
        Vector2 steering = tangent + toward * radial;
        Velocity = steering.LengthSquared() < .001f ? tangent * preferredSpeed : steering.Normalized() * preferredSpeed;
    }

    private void BeginBatDive()
    {
        if (Target is not { } target || !IsLivingTarget(target)) return;
        _batDiveTarget = target;
        _batLandingPoint = FindBatLandingPoint(target.GlobalPosition);
        AttackDirection = GlobalPosition.DirectionTo(_batLandingPoint);
        if (AttackDirection.LengthSquared() < .001f) AttackDirection = Vector2.Left;
        _batDiveDamage = AttackDamage;
        _batWindup = true;
        _batFlying = false;
        AttackPattern = _isEliteBat ? ElderBatDivePattern : BatDivePattern;
        TelegraphTarget = _batLandingPoint;
        State = CombatState.Telegraph;
        StateTimer = TelegraphDuration;
        Velocity = Vector2.Zero;
        EmitSignal(SignalName.TelegraphStarted, _batLandingPoint, StateTimer, AttackPattern);
    }

    private void ResolveBatDive()
    {
        if (!_batWindup || !IsLivingTarget(_batDiveTarget))
        {
            CancelBatDive();
            return;
        }

        // Commit to the warning location. The moving body collides with any newly placed blocker.
        float travel = GlobalPosition.DistanceTo(_batLandingPoint);
        if (travel < Units(9f))
        {
            CancelBatDive();
            return;
        }
        _batWindup = false;
        _batFlying = true;
        _batCollisionLayer = CollisionLayer;
        _batCollisionMask = CollisionMask;
        // Only the combatant body drops out of actor collision; terrain and doors remain solid.
        CollisionLayer = 0;
        CollisionMask = BatTerrainMask;
        State = CombatState.Recovery;
        Velocity = Vector2.Zero;
        EmitSignal(SignalName.AttackCommitted, AttackDirection, AttackPattern);
    }

    private bool TickBatDive(float delta)
    {
        if (!_isBat || (!_batWindup && !_batFlying)) return false;
        if (!IsLivingTarget(_batDiveTarget))
        {
            CancelBatDive();
            return true;
        }

        if (_batWindup)
        {
            Velocity = Vector2.Zero;
            return false;
        }

        var toEndpoint = _batLandingPoint - GlobalPosition;
        float step = Units(_isEliteBat ? 300f : 370f) * delta;
        var collision = MoveAndCollide(toEndpoint.LimitLength(step));
        bool reached = GlobalPosition.DistanceSquaredTo(_batLandingPoint) <= .01f;
        if (reached || collision is not null) FinishBatDive(reached && collision is null);
        return true;
    }

    private Vector2 FindBatLandingPoint(Vector2 requested)
    {
        Vector2 motion = requested - GlobalPosition;
        float maximum = Units(AttackRange);
        if (motion.Length() > maximum) motion = motion.Normalized() * maximum;
        if (motion.LengthSquared() < .01f) return GlobalPosition;
        var collider = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
        if (collider?.Shape is null) return GlobalPosition + motion;
        var query = new PhysicsShapeQueryParameters2D
        {
            Shape = collider.Shape,
            Transform = collider.GlobalTransform,
            Motion = motion,
            CollisionMask = BatTerrainMask,
            Exclude = [GetRid()],
        };
        var fractions = GetWorld2D().DirectSpaceState.CastMotion(query);
        if (fractions.Length < 2 || fractions[0] >= 1f) return GlobalPosition + motion;
        return GlobalPosition + motion * Mathf.Max(0, fractions[0] - .025f);
    }

    private void FinishBatDive(bool landed)
    {
        bool hit = false;
        var target = _batDiveTarget;
        Vector2 end = GlobalPosition;
        RestoreBatCollision();
        Velocity = Vector2.Zero;
        _batFlying = false;
        _batWindup = false;
        State = CombatState.Recovery;
        StateTimer = RecoveryDuration;
        CooldownTimer = RecoveryDuration + Cooldown;
        float hitRadius = Units(AttackRadius);
        if (landed && IsLivingTarget(target) && target!.GlobalPosition.DistanceTo(end) <= hitRadius
            && (target as PlayerCombatController)?.IsInvulnerable != true && HasLineOfSight(target.GlobalPosition))
        {
            // At a direct hit both actors share the same anchor. Use the approach direction
            // for guard and knockback even when the distance between their feet is zero.
            var impactOrigin = end - AttackDirection * Units(12f);
            if (GetHealth(target)?.ApplyDamage(new DamageInfo(this, _batDiveDamage,
                AttackPattern, Origin: impactOrigin)) > 0f)
            {
                hit = true;
                if (target is PlayerCombatController player)
                    player.ReceiveEnemyImpact(impactOrigin, _isEliteBat ? 112f : 72f, _isEliteBat ? .2f : .12f);
            }
        }
        EmitSignal(SignalName.AttackResolved, hit, end, AttackPattern);
        _batDiveTarget = null;
    }

    private void CancelBatDive()
    {
        bool active = _batWindup || _batFlying;
        RestoreBatCollision();
        _batWindup = false;
        _batFlying = false;
        _batDiveTarget = null;
        Velocity = Vector2.Zero;
        State = CombatState.Recovery;
        StateTimer = RecoveryDuration;
        CooldownTimer = RecoveryDuration + Cooldown;
        if (active) EmitSignal(SignalName.AttackResolved, false, GlobalPosition, AttackPattern);
    }

    private void RestoreBatCollision()
    {
        if (!_batFlying) return;
        CollisionLayer = _batCollisionLayer;
        CollisionMask = _batCollisionMask;
    }

    private void ClearBatDive()
    {
        RestoreBatCollision();
        _batWindup = false;
        _batFlying = false;
        _batDiveTarget = null;
    }
}
