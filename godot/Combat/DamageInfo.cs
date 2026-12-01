using Godot;

namespace AbyssalLegacy.Combat;

public readonly record struct DamageInfo(Node? Source, float Amount, string Kind = "physical", bool IsCritical = false, Vector2? Origin = null);
