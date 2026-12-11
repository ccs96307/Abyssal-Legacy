using System;
using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    public const string TrollClubPattern = "troll_club";
    public const string TrollMendPattern = "troll_mend";
    public const float TrollClubWindup = .70f;
    public const float TrollClubRecovery = 1.05f;
    public const float TrollClubDamage = 16f;
    public const float TrollClubRange = 49f;
    internal const float TrollBodyRadius = 16f;
    public const float TrollMendThreshold = .50f;
    public const float TrollMendDuration = 1.60f;
    public const float TrollMendHealingFraction = .28f;
    public const float TrollMendInterruptRecovery = 1.00f;
    public const float TrollMendRecovery = .72f;
    private const int TrollMendPlayerHitLimit = 2;

    private bool _isCaveTroll;
    private bool _caveTrollMending;
    private bool _caveTrollMendUsed;
    private float _caveTrollMendRemaining;
    private int _caveTrollMendPlayerHits;

    public bool IsCaveTroll => _isCaveTroll;
    public bool IsCaveTrollMending => _caveTrollMending;
    public bool CaveTrollMendUsed => _caveTrollMendUsed;
    public Vector2 CaveTrollLockedDirection => AttackDirection;
    public float CaveTrollMendProgress => _caveTrollMending
        ? Mathf.Clamp(1f - _caveTrollMendRemaining / TrollMendDuration, 0f, 1f) : 0f;

    private void ConfigureCaveTroll()
    {
        _isCaveTroll = true;
        AttackPattern = TrollClubPattern;
        Archetype = AttackArchetype.Melee;
        AttackRange = TrollClubRange;
        AttackRadius = TrollClubRange;
        AttackDamage = TrollClubDamage;
        TelegraphDuration = TrollClubWindup;
        RecoveryDuration = TrollClubRecovery;
        Cooldown = .82f;
        NoticeRange = Mathf.Max(NoticeRange, 260f);
        MoveSpeed = 35f;
        CanBeKnockedBack = false;
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { } collider)
            collider.Shape = new CircleShape2D { Radius = TrollBodyRadius };
    }

    private void HandleCaveTrollDamage(float amount, string kind, Node? source, float current)
    {
        if (!_isCaveTroll || amount <= 0 || current <= 0 || State == CombatState.Dead) return;

        if (_caveTrollMending)
        {
            if (source is not PlayerCombatController) return;
            _caveTrollMendPlayerHits++;
            if (kind == "ember" || _caveTrollMendPlayerHits >= TrollMendPlayerHitLimit)
                CancelCaveTrollMend();
            return;
        }

        if (_caveTrollMendUsed || Health is null || Health.Ratio > TrollMendThreshold
            || Target is null || !GodotObject.IsInstanceValid(Target) || !IsCurrentTargetAlive()) return;

        if (State == CombatState.Telegraph && AttackPattern == TrollClubPattern)
            EmitSignal(SignalName.AttackResolved, false, TelegraphTarget, TrollClubPattern);
        BeginCaveTrollMend();
    }

    private void BeginCaveTrollMend()
    {
        if (_caveTrollMendUsed || Target is null || !GodotObject.IsInstanceValid(Target)) return;
        _caveTrollMendUsed = true;
        _caveTrollMending = true;
        _caveTrollMendPlayerHits = 0;
        _caveTrollMendRemaining = TrollMendDuration;
        AttackDirection = GlobalPosition.DirectionTo(Target.GlobalPosition);
        if (AttackDirection.LengthSquared() < .001f) AttackDirection = Vector2.Left;
        AttackPattern = TrollMendPattern;
        TelegraphTarget = GlobalPosition;
        State = CombatState.Telegraph;
        StateTimer = TrollMendDuration;
        Velocity = Vector2.Zero;
        EmitSignal(SignalName.TelegraphStarted, GlobalPosition, TrollMendDuration, TrollMendPattern);
    }

    private bool TickCaveTroll(float delta)
    {
        if (!_caveTrollMending) return false;

        Velocity = Vector2.Zero;
        if (Target is null || !GodotObject.IsInstanceValid(Target) || !IsCurrentTargetAlive()
            || GetHealth(Target) is { IsDead: true })
        {
            CancelCaveTrollMend();
            MoveAndSlide();
            return true;
        }

        _caveTrollMendRemaining = Mathf.Max(0f, _caveTrollMendRemaining - delta);
        StateTimer = _caveTrollMendRemaining;
        if (_caveTrollMendRemaining > 0f)
        {
            MoveAndSlide();
            return true;
        }

        _caveTrollMending = false;
        float restored = Health?.Heal((Health?.MaxHealth ?? 0f) * TrollMendHealingFraction) ?? 0f;
        State = CombatState.Recovery;
        StateTimer = TrollMendRecovery;
        CooldownTimer = Cooldown;
        AttackPattern = TrollClubPattern;
        MoveAndSlide();
        if (restored > 0f)
        {
            EmitSignal(SignalName.AttackCommitted, AttackDirection, TrollMendPattern);
            EmitSignal(SignalName.AttackResolved, true, GlobalPosition, TrollMendPattern);
        }
        else
        {
            EmitSignal(SignalName.AttackResolved, false, GlobalPosition, TrollMendPattern);
        }
        return true;
    }

    private void CancelCaveTrollMend()
    {
        if (!_caveTrollMending) return;
        _caveTrollMending = false;
        _caveTrollMendRemaining = 0f;
        Velocity = Vector2.Zero;
        State = CombatState.Recovery;
        StateTimer = TrollMendInterruptRecovery;
        CooldownTimer = Cooldown;
        AttackPattern = TrollClubPattern;
        EmitSignal(SignalName.AttackResolved, false, GlobalPosition, TrollMendPattern);
    }

    private void ClearCaveTrollMend()
    {
        if (!_caveTrollMending) return;
        _caveTrollMending = false;
        _caveTrollMendRemaining = 0f;
        EmitSignal(SignalName.AttackResolved, false, GlobalPosition, TrollMendPattern);
    }
}
