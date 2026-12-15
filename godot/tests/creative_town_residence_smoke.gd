extends SceneTree

const SAVE := "user://creative-town.json"
const SIGN := Vector2i(73, 56)
const BED := Vector2i(73, 50)
const LAMP := Vector2i(74, 50)
const TARGET := Vector2i(74, 52)
const HALL := Vector2i(79, 52)
const DUPLICATE_SIGN := Vector2i(78, 56)
const DOOR := Vector2i(75, 55)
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

func press(node: Node, id: String) -> bool:
	var button := node.find_child(id, true, false) as Button
	if not check(button != null and button.is_visible_in_tree() and not button.disabled, "Unavailable button " + id): return false
	button.pressed.emit()
	await tick()
	return true

func pick(town: Node, category: String, id: String) -> bool:
	if not await press(town, "Category_" + category): return false
	return await press(town, "Asset_" + id)

func pixel(town: Node2D, cell: Vector2i) -> Vector2:
	return town.get_global_transform_with_canvas() * ((Vector2(cell) + Vector2(.5, .5)) * 32.0)

func click(town: Node2D, cell: Vector2i, pressed: bool, mouse_button := MOUSE_BUTTON_LEFT) -> void:
	var input := InputEventMouseButton.new()
	input.position = pixel(town, cell)
	input.button_index = mouse_button
	input.pressed = pressed
	root.push_input(input, true)
	await tick()

func place(town: Node2D, cell: Vector2i) -> void:
	await click(town, cell, true)
	await click(town, cell, false)

func zoom_out(town: Node2D) -> void:
	for i in range(3):
		await click(town, Vector2i(80, 54), true, MOUSE_BUTTON_WHEEL_DOWN)
		await click(town, Vector2i(80, 54), false, MOUSE_BUTTON_WHEEL_DOWN)

func aim(town: Node2D, cell: Vector2i) -> void:
	var input := InputEventMouseMotion.new()
	input.position = pixel(town, cell)
	root.push_input(input, true)
	await tick()

func key(code: Key) -> void:
	var input := InputEventKey.new()
	input.physical_keycode = code
	input.pressed = true
	root.push_input(input, true)
	await tick()

func board() -> Dictionary:
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
	return data if data is Dictionary else {}

func capture(town: Node2D, name: String) -> void:
	if DisplayServer.get_name() == "headless" or capture_dir.is_empty(): return
	var camera := root.get_camera_2d()
	var old_zoom := camera.zoom
	var old_position := camera.position
	town.set_process(false)
	camera.zoom = Vector2.ONE * 1.0
	camera.position = Vector2(76, 54.5) * 32.0
	camera.force_update_scroll()
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))
	camera.zoom = old_zoom
	camera.position = old_position
	camera.force_update_scroll()
	town.set_process(true)

func wait_sleep(resident: Node, frames: int) -> bool:
	for frame in range(frames):
		if str(resident.get_meta("resident_state")) == "sleeping": return true
		await process_frame
	return check(false, "Assigned resident did not reach the bed")

