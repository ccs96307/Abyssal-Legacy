using Godot;

namespace AbyssalLegacy.Combat;

/// <summary>Shared footprint sizes for elite arrow hazards and their ground telegraphs.</summary>
public static class EliteArrowSizes
{
    // Values are in native world units; callers multiply by the active floor's WorldUnit.
    public const float ExplosionRadius = 50f;
    public const float RainRadius = 68f;
}

/// <summary>
/// A committed, dodgeable arrow-rain zone. Configure before adding to the world. Damage is
/// applied in separate pulses to the selected hostile target only, preserving faction rules.
/// </summary>
public partial class EnemyArrowRain : Node2D
{
    [Export] public string ArrowTexturePath { get; set; } = "res://Assets/Art/CreaturesV3/arrow.png";
    public EnemyCombatant? Source { get; private set; }
    public Node2D? Target { get; private set; }
    public float DamagePerPulse { get; private set; }
    public float WorldUnit { get; private set; } = 1f;
    public float Radius { get; private set; } = EliteArrowSizes.RainRadius;

    private Texture2D? _arrowTexture;
    private float _delay;
    private float _pulseInterval = .22f;
    private int _pulseCount = 3;
    private int _pulseIndex;
    private float _pulseClock;
    private bool _pulseActive;
    private bool _pulseDamaged;
    private Vector2[] _arrowOffsets = System.Array.Empty<Vector2>();
    private RandomNumberGenerator _rng = new();
    private bool _configured;
    private bool _finished;

    private float Units(float value) => value * Mathf.Max(.001f, WorldUnit);

    public void Configure(EnemyCombatant source, Node2D target, float damagePerPulse, float worldUnit,
        Vector2 aimPoint, float delay = .65f, int pulses = 3, float pulseInterval = .22f,
        float radius = EliteArrowSizes.RainRadius)
    {
        Source = source;
        Target = target;
        DamagePerPulse = Mathf.Max(0, damagePerPulse);
        WorldUnit = Mathf.Max(.001f, worldUnit);
        Radius = Mathf.Max(1f, radius);
        _delay = Mathf.Max(.15f, delay);
        _pulseCount = Mathf.Clamp(pulses, 1, 8);
        _pulseInterval = Mathf.Max(.08f, pulseInterval);
        // Keep the node's preconfigured local position. The caller positions it against
        // its world parent before adding it, so assigning GlobalPosition here would offset twice.
        _rng.Seed = unchecked((ulong)source.GetInstanceId()
            ^ (ulong)(long)(aimPoint.X * 31f + aimPoint.Y * 131f));
        _configured = true;
        QueueRedraw();
    }

    public override void _Ready()
    {
        LightMask = 0;
        TextureFilter = TextureFilterEnum.Nearest;
        ZIndex = 20;
        if (ResourceLoader.Exists(ArrowTexturePath)) _arrowTexture = ResourceLoader.Load<Texture2D>(ArrowTexturePath);
        if (_configured) MakeArrowPattern();
    }

    private void MakeArrowPattern()
    {
        _arrowOffsets = new Vector2[7];
        float r = Units(Radius) * .68f;
        for (int i = 0; i < _arrowOffsets.Length; i++)
        {
            float angle = _rng.RandfRange(0, Mathf.Tau);
            float distance = Mathf.Sqrt(_rng.Randf()) * r;
            _arrowOffsets[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_configured || _finished) return;
        if (Target is null || !GodotObject.IsInstanceValid(Target) || !Target.IsInsideTree())
        {
            QueueFree();
            return;
        }

        float dt = (float)delta;
        if (!_pulseActive)
        {
            _delay -= dt;
            if (_delay <= 0)
            {
                _pulseActive = true;
                _pulseClock = 0;
                _pulseDamaged = false;
                MakeArrowPattern();
            }
        }
        else
        {
            _pulseClock += dt;
            if (!_pulseDamaged && _pulseClock >= .15f)
            {
                _pulseDamaged = true;
                ResolvePulse();
            }
            if (_pulseClock >= .24f)
            {
                _pulseIndex++;
                if (_pulseIndex >= _pulseCount)
                {
                    _finished = true;
                    QueueFree();
                    return;
                }
                _pulseActive = false;
                _delay = _pulseInterval;
            }
        }
        QueueRedraw();
    }

    private void ResolvePulse()
    {
        var target = Target;
        if (target is null || !GodotObject.IsInstanceValid(target)) return;
        if (target is PlayerCombatController player && player.IsInvulnerable) return;
        if (target.GlobalPosition.DistanceTo(GlobalPosition) > Units(Radius)) return;
        var ray = PhysicsRayQueryParameters2D.Create(GlobalPosition, target.GlobalPosition, 1);
        if (GetWorld2D().DirectSpaceState.IntersectRay(ray).Count != 0) return;
        var health = target.GetNodeOrNull<HealthComponent>("Health") ?? target.GetNodeOrNull<HealthComponent>("HealthComponent");
        Node? attacker = Source is not null && GodotObject.IsInstanceValid(Source) ? Source : null;
        health?.ApplyDamage(new DamageInfo(attacker, DamagePerPulse, "arrow_rain", Origin: GlobalPosition));
    }

    public override void _Draw()
    {
        if (!_configured) return;
        float radius = Units(Radius);
        float blink = .5f + .5f * Mathf.Sin((float)Time.GetTicksMsec() * .012f);
        float alpha = _pulseActive ? .30f : .17f + .08f * blink;
        DrawCircle(Vector2.Zero, radius, new Color(.19f, .52f, .92f, alpha));
        DrawArc(Vector2.Zero, radius, 0, Mathf.Tau, 64, new Color(.58f, .82f, 1f, .94f), 2f, true);
        DrawArc(Vector2.Zero, radius * .86f, 0, Mathf.Tau, 64, new Color(.30f, .70f, 1f, .68f), 1f, true);
        DrawLine(new Vector2(-radius * .22f, 0), new Vector2(radius * .22f, 0), new Color(.76f, .92f, 1f, .6f), 1f);
        DrawLine(new Vector2(0, -radius * .22f), new Vector2(0, radius * .22f), new Color(.76f, .92f, 1f, .6f), 1f);

        if (!_pulseActive) return;
        float flight = Mathf.Clamp(_pulseClock / .15f, 0f, 1f);
        int visible = Mathf.Clamp((int)Mathf.Ceil(flight * _arrowOffsets.Length), 0, _arrowOffsets.Length);
        for (int i = 0; i < visible; i++)
        {
            float local = Mathf.Clamp((flight * _arrowOffsets.Length - i) * .9f, 0f, 1f);
            var offset = _arrowOffsets[i] + new Vector2(0, -Units(82f) * (1f - local));
            float angle = Mathf.Pi * .5f + (i % 3 - 1) * .1f;
            DrawSetTransform(offset, angle, Vector2.One * (.85f * WorldUnit));
            if (_arrowTexture is not null) DrawTexture(_arrowTexture, -_arrowTexture.GetSize() * .5f, new Color(1, 1, 1, .4f + .6f * local));
            else
            {
                DrawLine(new Vector2(0, -5), new Vector2(0, 5), new Color("#6e472c"), 2);
                DrawColoredPolygon(new[] { new Vector2(-3, 4), new Vector2(0, 9), new Vector2(3, 4) }, new Color("#ddd6c0"));
            }
            DrawSetTransform(Vector2.Zero);
        }
    }
}
