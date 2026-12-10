using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AbyssalLegacy;

public partial class Main
{
    // Keep the original day units in save files while running the clock at a slower pace.
    private const float SurfaceDayLength = 45f;
    private const float RealSecondsPerSurfaceDay = 8f * 60f;
    private const float SurfaceMorning = SurfaceDayLength / 3f;
    private const int SurfaceNeighborhoodRadius = 1;
    private const float PursuitKeepDistance = 1050f;
    private const float SurfaceEnemyCheckInterval = .25f;
    private static readonly Vector2 LegacySurfaceOffset = new(DungeonWorld.MapWidth * DungeonWorld.TileSize + 1024, 1024);

    private sealed class SurfaceRegionRuntime
    {
        public required OverworldRegionVisual Visual { get; init; }
        public List<Node> OwnedNodes { get; } = new();
        public Node2D? Resident { get; set; }
    }

    private OverworldState? _overworld;
    private OverworldMapPanel? _overworldMap;
    private bool _overworldMapPriorPause;
    private float _overworldSeconds;
    private Vector2I? _surfaceCell;
    private OverworldRegionVisual? _surfaceChunk;
    private readonly Dictionary<Vector2I, SurfaceRegionRuntime> _surfaceChunks = new();
    private sealed record SurfaceEnemyRuntime(EnemyCombatant Actor, Vector2I Home);
    private readonly record struct SurfaceEnemyPlan(Vector2I Home, string Skin, float Current, float Max,
        int Offset, string Kind);

    private readonly Dictionary<string, SurfaceEnemyRuntime> _surfaceEnemies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (Vector2I Home, float Fraction)> _surfaceEnemyWounds = new(StringComparer.Ordinal);
    private float _surfaceEnemyCheckElapsed;
    private Vector2I? _streamedAround;
    private readonly List<Vector2I> _pendingRegions = [];
    private HashSet<Vector2I> _wantedRegions = [];

    private OverworldState SurfaceState => _overworld ??= OverworldState.Create(WorldSeed);

    private bool OnSurface => _floor == 0 && _started && !InWorkshop;

    private void OpenOverworldMap(bool developer)
    {
        if (_overworldMap is not null || (!developer && !OnSurface)) return;
        _overworldMapPriorPause = GetTree().Paused;
        _combat?.SuppressAttackUntilRelease();
        GetTree().Paused = true;
        _overworldMap = new OverworldMapPanel
        {
            Name = developer ? "DeveloperWorldMap" : "PlayerWorldMap",
            ZIndex = 18,
            ProcessMode = ProcessModeEnum.Always,
            AnchorRight = 1,
            AnchorBottom = 1,
        };
        _root.AddChild(_overworldMap);
        Vector2? chartPosition = OnSurface && _player is not null
            ? SurfaceChartPosition(_player.GlobalPosition) : null;
        _overworldMap.Build(SurfaceState, OnSurface ? _surfaceCell ?? SurfaceState.Camp : null,
            developer, _traditionalChinese, chartPosition);
        if (developer) _overworldMap.SetMeta("dragon_lair_cell", SurfaceState.DragonLairLocation);
        _overworldMap.Name = developer ? "DeveloperWorldMap" : "PlayerWorldMap";
        _overworldMap.CloseRequested += CloseOverworldMap;
    }

    private void CloseOverworldMap()
    {
        if (_overworldMap is not { } panel) return;
        _overworldMap = null;
        panel.Hide();
        panel.QueueFree();
        GetTree().Paused = _overworldMapPriorPause;
    }

    private void RestoreOverworld(Godot.Collections.Dictionary snapshot, bool reroll)
    {
        _surfaceEnemyWounds.Clear();
        string savedState = ReadValue(snapshot, "overworld_state", "");
        if (reroll)
        {
            int previous = SavedSurfaceSeed(savedState);
            int seed;
            do seed = Random.Shared.Next(1, int.MaxValue);
            while (seed == previous || seed == WorldSeed);
            _overworld = OverworldState.Create(seed);
            _overworldSeconds = SurfaceMorning;
            return;
        }

        _overworld = OverworldState.TryFromJson(savedState, out var restored)
            ? restored : OverworldState.CreateLegacy(WorldSeed);
        float carry = ReadValue(snapshot, "overworld_seconds", 0f);
        _overworldSeconds = float.IsFinite(carry) ? Mathf.Clamp(carry, 0f, SurfaceDayLength) : 0f;
    }

