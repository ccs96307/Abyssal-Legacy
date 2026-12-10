using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    public enum MimicCombatPhase { None, Dormant, Approach, Windup, Lunge, Recovery }

    [Signal] public delegate void MimicWokeEventHandler(Node2D? target);

    private float _mimicRecoveryTimer;
    private const float MimicWindupDuration = .78f;

    public bool IsMimic { get; private set; }
    public bool IsDormantMimic { get; private set; }
    public MimicCombatPhase MimicPhase => !IsMimic || State == CombatState.Dead ? MimicCombatPhase.None
        : IsDormantMimic ? MimicCombatPhase.Dormant
        : IsCharging ? MimicCombatPhase.Lunge
        : _mimicRecoveryTimer > 0 ? MimicCombatPhase.Recovery
        : State == CombatState.Telegraph ? MimicCombatPhase.Windup
        : MimicCombatPhase.Approach;

    private void ConfigureMimic()
    {
        IsMimic = true;
        IsDormantMimic = true;
        Archetype = AttackArchetype.Charger;
        AttackPattern = "mimic_lunge";
        MoveSpeed = 48f;
        NoticeRange = 196f;
        AttackRange = 38f;
        AttackRadius = 24f;
        AttackDamage = 15f;
        ChargeSpeed = 175f;
        RecoveryDuration = .92f;
        CanBeKnockedBack = true;
        KnockbackSpeed = 110f;
        if (GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is { Shape: CircleShape2D bodyCircle } collider)
        {
            collider.Shape = (Shape2D)bodyCircle.Duplicate();
            ((CircleShape2D)collider.Shape).Radius = 14f;
        }
    }

    /// <summary>Activate a dormant mimic when the player presses E close to its chest.</summary>
    public bool TryInteractMimic(Node2D? interactor = null)
    {
        interactor ??= PreferredTarget();
        if (!CanInteractMimic(interactor)) return false;
        WakeMimic(interactor);
        return true;
    }

    public bool CanInteractMimic(Node2D? interactor)
    {
        return IsDormantMimic && State != CombatState.Dead && Health is { IsDead: false }
            && interactor is not null && GodotObject.IsInstanceValid(interactor) && interactor.IsInsideTree()
            && interactor.GlobalPosition.DistanceTo(GlobalPosition) <= Units(38f)
            && HasLineOfSight(interactor.GlobalPosition);
    }

    /// <summary>Wake the mimic from an interaction or the first strike.</summary>
    public void WakeMimic(Node2D? target = null)
    {
        if (!IsDormantMimic || State == CombatState.Dead) return;
        IsDormantMimic = false;
        if (target is not null && GodotObject.IsInstanceValid(target)) Target = target;
        else
        {
            FindTarget();
        }
        if (Target is not null)
        {
            SetAlerted(true);
            CooldownTimer = 0;
            BeginTelegraph();
        }
        EmitSignal(SignalName.MimicWoke, Target is null ? default(Variant) : Target);
    }

    private bool TickMimic(float delta)
    {
        if (_mimicRecoveryTimer > 0)
        {
            _mimicRecoveryTimer = Mathf.Max(0, _mimicRecoveryTimer - delta);
            if (_mimicRecoveryTimer <= 0) SetMimicRecovery(false);
        }
        if (!IsDormantMimic) return false;
        Velocity = Vector2.Zero;
        State = CombatState.Idle;
        return true;
    }

    private void SetMimicRecovery(bool active)
    {
        if (!IsMimic) return;
        _mimicRecoveryTimer = active ? RecoveryDuration : 0;
        if (Health is not null) Health.DamageTakenMultiplier = active ? 1.8f : 1f;
    }
}
