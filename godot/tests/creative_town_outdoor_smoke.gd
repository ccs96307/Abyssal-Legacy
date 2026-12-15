extends SceneTree

const SAVE := "user://creative-town.json"
const WHEAT := Vector2i(72, 54)
const BEANS := Vector2i(77, 54)
var capture_dir := OS.get_environment("ABYSSAL_TOWN_CAPTURE")

func _initialize() -> void:
	call_deferred("_run")

func check(ok: bool, reason: String) -> bool:
	if ok: return true
	push_error(reason)
	quit(1)
	return false

func tick(count: int = 2) -> void:
	for i in count: await process_frame

func press(node: Node, name: String) -> bool:
	var button := node.find_child(name, true, false) as Button
	if not check(button != null and button.is_visible_in_tree(), "Missing outdoor catalog button: " + name): return false
	button.pressed.emit()
	await tick()
	return true

func pick(town: Node, category: String, item: String) -> bool:
	if not await press(town, "Category_" + category): return false
	return await press(town, "Asset_" + item)

func click(town: Node2D, cell: Vector2i, mouse_button := MOUSE_BUTTON_LEFT) -> void:
	var point := town.get_global_transform_with_canvas() * (Vector2(cell) * 32.0 + Vector2(16, 16))
	for state in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = mouse_button
		event.pressed = state
		event.position = point
		root.push_input(event, true)
		await tick()

func key(code: Key) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = code
	event.pressed = true
	root.push_input(event, true)
	await tick()

func layout() -> Dictionary:
	var value: Variant = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
	return value if value is Dictionary else {}

func crop_age(cell: Vector2i) -> float:
	for record in layout().get("cropAgesSeconds", []):
		if Vector2i(int(record["x"]), int(record["y"])) == cell:
			return record["ageSeconds"]
	return -1.0

func fixture(town: Node, cell: Vector2i) -> Sprite2D:
	return town.get_node_or_null("TownActors/Fixture_%d_%d" % [cell.x, cell.y]) as Sprite2D

func stage(town: Node, cell: Vector2i, sprite_name: String) -> bool:
	var crop := fixture(town, cell)
	return crop != null and crop.texture.resource_path.ends_with("/" + sprite_name + ".png")

func wait_stage(town: Node, cell: Vector2i, sprite_name: String, max_frames: int) -> bool:
	for frame in range(max_frames):
		if stage(town, cell, sprite_name): return true
		await process_frame
	return check(false, "Missing crop stage " + sprite_name + " at " + str(cell))

func capture(town: Node2D) -> bool:
	if DisplayServer.get_name() == "headless" or capture_dir.is_empty(): return true
	var camera := root.get_camera_2d()
	var prior_zoom := camera.zoom
	var prior_position := camera.position
	town.set_process(false)
	camera.zoom = Vector2.ONE * 1.15
	camera.position = Vector2(79, 52.0) * 32.0
	camera.force_update_scroll()
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	var first := root.get_texture().get_image()
	first.save_png(capture_dir.path_join("creative-town-plaza-and-farm.png"))
	var motion := fixture(town, Vector2i(82, 51)).get_node("OutdoorMotion") as Node2D
	var display_scale := Vector2(first.get_size()) / root.get_visible_rect().size
	var center := Vector2i(motion.get_global_transform_with_canvas().origin * display_scale)
	var splash_area := Rect2i(center - Vector2i(12, 12), Vector2i(24, 24))
	await tick(13)
	await RenderingServer.frame_post_draw
	var second := root.get_texture().get_image()
	camera.zoom = prior_zoom
	camera.position = prior_position
	camera.force_update_scroll()
	town.set_process(true)
	return check(first.get_region(splash_area).get_data() != second.get_region(splash_area).get_data(),
		"The visible fountain spray did not animate")

