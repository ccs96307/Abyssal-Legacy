extends SceneTree

const CAMP := Vector2i(128, 128)
const SECTOR := Vector2(960, 640)
var capture_dir := OS.get_environment("ABYSSAL_LARGE_WORLD_CAPTURE")
var coupled := "--climate-world" in OS.get_cmdline_user_args()

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func tick(frames: int = 3) -> void:
	for _frame in frames: await process_frame

func key(code: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.pressed = true
	root.push_input(event, true)
	await tick(2)
	event.pressed = false
	root.push_input(event, true)
	await tick()

func mouse_button(button: MouseButton, point: Vector2, pressed: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = button
	event.position = point
	event.pressed = pressed
	root.push_input(event, true)

func capture(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))
	await process_frame

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 20261128
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	await tick(5)
	if coupled: main.StartNewWorld("Climate Survey")
	else: main.StartContinentalSurfaceForTesting("Continental Survey")
	await tick(8)
	var world := main.get_node("World")
	var player := world.get_node("Player") as Node2D
	var camera := player.get_node("Camera2D")
	var bounds: Rect2 = camera.get_meta("campaign_world_bounds")
	var state: Dictionary = JSON.parse_string(main.CaptureSnapshot()["overworld_state"])
	if not check(bounds.size == SECTOR * 257 and world.get_meta("surface_cell") == CAMP
		and state.version == (4 if coupled else 3) and state.revealed.size() == 1 and state.cells.is_empty(),
		"Fresh large campaign did not start on the sparse 257² world"): return

	await key(KEY_M)
	var map := main.find_child("PlayerWorldMap", true, false) as Control
	if not check(map != null and map.get_meta("visible_cells") == 1 and map.get_meta("visible_markers") == 1,
		"Normal atlas revealed unexplored land or markers"): return
	await capture("player-fog")
	await key(KEY_M)

	(main.find_child("SettingsGear", true, false) as Button).pressed.emit()
	await tick()
	(main.find_child("CatalogTab", true, false) as Button).pressed.emit()
	await tick()
	(main.find_child("DeveloperWorldMapButton", true, false) as Button).pressed.emit()
	await tick(6)
	map = main.find_child("DeveloperWorldMap", true, false) as Control
	if not check(map != null and map.get_meta("visible_cells") == 257 * 257 and map.get_meta("visible_markers") >= 30,
		"Developer atlas omitted large-world geography or expedition sites"): return
	await capture("continental-atlas")
	var canvas := map.find_child("OverworldMapCanvas", true, false) as Control
	var overview: Rect2 = canvas.GetAtlasRect()
	if coupled and not check(not canvas.get_tooltip(overview.get_center()).is_empty(),
		"Coupled atlas did not expose the same climate fields for inspection"): return
	var center := canvas.get_global_transform_with_canvas() * (canvas.size * .5)
	for _step in 8:
		mouse_button(MOUSE_BUTTON_WHEEL_UP, center, true)
		await tick()
	var zoomed: Rect2 = canvas.GetAtlasRect()
	if not check(overview.size.x < zoomed.size.x * .25, "Map wheel did not zoom in"): return
	await capture("continental-detail")
	mouse_button(MOUSE_BUTTON_LEFT, center, true)
	var motion := InputEventMouseMotion.new()
	motion.position = center + Vector2(80, 35)
	motion.relative = Vector2(80, 35)
	motion.button_mask = MOUSE_BUTTON_MASK_LEFT
	root.push_input(motion, true)
	mouse_button(MOUSE_BUTTON_LEFT, motion.position, false)
	await tick()
	var panned: Rect2 = canvas.GetAtlasRect()
	if not check(panned.position.distance_to(zoomed.position) > 50.0, "Dragging did not pan the atlas"): return
	await key(KEY_ESCAPE)
	await key(KEY_ESCAPE)

	var home_port: Vector2i = main.SurfaceSiteSectorForTesting("expedition-ferry-1-home")
	var outer_port: Vector2i = main.SurfaceSiteSectorForTesting("expedition-ferry-1-outer")
	if not check(home_port.x >= 0 and outer_port.x >= 0 and outer_port.distance_to(CAMP) > 40.0,
		"Large world did not expose a distant expedition gateway"): return
	var camp_chunk := world.get_node("OverworldRegion_128_128") as Node2D
	var origin := camp_chunk.global_position - Vector2(CAMP) * SECTOR
	player.global_position = origin + (Vector2(home_port) + Vector2.ONE * .5) * SECTOR
	await tick(12)
	var departure := world.get_node_or_null("Marker_expedition_ferry_1_home") as Node2D
	if not check(departure != null and world.get_meta("surface_cell") == home_port
		and world.get_meta("surface_active_chunks") <= 9 and not is_instance_valid(camp_chunk),
		"Distant port did not stream in or starting chunks remained loaded"): return
	player.global_position = departure.global_position
	await tick(4)
	Input.action_press("interact")
	await tick(2)
	Input.action_release("interact")
	await tick(4)
	if not check(world.get_meta("surface_cell") == outer_port
		and world.has_node("Marker_expedition_ferry_1_outer"),
		"Expedition ferry left the player in %s instead of %s" % [world.get_meta("surface_cell"), outer_port]): return
	await capture("outer-coast")
	var snapshot: Dictionary = main.CaptureSnapshot()
	state = JSON.parse_string(snapshot["overworld_state"])
	if not check(state.revealed.size() == 3 and snapshot["overworld_state"].length() < 10000
		and bridge.SaveSnapshot(snapshot) and bridge.RestoreFromDisk(),
		"Large terrain was persisted eagerly or exploration failed to save"): return
	await tick(10)
	if coupled or "--large-world" in OS.get_cmdline_user_args():
		var slot := "climate-world" if coupled else "large-world"
		if not check(FileAccess.file_exists("user://saves/abyssal-legacy/%s/world.json" % slot)
			and not FileAccess.file_exists("user://saves/abyssal-legacy/autosave/world.json"),
			"Large-world launcher wrote the normal campaign slot"): return
	if not check(main.get_node("World").get_meta("surface_cell") == outer_port
		and main.CaptureSnapshot()["overworld_state"] == snapshot["overworld_state"]
		and (main.get_node("World/Player") as Node2D).global_position.distance_to(snapshot["player_position"]) < 40.0,
		"Reloading the distant shore lost its position or exploration"): return
	if coupled and not await check_lake(main, origin): return
	main.queue_free()
	await tick()
	print("PASS: 257×257 seed, player fog and developer survey, mouse zoom/pan, nine-chunk cap, expedition ferry, sparse disk reload")
	quit(0)


func check_lake(main: Node, origin: Vector2) -> bool:
	var lake: Vector2i = main.SurfaceLakeSectorForTesting()
	if not check(lake.x >= 0 and lake.y >= 0, "Rain-fed drainage generated no freshwater lake"): return false
	var center := Vector2(lake) + Vector2.ONE * .5
	var wet := center
	var bank := center
	for step in range(1, 180):
		for direction in [Vector2.LEFT, Vector2.RIGHT, Vector2.UP, Vector2.DOWN]:
			var position: Vector2 = center + direction * (.05 * step)
			if main.SurfaceLakeCoverageForTesting(position) > .03: continue
			bank = position + direction * .08
			wet = position - direction * .36
			if main.SurfaceLakeCoverageForTesting(wet) > .64: break
			bank = center
		if bank != center: break
	if not check(bank != center, "Smoke could not locate a suitable dry bank of the generated lake"): return false
	var world := main.get_node("World")
	var player := world.get_node("Player") as Node2D
	var bank_cell := Vector2i(bank.floor())
	var wet_cell := Vector2i(wet.floor())
	player.global_position = origin + bank * SECTOR
	await tick(12)
	if not check(world.get_meta("surface_cell") == bank_cell, "Freshwater bank could not stream in"): return false
	var wet_chunk := world.get_node_or_null("OverworldRegion_%d_%d" % [wet_cell.x, wet_cell.y]) as Node2D
	var wet_point := origin + wet * SECTOR
	if not check(wet_chunk != null and wet_chunk.LakeCoverageAt(wet_point) > .64
		and wet_chunk.OceanCoverageAt(wet_point) < .01 and not wet_chunk.IsWalkable(wet_point),
		"Freshwater visuals and collision disagree"): return false
	if wet_cell != bank_cell:
		var bank_chunk := world.get_node("OverworldRegion_%d_%d" % [bank_cell.x, bank_cell.y]) as Node2D
		var seam := wet.lerp(bank, .5)
		if wet_cell.x != bank_cell.x: seam.x = float(maxi(wet_cell.x, bank_cell.x))
		if wet_cell.y != bank_cell.y: seam.y = float(maxi(wet_cell.y, bank_cell.y))
		var point := origin + seam * SECTOR
		if not check(is_equal_approx(wet_chunk.LakeCoverageAt(point), bank_chunk.LakeCoverageAt(point)),
			"The lake did not share the same shore across chunk boundaries"): return false
	await capture("generated-lake-bank")
	print("PASS: coupled lake field, freshwater bank streaming and blocked water")
	return true