func _run() -> void:
	if not check(not FileAccess.file_exists(SAVE), "The residence smoke requires a fresh profile"): return
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	await tick(8)
	if not await press(main, "CreativeTownButton"): return
	var town := main.get_node("CreativeTown") as Node2D
	await zoom_out(town)
	var actors := town.get_node("TownActors")
	var resident := actors.get_node("TownResident_0") as Node2D
	var other := actors.get_node("TownResident_1") as Node2D
	for person in [resident, other]:
		if not check(person.get_node_or_null("ResidentVisual/Body") is Sprite2D
			and person.get_node_or_null("ResidentAnimator") == null
			and person.get_node_or_null("RpgMakerSprite") == null,
			"Creative Town residents must use the shared human renderer without a hidden duplicate hero rig"): return
	var idle_phases := [{}, {}]
	var idle_bodies := [resident.get_node("ResidentVisual/Body") as Sprite2D,
		other.get_node("ResidentVisual/Body") as Sprite2D]
	for frame in range(90):
		for index in range(idle_bodies.size()):
			idle_phases[index][idle_bodies[index].frame_coords.x] = true
		await process_frame
	if not check(idle_phases.all(func(phases): return phases.size() > 1),
		"Creative Town residents are missing their own live idle breathing cycle"): return
	if not await pick(town, "Walls", "timber_wall"): return
	for x in range(70, 82):
		await place(town, Vector2i(x, 48))
		await place(town, Vector2i(x, 55))
	for y in range(49, 55):
		await place(town, Vector2i(70, y))
		await place(town, Vector2i(81, y))
		await place(town, Vector2i(77, y))
		await place(town, Vector2i(78, y))
	if not await pick(town, "Homes", "oak_boards_east_west"): return
	await aim(town, TARGET)
	await key(KEY_F)
	if not await pick(town, "Interiors", "bed"): return
	await place(town, BED)
	if not await pick(town, "Homes", "house_sign"): return
	await place(town, SIGN)
	var sign := actors.get_node_or_null("Fixture_73_56") as Sprite2D
	if not check(sign != null and sign.texture.resource_path.ends_with("house_sign.png"), "House sign was not placed"): return

	await click(town, SIGN, true)
	await aim(town, TARGET)
	await click(town, TARGET, false)
	if not check(town.find_child("Assign_ilyra", true, false) == null, "A room with no lantern was accepted"): return
	if not await press(town, "ResidenceClose"): return
	if not await pick(town, "Interiors", "lantern"): return
	await place(town, LAMP)
	await click(town, SIGN, true)
	await aim(town, TARGET)
	await click(town, TARGET, false)
	if not check(town.find_child("Assign_ilyra", true, false) == null,
		"A bedroom with an unfloored room in the same house was accepted"): return
	if not await press(town, "ResidenceClose"): return
	if not await pick(town, "Homes", "oak_boards_east_west"): return
	await aim(town, HALL)
	await key(KEY_F)
	await click(town, SIGN, true)
	await aim(town, HALL)
	await click(town, HALL, false)
	if not await press(town, "Assign_ilyra"): return
	await tick(22)
	var links: Array = board().get("residences", [])
	if not check(links.size() == 1 and links[0].get("npcId") == "ilyra"
		and links[0].get("targetX") == HALL.x, "The fully paved house could not be assigned from its hallway"): return
	if not await press(town, "ResidenceClose"): return
	if not await pick(town, "Homes", "house_sign"): return
	await place(town, DUPLICATE_SIGN)
	await click(town, DUPLICATE_SIGN, true)
	await aim(town, TARGET)
	await click(town, TARGET, false)
	if not check(town.find_child("Assign_ilyra", true, false) == null,
		"A second sign treated an interior room as a second house"): return
	if not await press(town, "ResidenceClose"): return
	await place(town, SIGN)

	await key(KEY_X)
	await place(town, DOOR)
	await place(town, DOOR + Vector2i.RIGHT)
	if not await pick(town, "Walls", "wood_gate"): return
	await place(town, DOOR)
	var assigned := town.find_child("Assign_ilyra", true, false) as Button
	if not check(assigned != null and assigned.disabled, "Adding the door did not restore the existing assignment"): return
	await key(KEY_TAB)
	await capture(town, "creative-town-resident-assignment")
	if not await press(town, "ResidenceClose"): return
	var avatar := actors.get_node("TownAdventurer") as Node2D
	var previous_position := avatar.position
	var resident_front := other.position
	avatar.position = resident_front + Vector2(0, 34)
	Input.action_press("move_up")
	await tick(24)
	Input.action_release("move_up")
	if not check(avatar.position.y > other.position.y and avatar.position.y < resident_front.y + 32,
		"Creative Town did not stop the player at a resident's feet"): return
	avatar.position = previous_position
	var walked := false
	var crossed := false
	for frame in range(2500):
		var state := str(resident.get_meta("resident_state"))
		walked = walked or state == "night_walk"
		crossed = crossed or (resident.position.y >= DOOR.y * 32.0
			and resident.position.y < (DOOR.y + 1) * 32.0 and absf(resident.position.x - 76 * 32.0) < 33.0)
		if state == "sleeping": break
		await process_frame
	if not check(walked and crossed and str(resident.get_meta("resident_state")) == "sleeping",
		"Town clock did not send the assigned resident through their door and to bed"): return
	var mark := actors.get_node("ResidentSleep_ilyra") as Node2D

	var head := mark.get_node("SleepingHead") as Sprite2D
	var sheets := ["ilyra", "mara"]
	var residents := [resident, other]
	for i in range(residents.size()):
		var body := residents[i].get_node("ResidentVisual/Body") as Sprite2D
		if not check(body.texture.resource_path.contains(sheets[i] + "_lpc_")
			and body.texture.get_height() == 512,
			"Creative residents are using a shared character or a legacy atlas"): return
	var sleep_sheet := load("res://Assets/Art/CharactersRpgMaker/ilyra_lpc_sleep.png") as Texture2D
	if not check(sleep_sheet != null and head.texture == sleep_sheet and sleep_sheet.get_size() == Vector2(44, 34)
		and head.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST,
		"Sleeping Ilyra is not using her authored full-resolution closed-eye portrait"): return
	var idle_sheet := load("res://Assets/Art/CharactersRpgMaker/ilyra_lpc_idle.png") as Texture2D
	var awake_head := idle_sheet.get_image().get_region(Rect2i(48, 45, 32, 24))
	var sleep_image := sleep_sheet.get_image()
	var sleep_face := sleep_image.get_region(Rect2i(6, 5, 32, 24))
	if not check(sleep_image.get_used_rect().has_area()
		and sleep_face.get_data() != awake_head.get_data(),
		"Sleeping Ilyra needs a distinct, complete closed-eye head rather than a cropped idle face"): return
	var sleep_source := Image.load_from_file(ProjectSettings.globalize_path(sleep_sheet.resource_path))
	var sleep_imported := sleep_sheet.get_image()
	if not check(sleep_source != null and sleep_source.get_size() == sleep_imported.get_size(),
		"Sleeping portrait import changed its authored dimensions"): return
	sleep_source.convert(Image.FORMAT_RGBA8)
	sleep_imported.convert(Image.FORMAT_RGBA8)
	if not check(sleep_source.get_data() == sleep_imported.get_data(),
		"Sleeping portrait import changed its source pixels"): return
	if not check(mark.visible and str(other.get_meta("resident_state")) != "sleeping",
		"The wrong resident slept or the bedroom marker was absent"): return
	await capture(town, "creative-town-resident-sleeping")

	await key(KEY_ESCAPE)
	var hours: float = board().get("townClockHours", -1)
	if not check(hours >= 20.0, "The night clock did not persist"): return
	if not await press(main, "CreativeTownButton"): return
	town = main.get_node("CreativeTown") as Node2D
	resident = town.get_node("TownActors/TownResident_0") as Node2D
	await zoom_out(town)
	if not await wait_sleep(resident, 1600): return

	await key(KEY_X)
	await place(town, LAMP)
	await tick(15)
	if not check(str(resident.get_meta("resident_state")) != "sleeping",
		"Removing the only lamp did not make the bedroom unavailable"): return
	if not await pick(town, "Interiors", "lantern"): return
	await place(town, LAMP)
	if not await wait_sleep(resident, 1200): return
	await aim(town, DOOR)
	await key(KEY_SPACE)
	var returned := false
	for frame in range(5300):
		if resident.visible and resident.position.y >= (DOOR.y + 1) * 32.0:
			returned = true
			break
		await process_frame
	if not check(returned, "At dawn the resident did not wake and leave the closed bedroom"): return
	var clock := town.find_child("CreativeTownClock", true, false).get_child(0) as Label
	if not check(clock.text.contains("第 2 天"), "Town clock did not count the midnight rollover"): return
	var before_skip := clock.text.split("·")[1].strip_edges().split(":")
	await key(KEY_N)
	var after_skip := clock.text.split("·")[1].strip_edges().split(":")
	if not check((int(after_skip[0]) - int(before_skip[0]) + 24) % 24 == 6,
		"Creative Town did not advance six hours with N"): return
	await key(KEY_ESCAPE)
	if not check(board().get("townDay", 0) == 2, "Creative Town did not save the elapsed day"): return
	print("PASS: town sign links, full-floor rooms, resident schedules, persisted day counter and six-hour skips.")
	main.queue_free()
	await tick()
	quit(0)
