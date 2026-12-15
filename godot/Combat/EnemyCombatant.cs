using Godot;
using System;
using AbyssalLegacy.Art;

namespace AbyssalLegacy.Combat;

/// <summary>Readable approach/telegraph/strike/recovery loop for a basic enemy.</summary>
public partial class EnemyCombatant : CharacterBody2D
{
    [Signal] public delegate void TelegraphStartedEventHandler(Vector2 targetPosition, float duration, string pattern);
    [Signal] public delegate void AttackResolvedEventHandler(bool hit, Vector2 impactPosition, string pattern);
    [Signal] public delegate void AttackCommittedEventHandler(Vector2 direction, string pattern);
    [Signal] public delegate void StaggeredEventHandler(float duration);
    [Signal] public delegate void EnemyDiedEventHandler(Node? killer);
    [Signal] public delegate void AwarenessChangedEventHandler(bool alerted);
    [Signal] public delegate void BurrowerEruptedEventHandler(Vector2 center, int index);

    public enum CombatState { Idle, Chase, Telegraph, Recovery, Staggered, Dead }
    public enum AttackArchetype { Melee, Ranged, Charger }

    [Export] public NodePath HealthPath { get; set; } = new("Health");
    [Export] public string TargetGroup { get; set; } = "player";
    [Export] public float NoticeRange { get; set; } = 184f;
    /// <summary>World-space unit factor used by zoomed campaign floors.</summary>
    public float WorldUnit { get; set; } = 1f;
    private float Units(float value) => value * Mathf.Max(0.001f, WorldUnit);
    [Export] public float AttackRange { get; set; } = 20f;
    [Export] public float MoveSpeed { get; set; } = 34f;
    [Export] public float AttackDamage { get; set; } = 9f;
    [Export] public float TelegraphDuration { get; set; } = 0.56f;
    [Export] public float RecoveryDuration { get; set; } = 0.7f;
    [Export] public float AttackRadius { get; set; } = 23f;
    [Export] public float Cooldown { get; set; } = 0.3f;
    [Export] public string AttackPattern { get; set; } = "lunge";
    [Export] public AttackArchetype Archetype { get; set; } = AttackArchetype.Melee;
    [Export] public bool CanBeKnockedBack { get; set; } = true;
    [Export] public float KnockbackSpeed { get; set; } = 100f;
    [Export] public float KnockbackDuration { get; set; } = 0.15f;
    [Export] public float ChargeSpeed { get; set; } = 190f;
    [Export] public float ProjectileSpeed { get; set; } = 145f;

    protected HealthComponent? Health;
    protected Node2D? Target;
    private Node2D? _playerTarget;
    private Node2D? _rivalTarget;
    private HealthComponent? _rivalTargetHealth;
    private float _targetValidationTimer;
    public string FactionId { get; private set; } = "";
    protected Vector2 TelegraphTarget;
    protected Vector2 AttackDirection = Vector2.Left;
    protected float StateTimer;
    protected float CooldownTimer;
    protected float StaggerTimer;
    protected Vector2 SpawnPosition;
    public CombatState State { get; protected set; } = CombatState.Idle;
    public bool IsAlerted { get; private set; }
    internal Node2D? PursuitTarget => Target;
    internal Func<EnemyCombatant, Vector2, Vector2>? SteerPack { get; set; }
    internal Func<Vector2, Vector2, Vector2?>? PursuitWaypointOverride { get; set; }
    public bool IsTelegraphing => State == CombatState.Telegraph;
    public bool IsCharging => _chargeTimer > 0;
    public float KnockbackRemaining => _knockbackTimer;
    public string CurrentPattern => AttackPattern;
    private float _contactHold;
    private float _knockbackTimer;
    private Vector2 _knockbackVelocity;
    private float _chargeTimer;
    private Vector2 _chargeDirection;
    private bool _chargeHasHit;
    private DungeonWorld? _dungeon;
    private bool _huntsDungeon;
    private const int DungeonHearingTiles = 7;
    private float PursuitSpeed => Units(MoveSpeed * (_huntsDungeon ? 1.5f : 1f));

    internal void ConfigureDungeonHunting(float noticeRange)
    {
        _huntsDungeon = true;
        NoticeRange = Mathf.Max(NoticeRange, noticeRange);
    }

