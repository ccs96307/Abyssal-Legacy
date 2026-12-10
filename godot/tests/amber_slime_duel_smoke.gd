extends SceneTree

## Live Workshop regression for the amber slime's expanding annulus cast.
## Keeps the real player input, arena physics, LOS and enemy combat loop active.

var save_path := "/tmp/abyssal-amber-slime-%d/world.json" % OS.get_process_id()
var capture_dir := OS.get_environment("ABYSSAL_AMBER_SLIME_CAPTURE_DIR")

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
	await _settle(12)
	await RenderingServer.frame_post_draw
	var shot := root.get_texture().get_image()
	if not shot.is_empty(): shot.save_png(capture_dir.path_join(name + ".png"))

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
	var hall := workshop.get_node("World")
	var door := hall.get_node_or_null("WorkshopDoor_amber_slime") as Node2D
	if not _check(door != null, "Workshop did not expose WorkshopDoor_amber_slime"): return
	var player := hall.get_node("Player") as CharacterBody2D
	player.global_position = door.global_position + Vector2(0, 26)
	await _settle()
	await _press_interact()
	await _settle(24)
	var slime := workshop.get_node_or_null("World/WorkshopEnemy-amber_slime") as CharacterBody2D
	if not _check(slime != null, "E at WorkshopDoor_amber_slime did not start the live duel"): return
	player = hall.get_node("Player") as CharacterBody2D
	var hero_health := player.get_node("Health")
	var slime_health := slime.get_node("Health")
	var tells: Array[float] = []
	var commits: Array[String] = []
	var resolutions: Array[bool] = []
	var ring_damage: Array[float] = []
	hero_health.Damaged.connect(func(amount: float, kind: String, source: Node, _current: float):
		if source == slime and kind == "amber_ripple": ring_damage.append(amount)
	)
	slime.TelegraphStarted.connect(func(_target: Vector2, duration: float, pattern: String):
		if pattern == "amber_ripple": tells.append(duration)
	)
	slime.AttackCommitted.connect(func(_direction: Vector2, pattern: String):
		if pattern == "amber_ripple": commits.append(pattern)
	)
	slime.AttackResolved.connect(func(hit: bool, _point: Vector2, pattern: String):
		if pattern == "amber_ripple": resolutions.append(hit)
	)
	var center := slime.global_position
	var enemy_health_before := float(slime_health.CurrentHealth)
	# Stand near the outer edge of the ring. The windup must not damage a disk
	# around the slime; damage should arrive only when the expanding band reaches us.
	player.global_position = center + Vector2.RIGHT * 40.0
	await _settle(6)
	var hero_before := float(hero_health.CurrentHealth)
	var origin_before := slime.global_position
	# There is a full windup, and the inner radius is still well inside this
	# position. Confirm the cast does not resolve as an immediate radial disk.
	for _frame in 30: await physics_frame
	if not _check(float(hero_health.CurrentHealth) == hero_before,
		"Amber slime dealt immediate damage before its expanding ring reached the player"): return
	for _frame in 40:
		if commits.size() >= 1: break
		await physics_frame
	if not _check(commits.size() >= 1, "Amber slime did not commit its first expanding wave"): return
	await _capture("01-active-annulus")
	for _frame in 120:
		await physics_frame
		if not commits.is_empty() and resolutions.size() >= 1: break
	if not _check(tells.size() >= 1 and tells[0] >= 0.75 and commits.size() >= 1,
		"Amber slime did not emit its readable amber_ripple windup and commit"): return
	if not _check(resolutions.size() >= 1 and resolutions[0]
		and float(hero_health.CurrentHealth) < hero_before,
		"The expanding amber ring did not hit the player at its delayed outer radius"): return
	if not _check(ring_damage.size() == 1,
		"A single amber cast applied more than one hit to the player"): return
	if not _check(origin_before.distance_to(slime.global_position) < 2.0,
		"Amber slime moved during its stationary annulus attack"): return
	if not _check(float(slime_health.CurrentHealth) == enemy_health_before,
		"The ring damaged its caster"): return
	await _capture("02-delayed-annulus-hit")

	# For the next real cast, leave the marked center with directional movement
	# after the tell. The outer edge should pass behind the retreating player.
	while resolutions.size() < 1: await physics_frame
	for _frame in 90:
		await physics_frame
		if tells.size() >= 2: break
	if not _check(tells.size() >= 2, "Amber slime did not begin its second cast"): return
	var retreat_start := player.global_position
	Input.action_press("move_right")
	for _frame in 34: await physics_frame
	Input.action_release("move_right")
	await _settle(4)
	var retreat_end := player.global_position
	if not _check(retreat_end.x > retreat_start.x + 24.0,
		"Directional retreat input did not move the player away from the ring"): return
	var before_retreat_resolve := float(hero_health.CurrentHealth)
	for _frame in 90:
		if resolutions.size() >= 2: break
		await physics_frame
	if not _check(resolutions.size() >= 2 and not resolutions[1]
		and float(hero_health.CurrentHealth) == before_retreat_resolve,
		"The annulus hit after the player retreated beyond its outer edge"): return
	await _capture("03-retreated-from-annulus")

	# Dodge inward across the next active wave. The ring must honor the real
	# player's short invulnerability window while the player crosses it.
	player.global_position = slime.global_position + Vector2.RIGHT * 40.0
	await _settle(3)
	for _frame in 90:
		await physics_frame
		if tells.size() >= 3: break
	if not _check(tells.size() >= 3, "Amber slime did not begin its third cast"): return
	for _frame in 90:
		await physics_frame
		if commits.size() >= 3: break
	if not _check(commits.size() >= 3, "Amber slime did not commit its third cast"): return
	var before_dodge_cast := float(hero_health.CurrentHealth)
	var damage_count_before_dodge := ring_damage.size()
	Input.action_press("move_left")
	Input.action_press("dodge")
	await physics_frame
	if not _check(bool(player.get("IsInvulnerable")), "Real dodge input did not grant invulnerability during the annulus"): return
	await _capture("04-inward-dodge")
	for _frame in 90:
		if resolutions.size() >= 3: break
		await physics_frame
	Input.action_release("dodge")
	Input.action_release("move_left")
	if not _check(resolutions.size() >= 3 and not resolutions[2]
		and float(hero_health.CurrentHealth) == before_dodge_cast
		and ring_damage.size() == damage_count_before_dodge,
		"Amber annulus hit the player during a real inward dodge"): return

	# Keep the fourth cast's player position fixed and put solid cover between
	# the cast center and player; LOS must suppress this one ring hit.
	player.global_position = slime.global_position + Vector2.RIGHT * 40.0
	await _settle(3)
	for _frame in 90:
		await physics_frame
		if tells.size() >= 4: break
	if not _check(tells.size() >= 4, "Amber slime did not begin its fourth cast"): return
	var heading := (player.global_position - slime.global_position).normalized()
	var wall := StaticBody2D.new()
	wall.name = "AmberSlimeSmokeWall"
	wall.collision_layer = 1
	wall.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = Vector2(14, 112)
	shape.shape = rectangle
	wall.add_child(shape)
	workshop.get_node("World").add_child(wall)
	wall.global_position = slime.global_position + heading * (slime.global_position.distance_to(player.global_position) * 0.5)
	wall.rotation = heading.angle()
	await physics_frame
	var before_blocked_cast := float(hero_health.CurrentHealth)
	for _frame in 120:
		if resolutions.size() >= 4: break
		await physics_frame
	if not _check(resolutions.size() >= 4 and not resolutions[3]
		and float(hero_health.CurrentHealth) == before_blocked_cast,
		"Amber annulus passed through solid wall cover"): return
	await _capture("05-wall-blocked-annulus")
	wall.queue_free()
	print("PASS: Workshop door/E, delayed annulus hit, one-hit cast, stationary origin, retreat and dodge evasion, and wall-blocked ring")
	workshop.queue_free()
	main.queue_free()
	await _settle(2)
	quit(0)
