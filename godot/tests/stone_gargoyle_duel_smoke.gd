extends SceneTree

## Live Workshop regression for Stone Gargoyle's marked airborne dive.

var save_path := "/tmp/abyssal-gargoyle-%d/world.json" % OS.get_process_id()
var capture_dir := OS.get_environment("ABYSSAL_GARGOYLE_CAPTURE_DIR")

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

func _capture(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(capture_dir)
	await _settle(10)
	await RenderingServer.frame_post_draw
	var shot := root.get_texture().get_image()
	if not shot.is_empty(): shot.save_png(capture_dir.path_join(name + ".png"))

func _add_wall(world: Node, name: String, center: Vector2, heading: Vector2) -> StaticBody2D:
	var wall := StaticBody2D.new()
	wall.name = name
	wall.collision_layer = 1
	wall.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = Vector2(12, 88)
	shape.shape = rectangle
	wall.add_child(shape)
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
	var world := workshop.get_node("World")
	var door := world.get_node_or_null("WorkshopDoor_stone_gargoyle") as Node2D
	if not _check(door != null, "Workshop did not expose WorkshopDoor_stone_gargoyle"): return
	var player := world.get_node("Player") as CharacterBody2D
	player.global_position = door.global_position + Vector2(0, 26)
	await _settle()
	await _press_interact()
	await _settle(20)
	var gargoyle := workshop.get_node_or_null("World/WorkshopEnemy-stone_gargoyle") as CharacterBody2D
	if not _check(gargoyle != null, "E at WorkshopDoor_stone_gargoyle did not start the live duel"): return
	player = world.get_node("Player") as CharacterBody2D
	var hero_health := player.get_node("Health")
	var tells: Array[Vector2] = []
	var tell_durations: Array[float] = []
	var commits: Array[String] = []
	var resolutions: Array[bool] = []
	var landing_points: Array[Vector2] = []
	var dive_damage: Array[float] = []
	hero_health.Damaged.connect(func(amount: float, kind: String, source: Node, _current: float):
		if source == gargoyle and kind == "gargoyle_dive": dive_damage.append(amount)
	)
	gargoyle.TelegraphStarted.connect(func(target: Vector2, duration: float, pattern: String):
		if pattern == "gargoyle_dive":
			tells.append(target)
			tell_durations.append(duration)
	)
	gargoyle.AttackCommitted.connect(func(_direction: Vector2, pattern: String):
		if pattern == "gargoyle_dive": commits.append(pattern)
	)
	gargoyle.AttackResolved.connect(func(hit: bool, point: Vector2, pattern: String):
		if pattern == "gargoyle_dive":
			resolutions.append(hit)
			landing_points.append(point)
	)
	var initial := gargoyle.global_position
	var hero_before := float(hero_health.CurrentHealth)
	player.global_position = initial + Vector2.RIGHT * 82.0
	for _frame in 120:
		if not tells.is_empty(): break
		await physics_frame
	if not _check(tells.size() == 1 and tell_durations[0] >= .4,
		"Gargoyle did not begin a readable gargoyle_dive crouch tell"): return
	if not _check(str(gargoyle.get_node("CreatureAnimator").get("CurrentAction")) == "charge",
		"Gargoyle tell did not switch its sprite to the crouch preparation animation"): return
	var marked := tells[0]
	await _capture("01-crouch-tell")
	# The marker is committed at tell start. Move the hero away and verify the
	# incoming dive still targets the original landing circle.
	player.global_position = initial + Vector2.DOWN * 135.0
	for _frame in 60:
		if not commits.is_empty() and bool(gargoyle.get("IsGargoyleAirborne")): break
		await physics_frame
	if not _check(commits.size() == 1 and bool(gargoyle.get("IsGargoyleAirborne")),
		"Gargoyle did not take off into the committed airborne dive"): return
	for _frame in 2: await physics_frame
	if not _check(float(gargoyle.get("GargoyleFlightHeight")) > 0,
		"Gargoyle's airborne state had no visible flight height"): return
	await _capture("02-airborne")
	var airborne_health := float(hero_health.CurrentHealth)
	for _frame in 15: await physics_frame
	if not _check(float(hero_health.CurrentHealth) == airborne_health,
		"Gargoyle dealt damage while travelling in flight"): return
	# Return the hero to the fixed marked circle for the landing check.
	player.global_position = marked
	var landed := false
	for _frame in 90:
		await physics_frame
		if not bool(gargoyle.get("IsGargoyleAirborne")) and resolutions.size() >= 1:
			landed = true
			break
	if not _check(landed and resolutions.size() == 1 and resolutions[0]
		and landing_points[0].distance_to(marked) < 2.0
		and dive_damage.size() == 1
		and float(hero_health.CurrentHealth) < hero_before,
		"Committed dive did not resolve exactly once at its marked landing circle"): return
	if not _check(not bool(gargoyle.get("IsGargoyleAirborne"))
		and float(gargoyle.get("GargoyleFlightHeight")) == 0,
		"Gargoyle recovery did not return to ground level"): return
	await _capture("03-grounded-landing-recovery")
	var landing_player_x := player.global_position.x
	Input.action_press("move_right")
	for _frame in 14: await physics_frame
	Input.action_release("move_right")
	if not _check(player.global_position.x > landing_player_x + 8.0,
		"Player movement remained stuck after the Gargoyle landing"): return

	# Next dive: dodge away from the fixed circle after takeoff.
	var safe_point := gargoyle.global_position + Vector2.RIGHT * 80.0
	player.global_position = safe_point
	for _frame in 100:
		await physics_frame
		if tells.size() >= 2: break
	if not _check(tells.size() >= 2, "Gargoyle did not begin a second dive for the dodge check"): return
	var dodge_point := tells[1]
	player.global_position = dodge_point
	for _frame in 40:
		await physics_frame
		if bool(gargoyle.get("IsGargoyleAirborne")): break
	if not _check(bool(gargoyle.get("IsGargoyleAirborne")), "Second dive did not take off"): return
	for _frame in 24: await physics_frame
	var before_dodge := float(hero_health.CurrentHealth)
	Input.action_press("move_right")
	Input.action_press("dodge")
	await physics_frame
	if not _check(bool(player.get("IsInvulnerable")), "Real dodge input did not grant invulnerability during the dive"): return
	for _frame in 70:
		await physics_frame
		if resolutions.size() >= 2: break
	Input.action_release("dodge")
	Input.action_release("move_right")
	if not _check(resolutions.size() >= 2 and not resolutions[1]
		and float(hero_health.CurrentHealth) == before_dodge,
		"Dodge did not evade the marked Gargoyle landing"): return
	await _capture("04-dodged-landing")

	# Third dive: solid cover is placed between the origin and marked circle.
	player.global_position = gargoyle.global_position + Vector2.LEFT * 82.0
	for _frame in 100:
		await physics_frame
		if tells.size() >= 3: break
	if not _check(tells.size() >= 3, "Gargoyle did not begin a third dive for wall occlusion"): return
	var wall_heading := (tells[2] - gargoyle.global_position).normalized()
	var wall := _add_wall(world, "GargoyleSmokeWall", gargoyle.global_position + wall_heading * 38.0, wall_heading)
	var before_wall := float(hero_health.CurrentHealth)
	for _frame in 90:
		await physics_frame
		if resolutions.size() >= 3: break
	if not _check(resolutions.size() >= 3 and not resolutions[2]
		and landing_points[2].distance_to(tells[2]) > 3.0
		and float(hero_health.CurrentHealth) == before_wall,
		"Gargoyle landing damage was not blocked by solid cover"): return
	wall.queue_free()
	await _settle(3)
	await _capture("05-wall-blocked-landing")
	player.global_position = gargoyle.global_position + Vector2.UP * 82.0
	for _frame in 100:
		await physics_frame
		if tells.size() >= 4: break
	if not _check(tells.size() >= 4, "Gargoyle did not begin a north-facing tell for direction review"): return
	await _capture("06-north-facing-tell")
	print("PASS: Workshop door/E, crouch animation, fixed landing marker, airborne travel without damage, single landing hit, grounded recovery and escape movement, dodge evasion, and wall occlusion")
	workshop.queue_free()
	main.queue_free()
	await _settle(2)
	quit(0)