    public override void _Ready()
    {
        Scale *= Vector2.One * Mathf.Max(0.001f, WorldUnit);
        AddToGroup("damageable");
        Health = GetNodeOrNull<HealthComponent>(HealthPath);
        SpawnPosition = GlobalPosition;
        _dungeon = GetParent()?.GetNodeOrNull<DungeonWorld>("DungeonWorld");
        var animation = GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator");
        if (animation is not null) ConfigureArchetype(animation.AssetId);
        if (Health is not null)
        {
            Health.Died += OnDied;
            Health.Damaged += OnDamaged;
        }
        FindTarget();
    }

    public override void _PhysicsProcess(double delta)
    {
        var dt = (float)delta;
        if (State == CombatState.Dead) return;
        if (TickBatDive(dt)) return;
        if (IsMimic && TickMimic(dt)) return;
        if (TickCaveTroll(dt)) return;
        if (TickWispTether(dt)) return;
        if (TickHarpyFeather(dt)) return;
        if (TickBurrower(dt)) return;
        _targetValidationTimer -= dt;
        if (Target is not null && (!GodotObject.IsInstanceValid(Target)
            || (_targetValidationTimer <= 0 && !IsCurrentTargetAlive())))
        {
            if (ReferenceEquals(Target, _rivalTarget)) _rivalTarget = null;
            if (State == CombatState.Telegraph)
            {
                if (IsBurrower) CancelBurrowerSequence(true);
                else if (_isStoneGargoyle) CancelGargoyleDive();
                else
                {
                    State = CombatState.Idle;
                    EmitSignal(SignalName.AttackResolved, false, TelegraphTarget, AttackPattern);
                }
            }
            if (IsCharging) Target = null;
            else FindTarget();
        }
        if (_targetValidationTimer <= 0) _targetValidationTimer = .25f;
        CooldownTimer = Mathf.Max(0, CooldownTimer - dt);
        if (TickGargoyleDive(dt)) return;
        if (TickAmberRipple(dt))
            return;
        TickShieldGuard(dt);
        if (_archeryCooldownRemaining > 0) _archeryCooldownRemaining -= dt;
        if (_contactHold > 0) { _contactHold -= dt; Velocity = Vector2.Zero; return; }
        if (_chargeTimer > 0)
        {
            ProcessCharge(dt);
            return;
        }
        if (_knockbackTimer > 0)
        {
            _knockbackTimer = Mathf.Max(0, _knockbackTimer - dt);
            Velocity = _knockbackVelocity;
            _knockbackVelocity = _knockbackVelocity.MoveToward(Vector2.Zero, Units(KnockbackSpeed) * 8f * dt);
            MoveAndSlide();
            return;
        }
        if (StaggerTimer > 0)
        {
            StaggerTimer = Mathf.Max(0, StaggerTimer - dt);
            Velocity = Vector2.Zero;
            State = StaggerTimer > 0 ? CombatState.Staggered : CombatState.Idle;
            MoveAndSlide();
            return;
        }
        if (Target is null || !GodotObject.IsInstanceValid(Target)) FindTarget();
        if (Target is null)
        {
            if (IsBurrower && State == CombatState.Recovery) EndBurrowerRecovery();
            SetAlerted(false);
            State = CombatState.Idle;
            Velocity = Vector2.Zero;
            MoveAndSlide();
            return;
        }

        if (_playerTarget is PlayerCombatController player && TryRatContactBite(player)) return;

        switch (State)
        {
            case CombatState.Telegraph:
                StateTimer -= dt;
                Velocity = Vector2.Zero;
                if (StateTimer <= 0) ResolveAttack();
                break;
            case CombatState.Recovery:
                StateTimer -= dt;
                Velocity = Vector2.Zero;
                if (StateTimer <= 0)
                {
                    if (IsBurrower) EndBurrowerRecovery();
                    State = CombatState.Chase;
                    Target = PreferredTarget();
                }
                break;
            default:
                var targetPosition = Target.GlobalPosition;
                var offset = targetPosition - GlobalPosition;
                var distance = offset.Length();
                float retention = _huntsDungeon ? 1.85f : 1.65f;
                bool withinAwareness = distance <= Units(NoticeRange) * (IsAlerted ? retention : 1f);
                bool hasLineOfSight = withinAwareness && HasLineOfSight(targetPosition);
                bool alerted = withinAwareness && (IsAlerted || hasLineOfSight || CanHearTarget(targetPosition, distance));
                SetAlerted(alerted);
                if (!alerted)
                {
                    State = CombatState.Idle;
                    Velocity = Vector2.Zero;
                    return;
                }
                if (IsBat)
                {
                    State = CombatState.Chase;
                    TickBatApproach(offset, distance, hasLineOfSight);
                }
                else if (hasLineOfSight && Archetype == AttackArchetype.Ranged && TryRangedBackstep(offset, dt, out var retreat))
                {
                    State = CombatState.Chase;
                    Velocity = retreat;
                }
                else if (UsesRatContactBite && hasLineOfSight && distance <= Units(RatBiteReach))
                {
                    State = CombatState.Chase;
                    Velocity = Vector2.Zero;
                    TryRatContactBite(Target);
                }
                else if (!UsesRatContactBite && hasLineOfSight && distance <= Units(AttackRange) && CooldownTimer <= 0)
                {
                    BeginTelegraph();
                }
                else if (!UsesRatContactBite && hasLineOfSight && Archetype == AttackArchetype.Melee
                    && distance <= Units(Mathf.Min(AttackRange, 28f)) && !HasNode("ContactAura"))
                {
                    // Wait at striking distance during cooldown rather than pressing into the hero.
                    State = CombatState.Chase;
                    Velocity = Vector2.Zero;
                }
                else if (IsBowArcher && hasLineOfSight && distance <= Units(AttackRange))
                {
                    State = CombatState.Chase;
                    Velocity = Vector2.Zero;
                }
                else
                {
                    State = CombatState.Chase;
                    var destination = hasLineOfSight ? targetPosition
                        : PursuitWaypointOverride?.Invoke(GlobalPosition, targetPosition)
                            ?? _dungeon?.PursuitWaypoint(GlobalPosition, targetPosition) ?? targetPosition;
                    var heading = (destination - GlobalPosition).Normalized();
                    Velocity = (SteerPack?.Invoke(this, heading) ?? heading) * PursuitSpeed;
                }
                break;
        }
        MoveAndSlide();
    }

