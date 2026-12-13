extends SceneTree

## Boots a deterministic campaign, then checks the live Floor 1 chest and Floor 3 habitat props.
const TEST_SEED := 5904289
const ALPHA_CONTACT := 0.90

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _check(condition: bool, message: String) -> bool:
	if condition: return true
	_fail(message)
	return false

func _settle(frames: int = 3) -> void:
	for _i in frames: await process_frame

func _enter_floor(main: Node, stair_id: int, target_floor: int) -> bool:
	var stair := main.get_node_or_null("World/Marker_stair_%d" % stair_id) as Node2D
	if stair == null:
		_fail("Missing campaign stair marker %d" % stair_id)
		return false
	(main.get_node("World/Player") as Node2D).global_position = stair.global_position
	await physics_frame
	main.InteractNearest()
	await _settle()
	return _check(int(main.CurrentFloor) == target_floor,
		"Campaign stair %d did not enter floor %d" % [stair_id, target_floor])

func _opaque_bounds(texture: Texture2D, frame: int, frames: int) -> Rect2i:
	var image := texture.get_image()
	image.convert(Image.FORMAT_RGBA8)
	var frame_width := image.get_width() / maxi(1, frames)
	var left := frame_width
	var right := -1
	var bottom := -1
	for y in image.get_height():
		for x in frame_width:
			if image.get_pixel(frame * frame_width + x, y).a < ALPHA_CONTACT: continue
			left = mini(left, x)
			right = maxi(right, x)
			bottom = maxi(bottom, y)
	if right < left: return Rect2i()
	return Rect2i(left, 0, right - left + 1, bottom + 1)

func _check_sprite_foot(sprite: Sprite2D, label: String, frame: int = 0) -> bool:
	var frames := maxi(1, sprite.hframes)
	var bounds := _opaque_bounds(sprite.texture, frame, frames)
	if not _check(bounds.size.x > 0 and bounds.size.y > 0, label + " has no opaque contact edge"): return false
	var height := sprite.texture.get_height()
	var local_edge := sprite.offset.y + float(bounds.end.y) - height * 0.5
	var world_edge := sprite.global_position.y + local_edge * sprite.global_scale.y
	return _check(absf(world_edge - sprite.global_position.y) <= 1.1,
		"%s alpha foot is %.2f px from its ground anchor" % [label, world_edge - sprite.global_position.y])

func _check_shadow(owner: Node, expected_width_min: float, expected_width_max: float, label: String) -> bool:
	var shadow := owner.get_node_or_null("ContactShadow") as Sprite2D
	if not _check(shadow != null and shadow.texture != null, label + " has no contact shadow"): return false
	var texture_image := shadow.texture.get_image()
	texture_image.convert(Image.FORMAT_RGBA8)
	var visited := {}
	var nonzero := []
	for y in texture_image.get_height():
		for x in texture_image.get_width():
			if texture_image.get_pixel(x, y).a <= 0.02: continue
			nonzero.append(Vector2i(x, y))
			visited[Vector2i(x, y)] = false
	if not _check(not nonzero.is_empty(), label + " shadow is fully transparent"): return false
	var components := 0
	for seed in nonzero:
		if visited[seed]: continue
		components += 1
		var queue := [seed]
		visited[seed] = true
		while not queue.is_empty():
			var at: Vector2i = queue.pop_back()
			for delta in [Vector2i.LEFT, Vector2i.RIGHT, Vector2i.UP, Vector2i.DOWN]:
				var next: Vector2i = at + delta
				if visited.has(next) and not visited[next]:
					visited[next] = true
					queue.append(next)
	if not _check(components == 1, label + " shadow has detached alpha components"): return false
	var rendered_width := shadow.texture.get_width() * shadow.global_scale.x
	if not _check(rendered_width >= expected_width_min and rendered_width <= expected_width_max,
		"%s shadow width %.1f px is outside %.1f..%.1f" % [label, rendered_width, expected_width_min, expected_width_max]): return false
	return _check(shadow.position.y >= 0 and shadow.position.y <= 2 and shadow.z_index < 0,
		label + " shadow is not tucked at the ground plane behind the prop")

