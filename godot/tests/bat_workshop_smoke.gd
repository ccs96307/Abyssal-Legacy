extends SceneTree

## Exercises both bat variants through their actual named workshop doors.
const BAT_CASES := [
	{"id": "cave_bat", "pattern": "bat_dive", "elite": false},
	{"id": "elder_bat", "pattern": "elder_bat_dive", "elite": true},
]

var save_path := "/tmp/abyssal-bat-workshop-%d/world.json" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func _check(value: bool, message: String) -> bool:
	if value: return true
	push_error(message)
	quit(1)
	return false

func _settle(frames: int = 3) -> void:
	for _frame in frames: await process_frame

func _press_interact() -> void:
	Input.action_press("interact")
	await _settle(2)
	Input.action_release("interact")
	await _settle(4)

func _enter_workshop(main: Node) -> Node:
	var ui := main.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await _settle()
	var enter := ui.find_child("EnterWorkshop", true, false) as Button
	if not _check(enter != null and enter.is_visible_in_tree(),
		"Title settings did not expose the testing workshop"): return null
	enter.pressed.emit()
	await _settle(8)
	return main.get_node_or_null("WorkshopSession")

func _start_bat_duel(workshop: Node, bat_id: String) -> Array:
	var world: Node = workshop.get_node("World")
	var door := world.get_node_or_null("WorkshopDoor_" + bat_id) as Node2D
	if not _check(door != null, "Testing workshop is missing " + bat_id + " selection"): return []
	var player := world.get_node("Player") as CharacterBody2D
	player.global_position = door.global_position + Vector2.DOWN * 26
	await _settle(3)
	await _press_interact()
	await _settle(20)
	world = workshop.get_node("World")
	player = world.get_node("Player") as CharacterBody2D
	var enemy := world.get_node_or_null("WorkshopEnemy-" + bat_id) as CharacterBody2D
	if not _check(enemy != null, "Selecting " + bat_id + " did not launch its solo trial"): return []
	var combatants := get_nodes_in_group("damageable")
	if not _check(combatants.size() == 1 and enemy in combatants,
		bat_id + " trial contains another damageable enemy"): return []
	return [world, player, enemy]

func _place_wall(world: Node, center: Vector2, heading: Vector2) -> StaticBody2D:
	var wall := StaticBody2D.new()
	wall.name = "BatDiveTestWall"
	wall.collision_layer = 1
	wall.collision_mask = 0
	var collider := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = Vector2(142, 14)
	collider.shape = rectangle
	wall.add_child(collider)
	world.add_child(wall)
	wall.global_position = center
	wall.rotation = heading.angle()
	return wall

func _visible_frame_metrics(sprite: AnimatedSprite2D, animation: String, frame: int) -> Dictionary:
	if sprite.sprite_frames.get_frame_count(animation) <= 0: return {}
	frame = posmod(frame, sprite.sprite_frames.get_frame_count(animation))
	var texture := sprite.sprite_frames.get_frame_texture(animation, frame)
	if texture == null: return {}
	var image := texture.get_image()
	if image == null or image.is_empty(): return {}
	image.convert(Image.FORMAT_RGBA8)
	var min_x := image.get_width()
	var min_y := image.get_height()
	var max_x := -1
	var max_y := -1
	var visible_pixels := 0
	for y in image.get_height():
		for x in image.get_width():
			if image.get_pixel(x, y).a <= 0.01: continue
			visible_pixels += 1
			min_x = mini(min_x, x)
			min_y = mini(min_y, y)
			max_x = maxi(max_x, x)
			max_y = maxi(max_y, y)
	if max_x < min_x or max_y < min_y: return {}
	var scale := sprite.global_scale.abs()
	return {
		"bounds": Vector2(max_x - min_x + 1, max_y - min_y + 1) * scale,
		"area": float(visible_pixels) * scale.x * scale.y,
	}