    protected virtual void BeginTelegraph()
    {
        if (_isWisp) { BeginWispTether(); return; }
        if (_isHarpy) { BeginHarpyFeather(); return; }
        if (IsBasilisk) { BeginBasiliskGaze(); return; }
        if (_isStoneGargoyle) { BeginGargoyleTelegraph(); return; }
        if (IsBurrower) { BeginBurrowerTelegraph(); return; }
        if (Target is null) return;
        State = CombatState.Telegraph;
        float windup = TelegraphDuration;
        TelegraphTarget = Target.GlobalPosition;
        AttackDirection = (TelegraphTarget - GlobalPosition).Normalized();
        if (AttackDirection.LengthSquared() < 0.01f) AttackDirection = Vector2.Left;
        if (IsMimic) { AttackPattern = "mimic_lunge"; windup = MimicWindupDuration; }
        else if (Archetype == AttackArchetype.Ranged) AttackPattern = ChooseRangedPattern(ref windup);
        else if (Archetype == AttackArchetype.Charger) AttackPattern = "charge_line";
        StateTimer = windup;
        EmitSignal(SignalName.TelegraphStarted, TelegraphTarget, windup, AttackPattern);
    }

    protected virtual void ResolveAttack()
    {
        if (IsBat) { ResolveBatDive(); return; }
        if (IsBurrower) { ResolveBurrowerTelegraph(); return; }
        if (_isHarpy) { ResolveHarpyFeather(); return; }
        if (IsBasilisk) { ResolveBasiliskGaze(); return; }
        if (Archetype == AttackArchetype.Charger)
        {
            _chargeDirection = IsMimic ? AttackDirection : (TelegraphTarget - GlobalPosition).Normalized();
            if (_chargeDirection.LengthSquared() < 0.01f) _chargeDirection = Vector2.Right;
            _chargeTimer = Mathf.Clamp((TelegraphTarget.DistanceTo(GlobalPosition) + Units(12f)) / Mathf.Max(1, Units(ChargeSpeed)), .15f, .56f);
            _chargeHasHit = false;
            State = CombatState.Recovery;
            EmitSignal(SignalName.AttackCommitted, _chargeDirection, AttackPattern);
            return;
        }

        if (Archetype == AttackArchetype.Ranged)
        {
            if (Target is { } target && IsInstanceValid(target) && GetParent() is { } host)
            {
                ReleaseRangedAttack(host, target);
                RecordArrowRelease();
            }
            EmitSignal(SignalName.AttackCommitted, AttackDirection, AttackPattern);
            EmitSignal(SignalName.AttackResolved, false, TelegraphTarget, AttackPattern);
            State = CombatState.Recovery;
            StateTimer = RangedRecoveryDuration();
            CooldownTimer = Cooldown;
            return;
        }

        EmitSignal(SignalName.AttackCommitted, AttackDirection, AttackPattern);
        if (StartAmberRipple()) return;
        ApplyContactAttack();
        State = CombatState.Recovery;
        StateTimer = RecoveryDuration;
        CooldownTimer = Cooldown;
    }

