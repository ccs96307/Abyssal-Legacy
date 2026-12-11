extends SceneTree

## Live Workshop regression for the Giant Burrower's burrow_erupt sequence.
## Enters through Settings > Workshop and the named E door; this observes the
## same public combat telemetry and terrain collision used by gameplay.

const PATTERN := "burrow_erupt"
const DOOR := "WorkshopDoor_giant_burrower"
const ACTOR := "WorkshopEnemy-giant_burrower"

var save_path := "/tmp/abyssal-burrower-%d/world.json" % OS.get_process_id()
var capture_dir := OS.get_environment("ABYSSAL_BURROWER_CAPTURE_DIR")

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

func _enter_burrower(workshop: Node) -> Array:
	var world: Node = workshop.get_node("World")
	var door := world.get_node_or_null(DOOR) as Node2D
	if not _check(door != null, "Workshop did not expose %s" % DOOR): return []
	var player := world.get_node("Player") as CharacterBody2D
	player.global_position = door.global_position + Vector2.DOWN * 26.0
	await _settle(4)
	await _press_interact()
	await _settle(18)
	world = workshop.get_node("World")
	player = world.get_node("Player") as CharacterBody2D
	var burrower := world.get_node_or_null(ACTOR) as CharacterBody2D
	if not _check(burrower != null,
		"E at %s did not start the live Burrower duel" % DOOR): return []
	return [world, player, burrower]

func _wait_for_tells(tells: Array, count: int, limit: int = 240) -> bool:
	for _frame in limit:
		if tells.size() >= count: return true
		await physics_frame
	return false

