using Godot;

namespace AbyssalLegacy.Combat;

/// <summary>Two-leg feather blade. Its geometry is also sampled by the warning visual.</summary>
public partial class HarpyFeather : Node2D
{
    public enum FlightLeg { Outbound, Return }

    public float WorldUnit { get; set; } = 1f;
    public float Speed { get; set; } = 430f;
    public float HitRadius { get; set; } = EnemyCombatant.HarpyFeatherHitRadius;
    public Node2D? Source { get; private set; }
    public Node2D? Target { get; private set; }
    public Vector2 LockedOrigin { get; private set; }
    public Vector2 LockedDirection { get; private set; } = Vector2.Left;
    public float Length { get; private set; } = EnemyCombatant.HarpyFeatherLength;
    public float SideOffset { get; private set; } = EnemyCombatant.HarpyFeatherSideOffset;
    public FlightLeg Leg { get; private set; } = FlightLeg.Outbound;
    public float LegProgress { get; private set; }
    public bool HasHit { get; private set; }
    public Vector2 PreviousPosition { get; private set; }
    public Vector2 CurrentTangent { get; private set; } = Vector2.Left;

    private bool _configured;
    private bool _ended;
    private float _damage;
    private float _legElapsed;
    private Vector2 _lastPosition;

    public static Vector2 EvalPath(Vector2 origin, Vector2 lockedDirection, float length,
        bool returnLeg, float progress, float sideOffset)
    {
        Vector2 direction = lockedDirection.LengthSquared() > .001f ? lockedDirection.Normalized() : Vector2.Left;
        float t = Mathf.Clamp(progress, 0f, 1f);
        if (!returnLeg) return origin + direction * (length * t);
        // Fixed lane: no target sampling after commit, so movement cannot bend the blade toward the player.
        return origin + direction * (length * (1f - t))
            + direction.Orthogonal() * (Mathf.Sin(Mathf.Pi * t) * sideOffset);
    }

    public void Configure(Node2D source, Node2D target, Vector2 origin, Vector2 lockedDirection,
        float damage, float length, float sideOffset)
    {
        Source = source;
        Target = target;
        LockedOrigin = origin;
        LockedDirection = lockedDirection.LengthSquared() > .001f ? lockedDirection.Normalized() : Vector2.Left;
        _damage = Mathf.Max(0f, damage);
        Length = Mathf.Max(1f, length);
        SideOffset = Mathf.Max(0f, sideOffset);
        _configured = true;
        Leg = FlightLeg.Outbound;
        LegProgress = 0f;
    }

    public override void _Ready()
    {
        Scale *= Vector2.One * Mathf.Max(.001f, WorldUnit);
        TextureFilter = TextureFilterEnum.Nearest;
        ZIndex = 23;
        if (!_configured) { QueueFree(); return; }
        GlobalPosition = LockedOrigin;
        _lastPosition = GlobalPosition;
        PreviousPosition = GlobalPosition;
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_ended) return;
        if (!IsInstanceValid(Source) || Source is not EnemyCombatant combatant)
        {
            Finish(HasHit, GlobalPosition);
            return;
        }
        if (!HasHit && !IsLivingTarget(Target))
        {
            Finish(false, GlobalPosition);
            return;
        }

        float dt = (float)delta;
        float legDuration = Length * Mathf.Max(.001f, WorldUnit) / Mathf.Max(1f, Speed);
        _legElapsed = Mathf.Min(legDuration, _legElapsed + dt);
        LegProgress = Mathf.Clamp(_legElapsed / legDuration, 0f, 1f);
        bool returning = Leg == FlightLeg.Return;
        Vector2 intended = EvalPath(LockedOrigin, LockedDirection, Length * Mathf.Max(.001f, WorldUnit),
            returning, LegProgress, SideOffset * Mathf.Max(.001f, WorldUnit));
        float tangentDelta = .01f;
        Vector2 tangentBefore = EvalPath(LockedOrigin, LockedDirection,
            Length * Mathf.Max(.001f, WorldUnit), returning,
            Mathf.Max(0f, LegProgress - tangentDelta), SideOffset * Mathf.Max(.001f, WorldUnit));
        Vector2 tangentAfter = EvalPath(LockedOrigin, LockedDirection,
            Length * Mathf.Max(.001f, WorldUnit), returning,
            Mathf.Min(1f, LegProgress + tangentDelta), SideOffset * Mathf.Max(.001f, WorldUnit));
        CurrentTangent = tangentBefore.DirectionTo(tangentAfter);
        if (CurrentTangent.LengthSquared() < .001f)
            CurrentTangent = returning ? -LockedDirection : LockedDirection;
        PreviousPosition = _lastPosition;

