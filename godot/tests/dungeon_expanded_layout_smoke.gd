extends SceneTree

const DIRECTIONS := [Vector2i.UP, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.LEFT]
const LEGACY_WIDTH := 152
const LEGACY_HEIGHT := 112

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var signatures := {}
	var removed_tiles := 0
	for sample in range(40):
		var seed := 76001 + sample * 7919
		var floor_index := 1 + sample % 5
		var world := DungeonWorld.new()
		world.InitialGenerationScheme = 6
		world.Generate(seed, floor_index)
		if world.GetRoomCount() < 20 or world.GetRoomCount() > 24:
			_fail("Scheme 6 should generate 20–24 rooms; got %d for seed %d" % [world.GetRoomCount(), seed])
			return
		var signature := _layout_signature(world)
		signatures[signature] = true
		if not _check_topology_and_tiles(world): return

		var old_layout := DungeonWorld.new()
		old_layout.InitialGenerationScheme = 5
		old_layout.Generate(seed, floor_index)
		if signature != _layout_signature(old_layout):
			_fail("Scheme 6 altered the existing room graph for seed %d" % seed)
			return
		var grid: Vector2i = world.GetGridSize()
		for y in range(grid.y):
			for x in range(grid.x):
				var cell := Vector2i(x, y)
				if old_layout.IsWalkable(cell) and not world.IsWalkable(cell):
					removed_tiles += 1
		old_layout.free()

		# A repeated seed/floor must reproduce both its room graph and room geometry.
		var repeat := DungeonWorld.new()
		repeat.InitialGenerationScheme = 6
		repeat.Generate(seed, floor_index)
		if signature != _layout_signature(repeat):
			_fail("Scheme 6 layout changed for repeated seed %d on floor %d" % [seed, floor_index])
			return
		repeat.free()
		world.free()
	if signatures.size() < 38:
		_fail("Different seeds did not produce enough distinct layouts (%d of 40)" % signatures.size())
		return

	if removed_tiles == 0:
		_fail("Scheme 6 retained every former blind bay and protruding tile")
		return

	# Schemes 1–4 retain their former footprint. Check fixed and grown legacy versions on
	# the same larger backing map, and verify their seeded geometry remains deterministic.
	for scheme in range(1, 5):
		var legacy := DungeonWorld.new()
		legacy.InitialGenerationScheme = scheme
		legacy.Generate(91173, 5)
		if legacy.GetGridSize() != Vector2i(LEGACY_WIDTH, LEGACY_HEIGHT):
			_fail("Legacy scheme %d changed its map dimensions to %s" % [scheme, str(legacy.GetGridSize())])
			return
		var legacy_signature := _layout_signature(legacy)
		for room_id in range(legacy.GetRoomCount()):
			var bounds: Rect2i = legacy.GetRoomBounds(room_id)
			if bounds.position.x < 0 or bounds.position.y < 0 \
			or bounds.end.x > LEGACY_WIDTH or bounds.end.y > LEGACY_HEIGHT:
				_fail("Legacy scheme %d room %d escaped the original 152×112 area: %s" % [scheme, room_id, str(bounds)])
				return
		var legacy_repeat := DungeonWorld.new()
		legacy_repeat.InitialGenerationScheme = scheme
		legacy_repeat.Generate(91173, 5)
		if legacy_signature != _layout_signature(legacy_repeat):
			_fail("Legacy scheme %d geometry changed for a repeated seed" % scheme)
			return
		legacy_repeat.free()
		legacy.free()

	var camp := DungeonWorld.new()
	camp.InitialGenerationScheme = 6
	camp.Generate(91173, 0)
	if camp.GetGridSize() != Vector2i(LEGACY_WIDTH, LEGACY_HEIGHT):
		_fail("Floor 0 changed its grid dimensions")
		return
	camp.free()

	print("PASS: 40 seeded scheme-6 floors (including Floor 5) have varied deterministic room graphs and complete tile paths; camp and schemes 1–4 stay within the original footprint")
	quit(0)

