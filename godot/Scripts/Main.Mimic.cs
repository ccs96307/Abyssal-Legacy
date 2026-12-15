using System;
using System.Collections.Generic;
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
        _promptLabel.Text = Bilingual($"[{Binding("interact")}]  Open the chest", $"[{Binding("interact")}]  打開寶箱");
        _promptLabel.AddThemeColorOverride("font_color", new Color("#f3dda7"));
        _promptPanel.Show();
    }

    private void SpawnDungeonMimic(PackedScene enemyScene, FloorProgress progress, List<Vector2> enemySites)
    {
        if (_floor is < 2 or > 4 || _dungeon is null || _worldRoot is null) return;
        string id = FloorEnemyPrefix(_floor, progress) + "mimic";
        bool defeated = _deadEnemyIds.Contains(id);
        var rng = new Random(unchecked(_floorSeed ^ 0x3B81C765));
        if (rng.Next(4) != 0 && !defeated && !_monsterMemory.ContainsKey(id)) return;

        if (FindDungeonEncounterSite(rng, enemySites) is not { } position) return;
        // Keep later encounters in the same place even after defeating this one.
        enemySites.Add(position);
        if (defeated) return;

        var mimic = enemyScene.Instantiate<EnemyCombatant>();
        mimic.Name = id;
        mimic.Position = position;
        AddCreatureVisual(mimic, "mimic");
        var health = mimic.GetNode<HealthComponent>("Health");
        health.MaxHealth = health.CurrentHealth = BaseMimicHealth(_floor);
        health.Died += killer => OnEnemyDied(id, mimic, killer, treasureReward: true,
            countsTowardFloorObjective: !UsesDungeonEcology || _floor != 2);
        _worldRoot.AddChild(mimic);
        RegisterMonster(mimic, id, "mimic", _floor, _floorSeed);
        _mimicEncounter = mimic;
    }
}
