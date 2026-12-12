using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy.Application;

internal enum DungeonHabitat
{
    Threshold,
    RatWarren,
    GoblinDen,
    Ossuary,
    FungalGrotto,
    WebbedCavern,
    CrystalVault,
    GuardianSanctum
}

internal sealed record DungeonEcologyRoom(int Id, int Area, int Connections, int Depth);

/// <summary>Seed-stable room biome assignment, independent of Godot and encounter placement.</summary>
internal static class DungeonEcology
{
    public static DungeonHabitat[] Plan(int seed, int floor, int spawnRoom, int exitRoom,
        DungeonEcologyRoom[] rooms, (int A, int B)[] edges)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(edges);
        if (rooms.Length == 0) return [];

        var byId = new Dictionary<int, int>(rooms.Length);
        for (int i = 0; i < rooms.Length; i++) byId[rooms[i].Id] = i;
        var neighbors = new List<int>[rooms.Length];
        for (int i = 0; i < rooms.Length; i++) neighbors[i] = [];
        foreach (var (a, b) in edges)
        {
            if (!byId.TryGetValue(a, out int ai) || !byId.TryGetValue(b, out int bi) || ai == bi) continue;
            neighbors[ai].Add(bi);
            neighbors[bi].Add(ai);
        }
        foreach (var list in neighbors) list.Sort((a, b) => rooms[a].Id.CompareTo(rooms[b].Id));

        var primary = Theme(floor);
        var result = new DungeonHabitat[rooms.Length];
        Array.Fill(result, primary);
        if (byId.TryGetValue(spawnRoom, out int spawn)) result[spawn] = DungeonHabitat.Threshold;
        if (byId.TryGetValue(exitRoom, out int exit)) result[exit] = DungeonHabitat.GuardianSanctum;

        // Seed one or two rival/ecological pockets. Expanding by a sorted graph frontier makes
        // each pocket contiguous while geometry and depth bias its anchor away from the doorway.
        var reserved = new HashSet<int>();
        if (byId.ContainsKey(spawnRoom)) reserved.Add(spawnRoom);
        if (byId.ContainsKey(exitRoom)) reserved.Add(exitRoom);
        DungeonHabitat[] candidates = SecondaryHabitats(floor);
        if (candidates.Length == 0) return result;

        int eligible = rooms.Count(r => !reserved.Contains(r.Id));
        int patchCount = eligible >= 8 ? 2 : eligible >= 4 ? 1 : 0;
        for (int patch = 0; patch < patchCount; patch++)
        {
            DungeonHabitat habitat = candidates[patch % candidates.Length];
            int anchor = -1;
            ulong best = 0;
            for (int i = 0; i < rooms.Length; i++)
            {
                if (reserved.Contains(rooms[i].Id) || result[i] != primary) continue;
                int depth = Math.Max(0, rooms[i].Depth);
                int area = Math.Max(1, rooms[i].Area);
                int degree = Math.Max(0, rooms[i].Connections);
                ulong score = Mix((uint)seed, (uint)floor, (uint)rooms[i].Id, (uint)(patch + 17)) % 1000;
                // Prefer deeper rooms for hostile colonies, larger chambers for fungal/crystal sites,
                // and avoid highly connected junctions so a habitat reads as a place.
                score += (ulong)depth * 80;
                score += (ulong)Math.Min(area, 10000) * (habitat is DungeonHabitat.FungalGrotto or DungeonHabitat.CrystalVault ? 3UL : 1UL);
                score = score > (ulong)degree * 100 ? score - (ulong)degree * 100 : 0;
                if (anchor < 0 || score > best || (score == best && rooms[i].Id < rooms[anchor].Id))
                { anchor = i; best = score; }
            }
            if (anchor < 0) break;

            int size = eligible >= 12 ? 3 : 2;
            var frontier = new SortedSet<int>(Comparer<int>.Create((a, b) =>
            {
                int compare = Mix((uint)seed, (uint)floor, (uint)rooms[a].Id, (uint)(patch + 91))
                    .CompareTo(Mix((uint)seed, (uint)floor, (uint)rooms[b].Id, (uint)(patch + 91)));
                return compare != 0 ? compare : rooms[a].Id.CompareTo(rooms[b].Id);
            }));
            var queued = new HashSet<int> { anchor };
            frontier.Add(anchor);
            int claimed = 0;
            while (frontier.Count > 0 && claimed < size)
            {
                int next = frontier.Min;
                frontier.Remove(next);
                if (reserved.Contains(rooms[next].Id) || result[next] != primary) continue;
                result[next] = habitat;
                reserved.Add(rooms[next].Id);
                claimed++;
                foreach (int adjacent in neighbors[next])
                    if (!reserved.Contains(rooms[adjacent].Id) && queued.Add(adjacent)) frontier.Add(adjacent);
            }
        }
        return result;
    }

    public static string PickSpecies(int seed, int floor, DungeonHabitat habitat, int slot, int roomOrdinal)
    {
        if (habitat == DungeonHabitat.Threshold)
            return floor == 2 ? "goblin_archer" : floor == 4 ? "skeleton_warrior" : "giant_rat";
        ulong hash = Mix((uint)seed, (uint)floor, (uint)slot, (uint)roomOrdinal);
        return habitat switch
        {
            DungeonHabitat.GoblinDen => roomOrdinal == 0 && hash % 2 == 0 ? "goblin_captain" : "goblin_archer",
            DungeonHabitat.Ossuary when floor == 4 && roomOrdinal == 0 => "tomb_guardian",
            DungeonHabitat.Ossuary => hash % 3 == 0 ? "skeleton_archer" : "skeleton_warrior",
            DungeonHabitat.FungalGrotto => hash % 3 == 0 ? "cave_spider" : "giant_rat",
            DungeonHabitat.WebbedCavern => "cave_spider",
            DungeonHabitat.CrystalVault => hash % 2 == 0 ? "skeleton_archer" : "skeleton_warrior",
            _ => "giant_rat",
        };
    }

    private static DungeonHabitat Theme(int floor) => floor switch
    {
        <= 1 => DungeonHabitat.RatWarren,
        2 => DungeonHabitat.GoblinDen,
        3 => DungeonHabitat.WebbedCavern,
        4 => DungeonHabitat.Ossuary,
        _ => DungeonHabitat.CrystalVault
    };

    private static DungeonHabitat[] SecondaryHabitats(int floor) => floor switch
    {
        <= 1 => [DungeonHabitat.GoblinDen, DungeonHabitat.WebbedCavern],
        2 => [DungeonHabitat.RatWarren, DungeonHabitat.Ossuary],
        3 => [DungeonHabitat.FungalGrotto, DungeonHabitat.RatWarren],
        4 => [DungeonHabitat.CrystalVault, DungeonHabitat.FungalGrotto],
        _ => [DungeonHabitat.Ossuary, DungeonHabitat.WebbedCavern]
    };

    private static ulong Mix(uint seed, uint floor, uint first, uint second)
    {
        unchecked
        {
            ulong value = seed | ((ulong)floor << 32);
            value ^= ((ulong)first << 1) ^ ((ulong)second * 0x9E3779B97F4A7C15UL);
            value ^= value >> 30; value *= 0xBF58476D1CE4E5B9UL;
            value ^= value >> 27; value *= 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }
}