func _check_topology_and_tiles(world: DungeonWorld) -> bool:
	var room_count := world.GetRoomCount()
	var grid_size: Vector2i = world.GetGridSize()
	var graph := {}
	for room_id in range(room_count): graph[room_id] = []
	for room_id in range(room_count):
		var bounds: Rect2i = world.GetRoomBounds(room_id)
		if bounds.position.x < 0 or bounds.position.y < 0 \
		or bounds.end.x > grid_size.x or bounds.end.y > grid_size.y:
			_fail("Expanded room %d exceeds the %d×%d map: %s" % [room_id, grid_size.x, grid_size.y, str(bounds)])
			return false
		for other_id in range(room_id):
			if bounds.intersects(world.GetRoomBounds(other_id)):
				_fail("Expanded rooms %d and %d overlap" % [room_id, other_id])
				return false

	var edge_count := world.GetRoomConnectionCount()
	var shortcuts := edge_count - room_count + 1
	if shortcuts < 3 or shortcuts > 5:
		_fail("Expected 3–5 independent graph shortcuts; got %d (V=%d, E=%d)" % [shortcuts, room_count, edge_count])
		return false
	for edge_id in range(edge_count):
		var pair: Vector2i = world.GetRoomConnectionRooms(edge_id)
		var direction: Vector2i = world.GetRoomConnectionDirection(edge_id)
		if pair.x < 0 or pair.x >= room_count or pair.y < 0 or pair.y >= room_count \
		or abs(direction.x) + abs(direction.y) != 1:
			_fail("Invalid room connection %d: %s / %s" % [edge_id, str(pair), str(direction)])
			return false
		graph[pair.x].append(pair.y)
		graph[pair.y].append(pair.x)

	var seen_rooms := {world.GetSpawnRoomId(): true}
	var room_queue: Array[int] = [world.GetSpawnRoomId()]
	var room_cursor := 0
	while room_cursor < room_queue.size():
		var current: int = room_queue[room_cursor]
		room_cursor += 1
		for next_room: int in graph[current]:
			if not seen_rooms.has(next_room):
				seen_rooms[next_room] = true
				room_queue.append(next_room)
	if seen_rooms.size() != room_count:
		_fail("Expanded room graph is disconnected")
		return false

	var spawn := DungeonWorld.WorldToCell(world.GetSpawnPosition())
	if not world.IsWalkable(spawn):
		_fail("Expanded layout spawn is not walkable")
		return false
	var seen_tiles := {spawn: true}
	var tile_queue: Array[Vector2i] = [spawn]
	var tile_cursor := 0
	while tile_cursor < tile_queue.size():
		var cell: Vector2i = tile_queue[tile_cursor]
		tile_cursor += 1
		for direction in DIRECTIONS:
			var next: Vector2i = cell + direction
			if world.IsWalkable(next) and not seen_tiles.has(next):
				seen_tiles[next] = true
				tile_queue.append(next)
	for room_id in range(room_count):
		var center := DungeonWorld.WorldToCell(world.GetRoomCenter(room_id))
		if not world.IsWalkable(center) or not seen_tiles.has(center):
			_fail("Room %d center is blocked or unreachable from the entrance" % room_id)
			return false
	for anchor_name in ["descent", "Guardian"]:
		var anchor := DungeonWorld.WorldToCell(world.GetExitPosition() if anchor_name == "descent" else world.GetGuardianPosition())
		if not world.IsWalkable(anchor) or not seen_tiles.has(anchor):
			_fail("Expanded floor %d %s is blocked or unreachable" % [world.FloorIndex, anchor_name])
			return false
	return true

func _layout_signature(world: DungeonWorld) -> String:
	var result := "%d/%d/" % [world.GetRoomCount(), world.GetRoomConnectionCount()]
	for room_id in range(world.GetRoomCount()):
		var rect: Rect2i = world.GetRoomBounds(room_id)
		result += "%d,%d,%d,%d;" % [rect.position.x, rect.position.y, rect.size.x, rect.size.y]
	for edge_id in range(world.GetRoomConnectionCount()):
		var pair: Vector2i = world.GetRoomConnectionRooms(edge_id)
		result += "%d-%d;" % [pair.x, pair.y]
	return result

func _fail(message: String) -> void:
	push_error(message)
	quit(1)
