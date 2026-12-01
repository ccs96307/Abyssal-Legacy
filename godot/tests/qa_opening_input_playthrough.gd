extends SceneTree

## Real-input opening regression: walk to the descent, choose a boon, click pickup gear,
## equip it, pause, then continue the saved world in a new Main instance.

func _initialize() -> void:
	call_deferred("_run")

func _require(ok: bool, message: String) -> bool:
	if ok: return true
	push_error(message)
	quit(1)
	return false

func _release_movement() -> void:
	for action in ["move_left", "move_right", "move_up", "move_down"]:
		Input.action_release(action)

func _path_cells(world: Node, start_world: Vector2, target_world: Vector2) -> Array[Vector2]:
	const TILE := 48
	var start := Vector2i(int(start_world.x / TILE), int(start_world.y / TILE))
	var goal := Vector2i(int(target_world.x / TILE), int(target_world.y / TILE))
	var queue: Array[Vector2i] = [start]
	var previous := {start: Vector2i(-1, -1)}
	var dirs := [Vector2i.RIGHT, Vector2i.LEFT, Vector2i.UP, Vector2i.DOWN]
	var head := 0
	while head < queue.size() and not previous.has(goal):
		var cell: Vector2i = queue[head]
		head += 1
		for dir in dirs:
			var next: Vector2i = cell + dir
			if next.x < 0 or next.y < 0 or next.x >= 152 or next.y >= 112 or previous.has(next): continue
			if not world.IsWalkable(next): continue
			previous[next] = cell
			queue.append(next)
	if not previous.has(goal): return []
	var reverse: Array[Vector2i] = []
	var cursor := goal
	while cursor != start:
		reverse.append(cursor)
		cursor = previous[cursor]
	reverse.reverse()
	var points: Array[Vector2] = []
	for cell in reverse: points.append(Vector2((cell.x + 0.5) * TILE, (cell.y + 0.5) * TILE))
	points.append(target_world)
	return points

func _walk_to(player: Node2D, world: Node, target: Vector2) -> bool:
	var points := _path_cells(world, player.global_position, target)
	if points.is_empty(): return false
	for point in points:
		var chunks := 0
		while player.global_position.distance_to(point) > 24 and chunks < 100:
			var delta: Vector2 = point - player.global_position
			_release_movement()
			if absf(delta.x) > 8: Input.action_press("move_right" if delta.x > 0 else "move_left")
			if absf(delta.y) > 8: Input.action_press("move_down" if delta.y > 0 else "move_up")
			for frame in range(8): await physics_frame
			chunks += 1
			_release_movement()
		if chunks >= 100 and player.global_position.distance_to(point) > 24:
			print("movement blocked before waypoint ", point, " from ", player.global_position)
			return false
	return true

