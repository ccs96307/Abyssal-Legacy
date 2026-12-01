extends SceneTree

const CAMP := Vector2i(4, 3)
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

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 19371
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-village-footprints-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await tick(8)
	main.call("StartRegionalSurfaceForTesting", "House tester")
	await tick(8)
	var world := main.get_node("World")
	var state: Dictionary = JSON.parse_string(main.call("CaptureSnapshot")["overworld_state"])
	var town: Dictionary = state["towns"][0]
	var town_cell := Vector2i(int(town["x"]), int(town["y"]))
	var camp_chunk := world.get_node("OverworldRegion_4_3") as Node2D
	var town_origin := camp_chunk.position + Vector2(town_cell - CAMP) * REGION_PIXELS
	var player := world.get_node("Player") as Node2D
	player.position = town_origin + Vector2(480, 320)
	await tick(8)
	var chunk := world.get_node_or_null("OverworldRegion_%d_%d" % [town_cell.x, town_cell.y])
	if not check(chunk != null and int(chunk.get("GeneratedHouseCount")) == 2,
		"The generated village did not load two entry-ready cottages"): return
	if not check(chunk.IsHouseRoofVisible(0) and chunk.IsHouseRoofVisible(1),
		"Cottage roofs were missing or hidden before physical entry"): return
	if not check(chunk.HouseDoorBlocksPassage(0) and not chunk.IsHouseDoorOpen(0),
		"A generated house door did not begin closed and physically blocked"): return
	var signs := world.find_children("VillageSign", "Sprite2D", true, false)
	var sign: Sprite2D
	for candidate in signs:
		var sprite := candidate as Sprite2D
		if Rect2(town_origin, REGION_PIXELS).has_point(sprite.global_position):
			sign = sprite
			break
	if not check(sign != null, "The generated town did not place a village sign"): return
	var sign_foot := sign.global_position + Vector2(0, -16)
	if not check(not chunk.IsWalkable(sign_foot), "The sign's physical foot cell remained walkable"): return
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
	var door_marker := world.get_node_or_null("Marker_house_door_%d_%d_0" % [town_cell.x, town_cell.y]) as Node2D
	if not check(door_marker != null, "A village door has no E interaction prompt"): return
	player.global_position = door_marker.global_position + Vector2(0, 38)
	await tick(6)
	await capture("village-daylight")
	main.call("InteractNearest")
	await tick(3)
	if not check(chunk.IsHouseDoorOpen(0) and not chunk.HouseDoorBlocksPassage(0)
		and chunk.IsHouseRoofVisible(0), "Opening the door must leave the roof visible outside"): return
	Input.action_press("move_up")
	for i in range(40):
		await process_frame
		if not chunk.IsHouseRoofVisible(0): break
	Input.action_release("move_up")
	if not check(not chunk.IsHouseRoofVisible(0) and chunk.IsHouseRoofVisible(1),
		"Walking through the door did not reveal only the entered cottage"): return
	await capture("village-cutaway")
	Input.action_press("move_down")
	for i in range(40):
		await process_frame
		if chunk.IsHouseRoofVisible(0): break
	Input.action_release("move_down")
	if not check(chunk.IsHouseRoofVisible(0) and chunk.IsHouseRoofVisible(1),
		"Cottage roofs failed to return after exiting"): return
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

	main.queue_free()
	await tick(2)
	print("PASS: generated village doors, roof cutaways, natural time, six-hour skips, midnight and night lighting.")
	quit(0)
