using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public enum DungeonTileKind
{
    Void = 0,
    Wall = 1,
    Floor = 2,
    Door = 3,
}

/// <summary>
/// Seeded tile dungeon with a randomized four-way room graph. Room rectangles are deliberately
/// exposed as data: future camp rooms and resident schedules can target a concrete room rather
/// than a marker floating over the floor. Actor movement remains continuous physics movement.
/// </summary>
[GlobalClass]
public partial class DungeonWorld : Node2D
{
    // 48 px is the RPG Maker MV/MZ character/tile grid unit. Player movement still uses continuous
    // physics coordinates; only world construction, collision, room planning and map art are tiled.
    public const int TileSize = 48;
    public const int ExpandedGenerationScheme = 5;
    public const int CurrentGenerationScheme = 6;
    internal const int LegacyMapWidth = 152;
    internal const int LegacyMapHeight = 112;
    // Scheme 5 uses additional area for a deeper, more varied room network.
    // Older schemes retain their original grid bounds and topology.
    public const int MapWidth = 192;
    public const int MapHeight = 144;
    private const int GridColumns = 4;
    private const int GridRows = 4;
    private const int GridCellWidth = 36;
    private const int GridCellHeight = 26;
    private const int GridOriginX = 4;
    private const int GridOriginY = 4;

    private bool[,] _walkable = new bool[LegacyMapWidth, LegacyMapHeight];
    private bool[,] _doors = new bool[LegacyMapWidth, LegacyMapHeight];
    private bool[,] _jailFloor = new bool[LegacyMapWidth, LegacyMapHeight];
    private bool[,] _explored = new bool[LegacyMapWidth, LegacyMapHeight];
    private int[,] _roomAt = new int[LegacyMapWidth, LegacyMapHeight];
    private readonly List<Rect2I> _roomRects = new();
    private readonly List<RoomConnection> _roomConnections = new();
    private readonly List<Vector2I> _roomCenters = new();
    private readonly List<Rect2I> _jailPockets = new();
    private readonly List<Vector2I> _jailGates = new();
    private int _floor;
    private int _seed;
    private int _generation;
    private FloorTheme _theme;
    private Vector2 _spawn;
    private Vector2 _exit;
    private Vector2 _guardian;
    private int _spawnRoom;
    private int _exitRoom;
    private StaticBody2D? _collisionRoot;
    private Node2D? _terrainBatchRoot;
    private Texture2D? _tileAtlas, _paving, _joinedWalls;
    private Color _wallTint;
    private const int WallAtlasColumns = 16;
    private static readonly Vector2I[] WallNeighbors =
    [
        Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left,
        new(1, -1), new(1, 1), new(-1, 1), new(-1, -1),
    ];
    internal bool UseCatacombArt { get; set; }
    private bool HasCatacombArt => UseCatacombArt && _floor == 1;

    [Export] public int InitialSeed { get; set; } = 0x5A17A1;
    [Export(PropertyHint.Range, "0,5,1")] public int InitialFloor { get; set; } = 0;
    // Scheme 1 preserves pre-overhaul save geometry. Scheme 3 uses connected room growth.
    [Export] public int InitialGenerationScheme { get; set; } = 1;
    /// <summary>Use the continuous streamed world around SunlitCamp on campaign floor zero.</summary>
    [Export] public bool UseOverworldSurface { get; set; }

    public int FloorIndex => _floor;
    public Vector2I GridSize { get; private set; } = new(LegacyMapWidth, LegacyMapHeight);
    public Vector2I GetGridSize() => GridSize;
    public int WorldSeed => _seed;
    public int GenerationIndex => _generation;
    public int RoomCount => _roomRects.Count;
    public int ConnectionCount => _roomConnections.Count;
    public int GetRoomCount() => _roomRects.Count;
    public Vector2 GetSpawnPosition() => _spawn;
    public Vector2 GetDescentPosition() => _exit;
    public Vector2 GetExitPosition() => _exit;
    public Vector2 GetGuardianPosition() => _guardian;
    public int GetSpawnRoomId() => _spawnRoom;
    public int GetExitRoomId() => _exitRoom;
    public bool IsWalkable(Vector2I cell) => InBounds(cell) && _walkable[cell.X, cell.Y];
    public Vector2 Rehome(Vector2 old, int clearance = 0)
    {
        var cell = WorldToCell(old);
        if (clearance == 0 && IsWalkable(cell)) return old;
        float best = float.PositiveInfinity;
        Vector2 result = _spawn;
        foreach (var bounds in _roomRects)
        {
            int margin = Math.Max(1, clearance);
            if (bounds.Size.X <= margin * 2 || bounds.Size.Y <= margin * 2) continue;
            var inner = bounds.Grow(-margin);
            if (clearance > 0 && inner.HasPoint(cell) && IsWalkable(cell)) return old;
            for (int y = inner.Position.Y; y < inner.End.Y; y++)
            for (int x = inner.Position.X; x < inner.End.X; x++)
            {
                var candidate = new Vector2I(x, y);
                if (!IsWalkable(candidate)) continue;
                Vector2 point = CellCenter(candidate);
                float distance = old.DistanceSquaredTo(point);
                if (distance < best) { best = distance; result = point; }
            }
        }
        return result;
    }
    public bool IsDoor(Vector2I cell) => InBounds(cell) && _doors[cell.X, cell.Y];
    public bool IsExplored(Vector2I cell) => InBounds(cell) && _explored[cell.X, cell.Y];
    public int GetRoomIdAt(Vector2I cell) => InBounds(cell) ? _roomAt[cell.X, cell.Y] : -1;
    public int GetRoomConnectionCount() => _roomConnections.Count;
    public IReadOnlyList<Rect2I> JailPockets => _jailPockets;
    public IReadOnlyList<Vector2I> JailGates => _jailGates;
    public int GetJailPocketCount() => _jailPockets.Count;
    public int GetJailGateCount() => _jailGates.Count;
    public Vector2I GetJailGate(int index) => index >= 0 && index < _jailGates.Count ? _jailGates[index] : new Vector2I(-1, -1);

