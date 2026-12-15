extends SceneTree

const FACINGS = [Vector2.DOWN, Vector2.LEFT, Vector2.RIGHT, Vector2.UP]

func _initialize() -> void:
	call_deferred("_run")

func _measure_walk_speed(player: Node2D, sprinting: bool) -> float:
	await process_frame
	var start := player.position
	Input.action_press("move_right")
	if sprinting:
		Input.action_press("sprint")
	for tick in range(12):
		await process_frame
	var distance := player.position.x - start.x
	Input.action_release("move_right")
	Input.action_release("sprint")
	await process_frame
	player.position = start
	return distance

func _test_mode(player: Node2D, warrior: Sprite2D, attack: String, cell_size: int, attack_frames: int, attack_frame_time: float) -> String:
	if warrior.texture == null:
		return "Weapon atlas failed to load before %s test." % attack
	var start := player.position
	Input.action_press("move_right")
	for tick in range(12):
		await process_frame
	Input.action_release("move_right")
	if player.position.x <= start.x or warrior.texture.resource_path.get_file() != "lpc_walk.png":
		return "Walking did not move the %s actor east." % attack

	for row in FACINGS.size():
		var direction: Vector2 = FACINGS[row]
		var click := InputEventMouseButton.new()
		click.position = player.get_global_transform_with_canvas().origin + direction * 80
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = true
		root.push_input(click, true)

		for tick in range(roundi(attack_frames * attack_frame_time * 60)):
			var cell := Vector2i(warrior.region_rect.position / cell_size)
			var column := floori((tick / 60.0 + 0.000001) / attack_frame_time)
			if warrior.texture.resource_path.get_file() != attack or cell != Vector2i(column, row):
				return "Unexpected %s frame %s at tick %d in row %d." % [attack, cell, tick, row]
			await process_frame
		if warrior.texture.resource_path.get_file() != "lpc_idle.png":
			return "Reference actor did not return to idle from %s." % attack
	return ""

func _test_roll(player: Node2D, warrior: Sprite2D, roll: String, cell_size: int) -> String:
	if warrior.texture == null:
		return "Weapon atlas failed to load before %s test." % roll
	player.position = Vector2(480, 390)
	var directions := [Vector2.RIGHT, Vector2.LEFT, Vector2.UP, Vector2.DOWN]
	var actions := ["move_right", "move_left", "move_up", "move_down"]
	var rows := [2, 1, 3, 0]
	for i in range(directions.size()):
		# The vertical lane is only 239px tall, so start at a bound that allows a full 210px roll.
		var start := Vector2(480, 390)
		if i == 2: start.y = 479.0
		elif i == 3: start.y = 298.0
		player.position = start
		Input.action_press(actions[i])
		var key := InputEventKey.new()
		key.keycode = KEY_SPACE
		key.physical_keycode = KEY_SPACE
		key.pressed = true
		root.push_input(key, true)
		var expected_cels := [0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11]
		for tick in range(expected_cels.size()):
			if warrior.texture.resource_path.get_file() != roll:
				return "Space did not start %s." % roll
			var expected := Vector2i(expected_cels[tick], rows[i])
			var actual := Vector2i(warrior.region_rect.position / cell_size)
			if actual != expected:
				return "%s roll showed cel %s instead of %s at tick %d." % [roll, actual, expected, tick]
			await process_frame
		Input.action_release(actions[i])
		await process_frame
		var moved := player.position - start
		if moved.distance_to(directions[i] * 210.0) > 2.0:
			return "%s roll moved %s instead of 210 px %s." % [roll, moved, directions[i]]
		if warrior.texture.resource_path.get_file() != "lpc_idle.png":
			return "%s did not return to the shared unarmed idle." % roll
	# Verify the camp edge clamps a roll even when the full 105 px path is unavailable.
	player.position = Vector2(480, 269)
	Input.action_press("move_up")
	var boundary_key := InputEventKey.new()
	boundary_key.keycode = KEY_SPACE
	boundary_key.physical_keycode = KEY_SPACE
	boundary_key.pressed = true
	root.push_input(boundary_key, true)
	for tick in range(23):
		await process_frame
	Input.action_release("move_up")
	await process_frame
	if not is_equal_approx(player.position.y, 269.0):
		return "%s roll escaped the upper camp boundary." % roll
	return ""

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	var camp := main.get_node_or_null("SwordReferenceCamp")
	if camp == null or main.get_node_or_null("GameUI") != null:
		push_error("The exported command-line flag did not enter the isolated reference mode.")
		quit(1)
		return

	var player := camp.get_node("ReferencePlayer") as Node2D
	var warrior := player.get_node("AuthoredWarrior") as Sprite2D
	var walk_distance := await _measure_walk_speed(player, false)
	var sprint_distance := await _measure_walk_speed(player, true)
	if walk_distance <= 0 or absf(sprint_distance / walk_distance - 1.55) > .02:
		push_error("The sword reference runner did not accelerate with sprint. Walk: %s, sprint: %s" % [walk_distance, sprint_distance])
		quit(1)
		return
	var error := await _test_mode(player, warrior, "slash_attack.png", 128, 6, 0.075)
	if error.is_empty():
		error = await _test_roll(player, warrior, "lpc_roll.png", 128)
	if error.is_empty():
		var position_before := player.position
		var sprite_transform := warrior.transform
		var pose := warrior.region_rect
		var select_thrust := InputEventKey.new()
		select_thrust.keycode = KEY_2
		select_thrust.physical_keycode = KEY_2
		select_thrust.pressed = true
		root.push_input(select_thrust, true)
		if player.position != position_before or warrior.transform != sprite_transform \
				or warrior.region_rect != pose or player.get_node("AuthoredWarrior") != warrior \
				or warrior.texture.resource_path.get_file() != "lpc_idle.png":
			error = "Equipping a different weapon moved or replaced the warrior."
		else:
			error = await _test_mode(player, warrior, "lpc_thrust_attack.png", 128, 8, 0.075)
	if error.is_empty():
		error = await _test_roll(player, warrior, "lpc_roll.png", 128)
	if error.is_empty():
		var position_before := player.position
		var select_slash := InputEventKey.new()
		select_slash.keycode = KEY_1
		select_slash.physical_keycode = KEY_1
		select_slash.pressed = true
		root.push_input(select_slash, true)
		if player.position != position_before or warrior.texture.resource_path.get_file() != "lpc_idle.png":
			error = "Switching back changed the unarmed idle pose or position."
	if not error.is_empty():
		push_error(error)
		quit(1)
		return
	print("PASS: unarmed walk, idle and rolls for both weapons, with distinct four-facing attacks.")
	quit()
