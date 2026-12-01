extends SceneTree

const DIRECTIONS := [Vector2i.UP, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.LEFT]

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var signatures := {}
	for seed in range(80):
		var map := DungeonWorld.new()
		map.InitialGenerationScheme = 3
		map.Generate(4301 + seed * 7919, 1)
		if map.RoomCount < 8 or map.RoomCount >= 16:
			_fail("Growth should produce a variable set of authored rooms; got %d" % map.RoomCount)
			return
		var signature := ""
		var graph := {}
		for room in range(map.RoomCount):
			var bounds: Rect2i = map.GetRoomBounds(room)
			if bounds.position.x < 0 or bounds.position.y < 0 or bounds.end.x > 152 or bounds.end.y > 112:
				_fail("Room is out of map bounds: %s" % str(bounds))
				return
			signature += "%d,%d,%d,%d;" % [bounds.position.x, bounds.position.y, bounds.size.x, bounds.size.y]
			graph[room] = []
		for edge in range(map.ConnectionCount):
			var pair: Vector2i = map.GetRoomConnectionRooms(edge)
			graph[pair.x].append(pair.y)
			graph[pair.y].append(pair.x)
		var visited := {map.GetSpawnRoomId(): true}
		var queue: Array[int] = [map.GetSpawnRoomId()]
		while not queue.is_empty():
			var room: int = queue.pop_front()
			for next: int in graph[room]:
				if not visited.has(next):
					visited[next] = true
					queue.append(next)
		if visited.size() != map.RoomCount or not visited.has(map.GetExitRoomId()):
			_fail("Grown room graph is disconnected")
			return
		var spawn := DungeonWorld.WorldToCell(map.GetSpawnPosition())
		var exit := DungeonWorld.WorldToCell(map.GetExitPosition())
		if not map.IsWalkable(spawn) or not map.IsWalkable(exit) or not _connected(map, spawn, exit):
			_fail("Grown floor has no walkable spawn to exit route")
			return
		var connected := _walkable_cells(map, spawn)
		if connected != _walkable_count(map):
			_fail("Grown floor contains a disconnected walkable pocket (%d of %d tiles reachable)" % [connected, _walkable_count(map)])
			return
		var valid_position := map.GetRoomCenter(map.GetSpawnRoomId())
		if map.Rehome(valid_position, 0) != valid_position:
			_fail("Rehome changed a valid in-floor position")
			return
		var rehomed := map.Rehome(Vector2(-300, -300), 2)
		if not map.IsWalkable(DungeonWorld.WorldToCell(rehomed)):
			_fail("Rehome selected a blocked tile in an irregular room")
			return
		signatures[signature] = true
		map.free()
	if signatures.size() < 70:
		_fail("Adjacent room growth did not vary enough across seeds (%d signatures)" % signatures.size())
		return
	print("PASS: 80 adjacent-growth floors have varied bounded rooms and connected spawn/exit paths")
	quit(0)

func _connected(map: DungeonWorld, start: Vector2i, finish: Vector2i) -> bool:
	var seen := {start: true}
	var queue: Array[Vector2i] = [start]
	while not queue.is_empty():
		var here: Vector2i = queue.pop_front()
		if here == finish: return true
		for direction in DIRECTIONS:
			var next: Vector2i = here + direction
			if map.IsWalkable(next) and not seen.has(next):
				seen[next] = true
				queue.append(next)
	return false

func _walkable_count(map: DungeonWorld) -> int:
	var count := 0
	for y in range(112):
		for x in range(152):
			if map.IsWalkable(Vector2i(x, y)): count += 1
	return count

func _walkable_cells(map: DungeonWorld, start: Vector2i) -> int:
	var seen := {start: true}
	var queue: Array[Vector2i] = [start]
	while not queue.is_empty():
		var here: Vector2i = queue.pop_front()
		for direction in DIRECTIONS:
			var next: Vector2i = here + direction
			if map.IsWalkable(next) and not seen.has(next):
				seen[next] = true
				queue.append(next)
	return seen.size()

func _fail(message: String) -> void:
	push_error(message)
	quit(1)
