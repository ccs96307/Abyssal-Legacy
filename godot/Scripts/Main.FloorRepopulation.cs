using System;
using System.Linq;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

public partial class Main
{
    private const double SettledEnemyRespawnChance = .35;

    private static string FloorEnemyPrefix(int floor, FloorProgress progress) => $"enemy-{floor}-{progress.GenerationIndex}-";

    private void RepopulateSettledFloor(int floor)
    {
        if (floor is < 1 or > 4 || !_floorProgress.TryGetValue(floor, out var progress) || !progress.Stable)
            return;

        string prefix = FloorEnemyPrefix(floor, progress);
        var defeated = _deadEnemyIds.Where(id => id.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(id.AsSpan(prefix.Length), out int slot) && slot is >= 0 and < MaxNormalFloorEnemies)
            .OrderBy(id => id, StringComparer.Ordinal).ToArray();
        if (defeated.Length == 0) return;

        // This runs on arrival from another floor. Continuing a saved visit uses
        // the same defeated set and does not gain another encounter roll.
        int visit = ++progress.PopulationVisit;
        var rolls = new Random(FloorGenerationSeed.Resolve(ResolveFloorSeed(floor, progress), floor, visit, 2));
        foreach (string id in defeated)
            if (rolls.NextDouble() < SettledEnemyRespawnChance)
                _deadEnemyIds.Remove(id);
    }

    private string EncounterLootId(string enemyId)
    {
        if (!_floorProgress.TryGetValue(_floor, out var progress) || progress.PopulationVisit == 0 ||
            !enemyId.StartsWith(FloorEnemyPrefix(_floor, progress), StringComparison.Ordinal))
            return enemyId;

        // A fresh encounter can award its own loot while earlier drops and collected
        // item IDs keep their original identity.
        return $"{enemyId}-visit-{progress.PopulationVisit}";
    }
}
