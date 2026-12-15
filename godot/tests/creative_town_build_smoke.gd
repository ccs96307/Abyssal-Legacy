extends SceneTree

const SAVE := "user://creative-town.json"
const NORTH_WEST := Vector2i(70, 49)
const SOUTH_EAST := Vector2i(85, 57)
const DOOR := Vector2i(77, 57)
const DOOR_SECOND := DOOR + Vector2i.RIGHT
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
	if not check(button != null and button.is_visible_in_tree(), "Missing button " + name): return false
	button.pressed.emit()
	await tick()
	return true

func pick(town: Node, category: String, item: String) -> bool:
	if not await press(town, "Category_" + category): return false
	return await press(town, "Asset_" + item)

func point(town: Node2D, cell: Vector2i) -> Vector2:
	return town.get_global_transform_with_canvas() * (Vector2(cell) * 32.0 + Vector2(16, 16))

func aim(town: Node2D, cell: Vector2i) -> void:
	var event := InputEventMouseMotion.new()
	event.position = point(town, cell)
	root.push_input(event, true)
	await tick()

func click(town: Node2D, cell: Vector2i, button: MouseButton = MOUSE_BUTTON_LEFT) -> void:
	for state in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.pressed = state
		event.position = point(town, cell)
		root.push_input(event, true)
	await tick()

func key(key_code: Key) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = key_code
	event.pressed = true
	root.push_input(event, true)
	await tick()

func snapshot() -> Dictionary:
	var raw: Variant = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
	return raw if raw is Dictionary else {}

func opaque(sprite: Sprite2D) -> bool:
	return sprite.visible and sprite.self_modulate == Color.WHITE

func translucent(sprite: Sprite2D) -> bool:
	var color := sprite.self_modulate
	return (sprite.visible and color.r == 1.0 and color.g == 1.0 and color.b == 1.0
		and is_equal_approx(color.a, 0.28))

func capture(name: String) -> void:
	if DisplayServer.get_name() == "headless" or capture_dir.is_empty(): return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))

