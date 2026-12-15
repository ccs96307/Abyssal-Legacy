extends SceneTree

## Checks room-assigned dungeon populations, seed-stable restoration, legacy behavior,
## and the guardian-only final floor through the normal Main snapshot/build path.

var save_root := "/tmp/abyssal-dungeon-ecology-%d" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _new_main(seed: int) -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = seed
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_root.path_join(str(seed)).path_join("world.json"))
	root.add_child(main)
	return main

func _enter(main: Node, marker_name: String) -> bool:
	var marker := main.get_node_or_null("World/" + marker_name) as Node2D
	if marker == null:
		_fail("Missing dungeon transition marker: " + marker_name)
		return false
	main.get_node("World/Player").global_position = marker.global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	return true

func _regular_enemies(main: Node, floor: int) -> Array[Node]:
	var result: Array[Node] = []
	var prefix := "enemy-%d-" % floor
	for child in main.get_node("World").get_children():
		var parts := String(child.name).split("-")
		if String(child.name).begins_with(prefix) and parts.size() >= 4 and parts[3].is_valid_int():
			result.append(child)
	return result

func _check_floor_ecology(main: Node, floor: int) -> bool:
	var map := main.get_node("World/DungeonWorld")
	var spawn_room: int = map.GetSpawnRoomId()
	var exit_room: int = map.GetExitRoomId()
	var starters := 0
	var reinforcements := 0
	var regular := _regular_enemies(main, floor)
	if regular.is_empty():
		_fail("Ecology floor %d spawned no regular enemies" % floor)
		return false
	for enemy in regular:
		if not enemy.has_meta("habitat_room") or not enemy.has_meta("dungeon_habitat"):
			_fail("Regular enemy %s is missing ecology metadata" % enemy.name)
			return false
		var habitat_room := int(enemy.get_meta("habitat_room"))
		var id := String(enemy.name).get_slice("-", 3).to_int()
		if id >= 10000:
			reinforcements += 1
			var site: Vector2 = enemy.get_meta("habitat_spawn")
			if site.distance_to(map.GetSpawnPosition()) < 420:
				_fail("Reinforcements spilled into the dungeon entrance")
				return false
		var actual_room: int = map.GetRoomIdAt(DungeonWorld.WorldToCell(enemy.global_position))
		if habitat_room != actual_room:
			_fail("Enemy %s escaped its assigned habitat room %d (actual %d)" % [enemy.name, habitat_room, actual_room])
			return false
		var habitat := String(enemy.get_meta("dungeon_habitat"))
		if habitat != main.GetDungeonRoomHabitat(habitat_room):
			_fail("Enemy %s habitat label disagrees with its room" % enemy.name)
			return false
		var species := String(enemy.get_node("CreatureAnimator").AssetId)
		var allowed := {
			"Threshold": ["giant_rat", "goblin_archer", "skeleton_warrior"],
			"RatWarren": ["giant_rat"],
			"GoblinDen": ["goblin_archer", "goblin_captain"],
			"WebbedCavern": ["cave_spider"],
			"FungalGrotto": ["giant_rat", "cave_spider"],
			"CrystalVault": ["skeleton_archer", "skeleton_warrior"],
			"Ossuary": ["skeleton_archer", "skeleton_warrior", "tomb_guardian"],
		}
		if not allowed.get(habitat, []).has(species):
			_fail("%s appeared in the wrong habitat %s" % [species, habitat])
			return false
		if habitat_room == spawn_room:
			starters += 1
		if habitat_room == exit_room:
			_fail("Regular enemy %s occupied the exit room" % enemy.name)
			return false
	if starters != 1:
		_fail("Floor %d must have exactly one threshold starter; found %d" % [floor, starters])
		return false
	if reinforcements < map.GetRoomCount() or reinforcements > 60:
		_fail("Floor %d did not get a bounded increase to its population: %d" % [floor, reinforcements])
		return false
	print("Floor %d regular monsters: %d (%d reinforcements)" % [floor, regular.size(), reinforcements])
	return true

