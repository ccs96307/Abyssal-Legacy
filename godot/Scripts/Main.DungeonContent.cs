using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Art;
using AbyssalLegacy.Application;
using AbyssalLegacy.Combat;

namespace AbyssalLegacy;

public partial class Main
{
    private readonly record struct DungeonEventScene(string Key, string Name, string Detail, string Icon);

    private Vector2? FindDungeonEncounterSite(Random rng, IReadOnlyList<Vector2> enemySites, Vector2? reservedSite = null,
        DungeonHabitat? habitat = null)
    {
        if (_dungeon is not { } dungeon) return null;
        var fixtures = _persistentMarkers.Where(m => m.Floor == _floor && m.Kind is "chest" or "dungeon_event")
            .Select(m => m.Position)
            .Concat(_worldMarkers.Where(m => m.MarkerId.StartsWith("objective-", StringComparison.Ordinal)).Select(m => m.Position))
            .Concat(dungeon.FurnishingSites.Select(DungeonWorld.CellCenter)).ToArray();
        int reservedRoom = reservedSite is { } site ? dungeon.GetRoomIdAt(DungeonWorld.WorldToCell(site)) : -1;
        var rooms = Enumerable.Range(0, dungeon.GetRoomCount())
            .Where(r => r != dungeon.GetSpawnRoomId() && r != dungeon.GetExitRoomId() && r != reservedRoom)
            .OrderByDescending(r => UsesDungeonEcology && _dungeonHabitats[r] == habitat)
            .ThenBy(_ => rng.Next());
        foreach (int room in rooms)
        {
            Rect2I bounds = dungeon.GetRoomBounds(room);
            if (bounds.Size.X < 3 || bounds.Size.Y < 3) continue;
            var cells = from y in Enumerable.Range(bounds.Position.Y + 1, bounds.Size.Y - 2)
                        from x in Enumerable.Range(bounds.Position.X + 1, bounds.Size.X - 2)
                        let cell = new Vector2I(x, y)
                        where dungeon.GetRoomIdAt(cell) == room
                            && dungeon.IsBuildableRoomFloor(cell)
                            && dungeon.IsBuildableRoomFloor(cell + Vector2I.Down)
                        orderby rng.Next()
                        select DungeonWorld.CellCenter(cell);
            foreach (var point in cells)
            {
                if (point.DistanceSquaredTo(dungeon.GetSpawnPosition()) < 360 * 360
                    || point.DistanceSquaredTo(dungeon.GetDescentPosition()) < 250 * 250
                    || (reservedSite is { } prior && point.DistanceSquaredTo(prior) < 250 * 250)
                    || fixtures.Any(p => p.DistanceSquaredTo(point) < 110 * 110)
                    || enemySites.Any(p => p.DistanceSquaredTo(point) < 88 * 88)) continue;
                return point;
            }
        }
        return null;
    }

    private void SpawnDungeonSideEncounters(PackedScene enemyScene, FloorProgress progress, IReadOnlyList<Vector2> enemySites)
    {
        if (_worldRoot is null || _floor is < 1 or > 4) return;
        var (species, siteSalt) = _floor switch
        {
            1 => ("cave_troll", 0x38927217),
            2 => ("basilisk", 0x37BB8D51),
            3 => ("amber_slime", 0x579A1F2D),
            _ => ("stone_gargoyle", 0x5E618ADF),
        };
        Vector2? primarySite = SpawnDungeonSideEncounter(enemyScene, progress, enemySites, species, siteSalt);
        if (_floor == 2)
            SpawnDungeonSideEncounter(enemyScene, progress, enemySites,
                "giant_burrower", 0x72E9A6BB, primarySite, countsTowardFloorObjective: false);
        else if (_floor == 3)
            SpawnDungeonSideEncounter(enemyScene, progress, enemySites, "will_o_wisp", 0x4E0F39B5, primarySite);
        else if (_floor == 4)
            SpawnDungeonSideEncounter(enemyScene, progress, enemySites, "harpy", 0x1F794EB3, primarySite);
    }

