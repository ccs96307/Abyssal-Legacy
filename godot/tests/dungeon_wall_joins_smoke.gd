extends SceneTree

const CARDINALS := [Vector2i.UP, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.LEFT]
const CARDINAL_BITS := [1, 2, 4, 8]
const DIAGONALS := [Vector2i(1, -1), Vector2i(1, 1), Vector2i(-1, 1), Vector2i(-1, -1)]
const DIAGONAL_BITS := [16, 32, 64, 128]
const ATLAS_PATH := "res://Assets/Art/DungeonTiles/JoinedWalls.png"
const TILE_SIZE := 48
const MAP_WIDTH := 152
const MAP_HEIGHT := 112

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var saw_wall := false
	var saw_cardinal := false
	var saw_diagonal := false
	var saw_corner_region := false
	var checked := 0
	var encountered_masks := {}
	for seed in range(12):
		var world := DungeonWorld.new()
		world.InitialGenerationScheme = 3
		world.Generate(27103 + seed * 7919, 1 + seed % 5)
		var map_walls := 0
		var map_cardinals := 0
		var map_diagonals := 0
		for y in range(1, MAP_HEIGHT - 1):
			for x in range(1, MAP_WIDTH - 1):
				var cell := Vector2i(x, y)
				var mask: int = world.GetWallJoinMask(cell)
				if mask < 0 or mask > 255:
					_fail("Wall join mask is outside 8-bit range: %d at %s" % [mask, str(cell)])
					return
				var visual_floor := world.IsWalkable(cell) or _is_jail_gate(world, cell)
				if visual_floor:
					if mask != 0:
						_fail("Visual floor or gate has wall mask %d at %s" % [mask, str(cell)])
						return
					continue
				map_walls += 1
				var cardinal_count := 0
				var diagonal_count := 0
				for i in range(4):
					if world.IsWalkable(cell + CARDINALS[i]):
						if (mask & CARDINAL_BITS[i]) == 0:
							_fail("Mask %d omitted walkable cardinal neighbor %s from %s" % [mask, str(CARDINALS[i]), str(cell)])
							return
						cardinal_count += 1
						map_cardinals += 1
					if world.IsWalkable(cell + DIAGONALS[i]):
						if (mask & DIAGONAL_BITS[i]) == 0:
							_fail("Mask %d omitted walkable diagonal neighbor %s from %s" % [mask, str(DIAGONALS[i]), str(cell)])
							return
						diagonal_count += 1
						map_diagonals += 1
				if cardinal_count > 0 and diagonal_count > 0:
					saw_corner_region = true
				if mask != 0: saw_wall = true
				if mask != 0: encountered_masks[mask] = true
		if map_walls == 0 or map_cardinals == 0 or map_diagonals == 0:
			_fail("Seed %d did not exercise wall joins: walls=%d cardinal=%d diagonal=%d" % [seed, map_walls, map_cardinals, map_diagonals])
			return
		saw_cardinal = saw_cardinal or map_cardinals > 0
		saw_diagonal = saw_diagonal or map_diagonals > 0
		checked += 1
		world.free()
	if not saw_wall or not saw_cardinal or not saw_diagonal or not saw_corner_region:
		_fail("Seeded dungeons did not cover all wall join regions")
		return
	var live_world := DungeonWorld.new()
	live_world.InitialGenerationScheme = 3
	live_world.InitialSeed = 27103
	live_world.InitialFloor = 1
	root.add_child(live_world)
	await process_frame
	var collision_shapes_before := _collision_shape_count(live_world)
	for y in range(MAP_HEIGHT):
		for x in range(MAP_WIDTH):
			live_world.GetWallJoinMask(Vector2i(x, y))
	if collision_shapes_before == 0 or _collision_shape_count(live_world) != collision_shapes_before:
		_fail("Reading wall join masks changed or removed generated wall collision shapes")
		return
	if not _check_atlas_tiles(encountered_masks):
		return
	print("PASS: %d grown dungeon seeds produce 8-bit cardinal/diagonal wall masks and a populated 16x16 joined-wall atlas" % checked)
	quit(0)

func _is_jail_gate(world: DungeonWorld, cell: Vector2i) -> bool:
	for index in range(world.GetJailGateCount()):
		if world.GetJailGate(index) == cell:
			return true
	return false

func _collision_shape_count(world: DungeonWorld) -> int:
	var count := 0
	for child in world.get_children():
		if child is StaticBody2D:
			for body_child in child.get_children():
				if body_child is CollisionShape2D:
					count += 1
	return count

func _check_atlas_tiles(encountered_masks: Dictionary) -> bool:
	var texture := load(ATLAS_PATH) as Texture2D
	if texture == null:
		_fail("Could not load joined-wall runtime atlas %s" % ATLAS_PATH)
		return false
	var image := texture.get_image()
	if image.get_width() != TILE_SIZE * 16 or image.get_height() != TILE_SIZE * 16:
		_fail("Joined-wall atlas must be 16 by 16 tiles of 48 px; got %dx%d" % [image.get_width(), image.get_height()])
		return false
	for mask: int in encountered_masks:
		var tile_x := mask % 16
		var tile_y := floori(float(mask) / 16.0)
		var nontransparent := 0
		for y in range(tile_y * TILE_SIZE, (tile_y + 1) * TILE_SIZE):
			for x in range(tile_x * TILE_SIZE, (tile_x + 1) * TILE_SIZE):
				if image.get_pixel(x, y).a > 0.0:
					nontransparent += 1
		if nontransparent == 0:
			_fail("Encountered wall join mask %d maps to an empty atlas region" % mask)
			return false
	return true

func _fail(message: String) -> void:
	push_error(message)
	quit(1)
