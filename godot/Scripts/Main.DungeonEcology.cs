using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private DungeonHabitat[] _dungeonHabitats = [];
    private string[] _dungeonHabitatHudText = [];
    private bool UsesDungeonEcology => _dungeonHabitats.Length > 0;

    public string GetDungeonRoomHabitat(int room) =>
        room >= 0 && room < _dungeonHabitats.Length ? _dungeonHabitats[room].ToString() : "";

    private void PrepareDungeonEcology()
    {
        _dungeonHabitats = [];
        if (_floor is < 1 or > 5 || _dungeon is not { } map || _floorProgress[_floor].EcologyScheme == 0) return;
        int count = map.GetRoomCount();
        var edges = new (int A, int B)[map.GetRoomConnectionCount()];
        var links = new List<int>[count];
        for (int id = 0; id < count; id++) links[id] = [];
        for (int i = 0; i < edges.Length; i++)
        {
            Vector2I edge = map.GetRoomConnectionRooms(i);
            edges[i] = (edge.X, edge.Y);
            links[edge.X].Add(edge.Y);
            links[edge.Y].Add(edge.X);
        }
        int entrance = map.GetSpawnRoomId();
        var depth = new int[count];
        Array.Fill(depth, -1);
        var frontier = new Queue<int>();
        depth[entrance] = 0;
        frontier.Enqueue(entrance);
        while (frontier.TryDequeue(out int room))
        {
            foreach (int next in links[room])
            {
                if (depth[next] >= 0) continue;
                depth[next] = depth[room] + 1;
                frontier.Enqueue(next);
            }
        }

        var rooms = new DungeonEcologyRoom[count];
        for (int id = 0; id < count; id++)
        {
            Vector2I size = map.GetRoomBounds(id).Size;
            rooms[id] = new DungeonEcologyRoom(id, size.X * size.Y, links[id].Count, depth[id]);
        }
        _dungeonHabitats = DungeonEcology.Plan(_floorSeed, _floor, entrance, map.GetExitRoomId(), rooms, edges);
        RefreshDungeonHabitatHudText();
    }

    private void RefreshDungeonHabitatHudText()
    {
        string header = Bilingual($"FLOOR {_floor:00}", $"第 {_floor:00} 層");
        _dungeonHabitatHudText = _dungeonHabitats.Select(habitat => header + " · " + (habitat switch
        {
            DungeonHabitat.Threshold => Bilingual("Vestibule", "入口前廳"),
            DungeonHabitat.RatWarren => Bilingual("Rat Warren", "巨鼠巢區"),
            DungeonHabitat.GoblinDen => Bilingual("Goblin Den", "哥布林據點"),
            DungeonHabitat.Ossuary => Bilingual("Ossuary", "亡者墓室"),
            DungeonHabitat.FungalGrotto => Bilingual("Fungal Grotto", "孢菌洞室"),
            DungeonHabitat.WebbedCavern => Bilingual("Webbed Cavern", "蛛網洞窟"),
            DungeonHabitat.CrystalVault => Bilingual("Crystal Vault", "晶礦洞室"),
            _ => _floor == 5 ? Bilingual("Guardian Sanctum", "守衛聖所") : Bilingual("Descent Chamber", "下行石室"),
        })).ToArray();
    }

    private string? DungeonHabitatHudText()
    {
        if (!UsesDungeonEcology || _player is null || _dungeon is null) return null;
        int room = _dungeon.GetRoomIdAt(DungeonWorld.WorldToCell(_player.Position));
        return room >= 0 && room < _dungeonHabitatHudText.Length ? _dungeonHabitatHudText[room] : null;
    }

    private List<Vector2> SpawnEcologicalDungeonEnemies(PackedScene scene, FloorProgress progress, int count)
    {
        var map = _dungeon!;
        int entrance = map.GetSpawnRoomId();
        int exit = map.GetExitRoomId();
        var fixtures = _persistentMarkers
            .Where(marker => marker.Floor == _floor && marker.Kind is "chest" or "dungeon_event")
            .Select(marker => marker.Position)
            .Concat(_worldMarkers.Where(marker => marker.MarkerId.StartsWith("objective-", StringComparison.Ordinal)).Select(marker => marker.Position))
            .Concat(map.FurnishingSites.Select(DungeonWorld.CellCenter)).ToArray();
        var rng = new Random(_floorSeed ^ 0x7284B1);
        var rooms = Enumerable.Range(0, _dungeonHabitats.Length)
            .Where(room => room != entrance && room != exit)
            .OrderBy(_ => rng.Next()).ToArray();
        var roomSites = new Dictionary<int, Vector2[]>();
        foreach (int room in rooms.Append(entrance))
        {
            var inner = map.GetRoomBounds(room).Grow(-2);
            var sites = new List<Vector2>();
            for (int y = inner.Position.Y; y < inner.End.Y; y++)
            for (int x = inner.Position.X; x < inner.End.X; x++)
            {
                var cell = new Vector2I(x, y);
                if (!map.IsBuildableRoomFloor(cell) || map.GetRoomIdAt(cell) != room) continue;
                Vector2 site = DungeonWorld.CellCenter(cell);
                if (site.DistanceSquaredTo(map.GetDescentPosition()) < 160 * 160
                    || site.DistanceSquaredTo(map.GetSpawnPosition()) < 160 * 160
                    || fixtures.Any(fixture => fixture.DistanceSquaredTo(site) < 110 * 110)) continue;
                sites.Add(site);
            }
            roomSites.Add(room, sites.OrderBy(_ => rng.Next()).ToArray());
        }

        string prefix = FloorEnemyPrefix(_floor, progress);
        RelocateTrainedAmbushes(_floor, progress.GenerationIndex, prefix);
        var placed = new List<Vector2>();
        var populations = new int[_dungeonHabitats.Length];
        var anchors = new Vector2[_dungeonHabitats.Length];
        int slot = 0;

        bool Place(int room, int id, float spacing, Vector2? near = null, bool reinforcement = false)
        {
            if (roomSites[room].Length == 0) return false;
            Vector2 target = near ?? anchors[room];
            var sites = !reinforcement && (near.HasValue || populations[room] > 0)
                ? roomSites[room].OrderBy(site => Math.Abs(site.DistanceTo(target) - (near.HasValue ? 0 : 96)))
                : roomSites[room].AsEnumerable();
            foreach (Vector2 site in sites)
            {
                if (reinforcement && site.DistanceSquaredTo(map.GetSpawnPosition()) < 420 * 420) continue;
                if (placed.Any(previous => previous.DistanceSquaredTo(site) < spacing * spacing)) continue;
                if (populations[room] == 0) anchors[room] = site;
                int ordinal = populations[room]++;
                placed.Add(site);
                SpawnRegularDungeonEnemy(scene, prefix + id, id,
                    DungeonEcology.PickSpecies(_floorSeed, _floor, _dungeonHabitats[room], id, ordinal), site, room);
                return true;
            }
            return false;
        }

        if (Place(entrance, slot, 80, map.GetSpawnPosition() + new Vector2(178, 20))) slot++;
        // Give the room types different population limits. Allocate the first
        // occupants across the map before filling den packs and outlying nests.
        for (int pass = 0; pass < 8 && slot < count; pass++)
        {
            foreach (int room in rooms)
            {
                if (slot == count) break;
                var bounds = map.GetRoomBounds(room);
                int extra = bounds.Size.X * bounds.Size.Y >= 420 ? 1 : 0;
                int limit = _dungeonHabitats[room] switch
                {
                    DungeonHabitat.RatWarren or DungeonHabitat.GoblinDen => 5 + extra,
                    DungeonHabitat.WebbedCavern or DungeonHabitat.Ossuary => 4 + extra,
                    _ => 2 + extra,
                };
                if (pass < limit && Place(room, slot, 80)) slot++;
            }
        }
        void PlaceReturningMonster(int returningSlot)
        {
            string species = _monsterMemory[prefix + returningSlot].Species;
            var preferred = species switch
            {
                "giant_rat" => DungeonHabitat.RatWarren,
                "goblin_archer" or "goblin_captain" => DungeonHabitat.GoblinDen,
                "cave_spider" => DungeonHabitat.WebbedCavern,
                _ => DungeonHabitat.Ossuary,
            };
            foreach (int room in rooms.OrderByDescending(room => _dungeonHabitats[room] == preferred))
                if (Place(room, returningSlot, 80, reinforcement: IsReinforcementSlot(returningSlot))) break;
        }

        foreach (int returningSlot in ReturningMonsterSlots(prefix, slot).Where(id => !IsReinforcementSlot(id)))
            PlaceReturningMonster(returningSlot);

        int reinforcementSlot = FirstReinforcementSlot;
        if (progress.GenerationScheme >= 4)
        {
            int budget = Math.Min(MaxFloorReinforcements, rooms.Length * 2 + 6 * (_floor - 1));
            int end = reinforcementSlot + budget;
            for (int pass = 0; pass < 4 && reinforcementSlot < end; pass++)
            foreach (int room in rooms)
            {
                if (reinforcementSlot == end) break;
                int limit = _dungeonHabitats[room] switch
                {
                    DungeonHabitat.GoblinDen or DungeonHabitat.Ossuary => _floor >= 3 ? 4 : 3,
                    DungeonHabitat.RatWarren or DungeonHabitat.WebbedCavern => 3,
                    _ => 2,
                };
                if (pass < limit && Place(room, reinforcementSlot, 96, reinforcement: true))
                    reinforcementSlot++;
            }
        }

        foreach (int returningSlot in ReturningMonsterSlots(prefix, reinforcementSlot).Where(IsReinforcementSlot))
            PlaceReturningMonster(returningSlot);
        return placed;
    }
}