    private static int SavedSurfaceSeed(string savedState)
    {
        if (string.IsNullOrWhiteSpace(savedState)) return 0;
        try
        {
            using var document = JsonDocument.Parse(savedState);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("seed", out var value)
                && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int seed) ? seed : 0;
        }
        catch (JsonException) { return 0; }
    }

    private void RelocateSurfaceRecordsFromBelow()
    {
        if (!_graves.Any(record => record.Floor == 0) && !_persistentMarkers.Any(record => record.Floor == 0)
            && !_bases.Any(record => record.Floor == 0)) return;
        var progress = _floorProgress.GetValueOrDefault(0) ?? new FloorProgress();
        var camp = new DungeonWorld { InitialGenerationScheme = progress.GenerationScheme, UseOverworldSurface = true };
        try
        {
            camp.Generate(ResolveFloorSeed(0, progress), 0);
            RelocateSurfaceRecords(camp.GetSpawnPosition());
        }
        finally { camp.Free(); }
    }

    private void RelocateSurfaceRecords(Vector2 campSpawn)
    {
        var camp = new Rect2(campSpawn + SunlitCamp.AtlasOrigin, OverworldRegionVisual.RegionPixelSize);
        int moved = 0;
        Vector2 Rehome(Vector2 old)
        {
            if (camp.HasPoint(old)) return old;
            int index = moved++;
            return campSpawn + new Vector2(-72 + (index % 7) * 24, 72 + (index / 7 % 4) * 24);
        }

        foreach (var record in _graves.Where(record => record.Floor == 0)) record.Position = Rehome(record.Position);
        foreach (var record in _persistentMarkers.Where(record => record.Floor == 0)) record.Position = Rehome(record.Position);
        foreach (var record in _bases.Where(record => record.Floor == 0)) record.Position = Rehome(record.Position);
    }

    private void TickOverworld(float delta) =>
        AdvanceSurfaceClock(delta * (SurfaceDayLength / RealSecondsPerSurfaceDay));

    private string SurfaceTimeText()
    {
        int minute = Math.Min(1439, Mathf.FloorToInt(_overworldSeconds * (1440f / SurfaceDayLength)));
        string time = $"{minute / 60:00}:{minute % 60:00}";
        return Bilingual($"Day {SurfaceState.Day} · {time}", $"第 {SurfaceState.Day} 天 · {time}");
    }

    private void AdvanceSurfaceClock(float delta)
    {
        var state = SurfaceState;
        _overworldSeconds += delta;
        if (_overworldSeconds < SurfaceDayLength) return;
        _overworldSeconds -= SurfaceDayLength;
        Vector2I? occupiedEncounter = null;
        if (OnSurface && _player is not null)
        {
            var nearby = _surfaceEnemies.Values.Where(entry => IsLiveSurfaceEnemy(entry.Actor)
                && entry.Actor.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition) < 300f * 300f)
                .MinBy(entry => entry.Actor.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition));
            occupiedEncounter = nearby?.Home;
        }
        var events = state.AdvanceDay(occupiedEncounter);
        if (OnSurface && _surfaceCell.HasValue) RefreshSurfaceEnemies();
        RefreshTownDamage();
        var report = events.LastOrDefault(entry => entry.Kind != OverworldEventKind.DayAdvanced && state.IsVisited(entry.Position));
        if (report is not null && OnSurface)
            ShowMessage(Bilingual(report.TextEn, report.TextZh));
        RequestSnapshot();
    }

    private Vector2 CampRegionOrigin => (_dungeon?.GetSpawnPosition() ?? Vector2.Zero) + SunlitCamp.AtlasOrigin;

    private Vector2 RegionOrigin(Vector2I region) => CampRegionOrigin
        + (Vector2)(region - SurfaceState.Camp) * OverworldRegionVisual.RegionPixelSize;

    private Vector2 SurfaceChartPosition(Vector2 position) =>
        (position - RegionOrigin(Vector2I.Zero)) / OverworldRegionVisual.RegionPixelSize;

    private Vector2I? RemoteSurfaceRegion(Vector2 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || _dungeon is null) return null;
        var coordinate = SurfaceChartPosition(position);
        var cell = new Vector2I(Mathf.FloorToInt(coordinate.X), Mathf.FloorToInt(coordinate.Y));
        if (!SurfaceState.IsInBounds(cell)) return null;
        if (LiveTownAt(cell)?.OnDeck(position) == true) return cell;
        if (SurfaceState.Geography is not null)
        {
            var point = coordinate * OverworldRegionVisual.RegionPixelSize;
            return SurfaceState.Geography.OceanCoverage(point) < .67f &&
                SurfaceState.Geography.LakeCoverage(point) < .67f ? cell : null;
        }
        return SurfaceState.CellAt(cell) is { Passable: true } ? cell : null;
    }

    private bool TryConvertLegacySurfacePoint(Vector2 point, out Vector2 converted, out Vector2I region)
    {
        converted = point;
        region = default;
        if (SurfaceState.IsLargeWorld || !float.IsFinite(point.X) || !float.IsFinite(point.Y)
            || point.X < LegacySurfaceOffset.X || point.Y < LegacySurfaceOffset.Y) return false;
        var coordinate = (point - LegacySurfaceOffset) / OverworldRegionVisual.RegionPixelSize;
        region = new Vector2I(Mathf.FloorToInt(coordinate.X), Mathf.FloorToInt(coordinate.Y));
        if (region == SurfaceState.Camp || SurfaceState.CellAt(region) is not { Passable: true }) return false;
        Vector2 oldOrigin = LegacySurfaceOffset + (Vector2)region * OverworldRegionVisual.RegionPixelSize;
        converted = RegionOrigin(region) + point - oldOrigin;
        return true;
    }

    private Vector2 RehomeCampaignPoint(Vector2 position, int clearance = 0)
    {
        if (OnSurface)
        {
            if (TryConvertLegacySurfacePoint(position, out var converted, out _)) position = converted;
            if (RemoteSurfaceRegion(position) is { } region)
            {
                return _surfaceChunks.TryGetValue(region, out var runtime)
                    ? SafeSurfacePoint(position, runtime.Visual) : position;
            }
        }
        return _dungeon?.Rehome(position, clearance) ?? position;
    }

    private void InitializeSurface(Vector2? restored)
    {
        if (!OnSurface) return;
        Vector2 position = restored ?? _dungeon!.GetSpawnPosition();
        if (restored.HasValue && TryConvertLegacySurfacePoint(position, out var converted, out _)) position = converted;
        Vector2I? restoredRegion = RemoteSurfaceRegion(position);
        Vector2I region = restoredRegion ?? SurfaceState.Camp;
        if (restoredRegion is null) position = _dungeon!.GetSpawnPosition();
        EnterSurfaceRegion(region, position);
    }

    private bool _saveAfterCrossing;

    private static readonly StringName TravelerUniform = "campaign_traveler";
    private void ResetSurfaceProjection()
    {
        RpgMakerCharacterAnimator.ResetForegroundPose();
        RenderingServer.GlobalShaderParameterSet(TravelerUniform, Vector2.One * -1000000);
        _saveAfterCrossing = false;
        foreach (var runtime in _surfaceChunks.Values.ToArray()) UnloadSurfaceRegion(runtime);
        _surfaceChunks.Clear();
        _surfaceFields?.Stop();
        _surfaceFields = null;
        ClearWorldTowns();
        ClearActiveSurfaceEnemies();
        _surfaceChunk = null;
        _surfaceCell = null;
        _streamedAround = null;
        _wantedRegions.Clear();
        _waitingTowns.Clear();
        _pendingRegions.Clear();
        _surfaceEnemyCheckElapsed = 0f;
        _worldRoot?.SetMeta("overworld_loaded_regions", 0);
        _worldRoot?.SetMeta("surface_active_chunks", 0);
    }

    private static void DetachSurfaceNode(Node node)
    {
        if (!GodotObject.IsInstanceValid(node)) return;
        node.GetParent()?.RemoveChild(node);
        node.QueueFree();
    }

    private void UnloadSurfaceRegion(SurfaceRegionRuntime runtime)
    {
        foreach (var node in runtime.OwnedNodes.ToArray())
        {
            DetachSurfaceNode(node);
        }
        runtime.Visual.DetachDepthSprites();
        DetachSurfaceNode(runtime.Visual);
    }

    private void ClearActiveSurfaceEnemies()
    {
        foreach (var entry in _surfaceEnemies.Values)
            DetachSurfaceNode(entry.Actor);
        _surfaceEnemies.Clear();
    }

    private void EnterSurfaceRegion(Vector2I region, Vector2 position, bool arrivingByFerry = false, bool walking = false)
    {
        if (_player is null || _worldRoot is null || !SurfaceState.IsInBounds(region)
            || (SurfaceState.Geography is null && SurfaceState.CellAt(region) is not { Passable: true })) return;
        SurfaceState.EnterCell(region);
        bool wasInitialized = _surfaceCell.HasValue;
        _surfaceCell = region;
        EnsureSurfaceNeighborhood(region, walking && _surfaceChunks.ContainsKey(region), walking ? null : position);
        _surfaceChunk = region == SurfaceState.Camp || !_surfaceChunks.TryGetValue(region, out var active)
            ? null : active.Visual;
        if (!wasInitialized || arrivingByFerry)
            _player.Position = SafeSurfacePoint(position, _surfaceChunks.GetValueOrDefault(region)?.Visual);
        _campMapOpen = false;
        _minimap.SetSurfaceCell(region, resetOverview: true);
        _minimap.Visible = !InWorkshop && !(_inventoryPanel?.Visible ?? false);
        _campSign.Visible = region == SurfaceState.Camp;

        if (_player.GetNodeOrNull<Camera2D>("Camera2D") is { } camera)
            ConfigureSurfaceCamera(camera);
        if (_activeCharacter is not null) _activeCharacter.Position = _player.Position;
        if (!wasInitialized || arrivingByFerry) _combat?.SuppressAttackUntilRelease();
        _nearestMarker = null;
        _refreshPrompt = true;
        RefreshSurfaceEnemies();
        // Allow the streamed view to be drawn before writing the next walk
        // checkpoint. Explicit travel, loot and departure saves stay immediate.
        if (wasInitialized && walking) _saveAfterCrossing = true;
        else if (wasInitialized) RequestSnapshot();
        _worldRoot.SetMeta("surface_cell", region);
        _worldRoot.SetMeta("overworld_cell", region);
        _worldRoot.SetMeta("surface_active_chunks", _surfaceChunks.Count);
    }

    /// <summary>Called from Main._Process; physical sector crossings reveal only the entered cell.</summary>
    private void UpdateSurfaceStreaming(float delta, bool checkpoint)
    {
        if (!OnSurface || _player is null || _worldRoot is null || _dungeon is null) return;
        _minimap.SetSurfacePosition(SurfaceChartPosition(_player.GlobalPosition));
        RenderingServer.GlobalShaderParameterSet(TravelerUniform, _player.GlobalPosition);
        OverworldRegionVisual.UpdateCanopyView(_player.GlobalPosition);
        float night = 0f;
        var lighting = _worldRoot.GetNodeOrNull<CampFireLighting>("CampFireLighting");
        if (lighting != null)
        {
            float hour = _overworldSeconds * (24f / SurfaceDayLength);
            float daylight = Mathf.SmoothStep(0f, 1f, (hour - 5f) / 2f)
                * (1f - Mathf.SmoothStep(0f, 1f, (hour - 18f) / 2f));
            lighting.SetWorldNightAmount(1f - daylight);
            night = lighting.NightAmount;
        }
        float skyFill = UpdateWorldHomes(night);
        lighting?.FollowTraveler(_player.GlobalPosition, skyFill, delta);
        foreach (var runtime in _surfaceChunks.Values)
        {
            runtime.Visual.UpdateHouseRoofVisibility(_player.GlobalPosition);
            runtime.Visual.SetVillageNightAmount(night);
        }
        var entered = RemoteSurfaceRegion(_player.GlobalPosition);
        if (entered is null) return; // terrain collision owns coast and world-edge boundaries.
        Vector2I region = entered.Value;
        if (_surfaceCell != region)
        {
            EnterSurfaceRegion(region, _player.Position, walking: true);
            return;
        }

        if (_streamedAround != region) EnsureSurfaceNeighborhood(region);
        if (_pendingRegions.Count > 0)
        {
            int count = _surfaceChunks.Count;
            PopulateSurfaceRing(checkpoint ? 0 : 1);
            if (_surfaceChunks.Count != count) RefreshSurfaceEnemies();
        }
        _surfaceChunk = region == SurfaceState.Camp || !_surfaceChunks.TryGetValue(region, out var active)
            ? null : active.Visual;
        _surfaceEnemyCheckElapsed += delta;
        if (_surfaceEnemyCheckElapsed < SurfaceEnemyCheckInterval) return;
        _surfaceEnemyCheckElapsed = 0f;
        RetireUnloadedSurfaceEnemies();
    }

    private bool IsAvailableHouseDoor(WorldMarker marker)
    {
        if (marker.Kind != "house_door") return true;
        if (_townDoors.TryGetValue(marker, out var door))
            return !door.Home.IsOpen && _player!.GlobalPosition.Y >= marker.GlobalPosition.Y - 6;
        int index = marker.GetMeta("surface_house_index", -1).AsInt32();
        return _surfaceChunk is { } village && index >= 0
            && index < village.GeneratedHouseCount && !village.IsHouseDoorOpen(index);
    }

    private void InteractSurfaceHouseDoor(WorldMarker marker)
    {
        if (_townDoors.TryGetValue(marker, out var door))
        {
            if (!IsAvailableHouseDoor(marker)) return;
            if (door.Home.Closed)
            {
                ShowMessage(Bilingual("The building is unsafe.", "建築受損，暫時無法進入。"));
                return;
            }
            door.Home.Open();
            SurfaceState.OpenTownDoor(door.TownId, door.Id);
            _refreshPrompt = true;
            // Leave the first swing and room preparation frames free of disk I/O.
            _autosaveTimer = Math.Max(_autosaveTimer, 12f - .12f);
            return;
        }
        if (_surfaceChunk is not { } village || !IsAvailableHouseDoor(marker)) return;
        int index = marker.GetMeta("surface_house_index", -1).AsInt32();
        if (!village.SetHouseDoorOpen(index, true)) return;
        ShowMessage(Bilingual("The door swings open.", "門打開了。"));
        _refreshPrompt = true;
    }

    private void ConfigureSurfaceCamera(Camera2D camera)
    {
        var first = RegionOrigin(Vector2I.Zero);
        var last = RegionOrigin(SurfaceState.GridSize);
        camera.Position = new Vector2(0, -48 * Main.SurfaceActorUnit);
        camera.LimitLeft = Mathf.RoundToInt(first.X);
        camera.LimitTop = Mathf.RoundToInt(first.Y);
        camera.LimitRight = Mathf.RoundToInt(last.X);
        camera.LimitBottom = Mathf.RoundToInt(last.Y);
        ApplyCampaignCameraZoom(camera, 1.18f, new Rect2(first, last - first));
    }

    private SurfaceFieldCache? _surfaceFields;

    private void EnsureSurfaceNeighborhood(Vector2I region, bool walking = false, Vector2? arrival = null)
    {
        if (_worldRoot is null) return;
        if (_streamedAround == region)
        {
            if (!walking && _pendingRegions.Count > 0) PopulateSurfaceRing(int.MaxValue, arrival: arrival);
            return;
        }
        _pendingRegions.Clear();

        var wanted = new HashSet<Vector2I>();
        for (int y = region.Y - SurfaceNeighborhoodRadius; y <= region.Y + SurfaceNeighborhoodRadius; y++)
        for (int x = region.X - SurfaceNeighborhoodRadius; x <= region.X + SurfaceNeighborhoodRadius; x++)
        {
            var candidate = new Vector2I(x, y);
            if (SurfaceState.CellAt(candidate) is { } cell && (cell.Passable || cell.Biome == OverworldBiome.Ocean)) wanted.Add(candidate);
        }
        foreach (var (loaded, runtime) in _surfaceChunks.ToArray())
            if (!wanted.Contains(loaded)) UnloadSurfaceRegion(runtime);
        foreach (var loaded in _surfaceChunks.Keys.Where(key => !wanted.Contains(key)).ToArray()) _surfaceChunks.Remove(loaded);
        if (SurfaceState.Geography is { IsCoupled: true } map)
        {
            if (_surfaceFields == null || !_surfaceFields.Matches(map, SurfaceState.Rivers))
            {
                _surfaceFields?.Stop();
                _surfaceFields = new(map, SurfaceState.Rivers);
            }
            _surfaceFields.Center(region, SurfaceState.GridSize);
        }
        else
        {
            _surfaceFields?.Stop();
            _surfaceFields = null;
        }
        _wantedRegions = wanted;
        _waitingTowns.Clear();
        // Once loaded, terrain and collision remain stable until the chunk is
        // outside the neighborhood. World changes show when it streams back in.
        _streamedAround = region;
        PopulateSurfaceRing(walking ? 0 : int.MaxValue, true, arrival);
    }

    private Rect2 SectorBounds(Rect2I area) =>
        new(RegionOrigin(area.Position), (Vector2)area.Size * OverworldRegionVisual.RegionPixelSize);

    private void PopulateSurfaceRing(int budget, bool changed = false, Vector2? arrival = null)
    {
        if (_worldRoot is null || _player is null) return;
        var camera = _player.GetNodeOrNull<Camera2D>("Camera2D");
        if (camera is null) budget = int.MaxValue;
        var size = camera is null ? Vector2.Zero : camera.GetViewportRect().Size / camera.Zoom;
        // Include camera lag, limits, and overhanging canopies. Never defer
        // visible terrain or the player's collision sector, even after zoom.
        var focus = (arrival ?? _player.Position) + (camera?.Position ?? Vector2.Zero);
        if (arrival.HasValue)
        {
            // A teleport has no camera lag, but the world edge can still
            // push its viewport toward an adjoining settlement.
            focus = focus.Clamp(RegionOrigin(Vector2I.Zero) + size / 2,
                RegionOrigin(SurfaceState.GridSize) - size / 2);
        }
        var view = new Rect2(focus - size / 2, size);
        if (camera is not null && arrival is null)
            view = view.Merge(new Rect2(_worldRoot.ToLocal(camera.GetScreenCenterPosition()) - size / 2, size));
        // Feet are the sort pivot. Tall sprites south of the viewport can
        // project into it, but a northern sector only casts short shadows
        // below its edge. An isotropic margin forced three invisible chunks
        // onto the crossing frame at long zoom. Keep town rooftops conservative.
        var terrainView = view.GrowIndividual(108,44,108,185);
        view = view.Grow(185);
        if (changed || _waitingTowns.Any(t => t.Work.IsCompleted || camera is null
            || view.Intersects(SectorBounds(t.Area))))
        {
            StreamWorldTowns(_streamedAround!.Value, _wantedRegions, camera is null ? null : view);
            _pendingRegions.Clear();
            foreach (var candidate in _wantedRegions)
                if (!_surfaceChunks.ContainsKey(candidate)) _pendingRegions.Add(candidate);
            if (budget != int.MaxValue) budget = 0; // Town attachment gets its own frame.
        }
        Rect2 Bounds(Vector2I cell) => new(RegionOrigin(cell), OverworldRegionVisual.RegionPixelSize);
        if (budget != int.MaxValue)
            _pendingRegions.Sort((a, b) => Bounds(a).GetCenter().DistanceSquaredTo(focus)
                .CompareTo(Bounds(b).GetCenter().DistanceSquaredTo(focus)));
        for (int i = 0; i < _pendingRegions.Count;)
        {
            var cell = _pendingRegions[i];
            if (_waitingTowns.Any(t => t.Area.HasPoint(cell))
                || (budget != int.MaxValue && cell != _streamedAround && !terrainView.Intersects(Bounds(cell))
                    && (budget <= 0 || _surfaceFields?.Ready(cell) == false)))
            {
                i++;
                continue;
            }
            EnsureSurfaceRegion(cell);
            _pendingRegions.RemoveAt(i);
            budget--;
        }
        _worldRoot.SetMeta("overworld_loaded_regions", _surfaceChunks.Count);
        _worldRoot.SetMeta("surface_active_chunks", _surfaceChunks.Count);
    }

    private void EnsureSurfaceRegion(Vector2I region)
    {
        if (_surfaceChunks.ContainsKey(region) || _worldRoot is null
            || SurfaceState.CellAt(region) is not { } cell || (!cell.Passable && cell.Biome != OverworldBiome.Ocean)) return;
        bool camp = region == SurfaceState.Camp;
        string kind = SurfaceRegionPlan.Kind(SurfaceState, region);
        var settlement = SurfaceRegionPlan.SettlementAt(SurfaceState, region);
        var openExits = cell.Biome == OverworldBiome.Ocean
            ? OverworldRegionExits.None
            : SurfaceRegionPlan.RoadExits(SurfaceState, region);
        var banditSite = SurfaceState.BanditSiteAt(region);
        var town = settlement?.Town;
        var liveTown = LiveTownAt(region);
        var chunk = new OverworldRegionVisual(region, kind, camp ? WorldSeed : SurfaceState.Seed, openExits, SurfaceRegionPlan.SeaEdges(SurfaceState, region),
            campCell: SurfaceState.Camp, banditSiteScale: banditSite?.Scale,
            seaRegions: SurfaceState.Geography is null ? SurfaceState.SeaRegions : null,
            geography: SurfaceState.Geography, rivers: SurfaceState.Rivers, villageId: town?.Id,
            district: settlement?.District ?? SettlementDistrict.Core,
            districtExits: SurfaceRegionPlan.LocalDistrictExits(SurfaceState, region), plannedTown: liveTown != null, fields: _surfaceFields,
            townBridges: liveTown?.Bake.Plan.Bridges.Count > 0, watchFocus: WatchFocus(region))
        {
            Name = $"OverworldRegion_{region.X}_{region.Y}",
            Position = RegionOrigin(region),
            ZIndex = camp ? -12 : 0,
        };
        var bell = chunk.Watch;
        _worldRoot.AddChild(chunk);
        chunk.AttachDepthSprites(_worldRoot);
        var runtime = new SurfaceRegionRuntime { Visual = chunk };
        _surfaceChunks[region] = runtime;
        if (liveTown != null) AddTownSlice(liveTown, chunk, region);
        BuildSurfaceCollision(chunk, region);
        if (bell != null) AddWatchMarker(runtime, bell);
        BuildGeographicSites(runtime, region);

        if (liveTown == null && !camp && cell.Passable && town is not null && settlement is not null)
        {
            var profile = SettlementStoryProfile.ForTown(town.Id);
            if (settlement.District == SettlementDistrict.Core)
            {
                var marker = SpawnMarker(town.Id, "surface_town", Bilingual(town.NameEn, town.NameZh),
                    Bilingual("Read the settlement notice.", "查看聚落公告。"), SafeSurfacePoint(RegionOrigin(region) + new Vector2(480, 405), chunk), "");
                marker.SetLocalizedText(zh => zh ? (town.NameZh, "查看聚落公告。")
                    : (town.NameEn, "Read the settlement notice."));
                runtime.OwnedNodes.Add(marker);
                if (!town.IsRuined && _playerCreatureAnimator is not null)
                {
                    var resident = HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker("survivor")!, _playerCreatureAnimator);
                    resident.Name = "SurfaceTownResident";
                    resident.Position = SafeSurfacePoint(RegionOrigin(region) + new Vector2(538, 375), chunk);
                    _worldRoot.AddChild(resident);
                    runtime.OwnedNodes.Add(resident);
                }
            }
            else
            {
                var districtName = SettlementStoryProfile.DistrictName(settlement.District, profile);
                string rolesEn = SettlementStoryProfile.LocalizeRoles(chunk.VillageRoleSummary, chinese: false);
                string rolesZh = SettlementStoryProfile.LocalizeRoles(chunk.VillageRoleSummary, chinese: true);
                if (string.IsNullOrEmpty(rolesEn)) rolesEn = "public space";
                if (string.IsNullOrEmpty(rolesZh)) rolesZh = "公共空間";
                string noticeEn = $"{profile.EnglishTheme}. {districtName.English}: {rolesEn}. {profile.EnglishTrade} connects this quarter to the town road.";
                string noticeZh = $"{profile.ChineseTheme}。{districtName.Chinese}：{rolesZh}。{profile.ChineseTrade}沿著道路與鎮內各區相連。";
                var marker = SpawnMarker($"district-{town.Id}-{region.X}-{region.Y}", "surface_district",
                    Bilingual(districtName.English, districtName.Chinese), Bilingual(noticeEn, noticeZh),
                    SafeSurfacePoint(RegionOrigin(region) + new Vector2(480, 405), chunk), "");
                marker.SetLocalizedText(zh => zh ? (districtName.Chinese, noticeZh) : (districtName.English, noticeEn));
                marker.SetMeta("settlement_town_id", town.Id);
                marker.SetMeta("settlement_district", (int)settlement.District);
                runtime.OwnedNodes.Add(marker);
                // The trade quarter gets a recognizable human presence using
                // the same approved merchant sprite sheet as the camp trader.
                if (!town.IsRuined && settlement.District == SettlementDistrict.Trade && _playerCreatureAnimator is not null)
                {
                    var merchant = HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker("merchant")!, _playerCreatureAnimator);
                    merchant.Name = "SurfaceMarketKeeper";
                    merchant.Position = SafeSurfacePoint(RegionOrigin(region) + new Vector2(538, 375), chunk);
                    _worldRoot.AddChild(merchant);
                    runtime.OwnedNodes.Add(merchant);
                }
            }
            for (int index = 0; index < chunk.GeneratedHouseCount; index++)
            {
                var buildingName = SettlementStoryProfile.BuildingName(chunk.GeneratedHouseRole(index), profile);
                string en = buildingName.English;
                string zh = buildingName.Chinese;
                var doorMarker = SpawnMarker($"house-door-{region.X}-{region.Y}-{index}", "house_door",
                    Bilingual(en, zh), Bilingual("Press E to open the door.", "按 E 開門。"),
                    chunk.Position + chunk.HouseDoorInteractionPosition(index), "");
                doorMarker.SetLocalizedText(chinese => chinese ? (zh, "按 E 開門。") : (en, "Press E to open the door."));
                doorMarker.SetMeta("surface_house_index", index);
                doorMarker.DrawRing = false;
                runtime.OwnedNodes.Add(doorMarker);
            }
        }
        if (!camp && cell.Passable && SurfaceState.IsDragonLairAt(region))
        {
            var detail = chunk.LairDetail;
            var marker = SpawnMarker(SurfaceState.DragonLair.Id, "surface_lair",
                Bilingual(SurfaceState.DragonLair.NameEn, SurfaceState.DragonLair.NameZh),
                Bilingual(detail.En, detail.Zh),
                SafeSurfacePoint(RegionOrigin(region) + new Vector2(224, 272), chunk), "");
            marker.DrawRing = false;
            marker.SetLocalizedText(zh => zh
                ? (SurfaceState.DragonLair.NameZh, detail.Zh)
                : (SurfaceState.DragonLair.NameEn, detail.En));
            runtime.OwnedNodes.Add(marker);
        }
    }

    private void BuildGeographicSites(SurfaceRegionRuntime runtime, Vector2I region)
    {
        foreach (var site in SurfaceState.GeographicSites.Where(item => item.Position == region))
        {
            Vector2 anchor = RegionOrigin(region) + site.Offset * OverworldRegionVisual.RegionPixelSize;
            anchor = SafeSurfacePoint(anchor, runtime.Visual);
            string path = $"res://Assets/Art/Overworld/Regions/{site.Asset}.png";
            var art = GD.Load<Texture2D>(path);
            var footing = new StaticBody2D
            {
                Name = $"Site_{site.Id}", Position = anchor + Vector2.Up * 27f,
                CollisionLayer = 1, CollisionMask = 0,
            };
            var prop = new Sprite2D
            {
                Texture = art,
                Offset = Vector2.Up * art.GetHeight() * .5f,
                Scale = Vector2.One * SunlitCamp.PixelScale,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            };
            footing.AddChild(prop);
            footing.AddChild(new CollisionShape2D
            {
                Position = Vector2.Up * 5,
                Shape = new RectangleShape2D { Size = new Vector2(Math.Min(80, art.GetWidth() * .7f), 10) },
            });
            _worldRoot!.AddChild(footing);
            runtime.OwnedNodes.Add(footing);
            string detail = site.FerryDestination.HasValue
                ? Bilingual("Take the ferry across the channel.", "搭渡船穿越海峽。")
                : Bilingual("A landmark recorded on the expedition chart.", "遠征地圖上標記的地標。");
            var marker = SpawnMarker(site.Id, site.FerryDestination.HasValue ? "surface_ferry" : "surface_landmark",
                Bilingual(site.NameEn, site.NameZh), detail, anchor, "");
            marker.SetLocalizedText(zh => (zh ? site.NameZh : site.NameEn,
                site.FerryDestination.HasValue
                    ? (zh ? "搭渡船穿越海峽。" : "Take the ferry across the channel.")
                    : (zh ? "遠征地圖上標記的地標。" : "A landmark recorded on the expedition chart.")));
            marker.DrawRing = false;
            runtime.OwnedNodes.Add(marker);
        }
    }

    private void CrossSurfaceFerry(WorldMarker marker)
    {
        if (!OnSurface || _player is null) return;
        var departure = SurfaceState.GeographicSites.FirstOrDefault(site => site.Id == marker.MarkerId);
        if (departure?.FerryDestination is not { } region) return;
        var arrival = SurfaceState.GeographicSites.FirstOrDefault(site => site.Position == region && site.FerryDestination == departure.Position);
        if (arrival is null) return;
        var local = arrival.Offset * OverworldRegionVisual.RegionPixelSize;
        var inland = local.DirectionTo(OverworldRegionVisual.RegionPixelSize * .5f);
        EnterSurfaceRegion(region, RegionOrigin(region) + local + inland * 38f, arrivingByFerry: true);
        ShowMessage(Bilingual($"The ferry reaches {arrival.NameEn}.", $"渡船抵達{arrival.NameZh}。"));
    }

    private void BuildSurfaceCollision(OverworldRegionVisual chunk, Vector2I region)
    {
        const int tile = OverworldRegionVisual.TileSize;
        var body = new StaticBody2D { Name = "RegionCollision", CollisionLayer = 1, CollisionMask = 0 };
        chunk.AddChild(body);
        chunk.AddRiverRails(body);
        void Block(Vector2 center, Vector2 size) => body.AddChild(new CollisionShape2D
        {
            Position = center,
            Shape = new RectangleShape2D { Size = size },
        });
        var extent = OverworldRegionVisual.RegionPixelSize;
        bool BlocksEdge(Vector2I neighbor) => SurfaceState.Geography is null
            ? SurfaceState.CellAt(neighbor) is not { Passable: true } : !SurfaceState.IsInBounds(neighbor);
        if (BlocksEdge(region + Vector2I.Up)) Block(new Vector2(extent.X / 2, -8), new Vector2(extent.X, 16));
        if (BlocksEdge(region + Vector2I.Down)) Block(new Vector2(extent.X / 2, extent.Y + 8), new Vector2(extent.X, 16));
        if (BlocksEdge(region + Vector2I.Left)) Block(new Vector2(-8, extent.Y / 2), new Vector2(16, extent.Y));
        if (BlocksEdge(region + Vector2I.Right)) Block(new Vector2(extent.X + 8, extent.Y / 2), new Vector2(16, extent.Y));
        foreach (var footing in chunk.PropFootings) Block(footing.GetCenter(), footing.Size);
        // Terrain collision uses tile runs. Resolve the town once so each run
        // can be cut around its decks without another territory lookup.
        var liveTown = LiveTownAt(region);
        bool cutsTownDecks = liveTown?.Decks.Count > 0;
        for (int y = 0; y < OverworldRegionVisual.RegionSizeCells.Y; y++)
        {
            int x = 0;
            while (x < OverworldRegionVisual.RegionSizeCells.X)
            {
                if (!chunk.HasTerrainCollision(new Vector2I(x, y))) { x++; continue; }
                int start = x++;
                while (x < OverworldRegionVisual.RegionSizeCells.X && chunk.HasTerrainCollision(new Vector2I(x, y))) x++;
                var terrainRun = new Rect2(start * tile, y * tile, (x - start) * tile, tile);
                if (cutsTownDecks)
                    CutTownDecks(liveTown!, chunk.Position, terrainRun, Block);
                else Block(terrainRun.GetCenter(), terrainRun.Size);
            }
        }
    }

    private Vector2 SafeSurfacePoint(Vector2 position, OverworldRegionVisual? explicitChunk = null)
    {
        var chunk = explicitChunk ?? _surfaceChunk;
        if (chunk is null) return position;
        var town = LiveTownAt((Vector2I)SurfaceChartPosition(chunk.Position).Round());
        bool Allowed(Vector2 p) => (chunk.IsWalkable(p) || town?.OnDeck(p) == true) && (town?.Clear(p) ?? true);
        if (Allowed(position)) return position;
        const int tile = OverworldRegionVisual.TileSize;
        var best = chunk.Position + OverworldRegionVisual.RegionPixelSize / 2f;
        float nearest = float.PositiveInfinity;
        for (int y = 0; y < OverworldRegionVisual.RegionSizeCells.Y; y++)
        for (int x = 0; x < OverworldRegionVisual.RegionSizeCells.X; x++)
        {
            var point = chunk.Position + new Vector2(x + .5f, y + .5f) * tile;
            if (!Allowed(point)) continue;
            float distance = point.DistanceSquaredTo(position);
            if (distance >= nearest) continue;
            nearest = distance;
            best = point;
        }
        return best;
    }

    private void ShowSurfaceTown(WorldMarker marker)
    {
        var town = SurfaceState.Towns.FirstOrDefault(item => item.Id == marker.MarkerId);
        if (town is null) return;
        var faction = SurfaceState.Factions.FirstOrDefault(item => item.Id == town.FactionId);
        var latest = SurfaceState.EventLog.LastOrDefault(item => item.Position == town.Position && item.Kind != OverworldEventKind.DayAdvanced);
        var story = SettlementStoryProfile.ForTown(town.Id);
        string info = town.IsRuined
            ? Bilingual("Abandoned ruins", "已荒廢的聚落")
            : Bilingual($"Population {town.Population} · Supplies {town.Supplies} · Integrity {town.Integrity}%",
                $"人口 {town.Population} · 補給 {town.Supplies} · 完整度 {town.Integrity}%");
        var lines = new[] { Bilingual(story.EnglishTheme, story.ChineseTheme),
            Bilingual(story.EnglishNotice, story.ChineseNotice),
            faction is null ? "" : Bilingual(faction.NameEn, faction.NameZh), info,
            latest is null ? "" : Bilingual(latest.TextEn, latest.TextZh) };
        ShowOverlay(Bilingual(town.NameEn, town.NameZh), string.Join("\n", lines.Where(line => line.Length > 0)), Bilingual("Close", "關閉"));
    }

    private void RefreshSurfaceEnemies()
    {
        if (_player is null || _worldRoot is null) return;
        // Keep distant pursuers eligible without expanding every distant
        // stockade and pack into an individual roster on each attachment.
        var homes = _surfaceEnemies.Values.Select(e => e.Home).ToHashSet();
        homes.UnionWith(_surfaceChunks.Keys);
        var wanted = new Dictionary<string, SurfaceEnemyPlan>(StringComparer.Ordinal);
        var model = SurfaceState;
        if (model.Megabeast is { Alive: true } beast && beast.Position != model.Camp)
            wanted[beast.Id] = new(beast.Position, "jade_colossus", beast.Health, beast.MaxHealth, 0, "beast");

        foreach (var site in model.BanditSites)
        {
            if (site.Defeated || site.Position == model.Camp || !homes.Contains(site.Position)) continue;
            for (int i = 0; i < site.Headcount; i++)
            {
                string id = $"surface-{site.Id}-{i}";
                var (skin, health) = BanditRoster(site, i);
                if (!_deadEnemyIds.Contains(id))
                    wanted[id] = new(site.Position, skin, health, health, i, "bandit");
            }
        }
        foreach (var pack in model.MonsterPacks)
        {
            if (!pack.Hostile || pack.Position == model.Camp || !homes.Contains(pack.Position)) continue;
            var skin = pack.Id switch
            {
                "pack-mire-goblins" => "goblin_archer",
                "pack-marsh-spiders" => "cave_spider",
                _ when pack.Id.StartsWith("frontier-pack-", StringComparison.Ordinal) => "goblin_captain",
                _ => "giant_rat",
            };
            for (int i = 0; i < pack.Count; i++)
            {
                string id = $"surface-{pack.Id}-{i}";
                if (!_deadEnemyIds.Contains(id))
                    wanted[id] = new(pack.Position, skin, 29, 29, i + 5, "pack");
            }
        }

        foreach (var (id, entry) in _surfaceEnemies.ToArray())
        {
            if (wanted.TryGetValue(id, out var plan) && entry.Home == plan.Home && IsLiveSurfaceEnemy(entry.Actor)
                && (_surfaceChunks.ContainsKey(entry.Home) || CanKeepSurfacePursuer(entry.Actor))) continue;
            RetireSurfaceEnemy(id, entry);
        }

        foreach (var (id, plan) in wanted)
            if (!_surfaceEnemies.ContainsKey(id) && _surfaceChunks.TryGetValue(plan.Home, out var home))
                SpawnSurfaceEnemy(id, plan, home.Visual);
    }

    private static bool IsLiveSurfaceEnemy(EnemyCombatant actor) =>
        GodotObject.IsInstanceValid(actor) && !actor.IsQueuedForDeletion()
        && actor.GetNodeOrNull<HealthComponent>("Health") is { CurrentHealth: > 0 };

    private bool CanKeepSurfacePursuer(EnemyCombatant actor)
    {
        if (_player is null || !IsLiveSurfaceEnemy(actor)
            || _player.GlobalPosition.DistanceSquaredTo(actor.GlobalPosition) > PursuitKeepDistance * PursuitKeepDistance)
            return false;
        var at = (Vector2I)SurfaceChartPosition(actor.GlobalPosition).Floor();
        return _surfaceChunks.ContainsKey(at);
    }

    private void RetireUnloadedSurfaceEnemies()
    {
        foreach (var (id, entry) in _surfaceEnemies.ToArray())
        {
            if (!IsLiveSurfaceEnemy(entry.Actor)
                || (!_surfaceChunks.ContainsKey(entry.Home) && !CanKeepSurfacePursuer(entry.Actor)))
                RetireSurfaceEnemy(id, entry);
        }
    }

    private void RetireSurfaceEnemy(string id, SurfaceEnemyRuntime entry)
    {
        _surfaceEnemies.Remove(id);
        if (!GodotObject.IsInstanceValid(entry.Actor)) return;
        if (entry.Actor.GetNodeOrNull<HealthComponent>("Health") is { } health
            && health.CurrentHealth > 0 && health.CurrentHealth < health.MaxHealth)
            _surfaceEnemyWounds[id] = (entry.Home, health.Ratio);
        else
            _surfaceEnemyWounds.Remove(id);
        if (_worldRoot is not null)
            foreach (var projectile in _worldRoot.GetChildren().OfType<EnemyProjectile>().ToArray())
                if (projectile.Source == entry.Actor) DetachSurfaceNode(projectile);
        DetachSurfaceNode(entry.Actor);
    }

    private static (string Skin, float Health) BanditRoster(OverworldBanditSite site, int index) => (index % 4) switch
    {
        0 => ("goblin_captain", 54),
        1 => ("goblin_archer", 34),
        2 => ("skeleton_warrior", 48),
        _ => ("goblin_captain", site.Scale == "large" ? 62 : 46),
    };

    // Wide creatures queue behind the lead attacker on a narrow deck. On
    // open ground the sideways component lets followers fan out around it.
    private Vector2 SteerSurfacePack(EnemyCombatant actor, Vector2 heading)
    {
        if (_player == null) return heading;
        var point = actor.Position;
        var target = _player.Position;
        var steer = heading;
        foreach (var entry in _surfaceEnemies.Values)
        {
            var peer = entry.Actor;
            if (peer == actor || !GodotObject.IsInstanceValid(peer) || peer.State == EnemyCombatant.CombatState.Dead) continue;
            var gap = point - peer.Position;
            float distance = gap.Length();
            if (distance >= 72f * SurfaceActorUnit) continue;
            // Give the front runner right of way. Wind-up, recoil and attacks
            // use their original authored motion; never shove another body.
            float priority = point.DistanceSquaredTo(target) - peer.Position.DistanceSquaredTo(target);
            if (peer.State == EnemyCombatant.CombatState.Chase &&
                (priority < 0 || (priority == 0 && actor.GetInstanceId() < peer.GetInstanceId()))) continue;
            var away = distance > .01f ? gap / distance : heading.Orthogonal();
            steer += away * Mathf.Clamp((72f - distance / SurfaceActorUnit) / 15f, 0f, 2f);
        }
        return steer.LimitLength();
    }

    private void SpawnSurfaceEnemy(string id, SurfaceEnemyPlan plan, OverworldRegionVisual chunk)
    {
        if (GD.Load<PackedScene>("res://Scenes/CombatEnemy.tscn")?.Instantiate<EnemyCombatant>() is not { } enemy) return;
        var (home, skin, current, max, offset, kind) = plan;
        if (_surfaceEnemyWounds.Remove(id, out var previous) && previous.Home == home)
            current = Mathf.Min(current, max * previous.Fraction);
        enemy.Name = id;
        enemy.WorldUnit = SurfaceActorUnit;
        if (skin == "giant_rat") enemy.SteerPack = SteerSurfacePack;
        Vector2 local = kind == "bandit" ? chunk.BanditSpawnPosition(offset)
            : new Vector2(475 + (offset % 4 - 1) * 63, 275 + (offset / 4) * 69);
        enemy.Position = SafeSurfacePoint(chunk.Position + local, chunk);
        if (kind == "bandit")
        {
            var origin = chunk.Position;
            enemy.PursuitWaypointOverride = (from, target) =>
            {
                if (!GodotObject.IsInstanceValid(chunk)) return null;
                return chunk.BanditGateWaypoint(from - origin, target - origin) is { } gate ? origin + gate : null;
            };
        }
        enemy.MoveSpeed = kind == "beast" ? 75 : 63;
        enemy.NoticeRange = kind == "beast" ? 345 : 250;
        enemy.AttackDamage = kind == "beast" ? 23 : 9;
        AddCreatureVisual(enemy, skin, kind == "beast" ? 1.95f : 1.5f);
        if (enemy.GetNodeOrNull<HealthComponent>("Health") is { } health)
        {
            health.MaxHealth = max;
            health.CurrentHealth = current;
            if (kind == "beast")
                health.Damaged += (_, _, _, hp) =>
                {
                    int remaining = Mathf.CeilToInt(health.Ratio * SurfaceState.Megabeast.MaxHealth);
                    int damage = SurfaceState.Megabeast.Health - remaining;
                    if (!SurfaceState.DamageMegabeast(damage)) return;
                    if (!SurfaceState.Megabeast.Alive && _surfaceCell.HasValue)
                        Callable.From(RefreshSurfaceEnemies).CallDeferred();
                    RequestSnapshot();
                };
            health.Died += killer =>
            {
                HandleMonsterDeath(enemy, killer);
                if (kind != "beast") _deadEnemyIds.Add(id);
                if (kind == "pack")
                {
                    var pack = SurfaceState.MonsterPacks.FirstOrDefault(item => id.StartsWith($"surface-{item.Id}-", StringComparison.Ordinal));
                    if (pack is not null && Enumerable.Range(0, pack.Count)
                        .All(index => _deadEnemyIds.Contains($"surface-{pack.Id}-{index}")))
                        SurfaceState.ClearMonsterPack(pack.Id);
                }
                var banditSite = kind == "bandit"
                    ? SurfaceState.BanditSites.FirstOrDefault(site => id.StartsWith($"surface-{site.Id}-", StringComparison.Ordinal))
                    : null;
                if (banditSite is not null && Enumerable.Range(0, banditSite.Headcount)
                    .All(index => _deadEnemyIds.Contains($"surface-{banditSite.Id}-{index}")))
                {
                    SurfaceState.ClearBanditSite(banditSite.Id);
                    if (_surfaceCell.HasValue) Callable.From(RefreshSurfaceEnemies).CallDeferred();
                    ShowMessage(Bilingual($"{banditSite.NameEn} cleared.", $"{banditSite.NameZh}已清除。"));
                }
                if (_activeCharacter is { Alive: true } hero && killer == _player)
                {
                    hero.Coins += kind == "beast" ? 60 : 4;
                    GainExperience(kind == "beast" ? 90 : 12);
                }
                RequestSnapshot();
            };
        }
        _worldRoot!.AddChild(enemy);
        if (kind == "beast") ConfigureEnemyVariant(enemy, null, "crypt_sweep");
        RegisterMonster(enemy, $"surface:{SurfaceState.Seed}:{id}", skin, 0, SurfaceState.Seed,
            kind == "bandit" ? "bandit" : null);
        _surfaceEnemies[id] = new SurfaceEnemyRuntime(enemy, home);
    }

    // Runtime hooks used by the campaign smoke to exercise victory and migration
    // while the player is standing in an active streamed region.
    public void DefeatSurfaceEncounterForTesting(string encounter)
    {
        if (encounter == "bandit")
        {
            string prefix = $"surface-{SurfaceState.BanditCamp.Id}-";
            foreach (var enemy in _surfaceEnemies.Where(entry => entry.Key.StartsWith(prefix, StringComparison.Ordinal))
                .Select(entry => entry.Value.Actor).ToArray())
                enemy.GetNodeOrNull<HealthComponent>("Health")?.ApplyDamage(new DamageInfo(null, 999, "test-surface"));
        }
        else if (encounter == "beast" && SurfaceState.Megabeast.Alive
            && _surfaceEnemies.TryGetValue(SurfaceState.Megabeast.Id, out var beast))
            beast.Actor.GetNodeOrNull<HealthComponent>("Health")?.ApplyDamage(new DamageInfo(null, 999, "test-surface"));
    }

    public void AdvanceSurfaceDayForTesting() => AdvanceSurfaceClock(SurfaceDayLength);
    public Vector2I SurfaceLakeSectorForTesting() => SurfaceState.Geography?.CoupledLakeSector() ?? new(-1, -1);

    public float SurfaceLakeCoverageForTesting(Vector2 atlasPosition) =>
        SurfaceState.Geography?.LakeCoverage(atlasPosition * OverworldRegionVisual.RegionPixelSize) ?? 0;

    public Vector2I SurfaceSiteSectorForTesting(string id) =>
        SurfaceState.GeographicSites.FirstOrDefault(site => site.Id == id)?.Position ?? new Vector2I(-1, -1);

    public int SurfaceRoadExitMaskForTesting(int x, int y) => (int)SurfaceState.RoadExitsAt(new Vector2I(x, y));
    public Godot.Collections.Array<Vector2> SurfaceRiverPathForTesting(int index)
    {
        var paths = SurfaceState.Rivers?.Paths;
        if (paths is null || index < 0 || index >= paths.Count) return [];
        Vector2 origin = RegionOrigin(Vector2I.Zero);
        return new Godot.Collections.Array<Vector2>(paths[index].Select(point => origin + point));
    }
}
