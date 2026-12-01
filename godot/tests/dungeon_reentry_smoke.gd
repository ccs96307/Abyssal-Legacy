extends SceneTree

## Verifies that floor instances reroll only after leaving unfinished layers,
## while restoring an in-floor save resumes the exact current instance.

var save_path := "/tmp/abyssal-dungeon-reentry-%d/world.json" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _interact(main: Node, marker_name: String) -> bool:
	var marker := main.get_node_or_null("World/" + marker_name) as Node2D
	if marker == null:
		_fail("Missing marker: " + marker_name)
		return false
	main.get_node("World/Player").global_position = marker.global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	return true

func _buttons(node: Node, result: Array) -> void:
	if node is Button: result.append(node)
	for child in node.get_children():
		_buttons(child, result)

func _floor_button(node: Node, target: int) -> Button:
	var candidates: Array = []
	_buttons(node, candidates)
	# Destination buttons are ordered by floor with the current layer omitted.
	# These checks always travel downward, so the target index remains unchanged.
	if target < candidates.size(): return candidates[target] as Button
	for candidate in candidates:
		if str(candidate.text).contains("%02d" % target): return candidate as Button
	return null

func _geometry_digest(map: Node) -> int:
	var digest: int = 2166136261
	for y in range(1, 111):
		for x in range(1, 151):
			digest = (digest * 31 + (1 if map.IsWalkable(Vector2i(x, y)) else 0)) % 2147483647
	return digest

