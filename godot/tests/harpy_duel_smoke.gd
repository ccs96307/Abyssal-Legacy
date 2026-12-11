extends SceneTree

## Live Workshop regression for the Harpy's returning feather lane.
## The checks intentionally enter through the actual Settings > Workshop door
## and E interaction; the remainder will observe the combatant's public flight
## telemetry so that the tests exercise the same projectile as gameplay.

const HARPY_PATTERN := "harpy_feather"
const HARPY_DOOR := "WorkshopDoor_harpy"
const HARPY_ACTOR := "WorkshopEnemy-harpy"

var save_path := "/tmp/abyssal-harpy-%d/world.json" % OS.get_process_id()
var capture_dir := OS.get_environment("ABYSSAL_HARPY_CAPTURE_DIR")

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
	await _settle(3)

func _capture(name: String, delay: int = 8) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(capture_dir)
	await _settle(delay)
	await RenderingServer.frame_post_draw
	var shot := root.get_texture().get_image()
	if not shot.is_empty(): shot.save_png(capture_dir.path_join(name + ".png"))

func _enter_workshop(main: Node) -> Node:
	var ui := main.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await _settle()
	var enter := ui.find_child("EnterWorkshop", true, false) as Button
	if not _check(enter != null and enter.is_visible_in_tree(),
		"Title Settings did not expose EnterWorkshop"): return null
	enter.pressed.emit()
	await _settle(8)
	return main.get_node_or_null("WorkshopSession")

func _enter_harpy(workshop: Node) -> Array:
	var world: Node = workshop.get_node("World")
	var door := world.get_node_or_null(HARPY_DOOR) as Node2D
	if not _check(door != null, "Workshop did not expose %s" % HARPY_DOOR): return []
	var player := world.get_node("Player") as CharacterBody2D
	player.global_position = door.global_position + Vector2.DOWN * 26.0
	await _settle(4)
	await _press_interact()
	await _settle(18)
	# Starting a duel may rebuild the workshop world; reacquire its live nodes
	# after the E command instead of retaining the lobby actors.
	world = workshop.get_node("World")
	player = world.get_node("Player") as CharacterBody2D
	var harpy := world.get_node_or_null(HARPY_ACTOR) as CharacterBody2D
	if not _check(harpy != null,
		"E at %s did not start the live Harpy duel" % HARPY_DOOR): return []
	return [world, player, harpy]

func _wait_for_tell(tells: Array[float], count: int, limit: int = 180) -> bool:
	for _frame in limit:
		if tells.size() >= count: return true
		await physics_frame
	return false

