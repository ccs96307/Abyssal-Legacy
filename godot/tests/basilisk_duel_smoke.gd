extends SceneTree

## Live Workshop coverage for the Basilisk's committed gaze pulse.

var save_path := "/tmp/abyssal-basilisk-%d/world.json" % OS.get_process_id()
var capture_dir := OS.get_environment("ABYSSAL_BASILISK_CAPTURE_DIR")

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

func _enter_workshop(main: Node) -> Node:
	var ui := main.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await _settle()
	var enter := ui.find_child("EnterWorkshop", true, false) as Button
	if not _check(enter != null and enter.is_visible_in_tree(), "Title settings did not expose EnterWorkshop"): return null
	enter.pressed.emit()
	await _settle(8)
	return main.get_node_or_null("WorkshopSession")

func _capture(name: String, delay: int = 10) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(capture_dir)
	await _settle(delay)
	await RenderingServer.frame_post_draw
	var shot := root.get_texture().get_image()
	if not shot.is_empty(): shot.save_png(capture_dir.path_join(name + ".png"))

func _place_for_facing(player: CharacterBody2D, basilisk: CharacterBody2D, looking: bool) -> void:
	# Set up the positions before the real AI locks its gaze direction.
	basilisk.set_physics_process(false)
	player.global_position = Vector2(2688, 367)
	await _settle(6)
	var forward: Vector2 = player.GuardFacing
	basilisk.global_position = player.global_position + forward * (74.0 if looking else -74.0)
	basilisk.set_physics_process(true)

func _add_wall(world: Node, center: Vector2, heading: Vector2) -> StaticBody2D:
	var wall := StaticBody2D.new()
	wall.name = "BasiliskSmokeWall"
	wall.collision_layer = 1
	wall.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = Vector2(12, 90)
	shape.shape = rectangle
	wall.add_child(shape)
	world.add_child(wall)
	wall.global_position = center
	wall.rotation = heading.angle()
	return wall