    public Rect2I GetRoomBounds(int roomId) => roomId >= 0 && roomId < _roomRects.Count ? _roomRects[roomId] : new Rect2I();
    public Vector2 GetRoomCenter(int roomId) => roomId >= 0 && roomId < _roomCenters.Count ? CellCenter(_roomCenters[roomId]) : Vector2.Zero;
    public Vector2I GetRoomConnectionRooms(int connectionId)
    {
        if (connectionId < 0 || connectionId >= _roomConnections.Count) return new Vector2I(-1, -1);
        var c = _roomConnections[connectionId];
        return new Vector2I(c.RoomA, c.RoomB);
    }
    public Vector2I GetRoomConnectionDirection(int connectionId)
    {
        if (connectionId < 0 || connectionId >= _roomConnections.Count) return Vector2I.Zero;
        var c = _roomConnections[connectionId];
        return c.Direction;
    }

    public int GetTileKind(Vector2I cell)
    {
        if (!InBounds(cell)) return (int)DungeonTileKind.Void;
        if (_doors[cell.X, cell.Y]) return (int)DungeonTileKind.Door;
        return _walkable[cell.X, cell.Y] ? (int)DungeonTileKind.Floor : (int)DungeonTileKind.Wall;
    }

    /// <summary>True for an ordinary walkable tile inside a room, suitable for later room assignment.</summary>
    public bool IsBuildableRoomFloor(Vector2I cell)
    {
        if (!InBounds(cell) || !_walkable[cell.X, cell.Y] || _doors[cell.X, cell.Y]) return false;
        return _roomAt[cell.X, cell.Y] >= 0;
    }

    public override void _Ready()
    {
        _tileAtlas = GD.Load<Texture2D>("res://Assets/Art/DungeonTiles/Abyssal_Dungeon_Atlas_48.png");
        Generate(InitialSeed, InitialFloor);
    }

    public void Generate(int seed, int floor)
    {
        _seed = seed;
        _floor = Mathf.Clamp(floor, 0, 5);
        _generation++;
        bool expandedLayout = _floor > 0 && InitialGenerationScheme >= ExpandedGenerationScheme;
        GridSize = expandedLayout
            ? new Vector2I(MapWidth, MapHeight)
            : new Vector2I(LegacyMapWidth, LegacyMapHeight);
        _theme = FloorTheme.For(_floor);
        _wallTint = _floor switch
        {
            1 => new Color("#e7d6be"),
            2 => new Color("#f1c395"),
            3 => new Color("#b8d7ef"),
            4 => new Color("#d2c4e1"),
            _ => new Color("#bca8db"),
        };
        string material = _floor switch { 2 => "Foundry", 3 => "Cavern", 4 => "Ivory", 5 => "Basalt", _ => "Pilgrim" };
        if (IsInsideTree())
        {
            _paving = HasCatacombArt ? CatacombArt.Load("Paving")
                : GD.Load<Texture2D>($"res://Assets/Art/DungeonTiles/{material}Paving.png");
            if (_floor > 0)
                _joinedWalls ??= GD.Load<Texture2D>("res://Assets/Art/DungeonTiles/JoinedWalls.png");
        }
        _roomRects.Clear();
        _roomConnections.Clear();
        _roomCenters.Clear();
        _jailPockets.Clear();
        _jailGates.Clear();
        _floorPanels.Clear();
        _walkable = new bool[GridSize.X, GridSize.Y];
        _doors = new bool[GridSize.X, GridSize.Y];
        _jailFloor = new bool[GridSize.X, GridSize.Y];
        _explored = new bool[GridSize.X, GridSize.Y];
        _roomAt = new int[GridSize.X, GridSize.Y];
        for (int x = 0; x < GridSize.X; x++)
            for (int y = 0; y < GridSize.Y; y++) _roomAt[x, y] = -1;

        // Detach immediately so repeated in-tree regeneration never leaves duplicate collision.
        if (_collisionRoot is not null && GodotObject.IsInstanceValid(_collisionRoot))
        {
            RemoveChild(_collisionRoot);
            _collisionRoot.QueueFree();
            _collisionRoot = null;
        }
        if (_terrainBatchRoot is not null && GodotObject.IsInstanceValid(_terrainBatchRoot))
        {
            RemoveChild(_terrainBatchRoot);
            _terrainBatchRoot.QueueFree();
            _terrainBatchRoot = null;
        }

        var rng = new Random(unchecked(seed ^ (_floor * 7919)));
        if (expandedLayout) BuildExpandedRooms(rng);
        else if (InitialGenerationScheme >= 3) BuildGrownRooms(rng);
        else { BuildRooms(rng); BuildRoomGraph(rng); }
        CarveRoomInteriors(rng);
        CarveConnections(rng);
        if (InitialGenerationScheme >= 3) BuildJailPockets();
        if (expandedLayout && InitialGenerationScheme >= CurrentGenerationScheme) TrimOneTileSpurs();
        DressRooms(rng);

        _spawnRoom = InitialGenerationScheme >= 3 ? 0 : EnumerableIndexForLeftmostRoom(rng);
        _exitRoom = InitialGenerationScheme >= 3 ? FarthestRoom(_spawnRoom) : EnumerableIndexForRightmostRoom(rng, _spawnRoom);
        _spawn = CellCenter(_roomCenters[_spawnRoom]);
        _exit = CellCenter(_roomCenters[_exitRoom]);
        // Main's classic encounter anchor is approximately spawn + 440 px; it remains inside the
        // guaranteed east-neighbor room, whose center is 36 tiles away. Expose the precise center
        // for the boss controller to use instead of relying on that compatibility anchor.
        _guardian = ResolveGuardianRoom(_spawnRoom) is int bossRoom ? CellCenter(_roomCenters[bossRoom]) : _exit;

        if (_floor == 0) BuildCampClearing();
        if (IsInsideTree()) BuildCollisionRuns();
        if (IsInsideTree() && expandedLayout) BuildTerrainBatches();
        if (IsInsideTree()) QueueRedraw();
    }