func capture_room(town: Node2D, name: String) -> void:
	if DisplayServer.get_name() == "headless" or capture_dir.is_empty(): return
	var camera := town.get_viewport().get_camera_2d()
	var previous_position := camera.position
	var previous_zoom := camera.zoom
	town.set_process(false)
	camera.position = Vector2(78, 53.7) * 32.0
	camera.zoom = Vector2.ONE * 1.2
	camera.force_update_scroll()
	await capture(name)
	camera.position = previous_position
	camera.zoom = previous_zoom
	camera.force_update_scroll()
	town.set_process(true)

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	await tick(8)
	if not await press(main, "CreativeTownButton"): return
	var town := main.get_node_or_null("CreativeTown") as Node2D
	if not check(town != null, "Title did not open creative town"): return
	await click(town, Vector2i(80, 54), MOUSE_BUTTON_WHEEL_DOWN)
	await click(town, Vector2i(80, 54), MOUSE_BUTTON_WHEEL_DOWN)
	await tick(4)
	if not await pick(town, "Walls", "timber_wall"): return
	for x in range(NORTH_WEST.x, SOUTH_EAST.x + 1):
		await click(town, Vector2i(x, NORTH_WEST.y))
		if Vector2i(x, SOUTH_EAST.y) not in [DOOR, DOOR_SECOND]:
			await click(town, Vector2i(x, SOUTH_EAST.y))
	for y in range(NORTH_WEST.y + 1, SOUTH_EAST.y):
		await click(town, Vector2i(NORTH_WEST.x, y))
		await click(town, Vector2i(SOUTH_EAST.x, y))
	if not await pick(town, "Interiors", "bed"): return
	await click(town, Vector2i(72, 50))
	await aim(town, Vector2i(76, 54))
	await key(KEY_F)
	await tick(22)
	var before := snapshot()
	if not check(before.get("surfaces", []).is_empty() and before.get("fixtures", []).size() == 44,
		"Unclosed room floor or furniture on grass was wrongly accepted"): return
	if not await pick(town, "Walls", "wood_gate"): return
	await click(town, DOOR)
	if not await pick(town, "Homes", "oak_boards_east_west"): return
	await aim(town, Vector2i(76, 54))
	await key(KEY_F)
	await tick(24)
	var paved := snapshot()
	if not check(paved.get("surfaces", []).size() == 98,
		"Room was not filled across every interior floor cell"): return

	var plan := {
		"bed": Vector2i(72, 50), "bench": Vector2i(77, 55), "table": Vector2i(79, 52),
		"chair": Vector2i(81, 52), "chest": Vector2i(73, 50), "bookshelf": Vector2i(82, 50),
		"cabinet": Vector2i(84, 51), "workbench": Vector2i(76, 50), "hearth": Vector2i(78, 50),
		"rug": Vector2i(75, 52), "lantern": Vector2i(74, 50), "potted_plant": Vector2i(84, 55),
	}
	for item in plan:
		if not await pick(town, "Interiors", item): return
		await click(town, plan[item])
	if not await pick(town, "Interiors", "chair"): return
	await click(town, Vector2i(79, 52))
	await tick(25)
	var furnished := snapshot()
	if not check(furnished.get("fixtures", []).size() == 57,
		"Furniture is missing or a footprint overlap was accepted"): return
	var furniture_sizes := {
		"bed": Vector2i(38, 59), "chair": Vector2i(17, 31),
		"table": Vector2i(40, 41), "lantern": Vector2i(10, 19),
	}
	for item in furniture_sizes:
		var cell: Vector2i = plan[item]
		var fixture := town.get_node_or_null("TownActors/Fixture_%d_%d" % [cell.x, cell.y]) as Sprite2D
		var button := town.find_child("Asset_" + item, true, false)
		var thumbnail := button.find_child("AssetThumbnail", true, false) as TextureRect
		if not check(fixture != null and Vector2i(fixture.texture.get_size()) == furniture_sizes[item]
			and thumbnail != null and thumbnail.texture == fixture.texture
			and thumbnail.stretch_mode == TextureRect.STRETCH_KEEP_CENTERED,
			"Furniture scale differs from the world or catalog target: " + item): return
	await aim(town, Vector2i(76, 54))
	await key(KEY_F)
	await capture("creative-town-furnished")
	var dock := town.find_child("CreativeTownDock", true, false) as Control
	var scroll := town.find_child("CreativeTownCatalogScroll", true, false) as ScrollContainer
	if not check(dock.get_global_rect().end.y <= root.get_visible_rect().end.y
		and scroll.get_v_scroll_bar().max_value > scroll.get_v_scroll_bar().page,
		"Furniture dock overflows or its second row is not scrollable"): return
	scroll.scroll_vertical = 100
	await tick()
	if not check(scroll.scroll_vertical > 0, "Furniture catalog cannot reach its second row"): return
	if DisplayServer.get_name() != "headless":
		var actual := root.get_texture().get_image()
		for sample in [Vector2(72.5 * 32, 49 * 32 + 28), Vector2(70 * 32 + 27, 52.5 * 32),
			Vector2(73.5 * 32, 57 * 32 + 4), Vector2(85 * 32 + 4, 52.5 * 32)]:
			var root_point: Vector2 = town.get_global_transform_with_canvas() * Vector2(sample)
			var pixel := Vector2i(root_point * Vector2(actual.get_size()) / root.get_visible_rect().size)
			var color := actual.get_pixelv(pixel)
			if not check(color.r > color.g, "Grass at interior wall-foot sample " + str(sample) + " -> " + str(color)): return
	var actor := town.get_node("TownActors/TownAdventurer") as Node2D
	var gate := town.get_node_or_null("TownActors/Fixture_77_57") as Sprite2D
	var front := town.get_node_or_null("TownActors/Fixture_76_57") as Sprite2D
	var back := town.get_node_or_null("TownActors/Fixture_76_49") as Sprite2D
	var side := town.get_node_or_null("TownActors/Fixture_70_54") as Sprite2D
	if not check(gate != null and front != null and back != null and side != null
		and gate.texture.get_size() == Vector2(64, 64) and front.texture.get_height() == 64,
		"House walls and the two-cell door must use the correct sprites"): return
	var front_corner := town.get_node("TownActors/Fixture_70_57") as Sprite2D
	var corner_region := (front_corner.texture as AtlasTexture).region
	var front_region := (front.texture as AtlasTexture).region
	var build_dock_height := dock.size.y
	actor.position = (Vector2(DOOR_SECOND) + Vector2(0.5, 1.5)) * 32.0
	await key(KEY_TAB)
	await tick(4)
	if not check(opaque(front) and opaque(gate) and opaque(back) and opaque(side)
		and dock.size.y < build_dock_height * 0.5, "Exterior view or compact exploration UI is wrong"): return
	await capture_room(town, "creative-town-joined-walls-outside")
	Input.action_press("move_up")
	await tick(22)
	Input.action_release("move_up")
	if not check(actor.position.y >= (DOOR.y + 1) * 32.0, "Closed door let the player enter"): return
	var closed_region := (gate.texture as AtlasTexture).region
	await key(KEY_SPACE)
	var open_region := (gate.texture as AtlasTexture).region
	if not check(open_region != closed_region and open_region.size == Vector2(64, 64),
		"Door did not open from its second tile"): return
	Input.action_press("move_up")
	await tick(7)
	Input.action_release("move_up")
	if not check(actor.position.y < (DOOR.y + 1) * 32.0 and actor.position.y >= DOOR.y * 32.0
		and opaque(front) and opaque(gate), "The second threshold tile switched the room view too soon"): return
	await capture_room(town, "creative-town-wide-door-crossing")
	await key(KEY_SPACE)
	if not check((gate.texture as AtlasTexture).region == open_region,
		"The wide door closed on a player occupying its second tile"): return
	Input.action_press("move_up")
	await tick(18)
	Input.action_release("move_up")
	if not check(actor.position.y < DOOR.y * 32.0
		and translucent(front) and translucent(gate) and opaque(back) and opaque(side)
		and (front_corner.texture as AtlasTexture).region == corner_region
		and (front.texture as AtlasTexture).region == front_region
		and (gate.texture as AtlasTexture).region == open_region,
		"Entering the room changed the wall art or faded the wrong sprites"): return
	await capture_room(town, "creative-town-translucent-front-wall")
	await key(KEY_SPACE)
	if not check(translucent(gate) and (gate.texture as AtlasTexture).region == closed_region,
		"Closing a translucent door restored its opacity"): return
	await key(KEY_SPACE)
	if not check(translucent(gate) and (gate.texture as AtlasTexture).region == open_region,
		"Reopening a translucent door restored its opacity"): return
	if not await press(town, "ReturnToBuild"): return
	if not check(opaque(front) and opaque(gate) and dock.size.y >= build_dock_height,
		"Build mode must restore the front and catalog"): return
	await key(KEY_TAB)
	if not check(translucent(front) and translucent(gate), "Explore mode must restore the cutaway"): return
	actor.position = (Vector2(DOOR) + Vector2(-0.5, -0.5)) * 32.0
	Input.action_press("move_down")
	await tick(20)
	Input.action_release("move_down")
	if not check(actor.position.y < DOOR.y * 32.0, "Cutaway wall lost its collision"): return
	actor.position = (Vector2(DOOR) + Vector2(0.5, -0.5)) * 32.0
	Input.action_press("move_down")
	await tick(25)
	Input.action_release("move_down")
	if not check(actor.position.y >= (DOOR.y + 1) * 32.0 and opaque(front) and opaque(gate)
		and (front_corner.texture as AtlasTexture).region == corner_region,
		"Leaving through the open door did not restore the exterior wall"): return

	await key(KEY_ESCAPE)
	if not check(main.get_node_or_null("CreativeTown") == null, "Creative town did not return to title"): return
	if not await press(main, "CreativeTownButton"): return
	town = main.get_node_or_null("CreativeTown") as Node2D
	var restored := snapshot()
	var fixture_count := town.get_node("TownActors").get_children().filter(
		func(node: Node) -> bool: return str(node.name).begins_with("Fixture_")).size()
	if not check(fixture_count == 57 and restored.get("fixtures") == furnished.get("fixtures")
		and restored.get("surfaces") == furnished.get("surfaces"), "Creative town save failed to restore"): return
	# A partition is the back wall from one room and the front wall from the other.
	if not await pick(town, "Walls", "timber_wall"): return
	for x in range(NORTH_WEST.x + 1, SOUTH_EAST.x):
		await click(town, Vector2i(x, 54))
	var partition := town.get_node_or_null("TownActors/Fixture_76_54") as Sprite2D
	front = town.get_node_or_null("TownActors/Fixture_76_57") as Sprite2D
	if not check(partition != null and front != null, "Could not split the room for cutaway testing"): return
	actor = town.get_node("TownActors/TownAdventurer") as Node2D
	actor.position = Vector2(76.5, 56.5) * 32.0
	await key(KEY_TAB)
	if not check(opaque(partition) and translucent(front), "Shared rear wall was incorrectly hidden"): return
	actor.position = Vector2(76.5, 51.5) * 32.0
	await tick()
	if not check(translucent(partition) and opaque(front), "Adjacent room inherited the active room cutaway"): return
	await key(KEY_TAB)
	await key(KEY_X)
	Input.action_press("move_down")
	await tick(28)
	Input.action_release("move_down")
	await click(town, Vector2i(75, 54))
	await key(KEY_TAB)
	if not check(opaque(partition) and translucent(front), "An interior partition was hidden as an outer wall"): return
	await key(KEY_TAB)
	await key(KEY_X)
	Input.action_press("move_down")
	await tick(28)
	Input.action_release("move_down")
	var side_door_cell := Vector2i(70, 52)
	await click(town, side_door_cell)
	await click(town, side_door_cell + Vector2i.DOWN)
	if not await pick(town, "Walls", "wood_gate"): return
	await key(KEY_R)
	await click(town, side_door_cell)
	var side_door := town.get_node_or_null("TownActors/Fixture_70_52") as Sprite2D
	if not check(side_door != null and side_door.texture.get_size() == Vector2(32, 96),
		"Rotated door did not show the two-cell side art"): return
	var side_closed := (side_door.texture as AtlasTexture).region
	actor.position = Vector2(69.5, 53.5) * 32.0
	await key(KEY_TAB)
	await key(KEY_SPACE)
	if not check((side_door.texture as AtlasTexture).region != side_closed,
		"Rotated door did not open from its second tile"): return
	Input.action_press("move_right")
	await tick(22)
	Input.action_release("move_right")
	if not check(actor.position.x >= 71 * 32.0 and opaque(side_door) and translucent(front),
		"Entering via a side door failed or hid the side door"): return
	await key(KEY_TAB)
	await key(KEY_X)
	await click(town, Vector2i(76, 49))
	await key(KEY_TAB)
	if not check(opaque(front), "A room open to the exterior was still cut away"): return
	# A saved pre-upgrade door still occupies one cell and uses the narrow art.
	await key(KEY_ESCAPE)
	furnished.erase("cropAgesSeconds")
	furnished.erase("harvestTotals")
	furnished.erase("residences")
	furnished.erase("budget")
	furnished.erase("townClockHours")
	furnished.erase("townDay")
	# Godot's JSON decoder represents numbers as floats, but the save schema uses integers.
	for field in ["version", "width", "height"]:
		furnished[field] = int(furnished[field])
	for cell in furnished["surfaces"]:
		for field in ["x", "y"]:
			cell[field] = int(cell[field])
	for saved in furnished["fixtures"]:
		for field in ["x", "y", "width", "height", "rotation"]:
			saved[field] = int(saved[field])
		if saved["id"] == "wood_gate":
			saved["width"] = 1
	furnished["fixtures"].append({"id": "timber_wall", "x": DOOR_SECOND.x, "y": DOOR_SECOND.y,
		"width": 1, "height": 1, "rotation": 0})
	var old_save := FileAccess.open(SAVE, FileAccess.WRITE)
	old_save.store_string(JSON.stringify(furnished))
	old_save.close()
	if not await press(main, "CreativeTownButton"): return
	town = main.get_node_or_null("CreativeTown") as Node2D
	gate = town.get_node_or_null("TownActors/Fixture_77_57") as Sprite2D
	if not check(gate != null and gate.texture.get_size() == Vector2(32, 64)
		and town.get_node_or_null("TownActors/Fixture_78_57") != null,
		"Legacy door overwrote the existing neighboring wall"): return
	print("PASS: input built an enclosed room, rejected furniture on grass and overlap, filled 98 floor cells, placed 12 furniture items, crossed wide doors in both orientations, verified both threshold cells, preserved wall art during room-specific fade and loaded legacy doors.")
	main.queue_free()
	await tick()
	quit(0)
