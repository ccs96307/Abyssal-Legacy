extends SceneTree

const PATTERN := "wisp_siphon"
var capture_dir := OS.get_environment("ABYSSAL_WISP_CAPTURE_DIR")

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func frames(count: int) -> void:
	for _i in count: await physics_frame

func press_e() -> void:
	Input.action_press("interact")
	await frames(2)
	Input.action_release("interact")
	await frames(3)

func capture(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))

func wait_for(events: Array, count: int, limit: int = 200) -> bool:
	for _frame in limit:
		if events.size() >= count: return true
		await physics_frame
	return false

func place_wall(world: Node, position: Vector2) -> StaticBody2D:
	var wall := StaticBody2D.new()
	wall.position = position
	wall.collision_layer = 1
	wall.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = Vector2(14, 110)
	shape.shape = rectangle
	wall.add_child(shape)
	world.add_child(wall)
	return wall

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-will-o-wisp/duel-%s/world.json" % OS.get_process_id())
	root.add_child(main)
	await frames(4)
	var ui := main.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await frames(3)
	var enter := ui.find_child("EnterWorkshop", true, false) as Button
	if not check(enter != null and enter.is_visible_in_tree(), "Missing test workshop button"): return
	enter.pressed.emit()
	await frames(8)
	var workshop := main.get_node_or_null("WorkshopSession")
	if not check(workshop != null, "Missing workshop session"): return
	var world := workshop.get_node("World")
	var door := world.get_node_or_null("WorkshopDoor_will_o_wisp") as Node2D
	if not check(door != null, "Missing Wisp duel door"): return
	world.get_node("Player").global_position = door.global_position + Vector2.DOWN * 26.0
	await frames(4)
	await press_e()
	await frames(24)
	var wisp := world.get_node_or_null("WorkshopEnemy-will_o_wisp") as CharacterBody2D
	if not check(wisp != null, "The real E door did not start the Wisp duel"): return
	var player := world.get_node("Player") as CharacterBody2D
	var health := player.get_node("Health")
	var mana := workshop.find_child("ManaBar", true, false) as ProgressBar
	if not check(mana != null, "Missing workshop ManaBar"): return
	var tells: Array[float] = []
	var resolves: Array[bool] = []
	var damage: Array[float] = []
	wisp.TelegraphStarted.connect(func(_point, duration, pattern):
		if pattern == PATTERN: tells.append(duration)
	)
	wisp.AttackResolved.connect(func(hit, _point, pattern):
		if pattern == PATTERN: resolves.append(hit)
	)
	health.Damaged.connect(func(amount, _kind, source, _current):
		if source == wisp: damage.append(amount)
	)
	player.global_position = wisp.global_position + Vector2.RIGHT * 87.0
	var hp := float(health.CurrentHealth)
	var mp := mana.value
	if not check(await wait_for(tells, 1), "First linked tell was never reached"): return
	if not check(tells[0] >= 1.0 and health.CurrentHealth == hp and mana.value == mp,
		"Tether applied a hit before it was ready"): return
	var anchor := wisp.global_position
	await frames(30)
	await capture("01-soul-tether")
	if not check(await wait_for(resolves, 1, 80), "Intact link never resolved"): return
	await process_frame
	if not check(resolves == [true] and damage.size() == 1
		and is_equal_approx(hp - health.CurrentHealth, wisp.AttackDamage)
		and absf(mp - mana.value - 12.0) < .5 and wisp.global_position.distance_to(anchor) < 1,
		"Intact tether did not drain life and mana exactly once"): return
	await capture("02-mana-drain")
	player.global_position = wisp.global_position + Vector2.RIGHT * 97.0
	if not check(await wait_for(tells, 2), "Second linked tell was never reached"): return
	var mana_before_retreat := mana.value
	Input.action_press("move_right")
	var before_move := player.global_position
	for _frame in 34:
		if resolves.size() >= 2: break
		await physics_frame
	Input.action_release("move_right")
	await process_frame
	if not check(resolves == [true, false] and damage.size() == 1
		and player.global_position.x > before_move.x + 30
		and not wisp.IsWispTetherActive and mana.value >= mana_before_retreat,
		"Real lateral movement did not snap the tether"): return
	await capture("03-range-break")
	player.global_position = wisp.global_position + Vector2.RIGHT * 87.0
	if not check(await wait_for(tells, 3), "Third linked tell was never reached"): return
	var mana_before_cover := mana.value
	var wall := place_wall(world, player.global_position.lerp(wisp.global_position, .5))
	if not check(await wait_for(resolves, 3, 25) and resolves == [true, false, false] and damage.size() == 1,
		"Live cover failed to break the tether"): return
	await process_frame
	if not check(not wisp.IsWispTetherActive and mana.value >= mana_before_cover, "Broken links still removed mana"): return
	wall.queue_free()
	print("PASS: Workshop E, anchored Wisp, one HP and 12 MP pulse, movement break and live terrain occlusion")
	workshop.queue_free()
	main.queue_free()
	await frames(4)
	quit(0)