    private Vector2? SpawnDungeonSideEncounter(PackedScene enemyScene, FloorProgress progress,
        IReadOnlyList<Vector2> enemySites, string species, int siteSalt, Vector2? reservedSite = null,
        bool countsTowardFloorObjective = true)
    {
        DungeonHabitat habitat = species switch
        {
            "cave_troll" => DungeonHabitat.RatWarren,
            "basilisk" => DungeonHabitat.Ossuary,
            "giant_burrower" => DungeonHabitat.RatWarren,
            "amber_slime" or "will_o_wisp" => DungeonHabitat.FungalGrotto,
            _ => DungeonHabitat.CrystalVault,
        };
        if (_worldRoot is null || FindDungeonEncounterSite(new Random(_floorSeed ^ siteSalt), enemySites,
            reservedSite, habitat) is not { } position) return null;
        string id = FloorEnemyPrefix(_floor, progress) + species;
        // Reserve the encounter's original site even after it is defeated.
        if (_deadEnemyIds.Contains(id)) return position;

        var enemy = enemyScene.Instantiate<EnemyCombatant>();
        enemy.Name = id;
        enemy.Position = position;
        AddCreatureVisual(enemy, species);
        var health = enemy.GetNode<HealthComponent>("Health");
        health.MaxHealth = health.CurrentHealth = DungeonEnemyBaseHealth(_floor);
        health.Died += killer => OnEnemyDied(id, enemy, killer, countsTowardFloorObjective: countsTowardFloorObjective && (!UsesDungeonEcology || _floor != 2));
        _worldRoot.AddChild(enemy);
        RegisterMonster(enemy, id, species, _floor, _floorSeed);
        return position;
    }

    private void SpawnDungeonEvents()
    {
        if (_floor is < 1 or > 4 || _dungeon is null) return;
        int generation = _floorProgress[_floor].GenerationIndex;
        string prefix = $"dungeon-event-{_floor}-{generation}-";
        if (_persistentMarkers.Any(x => x.Id.StartsWith(prefix, StringComparison.Ordinal))) return;

        var scenes = new[]
        {
            new DungeonEventScene("spring",
                Bilingual(_floor == 2 ? "Goblin's Rest" : "Wayfarer's Spring", _floor == 2 ? "哥布林歇腳處" : "旅人泉眼"),
                Bilingual("Cool water still seeps through the old stone. Drink and catch your breath.", "清泉仍從古老石縫滲出。喝一口，稍作喘息。"), "res://Assets/Art/Icons/heart.png"),
            new DungeonEventScene("ambush",
                Bilingual(_floor == 2 ? "Goblin Alarm Lever" : "Hidden Alarm Lever", _floor == 2 ? "哥布林警報拉桿" : "隱藏警報拉桿"),
                Bilingual("A cord runs from the lever into the side rooms. Pulling it may alert a patrol.", "一條細繩從拉桿通往側室。拉動它可能會驚動巡邏隊。"), "res://Assets/Art/Interface/Gear/Pixel/Fang.png"),
            new DungeonEventScene("cache",
                Bilingual(_floor == 2 ? "Goblin Tribute Cache" : "Forgotten Supply Cache", _floor == 2 ? "哥布林貢品箱" : "遺忘的補給箱"),
                Bilingual("The sealed chest still holds a useful supply. Press Space to open it.", "密封的箱子裡還有一份補給。按 Space 打開。"), "res://Assets/Art/Interface/Gear/Pixel/Timber.png"),
            new DungeonEventScene("spores",
                Bilingual(_floor == 3 ? "Blue Spore Bloom" : "Unstable Dust Bloom", _floor == 3 ? "藍色孢子花" : "不穩定的塵霧"),
                Bilingual("The cloud stings your lungs, but a few coins glint beneath it. Press Space to brave it.", "孢霧刺痛你的肺部，底下卻閃著幾枚硬幣。按 Space 冒險一試。"), "res://Assets/Art/Interface/Gear/Pixel/Ash.png"),
            new DungeonEventScene("cistern",
                Bilingual("The Drowned Cistern", "沉沒蓄水池"),
                Bilingual("Clear water and a glinting purse rest below the cracked rim. Choose what to risk.", "裂開的池沿下有清水與閃亮錢袋。選擇要冒的風險。"), "res://Assets/Art/Interface/Gear/Pixel/Timber.png"),
            new DungeonEventScene("reliquary",
                Bilingual("The Unmoored Reliquary", "失衡聖匣"),
                Bilingual("Leave a prayer or pry a silver amulet from the broken stone.", "可在聖匣前祈禱，或冒著被斷石割傷的風險取出銀護符。"), "res://Assets/Art/Icons/relic.png"),
        };

        var rng = new Random(unchecked(_floorSeed ^ (generation * 0x2D91) ^ 0x6E7A));
        var available = Enumerable.Range(0, _dungeon.GetRoomCount())
            .Where(id => id != _dungeon.GetSpawnRoomId() && id != _dungeon.GetExitRoomId())
            .OrderBy(_ => rng.Next()).ToList();
        if (available.Count == 0) return;
        const int classicSceneCount = 4;
        var placed = new List<Vector2>();
        var sceneOrder = Enumerable.Range(0, classicSceneCount).OrderBy(_ => rng.Next()).ToList();
        if (_dungeon.InitialGenerationScheme >= DungeonWorld.ExpandedGenerationScheme)
        {
            int specialCount = rng.Next(1, 3);
            sceneOrder.AddRange(Enumerable.Range(classicSceneCount, scenes.Length - classicSceneCount)
                .OrderBy(_ => rng.Next()).Take(specialCount));
        }
        int count = Math.Min(sceneOrder.Count, available.Count);
        var chest = _persistentMarkers.FirstOrDefault(x => x.Floor == _floor && x.Kind == "chest");
        if (chest is not null) placed.Add(chest.Position);
        for (int i = 0; i < count; i++)
        {
            var scene = scenes[sceneOrder[i]];
            DungeonHabitat preferred = scene.Key switch
            {
                "ambush" => _floor == 4 ? DungeonHabitat.Ossuary : DungeonHabitat.GoblinDen,
                "spores" or "spring" or "cistern" => DungeonHabitat.FungalGrotto,
                "reliquary" => DungeonHabitat.Ossuary,
                _ => DungeonHabitat.GoblinDen,
            };
            int roomId = UsesDungeonEcology
                ? available.FirstOrDefault(room => _dungeonHabitats[room] == preferred, available[0])
                : available[0];
            available.Remove(roomId);
            Vector2 position = FindWalkablePointInRoom(rng, roomId, 210, placed);
            placed.Add(position);
            string id = prefix + i + "-" + scene.Key;
            _persistentMarkers.Add(new MarkerRecord(id, _floor, "dungeon_event", scene.Name, scene.Detail, position, scene.Icon, false));
        }
    }

