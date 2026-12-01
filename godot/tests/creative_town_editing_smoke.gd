extends "res://tests/creative_town_residence_smoke.gd"

func emit_button(position: Vector2, mouse_button: MouseButton, pressed: bool) -> void:
	var event := InputEventMouseButton.new()
	event.position = position
	event.button_index = mouse_button
	event.pressed = pressed
	root.push_input(event, true)

func emit_motion(position: Vector2, relative: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.position = position
	event.relative = relative
	root.push_input(event, true)

func stroke(town: Node2D, start: Vector2i, finish: Vector2i) -> void:
	var from := pixel(town, start)
	var to := pixel(town, finish)
	emit_button(from, MOUSE_BUTTON_LEFT, true)
	emit_motion(to, to - from)
	emit_button(to, MOUSE_BUTTON_LEFT, false)
	await tick()

func surface_at(data: Dictionary, position: Vector2i) -> String:
	for tile in data.get("surfaces", []):
		if tile["x"] == position.x and tile["y"] == position.y: return tile["id"]
	return ""

func budget_matches(data: Dictionary, expected: Dictionary) -> bool:
	var saved: Dictionary = data.get("budget", {})
	return (int(saved.get("wood", -1)) == expected["wood"]
		and int(saved.get("stone", -1)) == expected["stone"]
		and int(saved.get("gold", -1)) == expected["gold"])

func check_road_edges(town: Node2D) -> bool:
	if DisplayServer.get_name() == "headless": return true
	var camera := root.get_camera_2d()
	var previous := camera.position
	var previous_zoom := camera.zoom
	camera.position = Vector2(75.5, 55.7) * 32.0
	camera.zoom = Vector2.ONE * 1.3
	camera.force_update_scroll()
	await RenderingServer.frame_post_draw
	var rendered := root.get_texture().get_image()
	if not capture_dir.is_empty():
		DirAccess.make_dir_recursive_absolute(capture_dir)
		rendered.save_png(capture_dir.path_join("creative-town-road-and-budget.png"))
	var scale := Vector2(rendered.get_size()) / root.get_visible_rect().size
	var original := town.get_global_transform_with_canvas()
	var dirt := rendered.get_pixelv(Vector2i((original * Vector2(75 * 32 + 28, 52.5 * 32)) * scale))
	var sand := rendered.get_pixelv(Vector2i((original * Vector2(75 * 32 + 3, 52.5 * 32)) * scale))
	var gap := rendered.get_pixelv(Vector2i((original * Vector2(75 * 32 + 3, 54.5 * 32)) * scale))
	camera.position = previous
	camera.zoom = previous_zoom
	camera.force_update_scroll()
	return check(dirt.r > dirt.g and sand.r > sand.g and gap.g > gap.r,
		"Wall grass seam or intentional grass margin was wrong: " + str([dirt, sand, gap]))

func write_poor_house() -> void:
	var shell: Array[Dictionary] = []
	for y in range(49, 54):
		for x in range(72, 77):
			if x in [72, 76] or y in [49, 53]:
				shell.append({"id": "timber_wall", "x": x, "y": y, "width": 1, "height": 1, "rotation": 0})
	var data := {"version": 1, "width": 160, "height": 112, "fixtures": shell, "surfaces": [],
		"budget": {"wood": 2, "stone": 0, "gold": 0}}
	var file := FileAccess.open(SAVE, FileAccess.WRITE)
	file.store_string(JSON.stringify(data))
	file.close()

func _run() -> void:
	if not check(not FileAccess.file_exists(SAVE), "The editor smoke requires a fresh profile"): return
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	await tick(8)
	if not await press(main, "CreativeTownButton"): return
	var town := main.get_node("CreativeTown") as Node2D
	await zoom_out(town)

	if not await pick(town, "Walls", "timber_wall"): return
	await stroke(town, Vector2i(75, 50), Vector2i(75, 55))
	if not await pick(town, "Roads", "sand"): return
	await stroke(town, Vector2i(74, 51), Vector2i(74, 53))
	if not await pick(town, "Roads", "dirt_path"): return
	await stroke(town, Vector2i(76, 51), Vector2i(76, 53))
	await place(town, Vector2i(73, 54))
	await place(town, Vector2i(76, 52))
	if not await pick(town, "Homes", "house_sign"): return
	await place(town, Vector2i(78, 55))
	await tick(22)

	var data := board()
	var spent := {"wood": 999981, "stone": 999993, "gold": 999998}
	if not check(budget_matches(data, spent) and data.get("fixtures", []).size() == 7
		and data.get("surfaces", []).size() == 7 and surface_at(data, Vector2i(75, 52)).is_empty(),
		"Placement costs, sparse brush interpolation, or render-only terrain were wrong: " + str(data.get("budget"))): return
	if not await check_road_edges(town): return

	var camera := root.get_camera_2d()
	var start := camera.position
	var drag := Vector2(64, 32)
	var mouse := pixel(town, Vector2i(77, 53))
	var delta := town.get_canvas_transform().affine_inverse().basis_xform(drag)
	emit_button(mouse, MOUSE_BUTTON_RIGHT, true)
	emit_motion(mouse + drag, drag)
	emit_button(mouse + drag, MOUSE_BUTTON_RIGHT, false)
	await tick()
	if not check(camera.position.distance_to(start - delta) < 1, "Right drag did not move the camera by the world-space delta"): return
	camera.position = start
	camera.force_update_scroll()

	await key(KEY_X)
	await stroke(town, Vector2i(75, 50), Vector2i(75, 55))
	await stroke(town, Vector2i(76, 51), Vector2i(76, 53))
	await tick(22)
	data = board()
	if not check(data.get("fixtures", []).size() == 1 and data.get("surfaces", []).size() == 4 and budget_matches(data, spent),
		"Continuous demolition skipped tiles or changed resources"): return
	await key(KEY_ESCAPE)
	if not await press(main, "CreativeTownButton"): return
	town = main.get_node("CreativeTown") as Node2D
	await tick()
	if not check(budget_matches(board(), spent), "Budget did not survive loading"): return
	await key(KEY_ESCAPE)

	write_poor_house()
	if not await press(main, "CreativeTownButton"): return
	town = main.get_node("CreativeTown") as Node2D
	await zoom_out(town)
	if not await pick(town, "Homes", "oak_boards_east_west"): return
	await aim(town, Vector2i(73, 51))
	await key(KEY_F)
	await tick(22)
	if not check(board()["surfaces"].is_empty() and board()["budget"]["wood"] == 2, "An unaffordable F fill was partially applied"): return
	await place(town, Vector2i(73, 51))
	await place(town, Vector2i(74, 51))
	await tick(22)
	if not check(board()["surfaces"].size() == 1 and board()["budget"]["wood"] == 0,
		"A build at zero balance was accepted, or the affordable tile was rejected"): return
	await key(KEY_ESCAPE)
	print("PASS: right-drag camera, interpolated build and demolition, render-only road seams, material costs and save, duplicate placement free, and insufficient funds atomic.")
	main.queue_free()
	await tick()
	quit(0)