    private void BuildCampClearing()
    {
        // Preserve the old seed's entrance anchor so existing camp saves keep their bearings.
        var center = WorldToCell(_spawn);
        var relative = UseOverworldSurface
            ? new Rect2I(new Vector2I(-10, -7), new Vector2I(20, 14))
            : SunlitCamp.PlayableCells;
        var playable = new Rect2I(center + relative.Position, relative.Size);
        _roomRects.Clear();
        _roomRects.Add(playable.Grow(1));
        _roomCenters.Clear();
        _roomCenters.Add(center);
        _roomConnections.Clear();
        _floorPanels.Clear();
        Array.Clear(_walkable);
        Array.Clear(_doors);
        for (int y = 0; y < GridSize.Y; y++)
        for (int x = 0; x < GridSize.X; x++)
        {
            var inside = playable.HasPoint(new Vector2I(x, y));
            _walkable[x,y] = inside;
            _roomAt[x,y] = inside ? 0 : -1;
        }
        _spawnRoom = _exitRoom = 0;
        _exit = _guardian = _spawn + new Vector2(5 * TileSize, UseOverworldSurface ? -64 : 0);
    }

    private void BuildRooms(Random rng)
    {
        for (int row = 0; row < GridRows; row++)
        for (int col = 0; col < GridColumns; col++)
        {
            int roomId = row * GridColumns + col;
            int centerX = GridOriginX + col * GridCellWidth + GridCellWidth / 2 + rng.Next(-2, 3);
            int centerY = GridOriginY + row * GridCellHeight + GridCellHeight / 2 + rng.Next(-1, 2);
            // Tighter room footprints give the connecting halls and thresholds a purpose, and
            // prevent each floor from reading as sixteen enormous empty arenas.
            int width = rng.Next(20, 27);
            int height = rng.Next(14, 19);

            // Each layer gets a different spatial rhythm as well as a different palette.
            // Deliberately vary dimensions by position so halls, side chambers and landmarks
            // alternate rather than repeating the same room silhouette.
            if ((_floor + col + row) % 4 == 0) width = Math.Min(31, width + 4);
            if ((_floor * 2 + col - row + 8) % 5 == 0) height = Math.Min(22, height + 3);

            // The floor-five Guardian chamber is deliberately generous while retaining the same
            // seeded topology as the other floors.
            if (_floor == 5 && col == 1 && row == 1)
            {
                width = 32;
                height = 22;
            }
            int x = centerX - width / 2;
            int y = centerY - height / 2;
            var room = new Rect2I(x, y, width, height);
            _roomRects.Add(room);
            _roomCenters.Add(new Vector2I(centerX, centerY));
            for (int tx = room.Position.X; tx < room.End.X; tx++)
            for (int ty = room.Position.Y; ty < room.End.Y; ty++)
                _roomAt[tx, ty] = roomId;
        }
    }

