using Godot;

namespace AbyssalLegacy.Combat;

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
    public Node? Source { get; set; }
    public Node2D? Target { get; set; }
    public string AttackKind { get; set; } = "arcane_bolt";

    private Vector2 _direction;
    private float _traveled;
    private Vector2 _releaseVisualOffset;
    private bool _hasAuthoredReleasePoint;
    private float _releaseVisualBlend;
    private Texture2D? _arrowTexture;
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
        var distance = Units(Speed) * (float)delta;
        var old = GlobalPosition;
        var destination = old + _direction * distance;
        if (GetWorld2D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters2D.Create(old, destination, 1)).Count > 0)
        {
            QueueFree(); return;
        }
        GlobalPosition = destination;
        _traveled += distance;
        if (_hasAuthoredReleasePoint) _releaseVisualBlend = Mathf.Min(1f, _releaseVisualBlend + (float)delta / 0.10f);
        if (Target is null || !GodotObject.IsInstanceValid(Target) || !Target.IsInsideTree())
        {
            if (_traveled >= Units(MaxTravel)) QueueFree();
            else QueueRedraw();
            return;
        }

        var toTarget = Target.GlobalPosition;
        var segment = GlobalPosition - old;
        var nearest = old + (segment.LengthSquared() > 0 ? segment * Mathf.Clamp((toTarget - old).Dot(segment) / segment.LengthSquared(), 0f, 1f) : Vector2.Zero);
        if (nearest.DistanceTo(toTarget) <= Units(HitRadius))
        {
            var health = Target.GetNodeOrNull<HealthComponent>("Health") ?? Target.GetNodeOrNull<HealthComponent>("HealthComponent");
            if ((Target as PlayerCombatController)?.IsInvulnerable != true)
                health?.ApplyDamage(new DamageInfo(GodotObject.IsInstanceValid(Source) ? Source : null, Damage, AttackKind, Origin: old));
            QueueFree();
            return;
        }
        if (_traveled >= Units(MaxTravel)) QueueFree();
        else QueueRedraw();
    }

    public override void _Draw()
    {
        var visualOffset = _hasAuthoredReleasePoint
            ? _releaseVisualOffset.Lerp(new Vector2(0, VisualHeightOffset), _releaseVisualBlend)
            : new Vector2(0, VisualHeightOffset);
        DrawSetTransform(visualOffset, _direction.Angle(), Vector2.One * 1.5f);
        if (_arrowTexture is not null)
        {
            DrawTexture(_arrowTexture, -_arrowTexture.GetSize() * .5f);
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
