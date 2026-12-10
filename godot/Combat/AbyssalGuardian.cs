using Godot;

namespace AbyssalLegacy.Combat;

/// <summary>Two-phase boss with distinct announced patterns and phase-change visual/audio hooks.</summary>
public partial class AbyssalGuardian : EnemyCombatant
{
    [Signal] public delegate void PhaseChangedEventHandler(int phase);
    [Signal] public delegate void GroundSlamEventHandler(Vector2 center, float radius, float warningDuration);
    [Signal] public delegate void RiftWaveEventHandler(Vector2 direction, float length, float width, float warningDuration);
    [Signal] public delegate void BossDefeatedEventHandler(Node? killer);

    [Export] public float PhaseTwoThreshold { get; set; } = 0.5f;
    [Export] public float SlamRadius { get; set; } = 68f;
    [Export] public float RiftLength { get; set; } = 138f;
    [Export] public float RiftWidth { get; set; } = 18f;

    private int _phase = 1;
    private int _patternIndex = -1;
    private Vector2 _attackDirection;
    private bool _bossDeathSent;
    private const float BaseNotice = 362f;
    private float _baseAttackDamage = 17f;
    private float _baseMoveSpeed = 29f;

    public override void _Ready()
    {
        base._Ready();
        AttackPattern = "sweeping_strike";
        NoticeRange = BaseNotice;
        AttackRange = 53f;
        AttackRadius = 61f;
        CanBeKnockedBack = false;
        MoveSpeed = _baseMoveSpeed;
        AttackDamage = _baseAttackDamage;
        TelegraphDuration = 0.78f;
        RecoveryDuration = 0.8f;
        if (Health is not null) Health.HealthChanged += OnBossHealthChanged;
    }

    internal void SetProgressionCombatStats(float attack, float speed)
    {
        _baseAttackDamage = attack;
        _baseMoveSpeed = speed;
        AttackDamage = attack;
        MoveSpeed = speed * (_phase == 2 ? 43f / 29f : 1f);
    }

    protected override void BeginTelegraph()
    {
        if (Target is null) return;
        _patternIndex = (_patternIndex + 1) % (_phase == 1 ? 2 : 3);
        _attackDirection = (Target.GlobalPosition - GlobalPosition).Normalized();
        AttackPattern = _phase == 1
            ? (_patternIndex == 0 ? "sweeping_strike" : "ground_slam")
            : (_patternIndex == 0 ? "sweeping_strike" : _patternIndex == 1 ? "ground_slam" : "rift_wave");
        TelegraphDuration = _phase == 1 ? 0.78f : 0.62f;
        RecoveryDuration = _phase == 1 ? 0.8f : 0.62f;
        float patternMultiplier = AttackPattern == "ground_slam" ? 21f / 17f : AttackPattern == "rift_wave" ? 19f / 17f : 1f;
        AttackDamage = _baseAttackDamage * patternMultiplier;
        base.BeginTelegraph();
        if (AttackPattern == "ground_slam")
            EmitSignal(SignalName.GroundSlam, GlobalPosition, SlamRadius, TelegraphDuration);
        else if (AttackPattern == "rift_wave")
            EmitSignal(SignalName.RiftWave, _attackDirection, RiftLength, RiftWidth, TelegraphDuration);
    }

    protected override void ResolveAttack()
    {
        EmitSignal(SignalName.AttackCommitted, _attackDirection, AttackPattern);
        var hit = false;
        if (Target is not null && GodotObject.IsInstanceValid(Target))
        {
            var delta = Target.GlobalPosition - GlobalPosition;
            var inRange = AttackPattern switch {
                "ground_slam" => delta.Length() <= SlamRadius,
                "rift_wave" => InRift(delta),
                _ => delta.Length() <= AttackRadius && Mathf.Abs(Mathf.AngleDifference(_attackDirection.Angle(), delta.Angle())) < .95f
            };
            if (inRange && HasLineOfSight(Target.GlobalPosition) && (Target as PlayerCombatController)?.IsInvulnerable != true)
            {
                var health = Target.GetNodeOrNull<HealthComponent>("Health");
                hit = health?.ApplyDamage(new DamageInfo(this, AttackDamage, "abyssal")) > 0;
            }
        }
        EmitSignal(SignalName.AttackResolved, hit, TelegraphTarget, AttackPattern);
        State = CombatState.Recovery;
        StateTimer = RecoveryDuration;
        CooldownTimer = Cooldown;
    }

    private bool InRift(Vector2 delta)
    {
        var forward = delta.Dot(_attackDirection);
        var side = Mathf.Abs(delta.Cross(_attackDirection));
        return forward >= 0 && forward <= RiftLength && side <= RiftWidth * 0.5f;
    }

    private void OnBossHealthChanged(float current, float maximum)
    {
        var next = current / maximum <= PhaseTwoThreshold ? 2 : 1;
        if (next == _phase) return;
        _phase = next;
        MoveSpeed = _baseMoveSpeed * (next == 2 ? 43f / 29f : 1f);
        Cooldown = next == 2 ? 0.18f : 0.3f;
        EmitSignal(SignalName.PhaseChanged, _phase);
    }

    protected override void OnDied(Node? killer)
    {
        if (_bossDeathSent) return;
        _bossDeathSent = true;
        base.OnDied(killer);
        EmitSignal(SignalName.BossDefeated, killer is null ? default(Variant) : killer);
    }
}