    private void ApplyContactAttack()
    {
        var hit = false;
        if (Target is not null && GodotObject.IsInstanceValid(Target))
        {
            var playerCombat = Target as PlayerCombatController;
            var delta = Target.GlobalPosition - GlobalPosition;
            var forward = delta.Dot(AttackDirection);
            var side = Mathf.Abs(delta.Cross(AttackDirection));
            var wideSweep = AttackPattern == "sweeping_strike";
            var inStrike = forward >= 0 && forward <= Units(AttackRadius)
                && side <= Units(AttackRadius) * (wideSweep ? 0.88f : 0.52f);
            if (inStrike && HasLineOfSight(Target.GlobalPosition) && playerCombat?.IsInvulnerable != true)
            {
                var health = Target.GetNodeOrNull<HealthComponent>("Health") ?? Target.GetNodeOrNull<HealthComponent>("HealthComponent");
                if (health is not null)
                {
                    hit = health.ApplyDamage(new DamageInfo(this, AttackDamage)) > 0;
                    if (hit) playerCombat?.ReceiveEnemyImpact(GlobalPosition, 72f, .12f);
                }
            }
        }
        EmitSignal(SignalName.AttackResolved, hit, TelegraphTarget, AttackPattern);
    }

    private void ProcessCharge(float delta)
    {
        var before = GlobalPosition;
        _chargeTimer = Mathf.Max(0, _chargeTimer - delta);
        Velocity = _chargeDirection * Units(ChargeSpeed);
        bool blocked = IsMimic ? MoveAndCollide(Velocity * delta) is not null : MoveAndSlide();
        if (!_chargeHasHit && Target is not null && GodotObject.IsInstanceValid(Target)
            && (Target as PlayerCombatController)?.IsInvulnerable != true
            && (!IsMimic || (Target.GlobalPosition - before).Dot(_chargeDirection) >= 0))
        {
            var contact = Geometry2D.GetClosestPointToSegment(Target.GlobalPosition, before, GlobalPosition);
            float radius = Units(IsMimic && Target is PlayerCombatController ? 23f
                : Target is PlayerCombatController ? 15f : 18f);
            if (contact.DistanceTo(Target.GlobalPosition) <= radius && HasLineOfSight(Target.GlobalPosition))
            {
                var health = Target.GetNodeOrNull<HealthComponent>("Health") ?? Target.GetNodeOrNull<HealthComponent>("HealthComponent");
                if (health?.ApplyDamage(new DamageInfo(this, AttackDamage, "charge", Origin: before)) > 0)
                {
                    _chargeHasHit = true;
                    (Target as PlayerCombatController)?.ReceiveEnemyImpact(GlobalPosition, 90f, .14f);
                }
            }
        }
        if (_chargeTimer > 0 && !_chargeHasHit && !blocked) return;

        _chargeTimer = 0;
        Velocity = Vector2.Zero;
        if (IsMimic) SetMimicRecovery(true);
        EmitSignal(SignalName.AttackResolved, _chargeHasHit, GlobalPosition, AttackPattern);
        State = CombatState.Recovery;
        StateTimer = RecoveryDuration;
        CooldownTimer = Cooldown;
    }

