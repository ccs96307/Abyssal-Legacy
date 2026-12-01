extends SceneTree

## Isolate the arena, then defeat the live boss using movement, strikes, dodges and draughts.
## No health mutation or phase/defeat signal injection takes place during the duel.

func _initialize() -> void:
	call_deferred("_run")

func _move(direction: Vector2) -> void:
	for action in ["move_left", "move_right", "move_up", "move_down"]:
		Input.action_release(action)
	if absf(direction.x) > 0.3: Input.action_press("move_right" if direction.x > 0 else "move_left")
	if absf(direction.y) > 0.3: Input.action_press("move_down" if direction.y > 0 else "move_up")

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge = main.get_node("PersistenceBridge")
	bridge.SaveOnExit = false
	bridge.RestoreOnReady = false
	bridge.SetSavePathOverride(ProjectSettings.globalize_path("user://duel-%d/world.json" % Time.get_ticks_usec()))
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Arena QA")
	var snap: Dictionary = main.CaptureSnapshot()
	snap.floor = 5
	snap.highest_floor = 5
	main.RestoreSnapshot(snap)
	var boss: CharacterBody2D = main.get_node("World/Abyssal Guardian")
	var player: CharacterBody2D = main.get_node("World/Player")
	player.global_position = boss.global_position + Vector2(84, 40)
	await physics_frame
	var warning_frames := 0
	var dodged := false
	var dodge_ticks := 0
	var strikes := 0
	var evades := 0
	for tick in range(4800):
		if not is_instance_valid(boss) or (paused and main.CaptureSnapshot().completion_recorded):
			print("PASS: live two-phase Guardian defeated with %d swing inputs and %d evasions" % [strikes, evades])
			main.queue_free()
			call_deferred("_finish", 0)
			return
		if player.get_node("Health").IsDead:
			break
		var to_boss := boss.global_position - player.global_position
		var aim := InputEventMouseMotion.new()
		aim.position = main.get_canvas_transform() * boss.global_position
		Input.parse_input_event(aim)
		Input.action_release("attack")
		Input.action_release("dodge")
		var direction := Vector2.ZERO
		if boss.IsTelegraphing:
			warning_frames += 1
		else:
			warning_frames = 0
			dodged = false
		if warning_frames > 21 and not dodged and player.Stamina >= 22:
			dodge_ticks = 12
			dodged = true
			evades += 1
			Input.action_press("dodge")
		if dodge_ticks > 0:
			direction = -to_boss.normalized()
			dodge_ticks -= 1
		elif to_boss.length() > 44:
			direction = to_boss.normalized()
		_move(direction)
		if dodge_ticks <= 0 and to_boss.length() < 53 and tick % 10 == 0:
			var mouse := InputEventMouseButton.new()
			mouse.button_index = MOUSE_BUTTON_LEFT
			mouse.position = main.get_canvas_transform() * (boss.global_position + Vector2.UP * 36)
			mouse.pressed = true
			root.push_input(mouse, true)
			mouse = mouse.duplicate()
			mouse.pressed = false
			root.push_input(mouse, true)
			strikes += 1
		if player.get_node("Health").CurrentHealth < 38 and tick % 15 == 0:
			var key := InputEventKey.new()
			key.keycode = KEY_1
			key.pressed = true
			Input.parse_input_event(key)
			key = InputEventKey.new()
			key.keycode = KEY_1
			Input.parse_input_event(key)
		await physics_frame
	push_error("Duel did not finish: guardian %.0f HP, player %.0f HP (%d swings, %d dodges)" % [boss.get_node("Health").CurrentHealth, player.get_node("Health").CurrentHealth, strikes, evades])
	main.queue_free()
	call_deferred("_finish", 1)

func _finish(exit_code: int) -> void:
	paused = false
	_move(Vector2.ZERO)
	Input.action_release("attack")
	Input.action_release("dodge")
	Input.flush_buffered_events()
	await process_frame
	await process_frame
	# The duel injects many input resources. Finalize their managed wrappers
	# after the scene is freed and before the Godot/Mono runtime shuts down.
	var gc_probe := ManagedGarbageCollectionProbe.new()
	root.add_child(gc_probe)
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.queue_free()
	await process_frame
	quit(exit_code)