func _place_wall(world: Node, center: Vector2, heading: Vector2) -> StaticBody2D:
	var wall := StaticBody2D.new()
	wall.name = "HarpyTestWall"
	wall.collision_layer = 1
	wall.collision_mask = 0
	var collider := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = Vector2(12, 104)
	collider.shape = rectangle
	wall.add_child(collider)
	world.add_child(wall)
	wall.global_position = center
	wall.rotation = heading.angle()
	return wall

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	root.add_child(main)
	await _settle(4)
	var workshop := await _enter_workshop(main)
	if not _check(workshop != null, "Could not enter isolated Workshop session"): return
	var duel = await _enter_harpy(workshop)
	if not _check(duel.size() == 3, "Could not start Harpy duel through its door"): return
	var player := duel[1] as CharacterBody2D
	var harpy := duel[2] as CharacterBody2D
	var hero_health: Node = player.get_node("Health")
	var tells: Array[float] = []
	var commits: Array[String] = []
	var resolutions: Array[bool] = []
	var impact_points: Array[Vector2] = []
	var damage: Array[float] = []
	var damage_leg: Array[int] = []
	harpy.TelegraphStarted.connect(func(_target: Vector2, duration: float, pattern: String):
		if pattern == HARPY_PATTERN:
			tells.append(duration)
	)
	harpy.AttackCommitted.connect(func(_direction: Vector2, pattern: String):
		if pattern == HARPY_PATTERN: commits.append(pattern)
	)
	harpy.AttackResolved.connect(func(hit: bool, point: Vector2, pattern: String):
		if pattern == HARPY_PATTERN:
			resolutions.append(hit)
			impact_points.append(point)
	)
	hero_health.Damaged.connect(func(amount: float, kind: String, source: Node, _current: float):
		if source == harpy and amount > 0 and kind == HARPY_PATTERN:
			damage.append(amount)
			var live_feather: Node2D = duel[0].get_node_or_null("HarpyFeather") as Node2D
			damage_leg.append(int(live_feather.get("Leg")) if live_feather != null else -1)
	)
	# Pass 1: dodge out of the locked straight lane; the curved return can still
	# catch the player if they move into its track. Record both legs against the
	# shared path contract and deliver exactly one hit while the blade is returning.
	player.global_position = harpy.global_position + Vector2.RIGHT * 100.0
	if not _check(await _wait_for_tell(tells, 1), "Harpy did not start its first feather tell"): return
	if not _check(tells[0] >= .68 and tells[0] <= .78,
		"harpy_feather tell duration was not approximately 0.72 seconds"): return
	await _capture("01-fore-tell")
	var expected_origin: Vector2 = harpy.HarpyFeatherOrigin
	var expected_direction: Vector2 = harpy.HarpyFeatherDirection.normalized()
	var lane_length: float = harpy.HarpyFeatherWorldLength
	var lane_offset: float = harpy.HarpyFeatherWorldSideOffset
	var moved_off_outbound := false
	var sampled_outbound := false
	var sampled_return := false
	var return_hit := false
	var captured_return_hit := false
	for _frame in 180:
		var feather: Node2D = duel[0].get_node_or_null("HarpyFeather") as Node2D
		if feather != null:
			var progress := float(feather.get("LegProgress"))
			var leg := int(feather.get("Leg"))
			if leg == 0 and not moved_off_outbound:
				# Leave the locked straight trail as soon as the feather launches;
				# avoid taking the outbound hit before exercising the curved return.
				player.global_position = harpy.global_position + Vector2.UP * 92.0
				moved_off_outbound = true
			if leg == 0 and progress >= .43 and progress <= .57:
				var expected := expected_origin + expected_direction * lane_length * progress
				if not _check((feather as Node2D).global_position.distance_to(expected) <= 5.0,
					"Outbound feather did not follow its locked straight lane"): return
				sampled_outbound = true
				await _capture("02-outbound-flight", 1)
			if leg == 1 and progress >= .36 and progress <= .44 and not sampled_return:
				var expected_return := expected_origin + expected_direction * lane_length * (1.0 - progress) \
					+ expected_direction.orthogonal() * sin(PI * progress) * lane_offset
				if not _check((feather as Node2D).global_position.distance_to(expected_return) <= 5.0,
					"Return feather did not follow the fixed curved return lane"): return
				sampled_return = true
				await _capture("03-return-lane", 1)
			if leg == 1 and progress >= .47 and progress <= .53 and not return_hit:
				player.global_position = (feather as Node2D).global_position
				return_hit = true
		if return_hit and damage.size() == 1 and not captured_return_hit:
			captured_return_hit = true
			await _capture("04-return-hit", 1)
		if not resolutions.is_empty(): break
		await physics_frame
	if not _check(sampled_outbound and sampled_return,
		"Did not observe both the straight outbound and curved return flight legs"): return
	if not _check(resolutions == [true] and damage.size() == 1 and damage_leg == [1],
		"Returning feather did not produce exactly one return-leg hit"): return
	var direct_hit_hp := float(hero_health.CurrentHealth)
	for _frame in 20: await physics_frame
	if not _check(float(hero_health.CurrentHealth) == direct_hit_hp and damage.size() == 1,
		"One returning feather applied more than one hit"): return

	# Pass 2: start a real Space roll as the outbound feather is approaching. The
	# built-in i-frames must suppress its damage, even though the lane is crossed.
	player.global_position = harpy.global_position + Vector2.RIGHT * 82.0
	if not _check(await _wait_for_tell(tells, 2), "Harpy did not start the second tell"): return
	var invulnerability_seen := false
	var second_resolved := resolutions.size()
	for _frame in 160:
		var feather: Node2D = duel[0].get_node_or_null("HarpyFeather") as Node2D
		if feather != null and int(feather.get("Leg")) == 0:
			if not bool(player.IsDodging):
				# Roll toward the incoming feather so the test proves i-frames rather
				# than relying on sideways movement alone to escape its hit radius.
				Input.action_press("move_left")
				Input.action_press("dodge")
				await physics_frame
				Input.action_release("dodge")
				Input.action_release("move_left")
			if bool(player.IsInvulnerable): invulnerability_seen = true
		if resolutions.size() > second_resolved: break
		await physics_frame
	if not _check(invulnerability_seen and resolutions.size() == 2 and resolutions[1] == false
		and damage.size() == 1,
		"Space-roll i-frames did not evade the outbound feather without damage"): return
	await _capture("05-roll-evade")

	# Pass 3: insert real collision geometry during the tell. The feather must
	# stop on its first wall ray and resolve miss before crossing into the player.
	player.global_position = harpy.global_position + Vector2.RIGHT * 120.0
	if not _check(await _wait_for_tell(tells, 3), "Harpy did not start the third tell"): return
	var wall_origin: Vector2 = harpy.HarpyFeatherOrigin
	var wall_direction: Vector2 = harpy.HarpyFeatherDirection.normalized()
	var wall := _place_wall(duel[0], wall_origin + wall_direction * 76.0, wall_direction)
	var third_resolved := resolutions.size()
	for _frame in 100:
		if resolutions.size() > third_resolved: break
		await physics_frame
	if not _check(resolutions.size() == 3 and resolutions[2] == false and damage.size() == 1
		and impact_points.size() == 3 and impact_points[2].distance_to(wall_origin) < 105.0,
		"Wall did not clip the Harpy feather before it reached the player"): return
	wall.queue_free()
	await _capture("06-wall-clip")
	print("PASS: real Workshop E door; readable 0.72s tell; straight outbound and fixed curved return; one return hit; Space i-frames; wall clipping")
	workshop.queue_free()
	main.queue_free()
	await _settle(4)
	quit(0)