func _population_signature(main: Node) -> Dictionary:
	var result := {}
	for enemy in _regular_enemies(main, 1):
		var art := enemy.get_node_or_null("CreatureAnimator")
		result[String(enemy.name)] = {
			"species": String(art.AssetId) if art != null else "",
			"spawn": enemy.get_meta("habitat_spawn"),
			"room": int(enemy.get_meta("habitat_room", -1)),
			"habitat": String(enemy.get_meta("dungeon_habitat", "")),
		}
	return result

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	if scene == null:
		_fail("Could not load Main scene")
		return

	# A second fixed seed catches accidental dependence on one fortunate room graph,
	# while avoiding repeated surface-world construction for every dungeon floor.
	for seed in [5904289, 482915]:
		var sample := _new_main(seed)
		await process_frame
		sample.StartNewWorld("Ecology Seed QA")
		await process_frame
		if not await _enter(sample, "Marker_stair_0"): return
		if not _check_floor_ecology(sample, 1): return
		if seed == 5904289:
			for enemy in _regular_enemies(sample, 1): enemy.set("NoticeRange", 0.0)
			var saved: Dictionary = sample.CaptureSnapshot()
			var signature := _population_signature(sample)
			var initial_seed: int = sample.get_node("World/DungeonWorld").InitialSeed
			sample.RestoreSnapshot(saved)
			for enemy in _regular_enemies(sample, 1): enemy.set("NoticeRange", 0.0)
			await process_frame
			if sample.get_node("World/DungeonWorld").InitialSeed != initial_seed or _population_signature(sample) != signature:
				_fail("Same-floor restore changed the ecology seed, IDs, species, spawn points, or habitats")
				return

			var with_defeat := saved.duplicate(true)
			var reinforcement_id := "enemy-1-%d-10000" % int(with_defeat.floors["1"].generation)
			if not signature.has(reinforcement_id):
				_fail("The first reinforcement slot does not have a stable ID")
				return
			with_defeat.dead_enemy_ids.append(reinforcement_id)
			sample.RestoreSnapshot(with_defeat)
			await process_frame
			var after_defeat := _population_signature(sample)
			signature.erase(reinforcement_id)
			if after_defeat != signature:
				_fail("Restoring a defeated reinforcement reset the kill or moved a different enemy")
				return

			var legacy: Dictionary = sample.CaptureSnapshot()
			legacy.floors["1"].erase("ecology_scheme")
			sample.RestoreSnapshot(legacy)
			await process_frame
			if sample.GetDungeonRoomHabitat(0) != "":
				_fail("A legacy floor without ecology_scheme unexpectedly enabled habitat assignment")
				return
			for enemy in _regular_enemies(sample, 1):
				if enemy.has_meta("habitat_room") or enemy.has_meta("dungeon_habitat"):
					_fail("Legacy floor enemy unexpectedly received ecology metadata")
					return
			sample.RestoreSnapshot(saved)
			await process_frame
			for floor in range(1, 5):
				if not await _enter(sample, "Marker_stair_%d" % floor): return
				if sample.CurrentFloor != floor + 1:
					_fail("Dungeon transition from Floor %d failed" % floor)
					return
				if floor + 1 <= 4 and not _check_floor_ecology(sample, floor + 1): return
			if sample.get_node_or_null("World/Abyssal Guardian") == null:
				_fail("Floor 5 did not spawn its Abyssal Guardian")
				return
			if not _regular_enemies(sample, 5).is_empty():
				_fail("Floor 5 spawned regular ecology enemies alongside its guardian")
				return
			var guardian_count := 0
			for child in sample.get_node("World").get_children():
				if String(child.name) == "Abyssal Guardian": guardian_count += 1
			if guardian_count != 1:
				_fail("Floor 5 must have exactly one guardian")
				return
		sample.queue_free()
		await process_frame
	print("PASS: room-based dungeon ecology stays in habitat rooms, restores deterministically, preserves legacy floors, and keeps Floor 5 guardian-only")
	quit(0)
