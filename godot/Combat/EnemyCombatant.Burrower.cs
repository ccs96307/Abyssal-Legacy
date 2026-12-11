using Godot;
using System;

namespace AbyssalLegacy.Combat;

/// <summary>Burrower attack: a locked, terrain-clipped row of discrete underground eruptions.</summary>
public partial class EnemyCombatant
{
    public const string BurrowerPattern = "burrow_erupt";
    public const float BurrowerEruptionRadius = 22f;
    public const float BurrowerPulseInterval = .19f;
    public const float BurrowerWindup = .78f;
    public const float BurrowerDiveDuration = .18f;
    public const float BurrowerRecovery = .75f;
    public const float BurrowerLaneSpacing = 43f;
    public const int BurrowerMaximumEruptions = 3;
    private const uint BurrowerTerrainMask = 1u;
    private const uint BurrowerLandingMask = 1u | 4u | 8u;
    private const float BurrowerBurrowableSampleStep = 8f;

    private enum BurrowerPhase { None, Dive, Erupt, Recovery }
    private readonly Vector2[] _burrowerLane = new Vector2[BurrowerMaximumEruptions];
    private CircleShape2D? _burrowerFootprint;
    private BurrowerPhase _burrowerPhase;
    private Vector2 _burrowerOrigin;
    private Vector2 _burrowerDirection = Vector2.Right;
    private float _burrowerPhaseTimer;
    private int _burrowerLaneCount;
    private int _burrowerPulseIndex = -1;
    private bool _burrowerHasHit;
    private bool _burrowerIsUnderground;
    private uint _burrowerCollisionLayer;
    private uint _burrowerCollisionMask;

    private bool IsBurrower { get; set; }
    public bool IsBurrowerUnderground => _burrowerIsUnderground;
    public bool IsBurrowerSequenceActive => IsBurrower &&
        (_burrowerPhase is BurrowerPhase.Dive or BurrowerPhase.Erupt or BurrowerPhase.Recovery || State == CombatState.Telegraph && _burrowerLaneCount > 0);
    public int BurrowerLaneCount => _burrowerLaneCount;
    /// <summary>Zero-based index of the burst currently being approached, or -1 before the first burst.</summary>
    public int BurrowerPulseIndex => _burrowerPulseIndex;
    public Vector2 BurrowerLaneOrigin => _burrowerOrigin;
    public float BurrowerEruptionProgress => _burrowerPhase == BurrowerPhase.Erupt
        ? 1f - Mathf.Clamp(_burrowerPhaseTimer / BurrowerPulseInterval, 0f, 1f) : 0f;
    public Vector2 GetBurrowerLanePoint(int index) => index >= 0 && index < _burrowerLaneCount
        ? _burrowerLane[index] : GlobalPosition;
    public float BurrowerWorldEruptionRadius => Units(BurrowerEruptionRadius);

