extends SceneTree

## Measures the live Floor 1 player's walk and dodge against the generated dungeon collision.
## Run with --fixed-fps 60 so each one-second observation has exactly 60 physics ticks.

const MAIN_SCENE := "res://Scenes/Main.tscn"
const TILE := 48.0

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _release_actions() -> void:
	for action in ["move_left", "move_right", "move_up", "move_down", "dodge"]:
		Input.action_release(action)

func _find_run(map: Node, length: int) -> Vector2i:
	for y in range(1, 112):
		for x in range(1, 152 - length):
			var clear := true
			for offset in range(length):
				if not map.IsWalkable(Vector2i(x + offset, y)):
					clear = false
					break
			if clear:
				return Vector2i(x, y)
	return Vector2i(-1, -1)

func _run() -> void:
	var scene := load(MAIN_SCENE) as PackedScene
	if scene == null:
		_fail("Main scene failed to load")
		return
	var main := scene.instantiate()
	main.WorldSeed = 482915
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-dungeon-movement-smoke-%d/world.json" % Time.get_ticks_usec())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Movement Regression")
	await process_frame
	if main.CurrentFloor != 0:
		_fail("Test world did not start at Floor 0")
		return
	main.get_node("World/Player").global_position = main.get_node("World/Marker_stair_0").global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	if main.CurrentFloor != 1:
		_fail("Real entrance stair did not create Floor 1")
		return
	var world: Node = main.get_node("World")
	var map: Node = world.get_node("DungeonWorld")
	var player: CharacterBody2D = world.get_node("Player")
	var controller = player
	var body := player.get_node("RpgMakerSprite") as AnimatedSprite2D
	if not is_equal_approx(controller.MoveSpeed, 180.0) or not is_equal_approx(controller.DodgeDistance, 210.0):
		_fail("Live dungeon controller settings are not 180 px/s and 210 px dodge")
		return
	var camera := player.get_node("Camera2D") as Camera2D
	if not is_equal_approx(body.scale.x, 1.5) or body.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST \
		or camera == null or not camera.zoom.is_equal_approx(Vector2.ONE):
		_fail("Live dungeon hero framing/filter settings are incorrect")
		return
	# One full second on a clear 6-tile line should travel 180px without wall contact.
	var start_cell := _find_run(map, 7)
	if start_cell.x < 0:
		_fail("No seven-cell clear dungeon lane was generated")
		return
	var center := Vector2((start_cell.x + 0.5) * TILE, (start_cell.y + 0.5) * TILE)
	player.global_position = center
	player.velocity = Vector2.ZERO
	await physics_frame
	Input.action_press("move_right")
	for _frame in range(60): await physics_frame
	Input.action_release("move_right")
	var walk_distance := player.global_position.x - center.x
	if walk_distance < 170.0 or walk_distance > 190.0:
		_fail("One second dungeon movement measured %.1fpx, expected 180px" % walk_distance)
		return
	print("PASS: live Floor 1 movement %.1fpx / 1s (%.1fpx/s)" % [walk_distance, walk_distance])

	# Start far enough from the next wall for the unobstructed roll to finish.
	start_cell = _find_run(map, 5)
	center = Vector2((start_cell.x + 0.5) * TILE, (start_cell.y + 0.5) * TILE)
	player.global_position = center
	player.velocity = Vector2.ZERO
	await physics_frame
	Input.action_press("move_right")
	Input.action_press("dodge")
	await physics_frame # The controller captures its dodge direction on this physics tick.
	Input.action_release("move_right") # Prevent normal walking from adding post-roll travel.
	var protected_ticks := int(controller.IsInvulnerable)
	var vulnerable_tail_ticks := 0
	for _frame in range(29):
		await physics_frame
		if controller.IsInvulnerable: protected_ticks += 1
		elif controller.IsDodging: vulnerable_tail_ticks += 1
	_release_actions()
	if protected_ticks < 12 or protected_ticks > 14 or vulnerable_tail_ticks < 6 or controller.IsInvulnerable:
		_fail("Dodge should protect roughly 13 ticks and have a vulnerable recovery")
		return
	print("PASS: roll protected %d physics ticks before %d vulnerable roll ticks" % [protected_ticks, vulnerable_tail_ticks])
	var free_roll := player.global_position.x - center.x
	if free_roll < 200.0 or free_roll > 220.0:
		_fail("Unobstructed dodge measured %.1fpx, expected 210px" % free_roll)
		return
	print("PASS: unobstructed roll traveled %.1fpx (%.2f 48px tiles)" % [free_roll, free_roll / TILE])

	# Find an open tile with a wall directly east; the physics collision must stop the roll.
	var wall_cell := Vector2i(-1, -1)
	for y in range(1, 111):
		for x in range(1, 151):
			if map.IsWalkable(Vector2i(x, y)) and not map.IsWalkable(Vector2i(x + 1, y)):
				wall_cell = Vector2i(x, y)
				break
		if wall_cell.x >= 0: break
	if wall_cell.x < 0:
		_fail("Could not find a dungeon wall for the collision roll")
		return
	center = Vector2((wall_cell.x + 0.5) * TILE, (wall_cell.y + 0.5) * TILE)
	player.global_position = center
	player.velocity = Vector2.ZERO
	await physics_frame
	Input.action_press("move_right")
	Input.action_press("dodge")
	await physics_frame
	Input.action_release("move_right")
	for _frame in range(29): await physics_frame
	_release_actions()
	var wall_roll := player.global_position.x - center.x
	if wall_roll <= 0.0 or wall_roll >= 45.0:
		_fail("Wall-adjacent roll traveled %.1fpx; expected collision-limited travel below 45px" % wall_roll)
		return
	print("PASS: wall collision limited roll to %.1fpx" % wall_roll)

	# A stationary roll follows the current facing, not the opposite direction.
	start_cell = _find_run(map, 5)
	center = Vector2((start_cell.x + 0.5) * TILE, (start_cell.y + 0.5) * TILE)
	player.global_position = center
	player.velocity = Vector2.ZERO
	Input.warp_mouse(Vector2.ZERO)
	Input.action_press("move_right")
	for _frame in range(4): await physics_frame
	Input.action_release("move_right")
	await physics_frame
	var animator = player.get_node("RpgMakerCharacterAnimator")
	var rendered_direction: String = animator.FacingDirection
	var expected_facing: Vector2 = {
		"up": Vector2.UP, "down": Vector2.DOWN, "left": Vector2.LEFT, "right": Vector2.RIGHT,
	}.get(rendered_direction, Vector2.ZERO)
	if not _check_rendered_facing(rendered_direction, expected_facing, controller.GuardFacing): return
	var started_directions: Array[Vector2] = []
	controller.DodgeStarted.connect(func(direction: Vector2): started_directions.append(direction))
	controller.RecoverStamina(controller.MaximumStamina)
	Input.action_press("dodge")
	await physics_frame
	Input.action_release("dodge")
	if started_directions.is_empty():
		_fail("Stationary roll did not start after stamina recovery")
		return
	if expected_facing.length_squared() < 0.9 or started_directions[-1].dot(expected_facing) < 0.999:
		_fail("Stationary roll used %s instead of the latest facing %s" % [started_directions[-1], expected_facing])
		return
	for _frame in range(29): await physics_frame
	var stationary_displacement := player.global_position - center
	if stationary_displacement.dot(expected_facing) <= 0:
		_fail("Stationary roll traveled opposite the latest facing: %s" % stationary_displacement)
		return
	print("PASS: stationary roll traveled with current facing %s" % expected_facing)
	print("PASS: dungeon hero scale %s, filter nearest; floor entry, walk, free roll and wall roll verified" % str(body.scale.x))
	quit(0)

func _check_rendered_facing(direction: String, expected: Vector2, current_aim: Vector2) -> bool:
	if direction != "right" or expected.dot(current_aim) > 0.9:
		_fail("Test setup did not separate rendered walking facing from mouse aim (%s, %s)" % [direction, current_aim])
		return false
	return true
