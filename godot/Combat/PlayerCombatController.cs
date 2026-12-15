using Godot;
using System.Collections.Generic;
using AbyssalLegacy.Art;
using AbyssalLegacy.Application;

namespace AbyssalLegacy.Combat;

/// <summary>Top-down movement, directional melee, and stamina dodge for a CharacterBody2D root.</summary>
public partial class PlayerCombatController : CharacterBody2D
{
    [Signal] public delegate void AttackStartedEventHandler(Vector2 direction);
    [Signal] public delegate void AttackReleasedEventHandler();
    [Signal] public delegate void AttackHitEventHandler(Node2D target, float damage, Vector2 point);
    [Signal] public delegate void AttackEndedEventHandler();
    [Signal] public delegate void DodgeStartedEventHandler(Vector2 direction);
    [Signal] public delegate void DodgeEndedEventHandler();
    [Signal] public delegate void StaminaChangedEventHandler(float current, float maximum);

    [Export] public NodePath HealthPath { get; set; } = new("Health");
    [Export] public NodePath WeaponPivotPath { get; set; } = new("WeaponPivot");
    [Export] public string PlayerGroup { get; set; } = "player";
    [Export] public float MoveSpeed { get; set; } = 180f;
    /// <summary>World-space scale used by floor transitions to preserve movement and combat proportions.</summary>
    public float WorldUnit { get; set; } = 1f;
    [Export] public float AttackDamage { get; set; } = 16f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float AttackMoveMultiplier { get; set; } = 0.62f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float RecoveryMoveMultiplier { get; set; } = 0.76f;
    [Export] public float MaximumStamina { get; set; } = 60f;
    [Export] public float DodgeCost { get; set; } = 22f;
    [Export] public float DodgeDistance { get; set; } = HeroSwordStroke.RollDistance;
    [Export] public float StaminaRecovery { get; set; } = 18f;
    [Export] public float StaminaRecoveryDelay { get; set; } = 0.4f;
    [Export] public string AttackAction { get; set; } = "attack";
    [Export] public string DodgeAction { get; set; } = "dodge";

    public event System.Action? GuardImpact;
    private HealthComponent? _health;
    private ShieldGuardVisual _guardVisual = null!;
    public bool RunMode { get; set; }
    public bool HasShield { get; set; }
    public bool IsGuarding { get; private set; }
    private bool CanUseShield => _animator is { WorkshopLpcId: not null } trial ? trial.WorkshopLpcHasShield : HasShield;
    public Vector2 GuardFacing => _facing;
    private Node2D? _weaponPivot;
    private Vector2 _facing = Vector2.Right;
    private Vector2 _dodgeDirection;
    private Vector2 _attackDirection;
    private float _attackBuffer;
    private Vector2? _queuedAim;
    private float _stamina;
    private float _impactHold;
    private float _enemyImpactTimer;
    private Vector2 _enemyImpactVelocity;
    private RpgMakerCharacterAnimator? _animator;
    private readonly HashSet<ulong> _hitTargets = new();
    private float _dodgeTimer;
    private float _staminaDelay;
    private float _petrificationRemaining;

    private const int EnemyBodyLayer = 3;
    private const int PlayerBodyLayer = 4;
    private bool _solidPlayerLayer;
    private bool _solidEnemyMask;

    private bool _attackPressedLastFrame;
    private bool _dodgePressedLastFrame;
    private bool _attackSuppressedUntilRelease;

    public const float SprintMultiplier = 1.55f;
    public bool IsSprinting { get; private set; }
    public bool IsAttacking { get; private set; }
    public float AttackElapsed { get; private set; }
    public bool IsDodging => _dodgeTimer > 0;
    public float RollElapsed => HeroSwordStroke.RollDuration - _dodgeTimer;
    public bool IsInvulnerable => IsDodging && RollElapsed < HeroSwordStroke.RollInvulnerableTime;
    public bool IsPetrified => _petrificationRemaining > 0f;
    public float PetrificationRemaining => _petrificationRemaining;
    public float Stamina => _stamina;
    public float MeleeCriticalChance { get; set; }
    public float StaminaRecoveryMultiplier { get; set; } = 1f;

    public void ApplyPetrification(float duration)
    {
        _petrificationRemaining = Mathf.Max(_petrificationRemaining, duration);
    }

    /// <summary>Applies a brief, small recoil after an enemy melee attack really damages the player.</summary>
    public void ReceiveEnemyImpact(Vector2 sourcePosition, float speed = 43f, float duration = 0.065f)
    {
        if (IsInvulnerable || IsGuarding) return;
        var away = (GlobalPosition - sourcePosition).Normalized();
        if (away.LengthSquared() < 0.01f) away = -_facing;
        _enemyImpactVelocity = away * speed * WorldUnit;
        _enemyImpactTimer = Mathf.Max(_enemyImpactTimer, duration);
    }

