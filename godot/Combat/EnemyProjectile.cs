using Godot;

namespace AbyssalLegacy.Combat;

public enum EnemyArrowMode { Standard, Homing, Explosive }

/// <summary>Small visible hostile bolt with a fair travel time and dodgeable impact.</summary>
public partial class EnemyProjectile : Node2D
{
    [Export] public string ArrowTexturePath { get; set; } = "res://Assets/Art/CreaturesV3/arrow.png";
    [Export] public float VisualHeightOffset { get; set; } = -31f;
    [Export] public float Speed { get; set; } = 145f;
    public float WorldUnit { get; set; } = 1f;
    private float Units(float value) => value * Mathf.Max(0.001f, WorldUnit);
    [Export] public float Damage { get; set; } = 8f;
    [Export] public float HitRadius { get; set; } = 12f;
    [Export] public float MaxTravel { get; set; } = 280f;
    /// <summary>Optional elite arrow behavior. Standard preserves ordinary enemy bolts.</summary>
    public EnemyArrowMode Mode { get; set; } = EnemyArrowMode.Standard;
    /// <summary>Maximum steering speed for homing arrows, in radians per second.</summary>
    public float TurnRateRadiansPerSecond { get; set; } = 1.25f;
    public float BlastRadius { get; set; } = EliteArrowSizes.ExplosionRadius;
    public float BlastWindup { get; set; } = 0.42f;
    public Node? Source { get; set; }
    public Node2D? Target { get; set; }
    public string AttackKind { get; set; } = "arcane_bolt";
    internal string? TravelTargetGroup { get; set; }
    internal event System.Action<Node2D, float, Vector2>? TravelHit;

    private Vector2 _direction;
    private float _traveled;
    private Vector2 _releaseVisualOffset;
    private bool _hasAuthoredReleasePoint;
    private float _releaseVisualBlend;
    private Texture2D? _arrowTexture;
    private Vector2 _committedAim;
    private bool _exploding;
    private float _blastTimer;
    private float _flashTimer;
    private bool _blastResolved;
    public Vector2 Direction => _direction;

    public override void _Ready()
    {
        // Keep the arrow crisp and unaffected by local lights. Its visual rides at the
        // archer's hand height while its swept collision remains on the floor plane.
        Scale *= Vector2.One * Mathf.Max(0.001f, WorldUnit);
        LightMask = 0;
        TextureFilter = TextureFilterEnum.Nearest;
        ZIndex = 22;
        if (ResourceLoader.Exists(ArrowTexturePath))
            _arrowTexture = ResourceLoader.Load<Texture2D>(ArrowTexturePath);
    }

    public void Launch(Vector2 aim)
    {
        _committedAim = aim;
        _direction = (aim - GlobalPosition).Normalized();
        if (_direction.LengthSquared() < 0.01f) _direction = Vector2.Right;
        QueueRedraw();
    }

    /// <summary>
    /// Align the first rendered arrow pose to the attacker's authored hand point while
    /// preserving the projectile's floor-plane origin and swept collision trajectory.
    /// The visual eases into the ordinary flight lane immediately after release.
    /// </summary>
    public void SetReleaseVisualOrigin(Vector2 worldPosition)
    {
        _releaseVisualOffset = ToLocal(worldPosition);
        _hasAuthoredReleasePoint = true;
        _releaseVisualBlend = 0f;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_exploding)
        {
            if (_blastResolved)
            {
                _flashTimer -= (float)delta;
                if (_flashTimer <= 0) QueueFree();
            }
            else
            {
                _blastTimer -= (float)delta;
                if (_blastTimer <= 0) ResolveExplosion();
            }
            QueueRedraw();
            return;
        }

        if (Mode == EnemyArrowMode.Homing && IsValidTarget())
        {
            var desired = (Target!.GlobalPosition - GlobalPosition).Normalized();
            if (desired.LengthSquared() > .01f)
            {
                float signed = Mathf.Atan2(_direction.Cross(desired), _direction.Dot(desired));
                float step = Mathf.Clamp(signed, -Mathf.Max(0, TurnRateRadiansPerSecond) * (float)delta,
                    Mathf.Max(0, TurnRateRadiansPerSecond) * (float)delta);
                _direction = _direction.Rotated(step).Normalized();
            }
        }

