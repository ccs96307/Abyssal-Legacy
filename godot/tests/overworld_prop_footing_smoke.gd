extends SceneTree

## Uses the live streamed surface and physics space. Canopy-overhang pixels must
## not be solid, while the visible trunk base and water remain blocking.
const TEST_SEED := 718213
const COLLISION_LAYER := 1

func _initialize() -> void:
	call_deferred("_run")

func _check(ok: bool, message: String) -> bool:
	if ok: return true
	push_error(message)
	quit(1)
	return false

func _tick(frames: int = 3) -> void:
	for _i in frames: await process_frame

func _hits(point: Vector2) -> Array[Dictionary]:
	var query := PhysicsPointQueryParameters2D.new()
	query.position = point
	query.collision_mask = COLLISION_LAYER
	query.collide_with_areas = false
	return root.get_world_2d().direct_space_state.intersect_point(query, 16)

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var persistence := main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride("/tmp/abyssal-overworld-prop-footing-%d/world.json" % OS.get_process_id())
	main.WorldSeed = TEST_SEED
	root.add_child(main)
	await _tick(2)
	main.StartContinentalSurfaceForTesting("surface prop footing smoke")
	await _tick(10)

	var world := main.get_node("World")
	var forest_chunks: Array[Node] = []
	var water_point := Vector2.INF
	for chunk in world.get_children():
		if not str(chunk.name).begins_with("OverworldRegion_"): continue
		if str(chunk.Kind) == "forest": forest_chunks.append(chunk)
		if water_point != Vector2.INF: continue
		for y in 20:
			for x in 30:
				if chunk.IsWaterCell(Vector2i(x, y)):
					var candidate: Vector2 = chunk.to_global(Vector2((x + .5) * 32.0, (y + .5) * 32.0))
					if _hits(candidate).size() > 0:
						water_point = candidate
						break
			if water_point != Vector2.INF: break
	if forest_chunks.is_empty():
		for child in world.get_children():
			if str(child.name).begins_with("OverworldRegion_"):
				print("SECTOR ", child.name, " kind=", child.Kind)
		if not _check(false, "Fixed seed did not stream a forest sector"): return
	if not _check(water_point != Vector2.INF, "Fixed seed did not provide a physically blocked water sample"): return

	var tree_sprites: Array[Sprite2D] = []
	for node in world.find_children("Tree_*", "Sprite2D", true, false):
		if node is Sprite2D: tree_sprites.append(node)
	var found_tree_pair := false
	var tree_evidence := ""
	for tree in tree_sprites:
		var base := tree.global_position
		var root_hits := _hits(base)
		if root_hits.is_empty(): continue
		var chunk: Node = null
		for candidate in forest_chunks:
			var local_candidate: Vector2 = candidate.to_local(base)
			if Rect2(Vector2.ZERO, Vector2(960, 640)).has_point(local_candidate):
				chunk = candidate
				break
		if chunk == null: continue
		var local: Vector2 = chunk.to_local(base)
		var reserved_cell := Vector2i(floori(local.x / 32.0), floori(local.y / 32.0))
		if chunk.IsWalkableCell(reserved_cell): continue
		# This is still inside the old blocked 32×32 trunk cell, but above the
		# narrow physical footing. A full-cell collider rejects this exact point.
		var overhang := base + Vector2(0, -14)
		if _hits(overhang).is_empty():
			found_tree_pair = true
			tree_evidence = "%s tree=%s cell=%s base=%s overhang=%s" % [
				chunk.name, tree.name, reserved_cell, base, overhang]
			break
	if not _check(found_tree_pair,
		"No tree sample showed a blocked base plus passability 14 px above it inside the reserved trunk tile"): return
	if not _check(not _hits(water_point).is_empty(), "Water lost its physical collision"): return
	print("PASS: seed %d %s; water collision at %s" % [TEST_SEED, tree_evidence, water_point])
	quit(0)