    private void BuildRoomGraph(Random rng)
    {
        var edges = new List<RoomConnection>();
        for (int row = 0; row < GridRows; row++)
        for (int col = 0; col < GridColumns; col++)
        {
            int id = row * GridColumns + col;
            if (col + 1 < GridColumns) edges.Add(new RoomConnection(id, id + 1, Vector2I.Right));
            if (row + 1 < GridRows) edges.Add(new RoomConnection(id, id + GridColumns, Vector2I.Down));
        }
        Shuffle(edges, rng);

        var parent = new int[_roomRects.Count];
        var rank = new byte[_roomRects.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        var extras = new List<RoomConnection>();
        foreach (var edge in edges)
        {
            if (Union(parent, rank, edge.RoomA, edge.RoomB)) _roomConnections.Add(edge);
            else extras.Add(edge);
        }
        // A couple of loops per floor stop the labyrinth reading as a single obvious route.
        int extraCount = Math.Max(2, extras.Count / 4);
        Shuffle(extras, rng);
        for (int i = 0; i < Math.Min(extraCount, extras.Count); i++) _roomConnections.Add(extras[i]);
    }

    private void BuildGrownRooms(Random rng)
    {
        // Begin with a recognizable vestibule, then grow from a randomly chosen existing room
        // in one of four directions. Candidate rectangles must clear existing footprints and
        // map margins; bounded retries guarantee generation terminates.
        int target = 12 + rng.Next(3);
        var first = new Rect2I(10, 40, 22, 20);
        _roomRects.Add(first);
        _roomCenters.Add(new Vector2I(first.Position.X + first.Size.X / 2, first.Position.Y + first.Size.Y / 2));
        for (int x = first.Position.X; x < first.End.X; x++)
        for (int y = first.Position.Y; y < first.End.Y; y++) _roomAt[x, y] = 0;

        var frontier = new List<int> { 0 };
        int attempts = 0;
        while (_roomRects.Count < target && attempts++ < target * 80)
        {
            int parent = frontier[rng.Next(frontier.Count)];
            var source = _roomRects[parent];
            var directions = new List<Vector2I> { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };
            Shuffle(directions, rng);
            bool placed = false;
            foreach (var dir in directions)
            {
                int width = rng.Next(16, 27), height = rng.Next(13, 21);
                int gap = rng.Next(6, 11);
                int cx = source.Position.X + source.Size.X / 2 + rng.Next(-3, 4);
                int cy = source.Position.Y + source.Size.Y / 2 + rng.Next(-3, 4);
                if (dir.X != 0) cx = dir.X < 0 ? source.Position.X - gap - width / 2 : source.End.X + gap + width / 2;
                else cy = dir.Y < 0 ? source.Position.Y - gap - height / 2 : source.End.Y + gap + height / 2;
                cx += rng.Next(-4, 5); cy += rng.Next(-4, 5);
                var candidate = new Rect2I(cx - width / 2, cy - height / 2, width, height);
                if (candidate.Position.X < 3 || candidate.Position.Y < 3 || candidate.End.X > LegacyMapWidth - 3 || candidate.End.Y > LegacyMapHeight - 3) continue;
                bool overlaps = false;
                foreach (var existing in _roomRects) if (existing.Grow(3).Intersects(candidate)) { overlaps = true; break; }
                if (overlaps) continue;
                int id = _roomRects.Count;
                _roomRects.Add(candidate);
                _roomCenters.Add(new Vector2I(cx, cy));
                for (int x = candidate.Position.X; x < candidate.End.X; x++)
                for (int y = candidate.Position.Y; y < candidate.End.Y; y++) _roomAt[x, y] = id;
                Vector2I delta = _roomCenters[id] - _roomCenters[parent];
                var direction = Math.Abs(delta.X) > Math.Abs(delta.Y)
                    ? new Vector2I(Math.Sign(delta.X), 0) : new Vector2I(0, Math.Sign(delta.Y));
                _roomConnections.Add(new RoomConnection(parent, id, direction));
                frontier.Add(id);
                placed = true;
                break;
            }
            if (!placed && frontier.Count > 1) frontier.Remove(parent);
        }
        // Defensive connected fallback if the bounded growth was constrained by the map edge.
        if (_roomRects.Count < 8) { _roomRects.Clear(); _roomCenters.Clear(); _roomConnections.Clear(); Array.Clear(_roomAt); for (int x=0;x<GridSize.X;x++) for (int y=0;y<GridSize.Y;y++) _roomAt[x,y]=-1; BuildRooms(rng); BuildRoomGraph(rng); }
    }

    private void BuildExpandedRooms(Random rng)
    {
        // Scheme 5 uses a bounded growth process in the enlarged map. Every new room is attached
        // to an existing frontier room, so even a dense selection of optional loops cannot strand
        // the entrance, exit, or encounters. Spacing leaves the connecting halls legible.
        int target = 20 + rng.Next(5);
        var first = new Rect2I(9, 58, 22, 18);
        AddGeneratedRoom(first);
        var frontier = new List<int> { 0 };
        int attempts = 0;
        while (_roomRects.Count < target && attempts++ < target * 160 && frontier.Count > 0)
        {
            int parent = frontier[rng.Next(frontier.Count)];
            var source = _roomRects[parent];
            var directions = new List<Vector2I> { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };
            Shuffle(directions, rng);
            bool placed = false;
            foreach (var dir in directions)
            {
                int width = rng.Next(14, 24), height = rng.Next(12, 19);
                int gap = rng.Next(5, 10);
                int cx = source.Position.X + source.Size.X / 2 + rng.Next(-5, 6);
                int cy = source.Position.Y + source.Size.Y / 2 + rng.Next(-5, 6);
                if (dir.X != 0) cx = dir.X < 0 ? source.Position.X - gap - width / 2 : source.End.X + gap + width / 2;
                else cy = dir.Y < 0 ? source.Position.Y - gap - height / 2 : source.End.Y + gap + height / 2;
                cx += rng.Next(-5, 6);
                cy += rng.Next(-5, 6);
                var candidate = new Rect2I(cx - width / 2, cy - height / 2, width, height);
                if (candidate.Position.X < 3 || candidate.Position.Y < 3
                    || candidate.End.X > GridSize.X - 3 || candidate.End.Y > GridSize.Y - 3) continue;
                bool overlaps = false;
                foreach (var existing in _roomRects)
                    if (existing.Grow(3).Intersects(candidate)) { overlaps = true; break; }
                if (overlaps) continue;

                int id = _roomRects.Count;
                AddGeneratedRoom(candidate);
                Vector2I delta = _roomCenters[id] - _roomCenters[parent];
                var direction = Math.Abs(delta.X) > Math.Abs(delta.Y)
                    ? new Vector2I(Math.Sign(delta.X), 0) : new Vector2I(0, Math.Sign(delta.Y));
                _roomConnections.Add(new RoomConnection(parent, id, direction));
                frontier.Add(id);
                placed = true;
                break;
            }
            if (!placed) frontier.Remove(parent);
        }

        // If a constrained seed cannot fit the intended count, the connected rooms already
        // placed remain valid. Add a few short loops between nearby rooms for alternate routes.
        var candidates = new List<(int A, int B, int Distance)>();
        for (int a = 0; a < _roomRects.Count; a++)
        for (int b = a + 1; b < _roomRects.Count; b++)
        {
            bool connected = false;
            foreach (var edge in _roomConnections)
                if (edge.RoomA == a && edge.RoomB == b || edge.RoomA == b && edge.RoomB == a) { connected = true; break; }
            if (connected) continue;
            int distance = Math.Abs(_roomCenters[a].X - _roomCenters[b].X)
                + Math.Abs(_roomCenters[a].Y - _roomCenters[b].Y);
            if (distance < 62) candidates.Add((a, b, distance));
        }
        Shuffle(candidates, rng);
        int loopCount = 3 + rng.Next(3);
        int added = 0;
        foreach (var pair in candidates)
        {
            if (added >= loopCount) break;
            Vector2I delta = _roomCenters[pair.B] - _roomCenters[pair.A];
            var direction = Math.Abs(delta.X) > Math.Abs(delta.Y)
                ? new Vector2I(Math.Sign(delta.X), 0) : new Vector2I(0, Math.Sign(delta.Y));
            _roomConnections.Add(new RoomConnection(pair.A, pair.B, direction));
            added++;
        }
    }

    private void AddGeneratedRoom(Rect2I room)
    {
        int id = _roomRects.Count;
        _roomRects.Add(room);
        _roomCenters.Add(new Vector2I(room.Position.X + room.Size.X / 2, room.Position.Y + room.Size.Y / 2));
        for (int x = room.Position.X; x < room.End.X; x++)
        for (int y = room.Position.Y; y < room.End.Y; y++) _roomAt[x, y] = id;
    }

    private int FarthestRoom(int start)
    {
        var distance = new int[_roomRects.Count];
        Array.Fill(distance, -1);
        var queue = new Queue<int>(); distance[start] = 0; queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            foreach (var edge in _roomConnections)
            {
                int next = edge.RoomA == current ? edge.RoomB : edge.RoomB == current ? edge.RoomA : -1;
                if (next < 0 || distance[next] >= 0) continue;
                distance[next] = distance[current] + 1; queue.Enqueue(next);
            }
        }
        int result = start;
        for (int i = 1; i < distance.Length; i++) if (distance[i] > distance[result]) result = i;
        return result;
    }

