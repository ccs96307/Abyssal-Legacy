extends SceneTree

var save_path := "/tmp/abyssal-settled-repopulation-%d/world.json" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func require(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func new_main() -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	return main

func enter(main: Node, marker_name: String) -> void:
	var marker := main.get_node("World/" + marker_name) as Node2D
	main.get_node("World/Player").global_position = marker.global_position
	main.InteractNearest()
	await process_frame

func population(main: Node) -> Dictionary:
	var result := {}
	for child in main.get_node("World").get_children():
		if String(child.name).begins_with("enemy-1-"):
			result[String(child.name)] = child.get_node("CreatureAnimator").AssetId
	return result

func geometry(main: Node) -> Array:
	var map := main.get_node("World/DungeonWorld")
	var rooms: Array = []
	for i in range(map.GetRoomCount()): rooms.append(map.GetRoomBounds(i))
	return rooms

func defeat(enemy: Node) -> void:
	var hp := enemy.get_node("Health")
	hp.Restore(0.0, hp.MaxHealth)
	hp.Died.emit(null)

func _run() -> void:
	var main := new_main()
	await process_frame
	main.StartNewWorld("Repopulation QA")
	await enter(main, "Marker_stair_0")
	for i in 3: await enter(main, "Marker_objective_1_0_%d" % i)
	var before: Dictionary = main.CaptureSnapshot()
	var initial := population(main)
	var original_layout := geometry(main)
	var initial_chest: Dictionary = before.persistent_markers.filter(func(row): return row.id == "treasure-chest-1")[0]
	if not require(before.floors["1"].stable and initial.size() >= 27, "Could not set up a settled dungeon"): return
	var first_id: String = initial.keys()[0]
	defeat(main.get_node("World/" + first_id))
	var cleared: Dictionary = main.CaptureSnapshot()
	var original_drop := "drop-coins-" + first_id
	if not require(cleared.persistent_markers.any(func(row): return row.id == original_drop), "Original kill did not drop coins"): return
	# A fully cleared floor is the fixture. Include an exhausted ambush in its saved state.
	var defeated_ids: Array[String] = []
	defeated_ids.assign(initial.keys())
	defeated_ids.append("dungeon-ambush-event-1-0-0-0")
	cleared.dead_enemy_ids = defeated_ids
	cleared.floors["1"].erase("population_visit")
	main.RestoreSnapshot(cleared)
	await process_frame
	if not require(population(main).is_empty(), "A same-visit save restore rerolled defeated enemies"): return
	await enter(main, "Marker_recall_1")
	await enter(main, "Marker_stair_0")
	var returned := population(main)
	var revisited: Dictionary = main.CaptureSnapshot()
	if not require(0 < returned.size() and returned.size() < initial.size(), "Expected partial repopulation of the settled floor"): return
	if not require(revisited.floors["1"].stable and revisited.floors["1"].generation == before.floors["1"].generation
		and revisited.floors["1"].population_visit == 1 and geometry(main) == original_layout,
		"Repopulation reset or shifted the settled dungeon"): return
	if not require(revisited.dead_enemy_ids.has("dungeon-ambush-event-1-0-0-0"), "One-off ambush was revived"): return
	for id in returned:
		if not require(returned[id] == initial[id], "Returning enemy changed species for its stable slot"): return
	if not require(revisited.persistent_markers.any(func(row): return row.id == original_drop), "Older drops disappeared on a settled revisit"): return
	var returning_chest: Dictionary = revisited.persistent_markers.filter(func(row): return row.id == "treasure-chest-1")[0]
	if not require(returning_chest.position == initial_chest.position and returning_chest.used == initial_chest.used,
		"Repopulation moved the settled chest or changed its state"): return
	var fresh_id: String = returned.keys()[0]
	defeat(main.get_node("World/" + fresh_id))
	var after: Dictionary = main.CaptureSnapshot()
	var new_drop := "drop-coins-%s-visit-1" % fresh_id
	if not require(after.persistent_markers.any(func(row): return row.id == new_drop), "Respawned enemy did not get a distinct reward"): return
	var bridge := main.get_node("PersistenceBridge")
	if not require(bridge.SaveSnapshot(after), "Could not commit the sampled population"): return
	var returned_count := returned.size()
	returned.erase(fresh_id)
	main.queue_free()
	await process_frame
	main = new_main()
	await process_frame
	main.get_node("GameUI/UIRoot").find_child("Continue", true, false).pressed.emit()
	await process_frame
	var reopened: Dictionary = main.CaptureSnapshot()
	if not require(reopened.floors["1"].population_visit == 1 and population(main) == returned,
		"Continue did not restore the exact stored encounter population"): return
	print("PASS: %d of %d defeated foes repopulated fixed Floor 1, stable geometry and species, unique new rewards, and disk restore without a reroll" % [returned_count, initial.size()])
	main.queue_free()
	call_deferred("_finish")

func _finish() -> void:
	await process_frame
	await process_frame
	var gc := ManagedGarbageCollectionProbe.new()
	root.add_child(gc)
	gc.CollectAndWaitForFinalizers()
	await process_frame
	gc.CollectAndWaitForFinalizers()
	gc.queue_free()
	await process_frame
	quit(0)