        using var wallRay = PhysicsRayQueryParameters2D.Create(_lastPosition, intended, 1);
        wallRay.Exclude = [combatant.GetRid()];
        var wallHit = GetWorld2D().DirectSpaceState.IntersectRay(wallRay);
        Vector2 clipped = wallHit.Count == 0 ? intended : (Vector2)wallHit["position"];
        if (wallHit.Count > 0)
        {
            Vector2 backoff = _lastPosition.DirectionTo(clipped);
            clipped -= backoff * (1.5f * Mathf.Max(.001f, WorldUnit));
        }
        GlobalPosition = clipped;

        if (!HasHit && Target is { } target && GodotObject.IsInstanceValid(target)
            && (target as PlayerCombatController)?.IsInvulnerable != true)
        {
            Vector2 closest = Geometry2D.GetClosestPointToSegment(target.GlobalPosition, _lastPosition, clipped);
            float radius = (HitRadius + GetTargetRadius(target)) * Mathf.Max(.001f, WorldUnit);
            if (closest.DistanceSquaredTo(target.GlobalPosition) <= radius * radius
                && HasClearPath(closest, target.GlobalPosition, combatant))
            {
                var health = target.GetNodeOrNull<HealthComponent>("Health")
                    ?? target.GetNodeOrNull<HealthComponent>("HealthComponent");
                if (health?.ApplyDamage(new DamageInfo(combatant, _damage,
                    EnemyCombatant.HarpyFeatherPattern, Origin: _lastPosition)) > 0f)
                {
                    HasHit = true;
                    if (target is PlayerCombatController player)
                        player.ReceiveEnemyImpact(closest, 34f, .08f);
                }
            }
        }

        _lastPosition = clipped;
        QueueRedraw();
        if (wallHit.Count > 0)
        {
            Finish(HasHit, clipped);
            return;
        }
        if (LegProgress < 1f) return;
        if (Leg == FlightLeg.Outbound)
        {
            Leg = FlightLeg.Return;
            LegProgress = 0f;
            _legElapsed = 0f;
            QueueRedraw();
            return;
        }
        Finish(HasHit, clipped);
    }

    public void Cancel(bool notifySource = true)
    {
        if (_ended) return;
        _ended = true;
        if (notifySource && Source is EnemyCombatant combatant && GodotObject.IsInstanceValid(combatant))
            combatant.HarpyFeatherFinished(this, HasHit, GlobalPosition);
        QueueFree();
    }

    private void Finish(bool hit, Vector2 point)
    {
        if (_ended) return;
        _ended = true;
        if (Source is EnemyCombatant combatant && GodotObject.IsInstanceValid(combatant))
            combatant.HarpyFeatherFinished(this, hit, point);
        QueueFree();
    }

    private bool IsLivingTarget(Node2D? target)
    {
        if (target is null || !GodotObject.IsInstanceValid(target) || !target.IsInsideTree()) return false;
        return (target.GetNodeOrNull<HealthComponent>("Health")
                ?? target.GetNodeOrNull<HealthComponent>("HealthComponent")) is { IsDead: false };
    }

    private bool HasClearPath(Vector2 from, Vector2 to, EnemyCombatant source)
    {
        if (from.IsEqualApprox(to)) return true;
        using var ray = PhysicsRayQueryParameters2D.Create(from, to, 1);
        ray.Exclude = [source.GetRid()];
        return GetWorld2D().DirectSpaceState.IntersectRay(ray).Count == 0;
    }

    private static float GetTargetRadius(Node2D target)
    {
        return target.GetNodeOrNull<CollisionShape2D>("CollisionShape2D")?.Shape switch
        {
            CircleShape2D circle => circle.Radius,
            CapsuleShape2D capsule => capsule.Radius,
            RectangleShape2D rectangle => Mathf.Max(rectangle.Size.X, rectangle.Size.Y) * .5f,
            _ => 8f,
        };
    }

    public override void _Draw()
    {
        // A small directional blade silhouette makes the turn leg unmistakable without a texture dependency.
        Vector2 direction = CurrentTangent.LengthSquared() > .001f ? CurrentTangent.Normalized()
            : Leg == FlightLeg.Outbound ? LockedDirection : -LockedDirection;
        Vector2 side = direction.Orthogonal();
        Vector2 elevatedCenter = ToLocal(GlobalPosition + Vector2.Up * (24f * Mathf.Max(.001f, WorldUnit)));
        float len = 12f;
        var color = Leg == FlightLeg.Outbound ? new Color("#fff0c2") : new Color("#d8c0ff");
        DrawLine(elevatedCenter - direction * 5f, elevatedCenter + direction * len, new Color("#271d39"), 5f, true);
        DrawLine(elevatedCenter - direction * 4f, elevatedCenter + direction * (len - 1f), color, 2f, true);
        DrawColoredPolygon(new[] { elevatedCenter + direction * (len + 2f), elevatedCenter + direction * 6f + side * 3f,
            elevatedCenter + direction * 6f - side * 3f }, color);
        DrawRect(new Rect2(elevatedCenter - direction * 5f - side * 2f, new Vector2(4f, 4f)), new Color("#9c6ce0"));
    }
}