func _press_key(keycode: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = keycode
	event.pressed = true
	Input.parse_input_event(event)
	await process_frame
	event = InputEventKey.new()
	event.keycode = keycode
	event.pressed = false
	Input.parse_input_event(event)
	await process_frame

func _press_action(action: String) -> void:
	Input.action_press(action)
	await process_frame
	Input.action_release(action)
	await process_frame

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := scene.instantiate()
	main.WorldSeed = 5904289
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	var save_path := "/tmp/abyssal-opening-input-%d/world.json" % OS.get_process_id()
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		if FileAccess.file_exists(save_path + suffix): DirAccess.remove_absolute(save_path + suffix)
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Opening QA")
	await process_frame
	var player: Node2D = main.get_node("World/Player")
	var dungeon: Node = main.get_node("World/DungeonWorld")
	var exit0: Node2D = main.get_node("World/Marker_stair_0")
	if not await _walk_to(player, dungeon, exit0.global_position):
		push_error("Live movement could not reach the Floor 0 descent; stopped at %s (target %s)" % [player.global_position, exit0.global_position])
		quit(1)
		return
	await _press_action("interact")
	await process_frame
	if not _require(main.CurrentFloor == 1, "E did not enter Floor 1 from the walked-to entrance"): return
	player = main.get_node("World/Player")
	dungeon = main.get_node("World/DungeonWorld")
	var spring: Node2D = main.get_node("World/Marker_spring_1")
	if not await _walk_to(player, dungeon, spring.global_position):
		push_error("Live movement could not reach the Floor 1 Pilgrim’s Spring")
		quit(1)
		return
	await _press_action("interact")
	var snapshot: Dictionary = main.CaptureSnapshot()
	if not _require(snapshot.collected_item_ids.has("expedition-gift-1") and snapshot.potion_count == 4 and snapshot.characters[0].inventory.has("Healing Draught"), "E did not claim exactly the spring boon and close the other shrine"): return
	var mail: Node2D = main.get_node_or_null("World/Marker_mail_traveller")
	if not _require(mail != null, "F1 starter gear pickup was not present"): return
	if not await _walk_to(player, dungeon, mail.global_position):
		push_error("Live movement could not approach F1 starter gear")
		quit(1)
		return
	await process_frame
	snapshot = main.CaptureSnapshot()
	if not _require(main.get_node("World").get_node_or_null("Marker_mail_traveller") == null and snapshot.characters[0].inventory.has("Wayfarer Mail"), "Approaching on foot did not collect and remove the starter gear"): return
	await _press_key(KEY_B)
	var bag: Control = main.get_node("GameUI/UIRoot/InventoryPanel")
	var grid: Control = bag.find_child("InventoryGrid", true, false)
	var mail_button: Button
	var settings_gear: Button = main.get_node("GameUI/UIRoot/SettingsGear")
	var displayed_mail := "行旅鎖甲" if settings_gear.tooltip_text == "設定" else "Wayfarer Mail"
	for item in grid.get_children():
		if item is Button and (item as Button).tooltip_text.begins_with(displayed_mail):
			mail_button = item
			break
	if not _require(mail_button != null, "Collected mail was missing from the inventory UI"): return
	mail_button.emit_signal("pressed")
	var chest: Button = bag.find_child("Slot_chest", true, false)
	chest.emit_signal("pressed")
	snapshot = main.CaptureSnapshot()
	if not _require(snapshot.characters[0].equipment.get("chest", "") == "Wayfarer Mail" and not snapshot.characters[0].inventory.has("Wayfarer Mail"), "Selecting gear then chest slot did not equip the item"): return
	await _press_key(KEY_ESCAPE)
	if not _require(not bag.visible and not paused, "Escape did not close the open pack first"): return
	await _press_key(KEY_ESCAPE)
	if not _require(paused, "Escape did not pause the world after closing the pack"): return
	await _press_key(KEY_ESCAPE)
	if not _require(not paused, "Escape did not resume the world"): return
	if not _require(bridge.SaveSnapshot(main.CaptureSnapshot()), "Opening snapshot failed to save: " + bridge.GetLastError()): return
	main.queue_free()
	await process_frame
	var resumed := scene.instantiate()
	resumed.WorldSeed = 5904289
	var resumed_bridge = resumed.get_node("PersistenceBridge")
	resumed_bridge.RestoreOnReady = false
	resumed_bridge.SaveOnExit = false
	resumed_bridge.SetSavePathOverride(save_path)
	root.add_child(resumed)
	await process_frame
	var continue_button: Button = resumed.find_child("Continue", true, false) as Button
	if not _require(continue_button != null and continue_button.visible, "Saved opening did not enable title Continue"): return
	continue_button.pressed.emit()
	await process_frame
	var restored: Dictionary = resumed.CaptureSnapshot()
	if not _require(resumed.HasStarted and resumed.CurrentFloor == 1 and restored.characters[0].equipment.get("chest", "") == "Wayfarer Mail" and restored.collected_item_ids.has("expedition-gift-1"), "Continue did not preserve floor, selected boon and equipped starter gear"): return
	print("PASS: walked opening, E descent/shrine, walked over starter gear, equipped, paused and continued")
	quit(0)
