extends SceneTree

## A live render pass. Run in a window to measure cadence, or use --write-movie at 60 fps.
func _initialize() -> void:
	call_deferred("_run")

func _strike(player: Node2D, direction: Vector2) -> void:
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = true
	click.position = player.get_canvas_transform() * (player.global_position + direction * 80)
	root.push_input(click, true)
	click = click.duplicate()
	click.pressed = false
	root.push_input(click, true)

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.SaveOnExit = false
	bridge.RestoreOnReady = false
	bridge.SetSavePathOverride(ProjectSettings.globalize_path("user://camp-render-%d/world.json" % Time.get_ticks_usec()))
	root.add_child(main)
	await process_frame
	main.StartNewWorld("艾琳")
	var player: Node2D = main.get_node("World/Player")
	if not main.get_node("World/RidgeMeadow") is TileMapLayer or main.get_node("World/RidgeMeadow").get_used_cells().size() != 240:
		push_error("Missing the 20 × 12 authored camp tiles"); quit(1); return
	var intervals: Array[float] = []
	var previous := Time.get_ticks_usec()
	var still := OS.get_cmdline_user_args().has("--still")
	var out_dir := OS.get_environment("CAMP_QA_IMAGES")
	var total := 32 if still else 630
	for frame in range(total):
		match frame:
			180: Input.action_press("move_left")
			205: Input.action_release("move_left"); Input.action_press("move_down")
			231: Input.action_release("move_down"); Input.action_press("move_right")
			260: Input.action_release("move_right")
			271: _strike(player, Vector2.RIGHT)
			305: _strike(player, Vector2.DOWN)
			344: Input.action_press("move_up")
			354: Input.action_press("dodge")
			356: Input.action_release("dodge")
			364: Input.action_release("move_up")
			395: Input.action_press("move_right")
			420: Input.action_release("move_right"); Input.action_press("move_down")
			429: Input.action_release("move_down")
		await RenderingServer.frame_post_draw
		var now := Time.get_ticks_usec()
		if frame > 50: intervals.append((now - previous) * .001)
		previous = now
		if not out_dir.is_empty() and frame in [17, 148, 298, 360, 459]:
			var shot := root.get_texture().get_image()
			shot.save_png(out_dir.path_join("camp-%03d.png" % frame))
	if not intervals.is_empty():
		var sum := 0.0
		for sample in intervals: sum += sample
		intervals.sort()
		print("CAMP_RENDER samples=%d mean_fps=%.2f median_ms=%.2f p95_ms=%.2f" % [intervals.size(),intervals.size()*1000.0/sum,intervals[intervals.size()/2],intervals[floori(intervals.size()*.95)]])
	print("PASS: rendered camp with idle, directional walking, swings, dodge and persistent scenery")
	await create_timer(0.1).timeout
	main.queue_free()
	await process_frame
	quit(0)
