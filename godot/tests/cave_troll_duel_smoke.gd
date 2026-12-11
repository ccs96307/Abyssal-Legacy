extends SceneTree

## Live Workshop test for the Cave Troll's club and one-use wound-mending cast.
const TROLL_CLUB := "troll_club"
const TROLL_MEND := "troll_mend"

var save_path := "/tmp/abyssal-cave-troll-%d/world.json" % OS.get_process_id()
var capture_dir := OS.get_environment("ABYSSAL_CAVE_TROLL_CAPTURE_DIR")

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

func _press_key(keycode: Key) -> void:
	var key := InputEventKey.new()
	key.keycode = keycode
	key.physical_keycode = keycode
	key.pressed = true
	root.push_input(key, true)
	await _settle(2)
	key = InputEventKey.new()
	key.keycode = keycode
	key.physical_keycode = keycode
	key.pressed = false
	root.push_input(key, true)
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

func _interact_with_troll_door(workshop: Node) -> Node2D:
	var world: Node = workshop.get_node("World")
	var door := world.get_node_or_null("WorkshopDoor_cave_troll") as Node2D
	if not _check(door != null, "Workshop did not expose WorkshopDoor_cave_troll"): return null
	var player := world.get_node("Player") as CharacterBody2D
	player.global_position = door.global_position + Vector2(0, 26)
	await _settle(4)
	await _press_interact()
	await _settle(18)
	var troll := workshop.get_node_or_null("World/WorkshopEnemy-cave_troll") as Node2D
	if not _check(troll != null, "E at WorkshopDoor_cave_troll did not start the live duel"): return null
	return troll

func _leave_to_hall(workshop: Node) -> void:
	var player := workshop.get_node("World/Player") as CharacterBody2D
	player.global_position = Vector2(2688, 550)
	await _settle(3)
	await _press_interact()
	await _settle(8)

