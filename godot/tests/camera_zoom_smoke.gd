extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func tick(frames: int = 3) -> void:
	for _i in frames: await process_frame

func create_main(seed: int) -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = seed
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-camera-zoom-%d-%d/world.json" % [seed, Time.get_ticks_usec()])
	root.add_child(main)
	await tick(5)
	main.StartNewWorld("Camera QA")
	await tick(5)
	return main

func check_safe_camera(camera: Camera2D) -> bool:
	var bounds: Rect2 = camera.get_meta("campaign_world_bounds")
	if camera.limit_left > camera.limit_right or camera.limit_top > camera.limit_bottom: return false
	var screen_to_world := camera.get_viewport().get_canvas_transform().affine_inverse()
	var screen_size := camera.get_viewport_rect().size
	var a := screen_to_world * Vector2.ZERO
	var b := screen_to_world * screen_size
	var visible := Rect2(a.min(b), a.max(b) - a.min(b))
	return visible.position.x >= bounds.position.x - 2 and visible.position.y >= bounds.position.y - 2 \
		and visible.end.x <= bounds.end.x + 2 and visible.end.y <= bounds.end.y + 2

func check_edge_extents(camera: Camera2D, player: Node2D) -> bool:
	var old_position := player.global_position
	var bounds: Rect2 = camera.get_meta("campaign_world_bounds")
	player.global_position = bounds.position + Vector2.ONE
	await tick(3)
	var safe := check_safe_camera(camera)
	player.global_position = old_position
	await tick(3)
	return safe

func _run() -> void:
	var main := await create_main(72391)
	var camera := main.get_node("World/Player/Camera2D") as Camera2D
	if not check(camera != null and is_equal_approx(camera.zoom.x, 1.18),
		"Floor 0 did not retain its default camera framing"): return
	var settings := main.find_child("SettingsGear", true, false) as Button
	if not check(settings != null, "Settings control is missing"): return
	settings.pressed.emit()
	await tick(2)
	var zoom_slider := main.find_child("CameraZoom", true, false) as HSlider
	if not check(zoom_slider != null, "Persistent camera zoom slider is missing"): return
	zoom_slider.value = 150
	await tick(2)
	if not check(is_equal_approx(camera.zoom.x, 1.18 * 1.5),
		"Camera slider did not update the active Floor 0 camera"): return
	if not check(check_safe_camera(camera),
		"Zoomed Floor 0 visible viewport escaped the campaign bounds"): return
	if not check(await check_edge_extents(camera, main.get_node("World/Player")),
		"Floor 0 camera exposed out-of-bounds terrain at a map edge"): return
	zoom_slider.value = 50
	await tick(2)
	var wide_view := camera.get_viewport_rect().size / camera.zoom
	if not check(wide_view.x < 2 * 2880 and wide_view.y < 2 * 1920
		and int(main.get_node("World").get_meta("surface_active_chunks", 0)) == 9,
		"Minimum zoom exceeded the loaded surface neighborhood"): return
	zoom_slider.value = 150
	await tick(2)
	var close := main.find_child("CloseSettings", true, false) as Button
	if not check(close != null, "Settings close button is missing"): return
	close.pressed.emit()
	await tick(2)
	var world: Node = main.get_node("World")
	var stair := world.get_node("Marker_stair_0") as Node2D
	var player := world.get_node("Player") as Node2D
	player.global_position = stair.global_position
	await tick(2)
	main.InteractNearest()
	await tick(5)
	if not check(main.CurrentFloor == 1, "Could not enter Floor 1 for cross-floor zoom validation"): return
	camera = main.get_node("World/Player/Camera2D") as Camera2D
	if not check(is_equal_approx(camera.zoom.x, 1.5), "Saved zoom scale was not applied on Floor 1"): return
	if not check(check_safe_camera(camera),
		"Zoomed dungeon visible viewport escaped the floor map bounds"): return
	if not check(await check_edge_extents(camera, main.get_node("World/Player")),
		"Dungeon camera exposed out-of-bounds terrain at a map edge"): return
	main.queue_free()
	await tick(3)
	main = await create_main(72392)
	camera = main.get_node("World/Player/Camera2D") as Camera2D
	if not check(is_equal_approx(camera.zoom.x, 1.18 * 1.5),
		"Camera zoom setting did not persist into a fresh campaign instance"): return
	main.queue_free()
	await tick(2)
	print("PASS: camera zoom adjusts and persists across floors; actual edge viewport extents stay bounded and minimum zoom fits the 3x3 streamed terrain")
	quit(0)
