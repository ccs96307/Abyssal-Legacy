extends SceneTree

const SIGHT_DISTANCE := 624.0
const TILE_SIZE := 48

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _clear_sight_lane(map: DungeonWorld) -> PackedVector2Array:
	var space := map.get_world_2d().direct_space_state
	var span_tiles := int(SIGHT_DISTANCE / TILE_SIZE)
	for room in range(map.GetRoomCount()):
		var interior: Rect2i = map.GetRoomBounds(room).grow(-2)
		for y in range(interior.position.y, interior.end.y):
			for x in range(interior.position.x, interior.end.x - span_tiles):
				var origin := Vector2i(x, y)
				var end := origin + Vector2i(span_tiles, 0)
				if not map.IsWalkable(origin) or not map.IsWalkable(end):
					continue
				var from := DungeonWorld.CellCenter(origin)
				var to := DungeonWorld.CellCenter(end)
				if space.intersect_ray(PhysicsRayQueryParameters2D.create(from, to, 1)).is_empty():
					return PackedVector2Array([from, to])
	return PackedVector2Array()

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(ProjectSettings.globalize_path("user://dungeon-pressure-%d/world.json" % OS.get_process_id()))
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Dungeon pressure")
	await process_frame
	main.get_node("World/Player").global_position = main.get_node("World/Marker_stair_0").global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	if main.CurrentFloor != 1:
		_fail("The campaign stair did not open Floor 1")
		return

	var world := main.get_node("World")
	var map := world.get_node("DungeonWorld") as DungeonWorld
	var hero := world.get_node("Player") as Node2D
	var hunter: CharacterBody2D
	for child in world.get_children():
		if child is not CharacterBody2D or not child.has_node("CreatureAnimator"):
			continue
		child.set_physics_process(false)
		var animator := child.get_node("CreatureAnimator")
		if hunter == null and animator.AssetId == "giant_rat":
			hunter = child
	var lane := _clear_sight_lane(map)
	if hunter == null or lane.size() != 2:
		_fail("The generated floor had no giant rat or clear long sightline")
		return

	hunter.global_position = lane[0]
	var farthest := map.GetDescentPosition()
	for room in range(map.GetRoomCount()):
		var candidate := map.GetRoomCenter(room)
		if candidate.distance_squared_to(lane[0]) > farthest.distance_squared_to(lane[0]):
			farthest = candidate
	hero.global_position = farthest
	hunter.set_physics_process(true)
	for _tick in 4: await physics_frame
	if hunter.get("IsAlerted"):
		_fail("The giant rat detected a player far beyond its sight radius")
		return

	hero.global_position = lane[1]
	var start := hunter.global_position
	for _tick in 30: await physics_frame
	var advanced := hunter.global_position.x - start.x
	if not hunter.get("IsAlerted") or advanced < float(hunter.get("MoveSpeed")) * .65:
		_fail("The rat did not acquire and rush an unobstructed target 624px away (advanced %.1fpx)" % advanced)
		return
	print("PASS: Floor 1 giant rat acquired the hero at %.0fpx and closed %.1fpx in half a second" % [SIGHT_DISTANCE, advanced])
	main.queue_free()
	await process_frame
	quit(0)