func _exercise_variant(workshop: Node, variant: Dictionary) -> bool:
	var actors := await _start_bat_duel(workshop, variant.id)
	if not _check(actors.size() == 3, "Could not start " + variant.id + " duel"): return false
	var world: Node = actors[0]
	var player := actors[1] as CharacterBody2D
	var bat := actors[2] as CharacterBody2D
	var animator: Node = bat.get_node_or_null("CreatureAnimator")
	if not _check(animator != null and str(animator.AssetId) == variant.id,
		variant.id + " uses a different registered animation identity"): return false
	var health: Node = player.get_node("Health")
	var initial_hp := float(health.CurrentHealth)
	var telegraphs: Array[float] = []
	var warning_targets: Array[Vector2] = []
	var warning_origins: Array[Vector2] = []
	var commits: Array[Vector2] = []
	var resolutions: Array[bool] = []
	var committed_actions: Array[String] = []
	var impact_points: Array[Vector2] = []
	bat.TelegraphStarted.connect(func(target: Vector2, duration: float, pattern: String):
		if pattern == variant.pattern:
			telegraphs.append(duration)
			warning_targets.append(target)
			warning_origins.append(bat.global_position)
	)
	bat.AttackCommitted.connect(func(direction: Vector2, pattern: String):
		if pattern == variant.pattern:
			commits.append(direction)
			committed_actions.append(str(animator.CurrentAction))
	)
	bat.AttackResolved.connect(func(hit: bool, point: Vector2, pattern: String):
		if pattern == variant.pattern:
			resolutions.append(hit)
			impact_points.append(point)
	)

	for _frame in 360:
		if not resolutions.is_empty(): break
		await physics_frame
	if not _check(telegraphs.size() >= 1, variant.id + " never entered its dive windup"): return false
	var expected_tell := .96 if variant.elite else .42
	if not _check(absf(telegraphs[0] - expected_tell) <= .08,
		variant.id + " used the other bat's windup pacing"): return false
	if not _check(commits.size() >= 1 and resolutions == [true],
		variant.id + " did not complete its committed dive against a stationary target"): return false
	if not _check(committed_actions[0] == "attack",
		variant.id + " did not play its authored wing-sweep attack on dive commitment"): return false
	if not _check(float(health.CurrentHealth) < initial_hp,
		variant.id + " dive applied no damage to the player"): return false
	var hp_after_hit := float(health.CurrentHealth)

	var sprite := bat.get_node_or_null("CreatureSprite") as AnimatedSprite2D
	var player_sprite := player.get_node("RpgMakerCharacterAnimator").Sprite as AnimatedSprite2D
	if not _check(sprite != null and sprite.sprite_frames != null,
		variant.id + " has no action-sheet animation"): return false
	for direction in ["north", "south", "east", "west"]:
		for action in ["idle", "walk", "charge", "attack", "recovery", "hit", "death"]:
			if not _check(sprite.sprite_frames.has_animation(action + "_" + direction),
				variant.id + " is missing its " + direction + " " + action + " animation"): return false
	if not _check(player_sprite != null, "Testing workshop player lost its reference sprite"): return false
	var bat_metrics := _visible_frame_metrics(sprite, "idle_south", 4)
	var player_metrics := _visible_frame_metrics(player_sprite, "idle_down", 0)
	if not _check(not bat_metrics.is_empty() and not player_metrics.is_empty(),
		"Could not measure the actual visible sprite bounds"): return false
	var bat_dimensions: Vector2 = bat_metrics.bounds
	var player_dimensions: Vector2 = player_metrics.bounds
	if variant.elite:
		if not _check(bat_dimensions.x > player_dimensions.x * .8
			and float(bat_metrics.area) > float(player_metrics.area) * 1.05,
			"Elite visible silhouette is not larger than the player: bounds %s vs %s, alpha area %.1f vs %.1f" % [
				bat_dimensions, player_dimensions, bat_metrics.area, player_metrics.area]): return false
	else:
		if not _check(bat_dimensions.y < player_dimensions.y * .9
			and float(bat_metrics.area) < float(player_metrics.area) * .8,
			"Cave bat does not read smaller than the player: bounds %s vs %s, alpha area %.1f vs %.1f" % [
				bat_dimensions, player_dimensions, bat_metrics.area, player_metrics.area]): return false

	# Reset both actors near the center of the trial after the first impact. The
	# controlled second dive either tests a lateral dodge (small bat) or a newly
	# introduced terrain blocker (elite), avoiding long loops that walk to a wall.
	var test_origin := Vector2(2688, 352)
	bat.global_position = test_origin
	player.global_position = test_origin + Vector2.DOWN * 120
	for _frame in 300:
		if telegraphs.size() >= 2: break
		await physics_frame
	if not _check(telegraphs.size() >= 2, variant.id + " did not begin a second readable tell"): return false
	var warned_direction := warning_origins[1].direction_to(warning_targets[1])
	if not _check(warned_direction.length_squared() > .01, variant.id + " warned along an empty lane"): return false
	var dive_visible := false
	var wall: StaticBody2D
	var warning_midpoint := Vector2.ZERO
	if variant.elite:
		# Place a real wall across the announced lane just after the windup began.
		warning_midpoint = warning_origins[1].lerp(warning_targets[1], .54)
		wall = _place_wall(world, warning_midpoint, warned_direction)
	for _frame in 60:
		if commits.size() >= 2:
			var locked_direction := commits[1].normalized()
			if not _check(locked_direction.dot(warned_direction) >= .98,
				variant.id + " changed its committed direction after warning"): return false
			if bool(bat.IsBatDiving):
				dive_visible = true
				if not variant.elite:
					# Sidestep as soon as flight starts, after the endpoint is locked.
					player.global_position = warning_targets[1] + warned_direction.orthogonal() * 90
			break
		await physics_frame
	if not _check(commits.size() >= 2 and dive_visible,
		variant.id + " showed no readable airborne dive after the warning"): return false
	for _frame in 90:
		if resolutions.size() >= 2: break
		await physics_frame
	if variant.elite:
		if not _check(resolutions.size() == 2 and not resolutions[1],
			"Elder Bat crossed its solid terrain blocker or hit through it"): return false
		var impact_progress := warning_origins[1].distance_to(impact_points[1])
		var wall_progress := warning_origins[1].distance_to(warning_midpoint)
		if not _check(impact_progress < wall_progress,
			"Elder Bat impact point ended beyond the wall"): return false
		wall.queue_free()
	else:
		for _frame in 90:
			if resolutions.size() >= 2: break
			await physics_frame
		if not _check(resolutions.size() == 2 and not resolutions[1],
			"Cave Bat tracked the player after the committed warning lane"): return false
		if not _check(absf(float(health.CurrentHealth) - hp_after_hit) <= .01,
			"Cave Bat damaged the hero after a clean sideways dodge"): return false

	print("BAT_WORKSHOP id=", variant.id, " windup=", telegraphs[0],
		" target_hit=", resolutions[0], " followup_hit=", resolutions[1],
		" followup_mode=", "wall" if variant.elite else "sidestep",
		" visible_bounds=", bat_dimensions, " hero_bounds=", player_dimensions,
		" visible_area=", bat_metrics.area, " hero_area=", player_metrics.area)
	var exit := world.get_node("WorkshopArenaExit") as Node2D
	player.global_position = exit.global_position
	await _settle(2)
	await _press_interact()
	await _settle(18)
	if not _check(workshop.get_node_or_null("World/WorkshopEnemy-" + variant.id) == null,
		variant.id + " remained active after returning to the workshop hall"): return false
	return true

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	await _settle(4)
	var workshop := await _enter_workshop(main)
	if not _check(workshop != null, "Could not enter isolated testing workshop"): return
	for variant in BAT_CASES:
		if not await _exercise_variant(workshop, variant): return
	print("PASS: both bats are selectable solo, load dedicated four-way animation atlases, deliver their distinct dives and return cleanly")
	workshop.queue_free()
	main.queue_free()
	await _settle(4)
	quit(0)