func _new_main(scene: PackedScene) -> Node:
	var main := scene.instantiate()
	main.WorldSeed = 482915
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	return main

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := _new_main(scene)
	await process_frame
	main.StartNewWorld("Reentry QA")
	await process_frame
	if not await _interact(main, "Marker_stair_0"): return
	if main.CurrentFloor != 1:
		_fail("Entrance stair did not enter Floor 1")
		return
	var floor_one := main.get_node("World/DungeonWorld")
	var first_seed: int = floor_one.InitialSeed
	if int(main.CaptureSnapshot().floors["1"].generation_scheme) != 4:
		_fail("A newly entered floor did not persist the irregular-growth scheme")
		return
	if first_seed <= 0:
		_fail("Dungeon seed must be positive")
		return
	var saved_instance: Dictionary = main.CaptureSnapshot()
	main.RestoreSnapshot(saved_instance)
	await process_frame
	if main.get_node("World/DungeonWorld").InitialSeed != first_seed:
		_fail("Restoring inside a floor changed its instance seed")
		return
	var legacy_snapshot: Dictionary = main.CaptureSnapshot()
	legacy_snapshot.floors["1"].erase("seed_scheme")
	legacy_snapshot.floors["1"].erase("generation_scheme")
	var bridge := main.get_node("PersistenceBridge")
	if not bridge.SaveSnapshot(legacy_snapshot) or not bridge.RestoreFromDisk():
		_fail("Could not reload an unfinished legacy snapshot")
		return
	await process_frame
	var legacy_seed: int = int(legacy_snapshot.world_seed) ^ (int(legacy_snapshot.floors["1"].generation) * 0x1F123BB5)
	if main.get_node("World/DungeonWorld").InitialSeed != legacy_seed:
		_fail("Legacy unfinished floor did not retain its pre-update effective seed")
		return
	if main.get_node("World/DungeonWorld").InitialGenerationScheme != 1:
		_fail("Legacy unfinished floor did not retain its saved geometry scheme")
		return
	first_seed = legacy_seed
	var legacy_geometry: int = _geometry_digest(main.get_node("World/DungeonWorld"))
	for floor in [1, 2, 3]:
		if not await _interact(main, "Marker_stair_%d" % floor): return
		if main.CurrentFloor != floor + 1:
			_fail("Stair failed to enter Floor %d" % (floor + 1))
			return
	if not await _interact(main, "Marker_waystone_awakening"): return
	if not await _interact(main, "Marker_stair_4"): return
	if main.CurrentFloor != 5 or main.get_node_or_null("World/Abyssal Guardian") == null:
		_fail("Floor 4 transition failed to build Floor 5 guardian instance")
		return
	if not await _interact(main, "Marker_waystone_5"): return
	var target_button := _floor_button(main.get_node("GameUI/UIRoot/Overlay"), 1)
	if target_button == null:
		_fail("Floor 5 waystone did not offer the reached Floor 1")
		return
	target_button.pressed.emit()
	await process_frame
	if main.CurrentFloor != 1:
		_fail("Waystone failed to revisit Floor 1")
		return
	var new_seed: int = main.get_node("World/DungeonWorld").InitialSeed
	var rerolled_geometry: int = _geometry_digest(main.get_node("World/DungeonWorld"))
	var floor_one_record: Dictionary = main.CaptureSnapshot().floors["1"]
	if new_seed == first_seed or rerolled_geometry == legacy_geometry or floor_one_record.generation != 1 or floor_one_record.objective != 0 or floor_one_record.generation_scheme != 4:
		_fail("Unfinished Floor 1 did not reroll and clear stale objective state")
		return
	var floor_five_record: Dictionary = main.CaptureSnapshot().floors["5"]
	if floor_five_record.generation != 1:
		_fail("Leaving unfinished Floor 5 did not prepare its next independent instance")
		return
	if not bridge.SaveSnapshot(main.CaptureSnapshot()):
		_fail("Could not save the rerolled floor")
		return
	main.queue_free()
	await process_frame
	main = _new_main(scene)
	bridge = main.get_node("PersistenceBridge")
	if not bridge.RestoreFromDisk():
		_fail("Fresh Main could not reopen the rerolled floor")
		return
	await process_frame
	var restored_map := main.get_node("World/DungeonWorld")
	if restored_map.InitialSeed != new_seed or restored_map.InitialGenerationScheme != 4 or _geometry_digest(restored_map) != rerolled_geometry:
		_fail("Restoring the rerolled floor changed its saved seed")
		return
	for index in range(3):
		if not await _interact(main, "Marker_objective_1_1_%d" % index): return
	var completed_floor: Dictionary = main.CaptureSnapshot().floors["1"]
	if not completed_floor.stable:
		_fail("Completing the exploration objective did not freeze the floor immediately")
		return
	if not await _interact(main, "Marker_stair_1"): return
	if not await _interact(main, "Marker_waystone_2"): return
	var stable_return := _floor_button(main.get_node("GameUI/UIRoot/Overlay"), 1)
	if stable_return == null:
		_fail("Waystone did not offer completed Floor 1")
		return
	stable_return.pressed.emit()
	await process_frame
	var stable_progress: Dictionary = main.CaptureSnapshot().floors["1"]
	if main.get_node("World/DungeonWorld").InitialSeed != new_seed or stable_progress.generation != 1 or not stable_progress.stable:
		_fail("A completed floor changed seed on waystone re-entry")
		return
	var legacy_stable: Dictionary = main.CaptureSnapshot()
	legacy_stable.floors["1"].generation = 0
	legacy_stable.floors["1"].objective = 3
	legacy_stable.floors["1"].stable = true
	legacy_stable.floors["1"].erase("seed_scheme")
	main.RestoreSnapshot(legacy_stable)
	await process_frame
	var stable_legacy_seed: int = int(legacy_stable.world_seed)
	if main.get_node("World/DungeonWorld").InitialSeed != stable_legacy_seed:
		_fail("Legacy stable floor did not preserve its old geometry seed")
		return
	if not await _interact(main, "Marker_stair_1"): return
	if not await _interact(main, "Marker_waystone_2"): return
	var legacy_stable_return := _floor_button(main.get_node("GameUI/UIRoot/Overlay"), 1)
	if legacy_stable_return == null:
		_fail("Waystone did not offer legacy stable Floor 1")
		return
	legacy_stable_return.pressed.emit()
	await process_frame
	if main.get_node("World/DungeonWorld").InitialSeed != stable_legacy_seed:
		_fail("Legacy stable floor changed geometry seed after re-entry")
		return
	print("PASS: unfinished re-entry rerolls per floor; in-floor restore preserves seed; Floor 5 transition and guardian verified")
	quit(0)
