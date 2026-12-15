extends SceneTree

## Exercises the normal Main -> BuildFloor -> SpawnFloorEnemies path, including an
## actual floor-one bite and the crypt's cleared tomb guardian asset.

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _descend(main: Node) -> bool:
	var floor: int = main.CurrentFloor
	var player := main.get_node("World/Player") as Node2D
	var stair := main.get_node_or_null("World/Marker_stair_%d" % floor) as Node2D
	if stair == null:
		push_error("Missing descent marker on floor %d" % floor)
		return false
	player.global_position = stair.global_position
	await physics_frame
	await process_frame
	main.InteractNearest()
	await process_frame
	return main.CurrentFloor == floor + 1

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	if scene == null:
		_fail("Could not load Main scene")
		return
	var main := scene.instantiate()
	main.WorldSeed = 5904289
	root.add_child(main)
	await process_frame
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-enemy-variety-smoke-%d.json" % OS.get_process_id())
	main.StartNewWorld("Enemy Variety QA")
	await process_frame
	if not await _descend(main):
		_fail("Could not enter Floor 1 through the normal stair")
		return
	await process_frame
	var event_ids: Array[String] = []
	var event_names := {}
	for child in main.get_node("World").get_children():
		if str(child.name).begins_with("Marker_dungeon_event_1_"):
			event_ids.append(str(child.MarkerId))
			event_names[str(child.DisplayName)] = true
	if event_ids.size() not in [5, 6] or event_names.size() != event_ids.size():
		_fail("Each expanded Floor 1 layout must project five or six distinct interactive scenes")
		return
	var event_snapshot: Dictionary = main.CaptureSnapshot()
	main.RestoreSnapshot(event_snapshot)
	await process_frame
	var restored_events := 0
	for child in main.get_node("World").get_children():
		if str(child.name).begins_with("Marker_dungeon_event_1_"): restored_events += 1
	if restored_events != event_ids.size():
		_fail("Restoring the same generated floor duplicated or dropped its narrative scenes")
		return
	var fresh_event_snapshot: Dictionary = main.CaptureSnapshot()
	var player := main.get_node("World/Player") as Node2D
	var player_health := player.get_node("Health")
	var cache_node: Node2D
	for child in main.get_node("World").get_children():
		if str(child.get("Kind")) == "dungeon_event" and str(child.get("MarkerId")).ends_with("-cache"):
			cache_node = child as Node2D
			break
	if cache_node == null:
		_fail("Generated floor has no supply-cache scene")
		return
	for index in range(60):
		if not main.TryAddItemToBackpack("Event Capacity Test %02d" % index): break
	player = main.get_node("World/Player") as Node2D
	player.global_position = cache_node.global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	if cache_node.get("IsUsed"):
		_fail("Full-pack interaction consumed the supply-cache scene")
		return
	main.RestoreSnapshot(fresh_event_snapshot)
	await process_frame
	player = main.get_node("World/Player") as Node2D
	player_health = player.get_node("Health")
	for enemy in main.get_node("World").get_children():
		if str(enemy.name).begins_with("enemy-1-"):
			enemy.set("NoticeRange", 0.0)
	for frame in range(30): await physics_frame
	var event_nodes: Array[String] = []
	for child in main.get_node("World").get_children():
		if str(child.get("Kind")) == "dungeon_event": event_nodes.append(str(child.name))
	for event_node_name in event_nodes:
		var child = main.get_node_or_null("World/" + event_node_name)
		if child == null: continue
		var event_id: String = str(child.get("MarkerId"))
		if event_id.ends_with("-cistern") or event_id.ends_with("-reliquary"):
			continue # The selectable encounters are exercised by dungeon_event_choices_smoke.
		player.global_position = child.global_position
		await physics_frame
		if event_id.ends_with("-spring"):
			player_health.Restore(player_health.MaxHealth * .5, player_health.MaxHealth)
		var hp_before_event: float = player_health.CurrentHealth
		var coins_before_event: int = int(main.CaptureSnapshot().characters[0].coins)
		var items_before_event: int = main.CaptureSnapshot().characters[0].inventory.size()
		main.InteractNearest()
		await process_frame
		if not child.get("IsUsed"):
			_fail("Interactive scene did not persist its completed state: " + event_id)
			return
		if event_id.ends_with("-spring") and player_health.CurrentHealth <= hp_before_event:
			_fail("Spring scene did not restore health")
			return
		if event_id.ends_with("-ambush"):
			var ambushers := 0
			for enemy in main.get_node("World").get_children():
				if str(enemy.name).begins_with("dungeon-ambush-"):
					ambushers += 1
					enemy.set_physics_process(false)
			if ambushers < 2:
				_fail("Alarm lever scene did not create its optional two-creature ambush")
				return
		if event_id.ends_with("-cache") and main.CaptureSnapshot().characters[0].inventory.size() != items_before_event + 1:
			_fail("Supply cache did not add one capacity-checked item")
			return
		if event_id.ends_with("-spores"):
			var snapshot_after_spores: Dictionary = main.CaptureSnapshot()
			if player_health.CurrentHealth >= hp_before_event or int(snapshot_after_spores.characters[0].coins) <= coins_before_event:
				_fail("Spore scene did not apply bounded damage and grant coins")
				return

	var first := main.get_node_or_null("World/enemy-1-0-0") as CharacterBody2D
	if first == null:
		_fail("Normal Floor 1 spawn did not create the initial rat")
		return
	var first_art := first.get_node("CreatureAnimator")
	if first_art.AssetId != "giant_rat":
		_fail("The first Floor 1 enemy must remain the giant rat")
		return
	var floor_one_roster := {}
	var footsteps: Array[Vector2] = []
	var elites := 0
	var packed := false
	var cave_trolls := 0
	for enemy in main.get_node("World").get_children():
		var id := str(enemy.name)
		if not id.begins_with("enemy-1-"): continue
		if id.ends_with("-cave_troll"): cave_trolls += 1
		if id.get_slice("-", 3).is_valid_int():
			var art := enemy.get_node_or_null("CreatureAnimator")
			if art != null: floor_one_roster[art.AssetId] = true
			for point in footsteps:
				if point.distance_to(enemy.global_position) <= 105.0: packed = true
			footsteps.append(enemy.global_position)
			if enemy.has_node("EliteIndicator"): elites += 1
	if floor_one_roster.size() < 2:
		_fail("The adjacent-growth Floor 1 must mix creature types")
		return
	if footsteps.size() < 80 or footsteps.size() > 110 or not packed or elites == 0:
		_fail("A fresh expanded Floor 1 needs 80–110 regular enemies, clustered packs and visible elites")
		return
	if cave_trolls != 1:
		_fail("The sampled Floor 1 must have one Cave Troll side encounter")
		return
	var hp_before: float = player_health.CurrentHealth
	first.set("NoticeRange", 200.0)
	player.global_position = first.global_position + Vector2(-22, 0)
	for frame in range(100):
		await physics_frame
		if player_health.CurrentHealth < hp_before: break
	if player_health.CurrentHealth >= hp_before:
		_fail("The real Floor 1 rat never landed a bite")
		return
	await process_frame
	var hurt_sprite := player.get_node("RpgMakerSprite") as AnimatedSprite2D
	if is_zero_approx(hurt_sprite.rotation) or hurt_sprite.self_modulate == Color.WHITE or main.get_node_or_null("Sound/RatBite") == null:
		_fail("Actual rat hit did not play the distinct cue and player recoil")
		return
	var output := OS.get_environment("ABYSSAL_FEEDBACK_SHOTS")
	if not output.is_empty():
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(output.path_join("rat-impact.png"))
	print("Normal Floor 1 rat landed a bite: HP ", hp_before, " -> ", player_health.CurrentHealth)

	var contact_foe: CharacterBody2D
	for enemy in main.get_node("World").get_children():
		if str(enemy.name).begins_with("enemy-1-") and enemy.has_node("ContactAura"):
			contact_foe = enemy as CharacterBody2D
			break
	if contact_foe == null:
		_fail("A selected Floor 1 creature did not receive its contact-damage aura")
		return
	for enemy in main.get_node("World").get_children():
		if str(enemy.name).begins_with("enemy-1-"):
			enemy.set("NoticeRange", 0.0)
	await physics_frame
	await physics_frame
	player_health.Restore(player_health.MaxHealth, player_health.MaxHealth)
	var hp_before_contact: float = player_health.CurrentHealth
	player.global_position = contact_foe.global_position + Vector2(-20, 0)
	for frame in range(45): await physics_frame
	if player_health.CurrentHealth >= hp_before_contact:
		_fail("Selected creature's contact aura did not damage an overlapping player")
		return
	print("Selected Floor 1 creature's contact aura damaged the overlapping player: HP ", hp_before_contact, " -> ", player_health.CurrentHealth)

	for expected_floor in range(1, 4):
		player_health = main.get_node("World/Player/Health")
		player_health.Restore(player_health.MaxHealth, player_health.MaxHealth)
		if not await _descend(main):
			_fail("Could not descend normally from Floor %d" % expected_floor)
			return
		await process_frame
		var current_floor: int = main.CurrentFloor
		for enemy in main.get_node("World").get_children():
			if not str(enemy.name).begins_with("enemy-%d-" % current_floor): continue
			var level := int(enemy.get_meta("monster_level", 0))
			if level < (current_floor - 1) * 5 + 1 or level > current_floor * 5:
				_fail("Spawned monster has incorrect level %d for floor %d" % [level, current_floor])
				return
	var guardian: CharacterBody2D
	for child in main.get_node("World").get_children():
		if str(child.name).begins_with("enemy-4-"):
			var art := child.get_node_or_null("CreatureAnimator")
			if art != null and art.AssetId == "tomb_guardian":
				guardian = child as CharacterBody2D
				break
	if guardian == null:
		_fail("Floor 4 normal spawns did not include the tomb guardian")
		return
	var guardian_art := guardian.get_node("CreatureAnimator")
	if guardian_art.AssetId != "tomb_guardian" or guardian_art.Sprite == null or guardian_art.Sprite.sprite_frames == null:
		_fail("The tomb guardian action sheet did not load")
		return
	if guardian.get("AttackPattern") != "sweeping_strike":
		_fail("Tomb guardian did not receive its distinct heavy sweep")
		return
	if guardian.get_node("Health").MaxHealth <= 62:
		_fail("Tomb guardian level-scaled HP profile was not applied")
		return
	var world := main.get_node("World")
	for child in world.get_children():
		if str(child.name).begins_with("enemy-4-") and child != guardian:
			child.set_physics_process(false)
			child.global_position += Vector2(600, 600)
	player = world.get_node("Player") as Node2D
	player_health = player.get_node("Health")
	player.global_position = guardian.global_position + Vector2(-24, 0)
	guardian.set("NoticeRange", 200.0)
	player_health.Restore(120.0, 120.0)
	var guardian_hp_before: float = player_health.CurrentHealth
	var hits := [0]
	player_health.Damaged.connect(func(_damage, _kind, source, _hp):
		if source == guardian: hits[0] += 1)
	for frame in range(120):
		await physics_frame
		if hits[0] > 0: break
	if hits[0] == 0:
		_fail("The spawned tomb guardian did not execute its heavy sweep")
		return
	print("Floor 4 tomb guardian spawn and attack passed: heavy sweep, ", guardian.get_node("Health").MaxHealth, " HP; player HP ", guardian_hp_before, " -> ", player_health.CurrentHealth)
	var legacy_floor_two: Dictionary = main.CaptureSnapshot()
	legacy_floor_two.floor = 2
	legacy_floor_two.highest_floor = max(2, int(legacy_floor_two.highest_floor))
	var floor_records: Dictionary = legacy_floor_two.floors
	floor_records["2"] = {"objective": 0, "stable": false, "generation": 0, "seed_scheme": 1,
		"generation_scheme": 1, "boss_defeated": false, "altars": [], "explored": []}
	main.RestoreSnapshot(legacy_floor_two)
	await process_frame
	var legacy_floor_two_enemies := 0
	for child in main.get_node("World").get_children():
		if str(child.name).begins_with("enemy-2-0-"): legacy_floor_two_enemies += 1
	if legacy_floor_two_enemies < 27:
		_fail("Legacy Floor 2 did not reach the requested minimum of 27 enemies")
		return
	print("Legacy Floor 2 spawned ", legacy_floor_two_enemies, " enemies (minimum 27)")
	quit(0)