    protected bool HasLineOfSight(Vector2 destination)
    {
        using var ray = PhysicsRayQueryParameters2D.Create(GlobalPosition, destination, 1);
        return GetWorld2D().DirectSpaceState.IntersectRay(ray).Count == 0;
    }

    internal bool CanSeeRival(Vector2 position) => HasLineOfSight(position);

    private bool CanHearTarget(Vector2 targetPosition, float distance)
    {
        if (!_huntsDungeon || _dungeon is null) return distance <= Units(82f);
        return distance <= DungeonHearingTiles * DungeonWorld.TileSize
            && _dungeon.CanHearAlongDungeonPath(GlobalPosition, targetPosition, DungeonHearingTiles);
    }

    private void SetAlerted(bool value)
    {
        if (IsAlerted == value) return;
        IsAlerted = value;
        EmitSignal(SignalName.AwarenessChanged, value);
    }

    private void ConfigureArchetype(string assetId)
    {
        switch (assetId)
        {
            case "skeleton_archer":
                ConfigureSkeletonArcher();
                break;
            case "goblin_archer":
                ConfigureGoblinArcher();
                break;
            case "cave_spider":
                Archetype = AttackArchetype.Charger; AttackPattern = "charge_line"; AttackRange = 76f; AttackRadius = 22f; ChargeSpeed = 205f; CanBeKnockedBack = true; KnockbackSpeed = 125f; break;
            case "cave_bat":
                ConfigureBat(elite: false);
                break;
            case "elder_bat":
                ConfigureBat(elite: true);
                break;
            case "giant_rat":
                Archetype = AttackArchetype.Melee; AttackPattern = "lunge"; AttackRange = 24f; AttackRadius = 26f; CanBeKnockedBack = true; KnockbackSpeed = 163f; break;
            case "skeleton_warrior":
                Archetype = AttackArchetype.Melee; AttackPattern = "sweeping_strike"; AttackRange = 35f; AttackRadius = 45f; AttackDamage *= 1.12f; CanBeKnockedBack = false; break;
            case "goblin_captain":
                Archetype = AttackArchetype.Melee; AttackPattern = "sweeping_strike"; AttackRange = 36f; AttackRadius = 46f; break;
            case "mimic":
                ConfigureMimic();
                break;
            case "amber_slime":
                ConfigureAmberSlime();
                break;
            case "stone_gargoyle":
                ConfigureGargoyle();
                break;
            case "basilisk":
                ConfigureBasilisk();
                break;
            case "cave_troll":
                ConfigureCaveTroll();
                break;
            case "will_o_wisp":
                ConfigureWisp();
                break;
            case "harpy":
                ConfigureHarpy();
                break;
            case "giant_burrower":
                ConfigureBurrower();
                break;
        }
    }

    public void ConfigureAttackArchetype(AttackArchetype archetype)
    {
        Archetype = archetype;
        AttackPattern = archetype switch { AttackArchetype.Ranged => "ranged_bolt", AttackArchetype.Charger => "charge_line", _ => "lunge" };
    }

    protected virtual void FindTarget()
    {
        _playerTarget = null;
        foreach (var node in GetTree().GetNodesInGroup(TargetGroup))
        {
            if (node is Node2D target && GodotObject.IsInstanceValid(target))
            {
                _playerTarget = target;
                break;
            }
        }
        Target = PreferredTarget();
    }

    /// <summary>Called by Main's throttled nearby-actor registry; no scene-wide scans happen in the enemy tick.</summary>
    public void ConfigureRivalFaction(string factionId) => FactionId = (factionId ?? "").Trim().ToLowerInvariant();

    /// <summary>Sets or clears an explicitly hostile nearby target. Player target remains the fallback.</summary>
    public void AssignRivalTarget(Node2D? target)
    {
        _rivalTarget = IsLivingTarget(target) ? target : null;
        _rivalTargetHealth = _rivalTarget is null ? null : GetHealth(_rivalTarget);
        if (State is not (CombatState.Telegraph or CombatState.Recovery) && !IsCharging)
            Target = PreferredTarget();
    }

    private Node2D? PreferredTarget() => IsLivingTarget(_rivalTarget) ? _rivalTarget :
        _playerTarget is not null && GodotObject.IsInstanceValid(_playerTarget) ? _playerTarget : null;

