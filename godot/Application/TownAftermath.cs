using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy.Application;

internal enum AttackSide { North, East, South, West }
internal enum BuildingCondition { Sound, Damaged, Rebuilding, Ruined }
internal sealed record TownLoss(int Damage, int Salt, BuildingCondition Condition)
{
    public bool Closed => Condition is BuildingCondition.Ruined or BuildingCondition.Rebuilding;
}

// A snapshot on top of the original lots. Repair always winds back the same
// damage field. World events can supply the inputs without reseeding a town.
internal sealed class TownAftermath
{
    public int Assault { get; }
    public int Repair { get; }
    public AttackSide Side { get; }
    public bool Active => Assault > 0 && Repair < 100;
    public IReadOnlyDictionary<string, TownLoss> Buildings { get; }
    private readonly int min, span;

    public TownAftermath(ProceduralTownExperiment town, int assault, int repair, AttackSide side)
    {
        Assault = Math.Clamp(assault, 0, 100);
        Repair = Math.Clamp(repair, 0, 100);
        Side = side;
        var lots = town.Layout.Buildings;
        var coords = lots.Select(b => Inward(Center(b))).DefaultIfEmpty().ToArray();
        min = coords.Min();
        span = Math.Max(1, coords.Max() - min);
        Buildings = lots.ToDictionary(b => b.Id, b =>
        {
            uint hash = unchecked((uint)town.Layout.Seed ^ 2166136261u);
            foreach (char c in b.Id) hash = unchecked((hash ^ c) * 16777619u);
            int salt = (int)(hash & int.MaxValue);
            // Civic masonry resists small raids. Its reconstruction has priority.
            int resistance = b.IsPlazaFront ? 9 : salt % 13 - 6;
            int damage = Evaluate(Center(b), resistance, out bool working);
            var condition = damage >= 75 ? BuildingCondition.Ruined
                : damage < 25 ? BuildingCondition.Sound
                : working ? BuildingCondition.Rebuilding : BuildingCondition.Damaged;
            return new TownLoss(damage, salt, condition);
        }, StringComparer.Ordinal);
    }

    private static Vector2I Center(ProceduralTownParcels.Building b) =>
        new((int)b.FootprintCells.Average(p => p.X), (int)b.FootprintCells.Average(p => p.Y));

    private int Inward(Vector2I p) => Side switch
    {
        AttackSide.North => p.Y,
        AttackSide.East => -p.X,
        AttackSide.South => -p.Y,
        _ => p.X
    };

    public int At(Vector2I cell) => Evaluate(cell, 0, out _);

    private int Evaluate(Vector2I p, int resistance, out bool working)
    {
        working = false;
        if (!Active) return 0;
        int depth = Math.Clamp((Inward(p) - min) * 100 / span, 0, 100);
        // Advance from the attacked edge. Recover first at the sheltered edge.
        int hit = Math.Clamp(2 * Assault - depth * 9 / 10 - resistance, 0, 100);
        int restored = Math.Clamp(2 * Repair - (100 - depth) * 9 / 10 + resistance, 0, 100);
        working = Repair > 0 && restored > 0;
        return Repair == 0 ? hit : Math.Max(0, hit - restored);
    }
}