    /// <summary>Resolves the bounded, one-time effect attached to a generated dungeon scene.</summary>
    public void ResolveDungeonEvent(WorldMarker marker)
    {
        var record = _persistentMarkers.FirstOrDefault(x => x.Id == marker.MarkerId && x.Kind == "dungeon_event");
        if (record is null || record.Used || _activeCharacter is null) return;
        string key = record.Id[(record.Id.LastIndexOf('-') + 1)..];
        switch (key)
        {
            case "spring":
            {
                float healed = _playerHealth?.Heal(Math.Min(28, (_playerHealth?.MaxHealth ?? 70) * .34f)) ?? 0;
                _combat?.RecoverStamina(24);
                CompleteDungeonEvent(record, marker);
                ShowMessage(Bilingual($"The spring restores your strength (+{healed:0} HP, up to 24 stamina).", $"泉水恢復了體力（生命 +{healed:0}，體力最多 +24）。"));
                break;
            }
            case "ambush":
                if (!SpawnDungeonEventAmbush(marker))
                {
                    ShowMessage(Bilingual("The passage is too cramped for the nearby patrol to enter.", "通道太狹窄，附近的巡邏隊無法進入。"));
                    return;
                }
                CompleteDungeonEvent(record, marker);
                ShowMessage(Bilingual("The alarm calls in a nearby patrol. Hold your ground.", "警報召來附近的巡邏隊。準備迎戰。"));
                break;
            case "cache":
            {
                string supply = _floor switch { 1 => "Survey Rubbing", 2 => "Goblin Token", 3 => "Luminous Mycena", _ => "Consecrated Ash" };
                if (!TryAddItemToBackpack(supply))
                {
                    ShowMessage(Bilingual("Your pack is full. Make room before opening this cache.", "背包已滿，請先騰出空間再打開補給箱。"));
                    return;
                }
                if (supply == "Healing Draught") _potionCount++;
                CompleteDungeonEvent(record, marker);
                ShowMessage(Bilingual($"You recover {T(supply)} from the cache.", $"你從補給箱中找到了{T(supply)}。"));
                break;
            }
            case "spores":
            {
                float damage = Math.Min(7 + _floor * 2, Math.Max(0, (_playerHealth?.CurrentHealth ?? 1) - 1));
                if (damage > 0) _playerHealth?.ApplyDamage(new DamageInfo(null, damage, "spores"));
                int coins = 12 + _floor * 3;
                _activeCharacter.Coins += coins;
                CompleteDungeonEvent(record, marker);
                ShowMessage(Bilingual($"The spores burn ({damage:0} damage), but you recover {coins} coins.", $"孢子灼傷了你（傷害 {damage:0}），但你找回了 {coins} 枚金幣。"));
                break;
            }
            case "cistern":
                OpenDungeonEventChoice(record, marker,
                    Bilingual("Drink the clear water", "飲用清水"),
                    Bilingual("Reach for the purse", "伸手取錢袋"));
                return;
            case "reliquary":
                OpenDungeonEventChoice(record, marker,
                    Bilingual("Pray for a little strength", "祈求些許力量"),
                    Bilingual("Pry out the silver amulet", "撬出銀護符"));
                return;
            default:
                return;
        }
        UpdateHud();
    }

