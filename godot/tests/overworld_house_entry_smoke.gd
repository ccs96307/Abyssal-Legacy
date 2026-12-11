extends SceneTree

const REGION_PIXELS := Vector2(960, 640)
var capture_dir := OS.get_environment("ABYSSAL_VILLAGE_CAPTURE")

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func tick(frames: int = 2) -> void:
	for _i in frames: await process_frame

func capture(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))

func press_time_skip() -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_N
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func press_e() -> void:
	await process_frame
	if OS.has_environment("ABYSSAL_VILLAGE_REAL_E") and DisplayServer.get_name() == "X11":
		OS.execute("xdotool", ["key", "e"])
		await tick(5)
		return
	Input.action_press("interact")
	await tick(2)
	Input.action_release("interact")
	await tick(3)

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 19371
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-village-footprints-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await tick(8)
	if "--test-current-village" in OS.get_cmdline_user_args():
		main.StartNewWorld("House tester")
	else:
		main.StartRegionalSurfaceForTesting("House tester")
	await tick(8)
	var world := main.get_node("World")
	var state: Dictionary = JSON.parse_string(main.call("CaptureSnapshot")["overworld_state"])
	var town: Dictionary = state["towns"][0]
	if "--test-firford" in OS.get_cmdline_user_args():
		for candidate in state["towns"]:
			if candidate.get("id") == "town-firford":
				town = candidate
				break
		if not check(town.get("id") == "town-firford", "Firford was missing from the generated world"): return
	var town_cell := Vector2i(int(town["x"]), int(town["y"]))
	var camp: Vector2i = world.get_meta("surface_cell")
	var camp_chunk := world.get_node("OverworldRegion_%d_%d" % [camp.x, camp.y]) as Node2D
	var town_origin := camp_chunk.position + Vector2(town_cell - camp) * REGION_PIXELS
	var player := world.get_node("Player") as Node2D
	player.position = town_origin + Vector2(480, 320)
	await tick(8)
	var chunk := world.get_node_or_null("OverworldRegion_%d_%d" % [town_cell.x, town_cell.y])
	if not check(chunk != null and int(chunk.get("GeneratedHouseCount")) >= 2,
		"The generated village did not load at least two entry-ready buildings"): return
	var hall_index := -1
	var cottage_index := -1
	for index in int(chunk.get("GeneratedHouseCount")):
		if chunk.IsVillageHall(index): hall_index = index
		elif cottage_index == -1: cottage_index = index
	if not check(hall_index >= 0 and cottage_index >= 0 and chunk.HouseDoorBlocksPassage(hall_index),
		"This generated village is missing a walk-in hall with a closed gate"): return
	var hall_gate: Vector2 = chunk.HouseGateVisualSize(hall_index)
	if not check(hall_gate.x >= 96 and hall_gate.y >= 90 and hall_gate.y <= 100,
		"The hall gate is not at the revised adventurer scale: " + str(hall_gate)): return
	if not check(chunk.IsHouseRoofVisible(cottage_index) and chunk.IsHouseRoofVisible(hall_index),
		"Cottage roofs were missing or hidden before physical entry"): return
	if not check(chunk.HouseDoorBlocksPassage(cottage_index) and not chunk.IsHouseDoorOpen(cottage_index),
		"A generated house door did not begin closed and physically blocked"): return
	var sign_foot: Vector2 = chunk.VillageSignFootPosition()
	if not check(sign_foot.is_finite() and not chunk.IsWalkable(sign_foot),
		"The village sign was missing or its foot cell remained walkable"): return
	var resident: Node2D
	for candidate in world.find_children("SurfaceTownResident*", "Node2D", false, false):
		var actor := candidate as Node2D
		if Rect2(town_origin, REGION_PIXELS).has_point(actor.global_position):
			resident = actor
			break
	if not check(resident != null, "The generated settlement did not place its resident"): return
	if not check(resident.get_node_or_null("SolidFootprint") is StaticBody2D
		and resident.get_node_or_null("SolidFootprint/BodyShape") is CollisionShape2D,
		"The resident does not have a solid body footprint"): return
	var probe_player := player as CharacterBody2D
	var resident_blocked := false
	for direction in [Vector2.LEFT, Vector2.RIGHT, Vector2.UP, Vector2.DOWN]:
		var dry_start: Vector2 = resident.global_position + direction * 24
		if not chunk.IsWalkable(dry_start): continue
		var transform := probe_player.global_transform
		transform.origin = dry_start
		if probe_player.test_move(transform, -direction * 8): continue
		if probe_player.test_move(transform, -direction * 24):
			resident_blocked = true
			break
	if not check(resident_blocked, "A player body probe from a dry side passed through the resident"): return
	var lights := world.find_children("VillageLanternLight", "PointLight2D", true, false)
	var nearby_light: PointLight2D
	for fixture in lights:
		if Rect2(town_origin, REGION_PIXELS).has_point(fixture.global_position):
			nearby_light = fixture
			break
	if not check(nearby_light != null and not nearby_light.visible, "No local lantern or its daytime glow was still on"): return
	if not capture_dir.is_empty() and DisplayServer.get_name() != "headless":
		# Reveal a stretch of the road at walking speed before capturing the local map.
		Input.action_press("move_down")
		await tick(40)
		Input.action_release("move_down")
		Input.action_press("move_right")
		await tick(44)
		Input.action_release("move_right")
		var wide_camera := player.get_node("Camera2D") as Camera2D
		var initial_zoom := wide_camera.zoom
		var initial_offset := wide_camera.offset
		wide_camera.zoom *= .67
		wide_camera.offset += Vector2(-205, -135)
		wide_camera.force_update_scroll()
		await tick(12)
		await capture("village-overview")
		wide_camera.zoom = initial_zoom
		wide_camera.offset = initial_offset
		wide_camera.force_update_scroll()
	var door_marker := world.get_node_or_null("Marker_house_door_%d_%d_%d" % [town_cell.x, town_cell.y, cottage_index]) as Node2D
	if not check(door_marker != null, "A village door has no E interaction prompt"): return
	# Walk up from the south using the real movement action. The approach sensor
	# must not open the gate or reveal the roof; the solid body must stop movement.
	player.global_position = door_marker.global_position + Vector2(0, 64)
	await tick(6)
	var approach_start_y := player.global_position.y
	Input.action_press("move_up")
	await tick(35)
	Input.action_release("move_up")
	await tick(3)
	if not check(player.global_position.y < approach_start_y - 20,
		"Walking did not reach the generated cottage doorway"): return
	if not check(player.global_position.y > door_marker.global_position.y - 8,
		"The closed door let the player walk through its doorway"): return
	if not check(not chunk.IsHouseDoorOpen(cottage_index) and chunk.HouseDoorBlocksPassage(cottage_index)
		and chunk.IsHouseRoofVisible(cottage_index),
		"Walking into a closed door opened it or revealed the cottage interior"): return
	await capture("village-daylight")
	await press_e()
	if not check(chunk.IsHouseDoorOpen(cottage_index) and not chunk.HouseDoorBlocksPassage(cottage_index)
		and chunk.IsHouseRoofVisible(cottage_index), "Opening the door must leave the roof visible outside (distance %.1f, open %s, blocked %s)" % [player.global_position.distance_to(door_marker.global_position), chunk.IsHouseDoorOpen(cottage_index), chunk.HouseDoorBlocksPassage(cottage_index)]): return
	Input.action_press("move_up")
	for i in range(40):
		await process_frame
		if not chunk.IsHouseRoofVisible(cottage_index): break
	Input.action_release("move_up")
	if not check(not chunk.IsHouseRoofVisible(cottage_index) and chunk.IsHouseRoofVisible(hall_index),
		"Walking through the door did not reveal only the entered cottage"): return
	var floor_bounds: Rect2 = chunk.HouseInteriorFloorBounds(cottage_index)
	if not check(floor_bounds.size.x >= 5 * 32 and floor_bounds.size.y >= 4 * 32,
		"The generated cottage still uses a shallow room: " + str(floor_bounds)): return
	for y in range(20):
		for x in range(30):
			var cell := Vector2i(x, y)
			var is_interior := floor_bounds.has_point((Vector2(cell) + Vector2.ONE * .5) * 32)
			if not check(chunk.IsWoodFloorVisible(cell) == is_interior,
				"Wood floor visible outside the cutaway wall ring at " + str(cell)): return
	await capture("village-cutaway")
	Input.action_press("move_down")
	for i in range(70):
		await process_frame
		if chunk.IsHouseRoofVisible(cottage_index) and not chunk.IsHouseDoorOpen(cottage_index): break
	Input.action_release("move_down")
	if not check(chunk.IsHouseRoofVisible(cottage_index) and chunk.IsHouseRoofVisible(hall_index),
		"Cottage roofs failed to return after exiting"): return
	await tick(4)
	if not check(not chunk.IsHouseDoorOpen(cottage_index) and chunk.HouseDoorBlocksPassage(cottage_index),
		"The cottage door did not shut after the player exited"): return
	player.global_position = door_marker.global_position + Vector2(0, 64)
	await tick(4)
	var reentry_start_y := player.global_position.y
	Input.action_press("move_up")
	await tick(35)
	Input.action_release("move_up")
	await tick(3)
	if not check(player.global_position.y < reentry_start_y - 20
		and player.global_position.y > door_marker.global_position.y - 8
		and not chunk.IsHouseDoorOpen(cottage_index) and chunk.HouseDoorBlocksPassage(cottage_index)
		and chunk.IsHouseRoofVisible(cottage_index),
		"Re-entry walked through the shut cottage door instead of stopping outside"): return
	player.global_position = door_marker.global_position + Vector2(0, 38)
	var before: Dictionary = main.call("CaptureSnapshot")
	await tick(4)
	var daytime: Dictionary = main.call("CaptureSnapshot")
	if not check(daytime["overworld_seconds"] > before["overworld_seconds"], "The clock did not move without input"): return
	press_time_skip()
	var afternoon: Dictionary = main.call("CaptureSnapshot")
	if not check(is_equal_approx(afternoon["overworld_seconds"] - daytime["overworld_seconds"], 11.25),
		"N did not advance the world by exactly six hours"): return
	press_time_skip()
	await tick(48)
	if not check(nearby_light.visible and nearby_light.energy > .6, "Village lantern did not emit local light at night"): return
	await capture("village-night")
	press_time_skip()
	var next_day: Dictionary = main.call("CaptureSnapshot")
	var next_state: Dictionary = JSON.parse_string(next_day["overworld_state"])
	var objective := main.find_child("Objective", true, false) as Label
	if not check(next_state["day"] == state["day"] + 1 and next_day["overworld_seconds"] >= 3.75
		and next_day["overworld_seconds"] < 5.0 and ("第 %d 天" % next_state["day"]) in objective.text,
		"Midnight did not advance the day counter, keep the remaining time, and update the HUD"): return

	# A shared gate implementation also makes the larger hall physically enterable.
	press_time_skip()
	await tick(42)
	var hall_marker := world.get_node("Marker_house_door_%d_%d_%d" % [town_cell.x, town_cell.y, hall_index]) as Node2D
	player.global_position = hall_marker.global_position + Vector2(0, 37)
	await tick(6)
	var camera := player.get_node("Camera2D") as Camera2D
	var normal_zoom := camera.zoom
	camera.zoom *= .79
	camera.force_update_scroll()
	await tick(4)
	await capture("village-hall")
	camera.zoom = normal_zoom
	camera.force_update_scroll()
	await press_e()
	if not check(chunk.IsHouseDoorOpen(hall_index) and not chunk.HouseDoorBlocksPassage(hall_index),
		"Pressing E did not unlock the hall gate"): return
	Input.action_press("move_up")
	for i in range(48):
		await process_frame
		if not chunk.IsHouseRoofVisible(hall_index): break
	Input.action_release("move_up")
	if not check(not chunk.IsHouseRoofVisible(hall_index), "The hall gate did not lead to its furnished interior"): return
	await capture("village-hall-interior")
	main.queue_free()
	await tick(2)
	print("PASS: generated village doors, roof cutaways, natural time, six-hour skips, midnight and night lighting.")
	quit(0)
