using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy.Combat;

public partial class EnemyCombatant
{
    public const string BasicArrow = "ranged_bolt";
    public const string HomingArrow = "homing_arrow";
    public const string ExplosiveArrow = "explosive_arrow";
    public const string ArrowRain = "arrow_rain";
    private const float EliteArcheryCooldown = 5.2f;

    public bool IsSkeletonArcher { get; private set; }
    private bool IsBowArcher { get; set; }
    public string EliteArcheryPattern { get; private set; } = "";
    private float _archeryCooldownRemaining;
    private bool _firedBasicArrow;

    private void ConfigureSkeletonArcher()
    {
        IsSkeletonArcher = true;
        ConfigureBowArcher(864f, 650f);
    }

    private void ConfigureGoblinArcher() => ConfigureBowArcher(744f, 590f);

    private void ConfigureBowArcher(float range, float speed)
    {
        IsBowArcher = true;
        Archetype = AttackArchetype.Ranged;
        AttackPattern = BasicArrow;
        AttackRange = range;
        NoticeRange = Mathf.Max(range + 96f, NoticeRange);
        AttackRadius = 13f;
        ProjectileSpeed = speed;
        CanBeKnockedBack = true;
        KnockbackSpeed = 90f;
    }

    public void ConfigureEliteArchery(string pattern)
    {
        if (IsSkeletonArcher && pattern is HomingArrow or ExplosiveArrow or ArrowRain)
            EliteArcheryPattern = pattern;
    }

    private bool TryRangedBackstep(Vector2 offset, float timeStep, out Vector2 velocity)
    {
        velocity = Vector2.Zero;
        float standOff = Units(IsBowArcher ? (IsSkeletonArcher ? 52f : 58f) : AttackRange * .38f);
        if (offset.LengthSquared() >= standOff * standOff) return false;
        velocity = -offset.Normalized() * Units(MoveSpeed) * .8f;
        // A cornered bow user can shoot rather than backing into a wall indefinitely.
        return !IsBowArcher || !TestMove(GlobalTransform, velocity * timeStep);
    }

    private string ChooseRangedPattern(ref float windup)
    {
        if (!_firedBasicArrow || _archeryCooldownRemaining > 0 || EliteArcheryPattern.Length == 0)
            return BasicArrow;

        float abilityWindup = EliteArcheryPattern switch
        {
            HomingArrow => .86f,
            ExplosiveArrow => 1.06f,
            _ => 1.20f,
        };
        windup = Mathf.Max(windup, abilityWindup);
        return EliteArcheryPattern;
    }

    private void ReleaseRangedAttack(Node host, Node2D target)
    {
        if (AttackPattern == ArrowRain)
        {
            var rain = new EnemyArrowRain
            {
                Name = "EnemyArrowRain",
                Position = host is Node2D layer ? layer.ToLocal(TelegraphTarget) : TelegraphTarget,
            };
            rain.Configure(this, target, AttackDamage * .45f, WorldUnit, TelegraphTarget);
            host.AddChild(rain);
            return;
        }

        var mode = AttackPattern switch
        {
            HomingArrow => EnemyArrowMode.Homing,
            ExplosiveArrow => EnemyArrowMode.Explosive,
            _ => EnemyArrowMode.Standard,
        };
        var projectile = new EnemyProjectile
        {
            Name = "EnemyBolt",
            Mode = mode,
            Damage = AttackDamage * (mode == EnemyArrowMode.Explosive ? 1.22f : mode == EnemyArrowMode.Homing ? .9f : 1f),
            Speed = ProjectileSpeed * (mode == EnemyArrowMode.Homing ? .76f : 1f),
            HitRadius = IsSkeletonArcher ? 22f : IsBowArcher ? 18f : 12f,
            WorldUnit = WorldUnit,
            Source = this,
            Target = target,
            AttackKind = mode == EnemyArrowMode.Standard ? "arcane_bolt" : AttackPattern,
            MaxTravel = IsBowArcher ? AttackRange + 115f : 280f,
            TurnRateRadiansPerSecond = IsSkeletonArcher && mode == EnemyArrowMode.Homing ? 1.9f : 1.25f,
        };
        host.AddChild(projectile);
        projectile.GlobalPosition = GlobalPosition + AttackDirection * Units(10f);
        if (GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator") is { } animation
            && animation.TryGetProjectileReleasePointToGlobal(out var authoredRelease))
            projectile.SetReleaseVisualOrigin(authoredRelease);
        projectile.Launch(TelegraphTarget);
    }

    private float RangedRecoveryDuration() => Mathf.Max(RecoveryDuration, AttackPattern switch
    {
        HomingArrow => 1.25f,
        // Keep the next ordinary aim line clear of the pending blast or final volley.
        ExplosiveArrow or ArrowRain => 1.95f,
        _ => 0f,
    });

    private void RecordArrowRelease()
    {
        if (AttackPattern == BasicArrow) _firedBasicArrow = true;
        else
        {
            _firedBasicArrow = false;
            _archeryCooldownRemaining = EliteArcheryCooldown;
        }
    }
}