    private void CarveRoomInteriors(Random rng)
    {
        for (int roomId = 0; roomId < _roomRects.Count; roomId++)
        {
            var room = _roomRects[roomId];
            for (int x = room.Position.X; x < room.End.X; x++)
            for (int y = room.Position.Y; y < room.End.Y; y++)
            {
                bool wall = x == room.Position.X || x == room.End.X - 1 || y == room.Position.Y || y == room.End.Y - 1;
        if (InitialGenerationScheme >= 3 && !InsideRoomFootprint(roomId, x, y)) wall = true;
                _walkable[x, y] = !wall;
            }
        }
    }

    private bool InsideRoomFootprint(int roomId, int x, int y)
    {
        var room = _roomRects[roomId];
        int lx = x - room.Position.X, ly = y - room.Position.Y;
        int midX = room.Size.X / 2, midY = room.Size.Y / 2;
        // Four unmistakably different footprints keep the center open for corridors.
        if (InitialGenerationScheme >= 4)
        {
            // New layouts use seeded notches and cross cuts inside their bounding rooms.
            // The map remains bounded by the same rectangles and connected by the same graph.
            int notch = (roomId * 7 + _floor * 3) % 5;
            bool cut = (notch == 0 && lx < 3 && ly > midY - 2)
                || (notch == 1 && lx >= room.Size.X - 3 && ly < midY + 2)
                || (notch == 2 && ly < 3 && lx > midX - 3)
                || (notch == 3 && ly >= room.Size.Y - 3 && lx < midX + 2);
            if (cut) return false;
            return (roomId % 4) switch
            {
                0 => lx <= midX + 2 || ly <= midY - 2,
                1 => lx >= midX - 2 || ly >= midY + 1,
                2 => Math.Abs(ly - midY) <= 3 || Math.Abs(lx - midX) <= 5,
                _ => Math.Abs(lx - midX) <= 4 || (ly < midY && lx < midX + 2) || (ly >= midY && lx > midX - 2),
            };
        }
        return (roomId % 4) switch
        {
            0 => !(lx < 4 && ly < 5) && !(lx >= room.Size.X - 4 && ly >= room.Size.Y - 5),
            1 => lx <= midX + 3 || ly <= midY - 1,
            2 => Math.Abs(ly - midY) <= 4 || Math.Abs(lx - midX) <= 4,
            _ => Math.Abs(lx - midX) <= 5 || (ly < midY && lx < midX + 1) || (ly >= midY && lx > midX - 1),
        };
    }

    private void BuildJailPockets()
    {
        if (_roomRects.Count < 5) return;
        int roomId = 3;
        var room = _roomRects[roomId];
        int width = 4, height = 4;
        int left = room.Position.X + room.Size.X / 2 + 1;
        int top = room.End.Y - height - 3;
        if (left + width >= room.End.X - 2 || top <= room.Position.Y + 2) return;
        var pocket = new Rect2I(left, top, width, height);
        _jailPockets.Add(pocket);
        for (int x = pocket.Position.X; x < pocket.End.X; x++)
        for (int y = pocket.Position.Y; y < pocket.End.Y; y++)
        {
            _walkable[x, y] = false;
            bool interior = x > pocket.Position.X && x < pocket.End.X - 1
                && y > pocket.Position.Y && y < pocket.End.Y - 1;
            _jailFloor[x, y] = interior;
        }
        var gate = new Vector2I(pocket.Position.X + width / 2, pocket.End.Y - 1);
        _jailGates.Add(gate);
        _jailFloor[gate.X, gate.Y] = true;
        _walkable[gate.X, gate.Y] = false;
    }

