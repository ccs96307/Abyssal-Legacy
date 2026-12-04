extends SceneTree

const CAMP := Vector2i(4, 3)
const MAINLAND := Vector2i(1, 5)
const ISLAND := Vector2i(0, 6)
const SECTOR := Vector2(960, 640)
var capture_dir := OS.get_environment("ABYSSAL_GEOGRAPHY_CAPTURE")
var origin := Vector2.ZERO

func _initialize() -> void:
	call_deferred("_run")

func check(ok: bool, message: String) -> bool:
	if ok: return true
	push_error(message)
	quit(1)
	return false

func tick(frames: int = 3) -> void:
	for i in frames: await process_frame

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

func interact() -> void:
	await process_frame
	Input.action_press("interact")
	await tick(2)
	Input.action_release("interact")
	await tick(3)

func capture(name: String) -> void:
	if DisplayServer.get_name() == "headless" or capture_dir.is_empty(): return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))

func move_to(main: Node, point: Vector2) -> void:
	(main.get_node("World/Player") as Node2D).global_position = point
	await tick(6)

func marker_at(main: Node, name: String) -> Node2D:
	return main.get_node_or_null("World/Marker_" + name) as Node2D

func active_cell(main: Node) -> Vector2i:
	return main.get_node("World").get_meta("surface_cell", Vector2i(-1, -1))

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 20261128
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-geography-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await tick(5)
	main.StartRegionalSurfaceForTesting("Atlas Survey")
	await tick(8)
	var world := main.get_node("World")
	var snapshot: Dictionary = main.CaptureSnapshot()
	var state: Dictionary = JSON.parse_string(snapshot["overworld_state"])
	if not check(state.version == 2 and state.towns.size() == 7 and active_cell(main) == CAMP,
		"Modern world did not start at camp with all seven settlements"): return
	for town in state.towns:
		if not check(main.SurfaceRoadExitMaskForTesting(town.x, town.y) != 0,
			"A generated settlement has no trail access: " + town.id): return
	var camp_chunk := world.get_node("OverworldRegion_4_3") as Node2D
	origin = camp_chunk.global_position - Vector2(CAMP) * SECTOR

	var gear := main.find_child("SettingsGear", true, false) as Button
	gear.pressed.emit()
	await tick()
	(main.find_child("CatalogTab", true, false) as Button).pressed.emit()
	await tick()
	(main.find_child("DeveloperWorldMapButton", true, false) as Button).pressed.emit()
	await tick(6)
	var atlas := main.find_child("DeveloperWorldMap", true, false)
	if not check(atlas != null and atlas.get_meta("visible_markers") >= 17, "Full atlas omitted sites or ports"): return
	await capture("world-atlas")
	await key(KEY_ESCAPE)
	await key(KEY_ESCAPE)

	var wet_count := 0
	var bridges := 0
	var crossing_shown := false
	var checked := {}
	for path_index in range(2):
		var path: Array = main.SurfaceRiverPathForTesting(path_index)
		if not check(path.size() >= 8, "A river did not reach the coast from inland"): return
		for i in range(path.size() - 1):
			var point: Vector2 = path[i]
			var cell := Vector2i(((point - origin) / SECTOR).floor())
			if checked.has(cell): continue
			checked[cell] = true
			await move_to(main, point + Vector2(64, 0))
			var visual := world.get_node_or_null("OverworldRegion_%d_%d" % [cell.x, cell.y]) as Node2D
			if visual == null: continue
			for y in range(20):
				for x in range(30):
					var at := Vector2i(x, y)
					var position := visual.global_position + (Vector2(x, y) + Vector2.ONE * .5) * 32
					if visual.RiverCoverageAt(position) < .58 or visual.OceanCoverageAt(position) > .39: continue
					if visual.IsBridgeCell(at):
						# A diagonal bridge uses a wide raster to open the river cells.
						# Check the precise rail against the deck axis independently.
						var on_rail := false
						for k in int(visual.get("RiverDeckCount")):
							var a: Vector2 = visual.RiverDeckLanding(k, false)
							var b: Vector2 = visual.RiverDeckLanding(k, true)
							var axis := a.direction_to(b)
							var delta := position - (a + b) * .5
							var side := absf(delta.dot(axis.orthogonal()))
							if absf(delta.dot(axis)) < a.distance_to(b) * .5 - 8 and side >= 21 and side < 63:
								on_rail = true
						if on_rail:
							if not check(not visual.IsWalkable(position), "Walkable water outside bridge deck"): return
							continue
						bridges += 1
						if not check(visual.IsWalkable(position), "A rendered bridge over the river blocked movement"): return
						if not crossing_shown and int(visual.get("RiverDeckCount")) > 0:
							var adventurer := world.get_node("Player") as CharacterBody2D
							for deck in int(visual.get("RiverDeckCount")):
								var start: Vector2 = visual.RiverDeckLanding(deck, false)
								var end: Vector2 = visual.RiverDeckLanding(deck, true)
								var probe := adventurer.global_transform
								probe.origin = start
								if adventurer.test_move(probe, end - start): continue
								await move_to(main, visual.RiverDeckPosition(deck))
								await capture("river-bridge")
								crossing_shown = true
								break
					else:
						wet_count += 1
						if not check(visual.IsWaterCell(at) and not visual.IsWalkable(position), "The river did not match water collision"): return
	if not check(wet_count > 10 and bridges > 0 and crossing_shown,
		"No full-width playable river crossing or too few blocked river tiles"): return

	await move_to(main, origin + (Vector2(MAINLAND) + Vector2.ONE * .5) * SECTOR)
	var departure := marker_at(main, "ferry_mainland")
	if not check(departure != null, "Mainland ferry landmark did not stream in"): return
	await move_to(main, departure.global_position)
	await capture("mainland-landing")
	await interact()
	if not check(active_cell(main) == ISLAND and marker_at(main, "ferry_island") != null,
		"Ferry input did not reach the island and its return landing (sector %s)" % active_cell(main)): return
	await capture("island-landing")
	var island_save: Dictionary = main.CaptureSnapshot()
	if not check(bridge.SaveSnapshot(island_save) and bridge.RestoreFromDisk(), "The island save did not reload from disk"): return
	await tick(8)
	if not check(active_cell(main) == ISLAND and main.CaptureSnapshot()["overworld_state"] == island_save["overworld_state"],
		"Modern geography or island location failed to round-trip through saves"): return
	await move_to(main, marker_at(main, "ferry_island").global_position)
	await interact()
	if not check(active_cell(main) == MAINLAND, "Ferry did not return the player to the mainland"): return
	main.queue_free()
	await tick()
	print("PASS: modern world, atlas landmarks, two river paths, %d playable bridge cells, roundtrip ferry and island save" % bridges)
	quit(0)