        var distance = Units(Speed) * (float)delta;
        var old = GlobalPosition;
        if (Mode == EnemyArrowMode.Explosive)
        {
            // A ground marker commits to the original aim point; target movement cannot pull
            // the arrow or its warning area away from the spot the player saw.
            float remaining = old.DistanceTo(_committedAim);
            if (remaining <= .01f) { BeginExplosion(_committedAim); return; }
            distance = Mathf.Min(distance, remaining);
        }
        var destination = old + _direction * distance;
        using var wallRay = PhysicsRayQueryParameters2D.Create(old, destination, 1);
        var wallHit = GetWorld2D().DirectSpaceState.IntersectRay(wallRay);
        if (wallHit.Count > 0)
        {
            if (Mode == EnemyArrowMode.Explosive && wallHit.TryGetValue("position", out var hitPoint))
            {
                // Move a pixel toward the shooter so the blast ray starts on this side
                // of the blocking wall instead of embedding the center in the collider.
                BeginExplosion(hitPoint.AsVector2() - _direction * Units(1f));
                return;
            }
            QueueFree(); return;
        }
        GlobalPosition = destination;
        _traveled += distance;
        if (_hasAuthoredReleasePoint) _releaseVisualBlend = Mathf.Min(1f, _releaseVisualBlend + (float)delta / 0.10f);
        if (Mode == EnemyArrowMode.Explosive)
        {
            // The ground warning commits the impact independently of the victim's movement.
            if (GlobalPosition.DistanceSquaredTo(_committedAim) <= .0025f) BeginExplosion(_committedAim);
            else if (_traveled >= Units(MaxTravel)) BeginExplosion(GlobalPosition);
            else QueueRedraw();
            return;
        }

        Node2D? target = TravelTargetGroup is { } group
            ? FindTravelTarget(group, old, GlobalPosition) : IsValidTarget() ? Target : null;
        if (target is null)
        {
            if (_traveled >= Units(MaxTravel)) QueueFree();
            else QueueRedraw();
            return;
        }