    private void CarveConnections(Random rng)
    {
        foreach (var edge in _roomConnections)
        {
            Vector2I a = _roomCenters[edge.RoomA];
            Vector2I b = _roomCenters[edge.RoomB];
            if (edge.Direction.X != 0)
            {
                CarveAxisSegment(a.X, a.Y, b.X, a.Y, 1);
                CarveAxisSegment(b.X, a.Y, b.X, b.Y, 1);
            }
            else
            {
                CarveAxisSegment(a.X, a.Y, a.X, b.Y, 1);
                CarveAxisSegment(a.X, b.Y, b.X, b.Y, 1);
            }
            // Give the L bend a small, seeded lateral bay for a less mechanical layout.
            if (rng.NextDouble() < 0.25 && edge.Direction.X != 0)
            {
                int bayY = Mathf.Clamp(a.Y + (rng.Next(0, 2) == 0 ? -2 : 2), 2, GridSize.Y - 3);
                // Older saves retain their original side bays. New layouts omit
                // the short blind branches while consuming the same random draws.
                if (InitialGenerationScheme < CurrentGenerationScheme)
                    CarveAxisSegment(a.X + 3, a.Y, a.X + 3, bayY, 1);
            }
        }
        // Re-open all room interiors around the broad connector entries after hall carving.
        if (InitialGenerationScheme < 3)
            foreach (var room in _roomRects)
            for (int x = room.Position.X + 1; x < room.End.X - 1; x++)
            for (int y = room.Position.Y + 1; y < room.End.Y - 1; y++) _walkable[x, y] = true;
        // Every marked door tile is an actual opening in the wall.
        for (int x = 0; x < GridSize.X; x++)
        for (int y = 0; y < GridSize.Y; y++) if (_doors[x, y]) _walkable[x, y] = true;
    }

    private void TrimOneTileSpurs()
    {
        var tips = new List<Vector2I>();
        // A one-cell tip cannot join two walkable paths. Two passes also catch
        // short hooks beside a room corner after overlapping carving passes.
        for (int pass = 0; pass < 2; pass++)
        {
            tips.Clear();
            for (int y = 1; y < GridSize.Y - 1; y++)
            for (int x = 1; x < GridSize.X - 1; x++)
            {
                if (!_walkable[x, y] || _doors[x, y] || _jailFloor[x, y]) continue;
                if (_jailFloor[x - 1, y] || _jailFloor[x + 1, y]
                    || _jailFloor[x, y - 1] || _jailFloor[x, y + 1]) continue;
                int neighbors = (_walkable[x - 1, y] ? 1 : 0) + (_walkable[x + 1, y] ? 1 : 0)
                    + (_walkable[x, y - 1] ? 1 : 0) + (_walkable[x, y + 1] ? 1 : 0);
                var cell = new Vector2I(x, y);
                if (neighbors == 1 && !_roomCenters.Contains(cell)) tips.Add(cell);
            }
            if (tips.Count == 0) break;
            foreach (var cell in tips) _walkable[cell.X, cell.Y] = false;
        }
    }

    private void CarveAxisSegment(int x1, int y1, int x2, int y2, int halfWidth)
    {
        int dx = Math.Sign(x2 - x1), dy = Math.Sign(y2 - y1);
        int x = x1, y = y1;
        while (true)
        {
            for (int oy = -halfWidth; oy <= halfWidth; oy++)
            for (int ox = -halfWidth; ox <= halfWidth; ox++)
            {
                int tx = x + ox, ty = y + oy;
                if (!InBounds(new Vector2I(tx, ty))) continue;
                bool boundaryDoor = IsRoomBoundaryCell(tx, ty);
                _walkable[tx, ty] = true;
                if (boundaryDoor) _doors[tx, ty] = true;
            }
            if (x == x2 && y == y2) break;
            if (x != x2) x += dx;
            else if (y != y2) y += dy;
        }
    }

    private bool IsRoomBoundaryCell(int x, int y)
    {
        int roomId = _roomAt[x, y];
        if (roomId < 0) return false;
        var r = _roomRects[roomId];
        return x == r.Position.X || x == r.End.X - 1 || y == r.Position.Y || y == r.End.Y - 1;
    }

    private void DressRooms(Random rng)
    {
        // Large halls receive a few broad carved floor panels/stone dais tiles. Their placement is
        // visual metadata only and does not change collision or walkability.
        foreach (var room in _roomRects)
        {
            int panelCount = room.Size.X * room.Size.Y > 520 ? rng.Next(2, 5) : rng.Next(0, 2);
            for (int i = 0; i < panelCount; i++)
            {
                int x = rng.Next(room.Position.X + 2, room.End.X - 2);
                int y = rng.Next(room.Position.Y + 2, room.End.Y - 2);
                if (Math.Abs(x - (room.Position.X + room.Size.X / 2)) < 3 && Math.Abs(y - (room.Position.Y + room.Size.Y / 2)) < 3) continue;
                _floorPanels.Add(new Vector2I(x, y));
            }
        }
    }

    private readonly List<Vector2I> _floorPanels = new();
    public System.Collections.Generic.IReadOnlyList<Vector2I> FurnishingSites => _floorPanels;

    private int EnumerableIndexForLeftmostRoom(Random rng)
    {
        int startRow = rng.Next(GridRows);
        return startRow * GridColumns;
    }

    private int EnumerableIndexForRightmostRoom(Random rng, int startRoom)
    {
        int startRow = startRoom / GridColumns;
        var rows = new List<int> { 0, 1, 2, 3 };
        rows.Sort((a, b) => Math.Abs(b - startRow).CompareTo(Math.Abs(a - startRow)));
        int maxDistance = Math.Abs(rows[0] - startRow);
        var farRows = rows.FindAll(row => Math.Abs(row - startRow) >= Math.Max(1, maxDistance - 1));
        int exitRow = farRows[rng.Next(farRows.Count)];
        return exitRow * GridColumns + (GridColumns - 1);
    }

