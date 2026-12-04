extends SceneTree

const SECTOR := Vector2(960, 640)
var capture_dir := OS.get_environment("ABYSSAL_VILLAGE_CAPTURE")
var settlements := {}

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func tick(frames: int) -> void:
	for _frame in frames: await process_frame

func capture(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	var error := root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))
	if error != OK: push_error("Could not save village screenshot: " + name)

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 19371
	if not capture_dir.is_empty(): DirAccess.make_dir_recursive_absolute(capture_dir)
	var persistence := main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride("/tmp/abyssal-village-patterns-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartRegionalSurfaceForTesting("Surveyor")
	await tick(8)

	var world := main.get_node("World")
	var data: Dictionary = JSON.parse_string(main.CaptureSnapshot()["overworld_state"])
	var camp: Vector2i = world.get_meta("surface_cell")
	var camp_chunk := world.get_node("OverworldRegion_%d_%d" % [camp.x, camp.y]) as Node2D
	var origin := camp_chunk.position - Vector2(camp) * SECTOR
	var player := world.get_node("Player") as Node2D
	var camera := player.get_node("Camera2D") as Camera2D
	var base_zoom := camera.zoom
	var base_offset := camera.offset
	var fit_pair_shown := false
	for town: Dictionary in data["towns"]:
		var cell := Vector2i(town["x"], town["y"])
		var site := origin + Vector2(cell) * SECTOR
		player.global_position = site + Vector2(492, 352)
		await tick(8)
		var chunk := world.get_node_or_null("OverworldRegion_%d_%d" % [cell.x, cell.y]) as Node2D
		if not check(chunk != null and int(chunk.get("GeneratedHouseCount")) >= 1,
			"Generated settlement did not fit a civic building: " + town.id): return
		var pattern: String = chunk.get("VillageStyleName")
		settlements[pattern] = settlements.get(pattern, 0) + 1
		var house_count: int = chunk.get("GeneratedHouseCount")
		if not check(int(chunk.get("VillageLaneSegmentCount")) >= house_count,
			"The village did not connect its lots to the street network: " + town.id): return
		print("%s — %s, %d structures" % [town.id, pattern, house_count])

		for index in house_count:
			var roof: Rect2 = chunk.HouseRoofProjectedBounds(index)
			var plot: Rect2 = chunk.HouseFootprint(index)
			if not check(absf(roof.get_center().x - plot.get_center().x) < .03
				and absf(roof.size.x - plot.size.x - 16) < .03
				and absf(roof.position.y - (plot.position.y + 32 - 64 * 1.95)) < .03
				and absf(roof.end.y - (plot.end.y - 64 * 1.95 * .76)) < .03,
				"Roof and interior fit changed at %s %d (roof %s, plot %s)" % [town.id, index, roof, plot]): return
		if not capture_dir.is_empty():
			camera.zoom = base_zoom * .56
			camera.offset = base_offset
			# Center the review frame on the full plot, regardless of where the
			# standing actor ends up after terrain collision.
			camera.global_position = site + SECTOR * .5
			camera.reset_smoothing()
			camera.force_update_scroll()
			await tick(4)
			await capture("%s-%s" % [pattern, town.id.trim_prefix("town-")])

		if not fit_pair_shown and town.id == "town-lumenwatch":
			var hall := 0
			for index in house_count:
				if chunk.IsVillageHall(index): hall = index
			var threshold: Vector2 = site + chunk.HouseDoorInteractionPosition(hall)
			player.global_position = threshold + Vector2(0, 24)
			camera.zoom = base_zoom * .84
			camera.global_position = threshold + Vector2(0, -110)
			camera.reset_smoothing()
			camera.force_update_scroll()
			await tick(5)
			if not check(chunk.IsHouseRoofVisible(hall) and chunk.HouseDoorBlocksPassage(hall),
				"The fit sample did not begin outside a closed hall"): return
			await capture("hall-01-exterior")
			await process_frame
			Input.action_press("interact")
			await tick(2)
			Input.action_release("interact")
			await tick(4)
			if not check(chunk.IsHouseDoorOpen(hall) and chunk.IsHouseRoofVisible(hall),
				"Opening the hall gate exposed its floor before entry"): return
			Input.action_press("move_up")
			for _frame in range(50):
				await process_frame
				if not chunk.IsHouseRoofVisible(hall): break
			Input.action_release("move_up")
			if not check(not chunk.IsHouseRoofVisible(hall), "The hall cutaway did not open during entry"): return
			camera.global_position = threshold + Vector2(0, -110)
			camera.reset_smoothing()
			camera.force_update_scroll()
			await tick(4)
			await capture("hall-02-interior")
			fit_pair_shown = true
		camera.zoom = base_zoom
		camera.offset = base_offset
		camera.position = Vector2(0, -48)
	if not check(settlements.size() >= 3, "The generated world did not exercise all three layouts: " + str(settlements)): return
	main.queue_free()
	await tick(3)
	print("PASS: %s, hall fit and entry cutaway" % str(settlements))
	quit(0)
