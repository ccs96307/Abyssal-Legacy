using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public sealed partial class OverworldState
{
    private static readonly string[] FrontierNameStarts =
        ["Alder", "Amber", "Bramble", "Cinder", "Cloud", "Dawn", "Dusk", "Elder", "Fallow", "Fern", "Fox", "Glimmer", "Gold", "Hollow", "Iron", "Juniper", "Morrow", "Moss", "North", "Oak", "Rain", "Raven", "Silver", "Thorn"];
    private static readonly string[] FrontierNameEnds =
        ["brook", "crest", "crossing", "fall", "fen", "field", "ford", "glen", "haven", "hearth", "mere", "reach", "rest", "ridge", "stead", "watch", "wick", "wood"];
    private static readonly string[] FrontierZhStarts =
        ["青", "琥", "荊", "燼", "雲", "曉", "暮", "古", "沃", "蕨", "狐", "星", "金", "幽", "鐵", "杜", "遠", "苔", "北", "橡", "雨", "鴉", "銀", "棘"];
    private static readonly string[] FrontierZhEnds =
        ["溪", "峰", "渡", "瀑", "澤", "原", "津", "谷", "港", "爐", "湖", "角", "驛", "嶺", "莊", "烽", "鎮", "林"];

    private void AddFrontierPacks()
    {
        if (GeographyVersion < 6) return;
        var occupied = Towns.Select(town => town.Position)
            .Concat(BanditSites.Select(site => site.Position))
            .Concat(MonsterPacks.Select(pack => pack.Position))
            .Concat(GeographicSites.Select(site => site.Position))
            .Append(Camp).Append(DragonLair.Position).Append(Megabeast.Position).ToHashSet();
        var towns = Towns.Where(town => town.Id.StartsWith("frontier-", StringComparison.Ordinal))
            .OrderBy(town => FrontierHash(Seed, town.Position)).ThenBy(town => town.Id, StringComparer.Ordinal).ToArray();
        int wanted = 8 + (int)(FrontierHash(Seed ^ 0x5A71, new Vector2I(31, 47)) % 5);
        var packs = MonsterPacks.ToList();
        foreach (var town in towns)
        {
            if (packs.Count - MonsterPacks.Count >= wanted) break;
            var candidates = new[] { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left }
                .Select(direction => town.Position + direction)
                .Where(point => !occupied.Contains(point) && CellAt(point) is { Passable: true }
                    && IsDrySite(point) && HasDryPassage(town.Position, point))
                .OrderBy(point => FrontierHash(Seed, point)).ToArray();
            if (candidates.Length == 0) continue;
            var position = candidates[0];
            occupied.Add(position);
            uint hash = FrontierHash(Seed ^ town.Position.X, position);
            packs.Add(new OverworldMonsterPack($"frontier-pack-{town.Id}", "Frontier raiders", "邊地襲擊者",
                position, 8 + (int)(hash % 5)));
        }
        MonsterPacks = packs.ToArray();
    }

    /// <summary>Appends stable frontier settlements after the campaign's original entities exist.</summary>
    private void AddFrontierTowns()
    {
        if (GeographyVersion < 6 || Geography is null) return;
        var occupied = Towns.Select(town => town.Position)
            .Concat(BanditSites.Select(site => site.Position))
            .Concat(MonsterPacks.Select(pack => pack.Position))
            .Append(Camp).Append(DragonLair.Position).Append(Megabeast.Position)
            .Append(SurfaceGeography.MainlandLanding + CampaignOffset)
            .Append(SurfaceGeography.IslandLanding + CampaignOffset).ToHashSet();
        var candidates = _cells.Where(cell => cell.Passable
                && Manhattan(cell.Position, Camp) >= 20
                && !(cell.Position.X >= CampaignOffset.X && cell.Position.X < CampaignOffset.X + Width
                    && cell.Position.Y >= CampaignOffset.Y && cell.Position.Y < CampaignOffset.Y + Height)
                && !occupied.Contains(cell.Position))
            .Select(cell => (cell.Position, Hash: FrontierHash(Seed, cell.Position)))
            .OrderBy(item => item.Hash).ThenBy(item => item.Position.Y).ThenBy(item => item.Position.X).ToArray();

        int targetCount = 36 + (int)(FrontierHash(Seed ^ 0x63A5, new Vector2I(17, 29)) % 9);
        var selected = new List<Vector2I>(targetCount);
        foreach (int separation in new[] { 9, 7, 5 })
        {
            foreach (var candidate in candidates)
            {
                if (selected.Count >= targetCount) break;
                if (occupied.Contains(candidate.Position) || selected.Any(point => Manhattan(point, candidate.Position) < separation)) continue;
                if (!IsDrySite(candidate.Position)) continue;
                selected.Add(candidate.Position);
                occupied.Add(candidate.Position);
            }
            if (selected.Count >= targetCount) break;
        }

        var frontier = new List<OverworldTown>(selected.Count);
        var usedEnglishNames = Towns.Select(town => town.NameEn).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var usedChineseNames = Towns.Select(town => town.NameZh).ToHashSet(StringComparer.Ordinal);
        for (int index = 0; index < selected.Count; index++)
        {
            var position = selected[index];
            uint hash = FrontierHash(Seed ^ (index * 7919), position);
            string id = $"frontier-{index + 1:00}";
            int nameStart = (int)(hash % (uint)FrontierNameStarts.Length);
            int nameEnd = (int)((hash >> 8) % (uint)FrontierNameEnds.Length);
            string nameEn = "";
            for (int attempt = 0; attempt < FrontierNameStarts.Length * FrontierNameEnds.Length; attempt++)
            {
                string candidate = FrontierNameStarts[(nameStart + attempt / FrontierNameEnds.Length) % FrontierNameStarts.Length]
                    + FrontierNameEnds[(nameEnd + attempt % FrontierNameEnds.Length) % FrontierNameEnds.Length];
                if (!usedEnglishNames.Add(candidate)) continue;
                nameEn = candidate;
                break;
            }
            int zhStart = (int)((hash >> 16) % (uint)FrontierZhStarts.Length);
            int zhEnd = (int)((hash >> 24) % (uint)FrontierZhEnds.Length);
            string nameZh = "";
            for (int attempt = 0; attempt < FrontierZhStarts.Length * FrontierZhEnds.Length; attempt++)
            {
                string candidate = FrontierZhStarts[(zhStart + attempt / FrontierZhEnds.Length) % FrontierZhStarts.Length]
                    + FrontierZhEnds[(zhEnd + attempt % FrontierZhEnds.Length) % FrontierZhEnds.Length] + "鎮";
                if (!usedChineseNames.Add(candidate)) continue;
                nameZh = candidate;
                break;
            }
            if (nameEn.Length == 0 || nameZh.Length == 0)
                throw new InvalidOperationException("Could not allocate a unique frontier settlement name.");
            int population = 32 + (int)((hash >> 5) % 169);
            int use = 2 + (int)((hash >> 13) % 5);
            int production = use + 1 + (int)((hash >> 21) % 3);
            frontier.Add(new OverworldTown(id, nameEn, nameZh, position,
                (hash & 1) == 0 ? "faction-lantern" : "faction-ember", population,
                72 + (int)((hash >> 3) % 75), 82 + (int)((hash >> 10) % 19), use, production));
        }
        Towns = Towns.Concat(frontier).ToArray();
    }

    /// <summary>Extends the existing campaign trail tree with one A* branch per frontier town.</summary>
    private void AddFrontierRoads(List<OverworldRoad> trails)
    {
        if (GeographyVersion < 6 || trails.Count == 0) return;
        var towns = Towns.Where(town => town.Id.StartsWith("frontier-", StringComparison.Ordinal))
            .OrderBy(town => Towns.Where(other => !other.Id.StartsWith("frontier-", StringComparison.Ordinal))
                .Min(other => Manhattan(other.Position, town.Position)))
            .ThenBy(town => town.Id, StringComparer.Ordinal).ToArray();
        var roadForest = _roadEdges.SelectMany(edge => new[] { edge.First, edge.Second })
            .Concat(Towns.Where(town => !town.Id.StartsWith("frontier-", StringComparison.Ordinal))
                .Select(town => town.Position)).Distinct().ToList();
        foreach (var town in towns)
        {
            var path = FindFrontierRoadPath(town.Position, roadForest);
            if (path.Count < 2)
            {
                // An island without a dry crossing starts its own sparse trail tree.
                roadForest.Add(town.Position);
                continue;
            }
            for (int i = 1; i < path.Count; i++) AddRoadEdge(path[i - 1], path[i]);
            trails.Add(new OverworldRoad($"trail-{trails.Count}", path));
            roadForest.AddRange(path);
        }
    }

    private List<Vector2I> FindFrontierRoadPath(Vector2I destination, IReadOnlyCollection<Vector2I> roadForest)
    {
        // Search outward from the destination so an island town never forces a
        // full traversal of the mainland component to prove no bridge exists.
        var sources = roadForest.Distinct().OrderBy(point => Manhattan(point, destination))
            .ThenBy(point => point.Y).ThenBy(point => point.X).Take(8).ToArray();
        if (sources.Length == 0) return new List<Vector2I>();
        var distance = new Dictionary<Vector2I, float>();
        var previous = new Dictionary<Vector2I, Vector2I>();
        var queue = new PriorityQueue<Vector2I, (float Estimate, int Tie)>();
        int tie = 0;
        int Heuristic(Vector2I point)
        {
            int best = int.MaxValue;
            foreach (var source in sources) best = Math.Min(best, Manhattan(point, source));
            return best;
        }
        distance[destination] = 0;
        queue.Enqueue(destination, (Heuristic(destination), tie++));
        Vector2I? reached = null;
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
        while (queue.TryDequeue(out var at, out var priority))
        {
            if (!distance.TryGetValue(at, out float current)) continue;
            int remaining = Heuristic(at);
            float expected = current + remaining;
            if (priority.Estimate > expected + .001f) continue;
            if (remaining == 0) { reached = at; break; }
            foreach (var direction in directions)
            {
                var next = at + direction;
                var cell = CellAt(next);
                if (cell is not { Passable: true }) continue;
                var biome = cell.Biome;
                float stepCost = biome switch
                {
                    OverworldBiome.Marsh => 1.55f,
                    OverworldBiome.Highland => 1.35f,
                    OverworldBiome.Forest => 1.15f,
                    OverworldBiome.Snowfield => 1.25f,
                    _ => 1f,
                };
                float candidate = current + stepCost;
                if (distance.TryGetValue(next, out float old) && candidate >= old) continue;
                if (!IsDrySite(next) || !HasDryPassage(at, next)) continue;
                distance[next] = candidate;
                previous[next] = at;
                queue.Enqueue(next, (candidate + Heuristic(next), tie++));
            }
        }
        if (reached is not { } source) return new List<Vector2I>();
        var path = new List<Vector2I> { source };
        var cursor = source;
        while (previous.TryGetValue(cursor, out var parent)) { cursor = parent; path.Add(cursor); }
        return path;
    }

    /// <summary>Nearby local packs raid their associated frontier towns at a low frequency.</summary>
    private void AdvanceFrontiers()
    {
        if (GeographyVersion < 6 || Day < 4 || Day % 4 != 0) return;
        var packs = MonsterPacks.Where(pack => pack.Id.StartsWith("frontier-pack-frontier-", StringComparison.Ordinal)
                && pack.Hostile && pack.Count > 0)
            .OrderBy(pack => pack.Id, StringComparer.Ordinal).ToArray();
        if (packs.Length == 0) return;
        int packIndex = (int)(unchecked((uint)(Day / 4) + (uint)Seed) % (uint)packs.Length);
        var pack = packs[packIndex];
        string targetId = pack.Id["frontier-pack-".Length..];
        var town = Towns.FirstOrDefault(candidate => candidate.Id == targetId && !candidate.IsRuined);
        if (town is null || Manhattan(pack.Position, town.Position) > 1) return;
        town.Supplies = Math.Max(0, town.Supplies - 10 - pack.Count);
        DamageTown(town, 10 + 2 * pack.Count, OverworldEventKind.BeastAttack,
            $"{pack.Species} raid {town.NameEn}", $"{pack.SpeciesZh}襲擊{town.NameZh}");
    }

    private static uint FrontierHash(int seed, Vector2I point)
    {
        uint hash = unchecked((uint)seed) ^ unchecked((uint)(point.X * 73856093))
            ^ unchecked((uint)(point.Y * 19349663));
        hash ^= hash >> 16;
        hash *= 0x7FEB352Du;
        hash ^= hash >> 15;
        hash *= 0x846CA68Bu;
        return hash ^ (hash >> 16);
    }
}
