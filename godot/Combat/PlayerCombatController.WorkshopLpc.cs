using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy.Combat;

public partial class PlayerCombatController
{
    private const float WorkshopArrowRange = 340f;

    private void ShootWorkshopArrow(RpgMakerCharacterAnimator archer)
    {
        var projectile = new EnemyProjectile
        {
            Name = "WorkshopLpcArrow",
            Source = this,
            Damage = AttackDamage,
            AttackKind = "physical",
            WorldUnit = WorldUnit,
            VisualHeightOffset = -22f * archer.NativeScale,
            Speed = 320f,
            HitRadius = 13f,
            MaxTravel = WorkshopArrowRange,
            TravelTargetGroup = "damageable",
        };
        projectile.TravelHit += (target, damage, point) =>
        {
            if (GodotObject.IsInstanceValid(this) && IsInsideTree())
                EmitSignal(SignalName.AttackHit, target, damage, point);
        };
        GetParent().AddChild(projectile);
        projectile.GlobalPosition = GlobalPosition;
        projectile.SetReleaseVisualOrigin(archer.WorkshopLpcBowReleasePosition());
        projectile.Launch(GlobalPosition + _attackDirection * (WorkshopArrowRange * WorldUnit));
    }
}