    public void RecoverStamina(float amount)
    {
        _stamina = Mathf.Min(MaximumStamina, _stamina + amount);
        EmitSignal(SignalName.StaminaChanged, _stamina, MaximumStamina);
    }

    public void SetStaminaCapacity(float capacity, bool refill)
    {
        _stamina = refill ? capacity : Mathf.Clamp(_stamina + capacity - MaximumStamina, 0, capacity);
        MaximumStamina = capacity;
        EmitSignal(SignalName.StaminaChanged, _stamina, MaximumStamina);
    }

    /// <summary>Prevents a UI/world click from also triggering melee during the same held input.</summary>
    public void SuppressAttackUntilRelease()
    {
        _attackSuppressedUntilRelease = true;
        _attackBuffer = 0;
        _queuedAim = null;
    }

    internal void ResetWorkshopLpcCombat()
    {
        if (IsAttacking)
        {
            IsAttacking = false;
            AttackElapsed = 0;
            EmitSignal(SignalName.AttackEnded);
        }
        IsGuarding = false;
        _guardVisual.Reset();
        _animator?.SetGuardPose(0, false);
        SuppressAttackUntilRelease();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventMouseButton { Pressed: true } button || _attackSuppressedUntilRelease
            || !GameBindings.Matches(input, AttackAction)) return;
        _queuedAim = GetCanvasTransform().AffineInverse() * button.Position;
        _attackBuffer = .15f;
    }

    public override void _Ready()
    {
        AddToGroup(PlayerGroup);
        _health = GetNodeOrNull<HealthComponent>(HealthPath);
        _weaponPivot = GetNodeOrNull<Node2D>(WeaponPivotPath);
        _stamina = MaximumStamina;
        _animator = GetNodeOrNull<RpgMakerCharacterAnimator>("RpgMakerCharacterAnimator");
        _guardVisual = new ShieldGuardVisual { Name = "ShieldGuard" };
        AddChild(_guardVisual);
    }

    public override void _PhysicsProcess(double delta)
    {
        var dt = (float)delta;
        _petrificationRemaining = Mathf.Max(0f, _petrificationRemaining - dt);
        IsSprinting = false;
        if (_health?.IsDead == true)
        {
            if (IsDodging) EndDodgeBodyPassage();
            _dodgeTimer = 0;
            IsGuarding = false;
            _guardVisual.Hide();
            _animator?.SetGuardPose(0, false);
            Velocity = Vector2.Zero;
            MoveAndSlide();
            return;
        }

        var move = Input.GetVector("move_left", "move_right", "move_up", "move_down");
        var attackDown = Input.IsActionPressed(AttackAction);
        var dodgeDown = Input.IsActionPressed(DodgeAction);
        // Facing is captured for the full committed swing. This keeps the hit arc,
        // weapon pose and character animation aligned even when the mouse moves.
        if (!IsAttacking && !IsDodging)
        {
            var mouseDirection = GetGlobalMousePosition() - GlobalPosition;
            if (mouseDirection.LengthSquared() > 0.01f)
                _facing = mouseDirection.Normalized();
            else if (move.LengthSquared() > 0.01f)
                _facing = move.Normalized();
        }
        if (_weaponPivot is not null)
            _weaponPivot.Rotation = _facing.Angle();

        if (dodgeDown && !_dodgePressedLastFrame) TryDodge(move);
        if (_enemyImpactTimer > 0 && !IsDodging)
        {
            _enemyImpactTimer = Mathf.Max(0, _enemyImpactTimer - dt);
            _dodgePressedLastFrame = dodgeDown;
            // Allow steering along or away from the impact while keeping its outward recoil.
            var away = _enemyImpactVelocity.Normalized();
            var steering = move - away * Mathf.Min(0f, move.Dot(away));
            Velocity = _enemyImpactVelocity + steering * MoveSpeed * WorldUnit;
            _enemyImpactVelocity = _enemyImpactVelocity.MoveToward(Vector2.Zero, 540f * WorldUnit * dt);
            MoveAndSlide();
            return;
        }

        var workshop = _animator is { WorkshopLpcId: not null } actor ? actor : null;
        IsGuarding = CanUseShield && !IsAttacking && !IsDodging && _stamina > 0
            && Input.IsActionPressed("guard");
        _guardVisual.Step(dt, IsGuarding, _facing, _animator?.NativeScale ?? 1,
            showShield: workshop is null && _animator?.HasLpcShieldWardrobe != true);
        _animator?.SetGuardPose(_guardVisual.RaisedProgress, move.LengthSquared() > .01f);
        if (IsGuarding)
        {
            _attackBuffer = 0;
            _queuedAim = null;
        }
        if (_attackSuppressedUntilRelease)
        {
            if (!attackDown) _attackSuppressedUntilRelease = false;
        }
        else if (attackDown && !_attackPressedLastFrame)
        {
            _attackBuffer = 0.15f;
        }
        if (_impactHold > 0 && !IsDodging)
        {
            _impactHold -= dt;
            _attackPressedLastFrame = attackDown;
            _dodgePressedLastFrame = dodgeDown;
            Velocity = Vector2.Zero;
            return;
        }
        if (_attackBuffer > 0 && !IsGuarding)
        {
            _attackBuffer -= dt;
            if (!IsAttacking && !IsDodging)
            {
                TryStartAttack();
                _attackBuffer = 0;
            }
        }
        _dodgePressedLastFrame = dodgeDown;
        _attackPressedLastFrame = attackDown;

        _staminaDelay = Mathf.Max(0, _staminaDelay - dt);
        if (_staminaDelay <= 0 && _dodgeTimer <= 0 && !IsGuarding)
        {
            var before = _stamina;
            _stamina = Mathf.Min(MaximumStamina, _stamina + StaminaRecovery * StaminaRecoveryMultiplier * dt);
            if (!Mathf.IsEqualApprox(before, _stamina))
                EmitSignal(SignalName.StaminaChanged, _stamina, MaximumStamina);
        }

        if (IsDodging)
        {
            float start = RollElapsed / HeroSwordStroke.RollDuration;
            _dodgeTimer = Mathf.Max(0, _dodgeTimer - dt);
            float end = RollElapsed / HeroSwordStroke.RollDuration;
            // Integral of a front-loaded speed curve keeps travel independent of tick rate.
            static float Travel(float t) => t * (1.5f - .5f * t);
            Velocity = _dodgeDirection * (DodgeDistance * WorldUnit * (Travel(end) - Travel(start)) / dt);
            MoveAndSlide();
            if (!IsDodging)
            {
                EndDodgeBodyPassage();
                Velocity = move * MoveSpeed * WorldUnit;
                EmitSignal(SignalName.DodgeEnded);
            }
            return;
        }

        float commitment = !IsAttacking ? 1f : AttackElapsed < HeroSwordStroke.ActiveEnd ? AttackMoveMultiplier : RecoveryMoveMultiplier;
        IsSprinting = !IsAttacking && !IsGuarding && move.LengthSquared() > .01f
            && (RunMode || Input.IsActionPressed("sprint"));
        float petrifiedSpeed = IsPetrified ? EnemyCombatant.BasiliskPetrificationSpeedMultiplier : 1f;
        float speed = MoveSpeed * (IsGuarding ? .52f : IsSprinting ? SprintMultiplier : 1f) * petrifiedSpeed;
        Velocity = move * speed * WorldUnit * commitment;
        if (IsAttacking && (workshop is null || workshop.WorkshopLpcHasShield)
            && AttackElapsed >= HeroSwordStroke.Windup && AttackElapsed < HeroSwordStroke.LungeEnd)
            Velocity += _attackDirection * HeroSwordStroke.LungeSpeed(AttackElapsed) * WorldUnit;
        var beforeMove = GlobalPosition;
        MoveAndSlide();
        if (!IsAttacking) return;

        float previous = AttackElapsed;
        bool lpc = _animator?.UseLpcWarrior == true;
        float duration = workshop?.WorkshopLpcAttackDuration ?? (lpc ? LpcWarriorStroke.Duration : HeroSwordStroke.Duration);
        float contactStart = workshop?.WorkshopLpcContactStart ?? (lpc ? LpcWarriorStroke.ContactStart : HeroSwordStroke.ContactStart(_attackDirection));
        float contactEnd = workshop is not null ? Mathf.Min(duration, contactStart + .2f)
            : lpc ? LpcWarriorStroke.ContactEnd : HeroSwordStroke.ActiveEnd;
        AttackElapsed = Mathf.Min(duration, previous + dt);
        float release = workshop?.WorkshopLpcReleaseTime ?? (lpc ? LpcWarriorStroke.SlashSoundTime : HeroSwordStroke.Windup);
        if (previous < release && AttackElapsed >= release)
        {
            if (workshop?.WorkshopLpcUsesBow == true) ShootWorkshopArrow(workshop);
            EmitSignal(SignalName.AttackReleased);
        }
        if (workshop?.WorkshopLpcUsesBow != true && workshop?.WorkshopLpcUsesFishingRod != true
            && previous <= contactEnd && AttackElapsed >= contactStart)
            ResolveSweep(previous, AttackElapsed, beforeMove, contactStart, contactEnd, lpc, workshop);
        if (AttackElapsed >= duration)
        {
            IsAttacking = false;
            EmitSignal(SignalName.AttackEnded);
        }
    }

    internal bool TryGuardDamage(DamageInfo hit)
    {
        if (!IsGuarding || !CanUseShield || IsInvulnerable || hit.Source is not EnemyCombatant enemy) return false;
        Vector2 arrival = hit.Origin ?? enemy.GlobalPosition;
        Vector2 toward = GlobalPosition.DirectionTo(arrival);
        if (toward != Vector2.Zero && toward.Dot(_facing) < .46f) return false;

        float cost = Mathf.Clamp(5 + hit.Amount * .34f, 7, 20);
        if (_stamina < cost) return false;
        _stamina -= cost;
        _staminaDelay = StaminaRecoveryDelay + .28f;
        _guardVisual.Impact();
        GuardImpact?.Invoke();
        EmitSignal(SignalName.StaminaChanged, _stamina, MaximumStamina);
        return true;
    }

    private void TryStartAttack()
    {
        if (IsAttacking || IsDodging) return;
        var point = _queuedAim ?? GetGlobalMousePosition();
        _queuedAim = null;
        float aimSnapRange = (_animator?.WorkshopLpcUsesBow == true ? WorkshopArrowRange : 84f) * WorldUnit;
        // Aim at the body the player clicked, including the upper half of a towering enemy.
        foreach (var node in GetTree().GetNodesInGroup("damageable"))
        {
            if (node is not EnemyCombatant enemy || enemy.IsQueuedForDeletion()) continue;
            var visibleBody = enemy.GetNodeOrNull<AnimatedSprite2D>("CreatureSprite");
            if (visibleBody?.SpriteFrames is null || GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition) > aimSnapRange * aimSnapRange) continue;
            var frame = visibleBody.SpriteFrames.GetFrameTexture(visibleBody.Animation, visibleBody.Frame);
            if (frame is null || !new Rect2(-frame.GetSize() / 2, frame.GetSize()).HasPoint(visibleBody.ToLocal(point))) continue;
            point = enemy.GlobalPosition;
            break;
        }
        _attackDirection = GlobalPosition.DistanceSquaredTo(point) < .01f ? _facing : GlobalPosition.DirectionTo(point);
        _facing = _attackDirection;
        _hitTargets.Clear();
        IsAttacking = true;
        AttackElapsed = 0;
        EmitSignal(SignalName.AttackStarted, _facing);
    }

    private void ResolveSweep(float previous, float now, Vector2 beforeMove, float contactStart, float contactEnd, bool lpc,
        RpgMakerCharacterAnimator? workshop)
    {
        float first = Mathf.Max(previous, contactStart);
        float last = Mathf.Min(now, contactEnd);
        // Subdivide fast arc segments even when the physics rate changes.
        int steps = Mathf.Max(1, Mathf.CeilToInt((last - first) * 180));
        float scale = _animator?.NativeScale ?? .95f;
        var targets = GetTree().GetNodesInGroup("damageable");
        bool armed = _animator?.HasWeapon != false;
        var cuttableProps = armed ? GetTree().GetNodesInGroup("blade_cuttable") : null;
        for (int step = 0; step <= steps; step++)
        {
            float sample = Mathf.Lerp(first, last, (float)step / steps);
            LpcWarriorStroke.Blade blade;
            if (lpc)
            {
                float strokeTime = workshop is null ? sample : LpcWarriorStroke.ContactStart + sample - contactStart;
                blade = LpcWarriorStroke.Sample(_attackDirection, strokeTime, armed,
                    oneHanded: workshop is null && _animator?.UsesOneHandedSwing == true);
                if (armed && _animator is { } animator)
                    blade = blade with { Tip = blade.Hand.Lerp(blade.Tip, workshop?.WorkshopLpcReachScale ?? animator.WeaponReachScale) };
            }
            else
            {
                var pose = HeroSwordStroke.SampleContinuous(_attackDirection, sample);
                float reach = armed ? HeroSwordStroke.BladeLength * pose.LengthScale : 9f;
                blade = new(pose.Hilt, pose.Tip(reach));
            }
            var origin = beforeMove.Lerp(GlobalPosition, (sample - previous) / (now - previous));
            Vector2 hand = origin + blade.Hand * scale;
            Vector2 tip = origin + blade.Tip * scale;
            if (cuttableProps is not null)
            {
                foreach (var node in cuttableProps)
                {
                    if (node is not Node2D foliage || node is not IBladeCuttable cuttable || foliage.IsQueuedForDeletion()) continue;
                    var point = foliage.GlobalPosition;
                    if (Geometry2D.GetClosestPointToSegment(point, hand, tip).DistanceSquaredTo(point)
                        > cuttable.ContactRadius * cuttable.ContactRadius) continue;
                    if (MeleePathClear(origin, point)) cuttable.TryCut(hand, tip);
                }
            }
            foreach (var node in targets)
            {
                if (node is not Node2D target || !GodotObject.IsInstanceValid(target) || target == this || target.IsQueuedForDeletion()) continue;
                ulong id = target.GetInstanceId();
                if (_hitTargets.Contains(id)) continue;
                float radius = target switch
                {
                    AbyssalGuardian => 25f * WorldUnit,
                    EnemyCombatant { IsCaveTroll: true } troll => EnemyCombatant.TrollBodyRadius * troll.WorldUnit,
                    EnemyCombatant enemy when enemy.GetNodeOrNull<AnimatedSprite2D>("CreatureSprite") is { } sprite
                        => Mathf.Clamp(8f * sprite.Scale.X / .95f, 8, 16) * WorldUnit,
                    _ => 8f * WorldUnit,
                };
                Vector2 contact = Geometry2D.GetClosestPointToSegment(target.GlobalPosition, hand, tip);
                if (contact.DistanceSquaredTo(target.GlobalPosition) > radius * radius) continue;
                var health = target.GetNodeOrNull<HealthComponent>("Health") ?? target.GetNodeOrNull<HealthComponent>("HealthComponent");
                if (health is null || health.IsDead) continue;
                if (!MeleePathClear(origin, target.GlobalPosition)) continue;
                _hitTargets.Add(id);
                bool critical = MeleeCriticalChance > 0 && GD.Randf() < MeleeCriticalChance;
                float applied = health.ApplyDamage(new DamageInfo(this, critical ? AttackDamage * 1.5f : AttackDamage,
                    critical ? "critical" : "physical", IsCritical: critical));
                if (applied <= 0) continue;
                _impactHold = target is AbyssalGuardian ? .05f : .034f;
                EmitSignal(SignalName.AttackHit, target, applied, contact);
            }
        }
    }

    private bool MeleePathClear(Vector2 from, Vector2 to)
    {
        using var ray = PhysicsRayQueryParameters2D.Create(from, to, 1);
        return GetWorld2D().DirectSpaceState.IntersectRay(ray).Count == 0;
    }

    private void EndDodgeBodyPassage()
    {
        SetCollisionLayerValue(PlayerBodyLayer, _solidPlayerLayer);
        SetCollisionMaskValue(EnemyBodyLayer, _solidEnemyMask);
    }

    private void TryDodge(Vector2 move)
    {
        if (_stamina < DodgeCost || _dodgeTimer > 0) return;
        _stamina = Mathf.Max(0, _stamina - DodgeCost);
        _staminaDelay = StaminaRecoveryDelay;
        if (move.LengthSquared() > 0.01f)
        {
            _dodgeDirection = move.Normalized();
        }
        else
        {
            Vector2 renderedFacing = _animator?.FacingDirection switch
            {
                "up" => Vector2.Up,
                "down" => Vector2.Down,
                "left" => Vector2.Left,
                "right" => Vector2.Right,
                _ => Vector2.Zero,
            };
            _dodgeDirection = renderedFacing.LengthSquared() > 0.01f
                ? renderedFacing : _facing.Normalized();
        }
        _attackBuffer = 0;
        _queuedAim = null;
        _dodgeTimer = HeroSwordStroke.RollDuration;
        _solidPlayerLayer = GetCollisionLayerValue(PlayerBodyLayer);
        _solidEnemyMask = GetCollisionMaskValue(EnemyBodyLayer);
        // Phase both bodies so an enemy's collision recovery cannot tow it along with the roll.
        // The Player Contact layer remains visible to damage areas until their normal hit check.
        SetCollisionLayerValue(PlayerBodyLayer, false);
        SetCollisionMaskValue(EnemyBodyLayer, false);
        _impactHold = 0;
        _enemyImpactTimer = 0;
        if (IsAttacking)
        {
            IsAttacking = false;
            EmitSignal(SignalName.AttackEnded);
        }
        EmitSignal(SignalName.StaminaChanged, _stamina, MaximumStamina);
        EmitSignal(SignalName.DodgeStarted, _dodgeDirection);
    }
}
