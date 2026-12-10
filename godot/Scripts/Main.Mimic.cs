using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Combat;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private EnemyCombatant? _mimicEncounter;

    private static float BaseMimicHealth(int floor) => 36f + floor * 5f;

    private EnemyCombatant? NearbyDormantMimic(Vector2? otherInteractable)
    {
        if (_player is null || !IsInstanceValid(_mimicEncounter)
            || !_mimicEncounter!.CanInteractMimic(_player)) return null;
        var feet = _player.GlobalPosition;
        return otherInteractable is { } other &&
            feet.DistanceSquaredTo(other) < feet.DistanceSquaredTo(_mimicEncounter.GlobalPosition)
            ? null : _mimicEncounter;
    }

    private void ShowMimicPrompt()
    {
        _promptLabel.Text = Bilingual("[E]  Open the chest", "[E]  打開寶箱");
        _promptLabel.AddThemeColorOverride("font_color", new Color("#f3dda7"));
        _promptPanel.Show();
    }

    private void SpawnDungeonMimic(PackedScene enemyScene, FloorProgress progress, List<Vector2> enemySites)
    {
        if (_floor is < 2 or > 4 || _dungeon is null || _worldRoot is null) return;
        string id = FloorEnemyPrefix(_floor, progress) + "mimic";
        if (_deadEnemyIds.Contains(id)) return;
        var rng = new Random(unchecked(_floorSeed ^ 0x3B81C765));
        if (rng.Next(4) != 0 && !_monsterMemory.ContainsKey(id)) return;

        var fixtures = _persistentMarkers.Where(m => m.Floor == _floor && m.Kind is "chest" or "dungeon_event")
            .Select(m => m.Position)
            .Concat(_worldMarkers.Where(m => m.MarkerId.StartsWith("objective-", StringComparison.Ordinal)).Select(m => m.Position))
            .Concat(_dungeon.FurnishingSites.Select(DungeonWorld.CellCenter)).ToArray();
        var rooms = Enumerable.Range(0, _dungeon.GetRoomCount())
            .Where(r => r != _dungeon.GetSpawnRoomId() && r != _dungeon.GetExitRoomId())
            .OrderBy(_ => rng.Next());
        foreach (int room in rooms)
        {
            Rect2I bounds = _dungeon.GetRoomBounds(room);
            if (bounds.Size.X < 3 || bounds.Size.Y < 3) continue;
            var cells = from y in Enumerable.Range(bounds.Position.Y + 1, bounds.Size.Y - 2)
                        from x in Enumerable.Range(bounds.Position.X + 1, bounds.Size.X - 2)
                        let cell = new Vector2I(x, y)
                        where _dungeon.GetRoomIdAt(cell) == room
                            && _dungeon.IsBuildableRoomFloor(cell)
                            && _dungeon.IsBuildableRoomFloor(cell + Vector2I.Down)
                        orderby rng.Next()
                        select DungeonWorld.CellCenter(cell);
            foreach (var point in cells)
            {
                if (point.DistanceSquaredTo(_dungeon.GetSpawnPosition()) < 360 * 360
                    || point.DistanceSquaredTo(_dungeon.GetDescentPosition()) < 250 * 250
                    || fixtures.Any(p => p.DistanceSquaredTo(point) < 110 * 110)
                    || enemySites.Any(p => p.DistanceSquaredTo(point) < 88 * 88)) continue;
                var mimic = enemyScene.Instantiate<EnemyCombatant>();
                mimic.Name = id;
                mimic.Position = point;
                AddCreatureVisual(mimic, "mimic");
                var health = mimic.GetNode<HealthComponent>("Health");
                health.MaxHealth = health.CurrentHealth = BaseMimicHealth(_floor);
                health.Died += killer => OnEnemyDied(id, mimic, killer, treasureReward: true);
                _worldRoot.AddChild(mimic);
                RegisterMonster(mimic, id, "mimic", _floor, _floorSeed);
                _mimicEncounter = mimic;
                return;
            }
        }
    }
}