func _check_connected_route(map: Node, start: Vector2i, finish: Vector2i) -> bool:
	var seen := {start: true}
	var queue: Array[Vector2i] = [start]
	while not queue.is_empty():
		var cell: Vector2i = queue.pop_front()
		if cell == finish: return true
		for delta in [Vector2i.LEFT, Vector2i.RIGHT, Vector2i.UP, Vector2i.DOWN]:
			var next: Vector2i = cell + delta
			if map.IsWalkable(next) and not seen.has(next):
				seen[next] = true
				queue.append(next)
	return false

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = TEST_SEED
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-dungeon-prop-grounding-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await _settle(2)
	# This uses the same campaign start path as a new player; no editor or window automation.
	main.StartNewWorld("Prop Grounding QA")
	await _settle()
	if not await _enter_floor(main, 0, 1): return

	var world: Node = main.get_node("World")
	var chest := world.get_node_or_null("Marker_treasure_chest_1") as Node2D
	if not _check(chest != null, "Floor 1 campaign chest marker is missing"): return
	var chest_art := chest.get_node_or_null("GroundedProp") as Sprite2D
	if not _check(chest_art != null and chest_art.hframes == 2,
		"Floor 1 chest lost its two-frame closed/open strip"): return
	var closed := _opaque_bounds(chest_art.texture, 0, 2)
	var open := _opaque_bounds(chest_art.texture, 1, 2)
	if not _check(closed.size.x > 0 and open.size.x > 0
		and absf(float(closed.end.y - open.end.y)) <= 1.0,
		"Closed and open chest frames do not share the same grounded baseline"): return
	if not _check_sprite_foot(chest_art, "closed chest", 0): return
	if not _check_sprite_foot(chest_art, "open chest", 1): return
	var chest_width := float(closed.size.x) * chest_art.global_scale.x
	if not _check(chest_width >= 70 and chest_width <= 82,
		"Chest visible frame width %.1f px left its intended 76 px presentation" % chest_width): return
	if not _check(_check_shadow(chest, 55, 68, "chest"), "Chest contact shadow check failed"): return
	var map: Node = world.get_node("DungeonWorld")
	var chest_cell: Vector2i = map.WorldToCell(chest.global_position)
	var open_neighbors := 0
	for delta in [Vector2i.LEFT, Vector2i.RIGHT, Vector2i.UP, Vector2i.DOWN]:
		if map.IsWalkable(chest_cell + delta): open_neighbors += 1
	if not _check(map.IsWalkable(chest_cell) and open_neighbors >= 2,
		"Chest placement has fewer than two open neighboring route tiles"): return
	if not _check(_check_connected_route(map, map.WorldToCell(map.GetSpawnPosition()),
		map.WorldToCell(map.GetDescentPosition())), "Chest dressing interrupted the Floor 1 spawn-to-exit route"): return

	if not await _enter_floor(main, 1, 2): return
	if not await _enter_floor(main, 2, 3): return
	world = main.get_node("World")
	var fungus_count := 0
	for child in world.get_children():
		if str(child.get("Kind")) not in ["fungus", "spores"]: continue
		var art := child.get_node_or_null("PropArt") as Sprite2D
		if art == null or art.texture == null: continue
		fungus_count += 1
		var visible_width := float(_opaque_bounds(art.texture, 0, 1).size.x) * art.global_scale.x
		if not _check(visible_width >= 84 and visible_width <= 105,
			"Habitat Mycelium width %.1f px is outside its intended size" % visible_width): return
		if not _check_sprite_foot(art, "habitat " + str(child.get("Kind"))): return
		if not _check_shadow(child, 28, 45, "habitat " + str(child.get("Kind"))): return
		if not _check(not child.Solid and child.get_node_or_null("Footprint") == null,
			"Habitat Mycelium unexpectedly blocks the dungeon route"): return
	if not _check(fungus_count > 0,
		"Deterministic Floor 3 campaign seed did not produce a habitat Mycelium prop"): return
	print("PASS: campaign chest and Floor 3 habitat Mycelium use alpha-grounded art, connected contact shadows, intended widths, and clear walkable routes")
	main.queue_free()
	await _settle(2)
	quit(0)
