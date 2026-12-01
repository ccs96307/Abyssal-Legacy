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

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 19371
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	await tick(8)
	main.call("StartNewWorld", "House tester")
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
	var night := InputEventKey.new()
	night.keycode = KEY_N
	night.pressed = true
	root.push_input(night, true)
	await tick(48)
	if not check(nearby_light.visible and nearby_light.energy > .6, "Village lantern did not emit local light at night"): return
	await capture("village-night")

	main.queue_free()
	await tick(2)
	print("PASS: generated village doors block/open physically, expose E prompts, and roofs cut away only inside each home.")
	quit(0)
