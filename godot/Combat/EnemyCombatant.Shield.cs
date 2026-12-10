using Godot;
using AbyssalLegacy.Art;

namespace AbyssalLegacy.Combat;

/// <summary>Reactive shield defense for the sword-and-shield skeleton warrior.</summary>
public partial class EnemyCombatant
{
    private float _shieldGuardCooldown;

    /// <summary>Advance the guard timer on the combat simulation clock.</summary>
    internal void TickShieldGuard(float delta) => _shieldGuardCooldown = Mathf.Max(0, _shieldGuardCooldown - delta);

    /// <summary>
    /// Try to catch an incoming, directional hit on a skeleton warrior's shield.
    /// Returns an additional multiplicative damage reduction (after its normal armor).
    /// </summary>
    internal bool TryShieldBlock(DamageInfo hit, out float extraReduction)
    {
        extraReduction = 0;
        if (Health is null || Health.IsDead || hit.Source is null || hit.Amount <= 0
            || GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator") is not { AssetId: "skeleton_warrior" } animator)
            return false;

        // A shield cannot appear in the middle of a committed telegraph, lunge,
        // recovery, stagger, or knockback. It is a defensive reaction in neutral play.
        if (State is not (CombatState.Idle or CombatState.Chase)
            || _chargeTimer > 0 || _knockbackTimer > 0 || StaggerTimer > 0 || _contactHold > 0)
            return false;

        Vector2 attackerPosition;
        if (hit.Origin is Vector2 origin)
            attackerPosition = origin;
        else if (hit.Source is Node2D source && GodotObject.IsInstanceValid(source))
            attackerPosition = source.GlobalPosition;
        else
            return false;

        Vector2 toAttacker = attackerPosition - GlobalPosition;
        if (toAttacker.LengthSquared() < 0.01f) return false;
        Vector2 facing = animator.CurrentDirection switch
        {
            "north" => Vector2.Up,
            "west" => Vector2.Left,
            "east" => Vector2.Right,
            _ => Vector2.Down,
        };
        // A 120-degree frontal guard cone; attacks from the back and flanks pass through.
        if (facing.Dot(toAttacker.Normalized()) < 0.5f) return false;

        if (_shieldGuardCooldown > 0) return false;
        _shieldGuardCooldown = .19f;
        if (GD.Randf() >= 0.30f) return false;

        _shieldGuardCooldown = .56f;
        _contactHold = .24f;
        float defense = Mathf.Clamp(Health.DamageReduction, 0, 0.95f);
        // Even an unarmored skeleton gets a useful shield catch; armor increases
        // the block's value smoothly, while keeping a hard upper bound.
        extraReduction = Mathf.Clamp(0.22f + defense * 0.64f, 0.22f, 0.82f);
        return true;
    }
}
