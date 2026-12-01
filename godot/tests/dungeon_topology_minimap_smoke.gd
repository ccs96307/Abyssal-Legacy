extends SceneTree

const DIRECTIONS := [Vector2i.UP, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.LEFT]
const MAP_WIDTH := 152
const MAP_HEIGHT := 112

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var size_signatures := {}
	var saw_horizontal := false
	var saw_vertical := false
	var checked := 0
	for seed in range(60):
		var world := DungeonWorld.new()
		world.Generate(17011 + seed * 7919, 1 + seed % 5)
		if world.GetRoomCount() != 16:
			_fail("Expected 16 rooms; got %d" % world.GetRoomCount())
			return
		var signature := ""
		for room_id in range(world.GetRoomCount()):
			var rect: Rect2i = world.GetRoomBounds(room_id)
			if rect.position.x < 0 or rect.position.y < 0 or rect.end.x > MAP_WIDTH or rect.end.y > MAP_HEIGHT:
				_fail("Room %d exceeds map bounds: %s" % [room_id, str(rect)])
				return
			if rect.size.x < 20 or rect.size.x > 32 or rect.size.y < 14 or rect.size.y > 22:
				_fail("Room %d has unexpected dimensions %s" % [room_id, str(rect.size)])
				return
			signature += "%dx%d;" % [rect.size.x, rect.size.y]
		if not size_signatures.has(signature): size_signatures[signature] = true
		if world.GetRoomConnectionCount() < 15 or world.GetRoomConnectionCount() > 23:
			_fail("Room graph edge count is not a spanning tree plus a few loops: %d" % world.GetRoomConnectionCount())
			return
		var graph := {}
		for room_id in range(world.GetRoomCount()): graph[room_id] = []
		for edge_id in range(world.GetRoomConnectionCount()):
			var rooms: Vector2i = world.GetRoomConnectionRooms(edge_id)
			var direction: Vector2i = world.GetRoomConnectionDirection(edge_id)
			if abs(direction.x) + abs(direction.y) != 1:
				_fail("Connection %d is not a cardinal edge" % edge_id)
				return
			if rooms.x < 0 or rooms.x >= 16 or rooms.y < 0 or rooms.y >= 16:
				_fail("Connection refers to invalid room IDs %s" % str(rooms))
				return
			graph[rooms.x].append(rooms.y)
			graph[rooms.y].append(rooms.x)
			saw_horizontal = saw_horizontal or direction.x != 0
			saw_vertical = saw_vertical or direction.y != 0
		var seen := {world.GetSpawnRoomId(): true}
		var queue: Array[int] = [world.GetSpawnRoomId()]
		var cursor := 0
		while cursor < queue.size():
			var at: int = queue[cursor]
			cursor += 1
			for next: int in graph[at]:
				if not seen.has(next): seen[next] = true; queue.append(next)
		if seen.size() != 16 or not seen.has(world.GetExitRoomId()):
			_fail("Room topology does not connect all rooms to the exit")
			return
		var spawn := DungeonWorld.WorldToCell(world.GetSpawnPosition())
		var exit := DungeonWorld.WorldToCell(world.GetExitPosition())
		if not world.IsWalkable(spawn) or not world.IsWalkable(exit) or not _cell_connected(world, spawn, exit):
			_fail("Walkable tiles do not connect spawn to exit")
			return
		if 1 + seed % 5 == 5:
			var guardian := DungeonWorld.WorldToCell(world.GetGuardianPosition())
			if not world.IsWalkable(guardian):
				_fail("Guardian anchor must fall in the connected walkable east chamber")
				return
		if world.GetExploredCells().size() != 0:
			_fail("A new floor should begin hidden")
			return
		if not world.RevealAtWorldPosition(world.GetSpawnPosition(), 5):
			_fail("Initial minimap reveal did not mark cells")
			return
		var revealed: Array = world.GetExploredCells()
		if revealed.size() < 40 or not world.IsExplored(spawn):
			_fail("Minimap radius did not expose enough cells around the player")
			return
		world.ClearExploration()
		world.SetExploredCells([spawn, exit])
		if world.GetExploredCells().size() != 2 or not world.IsExplored(exit):
			_fail("Minimap exploration snapshot round-trip failed")
		checked += 1
		world.free()
	if size_signatures.size() < 20:
		_fail("Room layouts did not vary enough across seeds (%d signatures)" % size_signatures.size())
		return
	if not saw_horizontal or not saw_vertical:
		_fail("Room graph did not exercise both horizontal and vertical edges")
		return
	var map_world := DungeonWorld.new()
	map_world.InitialSeed = 8817
	map_world.InitialFloor = 2
	root.add_child(map_world)
	await process_frame
	var map_player := Node2D.new()
	map_player.position = map_world.GetRoomCenter(map_world.GetSpawnRoomId())
	root.add_child(map_player)
	var minimap := FogMinimap.new()
	minimap.size = minimap.custom_minimum_size
	root.add_child(minimap)
	minimap.Configure(map_world, map_player)
	await process_frame
	var initial_reveal := map_world.GetExploredCells().size()
	if initial_reveal < 40 or minimap.Dungeon != map_world or minimap.Player != map_player:
		_fail("FogMinimap did not bind to the map/player and reveal their starting area")
		return
	map_player.position = map_world.GetRoomCenter(map_world.GetExitRoomId())
	await process_frame
	if map_world.GetExploredCells().size() <= initial_reveal:
		_fail("FogMinimap did not reveal newly walked rooms")
		return
	print("PASS: %d seeded dungeons vary room sizes, connect a 4-way graph and floor, expose Guardian cells, and track minimap fog" % checked)
	quit(0)

func _cell_connected(world: DungeonWorld, start: Vector2i, finish: Vector2i) -> bool:
	var seen := {start: true}
	var queue: Array[Vector2i] = [start]
	var cursor := 0
	while cursor < queue.size():
		var at := queue[cursor]
		cursor += 1
		if at == finish: return true
		for direction in DIRECTIONS:
			var next: Vector2i = at + direction
			if world.IsWalkable(next) and not seen.has(next): seen[next] = true; queue.append(next)
	return false

func _fail(message: String) -> void:
	push_error(message)
	quit(1)
