using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private sealed record WorkshopPoint(Node2D Visual, Label Sign, Func<string> Title, Action Activate, float Reach);

    private const int WorkshopDoorColumns = 4;
    private const int WorkshopDoorRowHeight = 144;
    private int _workshopHallExtension;
    private Rect2 WorkshopHall => new(0, 0, 1920, 2352 + _workshopHallExtension);
    private static readonly Rect2 WorkshopArena = new(2112, 0, 1152, 672);
    private static readonly Vector2 WorkshopArrival = new(960, 438);
    private readonly List<WorkshopPoint> _workshopPoints = new();
    private Main? _workshopOwner;
    private Main? _workshopSession;
    private WorkshopEnemyEntry? _workshopFight;
    private Vector2 _workshopReturnPosition;
    private bool _workshopSourcePaused;
    private bool _workshopChangingRooms;
    private bool _workshopDuelDone;
    private int _workshopRound;
    private Label? _workshopHallSign;
    private Sprite2D? _workshopGate;

    private bool InWorkshop => _workshopOwner is not null;

    // The workshop is a second Main without a persistence bridge. The live
    // campaign world is parked intact and removed from all physics/target groups.
    private void EnterWorkshop()
    {
        if (InWorkshop || _workshopSession is not null) return;
        _workshopSourcePaused = _settingsOverlay.Visible ? _settingsPausedBefore : GetTree().Paused;
        if (_settingsOverlay.Visible) CloseSettings();
        ProcessMode = ProcessModeEnum.Disabled;
        _ui.Hide();
        if (_worldRoot is { } campaignWorld && campaignWorld.GetParent() == this)
            RemoveChild(campaignWorld);
        SetCampaignAudioSuspended(true);
        GetTree().Paused = false;
        _workshopSession = new Main { Name = "WorkshopSession", _workshopOwner = this, WorldSeed = 731829 };
        AddChild(_workshopSession);
    }

    private void ExitWorkshop()
    {
        if (_workshopSession is not { } workshop || !IsInstanceValid(workshop)) return;
        bool languageChanged = workshop._traditionalChinese != _traditionalChinese;
        bool muteChanged = workshop._audio.Muted != _audio.Muted;
        _runMode = workshop._runMode;
        _fullScreen = workshop._fullScreen;
        _masterVolume = workshop._masterVolume;
        _heroAppearanceStyle = workshop._heroAppearanceStyle;
        _workshopSession = null;
        workshop.Free();

        if (_worldRoot is { } campaignWorld && campaignWorld.GetParent() is null)
        {
            AddChild(campaignWorld);
            var camera = _player?.GetNodeOrNull<Camera2D>("Camera2D");
            camera?.MakeCurrent();
            camera?.ForceUpdateScroll();
        }
        if (_playerCreatureAnimator is { } hero && GodotObject.IsInstanceValid(hero))
            hero.SetAppearanceStyle(_heroAppearanceStyle);
        RefreshHeroPortrait();
        ProcessMode = ProcessModeEnum.Always;
        _ui.Show();
        if (_started) UpdateAdventureMusic();
        else _score.Select(MusicCue.Title);
        SetCampaignAudioSuspended(false);
        if (_combat is not null)
        {
            _combat.RunMode = _runMode;
            _combat.SuppressAttackUntilRelease();
        }
        if (muteChanged) _audio.ToggleMute();
        if (languageChanged) ToggleLanguage();
        GetTree().Paused = _workshopSourcePaused;
    }

    public override void _ExitTree()
    {
        DrainTownWorkers();
        _surfaceFields?.Stop();
        _surfaceFields = null;
        if (_workshopSession is not null && _worldRoot is { } parked
            && IsInstanceValid(parked) && parked.GetParent() is null)
            parked.Free();
    }

    private void SetCampaignAudioSuspended(bool suspended)
    {
        foreach (var child in _audio.GetChildren().OfType<AudioStreamPlayer>())
            child.StreamPaused = suspended;
    }

    private void InheritWorkshopPreferences()
    {
        var source = _workshopOwner!;
        _traditionalChinese = source._traditionalChinese;
        _preferences = source._preferences;
        _heroAppearanceStyle = source._heroAppearanceStyle;
        _fullScreen = source._fullScreen;
        _runMode = source._runMode;
        _masterVolume = source._masterVolume;
    }

    private void StartWorkshop()
    {
        var source = _workshopOwner!;
        _floor = 1;
        _started = true;
        _activeCharacter = CreateCharacter(source._activeCharacter is { Alive: true } hero ? hero.Name : T("Wanderer"), 1);
        if (source._activeCharacter is { Alive: true } active)
        {
            var clone = _activeCharacter;
            clone.Level = active.Level;
            clone.Xp = active.Xp;
            clone.XpNext = active.XpNext;
            clone.AttributePoints = active.AttributePoints;
            clone.Strength = active.Strength;
            clone.Dexterity = active.Dexterity;
            clone.Vitality = active.Vitality;
            clone.Energy = active.Energy;
            clone.MaxHp = active.MaxHp;
            clone.Talent = active.Talent;
            clone.Equipment = new Dictionary<string, string>(active.Equipment, StringComparer.Ordinal);
            RestoreWeaponRolls(new Godot.Collections.Dictionary
            {
                ["weapon_rolls"] = source.CaptureWeaponRolls(),
                ["gear_rolls"] = source.CaptureGearRolls(),
            });
        }
        _activeCharacter.Coins = Math.Max(200, source._activeCharacter?.Coins ?? 0);
        _activeCharacter.Inventory.Add("Timber");
        _activeCharacter.Inventory.Add("Stone");
        _characters.Add(_activeCharacter);
        _titleScreen.Hide();
        SetGameplayUiVisible(true);
        _minimap.Hide();
        BuildWorkshopLobby();
        _overlayAction.Pressed += WorkshopOverlayAction;
        RefreshSettings();
        ShowMessage(Bilingual($"Use {Binding("interact")} at a door or exhibit. Leave from Settings or the exit seal.",
            $"靠近戰鬥門或展品後按 {Binding("interact")}。可從設定或出口界石返回。"));
    }

    private void BuildWorkshopLobby()
    {
        _score.Select(MusicCue.Workshop);
        ClearLevelNodes();
        _workshopPoints.Clear();
        _collectedItemIds.Clear();
        _workshopFight = null;
        _workshopGate = null;
        _workshopDuelDone = false;
        _workshopRound++;
        ResetWorkshopObjectFixtures();
        var encounters = EnemyWorkshopEntries();
        int doorRows = (encounters.Count + WorkshopDoorColumns - 1) / WorkshopDoorColumns;
        _workshopHallExtension = Math.Max(0, doorRows - 6) * WorkshopDoorRowHeight;
        _worldRoot = CreateWorldRoot();
        _worldRoot.AddChild(new CanvasModulate { Name = "WorkshopAmbient", Color = Colors.White });
        WorkshopRoomArt.Build(_worldRoot, WorkshopHall, arena: false);
        WorkshopRoomArt.Build(_worldRoot, WorkshopArena, arena: true);

        var arrival = MakeWorkshopHeading(new Vector2(960, 68), 22);
        _workshopHallSign = arrival;
        RefreshWorkshopLanguage();
        var exit = WorkshopProp.Create("waystone", new Vector2(960, 900 + _workshopHallExtension));
        exit.Name = "WorkshopExit";
        _worldRoot.AddChild(exit);
        RegisterWorkshopPoint(exit, () => Bilingual("Return to your previous location", "返回原本的位置"),
            LeaveWorkshopFromLab, 80f);
        var arenaExit = WorkshopProp.Create("waystone", new Vector2(2688, 551));
        arenaExit.Name = "WorkshopArenaExit";
        _worldRoot.AddChild(arenaExit);
        RegisterWorkshopPoint(arenaExit, () => Bilingual("Return to the test hall", "返回測試大廳"), ReturnToWorkshopHall, 84f);

        int index = 0;
        foreach (var entry in encounters)
        {
            var position = new Vector2(278 + index % WorkshopDoorColumns * 452, 175 + index / WorkshopDoorColumns * WorkshopDoorRowHeight);
            bool eliteDoor = entry.Guardian || entry.Elite.Length > 0 || entry.AssetId == "elder_bat";
            var door = WorkshopRoomArt.EnemyDoor(_worldRoot, position, $"WorkshopDoor_{entry.Id}", eliteDoor);
            var preview = BuildWorkshopEnemyPreview(entry.AssetId, position + new Vector2(88, 9));
            preview.Name = $"WorkshopPreview_{entry.Id}";
            _worldRoot.AddChild(preview);
            RegisterWorkshopPoint(door, () => Bilingual(entry.NameEn, entry.NameZh), () => EnterWorkshopFight(entry, door), 80f);
            index++;
        }

        var exhibits = MakeWorkshopHeading(new Vector2(960, 973 + _workshopHallExtension), 21);
        exhibits.Name = "WorkshopExhibitSign";
        exhibits.Text = Bilingual("Interactive exhibits", "互動物件展區");
        CreateWorkshopPlayer(WorkshopArrival, WorkshopHall);
        BuildWorkshopArmoryStation();
        BuildWorkshopTownLaboratoryStation();
        BuildWorkshopObjects(_worldRoot, new Rect2(92, 1010 + _workshopHallExtension, 1736, 1254));
        BuildWorkshopProfessionGallery();
        BuildWorkshopLpcTrials();
    }

    private Label MakeWorkshopHeading(Vector2 at, int size)
    {
        var heading = new Label
        {
            Position = (at - new Vector2(290, 19)).Round(),
            Size = new Vector2(580, 38),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 21,
        };
        heading.AddThemeFontOverride("font", PixelUi.Font);
        heading.AddThemeFontSizeOverride("font_size", size);
        heading.AddThemeColorOverride("font_color", new Color("#f4d8a0"));
        heading.AddThemeColorOverride("font_outline_color", new Color("#15191b"));
        heading.AddThemeConstantOverride("outline_size", 5);
        _worldRoot!.AddChild(heading);
        return heading;
    }

    private void RegisterWorkshopPoint(Node2D visual, Func<string> label, Action activate, float reach = 72f)
    {
        var sign = MakeWorkshopHeading(visual.Position + new Vector2(0, 31), 13);
        sign.Text = label();
        _workshopPoints.Add(new WorkshopPoint(visual, sign, label, activate, reach));
    }

    private void RefreshWorkshopLanguage()
    {
        if (_workshopHallSign is not null && IsInstanceValid(_workshopHallSign))
            _workshopHallSign.Text = Bilingual("Combat doors", "敵人戰鬥門");
        if (_worldRoot?.GetNodeOrNull<Label>("WorkshopExhibitSign") is { } sign)
            sign.Text = Bilingual("Interactive exhibits", "互動物件展區");
        if (_worldRoot?.GetNodeOrNull<Label>("WorkshopProfessionHeading") is { } professions)
            professions.Text = Bilingual("NPC profession gallery", "職業角色展區");
        RefreshWorkshopLpcLanguage();
        foreach (var point in _workshopPoints) point.Sign.Text = point.Title();
    }

    private WorkshopPoint? NearbyWorkshopPoint()
    {
        if (_player is null || _workshopChangingRooms) return null;
        return _workshopPoints.Where(p => IsInstanceValid(p.Visual)
            && p.Visual.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition) <= p.Reach * p.Reach)
            .MinBy(p => p.Visual.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition));
    }

    private void UpdateWorkshopPrompt()
    {
        if (_root.GetNodeOrNull<Control>("TopHud") is { } hud)
            hud.Visible = _workshopFight is not null || _player is { } player && player.Position.Y >= 1000 + _workshopHallExtension
                && !WorkshopProfessionRoom.HasPoint(player.Position) && !WorkshopLpcRoom.HasPoint(player.Position);
        var point = NearbyWorkshopPoint();
        if (NearbyDormantMimic(point?.Visual.GlobalPosition) is not null)
        {
            ShowMimicPrompt();
            return;
        }
        _promptPanel.Visible = point is not null;
        if (point is null) return;
        _promptLabel.Text = $"[{Binding("interact")}]  {point.Title()}";
        _promptLabel.AddThemeColorOverride("font_color", new Color("#f3dda7"));
    }

    private void EnterWorkshopFight(WorkshopEnemyEntry entry, Node2D? door = null)
    {
        if (_workshopChangingRooms) return;
        if (_workshopFight is null) _workshopReturnPosition = _player?.Position ?? WorkshopArrival;
        _workshopChangingRooms = true;
        _workshopFight = entry;
        if (door?.GetNodeOrNull<Sprite2D>("Gate") is { } gate)
        {
            _workshopGate = gate;
            _audio.Sound("Gate");
            var tween = gate.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(gate, "position:y", -62f, .19f);
            tween.TweenCallback(Callable.From(StartWorkshopDuel));
        }
        else Callable.From(StartWorkshopDuel).CallDeferred();
    }

    private void StartWorkshopDuel()
    {
        if (_workshopFight is not { } entry) return;
        _score.Select(MusicCue.Guardian);
        int round = ++_workshopRound;
        CleanWorkshopArena();
        _workshopDuelDone = false;
        _deathHandled = false;
        _audio.Sound("Gate");
        CreateWorkshopPlayer(new Vector2(2688, 464), WorkshopArena);
        var enemy = SpawnWorkshopEnemyActor(entry, new Vector2(2688, 255));
        if (enemy.IsMimic) _mimicEncounter = enemy;
        if (entry.Id is "basilisk" or "cave_troll" or "will_o_wisp" or "harpy" or "giant_burrower" or "cave_bat" or "elder_bat")
            ShowMessage(Bilingual(entry.DetailEn, entry.DetailZh));
        enemy.GetNode<HealthComponent>("Health").Died += killer =>
        {
            HandleMonsterDeath(enemy, killer);
            if (round != _workshopRound || _workshopDuelDone) return;
            _workshopDuelDone = true;
            ShowMessage(Bilingual("Target defeated. Leave by the southern seal or restart in Settings.",
                "已擊敗目標。可從南方界石返回，或在設定重新挑戰。"));
        };
        _workshopChangingRooms = false;
    }

    private void OnWorkshopPlayerDied(Node? killer)
    {
        if (_deathHandled) return;
        AwardMonsterKill(killer, MonsterVictimRole.Player);
        _deathHandled = true;
        ShowOverlay(Bilingual("End of trial", "試戰結束"),
            Bilingual("Your campaign is untouched. Try the same encounter again or return to the test hall.",
                "戰役存檔未受影響。可重新挑戰同一敵人，或返回測試大廳。"),
            Bilingual("RETRY", "重新挑戰"));
        _overlayList.Show();
        ClearOverlayList();
        AddOverlayButton(Bilingual("Return to the test hall", "返回測試大廳"), ReturnToWorkshopHall);
    }

    private void ReturnToWorkshopHall()
    {
        if (_workshopChangingRooms || _workshopFight is null) return;
        _workshopChangingRooms = true;
        Callable.From(() =>
        {
            _workshopRound++;
            CleanWorkshopArena();
            _workshopFight = null;
            _score.Select(MusicCue.Workshop);
            if (_workshopGate is { } gate && IsInstanceValid(gate))
            {
                gate.CreateTween().TweenProperty(gate, "position:y", -38f, .22f);
                _workshopGate = null;
            }
            _workshopDuelDone = false;
            _deathHandled = false;
            HideOverlay();
            CreateWorkshopPlayer(_workshopReturnPosition, WorkshopHall);
            _audio.Sound("Gate");
            _workshopChangingRooms = false;
        }).CallDeferred();
    }

    private void CleanWorkshopArena()
    {
        _mimicEncounter = null;
        foreach (var node in _worldRoot!.GetChildren().OfType<Node2D>().ToArray())
        {
            if (node is not (EnemyCombatant or EnemyProjectile or EnemyArrowRain or HarpyFeather)
                || !WorkshopArena.HasPoint(node.Position)) continue;
            _creatureAnimators.Remove(node);
            node.Free();
        }
        _latestTarget = null;
        _latestTargetActor = null;
        _targetUntil = 0;
    }

    private void CreateWorkshopPlayer(Vector2 position, Rect2 room)
    {
        if (_player is not null && IsInstanceValid(_player)) _player.Free();
        _activeCharacter!.Alive = true;
        _activeCharacter.Hp = _activeCharacter.EffectiveMaxHp;
        _activeCharacter.Mana = _activeCharacter.MaxMana;
        BuildPlayer(position, campArt: false, OnWorkshopPlayerDied);
        ApplyWorkshopLpcSelection();
        _playerHealth!.Restore(_playerHealth.MaxHealth, _playerHealth.MaxHealth);
        foreach (var actor in _worldRoot!.GetChildren().OfType<WorkshopProp>()
                     .SelectMany(prop => prop.GetChildren().OfType<HumanNpcVisual>())
                     .Concat(_worldRoot.GetChildren().OfType<HumanNpcVisual>()))
            actor.FollowPlayer(_player!);
        var camera = _player!.GetNode<Camera2D>("Camera2D");
        camera.Zoom = Vector2.One;
        camera.PositionSmoothingEnabled = false;
        camera.LimitLeft = (int)room.Position.X;
        camera.LimitTop = (int)room.Position.Y;
        camera.LimitRight = (int)room.End.X;
        camera.LimitBottom = (int)room.End.Y;
        camera.MakeCurrent();
        camera.ForceUpdateScroll();
        _combat?.SuppressAttackUntilRelease();
        _minimap.Hide();
        UpdateHud();
    }

    private void WorkshopOverlayAction()
    {
        if (!InWorkshop || !_deathHandled) return;
        if (_workshopFight is { } fight) EnterWorkshopFight(fight);
        else
        {
            _deathHandled = false;
            Callable.From(() => CreateWorkshopPlayer(WorkshopArrival, WorkshopHall)).CallDeferred();
        }
    }

    private void ResetWorkshopFromSettings()
    {
        if (_workshopChangingRooms) return;
        _workshopChangingRooms = true;
        CloseSettings();
        Callable.From(() =>
        {
            _deathHandled = false;
            HideOverlay();
            _workshopLpcTrial = null;
            BuildWorkshopLobby();
            _workshopChangingRooms = false;
            ShowMessage(Bilingual("All exhibits and doors are ready again.", "展品與戰鬥門已重置。"));
        }).CallDeferred();
    }

    private void LeaveWorkshopFromLab()
    {
        if (_workshopChangingRooms) return;
        _workshopChangingRooms = true;
        if (_settingsOverlay.Visible) CloseSettings();
        var source = _workshopOwner!;
        Callable.From(source.ExitWorkshop).CallDeferred();
    }
}
