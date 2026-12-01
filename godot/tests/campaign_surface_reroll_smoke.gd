extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _check(ok: bool, message: String) -> bool:
	if ok: return true
	push_error(message)
	quit(1)
	return false

func _new_main() -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	if not OS.has_environment("ABYSSAL_AUTOSAVE_SMOKE"):
		bridge.SetSavePathOverride("/tmp/abyssal-campaign-surface-reroll-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	return main

func _surface_state(snapshot: Dictionary) -> Dictionary:
	var parsed: Variant = JSON.parse_string(str(snapshot.get("overworld_state", "")))
	return parsed if parsed is Dictionary else {}

func _press_continue(main: Node) -> bool:
	var button := main.find_child("Continue", true, false) as Button
	if not _check(button != null and button.is_visible_in_tree(), "The saved campaign did not show Continue"): return false
	button.pressed.emit()
	await process_frame
	await process_frame
	return true

func _run() -> void:
	var main := _new_main()
	await process_frame
	main.StartContinentalSurfaceForTesting("PlayCampaign surface reroll")
	await process_frame
	var original: Dictionary = main.CaptureSnapshot()
	var original_character: Dictionary = original.characters[0].duplicate(true)
	# Add a clear carried-progression marker to the original campaign autosave.
	original_character.inventory.append("PlayCampaign keepsake")
	original_character.coins = 247
	original.characters[0] = original_character
	original.highest_floor = 3
	var dungeon_outcome: Dictionary = original.floors["0"].duplicate(true)
	dungeon_outcome.stable = true
	dungeon_outcome.objective = 3
	dungeon_outcome.generation = 2
	original.floors["1"] = dungeon_outcome
	var previous_surface := _surface_state(original)
	previous_surface.revealed.append(128 * 257 + 129)
	original.overworld_state = JSON.stringify(previous_surface)
	original.player_position = Vector2(40000, -32000)
	original.dead_enemy_ids.append("surface-threat-bandit-camp-0")
	original.dead_enemy_ids.append("f1-reroll-regression")
	var bridge := main.get_node("PersistenceBridge")
	if not _check(bridge.SaveSnapshot(original), "Could not write original campaign autosave"): return
	var original_revision: int = bridge.GetCurrentRevision()
	main.queue_free()
	await process_frame

	var seeds: Array[int] = []
	for attempt in 2:
		main = _new_main()
		await process_frame
		if not await _press_continue(main): return
		var resumed: Dictionary = main.CaptureSnapshot()
		var state := _surface_state(resumed)
		if not _check(not state.is_empty(), "Continue did not restore surface map JSON"): return
		seeds.append(int(state.get("seed", 0)))
		if not _check(resumed.world_seed == original.world_seed and resumed.floor == original.floor
			and resumed.highest_floor == original.highest_floor,
			"Continue changed the campaign world seed or floor progression"): return
		if not _check(resumed.floors.has("1") and resumed.floors["1"] == dungeon_outcome,
			"Continue changed saved floor outcomes while rerolling the surface"): return
		var character: Dictionary = resumed.characters[0]
		if not _check(character.id == original_character.id and character.name == original_character.name
			and character.inventory == original_character.inventory and character.level == original_character.level
			and character.xp == original_character.xp and character.coins == original_character.coins,
			"Continue changed the saved character or carried inventory"): return
		if not _check(state.version == 5 and state.campX == 128 and state.campY == 128
			and state.revealed.size() == 1 and int(state.revealed[0]) == 128 * 257 + 128,
			"Continue did not reset previous map exploration on the new surface"): return
		if not _check(not "surface-threat-bandit-camp-0" in resumed.dead_enemy_ids
			and "f1-reroll-regression" in resumed.dead_enemy_ids,
			"Continue leaked surface encounters or erased a dungeon enemy record"): return
		var surface_cell: Vector2i = main.get_node("World").get_meta("surface_cell", Vector2i(-1, -1))
		if not _check(surface_cell == Vector2i(state.campX, state.campY),
			"Continue did not reset the surface spawn to the rerolled camp cell"): return
		bridge = main.get_node("PersistenceBridge")
		if not _check(bridge.GetCurrentRevision() == original_revision + attempt + 1,
			"Continue did not commit the rerolled campaign through its existing autosave revision"): return
		if not _check(bridge.RestoreFromDisk() and _surface_state(main.CaptureSnapshot()).seed == seeds[-1],
			"Exact disk rehydration lost the separate surface seed"): return
		# Continue writes its updated autosave; the next pass exercises that same
		# title path again instead of restoring a fabricated in-memory snapshot.
		main.queue_free()
		await process_frame

	if not _check(seeds[0] != int(previous_surface.seed) and seeds[0] != seeds[1],
		"Continue reused the previous surface seed"): return
	print("PASS: actual campaign Continue rerolls the surface seed on each autosave resume while preserving world seed, character inventory, progression and camp spawn")
	quit(0)