    private int? ResolveGuardianRoom(int startRoom)
    {
        if (InitialGenerationScheme >= 3)
        {
            var distance = new int[_roomRects.Count]; Array.Fill(distance, -1);
            var queue = new Queue<int>(); distance[startRoom] = 0; queue.Enqueue(startRoom);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                foreach (var edge in _roomConnections)
                {
                    int next = edge.RoomA == current ? edge.RoomB : edge.RoomB == current ? edge.RoomA : -1;
                    if (next < 0 || distance[next] >= 0) continue;
                    distance[next] = distance[current] + 1; queue.Enqueue(next);
                }
            }
            int guardian = -1;
            for (int i = 0; i < distance.Length; i++)
                if (i != _exitRoom && i != startRoom && (guardian < 0 || distance[i] > distance[guardian])) guardian = i;
            return guardian >= 0 ? guardian : _exitRoom;
        }
        int row = startRoom / GridColumns;
        int guardianId = row * GridColumns + 1;
        return guardianId >= 0 && guardianId < _roomRects.Count ? guardianId : null;
    }

    private void BuildCollisionRuns()
    {
        if (_floor == 0 && UseOverworldSurface)
        {
            _collisionRoot?.QueueFree();
            _collisionRoot = null;
            return;
        }
        _collisionRoot = new StaticBody2D { Name = $"MergedWallCollision{_generation}" };
        AddChild(_collisionRoot);
        for (int y = 0; y < GridSize.Y; y++)
        {
            int x = 0;
            while (x < GridSize.X)
            {
                if (_walkable[x, y]) { x++; continue; }
                int start = x;
                while (x < GridSize.X && !_walkable[x, y]) x++;
                int width = x - start;
                var shape = new CollisionShape2D
                {
                    Shape = new RectangleShape2D { Size = new Vector2(width * TileSize, TileSize) },
                    Position = new Vector2((start + width / 2f) * TileSize, (y + 0.5f) * TileSize)
                };
                _collisionRoot.AddChild(shape);
            }
        }
    }

    public override void _Draw()
    {
        if (_floor == 0) return; // SunlitCamp owns the meadow TileMapLayer.
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _tileAtlas ??= GD.Load<Texture2D>("res://Assets/Art/DungeonTiles/Abyssal_Dungeon_Atlas_48.png");
        if (InitialGenerationScheme >= ExpandedGenerationScheme) return;
        DrawTerrainRegion(this, new Rect2I(0, 0, GridSize.X, GridSize.Y));
    }

    private const int TerrainBatchTiles = 24;

    private void BuildTerrainBatches()
    {
        _tileAtlas ??= GD.Load<Texture2D>("res://Assets/Art/DungeonTiles/Abyssal_Dungeon_Atlas_48.png");
        _terrainBatchRoot = new Node2D { Name = $"TerrainBatches{_generation}", TextureFilter = TextureFilterEnum.Nearest };
        AddChild(_terrainBatchRoot);
        for (int y = 0; y < GridSize.Y; y += TerrainBatchTiles)
        for (int x = 0; x < GridSize.X; x += TerrainBatchTiles)
        {
            var region = new Rect2I(x, y, Math.Min(TerrainBatchTiles, GridSize.X - x),
                Math.Min(TerrainBatchTiles, GridSize.Y - y));
            var batch = new DungeonTerrainBatch(this, region)
            {
                Name = $"Terrain_{x}_{y}",
                Position = new Vector2(x * TileSize, y * TileSize),
                TextureFilter = TextureFilterEnum.Nearest,
            };
            _terrainBatchRoot.AddChild(batch);
        }
    }

    private void DrawTerrainRegion(CanvasItem canvas, Rect2I region)
    {
        canvas.DrawRect(new Rect2(Vector2.Zero, (Vector2)region.Size * TileSize), new Color("#090d15"));
        for (int y = region.Position.Y; y < region.End.Y; y++)
        for (int x = region.Position.X; x < region.End.X; x++)
        {
            var rect = new Rect2((x - region.Position.X) * TileSize, (y - region.Position.Y) * TileSize, TileSize, TileSize);
            var cell = new Vector2I(x, y);
            if (IsPavedCell(cell))
            {
                DrawFloorTile(canvas, x, y, rect);
                if (!HasCatacombArt) canvas.DrawRect(rect, new Color(_theme.Floor, 0.18f));
            }
            else if (_joinedWalls is { } walls)
            {
                int mask = GetWallJoinMask(cell);
                if (mask == 0) continue;
                var index = new Vector2(mask % WallAtlasColumns, mask / WallAtlasColumns);
                canvas.DrawTextureRectRegion(walls, rect, new Rect2(index * TileSize, rect.Size), _wallTint);
            }
        }
        DrawRoomProps(canvas, region);
    }

    private void DrawFloorTile(CanvasItem canvas, int x, int y, Rect2 rect)
    {
        if (_paving is null) { DrawAtlasTile(canvas, rect, 0, 0); return; }
        // Adjacent 48px cells share the same larger paving motif.
        Vector2I variant;
        if (HasCatacombArt)
        {
            // Sample whole flagstones without repeating the same strip of four.
            int hash = VisualHash(x, y, 149);
            int index = (hash ^ (hash >> 12)) & 15;
            variant = new Vector2I(index % 4, index / 4);
        }
        else variant = new Vector2I(x % 6, y % 6);
        canvas.DrawTextureRectRegion(_paving, rect, new Rect2((Vector2)variant * TileSize, new Vector2(TileSize, TileSize)));
        if (_doors[x, y] && _roomAt[x, y] >= 0)
            canvas.DrawRect(rect, new Color(_theme.Accent, .10f));
    }

    // Use the visual floor mask, so the stone surround meets the paving even around
    // sealed cells that are still solid to actors. No sprite extends out of its tile.
    private bool IsPavedCell(Vector2I cell) =>
        InBounds(cell) && (_walkable[cell.X, cell.Y] || _jailFloor[cell.X, cell.Y]);

    public int GetWallJoinMask(Vector2I cell)
    {
        if (!InBounds(cell) || IsPavedCell(cell)) return 0;
        int mask = 0;
        for (int i = 0; i < WallNeighbors.Length; i++)
            if (IsPavedCell(cell + WallNeighbors[i])) mask |= 1 << i;
        return mask;
    }

    private void DrawAtlasTile(CanvasItem canvas, Rect2 rect, int atlasX, int atlasY)
    {
        if (_tileAtlas is null) return;
        // Manifest indices are row,column, while pixel regions are x,y.
        var source = new Rect2(atlasY * TileSize, atlasX * TileSize, TileSize, TileSize);
        canvas.DrawTextureRectRegion(_tileAtlas, rect, source);
    }

    private void DrawRoomProps(CanvasItem canvas, Rect2I region)
    {
        if (_floor == 5)
        {
            Vector2I center = WorldToCell(_guardian);
            foreach (var d in new[] { Vector2I.Zero, Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
            {
                var cell = center + d;
                if (!IsWalkable(cell) || cell.X < region.Position.X || cell.Y < region.Position.Y
                    || cell.X >= region.End.X || cell.Y >= region.End.Y) continue;
                var rect = new Rect2((cell.X - region.Position.X) * TileSize,
                    (cell.Y - region.Position.Y) * TileSize, TileSize, TileSize);
                DrawAtlasTile(canvas, rect, 0, 2);
            }
        }
    }

    private void DrawMarkerTile(Vector2 p, int atlasX, int atlasY)
    {
        Vector2I cell = WorldToCell(p);
        DrawAtlasTile(this, new Rect2(cell.X * TileSize, cell.Y * TileSize, TileSize, TileSize), atlasX, atlasY);
    }

    /// <summary>Reveal a small radius around the continuously moving player; returns true when the map changed.</summary>
    public bool RevealAtWorldPosition(Vector2 worldPosition, int radiusTiles = 5)
    {
        Vector2I center = WorldToCell(worldPosition);
        bool changed = false;
        int radius = Math.Max(1, radiusTiles);
        for (int y = Math.Max(0, center.Y - radius); y <= Math.Min(GridSize.Y - 1, center.Y + radius); y++)
        for (int x = Math.Max(0, center.X - radius); x <= Math.Min(GridSize.X - 1, center.X + radius); x++)
        {
            int dx = x - center.X, dy = y - center.Y;
            if (dx * dx + dy * dy > radius * radius) continue;
            if (_explored[x, y]) continue;
            _explored[x, y] = true;
            changed = true;
        }
        return changed;
    }

    public void ClearExploration()
    {
        _explored = new bool[GridSize.X, GridSize.Y];
    }

    public Godot.Collections.Array<Vector2I> GetExploredCells()
    {
        var result = new Godot.Collections.Array<Vector2I>();
        for (int x = 0; x < GridSize.X; x++)
        for (int y = 0; y < GridSize.Y; y++) if (_explored[x, y]) result.Add(new Vector2I(x, y));
        return result;
    }

    public void SetExploredCells(Godot.Collections.Array<Vector2I> cells)
    {
        _explored = new bool[GridSize.X, GridSize.Y];
        foreach (Vector2I cell in cells) if (InBounds(cell)) _explored[cell.X, cell.Y] = true;
    }

    public static Vector2I WorldToCell(Vector2 position) => new(Mathf.FloorToInt(position.X / TileSize), Mathf.FloorToInt(position.Y / TileSize));

    private void Shuffle<T>(List<T> values, Random rng)
    {
        for (int i = values.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (values[i], values[j]) = (values[j], values[i]);
        }
    }

    private static int Find(int[] parent, int item)
    {
        if (parent[item] != item) parent[item] = Find(parent, parent[item]);
        return parent[item];
    }

    private static bool Union(int[] parent, byte[] rank, int a, int b)
    {
        int ra = Find(parent, a), rb = Find(parent, b);
        if (ra == rb) return false;
        if (rank[ra] < rank[rb]) parent[ra] = rb;
        else if (rank[ra] > rank[rb]) parent[rb] = ra;
        else { parent[rb] = ra; rank[ra]++; }
        return true;
    }

    private partial class DungeonTerrainBatch : Node2D
    {
        private readonly DungeonWorld _owner;
        private readonly Rect2I _region;

        public DungeonTerrainBatch(DungeonWorld owner, Rect2I region)
        {
            _owner = owner;
            _region = region;
        }

        public override void _Draw() => _owner.DrawTerrainRegion(this, _region);
    }

    private bool InBounds(Vector2I cell) => cell.X >= 0 && cell.X < GridSize.X && cell.Y >= 0 && cell.Y < GridSize.Y;
    internal static Vector2 CellCenter(Vector2I cell) => new((cell.X + 0.5f) * TileSize, (cell.Y + 0.5f) * TileSize);
    private int VisualHash(int x, int y, int salt) => unchecked((x * 73856093 ^ y * 19349663 ^ _seed * 83492791 ^ (_floor + salt) * 1103515245) & 0x7fffffff);

    private readonly record struct RoomConnection(int RoomA, int RoomB, Vector2I Direction);
}
