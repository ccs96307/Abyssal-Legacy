extends SceneTree

## Deterministic progression acceptance harness. It uses the normal world start,
## marker interactions, floor transitions, objective state and guardian Health;
## player travel and enemy damage are fixture-assisted to isolate progression.

func _initialize() -> void:
	call_deferred("_run")

func _require(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func _approach_and_interact(main: Node, marker_name: String) -> bool:
	var marker := main.get_node_or_null("World/" + marker_name) as Node2D
	if marker == null: return _require(false, "Missing marker: " + marker_name)
	main.get_node("World/Player").global_position = marker.global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	return true

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := scene.instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	var save_path := "/tmp/abyssal-qa-five-floor/world.json"
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		if FileAccess.file_exists(save_path + suffix): DirAccess.remove_absolute(save_path + suffix)
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Five Floor QA")
	await process_frame
	if not await _approach_and_interact(main, "Marker_stair_0"): return
	if not _require(main.CurrentFloor == 1, "Normal entrance interaction failed to enter Floor 1"): return
	for i in range(3):
		if not await _approach_and_interact(main, "Marker_objective_1_0_%d" % i): return
	var snapshot: Dictionary = main.CaptureSnapshot()
	if not _require(snapshot.floors["1"].objective >= 3, "Floor 1 survey objective did not advance"): return
	if not await _approach_and_interact(main, "Marker_stair_1"): return
	if not _require(main.CurrentFloor == 2, "Floor 1 stair failed"): return
	# Fixture-assisted kills deliberately exercise the ordinary Health.Died event
	# and Main's combat progression hook; the separate combat smoke tests real LMB melee.
	var defeated := 0
	for child in main.get_node("World").get_children():
		if str(child.name).begins_with("enemy-2-"):
			var creature := child.get_node_or_null("CreatureAnimator")
			if creature == null or not str(creature.AssetId).begins_with("goblin_"): continue
			var health = child.get_node("Health")
			health.Restore(0.0, health.MaxHealth)
			health.emit_signal("Died", null)
			defeated += 1
			if defeated == 4: break
		await process_frame
	if not _require(defeated == 4 and main.CaptureSnapshot().floors["2"].objective >= 4, "Floor 2 defenders did not advance the objective"): return
	if not await _approach_and_interact(main, "Marker_stair_2"): return
	if not _require(main.CurrentFloor == 3, "Floor 2 stair failed"): return
	for i in range(3):
		if not await _approach_and_interact(main, "Marker_objective_3_0_%d" % i): return
	if not _require(main.CaptureSnapshot().floors["3"].objective >= 3, "Floor 3 fungus objective did not advance"): return
	if not await _approach_and_interact(main, "Marker_stair_3"): return
	if not _require(main.CurrentFloor == 4, "Floor 3 stair failed"): return
	for i in range(3):
		if not await _approach_and_interact(main, "Marker_objective_4_0_%d" % i): return
	if not _require(main.CaptureSnapshot().floors["4"].objective >= 3, "Floor 4 reliquary objective did not advance"): return
	if not await _approach_and_interact(main, "Marker_waystone_awakening"): return
	if not _require(main.CaptureSnapshot().portal_network_active, "Floor 4 waystones did not activate"): return
	if not await _approach_and_interact(main, "Marker_stair_4"): return
	if not _require(main.CurrentFloor == 5, "Floor 4 portal failed to reach Floor 5"): return
	var guardian: Node2D = main.get_node_or_null("World/Abyssal Guardian")
	if not _require(guardian != null, "Guardian did not spawn on Floor 5"): return
	var guardian_health = guardian.get_node("Health")
	guardian_health.Restore(150.0, 330.0)
	await process_frame
	if not _require(guardian.get_node("CreatureAnimator").CurrentAction == "phase_shift", "Guardian phase transition did not trigger its animation"): return
	guardian_health.Restore(0.0, 330.0)
	guardian_health.emit_signal("Died", null)
	await process_frame
	snapshot = main.CaptureSnapshot()
	if not _require(snapshot.floors["5"].boss_defeated and snapshot.completion_recorded, "Guardian victory did not record completion"): return
	if not _require(main.get_node_or_null("World/Marker_abyssal_core") != null, "Abyssal Core reward missing after victory"): return
	print("PASS: deterministic Floors 1–5 objectives, waystone, guardian phases/defeat, victory and core reward")
	quit(0)