func _run() -> void:
	if not check(not FileAccess.file_exists(SAVE), "The outdoor smoke requires a fresh test profile"): return
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	await tick(8)
	if not await press(main, "CreativeTownButton"): return
	var town := main.get_node("CreativeTown") as Node2D
	await click(town, Vector2i(80, 54), MOUSE_BUTTON_WHEEL_DOWN)
	await click(town, Vector2i(80, 54), MOUSE_BUTTON_WHEEL_DOWN)

	if not await pick(town, "Roads", "limestone_paving"): return
	for x in range(80, 87):
		for y in range(49, 55):
			await click(town, Vector2i(x, y))
	if not await pick(town, "Roads", "dirt_path"): return
	for x in range(70, 88):
		await click(town, Vector2i(x, 56))
	if not await pick(town, "Farms", "water"): return
	for x in range(69, 71):
		for y in range(51, 54):
			await click(town, Vector2i(x, y))
	if not await pick(town, "Garden", "mature_tree"): return
	await click(town, Vector2i(88, 50))
	var decorations := [
		["Garden", "flowerbed", [Vector2i(81, 49), Vector2i(85, 49), Vector2i(81, 54), Vector2i(85, 54)]],
		["Garden", "berry_bush", [Vector2i(70, 50), Vector2i(70, 54), Vector2i(78, 50)]],
		["Plaza", "streetlamp", [Vector2i(80, 53), Vector2i(86, 53)]],
		["Plaza", "fountain", [Vector2i(82, 51)]],
	]
	for prop in decorations:
		if not await pick(town, prop[0], prop[1]): return
		for cell in prop[2]:
			await click(town, cell)
			if not check(fixture(town, cell) != null, "Could not place " + prop[1]): return
	if not await pick(town, "Plaza", "stone_edge"): return
	for x in range(79, 88):
		await click(town, Vector2i(x, 48))
		if x != 83:
			await click(town, Vector2i(x, 55))
	for y in range(49, 55):
		await click(town, Vector2i(79, y))
		await click(town, Vector2i(87, y))
	var corner := fixture(town, Vector2i(79, 48))
	var side_edge := fixture(town, Vector2i(87, 51))
	if not check(corner != null and (corner.texture as AtlasTexture).region.position == Vector2(64, 32)
		and side_edge != null and (side_edge.texture as AtlasTexture).region.position == Vector2(32, 32),
		"Plaza stone edges did not join corners and straight sides"): return
	if not check(fixture(town, Vector2i(82, 51)).has_node("OutdoorMotion") and fixture(town, Vector2i(80, 53)).has_node("OutdoorMotion"),
		"Outdoor props are missing their sprite-anchored motion"): return

	if not await pick(town, "Farms", "wheat_crop"): return
	await click(town, WHEAT)
	if not check(fixture(town, WHEAT) == null, "Wheat was planted on turf"): return
	if not await pick(town, "Farms", "tilled_soil"): return
	for x in range(72, 78):
		for y in range(50, 55):
			await click(town, Vector2i(x, y))
	if not await pick(town, "Farms", "wheat_crop"): return
	for x in range(72, 75):
		for y in range(50, 55):
			await click(town, Vector2i(x, y))
	if not await pick(town, "Farms", "bean_crop"): return
	for x in range(75, 78):
		for y in range(50, 55):
			await click(town, Vector2i(x, y))
	await key(KEY_SPACE)
	if not check(stage(town, WHEAT, "wheat_0") and stage(town, BEANS, "beans_0"),
		"Seedlings were not displayed or an unripe plant was harvested"): return
	if not await pick(town, "Roads", "dirt_path"): return
	await click(town, WHEAT)
	if not check(fixture(town, WHEAT) != null, "Paving silently destroyed a planted crop"): return
	if not await wait_stage(town, WHEAT, "wheat_1", 420): return
	if not await wait_stage(town, BEANS, "beans_1", 120): return
	await key(KEY_ESCAPE)
	if not check(crop_age(WHEAT) >= 6.0 and crop_age(WHEAT) < 15.0, "Growth was not flushed on leaving Creative Town"): return
	if not await press(main, "CreativeTownButton"): return
	town = main.get_node("CreativeTown") as Node2D
	if not check(stage(town, WHEAT, "wheat_1"), "Reopened crop did not retain its stage"): return
	if not await wait_stage(town, WHEAT, "wheat_2", 620): return
	if not await wait_stage(town, BEANS, "beans_2", 180): return

	var actor := town.get_node("TownActors/TownAdventurer") as Node2D
	actor.position = Vector2(78.5, 54.5) * 32.0
	await key(KEY_TAB)
	if not await capture(town): return
	actor.position = (Vector2(WHEAT) + Vector2(.5, 1.5)) * 32.0
	Input.action_press("move_up")
	await tick(10)
	Input.action_release("move_up")
	if not check(actor.position.y < (WHEAT.y + 1) * 32.0, "Crops block walking through the farm"): return
	await key(KEY_SPACE)
	if not check(fixture(town, WHEAT) == null, "Ripe wheat could not be harvested"): return
	actor.position = (Vector2(BEANS) + Vector2(.5, 1.5)) * 32.0
	await tick()
	await key(KEY_SPACE)
	if not check(fixture(town, BEANS) == null, "Ripe beans could not be harvested from adjacent soil"): return
	await key(KEY_ESCAPE)
	var totals: Dictionary = layout().get("harvestTotals", {})
	if not check(totals.get("wheat_crop", 0) == 1 and totals.get("bean_crop", 0) == 1
		and crop_age(WHEAT) == -1 and crop_age(BEANS) == -1, "Harvests and released plots did not persist"): return
	print("PASS: placed all outdoor props, protected planted soil, observed six crop sprites, reopened growth, walked through crops and harvested both species.")
	main.queue_free()
	await tick()
	quit(0)