func _wait_resolution(resolutions: Array[bool], count: int) -> void:
	for _frame in 150:
		if resolutions.size() >= count: return
		await physics_frame

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	root.add_child(main)
	await _settle(4)
	var workshop := await _enter_workshop(main)
	if not _check(workshop != null, "Could not enter isolated Workshop session"): return
	var world := workshop.get_node("World")
	var door := world.get_node_or_null("WorkshopDoor_basilisk") as Node2D
	if not _check(door != null, "Workshop did not expose WorkshopDoor_basilisk"): return
	var player := world.get_node("Player") as CharacterBody2D
	player.global_position = door.global_position + Vector2(0, 26)
	await _settle()
	await _press_interact()
	await _settle(24)
	var basilisk := workshop.get_node_or_null("World/WorkshopEnemy-basilisk") as CharacterBody2D
	if not _check(basilisk != null, "E at WorkshopDoor_basilisk did not start the live duel"): return
	player = world.get_node("Player") as CharacterBody2D
	var hero_health := player.get_node("Health")
	var tells: Array[float] = []
	var resolutions: Array[bool] = []
	var gaze_damage: Array[float] = []
	basilisk.TelegraphStarted.connect(func(_target: Vector2, duration: float, pattern: String):
		if pattern == "basilisk_gaze": tells.append(duration)
	)
	basilisk.AttackResolved.connect(func(hit: bool, _point: Vector2, pattern: String):
		if pattern == "basilisk_gaze": resolutions.append(hit)
	)
	hero_health.Damaged.connect(func(amount: float, kind: String, source: Node, _current: float):
		if source == basilisk and kind == "basilisk_gaze": gaze_damage.append(amount)
	)
	var petrification_property := "PetrificationRemaining"
	if not _check(player.get(petrification_property) != null,
		"PlayerCombatController did not expose PetrificationRemaining"): return
	await _place_for_facing(player, basilisk, true)
	var health_before := float(hero_health.CurrentHealth)
	for _frame in 120:
		if not tells.is_empty(): break
		await physics_frame
	if not _check(not tells.is_empty() and tells[0] >= .8,
		"Basilisk did not announce its readable fixed-cone gaze tell"): return
	await _capture("01-gaze-tell-facing-in")
	await _wait_resolution(resolutions, 1)
	if not _check(resolutions.size() == 1 and resolutions[0]
		and gaze_damage.size() == 1 and is_equal_approx(health_before - float(hero_health.CurrentHealth), float(basilisk.AttackDamage)),
		"Facing the Basilisk inside its cone did not take exactly one gaze hit"): return
	if not _check(bool(player.get("IsPetrified")) and float(player.get(petrification_property)) > 0,
		"Gaze hit did not apply the brief movement slow"): return
	await _capture("02-gaze-pulse-petrified", 1)
	# Check the slow through actual movement input, then verify normal speed returns.
	var baseline_start := player.global_position
	Input.action_press("move_down")
	for _frame in 12: await physics_frame
	Input.action_release("move_down")
	var slowed_distance := player.global_position.distance_to(baseline_start)
	if not _check(slowed_distance < 25.0, "Petrified movement was not visibly slowed"): return
	for _frame in 100:
		if not bool(player.get("IsPetrified")): break
		await physics_frame
	if not _check(not bool(player.get("IsPetrified")) and float(player.get(petrification_property)) <= 0,
		"Basilisk movement slow did not expire"): return
	var recovered_start := player.global_position
	Input.action_press("move_down")
	for _frame in 12: await physics_frame
	Input.action_release("move_down")
	var recovered_distance := player.global_position.distance_to(recovered_start)
	if not _check(recovered_distance > slowed_distance * 1.45,
		"Player movement remained slowed after petrification expired"): return
	await _capture("03-slow-expired")

	await _place_for_facing(player, basilisk, false)
	var health_away := float(hero_health.CurrentHealth)
	for _frame in 150:
		if resolutions.size() >= 2: break
		await physics_frame
	if not _check(resolutions.size() >= 2 and not resolutions[1]
		and float(hero_health.CurrentHealth) == health_away,
		"Basilisk gaze hit a hero facing away while still inside its cone"): return
	await _capture("04-facing-away-evades")

	await _place_for_facing(player, basilisk, true)
	for _frame in 120:
		if tells.size() >= 3: break
		await physics_frame
	if not _check(tells.size() >= 3, "Basilisk did not begin a third gaze tell for the cover check"): return
	var heading := basilisk.global_position.direction_to(player.global_position)
	var wall := _add_wall(world, basilisk.global_position + heading * 32.0, heading)
	var health_wall := float(hero_health.CurrentHealth)
	for _frame in 150:
		if resolutions.size() >= 3: break
		await physics_frame
	if not _check(resolutions.size() >= 3 and not resolutions[2]
		and float(hero_health.CurrentHealth) == health_wall,
		"Basilisk gaze passed through solid cover"): return
	wall.queue_free()
	await _settle(3)
	await _capture("05-wall-blocks-gaze")
	# Leave a committed cone before it fires. The gaze must keep its original aim.
	await _place_for_facing(player, basilisk, true)
	for _frame in 130:
		if tells.size() >= 4: break
		await physics_frame
	if not _check(tells.size() == 4, "Basilisk did not announce the fourth cone"): return
	var gaze_direction: Vector2 = basilisk.BasiliskGazeDirection
	player.global_position = basilisk.global_position + gaze_direction.orthogonal() * 80.0
	await _wait_resolution(resolutions, 4)
	if not _check(resolutions.size() == 4 and not resolutions[3]
		and basilisk.BasiliskGazeDirection.is_equal_approx(gaze_direction),
		"Committed gaze turned with the hero or landed outside its cone"): return

	print("PASS: Workshop door/E, scaled gaze hit, HUD slow and expiry, facing-away evasion, cover, and fixed cone aim")
	workshop.queue_free()
	main.queue_free()
	await _settle(2)
	quit(0)
