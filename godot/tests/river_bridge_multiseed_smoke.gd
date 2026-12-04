extends SceneTree

const SECTOR := Vector2(960, 640)
const CAMP := Vector2i(4, 3)
const SEEDS := [917, 19371, 45271]
var capture_dir := OS.get_environment("ABYSSAL_BRIDGE_CAPTURE")

func _initialize() -> void:
	call_deferred("_run")

func tick(frames: int = 4) -> void:
	for i in frames: await process_frame

func move_to(main: Node, point: Vector2) -> void:
	(main.get_node("World/Player") as Node2D).global_position = point
	await tick(3)

func capture(name: String) -> void:
	if DisplayServer.get_name() == "headless" or capture_dir.is_empty(): return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))

# Compare both strips used by bilinear filtering at the actual streamed edge.
func mask(visual: Node) -> Image:
	var ground = visual.get_node_or_null("ContinuousGround") if visual else null
	return ground.material.get_shader_parameter("waterways_mask").get_image() if ground else null

func seams(world: Node, cell: Vector2i, visual: Node) -> int:
	var here := mask(visual)
	if not here: return 0
	var checks := 0
	for step in [Vector2i.RIGHT, Vector2i.DOWN]:
		var at: Vector2i = cell + step
		var other := mask(world.get_node_or_null("OverworldRegion_%d_%d" % [at.x, at.y]))
		if not other: continue
		var span := Vector2i(2, here.get_height()) if step.x else Vector2i(here.get_width(), 2)
		if here.get_region(Rect2i(here.get_size()-span,span)).get_data() != other.get_region(Rect2i(Vector2i.ZERO,span)).get_data():
			push_error("Water mask mismatch %s to %s" % [cell, at])
			return -1
		checks += 1
	return checks

func _run() -> void:
	for seed in SEEDS:
		var started := Time.get_ticks_usec()
		var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
		main.WorldSeed = seed
		var persistence := main.get_node("PersistenceBridge")
		persistence.RestoreOnReady = false
		persistence.SaveOnExit = false
		persistence.SetSavePathOverride("/tmp/abyssal-bridge-%d-%d/world.json" % [OS.get_process_id(), seed])
		root.add_child(main)
		await tick(6)
		main.StartRegionalSurfaceForTesting("Bridge Sweep")
		await tick(8)
		var world := main.get_node("World")
		var player := world.get_node("Player") as CharacterBody2D
		var camp_chunk := world.get_node("OverworldRegion_4_3")
		var chart_origin: Vector2 = camp_chunk.global_position - Vector2(CAMP) * SECTOR
		var paths_seen := {}
		var bridge_count := 0
		var bridge_failures := 0
		var traversals := 0
		var sectors_checked := 0
		var seam_count := 0
		for path_index in range(2):
			var path: Array = main.SurfaceRiverPathForTesting(path_index)
			for point in path:
				var cell := Vector2i(((point - chart_origin) / SECTOR).floor())
				if paths_seen.has(cell): continue
				paths_seen[cell] = true
				await move_to(main, chart_origin + (Vector2(cell) + Vector2.ONE * 0.5) * SECTOR)
				var visual := world.get_node_or_null("OverworldRegion_%d_%d" % [cell.x, cell.y])
				if visual == null: continue
				sectors_checked += 1
				var n := seams(world,cell,visual)
				if n < 0:
					quit(1)
					return
				seam_count += n
				for deck in range(int(visual.get("RiverDeckCount"))):
					bridge_count += 1
					var start: Vector2 = visual.call("RiverDeckLanding", deck, false)
					var end: Vector2 = visual.call("RiverDeckLanding", deck, true)
					await move_to(main, visual.call("RiverDeckPosition", deck))
					await capture("seed-%d-bridge-%02d" % [seed, bridge_count])
					var probe := player.global_transform
					probe.origin = start
					var forward_blocked := player.test_move(probe, end - start)
					probe.origin = end
					var reverse_blocked := player.test_move(probe, start - end)
					probe.origin = (start + end) * 0.5
					var side := start.direction_to(end).orthogonal() * 34
					if not player.test_move(probe, side) or not player.test_move(probe, -side):
						print("FAIL open bridge rail ", seed, " ", cell, " ", deck)
						bridge_failures += 1
					if forward_blocked or reverse_blocked:
						bridge_failures += 1
						print("FAIL seed=%d sector=(%d,%d) deck=%d center=%s landing_a=%s landing_b=%s forward_blocked=%s reverse_blocked=%s" % [
							seed, cell.x, cell.y, deck, visual.call("RiverDeckPosition", deck), start, end, forward_blocked, reverse_blocked])
						await capture("seed-%d-bridge-%02d-failure" % [seed, bridge_count])
					else:
						traversals += 1
						print("PASS crossing seed=%d sector=(%d,%d) center=%s" % [seed, cell.x, cell.y, visual.call("RiverDeckPosition", deck)])
		var elapsed_ms := (Time.get_ticks_usec() - started) / 1000.0
		print("SEED %d: sectors=%d bridges=%d traversals=%d failures=%d elapsed_ms=%.1f" % [
			seed, sectors_checked, bridge_count, traversals, bridge_failures, elapsed_ms])
		print("Shared edges ",seam_count)
		main.queue_free()
		await tick(2)
		if bridge_failures > 0 or bridge_count == 0 or seam_count == 0:
			quit(1)
			return
	print("PASS: multi-seed river bridge physical traversal")
	quit(0)