    private void ConfigureBurrower()
    {
        IsBurrower = true;
        Archetype = AttackArchetype.Melee;
        AttackPattern = BurrowerPattern;
        // The line extends 129 px; a little extra allows the final disk to cover a target beyond it.
        AttackRange = 154f;
        MoveSpeed = 39f;
        RecoveryDuration = BurrowerRecovery;
        CanBeKnockedBack = false;
        _burrowerFootprint = new CircleShape2D { Radius = BurrowerEruptionRadius };
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { } collider)
            collider.Shape = new CircleShape2D { Radius = 14f };
    }

    private void BeginBurrowerTelegraph()
    {
        if (Target is null || !GodotObject.IsInstanceValid(Target)) return;
        AttackPattern = BurrowerPattern;
        _burrowerOrigin = GlobalPosition;
        _burrowerDirection = (Target.GlobalPosition - _burrowerOrigin).Normalized();
        if (_burrowerDirection.LengthSquared() < .01f) _burrowerDirection = Vector2.Right;
        AttackDirection = _burrowerDirection;
        TelegraphTarget = Target.GlobalPosition;
        _burrowerHasHit = false;
        _burrowerPulseIndex = -1;
        _burrowerLaneCount = BuildBurrowerLane(_burrowerOrigin, _burrowerDirection);
        if (_burrowerLaneCount == 0) { CooldownTimer = Mathf.Max(CooldownTimer, .24f); return; }
        _burrowerPhase = BurrowerPhase.None;
        State = CombatState.Telegraph;
        StateTimer = BurrowerWindup;
        Velocity = Vector2.Zero;
        EmitSignal(SignalName.TelegraphStarted, _burrowerLane[_burrowerLaneCount - 1], BurrowerWindup, BurrowerPattern);
    }

    private void ResolveBurrowerTelegraph()
    {
        if (State != CombatState.Telegraph || !IsCurrentTargetAlive())
        {
            CancelBurrowerSequence(true);
            return;
        }

        // Re-check terrain at release: doors and destructible walls may have changed during the tell.
        _burrowerLaneCount = BuildBurrowerLane(_burrowerOrigin, _burrowerDirection);
        if (_burrowerLaneCount == 0)
        {
            CancelBurrowerSequence(true);
            return;
        }

        AttackPattern = BurrowerPattern;
        _burrowerPulseIndex = -1;
        _burrowerHasHit = false;
        _burrowerPhase = BurrowerPhase.Dive;
        _burrowerPhaseTimer = BurrowerDiveDuration;
        _burrowerIsUnderground = false;
        State = CombatState.Telegraph;
        Velocity = Vector2.Zero;
        _burrowerCollisionLayer = CollisionLayer;
        _burrowerCollisionMask = CollisionMask;
        EmitSignal(SignalName.AttackCommitted, _burrowerDirection, BurrowerPattern);
    }

    private bool TickBurrower(float delta)
    {
        if (!IsBurrower || _burrowerPhase is not (BurrowerPhase.Dive or BurrowerPhase.Erupt)) return false;
        if (State == CombatState.Dead) return true;
        if (_burrowerPhase == BurrowerPhase.Dive)
        {
            if (!IsCurrentTargetAlive()) { CancelBurrowerSequence(true); return true; }
            Velocity = Vector2.Zero;
            _burrowerPhaseTimer -= delta;
            if (_burrowerPhaseTimer <= 0f)
            {
                _burrowerIsUnderground = true;
                CollisionLayer = 0;
                CollisionMask = 0;
                RemoveFromGroup("damageable");
                _burrowerPhase = BurrowerPhase.Erupt;
                _burrowerPulseIndex = 0;
                _burrowerPhaseTimer = 0f;
                EmitBurrowerPulse();
            }
            return true;
        }
        if (_burrowerPhase == BurrowerPhase.Erupt)
        {
            Velocity = Vector2.Zero;
            _burrowerPhaseTimer -= delta;
            if (_burrowerPhaseTimer <= 0f)
            {
                int next = _burrowerPulseIndex + 1;
                if (next >= _burrowerLaneCount)
                {
                    FinishBurrowerSequence();
                }
                else if (!CanTravelBurrowerLane(next))
                {
                    // A wall appearing mid-cast truncates the remaining eruptions.
                    _burrowerLaneCount = _burrowerPulseIndex + 1;
                    FinishBurrowerSequence();
                }
                else
                {
                    _burrowerPulseIndex = next;
                    EmitBurrowerPulse();
                }
            }
            return true;
        }
        return false;
    }

    private void EmitBurrowerPulse()
    {
        if (_burrowerPulseIndex < 0 || _burrowerPulseIndex >= _burrowerLaneCount) return;
        Vector2 center = _burrowerLane[_burrowerPulseIndex];
        if (!CanTravelBurrowerLane(_burrowerPulseIndex))
        {
            _burrowerLaneCount = _burrowerPulseIndex;
            if (_burrowerLaneCount == 0) { FinishBurrowerSequence(); return; }
            FinishBurrowerSequence();
            return;
        }

        GlobalPosition = center;
        EmitSignal(SignalName.BurrowerErupted, center, _burrowerPulseIndex);
        TryBurrowerHit(center);
        _burrowerPhaseTimer = BurrowerPulseInterval;
    }

    private void TryBurrowerHit(Vector2 center)
    {
        if (_burrowerHasHit || Target is not { } target || !GodotObject.IsInstanceValid(target) || !IsLivingTarget(target)) return;
        if (target is PlayerCombatController player && player.IsInvulnerable) return;
        float targetRadius = GetTargetCollisionRadius(target);
        if (target.GlobalPosition.DistanceTo(center) > Units(BurrowerEruptionRadius) + targetRadius) return;
        if (!HasBurrowerLineOfSight(center, target.GlobalPosition)) return;
        var health = GetHealth(target);
        if (health?.ApplyDamage(new DamageInfo(this, AttackDamage, BurrowerPattern, Origin: center)) is not > 0f) return;
        _burrowerHasHit = true;
        (target as PlayerCombatController)?.ReceiveEnemyImpact(center, 104f, .17f);
    }

    private void FinishBurrowerSequence()
    {
        // Revalidate terrain and live actor occupancy while the actor still has no collision.
        Vector2 safe = _burrowerPulseIndex >= 0 && _burrowerPulseIndex < _burrowerLaneCount
            ? _burrowerLane[_burrowerPulseIndex] : _burrowerOrigin;
        if (!HasSafeBurrowerLanding(safe))
        {
            bool found = false;
            for (int i = _burrowerPulseIndex; i >= 0 && !found; i--)
            {
                Vector2 lineStart = i == _burrowerPulseIndex ? safe : _burrowerLane[i];
                for (float back = BurrowerBurrowableSampleStep; back <= BurrowerLaneSpacing * Units(1f); back += BurrowerBurrowableSampleStep)
                {
                    Vector2 candidate = lineStart - _burrowerDirection * back;
                    if (!HasSafeBurrowerLanding(candidate)) continue;
                    safe = candidate;
                    found = true;
                    break;
                }
            }
            if (!found && !HasSafeBurrowerLanding(_burrowerOrigin))
            {
                // A busy/dynamic landing area is retried while underground rather than
                // restoring a solid body over another actor or a newly closed door.
                float search = 48f * Mathf.Max(.001f, WorldUnit);
                float step = BurrowerBurrowableSampleStep * Mathf.Max(.001f, WorldUnit);
                for (float y = -search; y <= search && !found; y += step)
                for (float x = -search; x <= search; x += step)
                {
                    Vector2 candidate = safe + new Vector2(x, y);
                    if (candidate.DistanceTo(safe) > search || !HasSafeBurrowerLanding(candidate)) continue;
                    safe = candidate;
                    found = true;
                    break;
                }
                if (!found) { _burrowerPhaseTimer = .08f; return; }
            }
            if (!found) safe = _burrowerOrigin;
        }

        GlobalPosition = safe;
        RestoreBurrowerCollision();
        _burrowerIsUnderground = false;
        _burrowerPhase = BurrowerPhase.Recovery;
        State = CombatState.Recovery;
        StateTimer = BurrowerRecovery;
        CooldownTimer = Cooldown;
        Velocity = Vector2.Zero;
        EmitSignal(SignalName.AttackResolved, _burrowerHasHit, safe, BurrowerPattern);
    }

    /// <summary>Computes up to three legal fixed eruption centers from a locked origin and heading.</summary>
    private int BuildBurrowerLane(Vector2 origin, Vector2 direction)
    {
        int count = 0;
        Vector2 previous = origin;
        float unit = Mathf.Max(.001f, WorldUnit);
        for (int i = 0; i < BurrowerMaximumEruptions; i++)
        {
            Vector2 candidate = origin + direction * (BurrowerLaneSpacing * (i + 1) * unit);
            if (RayBlocked(previous, candidate) || !HasSweptBurrowerFootprint(previous, candidate)) break;
            _burrowerLane[count++] = candidate;
            previous = candidate;
        }
        return count;
    }

    private bool CanTravelBurrowerLane(int index)
    {
        if (index < 0 || index >= _burrowerLaneCount) return false;
        Vector2 previous = index == 0 ? _burrowerOrigin : _burrowerLane[index - 1];
        return !RayBlocked(previous, _burrowerLane[index]) && HasSweptBurrowerFootprint(previous, _burrowerLane[index]);
    }

    private bool RayBlocked(Vector2 from, Vector2 to)
    {
        if (from.DistanceSquaredTo(to) < .01f) return false;
        using var ray = PhysicsRayQueryParameters2D.Create(from, to, BurrowerTerrainMask);
        ray.Exclude = [GetRid()];
        return GetWorld2D().DirectSpaceState.IntersectRay(ray).Count > 0;
    }

    private bool HasBurrowerLineOfSight(Vector2 from, Vector2 to) => !RayBlocked(from, to);

    private bool HasSafeBurrowerLanding(Vector2 point) => HasBurrowerFootprint(point, BurrowerLandingMask, GetEnemyBodyRadius());

    private bool HasSweptBurrowerFootprint(Vector2 from, Vector2 to)
    {
        float distance = from.DistanceTo(to);
        int samples = Mathf.Max(1, Mathf.CeilToInt(distance / BurrowerBurrowableSampleStep));
        for (int i = 1; i <= samples; i++)
            if (!HasBurrowerFootprint(from.Lerp(to, i / (float)samples), BurrowerTerrainMask,
                    Units(BurrowerEruptionRadius * .88f))) return false;
        return true;
    }

    private bool HasBurrowerFootprint(Vector2 point, uint mask, float radius)
    {
        if (_burrowerFootprint is null) return true;
        _burrowerFootprint.Radius = radius;
        using var query = new PhysicsShapeQueryParameters2D
        {
            Shape = _burrowerFootprint,
            Transform = new Transform2D(0f, point),
            CollisionMask = mask,
            CollideWithBodies = true,
            CollideWithAreas = false,
            Exclude = [GetRid()]
        };
        return GetWorld2D().DirectSpaceState.IntersectShape(query, 1).Count == 0;
    }

    private float GetEnemyBodyRadius()
    {
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D")?.Shape is CircleShape2D circle)
            return circle.Radius * Mathf.Max(GlobalScale.X, GlobalScale.Y);
        return Units(14f);
    }

    private float GetTargetCollisionRadius(Node2D target)
    {
        float scale = Mathf.Max(target.GlobalScale.X, target.GlobalScale.Y);
        if (target.GetNodeOrNull<CollisionShape2D>("CollisionShape2D")?.Shape is CircleShape2D circle)
            return circle.Radius * scale;
        return Units(14f);
    }

    private void RestoreBurrowerCollision()
    {
        if (!_burrowerIsUnderground) return;
        CollisionLayer = _burrowerCollisionLayer;
        CollisionMask = _burrowerCollisionMask;
        if (Health is { IsDead: false }) AddToGroup("damageable");
    }

    private void CancelBurrowerSequence(bool emitResolved)
    {
        bool wasActive = State == CombatState.Telegraph || _burrowerPhase != BurrowerPhase.None;
        RestoreBurrowerCollision();
        _burrowerIsUnderground = false;
        _burrowerPhase = BurrowerPhase.None;
        _burrowerPhaseTimer = 0f;
        _burrowerLaneCount = 0;
        _burrowerPulseIndex = -1;
        Velocity = Vector2.Zero;
        if (State != CombatState.Dead) State = StaggerTimer > 0f ? CombatState.Staggered : CombatState.Idle;
        if (emitResolved && wasActive) EmitSignal(SignalName.AttackResolved, false, GlobalPosition, BurrowerPattern);
    }

    private void EndBurrowerRecovery()
    {
        _burrowerPhase = BurrowerPhase.None;
        _burrowerPhaseTimer = 0f;
        _burrowerLaneCount = 0;
        _burrowerPulseIndex = -1;
        _burrowerHasHit = false;
    }

    private void ClearBurrowerSequence()
    {
        RestoreBurrowerCollision();
        _burrowerIsUnderground = false;
        _burrowerPhase = BurrowerPhase.None;
        _burrowerLaneCount = 0;
        _burrowerPulseIndex = -1;
    }
}
