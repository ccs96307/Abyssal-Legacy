extends SceneTree

var capture_dir := OS.get_environment("ABYSSAL_FLOOR_VIEW_CAPTURES")

func _initialize() -> void:
	call_deferred("_run")

func require(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-floor-view-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Floor camera QA")
	await process_frame

	for next_floor in range(1, 6):
		var old_world := main.get_node("World")
		var old_hero := old_world.get_node("Player") as Node2D
		var stair := old_world.get_node("Marker_stair_%d" % (next_floor - 1)) as Node2D
		old_hero.global_position = stair.global_position
		await process_frame
		Input.action_press("interact")
		for tick in range(4):
			if main.CurrentFloor == next_floor: break
			await process_frame
		Input.action_release("interact")
		if not require(main.CurrentFloor == next_floor, "E did not descend to Floor %d" % next_floor): return

		var world := main.get_node("World")
		if not require(world != old_world and (not is_instance_valid(old_world) or not old_world.is_inside_tree()),
			"Previous floor remained attached while its replacement was live"): return
		var hero := world.get_node("Player") as Node2D
		var map := world.get_node("DungeonWorld")
		var camera := hero.get_node("Camera2D") as Camera2D
		var spawn: Vector2 = map.GetSpawnPosition()
		if not require(root.get_camera_2d() == camera and hero.global_position.distance_to(spawn) < 3.0
			and root.get_visible_rect().has_point(hero.get_global_transform_with_canvas().origin),
			"Floor %d did not immediately project the hero through its new camera" % next_floor): return
		var snapshot: Dictionary = main.CaptureSnapshot()
		if not require(snapshot.player_position.distance_to(spawn) < 3.0,
			"Floor %d initially saved the prior floor's landing position" % next_floor): return

		if DisplayServer.get_name() != "headless":
			await RenderingServer.frame_post_draw
			var image := root.get_texture().get_image()
			if not require(_terrain_visible(image), "Rendered Floor %d was black or showed no terrain" % next_floor): return
			if not capture_dir.is_empty():
				DirAccess.make_dir_recursive_absolute(capture_dir)
				image.save_png(capture_dir.path_join("floor-%02d-landing.png" % next_floor))

	print("PASS: E descents through Floor 5, detached previous worlds, active spawn cameras and current-floor save positions")
	main.queue_free()
	await process_frame
	await process_frame
	var gc_probe := ManagedGarbageCollectionProbe.new()
	root.add_child(gc_probe)
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.CollectAndWaitForFinalizers()
	gc_probe.queue_free()
	await process_frame
	quit(0)

func _terrain_visible(image: Image) -> bool:
	if image == null or image.is_empty(): return false
	var lit := 0
	var colors := {}
	for y in range(12):
		for x in range(20):
			var px := int(image.get_width() * (0.29 + x * 0.022))
			var py := int(image.get_height() * (0.31 + y * 0.033))
			var color := image.get_pixel(px, py)
			if color.get_luminance() > 0.072:
				lit += 1
				colors[color.to_html(false)] = true
	return lit > 72 and colors.size() > 12
