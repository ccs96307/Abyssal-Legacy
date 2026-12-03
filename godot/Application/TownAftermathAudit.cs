using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy.Application;

internal static class TownAftermathAudit
{
    internal static void Verify(ProceduralTownExperiment town, List<string> issues)
    {
        foreach (var side in Enum.GetValues<AttackSide>())
        {
            int[] attacks = [0, 32, 55, 100, 100, 100, 100];
            int[] repairs = [0, 0, 0, 0, 48, 70, 100];
            var states = attacks.Select((a, i) => new TownAftermath(town, a, repairs[i], side)).ToArray();
            var repeat = new TownAftermath(town, 55, 0, side);
            foreach (var lot in town.Layout.Buildings)
            {
                var history = states.Select(s => s.Buildings[lot.Id]).ToArray();
                if (history[0].Damage != 0 || history[3].Damage != 100 || history[^1] != history[0]
                    || history[2] != repeat.Buildings[lot.Id] || !history[3].Closed
                    || history.Take(4).Zip(history.Skip(1).Take(3)).Any(p => p.First.Damage > p.Second.Damage)
                    || history.Skip(3).Zip(history.Skip(4)).Any(p => p.First.Damage < p.Second.Damage))
                    issues.Add($"Invalid damage sequence {side} {lot.Id}");
            }
        }
    }
}