func _aim_at(main: Node, point: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = main.get_canvas_transform() * point
	motion.global_position = motion.position
	root.push_input(motion, true)
	await physics_frame

func _attack(main: Node, workshop: Node, target: Node2D) -> void:
	var player := workshop.get_node("World/Player") as CharacterBody2D
	player.global_position = target.global_position + Vector2(42, 10)
	var point := target.global_position + Vector2.UP * 42.0
	await _aim_at(main, point)
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.position = main.get_canvas_transform() * point
	click.global_position = click.position
	click.pressed = true
	root.push_input(click, true)
	await _settle(2)
	click.pressed = false
	root.push_input(click, true)
	await _settle(38)

func _add_wall(world: Node, center: Vector2, heading: Vector2) -> StaticBody2D:
	var wall := StaticBody2D.new()
	wall.name = "BurrowerSmokeWall"
	wall.collision_layer = 1
	wall.collision_mask = 0
	var collider := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	# Wall spans the direction across the attack path.
	# Thin collision thickness leaves the narrow legal gap between the two
	# eruption footprints intact, while still blocking the center-to-center ray.
	rectangle.size = Vector2(156, 2)
	collider.shape = rectangle
	wall.add_child(collider)
	world.add_child(wall)
	wall.global_position = center
	wall.rotation = heading.angle() + PI * 0.5
	return wall

func _run() -> void:
	# The assertions below are completed once the combat implementation lands;
	# keep this entry path stable so the test always exercises the real Workshop.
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
	var duel = await _enter_burrower(workshop)
	if not _check(duel.size() == 3, "Could not start Burrower duel through its door"): return
	var player := duel[1] as CharacterBody2D
	var burrower := duel[2] as CharacterBody2D
	var hero_health: Node = player.get_node("Health")
	var tells: Array[Vector2] = []
	var tell_durations: Array[float] = []
	var eruptions: Array[Vector2] = []
	var eruption_indices: Array[int] = []
	var resolutions: Array[bool] = []
	var impact_points: Array[Vector2] = []
	var damage: Array[float] = []
	burrower.TelegraphStarted.connect(func(point: Vector2, duration: float, pattern: String):
		if pattern == PATTERN:
			tells.append(point)
			tell_durations.append(duration)
	)
	burrower.BurrowerErupted.connect(func(point: Vector2, index: int):
		eruptions.append(point)
		eruption_indices.append(index)
	)
	burrower.AttackResolved.connect(func(hit: bool, point: Vector2, pattern: String):
		if pattern == PATTERN:
			resolutions.append(hit)
			impact_points.append(point)
	)
	hero_health.Damaged.connect(func(amount: float, kind: String, source: Node, _current: float):
		if source == burrower and amount > 0 and kind == PATTERN: damage.append(amount)
	)
	if not _check(await _wait_for_tells(tells, 1),
		"Giant Burrower did not telegraph burrow_erupt"): return
	if not _check(tell_durations[0] >= .76 and tell_durations[0] <= .80,
		"burrow_erupt did not provide the expected ~0.78 second tell"): return
	var lanes: Array[Vector2] = []
	var first_count := int(burrower.get("BurrowerLaneCount"))
	if not _check(first_count >= 1 and first_count <= 3,
		"Burrower did not expose one to three legal eruption discs"): return
	for i in first_count: lanes.append(burrower.call("GetBurrowerLanePoint", i))
	for i in range(1, lanes.size()):
		if not _check(lanes[i].distance_to(lanes[i - 1]) >= 40.0,
			"Telegraphed eruption discs were not separated"): return
	await _capture("01-first-tell")

	# Pass 1: leave the fixed lane before the committed eruptions. No target
	# correction should bend any mark toward the player's new position.
	var lane_heading := (lanes[0] - burrower.global_position).normalized()
	player.global_position += lane_heading.orthogonal() * 58.0
	var first_resolved := resolutions.size()
	for _frame in 120:
		if resolutions.size() > first_resolved: break
		await physics_frame
	if not _check(eruptions.size() == first_count,
		"Burrower did not erupt once per advertised disc"): return
	for i in eruptions.size():
		if not _check(eruption_indices[i] == i and eruptions[i].distance_to(lanes[i]) < 2.0,
			"Burrower eruption order or locked center changed during the cast"): return
	if not _check(resolutions.size() == 1 and resolutions[0] == false and damage.is_empty(),
		"A clean perpendicular sidestep did not evade the fixed eruption lane"): return
	await _capture("02-sidestep-eruptions")

	# Pass 2: use the real Space dodge with the hero in a marked disc. Hold the
	# hero at the center while invulnerable to isolate i-frames from sidestepping.
	if not _check(await _wait_for_tells(tells, 2), "Burrower did not begin a second cast"): return
	var dodge_lanes: Array[Vector2] = []
	for i in int(burrower.get("BurrowerLaneCount")):
		dodge_lanes.append(burrower.call("GetBurrowerLanePoint", i))
	if not _check(dodge_lanes.size() >= 2, "Second cast needs two discs to time an i-frame roll"): return
	# Stand on the second disc. The first burst is safely outside the damage
	# radius; roll just before burst 2 while remaining inside that marked radius.
	player.global_position = dodge_lanes[1]
	var invulnerability_seen := false
	for _frame in 100:
		if bool(burrower.get("IsBurrowerUnderground")) and int(burrower.get("BurrowerPulseIndex")) == 0 \
			and float(burrower.get("BurrowerEruptionProgress")) >= .72:
			Input.action_press("move_right")
			Input.action_press("dodge")
			await physics_frame
			Input.action_release("dodge")
			Input.action_release("move_right")
			invulnerability_seen = bool(player.get("IsInvulnerable"))
			if invulnerability_seen: player.global_position = dodge_lanes[1]
			break
		await physics_frame
	if not _check(invulnerability_seen, "Space roll did not expose an invulnerable frame before eruption"): return
	var second_resolved := resolutions.size()
	for _frame in 120:
		if resolutions.size() > second_resolved: break
		await physics_frame
	if not _check(resolutions.size() == 2 and not resolutions[1] and damage.is_empty(),
		"Space-roll i-frames did not prevent damage inside the eruption disc"): return
	await _capture("03-space-roll-iframe")

	# Pass 3: move into each successive marked circle just before it erupts.
	# Even deliberate multi-disc exposure must produce at most one hit per cast.
	if not _check(await _wait_for_tells(tells, 3), "Burrower did not begin a third cast"): return
	var hit_lanes: Array[Vector2] = []
	for i in int(burrower.get("BurrowerLaneCount")):
		hit_lanes.append(burrower.call("GetBurrowerLanePoint", i))
	if not _check(not hit_lanes.is_empty(), "Third cast had no legal marked disc"): return
	player.global_position = hit_lanes[0]
	var before_hits := damage.size()
	var before_eruptions := eruptions.size()
	var pulse_count := hit_lanes.size()
	for _frame in 150:
		var index := int(burrower.get("BurrowerPulseIndex"))
		var progress := float(burrower.get("BurrowerEruptionProgress"))
		if index >= 0 and index + 1 < pulse_count and progress >= .82:
			player.global_position = hit_lanes[index + 1]
		if resolutions.size() >= 3: break
		await physics_frame
	var third_eruptions := eruptions.size() - before_eruptions
	if not _check(third_eruptions == pulse_count,
		"Third cast did not resolve every lane disc before its one-hit assertion"): return
	if not _check(damage.size() - before_hits == 1,
		"Standing in each eruption disc did not produce exactly one hit for the cast"): return
	if not _check(resolutions.size() == 3 and resolutions[2] == (damage.size() > before_hits),
		"AttackResolved did not match whether the cast connected"): return
	await _capture("04-one-hit-per-cast")

	# Pass 4: add a wall between discs 1 and 2 after the dive starts. The first
	# disc is still legal; every subsequent eruption must be clipped, and the
	# worm must return above ground at the last safe point with collision restored.
	var fourth_eruptions := eruptions.size()
	if not _check(await _wait_for_tells(tells, 4), "Burrower did not begin a fourth cast"): return
	var wall_lanes: Array[Vector2] = []
	for i in int(burrower.get("BurrowerLaneCount")):
		wall_lanes.append(burrower.call("GetBurrowerLanePoint", i))
	if not _check(wall_lanes.size() >= 2, "Wall test requires at least two legal lane discs"): return
	var origin := burrower.global_position
	var heading := (wall_lanes[1] - wall_lanes[0]).normalized()
	var wall: StaticBody2D
	for _frame in 100:
		var pulse := int(burrower.get("BurrowerPulseIndex"))
		if bool(burrower.get("IsBurrowerUnderground")) and (pulse == -1 \
			or pulse == 0 and float(burrower.get("BurrowerEruptionProgress")) < .65):
			wall = _add_wall(duel[0], wall_lanes[0].lerp(wall_lanes[1], .5), heading)
			break
		await physics_frame
	if not _check(wall != null, "Burrower never entered its underground phase for wall occlusion"): return
	var fourth_resolved := resolutions.size()
	for _frame in 120:
		if resolutions.size() > fourth_resolved: break
		await physics_frame
	if not _check(eruptions.size() - fourth_eruptions == 1,
		"Wall did not truncate the sequence after the first safe eruption"): return
	var resolved_point: Vector2 = impact_points.back()
	if not _check(resolved_point.distance_to(wall_lanes[0]) < 3.0
		and burrower.global_position.distance_to(wall_lanes[0]) < 3.0,
		"Burrower did not legally emerge at the final reachable point"): return
	if not _check(not bool(burrower.get("IsBurrowerUnderground"))
		and burrower.collision_layer > 0
		and burrower.collision_mask > 0
		and burrower.is_in_group("damageable")
		and burrower.get_node_or_null("Health") != null,
		"Burrower did not restore collider and targetability after resurfacing"): return
	await _capture("05-wall-truncation-safe-emergence")
	wall.queue_free()
	await _settle(2)
	var target_health: Node = burrower.get_node("Health")
	var attack_damage: Array[float] = []
	target_health.Damaged.connect(func(amount: float, _kind: String, source: Node, _current: float):
		if source == player and amount > 0: attack_damage.append(amount)
	)
	await _attack(main, workshop, burrower)
	if not _check(not attack_damage.is_empty(),
		"Resurfaced Burrower could not be hit by the player's real sword during recovery"): return
	await _capture("06-counterattack-recovery")
	print("PASS: Workshop E door; fixed separated discs; sidestep; Space i-frames; one hit maximum; wall truncation; legal resurfacing and restored targetability")
	workshop.queue_free()
	main.queue_free()
	await _settle(4)
	quit(0)