        var toTarget = target.GlobalPosition;
        var segment = GlobalPosition - old;
        var nearest = old + (segment.LengthSquared() > 0 ? segment * Mathf.Clamp((toTarget - old).Dot(segment) / segment.LengthSquared(), 0f, 1f) : Vector2.Zero);
        float hitRadius = Units(HitRadius);
        if (nearest.DistanceSquaredTo(toTarget) <= hitRadius * hitRadius
            && (nearest.IsEqualApprox(toTarget) || HasClearPath(nearest, toTarget)))
        {
            var health = target.GetNodeOrNull<HealthComponent>("Health") ?? target.GetNodeOrNull<HealthComponent>("HealthComponent");
            if ((target as PlayerCombatController)?.IsInvulnerable != true)
            {
                float applied = health?.ApplyDamage(new DamageInfo(GodotObject.IsInstanceValid(Source) ? Source : null,
                    Damage, AttackKind, Origin: old)) ?? 0f;
                if (applied > 0) TravelHit?.Invoke(target, applied, nearest);
            }
            QueueFree();
            return;
        }
        if (_traveled >= Units(MaxTravel)) QueueFree();
        else QueueRedraw();
    }

    private bool IsValidTarget() => Target is not null && GodotObject.IsInstanceValid(Target) && Target.IsInsideTree();

    private Node2D? FindTravelTarget(string group, Vector2 from, Vector2 to)
    {
        float radius = Units(HitRadius);
        float closest = float.PositiveInfinity;
        Node2D? result = null;
        foreach (var node in GetTree().GetNodesInGroup(group))
        {
            if (node is not Node2D target || target == Source || target.IsQueuedForDeletion()) continue;
            var center = target.GlobalPosition;
            var contact = Geometry2D.GetClosestPointToSegment(center, from, to);
            float distance = from.DistanceSquaredTo(center);
            if (distance >= closest || contact.DistanceSquaredTo(center) > radius * radius) continue;
            var health = target.GetNodeOrNull<HealthComponent>("Health") ?? target.GetNodeOrNull<HealthComponent>("HealthComponent");
            if (health is null || health.IsDead || (!contact.IsEqualApprox(center) && !HasClearPath(contact, center))) continue;
            result = target;
            closest = distance;
        }
        return result;
    }

    private void BeginExplosion(Vector2 point)
    {
        GlobalPosition = point;
        _exploding = true;
        _blastTimer = Mathf.Max(.12f, BlastWindup);
        _direction = Vector2.Zero;
        QueueRedraw();
    }

    private void ResolveExplosion()
    {
        _blastResolved = true;
        _flashTimer = .16f;
        if (IsValidTarget() && (Target as PlayerCombatController)?.IsInvulnerable != true
            && Target!.GlobalPosition.DistanceTo(GlobalPosition) <= Units(BlastRadius)
            && HasClearPath(GlobalPosition, Target.GlobalPosition))
        {
            var health = Target.GetNodeOrNull<HealthComponent>("Health") ?? Target.GetNodeOrNull<HealthComponent>("HealthComponent");
            health?.ApplyDamage(new DamageInfo(GodotObject.IsInstanceValid(Source) ? Source : null,
                Damage, AttackKind, Origin: GlobalPosition));
        }
    }

    private bool HasClearPath(Vector2 from, Vector2 to)
    {
        using var ray = PhysicsRayQueryParameters2D.Create(from, to, 1);
        return GetWorld2D().DirectSpaceState.IntersectRay(ray).Count == 0;
    }

    public override void _Draw()
    {
        if (_exploding)
        {
            float progress = _blastResolved ? 1f : 1f - Mathf.Clamp(_blastTimer / Mathf.Max(.12f, BlastWindup), 0f, 1f);
            // Node.Scale already applies WorldUnit to all drawn pixels.
            float radius = BlastRadius * (.28f + .72f * progress);
            var glow = _blastResolved
                ? new Color(1f, .54f, .16f, Mathf.Clamp(_flashTimer / .16f, 0f, 1f) * .52f)
                : new Color(1f, .44f, .12f, .10f + .17f * Mathf.Sin(progress * Mathf.Pi));
            DrawCircle(Vector2.Zero, radius, glow);
            DrawArc(Vector2.Zero, radius, 0, Mathf.Tau, 48, new Color(1f, .72f, .28f, .9f), 2f, true);
            DrawArc(Vector2.Zero, radius * .78f, 0, Mathf.Tau, 48, new Color(1f, .32f, .12f, .65f), 1f, true);
            return;
        }
        var visualOffset = _hasAuthoredReleasePoint
            ? _releaseVisualOffset.Lerp(new Vector2(0, VisualHeightOffset), _releaseVisualBlend)
            : new Vector2(0, VisualHeightOffset);
        DrawSetTransform(visualOffset, _direction.Angle(), Vector2.One * 1.5f);
        if (Mode == EnemyArrowMode.Homing)
        {
            // A restrained violet wake makes the tracking shot readable against dark floors
            // without obscuring the shared physical arrow sprite.
            DrawLine(new Vector2(-16, 0), new Vector2(-5, 0), new Color(.72f, .50f, 1f, .78f), 2f);
            DrawRect(new Rect2(-19, -2, 2, 2), new Color(.82f, .67f, 1f, .55f));
            DrawRect(new Rect2(-23, 1, 2, 2), new Color(.61f, .39f, .93f, .36f));
        }
        if (_arrowTexture is not null)
        {
            DrawTexture(_arrowTexture, -_arrowTexture.GetSize() * .5f,
                Mode == EnemyArrowMode.Homing ? new Color(1f, .91f, 1f) : Colors.White);
            return;
        }
        // Fallback retains a small, physical arrow silhouette if the optional art is absent.
        DrawRect(new Rect2(-7, -1, 12, 2), new Color("#654933"));
        DrawColoredPolygon(new[]
        {
            new Vector2(7, 0), new Vector2(2, -3),
            new Vector2(3, 0), new Vector2(2, 3)
        }, new Color("#d4d0b8"));
        DrawLine(new Vector2(-6, 0), new Vector2(6, 0), new Color("#b6aa8f"), 1f);
    }
}
