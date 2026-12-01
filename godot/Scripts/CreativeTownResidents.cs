using AbyssalLegacy.Art;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

/// <summary>Small, self-contained town resident schedule and pathfinding layer.</summary>
internal sealed class CreativeTownResidents
{
    private const int Cell = CreativeTownCatalog.Cell;
    private static readonly Vector2I[] Directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
    private readonly CreativeTownLayout _layout;
    private readonly CreativeTownGround _ground;
    private readonly Node2D _actors;
    private readonly Node2D _player;
    private readonly Func<Vector2I, bool> _isBlocked;
    private readonly Action<CreativeTownPlacement, bool> _setDoorOpen;
    private readonly List<Resident> _residents = new();
    private float _scheduleTimer;
    private bool _lastNight;
    private bool _layoutDirty = true;

    public static IReadOnlyList<(string Id, string English, string Chinese)> Options { get; } =
    [
        ("ilyra", "Keeper Ilyra", "守望者伊莉拉"),
        ("mara", "Sister Mara", "瑪拉修女"),
    ];

    public CreativeTownResidents(CreativeTownLayout layout, CreativeTownGround ground, Node2D actors, Node2D player,
        Func<Vector2I, bool> isBlocked, Action<CreativeTownPlacement, bool> setDoorOpen)
    {
        _layout = layout;
        _ground = ground;
        _actors = actors;
        _player = player;
        _isBlocked = isBlocked;
        _setDoorOpen = setDoorOpen;
        AddResident("ilyra", "Keeper Ilyra", "guide", new Vector2I(75, 58), 0);
        AddResident("mara", "Sister Mara", "cleric", new Vector2I(85, 58), 1);
    }

    /// <summary>Call after an edit or resident assignment to re-evaluate routes and beds.</summary>
    public void MarkLayoutChanged() => _layoutDirty = true;

    public bool BlocksPlayer(Vector2 next, float clearance)
    {
        foreach (var resident in _residents)
        {
            if (resident.Sleeping) continue;
            var feet = resident.Actor.Position;
            var footprint = new Rect2(feet - new Vector2(9f, 6f), new Vector2(18f, 12f)).Grow(clearance);
            if (footprint.HasPoint(next) && (!footprint.HasPoint(_player.Position)
                || next.DistanceSquaredTo(feet) < _player.Position.DistanceSquaredTo(feet)))
                return true;
        }
        return false;
    }

    public bool IsUsingDoor(CreativeTownPlacement door)
    {
        var footprint = CreativeTownLayout.Footprint(door)
            .Select(tile => new Rect2((Vector2)tile * Cell, Vector2.One * Cell).Grow(7));
        return _residents.Any(resident => !resident.Sleeping
            && footprint.Any(cell => cell.HasPoint(resident.Actor.Position)));
    }

    public void Tick(double delta, double townClockHours)
    {
        if (!double.IsFinite(delta) || delta <= 0) return;
        bool night = townClockHours >= 20 || townClockHours < 6;
        _scheduleTimer -= (float)delta;
        if (_scheduleTimer <= 0 || night != _lastNight || _layoutDirty)
        {
            _scheduleTimer = night ? float.PositiveInfinity : 9f;
            _lastNight = night;
            _layoutDirty = false;
            foreach (var resident in _residents) Schedule(resident, night);
        }

        foreach (var resident in _residents)
        {
            if (resident.Sleeping) continue;
            Move(resident, (float)delta);
        }
    }