func _aim_at(main: Node, point: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = main.get_canvas_transform() * point
	motion.global_position = motion.position
	root.push_input(motion, true)
	await physics_frame

func _attack(main: Node, troll: Node2D) -> void:
	var target := troll.global_position + Vector2.UP * 42.0
	await _aim_at(main, target)
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.position = main.get_canvas_transform() * target
	click.global_position = click.position
	click.pressed = true
	root.push_input(click, true)
	await _settle(2)
	click = click.duplicate()
	click.pressed = false
	root.push_input(click, true)
	await _settle(38)

func _damage_to_half(main: Node, player: Node2D, troll: Node2D, health: Node) -> bool:
	player.global_position = troll.global_position + Vector2(46, 10)
	await _settle(6)
	var accepted := [0]
	health.Damaged.connect(func(amount: float, _kind: String, source: Node, _current: float):
		if source == player and amount > 0: accepted[0] += 1
	)
	for _hit in 12:
		if float(health.CurrentHealth) <= float(health.MaxHealth) * 0.49: break
		await _attack(main, troll)
	if not _check(float(health.CurrentHealth) <= float(health.MaxHealth) * 0.50
		and float(health.CurrentHealth) > 0 and accepted[0] >= 2,
		"Real sword strikes did not bring the Cave Troll into the wound-mending threshold"): return false
	return true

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

	# First round: verify the telegraphed overhead club, then let its single-use mend complete.
	var troll := await _interact_with_troll_door(workshop)
	if not _check(troll != null, "Could not start the Cave Troll duel"): return
	var player := workshop.get_node("World/Player") as CharacterBody2D
	var health: Node = troll.get_node("Health")
	var hero_health: Node = player.get_node("Health")
	var club_tells: Array[float] = []
	var club_resolves: Array[bool] = []
	var mend_resolves: Array[bool] = []
	var mend_tells: Array[float] = []
	var dealt_kinds: Array[String] = []
	health.Damaged.connect(func(amount: float, kind: String, source: Node, _current: float):
		if source == player and amount > 0: dealt_kinds.append(kind)
	)
	troll.TelegraphStarted.connect(func(_target: Vector2, duration: float, pattern: String):
		if pattern == TROLL_CLUB: club_tells.append(duration)
		if pattern == TROLL_MEND: mend_tells.append(duration)
	)
	troll.AttackResolved.connect(func(success: bool, _point: Vector2, pattern: String):
		if pattern == TROLL_CLUB: club_resolves.append(success)
		if pattern == TROLL_MEND: mend_resolves.append(success)
	)
	var hero_start: float = hero_health.CurrentHealth
	# Start inside the real club radius: the Workshop door is an access point, not
	# a combat staging point, and the troll correctly ignores a distant player.
	player.global_position = troll.global_position + Vector2(46, 10)
	await _settle(6)
	for _frame in 120:
		if not club_tells.is_empty(): break
		await physics_frame
	if not _check(not club_tells.is_empty() and club_tells[0] >= .6,
		"Cave Troll did not announce the readable overhead club tell"): return
	await _capture("01-club-windup")
	for _frame in 90:
		if not club_resolves.is_empty(): break
		await physics_frame
	if not _check(club_resolves.size() == 1 and hero_health.CurrentHealth < hero_start,
		"Club attack did not make a live hit against the player"): return
	await _capture("02-club-impact")
	if not await _damage_to_half(workshop, player, troll, health): return
	if not _check(bool(troll.IsCaveTrollMending) and bool(troll.CaveTrollMendUsed),
		"Threshold did not start the one-use wound-mending channel"): return
	var hp_before_mend: float = health.CurrentHealth
	await _capture("03-mend-channel", 1)
	for _frame in 125:
		if not mend_resolves.is_empty(): break
		await physics_frame
	if not _check(mend_tells.size() == 1 and mend_tells[0] >= 1.5
		and mend_resolves == [true]
		and is_equal_approx(float(health.CurrentHealth) - hp_before_mend, float(health.MaxHealth) * .28),
		"Uninterrupted mend did not complete once and heal 28% maximum health"): return
	if not _check(not bool(troll.IsCaveTrollMending) and bool(troll.CaveTrollMendUsed),
		"Completed mend did not finish in its spent state"): return
	var after_heal: float = health.CurrentHealth
	for _frame in 80: await physics_frame
	if not _check(float(health.CurrentHealth) == after_heal and mend_tells.size() == 1,
		"Cave Troll repeated the one-use mend after it had completed"): return
	await _capture("04-mend-complete")

	# Second actor: a real F key cast interrupts the channel with ember damage.
	await _leave_to_hall(workshop)
	troll = await _interact_with_troll_door(workshop)
	if not _check(troll != null, "Could not start the second Cave Troll duel"): return
	player = workshop.get_node("World/Player") as CharacterBody2D
	health = troll.get_node("Health")
	mend_tells.clear()
	mend_resolves.clear()
	health.Damaged.connect(func(amount: float, kind: String, source: Node, _current: float):
		if source == player and amount > 0: dealt_kinds.append(kind)
	)
	troll.TelegraphStarted.connect(func(_target: Vector2, duration: float, pattern: String):
		if pattern == TROLL_MEND: mend_tells.append(duration)
	)
	troll.AttackResolved.connect(func(success: bool, _point: Vector2, pattern: String):
		if pattern == TROLL_MEND: mend_resolves.append(success)
	)
	if not await _damage_to_half(workshop, player, troll, health): return
	if not _check(bool(troll.IsCaveTrollMending), "Second troll did not enter mend windup"): return
	# The threshold strike starts the channel while the sword recovery is still
	# active; Ember is intentionally unavailable during that recovery.
	var player_combat: Node = player
	for _frame in 30:
		if not bool(player_combat.get("IsAttacking")): break
		await physics_frame
	if not _check(not bool(player_combat.get("IsAttacking")) and bool(troll.IsCaveTrollMending),
		"Player did not leave sword recovery before the Ember interrupt window"): return
	var hp_before_ember: float = health.CurrentHealth
	await _capture("05-mend-ember-windup")
	await _press_key(KEY_F)
	for _frame in 30:
		if not mend_resolves.is_empty(): break
		await physics_frame
	if not _check(mend_resolves == [false] and "ember" in dealt_kinds
		and float(health.CurrentHealth) < hp_before_ember,
		"F Ember did not interrupt mend with accepted fire damage"): return
	var canceled_hp: float = health.CurrentHealth
	for _frame in 75: await physics_frame
	if not _check(float(health.CurrentHealth) == canceled_hp and mend_tells.size() == 1
		and bool(troll.CaveTrollMendUsed),
		"Interrupted mend healed later or restarted"): return
	await _capture("06-ember-interrupt")

	# Third actor: two actual sword hits during the channel also interrupt.
	await _leave_to_hall(workshop)
	troll = await _interact_with_troll_door(workshop)
	if not _check(troll != null, "Could not start the third Cave Troll duel"): return
	player = workshop.get_node("World/Player") as CharacterBody2D
	health = troll.get_node("Health")
	# Give the third actor a deliberately robust test-fixture health pool so two
	# authentic player hits can land during the channel without killing it.
	health.MaxHealth = 115.0
	health.CurrentHealth = 115.0
	mend_tells.clear()
	mend_resolves.clear()
	troll.TelegraphStarted.connect(func(_target: Vector2, duration: float, pattern: String):
		if pattern == TROLL_MEND: mend_tells.append(duration)
	)
	troll.AttackResolved.connect(func(success: bool, _point: Vector2, pattern: String):
		if pattern == TROLL_MEND: mend_resolves.append(success)
	)
	var interruption_hits := [0]
	health.Damaged.connect(func(amount: float, _kind: String, source: Node, _current: float):
		if source == player and amount > 0: interruption_hits[0] += 1
	)
	if not await _damage_to_half(workshop, player, troll, health): return
	if not _check(bool(troll.IsCaveTrollMending), "Third troll did not enter mend windup"): return
	var hp_before_interrupt: float = health.CurrentHealth
	await _capture("07-mend-sword-interrupt-windup")
	await _attack(workshop, troll)
	if not _check(mend_resolves.is_empty(), "First sword hit interrupted before two hits"): return
	await _attack(workshop, troll)
	for _frame in 20:
		if not mend_resolves.is_empty(): break
		await physics_frame
	if not _check(mend_resolves == [false] and float(health.CurrentHealth) < hp_before_interrupt
		and interruption_hits[0] >= 2,
		"Two accepted sword hits did not interrupt mend"): return
	var after_interrupt: float = health.CurrentHealth
	for _frame in 75: await physics_frame
	if not _check(float(health.CurrentHealth) == after_interrupt and mend_tells.size() == 1,
		"Two-hit interruption healed or restarted the mend"): return
	await _capture("08-two-hit-interrupt")
	print("PASS: Workshop E, heavy club windup/hit, one-use 28% wound mend, F Ember interruption, and two-sword-hit interruption")
	workshop.queue_free()
	main.queue_free()
	await _settle(2)
	quit(0)
