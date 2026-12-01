extends SceneTree

const SIZE := Vector2(960, 640)
const TILE := 32.0
var captures := OS.get_environment("ABYSSAL_STOCKADE_CAPTURE")

func _initialize() -> void:
	call_deferred("_run")

func check(ok: bool, message: String) -> bool:
	if ok: return true
	push_error(message)
	quit(1)
	return false

func wait_frames(count: int) -> void:
	for _frame in count: await process_frame

func region(world: Node, cell: Vector2i) -> Node2D:
	return world.get_node_or_null("OverworldRegion_%d_%d" % [cell.x, cell.y]) as Node2D

func active(world: Node) -> Vector2i:
	return world.get_meta("surface_cell", Vector2i(-1, -1))

func capture(name: String) -> void:
	if captures.is_empty() or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(captures)
	root.get_texture().get_image().save_png(captures.path_join(name + ".png"))
	await process_frame

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 20261128
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-stockade-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await wait_frames(5)
	main.StartNewWorld("Stockade survey")
	await wait_frames(5)
	var world := main.get_node("World")
	var player := world.get_node("Player") as CharacterBody2D
	var camp := active(world)
	var origin := region(world, camp).global_position - Vector2(camp) * SIZE
	var state: Dictionary = JSON.parse_string(main.CaptureSnapshot()["overworld_state"])
	if not check(int(state.version) >= 5 and state.banditSites.size() == 3, "Missing stockade test sites"): return

	for site in state.banditSites:
		var at := Vector2i(int(site.x), int(site.y))
		for town in state.towns:
			var distance := absi(at.x - int(town.x)) + absi(at.y - int(town.y))
			if not check(distance >= 4, "Bandit site too close to " + str(town.id)): return

	# Check every camp has an intact perimeter, real collision, and an open route through its gate.
	for site in state.banditSites:
		var at := Vector2i(int(site.x), int(site.y))
		player.global_position = origin + (Vector2(at) + Vector2.ONE * .5) * SIZE
		await wait_frames(8)
		var visual := region(world, at)
		if not check(visual != null and active(world) == at, "Could not load the generated camp"): return
		var stockade: Rect2 = visual.BanditStockadeBounds()
		var gate: Vector2 = visual.BanditGateCenter()
		if not check(stockade.has_area(), "The dry camp placement produced no enclosed stockade"): return
		var left := roundi(stockade.position.x / TILE)
		var right := roundi(stockade.end.x / TILE) - 1
		var top := roundi(stockade.position.y / TILE)
		var bottom := roundi(stockade.end.y / TILE) - 1
		var gate_x := int(gate.x / TILE)
		for x in range(left, right + 1):
			if not check(not visual.IsWalkableCell(Vector2i(x, top))
				and visual.IsWalkableCell(Vector2i(x, bottom)) == (abs(x - gate_x) <= 1),
				"The stockade wall or three-tile gate has a missing collision"): return
		for y in range(top, bottom + 1):
			if not check(not visual.IsWalkableCell(Vector2i(left, y)) and not visual.IsWalkableCell(Vector2i(right, y)),
				"A stockade side wall has a walkable gap"): return
		var body_probe := player.global_transform
		var outer_gate := visual.global_position + gate + Vector2(0, 38)
		body_probe.origin = outer_gate
		if not check(not player.test_move(body_probe, Vector2(0, -54)), "The open stockade gate blocks the player"): return
		body_probe.origin = visual.global_position + Vector2(stockade.position.x - 25, stockade.get_center().y)
		if not check(player.test_move(body_probe, Vector2(54, 0)), "The player can walk through a palisade"): return
		player.global_position = outer_gate
		var camera := player.get_node("Camera2D") as Camera2D
		var camera_offset := camera.position
		camera.zoom *= .63
		camera.position.y -= stockade.size.y * .34
		camera.force_update_scroll()
		await wait_frames(3)
		await capture("stockade-" + str(site.scale))
		camera.zoom /= .63
		camera.position = camera_offset
		camera.force_update_scroll()

	# Test an actual crossing from the adjacent sector, after the enemies are already loaded.
	var primary: Dictionary = state.banditSites[0]
	var home := Vector2i(int(primary.x), int(primary.y))
	player.global_position = origin + (Vector2(home) + Vector2.ONE * .5) * SIZE
	await wait_frames(5)
	var enemy_name := "surface-%s-0" % primary.id
	var home_visual := region(world, home)
	var from := Vector2i(-1, -1)
	var boundary := Vector2.ZERO
	for direction in [Vector2i.DOWN, Vector2i.UP, Vector2i.LEFT, Vector2i.RIGHT]:
		var neighbor_cell: Vector2i = home + direction
		var neighbor := region(world, neighbor_cell)
		if neighbor == null: continue
		var midpoint := home_visual.global_position + SIZE * .5 + Vector2(direction) * SIZE * .5
		for index in range(-7, 8):
			var edge := midpoint + Vector2(direction).orthogonal() * index * 32
			if not neighbor.IsWalkable(edge + Vector2(direction) * 29): continue
			if not home_visual.IsWalkable(edge - Vector2(direction) * 29): continue
			from = neighbor_cell
			boundary = edge
			break
		if from.x >= 0: break
	if not check(from.x >= 0, "No dry seam to exercise the pursuit"): return
	var outward := Vector2(from - home)
	player.global_position = boundary + outward * 29
	await wait_frames(6)
	var enemy := world.get_node_or_null(enemy_name) as CharacterBody2D
	if not check(active(world) == from and enemy != null, "Bandits were absent until the player entered their sector"): return
	var identity := enemy.get_instance_id()
	var hp := enemy.get_node("Health")
	hp.Restore(13.0, hp.MaxHealth)
	enemy.global_position = boundary - outward * 66 + outward.orthogonal() * 30
	var into_camp: String = {Vector2i.UP: "move_up", Vector2i.DOWN: "move_down",
		Vector2i.LEFT: "move_left", Vector2i.RIGHT: "move_right"}[home - from]
	var back_out: String = {Vector2i.UP: "move_up", Vector2i.DOWN: "move_down",
		Vector2i.LEFT: "move_left", Vector2i.RIGHT: "move_right"}[from - home]
	await cross(world, into_camp, home)
	if not check(active(world) == home and is_instance_valid(enemy) and enemy.get_instance_id() == identity
		and hp.CurrentHealth == 13.0, "Crossing into camp recreated a wounded enemy"): return
	await cross(world, back_out, from)
	if not check(active(world) == from and is_instance_valid(enemy) and enemy.get_instance_id() == identity
		and hp.CurrentHealth == 13.0, "Leaving across the boundary deleted the active fight"): return

	player.global_position = origin + (Vector2(camp) + Vector2.ONE * .5) * SIZE
	await wait_frames(22)
	if not check(world.get_node_or_null(enemy_name) == null and world.get_meta("surface_active_chunks") <= 9,
		"Distant encounters did not unload or terrain exceeded its streaming window"): return
	player.global_position = boundary + outward * 29
	await wait_frames(6)
	var wounded := world.get_node_or_null(enemy_name)
	if not check(wounded != null and wounded.get_node("Health").CurrentHealth == 13.0,
		"Re-streaming restored the bandit's health"): return

	main.queue_free()
	await wait_frames(4)
	print("PASS: separated small/medium/large stockades; solid walls and open gates; enemies preload, survive seams, and retain wounds")
	quit(0)

func cross(world: Node, action: String, destination: Vector2i) -> void:
	Input.action_press(action)
	for _frame in range(32):
		await process_frame
		if active(world) == destination: break
	Input.action_release(action)
	await wait_frames(3)