    private void OpenDungeonEventChoice(MarkerRecord record, WorldMarker marker, string first, string second)
    {
        _overlayTitle.Text = T(record.Name);
        _overlayBody.Text = T(record.Detail);
        _overlayBody.Visible = true;
        _overlayList.Visible = true;
        ClearOverlayList();
        AddOverlayButton(first, () => ResolveDungeonEventChoice(record, marker, 0));
        AddOverlayButton(second, () => ResolveDungeonEventChoice(record, marker, 1));
        AddOverlayButton(Bilingual("Leave it", "離開"), HideOverlay);
        _overlayAction.Text = T(Bilingual("RETURN TO THE MAZE", "返回迷宮"));
        _overlay.Visible = true;
        GetTree().Paused = true;
    }

    private void ResolveDungeonEventChoice(MarkerRecord record, WorldMarker marker, int choice)
    {
        if (record.Used || _activeCharacter is null) return;
        string result;
        if (record.Id.EndsWith("-cistern", StringComparison.Ordinal))
        {
            if (choice == 0)
            {
                float healed = _playerHealth?.Heal(Math.Min(20, (_playerHealth?.MaxHealth ?? 70) * .25f)) ?? 0;
                _combat?.RecoverStamina(12);
                result = Bilingual($"The water steadies you (+{healed:0} HP, up to 12 stamina).", $"清水讓你恢復了精神（生命 +{healed:0}，體力最多 +12）。");
            }
            else
            {
                float damage = Math.Min(8 + _floor, Math.Max(0, (_playerHealth?.CurrentHealth ?? 1) - 1));
                if (damage > 0) _playerHealth?.ApplyDamage(new DamageInfo(null, damage, "cistern rubble"));
                int coins = 18 + _floor * 4;
                _activeCharacter.Coins += coins;
                result = Bilingual($"The rim crumbles ({damage:0} damage), but you pocket {coins} coins.", $"池沿崩落（受到 {damage:0} 點傷害），但你拿到了 {coins} 枚金幣。");
            }
        }
        else
        {
            if (choice == 0)
            {
                float healed = _playerHealth?.Heal(Math.Min(14, (_playerHealth?.MaxHealth ?? 70) * .18f)) ?? 0;
                _combat?.RecoverStamina(18);
                result = Bilingual($"The prayer settles your breathing (+{healed:0} HP, up to 18 stamina).", $"祈禱讓呼吸平穩下來（生命 +{healed:0}，體力最多 +18）。");
            }
            else
            {
                string item = CreateGearInstance("Silver Amulet", record.Id, _floor);
                if (!TryAddItemToBackpack(item))
                {
                    _rolledGear.Remove(item);
                    _gearBaseNames.Remove(item);
                    ShowMessage(Bilingual("Make room in your pack before taking the amulet.", "請先騰出背包空間，再取出銀護符。"));
                    return;
                }
                float damage = Math.Min(5 + _floor * 2, Math.Max(0, (_playerHealth?.CurrentHealth ?? 1) - 1));
                if (damage > 0) _playerHealth?.ApplyDamage(new DamageInfo(null, damage, "reliquary shard"));
                result = Bilingual($"A shard cuts your hand ({damage:0} damage) as you take the amulet.", $"你取出了銀護符，手也被碎片割傷（受到 {damage:0} 點傷害）。");
            }
        }
        CompleteDungeonEvent(record, marker);
        HideOverlay();
        ShowMessage(result);
        UpdateHud();
    }

