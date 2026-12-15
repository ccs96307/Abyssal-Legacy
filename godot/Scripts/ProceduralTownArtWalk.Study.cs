using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

public partial class ProceduralTownArtWalk
{
    private bool _studyCaptureRunning;
    private readonly List<object> _studyMovementDiagnostics = [];

    /// <summary>Captures three real viewport states for the shop, inn, and workshop reference models.</summary>
    internal async void BeginStudyCapture(string directory)
    {
        if (_studyCaptureRunning) return;
        _studyCaptureRunning = true;
        _studyMovementDiagnostics.Clear();
        int exitCode = 0;
        var results = new List<object>();
        var errors = new List<string>();
        try
        {
            string output = Path.GetFullPath(directory);
            Directory.CreateDirectory(output);
            if (DisplayServer.GetName() == "headless")
                throw new InvalidOperationException("Viewport photography requires a graphical Godot display driver.");
            // Preserve the normal 1.25 world zoom while giving the tallest roofs a
            // larger rendered viewport. The live window and content canvas match.
            GetTree().Root.ContentScaleSize = new Vector2I(1536, 1024);
            GetTree().Root.Size = new Vector2I(1536, 1024);
            GetWindow().GrabFocus();
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var selected = new[]
            {
                _town.Layout.Buildings.FirstOrDefault(building => building.Use == ProceduralTownParcels.BuildingUse.Shop),
                _town.Layout.Buildings.FirstOrDefault(building => building.Use == ProceduralTownParcels.BuildingUse.Inn),
                _town.Layout.Buildings.FirstOrDefault(building => building.Use == ProceduralTownParcels.BuildingUse.Workshop),
            };
            if (selected.Any(building => building is null))
                throw new InvalidOperationException("Study capture requires the reference shop, inn, and workshop.");

            foreach (var building in selected.Select(item => item!))
            {
                if (!_placements.TryGetValue(building.Id, out var placement))
                    throw new InvalidOperationException($"No rendered elevation for {building.Id}.");
                var key = building.Use switch
                {
                    ProceduralTownParcels.BuildingUse.Shop => "shop",
                    ProceduralTownParcels.BuildingUse.Inn => "inn",
                    _ => "workshop",
                };
                Vector2 outward = ((Vector2)placement.Facing).Normalized();
                Vector2 porch = TownProjection.UnprojectGround(placement.Portal) + outward * 18f;
                Vector2 court = key == "workshop" ? CellCenter(new Vector2I(36, 19)) : porch;
                var framingBuildings = key == "shop"
                    ? _town.Layout.Buildings.Where(item => item.Use == ProceduralTownParcels.BuildingUse.Shop).ToArray()
                    : new[] { building };
                int leftCell = framingBuildings.SelectMany(item => item.FootprintCells).Min(cell => cell.X);
                int rightCell = framingBuildings.SelectMany(item => item.FootprintCells).Max(cell => cell.X);
                float groupCenterX = (leftCell + rightCell + 1f) * CellPixels * .5f;
                var rendered = _elevations.First(item => item.Placement.BuildingId == building.Id);
                float highestOpaqueY = HighestOpaqueWorldY(rendered);
                // The viewport includes the actual roof crest while retaining the hero and
                // porch in frame. The same normal zoom and target remain fixed through interaction.
                float roofFramedY = Mathf.Lerp(placement.GroundY, highestOpaqueY, .45f);
                _studyCameraTarget = new Vector2(groupCenterX, roofFramedY);
                _cameraCenter = _studyCameraTarget.Value;
                HeroPlanPosition = porch;
                _inside = false;
                _nearbyDoor = building;
                _previousOcclusionPosition = Vector2.Inf;
                UpdateRoofCover();
                await StudyFrames(2);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                SetMassing(true);
                await StudyFrames(2);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                string massingFile = Path.Combine(output, $"{key}-01-massing.png");
                SaveViewport(massingFile);

                SetMassing(false);
                await StudyFrames(2);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                string texturedFile = Path.Combine(output, $"{key}-02-textured.png");
                SaveViewport(texturedFile);
                GD.Print($"STUDY {key}: captured massing and textured views");

                bool walkBefore = IsWalkable(HeroPlanPosition);
                Vector2 start = HeroPlanPosition;
                bool walkedBefore = await StudyWalkTo(start + outward * 20f, 4f, 12);
                bool returnedBefore = await StudyWalkTo(start, 4f, 12);
                walkedBefore &= returnedBefore;

                bool courtyardWalkable = key != "workshop" || IsWalkable(court);
                bool courtyardReached = key != "workshop";
                if (key == "workshop")
                {
                    // Navigate around the workshop's side wing into its open mouth,
                    // then return by the same clear path before using the actual door.
                    bool reached = await StudyWalkTo(court, 5f, 24);
                    courtyardReached = reached && HeroPlanPosition.DistanceTo(court) < 24f && IsWalkable(HeroPlanPosition);
                    bool returned = await StudyWalkOutdoorPath(porch, 24);
                    courtyardReached &= returned;
                    if (HeroPlanPosition.DistanceTo(porch) > 9f)
                        errors.Add("Workshop courtyard trip did not return the hero to the porch.");
                }

                await ParseStudyInteraction(true);
                await StudyFrames(3);
                await ParseStudyInteraction(false);
                await StudyFrames(1);
                bool entered = _inside && _interior is not null && _interiorBuildingId == building.Id;
                bool walkAfter = _inside && IsWalkable(HeroPlanPosition);
                bool collisionBlocked = false;
                bool walkedAfter = false;
                string insideFile = Path.Combine(output, $"{key}-03-interior.png");
                if (entered && _interior is { } activeRoom)
                {
                    collisionBlocked = activeRoom.BlockedCells.Count > 0
                        && !IsWalkable(CellCenter(activeRoom.BlockedCells.First()));
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    SaveViewport(insideFile);
                    Vector2 insideStart = HeroPlanPosition;
                    Vector2 insideTarget = FarthestReachableInteriorPoint(activeRoom, insideStart);
                    walkedAfter = insideTarget.DistanceTo(insideStart) > 8f
                        && await StudyWalkPath(activeRoom, insideStart, insideTarget, 12);
                    if (walkedAfter) await StudyWalkPath(activeRoom, insideTarget, insideStart, 12);
                    await ParseStudyInteraction(true);
                    await StudyFrames(3);
                    await ParseStudyInteraction(false);
                    await StudyFrames(2);
                }
                else
                {
                    errors.Add($"Interaction did not enter {building.Id} from the porch.");
                }

                bool exited = !_inside && IsWalkable(HeroPlanPosition)
                    && HeroPlanPosition.DistanceTo(CellCenter(building.Entrance.RouteToRoad[0])) < 5f;
                GD.Print($"STUDY {key}: entered={entered}, walkBefore={walkedBefore}, walkAfter={walkedAfter}, courtyard={courtyardReached}, exited={exited}");
                if (!walkBefore) errors.Add($"Porch was blocked for {building.Id}.");
                if (!walkedBefore) errors.Add($"Hero could not walk before entering {building.Id}.");
                if (!walkAfter) errors.Add($"Interior spawn was blocked for {building.Id}.");
                if (!walkedAfter) errors.Add($"Hero could not walk inside {building.Id}.");
                if (!collisionBlocked) errors.Add($"Interior collision did not block an occupied cell in {building.Id}.");
                if (!courtyardWalkable || !courtyardReached) errors.Add("Workshop courtyard was not walkable and reachable.");
                if (!exited) errors.Add($"Interaction did not return from {building.Id} to a walkable porch.");
                results.Add(new
                {
                    model = key, buildingId = building.Id, massing = Path.GetFileName(massingFile),
                    textured = Path.GetFileName(texturedFile), interior = Path.GetFileName(insideFile),
                    cameraTargetX = _studyCameraTarget.Value.X, cameraTargetY = _studyCameraTarget.Value.Y,
                    walkBefore, walkedBefore, entered, walkAfter, walkedAfter, collisionBlocked,
                    courtyardWalkable, courtyardReached, exited,
                });
                if (_inside) await ParseStudyInteraction(true);
                await StudyFrames(1);
            }
        }
        catch (Exception exception)
        {
            exitCode = 1;
            errors.Add(exception.ToString());
        }
        finally
        {
            SetMassing(false);
            _studyCameraTarget = null;
            string output = Path.GetFullPath(directory);
            Directory.CreateDirectory(output);
            var report = new
            {
                schema = 1, seed = _town.Streets.Seed, reference = _town.IsReferenceStreet,
                normalZoom = true, captures = results, movement = _studyMovementDiagnostics, errors, passed = exitCode == 0 && errors.Count == 0,
            };
            File.WriteAllText(Path.Combine(output, "study.json"),
                JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            if (exitCode == 0 && errors.Count > 0) exitCode = 1;
            GetTree().Quit(exitCode);
        }
    }

    private async Task StudyFrames(int count)
    {
        for (int frame = 0; frame < count; frame++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<bool> StudyWalkTo(Vector2 target, float tolerance, int extraPhysicsTicks)
    {
        bool movedX = await StudyAxisTo(target.X, true, tolerance, extraPhysicsTicks);
        bool movedY = await StudyAxisTo(target.Y, false, tolerance, extraPhysicsTicks);
        return movedX && movedY && HeroPlanPosition.DistanceTo(target) <= tolerance * 1.5f && IsWalkable(HeroPlanPosition);
    }

    private async Task<bool> StudyAxisTo(float target, bool horizontal, float tolerance, int extraPhysicsTicks)
    {
        float Current() => horizontal ? HeroPlanPosition.X : HeroPlanPosition.Y;
        if (Math.Abs(Current() - target) <= tolerance) return true;
        Key key = horizontal
            ? target > Current() ? Key.D : Key.A
            : target > Current() ? Key.S : Key.W;
        string action = key switch { Key.A => "move_left", Key.D => "move_right", Key.W => "move_up", _ => "move_down" };
        var binding = InputMap.ActionGetEvents(action).OfType<InputEventKey>().First();
        Key boundKey = binding.PhysicalKeycode != Key.None ? binding.PhysicalKeycode : binding.Keycode;
        float initial = Current();
        var press = new InputEventKey { Keycode = boundKey, PhysicalKeycode = boundKey, Pressed = true };
        Input.ParseInputEvent(press);
        GetViewport().PushInput(press, true);
        ulong startFrame = Engine.GetPhysicsFrames(), lastProgressFrame = startFrame;
        ulong maximumTicks = (ulong)Math.Ceiling(Math.Abs(target - Current()) / (WalkSpeed / 60.0))
            + (ulong)Math.Max(1, extraPhysicsTicks);
        float best = Math.Abs(Current() - target);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        bool accepted = _heldDirections.ContainsKey(boundKey);
        int stoppedTicks = 0;
        try
        {
            while (Math.Abs(Current() - target) > tolerance)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                float remaining = Math.Abs(Current() - target);
                ulong physicsFrame = Engine.GetPhysicsFrames();
                if (remaining + .5f < best) { best = remaining; lastProgressFrame = physicsFrame; }
                stoppedTicks = (int)(physicsFrame - lastProgressFrame);
                if (physicsFrame - startFrame >= maximumTicks || stoppedTicks >= 15) break;
            }
        }
        finally
        {
            var release = new InputEventKey { Keycode = boundKey, PhysicalKeycode = boundKey, Pressed = false };
            Input.ParseInputEvent(release);
            GetViewport().PushInput(release, true);
            await StudyFrames(2);
        }
        _studyMovementDiagnostics.Add(new { key = boundKey.ToString(), horizontal, target, start = initial, final = Current(),
            delta = Current() - initial, reached = Math.Abs(Current() - target) <= tolerance, accepted,
            physicsTicks = Engine.GetPhysicsFrames() - startFrame, stoppedTicks, focus = GetWindow().HasFocus() });
        return Math.Abs(Current() - target) <= tolerance;
    }

    private async Task<bool> StudyWalkOutdoorPath(Vector2 destination, int extraPhysicsTicks)
    {
        Vector2I start = new(Mathf.FloorToInt(HeroPlanPosition.X / 32f), Mathf.FloorToInt(HeroPlanPosition.Y / 32f));
        Vector2I goal = new(Mathf.FloorToInt(destination.X / 32f), Mathf.FloorToInt(destination.Y / 32f));
        var parents = new Dictionary<Vector2I, Vector2I>();
        var seen = new HashSet<Vector2I> { start };
        var queue = new Queue<Vector2I>(); queue.Enqueue(start);
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
        while (queue.TryDequeue(out var cell))
        foreach (var direction in directions)
        {
            var next = cell + direction;
            if (next.X < 0 || next.Y < 0 || next.X >= _town.Streets.Width || next.Y >= _town.Streets.Height
                || !IsWalkable(CellCenter(next)) || !seen.Add(next)) continue;
            parents[next] = cell;
            queue.Enqueue(next);
        }
        if (!seen.Contains(goal)) return false;
        var path = new List<Vector2I> { goal };
        while (path[^1] != start) path.Add(parents[path[^1]]);
        path.Reverse();
        foreach (var cell in path.Skip(1))
            if (!await StudyWalkTo(CellCenter(cell), 5f, extraPhysicsTicks)) return false;
        return await StudyWalkTo(destination, 5f, extraPhysicsTicks);
    }

    private async Task<bool> StudyWalkPath(ProceduralTownInteriors.RoomView room, Vector2 from,
        Vector2 to, int extraPhysicsTicks)
    {
        var start = new Vector2I(Mathf.FloorToInt(from.X / 32f), Mathf.FloorToInt(from.Y / 32f));
        var goal = new Vector2I(Mathf.FloorToInt(to.X / 32f), Mathf.FloorToInt(to.Y / 32f));
        var parents = new Dictionary<Vector2I, Vector2I>();
        var seen = new HashSet<Vector2I> { start };
        var queue = new Queue<Vector2I>(); queue.Enqueue(start);
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
        while (queue.TryDequeue(out var cell))
        foreach (var direction in directions)
        {
            var next = cell + direction;
            if (!room.FloorCells.Contains(next) || room.BlockedCells.Contains(next) || !seen.Add(next)) continue;
            parents[next] = cell;
            queue.Enqueue(next);
        }
        if (!seen.Contains(goal)) return false;
        var path = new List<Vector2I> { goal };
        while (path[^1] != start) path.Add(parents[path[^1]]);
        path.Reverse();
        foreach (var cell in path.Skip(1))
            if (!await StudyWalkTo(CellCenter(cell), 4f, extraPhysicsTicks)) return false;
        return HeroPlanPosition.DistanceTo(to) <= 24f;
    }

    private Vector2 FarthestReachableInteriorPoint(ProceduralTownInteriors.RoomView room, Vector2 from)
    {
        var start = new Vector2I(Mathf.FloorToInt(from.X / 32f), Mathf.FloorToInt(from.Y / 32f));
        var seen = new HashSet<Vector2I> { start };
        var queue = new Queue<Vector2I>(); queue.Enqueue(start);
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
        while (queue.TryDequeue(out var cell))
        foreach (var direction in directions)
        {
            var next = cell + direction;
            if (!room.FloorCells.Contains(next) || room.BlockedCells.Contains(next) || !seen.Add(next)) continue;
            queue.Enqueue(next);
        }
        var target = seen.Select(CellCenter).Where(IsWalkable)
            .Where(position => position.DistanceTo(from) > 16f && position.DistanceTo(from) < 96f)
            .OrderBy(position => position.DistanceSquaredTo(from)).FirstOrDefault(from);
        return target;
    }

    private Task ParseStudyInteraction(bool pressed)
    {
        var binding = InputMap.ActionGetEvents("interact").OfType<InputEventKey>().First();
        Key code = binding.PhysicalKeycode != Key.None ? binding.PhysicalKeycode : binding.Keycode;
        return ParseStudyKey(code, pressed);
    }

    private async Task ParseStudyKey(Key key, bool pressed)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed });
        await StudyFrames(2);
    }

    private void SaveViewport(string path)
    {
        var texture = GetViewport()?.GetTexture();
        var image = texture?.GetImage();
        if (image is null || image.IsEmpty()) throw new IOException("The study viewport did not return a rendered image.");
        Error result = image.SavePng(path);
        image.Dispose();
        if (result != Error.Ok) throw new IOException($"Could not save viewport capture {path}: {result}.");
    }

    private float HighestOpaqueWorldY(TownWalkElevation building)
    {
        using var image = building.Texture.GetImage();
        int top = image.GetHeight();
        for (int y = 0; y < image.GetHeight() && top == image.GetHeight(); y++)
        for (int x = 0; x < image.GetWidth(); x++)
            if (image.GetPixel(x, y).A > .02f) { top = y; break; }
        if (top >= image.GetHeight()) throw new InvalidOperationException($"Elevation {building.Placement.BuildingId} has no opaque roof pixels.");
        return building.Placement.GroundY - image.GetHeight() + top;
    }

    private static Vector2 CellCenter(Vector2I cell) => ((Vector2)cell + Vector2.One * .5f) * 32f;
}