    private void AddResident(string id, string name, string marker, Vector2I requestedSpawn, int seed)
    {
        var spawn = FindNearestWalkable(requestedSpawn);
        var actor = new Node2D { Name = $"TownResident_{seed}", Position = Center(spawn), ZAsRelative = true };
        actor.AddChild(new AnimatedSprite2D
        {
            Name = "RpgMakerSprite", Scale = Vector2.One * .95f, Visible = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        });
        var animator = new RpgMakerCharacterAnimator { Name = "ResidentAnimator", UseLpcWarrior = true };
        actor.AddChild(animator);
        _actors.AddChild(actor);
        // HumanNpcVisual reads the configured hero scale/foot plane, and its
        // movement-facing code tracks this actor as its own local player.
        animator.Sprite.Visible = false;
        var visual = HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker(marker)!, animator);
        visual.Name = "ResidentVisual";
        visual.FollowPlayer(_player);
        actor.AddChild(visual);
        var sleepActor = new Node2D { Name = $"ResidentSleep_{id}", Visible = false };
        var sleepHead = new Sprite2D
        {
            Name = "SleepingHead",
            Texture = MakeSleepingHead(visual),
            Centered = true,
            Position = new Vector2(0, -51),
            Scale = Vector2.One * visual.GetNode<Sprite2D>("Body").Scale.X,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ZIndex = 1,
        };
        sleepActor.AddChild(sleepHead);
        var sleep = new Label
        {
            Name = "SleepMark", Text = "z Z", Visible = true,
            Position = new Vector2(-9, -71),
            Modulate = new Color("#f5dfaa"),
        };
        sleep.AddThemeFontOverride("font", PixelUi.Font);
        sleep.AddThemeFontSizeOverride("font_size", 10);
        sleepActor.AddChild(sleep);
        _actors.AddChild(sleepActor);
        actor.SetMeta("resident_id", id);
        actor.SetMeta("resident_name", name);
        actor.SetMeta("resident_state", "day_idle");
        _residents.Add(new Resident(id, actor, sleepActor, sleep, spawn));
    }

    private static Texture2D MakeSleepingHead(HumanNpcVisual visual)
    {
        // The first frame faces down. Take the head from the same LPC cel used out of bed.
        var body = visual.GetNode<Sprite2D>("Body");
        using var sheet = body.Texture!.GetImage();
        using var crop = sheet.GetRegion(new Rect2I(48, 45, 32, 24));
        return ImageTexture.CreateFromImage(crop);
    }

    private void Schedule(Resident resident, bool night)
    {
        if (night)
        {
            var bedroom = BedroomFor(resident.Id);
            if (bedroom is { Doors.Count: > 0 } && ScheduleBed(resident, bedroom)) return;

            // With no assigned bedroom, residents stay close to their own
            // spawn; they do not wander through private gates or claim a bed.
            var routeHome = FindNearestWalkable(resident.Spawn + new Vector2I(0, 3));
            RouteTo(resident, routeHome, allowGates: resident.SleepBed is not null);
            resident.SleepCell = null;
            resident.SleepBed = null;
            resident.NightIdle = true;
            resident.IsReturning = false;
            resident.IsMorningReturn = false;
            resident.Sleeping = false;
            resident.Actor.Visible = true;
            resident.SleepActor.Visible = false;
            resident.Actor.SetMeta("resident_state", "night_idle");
            return;
        }
        bool wasInBedroom = resident.SleepBed is not null;
        resident.Sleeping = false;
        resident.Actor.Visible = true;
        resident.SleepActor.Visible = false;
        resident.SleepBed = null;
        resident.SleepCell = null;
        resident.NightIdle = false;
        Vector2I[] stroll = [Vector2I.Zero, new(-2, 1), new(-1, -2), new(2, -1), new(3, 1)];
        var offset = wasInBedroom ? Vector2I.Zero : stroll[resident.StrollIndex++ % stroll.Length];
        var target = FindNearestWalkable(resident.Spawn + offset);
        RouteTo(resident, target, allowGates: wasInBedroom);
        resident.IsReturning = target == resident.Spawn;
        resident.IsMorningReturn = resident.IsReturning;
        resident.Actor.SetMeta("resident_state", resident.IsReturning ? "morning_return" : "day_stroll");
    }

    private bool ScheduleBed(Resident resident, CreativeTownBedroom bedroom)
    {
        var room = bedroom.Cells.ToHashSet();
        foreach (var bed in bedroom.Beds.OrderBy(item => item.Anchor.Y).ThenBy(item => item.Anchor.X))
        {
            var neighbors = CreativeTownLayout.Footprint(bed)
                .SelectMany(tile => Directions.Select(direction => tile + direction))
                .Distinct()
                .Where(cell => room.Contains(cell) && IsWalkable(cell, allowGate: false))
                .OrderBy(cell => cell.DistanceSquaredTo(bed.Anchor + Vector2I.Down));
            foreach (var cell in neighbors)
            {
                if (!RouteTo(resident, cell)) continue;
                resident.SleepCell = cell;
                resident.SleepBed = bed;
                resident.NightIdle = false;
                resident.IsReturning = true;
                resident.IsMorningReturn = false;
                resident.Sleeping = false;
                resident.Actor.Visible = true;
                resident.SleepActor.Visible = false;
                resident.Actor.SetMeta("resident_state", "night_walk");
                return true;
            }
        }
        return false;
    }

    private CreativeTownBedroom? BedroomFor(string id)
    {
        var residence = _layout.GetValidResidences().FirstOrDefault(link =>
            string.Equals(link.NpcId, id, StringComparison.OrdinalIgnoreCase));
        return residence is null ? null : _layout.FindBedroomForResidence(residence.InteriorTarget);
    }

    private bool RouteTo(Resident resident, Vector2I target, bool allowGates = true)
    {
        var start = CellAt(resident.Actor.Position);
        if (!IsWalkable(target, allowGates)) target = FindNearestWalkable(target);
        var route = FindPath(start, target, allowGates);
        if (route.Count == 0 && start != target)
        {
            resident.Path.Clear();
            return false;
        }
        resident.Path.Clear();
        foreach (var cell in route) resident.Path.Enqueue(cell);
        return true;
    }

    private List<Vector2I> FindPath(Vector2I start, Vector2I goal, bool allowGates)
    {
        var frontier = new Queue<Vector2I>();
        var previous = new Dictionary<Vector2I, Vector2I?> { [start] = null };
        frontier.Enqueue(start);
        while (frontier.Count > 0)
        {
            var current = frontier.Dequeue();
            if (current == goal) break;
            foreach (var dir in Directions)
            {
                var next = current + dir;
                if (previous.ContainsKey(next) || !IsWalkable(next, allowGates)) continue;
                previous[next] = current;
                frontier.Enqueue(next);
            }
        }
        if (!previous.ContainsKey(goal)) return new List<Vector2I>();
        var result = new List<Vector2I>();
        for (Vector2I? point = goal; point is { } value && value != start; point = previous[value]) result.Add(value);
        result.Reverse();
        return result;
    }

    private bool IsWalkable(Vector2I cell, bool allowGate)
    {
        if (cell.X < 0 || cell.Y < 0 || cell.X >= _layout.Size.X || cell.Y >= _layout.Size.Y || _ground.IsWater(cell)) return false;
        var fixture = _layout.At(cell)?.Fixture;
        if (fixture is null || fixture.Id is "rug" || CreativeTownLayout.IsCrop(fixture.Id)) return true;
        if (fixture.Id == "wood_gate") return allowGate;
        return !_isBlocked(cell);
    }

    private Vector2I FindNearestWalkable(Vector2I origin)
    {
        if (IsWalkable(origin, allowGate: false)) return origin;
        for (int radius = 1; radius <= 20; radius++)
        for (int y = -radius; y <= radius; y++)
        for (int x = -radius; x <= radius; x++)
        {
            if (Math.Abs(x) != radius && Math.Abs(y) != radius) continue;
            var candidate = origin + new Vector2I(x, y);
            if (IsWalkable(candidate, allowGate: false)) return candidate;
        }
        return origin;
    }

    private void Move(Resident resident, float delta)
    {
        if (resident.Path.Count == 0)
        {
            if (resident.SleepCell is { } target && CellAt(resident.Actor.Position) == target)
                Sleep(resident);
            else if (resident.NightIdle)
                resident.Actor.SetMeta("resident_state", "night_idle");
            else if (resident.IsReturning)
            {
                resident.IsReturning = false;
                if (resident.IsMorningReturn)
                {
                    resident.IsMorningReturn = false;
                    resident.Actor.SetMeta("resident_state", "day_idle");
                }
                else Sleep(resident);
            }
            return;
        }

        var nextCell = resident.Path.Peek();
        if (_layout.At(nextCell)?.Fixture is { Id: "wood_gate" } gate)
            _setDoorOpen(gate, true);
        var targetPoint = Center(nextCell);
        var offset = targetPoint - resident.Actor.Position;
        float distance = 38f * delta;
        if (offset.Length() <= distance)
        {
            resident.Actor.Position = targetPoint;
            resident.Path.Dequeue();
        }
        else resident.Actor.Position += offset.Normalized() * distance;
        if (resident.Path.Count == 0 && resident.IsReturning)
        {
            resident.IsReturning = false;
            if (resident.IsMorningReturn)
            {
                resident.IsMorningReturn = false;
                resident.Actor.SetMeta("resident_state", "day_idle");
            }
            else Sleep(resident);
        }
    }

    private void Sleep(Resident resident)
    {
        resident.Sleeping = true;
        resident.Actor.Visible = false;
        resident.Actor.SetMeta("resident_state", "sleeping");
        var bed = resident.SleepBed;
        if (bed is null)
        {
            resident.Sleeping = false;
            resident.Actor.Visible = true;
            resident.NightIdle = true;
            resident.Actor.SetMeta("resident_state", "night_idle");
            return;
        }
        resident.SleepActor.Position = new Vector2(
            (bed.Anchor.X + bed.Size.X * .5f) * Cell,
            (bed.Anchor.Y + bed.Size.Y) * Cell);
        resident.SleepActor.Visible = true;
        resident.SleepMark.Visible = true;
        // Keep the little Z marker visible over the bed while the body itself
        // is hidden inside the blankets/bed rendering supplied by the town.
    }

    private static Vector2I CellAt(Vector2 point) => new(Mathf.FloorToInt(point.X / Cell), Mathf.FloorToInt(point.Y / Cell));
    private static Vector2 Center(Vector2I cell) => (Vector2)cell * Cell + Vector2.One * (Cell / 2f);

    private sealed class Resident(string id, Node2D actor, Node2D sleepActor, Label sleepMark, Vector2I spawn)
    {
        public string Id { get; } = id;
        public Node2D Actor { get; } = actor;
        public Node2D SleepActor { get; } = sleepActor;
        public Label SleepMark { get; } = sleepMark;
        public Vector2I Spawn { get; } = spawn;
        public Queue<Vector2I> Path { get; } = new();
        public Vector2I? SleepCell { get; set; }
        public CreativeTownPlacement? SleepBed { get; set; }
        public bool Sleeping { get; set; }
        public bool IsReturning { get; set; }
        public bool IsMorningReturn { get; set; }
        public bool NightIdle { get; set; }
        public int StrollIndex { get; set; }
    }
}