    private void CompleteDungeonEvent(MarkerRecord record, WorldMarker marker)
    {
        record.Used = true;
        marker.MarkUsed();
        _chronicle.Add(new ChronicleEntry(_chronicle.Count, "DungeonEventResolved", $"{_activeCharacter?.Name} resolved {record.Name} on Floor {_floor}."));
        RequestSnapshot();
    }

    private bool SpawnDungeonEventAmbush(WorldMarker marker)
    {
        if (_dungeon is null || _worldRoot is null || _player is null) return false;
        int room = _dungeon.GetRoomIdAt(DungeonWorld.WorldToCell(marker.Position));
        if (room < 0) return false;
        var rng = new Random(unchecked(_floorSeed ^ StableDungeonEventHash(marker.MarkerId)));
        var used = new List<Vector2>();
        var bounds = _dungeon.GetRoomBounds(room);
        for (int enemyIndex = 0; enemyIndex < 2; enemyIndex++)
        {
            Vector2? found = null;
            for (int attempt = 0; attempt < 180; attempt++)
            {
                int x = rng.Next(bounds.Position.X + 2, bounds.End.X - 2);
                int y = rng.Next(bounds.Position.Y + 2, bounds.End.Y - 2);
                var cell = new Vector2I(x, y);
                if (!_dungeon.IsBuildableRoomFloor(cell) || _dungeon.GetRoomIdAt(cell) != room) continue;
                Vector2 point = DungeonWorld.CellCenter(cell);
                if (point.DistanceTo(marker.GlobalPosition) < 76 || point.DistanceTo(_player.GlobalPosition) < 82) continue;
                if (used.Any(other => other.DistanceTo(point) < 64)) continue;
                if (_worldRoot.GetChildren().OfType<Node2D>().Any(x => x.Name.ToString().StartsWith("enemy-", StringComparison.Ordinal)
                    && x.GlobalPosition.DistanceTo(point) < 56)) continue;
                found = point;
                break;
            }
            if (found is null) return false;
            used.Add(found.Value);
        }

        var scene = GD.Load<PackedScene>("res://Scenes/CombatEnemy.tscn");
        if (scene is null) return false;
        string[] roster = _floor switch
        {
            1 => new[] { "giant_rat", "goblin_archer" },
            2 => new[] { "goblin_captain", "goblin_archer" },
            3 => new[] { "cave_spider", "giant_rat" },
            _ => new[] { "skeleton_warrior", "skeleton_archer" },
        };
        for (int i = 0; i < used.Count; i++)
        {
            string id = $"dungeon-ambush-{marker.MarkerId}-{i}";
            if (_deadEnemyIds.Contains(id)) continue;
            string asset = roster[i];
            var enemy = scene.Instantiate<CharacterBody2D>();
            enemy.Name = id;
            enemy.Position = used[i];
            AddCreatureVisual(enemy, asset);
            var health = enemy.GetNodeOrNull<HealthComponent>("Health");
            if (health is not null)
            {
                health.MaxHealth = 28 + _floor * 8;
                health.CurrentHealth = health.MaxHealth;
                health.Died += killer => OnEnemyDied(id, enemy, killer);
            }
            if (enemy is EnemyCombatant ai)
            {
                ai.MoveSpeed = 62 + _floor * 4;
                ai.AttackDamage = 9 + _floor * 2;
                ai.NoticeRange = EnemyNoticeRange(_floor);
            }
            _worldRoot.AddChild(enemy);
            if (enemy is EnemyCombatant fighter) RegisterMonster(fighter, id, asset, _floor, _floorSeed);
        }
        return true;
    }

    private static int StableDungeonEventHash(string text)
    {
        int hash = 17;
        foreach (char value in text) hash = unchecked(hash * 31 + value);
        return hash;
    }

    /// <summary>Drop generated chest and scene projections when an unfinished floor gets a new layout.</summary>
    public void ClearFloorTreasureForReset(int floor)
    {
        if (floor is < 1 or > 5) return;
        _persistentMarkers.RemoveAll(marker => marker.Floor == floor &&
            (marker.Id == $"treasure-chest-{floor}" || marker.Id.StartsWith($"dungeon-event-{floor}-", StringComparison.Ordinal)));
    }
}
