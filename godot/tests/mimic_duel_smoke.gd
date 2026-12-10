extends SceneTree

## Focused live Workshop regression for the Mimic chest encounter.
## Exercises the real door/E flow and the real EnemyCombatant charge loop.

var save_path := "/tmp/abyssal-mimic-smoke-%d/world.json" % OS.get_process_id()
var capture_dir := OS.get_environment("ABYSSAL_MIMIC_CAPTURE_DIR")

func _initialize() -> void:
	call_deferred("_run")

func _check(value: bool, message: String) -> bool:
	if value: return true
	push_error(message)
	quit(1)
	return false

func _settle(frames: int = 3) -> void:
	for _frame in frames: await process_frame

func _press_interact(main: Node) -> void:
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
	await _settle(12)
	await RenderingServer.frame_post_draw
	var shot := root.get_texture().get_image()
	if not shot.is_empty(): shot.save_png(capture_dir.path_join(name + ".png"))

func _attack_nearest(main: Node, mimic: Node2D) -> void:
	var aim := InputEventMouseMotion.new()
	aim.position = main.get_canvas_transform() * mimic.global_position
	Input.parse_input_event(aim)
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.position = main.get_canvas_transform() * mimic.global_position
	click.pressed = true
	root.push_input(click, true)
	await physics_frame
	click = click.duplicate()
	click.pressed = false
	root.push_input(click, true)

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
	if not _check(workshop != null, "Could not enter the isolated Workshop session"): return
	var hall := workshop.get_node("World")
	var door := hall.get_node_or_null("WorkshopDoor_mimic") as Node2D
	if not _check(door != null, "Workshop did not expose WorkshopDoor_mimic"): return
	var player := hall.get_node("Player") as CharacterBody2D
	player.global_position = door.global_position + Vector2(0, 26)
	await _settle()
	await _press_interact(workshop)
	await _settle(24)
	var mimic := workshop.get_node_or_null("World/WorkshopEnemy-mimic") as CharacterBody2D
	if not _check(mimic != null, "E at WorkshopDoor_mimic did not enter the live Mimic duel"): return
	player = workshop.get_node("World/Player") as CharacterBody2D
	var health := mimic.get_node("Health")
	var telegraphs: Array[String] = []
	var commits: Array[Vector2] = []
	var resolutions: Array[bool] = []
	mimic.TelegraphStarted.connect(func(_target: Vector2, _duration: float, pattern: String): telegraphs.append(pattern))
	mimic.AttackCommitted.connect(func(direction: Vector2, _pattern: String): commits.append(direction))
	mimic.AttackResolved.connect(func(hit: bool, _point: Vector2, _pattern: String): resolutions.append(hit))
	var initial := mimic.global_position
	player.global_position = initial + Vector2(0, 160)
	await _settle(60)
	if not _check(bool(mimic.get("IsDormantMimic")) and telegraphs.is_empty()
		and mimic.global_position.distance_to(initial) < 1.0,
		"Dormant Mimic acquired or pursued a distant player"): return

	# Real E interaction inside the chest's reach wakes it and begins the readable tell.
	player.global_position = mimic.global_position + Vector2.RIGHT * 37.0
	await _settle()
	await _press_interact(workshop)
	await _settle(2)
	if not _check(not bool(mimic.get("IsDormantMimic")) and telegraphs.size() == 1
		and telegraphs[0] == "mimic_lunge",
		"E did not awaken the chest into its dedicated mimic_lunge tell"): return
	player.global_position = mimic.global_position + Vector2.RIGHT * 100.0
	for _frame in 20: await physics_frame
	await _capture("mimic-tell")

	# Move the target after the tell; the committed heading must remain fixed.
	var heading: Vector2 = (player.global_position - mimic.global_position).normalized()
	var wall := StaticBody2D.new()
	wall.name = "MimicSmokeWall"
	wall.collision_layer = 1
	wall.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = Vector2(12, 92)
	shape.shape = rectangle
	wall.add_child(shape)
	workshop.get_node("World").add_child(wall)
	wall.global_position = mimic.global_position + heading * 44.0
	wall.rotation = heading.angle()
	await physics_frame
	player.global_position = mimic.global_position + Vector2.DOWN * 130.0
	var start := mimic.global_position
	for _frame in 120:
		await physics_frame
		if not commits.is_empty() and int(mimic.get("MimicPhase")) == 5: break
	if not _check(not commits.is_empty() and commits[0].dot(heading) > 0.94,
		"Mimic did not commit along its direction locked at the tell"): return
	var traveled := (mimic.global_position - start).dot(heading)
	if not _check(traveled > 5.0 and traveled < 52.0,
		"Mimic lunge did not stop against the blocking wall (travel %.1f)" % traveled): return
	if not _check(is_equal_approx(float(health.get("DamageTakenMultiplier")), 1.8),
		"Mimic recovery did not expose its increased damage multiplier (value %s, phase %s)" % [str(health.get("DamageTakenMultiplier")), str(mimic.get("MimicPhase"))]): return
	await _capture("mimic-recovery")
	wall.queue_free()
	await _settle(2)

	# A real sword input against the recovering chest must consume the 1.8x multiplier.
	player.global_position = mimic.global_position + Vector2.LEFT * 35.0
	var applied_hits: Array[float] = []
	player.AttackHit.connect(func(target: Node2D, damage: float, _point: Vector2):
		if target == mimic: applied_hits.append(damage))
	await _attack_nearest(workshop, mimic)
	for _frame in 28: await physics_frame
	if not _check(not applied_hits.is_empty() and applied_hits[0] >= float(player.get("AttackDamage")) * 1.7,
		"A real player strike during Mimic recovery did not deal the increased damage"): return
	await _capture("mimic-vulnerable-hit")

	# The following lunge is aimed at the player; a timed dodge through its path must evade it.
	while float(health.get("DamageTakenMultiplier")) > 1.0: await physics_frame
	player.global_position = mimic.global_position + heading * 32.0
	var hero_health := player.get_node("Health")
	var hero_before: float = hero_health.get("CurrentHealth")
	for _frame in 90:
		if telegraphs.size() >= 2: break
		await physics_frame
	if not _check(telegraphs.size() >= 2, "Mimic did not begin a second lunge for the dodge check"): return
	for _frame in 40: await physics_frame
	Input.action_press("dodge")
	await physics_frame
	if not _check(bool(player.get("IsInvulnerable")), "Player dodge was not invulnerable before Mimic impact"): return
	for _frame in 18: await physics_frame
	Input.action_release("dodge")
	if not _check(hero_health.get("CurrentHealth") == hero_before,
		"Mimic lunge hit the player during the dodge invulnerability window"): return

	# Leave the next lunge in the player's straight path and verify its real damage.
	while float(health.get("DamageTakenMultiplier")) > 1.0: await physics_frame
	player.global_position = mimic.global_position + heading * 32.0
	var before_straight_hit: float = hero_health.get("CurrentHealth")
	for _frame in 90:
		if telegraphs.size() >= 3: break
		await physics_frame
	if not _check(telegraphs.size() >= 3, "Mimic did not begin a straight lunge for the damage check"): return
	for _frame in 80:
		if resolutions.size() >= 3: break
		await physics_frame
	if not _check(resolutions.size() >= 3 and resolutions[2]
		and hero_health.get("CurrentHealth") < before_straight_hit,
		"A straight Mimic lunge did not deal live damage to the player"): return
	print("PASS: Workshop door/E, dormant idle, tell, locked lunge, wall collision, 1.8x recovery hit, dodge evasion, and live lunge damage")
	workshop.queue_free()
	main.queue_free()
	await _settle(2)
	quit(0)
