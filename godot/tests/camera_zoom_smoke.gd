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

func visible_sectors_loaded(world: Node2D, camera: Camera2D) -> bool:
	var cell: Vector2i = world.get_meta("surface_cell")
	var chunk: Node2D = world.get_node("OverworldRegion_%d_%d" % [cell.x, cell.y])
	var sector_size := Vector2(960, 640)
	var view_size := camera.get_viewport_rect().size / camera.zoom
	var view := Rect2(camera.get_screen_center_position() - view_size * 0.5, view_size)
	for y in range(-1, 2):
		for x in range(-1, 2):
			var bounds := Rect2(chunk.global_position + Vector2(x, y) * sector_size, sector_size)
			if view.intersects(bounds) and not world.has_node("OverworldRegion_%d_%d" % [cell.x+x,cell.y+y]):
				return false
	return true

func _run() -> void:
	# The slider persists immediately. Never touch existing player preferences.
	if not check(not FileAccess.file_exists("user://settings.cfg"),
		"Run camera_zoom_smoke with a fresh temporary XDG_DATA_HOME"): return
	var main := await create_main(72391)
	var camera := main.get_node("World/Player/Camera2D") as Camera2D
	var player := main.get_node("World/Player")
	var controller = player
	var body := player.get_node("RpgMakerSprite") as AnimatedSprite2D
	var surface_unit := 32.0 / 60.0
	var surface_camera_zoom := 1.18 / surface_unit
	if not check(is_equal_approx(controller.WorldUnit, surface_unit)
		and is_equal_approx(body.scale.x, (48.0 / 27.0) * surface_unit)
		and is_equal_approx(body.position.y, -37.0 * surface_unit),
		"Floor 0 actor world unit, rendered size, and vertical offset are inconsistent"): return
	var top_hud := main.find_child("TopHud", true, false) as Control
	var stamina_bar := main.find_child("StaminaBar", true, false) as ProgressBar
	if not check(top_hud != null and top_hud.visible and stamina_bar != null and stamina_bar.visible,
		"Floor 0 HUD or stamina bar disappeared after actor scaling"): return
	var start_position: Vector2 = player.global_position
	Input.action_press("move_right")
	for _frame in 60: await physics_frame
	Input.action_release("move_right")
	var floor0_walk: float = player.global_position.x - start_position.x
	if not check(absf(floor0_walk - controller.MoveSpeed * surface_unit) < 8,
		"One second Floor 0 walk measured %.1fpx; expected about %.1fpx" % [floor0_walk, controller.MoveSpeed * surface_unit]): return
	start_position = player.global_position
	Input.action_press("move_right")
	Input.action_press("dodge")
	await physics_frame
	Input.action_release("move_right")
	Input.action_release("dodge")
	for _frame in 28: await physics_frame
	var floor0_roll: float = player.global_position.x - start_position.x
	if not check(absf(floor0_roll - controller.DodgeDistance * surface_unit) < 8,
		"Floor 0 roll measured %.1fpx; expected about %.1fpx" % [floor0_roll, controller.DodgeDistance * surface_unit]): return
	if not check(camera != null and is_equal_approx(camera.zoom.x, surface_camera_zoom),
		"Floor 0 did not retain its default camera framing"): return
	var settings := main.find_child("SettingsGear", true, false) as Button
	if not check(settings != null, "Settings control is missing"): return
	settings.pressed.emit()
	await tick(2)
	var zoom_slider := main.find_child("CameraZoom", true, false) as HSlider
	if not check(zoom_slider != null, "Persistent camera zoom slider is missing"): return
	zoom_slider.value = 150
	await tick(2)
	if not check(is_equal_approx(camera.zoom.x, surface_camera_zoom * 1.5),
		"Camera slider did not update the active Floor 0 camera"): return
	if not check(check_safe_camera(camera),
		"Zoomed Floor 0 visible viewport escaped the campaign bounds"): return
	if not check(await check_edge_extents(camera, main.get_node("World/Player")),
		"Floor 0 camera exposed out-of-bounds terrain at a map edge"): return
	zoom_slider.value = 50
	await tick(2)
	var wide_view := camera.get_viewport_rect().size / camera.zoom
	if not check(wide_view.x < 2 * 2880 and wide_view.y < 2 * 1920
		and int(main.get_node("World").get_meta("surface_active_chunks", 0)) <= 9
		and visible_sectors_loaded(main.get_node("World"), camera),
		"Minimum zoom exceeded the loaded surface neighborhood"): return
	zoom_slider.value = 150
	await tick(2)
	var close := main.find_child("CloseSettings", true, false) as Button
	if not check(close != null, "Settings close button is missing"): return
	close.pressed.emit()
	await tick(2)
	var world: Node = main.get_node("World")
	var stair := world.get_node("Marker_stair_0") as Node2D
	player = world.get_node("Player")
	player.global_position = stair.global_position
	await tick(2)
	main.InteractNearest()
	await tick(5)
	if not check(main.CurrentFloor == 1, "Could not enter Floor 1 for cross-floor zoom validation"): return
	player = main.get_node("World/Player")
	controller = player
	body = player.get_node("RpgMakerSprite") as AnimatedSprite2D
	if not check(is_equal_approx(controller.WorldUnit, 1.0) and is_equal_approx(body.scale.x, 1.5),
		"Dungeon transfer did not restore full world unit and dungeon hero scale (unit=%s, scale=%s)" % [controller.WorldUnit, body.scale.x]): return
	top_hud = main.find_child("TopHud", true, false) as Control
	stamina_bar = main.find_child("StaminaBar", true, false) as ProgressBar
	if not check(top_hud != null and top_hud.visible and stamina_bar != null and stamina_bar.visible,
		"HUD or stamina bar disappeared during dungeon transfer"): return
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
	if not check(is_equal_approx(camera.zoom.x, surface_camera_zoom * 1.5),
		"Camera zoom setting did not persist into a fresh campaign instance"): return
	main.queue_free()
	await tick(2)
	print("PASS: Floor 0 walk %.1fpx and roll %.1fpx; camera zoom persists across floors; viewport edges stay bounded and minimum zoom fits streamed terrain" % [floor0_walk, floor0_roll])
	quit(0)
