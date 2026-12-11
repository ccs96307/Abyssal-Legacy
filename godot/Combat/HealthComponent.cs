using Godot;

namespace AbyssalLegacy.Combat;

/// <summary>Single source of truth for current/max health and one-shot death.</summary>
public partial class HealthComponent : Node
{
    [Signal] public delegate void HealthChangedEventHandler(float current, float maximum);
    [Signal] public delegate void DamagedEventHandler(float amount, string kind, Node? source, float current);
    [Signal] public delegate void HealedEventHandler(float amount, float current);
    [Signal] public delegate void DiedEventHandler(Node? killer);

    [Export(PropertyHint.Range, "1,9999,1")] public float MaxHealth { get; set; } = 60f;
    [Export] public float CurrentHealth { get; set; } = 60f;
    [Export(PropertyHint.Range, "0,0.95,0.01")] public float DamageReduction { get; set; } = 0f;
    public float DamageTakenMultiplier { get; set; } = 1f;

    public bool IsDead { get; private set; }
    public float Ratio => MaxHealth <= 0 ? 0 : CurrentHealth / MaxHealth;

    public override void _Ready()
    {
        MaxHealth = Mathf.Max(1, MaxHealth);
        CurrentHealth = Mathf.Clamp(CurrentHealth, 0, MaxHealth);
        IsDead = CurrentHealth <= 0;
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }

    public float ApplyDamage(DamageInfo hit)
    {
        if (IsDead || hit.Amount <= 0 || GetParent() is EnemyCombatant { IsBurrowerUnderground: true }) return 0;
        bool blocked = GetParent() is PlayerCombatController player && player.TryGuardDamage(hit);
        float shieldReduction = 0;
        bool shieldBlocked = !blocked && GetParent() is EnemyCombatant enemy
            && enemy.TryShieldBlock(hit, out shieldReduction);
        float incoming = blocked ? hit.Amount * .22f : hit.Amount;
        if (shieldBlocked) incoming *= 1f - shieldReduction;
        var applied = Mathf.Max(1, incoming * (1f - Mathf.Clamp(DamageReduction, 0, 0.95f)) * DamageTakenMultiplier);
        var before = CurrentHealth;
        CurrentHealth = Mathf.Max(0, CurrentHealth - applied);
        applied = before - CurrentHealth;
        Variant sourceVariant = default;
        if (hit.Source is not null) sourceVariant = hit.Source;
        EmitSignal(SignalName.Damaged, applied, blocked ? "blocked" : shieldBlocked ? "shield_blocked" : hit.Kind, sourceVariant, CurrentHealth);
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        if (CurrentHealth <= 0)
        {
            IsDead = true;
            EmitSignal(SignalName.Died, sourceVariant);
        }
        return applied;
    }

    public float Heal(float amount)
    {
        if (IsDead || amount <= 0) return 0;
        var before = CurrentHealth;
        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        var applied = CurrentHealth - before;
        if (applied > 0)
        {
            EmitSignal(SignalName.Healed, applied, CurrentHealth);
            EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        }
        return applied;
    }

    public void Restore(float current, float maximum)
    {
        MaxHealth = Mathf.Max(1, maximum);
        CurrentHealth = Mathf.Clamp(current, 0, MaxHealth);
        IsDead = CurrentHealth <= 0;
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }
}
