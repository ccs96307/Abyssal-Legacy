extends SceneTree

const SECTOR := Vector2(960, 640)
const START_SEED := 19371
const SURVEY := ["town-lumenwatch", "town-reedhaven", "town-firford"]
const DIRECTIONS := [Vector2i.RIGHT, Vector2i.DOWN, Vector2i.LEFT, Vector2i.UP]
const MOVEMENT := ["move_right", "move_down", "move_left", "move_up"]
var capture_dir := OS.get_environment("ABYSSAL_DISTRICT_CAPTURE")
var origin := Vector2.ZERO

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func tick(frames: int) -> void:
	for _frame in frames: await process_frame

func move_to(player: Node2D, position: Vector2) -> void:
	player.global_position = position
	await tick(7)

func chunk_at(world: Node, at: Vector2i) -> Node2D:
	return world.get_node_or_null("OverworldRegion_%d_%d" % [at.x, at.y]) as Node2D

func capture(camera: Camera2D, center: Vector2, zoom: Vector2, name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	camera.zoom = zoom
	camera.global_position = center
	camera.force_update_scroll()
	camera.reset_smoothing()
	await tick(5)
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var seed := START_SEED
	if OS.has_environment("ABYSSAL_DISTRICT_SEED"):
		seed = int(OS.get_environment("ABYSSAL_DISTRICT_SEED"))
	main.WorldSeed = seed
	var persistence := main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride("/tmp/abyssal-districts-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartV5SurfaceForTesting("Town Survey")
	await tick(8)

	var world := main.get_node("World")
	var camp: Vector2i = world.get_meta("surface_cell")
	origin = chunk_at(world, camp).position - Vector2(camp) * SECTOR
	var player := world.get_node("Player") as CharacterBody2D
	var camera := player.get_node("Camera2D") as Camera2D
	var zoom := camera.zoom
	var towns: Array = JSON.parse_string(main.CaptureSnapshot()["overworld_state"])["towns"]
	var plans := {}
	var physically_crossed := false
	var grown_towns := 0
	for town: Dictionary in towns:
		if not town.id in SURVEY: continue
		var core := Vector2i(town.x, town.y)
		var sectors: Array = main.SurfaceSettlementSectorsForTesting(town.id)
		if not check(core in sectors, "Town center missing from the plan: " + town.id): return
		if sectors.size() > 1: grown_towns += 1
		var by_role := {}
		var links := []
		var houses := 0
		var shape := []
		var core_hall := false
		for cell: Vector2i in sectors:
			var site := origin + Vector2(cell) * SECTOR
			await move_to(player, site + SECTOR * .5)
			var visual := chunk_at(world, cell)
			if not check(visual != null and str(visual.get("VillageTownId")) == town.id, "District identity was lost when streaming"): return
			var role: String = visual.get("VillageDistrictName")
			if not check(not by_role.has(role), "Town repeated a district role"): return
			var count: int = visual.get("GeneratedHouseCount")
			houses += count
			by_role[role] = count
			for index in count:
				var plot: Rect2 = visual.HouseFootprint(index)
				shape.append([str(cell - core), role, str(plot)])
				if cell == core and visual.IsVillageHall(index): core_hall = true
			for direction_index in DIRECTIONS.size():
				var direction: Vector2i = DIRECTIONS[direction_index]
				var neighboring := cell + direction
				if not neighboring in sectors: continue
				var other := chunk_at(world, neighboring)
				if not check(other != null, "Adjacent district failed to stream"): return
				var gate: Vector2 = visual.TrailGateAt(direction)
				var other_gate: Vector2 = other.TrailGateAt(-direction)
				if gate.x < 0 or other_gate.x < 0: continue
				var actual := site + gate
				if not check(actual.distance_to(other.position + other_gate) < .03, "Street broke at a streamed seam"): return
				links.append([cell, neighboring])
				if physically_crossed: continue
				var clear_start := actual - Vector2(direction) * 44
				var dest := actual + Vector2(direction) * 35
				var probe := player.global_transform
				probe.origin = clear_start
				if player.test_move(probe, dest - clear_start): continue
				await move_to(player, clear_start)
				Input.action_press(MOVEMENT[direction_index])
				for _frame in range(48):
					await process_frame
					if world.get_meta("surface_cell") == neighboring: break
				Input.action_release(MOVEMENT[direction_index])
				physically_crossed = world.get_meta("surface_cell") == neighboring
				await move_to(player, site + SECTOR * .5)
			if role == "Trade":
				await capture(camera, site + SECTOR * .5, zoom * .56, "%s-market" % town.id)
		var reachable: Array = [core]
		for index in sectors.size():
			for link in links:
				if link[0] in reachable and not link[1] in reachable:
					reachable.append(link[1])
		if not check(reachable.size() == sectors.size(), "Settlement streets left a disconnected district: " + town.id): return
		if not check(core_hall and houses >= (4 if sectors.size() > 1 else 1),
			"Settlement facilities failed to generate: " + town.id): return
		plans[town.id] = [by_role, houses, shape]
		print("%s — %d buildings, %s" % [town.id, houses, by_role])
		var focus := origin + (Vector2(core) + Vector2.ONE * .5) * SECTOR
		var trade_offset := Vector2.ZERO
		for cell: Vector2i in sectors:
			if cell == core: continue
			if abs(cell.x - core.x) + abs(cell.y - core.y) != 1: continue
			trade_offset += Vector2(cell - core)
		await move_to(player, focus)
		focus += trade_offset.limit_length(1) * SECTOR * .32
		await capture(camera, focus, zoom * .40, "%s-overview" % town.id)
		camera.zoom = zoom
		camera.position = Vector2(0, -48)
	if not check(plans.size() == SURVEY.size() and grown_towns >= 2 and physically_crossed, "Survey did not traverse active streets"): return
	print("SETTLEMENT_PLANS " + JSON.stringify(plans))
	main.queue_free()
	await tick(4)
	print("PASS: district placement, road graph, streaming and physical street crossing, seed %d" % seed)
	quit(0)
