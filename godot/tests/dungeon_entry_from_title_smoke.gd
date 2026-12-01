extends SceneTree

var save_path := "/tmp/abyssal-title-reentry-%d/world.json" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func _require(ok: bool, why: String) -> bool:
	if ok: return true
	push_error(why)
	quit(1)
	return false

func _new_main() -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.SetSavePathOverride(save_path)
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	return main

func _interact(main: Node, marker: Node2D) -> void:
	main.get_node("World/Player").global_position = marker.global_position
	await physics_frame
	await process_frame
	main.InteractNearest()
	await process_frame

func _layout(main: Node) -> Array:
	var map := main.get_node("World/DungeonWorld")
	var rooms: Array = []
	for i in range(map.GetRoomCount()):
		rooms.append(map.GetRoomBounds(i))
	return rooms

func _continue_from_title(main: Node) -> bool:
	var button := main.find_child("Continue", true, false) as Button
	if not _require(button != null and button.is_visible_in_tree(), "Saved dungeon did not expose Continue"): return false
	button.pressed.emit()
	await process_frame
	return true

func _run() -> void:
	var main := _new_main()
	main.StartNewWorld("Title re-entry")
	await process_frame
	await _interact(main, main.get_node("World/Marker_stair_0") as Node2D)
	if not _require(main.CurrentFloor == 1, "Could not reach Floor 1 to create an unfinished save"): return
	var first_layout := _layout(main)
	var first: Dictionary = main.CaptureSnapshot()
	if not _require(main.get_node("PersistenceBridge").SaveSnapshot(first), "Could not save the unfinished dungeon"): return
	main.queue_free()
	await process_frame
	main = _new_main()
	await process_frame
	if not await _continue_from_title(main): return
	var second: Dictionary = main.CaptureSnapshot()
	if not _require(main.CurrentFloor == 1 and second.floors["1"].generation == first.floors["1"].generation + 1
		and first_layout != _layout(main), "Continue on an unfinished floor did not regenerate geometry"): return
	var map := main.get_node("World/DungeonWorld")
	if not _require(main.get_node("World/Player").global_position.distance_to(map.GetSpawnPosition()) < 4,
		"Continue did not place the adventurer at the new entrance"): return
	for i in range(3):
		var marker := main.get_node("World/Marker_objective_1_%d_%d" % [second.floors["1"].generation, i]) as Node2D
		await _interact(main, marker)
	var completed: Dictionary = main.CaptureSnapshot()
	if not _require(completed.floors["1"].stable, "Completing Floor 1 did not lock it"): return
	var fixed_layout := _layout(main)
	if not _require(main.get_node("PersistenceBridge").SaveSnapshot(completed), "Could not save the completed dungeon"): return
	main.queue_free()
	await process_frame
	main = _new_main()
	await process_frame
	if not await _continue_from_title(main): return
	var reopened: Dictionary = main.CaptureSnapshot()
	if not _require(reopened.floors["1"].stable and reopened.floors["1"].generation == completed.floors["1"].generation
		and fixed_layout == _layout(main), "Continue changed a completed floor"): return
	# The pre-growth autosave can already be marked complete. Its next playable
	# entrance must still retire the fixed-grid layout exactly once.
	var legacy: Dictionary = reopened.duplicate(true)
	legacy.floors["1"].generation_scheme = 1
	legacy.floors["1"].seed_scheme = 1
	legacy.characters[0].coins = 123
	legacy.floors["1"].explored = [Vector2i(1, 1), Vector2i(2, 2)]
	main.RestoreSnapshot(legacy)
	await process_frame
	var fixed_grid := _layout(main)
	var bridge := main.get_node("PersistenceBridge")
	if not _require(bridge.SaveSnapshot(main.CaptureSnapshot()), "Could not write completed fixed-grid legacy save"): return
	main.queue_free()
	await process_frame
	main = _new_main()
	await process_frame
	if not await _continue_from_title(main): return
	var upgraded: Dictionary = main.CaptureSnapshot()
	map = main.get_node("World/DungeonWorld")
	if not _require(upgraded.floors["1"].generation_scheme == 4 and upgraded.floors["1"].seed_scheme == 2
		and upgraded.floors["1"].generation == legacy.floors["1"].generation + 1 and fixed_grid != _layout(main),
		"Continue retained the completed legacy Floor 1 layout"): return
	if not _require(not upgraded.floors["1"].stable and upgraded.floors["1"].objective == 0
		and upgraded.characters[0].coins == 123 and upgraded.characters[0].inventory == legacy.characters[0].inventory
		and main.get_node("World/Player").global_position.distance_to(map.GetSpawnPosition()) < 4,
		"Legacy upgrade must reset the survey and return to the entrance while retaining character property"): return
	var upgraded_snap: Dictionary = main.get_node("PersistenceBridge").LoadSnapshot()
	if not _require(upgraded_snap.floors["1"].generation_scheme == 4,
		"Legacy upgrade did not immediately commit its new generation scheme"): return

	legacy.floor = 0
	legacy.characters[0].floor = 0
	main.RestoreSnapshot(legacy)
	await process_frame
	await _interact(main, main.get_node("World/Marker_stair_0") as Node2D)
	if not _require(main.CurrentFloor == 1 and main.CaptureSnapshot().floors["1"].generation_scheme == 4,
		"The camp stair failed to upgrade a completed legacy Floor 1"): return
	print("PASS: legacy completed Floor 1 upgrades once through Continue or the camp stair, keeping character items and gold")
	print("PASS: actual Continue rerolls an unfinished floor and puts the adventurer at its new entrance while completed layouts persist")
	quit(0)