    private static HealthComponent? GetHealth(Node2D target)
    {
        return target.GetNodeOrNull<HealthComponent>("Health") ?? target.GetNodeOrNull<HealthComponent>("HealthComponent");
    }

    private bool IsCurrentTargetAlive()
    {
        if (Target is PlayerCombatController) return true;
        if (ReferenceEquals(Target, _rivalTarget) && _rivalTargetHealth is not null)
            return !_rivalTargetHealth.IsDead;
        return Target is not null && IsLivingTarget(Target);
    }

    private static bool IsLivingTarget(Node2D? target)
    {
        if (target is null || !GodotObject.IsInstanceValid(target) || !target.IsInsideTree()) return false;
        if (target is PlayerCombatController) return true;
        if (target is EnemyCombatant enemy) return enemy.State != CombatState.Dead;
        return GetHealth(target) is { IsDead: false };
    }

    protected virtual void OnDamaged(float amount, string kind, Node? source, float current)
    {
        if (kind == "shield_blocked") return;
        HandleCaveTrollDamage(amount, kind, source, current);
        bool wokeMimicThisHit = IsDormantMimic && current > 0;
        if (wokeMimicThisHit) WakeMimic(source as Node2D);
        if (_huntsDungeon && source is PlayerCombatController && amount > 0 && current > 0)
            SetAlerted(true);
        if (IsAmberRippleActive) return;
        if (source is PlayerCombatController && amount > 0) _contactHold = .034f;
        if (_isBat && (_batWindup || _batFlying) && source is PlayerCombatController && amount > 0)
        {
            CancelBatDive();
            State = CombatState.Staggered;
            StaggerTimer = .24f;
            CooldownTimer = Mathf.Max(CooldownTimer, .48f);
            EmitSignal(SignalName.Staggered, StaggerTimer);
            return;
        }
        if (IsBurrowerSequenceActive && State == CombatState.Telegraph && amount > 0)
        {
            CancelBurrowerSequence(true);
            State = CombatState.Staggered;
            StaggerTimer = source is PlayerCombatController ? .2f : .35f;
            CooldownTimer = Mathf.Max(CooldownTimer, .42f);
            EmitSignal(SignalName.Staggered, StaggerTimer);
            return;
        }
        if (CanBeKnockedBack && source is PlayerCombatController player && amount > 0)
        {
            var away = (GlobalPosition - player.GlobalPosition).Normalized();
            if (away.LengthSquared() < 0.01f) away = Vector2.Left;
            _knockbackTimer = KnockbackDuration;
            _knockbackVelocity = away * Units(KnockbackSpeed);
        }
        // Small enemies are visibly interrupted by a player strike, including a short windup cancel.
        if (!wokeMimicThisHit && CanBeKnockedBack && State == CombatState.Telegraph && (amount >= 10f || source is PlayerCombatController))
        {
            State = CombatState.Staggered;
            StaggerTimer = source is PlayerCombatController ? 0.2f : 0.35f;
            EmitSignal(SignalName.Staggered, StaggerTimer);
        }
    }

    protected virtual void OnDied(Node? killer)
    {
        ClearBurrowerSequence();
        ClearHarpyFeather();
        _wispTetherTarget = null;
        ClearCaveTrollMend();
        ClearGargoyleDive();
        ClearBatDive();
        ClearAmberRipple();
        SetMimicRecovery(false);
        State = CombatState.Dead;
        SetAlerted(false);
        Velocity = Vector2.Zero;
        CollisionLayer = 0;
        CollisionMask = 0;
        GetNodeOrNull<EnemyContactAura>("ContactAura")?.SetPhysicsProcess(false);
        RemoveFromGroup("damageable");
        EmitSignal(SignalName.EnemyDied, killer is null ? default(Variant) : killer);
        if (GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator") is not { } animator ||
            animator.Sprite?.SpriteFrames is not { } frames)
        {
            QueueFree();
            return;
        }
        string action = $"death_{animator.CurrentDirection}";
        if (!frames.HasAnimation(action))
        {
            QueueFree();
            return;
        }
        var disposal = CreateTween();
        disposal.TweenInterval(frames.GetFrameCount(action) / frames.GetAnimationSpeed(action) + .12f);
        disposal.TweenCallback(Callable.From(QueueFree));
    }
}
